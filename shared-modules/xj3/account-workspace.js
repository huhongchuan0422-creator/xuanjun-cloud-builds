import {createProjectRouter} from './project-router.js'

const instances=new WeakMap()
const actions=['assistant','wallet','eco','settings','benefits']
function element(parent,tag,text){
 const node=document.createElement(tag)
 if(text!=null)node.textContent=text
 parent.append(node)
 return node
}
function button(parent,label,run){
 const node=element(parent,'button',label)
 node.type='button';node.onclick=run
 return node
}

// One instance per authenticated document. Only the host receives the checkout callback.
export function createAccountWorkspace(root,{labels,brand,authorize,mount,panels,resolveOrder,watchBenefits}){
 const doc=root.ownerDocument
 if(instances.has(doc))throw Error('Workspace already mounted')
 for(const key of [...actions,'checkout']){
  if(!labels[key]||typeof panels[key]!=='function')throw Error('Missing host service: '+key)
 }
 const shell=element(root,'div');shell.className='xj-workspace'
 const header=element(shell,'header'),nav=element(shell,'nav'),main=element(shell,'main')
 nav.ariaLabel='项目导航'
 const crumb=element(main,'h1'),content=element(main,'div')
 content.className='xj-content'
 const benefit=element(main,'button')
 benefit.type='button';benefit.className='xj-coupon';benefit.hidden=true;benefit.onclick=()=>entries.benefits.click()
 main.insertBefore(benefit,content)
 let stopBenefits
 function updateCoupon(value){
  benefit.hidden=!value
  benefit.replaceChildren()
  if(!value)return
  element(benefit,'strong','新人券可抵扣 ¥'+value.amount)
  element(benefit,'small','剩余 '+value.uses+' 次 · '+value.until+' 北京时间到期')
 }
 const dialog=element(shell,'dialog')
 const title=element(dialog,'h2')
 title.id='xj-panel-heading';dialog.setAttribute('aria-labelledby',title.id)
 const dismiss=button(dialog,'关闭',hide)
 const body=element(dialog,'section')
 let generation=0,session=null,current=null,panel=null,request=null,destroyed=false
 function hide(){
  ++generation
  request?.abort();request=null
  const old=panel;panel=null
  body.replaceChildren()
  if(dialog.open)dialog.close()
  old?.dispose?.()
 }
 dialog.oncancel=e=>{e.preventDefault();hide()}
 function allowed(scope){
  return !!session&&authorize(scope)===true
 }
 function display(key,scope,order){
  if(!session||scope!==current||scope&&!allowed(scope))return false
  hide()
  const local=++generation,controller=request=new AbortController()
  title.textContent=labels[key]
  const view=element(body,'div')
  const valid=()=>generation===local&&session&&current===scope&&(!scope||allowed(scope))
  const checkout=async reference=>{
   if(!valid()||typeof reference!=='string'||!reference.trim()||key!=='wallet')return false
   const result=await resolveOrder(reference,scope,controller.signal)
   if(!valid()||result?.reference!==reference||result.payable!==true)return false
   return display('checkout',scope,result)
  }
  try{
   panel=panels[key](view,{scope,signal:controller.signal,order,checkout:key==='wallet'?checkout:undefined})
   if(panel?.then)throw Error('Panel must mount synchronously')
   if(!dialog.open)dialog.showModal()
   dismiss.focus()
   return true
  }catch(error){hide();throw error}
 }
 const entries={}
 for(const key of actions){
  const parent=['eco','settings'].includes(key)?nav:header
  const b=entries[key]=button(parent,labels[key],()=>display(key,current))
  b.dataset.service=key
  if(key==='assistant'){
   const img=doc.createElement('img');img.src=brand;img.alt=labels[key]
   b.replaceChildren(img);b.title='与'+labels[key]+'对话'
  }
 }
 const tree=element(nav,'div');tree.className='xj-projects';tree.id='xj-projects'
 const toggle=button(header,'项目',()=>{tree.hidden=!tree.hidden;toggle.setAttribute('aria-expanded',String(!tree.hidden))})
 toggle.setAttribute("aria-controls",tree.id)
 const shortcuts=element(nav,'div')
 shortcuts.className='xj-shortcuts'
 shortcuts.append(entries.eco,entries.settings)
 const narrow=matchMedia('(max-width:700px)')
 function arrange(){
  if(narrow.matches)shortcuts.prepend(toggle);else header.append(toggle)
  tree.hidden=narrow.matches
  toggle.hidden=!narrow.matches
  toggle.setAttribute('aria-expanded',String(!tree.hidden))
 }
 narrow.addEventListener('change',arrange);arrange()
 let projects=[]
 const router=createProjectRouter({nav:tree,main:content,authorize:allowed,
  services:Object.fromEntries(actions.map(key=>[key,scope=>display(key,scope)])),
  mount(view,scope,call,draft){
   hide();current=scope
   const project=projects.find(p=>p.id===scope.project)
   const feature=project.features.find(f=>f.id===scope.feature)
   crumb.textContent=[project.name,feature.area,feature.name].join(' / ')
   if(narrow.matches){tree.hidden=true;toggle.setAttribute('aria-expanded','false')}
   const screen=mount(view,scope,call,draft)
   if(!screen||screen.then)throw Error('Screen must mount synchronously')
   return {readDraft:()=>screen.readDraft?.(),dispose(){
    current=null;crumb.textContent='请选择项目';hide();screen.dispose?.()
   }}
  }})
 function clear(){
  session=null;current=null;projects=[];shell.hidden=true;stopBenefits?.();stopBenefits=null;updateCoupon(null)
  entries.benefits.textContent=labels.benefits
  try{hide()}finally{router.close()}
 }
 function update(identity,projection){
  if(destroyed)throw Error('Workspace closed')
  try{
   hide();stopBenefits?.();stopBenefits=null;updateCoupon(null);session=identity;projects=structuredClone(projection.projects)
   entries.benefits.textContent=labels.benefits
   if(projection.user!==identity.user||projection.tenant!==identity.tenant||projection.sessionRef!==identity.sessionRef)throw Error('Account mismatch')
   router.update(identity,projects)
   if(!current){crumb.textContent=projects.length?'请选择项目':'暂无已授权项目';tree.hidden=false;toggle.setAttribute('aria-expanded','true')}
   shell.hidden=false
   if(watchBenefits)stopBenefits=watchBenefits(identity.user,updateCoupon,clear)
  }catch(e){clear();throw e}
 }
 function destroy(){
  destroyed=true
  try{clear()}finally{shell.remove();instances.delete(doc);narrow.removeEventListener('change',arrange)}
 }
 shell.hidden=true
 instances.set(doc,shell)
 return Object.freeze({update,clear,destroy})
}
