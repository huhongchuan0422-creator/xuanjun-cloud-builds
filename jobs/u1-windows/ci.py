"""Build and independently read back U1 QA MSI on the original cloud runner."""

import hashlib
import importlib.util
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import uuid
from zipfile import ZipFile
from xml.etree import ElementTree


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
HOST = ROOT / "work/desktop-center-1219/entitlements/enterprise-windows"
NATIVE = ROOT / "work/acp-integration/family/shared-modules/xj3/windows"
OUTPUT = Path(os.environ["XJ_OUT"])
WORK = Path(os.environ["XJ_WORK"])
EXTRACT = Path(os.environ["XJ_EXTRACT"])


def load_module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def wix_tools():
    roots = []
    if wix := os.getenv("WIX"):
        roots.extend((Path(wix) / "bin", Path(wix)))
    if candle := shutil.which("candle.exe"):
        roots.append(Path(candle).parent)
    roots.extend(Path(os.environ["ProgramFiles(x86)"]).glob("WiX Toolset v3*/bin"))
    names = ("candle.exe", "light.exe", "dark.exe")
    for folder in roots:
        if all((folder / name).is_file() for name in names):
            return folder
    raise FileNotFoundError("Hosted WiX 3 toolset unavailable")


def stage_runtime(inputs, helpers):
    model = load_module("u1_runtime", HOST / "u1_runtime.py").model_digests(NATIVE)
    model_dir = (NATIVE / "candidate/local-ai").resolve()
    destinations = {}
    for name in model:
        member = PurePosixPath(name)
        if member.is_absolute() or ".." in member.parts or "\\" in name or ":" in name:
            raise ValueError("Unexpected checked-out model lock path")
        dest = (model_dir / name).resolve()
        if not dest.is_relative_to(model_dir) or dest.relative_to(model_dir).as_posix() != name:
            raise ValueError("Unexpected checked-out model lock path")
        destinations[name] = dest
    tools = {name for name in model if name.startswith("context-mode/")}
    acp = {name for name in model if name.startswith("acp/")}
    offline = set(model) - tools - acp

    def restore(artifact_key, filename, members, metadata=None):
        archive = WORK / filename
        artifact = helpers.fetch(inputs[artifact_key], WORK)
        helpers.stage_files(artifact, {filename: archive})
        with ZipFile(archive) as bundle:
            expected = set(members)
            if metadata:
                expected.add(metadata)
            if sorted(bundle.namelist()) != sorted(expected):
                raise ValueError("Runtime archive differs from the reviewed member list: " + filename)
            if metadata and json.loads(bundle.read(metadata)) != {name: model[name] for name in offline}:
                raise ValueError("Offline runtime receipt differs from the current installer lock")
            for member, name in members.items():
                dest = destinations[name]
                if dest.exists():
                    with bundle.open(member) as source:
                        if hashlib.file_digest(source, "sha256").hexdigest() != model[name]:
                            raise ValueError("Runtime archive differs from the installer lock: " + name)
                else:
                    helpers.copy_member(bundle, member, dest)
                if helpers.sha(dest) != model[name]:
                    raise ValueError("Runtime file differs from the installer lock: " + name)

    restore("offline", "general-windows-offline.zip", {name: name for name in offline}, "offline-hashes.json")
    restore("tools", "u1-tools.zip", {"local-ai/" + name: name for name in tools})
    artifact = helpers.fetch(inputs["acp"], WORK)
    helpers.stage_files(artifact, {name.removeprefix("acp/"): destinations[name] for name in acp})
    for name in acp:
        if helpers.sha(destinations[name]) != model[name]:
            raise ValueError("ACP file differs from the installer lock: " + name)
    return WORK / "runtime"


def stage_asr(staging, helpers):
    pin = json.loads((HERE / "asr-input.json").read_bytes())
    artifact = helpers.fetch(pin, WORK)
    archive = WORK / "u1-asr.zip"
    helpers.stage_files(artifact, {archive.name: archive})
    asr = load_module("u1_asr", HOST / "u1_asr.py")
    lock = staging / "asr.sha256"
    with ZipFile(archive) as bundle:
        helpers.copy_member(bundle, "asr.sha256", lock)
        files = asr.parse_lock(lock)
        if sorted(bundle.namelist()) != sorted(["asr.sha256", *("asr/" + name for name in files)]):
            raise ValueError("ASR archive differs from its reviewed lock")
        for name in files:
            helpers.copy_member(bundle, "asr/" + name, staging / "asr" / name)


