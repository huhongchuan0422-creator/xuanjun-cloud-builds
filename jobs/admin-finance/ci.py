"""Package the existing finance overlay. No ledger transactions are run here."""
import os
from pathlib import Path
import subprocess
import sys
from zipfile import ZipFile, ZIP_DEFLATED

source = Path(__file__).parent
archive = Path(os.environ['XJ_OUT']) / 'admin-finance-refund.zip'
output = Path(os.environ['XJ_EXTRACT'])
files = ('statement_overlay.py', 'service_order_refund_delta.py', 'service_order_refund_live_source.py', 'service_order_refund_live_ui.js')
phase = sys.argv[1]
if phase == 'build':
    with ZipFile(archive, 'x', ZIP_DEFLATED) as bundle:
        for name in files:
            bundle.write(source / name, name)
elif phase == 'unpack':
    with ZipFile(archive) as bundle:
        if tuple(bundle.namelist()) != files or bundle.testzip() is not None:
            raise ValueError('Finance overlay contents changed')
        bundle.extractall(output)
elif phase == 'test':
    for name in files:
        path = output / name
        if path.read_bytes() != (source / name).read_bytes():
            raise ValueError(name)
        if name.endswith('.py'):
            compile(path.read_bytes(), name, 'exec')
        else:
            subprocess.run(['node', '--check', str(path)], check=True)
else:
    raise ValueError(phase)

