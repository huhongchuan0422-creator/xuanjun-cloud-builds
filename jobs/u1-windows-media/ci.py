"""Build the reviewed native U1 meeting sidecar on GitHub-hosted Windows."""

import os
from pathlib import Path
import shutil
import sys


ROOT = Path(__file__).resolve().parents[2]
HOST = ROOT / "work/desktop-center-1219/entitlements/enterprise-windows"
REVIEW = ROOT / "work/four-client-handoff/u1-223/meeting-mic-media"
LOCK = REVIEW / "u1-meeting-packages.lock.json"
LOCK_SHA256 = "169f693572d630a5db16a3ce9a8fc34b2590eb971e870500402d448b172c8a0d"
SDK = "10.0.405"


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    sys.path.insert(0, str(HOST))
    import u1_media

    published = Path(os.environ["XJ_WORK"]) / "native-meeting"
    source = HOST / "native-meeting"
    if u1_media.sha(LOCK) != LOCK_SHA256:
        raise ValueError("Native meeting dependency lock does not match the reviewed source")
    if stage == "build":
        u1_media.publish(source, published, reviewed_lock=LOCK, sdk_version=SDK)
    elif stage in {"unpack", "test"}:
        files = u1_media.verify(published, published / u1_media.RECEIPT, source)
        with (published / "XuanjunMeetingMedia.exe").open("rb") as binary:
            if binary.read(2) != b"MZ":
                raise ValueError("Expected a Windows native meeting executable")
        if stage == "test":
            output = Path(os.environ["XJ_OUT"])
            for name in (*files, u1_media.PACKAGE_LOCK, u1_media.RECEIPT):
                shutil.copyfile(published / name, output / name)
    else:
        raise ValueError("Unexpected build stage")


if __name__ == "__main__":
    main(sys.argv[1])
