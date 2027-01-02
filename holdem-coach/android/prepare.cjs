const fs=require('node:fs'),path=require('node:path')
exports.prepare=function prepare(source){
 let s=source
 function change(a,b){
  if(!s.includes(a))throw Error('上游原生模板已变动，重新核对 '+a)
  s=s.replace(a,()=>b)
 }
 change('if(getPackageName().equals("com.xuanjun.customer.review"))','if(getPackageName().equals("com.xuanjun.holdem.review"))')
 change('()->busy||getCurrentFocus() instanceof EditText','this::coachUpdateBusy')
 change('super.onActivityResult(request,result,data);','super.onActivityResult(request,result,data); if(coachResult(request,result,data))return; if(coachChatResult(request,result,data))return;')
 change('screenAssist.result(this,request,result,data);','coachProjectionResult(request,result,data);')
 change('onDestroy(){screenAssist.stop','onDestroy(){coachCloseChat();coachDispose();screenAssist.stop')
 // A logout request operates on the detached cookie jar. A late Set-Cookie
 // or failed response can never mutate the next account's session.
 change('private final CookieManager cookies=', 'private volatile CookieManager cookies=')
 change('proof=data.getString("csrf");account=uid;', 'proof=data.getString("csrf");account=uid;coachAccountEmail=email.trim();')
 change('private void login(){','private void login(){coachCloseChat();coachDispose();proof=null;cookies=new CookieManager(null,CookiePolicy.ACCEPT_ORIGINAL_SERVER);')
 change('private JSONObject http(String action,JSONObject input)throws Exception{',
    'private JSONObject http(String action,JSONObject input)throws Exception{return http(action,input,cookies,proof);}\n    private JSONObject http(String action,JSONObject input,CookieManager cookies,String proof)throws Exception{')
 const start=s.indexOf('public void logout(){')
 const end=s.indexOf('public void frame(',start)
 if(start<0||end<0||!s.slice(start,end).includes('http("logout"'))throw Error('请核对统一账号退出入口')
 s=s.slice(0,start)+'public void logout(){if(!frozen())coachSignOut();}\n        '+s.slice(end)
 change('card.addView(legal);','card.addView(legal); content.addView(action("本机试用 · 隔离牌库",false,()->{coachGuest=true;coachOpen();}));')
 change('@Override public void onBackPressed(){','private void generalBack(){')
 change('return insets;', 'return insets.consumeSystemWindowInsets();')
 change('private void workspace(String tab){','private void workspace(String tab){coachCloseChat(); if(tab.equals("项目")){coachOpen();return;} if(tab.equals("钱包")){coachWallet(false);return;}if(tab.equals("权益")){coachWallet(true);return;}if(tab.equals("共建共享")){coachEco();return;}')
 if(!s.includes('new WorkspacePages(this,new AccountHost(),display)'))throw Error('请核对通用工作区宿主版本')
// The quote origin is the independent product screen. Never open a stale sheet.
 const submit=s.indexOf('private void submitChoice(String choice,boolean refresh){')
 const reply=s.indexOf('if(pending==order && order.account.equals(account)&&pages!=null){',submit)
 const replyEnd=s.indexOf('},"订单暂时无法核实，请重试。");',reply)
 if(submit<0||reply<0||replyEnd<0||!s.slice(reply,replyEnd).includes('showWalletSheet(order)'))throw Error('请核对原生钱包核价回调')
 s=s.slice(0,reply)+'coachQuoted(order,quotePage,quoteSession,quoteEpoch);\n        '+s.slice(replyEnd)
 change('private void submitChoice(String choice,boolean refresh){',
   'private void submitChoice(String choice,boolean refresh){\n        final LinearLayout quotePage=content;final String quoteSession=sessionRef;final int quoteEpoch=coachPaymentEpoch;')
 change('pages.presentPayment(sheet,choice->{','final WorkspacePages sheetPage=pages;pages.presentPayment(sheet,choice->{')
 change('if(!busy&&pages!=null&&pending==order&&order.account.equals(account)&&order.current()==quote&&sheet.options.containsKey(choice))',
   'if(!busy&&sheetPage==pages&&sheetPage==coachPayment&&coachCanQuote(order)&&order.current()==quote&&sheet.options.containsKey(choice))')
 const preferences=fs.readFileSync(path.join(__dirname,'preferences.js'),'utf8').trim()
 return s.slice(0,s.lastIndexOf('}'))+'private static final String workspaceChoiceScript='+JSON.stringify(preferences)+';\n'+['CoachPreferences.inc','CoachShell.inc','CoachPeers.inc','CoachProjection.inc','CoachLibrary.inc','CoachChat.inc','CoachWallet.inc','CoachEco.inc'].map(n=>fs.readFileSync(path.join(__dirname,n),'utf8')).join('\n')+'\n}\n'
}
// Compile from the common account source. Keep the page builders and bind only
// the product navigation, data and actions. Never load the QA activity.
exports.preparePages=function preparePages(source){
  let s=source
  const replace=(token,next)=>{
    if(s.split(token).length!==2)throw Error('通用布局变动，请核对 '+token)
    s=s.replace(token,()=>next)
  }
  replace('void show(String id){','void show(String id){if(coachRoute!=null){coachRoute.accept(id);return;}')
  replace('group("设备和应用");link("交付备份"', 'link("模型与 API","models");link("钱包","wallet");link("共建共享","share");group("设备和应用");row("德州扑克私教","牌谱与训练  ›",()->show("coach"));link("交付备份"')
  replace('v.addView(r,lp(-1,-2,2));actions(v,true,buttons);','v.addView(r,lp(-1,-2,2));if(buttons.length>0)actions(v,true,buttons);')
  s=s.slice(0,s.lastIndexOf('}'))+`
    void coachOnPaymentClose(Runnable close){
        if(overlay!=null)overlay.setOnDismissListener(d->close.run());
    }
    private java.util.function.Consumer<String> coachRoute;
    void coachPreferences(LinearLayout parent,java.util.function.Consumer<String> route){
        page="settings";main=parent;coachRoute=route;settings();
    }
    LinearLayout coachBalance(LinearLayout parent,String title,String cny){
        page="wallet";main=parent;balanceCard(title,new String[]{cny,"未提供"});
        return (LinearLayout)parent.getChildAt(parent.getChildCount()-1);
    }
    LinearLayout coachSharedCard(LinearLayout parent,String title){
        page="share";main=parent;return card(title);
    }
}`
  return require('./common-chat.cjs').adapt(s)
}
