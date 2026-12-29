"""Build from the verified Windows host, with an independent per-user upgrade family."""
from pathlib import Path
import argparse, hashlib, json, os, subprocess, tempfile, uuid, shutil
from xml.etree import ElementTree as ET

here=Path(__file__).resolve().parent
root=here.parents[2]/'acp-integration/family'
native=root/'shared-modules/xj3/windows'
wix=root/'work/desktop-installer-1219/wix3/tools'
fx=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
version='0.1.196'
ocr_files={'XuanjunOcr.exe':here.parents[2]/'enterprise-ocr-check-1223/dist/XuanjunOcr.exe',
           'XuanjunOcr-NOTICE.md':here.parents[2]/'enterprise-ocr-check-1223/services/ocr_engine/model_distribution/NOTICE.md',
           'XuanjunOcr-LICENSE.txt':here.parents[2]/'enterprise-ocr-check-1223/services/ocr_engine/model_distribution/LICENSE-2.0.txt'}
family='1E1E3EA3-6082-4D13-B52C-7B14A44940BC'

def sha(path):
    with path.open('rb') as file:
        return hashlib.file_digest(file,'sha256').hexdigest()

def run(*args,cwd=native):
    subprocess.run(args,cwd=cwd,check=True,timeout=600 if Path(args[0]).name.lower()=='light.exe' else 180)

def verify_native_ui(binary):
    """Check the extracted managed client, including types from shared WPF assemblies."""
    command = """
    $ErrorActionPreference='Stop'
    $assembly=[Reflection.Assembly]::LoadFile($env:XJ_VERIFY_ENTERPRISE_BINARY)
    $browserDependencies=$assembly.GetReferencedAssemblies().Name -match 'WebView2|CefSharp|Chromium|Microsoft.mshtml'
    $webAssets=$assembly.GetManifestResourceNames() -match '\\.(html?|js|mjs)$'
    if($browserDependencies -or $webAssets){throw 'Embedded browser or web UI resource detected'}
    """
    subprocess.run(['powershell.exe','-NoProfile','-NonInteractive','-Command',command],
                   env=dict(os.environ,XJ_VERIFY_ENTERPRISE_BINARY=str(binary.resolve())),check=True,timeout=30)
    if b'WebBrowser\x00' in binary.read_bytes():
        raise ValueError('Embedded WebBrowser control detected')

def compile_host(target,test=False,*,local_preview=False,tool_manifest=None,stage_ocr=True):
    parts=version.split('.')
    if len(parts)!=3 or not all(p.isascii() and p.isdecimal() and int(p)<=65534 for p in parts):
        raise ValueError('Invalid Enterprise product version')
    with tempfile.TemporaryDirectory(dir=Path(target).resolve().parent) as tmp:
        metadata=Path(tmp)/'EnterpriseVersion.cs'
        metadata.write_text(
            'using System.Reflection;\n'
            f'[assembly: AssemblyVersion("{version}.0")]\n'
            f'[assembly: AssemblyFileVersion("{version}.0")]\n'
            f'[assembly: AssemblyInformationalVersion("{version}")]\n',encoding='ascii')
        flow_hashes = _compile_versioned_host(target,test,local_preview,metadata,tool_manifest)
    if stage_ocr:
        for name,source in ocr_files.items():
            shutil.copyfile(source,target.parent/name)
    return flow_hashes

