"""Reuse the reviewed offline Qwen / llama.cpp distribution and its notices."""
import hashlib,json,shutil,os,tempfile
from pathlib import Path
here=Path(__file__).resolve().parent
source=here.parents[2]/'work/v16-flow'
manifest=json.loads((source/'rank-manifest.json').read_bytes())['files']
target=here/'candidate'/'local-ai'
def sha(path):
    with path.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
for name,expected in manifest.items():
    if name=='patent_rank.py':continue
    old=source/'candidate/patent-ai'/name
    if sha(old)!=expected:raise ValueError(name)
    new=target/name
    new.parent.mkdir(exist_ok=True,parents=True)
    # Keep the verified upstream unchanged. Slow hosts can need over 40 s
    # to load llama.cpp before the first local reply.
    if name=='runtime.py':
        data=old.read_bytes()
        for before,after in [(b'for i in range(150):',b'for i in range(450):'),
                             (b'timeout=90 if data else 2',b'timeout=150 if data else 2')]:
            if data.count(before)!=1:raise ValueError('Unexpected local inference timeout source')
            data=data.replace(before,after)
        expected=hashlib.sha256(data).hexdigest()
        if not new.exists() or sha(new)!=expected:
            with tempfile.NamedTemporaryFile(dir=here,delete=False) as output:
                output.write(data)
            os.replace(output.name,new)
    if not new.exists():shutil.copyfile(old,new)
    if sha(new)!=expected:raise ValueError(name)
shutil.copyfile(here/'offline-chat.py',target/'offline-chat.py')
runtime=here.parents[3]/'runtime'
adapter=target/'acp'
adapter.mkdir(exist_ok=True)
for name,pinned in [('codex-acp.exe','9074f7c8b278bbdf771215bc3c2816686feb3aa155ad165f62bb8010c314da33'),
                    ('LICENSE.txt','752daf2fb234ca4a1fa372c073fe127f44b7b90fd2529ae44273a64f9d53da7a'),
                    ('package.json','a9de1d1d4afff9b596446b780676cd0de03fd41048804da6c2ad00b75b0d60e5')]:
    original={'codex-acp.exe':runtime/'package/bin'/name,'package.json':runtime/'package'/name}.get(name,runtime/name)
    if sha(original)!=pinned:raise ValueError(name)
    shutil.copyfile(original,adapter/name)
import sys,zipfile
sys.path.insert(0,str(here.parents[3]))
import desktop_tool_bundle as bundle
context_files,ff_files,tool_lock=bundle.prepare()
tools={'context-mode/'+name:path for name,path in context_files.items()}
notices=target/'freefall/Freefall-notices.zip'
notices.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(notices,'w') as archive:
    for name,path in ff_files.items():
        if name.startswith('freefall/notices/'):
            archive.writestr(zipfile.ZipInfo(name[9:]),path.read_bytes())
        else:
            tools[name]=path
    if not archive.namelist():raise ValueError('Missing Freefall notices')
for relative,path in tools.items():
    (target/relative).parent.mkdir(exist_ok=True)
    shutil.copyfile(path,target/relative)
items={p.relative_to(target).as_posix():sha(p) for p in target.rglob('*') if p.is_file()}
assert set(items)==(set(manifest)-{'patent_rank.py'})|{'offline-chat.py','acp/codex-acp.exe','acp/package.json','acp/LICENSE.txt','freefall/Freefall-notices.zip'}|set(tools)
(here/'local-model.json').write_text(json.dumps(items,sort_keys=True),encoding='utf8')
print(len(items),'files verified')

bundle.check_payload(target/"context-mode",target/"freefall/freefall-view.exe",tool_lock)
bundle.write_lock(here/"local-tools.json",tool_lock)
