import {wallet,benefits} from './wallet.mjs'
import {eco} from './eco.mjs'
import {mountHost} from './host.mjs'
import {mountTraining,trainingSummary,createExample} from './training.mjs'
import {esc,card,cards,btn,title,row,badge,box,note,field,select,board,actionText,table} from './ui.mjs'
import {decisionDraft,spotDraft,reviewQueue,reviewReport,recurringSpots,sameTurnCalls,streets,moves,pct,amount as n,candidates,measure,compare,filterHands,matchesDecisionFilter} from './stats.mjs'

const root=document.querySelector('#app'),toast=document.querySelector('#toast')
const controller=new AbortController()
let writes=0,uiReady=false,lastActivity
function notifyActivity(){
 const port=window.exportPort
 if(!port||!native)return
 const busy=!uiReady||dead||locked||editing||writes>0||!!view?.querySelector('#upload,#repair,#notes,.tr-question,.tr-settings')||
   !!document.querySelector('dialog[open]')||document.activeElement?.matches('input,textarea,select,[contenteditable=true]')===true
 if(lastActivity===busy)return
 port.postMessage(JSON.stringify({kind:'activity',busy}))
 lastActivity=busy
}
if(location.hostname==='coach.local.invalid'){
 window.addEventListener('message',e=>{
  // Android creates the channel in onPageFinished for the exact local origin.
  // Its native postMessage may carry an empty origin, unlike browser windows.
  if(e.data!=='export'||e.ports?.length!==1||dead||
    !(e.origin===location.origin||(!e.source&&(!e.origin||e.origin==='null'))))return
  window.exportPort=e.ports[0]
  lastActivity=undefined
  notifyActivity()
 })
 document.addEventListener('focusin',notifyActivity)
 document.addEventListener('focusout',()=>queueMicrotask(notifyActivity))
 const observer=new MutationObserver(notifyActivity)
 observer.observe(root,{childList:true,subtree:true,attributes:true,attributeFilter:['open']})
 controller.signal.addEventListener('abort',()=>observer.disconnect(),{once:true})
}
let session,host,device,timer,dead=false,local,route='home',view,zone='personal',state,selected,di,step=0,preview,q={},list=[],scopeList,previous='library',td,editing,scroll=0,requestId=0,locked=false
const native=location.hostname==='coach.local.invalid'
let accountStore=null,checking=false
async function verifyAccount(){
 const current=accountStore
 if(!current||checking||dead||document.hidden)return
 checking=true
 try{await current.verify()}finally{checking=false}
}
async function selectLibrary(panel){
 if(locked||dead||zone==='sample'||!native||local)return
 if(editing&&!confirm('切换牌库会放弃当前未保存的输入，是否继续？'))return
 locked=true;notifyActivity()
 const old=accountStore
 let fresh
 try{
  if(!old){
   const {accountLibrary}=await import('./remote.mjs')
   fresh=await accountLibrary(window.exportPort,session,close)
  }
  const next=await (fresh?fresh.request:device)('state?zone=personal')
  if(dead||!panel.isConnected){fresh?.dispose();return}
  old?.dispose()
  accountStore=fresh??null
  state=next;state.hands.sort((a,b)=>(b.date+b.time+b.id).localeCompare(a.date+a.time+a.id))
  requestId++;q={};list=[];scopeList=null;di=null;selected=null;preview=null;scroll=0
  host.setTab('dashboard')
  go('dashboard')
 }catch(e){
  fresh?.dispose()
  const message=panel.querySelector('[data-storage-status]')
  if(message)message.textContent=e.message
 }finally{locked=false;notifyActivity()}
}
if(native)document.documentElement.classList.add('hc-device')
const report=e=>{if(!dead&&e?.name!=='AbortError'){toast.textContent=e.message||String(e);toast.hidden=false;clearTimeout(timer);timer=setTimeout(()=>toast.hidden=true,5000)}}
function close(){
 if(dead)return
 root.style.visibility='';dead=true;notifyActivity();accountStore?.dispose();accountStore=null;controller.abort();host?.dispose();state=null;preview=null;selected=null;list=[];scopeList=null;toast.hidden=true
 root.innerHTML='<div class="expired"><h2>当前账号已退出或无权查看</h2><p>牌局已隐藏，请从授权工作区重新进入。</p></div>'
}
async function api(path,body){
 if(dead)throw Error('授权已失效')
 if(device&&!path.startsWith('xj/'))return (accountStore&&zone==='personal'?accountStore.request:device)(path,body)
 const r=await fetch('./api/'+path,{signal:controller.signal,cache:'no-store',headers:{'X-Coach':'1','X-Session':session?encodeURIComponent(JSON.stringify(session)):'','Content-Type':'application/json'},...(body?{method:'POST',body:JSON.stringify(body)}:{})})
 if(r.status===401)close()
 const v=await r.json()
 if(!r.ok)throw Object.assign(Error(v.error||'工作区不可用'),{status:r.status})
 return v
}
const read=(path,kind='')=>api(path+'?zone='+zone+'&kind='+kind)
async function reload(){
 const token=++requestId
 const data=await read('state')
 if(token!==requestId||dead)throw new DOMException('已离开','AbortError')
 data.hands.sort((a,b)=>(b.date+b.time+b.id).localeCompare(a.date+a.time+a.id))
 state=data
 if(selected){selected=data.hands.find(h=>h.key===selected.key);di=selected?.decisions.find(x=>x.index===di?.index)||pick(selected)}
}
async function write(path,body={}){
 const rev=state.revision
 writes++;notifyActivity()
 try{
  const result=await api(path,{...body,zone,revision:rev})
  if(state?.revision===rev)state.revision=result.revision
  return result
 }catch(e){if(e.status===409){await reload();preview=null;go('library')}throw e}
 finally{writes--;notifyActivity()}
}
function show(s,restore=0){
 if(dead||!view)return
 view.innerHTML='<div class="hc">'+(zone==='personal'&&accountStore?'<div class="mode">账号牌库 · 与网页共用</div>':'')+(zone==='sample'?'<div class="mode">示例牌库 · 与个人数据隔离 '+btn('personal','退出示例')+'</div>':'')+s+'</div>'
 view.scrollTop=restore
}
const primary=(k,v,a='')=>btn(k,v,'primary',a)
const soft=(k,v,a='')=>btn(k,v,'soft',a)
const pick=(h)=>h?.decisions.find(d=>d.isLead)||h?.decisions.find(d=>d.toCall>0)||h?.decisions[0]
const importFormats='支持 PokerStars 官方英文手牌历史和 PHH 牌谱。按文件内容识别，单个文件最大 4 MB。'
function upload(){
 show(title('导入已结束的牌局',state.hands.length?'library':'home')+`<form id="upload">${note(importFormats)}${box('<label>选择本地牌谱<input required name="file" type="file" accept=".phh,.phhs,.txt,text/plain"></label>'+select('文件格式','source',{auto:'自动识别原始牌谱',PHH:'PHH 多手或单手',PokerStars:'PokerStars 官方英文手牌历史'},'auto')+field('本人昵称','hero','','可按牌谱中的本人昵称填写')+field('或指定本人座位（优先）','seat','','填写文件中的座位号','number'))}${note('确认是自己有权导入的已结束牌局。'+(local?'当前为本机隔离测试库，仅使用测试牌谱。':''))}<button class="primary">校验牌谱</button></form>`)
}
function check(){
 let p=preview,c=p.counts,issues=p.rows.filter(r=>['pending','failed'].includes(r.status))
 show(title('核对牌谱','home',btn('file','重选文件'))+`<div class="steps">① 选文件　 ─　 ② 核对牌谱　 ─　 ③ 入库</div>
 ${box('<h3>'+esc(p.name)+'</h3>'+note(c.total+' 手 · '+esc(p.source||'牌谱')+' · '+(c.failed||c.pending?'有待核记录':'已结束'))+row('确认本人',esc(p.options.hero||(p.options.seat?'座位 '+p.options.seat:'按各手来源核对'))))}
 ${row('<h2>校验结果</h2>',btn('rows','逐手查看'))}
 ${box('<div class="counts">'+[['可导入','ready'],['重复','duplicate'],['待补','pending'],['失败','failed']].map(([v,k])=>`<div><strong>${c[k]}</strong>${v}</div>`).join('')+'</div><div class="track"><div style="width:'+100*c.ready/c.total+'%"></div></div>')}
 ${issues.map(r=>btn('fix','#'+esc(r.id)+'　'+esc(r.issues.join(' · '))+'　去补充','warn',r.index)).join('')}
 ${note('重复的 '+c.duplicate+' 手自动跳过，待补与失败的记录不计入统计。')}
 ${c.ready?primary('commit','导入 '+c.ready+' 手'):soft('library','返回牌局库')}${btn('discard','丢弃本次待办')}`)
}
function batchesOf(h){
 return h.batches?.length?h.batches:[{batch:h.batch,file:h.file}]
}
const inBatch=h=>batchesOf(h).some(b=>b.batch===q.batch)
function batchOptions(){
 const labels=new Map()
 for(const h of state.hands)for(const x of batchesOf(h))labels.set(x.batch,x.file)
 const seen=new Set(),duplicates=new Set()
 for(const v of labels.values()){if(seen.has(v))duplicates.add(v);seen.add(v)}
 return Object.fromEntries([...labels].map(([id,file])=>[id,duplicates.has(file)?file+' · '+String(id).slice(-6):file]))
}
function draftList(){
 const drafts=state.drafts||[]
 show(title('待处理的导入记录',state.hands.length?'library':'home')+note('各批次单独保存，补齐后只会重验所选记录。')+drafts.map((d,i)=>btn('draft',esc(d.name)+' · '+(d.active?'当前批次':'已保留')+'　→','linebtn',d.id)).join(''))
}
let limit=40
function filters(){
 if(!state.hands.length)return show(title('按局面筛选','dashboard')+note('牌局库还没有可筛选的手牌。导入你在其他平台已结束的牌谱后，即可按位置、街次和行动筛选。')+note(importFormats)+primary('file','导入我的牌谱'))
 const opts=key=>Object.fromEntries(state.hands.filter(h=>h[key]).map(h=>[h[key],h[key]]))
 const opponents=Object.fromEntries(state.hands.flatMap(h=>h.players.filter(p=>p.seat!==h.heroSeat&&p.position).map(p=>[p.position,p.position])))
 show(title('筛选牌局')+`<form id="filters">${box(select('场次','batch',batchOptions(),q.batch)+select('局型','mode',{cash:'现金桌',tournament:'锦标赛'},q.mode)+field('开始日期','dateFrom',q.dateFrom||q.date,'','date')+field('结束日期','dateTo',q.dateTo||q.date,'','date'))}${box(select('我的位置','position',opts('position'),q.position)+select('对手位置','vs',opponents,q.vs)+select('街次','street',streets,q.street)+select('行动','action',moves,q.action)+field('最低有效深度 BB','depth',q.depth,'','number'))}<button class="primary">应用筛选</button>${btn('clear','清空筛选')}</form>`)
}

