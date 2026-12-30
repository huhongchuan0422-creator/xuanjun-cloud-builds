'use strict';
const $=s=>document.querySelector(s),esc=t=>String(t??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;'),money=n=>'¥'+Number(n).toFixed(2);
const button=(t,a,c='')=>'<button class="'+c+'" onclick="'+a+'">'+t+'</button>',tag=t=>'<span class="tag">'+esc(t)+'</span>',box=h=>'<div class="card">'+h+'</div>',head=(a,b)=>'<h1 class="title">'+a+'</h1><p class="sub">'+b+'</p>',note=t=>'<p class="note">'+t+'</p>',actions=(back,ok,act)=>'<div class="actions">'+button('返回',back)+button(ok,act,'primary')+'</div>',error=t=>$('#error').textContent=t;
const roles=['财务','销售','运营'],tasksNav=['找 Token','找任务','发布任务','发布 Token','我的协作'],aiNav=['数字员工','我的对话','用量与权限'];
const millions=n=>Number.isSafeInteger(n)&&n>=0?String(n/1e6):'未取得';
const yuan=n=>Number.isSafeInteger(n)&&n>=0?money(n/100):'未取得';
const price=n=>yuan(n)+' / 百万 Token';
const feeText='成交后从供应方收入中扣取 5% 平台手续费，需求方不另付。未使用的预留金额不收手续费。';
const terms=()=>page===3?note(feeText):'';
function splitFee(fen){if(page!==3)return '';
 const charge=Math.round(fen*5/100);
 return '<div class="note">按全额成交估算<div class="spread"><span>平台手续费（5%）</span><b>'+yuan(charge)+'</b></div><div class="spread"><span>供应方实收</span><b>'+yuan(fen-charge)+'</b></div></div>'
}
let staff=['#employees','#employee-admin'].includes(location.hash),page=0,sub='',state={},active=null,sendRequest=null,epoch=0,pending=false;
let posts={},drafts={},post={},pick=null,qty='',budget='',lower=false,quoted=null,files=[],targets=[],invite=null;
const vendor=()=>state.providers?.find(x=>x.id===post.vendor),account=()=>vendor()?.accounts?.find(x=>x.id===post.account);
const order=()=>state.orders?.find(x=>x.id===active);
const key=()=>staff?'employee:'+active:'task:'+active;
function mount(view,handler){
 epoch++;editor=null;employeeId=null;emails=[];posts={};page=0;state=view||{};sendRequest=handler;drafts={};post={};files=[];active=null;pending=false;invite=null;quoted=null;pick=null;go(0)
}
window.mountWorkspace=mount;
async function ask(action,params,done){
 if(pending)return;
 if(!sendRequest)return error('任务协作服务尚未接通，本次操作未提交。');
 let id=epoch;pending=true;
 try{
  const reply=await sendRequest(action,params);
  if(id!==epoch)return;
  if(!reply?.ok){
   if(!staff&&reply?.code==='OVERSEAS_MODEL_CONNECTION_FAILED'&&['quote','accept','send'].includes(action)){
    error('海外模型连接失败，请检查网络后重试。');
    try{
     const url=new URL(state.networkHelpUrl);
     if(url.protocol==='https:'&&!url.username&&!url.password){
      const link=document.createElement('a');
      link.href=url.href;link.target='_blank';link.rel='noopener noreferrer';
      link.textContent='推荐 VPN 工具';
      $('#error').append(' ',link);
     }
    }catch{}
    return
   }
   return error(reply?.message||'未取得确认，请核对原记录。')
  }
  if(reply.view)state=reply.view;
  pending=false;done(reply)
 }catch(e){if(id===epoch)error('未取得回执，请先查询原记录。')}
 finally{if(id===epoch)pending=false}
}
function go(n){if(pending)return;if(page===2||page===3)posts[page]=post;page=n;post=posts[n]||{};sub='';quoted=null;invite=null;render()}
function render(){
 document.title=staff?'玄钧AI新 · 数字员工':'玄钧AI新 · 任务协作';
 const nav=$('nav'),x=nav.scrollLeft,y=nav.scrollTop;
 $('#app').textContent=staff?'企业版':'通用版';$('#owner').textContent=state.displayName||'';
 nav.innerHTML=(staff?aiNav:tasksNav).map((v,i)=>button(v,'go('+i+')',i===page?'on':'')).join('');
 nav.scrollLeft=x;nav.scrollTop=y;$('#error').textContent='';
 if(nav.scrollWidth>nav.clientWidth)nav.querySelector('.on')?.scrollIntoView({block:'nearest',inline:'nearest'});
 $('#view').innerHTML=staff?employees():market();
 if(!staff&&page===2&&!sub)previewFee();
 if($('.thread'))$('.thread').scrollTop=$('.thread').scrollHeight;
 window.scrollTo(0,0)
}
function unavailable(label){return note('尚未取得'+label+'。请在已登录的客户端中查看。')+button('重新读取',"ask('refresh',{},render)")}

function selectVendor(i){post.vendor=state.providers[i].id;post.account=null;post.lines=Object.create(null);post.model=null;post.rate='';render()}
function selectAccount(i){post.account=vendor().accounts[i].id;post.lines=Object.create(null);post.auto=true;render()}
function available(x){
 if(!Number.isSafeInteger(x.remaining)||!Number.isSafeInteger(x.reserved)||x.remaining<0||x.reserved<0||x.stale||x.quotaType!=='tokens')return null;
 return Math.max(0,x.remaining-x.reserved)
}
function stockRows(a){
 if(!a)return '';
 return '<label><input type="checkbox" id="automatic" '+(post.auto?'checked':'')+' onchange="post.auto=this.checked;render()"> 自动获取可上架余量</label>'+
 '<div class="spread"><small>单位为百万 Token，已扣除其他任务预留</small>'+button('刷新余量',"ask('refresh',{},render)")+'</div>'+
 a.models.map((m,i)=>{
  let q=available(m),d=post.lines[m.id]||{};
  return '<div class="line"><label><input type="checkbox" '+(q>0?(d.sel?'checked':''):'disabled')+' onchange="lineEdit('+i+',\'sel\',this.checked)"> '+esc(m.name)+'</label>'+
  (q===null?note('暂未取得可核实的总量，不能上架。'):'<p>剩余 '+millions(m.remaining)+' · 已预留 '+millions(m.reserved)+' · 可上架 <b>'+millions(q)+'</b></p>'+
  (q===0?'': '<div class="costrow">'+(post.auto?'<span>自动上架 '+millions(q)+'</span>':'<label>上架量<input type="number" min="0.000001" step="0.000001" value="'+esc(d.qty)+'" oninput="lineEdit('+i+',\'qty\',this.value)"></label>')+'<span>单价（元 / 百万）</span><input type="number" aria-label="单价'+i+'" value="'+esc(d.rate)+'" oninput="lineEdit('+i+',\'rate\',this.value)"></div>'))+'</div>'
 }).join('')
}
function lineEdit(i,k,v){const id=account().models[i].id;(post.lines[id]??={})[k]=v}
function posting(){
 const sell=page===3,c=vendor(),a=account(),providers=state.providers;
 let fields=sell?'':'<label>任务名称<input id="jobtitle" value="'+esc(post.title)+'" oninput="post.title=this.value"></label><label>交付与验收要求<textarea id="detail" oninput="post.detail=this.value">'+esc(post.detail)+'</textarea></label>';
 fields+='<b>模型厂商</b>'+(providers?.length?'<input type="search" placeholder="搜索厂商" oninput="filterVendors(this.value)"><div class="tags" id="vendors">'+providers.map((v,i)=>button(esc(v.name),'selectVendor('+i+')',v===c?'on':'')).join('')+'</div>':unavailable('已授权模型目录'));
 if(c&&sell)fields+='<b>已绑定账号</b>'+(c.accounts?.length?'<div class="tags">'+c.accounts.map((v,i)=>button(esc(v.label),'selectAccount('+i+')',a===v?'on':'')).join('')+'</div>'+stockRows(a):unavailable('绑定账号'));
 if(c&&!sell)fields+='<b>任务模型</b><div class="tags">'+c.models.map((m,i)=>button(esc(m.name),'post.model=vendor().models['+i+'].id;post.rate=\'\';render()',post.model===m.id?'on':'')).join('')+'</div>';
 if(!sell)fields+='<label>单价（元 / 每百万 Token）<input type="number" id="rate" value="'+esc(post.rate)+'" oninput="post.rate=this.value"></label><label>预算上限（元）<input type="number" min="0.01" step="0.01" id="limit" value="'+esc(post.budget)+'" oninput="post.budget=this.value;previewFee()"></label><div id="estimate"></div><span>钱包可用 '+(Number.isSafeInteger(state.balanceFen)?yuan(state.balanceFen):'—（未接入账本）')+'</span>';
 return head(tasksNav[page],sell?'选择同一账号下至少三个可用模型，分别标价。':'选择任务要求的厂商和模型，确认发布时预留预算。')+box('<div class="form">'+fields+'</div>'+terms()+button('核对发布内容','reviewPost()','primary'))
}
function filterVendors(q){document.querySelectorAll('#vendors button').forEach(b=>b.hidden=!b.textContent.toLowerCase().includes(q.trim().toLowerCase()))}
const cents=v=>/^\d+(\.\d{1,2})?$/.test(v)&&Number.isSafeInteger(Math.round(v*100))?Math.round(v*100):0;
function previewFee(){if($('#estimate'))$('#estimate').innerHTML=cents(post.budget)?splitFee(cents(post.budget)):''}

function reviewPost(){
 const c=vendor(),a=account(),sell=page===3;
 if(!c||$('#vendors .on')?.hidden)return error('请选择已登记的模型厂商。');
 let data={providerId:c.id,type:sell?'supply':'task'},preview='';
 if(sell){
  if(!a)return error('请选择已绑定的账号。');
  const chosen=a.models.filter(m=>post.lines[m.id]?.sel);
  if(chosen.length<3)return error('请至少选择三个可用模型。');
  data.accountId=a.id;data.lines=[];data.automatic=post.auto;
  preview='<h2>'+esc(c.name)+' · '+esc(a.label)+'</h2>';
  let total=0;
  for(const m of chosen){
   const l=post.lines[m.id],max=available(m),qty=post.auto?max:Math.round(Number(l.qty)*1e6),rate=cents(l.rate);
   if(!max||!Number.isSafeInteger(qty)||qty<1||(!post.auto&&(qty>=max||qty/1e6!==Number(l.qty))))return error(m.name+' 的手填数量须小于可上架量，最多六位小数。');
   if(!rate)return error('请填写有效的每百万 Token 单价。');
   data.lines.push({modelId:m.id,quantity:qty,rateFen:rate,revision:m.revision});
   total+=Math.round(qty*rate/1e6);
   preview+='<p class="line">'+esc(m.name)+' · '+millions(qty)+' 百万 Token · '+price(rate)+'</p>'
  }
  preview+=splitFee(total)
 }else{
  const m=c.models.find(x=>x.id===post.model);
  if(!m)return error('请选择该厂商的任务模型。');
  if(!post.title?.trim()||!post.detail?.trim()||!cents(post.rate)||!cents(post.budget))return error('请补齐任务、交付要求和有效金额。');
  Object.assign(data,{modelId:m.id,title:post.title.trim(),detail:post.detail.trim(),rateFen:cents(post.rate),budgetFen:cents(post.budget)});
  preview='<h2>'+esc(data.title)+'</h2><p>'+esc(data.detail)+'</p>'+note(esc(c.name)+' · '+esc(m.name)+' · '+price(data.rateFen)+' · 预留 '+yuan(data.budgetFen))+splitFee(data.budgetFen)
 }
 quoted={data,preview};sub='postcheck';render()
}
function publish(){
 if(!$('#consent').checked)return error('请确认发布内容和费用。');
 ask('publish',quoted.data,r=>{if(!r.listingId||!r.view)return error('未取得发布回执，请查询我的协作。');post={};go(page===3?0:1)})
}
function browse(){
 const list=page?state.tasks:state.offers;
 return head('任务协作',page?'按发布方标价接取任务。':'按厂商和模型选择供应方。')+(list?.length?list.map((a,i)=>box('<div class="spread"><h2>'+esc(page?a.title:a.supplier)+'</h2>'+button(page?'查看任务':'选择模型','choose('+i+')','primary')+'</div>'+(page?'<p>'+esc(a.detail)+'</p>'+tag(esc(a.provider+' · '+a.model))+' '+price(a.rateFen)+' · 预算 '+yuan(a.budgetFen):a.models.map(m=>'<div class="spread line"><b>'+esc(m.provider+' · '+m.name)+'</b><span>余 '+millions(m.available)+' 百万 Token</span><b>'+price(m.rateFen)+'</b></div>').join('')))).join(''):list?note(page?'暂无可接取的任务。':'暂无可用供应。'):unavailable(page?'任务列表':'Token 供应列表'))+terms()
}
function choose(i){
 pick=(page?state.tasks:state.offers)[i];if(pick.mine)return error('不能接入自己发布的广告。');
 qty='';budget='';lower=false;selected=null;chosenModels.clear();sub='configure';render()
}
let selected=null,entryMode='quantity';
const chosenModels=new Set();
function toggleModel(i,checked){
 const m=pick.models[i];
 if(checked)chosenModels.add(m);else chosenModels.delete(m);
 selected=chosenModels.size===1?[...chosenModels][0]:null;
 reprice()
}
function configure(){
 const a=pick;
 return head(page?'接取任务':'选择对话模型',esc(page?a.title:a.supplier))+box(
 (page?'<p>'+esc(a.detail)+'</p><b>'+esc(a.provider+' · '+a.model)+'</b> '+price(a.rateFen)+'<p>任务预算上限　<b>'+yuan(a.budgetFen)+'</b></p><p>最多 '+millions(Math.floor(a.budgetFen*1e6/a.rateFen))+' 百万 Token</p>'+splitFee(a.budgetFen):
 a.models.map((m,i)=>'<label class="spread line" style="display:flex;align-items:center;cursor:pointer;gap:12px"><span style="flex:1">'+esc(m.provider+' · '+m.name)+'　'+price(m.rateFen)+'</span><span>余 '+millions(m.available)+' 百万</span><input type="checkbox" aria-label="选择 '+esc(m.name)+'" style="appearance:auto;display:inline-block;flex:none;width:20px;height:20px;padding:0;margin:0;accent-color:#155bbc;cursor:pointer" onchange="toggleModel('+i+',this.checked)" '+(chosenModels.has(m)?'checked':'')+'></label>').join('')+
 '<div class="tags">'+button('按用量',"changeMode('quantity')",entryMode==='quantity'?'on':'')+button('按预算',"changeMode('budget')",entryMode==='budget'?'on':'')+'</div>'+
 (entryMode==='quantity'?'<label>需要用量（百万 Token）<input id="need" type="number" min="0.000001" step="0.000001" placeholder="例如 0.4 表示 40 万 Token" value="'+esc(qty)+'" oninput="qty=this.value;reprice()"></label>':'<label>预算上限（元）<input id="budget" type="number" min="0.01" step="0.01" value="'+esc(budget)+'" oninput="budget=this.value;reprice()"></label>')+
 '<label class="line"><input id="lower" type="checkbox" '+(lower?'checked':'')+' onchange="lower=this.checked;reprice()"> 余量不足时，仅用同厂商、同模型、单价更低的供应补足</label><div id="estimate">'+estimate()+'</div>')+
 actions('go(page)',page?'接取任务':'接入',page?'quoteOrder()':'enterSupply()'))
}
function enterSupply(){
 const models=[...chosenModels];
 if(!models.length)return error('请勾选模型。');
 if(models.some(m=>!pick.models.includes(m)||!Number.isSafeInteger(m.rateFen)||m.rateFen<=0))return error('请重新选择当前供应的模型。');
 const byQty=entryMode==='quantity',amount=byQty?Math.round(Number(qty)*1e6):null,limit=byQty?null:cents(budget);
 if(byQty&&(!Number.isSafeInteger(amount)||amount<1||amount/1e6!==Number(qty)))return error('请输入有效用量。');
 if(!byQty&&!limit)return error('请输入预算。');
 if(sendRequest)return quoteOrder();
 const configuration={listing:pick.id,models:models.map(m=>[m.id,m.name,m.rateFen]),amount,limit,lower};
 const signature=JSON.stringify(configuration);
 const list=state.orders??=[];
 let entry=list.find(o=>o.previewKey===signature);
 if(!entry){
 entry={id:'草稿 '+(list.length+1),previewKey:signature,configuration,supplier:pick.supplier,model:models.map(m=>m.name).join('、'),side:'buyer',status:'未连接 · 草稿',actions:[]};
 list.unshift(entry)
 }
 active=entry.id;page=4;sub='job';render();$('.supplier-chat textarea')?.focus()
}
function changeMode(mode){if(mode===entryMode)return;entryMode=mode;qty='';budget='';render()}
function estimate(){
 if(chosenModels.size>1){
 const rates=[...chosenModels].map(m=>m.rateFen);
 if(entryMode==='budget')return note('已选 '+rates.length+' 个模型 · 共用预算 '+yuan(cents(budget))+'，按实际用量结算');
 return note('已选 '+rates.length+' 个模型 · '+(+qty>0?'按所选单价估算 '+yuan(Math.ceil(+qty*Math.min(...rates)))+' 至 '+yuan(Math.ceil(+qty*Math.max(...rates))):'请输入总用量'))
 }
 if(!selected)return '';
 const rate=selected.rateFen,byQty=entryMode==='quantity';
 if(!Number.isSafeInteger(rate)||rate<=0)return note('当前单价不可用');
 if(byQty)budget='';else qty='';
 const fen=cents(budget),amount=byQty?Math.round(Number(qty)*1e6):Math.floor(fen*1e6/rate);
 if(!Number.isSafeInteger(amount)||amount<1||!Number.isSafeInteger(amount*rate)||(byQty&&amount/1e6!==Number(qty)))return '';
 if(byQty)budget=(Math.ceil(amount*rate/1e6)/100).toFixed(2);
 else qty=String(amount/1e6);
 const missing=Math.max(0,amount-selected.available);
 return note((byQty?'预计总价 '+yuan(cents(budget)):'按当前单价最多 '+millions(amount)+' 百万 Token · 按实际用量结算')+(missing?' · 缺 '+millions(missing)+' 百万 Token'+(lower?'，核价时查找低价供应。':'，请减少用量或允许补足。'):''))
}
function reprice(){error('');$('#estimate').innerHTML=estimate()}
function quoteOrder(){if(!page){if(chosenModels.size>1)return error('当前预览未接通多模型服务，未发起调用或扣费。');if(!selected)return error('请勾选模型。');estimate()}
 const amount=Math.round(+qty*1e6);
 if(!page&&(!selected||!Number.isSafeInteger(amount)||amount<1||amount/1e6!==+qty||!cents(budget)))return error(entryMode==='quantity'?'请输入大于零的用量，单位为百万 Token。':'请输入可用预算，单位为元。');
 if(!page&&!lower&&amount>selected.available)return error('当前供应不足。');
 ask('quote',{listingId:pick.id,revision:pick.revision,...(page?{}:{providerId:selected.providerId,modelId:selected.id,amount,budgetFen:cents(budget),lower})},r=>{
  const q=r.quote;
  if(!q?.id||!q.parts?.length||q.listingId!==pick.id||!Number.isSafeInteger(q.reserveFen)||q.reserveFen<=0)return error('未取得有效报价。');
  if(page&&(q.reserveFen!==pick.budgetFen||q.parts.some(p=>p.modelId!==pick.modelId||p.providerId!==pick.providerId||p.rateFen!==pick.rateFen)))return error('任务报价已变化，请重新核价。');
  if(!page&&(q.reserveFen>cents(budget)||q.parts.reduce((n,p)=>n+p.quantity,0)!==amount||q.parts.some((p,i)=>p.providerId!==selected.providerId||p.modelId!==selected.id||!Number.isSafeInteger(p.quantity)||!Number.isSafeInteger(p.rateFen)||p.quantity<=0||p.rateFen<=0||(i?(!lower||p.rateFen>=selected.rateFen):p.rateFen!==selected.rateFen||p.listingId!==pick.id))))return error('报价和选择不一致，请重新核价。');
  quoted=q;sub='confirm';render()
 })
}
function confirmOrder(){
 if(!$('#consent').checked)return error('请先确认范围和金额。');
 ask('accept',{quoteId:quoted.id},r=>{
  if(!r.orderId||!r.view?.orders?.some(x=>x.id===r.orderId))return error('未取得协作单，请在我的协作核对。');
  active=r.orderId;page=4;sub='job';render();$('nav .on').scrollIntoView({inline:'nearest',block:'nearest'})
 })
}
function market(){
 if(sub==='postcheck')return head('核对发布内容','')+box(quoted.preview+terms()+'<label><input id="consent" type="checkbox"> 确认发布及上述费用</label>'+actions("sub='';render()",'确认发布','publish()'));
 if(sub==='configure')return configure();
 if(sub==='confirm')return head('确认接入',esc(quoted.model))+box(quoted.parts.map(p=>'<p class="line">'+esc(p.supplier)+' · '+millions(p.quantity)+' 百万 Token · '+price(p.rateFen)+'</p>').join('')+note('需求方预留 '+yuan(quoted.reserveFen)+'，按实际用量结算。')+splitFee(quoted.reserveFen)+terms()+'<label><input id="consent" type="checkbox"> 确认本次协作范围与费用</label>'+actions("sub='configure';render()",page?'确认接取':'进入对话','confirmOrder()'));
 if(page<2)return browse();
 if(page<4)return posting();
 if(sub)return work(order());
 const list=state.orders;
 return head('我的协作','钱包可用 '+(Number.isSafeInteger(state.balanceFen)?yuan(state.balanceFen):'—（未接入账本）'))+(list?.length?list.map((r,i)=>box('<div class="spread"><b>'+esc(r.title||r.supplier)+' · '+esc(r.id)+'</b>'+tag(esc(r.status))+button('查看协作','openOrder('+i+')')+'</div>')).join(''):list?note('暂无协作。'):unavailable('协作记录'))
}


const draft=()=>drafts[key()]??={text:'',files:[],targets:[]};
const room=()=>state.rooms?.find(x=>x.id===active&&x.allowed===true);
function openOrder(i){active=state.orders[i].id;sub='job';render()}
function perform(action,data={}){
 const r=staff?room():order();
 if(!r?.actions?.includes(action))return error('当前无法执行，请刷新权限。');
 const k=key(),d=draft();
 ask(action,{id:r.id,revision:r.revision,...data},res=>{
  if(!res.view||!res.receiptId)return error('尚未收到处理结果，请核对原记录。');
  if(action==='send'&&drafts[k]===d)delete drafts[k];
  sub=staff?'room':'job';render()
 })
}
function upload(input){draft().files.push(...input.files);render()}
function send(){
 const d=draft();
 if(!staff&&order()?.previewKey)return error('供应方 AI 尚未接通，任务已保留在当前页面，未发送或扣费。');
 if(!d.text.trim()&&!d.files.length)return error('请填写消息或添加附件。');
 perform('send',{text:d.text,files:d.files.slice(),targets:d.targets.slice()})
}
function chat(r,top){
 const d=draft(),members=r.members||[];
 d.targets=d.targets.filter(id=>members.some(m=>m.id===id&&m.accepted));
 const to=members.map((m,i)=>m.accepted?button('@'+esc(m.name),'target('+i+')',d.targets.includes(m.id)?'on':''):'').join('');
 const messages=(r.messages||[]).filter(m=>!staff||Number.isInteger(r.joined)&&m.seq>r.joined);
 return '<section class="supplier-chat">'+top+'<div class="thread">'+messages.map(m=>'<div class="bubble '+(m.mine?'mine':'')+'"><b>'+esc(m.author)+'</b><br>'+esc(m.text)+(staff?(m.sources||[]).filter(x=>x.visible===true).map(x=>'<p>依据　'+esc(x.name)+' · '+esc(x.version)+'　'+esc(x.location)+'</p>').join(''):'')+'</div>').join('')+'</div>'+
 '<div class="files">'+d.files.map((f,i)=>button(esc(f.name)+' ×','draft().files.splice('+i+',1);render()')).join('')+'</div>'+
 (to?'<div class="tools">发言对象 '+to+'</div>':'')+
 '<textarea placeholder="输入消息" oninput="draft().text=this.value">'+esc(d.text)+'</textarea><div class="tools"><input hidden multiple type="file" id="attach" onchange="upload(this)">'+button('＋',"document.getElementById('attach').click()")+
 [['screen','看屏协助'],['voice','语音转文字'],['call','会议通话']].map(([k,v])=>button(v,"perform('"+k+"')")).join('')+button('发送','send()','primary')+'</div></section>'
}
function work(r){
 if(!r)return unavailable('原协作单');
 const a=r.actions||[],c=r.checkpoint,back=button('返回列表','go(4)');
 if(r.previewKey){
 const cfg=r.configuration;
 const summary=cfg.limit!=null?'预算上限 '+yuan(cfg.limit):'总用量 '+millions(cfg.amount)+' 百万 Token';
 return chat(r,'<div class="spread"><b>'+esc(r.supplier)+' AI</b>'+tag(r.status)+back+'</div><div class="meter">'+cfg.models.map(([,name,rate])=>esc(name)+' · '+price(rate)).join('　')+'<br>'+summary+'　已用 —　已消耗 —</div>')
 }
 if(sub==='handoff'&&c)return head('交接工作区',esc(r.supplier)+' → '+esc(c.nextSupplier))+box(
 '<p>已完成　'+esc(c.lastConfirmed)+'</p><p>下一步　'+esc(c.next)+'</p><p>授权资料　'+esc(c.scope)+'</p>'+note('工作区保留在需求方设备。仅交接已授权记录与文件，不转交看屏或麦克风权限。')+
 (c.unknown?note('上一操作结果待核对，暂停接续。')+button('返回',"sub='job';render()"):actions("sub='job';render()",'确认交接',"perform('handoff',{version:order().checkpoint.version})")));
 if(sub==='delivery')return head('查看交付',esc(r.title))+box('<p>'+esc(r.delivery?.text)+'</p>'+button('返回',"sub='job';render()")+
 (r.delivery&&r.side==='buyer'&&a.includes('approve')?button('验收交付',"perform('approve',{version:order().delivery.version})")+button('退回修改',"perform('return')"):''));
 let top='<div class="spread"><b>'+esc(r.supplier)+' · '+esc(r.model)+'</b>'+tag(r.status)+back+'</div><div class="meter">'+price(r.rateFen)+'　已用 '+millions(r.usedTokens)+' 百万 Token　已消耗 '+yuan(r.spentFen)+'　预算 '+yuan(r.budgetFen)+'</div>';
 if(r.side==='supplier'&&r.feeFen!=null)top+=note('手续费 '+yuan(r.feeFen)+'　供应方实收 '+yuan(r.netFen)+'　已释放 '+yuan(r.releasedFen));
 else if(r.releasedFen!=null)top+=note('已释放 '+yuan(r.releasedFen));
 if(c)top+=button('查看交接',"sub='handoff';render()");
 if(r.delivery)top+=button('查看交付',"sub='delivery';render()");
 if(a.includes('withdraw'))top+=button('撤回并释放预算',"perform('withdraw')");
 if(a.includes('stop'))top+=button('停止任务',"perform('stop')");
 if(r.side==='supplier'&&a.includes('deliver'))top+=button('提交交付',"perform('deliver',{text:draft().text,files:draft().files.slice()})");
 return chat(r,top)
}
function target(i){
 const d=draft(),m=room().members[i];
 if(m.accepted)d.targets=d.targets.includes(m.id)?d.targets.filter(x=>x!==m.id):[...d.targets,m.id];
 render()
}
function enter(i){active=state.rooms[i].id;sub='room';page=1;render()}
function employees(){
 if(!page)return sub?manageEmployee():directory();
 if(page===2)return head('用量与权限','')+(state.limits?.map(x=>box(esc(x.name)+'　'+millions(x.used)+' / '+millions(x.limit)+' 百万 Token<p>'+esc(x.scope)+'</p>')).join('')||unavailable('授权范围和用量'));
 if(!sub)return head('我的对话','')+(state.rooms?.map((r,i)=>r.allowed?box(esc(r.title)+button('打开','enter('+i+')')):'').join('')||note('暂无可访问的对话。'))+
 (state.invitations||[]).map((x,i)=>box(esc(x.title)+' · '+esc(x.scope)+button('接受','respond('+i+',true)')+button('拒绝','respond('+i+',false)'))).join('');
 const r=room();
 if(!r)return note('当前已无权查看此对话。')+button('返回','go(1)');
 if(sub==='manage')return manageRoom(r);
 return chat(r,'<div class="spread"><b>'+esc(r.title)+'</b>'+button('返回列表','go(1)')+(r.actions?.includes('invite')?button('邀请与权限',"beginInvite()"):'')+'</div>')
}
let inviteTab=0,emails=[];
function beginInvite(){inviteTab=0;emails=[''];invite=null;sub='manage';render()}
function changeInviteTab(n){inviteTab=n;invite=null;render()}
function manageRoom(r){
 const back=button('返回',"emails=[];sub='room';render()");
 if(!r.actions?.includes('invite'))return back+note('当前无邀请权限。');
 const tabs=['数字员工','本企业成员','外部专家'].map((t,i)=>button(t,'changeInviteTab('+i+')',i===inviteTab?'on':'')).join('');
 let fields='';
 if(inviteTab===2){
  fields='<div class="form">'+emails.map((v,i)=>'<div style="display:flex;gap:8px;align-items:center"><input style="min-width:0;flex:1" type="email" aria-label="外部邮箱'+(i+1)+'" placeholder="请输入外部人员邮箱" autocomplete="off" value="'+esc(v)+'" oninput="emails['+i+']=this.value">'+button(i?'−':'＋',i?'emails.splice('+i+',1);render()':"emails.push('');render()")+'</div>').join('')+'</div>'+
   note('外部专家或其他人员接受邀请后，仅可查看加入后的本次对话，不开放企业资料库。')+button('确认邀请','inviteOutside()','primary')
 }else{
  fields=(r.candidates||[]).map((x,i)=>((x.kind==='ai'||x.isAI===true)?0:1)===inviteTab&&x.kind!=='external'?button(esc(x.name),'invite='+i+';render()',invite===i?'on':''):'').join('')||note('暂无可邀请成员。');
  if(invite!=null&&r.candidates?.[invite])fields+=note('资料范围　'+esc(r.candidates[invite].scope))+button('确认邀请',"perform('invite',{member:room().candidates[invite].id,scope:room().candidates[invite].scope})",'primary')
 }
 return head('邀请与权限',esc(r.title))+box('<div class="tags">'+tabs+'</div>'+fields)+box('<b>对话成员</b><p>加入后仅可查看此后发言。</p>'+r.members.map((m,i)=>'<p>'+esc(m.name)+(m.kind==='external'?'　外部人员':'')+'　'+(m.accepted?'已加入':'待接受')+(m.manageable?button(m.accepted?'移除':'撤销邀请','removeMember('+i+')'):'')+'</p>').join('')+back)
}
function inviteOutside(){
 const users=emails.map(e=>e.trim()),seen=new Set();
 for(const [i,v] of users.entries()){
  const input=document.querySelectorAll('#view input[type=email]')[i];
  if(!v||!input.checkValidity()){input.focus();return error('请填写有效邮箱。')}
  if(seen.has(v.toLowerCase())){input.focus();return error('请删除重复邮箱。')}
  seen.add(v.toLowerCase())
 }
 perform('invite',{kind:'external',emails:users,scope:'room_after_join'})
}
function privateChat(i){const e=state.employees?.[i];if(e?.enabled&&e.canChat)ask('private',{employeeId:e.id},res=>{active=res.roomId;page=1;sub='room';render()})}
function respond(i,accept){ask('respond',{id:state.invitations[i].id,accept},render)}
function removeMember(i){const m=room().members[i];perform(m.accepted?'remove':'revoke',{member:m.id})}

let editor=null,employeeId=null;
const canManage=()=>state.canManageEmployees===true||(!sendRequest&&!state.rooms&&!state.employees);
const employee=()=>state.employees?.find(e=>e.id===employeeId);
const backAdmin=()=>button('返回管理列表',"editor=null;sub='admin';render()");
function directory(){
 const list=state.employees;
 const admin=canManage()?button('数字员工管理',"sub='admin';render()"):'';
 return head('数字员工','选择岗位，单独对话或邀请加入讨论。')+admin+
 (list?list.some(e=>e.enabled&&e.canChat)?list.map((e,i)=>e.enabled&&e.canChat?box('<div class="spread"><b>'+esc(e.name)+' · '+esc(e.role)+'</b>'+button('单独对话','privateChat('+i+')','primary')+'</div>'):'').join(''):note('暂无可对话的数字员工。'):unavailable('企业数字员工名单'))
}
function adminList(){
 return head('数字员工管理','')+button('创建数字员工','editEmployee(-1)','primary')+' '+button('返回数字员工','go(0)')+
 (state.employees?.length?state.employees.map((e,i)=>box('<div class="spread"><b>'+esc(e.name)+' · '+esc(e.role)+'</b>'+tag(e.enabled?'已启用':'已停用')+'</div><p>'+esc(e.duties)+'</p><div class="tags">'+
 [['编辑','edit'],['知识库','knowledge'],['工作记忆','memory'],['权限配置','access'],[e.enabled?'停用':'恢复','switch'],['删除','delete']].map(([label,key])=>button(label,"editEmployee("+i+",'"+key+"')")).join('')+'</div>')).join(''):state.employees?note('尚未创建数字员工。'):unavailable('管理名单'))
}
function editEmployee(i,mode='edit'){
 const e=state.employees?.[i]||{};
 employeeId=e.id??null;
 editor={name:e.name||'',role:e.role||'',duties:e.duties||'',modelId:e.modelId,users:[...(e.users||[])],rights:[...(e.rights||[])],cap:e.budgetFen==null?'':String(e.budgetFen/100),quota:e.limitTokens==null?'':millions(e.limitTokens),files:[],revision:e.revision,recipient:null};
 sub=mode;render()
}
function adminAction(action,payload={}){
 if(!canManage()||!editor||employeeId!=null&&!employee())return error('请重新读取管理权限。');
 ask('employee_'+action,{id:employeeId,revision:editor.revision,...payload},res=>{
  if(!res.receiptId||!Array.isArray(res.view?.employees))return error('未取得变更回执，请核对管理列表。');
  editor=null;employeeId=null;sub='admin';render()
 })
}
function inputField(label,k,type='text'){
 return '<label>'+label+'<input id="emp-'+k+'" type="'+type+'" value="'+esc(editor[k])+'" oninput="editor.'+k+'=this.value"></label>'
}
function choices(k,items){
 return (items||[]).map((x,i)=>'<label><input type="checkbox" '+(editor[k].includes(x.id)?'checked':'')+' onchange="chooseAccess(\''+k+'\','+i+',this.checked)"> '+esc(x.name)+'</label>').join('')||note('暂无可授权项。')
}
function chooseAccess(k,i,on){
 const id=state[k][i].id;
 editor[k]=editor[k].filter(v=>v!==id);
 if(on)editor[k].push(id)
}
function accessForm(){
 return '<b>可使用的成员或部门</b>'+choices('users',state.users)+'<b>可读取的企业资料与工作权限</b>'+choices('rights',state.rights)+inputField('每月预算上限（元）','cap','number')+inputField('每月用量上限（百万 Token）','quota','number')
}
function addFiles(){
 return '<label>岗位资料（可多选）　<span class="tag" style="cursor:pointer">选择文件</span><input hidden type="file" accept=".doc,.docx,.xls,.xlsx,.pdf,.png,.jpg,.jpeg" multiple onchange="editor.files.push(...this.files);render()"></label>'+
 editor.files.map((f,i)=>'<div class="spread">'+esc(f.name)+button('移除','editor.files.splice('+i+',1);render()')+'</div>').join('')
}
function saveEmployee(){
 const d=editor,p={};
 if(sub==='edit'){
  if(!d.name.trim()||!d.role.trim()||!d.duties.trim())return error('请填写姓名、岗位和职责。');
  if(!state.models?.some(m=>m.id===d.modelId&&m.enabled))return error('请选择企业已授权的模型。');
  Object.assign(p,{name:d.name.trim(),role:d.role.trim(),duties:d.duties.trim(),modelId:d.modelId,files:d.files.slice()})
 }
 if(sub==='access'||employeeId==null){
  const q=Math.round(+d.quota*1e6);
  if(!cents(d.cap)||!Number.isSafeInteger(q)||q<=0||q/1e6!==+d.quota)return error('请填写有效的预算和用量上限。');
  if(['users','rights'].some(k=>d[k].some(id=>!state[k]?.some(x=>x.id===id))))return error('权限已变化，请重新选择。');
  Object.assign(p,{users:d.users.slice(),rights:d.rights.slice(),budgetFen:cents(d.cap),limitTokens:q})
 }
 adminAction(employeeId==null?'create':sub,p)
}
function editForm(){
 const creating=employeeId==null;
 return head(creating?'创建数字员工':sub==='access'?'权限配置':'编辑数字员工',esc(editor.name))+box('<div class="form">'+
 (sub==='edit'?inputField('员工姓名','name')+inputField('工作岗位','role')+'<div class="tags">'+roles.map((v,i)=>button(v,'editor.role=roles['+i+'];render()',editor.role===v?'on':'')).join('')+'</div>'+
 '<label>岗位职责<textarea id="emp-duties" oninput="editor.duties=this.value">'+esc(editor.duties)+'</textarea></label><b>企业模型</b><div class="tags">'+
 ((state.models||[]).map((m,i)=>m.enabled?button(esc(m.name),'editor.modelId=state.models['+i+'].id;render()',editor.modelId===m.id?'on':''):'').join('')||note('尚未取得可用模型，请在企业设置核对。'))+'</div>'+addFiles():'')+
 (creating||sub==='access'?accessForm():'')+'</div><div class="actions">'+backAdmin()+button(creating?'确认创建':'保存修改','saveEmployee()','primary')+'</div>')
}

function manageEmployee(){
 if(!canManage())return note('当前没有数字员工管理权限。')+button('返回','go(0)');
 if(sub==='admin')return adminList();
 const e=employee();
 if(!editor||!e&&employeeId!=null)return backAdmin();
 if(sub==='edit'||sub==='access')return editForm();
 if(sub==='knowledge'||sub==='memory'){
  const docs=sub==='knowledge',list=docs?e.documents:e.memories;
  return head(docs?'知识库':'工作记忆',esc(e.name)) + backAdmin()+
   (docs?box('<div class="form">'+addFiles()+button('上传资料',"if(editor.files.length)adminAction('upload',{files:editor.files.slice()});else error('请先选择资料。')",'primary')+'</div>')+note('回答时只引用有权限且已完成索引的资料。'):note('仅已确认的经验可供后续任务引用。'))+
   (list?.length?list.map((x,i)=>box('<div class="spread"><b>'+esc(x.name)+'</b>'+tag(x.status)+'</div><p>'+esc(x.source)+'　'+esc(x.version)+'</p><p>'+esc(x.text)+'</p>'+
    (x.confirmable&&!docs?button('确认经验',"recordAction("+i+",'confirm')"):'')+
    (docs&&x.replaceable?'<label><span class="tag" style="cursor:pointer">更新资料</span><input hidden type="file" onchange="if(this.files.length)replaceFile('+i+',this.files[0])"></label>':'')+
    (x.removable?button(docs?'移除资料':'移除记忆',"recordAction("+i+",'remove')"):'')+
    (editor.remove===i?button('确认移除',"recordAction("+i+",'commit')",'primary'):'')
   )).join(''):note(list?'暂无记录。':'未取得记录，请返回列表刷新。'))
 }
 if(sub==='switch')return head(e.enabled?'停用数字员工':'恢复数字员工',esc(e.name))+box(note(e.enabled?'停用后停止工作和模型调用，保留资料及历史。':'恢复前请核对模型和资料权限。')+backAdmin()+button(e.enabled?'确认停用':'确认恢复',e.enabled?"adminAction('disable')":"adminAction('enable')",'primary'));
 if(sub==='delete')return head('删除数字员工',esc(e.name))+box(note('先停用，再移交知识和未完成任务。删除后保留必要的企业历史记录。')+
 (e.enabled?button('先停用',"sub='switch';render()"):!Number.isSafeInteger(e.transferCount)||e.transferCount<0?note('待移交数量尚未确认。'):e.transferCount?
 '<b>待移交 '+e.transferCount+' 项</b><div class="tags">'+state.employees.map((x,i)=>x.id!==e.id&&x.enabled&&x.canReceive?button(esc(x.name),'editor.recipient=state.employees['+i+'].id;render()',editor.recipient===x.id?'on':''):'').join('')+'</div>'+
 (editor.recipient!=null?button('确认移交',"adminAction('transfer',{recipient:editor.recipient})",'primary'):note('请选择有权接收的数字员工。')):
 '<label><input type="checkbox" id="confirmDelete"> 确认删除该数字员工</label>'+button('确认删除',"if(document.getElementById('confirmDelete').checked)adminAction('delete');else error('请确认删除。')"))+backAdmin())
}
function replaceFile(i,file){
 const x=employee()?.documents?.[i];
 if(x?.replaceable)adminAction('replace_document',{recordId:x.id,version:x.version,file})
}
function recordAction(i,op){
 const doc=sub==='knowledge',x=(doc?employee().documents:employee().memories)[i];
 if(op==='remove'){editor.remove=i;render();return}
 if(op==='commit'&&editor.remove===i&&x.removable)adminAction(doc?'remove_document':'remove_memory',{recordId:x.id,version:x.version});
 if(op==='confirm'&&!doc&&x.confirmable)adminAction('confirm_memory',{recordId:x.id,version:x.version})
}
function openWorkspaceRoute(){
 staff=['#employees','#employee-admin'].includes(location.hash);
 mount({},null);
 if(location.hash==='#employee-admin'){sub='admin';render()}
}
window.onhashchange=openWorkspaceRoute;
openWorkspaceRoute();

