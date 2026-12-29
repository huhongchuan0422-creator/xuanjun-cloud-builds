"""Verify the development directory itself. Local evidence paths and product data are not required here."""
import os,sys,json,shutil,subprocess,hashlib,zipfile
from pathlib import Path
if os.environ.get('RUNNER_ENVIRONMENT')!='github-hosted' or os.environ.get('XJ_CLOUD_ONLY')!='1':
    raise RuntimeError('Hosted runner only')
source=Path(__file__).parent.resolve()
work=Path(os.environ['XJ_WORK'])
dest=Path(os.environ['XJ_EXTRACT'])
out=Path(os.environ['XJ_OUT'])
files=['index.html','layout.json','check.cjs']
archive=work/'review.zip'
if sys.argv[1]=='build':
    with zipfile.ZipFile(archive,'w') as z:
        for f in files:z.write(source/f,f)
elif sys.argv[1]=='unpack':
    with zipfile.ZipFile(archive) as z:
        assert z.namelist()==files
        for f in files:
            dest.joinpath(f).write_bytes(z.read(f))
            assert (dest/f).read_bytes()==(source/f).read_bytes()
elif sys.argv[1]=='test':
    os.environ['CHROME']=shutil.which('google-chrome') or shutil.which('chromium') or ''
    if not os.environ['CHROME']:raise RuntimeError('Browser missing')
    subprocess.run(['npm','install','--ignore-scripts','--no-audit','--no-fund','--no-save','playwright-core@1.58.2'],cwd=dest,check=True)
    subprocess.run(['node','check.cjs'],cwd=dest,check=True,timeout=240)
else:
    raise SystemExit('Invalid stage')
