"""Reuse the enterprise Android OCR assets in the U1 hosted build."""
import hashlib
import json
import os
from pathlib import Path
import shutil
from urllib.request import urlopen
from zipfile import ZipFile

SOURCE = Path(__file__).resolve().parent.parent / "enterprise-ocr-check-1223"
MANIFEST = SOURCE / "services/ocr_engine/model_manifest.json"
ORT = "https://repo.maven.apache.org/maven2/com/microsoft/onnxruntime/onnxruntime-android/1.31.0/onnxruntime-android-1.31.0.aar"
ORT_SHA = "72683787a80d0608a3121b967d8e1239aef48286826661c953211626690540a7"


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def fetch(url, expected, path):
    if os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or os.getenv("GITHUB_ACTIONS") != "true":
        raise RuntimeError("OCR staging requires GitHub-hosted Actions")
    with urlopen(url, timeout=120) as stream, path.open("xb") as out:
        shutil.copyfileobj(stream, out)
    if digest(path) != expected:
        raise ValueError("Unexpected OCR input " + path.name)


def stage(tmp):
    folder = tmp / "ip-ocr"
    folder.mkdir()
    assets = folder / "assets/ocr"
    assets.mkdir(parents=True)
    shutil.copyfile(SOURCE / "DeviceOcr.java", tmp / "DeviceOcr.java")
    shutil.copyfile(MANIFEST, assets / MANIFEST.name)
    models = json.loads(MANIFEST.read_bytes())["model_set"]["files"]
    if len(models) != 3:
        raise ValueError("Expected detector, classifier and recognizer")
    for item in models.values():
        name = item["filename"]
        if Path(name).name != name or not item["url"].startswith("https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/"):
            raise ValueError("Unexpected OCR asset source")
        fetch(item["url"], item["sha256"], assets / name)
    for name in ("LICENSE-2.0.txt", "NOTICE.md"):
        shutil.copyfile(MANIFEST.parent / "model_distribution" / name, assets / name)
    (assets / "runtime").mkdir()
    for name in ("LICENSE", "ThirdPartyNotices.txt"):
        shutil.copyfile(SOURCE / "notices" / name, assets / "runtime" / name)
    aar = tmp / "ort.aar"
    fetch(ORT, ORT_SHA, aar)
    native = folder / "lib/arm64-v8a"
    native.mkdir(parents=True)
    with ZipFile(aar) as archive:
        (tmp / "ip-ocr.jar").write_bytes(archive.read("classes.jar"))
        for name in archive.namelist():
            if name.startswith("jni/arm64-v8a/") and name.endswith(".so"):
                (native / Path(name).name).write_bytes(archive.read(name))
    for name in ("libonnxruntime.so", "libonnxruntime4j_jni.so"):
        if not (native / name).is_file():
            raise ValueError("Missing ARM64 runtime " + name)


def integrate(source, replace):
    # Apply after the U1 meeting dependency is added to javac and D8.
    jar = "Path.cwd()/'meeting-webrtc/classes.jar'"
    source = replace(source, "str("+jar+"),'-d',classes,",
                     "str("+jar+")+os.pathsep+str(Path.cwd()/'ip-ocr.jar'),'-d',classes,")
    source = replace(source, "*classes.rglob('*.class'),"+jar+")",
                     "*classes.rglob('*.class'),"+jar+",Path.cwd()/'ip-ocr.jar')")
    marker = "z.write(d/'classes.dex','classes.dex')"
    return replace(source, marker, marker + """
        ocr=Path.cwd()/'ip-ocr'
        for item in sorted(ocr.rglob('*')):
            if item.is_file():
                z.write(item,item.relative_to(ocr).as_posix(),compress_type=zipfile.ZIP_STORED)""")


def verify(extract):
    assets = extract / "assets/ocr"
    if digest(assets / MANIFEST.name) != digest(MANIFEST):
        raise ValueError("Packaged OCR manifest differs")
    for row in json.loads(MANIFEST.read_bytes())["model_set"]["files"].values():
        if digest(assets / row["filename"]) != row["sha256"]:
            raise ValueError("Packaged OCR model differs")
    dex = (extract / "classes.dex").read_bytes()
    for symbol in (b"Lcom/xuanjun/mobile/DeviceOcr;", b"Lai/onnxruntime/OrtSession;"):
        if symbol not in dex:
            raise ValueError("Missing OCR code")
    for name in ("libonnxruntime.so", "libonnxruntime4j_jni.so"):
        if not (extract / "lib/arm64-v8a" / name).is_file():
            raise ValueError("Missing OCR runtime")
    for name in ("LICENSE-2.0.txt", "NOTICE.md", "runtime/LICENSE", "runtime/ThirdPartyNotices.txt"):
        if not (assets / name).is_file():
            raise ValueError("Missing OCR attribution")
