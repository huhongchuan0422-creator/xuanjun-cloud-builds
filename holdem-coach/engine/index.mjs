import { parse } from './vendor/smol-toml/dist/index.js'
import { replay, Invalid, Incomplete, requireValue as check } from './replay.mjs'
import {convertPokerStars,pokerStarsHeader} from './pokerstars.mjs'

const LIMIT=4*1024*1024
const label=x=>String(x??'').trim()
const indexList=n=>Array.from({length:n},(_,i)=>i+1)
function identity(raw, hand, settings) {
  const n=raw.starting_stacks?.length??0
  check(Number.isInteger(n) && n<=10,'起始筹码数组长度异常')
  const seats=raw.seats??indexList(n)
  check(Array.isArray(seats) && seats.length===n && new Set(seats).size===n &&
    seats.every(s=>Number.isSafeInteger(s)&&s>0),'座位号重复或格式错误')
  const names=raw.players??seats.map(s=>'座位 '+s)
  check(Array.isArray(names) && names.length===n && names.every(p=>typeof p==='string' && p.length<=160),'玩家名称格式不正确')
  hand.seats=seats
  hand.names=names
  const desired=label(settings.hero)||'Hero'
  const matches=names.flatMap((v,i)=>label(v)===desired?[i]:[])
  const explicit=settings.seat!=null && label(settings.seat)!==''
  const i=explicit?seats.indexOf(Number(settings.seat)):matches.length===1?matches[0]:-1
  if(i<0) hand.issues.push('本人座位未确认')
  hand.heroSeat=seats[i]??null
  hand.hero=names[i]??''
}
function metadata(raw, settings, row) {
  const variant=label(raw.variant)
  check(variant==='NT', variant?'暂只解析无限注德州 NT，当前为 '+variant:'未识别 PHH 局型与行动记录')
  const id=label(raw.hand)||row.id
  const source=label(settings.source)||'PHH'
  const table=label(raw.table)
  const declaredMode=raw._mode==='tournament'||raw.tournament!=null||raw.tournament_name!=null||raw.buy_in!=null?'tournament':'cash'
  const wsopEvent=/^(?:\d{4}\s+)?World Series of Poker Event\s*#\s*\d+\b/i.test(label(raw.event))
  const mode=wsopEvent?'tournament':declaredMode
  const hand={id,variant,source,table,mode,date:'',time:'',issues:row.issues,board:[],cards:[],players:[],
    decisions:[],frames:[],completed:false,net:null}
  if(raw.year!=null && raw.month!=null && raw.day!=null) {
    const day=[raw.year,raw.month,raw.day].map((v,i)=>String(v).padStart(i?2:4,'0')).join('-')
    const dt=new Date(day+'T00:00:00Z')
    check(Number.isFinite(dt.getTime()) && dt.toISOString().startsWith(day),'日期无效')
    hand.date=day
  }
  if(raw.time!=null) {
    const t=raw.time.toISOString?.()??label(raw.time)
    check(/^(?:[01]\d|2[0-3]):[0-5]\d:[0-5]\d/.test(t),'时间无效')
    hand.time=t.slice(0,8)
  }
  check([source,id,table].every(x=>x.length<=200),'来源、桌号或手号过长')
  identity(raw,hand,settings)
  // Event recognition enriches the hand without changing existing import keys.
  const scope=[source,label(raw.site),table,declaredMode]
  // Equality is exact: retain canonical events, not a short or collision-prone hash.
  const events=[variant,hand.date,hand.time,hand.seats,hand.names,hand.heroSeat,raw.antes,
    raw.blinds_or_straddles,raw.min_bet,raw.starting_stacks,raw._rake??raw.rake??0,
    Array.isArray(raw.actions)?raw.actions.map(a=>label(a).split('#')[0].trim().replace(/\s+/g,' ')).filter(Boolean):[]]
  if(raw.ante_trimming_status===true&&Array.isArray(raw.antes)&&raw.antes.some(a=>a>0))events.push(true)
  const canon=JSON.stringify(events)
  const key=JSON.stringify([...scope,label(raw.hand)||canon])
  Object.assign(row,{id,key,fingerprint:canon,hand})
  Object.assign(hand,{key,fingerprint:canon})
  return hand
}
function split(text) {
  const matches=[...text.matchAll(/^[ \t]*\[(?:\d+|"\d+"|'\d+')\][ \t]*(?:#[^\r\n]*)?\r?$/gm)]
  if(!matches.length) return [text]
  check(matches.length<=2000,'一次最多导入 2000 手，请拆分文件')
  check(!text.slice(0,matches[0].index).replace(/#[^\n]*/g,'').trim(),'多手牌谱第一条记录前有未知字段')
  return matches.map((m,i)=>text.slice(m.index+m[0].length,matches[i+1]?.index).trim())
}
function parseRow(text,i,settings,known,stars=false) {
  const row={id:String(i+1),status:'failed',raw:text,issues:[],hand:null,key:'',fingerprint:'',explicitId:false}
  try {
    if(stars){
      const sourceId=pokerStarsHeader.exec(text)?.[1]
      if(sourceId&&sourceId.length<=200){row.id=sourceId;row.explicitId=true}
    }
    check(text.length<=131072,'单条记录过大')
    const input=stars?convertPokerStars(text):null
    const raw=input?.raw??parse(text,{maxDepth:16})
    if(label(raw.hand)){row.explicitId=true;row.id=label(raw.hand)}
    const h=metadata(raw,input?{...settings,source:'PokerStars',hero:settings.hero||input.hero}:settings,row)
    if(input&&(!input.hero||h.hero!==input.hero)){
      throw new Incomplete('本人身份与原文发牌记录不符，或原文缺少本人发牌记录')
    }
    replay(h,raw,input?.settlement)
    if(h.issues.length) row.status='pending'
    else if(known.has(row.key)) {
      if(known.get(row.key)===row.fingerprint) row.status='duplicate'
      else {
        row.status='pending'
        row.issues.push('同一来源手号的牌谱内容冲突，请核对原记录')
      }
    } else {
      row.status='ready'
      known.set(row.key,row.fingerprint)
    }
  } catch(error) {
    if(error instanceof Incomplete) row.status='pending'
    const reason=error instanceof Invalid || error instanceof Incomplete ? error.message :
      'PHH 格式错误'+(error.line?'，第 '+error.line+' 行':'')
    row.issues.push(reason)
  }
  return row
}
/** Parse a PHH or PHHS file. Supply known hands scoped to this account only. */
export function parsePHH(text, settings={}) {
  return parseBatch(text,settings,false)
}

export function parseImport(text,settings={}){
  return parseBatch(text,settings,typeof text==='string'&&/^\s*PokerStars (?:Zoom )?(?:Hand|Game) #\d+:/i.test(text))
}

function parseBatch(text,settings,stars){
  const known=new Map((settings.known??[]).map(h=>[h.key,h.fingerprint]))
  let rows=[]
  try {
    check(typeof text==='string' && text.length>0 && text.length<=LIMIT,'文件为空或超过 4 Mi 字符，请拆分后导入')
    check(!settings.format||settings.format===(stars?'PokerStars':'PHH'),'文件内容与所选牌谱格式不符。')
    const source=text.replace(/^\uFEFF/,'').replace(/\r\n?/g,'\n').trimStart()
    check(stars||/^\s*(?:variant|actions|"variant"|"actions"|'variant'|'actions')\s*=/m.test(source),'手数未知，未识别到可读取的牌谱格式。')
    const headers=stars?[...source.matchAll(new RegExp(pokerStarsHeader.source,'gm'))]:[]
    const blocks=stars?headers.map((m,i)=>source.slice(m.index,headers[i+1]?.index)):split(source)
    check(blocks.length<=2000,'一次最多导入 2000 手，请拆分文件')
    for(const [i,raw] of blocks.entries()) rows.push(parseRow(raw,i,settings,known,stars))
  } catch(error) {
    // A file error is not a one-hand batch. Keep the failure signal for
    // callers that count import attempts, but do not fabricate a hand ID.
    return {hands:[],rows:[],issues:[error instanceof Invalid?error.message:'无法读取 PHH'],fileError:true,
      counts:{total:null,ready:0,duplicate:0,pending:0,failed:1}}
  }
  const counts={total:rows.length,ready:0,duplicate:0,pending:0,failed:0}
  for(const row of rows) counts[row.status]++
  return {hands:rows.filter(row=>row.status==='ready').map(row=>row.hand),rows,counts}
}
