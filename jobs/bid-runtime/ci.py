"""Retain original wheels, including license files, for the isolated bid host."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys
from zipfile import ZipFile

if os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
    raise SystemExit("GitHub hosted build only")
here = Path(__file__).resolve().parent
lock = here / "linux-cp311.lock"
archive = Path(os.environ["XJ_OUT"]) / "bid-runtime-linux-cp311-rc7.7.zip"
dest = Path(os.environ["XJ_EXTRACT"])
stage = Path(os.environ["XJ_WORK"]) / "wheels"
phase = sys.argv[1]


def verify(folder):
    expected = sorted(line.split("sha256:")[1] for line in lock.read_text().splitlines() if line)
    actual = sorted(hashlib.sha256(p.read_bytes()).hexdigest() for p in folder.glob("*.whl"))
    if actual != expected:
        raise ValueError("Wheel inventory does not match the pinned release")


if phase == "build":
    stage.mkdir()
    subprocess.run([sys.executable, "-m", "pip", "download", "--require-hashes",
                    "--only-binary=:all:", "--platform", "manylinux2014_x86_64",
                    "--python-version", "311", "--implementation", "cp", "--abi", "cp311",
                    "--dest", str(stage), "-r", str(lock)], check=True)
    verify(stage)
    with ZipFile(archive, "w") as output:
        for path in [lock, *sorted(stage.glob("*.whl"))]:
            output.writestr(path.name, path.read_bytes())
    print("RUNTIME", archive.stat().st_size, hashlib.sha256(archive.read_bytes()).hexdigest())
elif phase == "unpack":
    with ZipFile(archive) as package:
        for name in package.namelist():
            if Path(name).name != name or not (name == lock.name or name.endswith(".whl")):
                raise ValueError("Unexpected runtime entry")
            package.extract(name, dest)
else:
    if phase != "test" or (dest / lock.name).read_bytes() != lock.read_bytes():
        raise ValueError("Unexpected runtime manifest")
    verify(dest)
