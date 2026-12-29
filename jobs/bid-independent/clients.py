"""D6 RC2. Ubuntu hosted runner only. No network, device, existing key or installation."""
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import struct
import subprocess
import sys
import tempfile
import zipfile

PACKAGES = [
    ("enterprise-windows-0.1.197-bid-x64.zip", 4284112, "b767e7eeed9fba75bd90d95e8e08d5f25b1cb9a9fdd19b16cbe22f2a7b78ebe7"),
    ("general-windows-0.1.157-bid-x64.zip", 2694689, "4926499e705e58dbe45cd4c41001f2cb6d196bb4e2e3df332c62b566c8fee253"),
    ("Enterprise-0.1.157-unsigned.apk", 90641978, "0820ad41991734841cda6d3bacb8d996dba5bbe1514188b7433a902b36c59194"),
    ("Xuanjun-AI-0.1.82-native-candidate-unsigned.apk", 7850020, "4759b84c662af07b3f4e60de308a59bb03a8ab28f461e2d3230d866a82707d9c"),
]
ASSETS = ["bid.js", "bid.css", "host/entry.js", "host/screen.js", "host/screen.html"]


def require(value, label):
    if not value:
        raise ValueError(label)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def emit(label, **fields):
    print(json.dumps(dict(check=label, **fields), ensure_ascii=False), flush=True)


def run(*args, **opts):
    return subprocess.run(args, capture_output=True, check=True, timeout=120, **opts).stdout.decode("utf8", "replace")


def windows(z, enterprise):
    import dnfile

    exe = "Enterprise.exe" if enterprise else "Xuanjun.exe"
    for f in ("Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll",
              "WebView2Loader.dll", "WebView2-LICENSE.txt", "WebView2-NOTICE.txt"):
        require(z.getinfo(f).file_size > 0, f)
    raw = z.read(exe)
    pe = dnfile.dnPE(data=raw)
    require(pe.FILE_HEADER.Machine == 0x8664, "x64")
    tables = pe.net.mdtables
    methods = [(str(t.TypeName), str(m.row.Name), m.row_index, m.row.Rva)
               for t in tables.TypeDef for m in t.MethodList if m.row.Rva]
    targets = {name: i for cls, name, i, _ in methods
               if (cls == "BidPane" and name == "Create") or name == "BindBid"}
    require(set(targets) == {"Create", "BindBid"}, "missing pane or binding")
    callers = []
    for cls, name, _, rva in methods:
        offset = pe.get_offset_from_rva(rva)
        if raw[offset] & 3 == 2:
            start, size = offset + 1, raw[offset] >> 2
        else:
            start = offset + 4 * (raw[offset+1] >> 4)
            size = struct.unpack_from("<I", raw, offset+4)[0]
        il = raw[start:start+size]
        if b"\x28" + struct.pack("<I", 0x06000000 | targets["Create"]) in il:
            require(b"\xfe\x06" + struct.pack("<I", 0x06000000 | targets["BindBid"]) in il,
                    "Create call missing BindBid delegate")
            callers.append(cls + "." + name)
    require(callers, "unreferenced pane")
    for marker in ["https://bid.invalid/host/screen.html", "智能投标", "/api/bid/",
                   "https://xuanjunai.xin", "Bearer " if enterprise else "/customer/center"]:
        require(marker.encode("utf-16le") in raw, "missing marker " + marker)
    emit("windows-IL", executable=exe, sha256=digest(raw), callers=callers, platform="x64")


