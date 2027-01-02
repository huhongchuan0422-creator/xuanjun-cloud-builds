"""Run the original WebRTC notice reconstruction from trusted cloud artifacts."""

import argparse
import os
import shutil
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

from ci import file_info
from reproduce_webrtc_notices import AAR_SHA256, BUILDER_REVISION, OFFICIAL_ARTIFACTS, checkout


ROOT = Path(__file__).resolve().parent
ARTIFACT_API = "https://api.github.com/repos/webrtc-sdk/webrtc-build/actions/artifacts"
MAVEN_AAR = "https://repo.maven.apache.org/maven2/io/github/webrtc-sdk/android/150.7871.10/android-150.7871.10.aar"


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, request, file, code, message, headers, target):
        return None


def authorized_archive_url(artifact_id, token):
    request = urllib.request.Request(
        f"{ARTIFACT_API}/{artifact_id}/zip",
        headers={"Authorization": f"Bearer {token}", "Accept": "application/vnd.github+json"},
    )
    try:
        urllib.request.build_opener(NoRedirect()).open(request, timeout=30).close()
    except urllib.error.HTTPError as error:
        redirect = error.headers.get("Location", "")
        if error.code == 302 and urllib.parse.urlsplit(redirect).scheme == "https":
            return redirect
        raise SystemExit(f"Publisher artifact {artifact_id} did not authorize download (HTTP {error.code})") from None
    except urllib.error.URLError:
        raise SystemExit(f"Publisher artifact {artifact_id} endpoint could not be reached") from None
    raise SystemExit(f"Publisher artifact {artifact_id} returned no archive redirect")


def download(url, target, digest, max_bytes):
    try:
        # The short-lived download URL is separate. Never send origin authentication to it.
        with urllib.request.urlopen(url, timeout=90) as source, target.open("xb") as destination:
            while chunk := source.read(1024 * 1024):
                if destination.tell() + len(chunk) > max_bytes:
                    raise SystemExit(f"{target.name} exceeds its expected download size")
                destination.write(chunk)
    except urllib.error.URLError:
        raise SystemExit(f"Download failed for {target.name}") from None
    if file_info(target)["sha256"] != digest:
        raise SystemExit(f"{target.name} differs from the pinned SHA-256")


def main():
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Linux" or os.getenv("RUNNER_ARCH") != "X64"):
        raise SystemExit("Requires a GitHub-hosted x86_64 Linux job")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work-dir", required=True, type=lambda path: Path(path).resolve(strict=True))
    parser.add_argument("--out", required=True, type=lambda path: Path(path).resolve())
    args = parser.parse_args()
    work = args.work_dir
    if any(work.iterdir()) or args.out.exists():
        raise SystemExit("Use an empty isolated work directory and a new notice output directory")
    runner_temp = Path(os.environ["RUNNER_TEMP"]).resolve(strict=True)
    if not work.is_relative_to(runner_temp) or work == runner_temp:
        raise SystemExit("Isolate the WebRTC checkout beneath RUNNER_TEMP")
    free = shutil.disk_usage(work).free
    print(f"WebRTC runner disk: {free:,} bytes free before upstream Android source sync", flush=True)
    if free < 16_000_000_000:
        print("Upstream estimates about 16 GB for the Android checkout before GN output.", flush=True)
    token = os.environ.pop("WEBRTC_UPSTREAM_ACTIONS_READ", None)
    if not token:
        raise SystemExit("The authorized workflow must supply read access to webrtc-sdk/webrtc-build Actions artifacts")
    inputs = []
    for role, (artifact_id, digest, _) in OFFICIAL_ARTIFACTS.items():
        target = work / f"publisher-{role}.zip"
        download(authorized_archive_url(artifact_id, token), target, digest, 16 * 1024 * 1024)
        inputs.extend((f"--official-{role.replace('_', '-')}-zip", str(target)))
    del token
    aar = work / "android-150.7871.10.aar"
    download(MAVEN_AAR, aar, AAR_SHA256, 96 * 1024 * 1024)
    prerequisites = work / "publisher-prerequisites"
    checkout("https://github.com/webrtc-sdk/webrtc-build.git", BUILDER_REVISION, prerequisites)
    subprocess.run(["sudo", str(prerequisites / "scripts/apt_install_x86_64.sh")], cwd=prerequisites, check=True)
    staging = work / "notice-work"
    staging.mkdir()
    subprocess.run(
        [sys.executable, "-B", str(ROOT / "reproduce_webrtc_notices.py"), "--maven-aar", str(aar),
         "--work-dir", str(staging), "--out", str(args.out), *inputs],
        check=True,
    )


if __name__ == "__main__":
    main()
