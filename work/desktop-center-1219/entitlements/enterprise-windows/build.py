"""Build from the verified Windows host, with an independent per-user upgrade family."""
from pathlib import Path
import argparse, hashlib, json, os, subprocess, tempfile, uuid, shutil
from xml.etree import ElementTree as ET

here=Path(__file__).resolve().parent
u1_name='玄钧AI新'
root=here.parents[2]/'acp-integration/family'
native=root/'shared-modules/xj3/windows'
wix=root/'work/desktop-installer-1219/wix3/tools'
fx=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
version='0.1.197'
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

def compile_host(target,test=False,*,local_preview=False,tool_manifest=None,stage_ocr=True,unified_preview=False,asr_manifest=None):
    parts=version.split('.')
    if len(parts)!=3 or not all(p.isascii() and p.isdecimal() and int(p)<=65534 for p in parts):
        raise ValueError('Invalid Enterprise product version')
    with tempfile.TemporaryDirectory(dir=Path(target).resolve().parent) as tmp:
        metadata=Path(tmp)/'EnterpriseVersion.cs'
        display_name = ''.join(
            f'[assembly: Assembly{field}("{u1_name}")]\n'
            for field in ('Title', 'Product', 'Description', 'Company')
        ) if unified_preview else ''
        metadata.write_text(
            'using System.Reflection;\n'
            f'[assembly: AssemblyVersion("{version}.0")]\n'
            f'[assembly: AssemblyFileVersion("{version}.0")]\n'
            f'[assembly: AssemblyInformationalVersion("{version}")]\n'
            + display_name,encoding='utf8')
        flow_hashes = _compile_versioned_host(target,test,local_preview,metadata,tool_manifest,unified_preview,asr_manifest)
    if stage_ocr:
        for name,source in ocr_files.items():
            shutil.copyfile(source,target.parent/name)
    return flow_hashes

