"""Build a separate, read-only Freefall helper candidate from a verified source zip."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import tarfile
import tomllib
import zipfile

import freefall_windows as previous


TARGET = "x86_64-pc-windows-gnu"
TOOL_VERSION = "1.101.0"
TOOL_MANIFEST = "b750ac42a1da37e4f7cb272b27926dccfd7832a5c502ec5706a4bb9c6e1f441f"
PATCH_SHA = "497d7c2483b00baf69de221fdf26b1bf9fcc69c4663d29d8288ad3e1e1b6738f"
METHOD_SHA = "e51b0cede47208e64a6260ce576d61748f0e7f794c6249e9ff9a27ccada6a120"


def digest(path):
    with Path(path).open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def fetch(path, url, expected):
    if not path.exists():
        tmp = path.with_suffix(path.suffix + ".part")
        subprocess.run(["curl.exe", "-fsSL", "--retry", "2", "--max-time", "300",
                        "--proto", "=https", url, "-o", tmp], check=True)
        if digest(tmp) != expected:
            raise ValueError(f"Unexpected download: {path.name}")
        tmp.replace(path)
    if digest(path) != expected:
        raise ValueError(f"Unexpected file: {path.name}")


def assembler_tools(cache):
    # Pinned mingw64.db SHA256SUM values. Keep the toolchain outside the shipped helper.
    packages = {
        "binutils-2.47-5": "a5e6de675bcd9d47bdb94f555ab6af9589a4c7dc813ab053c1c9c71f4aa03406",
        "gcc-libs-16.2.0-9": "04994387958c0726640ecb130d46f38e6ff93433aeda1d89c4779e16b9460b5d",
        "gettext-runtime-1.0-1": "be68d7f260633284b910c588c6d82ee304a81c8817a686d2cd9df83f872c27af",
        "libiconv-1.19.1-1": "50e915aa36fdbe6c84acc8954e939275609ba051cdb4eeeff3884453c28efde0",
        "libwinpthread-14.0.0.r777.g38da246f8-2": "d91352e827624a80a91a11bc164453156ff51ef5628098c33ddb4d5316134d07",
        "zlib-1.4-3": "5b9d8501886814d21a621635c28855737218c21dac97701a71b66e4ae8cd5e7e",
        "zstd-1.6.0-1": "a923bc374cafd840cc05d7a35cafe84b3a8623469afe47c847ebc77509f82d7d",
    }
    module = cache / "zstd-python"
    if not (module / "zstandard").is_dir():
        subprocess.run([sys.executable, "-m", "pip", "install", "--disable-pip-version-check",
                        "--only-binary=:all:", "--no-deps", "--target", str(module),
                        "zstandard==0.26.0"], check=True, stdout=sys.stderr)
    sys.path.insert(0, str(module))
    try:
        import zstandard
    finally:
        sys.path.pop(0)
    out = cache / "mingw-as/bin"
    out.mkdir(parents=True, exist_ok=True)
    for package, expected in packages.items():
        archive = cache / f"mingw-w64-x86_64-{package}-any.pkg.tar.zst"
        fetch(archive, "https://repo.msys2.org/mingw/mingw64/" + archive.name, expected)
        with archive.open("rb") as raw, zstandard.ZstdDecompressor().stream_reader(raw) as stream:
            with tarfile.open(fileobj=stream, mode="r|") as tar:
                for entry in tar:
                    if entry.isfile() and re.fullmatch(r"mingw64/bin/(as\.exe|[\w.+-]+\.dll)", entry.name):
                        dest = out / Path(entry.name).name
                        data = tar.extractfile(entry).read()
                        if not dest.is_file() or digest(dest) != hashlib.sha256(data).hexdigest():
                            dest.write_bytes(data)


def toolchain(cache):
    root = cache / ("rust-gnu-" + TOOL_VERSION)
    manifest = cache / "channel-rust-stable.toml"
    fetch(manifest, f"https://static.rust-lang.org/dist/channel-rust-{TOOL_VERSION}.toml", TOOL_MANIFEST)
    packages = tomllib.loads(manifest.read_text("utf8"))["pkg"]
    needed = [root / "bin" / f"{tool}.exe" for tool in ("cargo", "rustc")]
    needed.append(root / "lib/rustlib" / TARGET / "bin/self-contained/x86_64-w64-mingw32-gcc.exe")
    if not all(p.is_file() for p in needed):
        for item in ("rustc", "cargo", "rust-std", "rust-mingw"):
            spec = packages[item]["target"][TARGET]
            url = spec["xz_url"]
            archive = cache / url.rsplit("/", 1)[-1]
            fetch(archive, url, spec["xz_hash"])
            with tarfile.open(archive, mode="r|xz") as stream:
                for m in stream:
                    parts = m.name.split("/")[2:]
                    if not m.isfile() or not parts or parts[0] not in ("bin", "lib", "libexec", "share"):
                        continue
                    if parts[0] == "share" and not parts[-1].startswith(("LICENSE", "COPYRIGHT", "NOTICE")):
                        continue
                    dest = root.joinpath(*parts).resolve()
                    if not dest.is_relative_to(root):
                        raise ValueError("Toolchain entry escapes tool cache")
                    dest.parent.mkdir(parents=True, exist_ok=True)
                    with dest.open("wb") as output:
                        shutil.copyfileobj(stream.extractfile(m), output)
    assembler = needed[-1].with_name("as.exe")
    if not assembler.exists():
        external = cache / "mingw-as/bin/as.exe"
        if not external.is_file():
            assembler_tools(cache)
        assembler.hardlink_to(external)
    if digest(assembler) != "7f1a21790f3aed1d7c269886f1e4be3ed97bbbe7c2d23db2dc96fac81a36822f":
        raise ValueError("Unexpected assembler digest")
    return root


def check_hosted_identity(exe, cache):
    data = exe.read_bytes()
    if data[:2] != b"MZ" or len(data) < 64:
        raise ValueError("Expected a Windows Freefall candidate")
    header = struct.unpack_from("<I", data, 60)[0]
    if (header + 12 > len(data) or data[header:header + 4] != b"PE\0\0"
            or struct.unpack_from("<I", data, header + 8)[0] != 0):
        raise ValueError("Expected the normalized Freefall PE timestamp")
    folded = data.lower()
    for path in (str(cache), cache.as_posix()):
        if any(path.lower().encode(encoding) in folded for encoding in ("utf-8", "utf-16le")):
            raise ValueError("Hosted Freefall candidate embeds its build directory")


def build(archive, sha256, version="0.3.2", *, cache=None, hosted_identity=False):
    archive = Path(archive).resolve(strict=True)
    sha256 = sha256.lower()
    version = version.removeprefix("v")
    if not re.fullmatch(r"\d+\.\d+\.\d+", version) or digest(archive) != sha256:
        raise ValueError("Unexpected Freefall source archive or version")
    shared_method = Path(__file__).with_name("freefall-selected-window.rs")
    if shared_method.is_file():
        normalized = shared_method.read_text("utf8").encode("utf8")
        if hashlib.sha256(normalized).hexdigest() != METHOD_SHA:
            raise ValueError("Selected-window adaptation differs from the verified original")
    else:
        previous.verify(previous.PATCHED, PATCH_SHA)
    cache = Path(cache or Path(os.environ["LOCALAPPDATA"]) / "Xuanjun-UI-QA-cache/tool-upstream").resolve()
    cache.mkdir(parents=True, exist_ok=True)
    root = cache / ("ff-" + sha256[:16] + ("-reproducible" if hosted_identity else ""))
    src = root / ("freefall-" + version)
    clients = src / "clients"
    exe = root / "target/release/freefall-view.exe"
    manifest = root / "candidate.json"
    if manifest.exists():
        result = json.loads(manifest.read_text("utf8"))
        if (result["version"] == version and result["sourceSha256"] == sha256
                and result["mainSha256"] == hashlib.sha256(previous.MAIN.encode()).hexdigest()
                and result["patchSha256"] == PATCH_SHA and exe.exists() and result["sha256"] == digest(exe)):
            previous.check(exe)
            if hosted_identity:
                check_hosted_identity(exe, cache)
            return result
    tools = toolchain(cache)
    with zipfile.ZipFile(archive) as z:
        for item in z.infolist():
            if not (item.filename.startswith(src.name + "/clients/") or item.filename == src.name + "/LICENSE"):
                continue
            if not (root / item.filename).resolve().is_relative_to(src):
                raise ValueError("Archive entry escapes source directory")
            z.extract(item, root)
    workspace = tomllib.loads((clients / "Cargo.toml").read_text("utf8"))["workspace"]["package"]
    if workspace["version"] != version or workspace["license"] != "MIT" or not (src / "LICENSE").is_file():
        raise ValueError("Review the upstream license and version before adapting this release")
    capture = clients / "windows/src/win/capture.rs"
    text = capture.read_text("utf8")
    anchor = "    fn encode(&self, img: Bgra, owner: Option<TargetBinding>)"
    if shared_method.is_file():
        method = shared_method.read_text("utf8")
    else:
        old = previous.PATCHED.read_text("utf8")
        method = old[old.index("    /// Read only the explicitly selected"):old.index(anchor)]
    if text.count(anchor) != 1 or "fn grab_selected_window(" in text:
        raise ValueError("Selected-window adaptation requires review")
    # Preserve upstream privacy handling and graft only the original window binding.
    text = text.replace(anchor, method + anchor).replace(
        "use windows::Win32::UI::WindowsAndMessaging::MONITORINFOF_PRIMARY;",
        "use windows::Win32::UI::WindowsAndMessaging::{GetForegroundWindow, MONITORINFOF_PRIMARY};")
    capture.write_text(text, encoding="utf8", newline="\n")
    (clients / "windows/src/bin/freefall-view.rs").write_text(previous.MAIN, encoding="utf8", newline="\n")
    env = os.environ.copy()
    env.update(CARGO_HOME=str(cache / "cargo-gnu"), CARGO_TARGET_DIR=str(root / "target"),
               PATH=os.pathsep.join([str(tools / "bin"), str(tools / "lib/rustlib" / TARGET / "bin/self-contained"),
                                     str(cache / "mingw-as/bin"), env["PATH"]]),
               CARGO_HTTP_MULTIPLEXING="false", RUSTFLAGS="-Clinker=x86_64-w64-mingw32-gcc.exe -Clink-self-contained=yes",
               RUSTC=str(tools / "bin/rustc.exe"))
    if hosted_identity:
        flags = env.pop("RUSTFLAGS").split()
        flags.extend(("-Clink-arg=-Wl,--no-insert-timestamp",
                      "--remap-path-prefix=" + str(cache) + "=/xuanjun/freefall-build",
                      "--remap-path-prefix=" + cache.as_posix() + "=/xuanjun/freefall-build"))
        env.update(CARGO_ENCODED_RUSTFLAGS="\x1f".join(flags), SOURCE_DATE_EPOCH="0")
    command = [tools / "bin/cargo.exe", "build", "--locked", "--release", "--bin", "freefall-view", "-j", "3"]
    with (root / "build.log").open("wb") as log:
        status = subprocess.run(command, cwd=clients, env=env, stdout=log, stderr=subprocess.STDOUT)
    if status.returncode:
        raise RuntimeError((root / "build.log").read_text("utf8", errors="replace")[-1400:])
    if hosted_identity:
        check_hosted_identity(exe, cache)
    previous.check(exe)
    notices = []
    for crate in sorted((cache / "cargo-gnu/registry/src").glob("*/*")):
        for f in sorted(crate.iterdir()):
            if f.is_file() and f.name.upper().startswith(("LICENSE", "COPYING", "NOTICE")):
                notices.append(str(f))
    result = dict(version=version, sourceSha256=sha256, exe=str(exe), sha256=digest(exe),
                  manifest=str(manifest), patchSha256=PATCH_SHA, captureSha256=digest(capture),
                  mainSha256=hashlib.sha256(previous.MAIN.encode()).hexdigest(),
                  lockSha256=digest(clients / "Cargo.lock"), license=str(src / "LICENSE"), notices=notices,
                  toolchain=TOOL_VERSION, negativeChecks=["no arguments", "zero binding", "invalid creation time"],
                  candidateOnly=True)
    manifest.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf8")
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True)
    parser.add_argument("--sha256", required=True)
    parser.add_argument("--version", default="0.3.2")
    parser.add_argument("--cache")
    try:
        data = build(**vars(parser.parse_args()))
        print(json.dumps({k: v for k, v in data.items() if k != "notices"}, ensure_ascii=False))
    except (OSError, ValueError, RuntimeError, subprocess.CalledProcessError) as problem:
        sys.exit(str(problem))
