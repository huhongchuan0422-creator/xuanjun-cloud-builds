"""Bid records. Only pass a freshly authenticated, host-authorized scope.

The host owns grant version / revocation checks. Project is an authorized
project id, not a display name. Empty pack means a project without lots.
All receipts are human records; this module never calls a bidding platform.
"""
from contextlib import closing
from datetime import datetime, timedelta, timezone
from hashlib import sha256
import json
import sqlite3


class StoreError(ValueError):
    def __init__(self, code, status=400, current=None):
        super().__init__(code)
        self.status, self.code, self.current = status, code, current


def require(ok, code="invalid", status=400):
    if not ok:
        raise StoreError(code, status)


def text(value, size=256, empty=False):
    return (isinstance(value, str) and len(value) <= size
            and (empty or bool(value)) and value == value.strip()
            and all(c.isprintable() for c in value))


def number(n):
    return type(n) is int and 0 <= n < 2**53


def encode(value):
    try:
        return json.dumps(value, ensure_ascii=False, sort_keys=True,
                          allow_nan=False, separators=(",", ":")).encode()
    except (TypeError, ValueError, RecursionError) as exc:
        raise StoreError("invalid_json") from exc


def instant(value):
    try:
        t = datetime.fromisoformat(value)
    except (ValueError, TypeError) as exc:
        raise StoreError("invalid_time") from exc
    require(t.tzinfo is not None and "T" in value, "timezone_required")
    return t


def priced(body):
    # Match structured price fields even when nested inside saved drafts.
    # Numeric zero is a price, not an absent field.
    pending = [body]
    while pending:
        item = pending.pop()
        if isinstance(item, dict):
            for key, value in item.items():
                require(isinstance(key, str), "invalid_key")
                if (key.casefold() in {"lines", "price", "amount", "quote", "total",
                                       "quotation", "unitprice", "subtotal", "报价", "单价", "总价"}
                        and value is not None and value != "" and value != []):
                    return True
                pending.append(value)
        elif isinstance(item, list):
            pending.extend(item)
    return False


SCHEMA = """
CREATE TABLE IF NOT EXISTS bid_history (
  space BLOB NOT NULL, pack TEXT NOT NULL, edition INTEGER NOT NULL,
  rev INTEGER NOT NULL, record BLOB NOT NULL, actor TEXT NOT NULL,
  grant_version TEXT NOT NULL, operation TEXT NOT NULL,
  PRIMARY KEY(space,pack,edition,rev)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS bid_request (
  space BLOB NOT NULL, actor TEXT NOT NULL, request_id TEXT NOT NULL,
  digest BLOB NOT NULL, pack TEXT NOT NULL, edition INTEGER NOT NULL, rev INTEGER NOT NULL,
  PRIMARY KEY(space,actor,request_id)
) WITHOUT ROWID;
"""


class Store:
    def __init__(self, path):
        self.path = path
        with closing(self._connect()) as db:
            db.executescript(SCHEMA)

    def _connect(self):
        return sqlite3.connect(self.path, timeout=10, isolation_level=None)

    def dispatch(self, scope: dict, action: str, data: dict) -> dict:
        require(isinstance(scope, dict) and all(text(scope.get(k)) for k in
                ("tenant", "company", "project", "user")), "forbidden", 403)
        version = scope.get("version")
        require(text(version) or number(version), "forbidden", 403)
        roles = scope.get("roles")
        require(isinstance(roles, list) and all(text(r) for r in roles)
                and set(roles).intersection({"admin","read","edit","quote","submit"}),
                "forbidden", 403)
        require(isinstance(data, dict) and action in (
            "profile.get", "profile.save", "list", "get", "save", "revise",
            "receipt", "event", "history"), "invalid_request")
        require(not data.keys() & {"tenant","company","project","user","version","roles"},
                "scope_override", 403)
        require(len(encode(data)) <= 2_000_000, "payload_too_large", 413)
        write = action not in ("profile.get", "list", "get", "history")
        try:
            with closing(self._connect()) as db:
                db.execute("BEGIN IMMEDIATE" if write else "BEGIN")
                result = _Transaction(db, scope).run(action, data, write)
                db.commit()
                return result
        except sqlite3.OperationalError as exc:
            raise StoreError("storage_unavailable", 503) from exc


