"""Publish and lock the native U1 meeting component for a local QA build."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
PROJECT = "XuanjunMeetingMedia.csproj"
NOTICES = "THIRD-PARTY-NOTICES.txt"
FILES = ("XuanjunMeetingMedia.exe", NOTICES)
RECEIPT = "u1-meeting-media.json"
PACKAGE_LOCK = "u1-meeting-packages.lock.json"
PROFILE = "win-x64-dotnet-self-contained-single-file"


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def source_files(directory):
    sources = {PROJECT, NOTICES}
    for path in directory.rglob("*"):
        relative = path.relative_to(directory)
        if relative.parts[0] in ("obj", "bin"):
            continue
        if path.is_file() and path.suffix in (".cs", ".props", ".targets"):
            sources.add(relative.as_posix())
    if "Program.cs" not in sources:
        raise ValueError("Missing native meeting entry point")
    return sorted(sources)


def source_hashes(directory):
    return {name: sha(directory / name) for name in source_files(directory)}


def verify(media, receipt, source):
    """Require the exact current source and all files from the documented publish."""
    record = json.loads(receipt.read_bytes())
    if record.get("profile") != PROFILE or set(record.get("files", {})) != set(FILES):
        raise ValueError("Native meeting publish receipt has a different profile or output list")
    actual = source_hashes(source)
    expected = record.get("sources")
    if not isinstance(expected, dict):
        raise ValueError("Native meeting publish receipt has no source digest list")
    changed = sorted(name for name in actual.keys() | expected.keys()
                     if actual.get(name) != expected.get(name))
    if changed:
        raise ValueError("Native meeting publish source digests differ: " + ", ".join(changed))
    if sha(receipt.parent / PACKAGE_LOCK) != record.get("packageLockSha256"):
        raise ValueError("Native meeting dependency lock differs from publish receipt")
    if sha(media / NOTICES) != record["sources"][NOTICES]:
        raise ValueError("Native meeting notices differ from source")
    for name, expected in record["files"].items():
        if sha(media / name) != expected:
            raise ValueError("Native meeting publish differs from receipt: " + name)
    return record["files"]


def publish(source, output, dotnet="dotnet", *, reviewed_lock=None, sdk_version=None):
    """Copy only original inputs and build that frozen tree."""
    if output.exists():
        raise ValueError("Use a fresh native meeting output directory")
    originals = source_hashes(source)
    flags = [
        "-r", "win-x64",
        "-p:Configuration=Release",
        "-p:SelfContained=true",
        "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:ImportDirectoryBuildProps=false",
        "-p:ImportDirectoryBuildTargets=false",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
    ]
    with tempfile.TemporaryDirectory(dir=output.parent) as temp:
        staging = Path(temp) / "source"
        dest = Path(temp) / "publish"
        for name, digest in originals.items():
            snapshot = staging / name
            snapshot.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source / name, snapshot)
            if sha(snapshot) != digest:
                raise ValueError("Native meeting source changed during snapshot: " + name)
        if sdk_version is not None:
            sdk_request = {"sdk": {"version": sdk_version, "rollForward": "disable"}}
            (staging / "global.json").write_text(json.dumps(sdk_request), encoding="utf8")
        sdk = subprocess.check_output([dotnet, "--version"], cwd=staging, text=True).strip()
        if sdk_version is not None and sdk != sdk_version:
            raise ValueError("Native meeting publish requires the reviewed .NET SDK")
        lock = staging / "packages.lock.json"
        restore = ["--use-lock-file"]
        if reviewed_lock is not None:
            shutil.copyfile(reviewed_lock, lock)
            restore.append("--locked-mode")
        subprocess.run([dotnet, "restore", PROJECT, *restore, *flags], cwd=staging, check=True)
        lock_digest = sha(lock)
        if reviewed_lock is not None and lock_digest != sha(reviewed_lock):
            raise ValueError("Native meeting restore changed the reviewed dependency lock")
        subprocess.run([dotnet, "publish", PROJECT, "--no-restore", "-c", "Release",
                        "-o", str(dest), *flags], cwd=staging, check=True)
        if {p.name for p in dest.iterdir()} != {FILES[0]}:
            raise ValueError("Expected one self-contained native meeting binary")
        if source_hashes(source) != originals or sha(lock) != lock_digest:
            raise ValueError("Native meeting source or dependency lock changed during publish")
        shutil.copyfile(staging / NOTICES, dest / NOTICES)
        shutil.copyfile(lock, dest / PACKAGE_LOCK)
        record = dict(profile=PROFILE, sdk=sdk, sources=originals,
                      files={name: sha(dest / name) for name in FILES}, packageLockSha256=lock_digest)
        (dest / RECEIPT).write_text(json.dumps(record, indent=2) + "\n", encoding="utf8")
        verify(dest, dest / RECEIPT, source)
        dest.rename(output)
    return record


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=lambda value: Path(value).resolve(), required=True)
    parser.add_argument("--dotnet", default="dotnet", help="Path to the local .NET SDK launcher")
    args = parser.parse_args()
    print(json.dumps(publish(HERE / "native-meeting", args.output, args.dotnet), indent=2))
