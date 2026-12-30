// Host-owned mount. No credentials, business drafts or customer data in browser storage.
class BidMessage extends Error {}
const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))
const steps=['找标与时限','选择项目','资格与取件','研读文件','编制标书','核对报价','审标定稿','签章递交','开标评标','结果归档']
const groups=[['deadline','opening','date_terms'],['collection','submission'],['qualification'],['deadline','opening','bond','bond_terms','clarification','attachment','score'],['format','attachment','qualification'],['price_terms','limit','budget','estimate','risk'],['rejection','score'],['submission','sign'],['decryption','clarification'],['result']]
const btn=(a,t,p=false)=>'<button type="button" data-act="'+a+'" class="'+(p?'primary':'')+'">'+esc(t)+'</button>'
const wide=t=>'<div class="wide">'+t+'</div>'
const field=(o,k,l,type='text')=>'<label class="'+(type==='area'?'wide':'')+'">'+esc(l)+(type==='area'?'<textarea data-k="'+k+'">'+esc(o[k])+'</textarea>':'<input type="'+type+'" data-k="'+k+'" value="'+esc(type==='datetime-local'?o[k]?.slice(0,16):o[k])+'">')+'</label>'
const opt=(o,k,l,v)=>wide(esc(l)+'<div class="opts">'+v.split('|').map(t=>'<button data-k="'+k+'" data-val="'+esc(t)+'" class="'+(o[k]===t?'active':'')+'">'+esc(t)+'</button>').join('')+'</div>')
const stamp=()=>crypto.randomUUID()
const fresh=()=>({pack:'',rev:0,edition:1,state:'draft',events:[],body:{step:0}})
function amount(a){
 if(!/^\d{1,12}(\.\d{1,3})?$/.test(a.qty)||!/^\d{1,12}(\.\d{1,2})?$/.test(a.price))return null
 const num=(s,l)=>{let [x,y='']=String(s).split('.');return BigInt(x+y.padEnd(l,'0'))}
 return (num(a.qty,3)*num(a.price,2)+500n)/1000n
}
const yuan=n=>n===null?'待核价':String(n/100n)+'.'+String(n%100n).padStart(2,'0')
export function mountBid(view,scope,call,initial,bridge){
 const root=view.attachShadow({mode:'open'}),ctl=new AbortController()
 root.innerHTML='<link rel="stylesheet" href="'+esc(new URL('./bid.css',import.meta.url).href)+'"><div id="app"><aside><h2>智能投标</h2>'+btn('jobs','我的投标')+'<nav></nav>'+btn('company','公司资料')+btn('settings','设置')+'</aside><main><header></header><section><h1></h1><article><div class="grid"></div><div id="msg" role="status"></div><footer></footer></article></section></main></div><dialog></dialog>'
 const $=s=>root.querySelector(s),nav=$('nav'),grid=$('.grid'),dialog=$('dialog')
 const api=async(action,data={})=>{
  if(ctl.signal.aborted)throw new BidMessage('项目已关闭')
  const v=await bridge(action,data,{signal:ctl.signal})
  if(ctl.signal.aborted)throw new BidMessage('项目已关闭')
  return v
 }
 let job=fresh(),d=job.body,profile={body:{},rev:0},ctx,step=0,hits=[],list=[],panel={},dirty=false,busy=false,check=null,session={},request=null,offer=''
 const roles=r=>ctx.roles.includes('admin')||ctx.roles.includes(r)
 const expired=()=>!!d.deadline&&Date.parse(d.deadline)<=Date.now()
 const deadlineSources=()=>[...new Set((d.findings||[]).filter(x=>x.kind==='deadline').map(x=>x.value))]
 function deadlineUnclear(){
  const times=deadlineSources()
  return !!(d.sha256||times.length)&&(times.length!==1||times[0]!==d.deadline?.slice(0,16)||d.dateUncertain)
 }
 const dateReady=()=>Number.isFinite(Date.parse(d.deadline))&&!expired()&&(!deadlineUnclear()||!!d.deadlineEvidence?.trim()&&d.checkedChanges===true)
 const locked=()=>job.state!=='draft'||expired()
 const identify=()=>({pack:job.pack,edition:job.edition,rev:job.rev})
 function accept(j){job=j;d=j.body;dirty=false;request=null;check=null;offer='';session={}}
 function change(){dirty=true;check=null;request=null;d.approval=false}
 function msg(t){$('#msg').textContent=t;if(t)$('#msg').scrollIntoView({block:'nearest'})}
 async function write(action,data){
  const signature=JSON.stringify([action,data])
  if(request?.signature!==signature)request={signature,id:stamp()}
  const value=await api(action,{...data,requestId:request.id})
  request=null;return value
 }
 async function save(){
  if(job.state!=='draft')return
  if(!d.title?.trim())throw new BidMessage('请先填写项目名称')
  if(!job.rev)job.pack=(d.lot||'').trim()
  if(d.approval&&!dirty&&d.profileVersion===profile.rev)return
  d.step=step
  if(d.profileVersion!==profile.rev)d.approval=false
  d.profileVersion=profile.rev
  accept(await write('save',{...identify(),body:d}))
 }
 function prices(){
  let sum=0n,valid=!!d.lines?.length
  for(const [i,a] of (d.lines||[]).entries()){
   let p=amount(a);if(!p)valid=false
   if(p)sum+=p
   const box=$('#sub'+i);if(box)box.textContent=yuan(p)
  }
  const cap=amount({qty:'1',price:d.limit}),risk=amount({qty:'1',price:d.risk})
  if($('#total'))$('#total').textContent=valid?'合计 '+yuan(sum)+' 元　'+(cap&&sum>cap?'超限 '+yuan(sum-cap)+' 元':risk&&sum<risk?'低于警戒值，请核对成本':cap?'距限价 '+yuan(cap-sum)+' 元':(d.findings||[]).some(x=>x.scanned&&x.kind==='limit')?'请按原件填写最高限价':'未提供限价'):'请补齐各项数量与单价，核对零价'
 }
 function documents(){
  let found=(d.findings||[]).filter(a=>groups[step].includes(a.kind))
  return (found.length?wide('<b>文件依据 · '+esc(d.document)+'</b>'+found.map(a=>'<div class="entry"><b>'+esc(a.label)+' · 第 '+esc(a.page)+' 页</b><p>'+esc(a.excerpt)+'</p></div>').join('')):'')+(step<4?(d.warnings||[]).map(w=>wide(esc(w))).join(''):'')
 }
 function draw(){
  if(!ctx)return
  const f=(...a)=>field(d,...a),o=(...a)=>opt(d,...a)
  if(!nav.children.length)nav.innerHTML=steps.map((t,i)=>'<button data-act="step:'+i+'"><i>'+(i+1)+'</i>'+t+'</button>').join('')
  Array.from(nav.children).forEach((b,i)=>b.className=i===step?'active':'')
  $('header').innerHTML='<strong>'+esc(d.title||'智能投标')+'</strong><small>'+esc(profile.body.name||'公司资料待填')+' · '+esc(job.pack||'整体项目')+' · 第 '+job.edition+' 版 · '+(job.state==='frozen'?'回执已登记':job.state==='pending'?'等待回查':expired()?'已截止':dirty?'未保存':job.rev?'已保存':'新草稿')+'</small>'
  $('h1').textContent=(step+1)+' / '+steps.length+'　'+steps[step]
  let html='',next=step<9?steps[step+1]:'查看归档记录',act='next'
  if(step===0){
   html=wide('<label>读取招标文件<input type="file" id="file" accept=".pdf,.docx,.txt"></label>')+
    wide(field(session,'query','地区、产品或服务')+btn('search','查找公告')+(!ctx.sources.length?'<p>未开通公告来源</p>':''))+
    hits.map((a,i)=>wide(btn('hit:'+i,a.kind+' · '+a.title+' · '+(a.lot||'整体项目')+' · '+a.site)+'<p>'+esc(a.date)+' · '+esc(a.url)+'</p>')).join('')+
    (d.document?wide('<b>'+esc(d.document)+'</b> · '+d.pages+' 页　'+esc(d.title)):'')
  }
  if(step===1)html=f('title','项目名称')+f('projectCode','项目编号')+f('lot','标段或包号')+f('origin','公告来源')+wide('投标公司　'+esc(profile.body.name||'未填写')+btn('company','核对公司资料'))+f('document','正式文件及版本')
  if(step===2){
   const co=job.state==='frozen'?job.profile:profile.body
   html=wide('<b>企业证照与业绩</b><p>'+esc(co.name)+'　'+esc(co.cases)+'</p>'+(co.records||[]).map(r=>'<p>'+esc([r.name,r.grade,r.date].join(' · '))+'　'+(r.date&&d.deadline&&r.date<d.deadline.slice(0,10)?'有效期未覆盖截止日':'待核对')+'</p>').join('')+btn('company','补充证明'))+
   o('qual','审查方式','资格预审|资格后审')+(d.qual==='资格预审'?o('pre','预审结果','待申请|已申请|已通过|未通过'):'')+f('qualification','企业、人员和业绩要求','area')+f('proof','对应证明、原文页码及复核理由','area')+o('eligibility','逐项核对结论','符合|待补充|不符合')
  }
  if(step===3)html=f('deadline','递交截止（北京时间）','datetime-local')+f('opening','开标时间（北京时间）','datetime-local')+f('terms','必须响应的要求','area')+f('scoring','评分办法','area')+f('changes','答疑及变更','area')+o('bondRule','保证金','需要提供|无需提供')+(d.bondRule==='需要提供'?f('bondProof','保证金凭证及时间'):'')+f('destination','递交平台或地点')+o('channel','递交方式','电子递交|现场递交|邮寄递交')+o('sign','签章','需要签章|无需签章')+o('unlock','开标解密','需要解密|无需解密')+wide(btn('confirmChanges',d.checkedChanges?'已确认最新文件':'确认文件与补遗'))
  if(step===4)html=o('annex','另册图纸和清单','齐全|待补|无另册')+f('materials','证明材料和附件目录','area')+wide(btn('outline','插入响应提纲')+(ctx.assistant?btn('compose','按条款起草'):'')+(offer?'<div id="proposal"><p>'+esc(offer)+'</p>'+btn('adopt','追加到正文')+'</div>':''))+f('response','逐项响应','area')+wide(btn('review',d.reviewed?'已核对正文与附件':'确认正文与附件'))
  if(step===5){
   html=roles('quote')?f('limit','最高限价（元）')+f('risk','风险警戒值（元）')+(d.lines||[]).map((a,i)=>'<div class="cost" data-i="'+i+'">'+field(a,'line','清单项目')+field(a,'unit','单位')+field(a,'qty','数量')+field(a,'price','含税单价')+'<b id="sub'+i+'"></b>'+btn('del:'+i,'删除此项')+'</div>').join('')+wide(btn('add','添加报价明细')+'<p id="total"></p>'+btn('price',d.priceChecked?'已核价':'确认按原清单核价')):wide('无核价权限')
  }
  if(step===6){
   html=wide(btn('check','检查缺项')+btn('export','导出草稿'))+wide(esc(d.response))+(check?wide('<b>含税合计 '+esc(check.total)+' 元</b>'+check.issues.map(v=>btn('step:'+v.step,v.message)).join('')+(check.issues.length?'':'<p>未发现缺项</p>')):'')+(roles('submit')&&!locked()?wide(btn('approve',d.approval?'已确认定稿':'确认定稿')):'')
  }
  if(step===7){
   html=wide('递交到　'+esc(d.destination)+'　截止　'+esc(d.deadline||'待核实')+'')
   if(job.receipt)html+=wide('已登记 '+esc(job.receipt.number)+' · '+esc(job.receipt.acceptedAt))
   if(job.state!=='frozen'&&roles('submit')&&d.approval&&dateReady()){
    html+=field(session,'number','回执号')+field(session,'submittedAt','实际提交（北京时间）','datetime-local')+field(session,'acceptedAt','受理时间（北京时间）','datetime-local')+field(session,'evidence','平台记录及回查依据','area')+wide(btn('pending','登记待回查')+btn('receipt','已核实，登记回执')+(job.state==='pending'?btn('return','登记退回原因并复审'):''))
   }else if(!d.approval)html+=wide(btn('step:6','返回审标定稿'))
  }
  if(step>=8){
   html=wide((job.events||[]).map(x=>'<p>'+esc(x.note)+'</p>').join('')||'暂无跟进记录')
   if(job.state==='frozen'&&roles('submit'))html+=opt(session,'kind','记录类型',step===8?'解密记录|开标记录|评标澄清':'候选人公示|中标通知|未中标|终止|合同跟进|保证金退还')+field(session,'note','依据、时间与后续安排','area')+wide(btn('event','记录本次跟进'))
  }
  const team=ctx.tasks&&job.rev&&[2,3,4,5,6].includes(step)?wide(btn('tasks','分工与待办')):''
  const news=step===0&&ctx.sources.length?wide(btn('inbox','公告变更')+(profile.body.keywords?btn('watch','刷新关注项目'):'')):''
  const dueNote=step===3&&deadlineUnclear()?wide('截止时间依据　'+esc(deadlineSources().join('、')||'未读出完整时间')+f('deadlineEvidence','采用的文件、页码及时间依据','area')):''
  grid.innerHTML=team+news+dueNote+(step===2?wide(btn('assess','比对公司资质')+'<div id="assessment"></div>'):'')+html+documents()
  if(!dateReady()&&job.state!=='frozen'){
   if(!expired())$('header small').textContent='截止时间待核 · 仅可备稿'
   if(step>=6){
    for(const b of grid.querySelectorAll('[data-act=approve],[data-act=receipt],[data-act=pending]'))b.remove()
    grid.insertAdjacentHTML('afterbegin',wide(expired()?'已截止':btn('step:3','核对截止时间')))
   }
  }
  if(step===5)prices()
  if(step===3&&job.state==='draft'&&roles('edit')){
   grid.insertAdjacentHTML('afterbegin',wide('<label>追加补遗或澄清文件<input type="file" id="supplement" accept=".pdf,.docx,.txt"></label>'))
  }
  if(job.rev&&$('#app [data-k=lot]'))$('[data-k=lot]').disabled=true
  if(locked()&&step<7)grid.querySelectorAll('input,textarea,button').forEach(b=>{if(!['export','check','assess'].includes(b.dataset.act)&&!b.dataset.act?.startsWith('step:'))b.disabled=true})
  if(job.state==='draft'&&roles('edit')){
   for(const el of grid.querySelectorAll('#file,#supplement'))el.disabled=false
   if(!expired()||!d.sha256||d.dateUncertain)for(const el of grid.querySelectorAll('[data-k=deadline],[data-k=deadlineEvidence]'))el.disabled=false
  }
  if(!roles('edit')&&step<7)grid.querySelectorAll('input:not([data-k=query]),textarea,button:not([data-act^="step:"]):not([data-act=search]):not([data-act=assess]):not([data-act=check]):not([data-act=inbox]):not([data-act=tasks])').forEach(b=>b.disabled=true)
  $('footer').innerHTML=(step?btn('step:'+(step-1),'上一步'):'')+(!locked()&&roles('edit')?btn('save','保存草稿'):'')+(job.state==='frozen'&&roles('edit')?btn('revise','继续修订')+btn('fresh','另建修订'):'')+btn(act,next,true)
  msg('')
 }
 function showPanel(kind){
  const co=kind==='company'
  panel=structuredClone(profile.body)
  panel.records??=[]
  dialog.dataset.kind=kind
  function body(){
   dialog.innerHTML='<h2>'+(co?'公司资料':'设置')+'</h2><p>所属企业 '+esc(ctx.company)+'</p>'+(co?field(panel,'name','公司全称')+field(panel,'scope','主营业务')+field(panel,'cases','业绩和证明出处','area')+
   panel.records.map((a,i)=>'<div class="cert" data-i="'+i+'">'+field(a,'name','资质名称')+field(a,'grade','等级')+field(a,'date','有效期至','date')+btn('remove:'+i,'删除')+'</div>').join('')+btn('cert','添加资质'):opt(panel,'site','关注来源',['全部',...ctx.sources].join('|'))+field(panel,'keywords','关注关键词'))+'<footer>'+btn('close','取消')+btn('profile','保存并返回',true)+'</footer><p id="notice"></p>'
  }
  body();dialog.redraw=body;dialog.showModal()
 }
 function report(err){
  if(ctl.signal.aborted)return
  const message=err.status===409?'版本已变更，请重新打开标包':err.status===403?'无操作权限':err instanceof BidMessage?err.message:err.status===400?'资料不完整或格式有误':err.status===413?'文件过大':'操作未完成，请核对记录'
  if(dialog.open&&$('#notice'))$('#notice').textContent=message
  else msg(message)
 }
 async function guard(fn){
  const app=$('#app')
  if(busy||ctl.signal.aborted||!app)return
  busy=true;app.inert=true;dialog.inert=true
  try{await fn()}catch(e){report(e)}finally{
   busy=false
   if(!ctl.signal.aborted&&app.isConnected&&root.contains(app)){app.inert=false;dialog.inert=false}
  }
 }
 const move=i=>{step=i;draw();$('main').scrollTop=0}
 function freshStart(){if(dirty&&!confirm('尚有修改未保存，放弃这些修改？'))return false;accept(fresh());return true}
 function date(v){return v?v.slice(0,16)+':00+08:00':''}
 function input(a){
  const k=a.dataset.k;if(!k)return
  let val=a.dataset.val??a.value
  if(a.type==='datetime-local')val=date(val)
  const i=a.closest('[data-i]')?.dataset.i
  if(dialog.open){(i==null?panel:panel.records[i])[k]=val;return}
  if(step>=7||k==='query'){session[k]=val
    if(k==='acceptedAt'&&d.deadline&&Date.parse(val)>Date.parse(d.deadline))msg('受理晚于截止，请核实提交记录')
    return
  }
  if(locked()&&!(job.state==='draft'&&['deadline','deadlineEvidence'].includes(k)))return
  if(k==='deadline'){delete d.deadlineEvidence;delete d.eligibility;if($('[data-k=deadlineEvidence]'))$('[data-k=deadlineEvidence]').value=''}
  const row=a.closest('[data-rule]')
  if(row){
   d.reviews??={}
   d.reviews[row.dataset.rule]??={}
   d.reviews[row.dataset.rule][k]=val
  }else if(i!=null)d.lines[i][k]=val;else d[k]=val
  if(step===2&&['qualification','qual','pre'].includes(k)){
   $('#assessment').textContent='资格条件已变更，请重新比对'
  }
  if(step===2&&k!=='eligibility')delete d.eligibility
  if(step===3)d.checkedChanges=false
  if(step<=4&&offer){
   offer=''
   $('#proposal')?.remove()
  }
  const reset={3:['confirmChanges','确认文件与补遗'],4:['review','确认正文与附件'],5:['price','确认按原清单核价']}[step]
  if(reset){
   const button=grid.querySelector('[data-act="'+reset[0]+'"]')
   if(button)button.textContent=reset[1]
  }
  if(step<=4)d.reviewed=false
  if(step<=5)d.priceChecked=false
  change();prices()
  $('header small').textContent='未保存'
 }
 async function upload(file, supplement=false){
  if(!file)return
  if(!supplement&&dirty&&!confirm('读取文件会替换未保存的内容。确定继续？'))return
  if(file.size>24*1024*1024)throw new BidMessage('文件过大，请分册读取')
  msg('读取中')
  const bytes=new Uint8Array(await file.arrayBuffer());let bin=''
  for(let i=0;i<bytes.length;i+=24576)bin+=String.fromCharCode(...bytes.subarray(i,i+24576))
  const info=await api('readFile',{filename:file.name,base64:btoa(bin)})
  if(supplement){
   if(job.state!=='draft'||!d.title)throw new BidMessage('请选择项目或新建修订')
   d.addenda??=[]
   if(d.sha256===info.sha256||d.addenda.some(x=>x.sha256===info.sha256))throw new BidMessage('文件已读取')
   const update=info.findings.map(f=>({...f,label:file.name+' · '+f.label}))
   const affected=k=>update.some(f=>f.kind===k)
   d.findings=[...update,...(d.findings||[])]
   d.warnings=[...info.warnings,...(d.warnings||[])]
   d.addenda.push({name:file.name,sha256:info.sha256})
   d.changes=(d.changes||'')+'\n'+file.name+' · 待逐条复核'
   if(affected('deadline')||affected('date_terms')){delete d.deadline;delete d.opening;delete d.eligibility;delete d.deadlineEvidence;d.dateUncertain=true}
   if(affected('opening'))delete d.opening
   if(affected('qualification')){delete d.eligibility;delete d.pre;delete d.proof}
   if(affected('attachment'))delete d.annex
   if(affected('limit'))delete d.limit
   if(affected('risk'))delete d.risk
   if(affected('bond')||affected('bond_terms')){delete d.bondRule;delete d.bondProof}
   d.checkedChanges=d.reviewed=d.priceChecked=false
   change();draw();msg('补遗已添加，待复核');return
  }
  accept(fresh())
  const findings=info.findings||[]
  const only=k=>{
   const rows=findings.filter(x=>x.kind===k)
   if(rows.some(x=>x.scanned))return ''
   const values=[...new Set(rows.map(x=>x.value))]
   return values.length===1?values[0]:''
  }
  const lines=k=>[...new Set(findings.filter(x=>x.kind===k).map(x=>'第 '+x.page+' 页 · '+x.value))].join('\n')
  Object.assign(d,{document:file.name,sha256:info.sha256,pages:info.pages,findings,warnings:info.warnings,title:info.title||'',origin:file.name,deadline:date(only('deadline')),opening:date(only('opening')),limit:roles('quote')?only('limit'):undefined,risk:roles('quote')?only('risk'):undefined,qualification:lines('qualification'),scoring:lines('score'),changes:lines('clarification')})
  d.dateUncertain=findings.some(x=>x.kind==='deadline'&&x.scanned||x.kind==='date_terms'&&x.label.includes('递交截止'))
  if(d.dateUncertain)d.deadline=''
  change();draw();msg(expired()?'已截止':'已读取')
 }
 let tasks=[],notices=[]
 async function showTasks(){
  tasks=(await api('task.list',{pack:job.pack,edition:job.edition})).items
  const labels={assigned:'待领取',claimed:'办理中',submitted:'待复核',returned:'待修改',confirmed:'已确认','task.claim':'领取','task.submit':'提交复核','task.return':'退回补充','task.confirm':'确认完成'}
  panel={chapter:steps[step]};dialog.dataset.kind='tasks'
  dialog.innerHTML='<h2>分工与待办</h2><p>'+esc(d.title)+' · 第 '+job.edition+' 版</p>'+
    (tasks.map((task,i)=>'<div class="entry"><b>'+esc(task.chapter)+' · '+esc(labels[task.state])+'</b><p>'+esc(task.assignee)+' · '+esc(task.due)+'</p>'+task.actions.map(action=>btn(action+':'+i,labels[action])).join('')+'</div>').join('')||'<p>暂无待办</p>')+
    (roles('edit')&&!locked()?field(panel,'chapter','章节或事项')+field(panel,'assignee','企业成员编号')+field(panel,'due','完成时间（北京时间）','datetime-local')+btn('task.create','分派任务',true):'')+
    '<footer>'+btn('close','返回标包')+'</footer><p id="notice"></p>'
  if(!dialog.open)dialog.showModal()
 }
 async function inbox(){
  const r=await api('inbox');notices=r.items
  dialog.dataset.kind='news'
  dialog.innerHTML='<h2>公告变更 · '+r.unread+' 条未读</h2>'+
    r.statuses.filter(x=>x.error).map(x=>'<p>'+esc(x.site)+' · 暂不可用　上次更新：'+esc(x.lastSuccess||'暂无')+'</p>').join('')+
    (notices.map((x,i)=>'<div class="entry"><b>'+esc(x.kind)+' · '+esc(x.title)+'</b><p>'+esc(x.site)+' · '+esc(x.date)+'　'+esc(x.lot)+'</p><p>'+esc(x.url)+'</p>'+(x.read?'已读':btn('ack:'+i,'标记已读'))+'</div>').join('')||'<p>暂无公告</p>')+
    '<footer>'+btn('close','返回找标')+'</footer><p id="notice"></p>'
  if(!dialog.open)dialog.showModal()
 }
 async function run(a){
  const [cmd,arg]=a.split(':'),n=Number(arg)
  if(['approve','receipt','pending'].includes(cmd)&&!dateReady()){draw();throw new BidMessage('截止时间待核或已过期')}
  if(cmd==='inbox'){await inbox();return}
  if(cmd==='ack'){await api('ack',{id:notices[n].id});await inbox();return}
  if(cmd==='tasks'){await showTasks();return}
  if(cmd.startsWith('task.')){
   const task=tasks[n]
   const fields=cmd==='task.create'?{chapter:panel.chapter,assignee:panel.assignee,due:panel.due}:{id:task.id,rev:task.rev}
   if(cmd==='task.submit'&&dirty)throw new BidMessage('请先保存标包')
   await write(cmd,{pack:job.pack,edition:job.edition,...fields});await showTasks();return
  }
  if(cmd==='step'){move(n);return}
  if(cmd==='assess'){
   const r=await api('assess',{body:d})
   $('#assessment').innerHTML=r.items.map(x=>{
    const summary=esc([x.status,x.label,x.reason,x.page?'第 '+x.page+' 页':''].join(' · '))
    const proof=d.reviews?.[x.key]||{}
    const form=x.status==='待核实'&&!locked()&&roles('edit')?
      field(proof,'clause','公告或补遗页码、条款号')+field(proof,'reference','证明名称及档案位置')+field(proof,'reason','核对结论及理由'):''
    return '<div class="entry" data-rule="'+esc(x.key)+'"><p>'+summary+'</p>'+form+'</div>'
   }).join('')||'缺少可核条款，需回查公告。'
   return
  }
  if(cmd==='close'){dialog.close();return}
  if(cmd==='company'||cmd==='settings'){showPanel(cmd);return}
  if(cmd==='cert'||cmd==='remove'){if(cmd==='cert')panel.records.push({});else panel.records.splice(n,1);dialog.redraw();return}
  if(cmd==='profile'){
   if(dialog.dataset.kind==='company'&&!panel.name?.trim())throw new BidMessage('请填写公司名称')
   profile=await write('profile.save',{rev:profile.rev,body:panel});dialog.close()
   if(job.state==='draft'){change();delete d.eligibility;delete d.pre}
   draw();msg('资料已保存');return
  }
  if(cmd==='jobs'){
   list=(await api('list')).items
   dialog.dataset.kind='list'
   dialog.innerHTML='<h2>我的投标</h2>'+list.map((j,i)=>wide(btn('open:'+i,[j.body.title,j.pack,'第 '+j.edition+' 版',j.state==='frozen'?'回执已登记':j.state==='pending'?'等待回查':'草稿',j.updated].join(' · ')))).join('')+'<footer>'+btn('close','返回')+btn('new','新建投标')+'</footer>'
   dialog.showModal();return
  }
  if(cmd==='open'||cmd==='new'){
   if(dirty&&!confirm('有修改未保存，确定离开？'))return
   const j=list[n];const t=cmd==='new'?fresh():await api('get',{pack:j.pack,edition:j.edition})
   accept(t);dialog.close();move(job.state==='draft'?d.step||0:7);return
  }
  if(cmd==='search'||cmd==='watch'){
   const r=cmd==='watch'?await api('watch'):await api('search',{query:session.query||profile.body.keywords||'',site:profile.body.site==='全部'?'':profile.body.site})
   hits=r.items;draw();msg(!r.configured?'未开通公告来源':r.unavailable.length?'来源暂不可用，保留历史公告：'+r.unavailable.join('、'):'找到 '+hits.length+' 个标包，'+r.unread+' 条未读公告。');return
  }
  if(cmd==='hit'){
   const x=hits[n]
   if(x.kind==='撤销')throw new BidMessage('项目已撤销')
   if(!freshStart())return
   Object.assign(d,{title:x.title,origin:x.url,projectCode:x.code,lot:x.lot,changes:(x.history||[]).filter(y=>y.kind!=='新公告').map(y=>[y.kind,y.date,y.title,y.url].join(' · ')).join('\n')})
   change();move(1);return
  }
  if(cmd==='next'){
   if(step===9){await run('jobs');return}
   if(!locked()&&step===1&&(!d.title?.trim()||!d.origin?.trim()))throw new BidMessage('请填写项目名称和公告来源')
   if(!locked()&&step===4){
    checkResponse()
    if(!d.reviewed)throw new BidMessage('请确认正文与附件')
   }
   if(!locked()&&step===6&&!d.approval){await run('check');msg('待复核');return}
   if(!locked()&&step===7&&job.state!=='frozen')throw new BidMessage('待核对回执')
   move(step+1);return
  }
  if(cmd==='add'||cmd==='del'){d.lines??=[];if(cmd==='add')d.lines.push({});else d.lines.splice(n,1);d.priceChecked=false;change()}
  if(cmd==='review')checkResponse()
  if(cmd==='adopt'&&!offer)throw new BidMessage('请重新起草')
  if(cmd==='outline'||cmd==='compose'){
   if(!d.terms?.trim()){move(3);throw new BidMessage('请填写必须响应的要求')}
   if(cmd==='compose'&&!d.materials?.trim())throw new BidMessage('请填写证明材料和附件目录')
  }
  if(cmd==='outline'||cmd==='adopt'){d.response=(d.response||'')+'\n'+(cmd==='adopt'?offer:(d.terms||'')+'\n响应措施：\n证明：'+(d.materials||''));d.reviewed=false;d.priceChecked=false;offer='';change()}
  if(['review','price','confirmChanges'].includes(cmd)){d[{review:'reviewed',price:'priceChecked',confirmChanges:'checkedChanges'}[cmd]]=true;change()}
  if(cmd==='save'){await save();draw();msg('草稿已保存');return}
  if(['compose','export','check','approve'].includes(cmd)){
   if(dirty||!job.rev)await save()
   if(cmd==='compose'){
    offer='';$('#proposal')?.remove()
    const r=await api('compose',identify())
    if(r.tooLong)throw new BidMessage('材料过长，请按条款逐项填写响应')
    if(!r.text?.trim())throw new BidMessage('未生成正文，请重新起草')
    offer=r.text
   }
   if(cmd==='export'){
    const r=await api('export',identify()),url=URL.createObjectURL(new Blob([Uint8Array.from(atob(r.base64),c=>c.charCodeAt(0))],{type:'application/vnd.openxmlformats-officedocument.wordprocessingml.document'}))
    const el=document.createElement('a');el.href=url;el.download='投标草稿.docx';el.click();setTimeout(()=>URL.revokeObjectURL(url),30000);return
   }
   if(cmd==='check'||cmd==='approve'){
    check=await api('check',identify())
    if(cmd==='approve'&&!check.issues.length){accept(await write('save',{...identify(),body:{...d,approval:true}}));move(7);return}
   }
  }
  if(cmd==='revise'||cmd==='fresh'){
   accept(await write('revise',{...identify(),fresh:cmd==='fresh'}));move(4);return
  }
  if(cmd==='receipt'||cmd==='pending'){
   if(!session.number||!session.submittedAt||!session.acceptedAt||cmd==='receipt'&&!session.evidence?.trim())throw new BidMessage('请核对回执编号、提交与受理时间，并记录核查依据。')
   if(Date.parse(session.acceptedAt)>Date.parse(d.deadline)&&cmd==='receipt'&&!confirm('受理晚于截止，请核对实际提交时间与平台结果。确定保存人工记录？'))return
   accept(await write('receipt',{...identify(),receipt:{...session,deadline:d.deadline,checked:cmd==='receipt'}}));move(cmd==='receipt'?8:7);return
  }
  if(cmd==='event'||cmd==='return'){
   const event=cmd==='return'?{kind:'returned',note:session.evidence}:{kind:session.kind,note:session.note}
   if(!event.kind||!event.note?.trim())throw new BidMessage('请填写类型和记录依据')
   accept(await write('event',{...identify(),event}));move(cmd==='return'?6:step);return
  }
  draw()
 }
 function checkResponse(){
  if(!['齐全','无另册'].includes(d.annex))throw new BidMessage('请核对另册图纸和清单')
  if(!d.materials?.trim())throw new BidMessage('请填写证明材料和附件目录')
  if(!d.response?.trim()||d.response.includes('【待补')||/响应措施[：:]\s*(?:证明[：:]|$)/.test(d.response))throw new BidMessage('请补齐逐项响应')
 }
 root.addEventListener('input',ev=>input(ev.target))
 root.addEventListener('change',ev=>{if(['file','supplement'].includes(ev.target.id))guard(()=>upload(ev.target.files[0],ev.target.id==='supplement'))})
 root.addEventListener('click',ev=>{
  const b=ev.target.closest('button');if(!b||busy)return
  if(b.dataset.val){input(b);if(dialog.open)dialog.redraw();else draw();return}
  if(b.dataset.act)guard(()=>run(b.dataset.act))
 })
 guard(async()=>{ctx=await api('context');profile=await api('profile.get');session.query=profile.body.keywords||'';draw()})
 return {dispose(){ctl.abort();root.replaceChildren();session={};d={};profile={};job={};hits=[];list=[]}}
}
