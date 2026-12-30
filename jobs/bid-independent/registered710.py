import io, sys, json, zipfile, tempfile, hashlib, sqlite3, threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from http.client import HTTPConnection
from types import SimpleNamespace as NS
from pathlib import Path

tmp=tempfile.TemporaryDirectory()
root=Path(tmp.name)
sha=lambda b: hashlib.sha256(b).hexdigest()
with zipfile.ZipFile(sys.argv[1]) as outer:
    name,=[n for n in outer.namelist() if n.endswith('bid-center-rc7.10.zip')]
    raw=outer.read(name)
assert raw
with zipfile.ZipFile(io.BytesIO(raw)) as z:
    m=json.loads(z.read('manifest.json'))
    files={'bid/'+k:v for k,v in m['files'].items()}
    files.update(m['integration'])
    for path,digest in files.items():
        assert (root/path).resolve().is_relative_to(root) and sha(z.read(path))==digest
        z.extract(path,root)
print('PIN',sha(raw),len(raw),len(files))
import subprocess
subprocess.run([sys.executable,'-m','pip','install','-q','-r',str(root/'bid/requirements.txt')],check=True)
import site
site.addsitedir(site.getusersitepackages())
sys.path.insert(0,str(root))
from bid_center import connect_registered
state=NS(paid=True,enabled=1,linked='owner',role='VIEWER',verified=True,revision=1,contract='legal',member=True,version=1,initial=0,edit=False,allow=True,service=True)
workspace_path='/customer/center/api/workspace'
enterprise_path='/customer/center/api/enterprise'
policy=root/'policy.json'
data=root/'isolated'
data.mkdir()
def directory():
    bindings=[]
    for channel,uid,subject in [('customer','owner','bid'),('enterprise','member','s')]:
        bindings.append(dict(tenant='tenant',company='org',project='project',version=state.version,revision=1,user=uid,product='bid',active=True,channel=channel,subject=subject,roles=['read','edit'] if state.edit else ['read'],account='owner'))
    policy.write_text(json.dumps(dict(bindings=bindings,allowed=[{k:r[k] for k in ('channel','user','tenant','company','project')} for r in bindings] if state.allow else [])))
class Center:
    def __init__(self):
        self.db=sqlite3.connect(':memory:')
        self.db.executescript("create table settings(k,v);insert into settings values('maintenance','0');create table enterprise_account_links(member,account);create table enterprise_members(id,org,enabled,initial)")
        self.db.execute("insert into enterprise_account_links values('member',?)",(state.linked,))
        self.db.execute("insert into enterprise_members values('member','org',?,?)",(state.enabled,state.initial))
        self.db.commit()
    def tx(self):return self.db
    def _account_session(self,t,c,w):
        if (t,c,w)!=('demo','csrf','workspace'):raise PermissionError
        return 'owner'
    def project(self,user,project,roles):
        if not state.member or user!='owner' or project!='project' or state.role not in roles:raise PermissionError
        p=dict(tenant='tenant',customer='org',id='project')
        return dict(p,revision=state.revision,authority_ref='legal'),state.role,dict(p,contract_ref=state.contract,verified_entity=state.verified)
def current(c,b):
    if b!=b'demo':raise PermissionError
    return dict(id='member',org='org',initial=state.initial)
services=NS(application_catalog=lambda db:{'s':dict(org='org',product='bid')},execute=lambda c,m,r:dict(subject='s' if state.service else 'none'))
accounts=NS(current=current,digest=lambda b:b)
workspace=NS(PATH=workspace_path,customer_scope=lambda *a:lambda u:[NS(project='project',tenant='tenant',revision=1)],purchased=lambda *a:[dict(key='bid')] if state.paid else [])
class Base(BaseHTTPRequestHandler):
    def log_message(self,*a):pass
    def reply(self,status,value,*args,**kwargs):
        body=value if isinstance(value,bytes) else json.dumps(value).encode()
        self.send_response(status);self.send_header('Content-Length',str(len(body)));self.end_headers()
        self.wfile.write(body)
    def do_POST(self):self.execute()
    def execute(self):
        self.rfile.read(int(self.headers['Content-Length']))
        if self.path==enterprise_path:
            return self.reply(200,dict(applications=([dict(subject='s')] if state.service else [])+[dict(subject='nonbid')]))
        return self.reply(200,dict(user_id='owner',projects=[dict(id='project',revision=state.revision)],purchases=workspace.purchased()+[dict(key='other')]))
app=NS(handler=lambda:Base,deployment_profile='full',providers=NS(),factory=Center,source_identity=lambda *a:None,workspace_sources=dict(customer_saas=lambda c:NS(center=c),mapping={'bid':'bid'}))
directory()
kwargs=dict(full_profile='full',workspace=workspace,services=services,accounts=accounts,isolated_root=data)
handler,detach=connect_registered(app,policy_path=policy,**kwargs)
server=ThreadingHTTPServer(('127.0.0.1',0),handler)
app.origin='http://127.0.0.1:'+str(server.server_port)
threading.Thread(target=server.serve_forever,daemon=True).start()
errors=[]
def http(path):
    con=HTTPConnection(*server.server_address,timeout=6)
    h={'Origin':app.origin,'Content-Type':'application/json'}
    h.update({'Cookie':'__Host-xj_customer=demo','X-CSRF-Token':'csrf'} if path.startswith('/customer/center/api/bid') or path==workspace_path else {'Authorization':'Bearer demo'})
    try:
        con.request('POST',path,b'{}',h)
        resp=con.getresponse()
        return resp.status,json.loads(resp.read())
    finally:con.close()
def verify(label,customer,enterprise):
    for channel,allowed,path,listing in [('customer',customer,'/customer/center/api/bid/',workspace_path),('enterprise',enterprise,'/api/bid/',enterprise_path)]:
        code,value=http(listing)
        if channel=='customer':
            items=[r['key'] for r in value['purchases']]
            visible='bid' in items
            assert 'other' in items
        else:
            items=[r['subject'] for r in value['applications']]
            visible='s' in items
            assert 'nonbid' in items
        status,body=http(path+'context')
        valid=(status==200 and body.get('project')=='project' and body.get('version')==state.version and set(body.get('roles',()))==({'read','edit'} if state.edit else {'read'})) if allowed else status in (401,403)
        if allowed and not state.edit:
            valid=valid and http(path+'readFile')[0]==403
        if code!=200 or visible!=allowed or not valid:
            errors.append((label,channel,code,visible,status))
            print('FAIL',errors[-1])
        else:print('PASS',label,channel,'visible',visible,'context',status)
try:
    verify('fresh',True,True)
    for field,value,a,b in [('paid',False,False,True),('service',False,True,False),('member',False,False,False),('revision',2,False,False),('contract','other',False,False),('verified',False,False,False),('linked','other',True,False),('enabled',0,True,False),('initial',1,True,False),('allow',False,False,False),('version',2,True,True),('edit',True,False,False),('role','REVIEWER',True,True)]:
        before=getattr(state,field)
        setattr(state,field,value);directory()
        verify(field,a,b)
        setattr(state,field,before)
    state.edit=True;state.role='EDITOR';directory()
    verify('editor',True,True)
    policy.unlink()
    verify('removed',False,False)
    directory()
    verify('restored',True,True)
finally:
    detach();server.shutdown();server.server_close()
assert not errors,errors
