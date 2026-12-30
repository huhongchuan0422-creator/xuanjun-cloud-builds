"""Browser-only scenarios against the pinned original local-test server."""
import json,os,sys,traceback,subprocess,hashlib
from pathlib import Path
from playwright.sync_api import sync_playwright,expect
assert os.environ.get('RUNNER_ENVIRONMENT')=='github-hosted'
out=Path('evidence')
out.mkdir(exist_ok=True)
records=[]
def phh(id,fold=False):
    actions=['d dh p2 8s8c','d dh p6 QhJh','p3 f','p4 f','p5 f','p6 cbr 3','p1 f','p2 cc',
             'd db 7h2c9h','p2 cc','p6 cbr 4','p2 cc','d db 5s','p2 cbr 8.5']
    actions+=['p6 f'] if fold else ['p6 cc','d db 4h','p2 cc','p6 cc','p2 sm 8s8c','p6 sm QhJh']
    data=dict(variant='NT',hand=id,table='Nacre-14',year=2025,month=5,day=27,
      players=['A','B','C','D','E','Orchid'],starting_stacks=[100]*6,antes=[0]*6,
      blinds_or_straddles=[0.5,1,0,0,0,0],min_bet=1,actions=actions)
    return '\n'.join(k+' = '+json.dumps(v) for k,v in data.items())
a,b,c=phh('701'),phh('702',True),phh('703')
def batch(*items):return '\n'.join('['+str(i)+']\n'+x for i,x in enumerate(items))
def snap(label):
    p.screenshot(path=str(out/(key+'-'+label+'.png')))
def action(name):return p.locator('[data-do="'+name+'"]:visible').first
def press(name):action(name).click()
def text(needle):expect(p.locator('.hc:visible').first).to_contain_text(needle)
def upload(name,raw,hero='Orchid'):
    press('file')
    with p.expect_file_chooser() as event:p.locator('#upload [type=file]').click()
    event.value.set_files({'name':name,'mimeType':'text/plain','buffer':raw.encode()})
    p.locator('#upload select[name=source]').select_option('PHH')
    p.locator('#upload [name=hero]').fill(hero)
    p.locator('#upload button.primary').click()
def counts(expected):
    expect(p.locator('.counts strong')).to_have_text([str(v) for v in expected])
def commit(name,raw,n):
    upload(name,raw)
    counts((n,0,0,0))
    press('commit')
    expect(p.locator('#search')).to_be_visible()
def lib(n):
    expect(p.locator('[data-do=open]:visible')).to_have_count(n)
    text('筛出 '+str(n)+' 手')
def back():
    p.reload(wait_until='domcontentloaded')
    expect(action('file')).to_be_visible()
def library():
    press('library')
    expect(p.locator('#search')).to_be_visible()
def stats(n):
    back()
    expect(p.locator('.figures strong').first).to_have_text(str(n))
    values=p.locator('.figures strong').all_text_contents()
    print('STATS',key,values,flush=True)
    return values
def select(id):
    p.locator('[data-do=open]').filter(has_text='#'+id).first.click()
    press('note')
    expect(p.locator('#notes')).to_be_visible()
def confirm(target,ok,phrase):
    seen=[]
    def handle(d):
        seen.append(d.message)
        if ok:d.accept()
        else:d.dismiss()
    p.once('dialog',handle)
    if ok:
        with p.expect_response(lambda r:'/api/delete' in r.url) as r:target.click()
        assert r.value.status==200
    else:target.click()
    assert seen and phrase in seen[0],seen

import shutil,tempfile,urllib.request,time
js="""import {makeServer} from './server.mjs'
import http from 'node:http'
import {existsSync,appendFileSync} from 'node:fs'
const app=makeServer({local:true,file:'../data.sqlite'})
app.listen(0,'127.0.0.1',()=>{
  const local='127.0.0.1:'+app.address().port
  const proxy=http.createServer((req,res)=>{
    if(req.url==='/revision.css'&&existsSync('../interrupt')){
      appendFileSync('../interrupt-log','200\\n')
      res.writeHead(200,{'Cache-Control':'no-store','Content-Type':'text/css'});res.end('/* mismatched payload */');return
    }
    const headers={...req.headers,host:local}
    if(headers.origin)headers.origin='http://'+local
    const up=http.request({hostname:'127.0.0.1',port:app.address().port,path:req.url,method:req.method,headers},r=>{
      res.writeHead(r.statusCode,r.headers);r.pipe(res)
    })
    up.on('error',()=>res.destroy())
    res.on('close',()=>up.destroy())
    req.pipe(up)
  })
  proxy.listen(0,'127.0.0.1',()=>console.log(proxy.address().port))
})"""
def log(stage,**kv):
    line={'stage':stage,**kv}
    records.append(line)
    print('RESULT',json.dumps(line),flush=True)
    (out/'sw.json').write_text(json.dumps(records,indent=2))
def version():
    return json.load(urllib.request.urlopen(url+'/version.json',timeout=5))['version']
def until(check):
    limit=time.monotonic()+35
    while not check():
        if time.monotonic()>limit:raise AssertionError('timeout at '+str(records[-1:]))
        time.sleep(.25)