def _compile_versioned_host(target,test,local_preview,metadata,tool_manifest,unified_preview=False,asr_manifest=None):
    line=next(s for s in (native/'build.ps1').read_text('utf8').splitlines() if '/target:winexe' in s)
    flags=[arg.replace('"','').replace('$fx',str(fx)) for arg in line.split()[2:] if not arg.startswith('/out:') and arg!='ChatFiles.cs']
    shared_desktop=here.parents[3]/'shared-modules/xj3/windows'
    extra=[here/'NativeAccountTest.cs'] if test else []
    entry = 'NativeAccountTest' if test else 'EnterpriseEntry'
    if unified_preview:
        import u1_runtime
        model_manifest=metadata.with_name('u1-local-model.json')
        model_manifest.write_text(json.dumps(u1_runtime.model_digests(native)),encoding='utf8')
        flags[flags.index('/resource:local-model.json,localmodel')]=f'/resource:{model_manifest},localmodel'
        tool_manifest=metadata.with_name('u1-local-tools.json')
        tool_manifest.write_text(json.dumps(u1_runtime.tool_pins(native)),encoding='utf8')
        entry = 'UnifiedDesktopEntry'
        flags.extend(['/define:UNIFIED','/r:'+str(fx/'System.Runtime.dll')])
        extra.extend(native/name for name in ('CenterSessionStore.cs','CenterSessionResume.cs'))
        extra.append(shared_desktop/'CenterSessionActivity.cs')
        extra.append(shared_desktop/'DesktopLocaleCatalog.cs')
        extra.append(here/'EnterpriseMeetingVideo.cs')
        extra.append(here/'UnifiedLocalGoals.cs')
        flags.append('/resource:'+str(native/'wallet-locales.txt')+',wallet.locales')
        flags.append('/resource:'+str(native/'saas-locales.txt')+',saas.locales')
        flags.extend('/r:'+str(Path(os.environ['WINDIR'])/'System32'/'WinMetadata'/('Windows.'+n+'.winmd'))
                     for n in ('Data','Storage','Foundation','Graphics'))
        extra.extend(here/('Unified'+part+'.cs') for part in (
            'DesktopEntry','TokenSelection','Identity','BusinessNavigation',
            'Conversations','AccountPages','Workforce','Knowledge','EmployeeSources','Media','ApplicationRoutes','Referral','Membership','Pro','Publication','Supply','AssistEditor','TextFile','CustomerModel','CustomerProtocols','CustomerNativeText','CustomerNativeTools','CustomerChat','CustomerMedia','CustomerEnterprise','CustomerStream','CustomerTools','CustomerToolDialog','CustomerToolMeter'))
    if test:
        flags.append('/debug:pdbonly')
    flows=here/'business-flows'
    flow_sources=[flows/'EnterpriseBusinessFlows.cs',flows/'trademark/TrademarkFlow.cs',
                  flows/'copyright/CopyrightFlow.cs']
    flow_hashes={p.relative_to(flows).as_posix():sha(p) for p in flow_sources}
    extra.extend(flow_sources)
    extra.append(metadata)
    if asr_manifest:
        flags.append("/resource:"+str(asr_manifest)+",Workspace.MeetingAsrManifest")
    if tool_manifest:flags.append("/resource:"+str(tool_manifest)+",xj.desktop.tools.json")
    if test:
        flags[flags.index('/target:winexe')]='/target:exe'
    run(fx/'csc.exe','/main:'+entry,'/out:'+str(target),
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

def package_u1_qa(candidate, output, asr_payload=None):
    qa_family='F1AD8E78-FB1B-4FE9-82AF-91F7E84511D6'
    qa_directory='XuanjunU1LocalQA'
    qa_key=r'Software\Xuanjun\U1LocalQA'
    product_name=u1_name
    filename='Xuanjun-U1-Local-QA-'+version+'-x64.msi'
    ET.register_namespace('','http://schemas.microsoft.com/wix/2006/wi')
    with tempfile.TemporaryDirectory(dir=output) as temp:
        folder=Path(temp)
        xml=ET.parse(native/'Native.wxs')
        product=xml.find('.//{*}Product')
        product.set('Name',product_name)
        product.set('Manufacturer',product_name)
        product.find('{*}Package').set('Description',product_name)
        product.find('{*}Feature').set('Title',product_name)
        product.set('UpgradeCode',qa_family)
        import u1_update
        u1_update.configure(product,version)
        install=product.find(".//{*}Directory[@Id='INSTALLFOLDER']")
        install.set('Name',qa_directory)
        component=install.find('{*}Component')
        component.set('Guid',str(uuid.uuid5(uuid.UUID(qa_family),'main')))
        component.find('{*}File').set('Name',candidate.name)
        component.find('{*}RegistryValue').set('Key',qa_key)
        for shortcut in component.findall('{*}Shortcut'):
            component.remove(shortcut)
        target=product.find(".//{*}Directory[@Id='TARGETDIR']")
        for directory in target.findall('{*}Directory'):
            if directory.get('Id') in ('DesktopFolder','ProgramMenuFolder'):
                target.remove(directory)
        import u1_runtime
        runtime=u1_runtime.payloads(native,ocr_files)
        runtime.update(asr_payload or {})
        paths=u1_runtime.add_files(install,product.find('{*}Feature'),qa_family,qa_key,runtime)
        paths['NativeExe']=candidate.name
        expected={name:sha(path) for name,path in runtime.items()}
        expected[candidate.name]=sha(candidate)
        spec=folder/'U1LocalQA.wxs'
        xml.write(spec,encoding='utf-8',xml_declaration=True)
        msi=folder/filename
        run(wix/'candle.exe','-nologo','-arch','x64','-dVersion='+version,'-dExe='+str(candidate),spec,cwd=folder)
        run(wix/'light.exe','-nologo','-spdb','-sice:ICE91','-out',msi,'U1LocalQA.wixobj',cwd=folder)
        run(wix/'dark.exe','-nologo','-x',folder/'extract',msi,'-o',folder/'readback.wxs',cwd=folder)
        product=ET.parse(folder/'readback.wxs').find('.//{*}Product')
        install=product.find(".//{*}Directory[@Id='INSTALLFOLDER']")
        if (product.get('Name')!=product_name or product.get('Version')!=version or
            product.get('UpgradeCode').strip('{}').upper()!=qa_family or install.get('Name')!=qa_directory or
            product.find('.//{*}Shortcut') is not None or
            {item.get('Key') for item in product.findall('.//{*}RegistryValue')}!={qa_key}):
            raise ValueError('Unexpected U1 QA install metadata')
        files=folder/'extract/File'
        payload=files/'NativeExe'
        u1_runtime.verify_files(install,files,paths,expected)
        binary=payload.rename(files/candidate.name)
        verify_native_ui(binary)
        receipt=dict(
            purpose='Local isolated QA using a separate Windows profile or test VM',
            installed=False, productName=product_name, productVersion=version, upgrade=u1_update.verify(msi,version),
            productCode=product.get('Id'), upgradeCode=qa_family, installScope='perUser',
            installDirectory=qa_directory, registryKey=qa_key,
            candidate=candidate.name,candidateSha256=sha(candidate),candidateBytes=candidate.stat().st_size,
            files=expected,
            msi=filename,msiBytes=msi.stat().st_size,msiSha256=sha(msi))
        shutil.move(msi,output/filename)
        (output/'u1-qa-verified.json').write_text(json.dumps(receipt,indent=2,ensure_ascii=False)+'\n','utf8')
        print(output/filename, receipt['msiBytes'], receipt['msiSha256'])


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--native-media',type=lambda value:Path(value).resolve())
    mode.add_argument('--u1-preview',action='store_true',help='Compile the local WPF login candidate only')
    mode.add_argument('--u1-hosted-qa',action='store_true',help='Compile the U1 QA executable in the original GitHub-hosted build')
    parser.add_argument('--u1-version',help='Explicit product version for the hosted U1 QA build')
    parser.add_argument('--qa-msi',action='store_true',help='Package the U1 candidate in the isolated QA installation family')
    parser.add_argument('--output',type=lambda value:Path(value).resolve(),required=True)
    parser.add_argument('--meeting-asr-bundle', type=lambda value:Path(value).resolve(),
                        help='Prepared isolated Windows x64 Python 3.12 ASR bundle')
    parser.add_argument('--meeting-asr-lock', type=lambda value:Path(value).resolve(),
                        help='Explicit reviewed SHA-256 file list for the ASR bundle')
    options=parser.parse_args()
    if bool(options.meeting_asr_bundle)!=bool(options.meeting_asr_lock):
        parser.error('Specify both meeting ASR bundle and lock')
    u1_candidate=options.u1_preview or options.u1_hosted_qa
    if options.meeting_asr_bundle and not (u1_candidate and options.qa_msi):
        parser.error('The meeting ASR bundle is opt-in for the U1 QA MSI')
    if options.qa_msi and not u1_candidate:
        parser.error('--qa-msi requires a U1 QA build mode')
    if options.u1_hosted_qa:
        if (os.environ.get('GITHUB_ACTIONS')!='true' or os.environ.get('RUNNER_ENVIRONMENT')!='github-hosted'
                or os.environ.get('XJ_CLOUD_ONLY')!='1'):
            parser.error('--u1-hosted-qa requires the original GitHub-hosted build')
        parts=(options.u1_version or '').split('.')
        if len(parts)!=3 or not all(p.isascii() and p.isdecimal() and int(p)<=65534 for p in parts):
            parser.error('--u1-hosted-qa requires an explicit three-component --u1-version')
        if options.qa_msi:
            if not options.meeting_asr_bundle:
                parser.error('Hosted U1 QA MSI requires the reviewed meeting ASR bundle and lock')
            required_inputs=('XJ_U1_OCR_DIR','XJ_U1_OCR_RECEIPT','XJ_U1_MEDIA','XJ_U1_MEDIA_RECEIPT')
            missing=[name for name in required_inputs if not os.getenv(name)]
            if missing:
                parser.error('Hosted U1 QA MSI requires explicit reviewed inputs: '+', '.join(missing))
            if tools:=os.getenv('XJ_U1_WIX_DIR'):
                wix=Path(tools).resolve(strict=True)
            ocr_dir=Path(os.environ['XJ_U1_OCR_DIR']).resolve(strict=True)
            ocr_files={name:ocr_dir/name for name in ocr_files}
    elif options.u1_version is not None:
        parser.error('--u1-version requires --u1-hosted-qa')
    if options.u1_preview and os.environ.get('GITHUB_ACTIONS')=='true':
        parser.error('--u1-preview is for local review; use --u1-hosted-qa on GitHub Actions')
    if u1_candidate:
        version=options.u1_version if options.u1_hosted_qa else '0.1.234'
        options.output.mkdir(parents=True,exist_ok=True)
        candidate=options.output/'Xuanjun-U1-Preview.exe'
        if candidate.exists():
            parser.error('Use a fresh output directory for --u1-preview')
        with tempfile.TemporaryDirectory(dir=options.output) as temporary:
            asr_manifest=None
            asr_payload=None
            if options.meeting_asr_bundle:
                import u1_asr
                asr_manifest=Path(temporary)/'manifest.sha256'
                asr_payload=u1_asr.payloads(options.meeting_asr_bundle,options.meeting_asr_lock,
                                            here/'native-meeting/meeting-asr-worker.py',asr_manifest)
            compile_host(candidate,local_preview=True,stage_ocr=False,unified_preview=True,
                         tool_manifest=native/'local-tools.json',asr_manifest=asr_manifest)
            verify_native_ui(candidate)
            print(candidate,candidate.stat().st_size,sha(candidate))
            if options.qa_msi:
                package_u1_qa(candidate,options.output,asr_payload)
    else:
        package(media=options.native_media,output=options.output)
