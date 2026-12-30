"""Build the embeddable feature, unpack and verify its manifest on the hosted runner."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
from zipfile import ZipFile, ZIP_DEFLATED

if os.environ.get('RUNNER_ENVIRONMENT')!='github-hosted':
    raise SystemExit("Use GitHub-hosted build")
source=Path(__file__).parent
out=Path(os.environ['XJ_OUT'])
dest=Path(os.environ['XJ_EXTRACT'])
artifact=out/'bid-0.1.0-rc7.7.zip'
files=["__init__.py","bid.css","bid.js","eligibility.py","http_app.py","reader-requirements.txt","reader.py","requirements.txt","service.py","sources.py","store.py","host/entry.js","host/screen.html","host/screen.js","host/BidPane.cs","host/BidPane.java","ocr-requirements.txt","ocr.py","host/overlay.py","center.py","monitor.py","collaboration.py","customer_host.py"]
if sys.argv[1]=='build':
    manifest={}
    with ZipFile(artifact,'w',ZIP_DEFLATED) as z:
        for name in files:
            content=(source/name).read_bytes()
            manifest[name]=hashlib.sha256(content).hexdigest()
            z.writestr('bid/'+name,content)
        z.writestr('manifest.json',json.dumps(dict(commit=os.environ['GITHUB_SHA'],files=manifest)))
elif sys.argv[1]=='unpack':
    with ZipFile(artifact) as z:
        for name in ['manifest.json']+['bid/'+n for n in files]:
            z.extract(name,dest)
elif sys.argv[1]=='test':
    # The shared workflow calls this phase "test". Only package integrity and
    # compilation belong here. Independent acceptance is separate.
    manifest=json.loads((dest/'manifest.json').read_text())
    for name in files:
        p=dest/'bid'/name
        if hashlib.sha256(p.read_bytes()).hexdigest()!=manifest['files'][name]:
            raise SystemExit('manifest mismatch')
        if p.suffix=='.py':
            compile(p.read_bytes(),str(p),'exec')
        if p.suffix=='.js':
            subprocess.run(['node','--input-type=module','--check'],input=p.read_bytes(),check=True)
    subprocess.run([sys.executable,'-m','pip','install','--only-binary=:all:','--target',str(dest/'deps'),'-r',str(dest/'bid/requirements.txt')],check=True)
    print('Feature packaged. Native assembly and independent QA are separate.')
else:
    raise SystemExit(2)