class _Transaction:
    def __init__(self, db, scope):
        self.db = db
        self.space = encode([scope[k] for k in ("tenant","company","project")])
        self.actor = scope["user"]
        self.version = str(scope["version"])
        self.roles = set(scope["roles"])
        self.now = datetime.now(timezone.utc).isoformat()

    def can(self, role):
        return role in self.roles or "admin" in self.roles

    def allow(self, role):
        require(self.can(role), "forbidden", 403)

    def visible(self, record):
        return self.can("quote") or not (record.get("restricted") or priced(record))

    def load(self, pack, edition, rev=None):
        row = self.db.execute(
            "SELECT record FROM bid_history WHERE space=? AND pack=? AND edition=? "
            "AND (? IS NULL OR rev=?) ORDER BY rev DESC LIMIT 1",
            (self.space, pack, edition, rev, rev)).fetchone()
        if row:
            record = json.loads(row[0])
            require(self.visible(record), "forbidden", 403)
            return record
        if edition == 0 and rev is None:
            return {"rev": 0, "body": {}}
        return None

    def heads(self, pack=None):
        rows = self.db.execute(
            "SELECT h.record FROM bid_history h JOIN ("
            "SELECT pack,edition,MAX(rev) rev FROM bid_history "
            "WHERE space=? AND edition>0 AND (? IS NULL OR pack=?) GROUP BY pack,edition"
            ") USING(pack,edition,rev) WHERE h.space=? ORDER BY h.pack,h.edition DESC",
            (self.space, pack, pack, self.space))
        for row in rows:
            yield json.loads(row[0])

    def run(self, action, data, write):
        if action == "list":
            return {"items": [r for r in self.heads() if self.visible(r)]}
        if action.startswith("profile."):
            # Edition zero is reserved for the shared company profile.
            pack, edition = "", 0
        else:
            pack, edition = data.get("pack"), data.get("edition", 1)
            require(text(pack, empty=True) and number(edition) and edition > 0,
                    "invalid_package")
        if not write:
            if action == "history":
                rows = self.db.execute(
                    "SELECT record FROM bid_history WHERE space=? AND pack=? "
                    "AND edition=? ORDER BY rev DESC", (self.space, pack, edition))
                records = (json.loads(x[0]) for x in rows)
                return {"items": [r for r in records if self.visible(r)]}
            record = self.load(pack, edition)
            require(record, "not_found", 404)
            return record

        self.allow("submit" if action in ("event","receipt") else "edit")
        if action == "save" and isinstance(data.get("body"), dict) and data["body"].get("approval"):
            self.allow("submit")
        request_id, rev = data.get("requestId"), data.get("rev")
        require(text(request_id) and number(rev), "request_id_and_rev_required")
        digest = sha256(encode([action, data])).digest()
        old = self.db.execute(
            "SELECT digest,pack,edition,rev FROM bid_request "
            "WHERE space=? AND actor=? AND request_id=?",
            (self.space, self.actor, request_id)).fetchone()
        if old:
            require(old[0] == digest, "request_reused", 409)
            return self.load(*old[1:])
        record = self.load(pack, edition)
        if rev != (record["rev"] if record else 0):
            raise StoreError("conflict", 409, record)
        if action != "save":
            require(record, "not_found", 404)

        persist = True
        if action == "profile.save":
            require(isinstance(data.get("body"), dict), "invalid_profile")
            record["body"] = data["body"]
            require(not priced(record), "price_in_profile", 400)
        elif action == "save":
            if not record:
                require(edition == 1, "use_revise", 409)
                record = self.draft(pack, edition, None)
            self.save(record, data.get("body"))
        elif action == "revise":
            require(record["state"] == "frozen", "not_frozen", 409)
            require(type(data.get("fresh", False)) is bool)
            latest = 0
            for item in self.heads(pack):
                latest = max(latest, item["edition"])
                if (not data.get("fresh") and item["source"] == edition
                        and item["state"] != "frozen"):
                    require(self.visible(item), "forbidden", 403)
                    record, persist = item, False
                    break
            if persist:
                edition = latest + 1
                record = self.draft(pack, edition, record)
        elif action == "receipt":
            self.receipt(record, data.get("receipt"))
        else:
            self.event(record, data.get("event"))
        if persist:
            # A once-priced edition can retain amounts in notes or historical
            # receipt evidence even if someone deletes every quotation line.
            if edition and priced(record):
                record["restricted"] = True
            require(self.visible(record), "forbidden", 403)
            record["updated"] = self.now
            record["rev"] += 1
            self.db.execute("INSERT INTO bid_history VALUES(?,?,?,?,?,?,?,?)",
                (self.space, pack, edition, record["rev"], encode(record),
                 self.actor, self.version, action))
        self.db.execute("INSERT INTO bid_request VALUES(?,?,?,?,?,?,?)",
            (self.space, self.actor, request_id, digest, pack, edition, record["rev"]))
        return record

    def draft(self, pack, edition, source):
        profile = self.load("", 0)
        body = {} if not source else dict(source["body"], approval=False)
        return dict(pack=pack, edition=edition, rev=0, state="draft", body=body,
                    restricted=bool(source and source.get("restricted")),
                    profileRev=profile["rev"], profile=profile["body"],
                    source=source["edition"] if source else None, receipt=None, events=[])

    def save(self, record, body):
        require(record["state"] == "draft", "locked", 409)
        require(isinstance(body, dict) and not body.keys() & {
            "receipt","events","state","signed","sealed","sent","verified",
            "tenant","company","project","user","roles","version","pack","edition",
            "rev","source","profile","profileRev","approvedBy","approvedAt"
        }, "invalid_body")
        require(type(body.get("approval", False)) is bool, "invalid_approval")
        require(self.visible({"body": body}), "forbidden", 403)
        profile = self.load("", 0)
        old = record["body"]
        def content(b):
            return encode({k:v for k,v in b.items() if k not in ("step","approval")})
        changed = profile["rev"] != record["profileRev"] or content(body) != content(old)
        body = body.copy()
        if body.get("approval"):
            self.allow("submit")
            require(number(body.get("profileVersion"))
                    and body["profileVersion"] == record["profileRev"] == profile["rev"],
                    "profile_changed", 409)
        if body.get("approval") and not old.get("approval"):
            require(not changed and record["rev"] and content(body) != b"{}",
                    "save_before_approval", 409)
            record.update(approvedBy=self.actor, approvedAt=self.now)
        if changed or not body.get("approval"):
            record.pop("approvedBy", None)
            record.pop("approvedAt", None)
            body["approval"] = False
        record.update(body=body, profileRev=profile["rev"], profile=profile["body"])

    def receipt(self, record, receipt):
        require(record["state"] != "frozen", "locked", 409)
        require(record["body"].get("approval"), "approval_required", 409)
        current = self.load("", 0)
        require(record["body"].get("profileVersion") == record["profileRev"] == current["rev"],
                "profile_changed", 409)
        require(isinstance(receipt, dict) and text(receipt.get("number"))
                and type(receipt.get("checked")) is bool, "invalid_receipt")
        keys = ("number","submittedAt","acceptedAt","deadline","checked","evidence")
        note = {k:receipt.get(k) for k in keys}
        require(note["evidence"] is None or isinstance(note["evidence"], str),
                "invalid_evidence")
        deadline = instant(note["deadline"])
        require(deadline == instant(record["body"].get("deadline")), "deadline_mismatch")
        submitted, accepted = instant(note["submittedAt"]), instant(note["acceptedAt"])
        require(submitted <= accepted, "time_order")
        if note["checked"]:
            require(isinstance(note["evidence"], str) and note["evidence"].strip(),
                    "evidence_required")
        note.update(registeredAt=self.now, registeredBy=self.actor, verified=False,
                    lateMinutes=max(0, (accepted-deadline)/timedelta(minutes=1)))
        record.update(state="frozen" if note["checked"] else "pending", receipt=note)
        record["events"].append(dict(kind="receipt", receipt=note))

    def event(self, record, event):
        require(isinstance(event, dict) and text(event.get("kind"), 64)
                and isinstance(event.get("note"), str) and event["note"].strip(),
                "invalid_event")
        kind = event["kind"]
        if kind == "returned":
            require(record["state"] == "pending", "not_pending", 409)
            record.update(state="draft", receipt=None)
            record["body"]["approval"] = False
            record.pop("approvedBy", None)
            record.pop("approvedAt", None)
        else:
            require(record["state"] == "frozen", "receipt_required", 409)
            require(kind not in ("receipt","approval","verified"), "invalid_event")
        record["events"].append(dict(kind=kind, note=event["note"],
                                     actor=self.actor, at=self.now))
