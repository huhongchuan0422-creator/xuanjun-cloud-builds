import {parsePokerStarsLines} from './vendor/hhp/pokerstars.mjs'
import {Incomplete} from './replay.mjs'

export const pokerStarsHeader=/^\uFEFF?PokerStars (?:Zoom )?(?:Hand|Game) #(\d+):/m
const card='[2-9TJQKA][cdhs]'
const amount='[$€]?(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)(?:[.][0-9]{1,6})?'
const moneyLine={
  sb:new RegExp(`: posts small blind ${amount}$`),bb:new RegExp(`: posts big blind ${amount}$`),
  ante:new RegExp(`: posts (?:the )?ante ${amount}$`),
  call:new RegExp(`: calls ${amount}(?: and is all-in)?$`),
  bet:new RegExp(`: bets ${amount}(?: and is all-in)?$`),
  raise:new RegExp(`: raises ${amount} to ${amount}(?: and is all-in)?$`),
  collect:new RegExp(` collected ${amount} from pot$`),
  'bet-returned':new RegExp(`^Uncalled bet \\(${amount}\\) returned to .+$`,'i'),
  pot:new RegExp(`^Total pot ${amount} \\| Rake ${amount}$`),
}
const round=n=>Math.round(n*1e6)
function need(ok,message){if(!ok)throw new Incomplete(message)}

