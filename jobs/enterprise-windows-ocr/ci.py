"""Build the original local OCR worker on GitHub-hosted Windows."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import struct
import subprocess
import sys
from urllib.request import urlopen


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SOURCE_PATH = Path("work/enterprise-ocr-check-1223")


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def stage_source(work):
    records = {}
    for name in (HERE / "public-inputs.txt").read_text("utf-8").splitlines():
        relative = Path(name)
        source = ROOT / relative
        if (relative.is_absolute() or ".." in relative.parts or name in records
                or source.resolve(strict=True) != source or not source.is_file()):
            raise ValueError("Unexpected OCR source path: " + name)
        destination = work / "source" / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, destination)
        records[name] = {"bytes": destination.stat().st_size, "sha256": sha(destination)}
    return records


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or
            os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires GitHub-hosted Windows")

    work = Path(os.environ["XJ_WORK"])
    source = work / "source" / SOURCE_PATH
    config = source / "services/ocr_engine"
    published = work / "ocr-dist"
    worker = published / "XuanjunOcr.exe"
    if stage == "build":
        sources = stage_source(work)
        environment = work / "ocr-venv"
        subprocess.run(["py", "-3.12", "-m", "venv", str(environment)], check=True, timeout=90)
        python = str(environment / "Scripts/python.exe")
        constraints = work / "source/jobs/enterprise-windows-ocr/requirements-cloud.txt"
        subprocess.run([python, "-m", "pip", "install", "--only-binary=:all:", "--no-deps", "-r", str(constraints)],
                       check=True, timeout=360)
        subprocess.run([python, "-m", "pip", "check"], check=True, timeout=60)
        version = subprocess.check_output(
            [python, "-c", "import platform; print(platform.python_version()); print(platform.machine())"],
            text=True, timeout=30,
        ).splitlines()
        if len(version) != 2 or version[1].upper() != "AMD64":
            raise ValueError("Expected a Windows x64 Python interpreter")
        manifest = json.loads((config / "model_manifest.json").read_bytes())
        models = source / "models"
        models.mkdir()
        for entry in manifest["model_set"]["files"].values():
            name, url = entry["filename"], entry["url"]
            if Path(name).name != name or not url.startswith("https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/"):
                raise ValueError("Unexpected OCR model source")
            dest = models / name
            with urlopen(url, timeout=90) as response, dest.open("xb") as stream:
                shutil.copyfileobj(response, stream)
            if sha(dest) != entry["sha256"]:
                raise ValueError("OCR model digest mismatch: " + name)
        subprocess.run([python, "-m", "PyInstaller", "--noconfirm", "--clean",
                        "--distpath", str(published), "--workpath", str(work / "ocr-build"),
                        str(source / "XuanjunOcr.spec")], cwd=source, check=True, timeout=600)
        (work / "ocr-build-inputs.json").write_text(
            json.dumps({"sources": sources, "python": version[0], "architecture": version[1]}, indent=2) + "\n",
            encoding="utf-8",
        )
    elif stage == "unpack":
        with worker.open("rb") as executable:
            if executable.read(2) != b"MZ":
                raise ValueError("Expected a Windows OCR executable")
    elif stage == "test":
        invalid_image = b"invalid image"
        result = subprocess.run([str(worker)], input=struct.pack("<I", len(invalid_image)) + invalid_image,
                                capture_output=True, check=True, timeout=120)
        if result.stdout != struct.pack("<I", 0):
            raise ValueError("The local OCR worker did not reject the invalid image")
        output = Path(os.environ["XJ_OUT"])
        license_dir = config / "model_distribution"
        files = {"XuanjunOcr.exe": worker, "XuanjunOcr-NOTICE.md": license_dir / "NOTICE.md",
                 "XuanjunOcr-LICENSE.txt": license_dir / "LICENSE-2.0.txt"}
        for name, path in files.items():
            shutil.copyfile(path, output / name)
        receipt = {
            "revision": os.environ["GITHUB_SHA"], "run": os.environ["GITHUB_RUN_ID"],
            "job": os.environ["GITHUB_JOB"], "sha256": sha(worker), "bytes": worker.stat().st_size,
            "scope": "Hosted OCR build, executable readback and invalid-input protocol check",
            "inputs": json.loads((work / "ocr-build-inputs.json").read_bytes()),
            "files": {name: {"bytes": path.stat().st_size, "sha256": sha(path)}
                      for name, path in files.items()},
        }
        (output / "enterprise-windows-ocr.json").write_text(
            json.dumps(receipt, indent=2) + "\n", encoding="utf8"
        )
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])
