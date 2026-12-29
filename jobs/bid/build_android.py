"""Build both unsigned variants for one Android host on a clean hosted runner."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

from host.overlay import EA, GA, stage


HOST_SHA = "6829df51ef530c500de01633420f213c00f094c6"
TARGETS = {"general-android": GA, "enterprise-android": EA}


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def add_inputs(script, general, pane):
    """Extend the pinned script's explicit compiler and pre-zipalign asset lists."""
    code = script.read_text(encoding="utf-8")
    anchor = "'NativeWorkspaceActivity.java','WalletOrder.java'," if general else "sources=['CenterApi.java',"
    replacement = (f"'{pane.name}'," + anchor if general else anchor + f"'{pane.name}',")
    packaging = "    with zipfile.ZipFile(raw,'a') as z:"
    if code.count(anchor) != 1 or code.count(packaging) != 1:
        raise RuntimeError("Unexpected host source layout")
    code = code.replace(anchor, replacement).replace(packaging, packaging + """
        bid_assets = Path(os.environ['XJ_BID_ASSETS'])
        for asset in sorted((bid_assets / 'bid').rglob('*')):
            if asset.is_file():
                z.write(asset, 'assets/' + asset.relative_to(bid_assets).as_posix())""")
    script.write_text(code, encoding="utf-8")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("target", choices=TARGETS)
    target = parser.parse_args().target
    if (os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("RUNNER_OS") != "Linux" or os.getenv("GITHUB_ACTIONS") != "true"):
        raise SystemExit("Requires a GitHub-hosted Linux runner")
    root = Path(__file__).resolve().parents[2] / "host-src"
    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip()
    if commit != HOST_SHA:
        raise RuntimeError("Unexpected Android host revision")
    index = root / "jobs" / target / "public-inputs.json"
    inputs = json.loads(index.read_text(encoding="utf-8-sig"))
    for rel, size, digest in inputs["items"]:
        path = (root / rel).resolve(strict=True)
        if not path.is_relative_to(root) or path.stat().st_size != size or sha(path) != digest:
            raise RuntimeError("Host build input changed: " + rel)
    version = inputs["version"]
    workspace = root / TARGETS[target]
    output = Path(os.environ["XJ_OUT"]).resolve()
    output.mkdir(parents=True, exist_ok=True)
    general = target == "general-android"
    variants = (
        (("candidate", []), ("qa", ["--native-qa"])) if general
        else (("review", ["--ui-review"]), ("regular", []))
    )
    artifacts = {}
    native_receipts = []
    with tempfile.TemporaryDirectory(dir=os.environ["RUNNER_TEMP"]) as temp:
        assets = Path(temp) / "assets"
        frozen = Path(temp) / "sources"
        frozen.mkdir()
        pane = stage(root, target, assets)
        script = workspace / "build.py"
        add_inputs(script, general, pane)
        files = {f.relative_to(assets).as_posix(): f.read_bytes()
                 for f in assets.rglob("*") if f.is_file()}
        env = dict(os.environ, XJ_CLOUD_ONLY="1", XJ_BID_ASSETS=str(assets),
                   XJ_ANDROID_BUILD_DIR=str(output), XJ_ENTERPRISE_PAIR_SOURCES=str(frozen))
        env.pop("PYTHONOPTIMIZE", None)
        for variant, flags in variants:
            subprocess.run([sys.executable, "-B", "build.py", *flags], cwd=workspace,
                           env=env, check=True, timeout=720)
            if general:
                apk = output / f"Xuanjun-AI-{version}-native-{variant}-unsigned.apk"
                receipt = json.loads(apk.with_suffix(".ui.json").read_text(encoding="utf-8"))
                if receipt["packageSha256"] != sha(apk):
                    raise RuntimeError("General APK receipt mismatch")
                native_receipts.append(receipt)
            else:
                suffix = "-ui-review" if variant == "review" else ""
                apk = output / f"Enterprise-{version}{suffix}-unsigned.apk"
                shutil.move(workspace / apk.name, apk)
            with zipfile.ZipFile(apk) as archive:
                package = "customer/review" if general else "enterprise"
                if f"Lcom/xuanjun/{package}/BidPane;".encode() not in archive.read("classes.dex"):
                    raise RuntimeError("Missing native BidPane")
                for rel, content in files.items():
                    name = "assets/" + rel
                    if archive.namelist().count(name) != 1 or archive.read(name) != content:
                        raise RuntimeError("APK asset mismatch: " + rel)
            artifacts[variant] = dict(file=apk.name, bytes=apk.stat().st_size, sha256=sha(apk))
    if general and any(native_receipts[0][k] != native_receipts[1][k]
                       for k in ("classes", "sources")):
        raise RuntimeError("Unpaired general Android native views")
    result = dict(target=target, version=version, code=inputs["code"], host=commit,
                  revision=os.environ["GITHUB_SHA"], run=os.environ["GITHUB_RUN_ID"],
                  inputs=sha(index), pane=sha(pane), builder=sha(script),
                  scope="Unsigned Android candidates only", artifacts=artifacts)
    if not general:
        result["pair"] = artifacts
    (output / (target + ".json")).write_text(json.dumps(result, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
