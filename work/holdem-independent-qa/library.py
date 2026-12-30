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
def damaged():
    upload('bad.phh','obsolete report, no raw actions')
    text('这个文件无法导入')
    snap('damaged')
    upload('manual.phh',a,'')
    counts((0,0,1,0))
    text('本人座位未确认')
    expect(action('commit')).to_have_count(0)
    press('fix')
    p.locator('#repair [name=seat]').fill('6')
    p.locator('#repair button.primary').click()
    lib(1)
    text('#701')
    snap('repaired')
    stats(1)
def duplicate():
    commit('silver.phh',a,1)
    upload('renamed.phh',a)
    counts((0,1,0,0))
    expect(action('commit')).to_have_count(0)
    snap('duplicate')
    upload('conflicting.phh',a.replace('cbr 8.5','cbr 9'))
    counts((0,0,1,0))
    text('冲突')
    snap('conflict')
    stats(1)
def favorite():
    commit('silver.phhs',batch(a,b),2)
    select('701')
    p.locator('#notes [name=favorite]').check()
    p.locator('#notes [name=tags]').fill('蓝色组')
    p.locator('#notes [name=note]').fill('转牌核查红心听牌')
    p.locator('#notes button.primary').click()
    expect(action('note')).to_be_visible()
    back()
    library()
    lib(2)
    p.locator('#search [name=search]').fill('核查红心')
    p.locator('#search button').first.click()
    lib(1)
    p.locator('[data-do=chip][data-arg="3"]').click()
    text('#701')
    lib(1)
    press('clear')
    lib(2)
    p.locator('[data-do=chip][data-arg="3"]').click()
    lib(1)
    select('701')
    expect(p.locator('#notes [name=favorite]')).to_be_checked()
    expect(p.locator('#notes [name=tags]')).to_have_value('蓝色组')
    expect(p.locator('#notes [name=note]')).to_have_value('转牌核查红心听牌')
    snap('reopened')
def deletion():
    commit('silver.phhs',batch(a,b),2)
    old=stats(2)
    library()
    select('701')
    confirm(action('deleteHand'),False,'重算报告')
    expect(p.locator('#notes')).to_be_visible()
    assert stats(2)==old
    library()
    select('701')
    confirm(action('deleteHand'),True,'重算报告')
    lib(1)
    text('#702')
    new=stats(1)
    snap('report')
    assert old[1:]==['2','50.0%'] and new[1:]==['1','0.0%'],(old,new)
def batches():
    commit('silver.phhs',batch(a,b),2)
    upload('cobalt.phhs',batch(b,c))
    counts((1,1,0,0))
    press('commit')
    lib(2)
    press('clear')
    lib(3)
    press('filter')
    p.locator('#filters select[name=batch]').select_option(label='silver.phhs')
    p.locator('#filters select[name=street]').select_option('turn')
    p.locator('#filters select[name=action]').select_option('fold')
    p.locator('#filters button.primary').click()
    lib(1)
    text('#702')
    snap('single-result')
    confirm(action('deleteBatch'),False,'另有 1 手')
    lib(1)
    confirm(action('deleteBatch'),True,'另有 1 手')
    lib(2)
    stats(2)
    library()
    text('#702')
    text('#703')
    expect(p.locator('[data-do=open]').filter(has_text='#701')).to_have_count(0)
    snap('shared-retained')
def settings():
    p.locator('[data-service=settings]:visible').first.click()
    p.locator('.hc-settings-page [aria-label="德州扑克私教"]').click()
    expect(p.locator('[data-hc=hands]')).to_be_visible()
def download(name):
    with p.expect_download() as d:p.locator('[data-hc='+name+']').click()
    value=json.loads(d.value.path().read_bytes())
    assert value['zone']=='personal' and value['kind']==name
    return value['data']
def exports():
    commit('silver.phh',a,1)
    select('701')
    p.locator('#notes [name=note]').fill('导出回查')
    p.locator('#notes button.primary').click()
    expect(action('note')).to_be_visible()
    settings()
    items=download('hands')
    assert [(x['id'],x['note']) for x in items]==[('701','导出回查')]
    assert download('training')==[]
    snap('settings')
    confirm(p.locator('[data-hc=all]'),False,'删除当前库')
    assert len(download('hands'))==1
    confirm(p.locator('[data-hc=all]'),True,'删除当前库')
    back()
    expect(p.locator('.figures')).to_have_count(0)
    settings()
    assert download('hands')==[] and download('training')==[]
def logout():
    commit('silver.phh',a,1)
    p.locator('[data-service=settings]:visible').first.click()
    p.locator('.hc-settings-page [aria-label="退出登录"]').click()
    expect(p.locator('.expired')).to_be_visible()
    expect(p.locator('body')).not_to_contain_text('701')
    snap('signed-out')
js="""import {makeServer} from './server.mjs'
const s=makeServer({local:true,file:':memory:'})
s.listen(0,'127.0.0.1',()=>console.log(s.address().port))"""
with sync_playwright() as pw:
    browser=pw.chromium.launch(channel='chrome',headless=True)
    for case,width in [(damaged,390),(duplicate,1366),(favorite,390),(deletion,1366),(batches,390),(exports,390),(logout,390)]:
        key=case.__name__
        proc=subprocess.Popen(['node','--input-type=module','-e',js],cwd=sys.argv[1],stdout=subprocess.PIPE,text=True)
        ctx=browser.new_context(viewport=dict(width=width,height=844),locale='zh-CN',service_workers='block',accept_downloads=True)
        p=ctx.new_page()
        p.set_default_timeout(5500)
        errors=[]
        p.on('pageerror',lambda e:errors.append(str(e)[:180]))
        try:
            url='http://127.0.0.1:'+str(int(proc.stdout.readline()))
            ctx.route('**/*',lambda r:r.continue_() if r.request.url.startswith(url+'/') else r.abort())
            p.goto(url+'/',wait_until='domcontentloaded')
            case()
            assert not errors,errors
            row=dict(case=key,width=width,success=True)
        except Exception as e:
            snap('failed')
            row=dict(case=key,width=width,success=False,error=str(e)[:350],pageErrors=errors,
                     view=p.locator('body').inner_text()[:260])
            traceback.print_exc(limit=3)
        finally:
            ctx.close()
            proc.terminate()
            proc.wait(timeout=8)
        records.append(row)
        print('RESULT',json.dumps(row,ensure_ascii=False),flush=True)
        (out/'report.json').write_text(json.dumps(records,ensure_ascii=False,indent=2))
    browser.close()
assert all(r['success'] for r in records)
