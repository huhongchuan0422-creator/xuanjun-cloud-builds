'use strict';
// Cloud entry: node training.cjs [holdem-coach root] [evidence directory]
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {pathToFileURL} = require('node:url');
const {chromium} = require('playwright-core');

async function exercise(page, url, dir) {
  const view = page.locator('#view');
  const training = view.locator('.tr-app');
  const byAction = (key, arg) => page.locator('[data-do="'+key+'"]'+
    (arg === undefined ? '' : '[data-arg="'+arg+'"]')+':visible').first();
  const act = (key,arg) => byAction(key,arg).click();
  const tr = id => training.locator('[data-tr="'+id+'"]:visible').last().click();
  const screen = name => view.locator('.tr-app.tr-'+name).waitFor();
  const text = () => view.innerText();
  const rows = view.locator('.handrow');
  const shots = async name => {
    await page.locator('#toast').waitFor({state:'hidden'});
    await page.screenshot({path:path.join(dir,name+'.png')});
    assert.ok(await view.evaluate(el=>el.scrollWidth<=el.clientWidth+2),name+' horizontal overflow');
  };
  await page.goto(url);
  await act('sample');
  await byAction('commit').waitFor();
  assert.deepEqual(await view.locator('.counts strong').allTextContents(),['21','2','1','0']);
  await act('commit');
  await rows.first().waitFor();
  for(const filter of [0,1,2]) await act('chip',filter);
  assert.equal(await rows.count(),3);
  await act('first');
  await act('decision');
  await act('weak');
  await byAction('plan').waitFor();
  assert.match(await text(),/待观察/);
  assert.match(await text(),/66\.7%/);
  assert.match(await text(),/50%–75%/);
  assert.equal(await rows.count(),12);
  await shots('P05-evidence');
  for(const [move,n] of [['fold',3],['raise',1],['call',8]]) {
    await act('only',move);
    assert.equal(await rows.count(),n);
  }
  await act('plan');
  await screen('plan');
  await shots('P06-plan');
  await tr('weak');
  await byAction('plan').waitFor();
  assert.match(await text(),/共 12 次/);
  await act('plan');
  await tr('demo');
  await screen('question');
  await tr('submit');
  await training.getByText('请先选择动作。',{exact:true}).waitFor();
  const seen = new Set();
  async function answer(blind, divisor, i) {
    await screen('question');
    if(blind) await training.getByText('第 '+i+' / 10 题',{exact:true}).waitFor();
    const question = await text();
    const m = question.match(blind ? /转牌底池 ([\d.]+) BB，(?:大盲|对手)下注 ([\d.]+) BB/ :
      /(?:大盲|对手)向 ([\d.]+) BB 的底池下注 ([\d.]+) BB/);
    assert.ok(m,'pot and bet must be visible');
    const cards = await training.locator('.tr-board .card').allTextContents();
    assert.equal(cards.length,6);
    const board = cards.join('|');
    if(blind) assert.ok(!seen.has(board),'blind question already seen');
    seen.add(board);
    const bet = Number(m[2]);
    const label = (100*bet/(Number(m[1])+divisor*bet)).toFixed(1)+'%';
    if(!blind) await tr('act-call');
    if(i===1){
      await tr('submit');
      await training.getByText('请选择一个权益比例。',{exact:true}).waitFor();
    }
    await training.locator('.tr-choice').getByText(label,{exact:true}).click();
    assert.equal(await training.locator('.tr-choice[aria-pressed=true]').count(),1);
    if(blind){
      assert.doesNotMatch(await text(),/你的答案|正确门槛|练习模式|原手回放|已提示|漏算|订正|首答正确/);
      assert.equal(await training.locator('[data-tr=settings],[data-tr=replay],.tr-actions').count(),0);
    }
    if(i===1 || i===10) await shots((blind?'P07-blind-':'P06-practice-')+i);
    await tr('submit');
    if(!blind) await screen('feedback');
    return label;
  }
  await answer(false,1,0);
  assert.match(await text(),/分母漏了自己的跟注/);
  await shots('P06-demo-feedback');
  const mistakes = new Map();
  for(let i=1;i<=10;i++){
    await tr('practice');
    const d = [3,5,9].includes(i)?1:i===6?0:2;
    const value = await answer(false,d,i);
    if(d!==2) mistakes.set(i,value);
  }
  await tr('score');
  await screen('score');
  assert.match(await text(),/6 \/ 10/);
  assert.match(await text(),/错题 3、5、6、9/);
  await shots('P06-first');
  await tr('errors');
  await screen('history');
  for(const [n,label] of mistakes){
    const row=training.getByText('第 '+n+' 题',{exact:true}).locator('..');
    assert.ok((await row.innerText()).includes('首答 '+label));
  }
  await tr('retry');
  await answer(false,2,0);
  assert.match(await text(),/重练不更改首次成绩/);
  await training.getByRole('button',{name:'返回',exact:true}).click();
  await screen('score');
  await tr('discovery');
  await screen('discovery');
  await shots('P06-discovery');
  await tr('score');
  await screen('score');
  assert.match(await text(),/6 \/ 10/);
  await tr('retest');
  for(let i=1;i<=10;i++) await answer(true,[4,8].includes(i)?1:2,i);
  await screen('result');
  const result = await text();
  for(const pattern of [/6\/10 · 60%/,/8\/10 · 80%/,/提高 20 个百分点/,/暂无可比机会/,/不代表对错/])
    assert.match(result,pattern);
  await shots('P07-result');
  await tr('errors');
  await screen('history');
  assert.deepEqual((await training.innerText()).match(/第 \d+ 题/g),['第 4 题','第 8 题']);
  await training.getByRole('button',{name:'返回',exact:true}).click();
  await screen('result');
  await tr('import');
  await act('commit');
  await byAction('after').waitFor();
  for(const pattern of [/6 \/ 10/,/8 \/ 10/,/8 \/ 12/,/5 \/ 9/,/55\.6%/,/各取 8 天/,/待验证/])
    assert.match(await text(),pattern);
  await shots('P07-transfer');
  await act('after');
  assert.equal(await rows.count(),9);
  await act('only','call');
  assert.equal(await rows.count(),5);
  const ids = await rows.locator('em').allTextContents();
  assert.equal(new Set(ids).size,5);
  await shots('P07-calls');
  await rows.first().click();
  await view.locator('.pot').waitFor();
  assert.ok((await text()).includes(ids[0]));
  assert.equal(await view.locator('.community .card').count(),4);
  await shots('P07-original');
}

