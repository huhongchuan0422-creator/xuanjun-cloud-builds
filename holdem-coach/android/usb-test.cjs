// node android/build.cjs --usb-test
// Isolated run of the reviewed Android host. Never selected by an environment
// variable. The normal package, key, certificate store and output are unrelated.
'use strict'
const fs=require('node:fs'), {join}=require('node:path')
const {X509Certificate,createHash}=require('node:crypto')
const hash=data=>createHash('sha256').update(data).digest('hex')
const origin='https://127.0.0.1:19746'
const appId='com.xuanjun.holdem.usbtest'
const label='德州扑克私教 · 本机联验测试'
function once(text,needle,replacement){
  const count=typeof needle==='string'?text.split(needle).length-1:
    Array.from(text.matchAll(new RegExp(needle.source,'g'))).length
  if(count!==1)throw Error('USB adaptation mismatch ('+count+'): '+String(needle).slice(0,100))
  return text.replace(needle,()=>replacement)
}
function manifest(text){
  text=once(text,'德州扑克私教 · 评审',label)
  text=once(text,'<application ','<application android:networkSecurityConfig="@xml/usb_network" ')
  text=once(text,'<uses-permission android:name="android.permission.REQUEST_INSTALL_PACKAGES"/>','')
  text=once(text,'<receiver android:name="com.xuanjun.mobile.ClientUpdates$InstallStatus" android:exported="false"/>','')
  if(!text.includes('package="'+appId+'"')||!text.includes('android:usesCleartextTraffic="false"')||
      /ClientUpdates|REQUEST_INSTALL_PACKAGES|debuggable=/.test(text))throw Error('Unexpected USB test manifest')
  return text
}
function localActivity(text){
  const change=(from,to)=>{text=once(text,from,to)}
  change('private static final String ORIGIN="https://xuanjunai.xin";','private static final String ORIGIN="'+origin+'";')
  change(/if\(getPackageName\(\)\.equals\("com\.xuanjun\.holdem\.review"\)\)\s*com\.xuanjun\.mobile\.ClientUpdates\.attach\(this,this::coachUpdateBusy\);/,'')
  change('使用邮箱登录，继续你的工作。','本机联验测试 · 仅限隔离测试账号')
  text=text.replaceAll('email.setAutofillHints(android.view.View.AUTOFILL_HINT_EMAIL_ADDRESS);',
    'email.setImportantForAutofill(android.view.View.IMPORTANT_FOR_AUTOFILL_NO);')
  text=text.replaceAll('password.setAutofillHints(android.view.View.AUTOFILL_HINT_PASSWORD);',
    'password.setImportantForAutofill(android.view.View.IMPORTANT_FOR_AUTOFILL_NO);')
  
  
  change('request(()->authenticate(address,secretValue),result->{',
    'if(!address.matches("coach-[0-9a-f]{12}@example[.]invalid")){feedback.setText("仅限本机联验测试账号。");return;}\n'+
    '            request(()->authenticate(address,secretValue),result->{')
  // The Center's two WebView clients already require an exact ORIGIN, request
  // path and main-frame URL. Their fetch scripts forbid following redirects.
  // Disable off-device assistants, WebRTC and the separate hand library API.
  change('private void coachPick(boolean speech){','private void coachPick(boolean speech){if(speech){feedback.setText("联验环境不调用系统语音服务。");return;}')
  change('private void coachOpenPeers(String mode){','private void coachOpenPeers(String mode){if(mode!=null){feedback.setText("本机联验不发起会议或邀请。");return;}')
  change(/private JSONObject coachSend\(String owner,int serial,String binding,String path,JSONObject body\)\{[\s\S]*?\n    \}/,
    'private JSONObject coachSend(String owner,int serial,String binding,String path,JSONObject body){\n'+
    '    JSONObject answer=new JSONObject();try{answer.put("serial",serial).put("status",503);}catch(JSONException ignored){}return answer;\n    }')
  change('()->prepare(WalletOrder.pack(owner)),details.length()>0?', 'null,details.length()>0?')
  change(/private void prepare\(WalletOrder created\)\{[\s\S]*?\n    \}/,
    'private void prepare(WalletOrder created){feedback.setText("本机联验不创建订单或发起支付。");}')
  change(/boolean catalog=action.equals\("catalog"\);\s*URI uri=new URI\(catalog\?ORIGIN\+"\/api\/public\/saas\/catalog\/v1":ORIGIN\+"\/customer\/center\/api\/"\+action\);/,
    'final boolean catalog=false;\n'+
    '        if(!action.matches("login|me|benefits|logout|register|verify|request_reset|reset"))throw new SecurityException("USB test route denied");\n'+
    '        if(action.matches("login|register|verify|request_reset|reset")&&(input==null||!input.optString("email").matches("coach-[0-9a-f]{12}@example[.]invalid")))throw new SecurityException();\n'+
    '        URI uri=new URI(ORIGIN+"/customer/center/api/"+action);')
  change('http(register?"register":"request_reset",new JSONObject().put("email",mail))','http(register?"register":"request_reset",register?new JSONObject().put("email",mail):new JSONObject().put("email",mail).put("format","code6"))')
 change('if(!register)return http("reset",body);','if(!register)return http("reset",body.put("email",mail));')
 change(/register\?InputType\.TYPE_CLASS_NUMBER:\s*InputType\.TYPE_CLASS_TEXT\|InputType\.TYPE_TEXT_FLAG_NO_SUGGESTIONS/,'InputType.TYPE_CLASS_NUMBER')
 change('LengthFilter(register?6:43)','LengthFilter(6)')
 change('if(!token.matches(register?"[0-9]{6}":"(?:[0-9]{6}|[A-Za-z0-9_-]{43})"))','if(!token.matches("[0-9]{6}"))')
 text=text.replaceAll('.setAutofillHints("newPassword")','.setImportantForAutofill(android.view.View.IMPORTANT_FOR_AUTOFILL_NO)')
 change('uri.toURL().openConnection();','uri.toURL().openConnection(java.net.Proxy.NO_PROXY);')
  if(/ClientUpdates|xuanjunai[.]xin|setHostnameVerifier|onReceivedSslError|setSSLSocketFactory/.test(text)||
      (text.match(/\.openConnection\(/g)||[]).length!==1||
      (text.match(/COACH_CENTER_PAGE.equals\(url\):/g)||[]).length!==2||
      !text.includes('c.setInstanceFollowRedirects(false)'))throw Error('Unreviewed USB network access')
  return text
}
function profile({base,tools}){
  const shell=join(tools,'holdem-host-r34')
  const out=join(tools,'holdem-usb-test','HoldemCoach-usb-auth-test.apk')
  const reviewed=JSON.parse(fs.readFileSync(join(base,'evidence/native/review-27.json'),'utf8'))
  const ca=new X509Certificate(fs.readFileSync(join(base,'evidence/ledger-usb-ca.pem')))
  if(!ca.ca||!ca.verify(ca.publicKey)||ca.subject!=='CN=Holdem Coach local USB QA only'||
      Date.parse(ca.validFrom)>Date.now()||Date.parse(ca.validTo)<=Date.now())throw Error('Missing or invalid USB test root')
  // The product shell can contain a local visual fix after the host snapshot.
  // Keep the full source digest visible next to the signed package result.
  const activity=source=>{
    console.log('Test host before USB adaptation SHA-256',hash(source))
    return localActivity(source)
  }
  const stage=({put,at,read})=>{
    for(const [key,expected] of Object.entries(reviewed.sharedSource)){
      const file=key==='WorkspacePages'?join(shell,'WorkspacePages.java'):at((key==='PreparedWorkspacePages'?'WorkspacePages':key)+'.java')
      const digest=key==='PreparedWorkspacePages'
        ?hash(require('./prepare.cjs').preparePages(fs.readFileSync(join(shell,'WorkspacePages.java'),'utf8')))
        :expected
      if(hash(fs.readFileSync(file))!==digest)throw Error('USB host snapshot mismatch: '+key)
    }
    // Deliberately no system/user CAs, global trust changes or TLS overrides.
    // The signing key for this CA was retired after issuing the loopback leaf.
    put('res/raw/ledger_usb_ca.der',ca.raw)
    put('res/xml/usb_network.xml','<network-security-config><base-config cleartextTrafficPermitted="false">'+
      '<trust-anchors><certificates src="@raw/ledger_usb_ca"/></trust-anchors></base-config></network-security-config>')
    const qr='assets/invitation-qr.js'
    put(qr,once(read(at(qr)),'xuanjunai\\.xin','127\\.0\\.0\\.1:19746'))
    const main='assets/coach/main.mjs'
    put(main,once(read(at(main)),'随原生工作区检查与验包','本机联验已停用'))
  }
  const verify=({id,sdk,py})=>{
    if(!id.includes(label)||id.includes('REQUEST_INSTALL_PACKAGES'))throw Error('USB test label or permission mismatch')
    const tree=path=>sdk('aapt2','dump','xmltree','signed.apk','--file',path)
    const app=tree('AndroidManifest.xml'),policy=tree('res/xml/usb_network.xml')
    if(!app.includes('networkSecurityConfig')||app.includes('InstallStatus')||
      !policy.includes('trust-anchors')||!policy.includes('cleartextTrafficPermitted')||
      policy.includes('system')||policy.includes('user'))throw Error('USB test trust settings missing')
    py("from zipfile import ZipFile\nfrom pathlib import Path\nwith ZipFile('signed.apk') as apk:\n"+
      "    assert apk.read('res/raw/ledger_usb_ca.der')==Path('res/raw/ledger_usb_ca.der').read_bytes()\n"+
      "    dex=b''.join(apk.read(n) for n in apk.namelist() if n.startswith('classes') and n.endswith('.dex'))\n"+
      "    assert b'"+origin+"' in dex and b'xuanjunai.xin' not in dex\n"+
      "    assert b'USB test route denied' in dex and b'coach-[0-9a-f]{12}@example[.]invalid' in dex\n"+
      "    assert b'REQUEST_INSTALL_PACKAGES' not in dex and b'onReceivedSslError' not in dex")
    console.log('Local test endpoint',origin,'private app trust root SHA-256',hash(ca.raw))
  }
  return {appId,out,shell,manifest,activity,stage,verify}
}
exports.profile=profile
