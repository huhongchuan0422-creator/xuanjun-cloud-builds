// Standalone component tests. No backend, production assets, credentials or customer records.
const fs=require('node:fs'), path=require('node:path'), assert=require('node:assert/strict');
const {chromium}=require('playwright-core');
const [tree,out,executablePath]=process.argv.slice(2);
const source=name=>fs.readFileSync(path.join(tree,name),'utf8');
const shell=`<!doctype html><html lang="zh-CN"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<style>
*{box-sizing:border-box}body{margin:0;background:#f2f6fb;color:#122e50;font:16px/1.5 system-ui,sans-serif}
main{margin:24px auto;padding:20px;width:min(620px,94%);border:1px solid #dde6ef;border-radius:16px;background:white}
h1{font-size:20px;margin:0}p{margin:10px 0}button{font:inherit;padding:7px 10px;border-radius:8px;border:1px solid #bfd2ed;color:#15468c;background:#fff}
button:last-child{background:#0759c5;color:white}button:disabled{opacity:.55}label{padding:7px 0;display:block}
input[type=checkbox]{width:18px;height:18px;accent-color:#0759c5}.catalog-list{margin-top:12px;border-top:1px solid #e1e9f2}
#q-account{height:300px;overflow:auto}header{position:sticky;top:0;background:#fff;padding:12px}#alias{display:block;height:36px}#alias:focus{outline:3px solid blue}
</style><main><h1>模型池 · API 型号目录</h1><p>组件验收 · 合成数据</p>
<div id="tools"></div></main></html>`;
async function check(browser,width){
 const page=await browser.newPage({viewport:{width,height:850},serviceWorkers:'block',locale:'zh-CN'});
 page.setDefaultTimeout(5000);
 const requests=[], errors=[];
 await page.route('**/*',r=>{requests.push(r.request().resourceType());return r.abort()});
 page.on('pageerror',e=>errors.push(e.name));
 await page.setContent(shell);
 await page.addScriptTag({content:source('api_catalog_panel.js')});
 await page.evaluate(()=>{
  const id='a'.repeat(24),revision=1;
  const a={id,revision,kind:'api'};
  const state={id,revision,method:'api',connected:false,keyIntake:{account:id,revision,state:'stored',catalogEnabled:true}};
  window.create=(tag,caption,cls='')=>{const el=document.createElement(tag);el.textContent=caption;el.className=cls;return el};
  window.qButton=(text,fn)=>{const el=create('button',text);el.onclick=fn;return el};
  const tools=document.querySelector('#tools');
  const show=()=>showApiCatalog({state,a,tools,live:()=>true});
  window.view=flag=>{tools.replaceChildren();state.keyIntake.catalogEnabled=flag;return show()};
  window.demo={mode:'ok',models:['test-alpha','test-beta','test-gamma'],chosen:[],stamp:1,calls:0,size:0};
  window.send=async (request,accept)=>{
   const d=window.demo;
   if(request.action!=='pool_connection'||request.id!==id||request.revision!==revision)throw Error('unexpected');
   d.calls++;
   const stamp=()=>String(d.stamp).padStart(32,'0');
   if(d.mode==='revoked')return accept({id,revision,catalogError:'forbidden'});
   if(request.catalogAction==='select'){
    const pick=request.catalogSelection;
    if(pick.stamp!==stamp()||!Array.isArray(pick.indices)||Object.hasOwn(pick,'models'))throw Error('invalid choice');
    d.size=JSON.stringify(request).length;
    d.chosen=pick.indices.map(i=>d.models[i]);
    d.stamp++;
   }else if(request.catalogAction!=='read')throw Error('invalid action');
   else if(d.mode==='drift')d.stamp++;
   const result={id,revision,apiCatalog:{stamp:stamp(),models:d.models,selected:d.chosen}};
   if(d.mode==='wrong')result.id='b'.repeat(24);
   if(d.mode==='delay')await new Promise(done=>{d.done=done});
   accept(result);
  };
 });
 const button=name=>page.getByRole('button',{name,exact:true});
 const test=async()=>{await button('测试连接并读取型号').click();await button('测试连接并读取型号').waitFor()};
 const save=async()=>{await button('保存选择').click();await button('测试连接并读取型号').waitFor()};
 const boxes=page.getByRole('checkbox');
 const checked=()=>page.locator('input:checked').count();
 assert.equal(await page.evaluate(()=>view(false)),false);
 assert.equal(await page.locator('button').count(),0);
 assert.equal(await page.evaluate(()=>view(true)),true);
 await test();
 assert.equal(await boxes.count(),3);
 await boxes.nth(1).check();
 await save();
 assert.equal(await checked(),1);
 assert.equal(await page.evaluate(()=>demo.calls),3);
 await page.evaluate(()=>view(true));await test();
 assert.equal(await boxes.nth(1).isChecked(),true);
 assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
 await page.screenshot({path:path.join(out,'catalog-'+width+'.png'),fullPage:true});
 await button('全选').click();await save();assert.equal(await checked(),3);
 await button('清空选择').click();await save();assert.equal(await checked(),0);
 await page.evaluate(()=>{demo.models=Array.from({length:512},(_,i)=>String(i).padStart(3,'0')+'m'.repeat(97))});
 await test();await button('全选').click();await save();
 assert.equal(await checked(),512);
 assert(await page.evaluate(()=>demo.size<8192&&document.documentElement.scrollWidth<=innerWidth));
 await page.evaluate(()=>{demo.mode='drift'});
 await button('清空选择').click();await save();
 assert.equal(await boxes.count(),0);
 assert.equal(await page.getByText('型号选择已保存并读回。',{exact:false}).count(),0);
 for(const mode of ['revoked','wrong']){
  await page.evaluate(m=>demo.mode=m,mode);await test();
  assert.equal(await boxes.count(),0);
  assert.equal(await button('保存选择').count(),0);
 }
 await page.evaluate(()=>{demo.mode='delay';demo.models=['test-a'];demo.chosen=[]});
 await button('测试连接并读取型号').click();
 await page.waitForFunction(()=>typeof demo.done==='function');
 await page.evaluate(()=>{view(true);demo.done()});
 assert.equal(await boxes.count(),0);
 await page.evaluate(()=>{
  document.querySelector('main').innerHTML='<section id="q-account"><header id="q-title">添加接入账号</header><div style="height:72px"></div><label>账号别名<input id="alias"></label><div style="height:180px"></div><button disabled>未就绪</button></section>';
 });
 await page.addScriptTag({content:'{const alias=document.querySelector("#alias"), submit=document.querySelector("button"), qForm={registrationListeners:new AbortController()};\n'+source('account_focus.js')+'\n}'});
 await page.locator('#alias').focus();
 await page.evaluate(()=>new Promise(f=>requestAnimationFrame(()=>requestAnimationFrame(f))));
 await page.locator('#q-account').evaluate(el=>el.scrollTop=el.scrollHeight);
 await page.keyboard.press('Enter');
 assert(await page.evaluate(()=>document.querySelector('label').getBoundingClientRect().top>document.querySelector('header').getBoundingClientRect().bottom));
 assert.deepEqual(errors,[]);assert.deepEqual(requests,[]);
 await page.close();
 console.log('PASS UI',width,'partial, reopen, all, clear, 512, stale result, revoked, wrong account, detached reply, keyboard focus; no external requests');
}
(async()=>{
 const browser=await chromium.launch({executablePath,headless:true,args:['--disable-background-networking']});
 try{for(const width of [390,1366])await check(browser,width)}
 finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
