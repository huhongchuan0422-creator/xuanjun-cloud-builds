"""Retain the original verified U1 QA MSI as a draft archive in GitHub Actions."""

import json
import os
import subprocess

import ci
from portable import MSI, ORIGINAL, VERSION, read_original


def gh(*arguments):
    return subprocess.check_output(["gh", *arguments], text=True, encoding="utf-8", timeout=900)


def main():
    repo = "huhongchuan0422-creator/xuanjun-cloud-builds"
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("GITHUB_REPOSITORY") != repo or os.getenv("XJ_CLOUD_ONLY") != "1"):
        raise SystemExit("Requires the original GitHub-hosted U1 archive job")
    original_run = json.loads(gh("api", f"repos/{repo}/actions/runs/{ORIGINAL['run']}"))
    if (original_run["conclusion"] != "success" or original_run["head_sha"] != ORIGINAL["revision"]
            or original_run["path"] != ".github/workflows/u1-windows-package.yml"):
        raise ValueError("Original U1 package run is not the verified build")
    helper = ci.load_module("enterprise_msi_ci", ci.HERE.parent / "enterprise-windows-msi/ci.py")
    msi, _, _ = read_original(helper)
    tag = f"archive-u1-windows-{ORIGINAL['run']}"

    def find_draft():
        releases = json.loads(gh("api", "--paginate", "--slurp", f"repos/{repo}/releases?per_page=100"))
        return next((release for page in releases for release in page if release["tag_name"] == tag), None)

    release = find_draft()
    if release is None:
        gh("release", "create", tag, str(msi), "--repo", repo, "--target", ORIGINAL["revision"],
           "--draft", "--prerelease", "--title", f"Internal U1 Windows {VERSION} QA archive",
           "--notes", f"QA only. Original Actions run {ORIGINAL['run']}. MSI SHA-256: {MSI['sha256']}.")
        release = find_draft()
    if not release or not release["draft"] or release["target_commitish"] != ORIGINAL["revision"]:
        raise ValueError("Expected the original private draft archive target")
    files = release["assets"]
    if len(files) != 1 or (files[0]["name"], files[0]["size"], files[0]["digest"], files[0]["state"]) != (
            MSI["file"], MSI["bytes"], "sha256:" + MSI["sha256"], "uploaded"):
        raise ValueError("Draft asset does not match the original MSI")
    print("U1_DRAFT_ARCHIVE", json.dumps({"draft": release["id"], "url": release["html_url"],
          "asset": files[0]["id"], "originalRun": ORIGINAL["run"], "msi": MSI}))


if __name__ == "__main__":
    main()
