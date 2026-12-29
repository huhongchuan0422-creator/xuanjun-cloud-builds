 // A disabled button may leave focus on the alias under the pinned heading.
 const revealAlias=()=>{
  if(document.activeElement!==alias)return;
  const dialog=alias.closest('#q-account');
  const title=dialog?.querySelector('#q-title');
  const field=alias.closest('label');
  if(!title||!field)return;
  let heading=title;
  while(heading!==dialog&&getComputedStyle(heading).position!=='sticky'){
   heading=heading.parentElement;
  }
  if(heading===dialog)return;
  let scroller=field.parentElement;
  while(scroller!==dialog&&!/^(auto|scroll)$/.test(getComputedStyle(scroller).overflowY)){
   scroller=scroller.parentElement;
  }
  const gap=heading.getBoundingClientRect().bottom+8-field.getBoundingClientRect().top;
  if(gap>0&&scroller.scrollTop>0)scroller.scrollTop-=Math.ceil(gap);
 };
 const focusOptions={signal:qForm.registrationListeners.signal};
 alias.addEventListener('focus',()=>requestAnimationFrame(revealAlias),focusOptions);
 alias.addEventListener('keydown',event=>{
  if(event.key==='Enter'&&!event.isComposing&&submit.disabled)revealAlias();
 },focusOptions);
