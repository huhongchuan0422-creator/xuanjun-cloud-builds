import {parseImport} from './index.mjs'
import {pokerStarsHeader} from './pokerstars.mjs'

export const fail=(status,message)=>{throw Object.assign(new Error(message),{status})}
export const check=(yes,msg='无效参数')=>{if(!yes)fail(400,msg)}
export const clean=(str,n=64)=>String(str??'').trim().slice(0,n)
const validFile=s=>typeof s==='string'&&s.trim()&&new TextEncoder().encode(s).byteLength<=4*1024*1024
function seat(value) {
 if(value==null||value==='')return null
 check((typeof value==='number'||typeof value==='string')&&/^[1-9]\d?$/.test(String(value)),'请核对座位号')
 return Number(value)
}
export function refs(h) {
 return Array.isArray(h.batches)&&h.batches.length?h.batches:[{batch:h.batch,file:h.file}]
}
export const expose=h=>({...h,batches:refs(h)})
export function validateOwner(session,b){
 const valid=v=>typeof v==='string'&&v.trim().length>0||Number.isSafeInteger(v)&&v>0
 if(!valid(session?.tenant)||!valid(session?.user)||session.revoked||
    session.project!=null&&session.project!=='holdem-coach')fail(403,'当前账号已无权查看')
 check(b&&typeof b==='object'&&!Array.isArray(b))
 check(b.zone==null||['personal','sample'].includes(b.zone),'无效数据区')
}
// Both adapters call these functions inside one revision-checked transaction.
// load/save use an ordered draft queue. A pre-queue v1 draft remains addressable.
export function imports({load,save,known,find,put,all,remove,uuid,fixture,demo}){
 const stored=load()
 let list=Array.isArray(stored)?stored:stored?.raw?[{id:'legacy',...stored}]:[]
 const summary=()=>list.map(({id,name},i)=>({id,name,active:i===0}))
 const select=id=>{
  if(id!=null)check(typeof id==='string'&&!!id)
  const d=id==null?list[0]:list.find(x=>x.id===id)
  if(!d)fail(404,'没有待办批次')
  return d
 }
 const analyze=(raw,options)=>{
  const result=parseImport(raw,{...options,source:'PHH',known:known()})
  if(!result.rows.length)fail(422,result.issues?.[0]||'手数未知，未识别到 PHH 手牌')
  return result
 }
 function preview(d){
  const result=analyze(d.raw,d.options)
  const counts={...result.counts}
  const repaired=new Set(d.repaired)
  const rows=result.rows.map(({id,status,issues,raw},index)=>{
   if(repaired.has(index)){
    counts[status]--
    counts.repaired=(counts.repaired??0)+1
    return {id,status:'repaired',issues:[],index}
   }
   return {id,status,issues,index,raw:['pending','failed'].includes(status)?raw:undefined}
  })
  const ready=result.rows.filter(row=>row.hand&&['ready','duplicate'].includes(row.status))
  const heroes=new Set(ready.map(row=>row.hand.hero))
  const options=!d.options.seat&&!d.options.hero&&heroes.size===1?{hero:[...heroes][0]}:d.options
  return {name:d.name,options,counts,edited:!!d.edited,rows,draftId:d.id,source:ready[0]?.hand.source??'牌谱'}
 }
 function insert(rows,d,edited=false){
  const batch=d.id,file=d.name
  const added=new Set(),duplicates=new Set()
  for(const row of rows){
   if(row.status==='ready'){
    put({...row.hand,batch,file,batches:[{batch,file}],edited,note:'',tags:'',favorite:false})
    added.add(row.key)
   }else if(row.status==='duplicate')duplicates.add(row.key)
  }
  // Replaying a fully committed file must not create a phantom batch.
  // A mixed import owns every confirmed hand, including already stored hands.
  if(added.size||d.committed)for(const key of duplicates){
   if(added.has(key))continue
   const hand=find(key),links=refs(hand)
   if(!links.some(link=>link.batch===batch))put({...hand,batches:[...links,{batch,file}]})
  }
  if(added.size)d.committed=true
  return {batch,count:added.size}
 }
 function start(b){
  const {sample,hero}=b
  check(!sample||demo&&['demo','next'].includes(sample))
  check(!b.source||['PHH','auto','PokerStars'].includes(b.source),'请选择 PHH 或 PokerStars 英文牌谱。')
  const raw=sample?fixture(sample):b.raw
  check(validFile(raw),'请选择 4 MB 以内的非空 PokerStars 英文手牌历史或 PHH 牌谱。')
  const chosen=seat(b.seat)
  check(hero==null||typeof hero==='string','请核对本人昵称')
  const options=chosen?{seat:chosen}:clean(hero)?{hero:clean(hero)}:{}
  if(b.source&&b.source!=='auto')options.format=b.source
  if(sample==='demo'&&!known().length){
   insert(analyze(fixture('history'),{hero:'Hero'}).rows,{id:uuid(),name:'示例 · 历史场次'})
  }
  const name=sample?sample+'.phhs':clean(b.name,128)
  const old=list.find(d=>d.raw===raw&&JSON.stringify(d.options)===JSON.stringify(options))
  const d=old??{id:uuid(),raw,options,edited:false,repaired:[]}
  d.name=name||old?.name||'未命名牌谱'
  const result=preview(d)
  list=[d,...list.filter(x=>x.id!==d.id)]
  save(list)
  return result
 }
 function apply(path,b){
  const d=select(b.draftId)
  if(path==='discard'){
   save(list.filter(x=>x.id!==d.id))
   return {}
  }
  const {rows}=analyze(d.raw,d.options)
  d.repaired??=[]
  let result
  if(path==='repair'){
   check(Number.isInteger(b.index)&&b.index>=0&&!d.repaired.includes(b.index),'请选中尚未修复的记录')
   const original=rows[b.index]
   check(original&&['pending','failed'].includes(original.status)&&original.raw&&validFile(b.raw),'请选中待修复记录')
   const chosen=seat(b.seat)
   const format=pokerStarsHeader.test(original.raw.trimStart())?'PokerStars':'PHH'
   const fixed=analyze(b.raw,{...d.options,format,...(chosen?{seat:chosen}:{})}).rows
   check(fixed.length===1&&(!original.explicitId||fixed[0].id===original.id),'请只修复选中的这一手，保留原手号')
   check(fixed[0].status==='ready',fixed[0].issues.join(' · ')||'请核对座位及行动')
   result=insert(fixed,d,true)
   d.repaired.push(b.index)
   d.repairedKeys??={}
   d.repairedKeys[b.index]=fixed[0].key
  }else{
   const done=new Set(d.repaired)
   result=insert(rows.filter((row,i)=>!done.has(i)),d)
  }
  const {pending,failed,ready}=preview(d).counts
  if(!pending&&!failed&&!ready)list=list.filter(x=>x.id!==d.id)
  save(list)
  return result
 }
 function erase(b){
  check(['batch','hand',undefined].includes(b.kind),'请选择单手或批次')
  const batch=b.kind==='batch'
  if(batch)check(typeof b.batch==='string'&&b.batch.length>0,'请指定批次')
  const targets=batch?all().filter(h=>refs(h).some(x=>x.batch===b.batch)):[find(b.key)]
  check(targets.length,'未找到批次')
  const deleted=new Set()
  for(const h of targets){
   const other=batch?refs(h).filter(x=>x.batch!==b.batch):[]
   if(other.length)put({...h,...other[0],batches:other})
   else deleted.add(h.key)
  }
  // Scrub every matching original row from suspended drafts too. Keeping a
  // deleted row would silently change it from 'duplicate' to 'ready' on reopen.
  if(batch)list=list.filter(d=>d.id!==b.batch)
  if(deleted.size){
   for(const d of list){
    const {rows}=analyze(d.raw,d.options)
    const keep=rows.filter((row,i)=>!deleted.has(row.key)&&!deleted.has(d.repairedKeys?.[i]))
    if(keep.length===rows.length)continue
    const remaining=keep.filter(row=>!d.repaired?.includes(rows.indexOf(row))&&row.status!=='duplicate')
    d.raw=remaining.map((row,i)=>'['+i+']\n'+row.raw).join('\n')
    d.repaired=[];d.repairedKeys={}
   }
   list=list.filter(d=>d.raw)
   remove(deleted)
  }
  save(list)
  return {removed:deleted.size,retained:targets.length-deleted.size}
 }
 return {summary,read:id=>preview(select(id)),start,apply,erase}
}
