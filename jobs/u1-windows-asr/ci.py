"""Reproduce the reviewed Windows meeting ASR payload from its public origins."""

import json
import os
from pathlib import Path, PureWindowsPath
import shutil
import sys
from urllib.parse import urlparse
from urllib.request import urlopen
from zipfile import ZIP_STORED, ZipFile


ROOT = Path(__file__).resolve().parents[2]
HOST = ROOT / "work/desktop-center-1219/entitlements/enterprise-windows"
REVIEW = ROOT / "work/four-client-handoff/u1-meeting-asr/asr-bundle-31411"
LOCK = REVIEW / "reviewed.lock"
LOCK_SHA = "8d8c43e5b68c9474c576f4106799927ea84a9d14f6ebd3106eee04ba154b4946"
SOURCES = REVIEW / "source-receipts.json"
LICENSES = REVIEW / "license-sources.json"
NOTICES = REVIEW / "bundle/THIRD-PARTY-NOTICES.txt"
MODEL = ("https://huggingface.co/lorneluo/"
         "sherpa-onnx-x-asr-480ms-streaming-zipformer-transducer-zh-en-punct-int8-2026-06-05"
         "/resolve/4b86b17a5b96dcf6026a73e2239271faa9d6f5df/")
RUNTIME = "python-3.14.11-embed-amd64.zip"
WHEELS = (
    "sherpa_onnx-2.0.4-cp314-cp314-win_amd64.whl",
    "sherpa_onnx_core-2.0.4-py3-none-win_amd64.whl",
    "numpy-2.4.4-cp314-cp314-win_amd64.whl",
    "audioop_lts-0.3.1-cp313-abi3-win_amd64.whl",
)
WHEEL_LICENSES = {
    "LICENSE.txt": "Python.txt",
    "Lib/site-packages/numpy-2.4.4.dist-info/licenses/LICENSE.txt": "NumPy.txt",
    "Lib/site-packages/sherpa_onnx-2.0.4.dist-info/licenses/LICENSE": "Sherpa-ONNX.txt",
    "Lib/site-packages/audioop_lts-0.3.1.dist-info/licenses/LICENSE": "Audioop-LTS.txt",
}


def fetch(asr, url, destination, checksum, host, size=None):
    endpoint = urlparse(url)
    if endpoint.scheme != "https" or endpoint.netloc != host:
        raise ValueError("Unexpected ASR source origin")
    destination.parent.mkdir(parents=True, exist_ok=True)
    with urlopen(url, timeout=90) as response, destination.open("xb") as file:
        shutil.copyfileobj(response, file)
    if ((size is not None and destination.stat().st_size != size)
            or asr.sha(destination) != checksum):
        raise ValueError("ASR source byte identity differs: " + destination.name)


def extract(archive, destination, prefix, expected):
    with ZipFile(archive) as package:
        for member in package.infolist():
            relative = PureWindowsPath(member.filename.rstrip("/"))
            if (relative.anchor or relative.as_posix() != member.filename.rstrip("/")
                    or any(part == ".." or part.endswith(".") or PureWindowsPath(part).is_reserved()
                           for part in relative.parts)):
                raise ValueError("Unexpected ASR archive path")
            if member.is_dir():
                continue
            if prefix + relative.as_posix() not in expected:
                raise ValueError("ASR archive entry was not in the reviewed lock: " + member.filename)
            target = destination.joinpath(*relative.parts)
            target.parent.mkdir(parents=True, exist_ok=True)
            with package.open(member) as source, target.open("xb") as stream:
                shutil.copyfileobj(source, stream)


def assemble(asr, work, bundle, expected):
    records = json.loads(SOURCES.read_bytes())
    pins = {row["name"]: row for row in records}
    if len(records) != len(pins) or set(pins) != {RUNTIME, *WHEELS}:
        raise ValueError("Unexpected ASR source receipt set")
    for name in (RUNTIME, *WHEELS):
        runtime = name == RUNTIME
        pin = pins[name]
        if pin["publisherAlgorithm"] != "sha256" or pin["publisherChecksum"] != pin["sha256"]:
            raise ValueError("ASR source publisher digest differs from receipt")
        archive = work / "sources" / name
        host = "www.python.org" if runtime else "files.pythonhosted.org"
        fetch(asr, pin["url"], archive, pin["sha256"], host, pin["bytes"])
        prefix = "" if runtime else "Lib/site-packages/"
        extract(archive, bundle / prefix, prefix, expected)
    (bundle / "python314._pth").write_bytes(b"python314.zip\r\n.\r\nLib/site-packages\r\n")
    for relative, checksum in asr.MODEL_PINS.items():
        fetch(asr, MODEL + Path(relative).name, bundle / relative, checksum, "huggingface.co")
    licenses = bundle / "licenses"
    licenses.mkdir()
    for relative, name in WHEEL_LICENSES.items():
        shutil.copyfile(bundle / relative, licenses / name)
    origin = json.loads(LICENSES.read_bytes())
    if set(origin) != {"X-ASR.txt", "ONNXRuntime.txt", "ONNXRuntime-ThirdPartyNotices.txt"}:
        raise ValueError("Unexpected ASR license source set")
    for name, pin in origin.items():
        if expected["licenses/" + name] != pin["sha256"]:
            raise ValueError("ASR license source receipt differs from reviewed lock")
        fetch(asr, pin["url"], licenses / name, pin["sha256"], "raw.githubusercontent.com")
    shutil.copyfile(NOTICES, bundle / NOTICES.name)


def verify(asr, work, bundle, expected):
    actual = {file.relative_to(bundle).as_posix() for file in bundle.rglob("*") if file.is_file()}
    if actual != set(expected):
        raise ValueError("ASR payload file set differs from reviewed lock")
    asr.payloads(bundle, LOCK, HOST / "native-meeting/meeting-asr-worker.py",
                 work / "installer-manifest.sha256")


def main(stage):
    if (os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted"
            or os.getenv("RUNNER_OS") != "Windows" or os.getenv("XJ_CLOUD_ONLY") != "1"
            or os.getenv("GITHUB_REPOSITORY") != "huhongchuan0422-creator/xuanjun-cloud-builds"):
        raise SystemExit("Requires the original GitHub-hosted Windows worker")
    sys.path.insert(0, str(HOST))
    import u1_asr

    if u1_asr.sha(LOCK) != LOCK_SHA:
        raise ValueError("ASR payload lock is not the reviewed .234 runtime lock")
    expected = u1_asr.parse_lock(LOCK)
    work = Path(os.environ["XJ_WORK"])
    bundle = work / "asr"
    if stage == "build":
        assemble(u1_asr, work, bundle, expected)
    elif stage in {"unpack", "test"}:
        verify(u1_asr, work, bundle, expected)
        if stage == "test":
            output = Path(os.environ["XJ_OUT"])
            with ZipFile(output / "u1-asr.zip", "x", compression=ZIP_STORED) as payload:
                payload.write(LOCK, "asr.sha256")
                for name in sorted(expected):
                    payload.write(bundle / name, "asr/" + name)
            shutil.copyfile(SOURCES, output / SOURCES.name)
            shutil.copyfile(LICENSES, output / LICENSES.name)
    else:
        raise ValueError("Unexpected build stage")


if __name__ == "__main__":
    main(sys.argv[1])
