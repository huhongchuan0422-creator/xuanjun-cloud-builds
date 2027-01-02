"""Verify and describe an explicitly prepared U1 offline meeting ASR payload."""
import hashlib
import re
from pathlib import Path, PureWindowsPath

INSTALL_ROOT = "native-meeting/asr"
MODEL_PINS = {
    "model/decoder.onnx": "a1cbc9eac2d5e3fb6617a218c67ad6daaa7f4e0fd225f08b2c22ab0413c8c257",
    "model/encoder.int8.onnx": "908596dcc137a73b95be908ca55e88caa1b3dbbe8027c171615f4b0609c5eb1e",
    "model/joiner.int8.onnx": "aedb7fa697b2ab43f20499826fff7c997eea7d67db77be97769aeeeb726e63b3",
    "model/tokens.txt": "b818a60878b9aae978cbb8ad594acbd403d76d1af2e31ef4197c84e2dbdba27c",
}
REQUIRED = {
    "python.exe",
    "THIRD-PARTY-NOTICES.txt", "licenses/Python.txt", "licenses/NumPy.txt",
    "licenses/Sherpa-ONNX.txt", "licenses/X-ASR.txt",
    "licenses/ONNXRuntime.txt",
    "Lib/site-packages/numpy/__init__.py",
    "Lib/site-packages/sherpa_onnx/__init__.py",
    "Lib/site-packages/sherpa_onnx/lib/onnxruntime.dll",
    "Lib/site-packages/sherpa_onnx/lib/sherpa-onnx-c-api.dll",
    "Lib/site-packages/sherpa_onnx/lib/sherpa-onnx-cxx-api.dll",
} | MODEL_PINS.keys()
BACKPORT = {
    "Lib/site-packages/audioop/__init__.py",
    "Lib/site-packages/audioop/_audioop.pyd",
    "licenses/Audioop-LTS.txt",
}
PYTHON_CORE = re.compile(r"python3[0-9]+t?\.(?:dll|zip|_pth)", re.IGNORECASE)
CPYTHON_EXTENSION = re.compile(r"\.cp([0-9]+)(t?)-win_[a-z0-9]+\.pyd$", re.IGNORECASE)


def python_profile(files):
    core = {name for name in files if PYTHON_CORE.fullmatch(name)}
    for version in ("312", "314"):
        if core == {f"python{version}.{suffix}" for suffix in ("dll", "zip", "_pth")}:
            for name in files:
                extension = CPYTHON_EXTENSION.search(name)
                if extension and (extension.group(1) != version or extension.group(2)
                                  or not name.endswith("-win_amd64.pyd")):
                    raise ValueError("ASR Python extension does not match the runtime: " + name)
            return version
    raise ValueError("Expected one conventional Python 3.12 or 3.14 x64 runtime")


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def parse_lock(lock):
    files = {}
    seen = set()
    for line in lock.read_text(encoding="ascii").splitlines():
        digest, sep, relative = line.partition("  ")
        path = PureWindowsPath(relative)
        if (not sep or not re.fullmatch(r"[0-9a-f]{64}", digest)
                or not re.fullmatch(r"[A-Za-z0-9_./-]+", relative)
                or relative != path.as_posix()
                or any(p in (".", "..") or p.endswith(".") or PureWindowsPath(p).is_reserved()
                       for p in path.parts)
                or path.is_absolute() or path.anchor
                or relative.lower() in seen
                or relative.lower() in ("manifest.sha256", "meeting-asr-worker.py")):
            raise ValueError("Invalid or duplicate ASR lock entry")
        files[relative] = digest
        seen.add(relative.lower())
    version = python_profile(files)
    required = REQUIRED | {f"Lib/site-packages/sherpa_onnx/lib/_sherpa_onnx.cp{version}-win_amd64.pyd"}
    if version == "314":
        required |= BACKPORT
    missing = required - files.keys()
    if missing:
        raise ValueError("Missing ASR payload or license entries: " + ", ".join(sorted(missing)))
    if any(files[name] != expected for name, expected in MODEL_PINS.items()):
        raise ValueError("ASR model differs from the verified X-ASR 480ms release")
    return files


def payloads(bundle, lock, worker, manifest):
    """Only install explicitly locked files, and pin the resulting manifest in the executable."""
    root = bundle.resolve(strict=True)
    files = parse_lock(lock)
    version = python_profile(files)
    payload = {}
    for relative, expected in files.items():
        source = root / relative
        if (source.resolve(strict=True) != source or not source.is_file()
                or sha(source) != expected):
            raise ValueError("Invalid ASR bundle file: " + relative)
        payload[relative] = source
    paths = (root / f"python{version}._pth").read_text(encoding="ascii").splitlines()
    entries = [line.strip() for line in paths if line.strip() and not line.lstrip().startswith("#")]
    if set(entries) != {f"python{version}.zip", ".", "Lib/site-packages"} or len(entries) != 3:
        raise ValueError("Expected an isolated Python search path matching the bundled runtime")
    payload["meeting-asr-worker.py"] = worker
    files["meeting-asr-worker.py"] = sha(worker)
    manifest.write_bytes("".join(f"{value}  {name}\n" for name, value in sorted(files.items())).encode("ascii"))
    payload["manifest.sha256"] = manifest
    return {f"{INSTALL_ROOT}/{name}": source for name, source in payload.items()}
