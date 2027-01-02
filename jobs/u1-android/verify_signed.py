"""Verify a same-family Android QA APK on a GitHub-hosted runner."""

import argparse
import hashlib
import json
import os
import re
import subprocess
import zipfile
from pathlib import Path, PurePosixPath

from ci import MEDIA, PACKAGE, file_info, tools_dir


CERT_SHA256 = "d69cd641e185bf33b3ec1e7a0e9d27c825cf37480d9c65307f9aedb347f88c66"


def payload(apk):
    entries = {}
    with zipfile.ZipFile(apk) as archive:
        for entry in archive.infolist():
            name = entry.filename
            path = PurePosixPath(name)
            if (
                not path.parts or path.is_absolute() or ".." in path.parts or "\\" in name
                or name.rstrip("/") != path.as_posix() or name in entries
            ):
                raise ValueError(f"Invalid or duplicate APK ZIP entry: {name}")
            with archive.open(entry) as stream:
                entries[name] = {
                    "bytes": entry.file_size,
                    "sha256": hashlib.file_digest(stream, "sha256").hexdigest(),
                    "compression": entry.compress_type,
                }
    return entries


def verify_signature(apk):
    process = subprocess.run(
        [str(tools_dir() / "apksigner"), "verify", "--verbose", "--print-certs",
         "--min-sdk-version", "26", str(apk)],
        capture_output=True, text=True, encoding="utf-8", check=True, timeout=90,
    )
    digests = re.findall(r"^Signer #\d+ certificate SHA-256 digest: ([a-fA-F0-9]{64})\s*$",
                         process.stdout, re.MULTILINE)
    if [digest.lower() for digest in digests] != [CERT_SHA256]:
        raise ValueError("APK signer does not match the existing U1 Android QA certificate")
    schemes = set(re.findall(r"^Verified using (v[1-4](?:\.\d+)?) scheme \([^\r\n]*\): true\s*$",
                             process.stdout, re.MULTILINE))
    if not {"v2", "v3"}.issubset(schemes):
        raise ValueError("The existing U1 Android QA signing schemes v2 and v3 are required")
    return schemes


def verify_signing_entries(extras, schemes):
    if not extras:
        return
    if "v1" not in schemes:
        raise ValueError("Unexpected added ZIP entries in an APK without verified v1 signing")
    files = extras - {"META-INF/", "META-INF/MANIFEST.MF"}
    signer_file = next((f for f in files if re.fullmatch(r"META-INF/[^/]+\.SF", f)), "")
    if "META-INF/MANIFEST.MF" not in extras or not signer_file or len(files) != 2 or not any(
        signer_file.removesuffix(".SF") + suffix in files for suffix in (".RSA", ".DSA", ".EC")
    ):
        raise ValueError("Added entries are not an Android v1 signer manifest and matching signature")


def verify(args):
    expected_hash = args.expected_unsigned_sha256.lower()
    if re.fullmatch(r"[a-f0-9]{64}", expected_hash) is None:
        raise ValueError("Expected unsigned APK SHA-256 must be 64 hexadecimal digits")
    expected_revision = args.expected_source_revision.lower()
    if re.fullmatch(r"[a-f0-9]{40}", expected_revision) is None:
        raise ValueError("Expected source revision must be a full Git commit SHA")
    if args.expected_build_run <= 0:
        raise ValueError("Expected build run must be a positive GitHub Actions run ID")
    unsigned = file_info(args.unsigned_apk)
    original = json.loads(args.unsigned_receipt.read_text("utf-8"))
    original_apk = original["apk"]
    if (
        unsigned["sha256"] != expected_hash or original["package"] != PACKAGE
        or original["signing"] != "unsigned"
        or original["sourceRevision"] != expected_revision
        or str(original["run"]) != str(args.expected_build_run)
        or {key: original_apk[key] for key in unsigned} != unsigned
    ):
        raise ValueError("Unsigned APK does not match the trusted hash and original U1 Android receipt")
    schemes = verify_signature(args.signed_apk)
    before, after = payload(args.unsigned_apk), payload(args.signed_apk)
    for name, info in before.items():
        if after.get(name) != info:
            raise ValueError(f"Signed APK changed or removed an original payload entry: {name}")
    extras = set(after) - set(before)
    verify_signing_entries(extras, schemes)
    if bool(original["meetingMediaIncluded"]) != (MEDIA in before):
        raise ValueError("Unsigned APK meeting media differs from the build receipt")
    alignment_flags = ["-P", "16"] if MEDIA in before else []
    subprocess.run(
        [str(tools_dir() / "zipalign"), "-c", *alignment_flags, "4", str(args.signed_apk)],
        check=True, timeout=60,
    )
    return {
        "sourceRevision": original["sourceRevision"],
        "unsignedBuildRun": original["run"],
        "unsignedBuildJob": original["job"],
        "verificationRun": os.environ["GITHUB_RUN_ID"],
        "verificationJob": os.environ["GITHUB_JOB"],
        "package": PACKAGE,
        "versionName": original["versionName"],
        "versionCode": original["versionCode"],
        "unsignedApk": {"file": args.unsigned_apk.name, **unsigned},
        "signedApk": {"file": args.signed_apk.name, **file_info(args.signed_apk)},
        "certificateSha256": CERT_SHA256,
        "verifiedSignatureSchemes": sorted(schemes),
        "originalEntryCount": len(before),
        "addedSignerEntries": sorted(extras),
        "meetingMediaIncluded": MEDIA in before,
    }


def main():
    if (
        os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
        or os.getenv("RUNNER_OS") != "Linux"
    ):
        raise SystemExit("Requires a GitHub-hosted Linux runner")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unsigned-receipt", required=True, type=Path)
    parser.add_argument("--unsigned-apk", required=True, type=Path)
    parser.add_argument("--signed-apk", required=True, type=Path)
    parser.add_argument("--expected-unsigned-sha256", required=True)
    parser.add_argument("--expected-source-revision", required=True)
    parser.add_argument("--expected-build-run", required=True, type=int)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    receipt = verify(args)
    with args.out.open("x", encoding="utf-8") as report:
        json.dump(receipt, report, indent=2)
        report.write("\n")


if __name__ == "__main__":
    main()
