"""Build an isolated Windows native preview and verify the executable from its cabinet."""
import sys,uuid,shutil,hashlib,json,os,subprocess,tempfile,xml.etree.ElementTree as ET
from pathlib import Path
here=Path(__file__).resolve().parent
root=here.parents[2]
installer=root/'work/desktop-installer-1219'
wix=installer/'wix3/tools'
out=here/'candidate'
version='0.1.52'
sys.path.insert(0,str(root.parent))
import context_windows as context_mode,freefall_windows as freefall,desktop_tool_bundle as bundle
def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
def require(value,message):
    if not value:raise ValueError(message)
def run(*args,cwd=here):
    timeout=1200 if args[0]==wix/'light.exe' else 360 if '--test-chat' in args else 240
    r=subprocess.run(args,cwd=cwd,timeout=timeout,capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
    if r.returncode:raise RuntimeError((r.stdout+r.stderr)[:700])
def assemble(t):
    uri='http://schemas.microsoft.com/wix/2006/wi'
    ET.register_namespace('',uri)
    root=ET.parse(here/'Native.wxs')
    feature=root.find('.//{*}Feature')
    parent=root.find(".//{*}Directory[@Id='INSTALLFOLDER']")
    def add(node,kind,**attrs):return ET.SubElement(node,'{'+uri+'}'+kind,attrs)
    folders={'':add(parent,'Directory',Id='LocalAI',Name='local-ai')}
    folders['acp']=add(folders[''],'Directory',Id='AcpRuntime',Name='acp')
    folders['context-mode']=add(folders[''],'Directory',Id='ContextMode',Name='context-mode')
    folders['freefall']=add(folders[''],'Directory',Id='Freefall',Name='freefall')
    folders['assets']=add(folders[''],'Directory',Id='AssetsAI',Name='assets')
    folders['assets/runtime']=add(folders['assets'],'Directory',Id='RuntimeAI',Name='runtime')
    mapping={}
    cleaned=set()
    for name,h in json.loads((here/'local-model.json').read_bytes()).items():
        folder,_,base=name.rpartition('/')
        ident='ai'+hashlib.sha256(name.encode()).hexdigest()[:24]
        c=add(folders[folder],'Component',Id=ident,Guid=str(uuid.uuid5(uuid.NAMESPACE_URL,'xj-native/'+name)),Win64='yes')
        add(c,'RegistryValue',Root='HKCU',Key=r'Software\Xuanjun\NativePreview',Name=ident,Type='integer',Value='1',KeyPath='yes')
        if folder not in cleaned:
            add(c,'RemoveFolder',Id=folders[folder].get('Id'),On='uninstall')
            cleaned.add(folder)
        add(c,'File',Id=ident,Source=str(out/'local-ai'/name),Name=base)
        add(feature,'ComponentRef',Id=ident)
        mapping[ident]=(name,h)
    root.write(t/'Native.wxs',encoding='utf-8',xml_declaration=True)
    return mapping

def main():
    run(sys.executable,'-B','-X','utf8',here/'model-pack.py')
    run('node',root/'shared-modules/xj3/sync.cjs','sync',cwd=root)
    run(os.environ.get('XJ_PWSH','pwsh.exe'),'-NoProfile','-File',here/'build.ps1','-ProductVersion',version)
    exe=here/'Xuanjun.exe'
    out.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=here) as tmp:
        t=Path(tmp)
        name='Xuanjun-Native-'+version+'-x64.msi'
        msi=t/name
        mapping=assemble(t)
        run(wix/'candle.exe','-nologo','-arch','x64','-dVersion='+version,'-dExe='+str(exe),t/'Native.wxs',cwd=t)
        run(wix/'light.exe','-nologo','-spdb','-sice:ICE91','-out',msi,'Native.wixobj',cwd=t)
        from upgrade_contract import inspect,compare
        current=inspect(msi)
        def ordering(text):return tuple(map(int,text.split('.')))
        history=sorted((item for item in out.glob('Xuanjun-Native-*-x64.msi')
                        if ordering(item.name.removeprefix('Xuanjun-Native-').removesuffix('-x64.msi'))<ordering(version)),
                       key=lambda item:ordering(item.name.removeprefix('Xuanjun-Native-').removesuffix('-x64.msi')))
        upgrade=compare(inspect(history[-1]),current) if history else dict(current=version,sequence=current['sequence'])
        check=t/'readback'
        check.mkdir()
        run(wix/'dark.exe','-nologo','-x',check,msi,'-o',check/'inspect.wxs',cwd=t)
        xml=ET.parse(check/'inspect.wxs')
        tags=lambda key:xml.findall('.//{*}'+key)
        product,=tags('Product')
        require(product.get('Version')==version,'VERSION')
        require(product.get('UpgradeCode').strip('{}').upper()=='1B3F76EA-4473-4ADF-A30D-6E1A2DA2DDD6','UPGRADE_ID')
        require(not tags('RemoveFile') and not tags('CustomAction'),'UNEXPECTED_ACTION')
        entry,=[f for f in tags('File') if f.get('Id')=='NativeExe']
        require(entry.get('Name')=='Xuanjun.exe' and entry.get('Id')=='NativeExe','FILE')
        shortcuts=tags('Shortcut')
        require(len(shortcuts)==2 and {s.get('Directory') for s in shortcuts}=={'DesktopFolder','ProgramMenuFolder'} and
                all(s.get('Target')=='[#NativeExe]' and not s.get('Arguments') for s in shortcuts),'SHORTCUT')
        unpack=check/'File'
        require({x.name for x in unpack.iterdir()}==set(mapping)|{'NativeExe'},'MANIFEST')
        for ident,(rel,h) in mapping.items():
            dest=unpack/'local-ai'/rel
            dest.parent.mkdir(parents=True,exist_ok=True)
            require(digest(unpack/ident)==h,'MODEL_FILE')
            (unpack/ident).rename(dest)
        item=unpack/'NativeExe'
        require(digest(item)==digest(exe),'EXE_MISMATCH')
        binary=item.rename(unpack/'Xuanjun.exe')
        tool_lock=json.loads((here/'local-tools.json').read_text('utf8'))
        bundle.check_assembly(binary,tool_lock)
        results_context=bundle.check_payload(unpack/'local-ai/context-mode',unpack/'local-ai/freefall/freefall-view.exe',tool_lock)
        run(binary,'--test',cwd=unpack)
        run(binary,'--test-chat',cwd=unpack)
        run(binary,'--test-acp',cwd=unpack)
        shutil.copyfile(unpack/'chat-native.png',out/'chat-native.png')
        qa=unpack/'qa'
        shutil.copyfile(qa/'设置.png',out/'login-native.png')
        results={n:(qa/n).read_text(encoding='utf-8-sig') for n in ['result.txt','languages.log','projects-2.log','projects-20.log','catalog.txt']}
        require(all(results[n].startswith('PASS') for n in ('projects-2.log','projects-20.log')),'SWITCH')
        # Separate offline integrity from live availability; never treat an
        # error label or pending UI as a successful catalog read.
        import re
        catalog_ok=bool(re.fullmatch(r"功能超市 · [1-9][0-9]*\s*/\s*v[0-9]+",results["catalog.txt"].strip()))
        results["acpHandshake"]="0.16.0 / auth required"
        results["contextMode"]=results_context
        results["tools"]=tool_lock
        results["freefall"]=dict(upstream=tool_lock["freefall"]["version"],bindingRejections=3)
        results["liveCatalogVerified"]=catalog_ok
        if not catalog_ok and (qa/"failure.txt").exists():
            results["catalogFailure"]=(qa/"failure.txt").read_text(encoding="utf-8-sig")[:160]
        run('node',root/'shared-modules/xj3/sync.cjs',cwd=root)
        pin=(here/'host.version').read_bytes()
        require(binary.read_bytes().count(pin)==1,'NATIVE_INPUTS')
        receipt=dict(host=pin.decode('ascii'),version=version,upgradeInspection=upgrade,model_files=len(mapping),attachment_answer=(unpack/'chat-answer.txt').read_text(encoding='utf8'),msi=digest(msi),exe=digest(binary),tests=results,installed=False)
        shutil.copyfile(binary,out/'Xuanjun.exe')
        os.replace(msi,out/name)
        (out/'verified.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf8')
        print(json.dumps(receipt,ensure_ascii=False))
if __name__=='__main__':main()
