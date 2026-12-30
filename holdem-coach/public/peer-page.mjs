// Signaling and deterministic offer selection adapted from shared-modules/xj3/meeting.html.
// Audio and an optional explicitly shared screen are the only tracks. No recording or input channel.
function rtc({rpc,alive,render,receiver,notify,projection}){
 const peers=new Map()
 let room,stream,share,disposed=false,sharing=false,after=0,onScreen=null
 async function stopSharing(tell=true){
   if(!sharing&&!share)return
   sharing=false
   const track=share;share=null
   if(track){track.onended=null;track.stop()}
   projection?.stop()
   for(const p of peers.values())p.videoSender.replaceTrack(null).catch(()=>{})
   if(tell&&alive())rpc('share',{enable:false}).catch(()=>{})
   render()
 }
 function closePeer(id){
   const p=peers.get(id);if(!p)return
   p.pc.close();p.audio.pause();p.audio.srcObject=null;p.audio.remove();peers.delete(id)
 }
 function stop(){
   disposed=true;stopSharing(false);stream?.getTracks().forEach(t=>t.stop())
   for(const id of peers.keys())closePeer(id)
   receiver.srcObject=null;receiver.hidden=true
 }
 const ok=()=>!disposed&&alive()
 const signal=(target,value)=>rpc('signal',{target,signal:JSON.stringify(value)})
 async function describe(pc,id,description){
   await pc.setLocalDescription(description)
   // Coalesce ICE candidates into the SDP, avoiding concurrent authenticated
   // directory reads for every network interface on each client.
   if(pc.iceGatheringState!=='complete')await new Promise(done=>{
    const finish=()=>{clearTimeout(t);pc.removeEventListener('icegatheringstatechange',changed);done()}
    const changed=()=>{if(pc.iceGatheringState==='complete')finish()}
    const t=setTimeout(finish,3000)
    pc.addEventListener('icegatheringstatechange',changed);changed()
   })
   if(ok()&&peers.get(id)?.pc===pc)await signal(id,{description:pc.localDescription})
 }
 async function connect(id){
   const pc=new RTCPeerConnection({iceServers:room.iceServers||[]})
   const audio=document.createElement('audio');audio.autoplay=true;document.body.append(audio)
   const p={pc,audio,candidates:[]};peers.set(id,p)
   pc.onconnectionstatechange=()=>{if(ok())render()}
   pc.ontrack=e=>{
     if(!ok())return
     if(e.track.kind==='audio'){
       audio.srcObject=new MediaStream([e.track]);audio.play().catch(()=>notify('请点页面播放声音'))
     }else{
       p.screen=new MediaStream([e.track])
       e.track.onunmute=()=>{if(ok())updateScreen()}
     }
   }
   pc.addTrack(stream.getAudioTracks()[0],stream)
   p.videoSender=pc.addTransceiver('video',{direction:'sendrecv'}).sender
   if(room.selfId<id){
     await describe(pc,id,await pc.createOffer())
   }
 }
 async function receive({source,signal:raw}){
   const p=peers.get(source)
   if(!p||!ok())return
   const value=JSON.parse(raw)
   if(value.candidate){
    if(p.pc.remoteDescription)await p.pc.addIceCandidate(value.candidate)
    else p.candidates.push(value.candidate)
   }else if(value.description){
    await p.pc.setRemoteDescription(value.description)
    for(const c of p.candidates)await p.pc.addIceCandidate(c)
    p.candidates=[]
    if(value.description.type==='offer'){
     await describe(p.pc,source,await p.pc.createAnswer())
    }
   }
 }
 function updateScreen(){
  const incoming=room.share&&room.share!==room.selfId?peers.get(room.share)?.screen:null
  if(incoming!==onScreen){onScreen=incoming;receiver.srcObject=incoming||null;receiver.hidden=!incoming;if(incoming)receiver.play().catch(()=>notify('请点画面播放'))}
 }
 async function refresh(r){
   if(!ok())return
   room=r
   const active=room.participants.filter(m=>m.state==='joined'&&m.id!==room.selfId).map(m=>m.id)
   if(sharing&&(active.length!==1||r.share!==r.selfId))await stopSharing(false)
   for(const id of peers.keys())if(!active.includes(id))closePeer(id)
   for(const id of active)if(!peers.has(id))await connect(id)
   for(const s of room.signals||[]){await receive(s);after=s.index}
   updateScreen();if(sharing)projection?.pulse()
 }
 async function screen(){
  if(sharing)return stopSharing()
  if(peers.size!==1||!ok())throw Error('请先与一名已接受邀请的成员建立通话。')
  const [p]=peers.values()
  if(p.pc.connectionState!=='connected')throw Error('语音连接成功后再共享。')
  // A direct user gesture opens the system picker; do not send until the server reconfirms.
  let track
  try{
    if(projection){
      const okToAsk=await rpc('share',{enable:true})
      if(!ok()||okToAsk.share!==room.selfId)throw Error('看屏权限已失效。')
      track=await projection.start()
    }else track=(await navigator.mediaDevices.getDisplayMedia({video:true,audio:false})).getVideoTracks()[0]
    const r=await rpc('share',{enable:true})
    if(!ok()||p!==peers.values().next().value||r.share!==room.selfId)throw Error('对方已离开。')
    await p.videoSender.replaceTrack(track)
    share=track;sharing=true;track.onended=()=>stopSharing();render()
  }catch(e){track?.stop();projection?.stop();if(ok())rpc('share',{enable:false}).catch(()=>{});throw e}
 }
 return {after:()=>after,sharing:()=>sharing,screen,stop,refresh,
  async begin(){
   stream=await navigator.mediaDevices.getUserMedia({audio:{echoCancellation:true,noiseSuppression:true},video:false})
   if(!ok()){stop();return false}
   return true
  },
  muted:()=>!stream?.getAudioTracks()[0]?.enabled,
  mute(){const t=stream?.getAudioTracks()[0];if(t){t.enabled=!t.enabled;render()}},
  connected:()=>[...peers.values()].some(p=>p.pc.connectionState==='connected'),
  failed:()=>[...peers.values()].some(p=>p.pc.connectionState==='failed'),
  play(){for(const p of peers.values())p.audio.play().catch(()=>{})}
 }
}

