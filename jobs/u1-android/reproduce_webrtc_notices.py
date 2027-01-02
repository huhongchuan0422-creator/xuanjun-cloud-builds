"""Reproduce notices for the two payloads embedded from the locked WebRTC AAR."""

import argparse
import hashlib
import json
import os
import re
import runpy
import subprocess
import sys
import zipfile
from pathlib import Path, PurePosixPath
from types import SimpleNamespace

from ci import file_info


BUILDER_REVISION = "deee3315bb4973125f23026e0e78ce26541f988c"
PUBLISHER_REVISION = "bb65bd8b5e8289b86cbbb322c9825d682caed918"
WEBRTC_REVISION = "45da21b2e48019b9b7c4ef158e73aad7cfb7793e"
BUILD_REVISION = "d2fe8a958bfecec159f7a478ba487e41dd635a13"
INNER_DEPOT_REVISION = "2f9bc10799af5aeb4a0ed903742ad69bb1d0ef75"
GN_REVISION = "3357c4f51b1a9e676378c695dd9c7e9911c35ee6"
AAR_SHA256 = "a7fce0bd117e52e7dcf5f89a8a706ff4b7c03fb54f496fb404a03f87b215e343"
PAYLOAD = ("classes.jar", "jni/arm64-v8a/libjingle_peerconnection_so.so")
ARCHITECTURES = ("armeabi-v7a", "arm64-v8a")
DEPOT_TOOLS = "https://chromium.googlesource.com/chromium/tools/depot_tools.git"
WEBRTC_SOURCE = "https://github.com/webrtc-sdk/webrtc.git"
OFFICIAL_RUN = 47306172660
OFFICIAL_ARTIFACTS = {
    "arm32": (15827697737, "908b409f0dbd19cf3627af5d6d6399c5435a591ea126851ad87a94f54b76a8c6",
              "android-armeabi-v7a.aar"),
    "arm64": (15827971004, "7ffbd84b20327271b7b266afb641d1a3adee69762f6a8d894755f7d1fe27acc1",
              "android-arm64-v8a.aar"),
    "build_info": (15826812300, "38c10ea7e4fa5c8b3eaaf8df27fe695dbec3b280d7a36924db813e2405411b61",
                   "build-info.json"),
}


def checkout(url, revision, destination):
    destination.mkdir(parents=True)
    subprocess.run(["git", "-C", str(destination), "init", "--quiet"], check=True)
    subprocess.run(["git", "-C", str(destination), "fetch", "--no-tags", "--depth=1", url, revision], check=True)
    subprocess.run(["git", "-C", str(destination), "checkout", "--quiet", "--detach", "FETCH_HEAD"], check=True)
    actual = subprocess.check_output(["git", "-C", str(destination), "rev-parse", "HEAD"], text=True).strip()
    if actual != revision:
        raise ValueError("Checked-out revision did not match the release inputs")


def payload_hashes(aar, members=PAYLOAD):
    with zipfile.ZipFile(aar) as archive:
        hashes = {}
        for entry in members:
            if archive.namelist().count(entry) != 1:
                raise ValueError(f"Expected one copy of {entry} in the AAR")
            with archive.open(entry) as stream:
                hashes[entry] = hashlib.file_digest(stream, "sha256").hexdigest()
        return hashes


