"""Package-scoped assignments. No bid payload, quote, message or delivery side effects.

member(scope, user_id) must check current membership in the authorized company
and project. check() re-resolves the caller's grant and raises on revocation.
Both callbacks must be read-only. A submitted task references an immutable bid
revision for review; task confirmation never approves or submits the bid.
"""
from contextlib import closing
from datetime import datetime, timezone
from hashlib import sha256
import json
import re
import sqlite3
import unicodedata
from uuid import uuid4

from .store import StoreError, encode, instant, number, require, text


_SCHEMA = """
CREATE TABLE IF NOT EXISTS bid_task_history (
    space BLOB NOT NULL, pack TEXT NOT NULL, edition INTEGER NOT NULL,
    task_id TEXT NOT NULL, rev INTEGER NOT NULL, record BLOB NOT NULL,
    actor TEXT NOT NULL, action TEXT NOT NULL, grant_version TEXT NOT NULL,
    PRIMARY KEY(space,pack,edition,task_id,rev)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS bid_task_requests (
    space BLOB NOT NULL, actor TEXT NOT NULL, request_hash BLOB NOT NULL,
    digest BLOB NOT NULL, task_id TEXT NOT NULL,
    PRIMARY KEY(space,actor,request_hash)
) WITHOUT ROWID;
"""

_MOVES = {
    "task.claim": (("assigned", "returned"), "claimed", "edit"),
    "task.submit": (("claimed",), "submitted", "edit"),
    "task.return": (("submitted",), "returned", "submit"),
    "task.confirm": (("submitted",), "confirmed", "submit"),
}


def _chapter(value):
    require(text(value, 100), "invalid_chapter")
    name = " ".join(unicodedata.normalize("NFKC", value).split())
    # This is a chapter label only. No response text, amounts or attachments.
    require(not re.search(r"[¥$€£]|\d\s*(?:元|万元|亿元|CNY|RMB)|"
                          r"(?:报价|单价|总价|金额)\s*[:=]?\s*\d", name, re.I),
            "invalid_chapter")
    return name


def _allowed(roles, actor, task, action):
    if action == "task.create":
        return "edit" in roles or "admin" in roles
    role = _MOVES[action][2]
    return ((role in roles or "admin" in roles)
            and (role != "edit" or task["assignee"] == actor))


def _present(task, roles, actor):
    return dict(task, actions=[action for action, (states, _, _) in _MOVES.items()
                               if task["state"] in states and _allowed(roles, actor, task, action)])


def _latest(db, key, task_id=None):
    rows = db.execute(
        "SELECT h.record FROM bid_task_history h JOIN ("
        "SELECT task_id,max(rev) rev FROM bid_task_history "
        "WHERE space=? AND pack=? AND edition=? AND (? IS NULL OR task_id=?) "
        "GROUP BY task_id) USING(task_id,rev) WHERE space=? AND pack=? AND edition=?",
        (*key, task_id, task_id, *key))
    return (json.loads(row[0]) for row in rows)


