const {chromium}=require("playwright-core"),fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("node:url");
const shape=JSON.parse(fs.readFileSync("layout.json","utf8"));
const results=[],headerTargets=["optimization","p3","register","meeting-invite"];
const syntheticViews=[],directories=[],order={};
let seq=0;
const turns=n=>n.toString(16).padStart(64,"0");
const file=pathToFileURL(path.resolve('index.html')).href;
for (const group of shape) {
 const info={id:group.id,name:group.label,version:"layout",sha256:turns(++seq),pages:[]};
 const manifest={id:group.id,source:file,version:info.version,sha256:info.sha256,items:[]};
 for(const [page,title,n,extra] of group.pages) {
  const images=Array.from({length:n-extra},()=>({title:"控件",url:"shape.svg",sha256:turns(++seq),size:[390,844]}));
  info.pages.push({page,title,images,note:""});
  for(let j=0;j<extra;j++)manifest.items.push([page,"其他状态 "+j,"shape.svg",null,turns(++seq)]);
 }
 directories.push(info);if(manifest.items.length)syntheticViews.push(manifest);
 if(group.order)order[group.id]=group.order;
}
const init="window.directoryGroups="+JSON.stringify(directories)+";window.developmentViews="+JSON.stringify(syntheticViews)+";window.developmentRoutes="+JSON.stringify(order)+";";
fs.writeFileSync("state-index.js",init);
fs.writeFileSync("shape.svg",'<svg xmlns="http://www.w3.org/2000/svg" width="390" height="844"><text x="6" y="24">Geometry check only</text></svg>');
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROME,headless:true});
 try{
  for(const width of [1366,390,320]){
   const page=await browser.newPage({viewport:{width,height:width>600?820:720}});
   const errors=[];page.on("pageerror",e=>errors.push(e.message));page.setDefaultTimeout(4500);
   await page.goto(file+"#enterprise-win/saas-options");
   const index=page.locator("nav button"),selector=page.locator("header button");
   let total=0,links=0;
   for(const [i,g] of shape.entries()) {
    if(i>0)await selector.nth(i).click();
    assert.equal(await page.evaluate(()=>location.hash),'#'+g.id+'/'+headerTargets[i]);
    const expected=g.order||g.pages.map(r=>r.slice(0,2));
    assert.equal(await index.count(),expected.length);
    for(const [j,[key,title]]of expected.entries()) {
     await index.nth(j).click();
     const view=await page.evaluate(async()=>{
       const list=document.querySelector("nav"),selected=list.querySelectorAll("[aria-current=true]"),frame=list.getBoundingClientRect(),box=selected[0].getBoundingClientRect();
       const detail=document.querySelector('article'),imgs=[...detail.querySelectorAll('img')];
       await Promise.all(imgs.map(img=>img.decode()));
       return {route:location.hash,active:selected.length,title:document.querySelector('h2').textContent,entries:imgs.length,
        visible:box.top>=frame.top-1&&box.bottom<=frame.bottom+1&&frame.left>=0&&frame.right<innerWidth,
        ok:document.body.scrollWidth<=innerWidth+1&&detail.scrollWidth<=detail.clientWidth+1,
        issues:document.querySelector('article p').textContent};
     });
     assert.equal(view.active,1);assert.equal(view.title,title);assert.equal(view.route,'#'+g.id+'/'+key);
     assert(view.visible&&view.ok&&!view.issues,JSON.stringify({width,view}));
     assert.equal(view.entries,g.pages.find(r=>r[0]===key)[2]);
     total++;links+=view.entries;
    }
    const offset=await page.locator("nav").evaluate(n=>n.scrollTop);
    await selector.nth((i+3)%4).click();await selector.nth(i).click();
    assert(Math.abs(offset-await page.locator("nav").evaluate(n=>n.scrollTop))<=1);
   }
   assert.equal(total,197);assert.equal(links,637);
   assert.equal(await page.evaluate(()=>attachDeveloperStates(groups,[{...window.developmentViews[0],sha256:'wrong'}]).length),1);
   assert.deepEqual(errors,[]);
   results.push({width,total,links,menuScrollRetained:true});console.log("DIRECTORY",results.at(-1));
   await page.close();
  }
 }finally{await browser.close();}
 fs.writeFileSync(path.join(process.env.XJ_OUT,"navigation.json"),JSON.stringify({scope:"Actual developer navigation and route layout; no client image or installation check. Geometry assets only.",revision:process.env.GITHUB_SHA,results},null,1));
})().catch(e=>{console.error(e);process.exitCode=1});