def active():
    return p.evaluate("""async()=>{const cache=await caches.open('hc-coach-activation')
    return (await (await cache.match('/active'))?.text())?.split('-').at(-1)}""")
def reg():
    return p.evaluate("""async()=>{const r=await navigator.serviceWorker.getRegistration()
    return [r?.active?.state,r?.waiting?.state,r?.installing?.state,!!navigator.serviceWorker.controller]}""")
def cached(v):
    return p.evaluate("""async v=>{const name=(await caches.keys()).find(x=>x.endsWith(v))
      if(!name)return false
      const c=await caches.open(name)
      const m=await c.match('/.verified')
      if(!m)return false
      const x=await m.json()
      for(const [k,h] of Object.entries(x.files)){
         const r=await c.match(k)
         if(!r)return false
         const bytes=await crypto.subtle.digest('SHA-256',await r.arrayBuffer())
         if(Array.from(new Uint8Array(bytes),n=>n.toString(16).padStart(2,'0')).join('')!==h)return false
      }
      return x.version===v
    }""",v)
def openUI():
    global p
    p=ctx.new_page()
    p.set_default_timeout(10000)
    p.add_init_script("window.onlineEvents=0; addEventListener('online',()=>window.onlineEvents++)")
    p.goto(url+'/',wait_until='domcontentloaded')
    expect(action('file')).to_be_visible()
    until(lambda:reg()[0]=='activated')
def state():
    return p.evaluate("""async()=>{const h={'x-coach':'1'}
      const s=await (await fetch('/api/session',{headers:h})).json()
      h['x-session']=encodeURIComponent(JSON.stringify(s))
      const b=await (await fetch('/api/state?zone=personal',{headers:h})).json()
      return [b.hands.map(x=>x.id).sort(),b.drafts.map(x=>x.name),b.revision]
    }""")
def reconnect():
    before=p.evaluate("window.onlineEvents||0")
    ctx.set_offline(True)
    p.wait_for_function("!navigator.onLine")
    ctx.set_offline(False)
    p.wait_for_function("n=>navigator.onLine && window.onlineEvents>n",arg=before)
def stage_release(want):
    reconnect()
    until(lambda:reg()[1]=='installed')
    assert cached(want)
def activate(v):
    p.close()
    openUI()
    until(lambda:active()==v and reg()==['activated',None,None,True])
key='sw'
with tempfile.TemporaryDirectory() as td,sync_playwright() as pw:
    copy=Path(td)/'product'
    shutil.copytree(Path(sys.argv[1]).resolve().parent,copy,ignore=shutil.ignore_patterns('.git'))
    target=copy/'holdem-coach'
    flag=copy/'interrupt'
    marker=target/'public/revision.css'
    assert not marker.exists()
    proc=subprocess.Popen(['node','--input-type=module','-e',js],cwd=target,stdout=subprocess.PIPE,text=True)
    browser=pw.chromium.launch(channel='chrome',headless=True)
    ctx=browser.new_context(viewport=dict(width=390,height=844),locale='zh-CN',service_workers='allow')
    try:
        url='http://127.0.0.1:'+str(int(proc.stdout.readline()))
        first=version()
        openUI()
        assert active()==first and cached(first)
        log('fresh',v=first,registration=reg())
        commit('old.phh',a,1)
        original=state()
        assert original[0]==['701']
        p.close()
        openUI()
        assert state()==original and reg()==['activated',None,None,True]
        log('same-version',state=original)
        upload('pending.phh',b)
        counts((1,0,0,0))
        pending=state()
        assert pending[0]==['701'] and pending[1]==['pending.phh']
        flag.touch()
        marker.write_text('/* QA static revision */')
        second=version()
        assert second!=first
        reconnect()
        until(lambda:(copy/'interrupt-log').exists() and not reg()[2])
        assert reg()[1] is None and not cached(second) and active()==first and state()==pending
        snap('interrupted')
        log('integrity-mismatch',state=pending,v=second,active=first,events=p.evaluate('window.onlineEvents'))
        flag.unlink()
        stage_release(second)
        assert active()==first and state()==pending
        counts((1,0,0,0))
        snap('waiting')
        log('auto-waiting',events=p.evaluate('window.onlineEvents'),registration=reg(),active=first,state=pending)
        activate(second)
        assert cached(first) and cached(second) and state()==pending
        assert p.evaluate("async()=> (await fetch('/revision.css')).status")==200
        press('draft')
        counts((1,0,0,0))
        press('commit')
        lib(1)
        final=state()
        assert final[:2]==[['701','702'],[]]
        log('activated-and-resumed',active=active(),state=final)
        marker.unlink()
        assert version()==first
        stage_release(first)
        assert active()==second and state()==final
        activate(first)
        assert state()==final and cached(first)
        assert p.evaluate("async()=> (await fetch('/revision.css')).status")==404
        library()
        lib(2)
        snap('rollback')
        log('rollback',v=active(),state=state())
    except Exception as err:
        log('failed',error=str(err)[:280],view=p.locator('body').inner_text()[:250] if 'p' in globals() and not p.is_closed() else '')
        if 'p' in globals() and not p.is_closed():snap('failed')
        raise
    finally:
        ctx.close()
        browser.close()
        proc.terminate()
        proc.wait(timeout=10)
