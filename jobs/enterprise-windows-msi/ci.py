"""Assemble the original Enterprise MSI from verified public cloud inputs."""

import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
from zipfile import ZipFile


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def copy_member(bundle, name, destination, expected=None):
    destination.parent.mkdir(parents=True, exist_ok=True)
    with bundle.open(name) as source, destination.open("xb") as target:
        shutil.copyfileobj(source, target)
    if expected and (destination.stat().st_size != expected["bytes"] or sha(destination) != expected["sha256"]):
        raise ValueError("Cloud input differs from its original receipt: " + name)


def fetch(pin, work):
    repo = os.environ["GITHUB_REPOSITORY"]
    source = f"repos/{repo}/actions/artifacts/{pin['artifact']}"
    metadata = json.loads(subprocess.check_output(["gh", "api", source]))
    if (metadata["expired"] or metadata["workflow_run"]["id"] != pin["run"]
            or metadata["workflow_run"]["head_sha"] != pin["revision"]
            or metadata["size_in_bytes"] != pin["bytes"] or metadata["digest"] != "sha256:" + pin["sha256"]):
        raise ValueError("Cloud asset metadata changed")
    path = work / f"asset-{pin['artifact']}.zip"
    with path.open("xb") as output:
        subprocess.run(["gh", "api", source + "/zip"], stdout=output, check=True, timeout=240)
    if path.stat().st_size != pin["bytes"] or sha(path) != pin["sha256"]:
        raise ValueError("Cloud asset bytes changed")
    return path


def stage_files(archive, destinations):
    with ZipFile(archive) as bundle:
        receipt = json.loads(bundle.read("receipt.json"))
        items = {entry["file"]: entry for entry in receipt["items"]}
        for name, dest in destinations.items():
            copy_member(bundle, name, dest, items[name])


def main():
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the project GitHub-hosted Windows worker")

    here = Path(__file__).resolve().parent
    root = here.parents[1]
    sys.path.insert(0, str(root / "work/desktop-center-1219/entitlements/enterprise-windows"))
    import build

    work = Path(os.environ["RUNNER_TEMP"]) / "xj-msi-inputs"
    work.mkdir()
    os.environ.update(XJ_CLOUD_ONLY="1", XJ_BUILD_TEMP=str(work))
    pins = json.loads((here / "cloud-inputs.json").read_text("utf-8-sig"))
    archives = {name: fetch(pin, work) for name, pin in pins.items()}
    media = work / "media"
    stage_files(archives["media"], {name: media / name for name in (
        "XuanjunMeetingMedia.exe", "THIRD-PARTY-NOTICES.txt")})
    build.ocr_files = {name: work / "ocr" / name for name in build.ocr_files}
    stage_files(archives["ocr"], build.ocr_files)
    acp = build.native / "candidate/local-ai/acp"
    stage_files(archives["acp"], {name: acp / name for name in ("codex-acp.exe", "package.json", "LICENSE.txt")})
    tool_zip = work / "desktop-tools.zip"
    stage_files(archives["tools"], {tool_zip.name: tool_zip})
    context_files, freefall_files = {}, {}
    with ZipFile(tool_zip) as bundle:
        lock = json.loads(bundle.read("local-tools.json"))
        for name in bundle.namelist():
            if name == "local-tools.json":
                continue
            member = PurePosixPath(name)
            if (member.is_absolute() or ".." in member.parts or "\\" in name or ":" in name
                    or member.parts[0] not in {"context-mode", "freefall"}):
                raise ValueError("Unexpected desktop helper path")
            destination = work.joinpath("tools", *member.parts)
            copy_member(bundle, name, destination)
            if member.parts[0] == "context-mode":
                context_files[member.name] = destination
            else:
                freefall_files[member.as_posix()] = destination

    candidates = []
    if wix_env := os.getenv("WIX"):
        candidates.extend((Path(wix_env) / "bin", Path(wix_env)))
    if candle := shutil.which("candle.exe"):
        candidates.append(Path(candle).parent)
    candidates.extend(Path(os.environ["ProgramFiles(x86)"]).glob("WiX Toolset v3*/bin"))
    build.wix = next((p for p in candidates if all((p / name).is_file() for name in
                                                     ("candle.exe", "light.exe", "dark.exe"))), None)
    if build.wix is None:
        raise FileNotFoundError("Hosted WiX 3 toolset unavailable")
    output = Path(os.environ["RUNNER_TEMP"]) / "enterprise-msi-candidate"
    build.package(media=media, output=output, archived_tools=(context_files, freefall_files, lock))
    (output / "cloud-inputs.json").write_text(json.dumps(pins, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()