function open(h,d=pick(h)){
 selected=h;di=d;step=d?.index??0;go('replay')
}
function decision(){
 const d=di,h=selected,f=h.frames[d.index],cost=d.toCall,after=d.pot+cost
 const eligibleAfter=(d.eligible??d.pot)+cost
 const poolNote='当前底池 '+n(d.pot)+' BB。跟注后桌面总池 '+n(after)+' BB。'+
  (n(after)!==n(eligibleAfter)?'其中 '+n(eligibleAfter)+' BB 是本次跟注可争夺的底池，余下 '+n(after-eligibleAfter)+' BB 不计入门槛。':'跟注后可争夺整个底池。')+
  '假设此后无额外投入和抽水。实际胜率未知。'
 show(title('#'+h.id+'  关键决策','replay',btn('basis','分析依据'))+board(h,f)+row('<h2>'+(cost?'需跟 '+n(cost)+' BB':'轮到我行动')+'</h2>','有效 '+n(d.effective)+' BB')+
 '<div class="tools">'+[...(cost?['fold','call']:['check']),...(d.minRaiseTo!=null&&d.maxRaiseTo>cost?[cost?'raise':'bet']:[])].map(k=>`<span class="${d.action===k?'chosen':''}">${d.action===k?'已':''}${moves[k]}${['raise','bet'].includes(k)?'至 '+n(d.minRaiseTo)+'–'+n(d.maxRaiseTo):k==='call'?' '+n(cost):''}</span>`).join('')+'</div>'+
 box(row('<b>跟注需要多少权益？</b>',badge('规则计算'))+(d.odds!=null?`<strong class="big">${n(d.odds)}%</strong>${row('跟注额 / 可争夺总池',n(cost)+' ÷ '+n(eligibleAfter)+' BB')}${note(poolNote)}`:note(cost?'分池或输入不足，无法计算。':'无需跟注，该门槛不适用。')))+
 '<h2>能判断动作好坏吗？</h2>'+note('缺少对手范围和匹配的策略数据，暂不评优劣。')+
 (inScope(h,d)?primary('weak','看 '+base().n+' 次同类决策'):'')+ (createExample(h,d)?soft('plan','练习转牌跟注门槛'):note('这个局面暂无可核算的专项。'))+(native&&!local&&zone==='personal'&&decisionDraft(h,d)?soft('analysis-draft','在玄钧AI新中复盘'):''))
}
function timeline(){
 show(title('#'+selected.id+'  整手记录','replay',btn('note','笔记'))+note('整手视图包含后续牌面与结算，点任一步回放。')+selected.frames.map((f,i)=>btn('jump',`<b>${esc(streets[f.street])}</b> ${actionText(f)} <strong>${n(f.pot)} BB</strong>`+(f.action==='board'?cards(f.board):''),'linebtn',i)).join(''))
}
function notes(){
 const h=selected
 show(title('#'+h.id+'  手牌笔记','replay')+board(h,h.frames[step])+`<form id="notes">${box(`<label><input name="favorite" type="checkbox" ${h.favorite?'checked':''}> 收藏这手牌</label>`+field('我的标记','tags',h.tags)+`<label>当时是怎么想的？<textarea maxlength="2000" name="note">${esc(h.note)}</textarea></label>`)}<button class="primary">保存笔记</button></form>`+btn('deleteHand','删除这手牌','danger'))
}
const inScope=(h,d)=>candidates([h]).some(x=>x.d.index===d?.index)
function summary(){
 const s=trainingSummary(state.records,selected?.key,di?.index)
 const day=x=>Number.isFinite(Date.parse(x))&&new Intl.DateTimeFormat('sv-SE',{timeZone:'Asia/Shanghai'}).format(new Date(x))
 const train=zone==='sample'?'2026-12-09':day(s.practice.startedAt)
 const test=s.retest.completedAt?(zone==='sample'?'2026-12-10':day(s.retest.completedAt)):null
 const lead=inScope(selected,di)
 const opportunities=lead?candidates(state.hands):sameTurnCalls(state.hands,selected,di)
 return {...s,train,test,comparable:opportunities!==null,
  ...(train?compare(state.hands,train,test,lead?undefined:opportunities??[]):{before:measure(opportunities??[]),after:measure([])})}
}
function base(){
 const a=summary().before
 if(!a.from)a.unbounded=true
 return a
}
let only='',sortBy='date',sourceContext=null
function latestPlan(){
 const record=state.records.at(-1)
 const hand=state.hands.find(h=>h.key===record?.handKey)
 return hand&&{hand,decision:hand.decisions.find(d=>d.index===record.decisionIndex)||pick(hand)}
}
function restoreContext(){
 if(!sourceContext)return
 const {key,index,from,filter}=sourceContext
 sourceContext=null
 const hand=state.hands.find(h=>h.key===key)
 if(hand){selected=hand;di=hand.decisions.find(d=>d.index===index)||pick(hand);step=di?.index??0;previous=from;only=filter}
}
function evidence(after=false){
 const a=after?summary().after:base(),stats=Object.fromEntries(['call','fold','raise'].map(k=>[k,a.list.filter(x=>x.d.action===k).length]))
 const lead=inScope(selected,di)
 const focus=a.list.filter(x=>!only||x.d.action===only)
 if(sortBy==='bet')focus.sort((a,b)=>b.d.toCall-a.d.toCall)
 scopeList=focus;list=focus.map(x=>x.h)
 show(title(after?'实战样本':lead?'转牌面对领打':'同类转牌跟注',after?'progress':'decision',badge('待观察','amber'))+
 note((a.from?esc(a.from)+' 至 '+esc(a.to)+' · ':'全部可比机会 · ')+(lead?'六人现金桌 · 90–110 BB':'同局型、位置、下注线、筹码深度和价格分组'))+
 box(`<div class="metrics"><div class="ring" style="--pct:${a.n?100*a.hits/a.n:0}%"><div>${pct(a.hits,a.n)}<small>跟注率</small></div></div><div>${Object.entries(stats).map(([k,v])=>row(moves[k],v+' 次')).join('')}</div></div>`+note('按唯一机会计，共 '+a.n+' 次。点手牌回到对应动作。'))+
 (lead?'<b>按钮位开池对大盲，翻牌持续下注被跟。</b>'+note('转牌大盲先下 50%–75% 底池。'):'')+note('仅凭频率无法判断是否跟得太多。')+
 (!after?primary('plan','查看私教计划'):'')+
 '<div class="tools">'+['','call','fold','raise'].map(k=>btn('only',(moves[k]||'全部')+' '+(stats[k]??a.n),only===k?'chosen':'',k)).join('')+'</div>'+btn('sort',sortBy==='date'?'按跟注成本排序':'按日期排序')+
 focus.map(({h,d},i)=>handRow(h,i,d)).join(''))
}
function progress(){
 if(!selected||!state.records.some(r=>r.handKey===selected.key)){
  const last=latestPlan();if(last){selected=last.hand;di=last.decision;step=di?.index??0}
 }
 if(!selected)return go('library')
 const {practice:p,retest:r,before:b,after:a,test,comparable}=summary()
 const bar=(t,k,m)=>row(t,esc(k)+' / '+esc(m)+'　'+pct(k,m))+'<div class="track"><div style="width:'+(m?100*k/m:0)+'%"></div></div>'
 show(title('练习有用吗？','library',btn('plan','专项计划'))+
 box('<h3>门槛题首答</h3>'+bar('专项练习',p.correct,p.total)+bar('新题复测',r.correct,r.total)+note('只统计独立首答。示范、提示、重练均排除。'))+
 box(row('<b>实战跟注率</b>',badge('待验证','amber'))+
 (comparable?bar(b.from?'训练前':'全部机会',b.hits,b.n)+bar('复测后',a.hits,a.n)+note(!test?'复测完成后再按对局时间统计新样本。':b.from+' 至 '+b.to+'，对比 '+a.from+' 至 '+a.to+'。各取 8 天。')+note(a.n&&b.n?'跟注频率变化 '+((a.hits/a.n-b.hits/b.n)*100).toFixed(1)+' 个百分点，不能据此认定改善。':'暂无可比的日期样本。'):note('这手牌不具备可重查的对照条件。')))+
 (a.n?soft('after','看 '+a.n+' 次新机会'):'')+
 (zone==='sample'?primary('next','导入下一场示例'):primary('home','导入下一场牌谱'))+btn('library','返回牌局库'))
}
function training(screen){
 const getSamples=()=>{
  const {before:b,comparable}=summary()
  if(!comparable)return []
  return [{label:inScope(selected,di)?'转牌面对领打':'同类转牌跟注',action:'跟注',hits:b.hits,total:b.n,includesOrigin:b.list.some(x=>x.h.key===selected.key&&x.d.index===di.index)}]
 }
 const getAfterCount=()=>summary().after.n
 view.replaceChildren();view.scrollTop=0
 td=mountTraining(view,{hand:selected,decision:di,screen,sample:zone==='sample',leadStudy:inScope(selected,di),records:state.records,card,esc,getSamples,getAfterCount,samples:getSamples(),afterCount:getAfterCount(),
 async save(record){const r=await write('answer',{record});if(!state.records.some(a=>a.id===record.id))state.records.push(r.record);return r.record},
 go:(target)=>{if(target==='import'&&zone==='sample')run('next');else go(target==='weak'&&!summary().comparable?'decision':target==='import'?'home':target)}})
}


