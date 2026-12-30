"""D6 RC7 browser-only acceptance with a synthetic authenticated host."""
import hashlib, json, os, sys, threading, tempfile, traceback
from pathlib import Path
from wsgiref.simple_server import make_server, WSGIRequestHandler
from playwright.sync_api import sync_playwright, expect

assert os.environ["RUNNER_ENVIRONMENT"] == "github-hosted"
root=Path(os.environ["RUNNER_TEMP"])/"bid-service"
manifest=json.loads((root/"manifest.json").read_text())
assert manifest["commit"]=="f568a64e0e5f42eda0243963552fefbafeea9e44"
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert manifest["files"]=={p.relative_to(root/"bid").as_posix():sha(p) for p in (root/"bid").rglob("*") if p.is_file()}
sys.path.insert(0,str(root))
from bid import BidService, Store, make_app

out=Path("proof")
out.mkdir(exist_ok=True)
pdf=Path("notice.pdf")
expected="58919ef3f0f8a1ad68bf9eaca87184572846b7996b7085f7df7b9ff322083f4f"
audit=[]
fail=[]
trace=[]
def note(case,**facts):
    audit.append(dict(case=case,**facts))
    print(json.dumps(audit[-1],ensure_ascii=False),flush=True)
    (out/"results.json").write_text(json.dumps(audit,ensure_ascii=False,indent=2))

class Quiet(WSGIRequestHandler):
    def log_message(self,*args):pass

