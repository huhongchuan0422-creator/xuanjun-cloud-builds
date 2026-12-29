"""Build the original native meeting media helper on hosted Windows."""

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
        raise SystemExit("Requires GitHub-hosted Windows")

    root = Path(__file__).resolve().parents[2]
    source = root / "work/desktop-center-1219/entitlements/enterprise-windows/native-meeting"
    work = Path(os.environ["XJ_WORK"])
    published = work / "media"
    project = source / "XuanjunMeetingMedia.csproj"
    helper = published / "XuanjunMeetingMedia.exe"
    if stage == "build":
        subprocess.run(["dotnet", "publish", str(project), "-c", "Release", "-r", "win-x64",
                        "--self-contained", "true", "-p:PublishSingleFile=true",
                        "-p:IncludeNativeLibrariesForSelfExtract=true", "-o", str(published)],
                       cwd=source, check=True, timeout=480)
    elif stage == "unpack":
        if not helper.is_file() or (published / "XuanjunMeetingMedia.runtimeconfig.json").exists():
            raise ValueError("Expected the original self-contained single-file media helper")
    elif stage == "test":
        with helper.open("rb") as executable:
            if executable.read(2) != b"MZ":
                raise ValueError("Expected a Windows executable")
            executable.seek(0)
            checksum = hashlib.file_digest(executable, "sha256").hexdigest()
        assets = json.loads((source / "obj/project.assets.json").read_text("utf-8-sig"))
        packages = sorted(name for name, row in assets["libraries"].items() if row["type"] == "package")
        for package in ("SIPSorcery/10.0.24", "SIPSorceryMedia.Windows/10.0.24"):
            if package not in packages:
                raise ValueError("Pinned media package not restored: " + package)
        notice = source / "THIRD-PARTY-NOTICES.txt"
        notice_lines = notice.read_text("utf-8-sig").splitlines()
        covered = {line.split(maxsplit=1)[0] for line in notice_lines if line.strip()}
        missing = set(packages) - covered
        if missing:
            raise ValueError("Original notices do not cover: " + ", ".join(sorted(missing)))
        output = Path(os.environ["XJ_OUT"])
        for file in (helper, notice):
            shutil.copyfile(file, output / file.name)
        result = {"revision": os.environ["GITHUB_SHA"], "file": helper.name, "sha256": checksum,
                  "bytes": helper.stat().st_size, "packages": packages,
                  "scope": "Build candidate with notices. Media runtime and MSI integration require verification."}
        (output / "enterprise-windows-media.json").write_text(
            json.dumps(result, indent=2) + "\n", encoding="utf8"
        )
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])
