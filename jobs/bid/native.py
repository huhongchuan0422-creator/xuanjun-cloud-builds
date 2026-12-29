"""Native packaging for an immutable original client tree. No deployment."""
import os, subprocess, sys
from pathlib import Path
if os.getenv('RUNNER_ENVIRONMENT')!='github-hosted':
    raise SystemExit('GitHub hosted only')
target=sys.argv[1]
phase=sys.argv[2]
base='6829df51ef530c500de01633420f213c00f094c6'
out=Path(os.environ['XJ_OUT'])
root=Path(__file__).resolve().parents[2]
host=root/'host-src'
def run(*args,**kw):
    subprocess.run(args,check=True,**kw)

if phase=='build':
    run('git','init','-q',str(host))
    run('git','-C',str(host),'config','core.autocrlf','false')
    run('git','-C',str(host),'fetch','--quiet','--no-tags','--depth=1','https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds.git',base)
    run('git','-C',str(host),'checkout','--quiet','--detach',base)
    if target.endswith('android'):
        sdk=Path(os.environ['ANDROID_HOME'])
        java=os.environ['JAVA_HOME_17_X64']
        os.environ['JAVA_HOME']=java
        os.environ['PATH']=java+'/bin'+os.pathsep+os.environ['PATH']
        if not (sdk/'platforms/android-35/android.jar').is_file() or not (sdk/'build-tools/35.0.0').exists():
            run(str(sdk/'cmdline-tools/latest/bin/sdkmanager'),'platforms;android-35','build-tools;35.0.0')
    run(sys.executable,'-B',str(Path(__file__).with_name('build_'+target.split('-')[-1]+'.py')),target,cwd=root)
elif phase in ('unpack','test'):
    # Native builders inspect their packaged outputs. QA owns functional tests.
    if not any(p.is_file() and p.stat().st_size>0 for p in out.iterdir()): raise ValueError('no build output')
else:
    raise SystemExit(2)
