"""Build and verify the native U1 Android APK in the original hosted workflow."""

import hashlib
import importlib.util
import json
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path, PurePosixPath
from urllib.request import urlopen
from xml.etree import ElementTree


JOB = Path(__file__).resolve().parent
ROOT = JOB.parents[1]
APP = Path("work/u1-android-native")
PACKAGE = "com.xuanjun.u1.nativeqa"
ANDROID = "{http://schemas.android.com/apk/res/android}"
MEDIA = "lib/arm64-v8a/libjingle_peerconnection_so.so"
MEDIA_LICENSES = ("LICENSE.md", "PATENTS", "PUBLISHER-LICENSE", "review.json")
WEBRTC_URL = ("https://repo.maven.apache.org/maven2/io/github/webrtc-sdk/android/"
              "150.7871.10/android-150.7871.10.aar")
WEBRTC_SHA256 = "a7fce0bd117e52e7dcf5f89a8a706ff4b7c03fb54f496fb404a03f87b215e343"
SDK_LEVEL = "35"
TOOLS_VERSION = "35.0.0"


def file_info(path):
    with path.open("rb") as stream:
        return {"bytes": path.stat().st_size, "sha256": hashlib.file_digest(stream, "sha256").hexdigest()}


def sdk_root():
    return Path(os.environ["ANDROID_HOME"]).resolve(strict=True)


def tools_dir():
    return sdk_root() / "build-tools" / TOOLS_VERSION


def prepare_sdk():
    sdk = sdk_root()
    java = Path(os.environ["JAVA_HOME_17_X64"]).resolve(strict=True)
    env = dict(os.environ, JAVA_HOME=str(java), PATH=str(java / "bin") + os.pathsep + os.environ["PATH"])
    env.pop("GH_TOKEN", None)
    if not (sdk / "platforms" / f"android-{SDK_LEVEL}" / "android.jar").is_file() or not all(
        (tools_dir() / path).is_file() for path in ("aapt", "aapt2", "dexdump", "zipalign", "lib/d8.jar")
    ):
        subprocess.run(
            [str(sdk / "cmdline-tools/latest/bin/sdkmanager"), f"platforms;android-{SDK_LEVEL}",
             f"build-tools;{TOOLS_VERSION}"],
            env=env, check=True, timeout=600,
        )
    return env


def stage_source(work):
    tree = work / "source"
    items = []
    for relative in (JOB / "public-inputs.txt").read_text("utf-8").splitlines():
        path = PurePosixPath(relative)
        if not relative or path.is_absolute() or path.as_posix() != relative or ".." in path.parts:
            raise ValueError(f"Invalid Android source path: {relative}")
        source = ROOT / relative
        if source.resolve(strict=True) != source or not source.is_file():
            raise ValueError(f"Expected regular checked-in source: {relative}")
        target = tree / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        with source.open("rb") as stream, target.open("xb") as staged:
            shutil.copyfileobj(stream, staged)
        items.append({"path": relative, **file_info(target)})
    return tree, items


def restore_notice_receipt(work):
    spec = importlib.util.spec_from_file_location("original_cloud_artifacts", JOB.parent / "enterprise-windows-msi/ci.py")
    helper = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(helper)
    pin = json.loads((JOB / "webrtc-notice-input.json").read_bytes())
    archive = helper.fetch(pin, work)
    directory = work / "webrtc-notices"
    expected = {*MEDIA_LICENSES, "provenance.json"}
    with zipfile.ZipFile(archive) as notice:
        if sorted(notice.namelist()) != sorted(expected):
            raise ValueError("Unexpected files in the verified WebRTC notice artifact")
        for name in expected:
            helper.copy_member(notice, name, directory / name)
    return directory / "review.json"


def prepare_media(work, env):
    configured = env.get("XJ_ANDROID_WEBRTC_NOTICES")
    receipt = Path(configured) if configured else restore_notice_receipt(work)
    if not receipt.is_file():
        raise FileNotFoundError("The original ARM64 WebRTC build requires its matching reviewed notices")
    if env.get("XJ_ANDROID_WEBRTC_AAR"):
        aar = Path(env["XJ_ANDROID_WEBRTC_AAR"]).resolve(strict=True)
    else:
        aar = work / "android-150.7871.10.aar"
        with urlopen(WEBRTC_URL, timeout=120) as response, aar.open("xb") as target:
            shutil.copyfileobj(response, target)
    if file_info(aar)["sha256"] != WEBRTC_SHA256:
        raise ValueError("WebRTC AAR differs from the original Maven artifact")
    env["XJ_ANDROID_WEBRTC_AAR"] = str(aar)
    env["XJ_ANDROID_WEBRTC_NOTICES"] = str(receipt.resolve())
    return {"aarSha256": WEBRTC_SHA256, "review": file_info(receipt),
            "noticeArtifact": None if configured else json.loads((JOB / "webrtc-notice-input.json").read_bytes())}


