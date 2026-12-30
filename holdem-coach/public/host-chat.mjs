// Adapted from general-app-review-current/review.js and the shared workbench composer.
// Threads belong to this mounted project session. They never enter device storage.
export function assistantPage(view,{signal,api,session,close,fullscreen,openSettings,navigate},memory,service,icon){
  fullscreen()
  view.className='hj'
  const el=(p,t,m,c)=>{const e=document.createElement(t);if(m!=null)e.textContent=m;if(c)e.className=c;p.append(e);return e}
  const button=(p,label,fn,c)=>{const e=el(p,'button',label,c);e.type='button';e.onclick=fn;return e}
  const symbols={
    menu:'M4 6h16M4 12h16M4 18h16',
    call:'M4 3l3-1 4 5-2 3a17 17 0 0 0 5 5l3-2 5 4-1 3q-1 3-6 1A23 23 0 0 1 3 9Q1 5 4 3Z',
    plus:'M3 12h18M12 3v18',
    voice:'M9 5a3 3 0 0 1 6 0v7a3 3 0 0 1-6 0ZM5 11a7 7 0 0 0 14 0M12 18v4M8 22h8',
    send:'M12 20V4M5 11l7-7 7 7'
  }
  function glyph(p,name,label,fn){
    const b=button(p,null,fn,'hj-icon')
    b.setAttribute('aria-label',label)
    const svg=icon('settings');svg.querySelector('path').setAttribute('d',symbols[name]);svg.setAttribute('stroke-width','1.4');b.append(svg)
    return b
  }
  const top=el(view,'header')
  glyph(top,'menu','打开导航',menu)
  el(top,'strong','对话')
  glyph(top,'call','会议通话',meeting)
  const main=el(view,'main'),strip=el(main,'div',null,'hj-members')
  button(strip,'邀请成员',()=>invite('邀请成员'))
  const feed=el(main,'div',null,'hj-feed');feed.role='log'
  const status=el(main,'div',null,'hj-status');status.role='status'
  const attachments=el(main,'div',null,'hj-files')
  const form=el(main,'form'),files=el(form,'input')
  files.type='file';files.accept='.txt,text/plain';files.multiple=true;files.hidden=true
  const attach=glyph(form,'plus','附件',()=>files.click())
  const text=el(form,'textarea');text.setAttribute('aria-label','消息');text.rows=1;text.maxLength=1000;text.placeholder='向玄钧 AI 新发消息'
  let speech,busy=false,available=false,client,historyMode='all'
  const mic=glyph(form,'voice','语音转文字',voice)
  const send=glyph(form,'send','发送',()=>form.requestSubmit())
  const quick=el(main,'div',null,'hj-quick')
  button(quick,'看屏协助',screen)
  button(quick,'@AI',()=>insert(text.value.includes('@玄钧AI新')?text.value:'@玄钧AI新 '+text.value))
  button(quick,'我要开发',development)
  const dock=el(view,'nav')
  for(const [k,label] of [['dashboard','主页'],['library','牌局库'],['assistant','玄钧AI新'],['settings','设置']]){
    const b=button(dock,label,()=>{if(k==='assistant')return;if(k==='settings')openSettings();else{close();navigate?.(k)}})
    b.prepend(icon(k));if(k==='assistant')b.setAttribute('aria-current','page')
  }
  const sheet=el(view,'dialog');sheet.setAttribute('aria-labelledby','hj-title')
  function modal(title,kind=''){
    sheet.replaceChildren();sheet.className=kind
    el(sheet,'h3',title).id='hj-title'
    const x=button(sheet,'×',()=>sheet.close(),'hj-x');x.setAttribute('aria-label','关闭')
    const body=el(sheet,'div')
    if(!sheet.open)sheet.showModal()
    return body
  }
  sheet.oncancel=e=>{e.preventDefault();e.stopPropagation();sheet.close()}
  function fresh(){return {rows:[],draft:'',files:[],group:'all'}}
  let thread=fresh(),epoch=0,disposed=false
  const alive=()=>!signal.aborted&&!disposed
  function update(){
    const ready=!!text.value.trim()||thread.files.length>0
    send.hidden=!ready;mic.hidden=ready
    send.disabled=attach.disabled=mic.disabled=text.disabled=busy||!available
    for(const b of quick.querySelectorAll('button'))b.disabled=busy||!available
    text.style.height='44px';text.style.height=Math.min(112,Math.max(44,text.scrollHeight))+'px'
  }
  function draw(){
    feed.replaceChildren();attachments.replaceChildren();text.value=thread.draft
    if(!thread.rows.length)el(feed,'p','你好，今天想一起做什么？','hj-bot')
    for(const r of thread.rows)el(feed,'p',r.display,r.bot?'hj-bot':'hj-self')
    for(const f of thread.files)button(attachments,f.name+' ×',()=>{if(!busy){thread.files=thread.files.filter(x=>x!==f);draw()}})
    update();feed.scrollTop=feed.scrollHeight
  }
  function select(t){
    if(busy||!available)return
    memory.current=thread=t;draw();sheet.close()
  }
  function newThread(){if(!busy&&available){const t=fresh();memory.list.unshift(t);select(t)}}
  function menu(){
    const body=modal('玄钧AI新','hj-drawer')
    button(body,'新建对话',newThread).disabled=busy||!available
    button(body,'聊天记录',history).disabled=busy||!available
    button(body,'返回牌库',close)
  }
  function history(){
    if(!available||busy)return
    const body=modal('聊天记录','hj-history'),bar=el(body,'div',null,'hj-grid')
    for(const [k,t] of [['all','全部'],['archive','已归档'],['trash','最近删除'],['project','德州扑克私教']]){
      button(bar,t,()=>{historyMode=k;history()}).setAttribute('aria-pressed',String(k===historyMode))
    }
    const rows=memory.list.filter(t=>t.group===historyMode&&(t.rows.length||t.draft))
    if(!rows.length)el(body,'p','暂无聊天记录')
    for(const t of rows){
      const line=el(body,'div',null,'hj-thread')
      const title=(t.rows[0]?.display||t.draft).slice(0,40)
      if(historyMode==='trash')el(line,'span',title)
      else button(line,title,()=>select(t))
      button(line,historyMode==='trash'?'恢复':'管理',()=>{
        const next=historyMode==='trash'?[['all','恢复']]:[
          historyMode==='project'?['all','移出项目']:['project','移入项目'],
          historyMode==='archive'?['all','取消归档']:['archive','归档'],['trash','删除']]
        const dest=modal('聊天记录')
        for(const [group,label] of next)button(dest,label,()=>{
          if(busy)return
          t.group=group
          if(t===thread&&group==='trash')newThread()
          history()
        })
      })
    }
    el(body,'p','仅保存本次项目会话的聊天记录。')
  }
  function insert(s){
    if(busy||!available||!alive())return
    text.value=thread.draft=s.slice(0,1000);update();text.focus();text.setSelectionRange(text.value.length,text.value.length)
  }
  function development(){
    const grid=el(modal('我要开发','hj-develop'),'div',null,'hj-grid')
    for(const name of ['改功能','加功能','开发新工具','开发新系统'])button(grid,name,()=>{
      sheet.close();insert(name+'：'+text.value.replace(/^(改功能|加功能|开发新工具|开发新系统)：/,''))
    })
  }
  function voice(){
    const SR=window.SpeechRecognition||window.webkitSpeechRecognition
    if(!available||!SR){el(modal('语音转文字'),'p','当前环境未提供语音识别。');return}
    const body=modal('语音转文字')
    el(body,'p','授权后使用系统语音识别，文字回填至草稿。')
    button(body,'开始识别',()=>{
      if(speech)return
      const sr=speech=new SR();sr.lang='zh-CN'
      sr.onresult=e=>{if(!signal.aborted&&speech===sr){insert(text.value+e.results[0][0].transcript);sheet.close()}}
      sr.onerror=()=>{if(!signal.aborted&&speech===sr)status.textContent='未收到语音，请检查麦克风权限。'}
      sr.onend=()=>{if(speech===sr)speech=null}
      try{sr.start()}catch{stopSpeech();status.textContent='未能启动语音识别，请检查系统权限。'}
    })
  }
  function stopSpeech(){const s=speech;speech=null;s?.abort()}
  sheet.addEventListener('close',stopSpeech)
  let peers
  function stopPeers(){peers?.dispose();peers=null}
  sheet.addEventListener('close',stopPeers)
  async function peerRoom(title,mode){
    stopPeers()
    const body=modal(title,'hj-peer')
    try{
      const {peerPage}=await import('./peer-page.mjs')
      if(!sheet.open||!body.isConnected||!alive())return
      peers=peerPage(body,api,mode,{dismiss:()=>sheet.close()})
    }catch{
      if(alive())el(body,'p','当前会话不可用，请稍后重试。')
    }
  }
  function invite(title){return peerRoom(title,'invite')}
  function meeting(){return peerRoom('会议通话','meeting')}
  function screen(){return peerRoom('看屏协助','screen')}
  files.onchange=()=>{
    const selected=Array.from(files.files);files.value=''
    if(!available||busy||!alive())return
    if(thread.files.length+selected.length>3){status.textContent='每次最多添加 3 个附件。';return}
    thread.files.push(...selected);draw()
  }
  text.oninput=()=>{thread.draft=text.value;update()}
  function revoke(){
    memory.current=null;memory.list=[];memory.scope=null;available=false;thread=fresh()
    stopSpeech();sheet.close();sheet.replaceChildren();files.value='';draw()
  }
  form.onsubmit=async e=>{
    e.preventDefault()
    if(!available||busy||signal.aborted)return
    const seq=epoch
    busy=true;update()
    try{
      if(thread.files.some(f=>!/[.]txt$/i.test(f.name)||f.size>4096)){status.textContent='当前对话仅能发送每个不超过 4 KB 的 TXT 文件。';return}
      let contents
      try{
        contents=await Promise.all(thread.files.map(async f=>new TextDecoder('utf-8',{fatal:true}).decode(await f.arrayBuffer())))
      }catch{
        if(alive()&&seq===epoch)status.textContent='请选择 UTF-8 编码的 TXT 文件。附件未发送。'
        return
      }
      if(!alive()||seq!==epoch||!available)return
      if(contents.some(v=>!v.trim()||v.includes('\u0000'))){status.textContent='附件为空或含二进制数据，请核对文件。';return}
      const input=[text.value,...contents].join('\n').trim()
      if(!input||input.length>1000){status.textContent='正文与附件合计需为 1 至 1000 字。';return}
      if(!alive()||seq!==epoch||!available)return
      // Keep the same two-turn window as the shared composer, excluding the
      // attachment-bearing question AND its reply, which may echo private data.
      const turns=thread.rows.filter(r=>!r.attachment).slice(-4).map(r=>r.display)
      while(turns.length&&turns.join('').length+input.length>1100)turns.splice(0,2)
      turns.push(input);status.textContent='正在等待回复…'
      const r=await (client?client.send(turns):api('xj/assistant',{turns}))
      if(!alive()||seq!==epoch||!available)return
      if(!r?.answer)throw Error()
      const attachment=!!thread.files.length
      thread.rows.push({display:[text.value,...thread.files.map(f=>'[附件：'+f.name+']')].join('\n').trim(),attachment},{display:r.answer,attachment,bot:true})
      thread.draft='';thread.files=[];status.textContent='';draw()
    }catch{if(alive()&&seq===epoch){revoke();status.textContent='未收到可核对的回复，请重新打开对话。'}}
    finally{busy=false;if(alive())update()}
  }
  function suspend(){
    ++epoch;available=false;stopSpeech();sheet.close();sheet.replaceChildren()
    feed.replaceChildren();attachments.replaceChildren();text.value='';files.value=''
    status.textContent='正在核对项目权限…';update()
  }
  async function verify(){
    const seq=epoch
    try{
      const x=await api('xj/assistant')
      if(!alive()||seq!==epoch)return
      client=x.mode==='same-origin'?service(session,signal):null
      const allowed=x.connected&&x.enabled&&(!client||await client.check())
      if(!alive()||seq!==epoch)return
      const binding=JSON.stringify([session.tenant,session.user,session.sessionRef,session.grantVersion,client?.scope??x.scope??null])
      if(memory.scope!==binding)revoke()
      available=!!allowed
      if(!available)revoke()
      else{
        memory.scope=binding
        if(!memory.current){memory.current=fresh();memory.list=[memory.current]}
        thread=memory.current
      }
      status.textContent=available?'':x.connected?'当前项目未配置对话服务。':'当前会话未连接统一账号，请在已授权的玄钧工作区打开。'
      draw()
    }catch{if(alive()&&seq===epoch){revoke();status.textContent='暂时无法核对对话权限。'}}
  }
  function visibility(){
    suspend()
    if(!document.hidden)void verify()
  }
  document.addEventListener('visibilitychange',visibility)
  visibility()
  return {dispose(){
    stopPeers();disposed=true;document.removeEventListener('visibilitychange',visibility)
    stopSpeech();sheet.close();thread.files=[];text.value=''
  }}
}
