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
if manifest["commit"] != "249a15b6024c23c5e6317385d899093f2a61c6a1":
    raise SystemExit("wrong RC2 commit")
package = root / "bid"
files = {p.relative_to(package).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
         for p in package.rglob("*") if p.is_file() and "__pycache__" not in p.parts}
if files != manifest["files"] or len(files) != 19:
    raise SystemExit("unexpected service contents")
sys.path[:0] = [str(root), str(root / "deps")]
from bid.http_app import make_app
from bid.service import BidService
from bid.store import Store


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
        self.start()
        self.addCleanup(self.stop)

    def start(self):
        service = BidService(Store(str(self.db)), lambda ctx: self.scope.copy())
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
            conn.request("POST", "/customer/center/api/bid/" + action,
                         json.dumps(data or {}).encode(),
                         {"Content-Type": "application/json",
                          "Origin": origin or f"http://127.0.0.1:{self.server.server_port}"})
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

