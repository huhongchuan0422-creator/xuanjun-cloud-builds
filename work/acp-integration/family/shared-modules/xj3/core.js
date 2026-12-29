const xj3=(()=>{
 const labels=Object.freeze({assistant:'玄钧AI新',wallet:'钱包',eco:'共建共享'})
 const pages=Object.freeze({assistant:'经营助手',wallet:'费用中心',eco:'共建共享'})
 const tiers=Object.freeze({free:'免费算力',pro:'超能力 Pro'})
 function buttons(){return Object.keys(labels).map(k=>'<button type="button" data-novel-tab="'+pages[k]+'">'+labels[k]+'</button>').join('')}
 function remaining(info,compact=false){
  if(info?.verified!==true||info.enabled===false||!Number.isSafeInteger(info.remainingTokens)||info.remainingTokens<=0)return ''
  const count=info.remainingTokens
  if(compact&&count>=10000){
   const [scale,unit]=count>=1e12?[1e12,'万亿']:count>=1e8?[1e8,'亿']:[1e4,'万']
   // Truncate the display only. A compact balance must not promise extra tokens.
   const amount=Math.floor(count/(scale/100))/100
   return '剩余 '+amount+unit
  }
  return '剩余 '+count.toLocaleString('zh-CN')+' Token'
 }

 function benefits(android=false){
  const card=document.createElement('div')
  card.dataset.xjBenefits=''
  card.style.cssText='display:flex;flex-wrap:wrap;gap:8px 16px;align-items:baseline;padding:12px 15px;border-radius:14px;border:1px solid #d8e6fc;background:#f5f9ff;color:#29436b;font-size:14px;line-height:1.65;min-width:0'
  const link=document.createElement('a')
  link.dataset.officialBenefits=''
  link.href='https://xuanjunai.xin/customer/center/#benefits'
  link.target=android?'_self':'_blank'
  link.rel='noopener noreferrer'
  link.referrerPolicy='no-referrer'
  link.textContent='我的新人权益 ↗'
  link.style.cssText='color:#1353c4;font-weight:650;text-decoration:none'
  const rules=document.createElement('details'),summary=document.createElement('summary'),text=document.createElement('p')
  summary.textContent='新人券使用规则'
  summary.style.cursor='pointer'
  text.textContent='符合条件的新用户完成有效注册后可获 1,000 元新人券，90 天内最多成功抵扣 5 笔。每笔仅适用于符合条件的自营部分，最多抵扣折后金额的 50%，第三方部分不参与。金额用完、到期或第 5 笔抵扣成功后，余券失效。注册 ECV 单独记账。请在官网确认登录的是本人账号，再查看实际权益。'
  text.style.cssText='font-size:13px;line-height:1.7;margin:8px 0 0;color:#425a7e'
  rules.append(summary,text)
  card.append(link,rules)
  return card
 }
 return Object.freeze({labels,pages,tiers,buttons,remaining,benefits})
})()