async function main(){
  const root=path.resolve(process.argv[2]||'holdem-coach');
  const dest=path.resolve(process.argv[3]||'training-evidence');
  const {makeServer}=await import(pathToFileURL(path.join(root,'server.mjs')).href);
  const browser=await chromium.launch({headless:true});
  try {
    for(const width of [390,1366,320]){
      const dir=path.join(dest,String(width));
      fs.mkdirSync(dir,{recursive:true});
      const server=makeServer({local:true,file:':memory:'});
      await new Promise((resolve,reject)=>server.once('error',reject).listen(0,'127.0.0.1',resolve));
      const url='http://127.0.0.1:'+server.address().port;
      const ctx=await browser.newContext({viewport:{width,height:width===320?700:844},serviceWorkers:'block'});
      try{
        await ctx.route('**/*',route=>new URL(route.request().url()).origin===url?route.continue():route.abort());
        const page=await ctx.newPage();
        page.setDefaultTimeout(10000);
        const errors=[];
        page.on('pageerror',err=>errors.push(err.message));
        try{
          await exercise(page,url,dir);
          assert.deepEqual(errors,[]);
          console.log('PASS P05-P07',width);
        }catch(err){
          await page.screenshot({path:path.join(dir,'failure.png')}).catch(()=>{});
          console.error('FAIL P05-P07',width,err);
          process.exitCode=1;
        }
      }finally{
        await ctx.close();
        await new Promise(resolve=>server.close(resolve));
      }
    }
  }finally{await browser.close();}
}
if(require.main===module) main().catch(err=>{console.error(err);process.exitCode=1;});
module.exports={exercise};

