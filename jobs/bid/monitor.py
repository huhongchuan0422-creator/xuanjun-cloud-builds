"""One authorized refresh at a time. Host authenticates each call and schedules it.

Use a persistent, server-owned SQLite path. No outbound notifications. Scope
versions are authorization inputs, not identities; revalidate at the host.
"""
import hashlib
import json
import re
import sqlite3
from contextlib import closing
from datetime import datetime, timezone
from email.utils import parsedate_to_datetime
from unicodedata import normalize
from urllib.parse import urlsplit


def _key(*parts):
    return hashlib.sha256(json.dumps(parts, separators=(",", ":")).encode()).hexdigest()


def _scope(scope):
    ids = [scope.get(k) for k in ("tenant", "company", "project", "user")]
    if not all(type(v) in (str, int) and str(v).strip() for v in ids):
        raise PermissionError("缺少已授权的企业、项目或用户身份。")
    return _key(*ids)


def _norm(value):
    return " ".join(normalize("NFKC", value).casefold().split())


def _now():
    return datetime.now(timezone.utc).isoformat(timespec="microseconds")


def _published(row):
    text = row["date"]
    try:
        try:
            stamp = datetime.fromisoformat(text)
        except ValueError:
            stamp = parsedate_to_datetime(text)
        if stamp.tzinfo is None:
            stamp = stamp.replace(tzinfo=timezone.utc)
        return stamp.timestamp()
    except (ValueError, TypeError, OverflowError, OSError, IndexError):
        return None


def _row(site, data):
    row = {"site": site}
    for k in ("title", "issuer", "code", "lot", "url", "date", "revision"):
        v = data.get(k)
        if v is not None and type(v) not in (str, int):
            raise ValueError("公告字段无效。")
        row[k] = str(v).strip() if v is not None else ""
        if len(row[k]) > 1000:
            raise ValueError("公告字段过长。")
    u = urlsplit(row["url"])
    if (not row["title"] or u.scheme != "https" or not u.hostname
            or u.username is not None or re.search(r"[\s\\\x00-\x1f]", row["url"])):
        raise ValueError("请检查公告名称和来源地址。")
    return row


def _identity(row):
    issuer, code, lot, title, revision = (
        _norm(row[k]) for k in ("issuer", "code", "lot", "title", "revision")
    )
    # Missing project identifiers are not inferred from a similar headline.
    pack = _key(issuer, code or row["url"], lot)
    text = title + " " + revision
    for kind, pattern in (
        ("撤销", r"撤销|撤回公告|取消招标|取消采购|终止公告|终止招标|招标终止|取消公告|采购终止|终止采购|废标公告"),
        ("延期", r"延期|延迟开标|推迟|顺延|延长投标"),
        ("补遗", r"补遗|补充公告|答疑|澄清"),
        ("变更", r"变更|更正|修正公告|修改公告|中止公告|暂停公告"),
    ):
        if re.search(pattern, text):
            break
    else:
        kind = "新公告"
    # Prefer the revision issued by the publisher. Undated original notices
    # mirrored by multiple sites share one alert, but retain every source.
    version = revision or ("" if kind == "新公告" else _key(title, row["date"]))
    return pack, _key(pack, kind, version), kind


