import { Hand } from './vendor/pokersolver.mjs'

export class Invalid extends Error {}
export class Incomplete extends Error {}
export const requireValue = (ok, msg) => { if (!ok) throw new Invalid(msg) }
const need = (ok, msg) => { if (!ok) throw new Incomplete(msg) }
const check = requireValue
const sum = list => list.reduce((a,b) => a+b, 0)
const STREETS = ['preflop','flop','turn','river']
const LABEL = ['翻前','翻牌','转牌','河牌']
function parseCards(value) {
  check(/^(?:[2-9TJQKA][cdhs]|\?\?){1,3}$/.test(value), '牌面格式不正确')
  return value.match(/../g)
}
function position(i,n) {
  if (n===2) return i ? 'BTN' : 'BB'
  if (i===0) return 'SB'
  if (i===1) return 'BB'
  if (i===n-1) return 'BTN'
  if (i===n-2) return 'CO'
  if (i===n-3) return 'HJ'
  return i===2 ? 'UTG' : 'UTG+'+(i-2)
}
// Exact integer accounting in source units. Display rounding happens only on output.
function currency(values) {
  for (let places=0; places<=6; places++) {
    const factor = 10**places
    if(values.every(v=>Number.isFinite(v) && v>=0 && v*factor<=Number.MAX_SAFE_INTEGER/32 &&
      Math.abs(Math.round(v*factor)-v*factor) < 1e-5)) return v=>Math.round(v*factor)
  }
  throw new Invalid('筹码须为非负有限数，最多六位小数且不能超出精确计数范围')
}
export function replay(h, raw, settlement) {
  const {starting_stacks:stacks,antes,blinds_or_straddles:blinds,actions,min_bet:min}=raw
  need([stacks,antes,blinds,actions].every(Array.isArray) && min!=null,'缺少起始筹码、前注、盲注、最低下注或行动记录')
  const n=stacks.length
  check(n>=2 && n<=10 && antes.length===n && blinds.length===n,'座位数及筹码数组长度不符')
  for(const a of [raw.players,raw.seats,raw.finishing_stacks,raw.winnings]) {
    check(a===undefined || (Array.isArray(a)&&a.length===n),'名单或结算数据长度不符')
  }
  need(!stacks.includes(Infinity),'起始筹码未知，无法核对底池')
  check(actions.length<=512 && actions.every(a=>typeof a==='string' && a.length<=2048),'单手行动格式或长度异常')
  need((raw.starting_board_count??1)===1,'暂不能复盘多牌面')
  need(!blinds.slice(2).some(Boolean),'暂不能核对抓盲或额外强制注')
  const steps=actions.map(a=>a.split('#')[0].trim().split(/\s+/)).filter(a=>a[0])
  const rake=raw._rake??raw.rake??0
  const unit=currency([...stacks,...antes,...blinds,min,rake,...(raw.finishing_stacks??[]),...(raw.winnings??[]),
    ...steps.filter(a=>a[1]==='cbr' && a[2]).map(a=>Number(a[2]))])
  check(stacks.every(v=>v>0) && min>0 && blinds[1]>0 && blinds[1]>=blinds[0],'筹码或盲注不合规')
  const bb=unit(blinds[1]), minimum=unit(min), money=v=>+(v/bb).toFixed(9)
  const base=stacks.map(unit)
  h.bb=blinds[1]
  h.stakes=blinds.slice(0,2).join('/')
  h.rake=money(unit(rake))
  h.ante=antes.map(a=>money(unit(a)))
  const players=base.map((stack,i)=>({
    seat:h.seats[i],name:h.names[i],position:position(i,n),stack,initial:stack,
    bet:0,total:0,folded:false,shown:false,mucked:false,cards:[],index:i
  }))
  const hero=players.find(p=>p.seat===h.heroSeat)
  h.startEffective=hero?money(Math.min(hero.stack,Math.max(...players.filter(p=>p!==hero).map(p=>p.stack)))):null
  h.position=hero?.position??''
  let street=0, high=0, lastRaise=minimum, next=null, returned=0
  const returns=players.map(()=>0)
  let checkedMoves=0
  const board=[], dealt=new Set(), waiting=new Set(), acted=new Map(), line=[]
  const live=()=>players.filter(p=>!p.folded)
  const pot=()=>sum(players.map(p=>p.total))
  const contribution=p=>p.total-p.deadAnte
  const visible=()=>players.map(p=>({
    seat:p.seat,name:p.name,position:p.position,stack:money(p.stack),bet:money(p.bet),
    total:money(p.total),folded:p.folded,allIn:p.stack===0,mucked:p.mucked,
    cards:p===hero||p.shown?p.cards.filter(c=>c!=='??'):[]
  }))
  function snapshot(action,actor=null,amount=0,extra={}) {
    const frame={street:STREETS[street],action,actor:actor?.seat??null,amount:money(amount),
      pot:money(pot()),board:[...board],players:visible(),next:next?.seat??null,...extra}
    h.frames.push(frame)
    h.board=frame.board
    h.players=frame.players
    h.cards=hero?.cards.filter(c=>c!=='??')??[]
  }
  function addCards(cards) {
    for(const card of cards) {
      if(card==='??') continue
      check(!dealt.has(card),'同一张牌出现多次')
      dealt.add(card)
    }
  }
  function pay(p,amount,dead=false) {
    check(amount>=0 && amount<=p.stack,'下注超过剩余筹码')
    p.stack-=amount
    p.total+=amount
    if(!dead) p.bet+=amount
  }
  function advance(after) {
    next=null
    const active=live().filter(p=>p.stack)
    if(live().length<2 || (active.length<=1 && (!active.length || active[0].bet>=high))) return
    for(let j=1;j<=n;j++) {
      const p=players[(after+j)%n]
      if(!p.folded && p.stack && waiting.has(p)) { next=p; break }
    }
  }
  function begin() {
    waiting.clear();acted.clear()
    for(const p of live()) if(p.stack) waiting.add(p)
    lastRaise=minimum
    if(street) {
      for(const p of players) p.bet=0
      high=0
    } else high=Math.max(...players.map(p=>p.bet),raw.full_blind_or_straddle_status===false?0:bb)
    advance(street ? n-1 : n===2 ? 0 : 1)
  }
  function refund() {
    const [first,second]=[...players].sort((a,b)=>b.bet-a.bet)
    if(first.bet<=second.bet) return
    const amount=first.bet-second.bet
    first.stack+=amount;first.bet-=amount;first.total-=amount
    returned+=amount;returns[first.index]+=amount
    snapshot('return',first,amount)
  }
  function lookup(code) {
    check(/^p[1-9]\d?$/.test(code),'行动座位编号无效')
    const p=players[Number(code.slice(1))-1]
    check(!!p,'行动座位超出人数')
    return p
  }
  for(const p of players){
    const ante=Math.min(p.stack,unit(antes[n===2?1-p.index:p.index]))
    p.deadAnte=raw.ante_trimming_status===true?0:ante
    pay(p,ante,true)
  }
  const deadAntes=sum(players.map(p=>p.deadAnte))
  for(const p of players) pay(p,Math.min(p.stack,unit(blinds[n===2?1-p.index:p.index])))
  begin()
  while(steps[0]?.[0]==='d' && steps[0][1]==='dh') {
    const step=steps.shift()
    check(step.length===4,'底牌记录格式不正确')
    const p=lookup(step[2]),cards=parseCards(step[3])
    check(p.cards.length+cards.length<=2,'底牌过多')
    addCards(cards);p.cards.push(...cards)
  }
  snapshot('deal')
  const activeOpp=()=>live().filter(p=>p!==hero)
  for(const [i,a] of steps.entries()) {
    h.step=i+1
    const [who,op,arg]=a
    if(who==='d') {
      check(op==='db' && a.length===3 && street<3,'公共牌记录格式不正确')
      check(live().length>1,'牌局已结束，不能继续发牌')
      need(!next,LABEL[street]+'行动未完，不能提前发牌')
      const cards=parseCards(arg)
      check(cards.length===(street?1:3),'公共牌数量与街次不符')
      need(!cards.includes('??'),'公共牌缺失')
      addCards(cards);board.push(...cards)
      street++;begin();snapshot('board')
      continue
    }
    const p=lookup(who)
    if(op==='sm') {
      check(!next && (street===3 || live().filter(q=>q.stack).length<=1 || live().length===1),'行动未完成时提前摊牌')
      check(!p.folded && !p.shown && !p.mucked && a.length<=3,'重复摊牌或已弃牌')
      if(arg) {
        const cards=parseCards(arg)
        check(cards.length===2,'亮牌记录须含两张牌')
        const known=p.cards.filter(c=>c!=='??')
        check(known.every(c=>cards.includes(c)) && new Set(cards.filter(c=>c!=='??')).size===cards.filter(c=>c!=='??').length,'亮牌与底牌不符')
        addCards(cards.filter(c=>!known.includes(c)))
        p.cards=cards;p.shown=true
      } else p.mucked=true
      snapshot(arg?'show':'muck',p)
      continue
    }
    check(next===p,'行动顺序不符或本轮已结束')
    check(op==='cbr' || op==='cc' || op==='f','未知行动类型')
    check(a.length<=(op==='cbr'?3:2),'行动参数过多')
    const toCall=Math.min(p.stack,Math.max(0,high-p.bet)),max=p.bet+p.stack
    const minTo=high+lastRaise
    const canRaise=max>high && (!acted.has(p) || high-acted.get(p)>=lastRaise)
      && live().some(q=>q!==p && q.stack+q.bet>high)
    let action,amount=0
    if(op==='cbr') {
      need(arg!==undefined,LABEL[street]+'下注额缺失')
      check(/^\d+(?:\.\d+)?$/.test(arg),'下注额格式不正确')
      const target=unit(Number(arg))
      check(canRaise && target>high && target<=max && (target>=minTo || target===max),'加注不足、未重新开放或超出筹码')
      action=high?'raise':'bet'
      amount=target-p.bet
    } else if(op==='cc') {
      action=toCall?'call':'check';amount=toCall
    } else action='fold'
    const before=pot()
    if(p===hero) {
      const previous=line.at(-1),vs=activeOpp()
      const opp=vs.length===1?vs[0]:vs.find(q=>q.bet===high)
      const effective=Math.min(p.stack+p.bet,Math.max(...vs.map(q=>q.stack+q.bet)))
      const lead=street===2 && hero.position==='BTN' && vs.length===1 && opp.position==='BB' &&
        line.filter(e=>e.action!=='fold').map(e=>e.position+' '+e.action).join('|')===
        'BTN raise|BB call|BB check|BTN bet|BB call|BB bet'
      const eligible=deadAntes+sum(players.map(q=>Math.min(contribution(q),contribution(p)+toCall)))
      h.decisions.push({index:h.frames.length-1,street:STREETS[street],action,amount:money(amount),
        pot:money(before),toCall:money(toCall),odds:toCall && !rake?+(100*toCall/(eligible+toCall)).toFixed(1):null,
        minRaiseTo:canRaise?money(Math.min(max,minTo)):null,maxRaiseTo:canRaise?money(max):null,
        effective:money(effective),opponent:opp?.seat??null,isLead:lead,
        betPct:previous?.street===street && previous.action==='bet' && previous.before ?
          +(100*previous.amount/previous.before).toFixed(2):null,eligible:money(eligible)})
      if(lead) h.startEffective=money(Math.min(hero.initial,opp.initial))
    }
    if(settlement){
      const stated=settlement.checks[checkedMoves++]
      if(stated!==null)check(Number.isFinite(stated)&&amount===unit(stated),'原文行动金额与计算结果不符')
    }
    line.push({street,position:p.position,action,before,amount})
    if(action==='fold') p.folded=true
    else pay(p,amount)
    if(p.bet>high) {
      lastRaise=Math.max(lastRaise,p.bet-high);high=p.bet
      for(const q of live()) if(q.bet<high && q.stack) waiting.add(q)
    }
    acted.set(p,high);waiting.delete(p)
    advance(p.index)
    snapshot(action,p,amount)
    if(!next) refund()
  }
  delete h.step
  need(!next && (live().length===1 || street===3),'缺少结尾行动或公共牌，无法确认已结束')
  h.returned=money(returned)
  h.pot=money(pot())
  const gross=pot(),fees=unit(rake)
  if(settlement)check(gross===unit(settlement.pot)&&checkedMoves===settlement.checks.length&&
    returns.every((value,i)=>value===unit(settlement.returns[i])),'原文底池或退回金额与计算结果不符')
  check(fees<gross,'抽水不能大于等于总底池')
  const levels=[...new Set(players.map(contribution).filter(Boolean))].sort((a,b)=>a-b)
  if(deadAntes){
    const first=levels[0]
    if(first==null||live().some(p=>contribution(p)<first))levels.unshift(0)
  }
  let prior=0,feeLeft=fees
  const paid=players.map(()=>0)
  h.pots=[]
  for(const [index,level] of levels.entries()) {
    const invested=players.filter(p=>contribution(p)>=level)
    const amount=(level-prior)*invested.length+(index===0?deadAntes:0)
    prior=level
    const eligible=invested.filter(p=>!p.folded && !p.mucked)
    need(eligible.length,'缺少可核实的分池归属')
    let winners=eligible
    if(eligible.length>1) {
      need(board.length===5 && eligible.every(p=>p.shown && p.cards.length===2 && !p.cards.includes('??')),'未亮牌，无法核对摊牌结果')
      const solved=eligible.map(p=>Hand.solve([...board,...p.cards]))
      const best=Hand.winners(solved)
      winners=eligible.filter((p,i)=>best.includes(solved[i]))
    }
    const deduction=Math.min(feeLeft,amount);feeLeft-=deduction
    const net=amount-deduction,share=Math.floor(net/winners.length)
    winners.forEach((p,i)=>{paid[p.index]+=share+Number(i<net%winners.length)})
    h.pots.push({amount:money(amount),rake:money(deduction),eligible:eligible.map(p=>p.seat),winners:winners.map(p=>p.seat)})
  }
  if(raw.finishing_stacks) check(players.every((p,i)=>p.stack+paid[i]===unit(raw.finishing_stacks[i])),'结算筹码与原记录不符，请核实抽水与退回额')
  if(raw.winnings) check(players.every((p,i)=>paid[i]===unit(raw.winnings[i])),'分池金额与原记录不符')
  for(const p of players) {p.stack+=paid[p.index];p.total=0;p.bet=0}
  check(sum(players.map(p=>p.stack))+fees===sum(base),'筹码未守恒')
  h.awards=paid.map(money)
  h.net=hero?money(hero.stack-hero.initial):null
  snapshot('settle',null,gross-fees,{street:'showdown'})
  h.completed=true
  return h
}
