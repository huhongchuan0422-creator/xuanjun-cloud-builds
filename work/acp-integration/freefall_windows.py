"""Build the offline, read-only Windows Freefall helper shared by both WPF hosts."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import zipfile

HERE = Path(__file__).resolve().parent
WORK = HERE / "ffbuild"
BUILD = Path(os.environ["TEMP"]) / "xj-ff-local-build"
SRC = BUILD / "freefall-0.3.0"
CLIENTS = SRC / "clients"
PATCHED = HERE.parent / "takeover-08-14/freefall/v030/clients/windows/src/win/capture.rs"
EXE = WORK / SRC.name / "clients/target/release/freefall-view.exe"
URL = "https://codeload.github.com/walidboulanouar/freefall/zip/refs/tags/v0.3.0"

MAIN = r"""
use std::io::{self, Write};
use freefall_windows::win;
use freefall_client_core::privacy::TargetBinding;

fn run() -> Result<(), String> {
    let args: Vec<_> = std::env::args().collect();
    if args.len() != 4 { return Err("window binding required".into()); }
    let hwnd: isize = args[1].parse().map_err(|_| "invalid handle")?;
    let pid: u32 = args[2].parse().map_err(|_| "invalid pid")?;
    let start_time: u64 = args[3].parse().map_err(|_| "invalid creation time")?;
    if hwnd <= 0 || pid == 0 || start_time == 0 || win::probe::start_time(pid) != Some(start_time) {
        return Err("invalid window binding".into());
    }
    win::init()?;
    let mut capture = win::capture::WinCapture::new(Some(TargetBinding{pid,start_time}))?;
    let frame = capture.grab_selected_window(hwnd)?;
    drop(capture);
    io::stdout().lock().write_all(&frame.jpeg).map_err(|_| "output closed".into())
}
fn main() {
    if let Err(reason) = run() {
        eprintln!("{}",reason);
        std::process::exit(2);
    }
}
"""

def verify(path, digest):
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise ValueError(f"unexpected source digest: {path}")

def build():
    WORK.mkdir(exist_ok=True)
    if not BUILD.exists():
        subprocess.run(["powershell.exe","-NoProfile","-Command",
                        "New-Item -ItemType Junction -Path $env:FF_LINK -Target $env:FF_WORK"],
                       env=dict(os.environ, FF_LINK=str(BUILD), FF_WORK=str(WORK)),check=True)
    if not BUILD.samefile(WORK):
        raise RuntimeError("Unexpected Freefall build junction")
    archive = BUILD / "src.zip"
    if not archive.exists():
        subprocess.run(["curl.exe","-fsSL",URL,"-o",str(archive)],check=True)
    verify(archive,"cbaaaf3d2ada068208d4b755dd32f37ceb5e2d5b933006f7350be62885d0e27e")
    verify(PATCHED,"497d7c2483b00baf69de221fdf26b1bf9fcc69c4663d29d8288ad3e1e1b6738f")
    with zipfile.ZipFile(archive) as z:
        for member in z.namelist():
            if member.startswith(SRC.name+"/clients/") or member == SRC.name+"/LICENSE":
                z.extract(member,BUILD)
    shutil.copyfile(PATCHED,CLIENTS/"windows/src/win/capture.rs")
    (CLIENTS/"windows/src/bin/freefall-view.rs").write_text(MAIN,encoding="utf8")
    env = os.environ.copy()
    env.update(CARGO_TARGET_DIR=str(Path(os.environ["TEMP"])/"xj-ff-030-target"),CARGO_HOME=str(BUILD/"cargo"),RUSTUP_HOME=str(BUILD/"rustup"),
               PATH=str(BUILD/"mingw64/bin")+os.pathsep+r"C:\Program Files\Git\ucrt64\bin"+os.pathsep+str(BUILD/"rustup/toolchains/stable-x86_64-pc-windows-gnu/lib/rustlib/x86_64-pc-windows-gnu/bin/self-contained")+os.pathsep+str(BUILD/"cargo/bin")+os.pathsep+env["PATH"],
               RUSTFLAGS="--sysroot="+str(BUILD/"rustup/toolchains/stable-x86_64-pc-windows-gnu")+" -Clinker=x86_64-w64-mingw32-gcc.exe -Clink-self-contained=yes")
    subprocess.run([str(BUILD/"cargo/bin/cargo.exe"),"build","--locked","--release","--bin","freefall-view"],
                   cwd=CLIENTS,env=env,check=True)

    EXE.parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(Path(env["CARGO_TARGET_DIR"])/"release/freefall-view.exe",EXE)

def check(exe):
    for args in ([],["0","0","0"],["1",str(os.getpid()),"1"]):
        p=subprocess.run([str(exe),*args],capture_output=True,timeout=6)
        if p.returncode!=2 or p.stdout or not p.stderr:
            raise RuntimeError("Freefall binding rejection check failed")

def files():
    check(EXE)
    result = [(EXE,"freefall/freefall-view.exe"),(WORK/SRC.name/"LICENSE","freefall/LICENSE")]
    for crate in sorted((WORK/"cargo/registry/src").glob("*/*")):
        for source in sorted(crate.glob("*")):
            if source.name.upper().startswith(("LICENSE","COPYING","NOTICE")) and source.is_file():
                result.append((source.resolve(),f"freefall/notices/{crate.name}/{source.name}"))
    return result

if __name__ == "__main__":
    build()
    print(len(files()), "files")







