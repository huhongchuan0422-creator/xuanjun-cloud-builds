"""Android SDK 35 build. Hosted builds can restore the pinned public OCR runtime."""
import argparse, os, re, shutil, tempfile, subprocess, hashlib, zipfile
from xml.etree import ElementTree
from pathlib import Path
from ui_catalog import package_catalog
base = Path(__file__).resolve().parent
os.chdir(base)
win = os.name == 'nt'
toolroot = Path(os.environ.get('TEMP','.'))/'novel-factory-android-tools'
sdk = Path(os.environ.get('ANDROID_HOME') or os.environ.get('ANDROID_SDK_ROOT') or '.')
if win and (toolroot/'jdk').exists():
    jdk=next((toolroot/'jdk').glob('jdk-17*'))
    jar=toolroot/'platform-35_r02/android-35/android.jar'
    bin=toolroot/'build-tools_r35_windows/android-15'
else:
    jdk=Path(os.environ['JAVA_HOME'])
    jar=sdk/'platforms/android-35/android.jar'
    bin=sdk/'build-tools/35.0.0'
env=dict(os.environ,JAVA_HOME=str(jdk))
env['PATH']=str(jdk/'bin')+os.pathsep+env['PATH']
def call(name,*args):
    tool=(jdk/'bin' if name in ('java','javac') else bin)/(name+('.exe' if win else ''))
    subprocess.run([str(tool),*map(str,args)],check=True,env=env)

def verify_apk_identity(apk, manifest):
    aapt=bin/('aapt.exe' if win else 'aapt')
    badging=subprocess.check_output([str(aapt),'dump','badging',str(apk)],env=env,
                                    encoding='utf-8',errors='replace')
    package_line=next((line for line in badging.splitlines() if line.startswith('package: ')),'')
    fields=dict(re.findall(r"([A-Za-z]+)='([^']*)'",package_line))
    expected={'name':manifest.get('package'),
              'versionCode':manifest.get(android_namespace+'versionCode'),
              'versionName':manifest.get(android_namespace+'versionName')}
    if not all(expected.values()) or any(fields.get(key)!=value for key,value in expected.items()):
        raise ValueError('Aligned APK package or version differs from the source manifest')

def verified_input(path, expected_sha, url):
    if not path.exists() and os.getenv('RUNNER_ENVIRONMENT')=='github-hosted' and os.getenv('XJ_CLOUD_ONLY')=='1':
        from urllib.request import urlopen
        path.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=path.parent) as scratch:
            downloaded=Path(scratch)/path.name
            with urlopen(url,timeout=90) as response, downloaded.open('xb') as stream:
                shutil.copyfileobj(response,stream)
            with downloaded.open('rb') as stream:
                if hashlib.file_digest(stream,'sha256').hexdigest()!=expected_sha:
                    raise ValueError('Upstream input differs from the frozen candidate: '+path.name)
            os.replace(downloaded,path)
    with path.open('rb') as stream:
        if hashlib.file_digest(stream,'sha256').hexdigest()!=expected_sha:
            raise ValueError('Build input digest mismatch: '+path.name)
    return path

parser=argparse.ArgumentParser()
parser.add_argument('--partner',action='store_true')
parser.add_argument('--company-name')
parser.add_argument('--ui-review',action='store_true',help='Add the offline enterprise UI review activity to a QA build only')
args=parser.parse_args()
partner=args.partner
if args.ui_review and (partner or args.company_name is not None):
    parser.error('--ui-review is only for unbranded enterprise QA')
if args.company_name is not None and (partner or not args.company_name.strip() or len(args.company_name.strip())>80):
    parser.error('--company-name requires an enterprise name between 1 and 80 characters')
source_manifest=Path('PartnerManifest.xml' if partner else 'AndroidManifest.xml')
android_namespace='{http://schemas.android.com/apk/res/android}'
source_identity=ElementTree.parse(source_manifest).getroot()
version=source_identity.get(android_namespace+'versionName','')
parts=version.split('.')
if len(parts)!=3 or any(not part.isascii() or not part.isdecimal() for part in parts):
    parser.error('manifest versionName must have three numeric components')
product='Partner' if partner else 'Enterprise'
variant='-ui-review' if args.ui_review else '-branded' if args.company_name else ''
out=base/f'{product}-{version}{variant}-unsigned.apk'
sources=['CenterApi.java','ClientUpdates.java','UpdatePolicy.java']+(['PartnerActivity.java','PartnerDays.java'] if partner else ['AcpClient.java','MainActivity.java','ChatAttachments.java'])
if not partner:
    sources.extend(['business-flows/BusinessLink.java','business-flows/BusinessOrder.java',
                    'business-flows/trademark/TrademarkFlow.java','business-flows/copyright/CopyrightFlow.java'])
