"""Static review only, on GitHub-hosted runners."""
import os, sys, subprocess, zipfile, shutil
from pathlib import Path
assert os.environ.get('RUNNER_ENVIRONMENT') == 'github-hosted'
out = Path(os.environ['XJ_OUT'])
dest = Path(os.environ['XJ_EXTRACT'])
src = Path(__file__).with_name('review08.html')
archive = out / 'review.zip'
if sys.argv[1] == 'build':
    with zipfile.ZipFile(archive, 'w') as z:
        z.write(src, 'review08.html')
elif sys.argv[1] == 'unpack':
    with zipfile.ZipFile(archive) as z:
        z.extract('review08.html', dest)
elif sys.argv[1] == 'test':
    pagefile = dest / 'review08.html'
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
            page.set_default_timeout(5000)
            page.get_by_text('已有公告或文件',exact=True).click()
            page.fill('#announcement','https://zjjcmspublic.oss-cn-hangzhou-zwynet-d01-a.internet.cloud.zj.gov.cn/jcms_files/jcms1/web3177/site/attach/0/89a007da5f2349d898b5172059c26db0.pdf')
            page.click('.primary')
            assert not page.input_value('#project')
            page.fill('#project','国网浙江嘉兴供电公司滨海乍浦供电所公用基础设施配套项目')
            page.fill('#source','嘉兴港区公共资源交易中心')
            page.click('.primary')
            assert page.evaluate('s===1')
            assert not page.input_value('#bidder')
            assert '截止' not in page.inner_text('article')
            for j in range(2,10):
                page.locator('nav button').nth(j).click()
                assert page.evaluate('done===1')
                assert '265176' not in page.inner_text('article')
            page.close()
        browser.close()
