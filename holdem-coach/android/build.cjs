// Offline Android QA build. Keep original native namespace, isolated review ID and signing identity.
'use strict'
const path=require('node:path'), fs=require('node:fs'), os=require('node:os')
const {spawnSync}=require('node:child_process')
const {createHash,randomBytes}=require('node:crypto')
const {prepare}=require('./prepare.cjs')
const ocr=require('./ocr-build.cjs')
const {join,resolve}=path
const base=resolve(__dirname,'..'), repo=resolve(base,'..')
const tools=resolve(process.env.COACH_ANDROID_TOOLS||join(os.tmpdir(),'novel-factory-android-tools'))
const usb=process.argv.includes('--usb-test')?require('./usb-test.cjs').profile({base,tools}):null
const shell=usb?.shell||(process.env.COACH_SHARED_STAGE?resolve(process.env.COACH_SHARED_STAGE):join(repo,'work/mobile-shell-1219-next')), shared=join(repo,'work/acp-integration/android')
const jdk=process.env.COACH_JAVA_HOME||join(tools,'jdk',fs.readdirSync(join(tools,'jdk')).find(x=>x.startsWith('jdk-17')))
const bin=process.env.COACH_ANDROID_BUILD_TOOLS||join(tools,'build-tools_r35_windows/android-15')
const jar=process.env.COACH_ANDROID_JAR||join(tools,'platform-35_r02/android-35/android.jar')
const out=usb?.out||resolve(process.env.COACH_APK||join(base,'dist/HoldemCoach-review.apk'))
const env={...process.env,JAVA_HOME:jdk,PATH:join(jdk,'bin')+path.delimiter+process.env.PATH,PYTHONDONTWRITEBYTECODE:'1'}
const appId=usb?.appId||'com.xuanjun.holdem.review', native='com.xuanjun.customer.review'
const stage=fs.mkdtempSync(join(tools,'holdem-qa-'))
const at=file=>join(stage,file)
const read=file=>fs.readFileSync(file,'utf8')
const put=(p,s)=>{fs.mkdirSync(path.dirname(at(p)),{recursive:true});fs.writeFileSync(at(p),s)}
const copy=(p,dest)=>put(dest,fs.readFileSync(p))
function run(file,args,options={}){
  const {status,error,stdout,stderr}=spawnSync(file,args,{cwd:stage,env,encoding:'utf8',windowsHide:true,timeout:180000,...options})
  if(error || status!==0)throw Error(path.basename(file)+' failed: '+(error?.message || (stderr||stdout||'').slice(-1800)))
  return stdout.trim()
}
const sdk=(name,...args)=>run(join(bin,name+'.exe'),args)
const j=(name,...args)=>run(join(jdk,'bin',name+'.exe'),args)
const sign=(...args)=>j('java','-jar',join(bin,'lib/apksigner.jar'),...args)
const runtimePython=join(os.homedir(),'.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe')
const py=(cmd,...args)=>run(process.env.PYTHON||(fs.existsSync(runtimePython)?runtimePython:'python'),['-B','-c',cmd,...args])
function copyTree(dir,dest){
  for(const item of fs.readdirSync(dir,{withFileTypes:true})){
    if(item.isSymbolicLink())throw Error('Unexpected link in assets')
    if(item.isDirectory())copyTree(join(dir,item.name),join(dest,item.name))
    else if(item.isFile())copy(join(dir,item.name),join(dest,item.name))
  }
}
function assets(){
  require('./qr-build.cjs').stage({put})
  const dir='assets/coach'
  copyTree(join(base,'public'),dir)
  for(const folder of ['engine','fixtures'])copyTree(join(base,folder),dir+'/'+folder)
  for(const file of ['account-workspace.js','account-workspace.css','project-router.js','navigation.json','core.js']){
    copy(join(repo,'shared-modules/xj3',file),dir+'/xj3/'+file)
  }
  copy(join(shell,'xuanjun.png'),dir+'/brand.png')
  copy(join(shell,'xuanjun.png'),'res/drawable-nodpi/xuanjun.png')
  copy(join(repo,'outputs/icon-study/official-v4/Xuanjun.png'),'res/drawable-nodpi/launcher_icon.png')
  const approved=join(repo,'outputs/product-requirements/approved-ui/four-clients-20261227-0052/snapshot/outputs')
  const art=join(approved,'general-app-review-current/screens')
  const orbit=join(approved,'general-desktop-review-current/orbit-review')
  for(const f of ['earth-daymap.jpg','earth-daymap-attribution.txt','world-atlas-LICENSE.txt'])copy(join(orbit,f),'assets/orbit/'+f)
  const orbitLogo=read(join(orbit,'index.html')).match(/data:image\/png;base64,([^"]+)/)
  if(!orbitLogo)throw Error('Missing workspace mark')
  put('assets/orbit/brand.png',Buffer.from(orbitLogo[1],'base64'))
  copy(join(shell,'review-icons.ttf'),'assets/review-icons.ttf')
  copy(join(approved,'app-review-shared/LICENSE'),'assets/licenses/bootstrap-icons.txt')
  copy(join(art,'login_letter.png'),'res/drawable-nodpi/login_letter.png')
  copy(join(art,'xuanjun.png'),'res/drawable-nodpi/account_mark.png')
  const legal=JSON.parse(read(join(approved,'app-review-shared/legal.js')).split('})(').at(-1).trim().replace(/\);$/,''))
  if(!Array.isArray(legal)||!legal.every(x=>x.parts?.length))throw Error('Missing account legal documents')
  put('assets/account-legal.json',JSON.stringify(legal))
  put('assets/coach/legal.json',JSON.stringify(legal))
  copy(join(shared,'Freefall-LICENSE.txt'),'assets/licenses/Freefall.txt')
  py("import sys; from pathlib import Path; sys.path.insert(0,sys.argv[1]); from ui_catalog import package_catalog; Path('assets/ui-language.json').write_bytes(package_catalog(Path('res')))",shared)
}
function compile(){
  const manifest=read(join(shell,'AndroidManifest.xml'))
   .replace('<application ', '<uses-permission android:name="android.permission.RECORD_AUDIO"/>\n  <application ')
   .replace(/android:versionCode="\d+"/,'android:versionCode="68"')
   .replace(/android:versionName="[^"]+"/,'android:versionName="0.1.67"')
   .replace(`package="${native}"`,`package="${appId}"`)
   .replace('android:name=".NativeWorkspaceActivity"',`android:name="${native}.NativeWorkspaceActivity"`)
   .replace('android:label="玄钧AI新"','android:label="德州扑克私教 · 评审"')
  if(!manifest.includes(`package="${appId}"`)||!manifest.includes(`android:name="${native}.NativeWorkspaceActivity"`))throw Error('Review package not isolated')
  put('AndroidManifest.xml',usb?usb.manifest(manifest):manifest)
  const activity=prepare(read(join(shell,'NativeWorkspaceActivity.java')))
  put('NativeWorkspaceActivity.java',usb?usb.activity(activity):activity)
  for(const name of ['WalletOrder','WalletPresentation','WorkspaceVisits','AccountReader','ConversationList','WorkspaceState','WorkspacePages','WalletViewData','OrbitPanel']){
    if(name==='WorkspacePages')put(name+'.java',require('./prepare.cjs').preparePages(read(join(shell,name+'.java'))))
    else copy(join(shell,name+'.java'),name+'.java')
  }
  for(const name of ['AcpClient','ClientUpdates','FreefallFrames','FreefallCapture','UpdatePolicy','UiLanguage']){
    if(usb&&['AcpClient','ClientUpdates','UpdatePolicy'].includes(name))continue
    copy(join(shared,name+'.java'),name+'.java')
  }
  if(usb)usb.stage({put,at,read})
  sdk('aapt2','compile','--dir','res','-o','resources.zip')
  sdk('aapt2','link','-o','raw.apk','-I',jar,'--manifest','AndroidManifest.xml','--java','src','--custom-package',native,'resources.zip')
  fs.mkdirSync(at('classes'))
  ocr.stage({repo,stage,py})
  // Bind the signed APK to the exact staged native sources, including host adaptations.
  const sources=Object.fromEntries(fs.readdirSync(stage).filter(name=>name.endsWith('.java')).sort().map(name=>
    [name,createHash('sha256').update(fs.readFileSync(at(name))).digest('hex')]))
  put('assets/coach-native-inputs.json',JSON.stringify(sources))
  j('javac','-encoding','UTF-8','--release','8','-classpath',[jar,'ocr-runtime.jar'].join(path.delimiter),'-d','classes',
    ...fs.readdirSync(stage).filter(f=>f.endsWith('.java')),'src/com/xuanjun/customer/review/R.java')
  j('java','-cp',join(bin,'lib/d8.jar'),'com.android.tools.r8.D8','--min-api','26','--lib',jar,'--output','.','ocr-runtime.jar',
    ...fs.readdirSync(at('classes'),{recursive:true}).filter(f=>f.endsWith('.class')).map(f=>join('classes',f)))
  py(`from pathlib import Path
from zipfile import ZipFile,ZIP_DEFLATED
with ZipFile('raw.apk','a',compression=ZIP_DEFLATED) as apk:
    for dex in sorted(Path('.').glob('classes*.dex')): apk.write(dex)
    for file in sorted(Path('assets').rglob('*')):
        if file.is_file(): apk.write(file)`)
  ocr.pack({py})
  sdk('zipalign','-P','16','-f','4','raw.apk','aligned.apk')
}

// Password generated once, DPAPI-protected for the current Windows user.
// Neither password nor decrypted data is written into the project or arguments.
function signReview(){
  if(process.env.GITHUB_ACTIONS==='true'){
    const store=process.env.COACH_REVIEW_KEYSTORE
    if(!store||!env.HOLDEM_REVIEW_KEY||!fs.existsSync(store))throw Error('Controlled review signing material is unavailable')
    sign('sign','--ks',resolve(store),'--ks-key-alias','holdem-review','--ks-pass','env:HOLDEM_REVIEW_KEY','--out','signed.apk','aligned.apk')
    return
  }
  const keyDir=join(tools,usb?'holdem-usb-test-signing':'holdem-review-signing')
  const store=join(keyDir,'review.p12'), encrypted=join(keyDir,'review.dpapi')
  fs.mkdirSync(keyDir,{recursive:true})
  const powershell=(command,options={})=>run('powershell.exe',['-NoProfile','-NonInteractive','-Command',`$ErrorActionPreference='Stop'; [void][Reflection.Assembly]::LoadWithPartialName('System.Security'); ${command}`],{cwd:keyDir,...options})
  if(!fs.existsSync(encrypted)){
    if(fs.existsSync(store))throw Error('Review key already present without matching local DPAPI data')
    powershell("$s=[Text.Encoding]::ASCII.GetBytes([Console]::ReadLine()); [IO.File]::WriteAllBytes('review.dpapi',[Security.Cryptography.ProtectedData]::Protect($s,$null,'CurrentUser'))",{input:randomBytes(32).toString('hex')+'\n'})
  }
  const pass=powershell("$s=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes('review.dpapi'),$null,'CurrentUser'); [Console]::Write([Text.Encoding]::ASCII.GetString($s))")
  if(!/^[a-f0-9]{64}$/.test(pass))throw Error('Cannot restore local QA key')
  try{
    env.HOLDEM_REVIEW_KEY=pass
    if(!fs.existsSync(store))j('keytool','-genkeypair','-storetype','PKCS12','-keystore',store,'-alias','holdem-review','-keyalg','RSA','-keysize','3072','-validity','10000','-dname','CN=Holdem Coach Local Review, O=Xuanjun QA','-storepass:env','HOLDEM_REVIEW_KEY','-noprompt')
    sign('sign','--ks',store,'--ks-key-alias','holdem-review','--ks-pass','env:HOLDEM_REVIEW_KEY','--out','signed.apk','aligned.apk')
  }finally{delete env.HOLDEM_REVIEW_KEY}
}
function verify(){
  sdk('zipalign','-c','-P','16','4','signed.apk')
  ocr.verify({py})
  const result=sign('verify','--verbose','--print-certs','signed.apk')
  if(process.env.GITHUB_ACTIONS==='true'&&!result.includes('certificate SHA-256 digest: 84a2534f31a7e43258823d79254ba8e7cf1cc78dfa70c8d7c5b9c3e72f541e94'))throw Error('Review signing certificate mismatch')
  const id=sdk('aapt2','dump','badging','signed.apk')
  if(!id.includes("package: name='"+appId+"'")||!id.includes("launchable-activity: name='"+native+".NativeWorkspaceActivity'"))throw Error('Unexpected application metadata')
  if(usb)usb.verify({id,sdk,py})
  const count=py(String.raw`from zipfile import ZipFile
from pathlib import Path
with ZipFile('signed.apk') as apk:
    assert apk.testzip() is None
    dex=b''.join(apk.read(name) for name in apk.namelist() if name.startswith('classes') and name.endswith('.dex'))
    assert b'Lcom/xuanjun/customer/review/ReviewActivity;' not in dex
    for m in (b'com/xuanjun/customer/review/WorkspaceVisits',b'com/xuanjun/customer/review/WalletPresentation',b'com/xuanjun/customer/review/AccountReader',b'com/xuanjun/customer/review/ConversationList',b'com/xuanjun/customer/review/WorkspacePages',b'com/xuanjun/customer/review/WorkspaceState',b'com/xuanjun/customer/review/WalletViewData',b'com/xuanjun/mobile/ClientUpdates',b'com/xuanjun/customer/review/NativeWorkspaceActivity',b'com/xuanjun/agent/AcpClient',b'com/xuanjun/assist/FreefallCapture',b'coachChat',b'coachWallet',b'coachEco',b'WalletOrder'):
        if ${usb?'True':'False'} and m in (b'com/xuanjun/mobile/ClientUpdates',b'com/xuanjun/agent/AcpClient'):
            assert m not in dex, m
        else:
            assert m in dex, m
    assets=[p for p in Path('assets').rglob('*') if p.is_file()]
    for p in assets: assert apk.read(p.as_posix()) == p.read_bytes(), p
    import re,posixpath
    for name in apk.namelist():
        if not name.startswith('assets/coach/') or not name.endswith(('.mjs','.js')): continue
        code=apk.read(name).decode('utf-8')
        for path in re.findall(r"""(?:from\s*|import\s*\()\s*['"]([./][^'"]+)['"]""",code):
            target=posixpath.normpath(posixpath.join(posixpath.dirname(name),path)) if path.startswith('.') else 'assets/coach'+path
            assert target in apk.namelist(), (name,target)
    print(len(assets))`)
  fs.mkdirSync(path.dirname(out),{recursive:true})
  // Publish only after a complete local copy is available.
  const temporary=out+'.'+process.pid+'.part'
  fs.copyFileSync(at('signed.apk'),temporary,fs.constants.COPYFILE_EXCL)
  if(!fs.readFileSync(temporary).equals(fs.readFileSync(at('signed.apk'))))throw Error('APK copy mismatch')
  fs.renameSync(temporary,out)
  console.log(result.split(/\r?\n/).filter(s=>s.includes('Verified using v2')||s.includes('Verified using v3')||s.includes('certificate SHA-256 digest')).join('\n'))
  console.log(appId,'Verified assets:',count,'bytes:',fs.statSync(out).size)
  console.log('APK SHA-256',createHash('sha256').update(fs.readFileSync(out)).digest('hex'))
  if(usb)console.log('USB test only:',out)
}
try{
  assets()
  console.log('Assets staged')
  compile()
  console.log('Compiled and aligned')
  if(!(process.env.GITHUB_ACTIONS==='true'&&process.argv.includes('--compile-only'))){
    signReview()
    verify()
  }
}finally{
  if(path.dirname(stage)===resolve(tools)&&/^holdem-qa-[a-zA-Z0-9]{6}$/.test(path.basename(stage)))fs.rmSync(stage,{recursive:true,force:true})
}
