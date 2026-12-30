import {peerPage} from './peer-page.mjs'
const main=document.querySelector('main')
window.addEventListener('message',async e=>{
 if(!e.ports?.length||e.data!=='meeting')return
 const wire=e.ports[0],pending=new Map()
 let serial=0,binding='',app,waiting=null,screen=null,epoch=0
 const mode=location.hash.slice(1)
 document.querySelector('header b').textContent=mode==='invite'?'邀请成员':mode==='screen'?'看屏协助':'会议通话'
 const send=b=>wire.postMessage(JSON.stringify(b))
 function request(path,body){
   return new Promise((resolve,reject)=>{
     const id=++serial
     const timer=setTimeout(()=>{pending.delete(id);reject(Error('个人会话连接超时。'))},16000)
     pending.set(id,{resolve,reject,timer})
     send({serial:id,binding,path,body})
   })
 }
 function stop(reason){
  if(waiting){clearTimeout(waiting.timer);waiting.reject(Error(reason||'已取消共享'));waiting=null}
  if(screen){screen.track.stop();screen=null}
  ++epoch
 }
 const projection={
   start(){
    return new Promise((resolve,reject)=>{
     waiting={resolve,reject,timer:setTimeout(()=>{stop('未收到共享授权。');send({op:'stop'})},25000)}
     send({op:'project'})
    })
   },
   choosing(){return true}, // Native onStop closes this whole window except during system approval.
   pulse(){},
   stop(){stop();send({op:'stop'})}
 }
 function dismiss(){app?.dispose();send({op:'dismiss'})}
 document.querySelector('#back').onclick=dismiss
 wire.onmessage=event=>{
   const r=JSON.parse(event.data)
   if(r.op==='frame'){
     if(!r.image){
      const old=screen?.track
      stop('系统屏幕共享已停止。')
      old?.dispatchEvent(new Event('ended'));return
     }
     if(!waiting&&!screen)return
     const img=new Image(),stamp=epoch
     img.onload=()=>{
      if(stamp!==epoch)return
      if(!screen&&waiting){
        const canvas=document.createElement('canvas')
        canvas.width=img.naturalWidth;canvas.height=img.naturalHeight
        screen={canvas,track:canvas.captureStream(5).getVideoTracks()[0]}
        clearTimeout(waiting.timer);waiting.resolve(screen.track);waiting=null
      }
      if(screen)screen.canvas.getContext('2d').drawImage(img,0,0,screen.canvas.width,screen.canvas.height)
     }
     img.src='data:image/jpeg;base64,'+r.image;return
   }
   const task=pending.get(r.serial)
   if(!task)return
   clearTimeout(task.timer);pending.delete(r.serial)
   if(r.status===200)task.resolve(r.data)
   else task.reject(Error(r.data?.error||'个人会话暂不可用，请核对账号和项目权限。'))
 }
 try{
   const user=await request('session')
   binding=encodeURIComponent(JSON.stringify(user))
   app=peerPage(main,(path,body)=>request(path,body),mode,{projection,dismiss})
 }catch{main.textContent='当前未连接已授权的个人会话服务。'}
},{once:true})