'use strict';
const {chromium}=require('playwright-core');
const https=require('node:https'),fs=require('node:fs'),assert=require('node:assert/strict');
const dir='identity-evidence/';
const wait=ms=>new Promise(r=>setTimeout(r,ms));
const user=(name)=>({tenant:'synth',user:name,sessionRef:'qa-'+name,project:'holdem-coach',grantVersion:'1'});
async function run(browser,makeServer,name,width){
 const label=name+'-'+width;
 let current=user('alpha'), app, phase='load', hold, release;
 const calls=[];
 const server=https.createServer({cert:fs.readFileSync(process.env.TEST_CERT),key:fs.readFileSync(process.env.TEST_KEY)},(req,res)=>{
   if(req.url==='/api/preview'&&name==='late'){
     const end=res.end.bind(res);
     res.end=(...args)=>{release=()=>end(...args);hold=res.statusCode;return res};
   }
   app.emit('request',req,res);
 });
 await new Promise(r=>server.listen(0,'127.0.0.1',r));
 const origin='https://127.0.0.1:'+server.address().port;
 app=makeServer({origin,authenticate:async(req,project)=>{
   assert.equal(project,'holdem-coach');
   if(req.url==='/api/session')calls.push(current?.user||'revoked');
   return current;
 },logout:async()=>{current=null}});
 const ctx=await browser.newContext({ignoreHTTPSErrors:true,viewport:{width,height:844},serviceWorkers:'block'});
 const p=await ctx.newPage();p.setDefaultTimeout(6500);
 const failures=[];
 p.on('pageerror',e=>failures.push(e.name));
 const act=key=>p.locator('[data-do="'+key+'"]:visible').first().click();
 const shot=stage=>p.screenshot({path:dir+label+'-'+stage+'.png'});
 const privateUI='.pot,.community,.handrow,.counts,[data-do=commit],#upload,#notes';
 const cleared=async()=>{
   await p.locator('.expired').waitFor({timeout:19000});
   assert.equal(await p.locator(privateUI).count(),0);
   assert.doesNotMatch(await p.locator('body').innerText(),/Study-6|demo\.phhs|#0\d\d/);
 };
 try{
   await p.goto(origin);
   await act('file');
   await p.locator('#upload input[name=file]').setInputFiles('holdem-coach/fixtures/demo.phhs');
   await p.locator('#upload input[name=hero]').fill('Hero');
   await p.locator('#upload button.primary').click();
   if(name==='late'){
     for(let i=0;i<60&&!hold;i++)await wait(100);
     assert.equal(hold,200);
   }else{
     await p.locator('[data-do=commit]').waitFor();
     if(name!=='pending'){
       await act('commit');
       await p.locator('.handrow').first().click();
       await p.locator('.pot').waitFor();
     }
   }
   phase='original';
   await shot(phase);
   if(name==='revoke'){
     current=null;
     phase='watch';
     await cleared();
   }else{
     phase='background';
     const cdp=await ctx.newCDPSession(p);
     await cdp.send('Emulation.setFocusEmulationEnabled',{enabled:false});
     const other=await ctx.newPage();
     await other.bringToFront();
     await p.waitForFunction(()=>document.hidden,null,{polling:100});
     current=user('beta');
     const before=calls.length;
     if(name==='offline')await ctx.setOffline(true);
     await p.bringToFront();
     phase='visible';await p.waitForFunction(()=>!document.hidden);
     if(name==='offline'){
       phase='offline-hidden';
       await p.locator('.pot').waitFor({state:'hidden'});
       assert.equal(calls.length,before);
       await shot(phase);
       await ctx.setOffline(false);
     }
     phase='changed';
     await cleared();
     assert.ok(calls.slice(before).includes('beta'));
     if(name==='late'){
       phase='late-delivery';
       release();release=null;
       await wait(400);
       await cleared();
     }
     await other.close();
   }
   await shot('cleared');
   phase='fresh-beta';
   current=user('beta');
   await p.reload();
   await p.locator('[data-do=file]').first().waitFor();
   assert.equal(await p.locator('.handrow,.pot,[data-do=draft],[data-do=commit]').count(),0);
   await shot(phase);
   assert.deepEqual(failures,[]);
   console.log('PASS',label,'cleared, fresh beta empty');
 }catch(e){
   await shot('failure').catch(()=>{});
   console.error('FAIL',label,phase,e.message.slice(0,320));
   process.exitCode=1;
 }finally{
   if(release)release();
   await ctx.close();server.closeAllConnections();server.close();app.close();
 }
}
(async()=>{
 const {makeServer}=await import('../../holdem-coach/server.mjs');
 const browser=await chromium.launch({headless:false});
 try{
   for(const width of [390,1366])for(const name of ['pending','late','offline'])await run(browser,makeServer,name,width);
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
