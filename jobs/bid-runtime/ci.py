"""Retain original wheels, including license files, for the isolated bid host."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys
from urllib.request import urlopen
from zipfile import ZipFile

if os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
    raise SystemExit("GitHub hosted build only")
here = Path(__file__).resolve().parent
lock = here / "linux-cp311.lock"
archive = Path(os.environ["XJ_OUT"]) / "bid-runtime-linux-cp311-rc7.8.zip"
dest = Path(os.environ["XJ_EXTRACT"])
stage = Path(os.environ["XJ_WORK"]) / "wheels"
phase = sys.argv[1]
revision = "87416418657359cb625c412a48b6e1d6d41c29bd"
models = {
    "LICENSE": (11358, "d645695673349e3947e8e5ae42332d0ac3164cd7"),
    "eng.traineddata": (4113088, "bbef4675053b5b468cdb477053e28b1c698ba08e"),
    "chi_sim.traineddata": (2469156, "388bac276d033d06e5ed5ba7a7ad14ae58f97dab"),
}


def check_model(name, data):
    size, blob = models[name]
    if len(data) != size or hashlib.sha1(f"blob {size}\0".encode() + data).hexdigest() != blob:
        raise ValueError("Unexpected model revision")
    print(name, size, hashlib.sha256(data).hexdigest())


def verify(folder):
    expected = sorted(line.split("sha256:")[1] for line in lock.read_text().splitlines() if line)
    actual = sorted(hashlib.sha256(p.read_bytes()).hexdigest() for p in folder.glob("*.whl"))
    if actual != expected:
        raise ValueError("Wheel inventory does not match the pinned release")


if phase == "build":
    stage.mkdir()
    subprocess.run([sys.executable, "-m", "pip", "download", "--require-hashes",
                    "--only-binary=:all:", "--platform", "manylinux2014_x86_64",
                    "--platform", "manylinux_2_27_x86_64",
                    "--python-version", "311", "--implementation", "cp", "--abi", "cp311",
                    "--dest", str(stage), "-r", str(lock)], check=True)
    verify(stage)
    with ZipFile(archive, "w") as output:
        for path in [lock, *sorted(stage.glob("*.whl"))]:
            output.writestr(path.name, path.read_bytes())
        for name, (size, _) in models.items():
            with urlopen(f"https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/{revision}/{name}", timeout=45) as response:
                data = response.read(size + 1)
            check_model(name, data)
            output.writestr("tessdata/" + name, data)
    print("RUNTIME", archive.stat().st_size, hashlib.sha256(archive.read_bytes()).hexdigest())
elif phase == "unpack":
    with ZipFile(archive) as package:
        for name in package.namelist():
            if name.startswith("tessdata/") and name[9:] in models:
                check_model(name[9:], package.read(name))
            elif Path(name).name != name or not (name == lock.name or name.endswith(".whl")):
                raise ValueError("Unexpected runtime entry")
            package.extract(name, dest)
else:
    if phase != "test" or (dest / lock.name).read_bytes() != lock.read_bytes():
        raise ValueError("Unexpected runtime manifest")
    verify(dest)
    for name in models:
        check_model(name, (dest / "tessdata" / name).read_bytes())
