"""Resolve one pair at build time. Never replace a running user's helpers."""
import hashlib
import json
import os
import subprocess
from pathlib import Path
import context_windows as ctx
import desktop_tool_updates as updates
import freefall_windows as ff

ROOT=Path(os.environ['LOCALAPPDATA'])/'Xuanjun-UI-QA-cache/tool-upstream'
FF_FLOOR='0.3.2'
FF_SOURCE='96be7da7a9ab3643c61a21a8507a58efcf0744543b7721156e44366e8d649037'
CTX_FLOOR=ctx.VERSION
CTX_DIGESTS=ctx.DIGESTS.copy()

def digest(file):
    with Path(file).open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()

def prepare(*,offline=False,pinned=None,diagnostics=False,reviewed=None):
    # Only build workers access upstream. The installed app consumes its signed host release.
    offline=offline or os.environ.get('XJ_USE_VERIFIED_TOOL_CACHE')=='1'
    result=({key:updates.previous_candidate(ROOT.resolve(),key) for key in ('context','freefall')}
            if offline else updates.refresh(pinned=pinned, diagnostics=diagnostics,reviewed=reviewed))
    c=result.get('context')
    f=result.get('freefall')
    if not c or not f:
        raise RuntimeError('No verified component pair; keep the previous desktop release')
    lock={'context':{k:c[k] for k in ('version','digests','sourceSha256')},
          'freefall':{k:f[k] for k in ('version','sha256','sourceSha256','licenseSha256')}}
    if reviewed is not None and lock!=reviewed:
        raise ValueError('Staged helpers differ from the reviewed U1 inputs')
    for item,floor,sha in [(c,CTX_FLOOR,ctx.ARCHIVE_SHA),(f,FF_FLOOR,FF_SOURCE)]:
        if updates.semver(item['version'])<updates.semver(floor):
            raise ValueError('Component downgrade refused')
        if item['version']==floor and item['sourceSha256']!=sha:
            raise ValueError('Changed source for pinned version')
    if c['version']==CTX_FLOOR and c['digests']!=CTX_DIGESTS:
        raise ValueError('Changed Context Mode payload')
    if c['digests']['node.exe']!=CTX_DIGESTS['node.exe'] or c['digests']['LICENSE']!=CTX_DIGESTS['LICENSE']:
        raise ValueError('Runtime or license changed')
    context={name:Path(c['folder'])/name for name in CTX_DIGESTS}
    if any(digest(file)!=c['digests'][name] for name,file in context.items()):
        raise ValueError('Context Mode stage mismatch')
    if digest(f['exe'])!=f['sha256'] or digest(f['license'])!=f['licenseSha256']:
        raise ValueError('Freefall stage mismatch')
    ff.check(Path(f['exe']))
    files={'freefall/freefall-view.exe':Path(f['exe']),'freefall/LICENSE':Path(f['license'])}
    for notice in f['notices']:
        file=Path(notice).resolve(strict=True)
        if not file.is_relative_to(ROOT.resolve()) or not file.name.upper().startswith(('LICENSE','COPYING','NOTICE')):
            raise ValueError('Unexpected notice')
        files['freefall/notices/'+file.parent.name+'/'+file.name]=file
    if len(files)<3:raise ValueError('Freefall notices missing')
    return context,files,lock

def write_lock(path,lock):
    updates.atomic(Path(path),json.dumps(lock,sort_keys=True,separators=(',',':')).encode('ascii'))

def check_assembly(binary,lock):
    code="""
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::ReflectionOnlyLoadFrom($env:XJ_PACKAGE_EXE)
$s=$a.GetManifestResourceStream('xj.desktop.tools.json')
if(!$s){throw 'Desktop component lock missing'}
try{[Console]::Write([IO.StreamReader]::new($s).ReadToEnd())}finally{$s.Dispose()}
"""
    res=subprocess.run([str(Path(os.environ['WINDIR'])/'System32/WindowsPowerShell/v1.0/powershell.exe'),
                        '-NoProfile','-NonInteractive','-Command',code],env=dict(os.environ,XJ_PACKAGE_EXE=str(Path(binary).resolve())),
                       check=True,stdout=subprocess.PIPE,timeout=40)
    if json.loads(res.stdout)!=lock:
        raise ValueError('Embedded tool manifest differs from packaged helpers')

def check_payload(context,helper,lock):
    if digest(helper)!=lock['freefall']['sha256']:
        raise ValueError('Freefall readback mismatch')
    ff.check(Path(helper))
    record=lock['context']
    report=ctx.probe(Path(context),record['version'],record['digests'])
    if report['version']!=record['version'] or not report['indexSearch']:
        raise ValueError('Context Mode round trip mismatch')
    return report