def read_official_inputs(archives, work_dir, expected_payload, maven):
    staged = {}
    for role, archive_path in archives.items():
        _, digest, filename = OFFICIAL_ARTIFACTS[role]
        if file_info(archive_path)["sha256"] != digest:
            raise ValueError(f"Original GitHub Actions artifact digest differs: {role}")
        item_path = work_dir / filename
        with zipfile.ZipFile(archive_path) as archive:
            members = [name for name in archive.namelist() if PurePosixPath(name).name == filename]
            if len(members) != 1:
                raise ValueError(f"Expected exactly one official artifact member: {filename}")
            with item_path.open("xb") as destination:
                destination.write(archive.read(members[0]))
        staged[role] = item_path
    build_info = json.loads(staged["build_info"].read_text("utf-8"))
    if (
        build_info.get("repo") != BUILDER_REVISION or build_info.get("webrtc") != WEBRTC_REVISION
        or build_info.get("webrtc_repo") != "webrtc-sdk/webrtc" or build_info.get("configuration") != "release"
        or build_info.get("platforms") not in ("all", "android") or build_info.get("dry_run") is not False
    ):
        raise ValueError("Original Android artifacts do not belong to the intended publisher source and configuration")
    original_payload = {
        **payload_hashes(staged["arm32"], (PAYLOAD[0],)),
        **payload_hashes(staged["arm64"], (PAYLOAD[1],)),
    }
    print("Payloads:", json.dumps({"publisher": original_payload, "maven": expected_payload,
          "arm64Java": payload_hashes(staged["arm64"], (PAYLOAD[0],))}), flush=True)
    if original_payload != expected_payload:
        import io
        def jar_contents(aar):
            with zipfile.ZipFile(aar) as src, zipfile.ZipFile(io.BytesIO(src.read("classes.jar"))) as jar:
                return {x.filename:hashlib.sha256(jar.read(x)).hexdigest() for x in jar.infolist() if not x.is_dir()}
        target=jar_contents(maven)
        for role in ("arm32","arm64"):
            original=jar_contents(staged[role])
            changed=sorted(k for k in original.keys() & target.keys() if original[k]!=target[k])
            print(role,"jar entries",len(original),len(target),"different",len(changed),changed[:4],
                  "only publisher",sorted(original.keys()-target.keys())[:4],
                  "only Maven",sorted(target.keys()-original.keys())[:4],flush=True)
        for role,fn in (("arm64",staged["arm64"]),("maven",maven)):
            with zipfile.ZipFile(fn) as z:
                print(role,"native bytes",z.getinfo(PAYLOAD[1]).file_size,flush=True)
        raise ValueError("Official Android Java or ARM64 payload differs from Maven. No notice record was issued.")


def generate_gn_notices(builder, build_work, source, env):
    """Reuse the release graph inputs and the official GN-based generator without invoking Ninja."""
    subprocess.run(
        [sys.executable, "scripts/build.py", "sync", "android", "libwebrtc_linux_x64",
         "--work-dir", str(build_work), "--commit", WEBRTC_REVISION, "--no-history", "--keep-out"],
        cwd=builder, env=env, check=True,
    )
    check_revision(source, WEBRTC_REVISION)
    check_revision(source / "build", BUILD_REVISION)
    inner_depot = source / "third_party/depot_tools"
    check_revision(inner_depot, INNER_DEPOT_REVISION)
    gn = source / "buildtools/linux64/gn"
    if (source / "third_party/gn/gn").exists() or not (gn.is_file() or (gn / "gn").is_file()):
        raise ValueError("Pinned Linux GN was not available after syncing the WebRTC DEPS")
    publisher = runpy.run_path(str(builder / "scripts/build.py"))
    ctx = publisher["Context"](SimpleNamespace(
        work_dir=str(build_work), package_dir=None, op="build", jobs=None, commit=WEBRTC_REVISION,
    ))
    target = publisher["TARGETS"]["android"]
    publisher["apply_patches"](ctx, target.patches, tuple(target.patches))
    publisher["write_android_version_java"](ctx)
    output = Path(ctx.out_dir("android"))
    output.mkdir(parents=True, exist_ok=True)

    # These are the pinned publisher's release arguments. Architecture-specific values
    # are supplied by the same upstream build_aar helpers as the actual release.
    release_args = [
        "is_debug=false", "is_java_debug=false", "treat_warnings_as_errors=false",
        *publisher["COMMON_GN_ARGS"], *target.extra_gn_args,
    ]
    previous_dir = Path.cwd()
    previous_path = os.environ["PATH"]
    os.environ["PATH"] = str(inner_depot) + os.pathsep + previous_path
    try:
        os.chdir(source)
        aar = runpy.run_path(str(source / "tools_webrtc/android/build_aar.py"))
        if Path(aar["find_depot_tools"].DEPOT_TOOLS_PATH).resolve() != inner_depot.resolve():
            raise ValueError("Official GN generator did not select the WebRTC DEPS-pinned depot_tools")
        os.environ.pop("CHROMIUM_BUILDTOOLS_PATH", None)
        for arch in ARCHITECTURES:
            args = {
                "target_os": "android",
                "is_debug": False,
                "is_component_build": False,
                "rtc_include_tests": False,
                "target_cpu": aar["_GetTargetCpu"](arch),
                "android_static_analysis": "off",
                "use_siso": True,
            }
            arm_version = aar["_GetArmVersion"](arch)
            if arm_version:
                args["arm_version"] = arm_version
            values = [f"{key}={aar['_EncodeForGN'](value)}" for key, value in args.items()]
            aar["_RunGN"](["gen", str(output / arch), "--args=" + " ".join(values + release_args)])
        aar["GenerateLicenses"](str(output), str(output), ARCHITECTURES)
    finally:
        os.chdir(previous_dir)
        os.environ["PATH"] = previous_path
    return output


