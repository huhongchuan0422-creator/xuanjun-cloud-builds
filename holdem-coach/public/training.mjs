const SIZE = 10
const ACTIONS = {fold:'弃牌',call:'跟注',raise:'加注'}
const TOPICS = {read:'读牌', action:'选动作', size:'下注尺度', odds:'跟注门槛'}
const templates = {
  practice:[
    ['AhJhJd9s5c3h',10,6],['KsTsKc8d6c4d',14,10],['AcTcTd8s5d2h',8,4],
    ['QhJhQc9h7c2s',11,7],['KdJdKh9c8d2s',16,12],['As9s9d7h4s3c',15,9],
    ['AdQdQsTc7h3d',13,8],['KhThTs8h5c3s',18,10],['JcTcJh8d4h3d',20,14],['KsQsKd8d7c2c',17,9]
  ],
  retest:[
    ['QcJcJd7c5h3s',15,10],['AhThTs9d6h4s',12,9],['KdTdKh8s7d3c',14,8],
    ['AcJcJs9s7h4c',17,10],['QsTsQc8h6s3d',18,12],['AsJsJc9d4s2h',10,5],
    ['Ad9d9c7s4h2d',16,9],['KcJcKdTc5h3d',11,8],['QhThQd8c7c4h',13,8],['KhQhKd9c6s3h',12,6]
  ]
}
function pct(n){return (n*100).toFixed(1)+'%'}
function num(n){return +n.toFixed(4)}
// This exercise scores the price of a call. A mere suit substitution on the
// same four ranks is not sufficient evidence that the question was unseen.
function signature(cards){return cards.slice(2).map(c=>c[0]).sort().join('')}
function pack(q){return [q.cards.join(''),q.pot,q.bet,q.order].join(':')}
function unpack(qid){
  if(typeof qid!=='string'||qid.length>128||qid.split(':').length!==4)return null
  const [raw,p,b,i]=qid.split(':')
  const cards=raw.match(/[2-9TJQKA][cdhs]/g) || []
  if(cards.length!==6 || cards.join('')!==raw || new Set(cards).size!==6 ||
     !Number.isFinite(+p + +b) || !(+p>0 && +b>0) || !/^[012]$/.test(i)) return null
  return {cards,pot:+p,bet:+b,order:+i}
}
function answers(q){
  const {pot,bet,order}=q
  const list = [
    {key:'short',label:pct(bet/(pot+bet))},
    {key:'right',label:pct(bet/(pot+2*bet))},
    {key:'ratio',label:pct(bet/pot)}
  ]
  return list.slice(order).concat(list.slice(0,order))
}
function legalSize(q,value){
  const n=Number(value)
  return /^\d+(?:\.\d{1,4})?$/.test(String(value)) && Number.isFinite(n) &&
    n>q.bet && n>=(q.min??2*q.bet) && n<=(q.max??95.5)
}
function canRaise(q){
  return q.max == null ? 2*q.bet <= 95.5 : q.max>q.bet && q.min!=null && q.min<=q.max
}
function createExample(hand,d){
  const frame=hand?.frames?.[d?.index], bet=d?.toCall
  const cards=[...(hand?.cards||[]),...(frame?.board||[])]
  if(!Number.isFinite(d?.pot) || !Number.isFinite(bet) || !(d.pot>bet && bet>0) ||
     d.street!=='turn' || !Number.isFinite(d.odds) || Math.abs(100*bet/(d.pot+bet)-d.odds)>.051) return null
  const q={cards,pot:num(d.pot-bet),bet,order:0}
  if(!unpack(pack(q)) || new Set(answers(q).map(x=>x.label)).size!==3) return null
  return {...q,min:d.minRaiseTo??null,max:d.maxRaiseTo??0}
}
// Reconstruct first answers from the saved question. Never trust a stored score.
function inPlan(r,handKey,index){
  return !!handKey&&r?.handKey===handKey&&(index==null||r.decisionIndex==null||r.decisionIndex===index)
}
function graded(records,handKey,phase,index){
  const seen=new Set(), result=[]
  const baseline=phase==='retest'?graded(records,handKey,'practice',index):[]
  if(phase==='retest'&&baseline.length!==SIZE)return []
  const last=baseline.at(-1)
  const start=last?last.recordIndex+1:0
  for (const r of records){
    const q=unpack(r?.qid)
    if(!q) continue
    const board=signature(q.cards)
    if(seen.has(board)) continue
    seen.add(board)
    if(!inPlan(r,handKey,index) || r.phase!==phase || r.hinted!==false || r.topic!=='odds' ||
      !answers(q).some(a=>a.key===r.choice) || typeof r.at!=='string'||!Number.isFinite(Date.parse(r.at))) continue
    const recordIndex=records.indexOf(r)
    if(recordIndex<start||last&&Date.parse(r.at)<Date.parse(last.at))continue
    result.push({...r,recordIndex,correct:r.choice==='right',number:result.length+1})
    if(result.length===SIZE) break
  }
  return result
}
function trainingSummary(records,handKey,index){
  const stats=phase=>{
    const rows=graded(records,handKey,phase,index)
    return {correct:rows.filter(r=>r.correct).length,total:rows.length,
      startedAt:rows[0]?.at??null,
      completedAt:rows.length===SIZE?rows.at(-1).at:null}
  }
  return {practice:stats('practice'),retest:stats('retest')}
}
// Reserve distinct boards even after a hint, a retry, or another plan.
function newQuestion(records,handKey,phase,example,index){
  const all=phase==='retest'?'retest':'practice'
  const used = new Set([signature(example.cards)])
  for(const r of records){
    const old=unpack(r?.qid)
    if(old) used.add(signature(old.cards))
  }
  const n=phase==='extra'?records.filter(r=>inPlan(r,handKey,index)&&r.phase==='extra').length%SIZE:graded(records,handKey,all,index).length
  if(n>=SIZE) return null
  const [raw,pot,bet]=templates[all][n]
  const ranks='23456789TJQKA', suits='cdhs'
  // Vary ranks by a bijection so the same paired ranks remain paired.
  // Keep the first occurrence of every approved template unchanged.
  for(let variation=0;variation<13*12;variation++){
    const cards=raw.match(/../g).map(([rank,suit])=>{
      const next=(ranks.indexOf(rank)*(1+Math.floor(variation/13))+variation)%13
      return ranks[next]+suits[(suits.indexOf(suit)+variation)%4]
    })
    if(new Set(cards).size===6 && !used.has(signature(cards))){
      return {cards,pot,bet,order:(n*2+(all==='retest'?0:1))%3}
    }
  }
  return null
}
function localDate(iso){
  const d=new Date(iso)
  if(!Number.isFinite(d.getTime()))return '时间待核'
  const parts=new Intl.DateTimeFormat('en-US',{timeZone:'Asia/Shanghai',month:'numeric',day:'numeric'}).formatToParts(d)
  return `${parts.find(p=>p.type==='month').value} 月 ${parts.find(p=>p.type==='day').value} 日`
}
function possibleHolding(q){
  // The BB cannot hold exposed cards or cards in the hero's hand.
  const [rank]=q.cards[2]
  const pair=['s','c','h','d'].map(s=>rank+s).filter(c=>!q.cards.includes(c))
  const other=['As','Kh','Qd','Jc','Td','9h','8s','7c','6d','5h','4d','3c','2s'].filter(c=>!q.cards.includes(c))
  return [[q.cards[2],other[1]],pair.length>=2?pair.slice(0,2):other.slice(0,2),[q.cards[0],other[2]]]
}
function grade(topic,q,choice,action,amount){
  if(topic==='read'){
    const opts=possibleHolding(q)
    if(!opts[choice]) throw new Error('请先选择一组底牌。')
    return opts[choice].every(c=>!q.cards.includes(c))
  }
  if(!Object.hasOwn(ACTIONS,action)) throw new Error('请先选择动作。')
  if(action==='raise' && !canRaise(q)) throw new Error('此处无法加注，请重新选择动作。')
  if(topic==='size'){
    if(!legalSize(q,amount)) throw new Error(`请填写合法的加到总额，范围 ${q.min??2*q.bet} 至 ${q.max??95.5} BB。`)
    return +amount===q.bet*3
  }
  if(topic==='action') return null
  if(!answers(q).some(x=>x.key===choice)) throw new Error('请选择一个权益比例。')
  return choice==='right'
}

