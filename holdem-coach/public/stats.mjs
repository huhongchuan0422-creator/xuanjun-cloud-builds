export const streets={preflop:'翻前',flop:'翻牌',turn:'转牌',river:'河牌',showdown:'摊牌'}
export const moves={board:'发公共牌',settle:'结算',muck:'盖牌',call:'跟注',bet:'下注',raise:'加注',fold:'弃牌',check:'过牌',allin:'全下',deal:'发牌',show:'亮牌',collect:'收池',return:'退回',post:'投入盲注'}
export const pct=(a,n)=>n?(100*a/n).toFixed(1)+'%':'暂无可比机会'
export const amount=n=>n==null||!Number.isFinite(+n)?'—':String(+Number(n).toFixed(3))
// Keep undated opportunities available for exploration, but never assign a
// missing date to either timed comparison window. Count unique decisions only.
export function candidates(hands){
 const list=[],seen=new Set()
 for(const h of hands){
  if(!h||h.completed===false||h.issues?.length||!Number.isFinite(h.startEffective)||
    h.startEffective<90||h.startEffective>110||h.mode!=='cash'||h.players?.length!==6||h.variant!=='NT')continue
  for(const d of h.decisions??[]){
   if(!d?.isLead||!['call','fold','raise'].includes(d.action))continue
   // betPct is rounded for display. Use the original bet and pre-action pot
   // when available. Historical rows may have only a recorded percentage.
   if(d.toCall!=null||d.pot!=null){
    const before=d.pot-d.toCall
    if(!Number.isFinite(d.pot)||betBand(d.toCall,before)!=='50%–75% 底池')continue
   }else if(!Number.isFinite(d.betPct)||d.betPct<50||d.betPct>75)continue
   const identity=h.key&&Number.isInteger(d.index)?JSON.stringify([h.key,d.index]):d
   if(seen.has(identity))continue
   seen.add(identity);list.push({h,d})
  }
 }
 return list
}
export const measure=list=>({list,n:list.length,hits:list.filter(x=>x.d.action==='call').length})
function offset(date,days){const d=new Date(date+'T12:00:00Z');d.setUTCDate(d.getUTCDate()+days);return d.toISOString().slice(0,10)}
const validDay=date=>typeof date==='string'&&/^\d{4}-\d{2}-\d{2}$/.test(date)&&
 Number.isFinite(Date.parse(date+'T12:00:00Z'))&&offset(date,0)===date
export function compare(hands,train,test,opportunities){
 if(!validDay(train))return {before:measure([]),after:measure([])}
 const list=opportunities?.filter(({h})=>validDay(h?.date))??candidates(hands.filter(h=>validDay(h?.date)))
 const window=(from,to)=>({...measure(list.filter(({h})=>h.date>=from&&h.date<=to)),from,to})
 return {before:window(offset(train,-8),offset(train,-1)),after:validDay(test)&&test>=train?window(offset(test,1),offset(test,8)):measure([])}
}

