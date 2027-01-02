"""Restore the original offline model payload from fixed upstream assets."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from urllib.request import urlopen
from zipfile import ZipFile


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def fetch(url, destination, checksum):
    destination.parent.mkdir(parents=True, exist_ok=True)
    with urlopen(url, timeout=120) as response, destination.open("xb") as file:
        shutil.copyfileobj(response, file)
    if digest(destination) != checksum:
        raise ValueError("Upstream file differs from the original desktop pin: " + destination.name)


def main(stage, *, source_overrides=None):
    if (os.getenv("GITHUB_ACTIONS") != "true" or
            os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires GitHub-hosted Windows")

    root = Path(__file__).resolve().parents[2]
    native = root / "work/acp-integration/family/shared-modules/xj3/windows"
    fixed = json.loads((native / "local-model.json").read_bytes())
    files = {name: sha for name, sha in fixed.items() if not name.startswith(("acp/", "context-mode/", "freefall/"))}
    work = Path(os.environ["XJ_WORK"])
    payload = work / "offline"
    python = work / "python-embed.zip"
    llama = "assets/llama-b13523-bin-win-cpu-x64.zip"
    qwen = "assets/qwen2.5-0.5b-instruct-q4_k_m.gguf"
    extras = native / "offline-public-inputs"
    if stage == "build":
        fetch("https://www.python.org/ftp/python/3.15.3/python-3.15.3-embed-amd64.zip", python,
              "7a81e95e5d28752c0a22b3eb6511738ce22749c78d58785bcd41678477b1be50")
        fetch("https://github.com/ggml-org/llama.cpp/releases/download/b13523/" + Path(llama).name,
              payload / llama, files[llama])
        fetch("https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/"
              "9217f5db79a29953eb74d5343926648285ec7e67/" + Path(qwen).name, payload / qwen, files[qwen])
    elif stage == "unpack":
        with ZipFile(python) as runtime, ZipFile(payload / llama) as engine:
            python_members = set(runtime.namelist())
            for name in files:
                dest = payload / name
                if name in (llama, qwen):
                    continue
                dest.parent.mkdir(parents=True, exist_ok=True)
                if name in python_members:
                    with runtime.open(name) as data, dest.open("xb") as output:
                        shutil.copyfileobj(data, output)
                elif name.startswith("assets/runtime/"):
                    with engine.open(name.removeprefix("assets/runtime/")) as data, dest.open("xb") as output:
                        shutil.copyfileobj(data, output)
                else:
                    original = native / name if name == "offline-chat.py" else extras / name
                    if source_overrides and name in source_overrides:
                        original = source_overrides[name]
                    git_path = original.relative_to(root).as_posix()
                    dest.write_bytes(subprocess.check_output(["git", "show", "HEAD:" + git_path], cwd=root))
    elif stage == "test":
        output = Path(os.environ["XJ_OUT"]) / "general-windows-offline.zip"
        with ZipFile(output, "x", allowZip64=True) as archive:
            for name, checksum in sorted(files.items()):
                path = payload / name
                if digest(path) != checksum:
                    raise ValueError("Restored offline model file differs from its pin: " + name)
                archive.write(path, name)
            archive.writestr("offline-hashes.json", json.dumps(files, indent=2))
    else:
        raise ValueError("Unknown stage: " + stage)


if __name__ == "__main__":
    main(sys.argv[1])