def _compile_versioned_host(target,test,local_preview,metadata,tool_manifest):
    line=next(s for s in (native/'build.ps1').read_text('utf8').splitlines() if '/target:winexe' in s)
    flags=[arg.replace('"','').replace('$fx',str(fx)) for arg in line.split()[2:] if not arg.startswith('/out:') and arg!='ChatFiles.cs']
    shared_desktop=here.parents[3]/'shared-modules/xj3/windows'
    extra=[here/'NativeAccountTest.cs'] if test else []
    flows=here/'business-flows'
    flow_sources=[flows/'EnterpriseBusinessFlows.cs',flows/'trademark/TrademarkFlow.cs',
                  flows/'copyright/CopyrightFlow.cs']
    flow_hashes={p.relative_to(flows).as_posix():sha(p) for p in flow_sources}
    extra.extend(flow_sources)
    extra.append(metadata)
    if tool_manifest:flags.append("/resource:"+str(tool_manifest)+",xj.desktop.tools.json")
    if test:
        flags[flags.index('/target:winexe')]='/target:exe'
    run(fx/'csc.exe','/main:'+('NativeAccountTest' if test else 'EnterpriseEntry'),'/out:'+str(target),
        '/define:LOCAL_TEST' if test or local_preview else '/define:ENTERPRISE',*flags,
        '/reference:'+str(fx/'WPF/UIAutomationClient.dll'),
        '/reference:'+str(fx/'WPF/UIAutomationTypes.dll'),
        '/reference:'+str(next(Path('C:/Windows/Microsoft.NET/assembly/GAC_MSIL/System.Speech').glob('*/System.Speech.dll'))),
        '/resource:'+str(here.parents[3]/'shared-modules/brand/xuanjun-ai-xin.png')+',enterprise.login.brand',
        '/resource:'+str(here/'enterprise-account-locales.txt')+',enterprise.account.locales',
        '/resource:'+str(here/'enterprise-legal.txt')+',enterprise.legal',
        '/resource:'+str(here/'enterprise-navigation-locales.txt')+',enterprise.navigation.locales',
        '/resource:'+str(here/'enterprise-wallet-locales.txt')+',enterprise.wallet.locales',
        '/resource:'+str(here/'enterprise-cashier-locales.txt')+',enterprise.cashier.locales',
        '/resource:'+str(here/'enterprise-settings-locales.txt')+',enterprise.settings.locales',
        '/resource:'+str(here/'enterprise-meeting-locales.txt')+',enterprise.meeting.locales',
        '/resource:'+str(here/'enterprise-invitation-locales.txt')+',enterprise.invitation.locales',
        shared_desktop/'ChatFiles.cs',shared_desktop/'DesktopLocaleBinding.cs',shared_desktop/'DesktopAssistIntent.cs',
        here/'EnterpriseClient.cs',here/'EnterpriseVoice.cs',here/'EnterpriseNativeMeeting.cs',
        here/'BusinessOcr.cs',here/'EnterpriseSettings.cs',here/'EnterpriseScreenConsent.cs',
        here/'EnterpriseWindowActions.cs',here/'EnterpriseWindowCapture.cs',
        here/'EnterpriseScreenCommands.cs',here/'EnterpriseAssistantTurn.cs',*extra)
    if any(sha(p)!=flow_hashes[p.relative_to(flows).as_posix()] for p in flow_sources):
        raise ValueError('Business module changed during compilation')
    return flow_hashes

