"""Build a candidate only from the original Android sources and checked overlay."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

here=Path(__file__).resolve().parent
sys.path.insert(0,str(here))
from android_statement_patch import project
repo=here.parents[1]
target=repo/'work/mobile-shell-1219-next'
out=Path(os.environ['RUNNER_TEMP'])/'statement-output'
out.mkdir()
def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
def load(name):
    return (target/name).read_bytes().decode('utf-8-sig').replace('\r\r\n','\n').replace('\r\n','\n')
def save(name,src):
    (target/name).write_bytes(src.encode('utf8'))
assert os.environ['RUNNER_ENVIRONMENT']=='github-hosted'
index=repo/'jobs/general-android/public-inputs.json'
pins=json.loads(index.read_text('utf-8-sig'))
for name,size,digest in pins['items']:
    p=(repo/name).resolve(strict=True)
    if not p.is_relative_to(repo) or p.stat().st_size!=size or sha(p)!=digest:
        raise ValueError('Base changed '+name)
activity,pages=project(load('NativeWorkspaceActivity.java'),load('WorkspacePages.java'))
save('NativeWorkspaceActivity.java',activity)
save('WorkspacePages.java',pages)
save('WalletStatement.java',(here/'WalletStatement.java').read_text('utf-8-sig'))
build=load('build.py')
anchor="'NativeWorkspaceActivity.java','WalletOrder.java',"
assert build.count(anchor)==1
save('build.py',build.replace(anchor,anchor+"'WalletStatement.java',"))
assert 'order.id.equals(row[5])' in pages and pages.count('WalletStatement.label(row)')==3
print('PASS verified base, original reference and three display bindings',flush=True)
env=dict(os.environ,XJ_ANDROID_BUILD_DIR=str(out),XJ_CLOUD_ONLY='1')
subprocess.run([sys.executable,'-B','build.py'],cwd=target,env=env,check=True,timeout=720)
apk,=out.glob('*.apk')
print('ANDROID_STATEMENT_CANDIDATE',sha(apk),apk.stat().st_size,flush=True)
for file in ('NativeWorkspaceActivity.java','WorkspacePages.java','WalletStatement.java','build.py'):
    print('SOURCE',file,sha(target/file),flush=True)