def build(work, out):
    tree, inputs = stage_source(work)
    app = tree / APP
    manifest = ElementTree.parse(app / "AndroidManifest.xml").getroot()
    version = manifest.get(ANDROID + "versionName", "")
    code = manifest.get(ANDROID + "versionCode", "")
    if manifest.get("package") != PACKAGE or not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version) or not code.isdecimal():
        raise ValueError("Invalid U1 Android package or version in the checked-in manifest")
    env = prepare_sdk()
    media_input = prepare_media(work, env)
    subprocess.run([sys.executable, "-B", "build.py"], cwd=app, env=env, check=True, timeout=1500)
    name = f"Xuanjun-U1-{version}-native-qa-unsigned.apk"
    source_apk = app / "dist" / name
    original_receipt = source_apk.with_suffix(".ui.json")
    with zipfile.ZipFile(source_apk) as archive:
        meeting_media = MEDIA in archive.namelist()
    if not meeting_media:
        raise ValueError("The full U1 Android candidate must include native meeting media")
    info = file_info(source_apk)
    if json.loads(original_receipt.read_text("utf-8"))["packageSha256"] != info["sha256"]:
        raise ValueError("U1 Android output differs from its original build receipt")
    shutil.copyfile(source_apk, out / name)
    shutil.copyfile(original_receipt, out / original_receipt.name)
    receipt = {
        "sourceRevision": os.environ["GITHUB_SHA"],
        "run": os.environ["GITHUB_RUN_ID"],
        "job": os.environ["GITHUB_JOB"],
        "package": PACKAGE,
        "versionName": version,
        "versionCode": code,
        "sdk": SDK_LEVEL,
        "buildTools": TOOLS_VERSION,
        "apk": {"file": name, **info},
        "signing": "unsigned",
        "meetingMediaIncluded": meeting_media,
        "meetingMediaInput": media_input,
        "inputs": inputs,
    }
    (out / "u1-android.json").write_text(json.dumps(receipt, indent=2) + "\n", "utf-8")


def read_output(out):
    receipt = json.loads((out / "u1-android.json").read_text("utf-8"))
    name = f"Xuanjun-U1-{receipt['versionName']}-native-qa-unsigned.apk"
    apk = out / name
    if receipt["apk"] != {"file": name, **file_info(apk)}:
        raise ValueError("U1 Android APK differs from the archived receipt")
    return receipt, apk


def unpack(out, extract):
    _, apk = read_output(out)
    with zipfile.ZipFile(apk) as archive:
        for entry in archive.infolist():
            name = PurePosixPath(entry.filename)
            target = extract / entry.filename
            if name.is_absolute() or ".." in name.parts or not target.resolve().is_relative_to(extract):
                raise ValueError(f"Unexpected APK archive path: {entry.filename}")
            if entry.is_dir():
                target.mkdir(parents=True, exist_ok=True)
                continue
            target.parent.mkdir(parents=True, exist_ok=True)
            with archive.open(entry) as source, target.open("xb") as stream:
                shutil.copyfileobj(source, stream)


def verify_ip_calls(dex):
    """Inspect compiled call sites on the hosted runner, not just DEX string constants."""
    enterprise = "Lcom/xuanjun/enterprise/"
    workspace = "Lcom/xuanjun/customer/review/"
    bridge = enterprise + "IpOrderBridge"
    pages = workspace + "WorkspacePages"
    required = {
        (workspace + "NativeWorkspaceActivity", pages, "ipFileResult"),
        (pages, bridge, "open"),
        (pages, bridge, "preview"),
        (pages, bridge, "resume"),
        (pages, bridge, "result"),
        (pages, bridge, "cases"),
        (pages, bridge, "materialReceipt"),
        (pages, bridge, "deliveryReceipt"),
        (workspace + "UnifiedMembership", bridge, "materialFile"),
        (workspace + "UnifiedMembership", bridge, "saveDelivery"),
        (bridge, enterprise + "BusinessLink", "transferMaterial"),
        (bridge, enterprise + "BusinessLink", "verifySavedDelivery"),
        (bridge, enterprise + "BusinessLink", "canOpenOrder"),
        (bridge, enterprise + "TrademarkFlow", "connectText"),
    }
    for flow in ("CopyrightFlow", "TrademarkFlow"):
        for method in ("createWithDraft", "onActivityResult", "preparedFields", "connectReader"):
            required.add((bridge, enterprise + flow, method))
    owner = ""
    with subprocess.Popen([str(tools_dir() / "dexdump"), "-d", str(dex)],
                          stdout=subprocess.PIPE, text=True, errors="replace") as process:
        for line in process.stdout:
            if "Class descriptor" in line:
                owner = line.split("'")[1].rstrip(";").split("$")[0]
            elif "invoke-" in line and owner in (bridge, pages, workspace + "NativeWorkspaceActivity", workspace + "UnifiedMembership"):
                hit = re.search(r"(Lcom/xuanjun/[\w/$]+);\.([\w$]+):", line)
                if hit:
                    required.discard((owner, *hit.groups()))
        if process.wait():
            raise RuntimeError("Android SDK dexdump failed")
    if required:
        raise ValueError("Missing enterprise IP calls: " + repr(sorted(required)))


