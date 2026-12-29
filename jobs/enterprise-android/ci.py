"""Build the original enterprise APK pair on a hosted Linux runner."""
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path


def sha(file):
    with file.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main():
    lane = (os.getenv("GITHUB_REPOSITORY"), os.getenv("GITHUB_REF"))
    public = lane == ("huhongchuan0422-creator/xuanjun-cloud-builds", "refs/heads/codex/ui-native-1229")
    controlled = lane == ("huhongchuan0422-creator/xuanjun-ai-desktop", "refs/heads/codex/archived-ui-1229")
    if (not (public or controlled)
            or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Linux" or (not public and os.getenv("XJ_CLOUD_ONLY") != "1")):
        raise SystemExit("Requires the project GitHub-hosted Android job")
    if public and sys.argv[1:] != ["build"]:
        output = Path(os.environ["XJ_OUT"])
        if sys.argv[1:] not in (["unpack"], ["test"]):
            raise ValueError("Unknown workflow stage")
        receipt = json.loads((output / "enterprise-android.json").read_text("utf8"))
        for item in receipt["pair"].values():
            apk = output / item["file"]
            if apk.stat().st_size != item["bytes"] or sha(apk) != item["sha256"]:
                raise ValueError("Archived APK differs from build receipt")
        return
    here = Path(__file__).resolve().parent
    repo = here.parents[1]
    pinned = here / ("public-inputs.json" if public else "inputs.json")
    inputs = json.loads(pinned.read_text("utf-8-sig"))
    for rel, size, digest in inputs["items"]:
        source = (repo / rel).resolve(strict=True)
        if not source.is_relative_to(repo) or source.stat().st_size != size or sha(source) != digest:
            raise RuntimeError("Build input changed: " + rel)
    runner = Path(os.environ["RUNNER_TEMP"])
    staging = runner / "enterprise-android-pair"
    staging.mkdir()
    output = Path(os.environ["XJ_OUT"]) if public else runner / "enterprise-android-candidate"
    output.mkdir(exist_ok=public)
    workspace = repo / "work/acp-integration/android"
    env = dict(os.environ, XJ_ENTERPRISE_PAIR_SOURCES=str(staging), XJ_CLOUD_ONLY="1")
    for extra in (["--ui-review"], []):
        subprocess.run([sys.executable, "-B", str(workspace / "build.py"), *extra],
                       cwd=workspace, env=env, check=True, timeout=720)
    candidates = {}
    version = inputs["version"]
    for role, suffix in (("review", "-ui-review"), ("regular", "")):
        apk = workspace / f"Enterprise-{version}{suffix}-unsigned.apk"
        candidates[role] = dict(file=apk.name, bytes=apk.stat().st_size, sha256=sha(apk))
        apk.replace(output / apk.name)
    receipt = dict(version=version, code=inputs["code"],
                   inputs=sha(pinned), commit=os.environ["GITHUB_SHA"],
                   scope="Unsigned original enterprise build pair; no install or release",
                   pair=candidates)
    if not public:
        receipt["previous"] = inputs["previous"]
    name = "enterprise-android.json" if public else "receipt.json"
    (output / name).write_text(json.dumps(receipt, indent=2), "utf8")
    print("ENTERPRISE_APK_PAIR", version, candidates["regular"]["sha256"], flush=True)


if __name__ == "__main__":
    main()
