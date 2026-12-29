"""Static review only, on GitHub-hosted runners."""
import os, sys, subprocess, zipfile, shutil
from pathlib import Path
assert os.environ.get('RUNNER_ENVIRONMENT') == 'github-hosted'
out = Path(os.environ['XJ_OUT'])
dest = Path(os.environ['XJ_EXTRACT'])
src = Path(__file__).with_name('journey.html')
archive = out / 'review.zip'
if sys.argv[1] == 'build':
    with zipfile.ZipFile(archive, 'w') as z:
        z.write(src, 'journey.html')
elif sys.argv[1] == 'unpack':
    with zipfile.ZipFile(archive) as z:
        z.extract('journey.html', dest)
elif sys.argv[1] == 'test':
    pagefile = dest / 'journey.html'
    assert pagefile.read_bytes() == src.read_bytes()
    subprocess.run(['sudo','apt-get','install','-y','fonts-noto-cjk'],check=True)
    deps = Path(os.environ['XJ_WORK'])/'deps'
    subprocess.run([sys.executable,'-m','pip','install','--target',str(deps),'playwright==1.52.0'],check=True)
    sys.path.insert(0,str(deps))
    from playwright.sync_api import sync_playwright
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path=shutil.which('google-chrome'))
        for width,height in [(1366,900),(390,844),(320,720)]:
            page = browser.new_page(viewport=dict(width=width,height=height))
            page.goto(pagefile.as_uri())
            def snap(n):
                assert page.evaluate('s')==n
                assert page.locator('nav .active').count()==1
                assert page.evaluate('document.documentElement.scrollWidth <= innerWidth && document.querySelector("main").scrollWidth<=document.querySelector("main").clientWidth'), (width,n)
                page.screenshot(path=out/f'{width}-{n:02}.png',full_page=True)
            def opt(k,v):
                page.locator(f'[data-key="{k}"][data-val="{v}"]').click()
            def fill(k,v):
                page.fill('#'+k,v)
            def advance(n):
                snap(n)
                page.click('.primary')
                assert page.evaluate('s')==min(n+1,9),page.locator('#msg').inner_text()
            page.set_default_timeout(5000)
            page.click('#company')
            fill('companyName','示例公司')
            fill('scope','软件')
            fill('area','重庆')
            fill('certs','示例资质')
            page.click('#save')
            assert page.input_value('#kw')=='软件'
            page.click('#settings')
            page.locator('input[name=site]').nth(2).check()
            page.click('#save')
            page.click('.primary')
            assert page.locator('.card').count()==1
            page.click('.card')
            assert page.input_value('#bidder')=='示例公司'
            page.locator('nav button').nth(7).click()
            assert '看下一步' in page.inner_text('.primary')
            assert '预览中' not in page.inner_text('body')
            page.click('.primary')
            assert page.evaluate('s===8 && done===1')
            page.locator('footer .link').click()
            assert page.evaluate('s===1')
            page.locator('nav button').first.click()
            opt('mode','已有公告或文件')
            fill('announcement','园林项目公告')
            page.click('.primary')
            fill('project','绿地养护')
            fill('pack','A')
            page.locator('nav button').first.click()
            opt('mode','按条件找标')
            opt('cat','服务')
            fill('kw','软件')
            fill('region','重庆')
            advance(0)
            assert page.locator('.card').count()==1
            page.click('.card')
            fill('bidder','示例供应商')
            advance(1)
            opt('qual','资格预审')
            opt('pre','已申请')
            opt('verified','符合')
            page.click('.primary')
            assert page.evaluate('s')==2
            opt('qual','资格后审')
            fill('qualification','人员资格符合')
            fill('doc','服务采购文件 V1')
            advance(2)
            fill('terms','提供一年运维')
            fill('deadline','2027-03-01T10:00')
            fill('opening','2027-03-01T10:00')
            opt('bond','无需提供')
            opt('sign','要求提供')
            opt('unlock','需要解密')
            opt('plan','确认参投')
            advance(3)
            fill('evidence','服务证明')
            page.click('#outline')
            assert '一年运维' in page.input_value('#draft')
            fill('draft','标包 01｜提供一年运维及驻场服务')
            opt('reviewed','已核对')
            advance(4)
            fill('line','全年运维')
            fill('limit','100000')
            advance(5)
            assert '超过最高限价' in page.locator('article').inner_text()
            page.locator('nav button').nth(5).click()
            fill('price','92000')
            advance(5)
            opt('approve','同意定稿')
            advance(6)
            opt('signed','已核对')
            opt('sent','等待凭证')
            page.click('.primary')
            assert page.evaluate('s')==7
            opt('sent','已取得凭证')
            fill('receipt','示例签收 01')
            advance(7)
            opt('decrypted','已解密')
            fill('opened','开标记录')
            opt('ask','未收到要求')
            advance(8)
            opt('result','中标')
            fill('notice','公示编号 001')
            fill('follow','合同核对')
            advance(9)
            assert '本包结果已登记' in page.locator('#msg').inner_text()
            page.locator('nav button').nth(1).click()
            fill('pack','B')
            assert page.evaluate('!d.receipt && !d.price && !d.approve && done===1')
            page.close()
        browser.close()