// The two opportunities below share a single-raised pot and exactly two
// players at the flop. Neither the hero's eventual response nor the outcome
// is used to decide if the opportunity belongs in the denominator.
function depthBand(depth){
 if(!Number.isFinite(depth)||depth<=0)return null
 if(depth>=90&&depth<=110)return '90–110 BB'
 if(depth>110&&depth<120)return '>110 且 <120 BB'
 const start=Math.floor(depth/20)*20
 return start+' 至 <'+(start===80?90:start+20)+' BB'
}
function betBand(bet,before){
 if(!Number.isFinite(bet)||!Number.isFinite(before)||!(bet>0&&before>0))return null
 if(bet*2+1e-9<before)return '<50% 底池'
 if(bet*4-1e-9<=before*3)return '50%–75% 底池'
 if(bet<=before)return '>75% 至 100% 底池'
 return '>100% 底池'
}
function turnCallContext(h,d){
 if(h?.completed!==true||h.issues?.length||h.variant!=='NT'||!['cash','tournament'].includes(h.mode)||
    d?.street!=='turn'||!['fold','call','raise'].includes(d.action)||!Number.isFinite(d.odds)||!reviewNode(h,d))return null
 const frame=h.frames[d.index]
 const live=frame.players.filter(p=>!p.folded)
 const other=live.find(p=>p.seat===d.opponent)
 const me=live.find(p=>p.seat===h.heroSeat)
 const price=betBand(d.toCall,d.pot-d.toCall),depth=depthBand(d.effective)
 if(live.length!==2||!other?.position||!me?.position||other===me||frame.action!=='bet'||frame.actor!==other.seat||
    !Number.isFinite(frame.amount)||!Number.isFinite(d.eligible)||Math.abs(frame.amount-d.toCall)>1e-8||
    Math.abs(d.eligible-d.pot)>1e-8||!price||!depth)return null
 const positions=new Map(frame.players.map(p=>[p.seat,p.position]))
 const line=h.frames.slice(0,d.index+1).filter(f=>['call','raise','bet','check'].includes(f.action))
  .map(f=>[f.street,positions.get(f.actor),f.action])
 return JSON.stringify([h.mode,frame.players.length,me.position,other.position,depth,price,other.stack===0,line])
}
export function sameTurnCalls(hands,origin,decision){
 const context=turnCallContext(origin,decision)
 if(!context)return null
 const seen=new Set(),matches=[]
 for(const h of hands)for(const d of h.decisions??[]){
  if(!h.key||turnCallContext(h,d)!==context)continue
  const id=JSON.stringify([h.key,d.index])
  if(!seen.has(id)){seen.add(id);matches.push({h,d})}
 }
 return matches
}
function spotContext(h){
 if(h?.completed!==true||h.issues?.length||h.variant!=='NT'||!['cash','tournament'].includes(h.mode)||
    typeof h.key!=='string'||!h.key||!Number.isSafeInteger(h.heroSeat)||
    !Array.isArray(h.decisions)||!Array.isArray(h.frames))return null
 const start=h.frames[0]?.players
 if(!Array.isArray(start)||start.length<2||start.length>10)return null
 const me=start.find(p=>p?.seat===h.heroSeat),bb=start.find(p=>p?.position==='BB')
 if(!me||!bb||me.position!==h.position||!/^(?:BTN|CO|HJ|UTG(?:\+[1-9])?)$/.test(h.position))return null
 const n=h.frames.findIndex(f=>f?.street==='flop')
 if(n<1||h.frames[n].action!=='board')return null
 const actions=h.frames.slice(1,n).filter(f=>f?.action!=='fold')
 if(actions.length!==2||actions[0]?.actor!==me.seat||actions[0]?.action!=='raise'||
    actions[1]?.actor!==bb.seat||actions[1]?.action!=='call')return null
 const flop=h.frames[n+1]
 if(flop?.actor!==bb.seat||flop.street!=='flop'||flop.action!=='check'||flop.next!==h.heroSeat||
    !Array.isArray(flop.players)||flop.players.filter(p=>p&&!p.folded).length!==2)return null
 // h.startEffective may refer to an unrelated deep stack which folded preflop.
 if(!Number.isFinite(h.startEffective)||h.startEffective<=0||![me.stack,me.total,bb.stack,bb.total].every(v=>Number.isFinite(v)&&v>=0))return null
 const depth=depthBand(Math.min(me.stack+me.total,bb.stack+bb.total))
 return depth?{flopIndex:n+1,seat:bb.seat,players:start.length,position:me.position,depth}:null
}
function spotAt(h,d,c){
 if(!reviewNode(h,d)||d.opponent!==c.seat)return null
 if(d.index===c.flopIndex&&d.street==='flop'&&d.toCall===0&&['bet','check'].includes(d.action)){
  return {kind:'flop-cbet',label:'翻牌持续下注',action:'bet',facing:'大盲过牌',counts:{bet:0,check:0}}
 }
 if(d.index!==c.flopIndex+4||d.street!=='turn'||!['call','fold','raise'].includes(d.action)||d.toCall<=0)return null
 const [bet,call,turn,lead]=h.frames.slice(c.flopIndex+1,d.index+1)
 if(bet?.actor!==h.heroSeat||bet.action!=='bet'||bet.street!=='flop'||
    call?.actor!==c.seat||call.action!=='call'||call.street!=='flop'||
    turn?.street!=='turn'||turn.action!=='board'||lead.actor!==c.seat||lead.action!=='bet')return null
 const band=betBand(lead.amount,turn.pot)
 const villain=lead.players?.find?.(p=>p?.seat===c.seat)
 const hero=lead.players?.find?.(p=>p?.seat===h.heroSeat)
 if(!band||!hero||!villain||!(hero.stack>0)||!Number.isFinite(villain.stack)||
    Math.abs(d.toCall-Math.min(lead.amount,hero.stack))>1e-8||
    Math.abs(turn.pot+lead.amount-d.pot)>1e-8)return null
 const allIn=villain.stack===0?' · 对手全下':d.toCall===hero.stack?' · 跟注需全下':''
 return {kind:'turn-lead',label:'转牌面对领打',action:'call',facing:'大盲先下 '+band+allIn,counts:{fold:0,call:0,raise:0}}
}

