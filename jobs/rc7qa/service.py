"""D6 independent service acceptance. Host identities and all data are synthetic."""
import base64
import hashlib
import http.client
import json
import os
from pathlib import Path
import sys
import tempfile
import threading
import unittest
from contextlib import nullcontext
from types import SimpleNamespace
from decimal import Decimal
from uuid import uuid4
from wsgiref.simple_server import make_server, WSGIRequestHandler

if os.getenv("RUNNER_ENVIRONMENT") != "github-hosted":
    raise SystemExit("GitHub hosted only")
sys.dont_write_bytecode = True
root = Path(sys.argv.pop(1)).resolve()
if root.name == "bid" and (root.parent / "manifest.json").exists():
    root = root.parent
manifest = json.loads((root / "manifest.json").read_bytes())
if manifest["commit"] != "f568a64e0e5f42eda0243963552fefbafeea9e44":
    raise SystemExit("wrong RC7 commit")
package = root / "bid"
files = {p.relative_to(package).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
         for p in package.rglob("*") if p.is_file() and "__pycache__" not in p.parts}
if files != manifest["files"] or not files:
    raise SystemExit("unexpected service contents")
sys.path[:0] = [str(root), str(root / "deps")]
from bid.http_app import make_app
from bid.service import BidService
from bid.store import Store
from bid.center import mount_center, project_applications


class Quiet(WSGIRequestHandler):
    def log_message(self, *args):
        pass


def request(**kw):
    return dict(requestId=uuid4().hex, **kw)


pack = dict(pack="QX-73", edition=1)
deadline = "2094-04-11T14:00:00+08:00"
profile = dict(name="合成甲", records=[dict(name="计量校准证书", date="2095-01-01")])
lines = [dict(line="校准", unit="次", qty="2", price="31.29"),
         dict(line="巡检", unit="次", qty="1", price="37.42")]
body = dict(title="北岸仪器校准", origin="https://qa.invalid/qx", eligibility="符合",
            proof="甲档案第九项", qualification="计量校准证书", qual="资格后审",
            document="QX73原件", terms="校准后交报告", checkedChanges=True,
            deadline=deadline, opening="2094-04-11T15:00:00+08:00",
            bondRule="无需提供", channel="电子", sign="单位签章", unlock="限时解密",
            destination="合成接收端", materials="清单及证明", response="交付校准报告",
            reviewed=True, annex="齐全", lines=lines, limit="100.00",
            priceChecked=True, profileVersion=1)
receipt = dict(number="QA-783", submittedAt="2094-04-11T13:59:00+08:00",
               acceptedAt="2094-04-11T14:08:00+08:00", deadline=deadline,
               checked=True, evidence="合成回执第3页")