export function peerPage(root,api,mode,options={}){
 let room=null,media=null,timer,disposed=false,nonce='',seq=0
 const node=(p,t,label,c)=>{const b=document.createElement(t);if(label)b.textContent=label;if(c)b.className=c;p.append(b);return b}
 node(root,'style','.peer-panel{display:grid;gap:10px;min-width:0;color:#142947}.peer-panel :is(button,input){padding:8px;min-height:44px;min-width:0;max-width:100%;font:inherit;border-radius:12px;background:white;border:1px solid #c8daf8;color:#2155d9;overflow-wrap:anywhere}.peer-panel p{overflow-wrap:anywhere}.peer-panel button:disabled{opacity:.6}.peer-panel .peer-tools{display:flex;gap:6px;flex-wrap:wrap}.peer-panel>small{line-height:1.5;font-size:13px;color:#516580}.peer-panel section{max-height:25vh;overflow:auto}.peer-panel .hj-email{display:grid;grid-template-columns:minmax(0,1fr) 44px 44px;gap:4px}.peer-panel .hj-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:5px}.peer-panel .hj-email input{width:100%;color:#142947}')
 const panel=node(root,'div',null,'peer-panel')
 const message=node(root,'p');message.setAttribute('role','status')
 const notify=t=>{if(!disposed)message.textContent=t}
 function btn(p,label,fn){
   const b=node(p,'button',label);b.type='button'
   b.onclick=async()=>{
    if(disposed||b.disabled)return
    b.disabled=true;notify('')
    try{await fn()}catch(e){notify(e.message||'当前服务不可用。')}finally{b.disabled=false}
   };return b
 }
 const call=(op,extra={})=>api('peer',{op,...extra})
 async function rpc(op,extra){
  // A network hang must not leave an already negotiated peer stream alive
  // beyond the membership heartbeat, even if the fetch is still pending.
  let deadline
  try{
   return await Promise.race([call(op,{id:room.id,nonce,...extra}),new Promise((_,reject)=>{
    deadline=setTimeout(()=>reject(Error('会话校验超时，已停止媒体传输。')),12000)
   })])
  }finally{clearTimeout(deadline)}
 }
 const receiver=node(root,'video');receiver.hidden=true;receiver.autoplay=true;receiver.playsInline=true
 receiver.muted=true;receiver.style.width='100%';receiver.onclick=()=>receiver.play()
 const alive=()=>!disposed
 function stopAudio(){
   if(media){const old=media;media=null;old.stop();rpc('hangup').catch(()=>{});nonce=''}
 }
 function clear(){
  seq++;clearTimeout(timer);stopAudio();panel.replaceChildren()
 }
 function dispose(){
  if(disposed)return
  disposed=true;clear()
  document.removeEventListener('visibilitychange',hidden)
  window.removeEventListener('pagehide',dispose)
 }
 function hidden(){if(document.hidden&&!options.projection?.choosing()){dispose();options.dismiss?.()}}
 document.addEventListener('visibilitychange',hidden)
 window.addEventListener('pagehide',dispose)
 panel.onclick=()=>media?.play()
 let currentInbox
 async function inbox(){
   clear();room=null
   const epoch=seq
   try{currentInbox=await call('inbox')}catch{notify('当前未连接已授权的个人会话服务。');return}
   if(disposed||epoch!==seq)return
   const {rooms}=currentInbox
   if(rooms.length){
    node(panel,'b','我的会话与邀请')
    for(const r of rooms){
     const row=node(panel,'div',null,'hj-grid')
     node(row,'span',r.name+(r.voice?' · 通话中':r.pending?' · 待加入':''))
     btn(row,r.pending?'接受邀请':'进入会话',async()=>open(await call(r.pending?'accept':'poll',{id:r.id})))
     if(r.pending)btn(row,'拒绝',async()=>{await call('decline',{id:r.id});await inbox()})
    }
   }
   btn(panel,'刷新邀请',inbox)
   if(mode==='screen')node(panel,'p','只读看屏须在双方加入的双人语音通话内由分享人主动开启。')
   invite(panel)
 }
 function invite(p){
   node(p,'b',room?'邀请参会':'邀请成员')
   const tabs=node(p,'div',null,'hj-grid'),rows=node(p,'div')
   const add=(mail='')=>{
    if(rows.children.length>=6)return
    const line=node(rows,'div',null,'hj-email')
    const field=node(line,'input');field.type='email';field.required=true;field.placeholder='对方绑定邮箱';field.value=mail
    field.setAttribute('aria-label','对方绑定邮箱')
    btn(line,'＋',()=>add());btn(line,'−',()=>{if(rows.children.length>1)line.remove()})
   }
   btn(tabs,'对方注册邮箱',()=>{rows.replaceChildren();add()})
   btn(tabs,'历史记录',()=>{
    rows.replaceChildren()
    for(const mail of currentInbox.history)btn(rows,mail,()=>{rows.replaceChildren();add(mail)})
    if(!currentInbox.history.length)node(rows,'p','暂无邀请记录')
   })
   add()
   btn(p,'发送邀请',async()=>{
    const inputs=[...rows.querySelectorAll('input')]
    if(!inputs.length||inputs.some(f=>!f.reportValidity()))return
    const emails=inputs.map(f=>f.value.trim().toLowerCase())
    if(new Set(emails).size!==emails.length)throw Error('邮箱重复，请核对。')
    const answer=await call('invite',{id:room?.id,emails})
    if(disposed)return
    currentInbox.history=[...new Set([...emails,...currentInbox.history])]
    if(room){room=answer;render();rows.replaceChildren();add()}else open(answer)
    notify('已发出站内邀请。对方可在对话的邀请成员页查看。')
   })
   node(p,'small','仅限同租户已获授权的注册成员。只发站内邀请，不共享已有 AI 消息、牌局和账户权益。')
 }
 let people,lines,tools,participantsKey=''
 function render(){
  if(!room||disposed||!people)return
  const key=JSON.stringify([room.participants,room.share,media?.connected(),media?.muted(),media?.sharing(),media?.failed()])
  if(key!==participantsKey){
   participantsKey=key;people.replaceChildren()
   for(const m of room.participants){
    const text=m.id===room.selfId?'我':m.name
    node(people,'p',text+' · '+({ringing:'待加入',accepted:'已加入',joined:'语音中'})[m.state])
    if(room.owner&&m.id!==room.selfId)btn(people,'移除 '+text,async()=>{room=await rpc('remove',{target:m.id});render()})
   }
   tools.replaceChildren()
   if(media){
    node(tools,'b',media.connected()?'通话中':media.failed()?'连接失败，请退出后重试':'等待语音连接')
    btn(tools,media.muted()?'取消静音':'静音',()=>media.mute())
    btn(tools,'退出通话',()=>{stopAudio();render()})
    if(media.connected()&&room.participants.filter(p=>p.state==='joined').length===2){
     btn(tools,media.sharing()?'停止共享':'共享我的屏幕',()=>media.screen())
    }
   }else btn(tools,'加入语音通话',start)
  }
  lines.replaceChildren()
  for(const line of room.lines)node(lines,'p',line.name+'　'+line.text)
 }
 async function start(){
  if(media)return
  const epoch=seq
  const audio=rtc({rpc,alive:()=>alive()&&seq===epoch,render,notify,receiver,projection:options.projection})
  try{
   if(!await audio.begin())return
   nonce=crypto.randomUUID()
   const r=await rpc('join')
   if(disposed||epoch!==seq){audio.stop();return}
   media=audio;room=r;render()
  }catch(e){audio.stop();nonce='';throw Error('未能加入通话，请核对麦克风和会话权限。')}
 }
 function open(r){
  if(disposed)return
  clear();room=r;participantsKey=''
  const epoch=seq
  node(panel,'b','会议成员')
  people=node(panel,'section');tools=node(panel,'div',null,'peer-tools')
  lines=node(panel,'section')
  const field=node(panel,'input');field.placeholder='发给本次会话成员';field.maxLength=1000
  btn(panel,'发送给成员',async()=>{if(!field.value.trim())return;room=await rpc('post',{text:field.value});field.value='';render()})
  if(room.owner)invite(panel)
  btn(panel,room.owner?'结束会话':'退出会话',async()=>{await rpc('leave');await inbox()})
  render()
  async function poll(){
   if(disposed||seq!==epoch)return
   if(!media&&nonce){timer=setTimeout(poll,350);return}
   const now=media
   try{
    const latest=await rpc('poll',{after:now?.after()||0})
    if(disposed||seq!==epoch||media!==now)return
    room=latest;await now?.refresh(room);render()
   }catch{
    if(!disposed&&seq===epoch&&now===media){clear();room=null;notify('会话已结束或授权已变化。');btn(panel,'返回邀请',inbox)}
    return
   }finally{
    if(!disposed&&seq===epoch)timer=setTimeout(poll,media?750:1700)
   }
  }
  timer=setTimeout(poll,600)
 }
 void inbox()
 return {dispose}
}