// Pass only the authenticated user's selected hands. Optional batch filtering
// is applied before grouping. All h/d references are local replay pointers.
export function recurringSpots(hands,batch){
 if(!Array.isArray(hands)||batch!==undefined&&(typeof batch!=='string'||!batch.trim()))return []
 const groups=new Map(),seen=new Set()
 for(const h of hands){
  if(batch&&h?.batch!==batch&&!(Array.isArray(h?.batches)&&h.batches.some(x=>x?.batch===batch)))continue
  const c=spotContext(h)
  if(!c)continue
  for(const d of h.decisions){
   const spot=spotAt(h,d,c)
   if(!spot)continue
   const key=JSON.stringify([h.key,d.index])
   if(seen.has(key))continue
   seen.add(key)
   const {players,position,depth}=c
   const id=JSON.stringify([spot.kind,h.mode,d.street,players,position,'BB',depth,spot.facing])
   if(!groups.has(id))groups.set(id,{...spot,id,mode:h.mode,street:d.street,players,position,
    opponent:'BB',depth,list:[],total:0,hits:0,from:null,to:null,undated:0,status:'待观察'})
   const group=groups.get(id)
   group.list.push({h,d})
   group.total++
   group.counts[d.action]++
   if(d.action===spot.action)group.hits++
   if(!validDay(h.date))group.undated++
   else{
    if(!group.from||h.date<group.from)group.from=h.date
    if(!group.to||h.date>group.to)group.to=h.date
   }
  }
 }
 for(const g of groups.values()){
  g.actionKey=g.action
  g.action=moves[g.actionKey]
  g.reason=g.total===1?'仅 1 次机会，尚无重复样本。':'共 '+g.total+' 次同类机会。未匹配策略基准，仅统计行动频率。'
 }
 return [...groups.values()].sort((a,b)=>b.total-a.total||a.id.localeCompare(b.id))
}

export function spotDraft(spot){
 if(!spot||!Number.isSafeInteger(spot.total)||spot.total<2||spot.total>999999)return ''
 const flop=spot.kind==='flop-cbet'
 if(!flop&&spot.kind!=='turn-lead')return ''
 const actions=flop?['bet','check']:['fold','call','raise']
 const counts=actions.map(key=>spot.counts?.[key])
 if(counts.some(n=>!Number.isSafeInteger(n)||n<0)||counts.reduce((sum,n)=>sum+n,0)!==spot.total)return ''
 if(!/^(BTN|CO|HJ|UTG(?:\+[1-9])?)$/.test(spot.position)||!['cash','tournament'].includes(spot.mode))return ''
 if(!Number.isInteger(spot.players)||spot.players<2||spot.players>10||
   !/^(?:90–110|>110 且 <120|\d{1,6} 至 <\d{1,6}) BB$/.test(spot.depth))return ''
 const facing=flop?'大盲过牌':spot.facing
 if(!flop&&!/^大盲先下 (?:<50%|50%–75%|>75% 至 100%|>100%) 底池(?: · (?:对手全下|跟注需全下))?$/.test(facing))return ''
 return ['赛后重复局面 · NLH',`${spot.mode==='cash'?'现金局':'锦标赛'} · ${spot.position} 对 BB · ${flop?'翻牌持续下注':'转牌面对领打'}`,
  `${spot.players} 人桌 · 有效 ${spot.depth} · ${facing}`,
  `同类机会 ${spot.total} 次 · `+actions.map((key,i)=>moves[key]+' '+counts[i]).join(' / '),
  '无已匹配策略基准。用80字以内说明样本能支持的行动倾向、不能判定的错误，以及应回查的决策因素。'].join('\n')
}

