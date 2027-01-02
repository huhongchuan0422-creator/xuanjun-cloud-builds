"""Restore the pinned combined U1 offline runtime using the original cloud job."""

import importlib.util
import os
from pathlib import Path
import sys


ROOT = Path(__file__).resolve().parents[2]
ORIGINAL = ROOT / "jobs/general-windows-offline/ci.py"
SOURCE = ROOT / "work/acp-integration/family/shared-modules/xj3/windows/candidate/local-ai"


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    spec = importlib.util.spec_from_file_location("general_windows_offline", ORIGINAL)
    recipe = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(recipe)
    recipe.main(stage, source_overrides={name: SOURCE / name for name in ("offline-chat.py", "runtime.py")})


if __name__ == "__main__":
    main(sys.argv[1])
