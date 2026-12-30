// Mirrors NativeWorkspaceActivity.workspace and WalletOrder.activePacks.
// The authenticated host provides the current center session, never browser payload fields.
import {randomUUID} from 'node:crypto'
const CENTER='https://xuanjunai.xin/customer/center/api/'
const project='holdem-coach'
const fail=(status,message)=>{throw Object.assign(Error(message),{status})}
const denied=()=>fail(403,'统一账号或项目权限已变更。')
const unavailable=()=>fail(503,'统一账号服务暂不可用。')
const whole=x=>Number.isSafeInteger(x)&&x>=0
const money=x=>'¥'+Math.floor(x/100)+'.'+String(x%100).padStart(2,'0')
const date=x=>new Date(x*1000).toLocaleDateString('zh-CN',{timeZone:'Asia/Shanghai'})
function packs(data){
  if(data?.currency!=='CNY'||!whole(data.availableFen)||data.availableFen>2000000||!Array.isArray(data.lots))return []
  const rows=[]
  let total=0
  for(const lot of data.lots){
    if(typeof lot?.scope!=='string'||!lot.scope.trim()||lot.scope.length>180||!whole(lot.availableFen)||lot.availableFen===0)return []
    total+=lot.availableFen
    if(total>data.availableFen)return []
    if(lot.expires!==null){
      if(!whole(lot.expires)||lot.expires===0||lot.expires>=253401000000)return []
      if(lot.expires<=Date.now()/1000)continue
    }
    rows.push({label:'服务包 · '+(lot.scope==='platform'?'全平台':lot.scope),value:money(lot.availableFen)+(lot.expires?' · '+date(lot.expires)+' 到期':'')})
  }
  return total===data.availableFen?rows:[]
}
function rowsFor(path,data){
  if(!data||typeof data!=='object'||Array.isArray(data))unavailable()
  const rows=[]
  const add=(label,value)=>rows.push({label,value})
  if(path==='xj/wallet'){
    const w=data.storedWallet
    if(whole(w?.availableBalance)&&(!w.currency||w.currency==='CNY'))add('可用余额',money(w.availableBalance))
    rows.push(...packs(data.servicePacks))
  }else if(path==='xj/eco'){
    for(const [field,name] of [['registrationECV','注册 ECV'],['referralECV','推荐 ECV']]){
      const v=data[field]
      if((Number.isFinite(v)&&v>=0)||(typeof v==='string'&&/^\d{1,16}(\.\d{1,8})?$/.test(v)))add(name,String(v))
    }
  }else{
    const c=data.coupon,n=data.invitationCoupons?.count
    if(c?.usable===true&&c.currency==='CNY'&&whole(c.remainingFen)&&c.remainingFen&&whole(c.remainingUses)&&c.remainingUses&&whole(c.expires)&&c.expires>Date.now()/1000&&c.expires<253401000000){
      add('新人抵扣券',money(c.remainingFen)+' · 剩余 '+c.remainingUses+' 次 · '+date(c.expires)+' 到期')
    }
    if(whole(n)&&n>0)add('邀请券',n+' 张')
  }
  return {connected:true,rows}
}
export function createXjServices({fetchImpl=fetch}={}){
  return async function dispatch({path,method,body,session}){
    const chat=path==='xj/assistant'
    if(!chat&&!['xj/wallet','xj/benefits','xj/eco'].includes(path))fail(404,'未知服务')
    if(method!=='GET'&&!(chat&&method==='POST'))fail(405,'该操作不可用')
    if(!session?.user||!session.tenant||session.project!==project||session.revoked||!session.grantVersion)denied()
    const host=session.host
    if(session.localTest||!host){
      if(method!=='GET')denied()
      return {connected:false,enabled:false}
    }
    if(host.userId!==session.user)denied()
    if(chat&&method==='POST'){
      const t=body?.turns
      if(!Array.isArray(t)||Object.keys(body).length!==1||![1,3,5].includes(t.length)||t.some(s=>typeof s!=='string'||!s.trim())||t.join('').length>1100)fail(400,'请检查对话内容及长度。')
    }
    // A trusted server-side binding may call the shared conversation adapter directly.
    // Otherwise the official same-origin browser must obtain its own tab proof.
    if(chat&&typeof host.conversation==='function'){
      const revision=Number(session.grantVersion)
      if(!whole(revision)||revision===0)denied()
      if(method==='GET')return {connected:true,enabled:true,mode:'host'}
      const request=randomUUID().replaceAll('-','')
      let reply
      try{reply=await host.conversation({project,revision,request,turns:body.turns})}catch{unavailable()}
      if(reply?.project!==project||reply.revision!==revision||reply.request!==request||reply.user_id!==session.user)denied()
      if(typeof reply.answer!=='string'||!reply.answer.trim()||reply.answer.length>12000)unavailable()
      return {answer:reply.answer}
    }
    if(method!=='GET')denied()
    const cookie=String(host.cookie??'').split(';').map(s=>s.trim()).filter(x=>x.startsWith('__Host-xj_customer='))
    if(cookie.length!==1||!/^__Host-xj_customer=[A-Za-z0-9_-]{43}$/.test(cookie[0]))denied()
    const headers={Cookie:cookie[0],Origin:'https://xuanjunai.xin',Accept:'application/json'}
    if(!chat)headers['X-XJ-Benefits-View']='workspace-v1'
    let response,data
    try{
      response=await fetchImpl(CENTER+(chat?'me':'benefits'),{headers,redirect:'error',signal:AbortSignal.timeout(12000),cache:'no-store'})
      if(response.ok)data=await response.json()
    }catch{unavailable()}
    if([401,403].includes(response.status))denied()
    if(!response.ok)unavailable()
    if(data?.user_id!==session.user)denied()
    if(chat)return {connected:true,enabled:true,mode:'same-origin'}
    return rowsFor(path,data.benefits)
  }
}
