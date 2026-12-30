// Retain the six views and phone layout of general-app-review-current/#share.
// No demo balances or identities from the visual review are part of this module.
const sections=[['share','推荐收益'],['newcomer','新人权益'],['benefits','生态权益值'],['invite','邀请好友'],['share-records','明细'],['bug-reward','找问题，领奖励']]
const styles='.eco-page{font:14px/1.65 system-ui;color:#102c4c;background:#fff;display:flex;flex-direction:column;height:100%;min-height:0;width:100%;max-width:680px;margin:auto}.eco-page *{box-sizing:border-box}.eco-page button{background:white;border:1px solid #bdd5f6;color:#155bbc;padding:8px 12px;min-height:42px;border-radius:10px;font:inherit;cursor:pointer}.eco-page button:disabled{opacity:.6;cursor:default}.eco-page header,.eco-page footer{display:flex;align-items:center;justify-content:space-between;padding:10px 15px;gap:6px;flex:none;border-bottom:1px solid #e5eef9}.eco-page header button{width:46px;height:46px;background:#f4f8fd;border:none;border-radius:50%;padding:0}.eco-page header strong,.eco-page h3{font:bold 17px/1.5 system-ui;margin:0}.eco-page .share-tabs{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:2px;margin:12px 20px 0;border-bottom:1px solid #dbe6f4}.eco-page .share-tabs button,.eco-page footer button{padding:0 2px;background:white;border:0;border-bottom:3px solid transparent;border-radius:0;font-size:clamp(12px,3.55vw,14px);color:#173967}.eco-page .share-tabs button[aria-pressed=true]{color:#155bbc;font-weight:600;border-color:#155bbc}.eco-page .share-panel{flex:1;overflow:auto;padding:12px 20px;min-height:0}.eco-page .eco-block{display:block;background:white;padding:16px;border:1px solid #dce8f7;border-radius:16px;margin:0 0 10px;overflow-wrap:anywhere}.eco-page p{margin:10px 0 12px;font-size:14px;line-height:1.65;color:#15304c}.eco-page small{display:block;font-size:13px;color:#527197;margin-top:12px}.eco-page footer{border-top:1px solid #e5eef9;padding:4px 16px}.eco-page footer button{flex:1}.eco-page .eco-reward{display:flex;align-items:center;justify-content:space-between;gap:6px;padding:10px 14px;border-radius:14px;background:linear-gradient(115deg,#e2efff,#f5faff);color:#104b9d;border:1px solid #bdd8ff;margin:0 0 20px}.eco-page .eco-reward small{margin:0}.eco-page .eco-reward button{background:#155bbc;color:white;white-space:nowrap;font-size:13px}.eco-page textarea{display:block;width:100%;font:inherit;padding:10px;border:1px solid #d1def3;border-radius:8px}.eco-page input{max-width:100%}'
const money=v=>'¥'+(v/100).toLocaleString('zh-CN',{minimumFractionDigits:2,maximumFractionDigits:2})
const date=at=>Number.isSafeInteger(at)&&at>0?new Date(at*1000).toLocaleDateString('zh-CN'):'时间待核'
function add(parent,tag,text,cls){
 const el=document.createElement(tag)
 if(text!=null)el.textContent=text
 if(cls)el.className=cls
 parent.append(el)
 return el
}
function button(parent,text,action){
 const b=add(parent,'button',text);b.type='button';b.onclick=action;return b
}
function block(parent,title,...lines){
 const box=add(parent,'div',null,'eco-block')
 add(box,'h3',title)
 for(const line of lines)add(box,'p',line)
 return box
}
async function referral(session,signal){
 if(location.origin!=='https://xuanjunai.xin'||session.localTest||signal.aborted)return null
 const base='/customer/center/api/'
 async function read(path,headers,body){
  const r=await fetch(base+path,{mode:'same-origin',credentials:'same-origin',cache:'no-store',redirect:'error',signal,
   headers,...(body?{method:'POST',body:JSON.stringify(body)}:{})})
  if(!r.ok)throw Error('无法读取推荐记录')
  return r.json()
 }
 const headers={'X-XJ-Referral':'1'}
 const p=await read('referral',headers)
 if(!p.csrf||p.user_id!==session.user)throw Error('账号发生变化')
 const data=await read('referral',{...headers,'X-CSRF-Token':p.csrf,'X-Desktop-Account':session.user,'Content-Type':'application/json'},{op:'read'})
 const after=await read('workspace',{'X-XJ-Settings':'1'})
 if(after.user_id!==session.user||!after.projects?.some(x=>x.id==='holdem-coach'&&x.revision===Number(session.grantVersion)))throw Error('授权发生变化')
 if(data.user_id!=null&&data.user_id!==session.user)throw Error('账号发生变化')
 return data.referral??data
}
export function eco(view,ctx){
 const {api,session,signal,close,fullscreen,navigate,openSettings}=ctx
 fullscreen()
 view.replaceChildren()
 const page=add(view,'div',null,'eco-page')
 add(page,'style',styles)
 const bar=add(page,'header')
 button(bar,'‹',close).setAttribute('aria-label','返回')
 add(bar,'strong','共建共享')
 function openEntry(id){
  const b=document.querySelector('[data-service="'+id+'"]')
  close();b?.click()
 }
 button(bar,'钱包',()=>openEntry('wallet'))
 const tabs=add(page,'div',null,'share-tabs')
 tabs.setAttribute('role','group');tabs.setAttribute('aria-label','共建共享')
 const body=add(page,'div',null,'share-panel')
 const footer=add(page,'footer')
 for(const [key,name] of [['dashboard','主页'],['library','牌局库']])button(footer,name,()=>{close();navigate?.(key)})
 button(footer,'玄钧AI新',()=>openEntry('assistant'))
 button(footer,'设置',openSettings??close)
 let selected='share',ecv=[],summary=null,loading=true,disposed=false
 const buttons=sections.map(([key,title])=>{
  const b=button(tabs,title,()=>{selected=key;render()})
  b.dataset.shareView=key
  return b
 })
 const empty=()=>loading?'正在核对本人记录…':'暂无可核对的记录。'
 function ecvList(title){
  const c=block(body,title)
  if(!ecv.length)add(c,'p',empty())
  for(const r of ecv){add(c,'small',r.label);add(c,'div',String(r.value))}
 }
 function invites(){
  const total=summary?.total
  const group=block(body,Number.isSafeInteger(total)&&total>=0?'推荐记录 · 共 '+total+' 人':'邀请好友明细')
  if(!Array.isArray(summary?.direct)||!summary.direct.length)add(group,'p',empty())
  else for(const item of summary.direct.slice(0,100)){
   add(group,'small',typeof item.masked==='string'&&item.masked.includes('*')?item.masked:'已绑定')
   add(group,'div',date(item.created))
  }
 }
 function statement(detail){
  const c=block(body,detail?'返佣记录':'累计净返佣')
  const rows=summary?.commissions
  if(!Array.isArray(rows)||!rows.length||!rows.every(r=>Number.isSafeInteger(r.creditedFen))){add(c,'p',empty());return}
  // Statement is capped at 100. Never extrapolate a lifetime total.
  const amount=rows.reduce((s,r)=>s+r.creditedFen,0)
  if(Number.isSafeInteger(amount)){add(c,'small','本次返回 '+rows.length+' 笔净额');add(c,'strong',money(amount))}
  if(detail)for(const r of rows.slice(0,100)){
   add(c,'small',date(r.at)+' · '+String(r.title||'适用自营服务'));add(c,'div',money(r.creditedFen))
  }
 }
 function render(){
  if(disposed||signal.aborted)return
  buttons.forEach((b,i)=>b.setAttribute('aria-pressed',String(sections[i][0]===selected)))
  body.replaceChildren();body.scrollTop=0
  if(selected==='share'){
   block(body,'推荐收益 · 30%','规则说明 · 累计可计毛利为正时，按其 30% 返佣。','按好友实际消费的适用自营服务核算，购买服务包和第三方费用不计佣。')
   statement(false)
  }else if(selected==='newcomer'){
   block(body,'任务协作会员 · 7 天','规则说明 · 注册赠送 7 天任务协作会员。实际到账请查看我的权益。')
   block(body,'新人券 · ¥1,000.00','新人券可抵平台适用自营服务折后价的最多 50%，不超过剩余券额。第三方费用不抵扣。','注册后 90 天内最多抵扣 5 笔订单。到期或第 5 笔成功抵扣后，剩余券额失效。')
  }else if(selected==='benefits'){
   block(body,'当前权益值','生态权益值用于记录你在平台的贡献，与钱包余额、推荐佣金和服务额度分别记账。','注册、推荐、合格消费及服务包赠点分别记录。预充值和未消费的余额不计入合格消费。')
   ecvList('权益值记录')
  }else if(selected==='invite'){
   const link=/^https:\/\/xuanjunai\.xin\/customer\/center\/#invite=xj-[a-f0-9]{16}$/.test(summary?.link)?summary.link:''
   const c=block(body,'邀请链接',link||'暂无可用邀请链接')
   const copy=button(c,'复制邀请链接',async()=>{
    try{await navigator.clipboard.writeText(link);copy.textContent='已复制'}catch{copy.textContent='请手动复制链接'}
   })
   copy.disabled=!link
   invites()
  }else if(selected==='share-records'){
   invites();statement(true);ecvList('生态权益值记录')
  }else{
   const b=add(body,'div',null,'eco-reward'),text=add(b,'div')
   add(text,'strong','找问题，领奖励');add(text,'small','规则说明 · 核实有效后奖励 2 点生态权益值＋50 元抵扣券')
   button(b,'去反馈',()=>{
    const box=block(body,'找问题，领奖励','每个核实有效的问题奖励 2 点生态权益值和 50 元抵扣券。当前受理服务不可用，可先复制描述，未提交。')
    const draft=add(box,'textarea');draft.rows=4;draft.maxLength=2000;draft.placeholder='在哪个页面，做了什么，出现了什么问题？';draft.setAttribute('aria-label','问题描述')
    const copy=button(box,'复制描述',async()=>{
     if(!draft.value.trim())return draft.focus()
     try{await navigator.clipboard.writeText(draft.value);copy.textContent='已复制，未提交'}catch{draft.select();copy.textContent='请手动复制'}
    })
    b.hidden=true;b.style.display='none';body.prepend(box);draft.focus()
   })
   add(body,'h3','处理进度');add(body,'p','当前未连接问题受理服务，暂无可核对的处理进度。')
  }
 }
 render()
 void (async()=>{
  try{
   const result=await api('xj/eco')
   if(!result.connected||disposed||signal.aborted)return
   ecv=(result.rows??[]).filter(r=>['注册 ECV','推荐 ECV'].includes(r.label)&&/^\d{1,16}$/.test(String(r.value)))
   summary=await referral(session,signal)
  }catch{summary=null}
  finally{loading=false;if(!['newcomer','bug-reward'].includes(selected))render()}
 })()
 return {dispose(){disposed=true;page.remove();summary=null;ecv=[]}}
}
