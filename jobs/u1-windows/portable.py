"""Export a verified QA file tree from the already-built MSI, only on GitHub Actions."""

import json
import os
from pathlib import PurePosixPath
from zipfile import ZIP_STORED, ZipFile

import ci


ORIGINAL = {
    "artifact": 18439702887,
    "run": 53235191318,
    "revision": "07e401b64a5c2e58bb4e53c7b4c79b40b363f01e",
    "bytes": 1019552623,
    "sha256": "b20bef748ef83036900f05a9a5931cedc9117279bd84cf2ed8884fd8a2d3d094",
}
ORIGINAL_JOB = "164857373343"
VERSION = "0.1.235"
MSI = {
    "file": "Xuanjun-U1-Local-QA-0.1.235-x64.msi",
    "bytes": 1011416610,
    "sha256": "312beed28d6de94083ba6e8981952b46b62f641a10b5da81b3f313de9f81cca4",
}


def read_original(helpers):
    archive = helpers.fetch(ORIGINAL, ci.WORK)
    with ZipFile(archive) as bundle:
        names = bundle.namelist()
        if len(names) != len(set(names)):
            raise ValueError("Original cloud artifact contains duplicate entries")
        provenance = json.loads(bundle.read("u1-windows-cloud.json"))
        receipt = json.loads(bundle.read("u1-qa-verified.json"))
        if (provenance["sourceRevision"] != ORIGINAL["revision"]
                or str(provenance["run"]) != str(ORIGINAL["run"])
                or provenance["job"] != "package"
                or provenance["version"] != VERSION or provenance["msi"] != MSI):
            raise ValueError("Selected MSI is not from the approved Windows QA build")
        if (receipt["msi"] != MSI["file"] or receipt["msiBytes"] != MSI["bytes"]
                or receipt["msiSha256"] != MSI["sha256"] or receipt["productVersion"] != VERSION
                or receipt["installScope"] != "perUser" or receipt["installed"] is not False
                or receipt["candidateSha256"] != receipt["files"][receipt["candidate"]]):
            raise ValueError("Original QA installer receipt differs from the approved MSI")
        msi = ci.WORK / MSI["file"]
        helpers.copy_member(bundle, MSI["file"], msi, MSI)
    return msi, receipt, provenance


def export(receipt, paths, helpers, provenance):
    if any(ci.OUTPUT.iterdir()):
        raise ValueError("Use an empty portable artifact output directory")
    used = set()
    for name in paths.values():
        relative = PurePosixPath(name)
        if (not relative.parts or relative.is_absolute() or ".." in relative.parts
                or relative.as_posix() != name or "\\" in name or ":" in name
                or name.casefold() in used):
            raise ValueError("Unexpected or ambiguous portable path: " + name)
        used.add(name.casefold())
    archive = ci.OUTPUT / f"Xuanjun-U1-QA-portable-{VERSION}-x64.zip"
    with ZipFile(archive, "x", compression=ZIP_STORED) as target:
        for file_id, relative in sorted(paths.items(), key=lambda item: item[1]):
            target.write(ci.EXTRACT / "File" / file_id, relative)
    report = {
        "scope": "Verified MSI files only; no installation, profile, registry, or launch",
        "sourceArtifact": ORIGINAL,
        "sourceBuildJobId": ORIGINAL_JOB,
        "sourceBuildJob": provenance["job"],
        "sourceMsi": MSI,
        "version": VERSION,
        "entryPoint": receipt["candidate"],
        "portable": {"file": archive.name, "bytes": archive.stat().st_size,
                     "sha256": helpers.sha(archive)},
        "files": receipt["files"],
        "verificationRun": os.environ["GITHUB_RUN_ID"],
        "verificationJob": os.environ["GITHUB_JOB"],
        "verificationSourceRevision": os.environ["GITHUB_SHA"],
    }
    with (ci.OUTPUT / "u1-windows-portable.json").open("x", encoding="utf-8") as output:
        json.dump(report, output, indent=2)
        output.write("\n")
    print("Verified portable QA payload", report["portable"])


def main():
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    helpers = ci.load_module("enterprise_msi_ci", ci.HERE.parent / "enterprise-windows-msi/ci.py")
    msi, receipt, provenance = read_original(helpers)
    layout = ci.WORK / "portable-readback.wxs"
    ci.unpack_installer(msi, layout, ci.EXTRACT)
    paths = ci.verify_installer_payload(receipt, layout, ci.EXTRACT)
    export(receipt, paths, helpers, provenance)


if __name__ == "__main__":
    main()
