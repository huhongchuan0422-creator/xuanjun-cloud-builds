// Native companion to general-app-review-current/review.js#sharingView.
    // All account figures come from the scoped benefits response.
    private static final String feedbackScript="(()=>{"+
        "window.addEventListener('message',async e=>{"+
        "const port=e.ports[0];if(!port)return;"+
        "const send=x=>port.postMessage(JSON.stringify(x));"+
        "try{"+
        "const {uid,body}=JSON.parse(e.data),verify=b=>{if(!b)throw Error('denied')};"+
        "const submit=body.action==='feedback_submit';"+
        "if(submit){"+
        "if(typeof body.message!=='string'||!body.message.trim()||body.message.includes(String.fromCharCode(0))||[...body.message].length>4000||!/^[a-zA-Z0-9_-]{1,96}$/.test(body.request_id))throw Error('invalid');"+
        "}else if(body.action!=='feedback_list')throw Error('invalid');"+
        "const read=async(path,headers,data)=>{"+
        "const r=await fetch('/customer/center/api/'+path,{mode:'same-origin',redirect:'error',cache:'no-store',headers,...(data?{method:'POST',body:JSON.stringify(data)}:{})});"+
        "if(!r.ok)throw Error([401,403].includes(r.status)?'denied':r.status===409?'conflict':r.status===400?'invalid':'offline');"+
        "return r.json()"+
        "};"+
        "const check=async()=>{"+
        "const w=await read('workspace',{'X-XJ-Settings':'1'}),p=w.projects.filter(x=>x.id==='holdem-coach');"+
        "verify(w.user_id===uid&&p.length===1&&/^[0-9a-f]{64}$/.test(p[0].draft_scope)&&Number.isSafeInteger(p[0].revision)&&p[0].revision>0);"+
        "return JSON.stringify([p[0].revision,p[0].draft_scope])"+
        "};"+
        "const version=await check(),h={'X-XJ-Feedback':'1'},proof=await read('feedback',h);"+
        "verify(proof.user_id===uid&&proof.csrf);"+
        "const data=submit?{action:body.action,request_id:body.request_id,message:body.message}:{action:'feedback_list'};"+
        "const r=await read('feedback',{...h,'X-Desktop-Account':uid,'X-CSRF-Token':proof.csrf,'Content-Type':'application/json'},data);"+
        "verify(await check()===version);"+
        "if(submit?!/^[a-f0-9]{32}$/.test(r.id):!Array.isArray(r.items)||r.items.length>100||!r.items.every(x=>x.edition==='general'))throw Error('offline');"+
        "send({state:'ok',result:submit?{id:r.id}:{items:r.items}});"+
        "}catch(err){send({state:['denied','conflict','invalid'].includes(err.message)?err.message:'offline'})}"+
        "},{once:true});return true"+
        "})()";
    // END_FEEDBACK_SCRIPT
    // Called only by a tap on the generator. Never bind an account or send a message.
    private static final String invitationScript="(()=>{window.addEventListener('message',async e=>{const port=e.ports[0],uid=e.data;if(!port)return;"+
        "try{const read=async(path,headers,body)=>{const r=await fetch('/customer/center/api/'+path,{mode:'same-origin',"+
        "redirect:'error',cache:'no-store',headers,...(body?{method:'POST',body:JSON.stringify(body)}:{})});"+
        "if(!r.ok)throw Error();return r.json()};"+
        "const check=async()=>{const w=await read('workspace',{'X-XJ-Settings':'1'}),p=w.projects.filter(x=>x.id==='holdem-coach');"+
        "if(w.user_id!==uid||p.length!==1||!/^[0-9a-f]{64}$/.test(p[0].draft_scope)||!Number.isSafeInteger(p[0].revision)||p[0].revision<1)throw Error();"+
        "return JSON.stringify([p[0].revision,p[0].draft_scope])};"+
        "const version=await check(),headers={'X-XJ-Referral':'1'},token=await read('referral',headers);"+
        "if(token.user_id!==uid||!token.csrf)throw Error();"+
        "const r=await read('referral',{...headers,'X-CSRF-Token':token.csrf,'X-Desktop-Account':uid,'Content-Type':'application/json'},{op:'invite'});"+
        "if(await check()!==version||!/^xj-[a-f0-9]{16}$/.test(r.code)||r.link!==location.origin+'/customer/center/#invite='+r.code)throw Error();"+
        "port.postMessage(JSON.stringify({link:r.link,code:r.code}));"+
        "}catch{port.postMessage('{}')}},{once:true});return true})()";
    // END_INVITATION_SCRIPT
    private android.webkit.WebView coachQrView;
    private android.os.Handler coachQrTimer;
    private android.app.AlertDialog coachQrDialog;
    private void coachCloseQr(){
        android.webkit.WebView view=coachQrView;
        android.app.AlertDialog dialog=coachQrDialog;
        coachQrView=null;coachQrDialog=null;
        if(coachQrTimer!=null){coachQrTimer.removeCallbacksAndMessages(null);coachQrTimer=null;}
        if(view!=null){view.stopLoading();view.destroy();}
        if(dialog!=null&&dialog.isShowing())dialog.dismiss();
    }
    // The generator is an isolated, network-disabled about:blank page. It never
    // shares a tab, a message channel, or account credentials with Center.
    private void coachShowQr(String owner,String link,LinearLayout page){
        final String prefix=ORIGIN+"/customer/center/#invite=";
        if(coachGuest||coachInBackground||coachChecking||!owner.equals(account)||sessionRef==null
                ||page.getParent()!=content||!link.startsWith(prefix)
                ||!link.substring(prefix.length()).matches("xj-[a-f0-9]{16}"))return;
        coachCloseQr();
        final String ref=sessionRef;
        final String script;
        try(InputStream src=getAssets().open("invitation-qr.js");ByteArrayOutputStream out=new ByteArrayOutputStream()){
            byte[] buffer=new byte[4096];int count;
            while((count=src.read(buffer))!=-1){
                if(out.size()+count>131072)throw new IOException();
                out.write(buffer,0,count);
            }
            script=out.toString("UTF-8")+"("+JSONObject.quote(link)+")";
        }catch(Exception failure){feedback.setText("二维码资源不可用，可复制邀请链接。");return;}
        final android.webkit.WebView qr=new android.webkit.WebView(this);
        coachQrView=qr;
        android.webkit.WebSettings settings=qr.getSettings();
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        settings.setBlockNetworkLoads(true);
        settings.setDomStorageEnabled(false);
        settings.setJavaScriptEnabled(true);
        Runnable failed=()->{
            if(coachQrView!=qr)return;
            coachCloseQr();
            if(!isDestroyed()&&owner.equals(account)&&page.getParent()==content)
                feedback.setText("二维码生成失败，可复制邀请链接。");
        };
        qr.setWebViewClient(new android.webkit.WebViewClient(){
            private boolean started=false;
            @Override public boolean shouldOverrideUrlLoading(android.webkit.WebView v,android.webkit.WebResourceRequest req){return true;}
            @Override public void onPageFinished(android.webkit.WebView v,String url){
                if(v!=coachQrView||started)return;
                started=true;
                if(!"about:blank".equals(url)||!url.equals(v.getUrl())){failed.run();return;}
                v.evaluateJavascript(script,value->{
                    if(coachQrView!=v)return;
                    if(isDestroyed()||isFinishing()||!ref.equals(sessionRef)||!owner.equals(account)
                            ||coachGuest||coachChecking||coachInBackground||page.getParent()!=content||!url.equals(v.getUrl())){
                        coachCloseQr();return;
                    }
                    if(value==null||value.length()<443||value.length()>31331||!value.startsWith("\"")||!value.endsWith("\"")){
                        failed.run();return;
                    }
                    String bits=value.substring(1,value.length()-1);
                    int side=(int)Math.sqrt(bits.length());
                    if(side*side!=bits.length()||(side-21)%4!=0||!bits.matches("[01]+")){failed.run();return;}
                    coachCloseQr();
                    int scale=Math.max(1,Math.min(16,dp(244)/(side+8)));
                    int width=scale*(side+8);
                    int[] pixels=new int[width*width];
                    java.util.Arrays.fill(pixels,Color.WHITE);
                    for(int y=0;y<side;y++)for(int x=0;x<side;x++)if(bits.charAt(y*side+x)=='1'){
                        for(int r=0;r<scale;r++){
                            int start=((y+4)*scale+r)*width+(x+4)*scale;
                            java.util.Arrays.fill(pixels,start,start+scale,Color.BLACK);
                        }
                    }
                    ImageView picture=new ImageView(NativeWorkspaceActivity.this);
                    picture.setImageBitmap(android.graphics.Bitmap.createBitmap(pixels,width,width,android.graphics.Bitmap.Config.ARGB_8888));
                    picture.setContentDescription("本账号邀请链接的二维码");
                    picture.setScaleType(ImageView.ScaleType.CENTER_INSIDE);
                    android.app.AlertDialog d=new android.app.AlertDialog.Builder(NativeWorkspaceActivity.this)
                        .setTitle("邀请二维码").setView(picture).setPositiveButton("关闭",null).create();
                    coachQrDialog=d;
                    d.setOnDismissListener(ignored->{if(coachQrDialog==d)coachQrDialog=null;});
                    d.show();
                });
            }
        });
        coachQrTimer=new android.os.Handler(android.os.Looper.getMainLooper());
        coachQrTimer.postDelayed(failed,10000);
        qr.loadUrl("about:blank");
    }
    private void coachEco(){coachEco(0);}
    private void coachEco(int initial){
        if(!coachGuest&&(account==null||account.isEmpty())){coachLogout();return;}
        coachCloseChat();coachInFront=false;
        final String owner=account;
        if(coachInbox!=null&&(!java.util.Objects.equals(owner,coachInbox.owner)||!java.util.Objects.equals(sessionRef,coachInbox.ref)))coachClearFeedback();
        if(coachInbox==null)coachInbox=new CoachInbox(owner,sessionRef);
        else coachSuspendFeedback();
        final CoachInbox inbox=coachInbox;
        layout();
        root.setBackgroundColor(Color.WHITE);
        content.setPadding(dp(20),dp(12),dp(20),dp(20));
        LinearLayout header=new LinearLayout(this);
        header.setGravity(Gravity.CENTER_VERTICAL);header.setPadding(dp(12),dp(6),dp(12),dp(6));
        final String[] routes={"主页","牌局库","玄钧AI新","设置"};
        Button menu=workspaceAction("☰",false,()->new android.app.AlertDialog.Builder(this)
            .setTitle("应用导航").setItems(routes,(d,i)->{inbox.suspend();coachCloseChat();coachTab(routes[i]);}).show());
        menu.setContentDescription("打开导航");menu.setPadding(0,0,0,0);
        menu.setBackground(rounded(0xfff4f8fd,24));
        header.addView(menu,new LinearLayout.LayoutParams(dp(46),dp(46)));
        TextView heading=label("共建共享",17,true);heading.setGravity(Gravity.CENTER);
        header.addView(heading,new LinearLayout.LayoutParams(0,-2,1));
        header.addView(new android.view.View(this),new LinearLayout.LayoutParams(dp(46),dp(46)));
        root.addView(header,0,new LinearLayout.LayoutParams(-1,dp(66)));
        LinearLayout tabs=column();tabs.setPadding(dp(20),0,dp(20),0);
        root.addView(tabs,1,new LinearLayout.LayoutParams(-1,-2));
        LinearLayout footer=coachNavBar();
        for(String route:routes){
            Button button=workspaceAction(route,false,()->{inbox.suspend();coachCloseChat();coachTab(route);});
            button.setTextSize(13);button.setPadding(0,0,0,0);button.setBackgroundColor(Color.WHITE);
            footer.addView(coachNav(route,button),new LinearLayout.LayoutParams(0,dp(54),1));
        }
        root.addView(footer,new LinearLayout.LayoutParams(-1,-2));
        final LinearLayout body=column();content.addView(body);
        final String[] names={"推荐收益","新人权益","生态权益值","邀请好友","明细","找问题，领奖励"};
        final Button[] choices=new Button[names.length];
        final int[] selected={initial<0||initial>=names.length?0:initial};
        final JSONObject[] benefits={null};
        final JSONObject[] referral={null};
        final Runnable[] refresh=new Runnable[1];
        final Runnable render=()->{
            if(!java.util.Objects.equals(owner,account)||body.getParent()!=content)return;
            body.removeAllViews();
            for(int i=0;i<choices.length;i++){
                boolean active=i==selected[0];
                choices[i].setSelected(active);
                choices[i].setTextColor(active?0xff155bbc:0xff173967);
                choices[i].setTypeface(Typeface.DEFAULT,active?Typeface.BOLD:Typeface.NORMAL);
                choices[i].setBackgroundColor(Color.WHITE);
                choices[i].setCompoundDrawablesWithIntrinsicBounds(null,null,null,null);
                if(active){
                    GradientDrawable underline=rounded(0xff155bbc,0);
                    underline.setBounds(0,0,Math.max(dp(40),choices[i].getWidth()),dp(3));
                    choices[i].setCompoundDrawables(null,null,null,underline);
                }
            }
            JSONObject data=benefits[0];
            String ecv="";
            if(data!=null){
                for(String field:new String[]{"registrationECV","referralECV"}){
                    String v=data.optString(field,"");
                    if(v.matches("[0-9]{1,16}"))ecv+=(ecv.isEmpty()?"":"\n")+
                        (field.equals("registrationECV")?"注册 ECV":"推荐 ECV")+"  "+v;
                }
            }
            JSONObject referralData=referral[0];
            String link=referralData==null?"":referralData.optString("link","");
            final String prefix=ORIGIN+"/customer/center/#invite=";
            if(!link.startsWith(prefix)||!link.substring(prefix.length()).matches("xj-[a-f0-9]{16}"))link="";
            final String invitation=link;
            switch(selected[0]){
                case 0:
                    coachEcoCard(body,"推荐收益 · 30%","规则说明 · 累计可计毛利为正时，按其 30% 返佣。\n\n按好友实际消费的适用自营服务核算，购买服务包和第三方费用不计佣。");
                    coachEcoStatement(body,referralData,false);
                    break;
                case 1:
                    coachEcoCard(body,"任务协作会员 · 7 天","规则说明 · 注册赠送 7 天任务协作会员。");
                    coachEcoCard(body,"新人券 · ¥1,000.00","新人券可抵平台适用自营服务折后价的最多 50%，不超过剩余券额。第三方费用不抵扣。\n\n注册后 90 天内最多抵扣 5 笔订单。到期或第 5 笔成功抵扣后，剩余券额失效。");
                    break;
                case 2:
                    coachEcoCard(body,"当前权益值","生态权益值用于记录你在平台的贡献，与钱包余额、推荐佣金和服务额度分别记账。\n\n注册、推荐、合格消费及服务包赠点分别记录。预充值和未消费的余额不计入合格消费。");
                    coachEcoCard(body,"权益值记录",ecv.isEmpty()?"暂无可核对的权益值记录。":ecv);
                    break;
                case 3:
                    LinearLayout invite=coachEcoCard(body,"邀请链接",invitation.isEmpty()?"暂无可用邀请链接":invitation);
                    if(!coachGuest&&invitation.isEmpty()&&referralData!=null&&referralData.optInt("total",-1)>=0
                            &&referralData.optJSONArray("direct")!=null&&referralData.isNull("link")){
                        Button generate=workspaceAction("生成邀请链接",true,()->{
                            if(coachGuest||coachCenterTab!=null||selected[0]!=3||!owner.equals(account)
                                    ||body.getParent()!=content||referral[0]!=referralData||!referralData.isNull("link"))return;
                            feedback.setText("正在获取本人的邀请链接…");
                            coachEcoExchange(owner,null,true,r->{
                                if(!owner.equals(account)||body.getParent()!=content||referral[0]!=referralData)return;
                                String code=r.optString("code",""),value=r.optString("link","");
                                if(code.matches("xj-[a-f0-9]{16}")&&value.equals(prefix+code)){
                                    try{
                                        referralData.put("link",value);
                                        feedback.setText("");
                                        if(selected[0]==3)refresh[0].run();
                                        return;
                                    }catch(JSONException invalid){}
                                }
                                feedback.setText("未能核实邀请链接，请重新读取。");
                            });
                        });
                        invite.addView(generate);
                    }
                    Button copy=workspaceAction("复制邀请链接",false,()->{
                        if(coachGuest||coachChecking||coachInBackground||!owner.equals(account)||invitation.isEmpty()
                                ||selected[0]!=3||body.getParent()!=content||referral[0]!=referralData)return;
                        ((android.content.ClipboardManager)getSystemService(CLIPBOARD_SERVICE))
                          .setPrimaryClip(android.content.ClipData.newPlainText("邀请链接",invitation));
                    });copy.setEnabled(!invitation.isEmpty());invite.addView(copy);
                    if(!coachGuest&&!invitation.isEmpty()){
                        coachEcoDetail(invite,"邀请码  "+invitation.substring(prefix.length()));
                        invite.addView(workspaceAction("查看二维码",false,()->{
                            if(selected[0]==3&&referral[0]==referralData)coachShowQr(owner,invitation,body);
                        }));
                    }
                    coachEcoPeople(body,referralData);
                    break;
                case 4:
                    coachEcoPeople(body,referralData);
                    coachEcoStatement(body,referralData,true);
                    coachEcoCard(body,"生态权益值记录",ecv.isEmpty()?"暂无可核对的权益值记录。":ecv);
                    break;
                default:
                    inbox.mount(body);break;
            }
            if(content.getParent() instanceof ScrollView)((ScrollView)content.getParent()).scrollTo(0,0);
        };
        refresh[0]=render;
        for(int row=0;row<2;row++){
            LinearLayout line=new LinearLayout(this);tabs.addView(line);
            for(int col=0;col<3;col++){
                final int i=row*3+col;
                Button b=workspaceAction(names[i],false,()->{
                    if(i==selected[0])return;
                    coachCloseQr();
                    if(selected[0]==5)inbox.suspend();
                    if(i==5&&coachCenterTab!=null)coachCloseChat();
                    selected[0]=i;render.run();
                    if(i==3&&!coachGuest&&benefits[0]!=null&&referral[0]==null&&coachCenterTab==null){
                        coachEcoRead(owner,value->{
                            if(owner.equals(account)&&body.getParent()==content){referral[0]=value;if(selected[0]==3)render.run();}
                        });
                    }
                });
                b.setPadding(0,dp(3),0,0);b.setTextSize(i==5?12:14);b.setMinWidth(0);b.setMinimumWidth(0);
                b.setSingleLine(true);b.setHorizontallyScrolling(false);
                choices[i]=b;line.addView(b,new LinearLayout.LayoutParams(0,dp(44),1));
            }
        }
        render.run();
        if(coachGuest){feedback.setText("隔离试用 · 登录后查看本人记录");return;}
        request(()->{
            JSONObject result=http("benefits",null);
            if(!owner.equals(result.opt("user_id")))throw new SecurityException();
            return result;
        },result->{
            if(!java.util.Objects.equals(owner,account)||body.getParent()!=content)return;
            benefits[0]=result.optJSONObject("benefits");
            if(selected[0]==5)return;
            render.run();
            coachEcoRead(owner,r->{
                if(owner.equals(account)&&body.getParent()==content){referral[0]=r;render.run();}
            });
        });
    }
    private String coachEcoDate(long at){
        if(at<=0||at>253402300799L)return "时间待核";
        return new java.text.SimpleDateFormat("yyyy-MM-dd HH:mm",java.util.Locale.CHINA).format(new java.util.Date(at*1000L));
    }
    private void coachEcoPeople(LinearLayout body,JSONObject rootData){
        JSONArray entries=rootData==null?null:rootData.optJSONArray("direct");
        StringBuilder info=new StringBuilder();
        if(entries!=null)for(int i=0;i<Math.min(entries.length(),100);i++){
            JSONObject r=entries.optJSONObject(i);if(r==null)continue;
            String name=r.optString("masked","");
            if(!name.contains("*"))name="已绑定";
            if(info.length()>0)info.append("\n\n");
            info.append(name).append("\n").append(coachEcoDate(r.optLong("created")));
        }
        int count=rootData==null?-1:rootData.optInt("total",-1);
        coachEcoCard(body,count<0?"邀请好友明细":"推荐记录 · 共 "+count+" 人",info.length()==0?"暂无可核对的邀请记录。":info.toString());
    }
    private void coachEcoStatement(LinearLayout body,JSONObject data,boolean detail){
        JSONArray entries=data==null?null:data.optJSONArray("commissions");
        StringBuilder info=new StringBuilder();
        java.math.BigDecimal total=java.math.BigDecimal.ZERO;
        if(entries!=null)for(int i=0;i<Math.min(entries.length(),100);i++){
            JSONObject r=entries.optJSONObject(i);
            if(r==null||!r.optString("creditedFen","").matches("-?[0-9]{1,16}")){info.setLength(0);break;}
            java.math.BigDecimal amount=java.math.BigDecimal.valueOf(r.optLong("creditedFen"),2);
            total=total.add(amount);
            info.append("\n\n").append(r.optString("title","适用自营服务")).append(" · ")
             .append(coachEcoDate(r.optLong("at"))).append("\n¥").append(amount.toPlainString());
        }
        coachEcoCard(body,detail?"个人推荐记录 · 最近 100 笔":"个人推荐净额 · 最近 100 笔",info.length()==0?"暂无可核对的返佣明细。":
          "本次返回 "+entries.length()+" 笔净额  ¥"+total.toPlainString()+(detail?info.toString():""));
    }
    private LinearLayout coachEcoCard(LinearLayout body,String title,String info){
        LinearLayout card=coachCommon().coachSharedCard(body,title);
        coachEcoDetail(card,info);return card;
    }
    private TextView coachEcoDetail(LinearLayout card,String info){
        TextView detail=label(info,14,false);
        detail.setLineSpacing(0,1.35f);detail.setPadding(0,dp(10),0,dp(4));
        card.addView(detail);
        return detail;
    }
    // One-shot read in the same authenticated, restricted origin as the
    // center composer. Its cookie never enters the local coach WebView.
    private void coachEcoRead(String owner,java.util.function.Consumer<JSONObject> receive){
        coachEcoExchange(owner,null,receive);
    }
    private void coachEcoExchange(String owner,JSONObject body,java.util.function.Consumer<JSONObject> receive){
        coachEcoExchange(owner,body,false,receive);
    }
    private void coachEcoExchange(String owner,JSONObject body,boolean generate,java.util.function.Consumer<JSONObject> receive){
        final boolean report=body!=null;
        final boolean prefs=report&&"preferences".equals(body.optString("kind"));
        final String ref=sessionRef;
        if(coachCenterTab!=null||!owner.equals(account)||ref==null||coachInBackground||coachChecking){
            if(report||generate)receive.accept(new JSONObject());
            return;
        }
        final String payload;
        try{payload=report?new JSONObject().put("uid",owner).put("body",body).toString():owner;}
        catch(JSONException invalid){receive.accept(new JSONObject());return;}
        final android.webkit.WebView tab=new android.webkit.WebView(this);
        coachCenterTab=tab;
        final android.os.Handler timer=new android.os.Handler(android.os.Looper.getMainLooper());
        coachTimeout=timer;
        final java.util.function.Consumer<JSONObject> deliver=value->{
            if(coachCenterTab!=tab)return;
            coachCloseChat();
            if(owner.equals(account)&&ref.equals(sessionRef)&&!coachInBackground&&!coachChecking)
                receive.accept(value);
        };
        final Runnable finish=()->deliver.accept(new JSONObject());
        timer.postDelayed(finish,20000);
        android.webkit.WebSettings cfg=tab.getSettings();
        cfg.setAllowFileAccess(false);cfg.setAllowContentAccess(false);cfg.setDomStorageEnabled(false);
        cfg.setMixedContentMode(android.webkit.WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        cfg.setCacheMode(android.webkit.WebSettings.LOAD_NO_CACHE);cfg.setJavaScriptEnabled(true);
        final String script="(()=>{window.addEventListener('message',async e=>{const port=e.ports[0],uid=e.data;if(!port)return;"+
          "try{const read=async(path,headers,data)=>{const r=await fetch('/customer/center/api/'+path,{mode:'same-origin',"+
          "redirect:'error',cache:'no-store',headers,...(data?{method:'POST',body:JSON.stringify(data)}:{})});"+
          "if(!r.ok)throw Error();return r.json()};"+
          "const check=async()=>{const w=await read('workspace',{'X-XJ-Settings':'1'}),p=w.projects.filter(x=>x.id==='holdem-coach');"+
          "if(w.user_id!==uid||p.length!==1||!p[0].draft_scope||!(p[0].revision>0))throw Error();return JSON.stringify([p[0].revision,p[0].draft_scope])};"+
          "const version=await check(),headers={'X-XJ-Referral':'1'},token=await read('referral',headers);"+
          "if(token.user_id!==uid||!token.csrf)throw Error();"+
          "const r=await read('referral',{...headers,'X-CSRF-Token':token.csrf,'X-Desktop-Account':uid,'Content-Type':'application/json'},{op:'read'});"+
          "if(await check()!==version)throw Error();"+
          "port.postMessage(JSON.stringify({link:r.link,total:r.total,direct:r.direct,commissions:r.commissions,enterpriseIncome:Array.isArray(r.enterpriseIncome)?r.enterpriseIncome.slice(0,100).map(x=>({at:x.at,creditedFen:x.creditedFen,paidFen:x.paidFen,refundedFen:x.refundedFen})):undefined}));"+
          "}catch{port.postMessage('{}')}},{once:true});return true})()";
        tab.setWebViewClient(new android.webkit.WebViewClient(){
            private boolean opened;
            @Override public boolean shouldOverrideUrlLoading(android.webkit.WebView v,android.webkit.WebResourceRequest r){return true;}
            @Override public android.webkit.WebResourceResponse shouldInterceptRequest(android.webkit.WebView v,android.webkit.WebResourceRequest r){
                String url=r.getUrl().toString();
                if(r.isForMainFrame()?COACH_CENTER_PAGE.equals(url):
                    (ORIGIN+"/customer/center/api/workspace").equals(url)||(!prefs&&(ORIGIN+"/customer/center/api/"+(report?"feedback":"referral")).equals(url)))return null;
                return new android.webkit.WebResourceResponse("text/plain","UTF-8",new ByteArrayInputStream(new byte[0]));
            }
            @Override public void onPageFinished(android.webkit.WebView v,String url){
                if(coachCenterTab!=tab||opened)return;
                if(!COACH_CENTER_PAGE.equals(url)||!url.equals(v.getUrl())){finish.run();return;}
                opened=true;
                v.evaluateJavascript(prefs?workspaceChoiceScript:report?feedbackScript:generate?invitationScript:script,ok->{
                    if(coachCenterTab!=tab)return;
                    if(!"true".equals(ok)||!COACH_CENTER_PAGE.equals(v.getUrl())){finish.run();return;}
                    final android.webkit.WebMessagePort[] ports=v.createWebMessageChannel();
                    coachReplyPort=ports[0];
                    ports[0].setWebMessageCallback(new android.webkit.WebMessagePort.WebMessageCallback(){
                        @Override public void onMessage(android.webkit.WebMessagePort source,android.webkit.WebMessage m){
                            if(coachCenterTab!=tab||source!=coachReplyPort)return;
                            JSONObject value=null;
                            try{
                                String data=m.getData();
                                if(owner.equals(account)&&ref.equals(sessionRef)&&COACH_CENTER_PAGE.equals(v.getUrl())&&data!=null&&data.length()<=(report?4194304:262144))
                                    value=new JSONObject(data);
                            }catch(Exception ignored){}
                            deliver.accept(value==null?new JSONObject():value);
                        }
                    });
                    v.postWebMessage(new android.webkit.WebMessage(payload,new android.webkit.WebMessagePort[]{ports[1]}),android.net.Uri.parse(ORIGIN));
                });
            }
        });
        android.webkit.CookieManager manager=android.webkit.CookieManager.getInstance();
        manager.setAcceptThirdPartyCookies(tab,false);
        List<HttpCookie> matching=new java.util.ArrayList<>();
        for(HttpCookie item:cookies.getCookieStore().get(URI.create(COACH_CENTER_PAGE)))
            if(COACH_COOKIE.equals(item.getName())&&item.getSecure()&&!item.hasExpired())matching.add(item);
        if(matching.size()!=1||!matching.get(0).getValue().matches("[A-Za-z0-9_-]{43}")){finish.run();return;}
        manager.setCookie(ORIGIN+"/",COACH_COOKIE+"="+matching.get(0).getValue()+"; Path=/; Secure; HttpOnly; SameSite=Strict",
            installed->{if(coachCenterTab!=tab)return;if(installed)tab.loadUrl(COACH_CENTER_PAGE);else finish.run();});
    }
    // This draft lives only in the active personal account session. It is not a chat
    // message or a payment request and never contains the hand history by default.
    private CoachInbox coachInbox;
    private void coachSuspendFeedback(){
        if(coachInbox!=null)coachInbox.suspend();
    }
    private void coachClearFeedback(){
        if(coachInbox!=null){coachInbox.suspend();coachInbox.clear();coachInbox=null;}
    }
    private final class CoachInbox {
        final String owner,ref;
        LinearLayout panel,list;
        TextView summary;
        String draft="",lastMessage="",requestId="",receipt="";
        EditText editor;
        android.app.AlertDialog dialog;
        Button submit;
        int generation;
        boolean awaiting;
        CoachInbox(String user,String session){owner=user;ref=session;}
        boolean valid(){
            return this==coachInbox&&!isDestroyed()&&!coachGuest&&owner!=null&&owner.equals(account)&&
                ref!=null&&ref.equals(sessionRef)&&panel!=null&&panel.getParent()==content;
        }
        void clear(){draft="";lastMessage="";requestId="";receipt="";}
        void suspend(){
            generation++;
            if(awaiting){awaiting=false;coachCloseChat();}
            if(dialog!=null){
                draft=editor.getText().toString();
                dialog.setOnDismissListener(null);dialog.dismiss();
                dialog=null;editor=null;submit=null;
            }
            if(list!=null)list.removeAllViews();
            if(summary!=null)summary.setText("请重新读取处理进度。");
            if(panel!=null&&panel.getParent()!=content){panel=null;list=null;summary=null;}
        }
        void mount(LinearLayout parent){
            panel=parent;
            LinearLayout banner=coachEcoCard(parent,"找问题，领奖励","规则说明 · 核实有效后奖励 2 点生态权益值＋50 元抵扣券");
            banner.setBackground(rounded(0xffedf5ff,14));
            banner.addView(workspaceAction("去反馈",true,this::open));
            LinearLayout card=coachCommon().coachSharedCard(parent,"处理进度");
            summary=coachEcoDetail(card,valid()?"正在读取本人反馈…":"请先登录统一账号。隔离试用不会提交反馈。");
            list=column();card.addView(list);
            if(valid()){
                card.addView(workspaceAction("重新读取",false,this::refresh));
                refresh();
            }
        }
        void open(){
            if(!valid()){feedback.setText("请先登录统一账号。隔离试用不会提交反馈。");return;}
            if(dialog!=null)return;
            final EditText field=field("在哪个页面，做了什么，出现了什么问题？",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_MULTI_LINE);
            field.setSingleLine(false);field.setMinLines(4);field.setSaveEnabled(false);
            field.setText(draft);field.setSelection(field.length());editor=field;
            final android.app.AlertDialog win=new android.app.AlertDialog.Builder(NativeWorkspaceActivity.this)
                .setTitle("找问题，领奖励").setMessage("请勿填写密码、证件或支付资料。描述最多 4000 字。提交后可查看处理进度，奖励以核实结果为准。")
                .setView(field).setNegativeButton("关闭",null).setPositiveButton("提交反馈",null).create();
            dialog=win;
            win.setOnDismissListener(d->{
                if(dialog==win){
                    draft=field.getText().toString();
                    editor=null;dialog=null;submit=null;
                }
            });
            win.show();submit=win.getButton(android.content.DialogInterface.BUTTON_POSITIVE);
            submit.setOnClickListener(v->send());controls();
        }
        void controls(){
            if(editor!=null)editor.setEnabled(!awaiting);
            if(submit!=null)submit.setEnabled(!awaiting);
        }
        void send(){
            if(awaiting||!valid()||editor==null)return;
            final String text=editor.getText().toString().trim();
            if(text.isEmpty()||text.codePointCount(0,text.length())>4000||text.indexOf(0)>=0){
                editor.setError("请填写 1 至 4000 字的问题描述。");return;
            }
            if(!lastMessage.equals(text)||requestId.isEmpty()){
                requestId=java.util.UUID.randomUUID().toString();lastMessage=text;
            }
            draft=text;
            try{
                run(new JSONObject().put("action","feedback_submit").put("message",text).put("request_id",requestId),true);
            }catch(JSONException failed){error("未能提交，描述已保留。");}
        }
        void refresh(){
            if(awaiting||!valid())return;
            try{run(new JSONObject().put("action","feedback_list"),false);}
            catch(JSONException failed){error("未能读取处理进度，请稍后重试。");}
        }
        void error(String message){
            if(!valid())return;
            summary.setText(receipt+message);
            if(editor!=null)editor.setError(message);
        }
        void run(JSONObject body,boolean sending){
            final int epoch=++generation;
            awaiting=true;controls();
            summary.setText(receipt+(sending?"正在提交…":"正在读取处理进度…"));
            coachEcoExchange(owner,body,r->{
                if(epoch!=generation||!valid())return;
                awaiting=false;controls();
                String state=r.optString("state");
                if("denied".equals(state)){coachLogout();return;}
                JSONObject result=r.optJSONObject("result");
                if(!"ok".equals(state)||result==null){
                    if("conflict".equals(state))error("原请求与记录不一致。请先核对进度，描述已保留。");
                    else if("invalid".equals(state))error("请核对描述后再提交，原文已保留。");
                    else error(sending?"未取得提交回执，请核对进度或重试。描述已保留。":"暂时无法读取本人反馈，请稍后重试。");
                    return;
                }
                if(!sending){render(result.optJSONArray("items"));return;}
                String id=result.optString("id");
                if(!id.matches("[a-f0-9]{32}")){error("未取得有效回执，描述已保留。");return;}
                clear();receipt="已受理 · 编号 "+id+"\n";
                if(editor!=null)editor.setText("");
                if(dialog!=null)dialog.dismiss();
                refresh();
            });
        }
        void render(JSONArray items){
            if(items==null||items.length()>100){error("无法核验返回记录。");return;}
            list.removeAllViews();
            for(int i=0;i<items.length();i++){
                JSONObject row=items.optJSONObject(i);
                if(row==null||!"general".equals(row.optString("edition"))||!row.optString("id").matches("[a-f0-9]{32}")){
                    list.removeAllViews();error("无法核验反馈范围。");return;
                }
                String status=row.optString("status"),reply=row.optString("reply","").trim();
                String title="open".equals(status)?"已受理":"working".equals(status)?"处理中":"resolved".equals(status)?"已处理":"状态待核";
                String info="编号 "+row.optString("id")+"\n"+coachEcoDate(row.optLong("updated"))+"\n"+row.optString("message");
                if(!reply.isEmpty())info+="\n回复 · "+reply;
                coachEcoCard(list,title,info);
            }
            summary.setText(receipt+(items.length()==0?"暂无个人反馈记录。":"最近 "+items.length()+" 条个人反馈"));
        }
    }