function navigate(page){if(locked||writes)return;toast.hidden=true;q={};scroll=0;go(page)}

function featureRoute(page){
 if(dead||locked||writes)return
 toast.hidden=true
 host?.setFeature?.(page)
 if(page==='plan'||page==='progress'){
  const last=latestPlan()
  let plan=last&&createExample(last.hand,last.decision)?last:null
  if(!plan&&page==='plan'){
   for(const hand of state.hands){
    const decision=hand.decisions.find(d=>createExample(hand,d))
    if(decision){plan={hand,decision};break}
   }
  }
  if(!plan)return show(title(page==='plan'?'专项训练':'复测记录','dashboard')+
   (state.hands.length?note(page==='plan'?'当前牌库没有可核算的转牌跟注节点。':'完成一组专项后，可在这里继续复测或回看成绩。')+primary(page==='plan'?'review-queue':'plan',page==='plan'?'返回本次复盘':'查看专项训练'):
    note('导入已结束的牌局后，可以从符合条件的决策开始。')+primary('file','导入我的牌谱')))
  selected=plan.hand;di=plan.decision;step=di.index
 }
 go(page)
}
let activeReviewBatch='',reviewScroll=0,activeSpotId=''
function showReviewQueue(batch){
 const options=batchOptions()
 if(batch&&Object.hasOwn(options,batch)&&batch!==activeReviewBatch){activeReviewBatch=batch;reviewScroll=0}
 if(!Object.hasOwn(options,activeReviewBatch)){activeReviewBatch=Object.keys(options)[0]||'';reviewScroll=0}
 const entries=reviewQueue(state.hands,activeReviewBatch)
 show(title('本次复盘','dashboard')+
  (!activeReviewBatch?note('先从原平台保存已结束的牌谱，再从手机选文件。')+note(importFormats)+primary('file','从手机选择牌谱'):
    '<form id="review-batch">'+select('导入批次','batch',options,activeReviewBatch)+'<button>查看本批</button></form>'+
    soft('recurring-spots','查看本批重复局面')+
    note(entries.length?'本批 '+entries.length+' 手待核查，按决策涉及的筹码排序。':'本批没有可核对的决策。')+
    entries.map(({h,reason},i)=>btn('review-node','#'+esc(h.id)+' · '+esc(reason),'linebtn',i)).join('')),reviewScroll)
}
function showRecurringSpots(){
 const groups=recurringSpots(state.hands,activeReviewBatch)
 show(title('本批重复局面','review-queue')+note('按同一局型、街次、位置、筹码深度和面对的下注分组。以下是行动统计，策略是否合理需单独核查。')+
  (groups.length?groups.map(group=>box(
   '<h3>'+esc(group.label)+'</h3>'+note(spotContextLabel(group))+row(esc(group.action),group.hits+' / '+group.total)+note(esc(group.reason))+
   soft('spot-samples','回查 '+group.total+' 次机会',group.id))).join(''):note('本批没有符合已定义条件的局面。')))
}
function spotContextLabel(spot){
 return esc([spot.mode==='cash'?'现金局':'锦标赛',spot.players+' 人桌',spot.position+' 对大盲',spot.depth,spot.facing].join(' · '))
}
function currentSpot(){return recurringSpots(state.hands,activeReviewBatch).find(group=>group.id===activeSpotId)}
function showSpotSamples(){
 const spot=currentSpot()
 if(!spot)return go('recurring-spots')
 const period=spot.from?(spot.from===spot.to?spot.from:spot.from+' 至 '+spot.to):'无可核对日期'
 const breakdown=Object.entries(spot.counts).map(([action,count])=>row(esc(moves[action]),count+' / '+spot.total)).join('')
 show(title(esc(spot.label),'recurring-spots')+note(spotContextLabel(spot))+note('共 '+spot.total+' 次可核对机会。点一项查看决策前的牌面和动作。')+
  box(note(esc(period)+(spot.undated?' · '+spot.undated+' 次未记录日期':''))+breakdown+note(esc(spot.reason)))+
  (native&&!local&&zone==='personal'&&spotDraft(spot)?soft('spot-draft','请玄钧AI新解读这组样本'):'')+
  (spot.list.some(({h,d})=>createExample(h,d))?primary('spot-plan','练习同类转牌跟注门槛'):note('本组暂无匹配专项，可先回查原牌。'))+
  spot.list.map(({h,d},i)=>btn('spot-node','#'+esc(h.id)+' · '+esc(streets[d.street])+' · '+esc(moves[d.action]||d.action),'linebtn',i)).join(''))
}
let reportBy='batch',reportKey='',reportLimit=40,reportScroll=0
function currentReport(){return reviewReport(state.hands,reportBy).find(item=>item.key===reportKey)}
function showReports(){
 const groups=reviewReport(state.hands,reportBy)
 if(!groups.length)return show(title('复盘统计','library')+note('导入已结束的牌谱后，可按场次或位置回查决策。')+primary('file','导入我的牌谱'))
 const tabs=[['batch','按场次'],['position','按位置']].map(([key,label])=>
  `<button type="button" data-do="report-group" data-arg="${key}" aria-pressed="${reportBy===key}" class="${reportBy===key?'chosen':''}">${label}</button>`).join('')
 show(title('复盘统计','library')+'<div class="tabs">'+tabs+'</div>'+
  note(reportBy==='batch'?'同一手牌在场次统计中只计一次，归入当前保留的主场次。':'按本人位置统计已导入的手牌。')+
  groups.map(item=>box(
   row('<b>'+esc(item.label)+'</b>',item.n+' 手')+
   (item.net===null?note('没有可核对的结算净额。'):note(item.netN+' 手可核对净额 · '+(item.net>0?'+':'')+n(item.net)+' BB'))+
   soft('report-select','回查手牌和决策',item.key))).join(''))
}
function showReportHands(){
 const item=currentReport()
 if(!item)return go('reports')
 show(title(item.label,'reports')+note('共 '+item.n+' 手。点一手可回到原牌的决策位置。')+
  item.list.slice(0,reportLimit).map(({h,d},i)=>btn('report-node',
   '#'+esc(h.id)+(d?' · '+esc(streets[d.street])+' · '+esc(moves[d.action]||d.action):' · 回放原牌'),'linebtn',i)).join('')+
  (item.list.length>reportLimit?soft('report-more','继续加载'):''),reportScroll)
}
function go(page){
 if(dead)return
 if(td){const old=td;td=null;if(typeof old==='function')old();else old.dispose?.()}
 if(['home','library','dashboard','progress'].includes(page))sourceContext=null
 const inHand=['replay','decision','timeline','basis','note'].includes(page)
 const feature=page==='report-hands'||(inHand&&previous==='report-hands')?'reports':
  ['recurring-spots','spot-samples'].includes(page)||(inHand&&['review-queue','spot-samples'].includes(previous))?'review-queue':page
 route=page;host?.setFeature?.(feature);view.scrollTop=0;editing=false
 if(['library','file','home','check'].includes(page))host?.setTab?.('library')
 switch(page){
 case 'dashboard':return dashboard()
 case 'review-queue':return showReviewQueue()
 case 'recurring-spots':return showRecurringSpots()
 case 'spot-samples':return showSpotSamples()
 case 'file':return upload()
 case 'help':return help()
 case 'home':return home()
 case 'check':return check()
 case 'library':return library(scroll)
 case 'filter':return filters()
 case 'reports':return showReports()
 case 'report-hands':return showReportHands()
 case 'replay':return replay()
 case 'decision':return decision()
 case 'weak':case 'after':if(sourceContext)restoreContext();else only='';return evidence(page==='after')
 case 'progress':return progress()
 case 'timeline':return timeline()
 case 'note':editing=true;return notes()
 case 'basis':return show(title('分析依据','decision')+board(selected,selected.frames[di.index])+box('<h2>为什么没有策略评分？</h2>'+note('当前手牌没有匹配局型、深度、行动树和下注尺度的授权策略。无法可靠计算策略频率或期望收益。')+row('规则计算','可复核')+row('策略评估',badge('条件不符','amber')))+primary('decision','回看计算过程'))
 case 'rows':return show(title('逐手校验','check')+preview.rows.map(r=>box(row('#'+esc(r.id),esc(({ready:'可导入',pending:'待补',failed:'失败',duplicate:'重复',repaired:'已补录'})[r.status]))+note(esc(r.issues.join(' · ')))+(r.raw&&r.status!=='repaired'?btn('fix','修复','link',r.index):''))).join(''))
 default:return training(page)
 }
}
async function switchZone(z){
 zone=z;activeReviewBatch='';reviewScroll=0;state=null;q={};list=[];scopeList=null;di=null;selected=null;preview=null;scroll=0
 reportBy='batch';reportKey='';reportLimit=40;reportScroll=0
 await reload()
}
async function begin(body){
 try{
  if(!body.sample){
   const raw=body.raw||''
   if(!/^\s*PokerStars (?:Zoom )?(?:Hand|Game) #\d+:/i.test(raw)&&!/^\s*(?:variant|actions|["'](?:variant|actions)["'])\s*=/m.test(raw))throw Error('手数未知，未识别到 PHH 或 PokerStars 英文牌谱。请核对文件来源。')
  }
  preview=await write('preview',body);await reload();go('check')
 }
 catch(e){if(e.status===409)throw e;show(title('导入结果','home')+box('<h2>这个文件无法导入</h2>'+note(esc(e.message))+note('原牌局库保持不变。请选择 PokerStars 官方英文手牌历史或 PHH 牌谱。汇总战绩无法复盘。'))+primary('file','重新选择牌谱'))}
}
async function run(key,arg,form){
 if(dead||locked)return;toast.hidden=true
 locked=true;notifyActivity()
 try{
 const data=form?Object.fromEntries(new FormData(form)):{}
 switch(key){
 case 'review-queue':{
  if(arg&&Object.hasOwn(batchOptions(),arg)&&arg!==activeReviewBatch){activeReviewBatch=arg;reviewScroll=0}
  return go('review-queue')
 }
 case 'spot-draft':case 'analysis-draft':{
  const text=key==='spot-draft'?spotDraft(currentSpot()):decisionDraft(selected,di)
  if(!native||local||zone!=='personal'||!text||!window.exportPort)throw Error('当前决策无法创建 AI 草稿。')
  if(confirm('将以下决策信息带入玄钧AI新草稿？\n\n'+text))
   window.exportPort.postMessage(JSON.stringify({kind:'analysis-draft',text}))
  return
 }
 case 'recurring-spots':return go('recurring-spots')
 case 'spot-samples':if(arg)activeSpotId=arg;return go('spot-samples')
 case 'spot-plan':{
  const entry=currentSpot()?.list.find(({h,d})=>createExample(h,d))
  if(!entry)return
  selected=entry.h;di=entry.d;step=di.index;previous='spot-samples'
  return go('plan')
 }
 case 'spot-node':{
  const spot=currentSpot(),entry=spot?.list[Number(arg)]
  if(!entry)return
  scopeList=spot.list;list=spot.list.map(item=>item.h);previous='spot-samples'
  return open(entry.h,entry.d)
 }
 case 'review-batch':return showReviewQueue(data.batch)
 case 'report-group':
  if(arg==='batch'||arg==='position')reportBy=arg
  return go('reports')
 case 'report-select':
  reportKey=arg;reportLimit=40;reportScroll=0
  return go('report-hands')
 case 'report-more':
  reportLimit+=40;reportScroll=view.scrollTop
  return go('report-hands')
 case 'report-node':{
  const entries=currentReport()?.list
  const entry=entries?.[Number(arg)]
  if(!entry)return
  reportScroll=view.scrollTop
  scopeList=entries;list=entries.map(item=>item.h);previous='report-hands'
  if(!entry.d)return open(entry.h)
  selected=entry.h;di=entry.d;step=di.index
  return go('decision')
 }
 case 'review-node':{
  const entries=reviewQueue(state.hands,activeReviewBatch)
  const entry=entries[Number(arg)]
  if(!entry)return
  reviewScroll=view.scrollTop
  scopeList=entries;list=entries.map(item=>item.h);previous='review-queue'
  open(entry.h,entry.d);return
 }
 case 'personal':await switchZone('personal');return go(state.hands.length?'library':'home')
 case 'sample':if(zone!=='sample')await switchZone('sample');return begin({sample:'demo'})
 case 'next':return begin({sample:'next'})
 case 'upload':if(data.file.size>4194304)throw Error('请按场次拆分至 4 MB 以内')
  return begin({...data,file:undefined,name:data.file.name,raw:await data.file.text()})
 case 'draft':{
  if(!arg&&state.drafts?.length>1)return draftList()
  preview=await api('draft?zone='+zone+(arg?'&id='+encodeURIComponent(arg):''))
  return go('check')
 }
 case 'fix':{
  const r=preview.rows[+arg];editing=true
  return show(title('补录 #'+r.id,'check')+note(esc(r.issues.join(' · ')))+`<form id="repair">${box(field('本人座位','seat',preview.options.seat,'以原件为准','number')+'<input type="hidden" name="index" value="'+r.index+'"><label>核对原始记录，补齐缺项<textarea name="raw" rows="13">'+esc(r.raw)+'</textarea></label>')}<button class="primary">重新校验并导入这一手</button></form>`)
 }
 case 'commit':case 'repair':{
  if(key==='repair')data.index=Number(data.index);const result=await write(key,{...data,draftId:preview.draftId});await reload();q=result.count?{batch:result.batch}:{};scroll=0;preview=null
  if(result.count&&result.batch){activeReviewBatch=result.batch;reviewScroll=0}
  if(key==='commit'&&state.records.length&&selected&&summary().test){
   go('progress')
   const notice=document.createElement('p')
   notice.className='import-status'
   notice.setAttribute('role','status')
   view.querySelector('.hc').append(notice)
   notice.textContent='已导入 '+result.count+' 手'
   return
  }
  report('已导入 '+result.count+' 手')
  return go('library')
 }
 case 'discard':await write('discard',{draftId:preview.draftId});await reload();return go('home')
 case 'chip':{const k=['position','vs','street','fav'][arg];q[k]=q[k]?'':['BTN','BB','turn','yes'][arg];scroll=0;return go('library')}
 case 'clear':q={};scroll=0;return go('library')
 case 'filters':
  if(data.dateFrom&&data.dateTo&&data.dateFrom>data.dateTo)return report('结束日期不能早于开始日期。')
  delete q.date
  q={...q,...data};scroll=0;return go('library')
 case 'search':q={...q,...data};scroll=0;return go('library')
 case 'more':limit+=40;scroll=view.scrollTop;return go('library')
 case 'open':case 'first':{
  if(route==='weak'||route==='after')sourceContext={key:selected.key,index:di?.index,from:previous,filter:only}
  if(route==='library')scroll=view.scrollTop
  previous=route
  const i=key==='first'?Math.max(0,list.findIndex(h=>pick(h)?.isLead)):+arg
  const h=list[i]
  const matching=previous==='library'&&(q.street||q.action||q.vs)?h.decisions.find(d=>matchesDecisionFilter(h,d,q)):undefined
  return open(h,scopeList?.[i]?.d||matching)
 }
 case 'step':step=Math.max(0,Math.min(step+Number(arg),selected.frames.length-1));return replay()
 case 'jump':step=+arg;return go('replay')
 case 'street':step=selected.decisions.find(d=>d.street===arg)?.index??selected.frames.findIndex(f=>f.street===arg);return replay()
 case 'key':step=pick(selected).index;return replay()
 case 'prevHand':case 'nextHand':{
  const idx=list.findIndex(h=>h.key===selected.key)+(key==='prevHand'?-1:1)
  const h=list[idx]
  if(!h)return report('已到当前列表边界')
  const matching=previous==='library'&&(q.street||q.action||q.vs)?h.decisions.find(d=>matchesDecisionFilter(h,d,q)):undefined
  return open(h,previous==='report-hands'?scopeList?.[idx]?.d||undefined:matching)
 }
 case 'decision':di=selected.decisions.find(d=>d.index===step)||di;return go('decision')
 case 'only':only=arg;return evidence(route==='after')
 case 'sort':sortBy=sortBy==='date'?'bet':'date';return evidence(route==='after')
 case 'notes':await write('note',{key:selected.key,...data,favorite:!!data.favorite});await reload();report('笔记已保存');return go('replay')
 case 'deleteBatch':case 'deleteHand':{
  const batch=key==='deleteBatch',total=batch?state.hands.filter(inBatch).length:1
  const kept=batch?state.hands.filter(h=>inBatch(h)&&batchesOf(h).length>1).length:0
  const warning=batch?'所选场次共 '+total+' 手。删除 '+(total-kept)+' 手及相关笔记和训练，另有 '+kept+' 手被其他场次引用，将保留。':'从全部关联场次删除这手牌、笔记和相关训练。'
  if(!confirm(warning+'清除关联待办，重算报告。确认删除？'))return
  await write('delete',{kind:batch?'batch':'hand',key:selected?.key,batch:q.batch,confirm:true});await reload();q={};return go('library')
 }
 default:return go(key)
 }
 }finally{locked=false;notifyActivity()}
}
function settings(panel){
 const storage=accountStore?'账号牌库':'本机牌库'
 const line=(k,v)=>'<button data-hc="'+k+'">'+v+'</button>'
 panel.insertAdjacentHTML('beforeend','<section class="hcSettings"><h3>德州扑克私教 · '+(zone==='sample'?'示例':'个人')+'数据</h3>'+(native&&!local&&zone==='personal'?'<p data-storage-status>当前使用'+storage+'。账号牌库与网页共用，不自动上传本机记录。</p>'+line('storage',accountStore?'切回本机牌库':'打开账号牌库'):'')+line('hands','导出牌谱与笔记')+line('training','导出训练记录')+line('removeTraining','删除训练记录')+line('all','清空当前库及相关记录')+'<p>自动更新 · '+(native?'随原生工作区检查与验包':'刷新时加载已校验的新版本')+'</p></section>')
 panel.querySelector('.hcSettings').onclick=async e=>{
  const k=e.target.dataset.hc;if(!k)return
  try{
   if(k==='storage')return selectLibrary(panel)
   writes++;notifyActivity()
   try{
   if(k==='hands'||k==='training'){
    const value=await read('export',k),text=JSON.stringify(value,null,2)
    if(native){await nativeExport(k,text);return}
    const url=URL.createObjectURL(new Blob([text],{type:'application/json'}))
    const a=document.createElement('a');a.href=url;a.download='holdem-'+k+'.json';a.click();setTimeout(()=>URL.revokeObjectURL(url),30000)
   }else{
    if(!confirm(k==='all'?'删除当前库全部牌谱、待办、笔记及训练记录？':'删除本库训练和复测记录？牌谱会保留。'))return
    await write('delete',{kind:k==='all'?'all':'training',confirm:true});await reload();selected=null;q={};go(state.hands.length?'library':'home');report('已删除')
   }
   }finally{writes--;notifyActivity()}
  }catch(e){report(e)}
 }
}
function mount(el){
 view=el;view.id='view'
 const click=e=>{const b=e.target.closest('[data-do]');if(b)run(b.dataset.do,b.dataset.arg).catch(report)}
 const submit=e=>{if(!e.target.closest('.hc'))return;e.preventDefault();run(e.target.id,null,e.target).catch(report)}
 el.addEventListener('click',click);el.addEventListener('submit',submit)
 go('dashboard')
 return {dispose(){td?.dispose?.();el.removeEventListener('click',click);el.removeEventListener('submit',submit);el.replaceChildren()}}
}
function nativeAction(action){
 if(!native)return false
 location.href='coach-action://'+action;return true
}
async function nativeExport(kind,text){
 const file=new File([text],'holdem-'+kind+'.json',{type:'application/json'})
 if(navigator.canShare?.({files:[file]}))return navigator.share({files:[file]})
 const blob=new Blob([text],{type:'application/json'})
 const channel=window.exportPort
 if(!channel)throw Error('导出通道尚未就绪，请稍后重试')
 if(blob.size>16*1024*1024)throw Error('超过 16 MB，请使用桌面端导出')
 channel.postMessage(JSON.stringify({kind,text}))
}
async function watch(){
 while(!dead){
  try{
   const stream=await fetch('./api/watch',{headers:{'X-Coach':'1','X-Session':encodeURIComponent(JSON.stringify(session))},signal:controller.signal})
   if(!stream.ok){close();return}
   const reader=stream.body.getReader()
   while(!dead){const {value,done}=await reader.read();if(done)break;if(new TextDecoder().decode(value).includes('revoked')){close();return}}
  }catch{}
  if(!dead)await new Promise(resolve=>setTimeout(resolve,5000))
 }
}
async function start(){
 const labels=await (await fetch('./xj3/navigation.json')).json()
 if(native){
  const {deviceApi}=await import('./device.mjs')
  session=await (await fetch('/identity.json')).json()
  device=deviceApi(session)
  document.addEventListener('visibilitychange',verifyAccount,{signal:controller.signal})
  const interval=setInterval(verifyAccount,30000)
  controller.signal.addEventListener('abort',()=>clearInterval(interval))
 }else session=await api('session')
 local=session.localTest
 await reload();root.replaceChildren()
 host=mountHost(root,{panels:{wallet,benefits,eco},session,labels,api,mount,settings,navigate,featureRoute,native:nativeAction,onExit:async()=>{if(native)return nativeAction('logout');try{await api('logout',{})}catch(e){if(!dead){report('未能确认服务端退出，当前页面已锁定。')}}finally{close()}}})
 uiReady=true;notifyActivity()
 if(!native){
  watch()
  const verify=async()=>{if(document.hidden||dead)return;try{if(JSON.stringify(await api('session'))!==JSON.stringify(session))close();else root.style.visibility=''}catch{if(!dead){root.style.visibility='hidden';report('连接中断，恢复后重新核对权限')}}}
  window.addEventListener('online',verify,{signal:controller.signal})
  document.addEventListener('visibilitychange',verify)
  if('serviceWorker' in navigator){
  const update=()=>{if(!dead&&navigator.onLine)navigator.serviceWorker.register('./sw.js',{scope:'./',updateViaCache:'none'}).then(r=>r.update()).catch(report)}
  window.addEventListener('online',update,{signal:controller.signal})
  document.addEventListener('visibilitychange',()=>{if(!document.hidden)update()},{signal:controller.signal})
  update()
 }
 }
}

const icons={
 upload:'M12 16V3M6 9l6-6 6 6M4 14v6h16v-6',
 tune:'M3 6h6m5 0h7M3 18h11m5 0h2M14 6a2.5 2.5 0 11-5 0 2.5 2.5 0 015 0M19 18a2.5 2.5 0 11-5 0 2.5 2.5 0 015 0',
 search:'M17 10a7 7 0 11-14 0 7 7 0 0114 0 M15 15l6 6',
 arr:'M5 12h14M13 6l6 6-6 6',prev:'M19 12H5m6-6-6 6 6 6',chev:'M9 6l6 6-6 6',
 pin:'M6 21V4q0-1 1-1h10q1 0 1 1v17l-6-4-6 4',
 target:'M21 12a9 9 0 11-9-9M16 12a4 4 0 11-4-4M12 12l9-9m-4 0v4h4',
 bars:'M4 20V12m8 8V3m8 17V7',
 stack:'M4 5q8-5 16 0v14q-8 5-16 0ZM4 5q8 5 16 0M4 10q8 5 16 0M4 15q8 5 16 0',
 note:'M14 4H5v16h14v-8M10 11l8-8 3 3-8 8-4 1z',
 clock:'M21 12a9 9 0 11-18 0 9 9 0 0118 0M12 6v6l4 2'
}
function sym(k,z=18){return `<svg width="${z}" height="${z}" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round"><path d="${icons[k]}"/></svg>`}
function tokens(k,count){return `<span class="chips ${k}" aria-hidden="true">`+Array.from({length:count},(_,i)=>`<i style="--i:${i}"></i>`).join('')+'</span>'}
function indexBar(title,action='file'){
 return `<div class="cap"><h1>${title}</h1>${btn(action,sym('upload',16)+'导入','small-import')}</div>`
}
function readout(v,l){return `<div><strong>${v}</strong><small>${l}</small></div>`}
const handRow=(h,i,d=h.decisions.find(x=>x.street===q.street)||pick(h))=>{
 const net=h.net==null?'—':(h.net>0?'+':'')+n(h.net)
 return btn('open',`<span class="pair">${cards(h.cards)}</span><span><strong>${esc(h.position)} <em>#${esc(h.id)}</em></strong><small>${esc(h.time?.slice(0,5)||h.date||'时间未知')}　${d?esc(streets[d.street])+esc(moves[d.action]):'回放'}</small></span><span class="net ${h.net>0?'pos':h.net<0?'neg':''}">${h.favorite?'★ ':''}${net} <small>BB</small></span>${sym('chev',15)}`,'handrow',i)
}
function home(){
 const other=zone==='sample'
 show(`<div class="cap"><h1>德州扑克私教</h1>${state.hands.length?btn('library','返回牌局库'):''}</div>
 <section class="start-art"><div class="rings"></div><div class="start-pack">${card('As')+card('Qs')}${tokens('redchip',4)+tokens('goldchip',2)+tokens('bluechip',7)}</div>
 <div class="start-copy"><span>NLH　/　赛后复盘</span><h2>找出值得<br>重看的那一手</h2></div></section>
 ${primary('file',sym('upload')+' 从手机选择牌谱')}
 ${state.pending?btn('draft','继续上次校验 · 查看待补记录 '+sym('chev'),'actionline'):''}
 ${(local||zone==='sample')?(other?soft('next','导入复测后的示例场次'):btn('sample',`<div>${cards(['As','Qs'])}</div><span><strong>体验示例牌局</strong><small>24 手 · 六人桌 · 独立示例牌库</small></span>${sym('chev')}`,'try-line')):''}
 <section class="guide"><h2>如何导入？</h2><p><b>01</b> 在原平台导出已结束的牌局。</p><p><b>02</b> 选择 PokerStars 官方英文手牌历史或 PHH 牌谱。</p><p><b>03</b> 确认自己的昵称或座位，再校验入库。</p></section>
 ${btn('help','查看来源与格式说明 '+sym('chev',15),'actionline')}`)
}
function help(){
 show(title('来源与格式','home')+box('<h2>PokerStars</h2>'+note('账户图标 → History → Hand History，申请手牌历史邮件，保存英文原文，无需改写。电脑也可在 PokerStars 设置中启用英文手牌历史保存。')+row('WePoker','暂未验证可导入的官方原文件'))+note('请选择有权读取的赛后手牌文件。校验会核对逐街行动、本人身份和结算。汇总战绩和截图无法用于逐街复盘。'))
}
function dashboard(){
 host?.setTab?.('dashboard')
 if(!state.hands.length)return home()
 const last=latestPlan()
 const h=last?.hand||state.hands.find(x=>pick(x)?.isLead)||state.hands.find(x=>pick(x))||state.hands[0]
 selected=h;di=last?.decision||pick(h);step=di?.index??0
 list=state.hands;scopeList=null;previous='dashboard'
 const s=summary(),f=h.frames[step],a=base()
 show(indexBar('我的复盘')+soft('review-queue','本次复盘')+
 `<section class="hero"><div class="hero-top"><b>继续上次复盘</b><span>#${esc(h.id)}　·　${esc(streets[f.street])}</span></div>
 <div class="hero-deal"><div><small>我 · ${esc(h.position)}</small>${cards(h.cards)}</div><div><small>公共牌</small>${f.board.length?cards(f.board):'<p>翻牌前</p>'}</div></div>
 <div class="hero-end"><span>底池 <b>${n(f.pot)} BB</b></span>${btn('replay','继续复盘 '+sym('arr',17))}</div></section>`+
 `<div class="figures">${readout(list.length,'已入库手牌')+readout(a.n,'同类机会')+readout(a.n?pct(a.hits,a.n):'—','转牌领打跟注率')}</div>`+
 (state.pending?btn('draft','待补记录 '+sym('chev',15),'pending'):'')+
 (di?`<div class="cap"><h2>今日专项</h2>${btn('progress','复测与实战 '+sym('chev',15))}</div>`+
 btn('plan',`<span class="miniIcon">${sym('target',24)}</span><span><strong>跟注门槛</strong><small>练习 ${s.practice.total}/10　·　复测 ${s.retest.total}/10</small></span>${sym('chev')}`,'try-line'):'')+
 `<div class="cap"><h2>最近的手牌</h2>${btn('library','全部牌局 '+sym('chev',15))}</div>`+list.slice(0,3).map((x,i)=>handRow(x,i)).join(''))
}
function library(restore=0){
 if(!state.hands.length)return show('<h1>牌局库</h1>'+note('尚未导入牌谱。')+primary('file','从手机选择牌谱')+(local?soft('sample','体验 24 手示例 · 独立牌库'):'')+(state.pending?soft('draft','继续校验'):''))
 list=filterHands(state.hands,q);scopeList=null
 const sources=batchOptions()
 const size=q.batch?state.hands.filter(inBatch).length:state.hands.length
 show(indexBar('牌局库')+
 soft('reports','复盘统计')+
 (q.batch&&Object.hasOwn(sources,q.batch)&&zone==='personal'?soft('review-queue','复盘本场',q.batch):'')+
 `<form id="search"><div class="searchbar"><label>${sym('search')}<input name="search" value="${esc(q.search)}" placeholder="手牌编号、备注或标记" aria-label="搜索手牌"><button>搜索</button></label>${btn('filter',sym('tune')+'筛选')}</div></form>
 <div class="quick">${['按钮位','对大盲','转牌','收藏'].map((v,i)=>btn('chip',(i===3?sym('pin',14):'')+v,(q[['position','vs','street','fav'][i]]?'chosen':''),i)).join('')}</div>`+
 (state.pending?btn('draft','查看待补记录 '+sym('chev',14),'pending'):'')+
 `<div class="cap"><h2>${q.batch?'本场':'全部'} ${size} 手 <small>· 筛出 ${list.length} 手</small></h2>${btn('clear','清空筛选')}</div>
 <div class="colheads"><span>手牌</span><span>位置 / 行动</span><span>净额</span></div>`+
 list.slice(0,limit).map((h,i)=>handRow(h,i)).join('')+(list.length>limit?soft('more','继续加载'):'')+
 (!list.length?note('没有符合条件的手牌，请调整筛选。'):'')+
 (list.length?primary('first','回放 #'+esc((list.find(h=>pick(h)?.isLead)||list[0]).id)+' '+sym('arr')):'')+
 note(q.batch?'本场已入库 '+size+' 手 · '+esc(sources[q.batch]):'已入库 '+size+' 手 · '+Object.keys(sources).length+' 场')+
 (q.batch?btn('deleteBatch','删除所选场次','danger'):'')+(state.records.length?soft('progress','训练与新牌谱验证'):'')+(zone==='sample'?soft('next','导入复测后的示例场次'):''),restore)
}
function replay(){
 const h=selected,f=h.frames[step],decision=h.decisions.find(d=>d.index===step),last=step===h.frames.length-1
 const street=f.street==='showdown'?'river':f.street
 const tabs=Object.keys(streets).slice(0,4).map(k=>h.frames.some(x=>x.street===k)?btn('street',streets[k],street===k?'chosen':'',k):`<span>${streets[k]}</span>`).join('')
 const actor=f.players.find(p=>p.seat===f.actor)?.position
 const pos=f.players.find(p=>p.seat===f.next)?.position
 const cost=decision?.toCall
 show(title('#'+h.id+'  牌桌回放',previous,btn('timeline','整手记录'))+
 `<div class="caption">${h.players.length} 人${h.mode==='cash'?'现金桌':'锦标赛'}　·　起始有效 ${n(h.startEffective)} BB</div>
 <div class="tabs">${tabs}</div>`+table(h,f,decision)+
 `<div class="replay-line"><b>${last?'结算':esc(actor||streets[f.street])}</b><span>${last?'本人净额 '+n(h.net)+' BB':esc(moves[f.action]||f.action)+(f.amount?' '+n(f.amount)+' BB':'')}</span>${btn('note',sym('note',16)+' 笔记')}</div>
 <div class="scrub"><i style="width:${100*(1+step)/h.frames.length}%"></i></div>
 <div class="transport">${btn('prevHand','上一手')}${btn('step',sym('prev')+'上一步','move',-1)}${btn('step','下一步'+sym('arr'),'move',1)}${btn('nextHand','下一手')}</div>`+
 (decision?primary('decision','分析当前决策 '+sym('arr')):h.decisions.length?primary('key','定位关键决策'):note('本手无可复核的本人决策'))+
 `<div class="cap"><h2>筹码明细</h2><small>剩余 / 本街投入 · BB</small></div>`+
 box(f.players.map(p=>row(esc(p.position)+' · '+esc(p.name),n(p.stack)+' / '+n(p.bet)+(p.allIn?'　全下':''))).join('')))
}

start().catch(e=>{if(!dead){root.textContent='工作区加载失败，请核对授权后重新打开。';report(e)}})
