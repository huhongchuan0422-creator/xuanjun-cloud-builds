import io, sys, json, zipfile, tempfile, hashlib, sqlite3, threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from http.client import HTTPConnection
from types import SimpleNamespace as NS
from pathlib import Path

tmp=tempfile.TemporaryDirectory()
root=Path(tmp.name)
sha=lambda b: hashlib.sha256(b).hexdigest()
with zipfile.ZipFile(sys.argv[1]) as outer:
    name,=[n for n in outer.namelist() if n.endswith('bid-center-rc7.zip')]
    raw=outer.read(name)
assert len(raw)==65712 and sha(raw)=='fe61fe4d95d6416607b3db12806998d9848e54ca337a1b07cec5270962778729'
with zipfile.ZipFile(io.BytesIO(raw)) as z:
    m=json.loads(z.read('manifest.json'))
    files={'bid/'+k:v for k,v in m['files'].items()}
    files.update(m['integration'])
    for path,digest in files.items():
        assert (root/path).resolve().is_relative_to(root) and sha(z.read(path))==digest
        z.extract(path,root)
print('PIN',sha(raw),len(raw),len(files))
sys.path.insert(0,str(root))
from bid_center import bind
from bid_provider import BidDirectory

state=NS(member=True,login=True,allowed=True,paid=True)
def check(value):
    if not value: raise PermissionError
class Center:
    def __init__(self):
        self.db=sqlite3.connect(':memory:')
        self.db.executescript("create table settings(k,v);insert into settings values('maintenance','0');")
    def tx(self):return self.db
    def _account_session(self,t,c,w):
        check(state.login and (t,c,w)==('demo','csrf','workspace'))
        return 'reader'
    def project(self,*args):
        p=dict(tenant='tenant',customer='org',id='project')
        return dict(p,revision=1,authority_ref='ref'),'VIEWER',dict(p,contract_ref='ref',verified_entity=True)
def current(c,b):
    check(state.login and b==b'demo')
    return dict(id='reader',org='org',initial=False)
catalog={'s':dict(org='org',product='bid'),'o':dict(org='org',product='other'),'x':dict(org='else',product='bid')}
def rows(ch,user,org):
    return [dict(tenant='tenant',company='org',project='project',version=1,revision=1,user='reader',product='bid',active=state.allowed,channel=ch,subject='s' if ch=='enterprise' else 'bid',roles=['read'])]
directory=BidDirectory(rows,lambda *a:state.member)
original=lambda o,u,s,p: directory.route(o,u,s,p) if p=='bid' else 'unchanged'
providers=NS(enterprise_application_mount=original)
services=NS(application_catalog=lambda db:catalog,execute=lambda c,m,r:dict(subject='s'))
accounts=NS(current=current,digest=lambda b:b)
workspace=NS(customer_scope=lambda *a:lambda u:[NS(project='project',tenant='tenant',revision=1)],purchased=lambda *a:[dict(key='bid')] if state.paid else [])
ap='/customer/center/api/enterprise'
class Base(BaseHTTPRequestHandler):
    protocol_version='HTTP/1.1'
    def log_message(self,*a):pass
    def reply(self,status,value):
        body=value if isinstance(value,bytes) else json.dumps(value).encode()
        self.send_response(status)
        self.send_header('Content-Length',str(len(body)))
        self.end_headers()
        self.wfile.write(body)
    def do_POST(self):self.execute()
    def execute(self):
        self.rfile.read(int(self.headers['Content-Length']))
        self.reply(200,dict(applications=[dict(subject=k) for k in ('s','o','x')]) if self.path==ap else dict(other=True))
app=NS(handler=lambda:Base,deployment_profile='full',providers=providers,factory=Center,source_identity=lambda *a:None,workspace_sources=dict(customer_saas=lambda c:NS(center=c),mapping={'bid':'bid'}))
kwargs=dict(workspace=workspace,services=services,accounts=accounts,directory=directory,database=str(root/'qa.db'))
assert bind(app,full_profile='off',**kwargs)[0] is Base
handler,detach=bind(app,full_profile='full',**kwargs)
assert providers.enterprise_application_mount('org','reader','o','other')=='unchanged'
server=ThreadingHTTPServer(('127.0.0.1',0),handler)
app.origin='http://127.0.0.1:'+str(server.server_port)
threading.Thread(target=server.serve_forever,daemon=True).start()
con=HTTPConnection(*server.server_address,timeout=5)
e='/api/bid/context'
c='/customer/center/api/bid/context'
def req(path,expect=200,**kw):
    h={'Origin':app.origin,'Content-Type':'application/json'}
    h.update({'Cookie':'__Host-xj_customer=demo','X-CSRF-Token':'csrf'} if path==c else {'Authorization':'Bearer demo'})
    h.update(kw)
    con.request('POST',path,b'{}',h)
    r=con.getresponse()
    raw=r.read()
    if path in (c,e):
        assert r.getheaders().count(('Connection','close'))==1 and con.sock is None
    assert r.status==expect,(path,r.status,expect)
    body=json.loads(raw)
    assert r.status==expect,(path,r.status,expect,body)
    if path in (e,c) and expect==200:assert body['project']=='project' and body['roles']==['read']
    return body
req(e)
first=con.sock
req(c)
assert req(ap)==dict(applications=[dict(subject='s',product='bid'),dict(subject='o')])
assert req('/other')==dict(other=True)
print('PASS blackbox directory projection, other apps, enterprise + customer')
for field in ('member','allowed','login'):
    setattr(state,field,False)
    req(e,403)
    req(c,403)
    setattr(state,field,True)
state.paid=False
req(c,403)
state.paid=True
print('PASS security revoked membership, grant, logout and purchase')
catalog['s']['product']='other'
req(e,403)
catalog['s']['product']='bid'
req(c,403,**{'X-CSRF-Token':'wrong'})
for path in (e,c):
    req('/other')
    assert con.sock is not None
    req(path,403,Origin='https://invalid.example')
    req(path)
    print('PASS 403 then 200 on same HTTPConnection, server requested closure',path)
for pid,rev,ok in [('Z_9-'*25,2**53-1,True),('x'*101,1,False),('a/b',1,False),('x',2**53,False)]:
    item=dict(rows('enterprise','reader','org')[0],project=pid,revision=rev)
    try: BidDirectory(lambda *a:[item],lambda *a:True).resolve('enterprise','reader','org')
    except PermissionError:assert not ok
    else:assert ok
print('PASS project and revision boundaries')
print('PASS boundaries wrong catalog product, csrf and origin')
req(e)
req(c)
req('/other')
assert con.sock is not None
detach()
assert providers.enterprise_application_mount is original
req(e,503)
assert con.sock is None
con.close()
req(c,503)
con.close()
handler2,undo=bind(app,full_profile='full',**kwargs)
detach()
assert providers.bid_configuration
req(e,503)
undo()
con.close()
server.shutdown()
server.server_close()
print('PASS end-to-end keepalive detach and stale connection after remount')
