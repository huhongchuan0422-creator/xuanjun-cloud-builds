function showApiCatalog({state,a,tools,status,live}){
 const intake=state?.keyIntake;
 const {id,revision}=a;
 const same=value=>value?.id===id&&value.revision===revision;
 if(!live()||a.kind!=='api'||!same(state)||intake?.catalogEnabled!==true||
    intake.account!==id||intake.revision!==revision||
    !(intake.state==='stored'||(intake.state==='active'&&state.connected===false)))return false;

 const panel=create('section','');
 panel.setAttribute('aria-label','API 型号目录');
 Object.assign(panel.style,{flex:'1 1 100%',boxSizing:'border-box',width:'100%',minWidth:'0'});
 const note=create('p','仅测试厂商目录并保存型号选择。此操作不会启用账号或开始计费。');
 const feedback=create('p','');
 feedback.setAttribute('role','status');
 const list=create('div','','catalog-list');
 const summary=create('p','');
 summary.setAttribute('aria-live','polite');
 Object.assign(list.style,{maxHeight:'min(30vh, 15rem)',overflowY:'auto',minWidth:'0'});
 const actions=create('div','','catalog-tools');
 Object.assign(actions.style,{display:'flex',flexWrap:'wrap',gap:'8px'});
 const errors={
  credentials_rejected:'厂商拒绝了当前密钥，请核对密钥有效性及所属项目。',
  model_read_denied:'项目没有读取型号目录的权限。',
  rate_limited:'厂商请求达到限制，请稍后重试。',
  provider_unavailable:'厂商服务暂不可用，请重试。',
  no_catalog:'厂商未返回可选型号。',
  stale:'账号或目录已变更，请重新读取后再保存。',
  forbidden:'当前账号的目录授权已失效，请重新核对。'
 };
 let pending=false,current=null;
 const picked=new Set(),inputs=new Map();
 const stillCurrent=()=>live()&&tools.contains(panel)&&a.id===id&&a.revision===revision&&same(state);
 const valid=id=>typeof id==='string'&&/^[A-Za-z0-9][A-Za-z0-9._:-]{0,99}$/.test(id)&&
  !/^(?:sk-|eyj|aiza)/i.test(id);
 const validList=items=>Array.isArray(items)&&items.length<=512&&items.every(valid)&&new Set(items).size===items.length;
 const equal=(left,right)=>left.length===right.length&&left.every(id=>right.includes(id));

 function decode(reply){
  if(!same(reply))return null;
  if(Object.hasOwn(errors,reply.catalogError)){
   feedback.textContent=errors[reply.catalogError];
   return null;
  }
  const data=reply.apiCatalog;
  if(!data||typeof data.stamp!=='string'||!/^[a-f0-9]{32}$/.test(data.stamp)||
     !validList(data.models)||!validList(data.selected)||
     !data.selected.every(id=>data.models.includes(id)))return null;
  return data;
 }

 async function request(catalogAction,catalogSelection){
  let response;
  await send({action:'pool_connection',id,revision,catalogAction,
   ...(catalogSelection?{catalogSelection}:{})},reply=>{response=reply});
  return stillCurrent()?decode(response):null;
 }

 function update(){
  load.disabled=pending;
  load.textContent=pending?'正在核对目录…':'测试连接并读取型号';
  summary.hidden=!current;
  summary.textContent=current?`已选择 ${picked.size} 个，共 ${current.models.length} 个型号`:'';
  all.hidden=clear.hidden=!current;
  all.disabled=pending||!current||picked.size===current.models.length;
  clear.disabled=pending||picked.size===0;
  save.hidden=!current;
  save.disabled=pending||!current||equal([...picked],current.selected);
  for(const input of inputs.values())input.disabled=pending;
 }

 function display(data){
  current=data;
  picked.clear();
  inputs.clear();
  list.replaceChildren();
  if(!data)return;
  for(const id of data.selected)picked.add(id);
  for(const id of data.models){
   const label=create('label','','qcheck'),input=create('input',''),name=create('span',id);
   Object.assign(label.style,{display:'grid',gridTemplateColumns:'auto minmax(0,1fr)',alignItems:'start',gap:'8px',minWidth:'0'});
   name.style.overflowWrap='anywhere';
   input.type='checkbox';
   input.checked=picked.has(id);
   input.onchange=()=>{
    if(pending||!stillCurrent())return;
    if(input.checked)picked.add(id);else picked.delete(id);
    update();
   };
   inputs.set(id,input);
   label.append(input,name);
   list.append(label);
  }
 }

 async function act(action){
  if(pending||!stillCurrent()||(action==='select'&&!current))return;
  const requested=current?.models.filter(id=>picked.has(id));
  const selection=action==='select'?{stamp:current.stamp,
   indices:current.models.flatMap((id,i)=>picked.has(id)?[i]:[])}:null;
  pending=true;
  update();
  feedback.textContent='';
  try{
   let result=await request(action,selection);
   if(!stillCurrent())return;
   if(selection&&result){
    if(result.stamp===selection.stamp||!equal(result.selected,requested)||!equal(result.models,current.models)){
     result=null;
    }else{
     const committed=result;
     result=await request('read');
     if(!stillCurrent())return;
     if(result&&(result.stamp!==committed.stamp||!equal(result.models,committed.models)))result=null;
    }
   }
   if(!result||(selection&&!equal(result.selected,requested))){
    display(null);
    if(!feedback.textContent)feedback.textContent=selection?'保存结果未确认，请重新读取目录核对。':'未能核对厂商目录，请重试。';
    return;
   }
   display(result);
   feedback.textContent=selection?'型号选择已保存并读回。账号启用和计费状态未变。':
    result.models.length?'已读取可选型号。':'厂商未返回可选型号。';
  }catch{
   if(stillCurrent()){
    display(null);
    feedback.textContent=selection?'保存结果未确认，请重新读取目录核对。':'读取失败，请重试。';
   }
  }finally{
   pending=false;
   if(stillCurrent())update();
  }
 }

 function chooseAll(checked){
  if(!current||pending||!stillCurrent())return;
  picked.clear();
  for(const [name,box] of inputs){
   box.checked=checked;
   if(checked)picked.add(name);
  }
  update();
 }
 const load=qButton('测试连接并读取型号',()=>act('read'));
 const all=qButton('全选',()=>chooseAll(true));
 const clear=qButton('清空选择',()=>chooseAll(false));
 const save=qButton('保存选择',()=>act('select'));
 actions.append(load,all,clear,save);
 panel.append(note,feedback,summary,actions,list);
 tools.append(panel);
 update();
 return true;
}
