"""Cloud-only standalone adapter. No user audio and no microphone."""
import hashlib, os, sys, subprocess, zipfile
from pathlib import Path

assert os.environ.get('XJ_CLOUD_ONLY')=='1' and os.environ.get('GITHUB_ACTIONS')=='true' and sys.platform=='win32'
work, out, extract = (Path(os.environ['XJ_'+n]) for n in ('WORK','OUT','EXTRACT'))
here=Path(__file__).resolve().parent
lib='PeerVoice.dll'
archive=out/'peer-voice.zip'
fx=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
speech=Path(os.environ['ProgramFiles(x86)'])/'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8/System.Speech.dll'
def build(name, source, *refs):
    assert speech.is_file()
    subprocess.run([str(fx/'csc.exe'),'/nologo','/utf8output','/optimize+','/target:' + ('library' if name.endswith('dll') else 'exe'),'/out:'+str(work/name),'/r:'+str(speech),*refs,str(here/source)],check=True,timeout=50)

if sys.argv[1]=='build':
    build(lib,'PeerVoice.cs')
    build('Probe.exe','Probe.cs','/r:'+str(work/lib))
    with zipfile.ZipFile(archive,'w',compression=zipfile.ZIP_DEFLATED) as z:
        for name in (lib,'Probe.exe'):
            z.write(work/name,name)
    print('ARCHIVE',archive.stat().st_size,hashlib.sha256(archive.read_bytes()).hexdigest())
elif sys.argv[1]=='unpack':
    with zipfile.ZipFile(archive) as z:
        assert z.namelist()==[lib,'Probe.exe']
        for name in z.namelist():
            data=z.read(name)
            assert data==(work/name).read_bytes()
            (extract/name).write_bytes(data)
            print('EXTRACT',name,len(data),hashlib.sha256(data).hexdigest())
elif sys.argv[1]=='test':
    res=subprocess.run([str(extract/'Probe.exe')],cwd=extract,timeout=80,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    print(res.stdout.decode('utf8','replace'),flush=True)
    assert res.returncode==0 and res.stdout.count(b'CHECK ')==17
    (out/'probe.log').write_bytes(res.stdout)
else:
    raise ValueError('unknown stage')
