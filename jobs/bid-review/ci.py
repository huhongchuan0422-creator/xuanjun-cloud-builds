"""Static review only, on GitHub-hosted runners."""
import os, sys, subprocess, zipfile, shutil
from pathlib import Path
assert os.environ.get('RUNNER_ENVIRONMENT') == 'github-hosted'
out = Path(os.environ['XJ_OUT'])
dest = Path(os.environ['XJ_EXTRACT'])
src = Path(__file__).with_name('guided.html')
archive = out / 'review.zip'
if sys.argv[1] == 'build':
    with zipfile.ZipFile(archive, 'w') as z:
        z.write(src, 'guided.html')
elif sys.argv[1] == 'unpack':
    with zipfile.ZipFile(archive) as z:
        z.extract('guided.html', dest)
elif sys.argv[1] == 'test':
    pagefile = dest / 'guided.html'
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
            def check(n):
                assert page.evaluate('current') == n
                assert page.locator('nav .on').count() == 1
                assert page.evaluate('document.documentElement.scrollWidth <= innerWidth'), (width,n)
                assert page.locator('h1').inner_text()
            def advance():
                box = page.locator('input')
                if box.count():
                    assert page.locator('.primary').is_disabled()
                    box.check()
                page.locator('.primary').click()
            for i in range(22):
                page.locator('#links button').nth(i).click()
                check(i)
                page.screenshot(path=out/f'{width}-{i:02}.png',full_page=True)
                alt=page.locator('.alt')
                if alt.count():
                    target=page.evaluate('screens[current][8]')
                    alt.click()
                    check(target)
                    page.locator('#links button').nth(i).click()
                target=page.evaluate('screens[current][6]')
                advance()
                check(target)
                page.locator('.tools button').click()
                check(0)
            for i in [0,1,3,4,5,7,8,9,10,11,12,13,14,15,16,21]:
                check(i)
                page.locator('nav button').last.click()
                page.locator('.tools button').click()
                check(i)
                advance()
            check(0)
            page.close()
        browser.close()
