"""Build and exercise the two public model account UI components on GitHub Actions."""
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parent
SOURCES = ('account_focus.js', 'api_catalog_panel.js')


def main(step):
    if os.getenv('GITHUB_ACTIONS')!='true' or os.getenv('XJ_CLOUD_ONLY')!='1':
        raise RuntimeError('This job requires the cloud workflow')
    work, out, tree = (Path(os.environ['XJ_'+name]) for name in ('WORK','OUT','EXTRACT'))
    archive=out/'admin-pool-components.zip'
    if step=='build':
        with ZipFile(archive,'x') as target:
            for name in SOURCES:
                target.writestr(ZipInfo(name), (ROOT/name).read_bytes())
        print('COMPONENTS', archive.stat().st_size, sha256(archive.read_bytes()).hexdigest())
    elif step=='unpack':
        with ZipFile(archive) as z:
            assert tuple(z.namelist())==SOURCES
            for name in SOURCES:
                data=z.read(name)
                assert data==(ROOT/name).read_bytes()
                (tree/name).write_bytes(data)
                print('INPUT',name,len(data),sha256(data).hexdigest())
    elif step=='test':
        chrome=shutil.which('google-chrome') or shutil.which('chromium')
        if not chrome:
            raise RuntimeError('A hosted Chromium browser is required')
        if not subprocess.check_output(['fc-list',':lang=zh']).strip():
            subprocess.run(['sudo','apt-get','-qq','update'],check=True,timeout=150)
            subprocess.run(['sudo','apt-get','-qq','install','--no-install-recommends',
                            '-y','fonts-noto-cjk'],check=True,timeout=150)
        subprocess.run(['npm','install','--prefix',str(work),'--no-audit','--no-fund',
                        '--ignore-scripts','--save-exact','playwright-core@1.55.1'],check=True,timeout=100)
        subprocess.run(['node',str(ROOT/'synthetic.cjs'),str(tree),str(out),chrome],
                       check=True,timeout=110,env=dict(os.environ,NODE_PATH=str(work/'node_modules')))
        print('UI_EVIDENCE',json.dumps({p.name:[p.stat().st_size,sha256(p.read_bytes()).hexdigest()]
               for p in sorted(out.iterdir()) if p.is_file()},sort_keys=True))
    else:
        raise ValueError('Unknown cloud step')


if __name__=='__main__':
    main(sys.argv[1])
