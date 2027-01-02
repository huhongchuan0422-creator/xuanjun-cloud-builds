    // The local app origin is deliberately separate from the authenticated Center.
    private static final String APP_ORIGIN="https://coach.local.invalid";
    private android.webkit.WebView coachView;
    private android.webkit.WebMessagePort exportChannel;
    private android.webkit.ValueCallback<android.net.Uri[]> picking;
    private byte[] exporting;
    private boolean coachGuest;
    private boolean coachPageBusy=true,coachInBackground,coachChecking;
    private int coachCheckEpoch;
    // A loaded WebView may be idle. Only the current page's port can report
    // when it has finished loading and no local work remains.
    private boolean coachUpdateBusy(){
        return busy||recheckAccount||coachInBackground||coachChecking||picking!=null||exporting!=null||pending!=null
            ||coachCenterTab!=null||coachPicking!=null||coachPeerView!=null
            ||coachSharing||coachPromptOpen||getCurrentFocus() instanceof EditText
            ||(coachView!=null&&(!coachInFront||coachPageBusy));
    }
    // Recheck the actual server login before restoring signed-in data after leaving the app.
    private boolean recheckAccount;
    @Override protected void onStop(){
        coachReleasePayment();
        coachCloseQr();
        coachSuspendChoices();
        coachSuspendFeedback();
        coachInBackground=true;
        coachCheckEpoch++;
        if(!coachGuest && account!=null && !coachProjectionPrompt()){
            coachPeerProjection(false);
            recheckAccount=true;
            coachSuspendChat();
            if(root!=null)root.setVisibility(android.view.View.INVISIBLE);
        }
        super.onStop();
    }
    @Override protected void onResume(){
        super.onResume();
        coachInBackground=false;
        if(!recheckAccount||coachGuest||account==null)return;
        coachChecking=true;
        final int checkEpoch=++coachCheckEpoch;
        final String lastAccount=account;
        final String lastSession=sessionRef;
        network.submit(()->{
            boolean valid=false;
            try{valid=lastAccount.equals(http("me",null).optString("user_id"));}
            catch(Exception unavailable){valid=false;}
            final boolean allowed=valid;
            runOnUiThread(()->{
                if(isDestroyed()||coachInBackground||checkEpoch!=coachCheckEpoch||!lastAccount.equals(account)||!java.util.Objects.equals(lastSession,sessionRef))return;
                coachChecking=false;recheckAccount=false;
                if(allowed){coachRecheckChat();root.setVisibility(android.view.View.VISIBLE);}
                else {coachLogout();feedback.setText("暂时无法验证账号，已隐藏牌局，请重新登录。");}
            });
        });
    }
    private boolean coachInFront;
    private String sessionRef,coachAccountEmail="";
    private void coachDispose(){
        coachReleasePayment();
        coachCloseQr();
        coachSuspendChoices();coachChoiceRoot=null;
        coachClearFeedback();
        coachClearHistory();
        coachCheckEpoch++;coachChecking=false;recheckAccount=false;coachGuest=false;coachInFront=false;sessionRef=null;coachAccountEmail="";exporting=null;
        if(picking!=null){picking.onReceiveValue(null);picking=null;}
        if(exportChannel!=null){exportChannel.close();exportChannel=null;}
        if(coachView!=null){coachView.stopLoading();coachView.destroy();coachView=null;}
    }
    private void coachLogout(){
        coachCloseChat();coachDispose();
        cookies.getCookieStore().removeAll();proof=null;login();
    }
    private void coachSignOut(){
        if(busy)return;
        if(coachGuest||account==null){coachLogout();return;}
        final CookieManager retired=cookies;
        final String retiredProof=proof;
        // The UI and all account-owned channels close immediately, even offline.
        login();
        final LinearLayout loggedOutRoot=root;
        network.submit(()->{
            boolean confirmed=false;
            try{
                confirmed=http("logout",new JSONObject(),retired,retiredProof).optBoolean("logged_out",false);
            }catch(Exception unavailable){
                // Local sign-out is final. Only this detached server session is unconfirmed.
            }finally{retired.getCookieStore().removeAll();}
            if(!confirmed)runOnUiThread(()->{
                if(!isDestroyed()&&root==loggedOutRoot&&account==null&&!coachGuest&&!busy)
                    feedback.setText("本机已退出，暂时无法确认服务端退出状态。");
            });
        });
    }
    // Accept only fixed decision fields or aggregate counts. Raw hands and
    // player identifiers are kept in the local replay views.
    private static boolean coachReviewText(String text){
        if(text==null||text.length()>1000)return false;
        String[] rows=text.split("\n",-1);
        if(rows.length==5&&"赛后重复局面 · NLH".equals(rows[0]))return coachSpotText(rows);
        if(rows.length!=7||!"赛后复盘 · NLH".equals(rows[0])||
            !"仅依据当时信息。先写“策略基准不足”，再用80字以内逐一比较可选行动和取舍。".equals(rows[6]))return false;
        String card="[2-9TJQKA][cdhs]";
        if(!rows[1].matches("位置 (?:SB|BB|BTN|CO|HJ|UTG(?:[+][1-9])?|未知) · 手牌 "+card+" "+card))return false;
        String[] board=rows[2].split(" · 公共牌 ",-1);
        if(board.length!=2)return false;
        int count;
        switch(board[0]){
            case "翻前":count=0;break;
            case "翻牌":count=3;break;
            case "转牌":count=4;break;
            case "河牌":count=5;break;
            default:return false;
        }
        java.util.HashSet<String> seen=new java.util.HashSet<>();
        String[] hand=rows[1].substring(rows[1].indexOf("手牌 ")+3).split(" ");
        if(!seen.add(hand[0])||!seen.add(hand[1]))return false;
        if(count==0){
            if(!"无".equals(board[1]))return false;
        }else{
            String[] cards=board[1].split(" ",-1);
            if(cards.length!=count)return false;
            for(String c:cards)if(!c.matches(card)||!seen.add(c))return false;
        }
        String amount="(?:0|[1-9][0-9]{0,14})(?:[.][0-9]{1,3})?";
        if(!rows[3].matches("底池 "+amount+" BB · 跟注 "+amount+" BB · 有效筹码 "+amount+" BB"))return false;
        boolean free=rows[3].matches(".* · 跟注 0(?:[.]0{1,3})? BB · .*");
        if(!rows[4].matches(free?"可选 过牌(?: / (?:下注|加注))?":"可选 弃牌 / 跟注(?: / 加注)?"))return false;
        for(String move:rows[4].substring(3).split(" / "))if(("实际 "+move).equals(rows[5]))return true;
        return false;
    }
    private static boolean coachSpotText(String[] rows){
        if(!rows[1].matches("(?:现金局|锦标赛) · (?:BTN|CO|HJ|UTG(?:[+][1-9])?) 对 BB · (?:翻牌持续下注|转牌面对领打)")||
            !"无已匹配策略基准。用80字以内说明样本能支持的行动倾向、不能判定的错误，以及应回查的决策因素。".equals(rows[4]))return false;
        boolean flop=rows[1].endsWith("翻牌持续下注");
        String facing=flop?"大盲过牌":"大盲先下 (?:<50%|50%–75%|>75% 至 100%|>100%) 底池(?: · (?:对手全下|跟注需全下))?";
        if(!rows[2].matches("(?:[2-9]|10) 人桌 · 有效 (?:90–110|>110 且 <120|[0-9]{1,6} 至 <[0-9]{1,6}) BB · "+facing))return false;
        String count="(0|[1-9][0-9]{0,5})";
        String actions=flop?"下注 "+count+" / 过牌 "+count:"弃牌 "+count+" / 跟注 "+count+" / 加注 "+count;
        java.util.regex.Matcher m=java.util.regex.Pattern.compile("同类机会 ([1-9][0-9]{0,5}) 次 · "+actions).matcher(rows[3]);
        if(!m.matches())return false;
        int total=Integer.parseInt(m.group(1));
        int sum=0;
        for(int i=2;i<=m.groupCount();i++)sum+=Integer.parseInt(m.group(i));
        return total>=2&&sum==total;
    }
    private void coachTab(String name){
        if(busy)return;
        if(coachChoiceRoot!=null){coachSuspendChoices();coachChoiceRoot=null;}
        if(name.equals("玄钧AI新")){coachInFront=false;coachChat();return;}
        if(name.equals("设置")){coachPreferences();return;}
        coachOpen();
        if(coachView!=null)coachView.evaluateJavascript(name.equals("牌局库")?
            "document.querySelector('[data-tab=library]')?.click()":"document.querySelector('[data-tab=dashboard]')?.click()",null);
    }
    private void coachRoute(String dest){
        if("logout".equals(dest)){
            coachSignOut();
            return;
        }
        if("settings".equals(dest)){coachTab("设置");return;}
        coachInFront=false;
        if("assistant".equals(dest)){coachChat();return;}
        if("wallet".equals(dest))coachWallet(false);
        if("eco".equals(dest))coachEco();
    }
    private void coachOpen(){
        coachReleasePayment();
        coachCloseChat();
        if(account==null&&!coachGuest){coachLogout();return;}
        if(coachView==null)coachCreateView();
        if(coachView.getParent()!=null)((android.view.ViewGroup)coachView.getParent()).removeView(coachView);
        layout();root.removeViewAt(0);
        // Export status belongs above the workspace, outside the bottom bar.
        feedback.setVisibility(android.view.View.GONE);
        feedback.addTextChangedListener(new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(android.text.Editable s){
                if(root.getChildCount()>0 && root.getChildAt(0)==feedback)
                    feedback.setVisibility(s.length()==0?android.view.View.GONE:android.view.View.VISIBLE);
            }
        });
        root.addView(coachView,1,new LinearLayout.LayoutParams(-1,0,1));
        coachInFront=true;
        coachView.setVisibility(android.view.View.VISIBLE);
    }
    @Override public void onBackPressed(){
        if(busy)return;
        if(coachPayment!=null){coachWallet(false);return;}
        if(coachChoiceRoot!=null&&coachChoiceRoot==root){coachPreferences();return;}
        if(coachView!=null&&!coachInFront){coachCloseChat();coachOpen();return;}
        if(coachInFront&&coachView!=null){
            coachView.evaluateJavascript("(()=>{let d=document.querySelector('dialog[open]>button')||(document.querySelector('.hc-settings-page')?document.querySelector('[data-tab=dashboard]'):document.querySelector('#view .back'));if(d){d.click();return true}return false})()",handled->{if(!"true".equals(handled))moveTaskToBack(true);});return;
        }
        generalBack();
    }
    private void coachCreateView(){
        coachPageBusy=true;
        sessionRef=java.util.UUID.randomUUID().toString();
        final String owner=coachGuest?"isolated-qa":account,ref=sessionRef;
        final boolean guest=coachGuest;
        final android.webkit.WebView w=new android.webkit.WebView(this);coachView=w;
        android.webkit.WebSettings settings=w.getSettings();
        settings.setJavaScriptEnabled(true);settings.setDomStorageEnabled(true);
        settings.setAllowFileAccess(false);settings.setAllowContentAccess(false);
        settings.setMixedContentMode(android.webkit.WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        settings.setCacheMode(android.webkit.WebSettings.LOAD_NO_CACHE);
        w.setSaveEnabled(false);
        w.setWebChromeClient(new android.webkit.WebChromeClient(){
            @Override public boolean onShowFileChooser(android.webkit.WebView v,android.webkit.ValueCallback<android.net.Uri[]> cb,FileChooserParams params){
                if(v!=coachView||picking!=null||!coachInFront)return false;
                picking=cb;
                try{startActivityForResult(new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT)
                     .addCategory(android.content.Intent.CATEGORY_OPENABLE).setType("*/*"),7101);return true;}
                catch(Exception failure){picking=null;return false;}
            }
            @Override public boolean onJsConfirm(android.webkit.WebView v,String url,String message,android.webkit.JsResult answer){
                new android.app.AlertDialog.Builder(NativeWorkspaceActivity.this).setMessage(message)
                 .setPositiveButton("确认",(d,i)->answer.confirm()).setNegativeButton("取消",(d,i)->answer.cancel())
                 .setOnCancelListener(d->answer.cancel()).show();return true;
            }
        });
        w.setWebViewClient(new android.webkit.WebViewClient(){
            @Override public boolean shouldOverrideUrlLoading(android.webkit.WebView v,android.webkit.WebResourceRequest req){
                android.net.Uri u=req.getUrl();
                if(req.isForMainFrame()&&req.hasGesture()&&v==coachView&&"coach-action".equals(u.getScheme())&&u.getHost()!=null)
                    coachRoute(u.getHost());
                return true;
            }
            @Override public android.webkit.WebResourceResponse shouldInterceptRequest(android.webkit.WebView v,android.webkit.WebResourceRequest req){
                android.net.Uri u=req.getUrl();
                try{
                    if(!"GET".equals(req.getMethod())||!APP_ORIGIN.equals(u.getScheme()+"://"+u.getAuthority()))throw new IOException();
                    String p=u.getPath();
                    if(p==null||p.contains("..")||!p.matches("/[A-Za-z0-9_./-]+"))throw new IOException();
                    String mime=p.endsWith(".html")?"text/html":p.endsWith(".js")||p.endsWith(".mjs")?"application/javascript":p.endsWith(".css")?"text/css":p.endsWith(".png")?"image/png":p.endsWith(".svg")?"image/svg+xml":p.endsWith(".json")||p.endsWith(".webmanifest")?"application/json":"text/plain";
                    InputStream in;
                    if(p.equals("/identity.json")){
                        JSONObject id=new JSONObject().put("user",owner).put("tenant",guest?"device-trial":"center-personal")
                           .put("sessionRef",ref).put("grantVersion","local-1").put("localTest",guest);
                        try{
                            android.content.pm.PackageInfo packageInfo=getPackageManager().getPackageInfo(getPackageName(),0);
                            id.put("appVersion",packageInfo.versionName);
                            id.put("appBuild",packageInfo.versionCode);
                            id.put("appEdition",getPackageName().endsWith(".usbtest")?"本机联验版":"评审版");
                        }catch(android.content.pm.PackageManager.NameNotFoundException ignored){}
                        in=new ByteArrayInputStream(id.toString().getBytes(StandardCharsets.UTF_8));
                    }else in=getAssets().open("coach"+p);
                    Map<String,String> headers=new java.util.HashMap<>();
                    headers.put("Cache-Control","no-store");
                    headers.put("Content-Security-Policy","default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-src 'none'");
                    return new android.webkit.WebResourceResponse(mime,"UTF-8",200,"OK",headers,in);
                }catch(Exception e){return new android.webkit.WebResourceResponse("text/plain","UTF-8",404,"Not found",null,null);}
            }
            @Override public void onPageFinished(android.webkit.WebView v,String url){
                if(v!=coachView||!(APP_ORIGIN+"/index.html").equals(url))return;
                final android.webkit.WebMessagePort[] ports=w.createWebMessageChannel();
                if(exportChannel!=null)exportChannel.close();
                coachPageBusy=true;
                exportChannel=ports[0];
                ports[0].setWebMessageCallback(new android.webkit.WebMessagePort.WebMessageCallback(){
                    @Override public void onMessage(android.webkit.WebMessagePort p,android.webkit.WebMessage msg){
                        if(w!=coachView||p!=exportChannel||!ref.equals(sessionRef))return;
                        try{
                            JSONObject x=new JSONObject(msg.getData());String kind=x.getString("kind");
                            if(kind.equals("analysis-draft")){
                                if(!coachInFront||coachGuest||guest||!owner.equals(account)||isDestroyed()||
                                    coachInBackground||coachChecking||recheckAccount||busy||picking!=null||exporting!=null||
                                    coachCenterTab!=null||!(APP_ORIGIN+"/index.html").equals(w.getUrl()))return;
                                Object raw=x.opt("text");
                                if(x.length()!=2||!(raw instanceof String)||!coachReviewText((String)raw))return;
                                coachInFront=false;
                                coachChat((String)raw);
                                return;
                            }
                            if(kind.equals("activity")){
                                coachPageBusy=!Boolean.FALSE.equals(x.opt("busy"));
                                return;
                            }
                            if(kind.equals("library")){
                                if(coachInFront||x.optString("path").equals("session"))coachLibrary(w,p,ref,x);
                                return;
                            }
                            if(!coachInFront||exporting!=null||(!kind.equals("hands")&&!kind.equals("training")))return;
                            exporting=x.getString("text").getBytes(StandardCharsets.UTF_8);
                            startActivityForResult(new android.content.Intent(android.content.Intent.ACTION_CREATE_DOCUMENT)
                              .setType("application/json").addCategory(android.content.Intent.CATEGORY_OPENABLE)
                              .putExtra(android.content.Intent.EXTRA_TITLE,"holdem-"+kind+".json"),7102);
                        }catch(Exception e){exporting=null;feedback.setText("无法打开系统文件选择器");}
                    }
                });
                w.postWebMessage(new android.webkit.WebMessage("export",new android.webkit.WebMessagePort[]{ports[1]}),android.net.Uri.parse(APP_ORIGIN));
            }
        });
        w.loadUrl(APP_ORIGIN+"/index.html");
    }
    private boolean coachResult(int code,int result,android.content.Intent data){
        android.net.Uri uri=result==RESULT_OK&&data!=null?data.getData():null;
        if(uri!=null&&!"content".equals(uri.getScheme()))uri=null;
        if(code==7101){
            if(picking!=null)picking.onReceiveValue(uri==null?null:new android.net.Uri[]{uri});picking=null;return true;
        }
        if(code==7102){
            try{if(uri!=null&&exporting!=null)try(OutputStream os=getContentResolver().openOutputStream(uri,"wt")){
               os.write(exporting);feedback.setText("已导出至所选文件");
            }}catch(Exception e){feedback.setText("导出失败，请检查文件权限");}
            finally{exporting=null;}return true;
        }
        return false;
    }

    private LinearLayout coachChoicePanel,coachChoiceRoot;
    private Button coachChoiceRefresh;
    private int coachChoiceEpoch;
    private void coachSuspendChoices(){
        coachChoiceEpoch++;
        if(coachChoiceRefresh!=null){coachChoiceRefresh.setEnabled(true);coachChoiceRefresh=null;}
        if(coachChoicePanel!=null){
            if(coachCenterTab!=null)coachCloseChat();
            coachChoicePanel.removeAllViews();
            coachChoicePanel=null;
        }
    }
    private void coachPreferences(){
        coachSuspendChoices();coachChoiceRoot=null;
        if(busy||account==null&&!coachGuest)return;
        coachCloseChat();
        coachInFront=false;
        layout();
        root.setBackgroundColor(Color.WHITE);
        content.setPadding(dp(20),dp(4),dp(20),dp(18));
        final LinearLayout current=root;
        LinearLayout header=new LinearLayout(this);
        header.setGravity(Gravity.CENTER_VERTICAL);
        header.setPadding(dp(15),0,dp(15),0);
        header.addView(coachIcon("打开导航","menu",()->new android.app.AlertDialog.Builder(this)
            .setTitle("应用导航").setItems(new String[]{"主页","牌局库","玄钧AI新","设置"},
                (d,i)->coachTab(new String[]{"主页","牌局库","玄钧AI新","设置"}[i])).show()),new LinearLayout.LayoutParams(dp(46),dp(46)));
        TextView title=label("设置",17,true);title.setGravity(Gravity.CENTER);
        header.addView(title,new LinearLayout.LayoutParams(0,-2,1));
        header.addView(new android.view.View(this),new LinearLayout.LayoutParams(dp(46),dp(46)));
        root.addView(header,0,new LinearLayout.LayoutParams(-1,dp(65)));
        if(coachGuest){
            content.addView(label("本机试用 · 未登录",15,true));
        }else if(account!=null){
            LinearLayout profile=column();
            android.graphics.drawable.GradientDrawable card=rounded(0xfff4f8ff,14);
            card.setStroke(dp(1),0xffdce7f7);
            profile.setBackground(card);
            profile.setPadding(dp(14),dp(12),dp(14),dp(6));
            TextView signedIn=label("已登录",15,true);
            signedIn.setTextColor(0xff174fae);
            profile.addView(signedIn);
            TextView address=label(coachAccountEmail.isEmpty()?"账号 ID  "+account:"账号  "+coachAccountEmail,14,false);
            address.setPadding(0,dp(4),0,dp(6));
            profile.addView(address);
            profile.addView(workspaceAction("昵称设置",false,this::coachNickname),new LinearLayout.LayoutParams(-1,dp(44)));
            LinearLayout.LayoutParams profileSize=new LinearLayout.LayoutParams(-1,-2);
            profileSize.bottomMargin=dp(12);
            content.addView(profile,profileSize);
        }
        coachCommon().coachPreferences(content,route->{
            if(current!=root||busy||coachInBackground||coachChecking)return;
            switch(route){
            case "wallet":coachWallet(false);break;
            case "share":coachEco();break;
            case "feedback":coachEco(5);break;
            case "models":coachChoices("chat");break;
            case "backup":coachChoices("backup");break;
            case "account":if(!coachGuest){coachNickname();break;}
            case "coach":case "updates":
                coachOpen();
                coachView.evaluateJavascript("document.querySelector('[data-service=settings]')?.dispatchEvent(new CustomEvent('coach-section',{detail:'"+route+"'}))",null);break;
            case "language":feedback.setText("账号界面语言跟随系统。牌局与复盘暂仅提供简体中文。");break;
            case "appearance":feedback.setText("当前使用玄钧蓝白主题。暂未接入个性化服务。");break;
            case "sign-out":coachRoute("logout");break;
            }
        });
        LinearLayout nav=coachNavBar();
        for(String key:new String[]{"主页","牌局库","玄钧AI新","设置"}){
            Button item=workspaceAction(key,false,()->{if(!"设置".equals(key)||coachChoiceRoot==root)coachTab(key);});
            item.setSelected("设置".equals(key));
            nav.addView(coachNav(key,item),new LinearLayout.LayoutParams(0,dp(54),1));
        }
        root.addView(nav);
    }
    private void coachNickname(){
        if(busy||account==null||coachGuest)return;
        final String owner=account, ref=sessionRef;
        layout();
        root.setBackgroundColor(Color.WHITE);
        content.setPadding(dp(20),dp(12),dp(20),dp(18));
        final LinearLayout page=root;
        content.addView(workspaceAction("返回设置",false,this::coachPreferences));
        content.addView(label("昵称设置",22,true));
        TextView status=label("正在读取当前昵称…",14,false);
        content.addView(status);
        EditText input=field("请输入昵称",InputType.TYPE_CLASS_TEXT);
        input.setContentDescription("昵称");
        input.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(24)});
        input.setEnabled(false);
        content.addView(input,new LinearLayout.LayoutParams(-1,dp(50)));
        final String[] previous={null};
        Button save=workspaceAction("保存昵称",true,()->{
            if(page!=root||previous[0]==null||!owner.equals(account)||!java.util.Objects.equals(ref,sessionRef))return;
            final String value=input.getText().toString().trim(), last=previous[0];
            if(value.equals(last)){status.setText("昵称未修改。");return;}
            request(()->http("nickname",new JSONObject().put("previous",last).put("nickname",value)),updated->{
                if(page!=root||!owner.equals(account)||!java.util.Objects.equals(ref,sessionRef))return;
                if(!updated.has("nickname")){status.setText("未取得保存确认，请返回设置后重试。");return;}
                previous[0]=updated.optString("nickname","");
                input.setText(previous[0]);
                status.setText("昵称已保存。");
            },"昵称未保存，请返回设置重新读取后再试。");
        });
        save.setEnabled(false);
        content.addView(save);
        request(()->{
            JSONObject profile=http("me",null);
            if(!owner.equals(profile.optString("user_id")))throw new SecurityException();
            return profile;
        },profile->{
            if(page!=root||!owner.equals(account)||!java.util.Objects.equals(ref,sessionRef))return;
            previous[0]=profile.optString("nickname","");
            input.setText(previous[0]);input.setEnabled(true);save.setEnabled(true);
            status.setText(previous[0].isEmpty()?"尚未设置昵称。":"当前昵称");
        },"暂时无法读取昵称，请返回设置后重试。");
    }
    private WorkspacePages coachCommon(){
        return new WorkspacePages(this,new AccountHost(),new WorkspaceState());
    }
    private LinearLayout coachNavBar(){
        LinearLayout bar=new LinearLayout(this);
        bar.setBaselineAligned(false);
        android.graphics.drawable.LayerDrawable background=new android.graphics.drawable.LayerDrawable(
            new android.graphics.drawable.Drawable[]{rounded(Color.WHITE,0),rounded(0xffe4ebf5,0)});
        background.setLayerSize(1,-1,dp(1));
        background.setLayerGravity(1,Gravity.TOP|Gravity.FILL_HORIZONTAL);
        bar.setBackground(background);
        bar.setPadding(0,dp(4),0,dp(5));
        return bar;
    }
    private Button coachNav(String text,Button b){
        // Keep the navigation bar flat across selected, pressed and idle states.
        b.setStateListAnimator(null);
        b.setElevation(0);
        b.setTranslationZ(0);
        final boolean selected=b.isSelected();
        final int color=selected?0xff1658c9:0xff536886;
        b.setTextColor(color);
        b.setTypeface(Typeface.DEFAULT,Typeface.BOLD);
        if(!"玄钧AI新".equals(text)){
            if(b.getCompoundDrawables()[1]==null){
                b.setSingleLine(true);b.setTextSize(13);b.setPadding(0,dp(2),0,dp(2));
                android.graphics.drawable.Drawable icon=coachIcon(text,text,()->{}).getDrawable();
                icon.setTint(color);
                {
                    android.graphics.drawable.LayerDrawable selectedIcon=new android.graphics.drawable.LayerDrawable(
                        new android.graphics.drawable.Drawable[]{rounded(selected?0xffe9f1ff:Color.TRANSPARENT,18),icon});
                    selectedIcon.setLayerSize(1,dp(23),dp(23));
                    selectedIcon.setLayerGravity(1,Gravity.CENTER);
                    selectedIcon.setBounds(0,0,dp(48),dp(28));
                    b.setPadding(0,0,0,0);
                    b.setCompoundDrawables(null,selectedIcon,null,null);
                }
            }
            return b;
        }
        b.setContentDescription(text);b.setTextSize(0);
        android.graphics.drawable.Drawable mark=getDrawable(R.drawable.xuanjun);
        android.graphics.drawable.Drawable symbol=coachIcon(text,text,()->{}).getDrawable();
        symbol.setTint(color);
        android.graphics.drawable.LayerDrawable glyph=new android.graphics.drawable.LayerDrawable(
            new android.graphics.drawable.Drawable[]{rounded(selected?0xffe9f1ff:Color.TRANSPARENT,18),symbol});
        glyph.setLayerSize(1,dp(23),dp(23));
        glyph.setLayerGravity(1,Gravity.CENTER);
        android.graphics.drawable.LayerDrawable lockup=new android.graphics.drawable.LayerDrawable(
            new android.graphics.drawable.Drawable[]{rounded(Color.TRANSPARENT,0),glyph,mark});
        lockup.setLayerSize(1,dp(48),dp(28));
        lockup.setLayerGravity(1,Gravity.CENTER_HORIZONTAL|Gravity.TOP);
        lockup.setLayerInset(1,0,dp(3),0,0);
        lockup.setLayerSize(2,dp(50),dp(25));
        lockup.setLayerGravity(2,Gravity.CENTER_HORIZONTAL|Gravity.BOTTOM);
        lockup.setLayerInset(2,0,0,0,dp(2));
        b.setCompoundDrawables(null,null,null,null);
        b.setBackground(lockup);
        b.setGravity(Gravity.CENTER);b.setPadding(0,0,0,0);
        return b;
    }
