"""Build a distributable ESM module, then run the project's real browser suite from the extracted bundle."""
from pathlib import Path
import hashlib, json, os, shutil, subprocess, sys, zipfile

if not (os.getenv('GITHUB_ACTIONS') == 'true' and os.getenv('RUNNER_ENVIRONMENT') == 'github-hosted'):
    raise SystemExit('Hosted runner required')
src=Path(__file__).resolve().parent
out, unpacked, work=[Path(os.environ['XJ_'+n]) for n in ('OUT','EXTRACT','WORK')]
package=out/('project-router-'+os.environ['GITHUB_SHA'][:12]+'.zip')
asset='project-router.js'
def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

if sys.argv[1]=='build':
    with zipfile.ZipFile(package,'x',compression=zipfile.ZIP_DEFLATED) as z:
        for name,data in ((asset,(src/asset).read_bytes()),('package.json',b'{"name":"xuanjun-project-router","private":true,"type":"module","exports":"./project-router.js"}\n')):
            z.writestr(zipfile.ZipInfo(name,(2026,1,1,0,0,0)),data)
elif sys.argv[1]=='unpack':
    with zipfile.ZipFile(package) as z:
        if sorted(z.namelist())!=['package.json',asset] or z.testzip() is not None:
            raise ValueError('Unexpected archive')
        z.extractall(unpacked)
    assert sha(unpacked/asset)==sha(src/asset)
elif sys.argv[1]=='test':
    assert sha(unpacked/asset)==sha(src/asset)
    subprocess.run(['node','--check',str(unpacked/asset)],check=True)
    subprocess.run(['node','--input-type=module','-e',"import {createProjectRouter} from './project-router.js'; if (typeof createProjectRouter!=='function') process.exit(1)"],cwd=unpacked,check=True)
    target=unpacked/'test-project-router.cjs'
    shutil.copyfile(src/target.name,target)
    subprocess.run([shutil.which('npm'),'install','--ignore-scripts','--no-fund','--no-audit','--prefix',str(work),'playwright-core@1.56.1'],check=True)
    result=subprocess.run(['node',str(target)],cwd=unpacked,env=dict(os.environ,NODE_PATH=str(work/'node_modules')),check=True,timeout=150,stdout=subprocess.PIPE,text=True)
    passed=set(result.stdout.splitlines())
    assert all(f'{width} {n} PASS' in passed for width in (1366,390) for n in (2,20))
    print('PASS Edge 1366/390, 2 and 20 projects, draft isolation, stale call, authorization withdrawal and cleanup')
else:
    raise SystemExit('Invalid phase')
