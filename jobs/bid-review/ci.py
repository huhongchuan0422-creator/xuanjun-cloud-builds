"""Static review only, on GitHub-hosted runners."""
import os, sys, subprocess, zipfile, shutil
from pathlib import Path
assert os.environ.get('RUNNER_ENVIRONMENT') == 'github-hosted'
out = Path(os.environ['XJ_OUT'])
dest = Path(os.environ['XJ_EXTRACT'])
src = Path(__file__).with_name('review09.html')
archive = out / 'review.zip'
if sys.argv[1] == 'build':
    with zipfile.ZipFile(archive, 'w') as z:
        z.write(src, 'review09.html')
elif sys.argv[1] == 'unpack':
    with zipfile.ZipFile(archive) as z:
        z.extract('review09.html', dest)
elif sys.argv[1] == 'test':
    pagefile = dest / 'review09.html'
    assert pagefile.read_bytes() == src.read_bytes()
    subprocess.run(['sudo','apt-get','-o','Acquire::Retries=1','-o','Acquire::https::Timeout=20','install','-y','fonts-noto-cjk'],check=True,timeout=100)
    deps = Path(os.environ['XJ_WORK'])/'deps'
    subprocess.run([sys.executable,'-m','pip','install','--target',str(deps),'playwright==1.52.0'],check=True)
    sys.path.insert(0,str(deps))
    from playwright.sync_api import sync_playwright
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path=shutil.which('google-chrome'))
        for width,height in [(1366,900),(390,844),(320,720)]:
            page = browser.new_page(viewport=dict(width=width,height=height))
            page.goto(pagefile.as_uri())
            page.set_default_timeout(5000)
            for n in range(10):
                assert page.evaluate('step')==n
                assert page.locator('nav .active').count()==1
                assert page.locator('article .entry a').count()>=3
                assert page.evaluate('document.documentElement.scrollWidth<=innerWidth && document.querySelector("main").scrollWidth<=document.querySelector("main").clientWidth'),n
                assert '已截止' in page.inner_text('header')
                assert not page.locator('input:checked').count()
                if n==2:
                    page.locator('.task input').first.check()
                    assert page.evaluate("a['2-0']===true")
                    page.fill('textarea','核对动态证明')
                if n==5:
                    assert page.input_value('#amount')==''
                    for val,t in [('265176.01','超过文件限价'),('265176','未超限价'),('225399.99','低于文件列出'),('225400','未超限价')]:
                        page.fill('#amount',val)
                        assert t in page.inner_text('#hint')
                    page.fill('#amount','')
                page.screenshot(path=out/f'{width}-{n+1:02}.png')
                page.click('article footer .primary')
            assert '10 / 10' in page.inner_text('dialog')
            assert '未实际投标' in page.inner_text('dialog')
            page.locator('dialog .list').nth(2).click()
            assert page.input_value('textarea')=='核对动态证明'
            assert page.locator('input:checked').count()==1
            page.close()
        browser.close()