def test(out, extract):
    receipt, apk = read_output(out)
    if not all((extract / name).is_file() for name in ("AndroidManifest.xml", "resources.arsc", "classes.dex")):
        raise ValueError("U1 Android APK is missing its compiled native payload")
    if ((extract / "assets/licenses/Freefall.txt").exists()
            or b"com/xuanjun/assist/FreefallCapture" in (extract / "classes.dex").read_bytes()):
        raise ValueError("U1 Android APK contains the removed screen capture implementation")
    spec = importlib.util.spec_from_file_location("ip_ocr",ROOT / APP / "ip_ocr.py")
    ocr = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(ocr)
    ocr.verify(extract)
    verify_ip_calls(extract / "classes.dex")
    has_media = (extract / MEDIA).is_file()
    if has_media != receipt["meetingMediaIncluded"]:
        raise ValueError("U1 Android APK media payload differs from the archived receipt")
    flags = ["-P", "16"] if has_media else []
    subprocess.run([str(tools_dir() / "zipalign"), "-c", *flags, "4", str(apk)], check=True, timeout=60)
    output = subprocess.check_output(
        [str(tools_dir() / "aapt"), "dump", "badging", str(apk)], text=True, encoding="utf-8", timeout=60,
    ).splitlines()
    permissions = {
        match.group(1)
        for line in output
        if (match := re.match(r"uses-permission: name='([^']+)'", line))
    }
    if "android.permission.RECORD_AUDIO" not in permissions:
        raise ValueError("U1 Android APK is missing the original audio permission")
    if "android.permission.FOREGROUND_SERVICE_MEDIA_PROJECTION" in permissions:
        raise ValueError("U1 Android APK retains the removed screen capture permission")
    if ("android.permission.CAMERA" in permissions) != has_media:
        raise ValueError("U1 Android APK camera permission differs from its included meeting support")
    if has_media and not all(
        (extract / "assets/licenses/webrtc" / name).is_file() for name in MEDIA_LICENSES
    ):
        raise ValueError("U1 Android APK meeting media is missing its reviewed license files")
    package_line = next(line for line in output if line.startswith("package: "))
    actual = dict(re.findall(r"([A-Za-z]+)='([^']*)'", package_line))
    if (
        actual.get("name") != PACKAGE or actual.get("versionCode") != receipt["versionCode"]
        or actual.get("versionName") != receipt["versionName"] or "sdkVersion:'26'" not in output
        or f"targetSdkVersion:'{SDK_LEVEL}'" not in output
        or not any(line.startswith("launchable-activity: name='com.xuanjun.customer.review.NativeWorkspaceActivity'")
                   for line in output)
    ):
        raise ValueError("Unexpected Android APK identity, supported SDKs or native launcher")
    print(f"U1_ANDROID_CANDIDATE {apk.name} {receipt['apk']['sha256']} unsigned meetingMedia={has_media}")


def main():
    if (
        os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
        or os.getenv("RUNNER_OS") != "Linux" or os.getenv("XJ_CLOUD_ONLY") != "1"
    ):
        raise SystemExit("Requires the original GitHub-hosted Linux workflow")
    work, out, extract = (Path(os.environ["XJ_" + name]).resolve(strict=True) for name in ("WORK", "OUT", "EXTRACT"))
    if sys.argv[1:] == ["build"]:
        build(work, out)
    elif sys.argv[1:] == ["unpack"]:
        unpack(out, extract)
    elif sys.argv[1:] == ["test"]:
        test(out, extract)
    else:
        raise SystemExit("Expected one original workflow stage: build, unpack or test")


if __name__ == "__main__":
    main()