class Business(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.db = Path(temp.name) / "state.sqlite"
        self.scope = dict(tenant="A", company="C", user="u1", roles=["admin"],
                          version=1, project="q")
        self.members = {"u1", "u2", "u3"}
        self.feeds = {"甲站": [], "乙站": []}
        self.before_member = None
        self.start()
        self.addCleanup(self.stop)

    def member(self, scope, uid):
        if self.before_member:
            self.before_member(uid)
        return (scope["tenant"], scope["company"], scope["project"]) == ("A","C","q") and uid in self.members

    def source(self, site):
        def fetch(scope, query):
            for item in self.feeds[site]:
                if isinstance(item, Exception):
                    raise item
                yield item.copy()
        return fetch

    def start(self, app=None):
        self.enterprise = app is not None
        if app is None:
            service = BidService(Store(str(self.db)), lambda ctx: self.scope.copy(),
                                 sources={site:self.source(site) for site in self.feeds},
                                 member=self.member)
            app = make_app(service, lambda env: "qa")
        self.server = make_server("127.0.0.1", 0, app, handler_class=Quiet)
        self.server.base_environ["bid.origin"] = f"http://127.0.0.1:{self.server.server_port}"
        self.thread = threading.Thread(target=self.server.serve_forever, args=(0.02,), daemon=True)
        self.thread.start()

    def stop(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()

    def call(self, action, data=None, status=200, origin=None):
        conn = http.client.HTTPConnection("127.0.0.1", self.server.server_port, timeout=12)
        try:
            headers = {"Content-Type": "application/json",
                       "Origin": origin or f"http://127.0.0.1:{self.server.server_port}"}
            if self.enterprise:
                headers["Authorization"] = "Bearer synthetic-member"
            prefix = "" if self.enterprise else "/customer/center"
            conn.request("POST", prefix + "/api/bid/" + action,
                         json.dumps(data or {}).encode(), headers)
            resp = conn.getresponse()
            result = json.loads(resp.read())
            self.assertEqual(resp.status, status, (action, result.get("code"), result.get("error")))
            self.assertIn("no-store", resp.getheader("Cache-Control"))
            return result
        finally:
            conn.close()

    def seed(self, draft=body):
        self.call("profile.save", request(rev=0, body=profile))
        return self.call("save", request(**pack, rev=0, body=draft))

    def test_outline(self):
        draft=dict(body,response=body['terms']+'\n响应措施：\n证明：'+body['materials'])
        self.seed(draft)
        self.call("save",request(**pack,rev=1,body=dict(draft,approval=True)),400)
        self.assertFalse(self.call('get',pack)['body'].get('approval'))

    def approve(self):
        self.seed()
        return self.call("save", request(**pack, rev=1, body=dict(body, approval=True)))

    def read(self, raw):
        return self.call("readFile", dict(filename="QA-北岸.txt",
                                         base64=base64.b64encode(raw).decode()))

    def test_blackbox_06_unseen_file(self):
        raw = ("北岸仪器校准采购项目\n投标截止时间：2094年4月11日14时00分\n"
               "最高投标限价：73861.29元\f补遗\n投标截止时间：2094年4月12日16时30分").encode()
        result = self.read(raw)
        self.assertEqual(result["sha256"], hashlib.sha256(raw).hexdigest())
        rows = result["findings"]
        self.assertEqual({(r["page"], r["value"]) for r in rows if r["kind"] == "deadline"},
                         {(1, "2094-04-11T14:00"), (2, "2094-04-12T16:30")})
        self.assertTrue(any(r["kind"] == "limit" and Decimal(r["value"]) == Decimal("73861.29")
                            and "73861" in r["excerpt"] for r in rows))
        self.assertTrue(any("多个值" in w for w in result["warnings"]))
        empty = self.read("北岸补充说明：本页只列联系事项，具体日期以新通知为准。".encode())
        self.assertFalse(any(r["kind"] in ("deadline","limit") for r in empty["findings"]))

    def test_security_14_15_same_name_subject_product_and_grant(self):
        # Exercise the shipped Center resolver. Only external host services are fixtures.
        self.stop()
        catalog = {"C-app":dict(org="C",product="bid"),
                   "D-app":dict(org="D",product="bid"),
                   "C-other":dict(org="C",product="other")}
        rows = dict(applications=[dict(subject=k,name="同名应用",product="bid") for k in catalog])
        binding = dict(self.scope, subject="C-app", active=True, revision=8)
        actor = dict(org="C",id="u1",initial=False)
        route = dict(org="C",member="u1",subject="C-app",product="bid",project="q",feature="bid",revision=8)
        effective = dict(subject="C-app")
        host = SimpleNamespace(tx=nullcontext, db=SimpleNamespace(
            execute=lambda sql: SimpleNamespace(fetchone=lambda:("0",))))
        accounts = SimpleNamespace(digest=lambda b:b, current=lambda c,token:
                                   actor if token == b"synthetic-member" else None)
        services = SimpleNamespace(application_catalog=lambda db:catalog,
            execute=lambda c,u,op:effective if op == dict(action="service_application",
                                                          subject=binding["subject"]) else {})
        authority = SimpleNamespace(enterprise_application_mount=lambda *args:route.copy())
        app = mount_center(center=None, enterprise=lambda:(host,accounts,services,authority),
            resolve_binding=lambda channel,uid,org:binding.copy(), database=str(self.db))
        self.start(app)
        projected = project_applications(services,host.db,"C",rows)["applications"]
        self.assertEqual([(x["subject"],x.get("product")) for x in projected],
                         [("C-app","bid"),("C-other",None)])
        self.assertEqual(self.call("context")["company"],"C")
        self.seed()
        for target,key,bad in [(binding,"active",False),(binding,"subject","D-app"),
                               (binding,"subject","C-other"),(route,"revision",7),
                               (route,"product","other"),(route,"subject","D-app"),
                               (effective,"subject","C-other"),(actor,"initial",True)]:
            old = target[key]
            with self.subTest(key=key,value=bad):
                target[key]=bad
                try:
                    self.call("get",pack,403)
                finally:
                    target[key]=old
        actor["org"]="D"
        binding.update(company="D",subject="D-app")
        route.update(org="D",subject="D-app")
        effective.update(subject="D-app")
        self.assertEqual(self.call("context")["company"],"D")
        self.assertEqual(self.call("list")["items"],[])
        self.call("profile.save",request(rev=0,body=profile))
        self.call("save",request(**pack,rev=0,body={"title":"乙主体专属"}))
        actor["org"]="C"
        binding.update(company="C",subject="C-app")
        route.update(org="C",subject="C-app")
        effective.update(subject="C-app")
        self.assertEqual(self.call("get",pack)["body"]["title"],body["title"])

    def test_blackbox_03_04_mirrors_amendment_history_and_restart(self):
        self.call("profile.save",request(rev=0,body=dict(profile,site="全部",keywords="北岸")))
        original = dict(title="北岸采购",issuer="合成采购人",code="Q-7",lot="A",
                        date="2026-01-01",url="https://a.invalid/1")
        amendment = dict(original,title="北岸采购补遗",date="2026-01-02",
                         revision="V2",url="https://a.invalid/2")
        self.feeds["甲站"]=[amendment,original,dict(original,lot="B",url="https://a.invalid/3")]
        self.feeds["乙站"]=[dict(original,url="https://b.invalid/1"),
                            dict(amendment,url="https://b.invalid/2")]
        initial=self.call("watch")
        self.assertEqual((initial["newCount"],initial["unread"],len(initial["items"])),(3,3,2))
        item,=[v for v in initial["items"] if v["lot"]=="A"]
        self.assertEqual([v["kind"] for v in item["history"]],["补遗","新公告"])
        self.assertEqual({o["url"] for o in item["origins"]},
                         {"https://a.invalid/2","https://b.invalid/2"})
        self.assertEqual(self.call("watch")["newCount"],0)
        self.assertEqual(self.call("ack",dict(id=item["id"]))["unread"],2)
        self.stop()
        self.start()
        self.assertEqual(self.call("ack",dict(id=item["id"]))["unread"],2)
        self.scope["user"]="u2"
        self.assertEqual(self.call("inbox")["items"],[])
        self.call("ack",dict(id=item["id"]),400)
        self.scope["user"]="u1"
        self.assertEqual(self.call("inbox")["unread"],2)

    def test_boundary_03_feed_partial_failure_and_recovery(self):
        search=dict(query="合成",site="甲站")
        notice=dict(title="合成设备采购",issuer="样本",code="K",url="https://a.invalid/k")
        self.feeds["甲站"]=[notice]
        good=self.call("search",search)
        self.assertEqual(good["newCount"],1)
        self.feeds["甲站"]=[dict(notice,title="延期",revision="v2"),OSError("synthetic-only-error")]
        failed=self.call("search",search)
        self.assertEqual(failed["unavailable"],["甲站"])
        self.assertEqual(failed["items"],good["items"])
        self.assertEqual(failed["newCount"],0)
        self.assertTrue(failed["statuses"][0]["error"])
        self.assertEqual(failed["statuses"][0]["lastSuccess"],good["statuses"][0]["lastSuccess"])
        self.assertNotIn("synthetic-only-error",json.dumps(self.call("inbox")))
        self.feeds["甲站"].pop()
        self.assertEqual(self.call("search",search)["newCount"],1)
        self.assertEqual(self.call("search",search)["newCount"],0)
        self.call("search",dict(query="合成",site="未授权站"),400)

    def test_end_to_end_08_same_package_assignment_revision_and_review(self):
        self.seed()
        other=dict(pack="QX-74",edition=1)
        self.call("save",request(**other,rev=0,body=dict(title="另包")))
        op=request(**pack,assignee="u2",chapter="设备校准",due=deadline)
        task=self.call("task.create",op)
        self.assertEqual(task,self.call("task.create",dict(op,requestId=uuid4().hex)))
        self.call("task.create",dict(op,chapter="其他章节"),409)
        self.assertEqual(self.call("task.list",other)["items"],[])
        self.assertEqual(len(self.call("task.list",pack)["items"]),1)
        self.scope.update(user="u3",roles=["edit"])
        self.assertEqual(self.call("task.list",pack)["items"],[])
        self.call("task.claim",request(**pack,id=task["id"],rev=1),403)
        self.scope.update(user="u2")
        self.call("task.claim",request(**other,id=task["id"],rev=1),404)
        for index,(action,state,user) in enumerate([
                ("claim","claimed","u2"),("submit","submitted","u2"),
                ("return","returned","u1"),("claim","claimed","u2"),
                ("submit","submitted","u2"),("confirm","confirmed","u1")],1):
            self.scope.update(user=user,roles=["edit" if user=="u2" else "admin"])
            if action=="return":
                self.call("save",request(**pack,rev=1,body=dict(body,terms="补遗后校准")))
            move=request(**pack,id=task["id"],rev=index)
            task=self.call("task."+action,move)
            self.assertEqual((task["state"],task["rev"]),(state,index+1))
            self.assertEqual(task,self.call("task."+action,move))
            self.assertEqual(task["bidRev"],1 if index<5 else 2)
            if action=="submit":
                self.call("task.confirm",request(**pack,id=task["id"],rev=index+1),403)
        self.stop()
        self.start()
        self.assertEqual(self.call("task.list",pack)["items"],[task])
        current=self.call("get",pack)
        self.assertFalse(current["body"].get("approval"))
        self.assertIsNone(current["receipt"])

    def test_security_08_15_revoke_before_commit_and_replay(self):
        self.seed()
        op=request(**pack,assignee="u2",chapter="响应材料",due=deadline)
        self.call("task.create",dict(op,assignee="stranger"),403)
        self.call("task.create",dict(op,chapter="总价100元"),400)
        seen=[]
        def revoke(uid):
            if uid=="u2":
                seen.append(uid)
                if len(seen)==2:
                    self.members.remove(uid)
        self.before_member=revoke
        self.call("task.create",op,403)
        self.assertEqual(seen,["u2","u2"])
        self.assertEqual(self.call("task.list",pack)["items"],[])
        self.before_member=None
        self.members.add("u2")
        assigned=self.call("task.create",op)
        self.scope.update(user="u2",roles=["edit"])
        claim=request(**pack,id=assigned["id"],rev=1)
        self.call("task.claim",claim)
        self.call("task.claim",dict(claim,requestId=uuid4().hex),409)
        self.members.remove("u2")
        self.call("task.claim",claim,403)
        self.call("task.list",pack,403)
        self.scope.update(user="u1",roles=["admin"])
        self.assertEqual(self.call("task.list",pack)["items"][0]["rev"],2)

    def test_blackbox_07_switch_company_and_reopen(self):
        self.seed()
        self.scope.update(company="other")
        self.assertEqual(self.call("profile.get")["body"], {})
        self.assertEqual(self.call("list")["items"], [])
        self.call("save", request(**pack, rev=0, body={"title":"另一公司"}))
        self.scope.update(company="C")
        self.stop()
        self.start()
        self.assertEqual(self.call("get", pack)["body"]["title"], body["title"])
        self.assertEqual(self.call("profile.get")["body"], profile)

    def test_boundary_10_rounding_and_limit(self):
        self.seed()
        self.assertEqual(self.call("check", dict(pack, rev=1)), {"issues":[], "total":"100.00"})
        for rev, rows, expected in [(1, [lines[0],dict(lines[1],price="37.43")], "100.01"),
                                    (2, [dict(lines[0],qty="0.001",price="0.01")], "0.00")]:
            with self.subTest(total=expected):
                self.call("save", request(**pack, rev=rev, body=dict(body,lines=rows)))
                checked = self.call("check", dict(pack,rev=rev+1))
                self.assertEqual(checked["total"], expected)
                self.assertIn(5, [x["step"] for x in checked["issues"]])

    def test_boundary_08_replay_stale_edit(self):
        op = request(**pack, rev=0, body={"title":"原稿"})
        first = self.call("save", op)
        self.assertEqual(first,self.call("save",op))
        self.assertEqual(self.call("save", dict(op,body={"title":"改写"}),409)["code"],"request_reused")
        self.assertEqual(self.call("save", dict(op,requestId="late"),409)["code"],"conflict")
        self.assertEqual(self.call("history",pack)["items"],[first])

    def test_security_15_tenant_project_and_revocation(self):
        self.seed()
        self.call("get",dict(pack,tenant="A"),403)
        self.call("get",pack,403,origin="https://other.invalid")
        for key in ("tenant","company","project"):
            old = self.scope[key]
            self.scope[key] = "other"
            with self.subTest(scope=key):
                self.call("get",pack,404)
                self.assertEqual(self.call("history",pack)["items"],[])
                self.assertEqual(self.call("profile.get")["body"],{})
            self.scope[key] = old
        self.scope.update(version=2, roles=["read"])
        self.call("get",pack,403)
        self.call("export",dict(pack,rev=1),403)
        self.assertEqual(self.call("list")["items"],[])
        self.scope.update(version=3,roles=[])
        self.call("list",status=403)

    def test_security_12_approval_and_profile_change(self):
        self.seed()
        op = request(**pack, rev=1, body=dict(body, approval=True))
        self.scope.update(roles=["edit","quote"])
        self.call("save",op,403)
        self.scope.update(roles=["admin"])
        self.call("save",op)
        self.call("profile.save",request(rev=1,body=dict(profile,name="新档案")))
        self.assertEqual(self.call("receipt",request(**pack,rev=2,receipt=receipt),409)["code"],
                         "profile_changed")
        self.assertIsNone(self.call("get",pack)["receipt"])

    def test_boundary_05_no_proof_cannot_approve(self):
        unknown = dict(body,qualification="特种测量执业证书",proof="未找到证明")
        self.seed(unknown)
        result = self.call("assess", dict(body=unknown))
        self.assertTrue(all(i["status"]!="匹配" for i in result["items"]))
        self.call("save", request(**pack,rev=1,body=dict(unknown,approval=True)),400)

    def test_end_to_end_12_return_and_reapproval(self):
        self.approve()
        pending = self.call("receipt",request(**pack,rev=2,receipt=dict(receipt,checked=False)))
        self.assertEqual(pending["state"],"pending")
        self.call("save",request(**pack,rev=3,body=body),409)
        event = dict(kind="returned", note="退回重审")
        draft = self.call("event",request(**pack,rev=3,event=event))
        self.assertFalse(draft["body"]["approval"])
        self.assertEqual(draft["events"][0]["receipt"]["number"],receipt["number"])
        self.call("receipt",request(**pack,rev=4,receipt=receipt),409)
        self.call("save",request(**pack,rev=4,body=dict(body,approval=True)))
        result=self.call("receipt",request(**pack,rev=5,receipt=receipt))
        self.assertEqual(result["state"],"frozen")

    def test_end_to_end_13_receipt_and_revision(self):
        self.approve()
        self.call("receipt",request(**pack,rev=2,receipt=dict(receipt,evidence="")),400)
        op=request(**pack,rev=2,receipt=receipt)
        original=self.call("receipt",op)
        self.assertEqual(original["state"],"frozen")
        self.assertFalse(original["receipt"]["verified"])
        self.assertEqual(original["receipt"]["lateMinutes"],8)
        self.assertEqual(original,self.call("receipt",op))
        self.call("save",request(**pack,rev=3,body=body),409)
        for fresh,edition in [(False,2),(False,2),(True,3)]:
            draft=self.call("revise",request(**pack,rev=3,fresh=fresh))
            self.assertEqual(draft["edition"],edition)
            self.assertFalse(draft["body"]["approval"])
            self.assertIsNone(draft["receipt"])
        self.call("profile.save",request(rev=1,body=dict(profile,name="后续档案")))
        self.stop()
        self.start()
        self.assertEqual(self.call("get",pack),original)


if __name__ == "__main__":
    unittest.main(verbosity=2)
