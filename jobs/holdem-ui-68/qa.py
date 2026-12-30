from pathlib import Path
import subprocess,time,traceback,hashlib,json
from playwright.sync_api import sync_playwright
root=Path("evidence-68");root.mkdir(exist_ok=True)
def run(browser,width,height):
    proc=subprocess.Popen(["node","--input-type=module","-e","import {makeServer} from './holdem-coach/server.mjs'; const server=makeServer({local:true});server.listen(0,'127.0.0.1',()=>console.log(server.address().port))"],stdout=subprocess.PIPE,text=True)
    ctx=browser.new_context(viewport={"width":width,"height":height},locale="zh-CN",service_workers='block')
    page=ctx.new_page();page.set_default_timeout(4500)
    page.on("pageerror",lambda e:print("JS",str(e)[:180]))
    folder=root/str(width);folder.mkdir(exist_ok=True)
    def shot(key):
        page.wait_for_timeout(175)
        page.screenshot(path=folder/(key+'.png'),animations='disabled',full_page=False)
    def btn(name,arg=None):
        return page.locator('#view [data-do="'+name+'"]'+('' if arg==None else '[data-arg="'+str(arg)+'"]')).first
    def tap(name,arg=None):btn(name,arg).click()
    def tab(which):page.locator('.xj-shortcuts [data-tab="'+which+'"]').click()
    def board(expect):
        cards=page.locator('#view .community .card').all_text_contents()
        assert cards==expect,(cards,expect)
        assert page.locator('#view .chair:not(.mine) .card:not(.covered)').count()==0,'opponent exposed before showdown'
        assert page.locator('#view .chair.mine .card').all_text_contents()==['A♠','Q♠']
    def check():
        assert page.evaluate("document.documentElement.scrollWidth<=window.innerWidth+1")
    try:
        origin='http://127.0.0.1:'+str(int(proc.stdout.readline()))
        page.route('**/*',lambda r:r.continue_() if r.request.url.startswith(origin+'/') else r.abort())
        page.goto(origin+'/')
        page.locator('#view h1').first.wait_for()
        shot('01-home')
        if width<=700:tab('library')
        btn('sample').wait_for();shot('02-library' if width<=700 else '02-desktop-home')
        tap('sample');btn('commit').wait_for()
        shot('03-check')
        assert page.locator('#view .counts strong').all_text_contents()==['21','2','1','0']
        tap('commit');btn('chip',0).wait_for();shot('04-imported')
        print(width,'PASS P01 21+2+1')
        for i in range(3):
            tap('chip',i)
            assert page.locator('#view .quick .chosen').count()==i+1
        hand=page.locator('#view .handrow').filter(has_text='#018')
        hand.wait_for();check();shot('05-filtered')
        print(width,'PASS P02',page.locator('#view .handrow').count())
        hand.click();btn('street','turn').wait_for()
        visible=[]
        for street,extra in [('preflop',[]),('flop',['Q♥','8♠','4♣']),('turn',['2♦']),('river',['7♣'])]:
            tap('street',street);visible+=extra;board(visible);check();shot('06-'+street)
            assert '#018' in page.locator('#view .titlebar').inner_text()
            print(width,'PASS P03',street,len(visible))
        tap('street','turn');board(visible[:4])
        assert page.locator('.pot b').inner_text()=='15.5'
        assert '需跟 6 BB' in page.locator('.spot').inner_text()
        tap('step',-1);board(visible[:4]);shot('07-pre-action')
        tap('step',1);board(visible[:4]);shot('08-restore-action')
        assert page.locator('.pot b').inner_text()=='15.5'
        tap('step',1);board(visible[:4]);assert page.locator('.pot b').inner_text()=='21.5'
        tap('step',-1);board(visible[:4])
        tap('decision');page.locator('#view .big').first.wait_for()
        shot('09-decision')
        text=page.locator('#view').inner_text()
        for wanted in ['27.9%','6 ÷ 21.5 BB','15.5 BB','无额外投入和抽水','实际胜率未知']:assert wanted in text,wanted
        assert '7♣' not in text and 'J♦' not in text
        print(width,'PASS P04 decision denominator and uncertainty')
        tap('replay');board(visible[:4]);shot('10-back')
        return True
    except Exception as e:
        print('BLOCKED',width,type(e).__name__,str(e)[:280]);traceback.print_exc(limit=2)
        if not page.is_closed():shot('failure');print(page.locator('body').inner_text()[:260])
        return False
    finally:
        try:
            if width<=700:tab('dashboard')
            page.locator('.hc-feature-toggle').click()
            menu=page.locator('.hc-feature-menu[open]');menu.wait_for();shot('11-menu')
            menu.get_by_role('button',name='按局面筛选').click()
            page.locator('#view').get_by_text('筛选牌局',exact=True).wait_for()
            shot('12-menu-target')
            page.locator('#view .back').first.click()
            page.locator('[data-service="settings"]:visible').first.click()
            page.locator('.hc-settings-page h2').first.wait_for();check();shot('13-settings')
            if width<=700:
                tab('library');page.locator('#view .handrow').first.wait_for()
            else:
                page.locator('.xj-projects [data-feature]:visible').first.click()
                page.locator('.hc-settings-page').wait_for(state='hidden')
                page.locator('#view h1').first.wait_for()
            shot('14-return');print(width,'PASS P08 menu, settings, return')
        except Exception as e:
            print('P08 ERROR',width,str(e)[:240]);shot('failure-P08');errors.append(width)
        ctx.close();proc.terminate();proc.wait(timeout=10)
errors=[]
with sync_playwright() as pw:
    browser=pw.chromium.launch(channel="chrome")
    for w,h in [(1366,900)]:
        if not run(browser,w,h):errors.append(w)
    browser.close()
(root/'index.json').write_text(json.dumps({str(p.relative_to(root)):[p.stat().st_size,hashlib.sha256(p.read_bytes()).hexdigest()] for p in root.rglob('*.png')},indent=2))
assert not errors,errors
