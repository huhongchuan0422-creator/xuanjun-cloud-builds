"""Build the public source archive and check syntax without running product code."""
import hashlib
import os
import subprocess
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

if os.environ.get('RUNNER_ENVIRONMENT') != 'github-hosted':
    raise SystemExit('GitHub-hosted runner required')

sources = [Path('outputs/bid-review') / name for name in (
    'live23/index.source.html',
    'live23/document.py',
    'live23/engine.py',
    'live23/runner.py',
    'live23/serve.py',
    'real21/forms.py',
    'real21/tech.py',
)]
archive = Path(os.environ['XJ_OUT']) / 'bid-live23-source.zip'
restored = Path(os.environ['XJ_EXTRACT'])
phase = sys.argv[1]
if phase == 'build':
    with ZipFile(archive, 'x') as z:
        for source in sources:
            if not source.is_file() or source.resolve() != source.absolute():
                raise SystemExit(f'Expected a regular source file: {source}')
            z.writestr(ZipInfo(source.as_posix()), source.read_bytes(), ZIP_DEFLATED)
elif phase == 'unpack':
    with ZipFile(archive) as z:
        if z.namelist() != [source.as_posix() for source in sources]:
            raise SystemExit('Unexpected contents')
        z.extractall(restored)
elif phase == 'test':
    for source in sources:
        payload = (restored / source).read_bytes()
        if not payload or payload != source.read_bytes():
            raise SystemExit(f'Archive mismatch: {source}')
        if source.suffix == '.py':
            compile(payload, source.as_posix(), 'exec')
        else:
            page = payload.decode('utf-8-sig')
            if page.count('<script>') != 1 or page.count('</script>') != 1:
                raise SystemExit('Expected a single inline script in the review page')
            script = page.split('<script>', 1)[1].split('</script>', 1)[0]
            if not script.strip():
                raise SystemExit('Empty page script')
            subprocess.run(['node', '--check', '-'], input=script.encode(), check=True)
        print(source.as_posix(), len(payload), hashlib.sha256(payload).hexdigest())
else:
    raise SystemExit('Unknown archive phase')