if not partner:sources.extend(['MeetingController.java','MeetingInvite.java','InviteFocusRing.java','EnterpriseEntry.java','EnterprisePages.java','EnterpriseDrawer.java','EnterpriseChat.java','EnterpriseAccountViews.java','EnterpriseReader.java','EnterpriseDisplayState.java','EnterpriseDialogs.java','WalletPresentation.java','FreefallFrames.java','FreefallCapture.java','CompanyBrand.java','UiLanguage.java'])
if args.ui_review:sources.append('ui-review/ReviewActivity.java')
ocr=base.parents[1]/'enterprise-ocr-check-1223'
if not partner:
    import json
    ort=ocr/'ort.aar'
    ort_sha='72683787a80d0608a3121b967d8e1239aef48286826661c953211626690540a7'
    ort_url=('https://repo.maven.apache.org/maven2/com/microsoft/onnxruntime/'
             'onnxruntime-android/1.31.0/onnxruntime-android-1.31.0.aar')
    verified_input(ort,ort_sha,ort_url)
    sources.extend([ocr/'DeviceOcr.java',ocr/'BusinessFields.java'])
    pair=os.environ.get('XJ_ENTERPRISE_PAIR_SOURCES')
    if pair and args.company_name is None:
        source_dir=Path(pair).resolve(strict=True)
        # Both variants consume the exact same frozen inputs, including the OCR bridge.
        pinned=[]
        for src in sources:
            path=Path(src).resolve(strict=True)
            key=path.relative_to(base.parents[1])
            cached=source_dir/key
            if not cached.exists():
                if not args.ui_review:
                    raise ValueError('Unpaired release source: '+str(key))
                cached.parent.mkdir(parents=True,exist_ok=True)
                cached.write_bytes(path.read_bytes())
            if hashlib.sha256(cached.read_bytes()).digest()!=hashlib.sha256(path.read_bytes()).digest():
                raise ValueError('Paired build source differs from the current candidate: '+str(key))
            pinned.append(cached)
        sources=pinned
