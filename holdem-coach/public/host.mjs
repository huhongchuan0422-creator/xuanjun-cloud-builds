import {assistantPage} from './host-chat.mjs'
import {createAccountWorkspace} from './xj3/account-workspace.js'

const paths = {
  dashboard:'M3 10 12 3l9 7v10a1 1 0 0 1-1 1h-5v-7H9v7H4a1 1 0 0 1-1-1z',
  library:'M6 3h14a1 1 0 0 1 1 1v16H6a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z M3 17a3 3 0 0 1 3-3h15 M8 8h8',
  assistant:'M7 19l-4 3V7a4 4 0 0 1 4-4h10a4 4 0 0 1 4 4v8a4 4 0 0 1-4 4H7z M7 11h1m3 0h1m3 0h1',
  settings:'M10 2h4l1 3 2 1 3-.3 2 4-2 2v2l2 2-2 3.5-3-.4-2 1-1 2h-4l-1-2-2-1-3 .4L2 16l2-2v-2L2 9.7l2-4 3 .3 2-1z M15.5 12a3.5 3.5 0 1 1-7 0 3.5 3.5 0 1 1 7 0',
  wallet:'M20 8H5a2 2 0 0 1 0-4l12-2v6M3 6v13a2 2 0 0 0 2 2h15V8m1 4h-5v5h5z',
  eco:'M13 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0 M2 21v-1a7 6 0 0 1 14 0v1 M17 5a4 4 0 0 1 0 7 M18 15a5 5 0 0 1 4 5'
}
function icon(key){
  const ns='http://www.w3.org/2000/svg', svg=document.createElementNS(ns,'svg')
  const path=document.createElementNS(ns,'path')
  for(const [k,v] of Object.entries({width:20,height:20,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor','stroke-width':1.9,'stroke-linecap':'round','stroke-linejoin':'round','aria-hidden':true}))svg.setAttribute(k,v)
  path.setAttribute('d',paths[key]);svg.append(path);return svg
}
function add(parent,tag,txt,cls){
  const e=document.createElement(tag)
  if(txt!=null)e.textContent=txt
  if(cls)e.className=cls
  parent.append(e)
  return e
}
function button(parent,txt,run,cls='hc-button'){
  const b=add(parent,'button',txt,cls)
  b.type='button';b.onclick=run;return b
}
function note(parent,msg){
  const el=add(parent,'p',msg,'hc-meta');el.role='status';return el
}
const missing='当前会话未连接统一账号，请在已授权的玄钧工作区打开。'
function ledger(view,{signal},api,key){
  const load=async()=>{
    view.replaceChildren()
    const status=note(view,'正在读取本人账户…')
    try{
      const result=await api('xj/'+key)
      if(signal.aborted)return
      if(!result.connected){status.textContent=missing;return}
      status.textContent=result.rows.length?'统一账号 · 本人记录':'暂无可显示的记录。'
      for(const {label,value} of result.rows){
        const row=add(view,'div',null,'hc-row')
        add(row,'span',label);add(row,'strong',value)
      }
    }catch{
      if(signal.aborted)return
      status.textContent='暂时无法核对统一账户，请检查登录状态。'
      button(view,'重新读取',load)
    }
  }
  void load()
}
// Conversation tab proofs belong to the actual same-origin browser, not the app server.
function centerClient(session,signal){
  const project='holdem-coach',revision=Number(session.grantVersion)
  let binding
  const verify=ok=>{if(!ok)throw Error('统一账号或项目授权不一致')}
  async function read(name,headers={},data){
    verify(location.origin==='https://xuanjunai.xin'&&!session.localTest&&!signal.aborted)
    const r=await fetch('/customer/center/api/'+name,{headers,mode:'same-origin',cache:'no-store',redirect:'error',signal,
      ...(data?{method:'POST',body:JSON.stringify(data)}:{})})
    verify(r.ok)
    return r.json()
  }
  async function check(){
    const scope=await read('workspace',{'X-XJ-Settings':'1'})
    const matches=scope.projects?.filter(p=>p.id===project)
    verify(scope.user_id===session.user&&matches?.length===1&&matches[0].revision===revision)
    const current=matches[0].draft_scope
    verify(typeof current==='string'&&current.length>0&&(!binding||binding===current))
    binding=current
    return scope.settings?.some(s=>s.capability==='chat'&&s.uses?.some(v=>v.project===project&&v.configured>0))
  }
  async function send(turns){
    verify(await check())
    const h={'X-XJ-Conversation':'1'}
    const proof=await read('conversation',h)
    verify(proof.user_id===session.user&&proof.csrf)
    const request=crypto.randomUUID().replaceAll('-','')
    const answer=await read('conversation',{...h,'X-Desktop-Account':session.user,'X-CSRF-Token':proof.csrf,'Content-Type':'application/json'},
      {project,revision,request,turns})
    verify(answer.user_id===session.user&&answer.project===project&&answer.revision===revision&&answer.request===request&&
      typeof answer.answer==='string'&&answer.answer.trim()&&answer.answer.length<=12000)
    verify(await check())
    return answer
  }
  return {check,send,get scope(){return binding}}
}
export function mountHost(root,{session,labels,api,mount,settings,onExit,native,navigate,featureRoute,panels={}}){
  const project='holdem-coach',feature='review',version=String(session.grantVersion??'')
  const identity={tenant:session.tenant,user:session.user,sessionRef:session.sessionRef}
  const memory={}
  let disposed=false
  const useNative=key=>!disposed&&native?.(key)===true
  function service(key){
    return (view,ctx)=>{
      const dialog=view.closest('dialog')
      const close=()=>{if(!ctx.signal.aborted)dialog.querySelector(':scope>button').click()}
      const fullscreen=()=>{
        if(ctx.signal.aborted)return
        dialog.classList.add('hc-full')
        ctx.signal.addEventListener('abort',()=>{dialog.classList.remove('hc-full')},{once:true})
      }
      const options={...ctx,api,session,close,fullscreen,native,hideBenefits:!!featureRoute,navigate:key=>{setTab(key);navigate?.(key)}, openSettings:()=>{close();entry('settings').click()}}
      if(typeof panels[key]==='function')return panels[key](view,options)
      if(key==='assistant')return assistantPage(view,options,memory,centerClient,icon)
      return ledger(view,ctx,api,key)
    }
  }
  const host=createAccountWorkspace(root,{
    labels,brand:'./brand.png',
    authorize:s=>!disposed&&s.project===project&&s.feature===feature&&s.version===version,
    mount(view,scope,call){
      view.id='view'
      return mount(view)
    },
    panels:{
      assistant:service('assistant'),eco:service('eco'),wallet:service('wallet'),benefits:service('benefits'),
      settings(view){
        const line=add(view,'div',null,'hc-settings')
        button(line,labels.eco,()=>eco.click()).prepend(icon('eco'))
        button(line,'退出登录',onExit)
        return settings?.(add(view,'div'))
      },
      checkout(view){note(view,'请从已核对的应付订单进入收银台。')}
    },
    resolveOrder:async()=>null
  })
  const shell=root.querySelector('.xj-workspace')
  shell.classList.add('hc-host')
  const entry=k=>shell.querySelector('[data-service="'+k+'"]')
  const eco=entry('eco'),ai=entry('assistant')
  for(const k of ['wallet','benefits','assistant','eco']){
    const el=entry(k),open=el.onclick
    el.onclick=()=>{
      if(disposed)return
      if(useNative(k)){
        if(k==='eco'&&shell.querySelector('dialog[open]'))shell.querySelector('dialog>button').click()
        return
      }
      open()
    }
  }
  const menuToggle=button(ai.parentNode,'',()=>{menu.showModal();menuToggle.setAttribute('aria-expanded','true');menuItems.get(currentFeature)?.focus()})
  menuToggle.setAttribute('aria-label','德州功能导航')
  menuToggle.setAttribute('aria-haspopup','dialog')
  menuToggle.setAttribute('aria-expanded','false')
  menuToggle.setAttribute('aria-controls','hc-feature-menu')
  menuToggle.className='hc-feature-toggle'
  ai.before(menuToggle)
  if(featureRoute)ai.hidden=true
  const menu=add(shell,'dialog',null,'hc-feature-menu')
  menu.id='hc-feature-menu'
  menu.setAttribute('aria-label','德州功能导航')
  const drawerHeader=add(menu,'header')
  add(drawerHeader,'h2','功能导航')
  button(drawerHeader,'×',()=>menu.close()).setAttribute('aria-label','关闭导航')
  const drawerNav=add(menu,'nav')
  drawerNav.setAttribute('aria-label','复盘与训练')
  menu.addEventListener('close',()=>menuToggle.setAttribute('aria-expanded','false'))
  menu.addEventListener('click',event=>{
    const bounds=menu.getBoundingClientRect()
    if(event.target===menu&&event.clientX>=bounds.right)menu.close()
  })
  let currentFeature='dashboard'
  const menuItems=new Map()
  for(const [key,title] of [['dashboard','主页'],['review-queue','本次复盘'],['filter','按局面筛选'],['reports','复盘统计'],['plan','专项训练'],['progress','复测记录']]){
    menuItems.set(key,button(drawerNav,title,()=>{menu.close();featureRoute?.(key)}))
  }
  const setFeature=key=>{
    currentFeature=key
    for(const [id,item] of menuItems){
      if(id===key)item.setAttribute('aria-current','page')
      else item.removeAttribute('aria-current')
    }
  }
  setFeature('dashboard')
  if(!featureRoute){menuToggle.hidden=true;menu.hidden=true}
  entry('wallet').prepend(icon('wallet'))
  if(featureRoute){entry('wallet').hidden=true;entry('benefits').hidden=true}
  entry('settings').prepend(icon('settings'))
  eco.prepend(icon('eco'))
  const shortcuts=shell.querySelector('.xj-shortcuts')
  const tabs=new Map([['settings',entry('settings')]])
  const content=shell.querySelector('.xj-content')
  let preferences,settingsScroll=0
  function leaveSettings(){
    preferences?.remove();preferences=null
    content.hidden=false
  }
  function showSettings(){
    if(disposed)return
    if(!preferences){

      content.hidden=true
      preferences=add(shell.querySelector('main'),'section',null,'hc-settings-page')
      preferences.setAttribute('aria-label','设置')
    }
    setTab('settings')
    preferences.replaceChildren()
    const page=add(preferences,'div')
    function render(title,sub){
      settingsScroll=preferences.scrollTop
      page.replaceChildren()
      const header=add(page,'header')
      button(header,'←',openSettings).setAttribute('aria-label','返回设置')
      add(header,'h2',title)
      preferences.scrollTop=0
      sub(page)
    }
    const group=title=>{
      if(title)add(page,'h3',title)
      return add(page,'section',null,'hc-settings')
    }
    const item=(g,label,run,detail='')=>{
      const b=button(g,'',run,'hc-setting-row')
      add(b,'span',label)
      const jump=add(b,'span',detail?detail+'   ›':'›')
      jump.setAttribute('aria-hidden','true');b.setAttribute('aria-label',label)
      return b
    }
    add(page,'h2','设置')
    const account=group('账号')
    item(account,'账号与安全',()=>render('账号与安全',p=>{
      note(p,session.localTest?'当前为隔离试用。登录统一账号后才能读取个人权益。':'账号、身份验证和密码管理沿用统一工作区。')
      button(p,session.localTest?'退出试用':'退出登录',onExit)
    }))
    item(account,'共建共享',()=>eco.click())
    if(featureRoute)item(account,'钱包',()=>entry('wallet').click())
    const device=group('设备和应用')
    item(device,'德州扑克私教',()=>render('德州扑克私教',p=>settings?.(p)),'牌谱与训练')
    const version=location.hostname==='coach.local.invalid'&&typeof session.appVersion==='string'&&
      /^[0-9]+(?:\.[0-9]+){1,3}$/.test(session.appVersion)&&Number.isSafeInteger(session.appBuild)&&
      session.appBuild>0&&['评审版','本机联验版'].includes(session.appEdition)
      ? session.appEdition+' '+session.appVersion+'（第 '+session.appBuild+' 版）':''
    item(device,'版本与更新',()=>render('版本与更新',p=>{
      if(version)note(p,'当前版本 '+version)
      note(p,location.hostname==='coach.local.invalid'?'安装包由统一更新服务验包，完成在途操作后再安装。':'工作区更新会核对资源清单。关闭旧页面后启用新版本。')
      if(location.hostname!=='coach.local.invalid'&&navigator.serviceWorker)button(p,'检查更新',async()=>{
        try{const r=await navigator.serviceWorker.getRegistration('./');await r?.update();note(p,r?.waiting?'新版本已就绪，关闭旧页面后生效。':r?'已检查更新。':'当前环境未启用更新服务。')}catch{note(p,'无法连接更新服务，请联网后重试。')}
      })
    }),version)
    const actions=group()
    item(actions,'退出登录',onExit)
    const docs=add(page,'footer')
    for(const title of ['用户协议','隐私政策'])button(docs,title,()=>render(title,async p=>{
      const box=add(p,'div')
      try{
        const all=await (await fetch('./legal.json',{credentials:'omit'})).json()
        all.find(d=>d.title===title).parts.forEach((v,i)=>add(box,i%2?'h3':'p',v))
      }catch{note(box,'文档暂不可用，请稍后重试。')}
    }))
    preferences.scrollTop=settingsScroll
  }
  const openSettings=()=>{if(useNative('settings'))leaveSettings();else showSettings()}
    entry('settings').onclick=openSettings
    entry('settings').addEventListener('coach-section',event=>{
      const target=({__proto__:null,coach:'德州扑克私教',account:'账号与安全',updates:'版本与更新'})[event.detail]
      if(disposed||!target||location.hostname!=='coach.local.invalid')return
      showSettings()
      preferences.querySelector('[aria-label="'+target+'"]')?.click()
      
    })
  shell.querySelector('.xj-projects').addEventListener('click',e=>{if(e.target.closest('[data-feature]'))setTab('dashboard')})
  function setTab(key){
    if(key!=='settings')leaveSettings()
    if(disposed||!tabs.has(key))return
    for(const [id,b] of tabs)if(id===key)b.setAttribute('aria-current','page');else b.removeAttribute('aria-current')
  }
  for(const [key,label] of [['dashboard','主页'],['library','牌局库']]){
    const tab=button(shortcuts,label,()=>{if(!disposed){setTab(key);navigate?.(key)}},'hc-tab')
    tab.dataset.tab=key;tab.prepend(icon(key));tabs.set(key,tab);entry('settings').before(tab)
  }
  const aiTab=button(shortcuts,labels.assistant,()=>ai.click(),'hc-tab hc-ai-tab')
  aiTab.prepend(icon('assistant'))
  entry('settings').before(aiTab)
  setTab('dashboard')
  function dispose(){
    if(disposed)return
    disposed=true;memory.current=null;memory.list=[];host.destroy()
  }
  try{
    if(!version)throw Error('缺少项目授权版本')
    host.update(identity,{...identity,projects:[{id:project,version,name:'德州扑克私教',features:[{id:feature,area:'牌局与训练',name:'我的复盘'}]}]})
  }catch(err){dispose();throw err}
  return {dispose,setTab,setFeature}
}
