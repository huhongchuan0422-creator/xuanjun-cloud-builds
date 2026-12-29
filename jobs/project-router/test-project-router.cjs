const {chromium}=require('playwright-core'),assert=require('node:assert/strict'),fs=require('fs')
;(async()=>{
 const browser=await chromium.launch({channel:'msedge'})
 try{
 for(const n of [2,20])for(const width of [1366,390]){
 const p=await browser.newPage({viewport:{width,height:812}})
 await p.setContent('<nav></nav><main style="overflow:auto;height:220px"></main>')
 await p.addScriptTag({content:fs.readFileSync(__dirname+'/project-router.js','utf8').replace('export function','function')})
 await p.evaluate(n=>{
 const projects=window.projects=Array.from({length:n},(_,i)=>({id:String(i),version:'v1',name:'项目'+i,features:['编辑','核对'].map((name,j)=>({name,id:String(j),area:'业务'}))}))
 const session=window.session={tenant:'org',user:'user',sessionRef:'first'}
 window.calls=[];window.allow=true
 window.router=createProjectRouter({nav:document.querySelector('nav'),main:document.querySelector('main'),authorize:()=>window.allow,
 services:{wallet:s=>calls.push(s.project)},mount(view,scope,call,draft){
 const t=document.createElement('textarea');view.append(t);t.value=draft||'';view.style.height='900px'
 window.currentCall=call;return {readDraft:()=>t.value}
 }})
 router.update(session,projects)
 },n)
 for(let i=0;i<n;i++){
 const section=p.locator('nav>details').nth(i)
 await section.locator(':scope>summary').click()
 await section.locator('details summary').click()
 await section.locator('button').nth(1).click()
 assert.equal(await p.inputValue('textarea'),'')
 await p.fill('textarea','draft'+i)
 await p.evaluate(i=>{document.querySelector('main').scrollTop=100+i;currentCall('wallet');if(!i)window.old=currentCall},i)
 }
 assert.equal(await p.evaluate(()=>old('wallet')),false)
 await p.locator('nav>details').first().locator(':scope>summary').click()
 assert.equal(await p.inputValue('textarea'),'draft0')
 assert.equal(await p.evaluate(()=>document.querySelector('main').scrollTop),100)
 assert.equal(await p.locator('[aria-current=page]').innerText(),'核对')
 assert.equal(await p.evaluate(()=>calls.length),n)
 await p.evaluate(()=>{router.update(session,projects.slice(1));router.update(session,projects);router.open('0','1')})
 assert.equal(await p.inputValue('textarea'),'')
 await p.fill('textarea','owner only')
 await p.evaluate(()=>{router.update({...session,user:'other'},projects);router.open('0','1')})
 assert.equal(await p.inputValue('textarea'),'')
 assert.equal(await p.evaluate(()=>{window.allow=false;return router.open('0','1')}),false)
 assert.equal(await p.locator('textarea').count(),0)
 assert.equal(p.url(),'about:blank')
 console.log(width,n,'PASS')
 await p.close()
 }
 }finally{await browser.close()}
})()
