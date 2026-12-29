"""Offline Android SDK 35 build. No Gradle plugins, signing, installation or network."""
import os, sys, shutil, tempfile, subprocess, hashlib, zipfile, json, re
from pathlib import Path
from xml.etree import ElementTree
base = Path(__file__).resolve().parent
os.chdir(base)
android_shared = base.parent/'acp-integration/android'
sys.path.insert(0,str(android_shared))
from ui_catalog import package_catalog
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
preview=sys.argv[1:]==['--native-qa']
if sys.argv[1:] and not preview:raise SystemExit('Usage: build.py [--native-qa]')
build_dir=Path(os.getenv('XJ_ANDROID_BUILD_DIR') or base).resolve()
build_dir.mkdir(parents=True,exist_ok=True)
source_manifest=Path('AndroidManifest.xml')
android_ns='http://schemas.android.com/apk/res/android'
identity=ElementTree.parse(source_manifest).getroot()
version=identity.get('{'+android_ns+'}versionName','')
parts=version.split('.')
if len(parts)!=3 or any(not part.isascii() or not part.isdecimal() for part in parts):
    raise ValueError('Invalid Android manifest versionName')
variant='qa' if preview else 'candidate'
out=build_dir/f'Xuanjun-AI-{version}-native-{variant}-unsigned.apk'
with tempfile.TemporaryDirectory(dir=build_dir) as path:
    # Android build-tools on Windows do not reliably handle non-ASCII absolute paths.
    d=Path(path) if build_dir!=base else Path(path).relative_to(base)
    tests=d/'tests'
    tests.mkdir()
    call('javac','-encoding','UTF-8','--release','8','-d',tests,'Routes.java','RoutesTest.java')
    call('java','-cp',tests,'com.xuanjun.customer.review.RoutesTest')
    s=Path('MainActivity.java').read_text(encoding='utf8')
    # One fixed presentation-only expression. Reject any other script or dynamic input.
    layout=s.split('private static final String LOGIN_LAYOUT =',1)[1].split('private int pageGeneration',1)[0]
    assert re.fullmatch(r'\s*("[^"\\]*"\s*\+\s*)*"[^"\\]*";\s*',layout)
    assert not re.search(r'cookie|fetch|storage|password|\.value|XMLHttpRequest|location|eval\(|innerHTML|form\b',layout,re.I)
    assert s.count('evaluateJavascript')==1 and 'view.evaluateJavascript(LOGIN_LAYOUT,result->' in s
    for t in ('addJavascriptInterface','getIntent(','handler.proceed(','setAllowFileAccess(true)','loadData('):
        assert t not in s,t
    assert 'h.cancel()' in s and 'MIXED_CONTENT_NEVER_ALLOW' in s
    res=d/'res/drawable-nodpi'
    res.mkdir(parents=True)
    logo=base/'xuanjun.png'
    assert logo.exists()
    shutil.copyfile(logo,res/'xuanjun.png')
    launcher=base.parents[1]/'outputs/icon-study/official-v4/Xuanjun.png'
    shutil.copyfile(launcher,res/'launcher_icon.png')
    desktop=base.parent/'acp-integration/family/shared-modules'
    assert logo.read_bytes()==(desktop/'brand/xuanjun-ai-xin.png').read_bytes()
    reviews=base.parents[1]/'outputs/product-requirements/approved-ui/four-clients-20261227-0052/snapshot/outputs'
    art=reviews/'general-app-review-current/screens'
    shutil.copyfile(art/'xuanjun.png',res/'account_mark.png')
    shutil.copyfile(art/'login_letter.png',res/'login_letter.png')
    legal=(reviews/'app-review-shared/legal.js').read_text('utf8')
    documents=json.loads(legal.rsplit('})(',1)[1].strip().removesuffix(');'))
    assert [x['title'] for x in documents]==['用户协议','隐私政策'] and all(x['parts'] for x in documents)
    ui_catalog=package_catalog(res.parent)
    # Static labels only. Availability and amounts always come from the current catalog.
    catalog=(reviews/'general-app-review-current/catalog.js').read_text('utf8').split('const desktopCatalog=',1)[1].strip().rstrip(';')
    catalog_rows=json.loads(catalog)
    product_file=base.parents[1]/'shared-modules/xj3/windows/catalog.tsv'
    products=[row.split('\t') for row in product_file.read_text('utf-8-sig').splitlines() if row.strip()]
    by_name={row['name']:row for row in catalog_rows}
    labels={}
    for key,title,kind,desc,unit in products:
        if title not in by_name:continue
        row=by_name[title]
        if key in labels or row['category']!=kind or row['description']!=desc:raise ValueError('Catalog label mismatch '+key)
        if key=='geo':
            row['details']=[line.replace('调用额度 公开介绍和演示可查看。','调用额度。可查看公开介绍。') for line in row['details']]
        labels[key]={field:row[field] for field in ('name','category','description','details')}
    catalog=json.dumps(catalog_rows,ensure_ascii=False,separators=(',',':'))
    if len(labels)!=len(catalog_rows):raise ValueError("Incomplete approved catalog mapping")

    resources=d/'resources.zip'
    raw=d/'raw.apk'
    call('aapt2','compile','--dir',res.parent,'-o',resources)
    manifest=source_manifest
    if preview:
        tree=ElementTree.parse(manifest)
        ns=android_ns
        ElementTree.register_namespace('android',ns)
        tree.getroot().set('package','com.xuanjun.customer.nativeqa')
        app=tree.getroot().find('application')
        assert app.get('{'+ns+'}label')=='玄钧AI新'
        app.find('activity').set('{'+ns+'}name','com.xuanjun.customer.review.NativeWorkspaceActivity')
        review=ElementTree.SubElement(app,'activity')
        for attribute,value in {'name':'com.xuanjun.customer.review.ReviewActivity','exported':'true',
              'process':':ui_review','launchMode':'singleTop','windowSoftInputMode':'adjustResize','enableOnBackInvokedCallback':'false'}.items():
            review.set('{'+ns+'}'+attribute,value)
        manifest=d/'AndroidManifest.xml'
        tree.write(manifest,encoding='utf-8',xml_declaration=True)
    call('aapt2','link','-o',raw,'-I',jar,'--manifest',manifest,'--java',d,
         '--custom-package','com.xuanjun.customer.review',resources)
    classes=d/'classes'
    classes.mkdir()
    call('javac','-encoding','UTF-8','--release','8','-classpath',jar,'-d',classes,'NativeWorkspaceActivity.java','WalletOrder.java','WalletStatement.java',
         'WalletPresentation.java','AccountReader.java','ConversationList.java','WorkspaceVisits.java','WorkspaceState.java','WorkspacePages.java','WalletViewData.java','OrbitPanel.java',
         *(['ReviewActivity.java'] if preview else []),
         *(android_shared/n for n in ['AcpClient.java','ClientUpdates.java','FreefallFrames.java','FreefallCapture.java','UpdatePolicy.java','UiLanguage.java','InviteFocusRing.java']),next(d.rglob('R.java')))
    view_classes={src.relative_to(classes).as_posix():hashlib.sha256(src.read_bytes()).hexdigest()
        for src in classes.rglob('*.class')
        if src.stem.split('$')[0] in ('NativeWorkspaceActivity','WorkspacePages','WorkspaceState','WorkspaceVisits','ConversationList','AccountReader','WalletPresentation','OrbitPanel','WalletViewData')}
    assert len(view_classes)>=5
    call('java','-cp',bin/'lib/d8.jar','com.android.tools.r8.D8','--min-api','26','--lib',jar,'--output',d,*classes.rglob('*.class'))
    with zipfile.ZipFile(raw,'a') as z:
        z.write(d/'classes.dex','classes.dex')
        z.write(android_shared/'Freefall-LICENSE.txt','assets/licenses/Freefall.txt')
        import base64,re
        orbit=reviews/'general-desktop-review-current/orbit-review'
        for filename in ['earth-daymap.jpg','boundaries.js','earth-daymap-attribution.txt','world-atlas-LICENSE.txt']:
            z.write(orbit/filename,'assets/orbit/'+filename)
        logoData=re.search('data:image/png;base64,([^"]+)',(orbit/'index.html').read_text('utf8')).group(1)
        z.writestr('assets/orbit/brand.png',base64.b64decode(logoData,validate=True))
        if preview:
            z.writestr('assets/review-catalog.json',catalog.encode('utf8'))
            z.write(reviews/'general-desktop-review-current/recharge-demo-qr.png','assets/review-location.png')
        z.writestr('assets/catalog-display.json',json.dumps(labels,ensure_ascii=False,separators=(',',':')).encode('utf-8'))
        z.write(base/'review-icons.ttf','assets/review-icons.ttf')
        z.write(reviews/'app-review-shared/LICENSE','assets/licenses/bootstrap-icons.txt')
        z.writestr('assets/ui-language.json',ui_catalog)
        z.writestr('assets/account-legal.json',json.dumps(documents,ensure_ascii=False).encode('utf8'))
    call('zipalign','-f','4',raw,d/'aligned.apk')
    call('zipalign','-c','4',d/'aligned.apk')
    aapt=bin/('aapt.exe' if win else 'aapt')
    badging=subprocess.check_output([str(aapt),'dump','badging',str(d/'aligned.apk')],
                                    env=env,encoding='utf-8',errors='replace').splitlines()
    package=next((line for line in badging if line.startswith('package: ')),'')
    values=dict(re.findall(r"([A-Za-z]+)='([^']*)'",package))
    expected_name='com.xuanjun.customer.nativeqa' if preview else identity.get('package')
    if (values.get('name')!=expected_name or values.get('versionName')!=version
            or values.get('versionCode')!=identity.get('{'+android_ns+'}versionCode')
            or "application-label:'玄钧AI新'" not in badging):
        raise ValueError('APK package, version or display name differs from the approved identity')
    with zipfile.ZipFile(d/'aligned.apk') as z:
        assert z.testzip()==None
        dex=z.read('classes.dex')
        assert b'com/xuanjun/mobile/ClientUpdates' in dex and b'updates/android/' in dex
        assert b'com/xuanjun/agent/AcpClient' in dex
        assert b'com/xuanjun/customer/review/WalletOrder' in dex and b'wallet_order' in dex
        assert b'com/xuanjun/assist/FreefallCapture' in dex and b'WalletOrderTest' not in dex
        assert b'https://xuanjunai.xin/customer/center/' in dex
        assert b'addJavascriptInterface' not in dex
        for clazz in ['WorkspacePages','WorkspaceState','WorkspaceVisits','ConversationList','AccountReader','WalletPresentation','OrbitPanel','WalletViewData']:
            assert ('Lcom/xuanjun/customer/review/'+clazz+';').encode() in dex
        assert (b'Lcom/xuanjun/customer/review/ReviewActivity;' in dex)==preview
        assert ('assets/review-catalog.json' in z.namelist())==preview
        assert ('assets/review-location.png' in z.namelist())==preview
        assert '公开介绍和演示'.encode('utf8') not in z.read('assets/catalog-display.json')
        for marker in ('示例数据','94.3%'):
            assert (marker.encode('utf8') in dex)==preview,marker
        if not preview:
            for fixture in ['REVIEW-0001','示例订单-0001','模拟订单，无法付款','微信扫码位置演示，不能付款','CZ-1001','li***@example.com','项目资料整理','示例推荐 01','示例订单 01','Android 0.1.13 候选','云桥算力','审阅稿未接入更新服务。']:
                assert fixture.encode('utf8') not in dex,fixture
    os.replace(d/'aligned.apk',out)
    out.with_suffix('.ui.json').write_text(json.dumps({
        'packageSha256':hashlib.sha256(out.read_bytes()).hexdigest(),
        'classes':view_classes,
        'sources':{f:hashlib.sha256((base/f).read_bytes()).hexdigest() for f in
           ['NativeWorkspaceActivity.java','WalletStatement.java','WorkspacePages.java','WorkspaceState.java','WorkspaceVisits.java','ConversationList.java','AccountReader.java','WalletPresentation.java','OrbitPanel.java','WalletViewData.java','AndroidManifest.xml','build.py']}},
        ensure_ascii=False,sort_keys=True,indent=2),encoding='utf8')
    print(out.name,out.stat().st_size,hashlib.sha256(out.read_bytes()).hexdigest())