with tempfile.TemporaryDirectory(dir=base) as tmp:
    d=Path(tmp).relative_to(base)
    raw=d/'raw.apk'
    manifest=source_manifest
    if args.ui_review:
        tree=ElementTree.parse(manifest)
        android='http://schemas.android.com/apk/res/android'
        ElementTree.register_namespace('android',android)
        activity=ElementTree.SubElement(tree.getroot().find('application'),'activity')
        for name,value in {'name':'.ReviewActivity','process':':ui_review','exported':'true',
                'excludeFromRecents':'true','taskAffinity':'com.xuanjun.enterprise.ui_review',
                'launchMode':'singleTop',
                'windowSoftInputMode':'adjustResize'}.items():
            activity.set('{'+android+'}'+name,value)
        manifest=d/'AndroidManifest.xml'
        tree.write(manifest,encoding='utf-8',xml_declaration=True)
    if args.company_name:
        tree=ElementTree.parse(manifest)
        android='http://schemas.android.com/apk/res/android'
        ElementTree.register_namespace('android',android)
        tree.getroot().find('application').set('{'+android+'}label',args.company_name.strip())
        manifest=d/'AndroidManifest.xml'
        tree.write(manifest,encoding='utf-8',xml_declaration=True)
    resources=[]
    if not partner:
        icons=d/'res/drawable-nodpi'
        icons.mkdir(parents=True)
        source=base.parents[2]/'outputs/icon-study/official-v4/Xuanjun.png'
        shutil.copyfile(source,icons/'launcher_icon.png')
        ui_catalog=package_catalog(icons.parent)
        archive=d/'resources.zip'
        call('aapt2','compile','--dir',icons.parent,'-o',archive)
        resources.append(archive)
    call('aapt2','link','-o',raw,'-I',jar,'--manifest',manifest,*resources)
    classes=d/'classes'
    classes.mkdir()
    dependencies=[]
    if not partner:
        with zipfile.ZipFile(ocr/'ort.aar') as lib:
            dependencies.append(lib.extract('classes.jar',d))
    call('javac','-encoding','UTF-8','--release','8','-classpath',os.pathsep.join(map(str,[jar,*dependencies])),'-d',classes,*sources)
    if not partner and args.company_name is None and pair:
        fingerprints={p.relative_to(classes).as_posix():hashlib.sha256(p.read_bytes()).hexdigest()
                      for p in classes.rglob('*.class') if p.name.split('$')[0].split('.')[0]!='ReviewActivity'}
        record=source_dir/'shared-classes.json'
        if args.ui_review:
            record.write_text(json.dumps(fingerprints,sort_keys=True),'utf8')
        elif json.loads(record.read_text('utf8'))!=fingerprints:
            raise ValueError('QA and regular enterprise bytecode differ')
    call('java','-cp',bin/'lib/d8.jar','com.android.tools.r8.D8','--min-api','26','--lib',jar,'--output',d,*classes.rglob('*.class'),*dependencies)
    with zipfile.ZipFile(raw,'a') as z:
        z.write(d/'classes.dex','classes.dex')
        if not partner:
            manifest=ocr/'services/ocr_engine/model_manifest.json'
            for v in json.loads(manifest.read_bytes())['model_set']['files'].values():
                name=v['filename']
                if Path(name).name!=name or not v['url'].startswith('https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/'):
                    raise ValueError('Unexpected OCR model source')
                model=verified_input(ocr/'models'/name,v['sha256'],v['url'])
                z.write(model,'assets/ocr/'+name)
            with zipfile.ZipFile(ocr/'ort.aar') as lib:
                for member in lib.namelist():
                    if member.startswith('jni/') and member.endswith('.so'):
                        z.writestr('lib/'+member[4:],lib.read(member),compress_type=zipfile.ZIP_DEFLATED)
            z.write(manifest,'assets/ocr/model_manifest.json')
            for name in ('LICENSE-2.0.txt','NOTICE.md'):
                z.write(manifest.parent/'model_distribution'/name,'assets/ocr/'+name)
            for name in ('LICENSE','ThirdPartyNotices.txt'):
                z.write(ocr/'notices'/name,'assets/ocr/runtime/'+name)
        if not partner:
            z.write(base.parents[2]/'shared-modules/xj3/meeting.html','assets/meeting.html')
            z.write(base.parents[2]/'shared-modules/brand/xuanjun-ai-xin.png','assets/xuanjun-ai-xin.png')
            z.write(base/'enterprise-icons.ttf','assets/enterprise-icons.ttf')
            z.write(base.parents[2]/'outputs/app-review-shared/LICENSE','assets/licenses/Bootstrap-Icons.txt')
            legal=(base.parents[2]/'outputs/app-review-shared/legal.js').read_text(encoding='utf-8-sig')
            docs=json.JSONDecoder().raw_decode(legal.rsplit('})(',1)[1].lstrip())[0]
            # Use only the approved document text, never a web script or an account session.
            records={doc['url'].rsplit('/',1)[-1]:dict(title=doc['title'],parts=doc['parts']) for doc in docs}
            z.writestr('assets/enterprise-legal.json',json.dumps(records,ensure_ascii=False).encode('utf-8'))
            z.write(base/'Freefall-LICENSE.txt','assets/licenses/Freefall.txt')
            z.writestr('assets/ui-language.json',ui_catalog)
    call('zipalign','-f','4',raw,d/'aligned.apk')
    call('zipalign','-c','4',d/'aligned.apk')
    verify_apk_identity(d/'aligned.apk',source_identity)
    with zipfile.ZipFile(d/'aligned.apk') as z:
        assert z.testzip() is None
        dex=z.read('classes.dex')
        assert b'com/xuanjun/mobile/ClientUpdates' in dex and b'updates/android/' in dex
        assert (b'Lcom/xuanjun/enterprise/ReviewActivity;' in dex)==args.ui_review
        if partner:
            assert b'com/xuanjun/partner/PartnerActivity' in dex and b'X-XJ-Partner' in dex
            assert b'com/xuanjun/enterprise/MainActivity' not in dex
        else:
            for name in ('TrademarkFlow','CopyrightFlow','BusinessOrder','BusinessLink'):
                assert ('Lcom/xuanjun/enterprise/'+name+';').encode() in dex, name
            assert b'com/xuanjun/agent/AcpClient' in dex
            assert b'Lcom/xuanjun/mobile/InviteFocusRing;' in dex
            assert b'Lcom/xuanjun/enterprise/WalletPresentation$Movement;' in dex
            assert all(key in dex for key in (b'storedMovements',b'couponMovements',b'serviceMovements',b'linkedFlows'))
            assert b'com/xuanjun/enterprise/ChatAttachments' in dex
            assert b'https://xuanjunai.xin/customer/center/api/chat-files' in dex
            assert b'https://xuanjunai.xin/customer/center/api/enterprise' in dex
            assert b'chat_share' in dex and b'chat_open' in dex
    os.replace(d/'aligned.apk',out)
    print(out.name,out.stat().st_size,hashlib.sha256(out.read_bytes()).hexdigest())


