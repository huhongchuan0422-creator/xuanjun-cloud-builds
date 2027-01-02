"""Recreate the unchanged U1 Context Mode dependency on the original hosted worker."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from urllib.request import urlopen
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[2]
INTEGRATION = ROOT / "work/acp-integration"
NATIVE = INTEGRATION / "family/shared-modules/xj3/windows"
NODE_URL = "https://nodejs.org/dist/v24.19.0/win-x64/node.exe"
NODE_LICENSE = "work/acp-integration/node-v24.19.0-LICENSE.txt"
ARCHIVE = "u1-tools.zip"


def assemble(work, expected, updates):
    node = work / "node.exe"
    with urlopen(NODE_URL, timeout=90) as response, node.open("xb") as file:
        shutil.copyfileobj(response, file)
    notice = work / "node-LICENSE.txt"
    notice.write_bytes(subprocess.check_output(["git", "show", "HEAD:" + NODE_LICENSE], cwd=ROOT))
    if (updates.file_digest(node) != expected["digests"]["node.exe"]
            or updates.file_digest(notice) != expected["digests"]["node-LICENSE.txt"]):
        raise ValueError("Context Mode Node inputs differ from the reviewed pins")
    os.environ.update(XJ_NODE_SOURCE=str(node), XJ_NODE_LICENSE_SOURCE=str(notice))
    version = expected["version"]
    release = updates.metadata(updates.GH + updates.REPOS["context"] + "/releases/tags/v" + version)
    if release["tag_name"] != "v" + version or release["draft"] or release["prerelease"]:
        raise ValueError("Expected the reviewed stable Context Mode release")
    result = updates.stage_context(work, version, release, None, expected)
    folder = Path(result["folder"])
    with ZipFile(work / ARCHIVE, "x") as archive:
        for name in sorted(expected["digests"]):
            archive.write(folder / name, "local-ai/context-mode/" + name)


def verify(work, expected):
    files = {"local-ai/context-mode/" + name: digest for name, digest in expected["digests"].items()}
    with ZipFile(work / ARCHIVE) as archive:
        if sorted(archive.namelist()) != sorted(files):
            raise ValueError("Unexpected U1 Context Mode archive layout")
        for name, digest in files.items():
            with archive.open(name) as file:
                if hashlib.file_digest(file, "sha256").hexdigest() != digest:
                    raise ValueError("U1 Context Mode archive differs from the reviewed lock: " + name)


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    sys.path.insert(0, str(INTEGRATION))
    import desktop_tool_updates as updates

    expected = json.loads((NATIVE / "local-tools.json").read_bytes())["context"]
    model = json.loads((NATIVE / "local-model.json").read_bytes())
    if {name.removeprefix("context-mode/"): digest for name, digest in model.items()
            if name.startswith("context-mode/")} != expected["digests"]:
        raise ValueError("Installer and tool locks disagree about U1 Context Mode")
    work = Path(os.environ["XJ_WORK"])
    if stage == "build":
        assemble(work, expected, updates)
    elif stage in {"unpack", "test"}:
        verify(work, expected)
        if stage == "test":
            output = Path(os.environ["XJ_OUT"])
            shutil.copyfile(work / ARCHIVE, output / ARCHIVE)
            (output / "local-tools.json").write_text(
                json.dumps({"context": expected}, indent=2) + "\n", encoding="utf8")
    else:
        raise ValueError("Unexpected build stage")


if __name__ == "__main__":
    main(sys.argv[1])
