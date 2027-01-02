"""Run the existing Holdem Android build and regression on a hosted Windows runner."""

import hashlib
import json
import os
import re
from pathlib import Path
import subprocess
import sys
from shutil import copyfileobj
from urllib.request import urlopen
from zipfile import ZipFile


def stage_ocr(root):
    source = root / "work/enterprise-ocr-check-1223"
    manifest = json.loads((source / "services/ocr_engine/model_manifest.json").read_bytes())
    inputs = [(source / "ort.aar",
               "https://repo.maven.apache.org/maven2/com/microsoft/onnxruntime/onnxruntime-android/1.31.0/onnxruntime-android-1.31.0.aar",
               "72683787a80d0608a3121b967d8e1239aef48286826661c953211626690540a7")]
    for entry in manifest["model_set"]["files"].values():
        url = entry["url"]
        if not url.startswith("https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.9.2/"):
            raise ValueError("Unexpected OCR model source")
        inputs.append((source / "models" / url.rsplit("/", 1)[-1], url, entry["sha256"]))
    for path, url, expected in inputs:
        if not path.exists():
            path.parent.mkdir(parents=True, exist_ok=True)
            pending = path.with_suffix(path.suffix + ".part")
            with urlopen(url, timeout=60) as response, pending.open("wb") as out:
                copyfileobj(response, out)
            with pending.open("rb") as stream:
                if hashlib.file_digest(stream, "sha256").hexdigest() != expected:
                    raise RuntimeError("OCR dependency digest mismatch: " + path.name)
            pending.replace(path)


def verify_archive():
    apk = Path(os.environ["COACH_APK"]).resolve(strict=True)
    with apk.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    if (apk.stat().st_size != 173542881
            or digest != "59c9078a372d8e413a8a0548ed18345e48cf5b5e565747cb6451bd28be820995"):
        raise RuntimeError("Archived build 68 differs from the original signed APK")
    signing = subprocess.check_output(
        [os.environ["COACH_APKSIGNER"], "verify", "--print-certs", str(apk)], text=True
    )
    if ("Signer #1 certificate SHA-256 digest: "
            "84a2534f31a7e43258823d79254ba8e7cf1cc78dfa70c8d7c5b9c3e72f541e94") not in signing:
        raise RuntimeError("Original review signer does not match")
    identity = subprocess.check_output(
        [os.environ["COACH_AAPT"], "dump", "badging", str(apk)], encoding="utf-8"
    )
    if "package: name='com.xuanjun.holdem.review' versionCode='68' versionName='0.1.67'" not in identity:
        raise RuntimeError("Unexpected review package identity")
    with ZipFile(apk) as archive:
        if archive.testzip() is not None:
            raise RuntimeError("Archived installation package is corrupt")
        dex = b"".join(archive.read(name) for name in archive.namelist()
                       if name.startswith("classes") and name.endswith(".dex"))
        if b"x.message==='project'?'unavailable'" not in dex:
            raise RuntimeError("Original assistant project handling not found")
    print(json.dumps({"versionCode": 68, "version": "0.1.67",
                      "bytes": apk.stat().st_size, "sha256": digest, "archiveVerified": True}))


def main():
    if (os.environ.get("GITHUB_ACTIONS") != "true"
            or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted"):
        raise SystemExit("Requires a GitHub-hosted runner")
    stage, = sys.argv[1:]
    if stage == "verify-archive":
        verify_archive()
        return
    if os.environ.get("RUNNER_OS") != "Windows":
        raise SystemExit("The original Android build requires a Windows runner")

    root = Path(__file__).resolve().parents[2]
    project = root / "holdem-coach"
    output = Path(os.environ["XJ_OUT"]).resolve()
    apk = output / "HoldemCoach-review.apk"
    env = dict(os.environ, COACH_APK=str(apk), PYTHON=sys.executable)
    sdk = Path(env["ANDROID_HOME"]).resolve(strict=True)
    env["COACH_ANDROID_TOOLS"] = env["RUNNER_TEMP"]
    env["COACH_JAVA_HOME"] = env["JAVA_HOME_17_X64"]
    env["COACH_ANDROID_BUILD_TOOLS"] = str(sdk / "build-tools/35.0.0")
    env["COACH_ANDROID_JAR"] = str(sdk / "platforms/android-35/android.jar")
    env["COACH_AAPT"] = str(Path(env["COACH_ANDROID_BUILD_TOOLS"]) / "aapt.exe")
    env["COACH_SHARED_STAGE"] = str(root / "jobs/holdem-android/frozen-host-68")

    def run(*args):
        subprocess.run(args, env=env, cwd=project, check=True)

    if stage == "compile":
        stage_ocr(root)
        run("node", "android/build.cjs", "--compile-only")
    elif stage == "build":
        stage_ocr(root)
        output.mkdir(parents=True, exist_ok=True)
        run("node", "android/build.cjs")
        with apk.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        identity = subprocess.check_output(
            [str(Path(env["COACH_ANDROID_BUILD_TOOLS"]) / "aapt2.exe"),
             "dump", "badging", str(apk)], encoding="utf-8"
        )
        package = re.search(
            r"^package: name='com\.xuanjun\.holdem\.review' versionCode='(\d+)' versionName='([^']+)'",
            identity, re.MULTILINE
        )
        if not package:
            raise RuntimeError("Unexpected review package identity")
        receipt = {
            "repository": env["GITHUB_REPOSITORY"],
            "commit": env["GITHUB_SHA"],
            "run": f'https://github.com/{env["GITHUB_REPOSITORY"]}/actions/runs/{env["GITHUB_RUN_ID"]}',
            "version": package[2],
            "versionCode": int(package[1]),
            "file": apk.name,
            "bytes": apk.stat().st_size,
            "sha256": digest,
        }
        (output / "holdem-android.json").write_text(json.dumps(receipt, indent=2), encoding="utf-8")
    elif stage == "unpack":
        with ZipFile(apk) as archive:
            if archive.testzip() is not None or "AndroidManifest.xml" not in archive.namelist():
                raise RuntimeError("Invalid Android package")
    elif stage == "test":
        run("node", "test/apk.cjs")
        run("node", "test/flows.cjs")
    else:
        raise ValueError("Unknown workflow stage")


if __name__ == "__main__":
    main()
