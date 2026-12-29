"""Restore the original Codex ACP payload from its published package."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
from urllib.request import urlopen


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or
            os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires GitHub-hosted Windows")

    source = Path(__file__).resolve().parents[2]
    native = source / "work/acp-integration/family/shared-modules/xj3/windows"
    manifest = json.loads((native / "local-model.json").read_bytes())
    files = {name: manifest["acp/" + name] for name in ("codex-acp.exe", "package.json", "LICENSE.txt")}
    archive = Path(os.environ["XJ_WORK"]) / "codex-acp-win32-x64-0.16.0.tgz"
    extracted = Path(os.environ["XJ_EXTRACT"])
    if stage == "build":
        url = "https://registry.npmjs.org/@zed-industries/codex-acp-win32-x64/-/codex-acp-win32-x64-0.16.0.tgz"
        with urlopen(url, timeout=60) as response, archive.open("xb") as output:
            shutil.copyfileobj(response, output)
    elif stage == "unpack":
        with tarfile.open(archive, "r:gz") as package:
            for name, checksum in files.items():
                path = extracted / name
                if name == "LICENSE.txt":
                    # The platform npm package omits the license included by the original installer.
                    notice = Path(__file__).with_name(name).relative_to(source).as_posix()
                    original = subprocess.check_output(["git", "show", "HEAD:" + notice], cwd=source)
                    path.write_bytes(original)
                    if digest(path) != checksum:
                        raise ValueError("Original Codex ACP license differs from the desktop manifest")
                    continue
                prefix = "package/bin/" if name == "codex-acp.exe" else "package/"
                member = package.getmember(prefix + name)
                size_valid = member.size == 187467560 if name == "codex-acp.exe" else 0 < member.size <= 1024 * 1024
                if not member.isfile() or not size_valid:
                    raise ValueError("Unexpected Codex ACP package member: " + name)
                with package.extractfile(member) as item, path.open("xb") as output:
                    shutil.copyfileobj(item, output)
                if digest(path) != checksum:
                    raise ValueError("Codex ACP package differs from the desktop manifest: " + name)
    elif stage == "test":
        info = json.loads((extracted / "package.json").read_bytes())
        if (info.get("name"), info.get("version")) != ("@zed-industries/codex-acp-win32-x64", "0.16.0"):
            raise ValueError("Unexpected Codex ACP package metadata")
        output = Path(os.environ["XJ_OUT"])
        for name, checksum in files.items():
            path = output / name
            shutil.copyfile(extracted / name, path)
            if digest(path) != checksum:
                raise ValueError("Codex ACP archive copy mismatch: " + name)
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])