def android(z, src, tmp, enterprise):
    sdk = Path(os.environ.get("ANDROID_HOME") or os.environ["ANDROID_SDK_ROOT"])
    tools = max((p for p in (sdk/"build-tools").iterdir() if re.fullmatch(r"\d+\.\d+\.\d+", p.name)
                 and all((p/x).is_file() for x in ("aapt", "apksigner", "dexdump", "zipalign"))),
                key=lambda p: tuple(map(int, p.name.split("."))))
    badging = run(tools/"aapt", "dump", "badging", src)
    app = re.search(r"package: name='([^']+)' versionCode='(\d+)' versionName='([^']+)'", badging)
    launcher = re.search(r"launchable-activity: name='([^']+)'", badging)
    require(app and launcher, "no package or launcher")
    require(app[3] == ("0.1.157" if enterprise else "0.1.82"), "versionName differs")
    dex = tmp/"classes.dex"
    payload = z.read("classes.dex")
    dex.write_bytes(payload)
    code = run(tools/"dexdump", "-d", dex)
    pane = "Lcom/xuanjun/" + ("enterprise" if enterprise else "customer/review") + "/BidPane;"
    host = "MainActivity" if enterprise else "NativeWorkspaceActivity"
    blocks = re.split(r"(?m)^Class #\d+", code)
    compiled = "\n".join(x for x in blocks if re.search(r"Class descriptor\s*:\s*'[^']*/" + host + r"(?:\$[^']*)?;'", x))
    require(compiled and "BidPane" in compiled, "host does not reference pane")
    require(re.search(r"invoke-direct[^\n]*BidPane[.;>-]+<init>", compiled), "no pane constructor call")
    require(re.search(r"invoke-[^\n]*BidPane[.;>-]+close", compiled), "no pane disposal")
    require(pane.encode() in payload, "wrong feature namespace")
    for marker in ["https://bid.invalid/", "/api/bid/", "setInstanceFollowRedirects",
                   "setAllowFileAccess", "https://xuanjunai.xin", "bid-ready",
                   "Authorization" if enterprise else "bid/context"]:
        require(marker.encode() in payload, "missing " + marker)
    emit("android-DEX", package=app[1], version=app[3], code=app[2], launcher=launcher[1], host=host,
         dex=digest(payload))
    # Sign an ephemeral copy only. No persistent signing material or unsigned fallback.
    key, aligned, signed = tmp/"ephemeral.p12", tmp/"aligned.apk", tmp/"signed.apk"
    env = dict(os.environ, QA_PASS=secrets.token_hex(24))
    run("keytool", "-genkeypair", "-alias", "qa", "-keystore", key, "-storetype", "PKCS12",
        "-keyalg", "RSA", "-keysize", "2048", "-validity", "1", "-dname", "CN=D6 QA",
        "-storepass:env", "QA_PASS", "-noprompt", env=env)
    run(tools/"zipalign", "-f", "4", src, aligned)
    run(tools/"apksigner", "sign", "--ks", key, "--ks-pass", "env:QA_PASS", "--out", signed, aligned, env=env)
    run(tools/"apksigner", "verify", "--verbose", signed)
    with zipfile.ZipFile(signed) as s:
        for name in z.namelist():
            if not name.startswith("META-INF/"):
                require(s.read(name) == z.read(name), "changed payload " + name)
    emit("temporary-signature", verified=True, originalPreserved=True, installed=False)


