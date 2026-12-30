// GitHub-hosted Node 24. No external requests or user records.
import assert from 'node:assert/strict'
import { once } from 'node:events'
import { mkdtemp, rm, readFile } from 'node:fs/promises'
import { tmpdir } from 'node:os'
import { resolve, join } from 'node:path'
import { pathToFileURL } from 'node:url'
import { createHash } from 'node:crypto'

if (process.env.GITHUB_ACTIONS !== 'true' || process.env.RUNNER_ENVIRONMENT !== 'github-hosted')
  throw Error('Run on GitHub-hosted Actions only')
const root = resolve(process.argv[2] || 'holdem-coach')
const source = name => import(pathToFileURL(join(root,name)).href)
const hashes = {}
for (const name of ['engine/index.mjs','engine/replay.mjs','engine/imports.mjs','public/stats.mjs','public/ui.mjs','server.mjs','store.mjs'])
  hashes[name] = createHash('sha256').update(await readFile(join(root,name))).digest('hex')
console.log(JSON.stringify({commit:process.env.GITHUB_SHA,node:process.version,hashes}))
const {parseImport} = await source('engine/index.mjs')
const {decisionDraft,filterHands} = await source('public/stats.mjs')
const {table,card} = await source('public/ui.mjs')
const {makeServer} = await source('server.mjs')
const failures=[]
async function test(id,fn) {
  try {
    const evidence=await fn()
    console.log(JSON.stringify({id,pass:true,evidence}))
  } catch(e) {
    failures.push(id)
    console.log(JSON.stringify({id,pass:false,error:String(e.message).slice(0,550),line:e.stack?.split('\n').find(x=>x.includes('engine.mjs:'))}))
  }
}
function phh(id,actions,stacks=[101,93],extra={}) {
  const n=stacks.length
  const data={variant:'NT',hand:id,table:'Aurora-47',year:2025,month:2,day:13,
    players:n===2?['North','Hero']:['North','West','Hero'],starting_stacks:stacks,
    antes:Array(n).fill(0),blinds_or_straddles:[0.5,1,...Array(n-2).fill(0)],
    min_bet:1,actions,...extra}
  return Object.entries(data).map(([k,v])=>k+' = '+JSON.stringify(v)).join('\n')
}
const line=['d dh p1 JsJd','d dh p2 AhKh','p2 cbr 3','p1 cc','d db 2h7d9h','p1 cc',
  'p2 cbr 5','p1 cc','d db 4s','p1 cbr 11','p2 cc','d db Qh','p1 cc','p2 cc',
  'p1 sm JsJd','p2 sm AhKh']