def build_candidate(helpers):
    config = HERE / "cloud-inputs.json"
    if not config.is_file():
        raise FileNotFoundError("No approved U1 Windows runtime artifact and version have been pinned")
    inputs = json.loads(config.read_bytes())
    if not all(name in inputs for name in ("offline", "tools", "acp")):
        raise ValueError("The current Windows offline, tools and ACP cloud receipts must be pinned")
    staging = stage_runtime(inputs, helpers)
    stage_asr(staging, helpers)
    media = staging / "media"
    media_input = json.loads((HERE / "media-input.json").read_bytes())
    media_archive = helpers.fetch(media_input, WORK)
    helpers.stage_files(media_archive, {name: media / name for name in (
        "XuanjunMeetingMedia.exe", "THIRD-PARTY-NOTICES.txt",
        "u1-meeting-media.json", "u1-meeting-packages.lock.json",
    )})
    ocr = staging / "ocr"
    ocr_input = json.loads((HERE / "ocr-input.json").read_bytes())
    ocr_archive = helpers.fetch(ocr_input, WORK)
    ocr_receipt = ocr / "enterprise-windows-ocr.json"
    helpers.stage_files(ocr_archive, {name: ocr / name for name in (
        "XuanjunOcr.exe", "XuanjunOcr-NOTICE.md", "XuanjunOcr-LICENSE.txt", ocr_receipt.name,
    )})
    ocr_record = json.loads(ocr_receipt.read_bytes())
    if (ocr_record["revision"] != ocr_input["revision"] or str(ocr_record["run"]) != str(ocr_input["run"])):
        raise ValueError("OCR worker receipt does not identify the pinned cloud run")
    env = dict(os.environ, XJ_U1_OCR_DIR=str(ocr), XJ_U1_OCR_RECEIPT=str(ocr_receipt),
               XJ_U1_MEDIA=str(media), XJ_U1_MEDIA_RECEIPT=str(media / "u1-meeting-media.json"),
               XJ_U1_WIX_DIR=str(wix_tools()))
    subprocess.run(["py", "-3.12", "-B", str(HOST / "build.py"),
                    "--u1-hosted-qa", "--u1-version", inputs["version"], "--qa-msi",
                    "--meeting-asr-bundle", str(staging / "asr"),
                    "--meeting-asr-lock", str(staging / "asr.sha256"),
                    "--output", str(OUTPUT)], check=True, env=env)


def unpack_installer(msi, layout, extract):
    subprocess.run([str(wix_tools() / "dark.exe"), "-nologo", "-x", str(extract), str(msi),
                    "-o", str(layout)], check=True)


def verify_installer_payload(receipt, layout, extract):
    product = ElementTree.parse(layout).find(".//{*}Product")
    install = product.find(".//{*}Directory[@Id='INSTALLFOLDER']")
    paths = {"NativeExe": receipt["candidate"]}
    runtime = load_module("u1_runtime", HOST / "u1_runtime.py")
    for name in receipt["files"]:
        if name != receipt["candidate"]:
            paths["R" + uuid.uuid5(uuid.UUID(receipt["upgradeCode"]), name).hex] = name
    runtime.verify_files(install, extract / "File", paths, receipt["files"])
    return paths


def readback(helpers, stage):
    receipt = json.loads((OUTPUT / "u1-qa-verified.json").read_bytes())
    msi = OUTPUT / receipt["msi"]
    if msi.stat().st_size != receipt["msiBytes"] or helpers.sha(msi) != receipt["msiSha256"]:
        raise ValueError("U1 MSI changed after build")
    layout = WORK / "u1-readback.wxs"
    if stage == "unpack":
        unpack_installer(msi, layout, EXTRACT)
        return
    paths = verify_installer_payload(receipt, layout, EXTRACT)
    # WiX dark uses file IDs (NativeExe, R...) instead of installation names.
    smoke = EXTRACT / "app"
    for key, relative in paths.items():
        target = (smoke / relative).resolve()
        if not target.is_relative_to(smoke.resolve()):
            raise ValueError("Invalid installer layout")
        target.parent.mkdir(exist_ok=True, parents=True)
        os.link(EXTRACT / "File" / key, target)
    provenance = {
        "sourceRevision": os.environ["GITHUB_SHA"],
        "run": os.environ["GITHUB_RUN_ID"],
        "job": os.environ["GITHUB_JOB"],
        "version": receipt["productVersion"],
        "verifiedInstallerEntries": len(paths),
        "inputs": {"runtime": json.loads((HERE / "cloud-inputs.json").read_bytes()),
                   **{name: json.loads((HERE / (name + "-input.json")).read_bytes())
                      for name in ("asr", "media", "ocr")}},
        "msi": {"file": msi.name, "bytes": receipt["msiBytes"], "sha256": receipt["msiSha256"]},
    }
    with (OUTPUT / "u1-windows-cloud.json").open("x", encoding="utf-8") as report:
        json.dump(provenance, report, indent=2)
        report.write("\n")
    print("Verified U1 QA MSI payload readback", receipt["productVersion"], msi.name)


def main():
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    stage, = sys.argv[1:]
    helpers = load_module("enterprise_msi_ci", HERE.parent / "enterprise-windows-msi/ci.py")
    if stage == "build":
        build_candidate(helpers)
    elif stage in {"unpack", "test"}:
        readback(helpers, stage)
    else:
        raise ValueError("Unexpected build stage")


if __name__ == "__main__":
    main()
