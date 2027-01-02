"""Prepare the original Context Mode and Freefall pair in hosted Windows."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from urllib.request import urlopen
from zipfile import ZipFile


def main(stage, *, pinned=None, reviewed=None):
    if (os.getenv("GITHUB_ACTIONS") != "true" or
            os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires GitHub-hosted Windows")

    root = Path(__file__).resolve().parents[2]
    sys.path.insert(0, str(root / "work/acp-integration"))
    import context_windows
    import desktop_tool_bundle as tools

    work = Path(os.environ["XJ_WORK"])
    archive = work / "desktop-tools.zip"
    if stage == "build":
        if not context_windows.PROBE.is_file():
            raise FileNotFoundError("Original Context Mode probe is missing")
        node = work / "node.exe"
        url = "https://nodejs.org/dist/v24.19.0/win-x64/node.exe"
        with urlopen(url, timeout=90) as response, node.open("xb") as output:
            shutil.copyfileobj(response, output)
        if tools.digest(node) != context_windows.DIGESTS["node.exe"]:
            raise ValueError("Node runtime differs from the original build")
        os.environ["XJ_NODE_SOURCE"] = str(node)
        notice = work / "node-LICENSE.txt"
        notice.write_bytes(subprocess.check_output(
            ["git", "show", "HEAD:work/acp-integration/node-v24.19.0-LICENSE.txt"], cwd=root
        ))
        os.environ["XJ_NODE_LICENSE_SOURCE"] = str(notice)
        versions = pinned if pinned is not None else {"context": tools.CTX_FLOOR, "freefall": tools.FF_FLOOR}
        context, freefall, lock = tools.prepare(pinned=versions, diagnostics=True, reviewed=reviewed)
        with ZipFile(archive, "x") as bundle:
            for name, file in context.items():
                bundle.write(file, "context-mode/" + name)
            for name, file in freefall.items():
                bundle.write(file, name)
            bundle.writestr("local-tools.json", json.dumps(lock, sort_keys=True))
    elif stage in ("unpack", "test"):
        with ZipFile(archive) as bundle:
            names = bundle.namelist()
            lock = json.loads(bundle.read("local-tools.json"))
            fixed = {"context-mode/" + key: digest for key, digest in lock["context"]["digests"].items()}
            fixed.update({"freefall/freefall-view.exe": lock["freefall"]["sha256"],
                          "freefall/LICENSE": lock["freefall"]["licenseSha256"]})
            remaining = set(names) - {*fixed, "local-tools.json"}
            if len(names) != len(set(names)) or not remaining or any(
                    not name.startswith("freefall/notices/") or ".." in Path(name).parts or name.endswith("/")
                    for name in remaining):
                raise ValueError("Unexpected tool bundle layout")
            for name, digest in fixed.items():
                with bundle.open(name) as file:
                    if hashlib.file_digest(file, "sha256").hexdigest() != digest:
                        raise ValueError("Tool bundle member differs from the lock: " + name)
        if stage == "test":
            output = Path(os.environ["XJ_OUT"]) / archive.name
            shutil.copyfile(archive, output)
            if tools.digest(output) != tools.digest(archive):
                raise ValueError("Tool bundle archive copy differs")
            (output.parent / "desktop-tool-versions.json").write_text(
                json.dumps(lock, indent=2) + "\n", encoding="utf8"
            )
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])