export function matchesDecisionFilter(h,d,q){
 return (!q.street||q.street===d.street)&&(!q.action||d.action===q.action)&&
  (!q.vs||h.players.some(p=>p.seat===d.opponent&&p.position===q.vs))
}

export function filterHands(hands,q){
 const matchesDate=date=>{
  if(q.date&&date!==q.date)return false
  if(!q.dateFrom&&!q.dateTo)return true
  return /^\d{4}-\d{2}-\d{2}$/.test(date)&&(!q.dateFrom||date>=q.dateFrom)&&(!q.dateTo||date<=q.dateTo)
 }
 return hands.filter(h=>
  (!q.batch||h.batch===q.batch||h.batches?.some(b=>b.batch===q.batch))&&
  (!q.position||h.position===q.position)&&matchesDate(h.date)&&(!q.mode||q.mode===h.mode)&&
  (!q.depth||h.startEffective>=+q.depth)&&(!q.fav||h.favorite)&&
  (!q.search||[h.id,h.file,h.note,h.tags,h.table,h.cards.join('')].join(' ').toLowerCase().includes(q.search.toLowerCase()))&&
  (!(q.street||q.action||q.vs)||h.decisions.some(d=>matchesDecisionFilter(h,d,q))))
}

// Post-session review only. The returned h/d references are for LOCAL navigation;
// a hand key can contain raw PHH. Never serialize queue entries into an AI prompt.
function reviewNode(h,d){
 if(!Number.isSafeInteger(d?.index)||d.index<0||
    !['preflop','flop','turn','river'].includes(d.street)||
    ![d.amount,d.pot,d.toCall].every(n=>Number.isFinite(n)&&n>=0))return false
 const before=h.frames[d.index],played=h.frames[d.index+1]
 // An index points to the pause BEFORE the observed action. Check alignment of
 // that record, but never consult the outcome, final pot or later exposed cards.
 if(before?.next!==h.heroSeat||before.street!==d.street||before.pot!==d.pot||
    played?.actor!==h.heroSeat||played.street!==d.street||
    played.action!==d.action||played.amount!==d.amount)return false
 switch(d.action){
  case 'call':return d.amount>0&&d.amount===d.toCall
  case 'fold':return d.amount===0
  case 'check':return d.amount===0&&d.toCall===0
  case 'bet':return d.amount>0&&d.toCall===0
  case 'raise':return d.amount>d.toCall
  default:return false
 }
}

function reviewReason(d){
 const bb=value=>String(+value.toFixed(9))+' BB'
 const label=streets[d.street]+(d.street==='turn'&&d.isLead&&d.toCall>0?'面对领打':'')
 const action=d.action==='fold'&&d.toCall>0?'需跟 '+bb(d.toCall)+'，实际弃牌':
  d.action==='raise'?'加注，本次追加 '+bb(d.amount):
  moves[d.action]+(d.amount?' '+bb(d.amount):'')
 return label+' · '+action+' · 行动前底池 '+bb(d.pot)
}

function reviewDecision(h){
 const indexes=new Set()
 let best
 for(const d of h.decisions){
  if(!reviewNode(h,d)||indexes.has(d.index))continue
  indexes.add(d.index)
  const amountBB=Math.max(d.amount,d.toCall)
  if(!best||amountBB>best.amountBB||
     (amountBB===best.amountBB&&(d.pot>best.potBB||d.pot===best.potBB&&d.index<best.d.index))){
   best={h,d,amountBB,potBB:d.pot}
  }
 }
 return best&&{...best,opportunities:indexes.size}
}