class Monitor:
    def __init__(self, path, sources):
        self.path = path
        self.sources = dict(sources)
        if str(path) in ("", ":memory:"):
            raise ValueError("请提供持久化公告数据库路径。")
        with closing(self._connect()) as db:
            db.executescript("""
                CREATE TABLE IF NOT EXISTS bid_feed_run (
                    owner TEXT, query TEXT, site TEXT, lastAttempt TEXT,
                    lastSuccess TEXT, error TEXT, PRIMARY KEY(owner,query,site)
                );
                CREATE TABLE IF NOT EXISTS bid_feed_event (
                    owner TEXT, id TEXT, pack TEXT, kind TEXT, createdAt TEXT,
                    seenAt TEXT, PRIMARY KEY(owner,id)
                );
                CREATE INDEX IF NOT EXISTS bid_feed_pack ON bid_feed_event(owner,pack);
                CREATE TABLE IF NOT EXISTS bid_feed_origin (
                    owner TEXT, id TEXT, query TEXT, site TEXT, origin TEXT,
                    PRIMARY KEY(owner,id,query,site,origin)
                );
                CREATE INDEX IF NOT EXISTS bid_feed_query ON bid_feed_origin(owner,query,site);
            """)

    def _connect(self):
        db = sqlite3.connect(self.path, timeout=10)
        db.row_factory = sqlite3.Row
        return db

    @staticmethod
    def _unread(db, owner):
        return db.execute("SELECT count(*) FROM bid_feed_event WHERE owner=? AND seenAt IS NULL",
                          (owner,)).fetchone()[0]

    @staticmethod
    def _status(db, owner):
        rows = db.execute("""SELECT site, query, lastSuccess, lastAttempt, error
                             FROM bid_feed_run WHERE owner=? ORDER BY lastAttempt DESC""", (owner,))
        return [dict(row) for row in rows]

    @staticmethod
    def _events(db, owner, query=None, site=None):
        sql = """SELECT e.id,e.pack,e.kind,e.createdAt,e.seenAt,o.origin
                 FROM bid_feed_event e JOIN bid_feed_origin o
                 ON e.owner=o.owner AND e.id=o.id WHERE e.owner=?"""
        params = [owner]
        if query is not None:
            sql += " AND o.query=?"
            params.append(query)
        if site:
            sql += " AND o.site=?"
            params.append(site)
        sql += " ORDER BY e.rowid DESC, o.rowid"
        events = {}
        for r in db.execute(sql, params):
            item = json.loads(r["origin"])
            if r["id"] not in events:
                events[r["id"]] = dict(item, id=r["id"], kind=r["kind"], pack=r["pack"],
                                       createdAt=r["createdAt"], read=r["seenAt"] is not None,
                                       origins=[])
            origins = events[r["id"]]["origins"]
            if item not in origins:
                origins.append(item)
        return events.values()

    def refresh(self, scope, query, site=None):
        owner = _scope(scope)
        if not isinstance(query, str) or len(query.strip()) > 180:
            raise ValueError("搜索条件不超过 180 个字符。")
        query = query.strip()
        if site not in (None, "") and site not in self.sources:
            raise ValueError("未配置该公告来源。")
        selected = [site] if site else list(self.sources)
        failures, count = [], 0
        for name in selected:
            started = _now()
            rows = []
            try:
                for data in self.sources[name](scope, query):
                    if len(rows) >= 5000:
                        raise ValueError("公告过多，请缩小查询范围。")
                    rows.append(_row(name, data))
            except Exception:
                # Never store exception text, partial responses or credentials.
                failures.append(name)
                rows.clear()
            error = "来源暂不可用，保留上次公告。" if name in failures else ""
            with closing(self._connect()) as db, db:
                db.execute("BEGIN IMMEDIATE")
                changed = db.execute("""
                    INSERT INTO bid_feed_run VALUES (?,?,?,?,?,?)
                    ON CONFLICT(owner,query,site) DO UPDATE SET
                        lastAttempt=excluded.lastAttempt, error=excluded.error,
                        lastSuccess=coalesce(excluded.lastSuccess,bid_feed_run.lastSuccess)
                    WHERE excluded.lastAttempt >= bid_feed_run.lastAttempt
                """, (owner, query, name, started, None if error else _now(), error))
                if not changed.rowcount:
                    continue
                # Feeds often list the newest notice first. Process originals
                # before revisions if dates supply a defensible ordering.
                if all(_published(r) is not None for r in rows):
                    rows.sort(key=lambda r: (_published(r), _identity(r)[2] != "新公告"))
                for item in rows:
                    pack, uid, kind = _identity(item)
                    if kind == "新公告" and item["revision"] and db.execute(
                            "SELECT 1 FROM bid_feed_event WHERE owner=? AND pack=? AND id<>? LIMIT 1",
                            (owner, pack, uid)).fetchone():
                        kind = "变更"
                    count += db.execute("""INSERT OR IGNORE INTO bid_feed_event
                        VALUES (?,?,?,?,?,NULL)""", (owner, uid, pack, kind, _now())).rowcount
                    db.execute("""INSERT OR IGNORE INTO bid_feed_origin VALUES (?,?,?,?,?)""",
                               (owner, uid, query, name, json.dumps(item, ensure_ascii=False)))
        with closing(self._connect()) as db, db:
            db.execute("BEGIN")
            packs = {}
            for event in self._events(db, owner, query, site):
                pack = event["pack"]
                packs.setdefault(pack, []).append(event)
            items = []
            for history in packs.values():
                if all(_published(r) is not None for r in history):
                    history.sort(key=lambda r: (_published(r), r["kind"] != "新公告"), reverse=True)
                items.append(dict(history[0], history=history))
            return dict(items=items, unavailable=failures,
                        configured=bool(selected), newCount=count, unread=self._unread(db, owner),
                        statuses=[r for r in self._status(db, owner)
                                  if r["query"] == query and r["site"] in selected])

    def inbox(self, scope):
        owner = _scope(scope)
        with closing(self._connect()) as db, db:
            db.execute("BEGIN")
            return dict(items=list(self._events(db, owner)), unread=self._unread(db, owner),
                        statuses=self._status(db, owner))

    def ack(self, scope, notice_id):
        owner = _scope(scope)
        with closing(self._connect()) as db, db:
            changed = db.execute("""UPDATE bid_feed_event SET seenAt=coalesce(seenAt,?)
                                    WHERE owner=? AND id=?""", (_now(), owner, notice_id))
            if not changed.rowcount:
                raise ValueError("公告不存在或无权访问。")
            return dict(id=notice_id, read=True, unread=self._unread(db, owner))
