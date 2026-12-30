// Amounts are already formatted and permission-filtered by xj-services.
// Never infer income, stablecoin balances, history or voucher eligibility.
function mountLedger(view,ctx,kind){
  const {signal,api}=ctx
  ctx.fullscreen()
  const host=view.closest('.hc-host')
  const dom=(parent,tag,text,cls)=>{
    const node=document.createElement(tag)
    if(cls)node.className=cls
    if(text!==undefined)node.textContent=text
    parent.append(node)
    return node
  }
  const box=(parent,cls)=>dom(parent,'div',undefined,cls)
  const button=(parent,label,fn,cls='')=>{
    const b=dom(parent,'button',label,cls)
    b.type='button'
    if(fn)b.addEventListener('click',fn)
    else {b.disabled=true;b.title='当前账户服务未提供此操作'}
    return b
  }
  const abort=()=>{request++;view.replaceChildren()}
  let request=0,current=kind
  if(signal.aborted)return
  signal.addEventListener('abort',abort,{once:true})
  view.replaceChildren()
  const app=box(view,'hc-ledger')
  dom(app,'style',`
.hc-ledger{box-sizing:border-box;display:flex;flex-direction:column;background:white;color:#112a50;height:100%;min-height:0;padding-top:env(safe-area-inset-top);font-size:14px;line-height:1.5}
.hc-ledger *{box-sizing:border-box}
.hc-ledger button{color:#1354bb;background:white;border:1px solid #bbd2fa;border-radius:9px;min-height:44px;min-width:44px;padding:6px 10px;cursor:pointer;font:inherit}
.hc-ledger button:disabled{cursor:default;opacity:.65}
.hc-ledger button.money-primary{background:#165bc1;color:white;font-weight:600;border-color:#165bc1}
.hc-ledger .money-header{min-height:63px;border-bottom:1px solid #e2ebfa;display:grid;grid-template-columns:1fr auto 1fr;align-items:center;gap:8px;padding:0 10px}
.hc-ledger .money-header button{justify-self:start;background:#f3f7fd;border:0;border-radius:24px;color:#112a50}
.hc-ledger .money-header button:last-child{justify-self:end;color:#1354bb}
.hc-ledger .money-title{font-size:17px;font-weight:700}
.hc-ledger .money-content{overflow:auto;overscroll-behavior:contain;padding:16px 20px 20px;flex:1;min-height:0}
.hc-ledger .money-box{border:1px solid #dce8f9;margin:0 0 10px;border-radius:16px;background:white;box-shadow:0 3px 9px #1149a209;padding:16px;overflow-wrap:anywhere}
.hc-ledger .money-box>strong{font-size:16px}
.hc-ledger .money-two{display:grid;grid-template-columns:1fr 1fr;gap:8px;margin:24px 0}
.hc-ledger .money-two span,.hc-ledger small{font-size:13px;color:#465e84}
.hc-ledger .money-two b{margin-left:5px}
.hc-ledger .money-tools{display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin:8px 0 0}
.hc-ledger .money-value{border-top:1px solid #e1e9f6;margin:9px 0;padding-top:9px}
.hc-ledger .money-value span{display:block;color:#466184;margin-bottom:5px}
.hc-ledger .money-nav{background:white;border-top:1px solid #e2ebfa;padding:4px 3px calc(4px + env(safe-area-inset-bottom));display:flex}
.hc-ledger .money-nav button{flex:1;padding:0 2px;font-size:13px;border:0}
.hc-ledger p{margin:10px 0;color:#526883}
@media(max-width:355px){.hc-ledger .money-content{padding:12px}.hc-ledger .money-box{padding:14px}.hc-ledger .money-tools button{padding-inline:8px}}
`)
  const head=box(app,'money-header')
  button(head,'←',()=>current===kind?ctx.close():show(kind)).setAttribute('aria-label','返回')
  const heading=dom(head,'strong','','money-title')
  const toggle=ctx.hideBenefits?dom(head,'span'):button(head,'',()=>show(current==='wallet'?'benefits':'wallet'))
  const body=box(app,'money-content')
  const nav=box(app,'money-nav')
  if(ctx.navigate){
    for(const [key,label] of [['dashboard','主页'],['library','牌局库']])button(nav,label,()=>{ctx.close();ctx.navigate(key)})
    const ai=host?.querySelector('.hc-ai-tab')
    if(ai)button(nav,'玄钧AI新',()=>{ctx.close();ai.click()})
    if(ctx.openSettings)button(nav,'设置',ctx.openSettings)
  }
  const section=name=>{
    const panel=dom(body,'section',undefined,'money-box')
    dom(panel,'strong',name)
    return panel
  }
  const balance=(name,value,actions)=>{
    const panel=section(name), two=box(panel,'money-two')
    for(const [currency,total] of [['人民币',value],['USDT',null]]){
      const cell=box(two)
      dom(cell,'span',currency)
      dom(cell,'b',total??'未提供')
    }
    const tools=box(panel,'money-tools')
    actions.forEach(([label,fn],i)=>button(tools,label,fn,i===0?'money-primary':''))
    return panel
  }
  const entries=(where,rows)=>{
    for(const item of rows){
      const record=box(where,'money-value')
      dom(record,'span',item.label)
      dom(record,'b',item.value)
    }
  }
  function showWallet(rows,coupons){
    const money=rows.find(x=>x.label==='可用余额')?.value
    const packs=rows.filter(x=>x.label.startsWith('服务包 · '))
    balance('储值余额',money,[['充值'],['提现'],['储值明细']])
    balance('收入余额',null,[['提现'],['收入明细']])
    const panel=section('服务包余额')
    const lots=box(panel)
    lots.hidden=true
    entries(lots,packs)
    if(!packs.length)dom(panel,'p','暂无可核实的可用服务包。')
    const actions=box(panel,'money-tools')
    button(actions,'选购服务包',null,'money-primary')
    const detail=button(actions,'服务包明细',packs.length?()=>{
      lots.hidden=!lots.hidden
      detail.textContent=lots.hidden?'服务包明细':'收起明细'
      detail.setAttribute('aria-expanded',String(!lots.hidden))
    }:null)
    const couponsPanel=section('抵扣券')
    const personal=coupons.filter(x=>x.label==='新人抵扣券')
    entries(couponsPanel,personal)
    if(!personal.length)dom(couponsPanel,'p','暂无可核实的抵扣券。')
    if(!ctx.hideBenefits)button(couponsPanel,'抵扣券明细',()=>show('benefits'))
    dom(section('钱包记录'),'p','当前账户接口未提供流水、收入及 USDT 数据。充值、提现与选购服务包暂不可用。')
  }
  async function show(next){
    if(signal.aborted)return
    current=next
    const version=++request
    const wallet=next==='wallet'
    heading.textContent=wallet?'钱包':'我的权益'
    if(!ctx.hideBenefits)toggle.textContent=wallet?'我的权益':'钱包'
    body.replaceChildren()
    body.scrollTop=0
    const status=dom(body,'p','正在读取本人记录…')
    status.setAttribute('role','status')
    const getRows=async key=>{
      const result=await api('xj/'+key)
      if(result?.connected!==true||!Array.isArray(result.rows))throw Error()
      return result.rows.filter(r=>typeof r?.label==='string'&&typeof r.value==='string')
    }
    try{
      const [rows,coupons]=await Promise.all([getRows(next),wallet?getRows('benefits'):[]])
      if(signal.aborted||request!==version)return
      status.remove()
      if(wallet)showWallet(rows,coupons)
      else if(rows.length)entries(section('本人可用权益'),rows)
      else dom(section('本人可用权益'),'p','暂无可核实的新人抵扣券或邀请券。')
    }catch{
      if(signal.aborted||request!==version)return
      status.textContent='暂时无法读取本人记录，请核对登录状态后重试。'
    }
    button(body,'重新读取',()=>show(next))
  }
  show(kind)
}
function wallet(view,ctx){return mountLedger(view,ctx,'wallet')}
function benefits(view,ctx){return mountLedger(view,ctx,'benefits')}

export {wallet,benefits}