// Attribute each hand to its primary import batch once. Reimports may also
// reference the same hand, but must never multiply its count or result.
export function reviewReport(hands,groupBy='batch'){
 if(!Array.isArray(hands)||!['batch','position'].includes(groupBy))return []
 const rows=new Map(),seen=new Set()
 for(const h of hands){
  if(h?.completed!==true||h.issues?.length||h.variant!=='NT'||typeof h.key!=='string'||!h.key||seen.has(h.key))continue
  seen.add(h.key)
  const batch=typeof h.batch==='string'&&h.batch?h.batch:h.batches?.[0]?.batch
  const position=typeof h.position==='string'&&h.position?h.position:null
  const key=(groupBy==='batch'?batch:position)??''
  const label=groupBy==='batch'?(h.file||h.batches?.[0]?.file||'未标记场次'):(position||'未知位置')
  if(!rows.has(key))rows.set(key,{key,label,n:0,net:null,netN:0,list:[]})
  const row=rows.get(key)
  row.n++
  if(Number.isFinite(h.net)){row.net=(row.net??0)+h.net;row.netN++}
  const best=Array.isArray(h.frames)&&Array.isArray(h.decisions)?reviewDecision(h):null
  row.list.push({h,d:best?.d??null})
 }
 return [...rows.values()]
}

// One candidate per hand. Compare the chips in this decision (including a
// declined call), then the pot immediately before acting, then source order.
// These amounts order review work; none represents loss, equity or strategy EV.
export function reviewQueue(hands,batch){
 if(!Array.isArray(hands)||typeof batch!=='string'||!batch.trim())return []
 const queue=[],seen=new Set()
 for(const h of hands){
  if(h?.completed!==true||h.issues?.length||h.variant!=='NT'||
     typeof h.key!=='string'||!h.key||seen.has(h.key)||!Number.isSafeInteger(h.heroSeat)||
     !Array.isArray(h.frames)||!Array.isArray(h.decisions)||
     !(h.batch===batch||Array.isArray(h.batches)&&h.batches.some(b=>b?.batch===batch)))continue
  const best=reviewDecision(h)
  if(!best)continue
  seen.add(h.key)
  queue.push({...best,status:'待核查',reason:reviewReason(best.d)})
 }
 return queue.sort((a,b)=>b.amountBB-a.amountBB||b.potBB-a.potBB)
}

// Build a single decision draft from an allowlist of pre-action fields.
export function decisionDraft(h,d){
 const frame=h?.frames?.[d?.index]
 const board=frame?.board
 const count={preflop:0,flop:3,turn:4,river:5}[d?.street]
 const hand=h?.cards
 const validCard=card=>/^[2-9TJQKA][cdhs]$/.test(card)
 if(h?.variant!=='NT'||!Array.isArray(hand)||hand.length!==2||!Array.isArray(board)||board.length!==count)return ''
 const visible=[...hand,...board]
 if(!visible.every(validCard)||new Set(visible).size!==visible.length)return ''
 if(![d.pot,d.toCall,d.effective].every(v=>Number.isFinite(v)&&v>=0&&v<1e15))return ''
 const amount=v=>v.toFixed(3).replace(/\.?0+$/,'')
 const position=/^(SB|BB|BTN|CO|HJ|UTG(?:\+[1-9])?)$/.test(h.position)?h.position:'未知'
 const options=d.toCall?['fold','call']:['check']
 if(d.minRaiseTo!=null&&d.maxRaiseTo>d.toCall)options.push(d.toCall||d.street==='preflop'?'raise':'bet')
 if(!options.includes(d.action))return ''
 return ['赛后复盘 · NLH','位置 '+position+' · 手牌 '+hand.join(' '),
   streets[d.street]+' · 公共牌 '+(board.join(' ')||'无'),
   '底池 '+amount(d.pot)+' BB · 跟注 '+amount(d.toCall)+' BB · 有效筹码 '+amount(d.effective)+' BB',
   '可选 '+options.map(x=>moves[x]).join(' / '),'实际 '+moves[d.action],
   '仅依据当时信息。先写“策略基准不足”，再用80字以内逐一比较可选行动和取舍。'].join('\n')
}
