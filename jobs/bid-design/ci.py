"""Build the shareable D7 page and render its review views on hosted Linux."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import os
import shutil
import subprocess
import sys

if os.environ.get('RUNNER_ENVIRONMENT') != 'github-hosted':
    raise SystemExit('Hosted runner required')
page = Path(__file__).with_name('review11.html')
out = Path(os.environ['XJ_OUT'])
dest = Path(os.environ['XJ_EXTRACT'])
archive = out / 'bid-design-d7r2.zip'
phase = sys.argv[1]
if phase == 'build':
    deps = Path(os.environ['XJ_WORK']) / 'page-deps'
    subprocess.run([sys.executable, '-m', 'pip', 'install', '-q', '--target', str(deps), 'playwright==1.55.0'], check=True)
    sys.path.insert(0, str(deps))
    subprocess.run(['sudo', 'apt-get', 'install', '-y', 'fonts-noto-cjk'], check=True)
    from playwright.sync_api import sync_playwright
    with ZipFile(archive, 'w', ZIP_DEFLATED) as z, sync_playwright() as pw:
        z.write(page, page.name)
        browser = pw.chromium.launch(executable_path=shutil.which('google-chrome'), headless=True)
        for width, height in ((1366,960),(390,844),(320,760)):
            tab = browser.new_page(viewport={'width':width,'height':height}, locale='zh-CN', timezone_id='Asia/Shanghai')
            tab.goto(page.as_uri())
            tab.set_default_timeout(5000)
            tab.evaluate("document.fonts.ready")
            for i in range(10):
                if i == 1:
                    tab.locator('[data-act="hit:0"]').click()
                tab.locator('nav [data-act="step:%d"]' % i).click()
                z.writestr(f'{width}-{i}.png', tab.screenshot(animations='disabled'))
            for action in ('step:2', 'platform', 'self', 'company'):
                tab.locator('button[data-act="%s"]' % action).first.click()
                if action != 'step:2':
                    z.writestr(f'{width}-{action}.png', tab.screenshot(animations='disabled'))
            tab.close()
        browser.close()
elif phase == 'unpack':
    with ZipFile(archive) as z:
        z.extract(page.name,dest)
elif phase == 'test':
    if (dest/page.name).read_bytes()!=page.read_bytes():
        raise ValueError('Review page changed')
else:
    raise SystemExit(2)
