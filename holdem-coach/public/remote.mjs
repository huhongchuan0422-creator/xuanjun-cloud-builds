// Only the native HTTP client owns the login cookie. Android sends no
// device records when switching libraries. Only explicit imports can add data.
let serial=0
export async function accountLibrary(port,identity,onDenied){
 if(!port||identity.localTest)throw Error('请登录统一账号后再打开账号牌库。')
 let binding='',disposed=false
 const pending=new Map()
 function receive(event){
  let reply
  try{reply=JSON.parse(event.data)}catch{return}
  const q=pending.get(reply.serial)
  if(!q)return
  pending.delete(reply.serial);clearTimeout(q.timer)
  if(reply.status===200&&reply.data)q.resolve(reply.data)
  else{
   const expired=reply.status===401
   const e=Error(expired?'账号牌库授权已变化':reply.data?.error||(reply.status===403?'无权执行此操作':'账号牌库暂不可用，请检查服务连接。'))
   e.status=reply.status
   q.reject(e)
   if(expired&&binding)onDenied()
  }
 }
 port.addEventListener('message',receive)
 port.start()
 function dispose(){
  disposed=true
  port.removeEventListener('message',receive)
  for(const q of pending.values()){clearTimeout(q.timer);q.reject(new DOMException('离开账号牌库','AbortError'))}
  pending.clear()
 }
 function request(path,body){
  if(disposed)throw new DOMException('已离开','AbortError')
  return new Promise((resolve,reject)=>{
   const id=++serial
   const timer=setTimeout(()=>{pending.delete(id);reject(Error('连接超时，请重新打开牌库核对操作结果。'))},45000)
   pending.set(id,{resolve,reject,timer})
   try{port.postMessage(JSON.stringify({kind:'library',serial:id,path,body,binding}))}
   catch(e){clearTimeout(timer);pending.delete(id);reject(e)}
  })
 }
 try{
  const who=await request('session')
  if(who.user!==identity.user||!who.tenant||!who.sessionRef||!who.grantVersion||who.localTest)throw Error('登录账号与牌库不匹配。')
  binding=encodeURIComponent(JSON.stringify(who))
  return {request,dispose,verify:async()=>{
   try{
    if(encodeURIComponent(JSON.stringify(await request('session')))!==binding)throw Error('授权发生变化')
    return true
   }catch{if(!disposed)onDenied();return false}
  }}
 }catch(e){dispose();throw e}
}