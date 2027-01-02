"""Reproduce notices for the two payloads embedded from the locked WebRTC AAR."""

import argparse
import hashlib
import json
import os
import re
import subprocess
import sys
import zipfile
from pathlib import Path

from ci import file_info


BUILDER_REVISION = "deee3315bb4973125f23026e0e78ce26541f988c"
PUBLISHER_REVISION = "bb65bd8b5e8289b86cbbb322c9825d682caed918"
WEBRTC_REVISION = "45da21b2e48019b9b7c4ef158e73aad7cfb7793e"
AAR_SHA256 = "a7fce0bd117e52e7dcf5f89a8a706ff4b7c03fb54f496fb404a03f87b215e343"
PAYLOAD = ("classes.jar", "jni/arm64-v8a/libjingle_peerconnection_so.so")
ARCHITECTURES = ("armeabi-v7a", "arm64-v8a")
DEPOT_TOOLS = "https://chromium.googlesource.com/chromium/tools/depot_tools.git"
WEBRTC_SOURCE = "https://github.com/webrtc-sdk/webrtc.git"


def checkout(url, revision, destination):
    destination.mkdir(parents=True)
    subprocess.run(["git", "-C", str(destination), "init", "--quiet"], check=True)
    subprocess.run(["git", "-C", str(destination), "fetch", "--no-tags", "--depth=1", url, revision], check=True)
    subprocess.run(["git", "-C", str(destination), "checkout", "--quiet", "--detach", "FETCH_HEAD"], check=True)
    actual = subprocess.check_output(["git", "-C", str(destination), "rev-parse", "HEAD"], text=True).strip()
    if actual != revision:
        raise ValueError("Checked-out revision did not match the release inputs")


def payload_hashes(aar):
    with zipfile.ZipFile(aar) as archive:
        hashes = {}
        for entry in PAYLOAD:
            if archive.namelist().count(entry) != 1:
                raise ValueError(f"Expected one copy of {entry} in the AAR")
            with archive.open(entry) as stream:
                hashes[entry] = hashlib.file_digest(stream, "sha256").hexdigest()
        return hashes


def reproduce(args):
    if re.fullmatch(r"[a-f0-9]{40}", args.depot_tools_revision) is None:
        raise ValueError("Supply the full reviewed depot_tools commit")
    if args.out.exists() or not args.out.parent.is_dir():
        raise ValueError("Select a new notice output directory under an existing parent")
    if file_info(args.maven_aar)["sha256"] != AAR_SHA256:
        raise ValueError("Input must be the original Maven WebRTC AAR 150.7871.10")
    expected_payload = payload_hashes(args.maven_aar)
    builder = args.work_dir / "webrtc-build"
    publisher = args.work_dir / "android-publisher"
    build_work = args.work_dir / "release-work"
    checkout("https://github.com/webrtc-sdk/webrtc-build.git", BUILDER_REVISION, builder)
    checkout("https://github.com/webrtc-sdk/android.git", PUBLISHER_REVISION, publisher)
    checkout(DEPOT_TOOLS, args.depot_tools_revision, build_work / "_source/depot_tools")
    env = dict(os.environ, DEPOT_TOOLS_UPDATE="0", WEBRTC_REPO_URL=WEBRTC_SOURCE)
    subprocess.run(
        [sys.executable, "scripts/build.py", "build", "android", "--work-dir", str(build_work),
         "--android-archs", *ARCHITECTURES, "--sync-for", "android", "libwebrtc_linux_x64",
         "--commit", WEBRTC_REVISION],
        cwd=builder, env=env, check=True,
    )
    # The official script emits LICENSE.md next to libwebrtc.aar, outside the archive.
    # The first ABI supplies classes.jar, as it did in the publisher's release assembly.
    source = build_work / "_source/webrtc/src"
    output = source / "out/android-release"
    for checkout_path, revision in (
        (source, WEBRTC_REVISION),
        (build_work / "_source/depot_tools", args.depot_tools_revision),
    ):
        actual = subprocess.check_output(["git", "-C", str(checkout_path), "rev-parse", "HEAD"], text=True).strip()
        if actual != revision:
            raise ValueError("WebRTC or depot_tools revision changed during the official build")
    if expected_payload != payload_hashes(output / "libwebrtc.aar"):
        raise ValueError("Rebuilt Java or ARM64 payload differs from Maven. No notice record was issued.")
    notices = {
        "LICENSE.md": (output / "LICENSE.md").read_bytes(),
        "PATENTS": (source / "PATENTS").read_bytes(),
        "PUBLISHER-LICENSE": (publisher / "LICENSE").read_bytes(),
    }
    if any(not body.strip() for body in notices.values()):
        raise ValueError("Official licenses or patent grants are empty")
    args.out.mkdir()
    for name, body in notices.items():
        (args.out / name).write_bytes(body)
    review = {
        "aarSha256": AAR_SHA256,
        "webrtcRevision": WEBRTC_REVISION,
        "architecture": "arm64-v8a",
        "files": {name: hashlib.sha256(body).hexdigest() for name, body in notices.items()},
    }
    (args.out / "review.json").write_text(json.dumps(review, indent=2) + "\n", "utf-8")
    provenance = {
        "run": os.environ["GITHUB_RUN_ID"],
        "job": os.environ["GITHUB_JOB"],
        "builderRevision": BUILDER_REVISION,
        "publisherRevision": PUBLISHER_REVISION,
        "depotToolsRevision": args.depot_tools_revision,
        "buildArchitectures": list(ARCHITECTURES),
        "matchedMavenPayload": expected_payload,
    }
    (args.out / "provenance.json").write_text(json.dumps(provenance, indent=2) + "\n", "utf-8")


def main():
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Linux"):
        raise SystemExit("Requires a GitHub-hosted Linux runner with the upstream Android build dependencies")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--maven-aar", required=True, type=lambda path: Path(path).resolve(strict=True))
    parser.add_argument("--depot-tools-revision", required=True)
    parser.add_argument("--work-dir", required=True, type=lambda path: Path(path).resolve(strict=True))
    parser.add_argument("--out", required=True, type=lambda path: Path(path).resolve())
    reproduce(parser.parse_args())


if __name__ == "__main__":
    main()
