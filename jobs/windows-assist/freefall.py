from pathlib import Path
import os,hashlib,subprocess,zipfile,tomllib
out=Path(os.environ["RUNNER_TEMP"])/"ff"
out.mkdir()
archive=out/"source.zip"
subprocess.run(["curl.exe","-fsSL","--retry","2","--proto","=https","--max-time","90","https://codeload.github.com/walidboulanouar/freefall/zip/refs/tags/v0.3.2","-o",archive],check=True)
assert hashlib.sha256(archive.read_bytes()).hexdigest()=="96be7da7a9ab3643c61a21a8507a58efcf0744543b7721156e44366e8d649037"
src=out/"freefall-0.3.2"
with zipfile.ZipFile(archive) as z:
    for file in z.infolist():
        if file.is_dir():continue
        assert (out/file.filename).resolve().is_relative_to(src.resolve())
        z.extract(file,out)
assert hashlib.sha256((src/"LICENSE").read_bytes()).hexdigest()=="88609e5af51d7179633b2f967375596b4d99dc9f3c58d713d3be57b23ba9d9ad"
root=src/"clients"
manifest=tomllib.loads((root/"Cargo.toml").read_text("utf8"))["workspace"]["package"]
assert manifest["version"]=="0.3.2" and manifest["license"]=="MIT"
capture=root/"windows/src/win/capture.rs"
s=capture.read_text("utf8")
anchor="    fn encode(&self, img: Bgra, owner: Option<TargetBinding>)"
assert s.count(anchor)==1 and 'fn grab_selected_window(' not in s
s=s.replace(anchor,Path("binding.rs").read_text("utf8")+anchor).replace("use windows::Win32::UI::WindowsAndMessaging::MONITORINFOF_PRIMARY;","use windows::Win32::UI::WindowsAndMessaging::{GetForegroundWindow, MONITORINFOF_PRIMARY};")
capture.write_text(s,"utf8")
(root/"windows/src/bin/freefall-view.rs").write_bytes(Path("freefall-view.rs").read_bytes())
subprocess.run(["cargo","build","--locked","--release","--bin","freefall-view","-j","3"],cwd=root,check=True)
