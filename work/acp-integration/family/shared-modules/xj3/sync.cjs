const fs=require('node:fs'), path=require('node:path'), crypto=require('node:crypto')
const base=path.resolve(__dirname,'../..'), file=p=>path.resolve(base,p)
const sha=s=>crypto.createHash('sha256').update(s).digest('hex')
const read=p=>fs.readFileSync(file(p),'utf8')
const hosts=['work/v16-approved-ui-readback/patent-xj3.js','work/desktop-suite-next/shell.js','outputs/novel-factory-local/suite.js']
const video='work/v5-native-10-readback/a-cut-workbench/voice/video-xj3.js'
hosts.push(video)
const code=read('shared-modules/xj3/core.js').replace(/\r/g,'').trim()
const rev=sha(code), marker='/* XJ3 '+rev+' */\n'+code+'\n/* END XJ3 */'
// The isolated Windows checkout has no web hosts. It can only emit the native
// compiler pin, never a family manifest or a web/Android acceptance receipt.
function windowsInputs(){
 const brand='shared-modules/brand/xuanjun-ai-xin.png'
 const nativeRoot='shared-modules/xj3/windows/'
 const commonInputs=[brand,'shared-modules/xj3/navigation.json','shared-modules/xj3/core.js']
 const nativeFiles=fs.readdirSync(file(nativeRoot)).filter(x=>x.endsWith('.cs')).concat([
  'build.ps1','Native.wxs','package-native.py','model-pack.py','upgrade_contract.py','local-model.json',
  'login-letter.png','pack-art.json','orbit-copy.txt','languages.txt','localized.tsv','coast.txt','earth-daymap.jpg','earth-daymap-attribution.txt','offline-chat.py','QRCoder.net40.bin','QRCoder.LICENSE.txt'])
 return commonInputs.concat(nativeFiles.map(n=>nativeRoot+n))
}
function snapshot(names){
 return Object.fromEntries([...new Set(names)].sort().map(p=>[p,sha(fs.readFileSync(file(p)))]))
}
if(process.argv[3]==='--native-only'){
 if(process.env.RUNNER_ENVIRONMENT!=='github-hosted'||process.env.XJ_CLOUD_ONLY!=='1'||!['sync','check'].includes(process.argv[2]))
  throw Error('Hosted Windows source checkout required')
 const nav=JSON.parse(read('shared-modules/xj3/navigation.json'))
 for(const k of ['assistant','wallet','eco'])if(!code.includes(k+":'"+nav[k]+"'"))throw Error('XJ3 label drift '+k)
 const pin='XJ3-NATIVE-V1:'+sha(JSON.stringify(snapshot(windowsInputs())))+':'+rev
 const target=file('shared-modules/xj3/windows/host.version')
 if(process.argv[2]==='sync')fs.writeFileSync(target,pin)
 else if(fs.readFileSync(target,'utf8')!==pin)throw Error('Native resources out of date')
 console.log(pin)
 process.exit(0)
}
const plans=hosts.map(p=>{
 const raw=read(p),lf=raw.includes('\r\n')?'\r\n':'\n'
 let s=raw.replace(/\r/g,'')
 const region=/\/\* XJ3 [a-f0-9]{64} \*\/[\s\S]*?\/\* END XJ3 \*\//
 if(region.test(s)) s=s.replace(region,()=>marker)
 else if(p.endsWith('/patent-xj3.js')||p===video) s=s.replace('/* XJ3 HOST */',()=>marker)
 else if(p.endsWith('/suite.js')){
   s=s.replace("assistant:'AI 助手',wallet:'收银台与钱包',eco:'共建共享'","...xj3.labels").replace("const tierLabels={free:'免费算力',pro:'超能力 Pro'}",'const tierLabels=xj3.tiers').replace(/ function remaining\(info,compact=false\)\{[\s\S]*?\n \}\n function setAmount/,' const remaining=xj3.remaining\n function setAmount').replace(' const names={mine:',marker+'\n const names={mine:')
 }else if(p.endsWith('/shell.js')){
   s=s.replace('const customerPages=',marker+'\nconst customerPages=').replace("'任务调度','经营助手'","'任务调度',xj3.pages.assistant").replace("'共建共享','费用中心','统一设置'","xj3.pages.eco,xj3.pages.wallet,'统一设置'")
 }else{
   s=s.replace('export function openNovel',marker+'\nexport function openNovel').replace(/<button type="button" data-novel-tab="经营助手">[\s\S]*?data-novel-tab="共建共享">共建共享<\/button>/,'${xj3.buttons()}')
 }
 if(!s.includes(marker)||!s.includes('xj3.')||s.split('/* END XJ3 */').length!==2)throw Error('Unknown adapter '+p)
 return {p,raw,next:s.replace(/\n/g,lf)}
})
const inherited='work/desktop-suite-next/novel-editor.js'
if(read(inherited).includes('/* XJ3 ')||!read(inherited).includes("host.open("))throw Error('Embedded novel must inherit the shell')
const nav=JSON.parse(read('shared-modules/xj3/navigation.json'))
if(!['assistant','wallet','checkout','benefits','eco','account','settings','models','platform','members','admin'].every(k=>typeof nav[k]==='string'&&/^[一-龥A-Za-z ]+$/.test(nav[k])))throw Error('Invalid navigation')
for(const k of ['assistant','wallet','eco'])if(!code.includes(k+":'"+nav[k]+"'"))throw Error('XJ3 label drift '+k)
const hostFile='shared-modules/xj3/workspace-host.js'
const hostRaw=read(hostFile)
const updated=hostRaw.replace(/\/\* XJ3 NAV \*\/ [^\n]+?\}/,()=> '/* XJ3 NAV */ '+JSON.stringify(nav))
if(hostRaw!==updated){
 if(process.argv[2]!=='sync')throw Error('Navigation sync required')
 fs.writeFileSync(file(hostFile),updated)
}
const common=updated.replace(/\r/g,'').trim()
const jobs='work/desktop-suite-next/jobs.js',original=read(jobs)
const template=original.replace(/\/\* XJ3 WORKSPACE \*\/[\s\S]*?\/\* END WORKSPACE \*\//,()=> '/* XJ3 WORKSPACE */\n'+common+'\n/* END WORKSPACE */')
if(!template.includes(common))throw Error('Missing workspace adapter')
if(process.argv[2]==='sync'&&template!==original)fs.writeFileSync(file(jobs),template)
if(process.argv[2]!=='sync'&&template!==original)throw Error('Workspace sync required')
const extra=['jobs.js','style.css','novel-editor.js','connections.js','share.js','share.py','cashier_bridge.py','model_chat.py','model_connections.py','personal.js','customer.js'].map(f=>'work/desktop-suite-next/'+f)
  .concat(['workspace.css','index.html','compose.js'].map(f=>'outputs/novel-factory-local/'+f))
extra.push('work/v16-approved-ui-readback/read-result.js','work/v16-approved-ui-readback/fill-document.js','work/v16-approved-ui-readback/application.js','work/v16-approved-ui-readback/application.css','work/v16-approved-ui-readback/fflate.js','work/v16-approved-ui-readback/fflate-LICENSE.txt','work/v16-approved-ui-readback/index.html','work/v16-approved-ui-readback/patent-xj3.css','work/v16-approved-ui-readback/xj-inline-script-1.js','work/v16-approved-ui-readback/xj-csp-runtime.js','work/v16-approved-ui-readback/xj-csp-index-static.js','work/v16-approved-ui-readback/xj-inline-style-1.css')
const inputs=Object.fromEntries([...plans.map(x=>[x.p,sha(x.next)]),...extra.map(p=>[p,sha(read(p))])])
const brand='shared-modules/brand/xuanjun-ai-xin.png'
inputs[brand]=sha(fs.readFileSync(file(brand)))
const nativeRoot='shared-modules/xj3/windows/'
const account='work/desktop-center-1219/entitlements/'
const shared='shared-modules/xj3/'
const commonInputs=[brand,shared+'navigation.json',shared+'core.js']
const hostInputs={
 'native-windows':snapshot(windowsInputs()),
 'web-workbench':snapshot(commonInputs.concat(
  ['work/mail-b-unix-wiring/first-install-probe/source/scripts/community_center_saas.py'],
  ['platform_text.py','order_usage.py','conversation.py','backup_consent.py','account_capabilities.py','workbench-chat.js','workbench-connections.js','windows/languages.txt','windows/localized.tsv','workbench-orbit.js','windows/coast.txt','windows/pack-art.json'].map(n=>shared+n),
  ['unified-host/build.py','unified-host/host.js','unified-host/host.css','workspace-unified/workspace.py',
   'customer-gifts/ui/index.html','public-market/connections.js','public-market/ui/app.css','public-market/ui/app.js',
   'public-market/scripts/pr122_customer_core.py','public-market/scripts/pr122_customer_http.py',
   'public-market/scripts/platform_referral.py','public-market/scripts/public_market.py',
   'scripts/checkout_benefits.py','scripts/service_balance.py'].map(n=>account+n)))
}
const hostRevisions=Object.fromEntries(Object.entries(hostInputs).map(([k,v])=>[k,sha(JSON.stringify(v))]))
const manifest={contract:3,revision:rev,batch:sha(JSON.stringify({inputs,hostRevisions})),inputs,hostInputs,hostRevisions,
 targets:['patent-webview','desktop-msi','novel-cloud','novel-android','video-a',...Object.keys(hostInputs)]}
const pin='XJ3-NATIVE-V1:'+hostRevisions['native-windows']+':'+rev
const pinPath=file(nativeRoot+'host.version')
if(process.argv[2]==='sync')fs.writeFileSync(pinPath,pin)
else if(!fs.existsSync(pinPath)||fs.readFileSync(pinPath,'utf8')!==pin)throw Error('Native resources out of date')
const target=file('shared-modules/xj3/inputs.json'), json=JSON.stringify(manifest,null,2)+'\n'
if(process.argv[2]==='sync'){
 for(const {p,raw,next} of plans)if(raw!==next){fs.writeFileSync(file(p)+'.xj3tmp',next);fs.renameSync(file(p)+'.xj3tmp',file(p))}
 fs.writeFileSync(target,json)
}else if(plans.some(x=>x.raw!==x.next)||!fs.existsSync(target)||fs.readFileSync(target,'utf8').replace(/\r/g,'')!==json)throw Error('XJ3 update required: node shared-modules/xj3/sync.cjs sync')
console.log('XJ3 sources',rev,plans.length)