def package(*,media,output,archived_tools=None):
    import sys
    sys.path.insert(0,str(root.parent))
    import desktop_tool_bundle as bundle
    if archived_tools is None:
        context_files,ff_files,tool_lock=bundle.prepare()
    else:
        if os.environ.get('RUNNER_ENVIRONMENT')!='github-hosted' or os.environ.get('XJ_CLOUD_ONLY')!='1':
            raise RuntimeError('Archived dependencies require the hosted build')
        context_files,ff_files,tool_lock=archived_tools
    media_files=[media/name for name in ('XuanjunMeetingMedia.exe','THIRD-PARTY-NOTICES.txt')]
    for source in media_files:
        if not source.is_file():raise ValueError('Native media publish missing '+source.name)
    if (media/'XuanjunMeetingMedia.runtimeconfig.json').exists():
        raise ValueError('Expected self-contained single-file native media publish')
    if archived_tools is not None:
        run('node',native.parent/'sync.cjs','sync','--native-only')
        run('node',native.parent/'sync.cjs','check','--native-only')
    else:
        run('node',native.parent/'sync.cjs')
    ET.register_namespace('','http://schemas.microsoft.com/wix/2006/wi')
    manifest=json.loads((native/'local-model.json').read_text('utf8'))
    with tempfile.TemporaryDirectory(dir=os.environ.get('XJ_BUILD_TEMP') or here) as tmp:
        folder=Path(tmp)
        exe=folder/'Enterprise.exe'
        tool_manifest=folder/'xj.desktop.tools.json'
        bundle.write_lock(tool_manifest,tool_lock)
        flow_hashes=compile_host(exe,tool_manifest=tool_manifest)
        bundle.check_assembly(exe,tool_lock)
        xml=ET.parse(native/'Native.wxs')
        product=xml.find('.//{*}Product')
        product.set('Name','玄钧AI新企业版')
        product.set('UpgradeCode',family)
        install=product.find(".//{*}Directory[@Id='INSTALLFOLDER']")
        install.set('Name','EnterpriseWorkspace')
        component=install.find('{*}Component')
        component.set('Guid',str(uuid.uuid5(uuid.UUID(family),'main')))
        component.find('{*}File').set('Name',exe.name)
        key=r'Software\EnterpriseWorkspace'
        component.find('{*}RegistryValue').set('Key',key)
        for link in component.findall('{*}Shortcut'):
            link.set('Name','玄钧AI新企业版')
        feature=product.find('{*}Feature')
        feature.set('Title','玄钧AI新企业版')
        def add(parent,tag,**attrs):
            return ET.SubElement(parent,'{http://schemas.microsoft.com/wix/2006/wi}'+tag,attrs)
        local=add(install,'Directory',Id='LocalAI',Name='local-ai')
        acp=add(local,'Directory',Id='Agent',Name='acp')
        hashes={'NativeExe':sha(exe)}
        import zipfile
        notices=folder/'Freefall-notices.zip'
        with zipfile.ZipFile(notices,'w') as archive:
            for relative,source in sorted(ff_files.items()):
                if relative.startswith('freefall/notices/'):
                    archive.writestr(zipfile.ZipInfo(relative[9:]),source.read_bytes())
            if not archive.namelist():raise ValueError('Missing dependency notices')
        freefall=add(install,'Directory',Id='Freefall',Name='freefall')
        for name,source in [('freefall-view.exe',ff_files['freefall/freefall-view.exe']),('LICENSE',ff_files['freefall/LICENSE']),
                            (notices.name,notices)]:
            guid=uuid.uuid5(uuid.UUID(family),'freefall/'+name)
            identifier='FF_'+guid.hex
            part=add(freefall,'Component',Id=identifier,Guid=str(guid),Win64='yes')
            add(part,'RegistryValue',Root='HKCU',Key=key,Name=identifier,Type='integer',Value='1',KeyPath='yes')
            add(part,'File',Id=identifier,Source=str(source),Name=name)
            if name=='freefall-view.exe':
                add(part,'RemoveFolder',Id='RemoveFreefall',On='uninstall')
            add(feature,'ComponentRef',Id=identifier)
            hashes[identifier]=sha(source)
        context_dir=add(local,'Directory',Id='ContextMode',Name='context-mode')
        for name,source in context_files.items():
            guid=uuid.uuid5(uuid.UUID(family),'local-ai/context-mode/'+name)
            identifier='Ctx_'+guid.hex
            part=add(context_dir,'Component',Id=identifier,Guid=str(guid),Win64='yes')
            add(part,'RegistryValue',Root='HKCU',Key=key,Name=identifier,Type='integer',Value='1',KeyPath='yes')
            add(part,'File',Id=identifier,Source=str(source),Name=name)
            if name=='server.mjs':
                add(part,'RemoveFolder',Id='RemoveContextMode',On='uninstall')
            add(feature,'ComponentRef',Id=identifier)
            hashes[identifier]=tool_lock['context']['digests'][name]
        for index,(name,source) in enumerate(ocr_files.items(),start=4):
            identifier='MeetingFile'+str(index)
            part=add(install,'Component',Id=identifier,Guid=str(uuid.uuid5(uuid.UUID(family),name)),Win64='yes')
            add(part,'RegistryValue',Root='HKCU',Key=key,Name=identifier,Type='integer',Value='1',KeyPath='yes')
            add(part,'File',Id=identifier,Source=str(source),Name=name)
            add(feature,'ComponentRef',Id=identifier)
            hashes[identifier]=sha(source)
        media_dir=add(install,'Directory',Id='NativeMeeting',Name='native-meeting')
        for source in media_files:
            name=source.name
            guid=uuid.uuid5(uuid.UUID(family),'native-meeting/'+name)
            identifier='Voice_'+guid.hex
            part=add(media_dir,'Component',Id=identifier,Guid=str(guid),Win64='yes')
            add(part,'RegistryValue',Root='HKCU',Key=key,Name=identifier,Type='integer',Value='1',KeyPath='yes')
            add(part,'File',Id=identifier,Source=str(source),Name=name)
            if name=='XuanjunMeetingMedia.exe':
                add(part,'RemoveFolder',Id='RemoveNativeMeeting',On='uninstall')
            add(feature,'ComponentRef',Id=identifier)
            hashes[identifier]=sha(source)
        for name in ['codex-acp.exe','package.json','LICENSE.txt']:
            source=native/'candidate/local-ai/acp'/name
            if sha(source)!=manifest['acp/'+name]:
                raise ValueError(name)
            identifier='acp_'+name.replace('-','_').replace('.','_')
            part=add(acp,'Component',Id=identifier,Guid=str(uuid.uuid5(uuid.UUID(family),name)),Win64='yes')
            add(part,'RegistryValue',Root='HKCU',Key=key,Name=identifier,Type='integer',Value='1',KeyPath='yes')
            add(part,'File',Id=identifier,Source=str(source),Name=name)
            if name=='codex-acp.exe':
                for ident in ('Agent','LocalAI'):
                    add(part,'RemoveFolder',Id='Remove'+ident,Directory=ident,On='uninstall')
            add(feature,'ComponentRef',Id=identifier)
            hashes[identifier]=sha(source)
        spec=folder/'Enterprise.wxs'
        xml.write(spec,encoding='utf-8',xml_declaration=True)
        msi=folder/('Enterprise-'+version+'-x64.msi')
        run(wix/'candle.exe','-nologo','-arch','x64','-dVersion='+version,'-dExe='+str(exe),spec,cwd=folder)
        run(wix/'light.exe','-nologo','-spdb','-sice:ICE91','-out',msi,'Enterprise.wixobj',cwd=folder)
        run(wix/'dark.exe','-nologo','-x',folder/'extract',msi,'-o',folder/'readback.wxs',cwd=folder)
        files=folder/'extract/File'
        if {p.name:sha(p) for p in files.iterdir()}!=hashes:
            raise ValueError('CAB mismatch')
        product = ET.parse(folder/'readback.wxs').find('.//{*}Product')
        if product.get('Version') != version:
            raise ValueError('MSI version does not match candidate version')
        if product.get('UpgradeCode').strip('{}').upper()!=family:
            raise ValueError('Upgrade identity')
        dest=files/'local-ai/acp'
        dest.mkdir(parents=True)
        context_dest=dest.parent/'context-mode'
        context_dest.mkdir()
        for item in context_dir.findall('.//{*}File'):
            (files/item.get('Id')).rename(context_dest/item.get('Name'))
        ff_dest=files/'freefall'
        ff_dest.mkdir()
        for item in freefall.findall('.//{*}File'):
            (files/item.get('Id')).rename(ff_dest/item.get('Name'))
        context_result=bundle.check_payload(context_dest,ff_dest/'freefall-view.exe',tool_lock)
        for part in acp.findall('{*}Component'):
            item=part.find('{*}File')
            (files/item.get('Id')).rename(dest/item.get('Name'))
        binary=(files/'NativeExe').rename(files/exe.name)
        verify_native_ui(binary)
        run(binary,'--test-acp',cwd=files)
        receipt=dict(version=version,sha256=sha(msi),files=hashes,upgradeCode=family,acp='handshake only',
                     installed=False,nativeMeeting=True,contextMode=context_result,businessSources=flow_hashes,
                     tools=tool_lock,freefall=dict(upstream=tool_lock['freefall']['version']),
                     desktopAssist=dict(primary='OpenAI.Codex_2p2nqsd0c76g0!Skydive',store='9PLM9XGG6VKS',backup='freefall',activated=False))
        output.mkdir(parents=True,exist_ok=True)
        shutil.move(msi,output/msi.name)
        (output/'verified.json').write_text(json.dumps(receipt,indent=2),'utf8')
        print(receipt['sha256'])

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--native-media',type=lambda value:Path(value).resolve(),required=True)
    parser.add_argument('--output',type=lambda value:Path(value).resolve(),required=True)
    options=parser.parse_args()
    package(media=options.native_media,output=options.output)
