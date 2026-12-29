"""Static review only, on GitHub-hosted runners."""
import os, sys, subprocess, zipfile, shutil
from pathlib import Path
assert os.environ.get('RUNNER_ENVIRONMENT') == 'github-hosted'
out = Path(os.environ['XJ_OUT'])
dest = Path(os.environ['XJ_EXTRACT'])
src = Path(__file__).with_name('review.html')
archive = out / 'review.zip'
if sys.argv[1] == 'build':
    with zipfile.ZipFile(archive, 'w') as z:
        z.write(src, 'review.html')
elif sys.argv[1] == 'unpack':
    with zipfile.ZipFile(archive) as z:
        z.extract('review.html', dest)
elif sys.argv[1] == 'test':
    pagefile = dest / 'review.html'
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
            for i in range(10):
                page.locator(f'nav label[for=r{i}]').click()
                assert page.locator('section:visible').count()==1
                assert page.locator(f'#s{i}').is_visible()
                assert page.locator('nav').is_visible()
                assert page.evaluate('document.documentElement.scrollWidth <= innerWidth && document.querySelector("main").scrollWidth <= document.querySelector("main").clientWidth'), (width,i)
                page.screenshot(path=out/f'{width}-{i+1:02}.png')
                page.locator('section:visible summary label').click()
                assert page.locator(f'#s{(i+1)%10}').is_visible()
            page.close()
        browser.close()
