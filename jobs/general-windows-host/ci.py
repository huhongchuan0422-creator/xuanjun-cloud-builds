"""Compile the original general Windows client on a hosted Windows runner."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or
            os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires a GitHub-hosted Windows runner")

    root = Path(__file__).resolve().parents[2]
    native = root / "work/acp-integration/family/shared-modules/xj3/windows"
    version = "0.1.157"
    executable = Path(os.environ["XJ_WORK"]) / "Xuanjun.exe"
    if stage == "build":
        cloud_environment = dict(os.environ, XJ_CLOUD_ONLY="1")
        subprocess.run(["node", "../sync.cjs", "sync", "--native-only"], cwd=native,
                       env=cloud_environment, check=True, timeout=60)
        original = (native / "build.ps1").read_text("utf-8-sig")
        sync = "& node ../sync.cjs"
        if original.count(sync) != 1:
            raise ValueError("Original compiler sync entry changed")
        compiler = native / "cloud-native-build.ps1"
        compiler.write_text(original.replace(sync, sync + " check --native-only"), "utf-8-sig")
        subprocess.run(["pwsh", "-NoProfile", "-File", str(compiler),
                        "-ProductVersion", version, "-OutputFile", str(executable)],
                       cwd=native, env=cloud_environment, check=True, timeout=180)
    elif stage == "unpack":
        if not executable.is_file():
            raise FileNotFoundError(executable)
    elif stage == "test":
        sys.path.insert(0, str(root / "work/desktop-center-1219/entitlements/enterprise-windows"))
        from build import verify_native_ui

        verify_native_ui(executable)
        output = Path(os.environ["XJ_OUT"])
        candidate = output / executable.name
        shutil.copyfile(executable, candidate)
        with executable.open("rb") as compiled, candidate.open("rb") as archived:
            checksum = hashlib.file_digest(archived, "sha256").hexdigest()
            if checksum != hashlib.file_digest(compiled, "sha256").hexdigest():
                raise RuntimeError("Candidate copy changed the verified host")
        receipt = {"revision": os.environ["GITHUB_SHA"], "version": version,
                   "bytes": candidate.stat().st_size, "sha256": checksum,
                   "scope": "Native host compile and static UI verification only"}
        (output / "general-windows-host.json").write_text(
            json.dumps(receipt, indent=2) + "\n", encoding="utf8"
        )
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])
