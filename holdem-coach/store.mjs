import {DatabaseSync} from 'node:sqlite'
import {randomUUID} from 'node:crypto'
import {readFileSync} from 'node:fs'
import {imports,clean,check,fail,validateOwner,expose} from './engine/imports.mjs'
export {fail}
const json=JSON.stringify
const fixture=name=>readFileSync(new URL('./fixtures/'+name+'.phhs',import.meta.url),'utf8')
export function database(file){
 const db=new DatabaseSync(file)
 db.exec(`PRAGMA busy_timeout=3000; PRAGMA secure_delete=ON;
 CREATE TABLE IF NOT EXISTS hands(owner TEXT,k TEXT,fp TEXT,body TEXT,batch TEXT,PRIMARY KEY(owner,k));
 CREATE TABLE IF NOT EXISTS answers(owner TEXT,id TEXT,k TEXT,body TEXT,PRIMARY KEY(owner,id));
 CREATE TABLE IF NOT EXISTS drafts(owner TEXT PRIMARY KEY,body TEXT);
 CREATE TABLE IF NOT EXISTS revisions(owner TEXT PRIMARY KEY,n INTEGER);`)
 const all=(sql,...params)=>db.prepare(sql).all(...params)
 const run=(sql,...params)=>db.prepare(sql).run(...params)
 function request(session,path,b={},post=false){
  validateOwner(session,b)
  const {tenant,user}=session
  const demo=b.zone==='sample'
  const owner=json([tenant,user,'holdem-coach',demo?'sample':'personal'])
  const revision=()=>db.prepare('SELECT n FROM revisions WHERE owner=?').get(owner)?.n??0
  const known=()=>all('SELECT k AS key,fp AS fingerprint FROM hands WHERE owner=?',owner)
  const hands=()=>all('SELECT body FROM hands WHERE owner=? ORDER BY rowid DESC',owner).map(x=>JSON.parse(x.body))
  const answers=()=>all('SELECT body FROM answers WHERE owner=? ORDER BY rowid',owner).map(x=>JSON.parse(x.body))
  const find=k=>{check(typeof k==='string');let row=db.prepare('SELECT body FROM hands WHERE owner=? AND k=?').get(owner,k);if(!row)fail(404,'手牌不存在或已删除');return JSON.parse(row.body)}
  const eraseDraft=()=>run('DELETE FROM drafts WHERE owner=?',owner)
  const manager=()=>imports({
   uuid:randomUUID,fixture,demo,known,find,all:hands,
   load:()=>JSON.parse(db.prepare('SELECT body FROM drafts WHERE owner=?').get(owner)?.body||'null'),
   save:list=>list.length?run('INSERT OR REPLACE INTO drafts VALUES(?,?)',owner,json(list)):eraseDraft(),
   put:h=>run('INSERT INTO hands VALUES(?,?,?,?,?) ON CONFLICT(owner,k) DO UPDATE SET body=excluded.body,batch=excluded.batch',owner,h.key,h.fingerprint,json(h),h.batch),
   remove:keys=>{
    for(const k of keys){
     run('DELETE FROM answers WHERE owner=? AND k=?',owner,k)
     run('DELETE FROM hands WHERE owner=? AND k=?',owner,k)
    }
   }
  })
  if(!post){
   if(path==='state'){
    const drafts=manager().summary()
    return {hands:hands().map(expose),records:answers(),drafts,pending:!!drafts.length,revision:revision()}
   }
   if(path==='draft')return manager().read(b.id??b.draftId)
   if(path==='export')return {schema:1,kind:b.kind,zone:demo?'sample':'personal',data:b.kind==='training'?answers():hands()}
   fail(404,'未知请求')
  }
  db.exec('BEGIN IMMEDIATE')
  try{
   if(b.revision!==revision())fail(409,'另一端已更新，请刷新后重试')
   let data={}
   if(path==='preview')data=manager().start(b)
   else if(['commit','repair','discard'].includes(path))data=manager().apply(path,b)
   else if(path==='note'){
    const h=find(b.key);Object.assign(h,{tags:clean(b.tags,150),note:clean(b.note,2000),favorite:b.favorite===true})
    run('UPDATE hands SET body=? WHERE owner=? AND k=?',json(h),owner,b.key)
   }else if(path==='answer'){
    const a=b.record
    check(a&&typeof a.id==='string'&&a.id.length<=100&&a.id&&json(a).length<32768)
    find(a.handKey)
    check(['demo','practice','retest','review','extra','hint'].includes(a.phase)&&['odds','read','size','action'].includes(a.topic))
    const record={...a,at:new Date().toISOString()}
    run('INSERT OR IGNORE INTO answers VALUES(?,?,?,?)',owner,a.id,a.handKey,json(record))
    data.record=JSON.parse(db.prepare('SELECT body FROM answers WHERE owner=? AND id=?').get(owner,a.id).body)
    if(data.record.handKey!==a.handKey)fail(409,'答题编号已属于另一手牌')
   }else if(path==='delete'){
    check(b.confirm===true)
    if(b.kind==='training')run('DELETE FROM answers WHERE owner=?',owner)
    else if(b.kind==='all'){
     run('DELETE FROM answers WHERE owner=?',owner);run('DELETE FROM hands WHERE owner=?',owner);eraseDraft()
    }else data=manager().erase(b)
   }else fail(404,'未知操作')
   run('INSERT INTO revisions VALUES(?,1) ON CONFLICT(owner) DO UPDATE SET n=n+1',owner)
   data.revision=revision();db.exec('COMMIT');return data
  }catch(e){db.exec('ROLLBACK');throw e}
 }
 return {request,close:()=>db.close()}
}
