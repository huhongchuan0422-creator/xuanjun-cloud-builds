"""Build the general MSI using the verified cloud payloads and original assembler."""
import json
import os
from pathlib import Path
import runpy
import subprocess
import sys
import xml.etree.ElementTree as ET
from zipfile import ZipFile, ZipInfo

here = Path(__file__).resolve().parent
root = here.parents[1]
shared = here.parent / "enterprise-windows-msi"
sys.path.insert(0, str(shared))
from ci import fetch, stage_files, copy_member, sha


def main():
    if os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted" or os.environ.get("RUNNER_OS") != "Windows":
        raise SystemExit("Hosted Windows required")
    work = Path(os.environ["RUNNER_TEMP"]) / "general-stage"
    work.mkdir()
    native = root / "work/acp-integration/family/shared-modules/xj3/windows"
    dest = native / "candidate/local-ai"
    pins = json.loads((shared / "cloud-inputs.json").read_bytes())
    pins = {key: pins[key] for key in ("acp", "tools")}
    pins["offline"] = dict(artifact=18156396389, run=52547612689, bytes=617508120,
                           revision="297bb5d9290080bec721a3cbbc9a371070af0638",
                           sha256="2672c554aa4c22e4c6895f5e74b60e46a0f86e3f1c5379d5c024edd635ab0938")
    archives = {key: fetch(pin, work) for key, pin in pins.items()}
    os.environ.pop("GH_TOKEN", None)
    stage_files(archives["acp"], {name: dest / "acp" / name for name in ("codex-acp.exe", "LICENSE.txt", "package.json")})
    stage_files(archives["offline"], {"general-windows-offline.zip": work / "offline.zip"})
    stage_files(archives["tools"], {"desktop-tools.zip": work / "tools.zip"})
    manifest = json.loads((native / "local-model.json").read_bytes())
    with ZipFile(work / "offline.zip") as archive:
        for name in manifest:
            if not name.startswith(("context-mode/", "freefall/", "acp/")):
                copy_member(archive, name, dest / name)
    notices = dest / "freefall/Freefall-notices.zip"
    notices.parent.mkdir(parents=True)
    with ZipFile(work / "tools.zip") as tools, ZipFile(notices, "x") as bundle:
        lock = json.loads(tools.read("local-tools.json"))
        for name in tools.namelist():
            if name.startswith("freefall/notices/"):
                bundle.writestr(ZipInfo(name[9:]), tools.read(name))
            elif name in manifest:
                copy_member(tools, name, dest / name)
        if not bundle.namelist():
            raise ValueError("Missing helper licenses")
    for name, expected in manifest.items():
        actual = sha(dest / name)
        if name in ("freefall/freefall-view.exe", "freefall/Freefall-notices.zip"):
            if name.endswith(".exe") and actual != lock["freefall"]["sha256"]:
                raise ValueError("Freefall helper differs from cloud lock")
            manifest[name] = actual
        elif actual != expected:
            raise ValueError("Original component mismatch: " + name)
    (native / "local-model.json").write_text(json.dumps(manifest, sort_keys=True), "utf8")
    (native / "local-tools.json").write_text(json.dumps(lock, sort_keys=True), "utf8")
    os.environ.update(XJ_WORK=str(work), XJ_CLOUD_ONLY="1")
    host = runpy.run_path(str(here.parent / "general-windows-host/ci.py"))
    host["main"]("build")
    exe = work / "Xuanjun.exe"
    package = runpy.run_path(str(native / "package-native.py"))
    package["bundle"].check_assembly(exe, lock)
    package["bundle"].check_payload(dest / "context-mode", dest / "freefall/freefall-view.exe", lock)
    mapping = package["assemble"](work)
    out = work.parent / "general-msi-candidate"
    out.mkdir()
    msi = out / "Xuanjun-Native-0.1.157-x64.msi"
    wix = Path(os.environ["WIX"]) / "bin"
    subprocess.run([wix / "candle.exe", "-nologo", "-arch", "x64", "-dVersion=0.1.157",
                    "-dExe=" + str(exe), "Native.wxs"], cwd=work, check=True)
    subprocess.run([wix / "light.exe", "-nologo", "-spdb", "-sice:ICE91", "-out", msi,
                    "Native.wixobj"], cwd=work, check=True)
    subprocess.run([wix / "dark.exe", "-nologo", "-x", "extract", msi, "-o", "readback.wxs"],
                   cwd=work, check=True)
    product = ET.parse(work / "readback.wxs").find(".//{*}Product")
    if product.get("Version") != "0.1.157" or product.get("UpgradeCode").strip("{}").upper() != "1B3F76EA-4473-4ADF-A30D-6E1A2DA2DDD6":
        raise ValueError("General MSI identity mismatch")
    checks = {key: value[1] for key, value in mapping.items()}
    checks["NativeExe"] = sha(exe)
    if {p.name: sha(p) for p in (work / "extract/File").iterdir()} != checks:
        raise ValueError("General MSI payload mismatch")
    receipt = dict(version="0.1.157", sha256=sha(msi), files=checks, inputs=pins, tools=lock)
    (out / "verified.json").write_text(json.dumps(receipt, indent=2), "utf8")


if __name__ == "__main__":
    main()