const base=phh('A-47',line)
const hidden=phh('B-52',['d dh p1 ????','d dh p2 As8h','p2 cbr 4','p1 cc','d db 7c3h2c','p1 cc','p2 cbr 6','p1 f'])
const missing=phh('D-11',line.map(x=>x==='p1 cbr 11'?'p1 cbr':x))
const invalid=phh('D-17',line.map(x=>x==='d db Qh'?'d db Ah':x))
const multi=(...rows)=>rows.map((r,i)=>'['+i+']\n'+r).join('\n')
function hand(raw){
  const r=parseImport(raw,{hero:'Hero',format:'PHH'})
  assert.equal(r.counts.ready,1,JSON.stringify(r.rows[0]?.issues??r.issues))
  return r.hands[0]
}
function balance(h,initial,expected){
  assert.deepEqual(h.players.map(p=>p.stack),expected)
  assert.equal(h.players.reduce((sum,p)=>sum+p.stack,h.rake),initial)
  assert.equal(h.frames.at(-1).pot,0)
  assert.ok(h.completed)
}
await test('P03.1/P04.1/P04.2/blackbox-turn',()=>{
  const h=hand(base),d=h.decisions.find(x=>x.street==='turn')
  const pre=h.frames[d.index],post=h.frames[d.index+1]
  // 3+3 preflop, 5+5 on flop. Turn: 11 more. Pay 11 to contest 38.
  assert.deepEqual([h.position,pre.next,pre.pot,post.pot,pre.players[1].stack,pre.players[0].stack],['BTN',2,27,38,85,82])
  assert.deepEqual([d.action,d.pot,d.amount,d.toCall,d.eligible,d.minRaiseTo,d.maxRaiseTo,d.effective],
    ['call',27,11,11,27,22,85,85])
  assert.equal(d.odds,Math.round(11000/38)/10)
  assert.equal(d.betPct,68.75)
  assert.equal(post.actor,2)
  assert.equal(h.net,19)
  balance(h,194,[82,112])
  return {before:27,call:11,after:38,threshold:d.odds}
})
await test('P03.2/P09.1/P09.2/security-reveal',()=>{
  const h=hand(base),d=h.decisions.find(x=>x.street==='turn'),f=h.frames[d.index]
  const shown=h.frames.findIndex(x=>x.action==='show'&&x.actor===1)
  assert.ok(shown>d.index)
  for(const before of h.frames.slice(0,shown))assert.deepEqual(before.players[0].cards,[])
  assert.deepEqual(h.frames[shown].players[0].cards,['Js','Jd'])
  assert.deepEqual(f.board,['2h','7d','9h','4s'])
  assert.ok(table(h,h.frames[shown]).includes(card('Js')))
  const back=table(h,f,d)
  for(const c of ['Js','Jd','Qh'])assert.ok(!back.includes(card(c)))
  assert.equal((back.match(/aria-label="未知牌"/g)||[]).length,2)
  const text=decisionDraft(h,d)
  assert.match(text,/策略基准不足/)
  assert.match(text,/27 BB.*11 BB/)
  assert.doesNotMatch(text,/Qh|Js|Jd|North|A-47|Aurora|EV|胜率|策略频率/)
  assert.ok(!['ev','frequency','winProbability','icm'].some(k=>d[k]!=null))
  return {shown,pause:d.index,unknown:2}
})
await test('P03.3/P04.2/P09.3/boundary-short-stack',()=>{
  const h=hand(phh('C-89',['d dh p1 KcKd','d dh p2 QcQd','d dh p3 AsAd',
    'p3 cbr 4','p1 cbr 12','p2 cbr 30','p3 cc','p1 cc','d db 2h4d8c',
    'p1 cbr 30','p2 cc','d db Td','d db 3s','p1 sm KcKd','p2 sm QcQd','p3 sm AsAd'],[60,60,20]))
  const d=h.decisions.at(-1)
  // 4+12+30=46. Hero can contest only 4+12+20 before calling the last 16.
  assert.deepEqual([d.pot,d.eligible,d.toCall,d.minRaiseTo,d.odds],[46,36,16,null,Math.round(16000/52)/10])
  assert.deepEqual(h.pots.map(p=>[p.amount,p.eligible,p.winners]),[[60,[1,2,3],[3]],[80,[1,2],[1]]])
  assert.deepEqual(h.awards,[80,0,60])
  balance(h,140,[80,0,60])
  return {pot:d.pot,eligible:d.eligible,toCall:d.toCall,threshold:d.odds,awards:h.awards}
})
await test('P03.2/P03.3/boundary-return',()=>{
  const h=hand(hidden)
  assert.equal(h.returned,6)
  assert.equal(h.pot,8)
  assert.equal(h.frames.find(x=>x.action==='return').amount,6)
  assert.ok(h.frames.every(f=>f.players[0].cards.length===0))
  assert.deepEqual(h.pots[0].eligible,[2])
  balance(h,194,[97,97])
})
await test('P03.3/P04.2/boundary-antes-split-fee',()=>{
  // Both post 0.5 ante, both contribute 4, royal board. 9 - 1 = 8.
  const h=hand(phh('J-58',['d dh p1 2c3h','d dh p2 5c6d','p2 cbr 4','p1 cc',
    'd db AhKhQh','p1 cc','p2 cc','d db Jh','p1 cc','p2 cc','d db Th','p1 cc','p2 cc',
    'p1 sm 2c3h','p2 sm 5c6d'],[35,41],{antes:[0.5,0.5],_rake:1}))
  assert.deepEqual([h.frames[0].pot,h.pot,h.rake],[2.5,9,1])
  assert.deepEqual(h.awards,[4,4])
  balance(h,76,[34.5,40.5])
  const taxed=hand(phh('F-17',line,[101,93],{_rake:1}))
  assert.equal(taxed.decisions.find(d=>d.street==='turn').odds,null)
  balance(taxed,194,[82,111])
})
await test('P01.2/P01.5/P04.3/boundary-partial',()=>{
  const r=parseImport(multi(missing,invalid,base.replace('Hero','Unknown'),base.replace('d db Qh','d db ??')))
  assert.deepEqual(r.rows.map(x=>x.status),['pending','failed','pending','pending'])
  assert.equal(r.hands.length,0)
  assert.ok(r.rows.every(x=>x.issues.length>0))
  assert.deepEqual(r.rows[0].hand.frames.at(-1).board,['2h','7d','9h','4s'])
  assert.ok(!r.rows[0].hand.decisions.some(d=>d.street==='turn'))
  assert.ok(parseImport(base,{format:'PokerStars'}).fileError)
  assert.ok(parseImport('unknown file').fileError)
})

