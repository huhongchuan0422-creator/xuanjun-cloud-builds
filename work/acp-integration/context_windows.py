"""Stage the pinned Windows Context Mode stdio server, including its private Node runtime."""
import hashlib, json, os, shutil, subprocess, tempfile, tarfile, urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
PROBE = HERE / 'context-mode-stdio-probe.mjs'
if not PROBE.is_file():
    PROBE = HERE.parent / 'tc248-four-route-admission/context-mode-stdio-probe.mjs'
VERSION='2.2.25'
ARCHIVE_SHA='d452c9240299760a2fedfa1ee28b48fa2e25bb20ef8dd50e641ca6584f90d7ac'
DIGESTS = {
    'node.exe':'3602f2bb1a10f2cbab4c36886218a33c1ab3db87290e73b033c46c77147d0237',
    'node-LICENSE.txt':'148eacf7863ef4329224a29398623077200a27194aa075569faf4a0a85566ca5',
    'server.mjs':'881ba519669278740b52671e07be4220c67fc0e9933bedb13d44367723a1104e',
    'package.json':'6efa9e348f7c9e4e41581ec4f51f0e115f61a08c4e273be31f9f768a4f06397b',
    'LICENSE':'92f11a867c41c9e575ccb978ff205ae2011c244a14aa3c576e914e537105caa0',
}

def pinned_server():
    if os.environ.get('XJ_CONTEXT_SOURCE'):
        return Path(os.environ['XJ_CONTEXT_SOURCE'])
    root=Path(os.environ['LOCALAPPDATA'])/'Xuanjun-UI-QA-cache/tool-upstream'
    root.mkdir(parents=True,exist_ok=True)
    base=root/('context-'+VERSION+'-'+ARCHIVE_SHA[:16])
    if base.is_dir():return base
    archive=root/('context-'+ARCHIVE_SHA+'.tgz')
    with tempfile.TemporaryDirectory(dir=root) as tmp:
        stage=Path(tmp)/'payload'
        stage.mkdir()
        if not archive.exists():
            url='https://github.com/mksglu/context-mode/releases/download/v'+VERSION+'/context-mode.tar.gz'
            with urllib.request.urlopen(url,timeout=30) as reply:
                raw=reply.read(32*1024*1024)
            if hashlib.sha256(raw).hexdigest()!=ARCHIVE_SHA:raise ValueError('Context Mode download mismatch')
            part=Path(tmp)/'asset.tgz'
            part.write_bytes(raw)
            part.replace(archive)
        if hashlib.sha256(archive.read_bytes()).hexdigest()!=ARCHIVE_SHA:raise ValueError('Context Mode archive mismatch')
        with tarfile.open(archive,'r:gz') as tg:
            for name in ('server.mjs','package.json','LICENSE'):
                member=tg.getmember('./'+name)
                if not member.isfile() or member.size>16*1024*1024:raise ValueError('Unexpected Context Mode member')
                data=tg.extractfile(member).read()
                if hashlib.sha256(data).hexdigest()!=DIGESTS[name]:raise ValueError('Context Mode file mismatch')
                (stage/name).write_bytes(data)
        try:stage.rename(base)
        except FileExistsError:pass
    return base

def sources():
    base=pinned_server()
    files={name:base/name for name in DIGESTS}
    files['node.exe']=Path(os.environ.get('XJ_NODE_SOURCE',Path(os.environ['ProgramFiles'])/'nodejs/node.exe'))
    files['node-LICENSE.txt']=HERE/'node-v24.19.0-LICENSE.txt'
    verify(files)
    return files

def verify(files,version=VERSION,digests=DIGESTS):
    if set(digests)!=set(DIGESTS):raise ValueError('Incomplete Context Mode bundle')
    for name,digest in digests.items():
        if hashlib.sha256(files[name].read_bytes()).hexdigest()!=digest:
            raise ValueError('Unexpected Context Mode component '+name)
    if json.loads(files['package.json'].read_text('utf8'))['version']!=version:
        raise ValueError('Unexpected Context Mode version')

def probe(folder,version=VERSION,digests=DIGESTS):
    verify({name:folder/name for name in DIGESTS},version,digests)
    with tempfile.TemporaryDirectory() as tmp:
        env={k:os.environ[k] for k in ('SystemRoot','WINDIR','ComSpec')}
        env.update({k:tmp for k in ('TEMP','TMP','HOME','USERPROFILE','APPDATA','LOCALAPPDATA')})
        env.update(PATH=str(Path(env['WINDIR'])/'System32'),XJ_CONTEXT_ROUNDTRIP='1')
        node=folder/'node.exe'
        result=subprocess.run([node,PROBE,
                               node,folder/'server.mjs','--agent','codex'],env=env,cwd=tmp,check=True,
                              stdout=subprocess.PIPE,text=True,timeout=25)
        return dict(json.loads(result.stdout),indexSearch=True,packageVersion=version)

if __name__=='__main__':
    with tempfile.TemporaryDirectory() as tmp:
        for name,source in sources().items():
            shutil.copyfile(source,Path(tmp)/name)
        print(probe(Path(tmp)))