BRIDGE = r"""
import vm from 'node:vm'
import assert from 'node:assert/strict'
import fs from 'node:fs'
const [entry,screen,mobile]=JSON.parse(fs.readFileSync(0,'utf8'))
async function mount() {
  const sent=[], events={}, view={replaceChildren(){this.cleared=true}}
  const transport={postMessage:m=>sent.push(JSON.parse(m)),close(){this.closed=true},
     addEventListener:(k,f)=>transport.onmessage=f}
  const window={addEventListener:(k,f)=>events[k]=f}
  window.top=window
  if(!mobile)window.chrome={webview:transport}
  let bridge
  const ctx=vm.createContext({window,document:{querySelector:()=>view},AbortController,DOMException,
    setTimeout:()=>{}, expose:b=>{bridge=b}})
  const mod=src=>new vm.SourceTextModule(src,{context:ctx})
  const deps={'./entry.js':mod(entry),'../bid.js':mod('export function mountBid(a,b,c,d,e){expose(e);return {dispose(){}}}')}
  const top=mod(screen)
  await top.link(name=>deps[name])
  await top.evaluate()
  if(mobile)events.message({data:'bid-ready',ports:[transport]})
  assert.equal(sent.length,1)
  assert.equal(sent[0].path,'/api/bid/context')
  const reply=(id,status,body)=>transport.onmessage({data:JSON.stringify({id,status,body})})
  reply(1,200,{project:'public-fixture',version:3})
  await new Promise(setImmediate)
  assert.equal(typeof bridge,'function')
  return {bridge,events,reply,sent,view}
}
const m=await mount()
for(const name of ['../price','a/b','', 'a'.repeat(65)])await assert.rejects(m.bridge(name),{name:'TypeError'})
assert.equal(m.sent.length,1)
const pending=m.bridge('a'.repeat(64))
assert.equal(m.sent[1].path,'/api/bid/'+'a'.repeat(64))
m.events.pagehide()
m.reply(2,200,{ok:true})
await assert.rejects(pending,{name:'AbortError'})
await assert.rejects(m.bridge('context'),{name:'AbortError'})
assert.equal(m.sent.length,2)
for(const [s,body] of [[401,{}],[403,{}],[200,{project:'other',version:3}],[200,{project:'public-fixture',version:4}]]){
  const t=await mount(), p=t.bridge('context')
  t.reply(2,s,body)
  await assert.rejects(p)
  assert(t.view.cleared)
  await assert.rejects(t.bridge('context'),{name:'AbortError'})
  assert.equal(t.sent.length,2)
}
"""


def main(directory):
    failures, baseline = [], None
    for name, size, expected in PACKAGES:
        step = "identity"
        try:
            src = directory/name
            require(src.stat().st_size == size and digest(src.read_bytes()) == expected, "not pinned")
            emit("identity", file=name, bytes=size, sha256=expected)
            mobile = src.suffix == ".apk"
            enterprise = name.lower().startswith("enterprise")
            with zipfile.ZipFile(src) as z, tempfile.TemporaryDirectory() as temp:
                step = "assets"
                require(len(z.namelist()) == len(set(z.namelist())) and z.testzip() is None, "zip integrity")
                assets = {x: z.read(("assets/" if mobile else "") + "bid/" + x) for x in ASSETS}
                pins = {x: digest(b) for x, b in assets.items()}
                emit(step, file=name, pins=pins)
                if baseline is None:
                    baseline = pins
                normal = {x:digest(b.replace(b"\r\n",b"\n")) for x,b in assets.items()}
                if baseline == pins: baseline_norm = normal
                emit("newline-normalized",file=name, pins=normal)
                require(baseline_norm == normal, "asset mismatch after EOL check")
                require(b"connect-src 'none'" in assets["host/screen.html"], "missing CSP")
                step = "packaged-bridge"
                run("node", "--experimental-vm-modules", "--input-type=module", "-e", BRIDGE,
                    input=json.dumps([assets["host/entry.js"].decode("utf8"), assets["host/screen.js"].decode("utf8"),mobile]).encode())
                emit(step, file=name, syntheticTransport=True, syntheticView=True,
                     checks=["path", "64/65", "late-reply", "401", "403", "project", "version"])
                step = "DEX and temporary signing" if mobile else "Windows IL"
                if mobile:
                    android(z, src, Path(temp), enterprise)
                else:
                    windows(z, enterprise)
            require(digest(src.read_bytes()) == expected, "original changed")
        except Exception as exc:
            detail = str(exc)[:220]
            if isinstance(exc, subprocess.CalledProcessError):
                detail = Path(exc.cmd[0]).name + ": " + exc.stderr.decode("utf8","replace")[:360]
            failures.append(name)
            emit("failed", file=name, step=step, error=type(exc).__name__, detail=detail)
    emit("summary", failed=failures, excluded=["installation", "native navigation", "live auth", "cross-device sync", "upgrade"])
    return int(bool(failures))


if __name__ == "__main__":
    raise SystemExit(main(Path(sys.argv[1]).resolve()))