class Collaboration:
    def __init__(self, store, member):
        self.store = store
        self.member = member
        with closing(store._connect()) as db:
            db.executescript(_SCHEMA)

    def dispatch(self, scope, action, data, check):
        require(isinstance(scope, dict) and all(text(scope.get(k)) for k in
                ("tenant", "company", "project", "user")) and
                (number(scope.get("version")) or text(scope.get("version"))) and
                isinstance(scope.get("roles"), list) and all(text(r) for r in scope["roles"])
                and callable(check) and callable(self.member), "forbidden", 403)
        roles, actor = set(scope["roles"]), scope["user"]
        require(roles & {"edit", "submit", "read", "quote", "admin"}, "forbidden", 403)
        require(isinstance(data, dict) and action in ("task.list", "task.create", *_MOVES),
                "invalid_request")
        pack, edition = data.get("pack"), data.get("edition")
        require(text(pack, empty=True) and number(edition) and edition, "invalid_package")
        key = (encode([scope[k] for k in ("tenant", "company", "project")]), pack, edition)
        fields = {"pack", "edition"}
        write = action != "task.list"
        if write:
            fields.add("requestId")
            require(text(data.get("requestId")), "request_id_required")
            if action == "task.create":
                fields.update(("chapter", "assignee", "due"))
                require(text(data.get("assignee")) and text(data.get("due"), 64),
                        "invalid_assignment")
            else:
                fields.update(("id", "rev"))
                require(text(data.get("id"), 32) and number(data.get("rev")), "invalid_task")
        require(set(data) == fields, "invalid_request")

        def authorize():
            require(check() is not False and self.member(scope, actor) is True, "forbidden", 403)
            if action == "task.create":
                require(_allowed(roles, actor, None, action), "forbidden", 403)
                require(self.member(scope, data["assignee"]) is True, "invalid_assignee", 403)

        authorize()
        try:
            with closing(self.store._connect()) as db:
                db.execute("BEGIN IMMEDIATE" if write else "BEGIN")
                # Read only the revision, never the bid's content or prices.
                bid_rev = db.execute(
                    "SELECT max(rev) FROM bid_history WHERE space=? AND pack=? AND edition=?",
                    key).fetchone()[0]
                require(bid_rev, "not_found", 404)
                if write:
                    result = self._write(db, key, actor, roles, scope["version"],
                                         action, data, bid_rev)
                else:
                    items = [_present(t, roles, actor) for t in _latest(db, key)
                             if roles & {"admin", "submit"} or actor in (t["creator"], t["assignee"])]
                    items.sort(key=lambda t: (t["state"] == "confirmed", t["due"], t["id"]))
                    result = {"items": items}
                authorize()
                db.commit()
                return result
        except StoreError as exc:
            if exc.current is not None:
                authorize()
            raise
        except sqlite3.OperationalError as exc:
            raise StoreError("storage_unavailable", 503) from exc

    @staticmethod
    def _write(db, key, actor, roles, version, action, data, bid_rev):
        request = (key[0], actor, sha256(encode(data["requestId"])).digest())
        digest = sha256(encode([action, data])).digest()
        old = db.execute(
            "SELECT digest,task_id FROM bid_task_requests WHERE space=? AND actor=? "
            "AND request_hash=?", request).fetchone()
        if old:
            require(old[0] == digest, "request_reused", 409)
            current = next(_latest(db, key, old[1]), None)
            require(current, "not_found", 404)
            require(_allowed(roles, actor, current, action), "forbidden", 403)
            return _present(current, roles, actor)

        now = datetime.now(timezone.utc).isoformat()
        persist = True
        if action == "task.create":
            chapter = _chapter(data["chapter"])
            due = instant(data["due"]).astimezone(timezone.utc).isoformat()
            for task in _latest(db, key):
                if (task["state"] != "confirmed" and task["chapter"] == chapter
                        and task["assignee"] == data["assignee"]):
                    if task["creator"] != actor and not roles & {"admin", "submit"}:
                        raise StoreError("already_assigned", 409)
                    if task["due"] != due:
                        raise StoreError("conflict", 409, _present(task, roles, actor))
                    persist = False
                    break
            else:
                task = dict(id=uuid4().hex, pack=key[1], edition=key[2], rev=1,
                            chapter=chapter, assignee=data["assignee"], creator=actor,
                            due=due, state="assigned", updated=now, bidRev=bid_rev)
        else:
            task = next(_latest(db, key, data["id"]), None)
            require(task, "not_found", 404)
            require(_allowed(roles, actor, task, action), "forbidden", 403)
            states, target, _ = _MOVES[action]
            if task["rev"] != data["rev"] or task["state"] not in states:
                raise StoreError("conflict", 409, _present(task, roles, actor))
            if action == "task.submit":
                task["bidRev"] = bid_rev
            task.update(rev=task["rev"] + 1, state=target, updated=now)
        if persist:
            db.execute("INSERT INTO bid_task_history VALUES(?,?,?,?,?,?,?,?,?)",
                       (*key, task["id"], task["rev"], encode(task), actor, action, str(version)))
        db.execute("INSERT INTO bid_task_requests VALUES(?,?,?,?,?)",
                   (*request, digest, task["id"]))
        return _present(task, roles, actor)