holder=dict(active=True)
scope=dict(tenant="synthetic",company="fixture",project="D6",user="internal",roles=["admin"],version=1)
host="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<style>body{margin:0}#view{height:100dvh}</style><div id="view"></div>
<script type="module">
import {withBid} from '/bid/host/entry.js'
const scope=Object.freeze({feature:'bid',project:'D6',version:'1'})
const view=document.querySelector('#view')
const instance=withBid({authorize:s=>s===scope})(view,scope,()=>false)
window.addEventListener('pagehide',()=>instance.dispose())
</script></html>"""
def app(env,start):
    path=env["PATH_INFO"]
    if path.startswith("/api/bid/"):
        env["bid.origin"]=origin
        def capture(status,headers):
            trace.append((path.split("/")[-1],int(status.split()[0])))
            return start(status,headers)
        return api(env,capture)
    files={"/bid/host/entry.js":"text/javascript","/bid/bid.js":"text/javascript","/bid/bid.css":"text/css"}
    if path=="/":
        data=host.encode()
        kind="text/html"
    elif path in files:
        data=(root/path[1:]).read_bytes()
        kind=files[path]
    else:
        start("404 Not Found",[])
        return [b""]
    start("200 OK",[("Content-Type",kind+"; charset=utf-8"),("Cache-Control","no-store")])
    return [data]

def open_page(width):
    p=browser.new_page(viewport={"width":width,"height":844 if width!=320 else 650},locale="zh-CN")
    p.set_default_timeout(9000)
    p.route("**/*",lambda r:r.continue_() if r.request.url.startswith(origin+"/") else r.abort())
    p.on("pageerror",lambda e:note("browser error",detail=str(e)[:150]))
    p.goto(origin+"/")
    expect(p.locator("nav button")).to_have_count(10)
    expect(p.locator("#app")).not_to_have_attribute("inert","")
    return p

def click(p,action,area=""):
    p.locator(area+'[data-act="'+action+'"]').click()
    expect(p.locator("#app")).not_to_have_attribute("inert","")
def snap(p,label):
    p.evaluate("document.fonts.ready")
    p.screenshot(path=str(out/(label+".png")))
def field(p,k):
    return p.locator('[data-k="'+k+'"]')
def step(p,i):
    click(p,"step:"+str(i),"nav ")
    expect(p.locator('nav .active')).to_have_count(1)
    expect(p.locator('nav .active')).to_have_attribute("data-act","step:"+str(i))
    expect(p.locator("h1")).to_have_text(titles[i])
    expect(p.locator("aside")).to_be_visible()
    assert p.locator("aside").bounding_box()["x"]>=0

titles="找标与时限 选择项目 资格与取件 研读文件 编制标书 核对报价 审标定稿 签章递交 开标评标 结果归档".split()
def history(width):
    assert pdf.is_file() and sha(pdf)==expected,"fixed government original unavailable"
    p=open_page(width)
    try:
        with p.expect_response(lambda r:r.url.endswith("/readFile"),timeout=180000) as pending:
            p.locator("#file").set_input_files(str(pdf))
        response=pending.value
        assert response.status==200,response.status
        data=response.json()
        assert data["pages"]==100 and data["sha256"]==expected
        expect(p.locator(".grid")).to_contain_text("100 页")
        ranks={k:sorted({f["page"] for f in data["findings"] if f["kind"]==k})
               for k in ["deadline","limit","qualification","attachment","decryption"]}
        note("real-PDF",width=width,sha256=data["sha256"],pages=data["pages"],evidencePages=ranks,
             warnings=len(data["warnings"]),message=p.locator("#msg").inner_text())
        vals=[str(x.get("value")) for x in data["findings"] if x["kind"]=="deadline" and x["page"]==6]
        note("deadline-page-six",values=vals)
        guards=[any('2024-10-30T14:00' in x.replace(" ","T") for x in vals)]
        for i in range(10):
            step(p,i)
            assert "仅供复盘" not in p.locator("#app").inner_text()
            snap(p,f"history-{width}-{i+1:02d}")
            if i==6:
                guards.append(p.locator('[data-act="approve"]').count()==0)
            if i==7:
                guards.append(p.locator('[data-act="receipt"], [data-act="pending"]').count()==0)
        note("ten-step",width=width,count=10,locked=p.locator("header small").inner_text().endswith("已截止") and "仅供复盘" not in p.locator("header").inner_text(),guards=guards)
        assert all(guards) and p.locator("header small").inner_text().endswith("已截止") and "仅供复盘" not in p.locator("header").inner_text(),"historical review is not locked"
    finally:
        p.close()

def ambiguous(conflict):
    p=open_page(390)
    try:
        raw="水务项目招标文件\\n招标人：独测公司\\n投标人须知\\n项目编号：TEST2026\\n"+"拟采购设备与维护。"*60
        if conflict: raw+="\\n投标截止时间：2094年04月11日14时00分\\n投标截止时间：2094年05月11日14时00分"
        with p.expect_response(lambda r:r.url.endswith("/readFile")) as req:
            p.locator("#file").set_input_files({"name":"dates.txt","mimeType":"text/plain","buffer":raw.replace("\\n","\n").encode()})
        assert req.value.status==200
        expect(p.locator("header")).to_contain_text("截止时间待核")
        step(p,3)
        assert not field(p,"deadline").input_value()
        for i in [6,7]:
            step(p,i)
            assert not p.locator('[data-act="approve"]:enabled,[data-act="receipt"]:enabled,[data-act="pending"]:enabled').count()
        note("ambiguous",conflict=conflict,success=True)
    finally:p.close()

def panels(w):
    p=open_page(w)
    try:
        for cmd,k,val in [('company','name','云端设备商'),('settings','keywords','校准采购')]:
            click(p,cmd,'aside ')
            box=p.locator('dialog')
            if cmd=='company':
                box.locator('[data-k=name]').fill('')
                click(p,'profile','dialog ')
                expect(box.locator('#notice')).to_contain_text('请填写公司名称')
                snap(p,'missing-name-'+str(w))
            box.locator('[data-k='+k+']').fill(val)
            click(p,'profile','dialog ')
            expect(p.locator('#msg')).to_have_text('资料已保存')
            p.reload()
            expect(p.locator('nav button')).to_have_count(10)
            click(p,cmd,'aside ')
            expect(box.locator('[data-k='+k+']')).to_have_value(val)
            snap(p,cmd+'-'+str(w))
            click(p,'close','dialog ')
        p.route('**/api/bid/list',lambda r:r.fulfill(status=500,json={'error':'ValueError: synthetic trace'}))
        click(p,'jobs','aside ')
        expect(p.locator('#msg')).to_contain_text('操作未完成')
        assert 'ValueError' not in p.locator('body').inner_text()
        snap(p,'error-'+str(w))
        note('panels-pass',width=w)
    finally:p.close()

def reopen():
    a=open_page(1366)
    step(a,1)
    for key,value in [("title","独立云验仪器巡检"),("lot","Q-92"),("origin","https://synth.invalid/q92")]:
        field(a,key).fill(value)
    step(a,3)
    field(a,"terms").fill("巡检后提交报告")
    click(a,"save","footer ")
    expect(a.locator("#msg")).to_have_text("草稿已保存")
    snap(a,"saved-desktop")
    a.close()
    b=open_page(390)
    click(b,"jobs","aside ")
    click(b,"open:0","dialog ")
    expect(field(b,"terms")).to_have_value("巡检后提交报告")
    expect(b.locator("h1")).to_have_text(titles[3])
    field(b,"terms").fill("巡检后提交报告及附件")
    click(b,"save","footer ")
    expect(b.locator("#msg")).to_have_text("草稿已保存")
    snap(b,"saved-mobile")
    b.close()
    a=open_page(1366)
    click(a,"jobs","aside ")
    click(a,"open:0","dialog ")
    expect(field(a,"terms")).to_have_value("巡检后提交报告及附件")
    note("desktop-mobile-desktop",success=True)
    snap(a,"resumed-desktop")
    holder["active"]=False
    try:
        with a.expect_response(lambda r:r.url.endswith("/list")) as req:
            a.locator('aside [data-act="jobs"]').click()
        assert req.value.status==403
        expect(a.locator("#view")).to_contain_text("授权已变化")
        assert a.locator("#app").count()==0
        snap(a,"revoked")
        note("revoke-on-next-request",status=403,viewRemoved=True)
    finally:
        holder["active"]=True
        a.close()

with tempfile.TemporaryDirectory() as td, sync_playwright() as pw:
    api=make_app(BidService(Store(str(Path(td)/"bid.sqlite")),lambda token:scope.copy() if holder["active"] else None),lambda env:"fixture")
    server=make_server("127.0.0.1",0,app,handler_class=Quiet)
    origin="http://127.0.0.1:"+str(server.server_port)
    thread=threading.Thread(target=server.serve_forever,daemon=True)
    thread.start()
    browser=pw.chromium.launch(channel="chrome",headless=True)
    for label,fn in [("desktop panels",lambda:panels(1366)),("mobile panels",lambda:panels(390)),("two-devices",reopen),("missing",lambda:ambiguous(False)),("conflict",lambda:ambiguous(True))]+[(str(w),lambda w=w:history(w)) for w in (1366,390,320)]:
        try:
            fn()
        except Exception as e:
            fail.append(label)
            note("failed",label=label,reason=str(e)[:260])
            traceback.print_exc(limit=4)
    browser.close()
    server.shutdown()
    thread.join()
    server.server_close()
    note("summary",failures=fail,requests=trace,pictures={p.name:sha(p) for p in out.glob("*.png")})
    assert not fail,fail
