"""Archive the public review source only. This does not exercise the UI."""
import os
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

if os.environ.get('RUNNER_ENVIRONMENT') != 'github-hosted':
    raise SystemExit('GitHub-hosted runner required')

source = Path('outputs/bid-review/live23/index.source.html')
archive = Path(os.environ['XJ_OUT']) / 'bid-page-review.zip'
restored = Path(os.environ['XJ_EXTRACT']) / source.name
phase = sys.argv[1]
if phase == 'build':
    if source.is_symlink() or not source.is_file():
        raise SystemExit('Expected a regular HTML source file')
    with ZipFile(archive, 'x', ZIP_DEFLATED) as z:
        z.write(source, source.name)
elif phase == 'unpack':
    with ZipFile(archive) as z:
        if z.namelist() != [source.name]:
            raise SystemExit('Unexpected contents')
        restored.write_bytes(z.read(source.name))
elif phase == 'test':
    import hashlib
    payload = restored.read_bytes()
    if not payload or payload != source.read_bytes():
        raise SystemExit('Archive mismatch')
    print(source.name, len(payload), hashlib.sha256(payload).hexdigest())
else:
    raise SystemExit('Unknown archive phase')
