"""Public QA only. Never upload audio, credentials or user data."""
from pathlib import Path
import hashlib, os, subprocess, sys, tempfile, urllib.request, urllib.parse, zipfile
if (os.getenv("RUNNER_ENVIRONMENT"),os.getenv("RUNNER_OS"),os.getenv("XJ_CLOUD_ONLY")) != ("github-hosted","Linux","1"):
    raise SystemExit("Requires the public GitHub-hosted Linux workflow")
work,ex,out=[Path(os.environ['XJ_'+k]) for k in ('WORK','EXTRACT','OUT')]
base=Path(__file__).resolve().parent
archive=work/'voice-check.zip'
py=work/'venv/bin/python'
def command(*args,timeout=480):
    subprocess.run(args,check=True,timeout=timeout)
def source():
    # David S. Hwang, 2018-05-29, CC BY-SA 4.0. See NOTICE.md.
    name='Zh,_cmn,_cyuc,_Chongqing_dialect,_维基百科,_自由的百科全书.opus'
    for safe in (',',''):
        url='https://upload.wikimedia.org/wikipedia/commons/f/fd/'+urllib.parse.quote(name,safe=safe)
        try:
            req=urllib.request.Request(url,headers={'User-Agent':'XuanjunSpeechQA/1.0 (https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds)'})
            with urllib.request.urlopen(req,timeout=35) as res:
                assert urllib.parse.urlsplit(res.url).hostname=='upload.wikimedia.org'
                content=res.read(70000)
            assert hashlib.sha256(content).hexdigest()=='d91bf3dd7def1c6ffda51400640574a51f2d79052729ca059c122363f78a80ef' and len(content)==39353 and content[:4]==b'OggS' and b'OpusHead' in content[:120]
            print("SOURCE",len(content),hashlib.sha256(content).hexdigest(),flush=True)
            return content
        except Exception as err:
            print("SOURCE_STATUS",type(err).__name__,getattr(err,'code',0),flush=True)
    raise RuntimeError('no verified voice fixture')
def pip(*args):
    command(py,'-m','pip','install','-q','--disable-pip-version-check','--no-cache-dir',*args,timeout=750)
stage=sys.argv[1]
if stage=='build':
    audio=source()
    with zipfile.ZipFile(archive,'w') as z:
        z.writestr('input.opus',audio)
        z.write(base/'probe.py','probe.py')
    (work/'expected').write_text(hashlib.sha256(audio).hexdigest())
    command(sys.executable,'-m','venv',work/'venv')
    pip('aiortc==1.14.0','av==16.0.1','numpy==2.2.6')
elif stage=='unpack':
    with zipfile.ZipFile(archive) as z:
        assert z.namelist()==['input.opus','probe.py']
        for n in z.namelist():
            (ex/n).write_bytes(z.read(n))
    assert (ex/'probe.py').read_bytes()==(base/'probe.py').read_bytes()
    assert hashlib.sha256((ex/'input.opus').read_bytes()).hexdigest()==(work/'expected').read_text()
elif stage=='test':
    command(py,'-IB',ex/'probe.py','wire',timeout=60)
    pip('--index-url','https://download.pytorch.org/whl/cpu','torch==2.8.0+cpu','torchaudio==2.8.0+cpu','torchvision==0.23.0+cpu')
    pip('qwen-asr==0.0.6','numpy==2.2.6','huggingface-hub==0.36.0')
    command(py,'-IB',ex/'probe.py','asr',timeout=780)
else:
    raise SystemExit(2)
