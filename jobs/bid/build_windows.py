"""Build-only Windows native candidates on disposable GitHub-hosted runners.

Use separate clean host-src checkouts in the two Windows matrix jobs.
This packages the original host EXE, not its MSI, optional offline tools
or the WebView2 Evergreen Runtime. It never launches the candidate.
"""
import base64
import hashlib
import io
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
import urllib.request
from zipfile import ZIP_DEFLATED, ZipFile

from host import overlay

REV = "6829df51ef530c500de01633420f213c00f094c6"
CLIENTS = {"general-windows": ("Xuanjun.exe", "0.1.157"),
           "enterprise-windows": ("Enterprise.exe", "0.1.197")}
SDK = "1.0.2903.40"
# NuGet catalog0/data/2024.11.18.06.53.26/microsoft.web.webview2.1.0.2903.40.json
SDK_HASH = "pDLSrpyma3xyOGXlw3Aowy7XceBdeJbukZzKLVdPCFvyfnn8PrCLylMn6c456ja0TcOOal8IdQCVONDRU2OGkw=="
DLLS = ("Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll")


def inputs(native, payload):
    url = ("https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/"
           f"{SDK}/microsoft.web.webview2.{SDK}.nupkg")
    with urllib.request.urlopen(url, timeout=90) as response:
        data = response.read()
    if hashlib.sha512(data).digest() != base64.b64decode(SDK_HASH, validate=True):
        raise ValueError("WebView2 SDK digest mismatch")
    with ZipFile(io.BytesIO(data)) as sdk:
        for name in DLLS:
            (payload / name).write_bytes(sdk.read("lib/net462/" + name))
            shutil.copyfile(payload / name, native / name)
        (payload / "WebView2Loader.dll").write_bytes(
            sdk.read("runtimes/win-x64/native/WebView2Loader.dll"))
        for name in ("LICENSE.txt", "NOTICE.txt"):
            (payload / ("WebView2-" + name)).write_bytes(sdk.read(name))


def main(target):
    if (os.getenv("RUNNER_ENVIRONMENT") != "github-hosted" or
            os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_OS") != "Windows"):
        raise SystemExit("Requires GitHub-hosted Windows")
    exe, version = CLIENTS[target]
    root = Path("host-src").resolve(strict=True)
    if subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip() != REV:
        raise ValueError("Unexpected host revision")
    out = Path(os.environ["XJ_OUT"]).resolve()
    out.mkdir(exist_ok=True, parents=True)
    with TemporaryDirectory(dir=os.environ["RUNNER_TEMP"]) as temp:
        payload = Path(temp) / "package"
        payload.mkdir()
        native = root / overlay.GW
        pane = overlay.stage(root, target, payload)
        # Both original compilers read the same one-line csc response from
        # build.ps1 and run with this directory as their working directory.
        # Keep every new argument relative (both parsers split on spaces).
        if pane.parent != native:
            shutil.copyfile(pane, native / pane.name)
        inputs(native, payload)
        compiler = native / "build.ps1"
        original = compiler.read_bytes()
        anchor = b"/target:winexe "
        if original.count(anchor) != 1:
            raise ValueError("Original native compiler line changed")
        flags = ["/platform:x64", *("/r:" + name for name in DLLS), ""]
        if target == "general-windows":
            # csc starts a second output if /out appears after the first source.
            if original.count(b" Wallet.cs CenterSession.cs") != 1:
                raise ValueError("Original source list changed")
            original = original.replace(b" Wallet.cs CenterSession.cs", b" Wallet.cs CenterSession.cs BidPane.cs")
        else:
            flags.insert(-1, pane.name)
        compiler.write_bytes(original.replace(anchor, anchor + " ".join(flags).encode("ascii")))
        entry = root / "jobs" / (target + "-host") / "ci.py"
        env = dict(os.environ, XJ_WORK=str(payload), XJ_CLOUD_ONLY="1",
                   XJ_BUILD_TEMP=temp, PYTHONUTF8="1")
        subprocess.run([sys.executable, "-B", str(entry), "build"], env=env,
                       cwd=root, check=True, timeout=420)
        # Only public feature files and selected runtime inputs belong here.
        paths = [exe, *DLLS, "WebView2Loader.dll", "WebView2-LICENSE.txt", "WebView2-NOTICE.txt",
                 "bid/bid.js", "bid/bid.css", "bid/host/entry.js",
                 "bid/host/screen.js", "bid/host/screen.html"]
        archive = out / f"{target}-{version}-bid-x64.zip"
        with ZipFile(archive, "x", ZIP_DEFLATED) as bundle:
            for name in paths:
                bundle.write(payload / name, name)
        receipt = dict(target=target, base=REV, hostVersion=version,
                       featureRevision=os.getenv("GITHUB_SHA"), executable=exe,
                       sdk=SDK, requires="Microsoft Edge WebView2 Evergreen Runtime (x64)",
                       archive=archive.name, bytes=archive.stat().st_size,
                       sha256=hashlib.sha256(archive.read_bytes()).hexdigest(),
                       files=paths, status="built-only")
        (out / (target + ".json")).write_text(json.dumps(receipt, indent=2), encoding="utf8")
        print(json.dumps(receipt))


if __name__ == "__main__":
    main(sys.argv[1])
