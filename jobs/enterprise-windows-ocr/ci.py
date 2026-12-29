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


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or
            os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires GitHub-hosted Windows")

    root = Path(__file__).resolve().parents[2]
    source = root / "work/enterprise-ocr-check-1223"
    config = source / "services/ocr_engine"
    work = Path(os.environ["XJ_WORK"])
    published = work / "ocr-dist"
    worker = published / "XuanjunOcr.exe"
    if stage == "build":
        subprocess.run([sys.executable, "-m", "pip", "install", "-r", str(config / "requirements.txt"),
                        "PyInstaller==6.22.3", "pyinstaller-hooks-contrib==2026.11"],
                       cwd=source, check=True, timeout=360)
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
        subprocess.run([sys.executable, "-m", "PyInstaller", "--noconfirm", "--clean",
                        "--distpath", str(published), "--workpath", str(work / "ocr-build"),
                        str(source / "XuanjunOcr.spec")], cwd=source, check=True, timeout=600)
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
        receipt = {"revision": os.environ["GITHUB_SHA"], "sha256": sha(worker),
                   "bytes": worker.stat().st_size, "scope": "Local OCR process invalid-input smoke"}
        (output / "enterprise-windows-ocr.json").write_text(
            json.dumps(receipt, indent=2) + "\n", encoding="utf8"
        )
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])