def check_revision(path, revision):
    actual = subprocess.check_output(["git", "-C", str(path), "rev-parse", "HEAD"], text=True).strip()
    if actual != revision:
        raise ValueError(f"Source revision changed from pinned input: {path.name}")


def reproduce(args):
    if re.fullmatch(r"[a-f0-9]{40}", args.depot_tools_revision) is None:
        raise ValueError("Supply the full reviewed depot_tools commit")
    if args.out.exists() or not args.out.parent.is_dir():
        raise ValueError("Select a new notice output directory under an existing parent")
    if file_info(args.maven_aar)["sha256"] != AAR_SHA256:
        raise ValueError("Input must be the original Maven WebRTC AAR 150.7871.10")
    expected_payload = payload_hashes(args.maven_aar)
    archives = {role: path for role, path in
                (("arm32", args.official_arm32_zip), ("arm64", args.official_arm64_zip),
                 ("build_info", args.official_build_info_zip)) if path is not None}
    if archives and len(archives) != len(OFFICIAL_ARTIFACTS):
        raise ValueError("Supply all three original Actions artifacts together")
    if archives:
        read_official_inputs(archives, args.work_dir, expected_payload, args.maven_aar)
    builder = args.work_dir / "webrtc-build"
    publisher = args.work_dir / "android-publisher"
    build_work = args.work_dir / "release-work"
    checkout("https://github.com/webrtc-sdk/webrtc-build.git", BUILDER_REVISION, builder)
    checkout("https://github.com/webrtc-sdk/android.git", PUBLISHER_REVISION, publisher)
    checkout(DEPOT_TOOLS, args.depot_tools_revision, build_work / "_source/depot_tools")
    env = dict(os.environ, DEPOT_TOOLS_UPDATE="0", WEBRTC_REPO_URL=WEBRTC_SOURCE)
    source = build_work / "_source/webrtc/src"
    if archives:
        output = generate_gn_notices(builder, build_work, source, env)
    else:
        subprocess.run(
            [sys.executable, "scripts/build.py", "build", "android", "--work-dir", str(build_work),
             "--android-archs", *ARCHITECTURES, "--sync-for", "android", "libwebrtc_linux_x64",
             "--commit", WEBRTC_REVISION, "--keep-out"],
            cwd=builder, env=env, check=True,
        )
        output = source / "out/android-release"
        if expected_payload != payload_hashes(output / "libwebrtc.aar"):
            raise ValueError("Rebuilt Java or ARM64 payload differs from Maven. No notice record was issued.")
    check_revision(source, WEBRTC_REVISION)
    check_revision(build_work / "_source/depot_tools", args.depot_tools_revision)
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
        "bootstrapDepotToolsRevision": args.depot_tools_revision,
        "innerDepotToolsRevision": INNER_DEPOT_REVISION,
        "gnRevision": GN_REVISION,
        "buildArchitectures": list(ARCHITECTURES),
        "matchedMavenPayload": expected_payload,
        "noticeSource": "official-payloads-and-reproduced-gn-graph" if archives else "byte-matched-rebuild",
    }
    if archives:
        provenance["publisherBuildRun"] = OFFICIAL_RUN
        provenance["publisherArtifacts"] = {
            role: {"id": artifact_id, "sha256": digest} for role, (artifact_id, digest, _) in OFFICIAL_ARTIFACTS.items()
        }
    (args.out / "provenance.json").write_text(json.dumps(provenance, indent=2) + "\n", "utf-8")


def main():
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Linux"):
        raise SystemExit("Requires a GitHub-hosted Linux runner with the upstream Android build dependencies")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--maven-aar", required=True, type=lambda path: Path(path).resolve(strict=True))
    parser.add_argument("--depot-tools-revision", default=INNER_DEPOT_REVISION,
                        help="Pinned bootstrap revision. Defaults to the release DEPS revision, not the publisher cache")
    for role in ("arm32", "arm64", "build-info"):
        parser.add_argument(f"--official-{role}-zip", type=lambda path: Path(path).resolve(strict=True))
    parser.add_argument("--work-dir", required=True, type=lambda path: Path(path).resolve(strict=True))
    parser.add_argument("--out", required=True, type=lambda path: Path(path).resolve())
    reproduce(parser.parse_args())


if __name__ == "__main__":
    main()
