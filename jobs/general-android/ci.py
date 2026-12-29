"""Build the original general Android app and its native review package."""
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path


def sha(path):
    with path.open("rb") as stream:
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
        receipt = json.loads((output / "general-android.json").read_text("utf8"))
        for item in receipt["artifacts"].values():
            apk = output / item["file"]
            if apk.stat().st_size != item["bytes"] or sha(apk) != item["sha256"]:
                raise ValueError("Archived APK differs from build receipt")
        return
    here = Path(__file__).resolve().parent
    index = here / ("public-inputs.json" if public else "inputs.json")
    pinned = json.loads(index.read_text("utf-8-sig"))
    repo = here.parents[1]
    for rel, size, digest in pinned["items"]:
        path = (repo / rel).resolve(strict=True)
        if not path.is_relative_to(repo) or path.stat().st_size != size or sha(path) != digest:
            raise RuntimeError("Build input changed: " + rel)
    workspace = repo / "work/mobile-shell-1219-next"
    out = Path(os.environ["XJ_OUT"]) if public else Path(os.environ["RUNNER_TEMP"]) / "general-android-candidate"
    out.mkdir(exist_ok=public)
    env = dict(os.environ, XJ_ANDROID_BUILD_DIR=str(out), XJ_CLOUD_ONLY="1")
    variant_receipts = {}
    artifacts = {}
    for variant, extra in (("candidate", []), ("qa", ["--native-qa"])):
        subprocess.run([sys.executable, "-B", "build.py", *extra], cwd=workspace,
                       env=env, check=True, timeout=720)
        file = out / ("Xuanjun-AI-"+pinned["version"]+"-native-"+variant+"-unsigned.apk")
        receipt = json.loads(file.with_suffix(".ui.json").read_text("utf8"))
        digest = sha(file)
        if receipt["packageSha256"] != digest:
            raise RuntimeError("General APK receipt differs from its output")
        variant_receipts[variant] = receipt
        artifacts[variant] = dict(file=file.name, bytes=file.stat().st_size, sha256=digest)
    differing = sorted(x for x in ("classes", "sources")
                       if variant_receipts["candidate"][x] != variant_receipts["qa"][x])
    if differing:
        raise RuntimeError("Shared native views are different: " + ",".join(differing))
    receipt = dict(revision=os.environ["GITHUB_SHA"], run=os.environ["GITHUB_RUN_ID"],
                   inputs=sha(index), version=pinned["version"],
                   artifacts=artifacts, scope="Unsigned general Android candidates")
    if not public:
        receipt["previous"] = pinned["previous"]
    name = "general-android.json" if public else "receipt.json"
    (out / name).write_text(json.dumps(receipt, indent=2), "utf8")


if __name__ == "__main__":
    main()