const glyph={s:'♠',c:'♣',d:'♦',h:'♥'}
function mountTraining(root,ctx){
  const {hand,decision,go,esc:E,card}=ctx, records=[...ctx.records]
  const key=hand?.key, tag='#'+E(hand?.id??''), example=createExample(hand,decision)
  const leadStudy=ctx.leadStudy!==false
  const opponent=leadStudy?'大盲':'对手'
  const samples=()=>ctx.getSamples?.()??ctx.samples??[]
  const index=decision?.index
  let phase,topic,q,action='',choice='',hinted=false,immediate=false
  let current,review=[],reviewOrigin,view,reverse=false,filter=false,disposed=false,busy=false,returnTo
  const first=()=>graded(records,key,'practice',index), tests=()=>graded(records,key,'retest',index)
  const button=(id,text,cls='',attrs='')=>`<button type="button" class="tr-${cls||'link'}" data-tr="${id}" ${attrs}>${text}</button>`
  const row=(a,b)=>`<div class="tr-row">${a}${b}</div>`
  const chip=(text,cls='')=>`<span class="tr-chip ${cls}">${text}</span>`
  const panel=(html,cls='')=>`<section class="tr-panel ${cls}">${html}</section>`
  const title=(heading,sub)=>`<h1>${heading}</h1><p class="tr-note">${sub}</p>`
  const choiceBtn=(id,text,selected,cls='choice')=>button(id,text,cls,`aria-pressed="${selected}"`)
  function page(name,heading,back,more,body,cta){
    view=name
    const right=more?button(...more):'<span></span>'
    root.innerHTML=`<div class="tr-app tr-${name}">
      <header class="tr-head">${button(back,'←','back','aria-label="返回"')}<strong>${heading}</strong>${right}</header>
      <div class="tr-body">${body}<div class="tr-error" role="alert"></div>
      ${cta?`<div class="tr-bottom">${button(...cta,'primary')}</div>`:''}</div></div>`
    root.scrollTop=0
  }
  function warn(text){
    const el=root.querySelector('.tr-error')
    if(el){el.textContent=text;el.scrollIntoView?.({block:'nearest'})}
  }
  function plan(){
    const s=samples()[0], f=first(), t=tests(), more=Math.max(0,(s?.total??0)-(s?.includesOrigin===false?0:1))
    const start=ctx.sample?'2026-12-09T12:00:00+08:00':f[0]?.at??Date.now()
    const upcoming=new Date(new Date(start).getTime()+86400000)
    const label=t.length===SIZE?'查看复测结果':t.length?'继续独立复测':f.length===SIZE?'查看专项成绩':f.length?`继续第 ${f.length+1} 题`:`从 ${tag} 示范开始`
    const extra=[['read','按牌面与行动缩小范围'],['action','先选弃、跟、加再听讲解'],['size','区分加到与再加']]
    page('plan','我的私教计划',leadStudy?'weak':'replay',['replay','原手'],
      title(leadStudy?'转牌面对领打':'转牌跟注门槛',`${localDate(start)} · 来自 ${tag}${more?` 和 ${more} 次历史机会`:''}`)+
      panel(row('<b>本次目标</b>',chip('计算训练'))+`<p>先算跟注后可争夺的底池，再算盈亏平衡权益。</p><hr>`+
        row('<span>练习</span>',`<b>示范 1 手 + 独立 ${f.length?f.length+'/':''}10 题</b>`)+
        row(`<span>${t.length?'复测':localDate(upcoming)}</span>`,`<b class="tr-blue">同类新题 ${t.length?t.length+'/':''}10 道</b>`))+
      row('<h2>其他专项</h2>',button('settings','练习设置'))+
      extra.map(([id,sub])=>button(id,`<b>${TOPICS[id]}</b><span>${sub}</span><i>→</i>`,'extra')).join(''),
      [t.length?'retest':f.length===SIZE?'score':f.length?'practice':'demo',label])
  }
  function begin(nextPhase,nextTopic='odds',retry=null){
    phase=nextPhase;topic=nextTopic;action=topic==='size'?'raise':'';choice='';hinted=immediate && !['review','retest'].includes(phase)
    q=retry?unpack(retry.qid):phase==='demo'?example:newQuestion(records,key,phase,example,index)
    if(!q){
      if(phase==='retest' && tests().length===SIZE) return result()
      if(phase==='practice' && first().length===SIZE) return score()
      return page('empty','私教专项','plan',null,title('当前没有可用新题','请返回计划查看本次成绩。'),['plan','返回计划'])
    }
    if(hinted&&phase!=='demo')return expose()
    question()
  }
  function hint(){
    return {odds:'先把双方的投入都加到底池，再用跟注额除以跟注后总池。',read:'排除已在自己手里或公共牌上出现的牌。',size:'“加到”包含跟注部分。把跟注额加上两倍跟注额。',action:'弃牌无需追加筹码。跟注先算门槛，加注需考虑对手反应。'}[topic]
  }
  function board(){
    const pile=(cards,label)=>`<div><b>${label}</b><div>${cards.map(c=>card(c)).join('')}</div></div>`
    return `<div class="tr-board">${pile(q.cards.slice(0,2),leadStudy?'我 · 按钮位':phase==='demo'?'我 · '+E(hand.position||'位置未知'):'我的手牌')}${pile(q.cards.slice(2),'公共牌 · 转牌')}</div>`
  }

  function options(opts){
    return `<div class="tr-options">${opts.map(({key,label},i)=>choiceBtn(`choice-${key}`,`<i>${'ABC'[i]}</i><b>${label}</b><small>${choice===key?'已选':''}</small>`,choice===key)).join('')}</div>`
  }
  function question(){
    const blind=phase==='retest', demo=phase==='demo',n=blind?tests().length+1:first().length+1
    const back=blind?'score':phase==='review'?reviewOrigin:'plan'
    const mode=demo?'示范 · 不计分':phase==='review'?'重练 · 不计分':phase==='extra'?'专项练习':`第 ${n} / 10 题`
    const name=blind?'新牌面 · 跟注门槛':topic==='odds'?'先选动作，再算门槛':TOPICS[topic]
    let body=blind?`<div class="tr-steps">${Array.from({length:SIZE},(_,i)=>`<i class="${i<n?'on':''}"></i>`).join('')}</div>`:''
    body+=row(`<h2>${name}</h2>`,blind?`<b class="tr-muted">${mode}</b>`:chip(hinted?'已提示 · 不计分':mode))+board()
    if(blind) body+=`${leadStudy?'<p class="tr-muted">按钮位对大盲 · 翻牌持续下注被跟</p>':''}<h2>转牌底池 ${q.pot} BB，${opponent}下注 ${q.bet} BB。</h2><h2>如果跟注，最低需要多少权益？</h2><p class="tr-note">无抽水，之后不再投入。全组交卷后显示解析。</p>`
    else{
      const questionPot=demo&&!leadStudy?`当前底池 ${num(q.pot+q.bet)} BB，需跟 ${q.bet} BB。`:`${opponent}向 ${q.pot} BB 的底池下注 ${q.bet} BB。`
      body+=`<p>${demo?tag+' · ':''}${questionPot}</p>`
      if(['action','odds'].includes(topic)) body+=`<div class="tr-actions">${Object.entries(ACTIONS).filter(([id])=>id!=='raise'||canRaise(q)).map(([id,label])=>choiceBtn('act-'+id,label+(id==='call'?' '+q.bet:''),action===id,'action')).join('')}</div>`
      if(topic==='odds')body+=`<h2>若跟注，至少需要多少权益？</h2><p class="tr-note">无抽水，之后不再投入。只核对计算方法。</p>`
      if(topic==='read')body+=`<h2>${opponent}下注，哪组底牌仍有可能？</h2><p class="tr-note">只排除与已知牌冲突的组合，不猜测对手范围。</p>`
      if(topic==='action')body+=`<h2>你会如何应对转牌下注？</h2><p class="tr-note">缺少对手范围，只比较备选动作，不评策略优劣。</p>`
      if(topic==='size')body+=`<h2>若跟注后再加 ${2*q.bet} BB，要加到多少？</h2><p>双方街初各有 95.5 BB，尚未投入其他筹码。</p><label>加到总额（BB）<input type="text" inputmode="decimal" maxlength="10" class="tr-input" placeholder="输入总额"></label>`
      if(hinted)body+=panel(hint(),'tr-soft')
    }
    if(topic==='odds')body+=options(answers(q))
    if(topic==='read')body+=options(possibleHolding(q).map((pair,i)=>({key:String(i),label:pair.map(c=>c[0]+glyph[c[1]]).join('　')})))
    page('question',blind?'独立复测':'私教专项',back,blind?['score','退出']:phase==='review'?['replay','原手回放']:['settings','练习模式'],body,
      ['submit',blind?n===SIZE?'交卷并查看复测报告':'提交并继续':'提交并看解析'])
  }
  function settings(){
    const from=view==='question'
    const extras=records.filter(r=>inPlan(r,key,index))
    returnTo=from?'return':'plan'
    page('settings','练习设置',returnTo,['weak','对应样本'],title('练习模式','独立首答计分。即时提示限练习使用，复测不提供提示。')+
      button('independent','独立作答 · 提交后解析','extra')+button('assist','即时提示 · 本题不计分','extra')+
      panel(row('<span>已提示</span>',`<b>${extras.filter(r=>r.hinted && r.phase!=='hint').length} 题</b>`)+row('<span>重练</span>',`<b>${extras.filter(r=>r.phase==='review').length} 次</b>`)+row('<span>仅讲解</span>',`<b>${extras.filter(r=>r.topic==='action').length} 题</b>`))+
      '<p class="tr-note">已看提示的题不会恢复计分。若选择独立作答，从下一道新题生效。</p>',null)
  }
  async function save(record){
    record.decisionIndex=index
    const saved=await ctx.save(record)
    const effective=saved?.id===record.id?saved:record
    if(!disposed && !records.some(r=>r.id===record.id)) records.push(effective)
  }
  async function submit(){
    const amount=root.querySelector('.tr-input')?.value
    const correct=grade(topic,q,choice,phase==='retest'?'call':action,amount)
    current={id:crypto.randomUUID(),handKey:key,phase,topic,qid:pack(q),choice,action,hinted,correct,at:new Date().toISOString()}
    if(topic==='size')current.amount=Number(amount)
    await save(current)
    if(disposed)return
    if(phase==='retest')return tests().length===SIZE?result():begin('retest')
    feedback()
  }
  function feedback(){
    const r=current, right=r.correct, demo=phase==='demo', retry=phase==='review'
    const prefix=demo?'示范题':retry?'重练':r.hinted?'提示题':phase==='extra'?TOPICS[topic]:`第 ${first().length} 题`
    let body=chip(prefix+(right===null?' · 只讲解':right?' · 正确':'订正'),right?'tr-good':'tr-warn')
    let cta=['more','换一道同类题']
    if(topic==='odds'){
      const chosen=answers(q).find(a=>a.key===r.choice).label
      const {pot:p,bet:b}=q,answer=pct(b/(p+2*b)),short=r.choice==='short'
      body+=title(right?'跟注门槛算对了':short?'分母漏了自己的跟注':'下注比例和跟注门槛不同',`${demo?tag:'变式题'} 转牌 · 你选了${ACTIONS[r.action]}，动作不评分`)
      body+=panel(row('<span>你的答案</span>',`<strong class="${right?'tr-green':'tr-amber'}">${chosen}</strong>`)+
        `<p class="tr-note">${right?'分母包含双方投入。':short?`${b} ÷ ${num(p+b)} 只算到了对手下注后。`:`${b} ÷ ${p} 计算的是下注占原池的比例。`}</p><hr>`+
        row('<b class="tr-green">正确门槛</b>',`<strong class="tr-green">${answer}</strong>`)+
        `<b>${b} ÷ (${p} + ${b} + ${b}) ≈ ${answer}</b>
        <div class="tr-parts"><span>原池 ${p}</span><span>对手 ${b}</span><span>我跟 ${b}</span></div>`)
      if(demo)body+=`<h2>下一步，换个牌面自己算</h2><p>完成 10 道同类题后，再用新题复测。<br>只计独立首答，这手演示不计入成绩。</p>`
      if(retry){
        const old=review.shift()
        body+=`<p>原第 ${old.number} 题首答 ${answers(q).find(a=>a.key===old.choice).label}。重练不更改首次成绩。</p>`
        cta=review.length?['retry','重练下一题']:[reviewOrigin,'返回成绩与样本']
      }else cta=first().length===SIZE?['score','查看专项成绩']:['practice',demo?'开始 10 题专项练习':hinted?'换新题独立作答':'继续下一题']
      body+=panel('◎　先算跟注后的总池，再用跟注额除以它。','tr-soft')
    }else{
      const read=topic==='read',size=topic==='size'
      const picked=read?possibleHolding(q)[r.choice].join(' '):size?`加到 ${r.amount} BB`:ACTIONS[r.action]
      body+=title('你选择了'+picked,'练习变式 · 不计入跟注门槛成绩')+board()
      const detail=read?`排除手牌和公共牌，${possibleHolding(q)[1].join(' ')} 仍可出现。仅凭领打无法判断实际底牌。`:
        size?`跟注 ${q.bet} 后再增加 ${q.bet*2}，加到总额是 ${3*q.bet} BB。按本题筹码条件可加到 ${2*q.bet} 至 95.5 BB。`:
        `弃牌不再投入。跟注需支付 ${q.bet} BB，假设无后续投入、无抽水，门槛为 ${pct(q.bet/(q.pot+2*q.bet))}。加注到至少 ${2*q.bet} BB 后可能面对再加注。缺少范围依据，不能判定最优动作。`
      body+=panel(detail)+button('plan','返回私教计划')
    }
    page('feedback','作答解析',retry?reviewOrigin:'plan',['replay','原手回放'],body,cta)
  }

  function score(){
    const f=first(), wrong=f.filter(r=>!r.correct),short=wrong.filter(r=>r.choice==='short')
    if(!f.length)return plan()
    const right=f.length-wrong.length, item=wrong[0]||f[0], {pot,bet}=unpack(item.qid), total=num(pot+bet*2)
    const nums=rs=>rs.map(r=>r.number).join('、')
    const misses=wrong.filter(r=>r.choice==='ratio')
    const summary=wrong.length?`${wrong.length} 道错题里，${short.length} 道漏算自己的跟注`:'首答全部正确'
    page('score','专项成绩','plan',['discovery','私教发现'],title('跟注门槛算对了几次？',`${ctx.sample?'12 月 9 日':localDate(f.at(-1).at)} · ${f.length} 道独立题 · 不含 ${tag}`)+
      panel(row('<b>首答正确</b>',button('errors',wrong.length?'错题 '+nums(wrong):'查看首答','mistakes'))+
        row(`<strong>${right} / ${f.length}</strong>`,`<b>${Math.round(100*right/f.length)}%</b>`)+
        `<div class="tr-marks">${f.map(r=>`<i class="${r.correct?'tr-good':'tr-warn'}" aria-label="第${r.number}题${r.correct?'正确':'错误'}">${r.number}</i>`).join('')}</div>`)+
      `<h2>${summary}</h2><p class="tr-note">${short.length?`第 ${nums(short)} 题用了跟注前底池做分母。`:''}${misses.length?`第 ${nums(misses)} 题算成了下注比例。`:''}</p>`+
      panel(row(`<b>第 ${item.number} 题 · 计算示例</b>`,button('original','重看原题'))+
        row(`<span>底池 ${pot}，对手下注 ${bet}</span>`,`<b>跟后 ${total} BB</b>`)+
        row('<span>跟注门槛</span>',`<b class="tr-green">${bet} ÷ ${total} ≈ ${pct(bet/total)}</b>`)),
      f.length<SIZE?['practice','继续独立练习']:['retest',tests().length===SIZE?'查看复测结果':tests().length?'继续独立复测':'用 10 道新题复测'])
  }
  function discovery(){
    const f=first(), wrong=f.filter(r=>!r.correct), short=wrong.filter(r=>r.choice==='short')
    const count=short.length||wrong.length
    const advice=short.length?'跟注时漏算自己的筹码':wrong.length?'区分下注比例和跟注门槛':f.length?'继续用新题检验':'先练跟注门槛'
    const list=samples().map((s,i)=>({...s,i})).sort((a,b)=>reverse?a.total-b.total:b.total-a.total)
    page('discovery','私教发现','score',['filter',filter?'全部':'筛选'],
      title('这周先练什么？',`${ctx.sample?'12 月 9 日':localDate(f.at(-1)?.at??Date.now())} / 实战与练习分开看`)+
      panel(chip('优先练习')+`<h2>${advice}</h2><p>${f.length?`${f.length} 道题错了 ${wrong.length} 道，${short.length} 道漏算了自己的跟注。`:'还没有独立首答。'}${count?`建议先重做这 ${count} 道题。`:''}</p>`+
        row(count?button('priority',`回看 ${count} 道错题`,'primary'):button('plan','查看私教计划','primary'),f.length?button('score','查看首次成绩'):''),'tr-soft')+
      row('<h2>实战中待观察的情况</h2>',button('sort',reverse?'按机会升序':'按机会数排序'))+
      panel(list.filter(s=>!filter||s.i===0).map(s=>button(`sample-${s.i}`,`<span><b>${E(s.label)}</b><small>${E(s.action)} ${E(s.hits)} / ${E(s.total)} 次</small></span>${chip('待观察','tr-warn')}<i>→</i>`,'sample')).join('')||'暂无同类样本')+
      '<p class="tr-note">实战样本小，暂不按输赢给动作打分。</p>',null)
  }
  function result(){
    const {practice:p,retest:t}=trainingSummary(records,key,index)
    if(!t.completedAt||!p.completedAt)return score()
    if(ctx.sample){p.completedAt='2026-12-09T12:00:00+08:00';t.completedAt='2026-12-10T12:00:00+08:00'}
    const diff=(t.correct-p.correct)*10
    const bar=s=>row(`<span>${localDate(s.completedAt)}</span>`,`<progress value="${s.correct}" max="10"></progress><b>${s.correct}/10 · ${10*s.correct}%</b>`)
    const after=Number(ctx.getAfterCount?.()??ctx.afterCount)||0
    page('result','复测结果','score',['errors','错题'],title(`10 道新题，算对 ${t.correct} 道`,`${localDate(t.completedAt)} · 首次独立复测 · 同类新题`)+
      panel(row('<b>跟注门槛</b>',chip(diff?`${diff>0?'提高':'下降'} ${Math.abs(diff)} 个百分点`:'持平',diff<0?'tr-warn':'tr-good'))+
        bar(p)+bar(t)+'<p class="tr-note">练习与复测各 10 题，不含提示和重练。</p>')+
      '<h2>实战也改善了吗？</h2>'+panel(`<h2>${after?`${after} 次新机会 · 待验证`:'暂无可比机会'}</h2><p>导入复测后打完的牌。按同一位置、筹码深度、行动和下注比例筛选。</p><p class="tr-note">实战跟注率只反映行为，不代表对错。</p>`,'tr-soft'),
      after?['progress','查看实战样本']:['import','导入下一场牌谱'])
  }
  function evidence(id){
    reviewOrigin=view
    const all=view==='result'?tests():first(), wrong=all.filter(r=>!r.correct), short=wrong.filter(r=>r.choice==='short')
    review=id==='priority'&&short.length?short:wrong.length?wrong:all
    if(id==='original')review=review.slice(0,1)
    page('history','首次作答',reviewOrigin,['weak','对应样本'],title(wrong.length?'错题回看':'作答记录','重练单独保存，保留独立首答。')+
      review.map(r=>{
        const old=unpack(r.qid), ans=answers(old).find(a=>a.key===r.choice)
        return panel(row(`<b>第 ${r.number} 题</b>`,chip('首答 '+ans.label,r.correct?'tr-good':'tr-warn'))+
          `<p>${old.cards.map(c=>c[0]+glyph[c[1]]).join(' ')}<br>原池 ${old.pot} BB，${opponent}下注 ${old.bet} BB。</p>
          <b>门槛 ${old.bet} ÷ ${num(old.pot+old.bet*2)} ≈ ${pct(old.bet/(old.pot+old.bet*2))}</b>`)
      }).join(''),['retry','开始重练'])
  }

  async function expose(){
    await save({id:crypto.randomUUID(),handKey:key,phase:'hint',topic,qid:pack(q),hinted:true,choice:'',action:'',correct:null,at:new Date().toISOString()})
    if(disposed)return
    hinted=true
    question()
  }
  async function route(id){
    if(id.startsWith('act-')||id.startsWith('choice-')){
      const [kind,val]=id.split('-')
      if(kind==='act')action=val
      else choice=val
      for(const btn of root.querySelectorAll(`[data-tr^="${kind}-"]`)){
        const on=btn.dataset.tr===id
        btn.setAttribute('aria-pressed',String(on))
        if(kind==='choice')btn.querySelector('small').textContent=on?'已选':''
      }
      root.querySelector('.tr-error').textContent=''
      return
    }
    if(id.startsWith('sample-'))return go('weak',samples()[Number(id.slice(7))])
    if(['replay','weak','import','library','progress'].includes(id))return go(id)
    if(['read','size','action'].includes(id))return begin('extra',id)
    if(['original','priority','errors'].includes(id))return evidence(id)
    switch(id){
      case 'settings':return settings()
      case 'return':return question()
      case 'assist':
      case 'independent':
        immediate=id==='assist'
        if(returnTo==='plan'){plan();warn(immediate?'即时提示已启用，提示题不计分。':'已切换为独立作答。');return}
        if(immediate&&!hinted)return expose()
        return question()
      case 'submit':return submit()
      case 'more':return begin('extra',topic)
      case 'retry':return begin('review','odds',review[0])
      case 'demo':return begin('demo')
      case 'practice':if(view!=='plan')immediate=false;return begin('practice')
      case 'score':return score()
      case 'discovery':return discovery()
      case 'sort':reverse=!reverse;return discovery()
      case 'filter':filter=!filter;return discovery()
      case 'retest':return first().length===SIZE?begin('retest'):score()
      case 'result':return result()
      default:return plan()
    }
  }
  async function onClick(e){
    const id=e.target.closest('[data-tr]')?.dataset.tr
    if(!id||disposed||busy)return
    busy=true
    try{await route(id)}catch(err){if(!disposed)warn(err.message||'保存失败，请重试。')}
    finally{busy=false}
  }
  root.addEventListener('click',onClick)
  if(!example)page('empty','我的私教计划','weak',null,title('暂缺可用的转牌决策','请从已结束的牌局选择底池、手牌与跟注金额完整的转牌节点。'),['library','返回牌局库'])
  else route(['plan','practice','score','discovery','result','retest'].includes(ctx.screen)?ctx.screen:'plan')
  return ()=>{disposed=true;root.removeEventListener('click',onClick)}

}
export { mountTraining, trainingSummary, grade, answers, newQuestion, createExample, pack, unpack, graded, signature, legalSize, possibleHolding }
