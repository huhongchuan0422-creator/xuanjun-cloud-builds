import os
import sys
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

if os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
    raise SystemExit("GitHub hosted build only")
source = Path(__file__).resolve().parent
out = Path(os.environ["XJ_OUT"]) / "bid-catalog-1.zip"
dest = Path(os.environ["XJ_EXTRACT"])
files = ("catalog.py", "requirements.txt")
if sys.argv[1] == "build":
    with ZipFile(out, "w", ZIP_DEFLATED) as bundle:
        for name in files:
            bundle.write(source/name, name)
elif sys.argv[1] == "unpack":
    with ZipFile(out) as bundle:
        if tuple(bundle.namelist()) != files:
            raise ValueError("Unexpected contents")
        bundle.extractall(dest)
elif sys.argv[1] == "test":
    if any((source/name).read_bytes() != (dest/name).read_bytes() for name in files):
        raise ValueError("Archive contents changed")
    compile((dest/'catalog.py').read_bytes(), 'catalog.py', 'exec')
else:
    raise SystemExit(2)