// Only the host authentication callback is synthetic. Requests flow through
// the unmodified HTTP dispatcher, import manager and SQLite transaction code.
async function isolated(fn){
  const dir=await mkdtemp(join(tmpdir(),'coach-independent-'))
  let server,endpoint,identity
  const origin='https://qa.invalid'
  const owner={tenant:'demo',user:'local-one',sessionRef:'sample-a',project:'holdem-coach',grantVersion:1}
  let current={...owner}
  const close=async()=>{
    if(!server?.listening)return
    const stopped=once(server,'close')
    server.close()
    await stopped
  }
  async function open(){
    await close()
    server=makeServer({file:join(dir,'hands.sqlite'),origin,authenticate:async()=>({...current}),
      logout:async()=>{current.revoked=true}})
    server.listen(0,'127.0.0.1')
    await once(server,'listening')
    endpoint='http://127.0.0.1:'+server.address().port+'/api/'
    await identify()
  }
  async function api(path,body,status=200){
    const headers={origin,'x-coach':'1','content-type':'application/json'}
    if(path!=='session')headers['x-session']=identity
    const res=await fetch(endpoint+path,{method:body===undefined?'GET':'POST',headers,
      body:JSON.stringify(body),redirect:'error',signal:AbortSignal.timeout(10000)})
    const value=await res.json()
    assert.equal(res.status,status,path+': '+res.status+' expected '+status+' '+String(value.error??'').slice(0,90))
    return value
  }
  async function identify(changes={}){
    current={...owner,...changes}
    identity=encodeURIComponent(JSON.stringify(await api('session')))
  }
  const write=async(path,data={},status=200)=>api(path,{revision:(await api('state')).revision,...data},status)
  try {await open();return await fn({api,write,open,identify})}
  finally {await close();await rm(dir,{recursive:true,force:true})}
}
const file=(raw,name='independent.phhs')=>({source:'PHH',name,raw,hero:'Hero'})
await test('P01.1-5/P02.1-3/P09.3/end-to-end',()=>isolated(async({api,write,open})=>{
  const input=file(multi(base,hidden,base,missing,invalid))
  const draft=await write('preview',input)
  assert.deepEqual(draft.counts,{total:5,ready:2,duplicate:1,pending:1,failed:1})
  assert.equal((await api('state')).hands.length,0)
  assert.equal((await write('commit',{draftId:draft.draftId})).count,2)
  const imported=await api('state')
  assert.equal(imported.hands.length,2)
  const [picked]=filterHands(imported.hands,{street:'turn',position:'BTN',action:'call',date:'2025-02-13'})
  assert.equal(picked.id,'A-47')
  assert.equal(picked.decisions.find(d=>d.street==='turn').odds,28.9)
  const retry=await write('preview',file(input.raw,'renamed.phhs'))
  assert.deepEqual(retry.counts,{total:5,ready:0,duplicate:3,pending:1,failed:1})
  assert.equal((await write('commit',{draftId:retry.draftId})).count,0)
  const correction=missing.replace('p1 cbr"','p1 cbr 11"')
  assert.notEqual(correction,missing)
  await write('repair',{draftId:retry.draftId,index:3,raw:correction})
  const repaired=await api('state')
  assert.equal(repaired.hands.length,3)
  assert.equal(repaired.hands.find(h=>h.id==='D-11').edited,true)
  const conflict=await write('preview',file(base.replace('p1 cbr 11','p1 cbr 9')))
  assert.equal(conflict.counts.pending,1)
  assert.match(conflict.rows[0].issues.join(' '),/冲突/)
  await write('note',{key:picked.key,note:'转牌复核',favorite:true,tags:'校对'})
  await open()
  const after=await api('state')
  assert.equal(after.hands.length,3)
  assert.deepEqual(filterHands(after.hands,{fav:true,search:'转牌复核'}).map(h=>h.id),['A-47'])
  assert.deepEqual(after.hands.find(h=>h.id==='A-47').frames,picked.frames)
  await write('delete',{kind:'hand',key:picked.key,confirm:true})
  const left=(await api('state')).hands
  assert.equal(left.length,2)
  assert.deepEqual(filterHands(left,{fav:true}),[])
  assert.equal(filterHands(left,{street:'turn',action:'call'}).length,1)
  return {counts:draft.counts,reopened:after.hands.length,remaining:left.length}
}))
await test('P01.4/P02/security-owner-and-revision',()=>isolated(async({api,write,identify})=>{
  const draft=await write('preview',file(base))
  const commit={draftId:draft.draftId,revision:draft.revision}
  await api('commit',commit)
  await api('commit',commit,409)
  const [h]=(await api('state')).hands
  for(const other of [{tenant:'demo-other'},{user:'local-two'}]){
    await identify(other)
    assert.equal((await api('state')).hands.length,0)
    await write('note',{key:h.key,note:'blocked'},404)
    assert.equal((await write('preview',file(base))).counts.ready,1)
  }
  await identify({readOnly:true})
  await write('delete',{kind:'hand',key:h.key,confirm:true},403)
  await identify()
  assert.equal((await api('state')).hands[0].note,'')
  assert.equal((await api('state?zone=sample')).hands.length,0)
  await api('logout',{})
  await api('state',undefined,401)
}))
console.log(JSON.stringify({failures}))
if(failures.length)process.exitCode=1
