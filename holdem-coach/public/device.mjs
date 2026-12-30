import {imports,clean,check,fail,validateOwner,expose} from '/engine/imports.mjs'

// Offline native WebView only. No credential or session object is persisted.
const paths=new Set(['preview','commit','repair','note','answer','discard','delete'])
const samples=new Set(['demo','next'])
const id=()=>crypto.randomUUID?.()??[...crypto.getRandomValues(new Uint8Array(16))].map(x=>x.toString(16).padStart(2,'0')).join('')
async function fixture(name){
 const response=await fetch('/fixtures/'+name+'.phhs',{cache:'no-store',credentials:'omit',redirect:'error'})
 if(!response.ok)fail(503,'离线示例牌谱不可用')
 return response.text()
}
function openDB(){
 return new Promise((resolve,reject)=>{
  const req=indexedDB.open('xj-holdem-device',1)
  req.onupgradeneeded=()=>req.result.createObjectStore('owners')
  req.onerror=()=>reject(req.error)
  req.onsuccess=()=>resolve(req.result)
 })
}
// Compare revision and write inside ONE IDB transaction. Never await external
// I/O in the transaction, otherwise a WebView may commit between callbacks.
async function transaction(owner,write,apply){
 const db=await openDB()
 try {
  return await new Promise((resolve,reject)=>{
   const tx=db.transaction('owners',write?'readwrite':'readonly')
   const table=tx.objectStore('owners')
   let output,problem
   tx.oncomplete=()=>resolve(output)
   tx.onabort=()=>reject(problem??tx.error??new Error('离线数据写入中断'))
   const req=table.get(owner)
   req.onsuccess=()=>{
    try {
     const data=req.result??{revision:0,hands:[],records:[],draft:null}
     output=apply(data)
     if(write) table.put(data,owner)
    } catch(error){problem=error;tx.abort()}
   }
  })
 } finally {db.close()}
}
function handle(state,path,b,post,zone,fixtures){
 const {hands,records,revision}=state
 const find=k=>{
  check(typeof k==='string')
  const h=hands.find(h=>h.key===k)
  if(!h)fail(404,'手牌不存在或已删除')
  return h
 }
 const manager=()=>imports({
  uuid:id,demo:zone==='sample',known:()=>hands,find,all:()=>hands,fixture:name=>fixtures[name],
  load:()=>state.drafts??state.draft,
  save:list=>{state.drafts=list;delete state.draft},
  put:hand=>{
   const index=hands.findIndex(h=>h.key===hand.key)
   if(index<0)hands.unshift(hand)
   else hands[index]=hand
  },
  remove:keys=>{
   state.records=records.filter(a=>!keys.has(a.handKey))
   state.hands=hands.filter(h=>!keys.has(h.key))
  }
 })
 if(!post){
  if(path==='state'){
   const drafts=manager().summary()
   return {hands:hands.map(expose),records,drafts,pending:!!drafts.length,revision}
  }
  if(path==='draft')return manager().read(b.id??b.draftId)
  if(path==='export')return {schema:1,kind:b.kind,zone,data:b.kind==='training'?records:hands}
  fail(404,'未知请求')
 }
 if(b.revision!==revision)fail(409,'另一端已更新，请刷新后重试')
 let result={}
 if(path==='preview')result=manager().start(b)
 else if(['commit','repair','discard'].includes(path))result=manager().apply(path,b)
 else if(path==='note'){
  Object.assign(find(b.key),{tags:clean(b.tags,150),note:clean(b.note,2000),favorite:b.favorite===true})
 }else if(path==='answer'){
  const a=b.record
  check(a&&typeof a.id==='string'&&a.id.length<=100&&a.id&&JSON.stringify(a).length<32768)
  find(a.handKey)
  check(['demo','practice','retest','review','extra','hint'].includes(a.phase)&&['odds','read','size','action'].includes(a.topic))
  result.record=records.find(r=>r.id===a.id)
  if(result.record&&result.record.handKey!==a.handKey)fail(409,'答题编号已属于另一手牌')
  if(!result.record){
   result.record={...a,at:new Date().toISOString()}
   records.push(result.record)
  }
 }else if(path==='delete'){
  check(b.confirm===true)
  if(b.kind==='training')state.records=[]
  else if(b.kind==='all'){
   state.records=[];state.hands=[];delete state.draft;state.drafts=[]
  }else result=manager().erase(b)
 }else fail(404,'未知操作')
 result.revision=++state.revision
 return result
}

export function deviceApi(session){
 const {tenant,user}=session??{}
 const guard=()=>{
  if(!tenant||!user||session.tenant!==tenant||session.user!==user||session.revoked===true)
   fail(403,'当前账号已无权查看')
 }
 guard()
 return async (path,body)=>{
  guard()
  const post=body!==undefined
  const [route,query]=path.split('?')
  const b=post?JSON.parse(JSON.stringify(body)):Object.fromEntries(new URLSearchParams(query))
  validateOwner(session,b)
  const zone=b.zone==='sample'?'sample':'personal'
  const owner=[tenant,user,'holdem-coach',zone]
  const fixtures={}
  if(post){
   if(!paths.has(route))fail(404,'未知操作')
   if(route==='preview'){
    check(!b.sample||zone==='sample'&&samples.has(b.sample))
    if(b.sample){
     fixtures[b.sample]=await fixture(b.sample)
     if(b.sample==='demo')fixtures.history=await fixture('history')
    }
   }
  }
  try {
   const response=await transaction(owner,post,state=>{guard();return handle(state,route,b,post,zone,fixtures)})
   guard()
   return response
  }catch(error){
   if(error?.name==='QuotaExceededError')fail(507,'设备空间不足，本次修改未保存')
   throw error
  }
 }
}
