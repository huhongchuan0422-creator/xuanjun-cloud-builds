"""Build the isolated OpenAvatarChat source and WebUI candidate in Actions."""
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import zipfile


BACKEND = "8b7b3b45bca28ae9ab5fa72ee31bc03c5a99b08b"
WEBUI = "1b23c2658f71aba93d222bc042f93faf7feed7d5"
ORIGIN = "https://github.com/HumanAIGC-Engineering/"


def command(*argv, cwd=None, env=None):
    subprocess.run(argv, cwd=cwd, env=env, check=True)


def pull(name, revision, destination):
    destination.mkdir()
    command("git", "init", "-q", cwd=destination)
    command("git", "fetch", "--depth=1", ORIGIN + name + ".git", revision, cwd=destination)
    command("git", "checkout", "--detach", revision, cwd=destination)
    actual = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=destination, text=True)
    if actual.strip() != revision:
        raise RuntimeError("Unexpected upstream revision")
    if "Apache License" not in (destination / "LICENSE").read_text(encoding="utf-8"):
        raise RuntimeError("Unexpected upstream license")


def file_hash(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def add_file(source, target, bundle):
    if source.is_symlink():
        raise RuntimeError("Unexpected symlink in upstream: " + source.name)
    if source.is_file():
        bundle.write(source, target)


def build(work, package):
    backend, frontend = work / "backend", work / "webui"
    pull("OpenAvatarChat", BACKEND, backend)
    pull("OpenAvatarChat-WebUI", WEBUI, frontend)
    env = dict(os.environ, HUSKY="0", ELECTRON_SKIP_BINARY_DOWNLOAD="1")
    command("npm", "exec", "--yes", "--package=pnpm@10.10.0", "--",
            "pnpm", "install", "--frozen-lockfile", "--ignore-scripts", cwd=frontend, env=env)
    command("npm", "exec", "--yes", "--package=pnpm@10.10.0", "--",
            "pnpm", "run", "build", cwd=frontend, env=env)
    dist = frontend / "dist"
    if not (dist / "index.html").is_file():
        raise RuntimeError("Vite did not produce the expected WebUI")
    prefix = "backend/src/service/frontend_service/frontend/dist/"
    with zipfile.ZipFile(package, "x", compression=zipfile.ZIP_DEFLATED) as bundle:
        bundle.writestr("sources.json", json.dumps({
            "kind": "isolated-upstream-integration-candidate",
            "sources": {"OpenAvatarChat": BACKEND, "OpenAvatarChat-WebUI": WEBUI},
            "weightsIncluded": False,
            "requiresRuntimeAcceptance": True,
        }, indent=2) + "\n")
        for name in ("LICENSE", "README.md", "pyproject.toml", "setup.cfg"):
            add_file(backend / name, "backend/" + name, bundle)
        backend_files = subprocess.check_output(
            ["git", "ls-files", "-z", "src", "config"], cwd=backend
        ).decode().split("\0")
        for name in filter(None, backend_files):
            if name.startswith(prefix.removeprefix("backend/")):
                continue
            if PurePosixPath(name).suffix in {".py", ".yaml", ".yml", ".json", ".html", ".txt", ".md"}:
                add_file(backend / name, "backend/" + name, bundle)
        add_file(frontend / "LICENSE", "licenses/OpenAvatarChat-WebUI.txt", bundle)
        for item in sorted(dist.rglob("*")):
            relative = item.relative_to(dist).as_posix()
            # The management page is outside the preview surface.
            if relative == "manager.html":
                continue
            if item.is_file():
                if item.suffix not in {
                    ".html", ".js", ".css", ".svg", ".png", ".jpg", ".jpeg", ".webp",
                    ".ico", ".woff", ".woff2", ".ttf", ".map", ".txt", ".json", ".wasm",
                }:
                    raise RuntimeError("Unexpected WebUI file type: " + relative)
                add_file(item, prefix + relative, bundle)


def unpack(package, destination):
    with zipfile.ZipFile(package) as bundle:
        names = bundle.namelist()
        if len(names) != len(set(names)) or any(
            PurePosixPath(name).is_absolute() or ".." in PurePosixPath(name).parts for name in names
        ) or bundle.testzip() is not None:
            raise RuntimeError("Invalid candidate archive")
        bundle.extractall(destination)


def verify(destination):
    rows = json.loads((destination / "sources.json").read_text(encoding="utf-8"))
    if rows["sources"] != {"OpenAvatarChat": BACKEND, "OpenAvatarChat-WebUI": WEBUI}:
        raise RuntimeError("Source manifest mismatch")
    if rows["weightsIncluded"] or not rows["requiresRuntimeAcceptance"]:
        raise RuntimeError("Invalid candidate scope")
    if not (destination / "backend/src/demo.py").is_file():
        raise RuntimeError("Backend entry missing")
    dist = destination / "backend/src/service/frontend_service/frontend/dist"
    if not (dist / "index.html").is_file() or not any((dist / "assets").glob("*.js")):
        raise RuntimeError("Missing compiled WebUI")
    for name in ("backend/LICENSE", "licenses/OpenAvatarChat-WebUI.txt"):
        if "Apache License" not in (destination / name).read_text(encoding="utf-8"):
            raise RuntimeError("Missing upstream license")
    print("Verified packaged upstream sources and compiled WebUI. Media acceptance is pending.")


def main():
    if not (os.getenv("GITHUB_ACTIONS") == "true" and os.getenv("RUNNER_ENVIRONMENT") == "github-hosted"):
        raise SystemExit("Hosted runner required")
    if shutil.which("npm") is None or sys.platform != "linux":
        raise SystemExit("Dispatch this product on ubuntu-24.04")
    work, out, extracted = (Path(os.environ["XJ_" + k]) for k in ("WORK", "OUT", "EXTRACT"))
    package = out / ("avatar-" + os.environ["GITHUB_SHA"][:12] + ".zip")
    phase = sys.argv[1]
    if phase == "build":
        build(work, package)
    elif phase == "unpack":
        unpack(package, extracted)
    elif phase == "test":
        verify(extracted)
        print(package.name, package.stat().st_size, file_hash(package))
    else:
        raise SystemExit("Expected build, unpack, or test")


if __name__ == "__main__":
    main()
