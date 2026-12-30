"""Build the original bid package and the server integration in one archive."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
from zipfile import ZIP_DEFLATED, ZipFile

if os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
    raise SystemExit("GitHub hosted build only")
here = Path(__file__).resolve().parent
out = Path(os.environ["XJ_OUT"])
stage = Path(os.environ["XJ_WORK"]) / "bid-module"
dest = Path(os.environ["XJ_EXTRACT"])
archive = out / "bid-center-rc7.10.zip"
phase = sys.argv[1]
stage.mkdir(exist_ok=True)
if phase not in ("build","unpack","test"):
    raise SystemExit(2)
subprocess.run([sys.executable, "-B", str(here.parent / "bid" / "ci.py"), phase],
               env=dict(os.environ, XJ_OUT=str(stage)), check=True)

if phase == "build":
    module, = stage.glob("bid-*.zip")
    with ZipFile(module) as original, ZipFile(archive, "w", ZIP_DEFLATED) as output:
        manifest = json.loads(original.read("manifest.json"))
        for key, digest in manifest["files"].items():
            body = original.read("bid/" + key)
            if hashlib.sha256(body).hexdigest() != digest:
                raise ValueError("Module input changed")
            output.writestr("bid/" + key, body)
        addon = {}
        for name, source in (("bid_center.py", "entry.py"), ("bid_provider.py", "bid_provider.py")):
            body = (here / source).read_bytes()
            compile(body, name, "exec")
            output.writestr(name, body)
            addon[name] = hashlib.sha256(body).hexdigest()
        manifest["integration"] = addon
        output.writestr("manifest.json",json.dumps(manifest,sort_keys=True))
elif phase == "unpack":
    with ZipFile(archive) as z:
        for name in z.namelist():
            if not (dest / name).resolve().is_relative_to(dest.resolve()):
                raise ValueError("Unexpected package path")
            z.extract(name,dest)
else:
    m=json.loads((dest / "manifest.json").read_bytes())
    for key,digest in m["integration"].items():
        if hashlib.sha256((dest / key).read_bytes()).hexdigest()!=digest:
            raise ValueError("Integration file changed")
