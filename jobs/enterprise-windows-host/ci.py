"""Compile the original Enterprise Windows host without installer inputs."""

import json
import os
from pathlib import Path
import sys


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or
            os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires a GitHub-hosted Windows runner")

    root = Path(__file__).resolve().parents[2]
    sys.path.insert(0, str(root / "work/desktop-center-1219/entitlements/enterprise-windows"))
    import build

    executable = Path(os.environ["XJ_WORK"]) / "Enterprise.exe"
    if stage == "build":
        build.compile_host(executable, stage_ocr=False)
    elif stage == "unpack":
        # This job compiles a loose executable. There is no installer to extract.
        if not executable.is_file():
            raise FileNotFoundError(executable)
    elif stage == "test":
        build.verify_native_ui(executable)
        receipt = {
            "revision": os.environ["GITHUB_SHA"],
            "version": build.version,
            "bytes": executable.stat().st_size,
            "sha256": build.sha(executable),
            "scope": "Native host compile and static UI verification only",
        }
        (Path(os.environ["XJ_OUT"]) / "enterprise-windows-host.json").write_text(
            json.dumps(receipt, indent=2) + "\n", encoding="utf8"
        )
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])

