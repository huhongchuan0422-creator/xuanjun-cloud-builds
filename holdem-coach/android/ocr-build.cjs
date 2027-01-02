// Bundle the existing Android CPU reader with its pinned model and runtime notices.
// No manifest merge: in particular, never enable a background telemetry provider.
const path=require('node:path')
const fs=require('node:fs')
const artifact='72683787a80d0608a3121b967d8e1239aef48286826661c953211626690540a7'
const modelDigest={
 det:'090f04abcd9d9a7498bc4ebf677e4cb9bdce1fe4197ddb7e529f1ef44e1ff94f',
 rec:'6f327246b50388f3c176ae304bd95767ea6dc0c9ae92153ef8cbe210b3c14884',
 cls:'e47acedf663230f8863ff1ab0e64dd2d82b838fceb5957146dab185a89d6215c'
}
const python=String.raw`
import struct, sys, zipfile, hashlib, json, shutil
from pathlib import Path
stage=Path(sys.argv[1]).resolve()
action=sys.argv[2]
root=Path(sys.argv[3]).resolve()
src=root/'services/ocr_engine'
ort=root/'ort.aar'
expected=json.loads(sys.argv[4])
def sha(data): return hashlib.sha256(data).hexdigest()
def require(ok,reason):
    if not ok: raise ValueError(reason)
require(sha(ort.read_bytes())==sys.argv[5],'Unexpected ONNX Runtime Android artifact')
abis={'arm64-v8a':183,'armeabi-v7a':40,'x86':3,'x86_64':62}
libraries=['libonnxruntime.so','libonnxruntime4j_jni.so']
manifest=src/'model_manifest.json'
files=json.loads(manifest.read_bytes())['model_set']['files']
require(set(files)==set(expected),'Unexpected model set')
def asset(name,data):
    if action=='stage':
        target=stage/name
        target.parent.mkdir(exist_ok=True,parents=True)
        target.write_bytes(data)
    elif action=='verify':
        require(apk.namelist().count(name)==1 and apk.read(name)==data, 'Missing or mismatched '+name)
def checkElf(data,machine):
    require(data[:4]==b'\x7fELF' and data[5]==1 and struct.unpack_from('<H',data,18)[0]==machine,'Native ABI mismatch')
    big=data[4]==2
    off=struct.unpack_from('<Q' if big else '<I',data,32 if big else 28)[0]
    size,count=struct.unpack_from('<HH',data,54 if big else 42)
    found=False
    for i in range(count):
        row=struct.unpack_from('<IIQQQQQQ' if big else '<IIIIIIII',data,off+size*i)
        if row[0]!=1:continue
        found=True
        pos=2 if big else 1
        require(row[-1]>=16384 and (row[pos]-row[pos+1])%16384==0,'ELF LOAD segment alignment invalid')
    require(found,'No ELF load segments')
if action=='verify':
    apk=zipfile.ZipFile(stage/'signed.apk')
    dex=apk.read('classes.dex')
    for cls in [b'com/xuanjun/mobile/DeviceOcr',b'ai/onnxruntime/OrtEnvironment',b'coachReadImage']:
        require(cls in dex,'OCR code absent from DEX')
elif action=='pack':apk=zipfile.ZipFile(stage/'raw.apk','a')
with zipfile.ZipFile(ort) as lib:
    if action=='stage':
        (stage/'ocr-runtime.jar').write_bytes(lib.read('classes.jar'))
        shutil.copyfile(root/'DeviceOcr.java',stage/'DeviceOcr.java')
    for abi,machine in abis.items():
        for so in libraries:
            name='lib/'+abi+'/'+so
            data=lib.read('jni/'+abi+'/'+so)
            checkElf(data,machine)
            if action=='pack':
                require(name not in apk.namelist(),'Duplicate JNI library')
                apk.writestr(name,data,compress_type=zipfile.ZIP_STORED)
            if action=='verify':
                entry=apk.getinfo(name)
                require(apk.namelist().count(name)==1 and entry.compress_type==zipfile.ZIP_STORED and apk.read(name)==data,'JNI payload mismatch')
                with open(stage/'signed.apk','rb') as handle:
                    handle.seek(entry.header_offset+26)
                    offset=entry.header_offset+30+sum(struct.unpack('<HH',handle.read(4)))
                    require(offset%16384==0,'16 KiB zip alignment invalid: '+name)
if action!='pack':
    for k,rec in files.items():
        name=rec['filename']
        require(Path(name).name==name and name.endswith('.onnx'),'Invalid model name')
        data=(root/'models'/name).read_bytes()
        require(sha(data)==rec['sha256']==expected[k],'OCR model mismatch: '+name)
        asset('assets/ocr/'+name,data)
    asset('assets/ocr/model_manifest.json',manifest.read_bytes())
    for n in ['LICENSE-2.0.txt','NOTICE.md']:asset('assets/ocr/'+n,(src/'model_distribution'/n).read_bytes())
    for n in ['LICENSE','ThirdPartyNotices.txt']:asset('assets/ocr/runtime/'+n,(root/'notices'/n).read_bytes())
    asset('assets/ocr/runtime/version.txt',b'ONNX Runtime Android 1.31.0, Microsoft MIT. NDK r28, API 24 or later. No telemetry provider installed.\n')
if action!='stage':apk.close()
`
let staging=null
function phase(action,{repo,stage,py}){
 if(action==='stage')staging={repo,stage}
 const local=stage||staging?.stage
 const source=repo||staging?.repo||path.resolve(__dirname,'../..')
 if(!local||!fs.statSync(local).isDirectory())throw Error('Missing OCR staging directory')
 py(python,local,action,path.join(source,'work','enterprise-ocr-check-1223'),JSON.stringify(modelDigest),artifact)
 if(action==='verify')console.log('OCR verified: DEX, 3 pinned models, notices, 8 JNI libraries / 4 ABIs, 16 KiB ELF and ZIP alignment')
}
exports.stage=ctx=>phase('stage',ctx)
exports.pack=ctx=>phase('pack',ctx)
exports.verify=ctx=>phase('verify',ctx)
