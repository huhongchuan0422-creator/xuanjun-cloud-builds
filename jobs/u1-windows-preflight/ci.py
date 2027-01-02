"""Compile the current Windows source before the full QA dependencies arrive."""

import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys


ROOT = Path(__file__).resolve().parents[2]
HOST = ROOT / "work/desktop-center-1219/entitlements/enterprise-windows/build.py"


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"):
        raise SystemExit("Requires the original GitHub-hosted Windows runner")
    work = Path(os.environ["XJ_WORK"])
    version = json.loads((ROOT / "jobs/u1-windows/cloud-inputs.json").read_text("utf-8"))["version"]
    binary = work / "Xuanjun-U1-Preview.exe"
    if stage == "build":
        subprocess.run(["py", "-3.12", "-B", str(HOST), "--u1-hosted-qa",
                        "--u1-version", version, "--output", str(work)], check=True, timeout=360)
    elif stage in {"unpack", "test"}:
        with binary.open("rb") as file:
            if file.read(2) != b"MZ":
                raise ValueError("Compiled client is not a Windows executable")
            file.seek(0)
            checksum = hashlib.file_digest(file, "sha256").hexdigest()
        if stage == "test":
            report = {"revision": os.environ["GITHUB_SHA"], "run": os.environ["GITHUB_RUN_ID"],
                      "version": version, "bytes": binary.stat().st_size, "sha256": checksum,
                      "scope": "Windows source compile only; no installable payload or device test"}
            output = Path(os.environ["XJ_OUT"]) / "u1-windows-compile.json"
            with output.open("x", encoding="utf-8") as file:
                json.dump(report, file, indent=2)
                file.write("\n")
    else:
        raise ValueError("Unexpected cloud stage")


if __name__ == "__main__":
    main(sys.argv[1])
