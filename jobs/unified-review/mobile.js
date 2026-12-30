// Only the independent phone preview. Desktop and the frozen clients keep their own navigation.
window.mobileUnified=(()=>{
 const narrow=matchMedia('(max-width:760px)');
 const tabs=[['mobileGeneral','home','通用'],['mobileCompany','org','企业'],['chat','chat','玄钧AI新'],['messages','messages','消息'],['settings','settings','设置']];
 const original=new Set(['mobileGeneral','mobileCompany','settings','wallet','share']);
 const style=document.createElement('style');
 style.textContent='@media(max-width:760px){#shell:has(#mobileOriginal){grid-template-rows:minmax(0,1fr)}#shell:has(#mobileOriginal)>header{display:none}#mobileOriginal{border:0;display:block;width:100%;height:100%;min-height:0;background:#fff}}';
 document.head.append(style);
 let previous='chat',credentialScope=0,subpage='',walletOrigin='chat';
 function accountPage(product,key){
   if(!narrow.matches||!['general-app','enterprise-app'].includes(product)||!['register','forgot','first-password','reset','reset-done','login-help'].includes(key))return false;
   closeOriginal();dialog.close();
   const account=document.createElement('iframe');
   account.id='mobileAccount';account.title=reviewCatalog[product].find(a=>a[0]===key)?.[1]||'账号';
   account.style.cssText='display:block;width:100%;height:100dvh;border:none';
   account.src=(product==='enterprise-app'?'mobile-enterprise.html':'mobile-general.html')+'#'+key;
   app.replaceChildren(account);markPage(product+key);return true
 }
 function enter(dest,route=''){
   closeOriginal();
   if(dialog.open)dialog.close();
   if((dest==='mobileCompany'||dest==='staff')&&!who){
     const id=lastUsed.find(id=>id>0&&allowed(id))||orgs.findIndex((_,i)=>i>0&&allowed(i));
     if(id<1)return sheet('企业','<p>暂无可访问的企业</p>'+action('加入企业','join','main'));
     switchTo(id,false)
   }
   if((dest==='mobileGeneral'||dest==='tasks')&&who)switchTo(0,false);
   if(dest==='wallet'&&view!=='wallet')walletOrigin=view;
   subpage=route;
   if(route)credentialScope=who;
   page(dest)
 }
 function dock(){
   if(!narrow.matches)return false;
   const selected=view==='wallet'?walletOrigin:view;
   const tab=selected==='staff'?'mobileCompany':['share','tasks','projects'].includes(selected)?'mobileGeneral':selected;
   const dock=document.querySelector('.dock');
   dock.innerHTML=tabs.map(([key,glyph,label])=>btn(key==='chat'?'<span class="orb">'+icon(glyph)+'</span><label>'+label+'</label>':icon(glyph)+'<span>'+label+'</span>',
     'data-go="'+key+'"'+(tab===key?' aria-current="page"':''),(key==='chat'?'ai ':'')+(tab===key?'active':''))).join('');
   return true
 }
 function paint(body){
   if(!narrow.matches)return false;
   if(view==='mobileCompany'&&!who)view='mobileGeneral';
   if(view==='mobileGeneral'&&who)view='mobileCompany';
   dock();
   if(view==='tasks'&&!who){
     subpage='';credentialScope=who;
     const frame=document.createElement('iframe');
     frame.title='任务协作';frame.src='task-desktop.html#tasks';
     frame.id='mobileTasks';frame.style.cssText='display:block;flex:1;min-height:0;border:0;width:100%';
     body.replaceChildren(frame);markPage('general-appcollab');return true
   }
   if(!original.has(view)){subpage='';return false}
   if(credentialScope!==who&&view===previous)subpage='';
   previous=view;credentialScope=who;
   const corp=view==='mobileCompany'||(view==='settings'&&subpage&&who);
   const route=subpage||(view==='mobileCompany'?'project':view==='mobileGeneral'?'home':view);
   const frame=document.createElement('iframe');
   frame.id='mobileOriginal';
   frame.title=tabs.find(t=>t[0]===view)?.[2]||labels[view];
   frame.src=(corp?'mobile-enterprise.html':'mobile-general.html')+'#'+encodeURIComponent(route);
   body.replaceChildren(frame);
   markPage(view==='mobileGeneral'?'personal':view==='mobileCompany'?'company':view);
   return true
 }
 document.addEventListener('click',e=>{
   if(!narrow.matches||!document.getElementById('shell'))return;
   const b=e.target.closest('.dock button[data-go],#shell>header [data-go="wallet"]');
   if(!b)return;
   e.preventDefault();e.stopImmediatePropagation();enter(b.dataset.go)
 },true);
 window.addEventListener('message',event=>{
   if(!narrow.matches||parent===window||event.source!==parent)return;
   const {product,key}=event.data||{};
   const routes=product==='enterprise-app'?{project:'mobileCompany',chat:'chat',wallet:'wallet',settings:'settings'}:
     product==='general-app'?{home:'mobileGeneral',chat:'chat',wallet:'wallet',settings:'settings',share:'share',collab:'tasks'}:
     product===''?{personal:'mobileGeneral',company:'mobileCompany',settings:'settings',wallet:'wallet',staff:'staff'}:null;
   if(!routes)return;
   const direct=product&&reviewCatalog[product]?.some(([id])=>id===key);
   if(!direct&&!Object.hasOwn(routes,key))return;
   if(direct&&accountPage(product,key)){event.stopImmediatePropagation();return}
   event.stopImmediatePropagation();
   if(key==='login'){closeOriginal();dialog.close();login();markPage(product+key);return}
   if(!document.getElementById('shell'))shell();
   if(product==='enterprise-app'&&!who){
     const id=orgs.findIndex((_,i)=>i>0&&allowed(i));
     if(id<1)return enter('mobileCompany');
     switchTo(id,false)
   }
   if(product==='general-app'&&who&&key!=='wallet')switchTo(0,false);
   const mapped=Object.hasOwn(routes,key);
   const dest=mapped?routes[key]:product==='enterprise-app'?'mobileCompany':'mobileGeneral';
   enter(dest,mapped?'':key);
   if(direct)markPage(product+key)
 },true);
 window.addEventListener('message',e=>{
   if(!narrow.matches)return;
   const account=document.getElementById('mobileAccount');
   if(account&&e.source===account.contentWindow&&e.data?.type==='unified-mobile'){
     if(e.data.action==='ready')account.contentWindow.postMessage({type:'unified-mobile-view',accountOnly:true,threads:[]},'*');
     else if(e.data.action==='login')login();
     return
   }
   if(!document.getElementById('shell'))return;
   const frame=document.getElementById('mobileOriginal');
   if(!frame||e.source!==frame.contentWindow||credentialScope!==who||!allowed(who))return;
   const m=e.data||{};
   if(m.type!=='unified-mobile')return;
   if(m.action==='ready'){
     frame.contentWindow.postMessage({type:'unified-mobile-view',scope:orgs[who],enterprise:!!who,admin:manages(),
       coupon:allowed(1)?orgs[1]:'',threads:records().map(r=>({id:r.id,name:r.title,owner:orgs[r.owner]}))},'*');
   }else if(m.action==='choose'&&who)selectOrg();
   else if(m.action==='staff'&&who)enter('staff');
   else if(m.action==='tasks'&&!who)enter('tasks');
   else if(m.action==='backWallet')enter(walletOrigin);
   else if(m.action==='enterpriseSetting'&&who&&(['profile','urgent','reward'].includes(m.key)||manages()&&['ai-name','enterprise-info','staff','cert','brand'].includes(m.key)))enter('settings',m.key);
   else if(m.action==='thread'&&Number.isInteger(m.id))openChat(m.id);
   else if(m.action==='new'){fresh(who);enter('chat')}
   else if(['chat','messages','projects','settings','wallet','mobileGeneral','mobileCompany'].includes(m.action))enter(m.action);
   else if(m.action==='login')logout();
 });
 narrow.addEventListener('change',()=>{
   if(!narrow.matches&&document.getElementById('mobileAccount'))return login();
   if(!document.getElementById('shell'))return;
   if(!narrow.matches&&['mobileGeneral','mobileCompany'].includes(view))page('chat');
   else if(narrow.matches)paint(document.getElementById('body'))
 });
 return {paint,enter,dock,accountPage}
})();
