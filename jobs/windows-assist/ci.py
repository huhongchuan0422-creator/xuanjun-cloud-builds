"""Windows client components, not a substitute for complete MSI or account acceptance."""
import os,sys,subprocess,json,hashlib,zipfile
from pathlib import Path
if os.getenv('RUNNER_ENVIRONMENT')!='github-hosted' or os.getenv('XJ_CLOUD_ONLY')!='1' or os.getenv('RUNNER_OS')!='Windows':
    raise SystemExit('Windows GitHub-hosted runner required')
root=Path(__file__).resolve().parent
work,out,extract,log=(Path(os.environ['XJ_'+k]) for k in ('WORK','OUT','EXTRACT','LOG'))
temp=Path(os.environ['RUNNER_TEMP'])
def digest(f):
    with f.open('rb') as stream:return hashlib.file_digest(stream,'sha256').hexdigest()
def run(cmd,cwd=root):
    subprocess.run(cmd,cwd=cwd,check=True,timeout=1800)
if sys.argv[1]=='build':
    os.environ['HOST_KIND']=os.environ['RUNNER_ENVIRONMENT']
    run(['pwsh','-NoProfile','-NonInteractive','-File',root/'check.ps1'])
    run([sys.executable,'-I','-B',root/'freefall.py'])
    ff=temp/'ff/freefall-0.3.2'
    helper=ff/'clients/target/release/freefall-view.exe'
    files={'Checks.exe':temp/'Checks.exe','Decision.exe':temp/'Decision.exe','freefall-view.exe':helper,'Freefall-LICENSE.txt':ff/'LICENSE'}
    with zipfile.ZipFile(work/'stage.zip','w',compression=zipfile.ZIP_DEFLATED) as z:
        for name,f in files.items():z.write(f,name)
    manifest={k:dict(bytes=v.stat().st_size,sha256=digest(v)) for k,v in files.items()}
    (work/'payload.json').write_text(json.dumps(manifest,indent=2),'utf8')
    print('COMPILED',json.dumps(manifest))
elif sys.argv[1]=='unpack':
    manifest=json.loads((work/'payload.json').read_text('utf8'))
    with zipfile.ZipFile(work/'stage.zip') as z:
        assert sorted(z.namelist())==sorted(manifest)
        for name,record in manifest.items():
            assert Path(name).name==name
            dst=extract/name
            dst.write_bytes(z.read(name))
            assert dst.stat().st_size==record['bytes'] and digest(dst)==record['sha256']
    print('VERIFIED',len(manifest),'members')
elif sys.argv[1]=='test':
    helper=extract/'freefall-view.exe'
    os.environ['FIXTURE_HELPER_HASH']=digest(helper).upper()
    run([extract/'Decision.exe',extract/'Checks.exe'],extract)
    run([extract/'Checks.exe'],extract)
    run([extract/'Checks.exe','chooser'],extract)
    for args in ([],['0','1','1'],['1','0','1']):
        r=subprocess.run([helper]+args,capture_output=True,timeout=20)
        assert r.returncode==2 and not r.stdout
    print('PASS Freefall refused missing or invalid bindings')
    (extract/'freefall').mkdir()
    import shutil
    shutil.copyfile(helper,extract/'freefall/freefall-view.exe')
    assert digest(helper)==digest(extract/'freefall/freefall-view.exe')
    failed=[]
    for stage in ('synthetic','enterprise','general'):
        os.environ['ASSIST_FIXTURE']=stage
        try:
            print('NATIVE_FIXTURE',stage,flush=True)
            run([extract/'Checks.exe',stage]+([helper] if stage=='synthetic' else []),extract)
        except subprocess.CalledProcessError:
            failed.append(stage)
    if failed:
        raise RuntimeError('Native failures: '+','.join(failed))
    record=dict(consent='isolated Windows enterprise and general WPF preview controls, synthetic host dependencies, desktop dimensions, named click, input, switch, revoke; account scope stubbed, no external model or OCR, speech off',chooser='WPF cancel, revoke, stop handoff, direct choice',skydive='manifest fixtures and simulated dispatch only',freefall='native capture, click, field, visual change, stop, rebind',desktop='in-memory Windows virtual display capture in clean job',component='windows-assist',scope='Isolated desktop in memory. Two synthetic targets, no frame upload. No ChatGPT sign-in or live Skydive, no billing, no customer account.',commit=os.environ['GITHUB_SHA'],run=os.environ['GITHUB_RUN_ID'],members=json.loads((work/'payload.json').read_text('utf8')),inputs=json.loads((temp/'assist-receipt/sources.json').read_text('utf-8-sig')))
    (out/'windows-assist.json').write_text(json.dumps(record,indent=2),'utf-8')
else:raise SystemExit('unknown step')