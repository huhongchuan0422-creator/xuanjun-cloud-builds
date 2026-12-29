"""Public client contract probe. No model request and no audio upload."""
import hashlib,json,os,sys,zipfile,subprocess
from pathlib import Path
if (os.environ.get('RUNNER_ENVIRONMENT'),os.environ.get('XJ_CLOUD_ONLY'),os.environ.get('RUNNER_OS')) not in [('github-hosted','1','Linux'),('github-hosted','1','Windows')]:
    raise SystemExit('GitHub-hosted only')
work,out,ex=[Path(os.environ['XJ_'+x]) for x in ('WORK','OUT','EXTRACT')]
tool=work/'node_modules/@openai/codex/bin/codex.js'
platform='win32-x64' if os.name=='nt' else 'linux-x64'
source=Path(__file__).parent/'probe.py'
stage=sys.argv[1]
def digest(f):
    with f.open('rb')as b:return hashlib.file_digest(b,'sha256').hexdigest()
if stage=='build':
    package='@openai/codex@0.180.0'
    import shutil
    command=[shutil.which('npm.cmd' if os.name=='nt' else 'npm'),'install','--prefix',str(work),'--no-audit','--no-fund','--ignore-scripts','--registry=https://registry.npmjs.org/','--save-exact',package]
    subprocess.run(command,check=True,timeout=180)
    packages=json.loads((work/'package-lock.json').read_text())['packages']
    meta=packages['node_modules/@openai/codex']
    assert meta['integrity']=='sha512-zzTQhaseqFwVMeOSQmZEsNfdB/WfNwntpu2AQ9LBpolgdCPJswsdPSbjqT4e4jzrUjM/bcNyCtzoVEfk3UUNXA=='
    assert packages['node_modules/@openai/codex-'+platform]['version']=='0.180.0-'+platform
    assert tool.exists()
    with zipfile.ZipFile(work/'check.zip','w')as z:z.write(source,'probe.py')
elif stage=='unpack':
    with zipfile.ZipFile(work/'check.zip')as z:
        assert z.namelist()==['probe.py']
        (ex/'probe.py').write_bytes(z.read('probe.py'))
    assert digest(source)==digest(ex/'probe.py')
elif stage=='test':
    profile=work/'empty'
    profile.mkdir(mode=0o700)
    env=dict(PATH=os.environ['PATH'],HOME=str(profile),CODEX_HOME=str(profile),TMPDIR=str(ex),LC_ALL='C.UTF-8',NO_COLOR='1')
    if os.name=='nt':
        for k in ('SYSTEMROOT','WINDIR','PATHEXT','COMSPEC'):
            if k in os.environ:env[k]=os.environ[k]
        env.update(USERPROFILE=str(profile),TEMP=str(ex),TMP=str(ex),LOCALAPPDATA=str(profile))
    subprocess.run([sys.executable,'-IB',str(ex/'probe.py'),str(tool),str(out),os.environ['GITHUB_SHA']],cwd=ex,env=env,check=True,timeout=120)
else:raise SystemExit('Unknown step')