// Read only audited source lines. hhp intentionally ignores unknown input.
export function convertPokerStars(text){
  const lines=text.split(/\r?\n/).map(line=>line.trim()).filter(Boolean)
  let parsed
  try{parsed=parsePokerStarsLines(lines)}catch{throw new Incomplete('无法读取这手 PokerStars 原始牌谱')}
  need(parsed?.info?.room==='pokerstars'&&parsed.info.limit==='nolimit'&&parsed.info.pokertype==='holdem','暂只校验英文本无限注德州牌谱')
  const {info,table,posts,summary,seats,hero,holecards}=parsed
  need(typeof info.handid==='string'&&pokerStarsHeader.exec(lines[0])?.[1]===info.handid,'无法核对原始牌局编号')
  const observed=new Set()
  function accept(record){
    const m=record?.metadata
    need(Number.isSafeInteger(m?.lineno)&&lines[m.lineno]===m.raw?.trim(),'无法核对原始行动位置')
    observed.add(m.lineno)
    if(moneyLine[record.type])need(moneyLine[record.type].test(lines[m.lineno]),'原始金额或行动格式有待核对')
  }
  accept(info);accept(table);seats.forEach(accept);posts.forEach(accept)
  const bySeat=[...seats].sort((a,b)=>a.seatno-b.seatno)
  const button=bySeat.findIndex(s=>s.seatno===table.button)
  need(button>=0&&bySeat.length>=2&&bySeat.length<=10&&new Set(bySeat.map(s=>s.player)).size===bySeat.length,'无法确认桌位和按钮位置')
  const players=[...bySeat.slice(button+1),...bySeat.slice(0,button+1)]
  const seatOf=name=>players.findIndex(p=>p.player===name)
  const code=name=>{
    const seat=seatOf(name)
    need(seat>=0,'行动者不在原始座位中')
    return 'p'+(seat+1)
  }
  const ante=players.map(()=>0)
  const sb=posts.filter(p=>p.type==='sb'),bb=posts.filter(p=>p.type==='bb')
  const headsUp=players.length===2
  need(sb.length===1&&bb.length===1&&sb[0].amount===info.sb&&bb[0].amount===info.bb&&
    seatOf(sb[0].player)===(headsUp?1:0)&&seatOf(bb[0].player)===(headsUp?0:1),'原文盲注与按钮座次不符')
  for(const post of posts){
    if(post.type==='sb'||post.type==='bb')continue
    const i=seatOf(post.player)
    need(post.type==='ante'&&i>=0&&ante[i]===0&&post.amount>0,'存在暂不能核对的额外强制投入')
    ante[i]=post.amount
  }
  const summaryLine=lines.indexOf('*** SUMMARY ***')
  need(summaryLine>=0&&lines.lastIndexOf('*** SUMMARY ***')===summaryLine,'缺少唯一结算摘要')
  const pots=summary.filter(x=>x.type==='pot')
  need(pots.length===1&&pots[0].amount>0&&Number.isFinite(pots[0].rake)&&pots[0].rake>=0,'结算总底池或抽水缺失')
  summary.forEach(accept)
  if(parsed.board)accept(parsed.board)
  const winnings=players.map(()=>0),returns=players.map(()=>0)
  const collectedAt=new Map()
  const actions=[], checks=[]
  if(hero&&holecards){accept(holecards);actions.push('d dh '+code(hero)+' '+holecards.card1+holecards.card2)}
  const ordered=[]
  const board=[]
  lines.forEach((line,i)=>{
    const mark=line.match(/^\*\*\* (FLOP|TURN|RIVER) \*\*\* \[([^\]]+)\](?: \[([^\]]+)\])?$/)
    if(!mark)return
    const next=['FLOP','TURN','RIVER'][board.length===0?0:board.length-2]
    const before=mark[2].split(' '),added=mark[3]?[mark[3]]:before
    need(mark[1]===next&&added.length===(next==='FLOP'?3:1)&&(!mark[3]||before.join(' ')===board.join(' '))&&
      added.every(c=>new RegExp('^'+card+'$').test(c)),'公共牌标记不完整或不是单牌面')
    board.push(...added);observed.add(i);ordered.push({line:i,step:'d db '+added.join('')})
  })
  const finalBoard=parsed.board?Object.keys(parsed.board).filter(k=>/^card[1-5]$/.test(k)).sort().map(k=>parsed.board[k]):[]
  need(board.join(' ')===finalBoard.join(' '),'公共牌与结算摘要不一致')
  for(const item of ['preflop','flop','turn','river','showdown'].flatMap(k=>parsed[k]??[])){
    accept(item)
    const p=code(item.player),i=seatOf(item.player)
    let step
    switch(item.type){
      case 'fold':step=p+' f';break
      case 'check':case 'call':step=p+' cc';break
      case 'bet':step=p+' cbr '+item.amount;break
      case 'raise':step=p+' cbr '+item.raiseTo;break
      case 'show':step=p+' sm '+item.card1+item.card2;break
      case 'muck':step=p+' sm';break
      case 'collect':winnings[i]+=item.amount;collectedAt.set(item.player,item.metadata.lineno);continue
      case 'bet-returned':returns[i]+=item.amount;continue
      case 'finish':
        need(info.gametype==='tournament'&&item.metadata.lineno<summaryLine&&
          [...collectedAt.values()].some(line=>line<item.metadata.lineno), '赛事名次出现在手牌结算前或不属于锦标赛')
        continue
      default:throw new Incomplete('存在暂不能核对的行动')
    }
    ordered.push({line:item.metadata.lineno,step,item})
  }
  for(const row of summary.filter(x=>x.type==='collected'||x.type==='showed'&&x.won)){
    need(round(row.amount)===round(winnings[seatOf(row.player)]),'逐人派彩与摘要不符')
  }
  need(round(winnings.reduce((a,b)=>a+b,0))===round(pots[0].amount-pots[0].rake),'逐人派彩与底池及抽水不符')
  need(lines.every((line,i)=>{
    if(observed.has(i)||/^\*\*\* (?:HOLE CARDS|SHOW DOWN|SUMMARY) \*\*\*$/.test(line)||
      /^.+ (?:leaves the table|joins the table at seat #\d+)$/.test(line))return true
    const hidden=line.match(/^(.+): doesn't show hand$/)
    return !!hidden&&collectedAt.get(hidden[1])<i&&i<summaryLine
  }),'存在解析器未识别的牌谱行')
  ordered.sort((a,b)=>a.line-b.line)
  for(const event of ordered){
    actions.push(event.step)
    if(event.item?.type==='call'||event.item?.type==='bet')checks.push(event.item.amount)
    else if(event.item?.type==='raise')checks.push(null)
    else if(event.item?.type==='fold'||event.item?.type==='check')checks.push(0)
  }
  return {raw:{variant:'NT',hand:info.handid,table:String(table.tableno),site:'PokerStars',
    _mode:info.gametype==='cashgame'?'cash':'tournament',year:info.year,month:info.month,day:info.day,
    time:[info.hour,info.min,info.sec].map(n=>String(n).padStart(2,'0')).join(':'),
    seats:players.map(p=>p.seatno),players:players.map(p=>p.player),starting_stacks:players.map(p=>p.chips),
    min_bet:info.bb,blinds_or_straddles:[info.sb,info.bb,...players.slice(2).map(()=>0)],
    antes:headsUp?[ante[1],ante[0]]:ante,actions,winnings,_rake:pots[0].rake},
    hero,settlement:{pot:pots[0].amount,returns,checks}}
}
