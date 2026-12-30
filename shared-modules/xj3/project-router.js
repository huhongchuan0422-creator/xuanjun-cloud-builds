// The authenticated host owns the only router. Never accept grants from a URL or child.
export function createProjectRouter({nav,main,authorize,mount,services}) {
 const cache=new Map(), last=new Map()
 let catalog=new Map(), active=null, actor='', revision=0
 const need=x=>{if(!x)throw new Error('Invalid workspace projection')}
 const valid=x=>typeof x==='string'&&x.trim()!==''&&x.length<160
 const key=(p,f)=>JSON.stringify([p.id,p.version,f.id])
 function leave(save){
  ++revision
  if(active){
   const {project,feature,screen}=active
   active=null
   try{
    if(save){
     const draft=screen.readDraft?.()
     need(draft===undefined||typeof draft==='string')
     cache.set(key(project,feature),{draft,scroll:main.scrollTop})
     last.set(project.id,feature.id)
    }
   }finally{try{screen.dispose?.()}finally{main.replaceChildren()}}
  }
 }
 function close(){
  try{leave(false)}finally{actor='';cache.clear();last.clear();catalog.clear();nav.replaceChildren();main.replaceChildren()}
 }
 function open(id,featureId){
  const project=catalog.get(id)
  if(!project)return false
  const feature=project.features.find(f=>f.id===(featureId??last.get(id)))||(!featureId&&project.features[0])
  if(!feature)return false
  const scope=Object.freeze({project:id,feature:feature.id,version:project.version})
  const allowed=()=>authorize(scope)===true
  if(!allowed()){close();return false}
  if(active?.feature===feature)return true
  leave(true)
  const epoch=revision, stored=cache.get(key(project,feature))
  const call=(action,...args)=>{
   if(epoch!==revision||!allowed()||!Object.hasOwn(services,action))return false
   if(!['assistant','wallet','eco','settings'].includes(action))return false
   return services[action](scope)
  }
  const view=document.createElement('section')
  main.replaceChildren(view)
  try{
   const screen=mount(view,scope,call,stored?.draft)
   need(screen&&typeof screen.then!=='function')
   active={project,feature,screen}
   main.scrollTop=stored?.scroll||0
   for(const el of nav.querySelectorAll('[data-project]')){
    const current=el.dataset.project===id
    if(el.tagName==='DETAILS')el.open=current&&(!el.dataset.area||el.dataset.area===feature.area)
    else if(current&&el.dataset.feature===feature.id)el.setAttribute('aria-current','page')
    else el.removeAttribute('aria-current')
   }
   return true
  }catch(e){close();throw e}
 }
 function node(root,type,label){const el=document.createElement(type);el.textContent=label;root.append(el);return el}
 function update(session,projects){
  try{
   need(valid(session.tenant)&&valid(session.user)&&valid(session.sessionRef))
   const owner=JSON.stringify([session.tenant,session.user,session.sessionRef])
   const next=new Map(),keys=new Set()
   for(const p of structuredClone(projects)){
    need(valid(p.id)&&valid(p.name)&&valid(p.version)&&!next.has(p.id)&&p.features.length)
    for(const f of p.features){
     need(valid(f.id)&&valid(f.area)&&valid(f.name)&&!keys.has(key(p,f)))
     keys.add(key(p,f))
    }
    next.set(p.id,p)
   }
   const prior=actor===owner&&active?.project.id
   if(actor!==owner)close();else leave(true)
   for(const k of cache.keys())if(!keys.has(k))cache.delete(k)
   for(const [id,f] of last)if(!next.get(id)?.features.some(x=>x.id===f))last.delete(id)
   actor=owner;catalog=next;nav.replaceChildren()
   for(const p of next.values()){
    const section=node(nav,'details','');section.dataset.project=p.id
    node(section,'summary',p.name)
    const groups=new Map()
    for(const f of p.features){
     if(!groups.has(f.area)){
      const group=node(section,'details','');group.dataset.project=p.id;group.dataset.area=f.area
      node(group,'summary',f.area);groups.set(f.area,group)
     }
     const btn=node(groups.get(f.area),'button',f.name);btn.type='button'
     btn.dataset.project=p.id;btn.dataset.feature=f.id;btn.onclick=()=>open(p.id,f.id)
    }
    section.addEventListener('click',e=>{
     if(e.target===section.firstChild&&last.has(p.id)&&active?.project.id!==p.id){e.preventDefault();open(p.id)}
    })
   }
   if(prior&&next.has(prior))open(prior)
   else if(next.size===1)open(next.keys().next().value)
  }catch(e){close();throw e}
 }
 return Object.freeze({update,open,close})
}
