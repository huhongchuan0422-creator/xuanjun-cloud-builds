// Native clients load packaged assets under a private HTTPS virtual origin.
// No browser-visible credentials, identity claims or external navigation.
import {withBid} from './entry.js'

const view=document.querySelector('section')
const pending=new Map()
let id=0,active=true,screen
const windows=window.chrome?.webview
const deliver=({data})=>{
  if(typeof data==='string') data=JSON.parse(data)
  pending.get(data.id)?.(data)
}
let port
if(windows) windows.addEventListener('message',deliver)
else window.addEventListener('message',e=>{
  if(!active||port||e.data!=='bid-ready'||!e.ports?.[0]||window.top!==window)return
  port=e.ports[0]
  port.onmessage=deliver
  start()
})
function request(path,data,{signal}={}){
  return new Promise((resolve,reject)=>{
    const key=++id
    function clear(){
      pending.delete(key)
      signal?.removeEventListener('abort',abort)
    }
    function abort(){clear();reject(new DOMException('已取消','AbortError'))}
    if(!active||signal?.aborted)return abort()
    signal?.addEventListener('abort',abort,{once:true})
    pending.set(key,({status,body})=>{
      clear()
      if(status===200)return resolve(body)
      reject(Object.assign(new Error(body?.error||'请求未完成，请先查询原记录'),{status,detail:body?.detail}))
    })
    try{
      const message=JSON.stringify({id:key,path,data})
      if(windows)windows.postMessage(message)
      else port.postMessage(message)
    }catch(err){clear();reject(err)}
  })
}
function close(){
  active=false
  port?.close()
  screen?.dispose()
  pending.clear()
  ;(view.shadowRoot||view).textContent='请从当前工作区重新打开有权办理的项目。'
}
window.addEventListener('pagehide',close,{once:true})
async function start(){
try{
  const ctx=await request('/api/bid/context',{})
  if(!active||!ctx?.project||ctx.version==null)throw Error()
  const scope=Object.freeze({project:ctx.project,feature:'bid',version:String(ctx.version)})
  const mount=withBid({request,authorize:s=>active&&s===scope,onDenied:close})
  view.textContent=''
  screen=mount(view,scope,()=>false)
}catch{close()}
}
if(windows)start()
else setTimeout(()=>{if(active&&!port)close()},15000)
