    private Boolean enterpriseNavigation;
    private CompanyThread recentCompanyChat;
    private View workspaceNavigationControl;
    private Runnable refreshWorkspaceDock;
    private boolean retainsWorkspaceOnAreaSwitch(){
        return Arrays.asList("projects","project","history","chat","company-chat").contains(page);
    }
    private boolean enterpriseDrawer(){
        if(retainsWorkspaceOnAreaSwitch()&&enterpriseNavigation!=null)return enterpriseNavigation;
        return active("company")||active("company-chat")||meetingPage(page);
    }
    private String navigationLabel(){return enterpriseDrawer()?"打开企业导航":"打开导航";}
    private String companyDrawerRoute="company-select";
    private boolean drawerRouteSelected(String route){
        if(active("company"))return companyDrawerRoute.equals(route);
        if("projects".equals(route)&&active("project"))return true;
        if(enterpriseDrawer()&&"company-chat-entry".equals(route))return active("company-chat");
        return active(route);
    }
    private void switchWorkspaceNavigation(boolean enterprise){
        enterpriseNavigation=enterprise;
        if(enterprise){
            UnifiedMembership selected=host.selectedCompany();
            if(selected!=null)host.rememberCompany(selected.org);
            else if(host.previousCompany()==null)host.rememberCompany("");
        }else host.rememberCompany(null);
        if(workspaceNavigationControl!=null)
            host.uiLanguage().description(workspaceNavigationControl,navigationLabel());
        if(refreshWorkspaceDock!=null)refreshWorkspaceDock.run();
        drawer();
    }
    private void addWorkspaceNavigationSwitch(LinearLayout panel){
        if(!retainsWorkspaceOnAreaSwitch())return;
        LinearLayout choices=line();
        boolean current=enterpriseDrawer();
        TextView personal=button("通用",!current,()->{if(enterpriseDrawer())switchWorkspaceNavigation(false);});
        TextView company=button("企业",current,()->{if(!enterpriseDrawer())switchWorkspaceNavigation(true);});
        personal.setSelected(!current);company.setSelected(current);
        host.uiLanguage().text(personal,"通用");host.uiLanguage().description(personal,"通用");
        host.uiLanguage().text(company,"企业");host.uiLanguage().description(company,"企业");
        choices.addView(personal,weight(dp(44)));
        choices.addView(company,weight(dp(44)));
        panel.addView(choices,lp(-1,dp(44),0));
    }
    private int selectedWorkspaceDock(){
        if(("project".equals(page)||"projects".equals(page))&&Boolean.TRUE.equals(enterpriseNavigation))return 1;
        return Arrays.asList("settings","account","language","backup","appearance","theme","nav-settings","updates").contains(page)?4:
                "company".equals(page)?1:"messages".equals(page)?3:
                Arrays.asList("chat","company-chat","meeting","meeting-invite","history","chat-invite").contains(page)?2:0;
    }
    private void openWorkspaceArea(String key){
        if(host.frozen())return;
        offsets.remove(key);
        if(active(key)){
            scroll.scrollTo(0,0);
            if("company".equals(key)){
                refreshCompanyAuthorization();
            }else if("home".equals(key)&&invitationBadge!=null){
                invitationBadge.read();
            }
            return;
        }
        // The dock switches root pages. The drawer switch alone changes menus in place.
        visits.reset();
        navigate(key,false);
    }
    private void resumeCompanyChat(){
        UnifiedMembership selected=host.selectedCompany();
        CompanyThread last=recentCompanyChat;
        if(last!=null&&companyThreads.contains(last)&&last.belongs(host.personalAccount(),selected))
            choosePrivate(last,last.employee);
        else choosePrivate(null);
    }
    private void dock(){
        String[] labels={"通用","企业","玄钧AI新","消息","设置"};
        String[] paths={"home","company","chat","messages","settings"};
        int[] icons={0xf3fb,0xf1dd,0xf24a,0xf261,0xf3e5};
        int selected=selectedWorkspaceDock();
        java.util.ArrayList<Runnable> updateSelection=new java.util.ArrayList<>();
        FrameLayout bar=new FrameLayout(a);bar.setBackgroundColor(0xfff3f7ff);bar.setClipChildren(false);
        LinearLayout nav=line();nav.setClipChildren(false);nav.setBackground(bg(WHITE,20,0xffd8e7ff));
        FrameLayout.LayoutParams bounds=new FrameLayout.LayoutParams(-1,dp(68));
        bounds.setMargins(dp(10),dp(17),dp(10),dp(9));bar.addView(nav,bounds);
        for(int i=0;i<paths.length;i++){
            final String key=paths[i];
            int color=selected==i?0xff0757ce:0xff4e6483;
            LinearLayout slot=col();slot.setGravity(Gravity.CENTER);slot.setClipChildren(false);
            TextView graphic=icon(icons[i],i==2?24:19,i==2?WHITE:color);
            if(i==2){
                graphic.setBackground(bg(0xff236be9,25,0xffedf5ff));graphic.setTranslationY(-dp(11));
                graphic.setElevation(dp(3));slot.addView(graphic,lp(dp(46),dp(46),0));
            }else slot.addView(graphic,lp(-2,dp(23),0));
            TextView label=text(labels[i],12,color,i==selected);label.setSingleLine();label.setGravity(Gravity.CENTER);
            if(i==2)label.setTranslationY(-dp(6));
            else host.uiLanguage().text(label,labels[i]);
            slot.addView(label,lp(-1,dp(19),0));slot.setSelected(i==selected);
            final int index=i;
            updateSelection.add(()->{
                boolean active=index==selectedWorkspaceDock();
                int tint=active?0xff0757ce:0xff4e6483;
                slot.setSelected(active);
                label.setTextColor(tint);
                label.getPaint().setFakeBoldText(active);
                label.invalidate();
                if(index!=2)graphic.setTextColor(tint);
            });
            tap(slot,labels[i],()->{
                if("home".equals(key)||"company".equals(key)){
                    openWorkspaceArea(key);
                    return;
                }
                if("chat".equals(key)){
                    if(active("chat")||active("company-chat")){
                        if(enterpriseNavigation!=null){
                            enterpriseNavigation=null;
                            UnifiedMembership member=active("company-chat")?host.selectedCompany():null;
                            host.rememberCompany(member==null?null:member.org);
                            if(workspaceNavigationControl!=null)
                                host.uiLanguage().description(workspaceNavigationControl,navigationLabel());
                            refreshWorkspaceDock.run();
                        }
                        return;
                    }
                    if(active("company")){
                        if(host.selectedCompany()!=null){
                            resumeCompanyChat();
                        }else{
                            enterpriseNavigation=null;
                            host.rememberCompany(null);
                            show("chat");
                        }
                        return;
                    }
                }
                if(!active(key))show(key);
            });
            if(i!=2)host.uiLanguage().description(slot,labels[i]);
            nav.addView(slot,weight(-1));
        }
        refreshWorkspaceDock=()->{for(Runnable update:updateSelection)update.run();};
        root.addView(bar,lp(-1,dp(94),0));
        if(active("chat")||active("company-chat")){
            // On small screens leave room for the editor and send button while the IME is visible.
            root.setOnApplyWindowInsetsListener((view,insets)->{
                int bottom=insets.getSystemWindowInsetBottom();
                boolean keyboard=android.os.Build.VERSION.SDK_INT>=30?
                    insets.isVisible(android.view.WindowInsets.Type.ime()):bottom>dp(100);
                boolean cramped=keyboard&&(a.getResources().getDisplayMetrics().heightPixels-bottom)<dp(480);
                int height=dp(cramped?80:94);
                if(bar.getLayoutParams().height!=height){
                    bounds.topMargin=dp(cramped?12:17);bounds.bottomMargin=dp(cramped?0:9);
                    nav.setLayoutParams(bounds);bar.setLayoutParams(lp(-1,height,0));
                }
                view.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),
                    insets.getSystemWindowInsetRight(),bottom);
                return insets;
            });
        }
        a.setContentView(root);root.requestApplyInsets();
        restoreAppPalette();
        ScrollView target=scroll;int y=offsets.containsKey(page)?offsets.get(page):0;
        target.post(()->target.scrollTo(0,y));
    }

    boolean restoreCompany(){return host.previousCompany()!=null;}
    private String startupPageKey(){
        String account=host.personalAccount();
        if(account==null||account.isEmpty())return null;
        return java.util.UUID.nameUUIDFromBytes(account.getBytes(java.nio.charset.StandardCharsets.UTF_8)).toString();
    }
    private android.content.SharedPreferences startupPreferences(){
        return a.getSharedPreferences("u1-local-home",android.content.Context.MODE_PRIVATE);
    }
    String startupPage(){
        if(restoreCompany())return "company";
        String key=startupPageKey();
        String saved=key==null?"chat":startupPreferences().getString(key,"chat");
        return "home".equals(saved)||"projects".equals(saved)?saved:"chat";
    }
    private static final String[] APP_COLORS={"original","light-gray","light-green","light-purple"};
    private static final String[] APP_COLOR_LABELS={"玄钧蓝白","浅灰","浅绿","浅紫","跟随系统"};
    private static final int[] APP_SURFACES={Color.TRANSPARENT,0xfff5f6f8,0xffeef8ef,0xfff4effa};
    private String paletteOwner;
    private int paletteIndex;
    private int paletteRequest;
    private android.content.SharedPreferences appPalettes(){
        return a.getSharedPreferences("u1-local-app-color",android.content.Context.MODE_PRIVATE);
    }
    private int savedAppPalette(String owner){
        return owner==null?0:Math.max(0,Arrays.asList(APP_COLORS).indexOf(appPalettes().getString(owner,"original")));
    }
    private void restoreAppPalette(){
        String owner=startupPageKey();
        if(owner==null)return;
        if(!owner.equals(paletteOwner)){
            paletteOwner=owner;
            paletteIndex=0;
            int saved=savedAppPalette(owner);
            int request=++paletteRequest;
            if(saved!=0)host.readAppColors(colors->{
                if(request!=paletteRequest||!owner.equals(startupPageKey()))return;
                if(colors.contains(APP_COLORS[saved])){
                    paletteIndex=saved;
                    scroll.setBackgroundColor(APP_SURFACES[saved]);
                }else appPalettes().edit().remove(owner).apply();
            },()->{if(request==paletteRequest)paletteOwner=null;});
        }
        if(paletteIndex!=0)scroll.setBackgroundColor(APP_SURFACES[paletteIndex]);
    }
    private static String appearancePrice(int count){
        return dualPriceFromFen(990L*count);
    }
    private static String dualPriceFromFen(long fen){
        java.math.BigDecimal yuan=java.math.BigDecimal.valueOf(fen,2);
        java.math.BigDecimal usdt=yuan.divide(new java.math.BigDecimal("6.75"),2,java.math.RoundingMode.HALF_UP);
        return "\u2066¥"+yuan.toPlainString()+" ≈ "+usdt.toPlainString()+" USDT\u2069";
    }
    private void appearanceCharge(LinearLayout parent,String kind,List<String> targets){
        TextView price=text("",15,BLUE,true);
        if(targets.isEmpty())host.uiLanguage().rawText(price,appearancePrice(1));
        else host.uiLanguage().text(price,"合计 {0}",appearancePrice(targets.size()));
        parent.addView(price,lp(-1,-2,10));
        TextView note=text("",13,0xff536986,false);
        host.uiLanguage().text(note,"仅供参考，暂未开通收银。");
        parent.addView(note,lp(-1,-2,6));
        final List<String> selection=new ArrayList<>(targets);
        TextView verify=button("核对报价",true,()->{});
        host.uiLanguage().text(verify,"核对报价");
        host.uiLanguage().description(verify,"核对报价");
        verify.setOnClickListener(v->{
            if(!verify.isAttachedToWindow()||!verify.isEnabled()||host.frozen())return;
            verify.setEnabled(false);
            host.uiLanguage().text(note,"正在核对报价…");
            host.appearanceQuote(kind,selection,ok->{
                if(!verify.isAttachedToWindow())return;
                verify.setEnabled(true);
                host.uiLanguage().text(note,ok?"人民币报价已核对，USDT 仅供参考。暂未开通收银。":"暂未取得报价，显示的是参考价。");
            });
        });
        parent.addView(verify,lp(-1,-2,8));
    }
    private void interfaceLanguage(){
        com.xuanjun.mobile.UiLanguage language=host.uiLanguage();
        LinearLayout settings=card(null);
        TextView choice=selector("界面语言",false,language.languageNames(),name->{});
        language.rawText(choice,language.languageName());
        choice.setPaddingRelative(dp(15),0,dp(2),dp(2));
        fieldView(settings,"界面语言",choice);
        TextView apply=button("保存语言",true,()->{
            if(host.frozen())return;
            language.selectLanguage(a,choice.getText().toString());
            back();
        });
        apply.setBackground(bg(0xff175bbf,10,0));
        apply.setPadding(dp(14),0,dp(14),dp(2));
        settings.addView(apply,lp(-2,dp(45),12));
    }
    private TextView uiLabel(String key,int size,int color,boolean bold){
        TextView view=text(key,size,color,bold);
        host.uiLanguage().text(view,key);
        return view;
    }
    private void personalAppearance(){
        main.addView(uiLabel("首页入口仅在本机生效。配色可预览，应用前核对当前账号权益。",14,0xff536986,false),lp(-1,-2,4));
        link("App 配色","theme");
        link("首页入口","nav-settings");
        row(host.uiLanguage().copy("App 图标"),appearancePrice(1),this::chooseAppIcon);
        row(host.uiLanguage().copy("隐藏侧栏入口"),appearancePrice(1),this::navigationAppearance);
    }
    private void navigationAppearance(){
        LinearLayout body=col();
        String[] names={"我的应用","任务调度中心","任务协作","经营助手","SaaS 超市"};
        String[] keys={"applications","dispatch","collaboration","business","market"};
        List<String> picked=new ArrayList<>();
        LinearLayout charges=col();
        for(int i=0;i<keys.length;i++){
            final String key=keys[i],label=names[i];
            CheckBox check=checkOption(label,false,on->{
                if(on)picked.add(key);else picked.remove(key);
                charges.removeAllViews();
                if(!picked.isEmpty())appearanceCharge(charges,"hide-navigation",picked);
            });
            check.setMinHeight(dp(44));
            host.uiLanguage().text(check,()->host.uiLanguage().copy(label)+"  "+appearancePrice(1));
            body.addView(check,lp(-1,-2,0));
        }
        body.addView(charges,lp(-1,-2,5));
        dialog(host.uiLanguage().copy("隐藏侧栏入口"),body);
    }
    private String iconPickerOwner;
    private boolean iconReturned;
    private android.net.Uri iconSource;
    private void clearIconPicker(){
        iconPickerOwner=null;iconReturned=false;iconSource=null;
    }
    private void chooseAppIcon(){
        if(pickerOpen()||host.frozen()||!active("appearance"))return;
        iconPickerOwner=startupPageKey();
        if(iconPickerOwner==null)return;
        android.content.Intent pick=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT);
        pick.addCategory(android.content.Intent.CATEGORY_OPENABLE).setType("image/png");
        pick.putExtra(android.content.Intent.EXTRA_LOCAL_ONLY,true);
        try{a.startActivityForResult(pick,2463);}
        catch(android.content.ActivityNotFoundException|SecurityException error){
            clearIconPicker();
            Toast.makeText(a,host.uiLanguage().copy("无法打开本机文件选择器。"),Toast.LENGTH_LONG).show();
        }
    }
    void iconPickerResult(android.content.Intent data){
        if(iconPickerOwner==null)return;
        iconSource=data==null?null:data.getData();
        iconReturned=true;finishPicker();
    }
    private void finishAppIcon(){
        final String owner=iconPickerOwner;
        final android.net.Uri uri=iconSource;
        final View frame=root;
        clearIconPicker();
        if(uri==null||!active("appearance")||!owner.equals(startupPageKey()))return;
        final java.util.function.BooleanSupplier current=host.currentChat();
        new Thread(()->{
            android.graphics.Bitmap icon=null;
            try{
                if(!"content".equals(uri.getScheme())||!current.getAsBoolean())return;
                try(java.io.InputStream stream=a.getContentResolver().openInputStream(uri)){
                    if(stream==null)throw new java.io.IOException();
                    byte[] data=new byte[128*1024+1];
                    int used=0;
                    while(used<data.length){
                        int n=stream.read(data,used,data.length-used);
                        if(n<=0)break;
                        used+=n;
                    }
                    if(used==data.length)throw new java.io.IOException();
                    android.graphics.BitmapFactory.Options options=new android.graphics.BitmapFactory.Options();
                    options.inJustDecodeBounds=true;
                    android.graphics.BitmapFactory.decodeByteArray(data,0,used,options);
                    if("image/png".equals(options.outMimeType)&&options.outWidth>0&&options.outWidth<=256&&
                       options.outHeight>0&&options.outHeight<=256)
                        icon=android.graphics.BitmapFactory.decodeByteArray(data,0,used);
                }
            }catch(java.io.IOException|RuntimeException ignored){}
            final android.graphics.Bitmap selected=icon;
            a.runOnUiThread(()->{
                if(root!=frame||!active("appearance")||!current.getAsBoolean()||overlayShowing()||
                        !owner.equals(startupPageKey()))return;
                LinearLayout body=col();
                if(selected==null){
                    body.addView(text("PNG · ≤ 256 × 256 · ≤ 128 KiB",14,INK,false));
                    body.addView(button(host.uiLanguage().copy("重新选择"),false,()->{overlay.dismiss();chooseAppIcon();}),lp(-1,-2,8));
                }else{
                    ImageView picture=new ImageView(a);
                    picture.setImageBitmap(selected);
                    picture.setScaleType(ImageView.ScaleType.FIT_CENTER);
                    body.addView(picture,lp(-1,dp(92),0));
                    body.addView(text(host.uiLanguage().copy("仅在本机预览，未上传或更换图标。"),13,INK,false),lp(-1,-2,6));
                    appearanceCharge(body,"app-icon",Collections.emptyList());
                }
                dialog(host.uiLanguage().copy("App 图标"),body);
            });
        },"U1-icon-preview").start();
    }
    private void colorPurchase(LinearLayout settings,TextView choice,String owner){
        TextView price=text("",15,BLUE,true);
        host.uiLanguage().rawText(price,appearancePrice(1));
        settings.addView(price,lp(-1,-2,10));
        TextView note=text("",13,0xff536986,false);
        String key="pending-color:"+owner;
        String pending=appPalettes().getString(key,"");
        TextView buy=button(pending.isEmpty()?"购买":"查询原订单",true,()->{});
        settings.addView(buy,lp(-1,dp(45),8));
        settings.addView(note,lp(-1,-2,6));
        java.util.function.BooleanSupplier current=()->owner!=null&&owner.equals(startupPageKey())&&
            buy.isAttachedToWindow()&&active("theme")&&!host.frozen();
        buy.setOnClickListener(v->{
            if(!buy.isEnabled()||!current.getAsBoolean())return;
            String last=appPalettes().getString(key,"");
            String[] prior=last.split(":",-1);
            boolean check=!last.isEmpty();
            if(check&&prior.length!=3){note.setText("请先核对钱包中的原订单。");return;}
            int index=check?Arrays.asList(APP_COLORS).indexOf(prior[0]):
                Arrays.asList(APP_COLOR_LABELS).indexOf(choice.getText().toString());
            if(index<=0||index>=APP_COLORS.length){note.setText("默认配色免费，请选择其他配色购买。");return;}
            String color=APP_COLORS[index];
            buy.setEnabled(false);
            note.setText(check?"正在查询原订单…":"正在核对报价…");
            Runnable loadOrder=()->host.appColorOrder(color,check?prior[1]:null,check?prior[2]:null,false,order->{
                if(!current.getAsBoolean())return;
                buy.setEnabled(true);
                if(order==null){
                    note.setText(check?"支付结果待核，请查询原订单。":"暂未取得有效报价，未付款。");return;
                }
                if(check){
                    if(!last.equals(appPalettes().getString(key,"")))return;
                    if("PAID".equals(order.opt("state"))){
                        appPalettes().edit().remove(key).apply();
                        applyPurchasedColor(owner,index,note,buy,choice);
                    }else note.setText("原订单尚未确认支付，请稍后再查。");
                    return;
                }
                if(!APP_COLOR_LABELS[index].equals(choice.getText().toString())){
                    note.setText("配色已变更，请重新核对。");return;
                }
                if(!"QUOTED".equals(order.opt("state"))){note.setText("请在预览中恢复已购配色。");return;}
                long balance=order.optLong("storedFen",-1);
                if(balance<990){note.setText(balance<0?"暂未取得储值余额。":"储值余额不足，请先到钱包充值。");return;}
                String ref=order.optString("reference"),version=order.optString("version");
                note.setText("使用人民币储值余额支付，USDT 仅为折算价。");
                new android.app.AlertDialog.Builder(a).setTitle("确认购买")
                    .setMessage("App 配色 · "+APP_COLOR_LABELS[index]+"\n储值余额支付 ¥9.90")
                    .setNegativeButton("取消",null)
                    .setPositiveButton("确认支付 ¥9.90",(d,which)->{
                        if(!current.getAsBoolean()||!buy.isEnabled()||appPalettes().contains(key)||
                           !APP_COLOR_LABELS[index].equals(choice.getText().toString()))return;
                        String saved=color+":"+ref+":"+version;
                        if(!appPalettes().edit().putString(key,saved).commit()){
                            note.setText("无法保存订单号，未付款。");return;
                        }
                        buy.setEnabled(false);
                        buy.setText("查询原订单");buy.setContentDescription(buy.getText());
                        note.setText("正在支付…");
                        host.appColorOrder(color,ref,version,true,receipt->{
                            if(!current.getAsBoolean()||!saved.equals(appPalettes().getString(key,"")))return;
                            buy.setEnabled(true);
                            if(receipt==null||!"PAID".equals(receipt.opt("state"))){
                                note.setText("支付结果待核，请查询原订单。");return;
                            }
                            appPalettes().edit().remove(key).apply();
                            applyPurchasedColor(owner,index,note,buy,choice);
                        });
                    }).show();
            });
            if(check){loadOrder.run();return;}
            host.readAppColors(colors->{
                if(!current.getAsBoolean())return;
                if(!APP_COLOR_LABELS[index].equals(choice.getText().toString())){
                    buy.setEnabled(true);note.setText("配色已变更，请重新核对。");return;
                }
                if(colors.contains(color)){
                    buy.setEnabled(true);note.setText("已购此配色，可在预览中免费恢复。");return;
                }
                loadOrder.run();
            },()->{
                if(!current.getAsBoolean())return;
                buy.setEnabled(true);note.setText("暂未能核对已购配色，未付款。");
            });
        });
    }
    private void applyPurchasedColor(String owner,int index,TextView note,TextView buy,TextView choice){
        ++paletteRequest;
        appPalettes().edit().putString(owner,APP_COLORS[index]).apply();
        paletteOwner=owner;paletteIndex=index;
        scroll.setBackgroundColor(APP_SURFACES[index]);
        choice.setText(APP_COLOR_LABELS[index]);
        buy.setText("购买");buy.setContentDescription(buy.getText());
        note.setText("已购买并应用"+APP_COLOR_LABELS[index]+"配色。");
    }
    private void personalPalette(){
        host.uiLanguage().text(heading,"App 配色");
        LinearLayout settings=card(null);
        final String owner=startupPageKey();
        TextView choice=selector("配色",false,APP_COLOR_LABELS,name->{});
        choice.setText(APP_COLOR_LABELS[savedAppPalette(owner)]);
        fieldView(settings,"配色",choice);
        settings.addView(text(host.uiLanguage().copy("新配色"),14,INK,true),lp(-1,-2,10));
        colorPurchase(settings,choice,owner);
        settings.addView(button("预览配色",false,()->{
            int picked=Arrays.asList(APP_COLOR_LABELS).indexOf(choice.getText().toString());
            if(picked<0)return;
            final int index=picked==APP_COLORS.length?0:picked;
            LinearLayout sample=col();
            sample.setBackgroundColor(APP_SURFACES[index]);
            sample.setPadding(dp(10),dp(10),dp(10),dp(10));
            sample.addView(text(picked==APP_COLORS.length?"跟随系统字体与显示，保留玄钧蓝白配色。":
                APP_COLOR_LABELS[index],14,INK,false));
            sample.addView(text("白色内容区",15,INK,true),lp(-1,dp(40),8));
            TextView accent=text("品牌蓝主操作",14,WHITE,true);
            accent.setGravity(Gravity.CENTER);
            accent.setBackground(bg(0xff175bbf,10,0));
            sample.addView(accent,lp(-1,dp(44),4));
            TextView status=text("仅在这台手机恢复已购配色。",13,INK,false);
            sample.addView(status,lp(-1,-2,8));
            TextView apply=button(index==0?"恢复默认配色":"恢复已购配色",true,()->{});
            sample.addView(apply,lp(-1,dp(44),8));
            dialog("配色预览",sample);
            Dialog window=overlay;
            if(owner==null){apply.setEnabled(false);status.setText("请登录后恢复本机配色。");return;}
            java.util.function.BooleanSupplier current=()->overlay==window&&window.isShowing()&&
                active("theme")&&owner.equals(startupPageKey());
            Runnable save=()->{
                if(!current.getAsBoolean())return;
                appPalettes().edit().putString(owner,APP_COLORS[index]).apply();
                paletteOwner=owner;
                paletteIndex=index;
                scroll.setBackgroundColor(APP_SURFACES[index]);
                window.dismiss();
            };
            apply.setOnClickListener(view->{
                if(!current.getAsBoolean()||host.frozen())return;
                if(index==0){++paletteRequest;save.run();return;}
                int request=paletteRequest;
                apply.setEnabled(false);
                status.setText("正在核对本账号已购配色…");
                host.readAppColors(colors->{
                    if(request!=paletteRequest||!current.getAsBoolean())return;
                    if(colors.contains(APP_COLORS[index]))save.run();
                    else status.setText("本账号未购买此 App 配色，仅供预览。");
                },()->{
                    if(request!=paletteRequest||!current.getAsBoolean())return;
                    status.setText("暂未能核对已购配色，请重试。");
                    apply.setEnabled(true);
                });
            });
        }),lp(-1,dp(45),8));
    }
    private void personalStartupSettings(){
        host.uiLanguage().text(heading,"首页入口");
        LinearLayout settings=card(null);
        String key=startupPageKey();
        String saved=key==null?"chat":startupPreferences().getString(key,"chat");
        TextView choice=selector("首页入口",false,new String[]{"工作台","对话","我的项目"},name->{});
        choice.setText("home".equals(saved)?"工作台":"projects".equals(saved)?"我的项目":"对话");
        fieldView(settings,"首页入口",choice);
        settings.addView(text("仅此设备的通用区生效，企业入口按上次使用恢复。",13,0xff536986,false),lp(-1,-2,8));
        TextView apply=button("保存首页入口",true,()->{
            if(key==null||!key.equals(startupPageKey()))return;
            String selected=choice.getText().toString();
            String route="工作台".equals(selected)?"home":"我的项目".equals(selected)?"projects":"chat";
            startupPreferences().edit().putString(key,route).apply();
            back();
        });
        apply.setEnabled(key!=null);
        settings.addView(apply,lp(-2,dp(45),12));
    }
    void hideCompany(){
        closeMeeting();
        takeMeetingReturn();
        if(ipPicking()){
            root.setVisibility(View.INVISIBLE);
            overlay.getWindow().getDecorView().setVisibility(View.INVISIBLE);
            return;
        }
        if(toolPicker.open()){
            root.setVisibility(View.INVISIBLE);
            return;
        }
        leaveCustomerChat();
        if(pendingPicker!=null){
            if(overlay!=null)overlay.dismiss();
            root.removeAllViews();return;
        }
        host.suspendCompany();
        if(active("company-chat")){
            if(overlay!=null)overlay.dismiss();
            root.removeAllViews();companyThread=null;
        }
        if((active("home")||active("company"))&&companyInvitationWindow!=null)companyInvitationWindow.dismiss();
        if(active("company")){
            if(overlayShowing())overlay.dismiss();
            main.removeAllViews();heading.setText("企业");
        }
        if(active("messages")){
            if(overlayShowing())overlay.dismiss();
            main.removeAllViews();
        }
    }
    private FrameLayout companyShortcut;
    private ImageView companyLogo;
    private void companyHeader(UnifiedMembership member){
        if(companyShortcut==null||!active("company"))return;
        companyLogo.setVisibility(member==null?View.GONE:View.VISIBLE);
        companyShortcut.removeAllViews();
        View option=member!=null&&member.canReadBills?circle(0xf615,"钱包与账单",()->{
            if(!host.frozen()&&member==host.selectedCompany())companyService("bills","钱包与账单");
        }):circle(0xf130,"重新读取授权",this::refreshCompanyAuthorization);
        companyShortcut.addView(option,new FrameLayout.LayoutParams(-1,-1));
    }
    private void accountPasswordForm(){
        LinearLayout form=card(null);
        EditText[] fields=new EditText[3];
        String[] keys={"当前密码","新密码","确认新密码"};
        for(int i=0;i<fields.length;i++){
            EditText field=fields[i]=input("",false);
            field.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
            field.setSaveEnabled(false);
            field.setAutofillHints(i==0?View.AUTOFILL_HINT_PASSWORD:"newPassword");
            fieldView(form,keys[i],field);
        }
        TextView notice=text("",14,INK,false);
        notice.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        form.addView(notice,lp(-1,-2,8));
        TextView save=button("保存并重新登录",true,()->{});
        save.setOnClickListener(v->{
            if(host.frozen()||!active("change-password")||!save.isEnabled())return;
            for(EditText field:fields)if(field.length()==0){
                field.setError(host.uiLanguage().copy("请填写此字段。"));field.requestFocus();return;
            }
            String next=fields[1].getText().toString();
            if(!next.contentEquals(fields[2].getText())){
                host.uiLanguage().text(notice,"两次输入的新密码不一致。");fields[2].requestFocus();return;
            }
            int length=next.codePointCount(0,next.length());
            if(length<8||length>128){
                host.uiLanguage().text(notice,"请输入 8 至 128 位密码。");fields[1].requestFocus();return;
            }
            save.setEnabled(false);
            for(EditText field:fields)field.setEnabled(false);
            host.uiLanguage().text(notice,"正在提交…");
            host.changeAccountPassword(fields[0].getText().toString(),next,error->{
                if(!save.isAttachedToWindow()||!active("change-password"))return;
                save.setEnabled(true);
                for(EditText field:fields)field.setEnabled(true);
                host.uiLanguage().text(notice,error);
            });
        });
        form.addView(save,lp(-1,-2,12));
        form.addView(button("返回账号设置",false,()->show("account")),lp(-1,-2,8));
    }
    private void companyChooser(){companyChooser(false);}
    private void refreshCompanyAuthorization(){companyChooser(host.selectedCompany()!=null);}
    private void companyChooser(boolean resume){
        if(!resume)clearCompanyDirectories();
        companyHeader(null);
        companyDrawerRoute="company-select";
        privateChoice++;
        main.removeAllViews();
        offsets.remove("company");
        scroll.scrollTo(0,0);
        heading.setText("选择企业");
        TextView loading=uiLabel("正在读取企业授权…",15,BLUE,false);
        loading.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        main.addView(loading,lp(-1,-2,10));
        host.enterprise(resume?"resume":"memberships",null,entries->{
            main.removeAllViews();
            row("刷新企业授权","",this::companyChooser);
            String issue=host.companyAccessIssue();
            if(!issue.isEmpty())empty(issue);
            if(createdEnterpriseOrg!=null){
                UnifiedMembership member=UnifiedMembership.createdAdmin(entries,createdEnterpriseOrg);
                if(member!=null){
                    main.removeAllViews();empty("正在核对新企业身份…");
                    host.enterprise("select",member,null,null,this::companyUnavailable);
                    return;
                }
                empty("企业已创建，暂未确认管理员权限。请刷新企业授权。");
            }
            if(entries.isEmpty()&&createdEnterpriseOrg==null&&issue.isEmpty())empty("暂无已加入的企业。可新建企业或接受邀请。");
            String previous=host.previousCompany();
            boolean found=false;
            for(UnifiedMembership item:entries){
                String role="admin".equals(item.role)?"管理员":"成员";
                boolean last=item.org.equals(previous);
                if(last){
                    found=true;role="上次使用 · "+role;
                    heading.setText(item.company);
                }
                boolean ambiguous=false;
                for(UnifiedMembership other:entries)if(item!=other&&item.company.equals(other.company)){
                    ambiguous=true;break;
                }
                String label=ambiguous?item.company+" · "+item.org:item.company;
                row(label,item.name+" · "+role,()->{
                    createdEnterpriseOrg=null;
                    main.removeAllViews();empty("正在核对企业身份…");
                    host.enterprise("select",item,null,null,this::companyUnavailable);
                });
                if(last){
                    View selected=main.getChildAt(main.getChildCount()-2);
                    selected.setSelected(true);selected.setBackground(bg(0xffedf5ff,12,0));
                }
            }
            if(previous!=null&&!previous.isEmpty()&&!found){
                host.rememberCompany("");empty("上次使用的企业已不在授权列表中。");
            }
            enterpriseCreationEntry();
            invitationEntry();
            row("回到通用区","›",()->openWorkspaceArea("home"));
        },null,this::companyUnavailable);
    }
    private void companyUnavailable(){
        clearCompanyDirectories();
        companyHeader(null);
        companyDrawerRoute="company-select";
        main.removeAllViews();heading.setText("企业授权");
        String issue=host.companyAccessIssue();
        empty(issue.isEmpty()?"暂时无法核对企业授权。请重新读取或回到通用区。":issue);
        row("重新读取","",this::companyChooser);
        enterpriseCreationEntry();
        invitationEntry();row("回到通用区","›",()->openWorkspaceArea("home"));
    }
    private android.app.Dialog companyInvitationWindow;
    private String enterpriseCreationDraft="",enterpriseCreationName,enterpriseCreationRequest,createdEnterpriseOrg;
    private void clearEnterpriseCreation(){
        enterpriseCreationDraft="";
        enterpriseCreationName=enterpriseCreationRequest=createdEnterpriseOrg=null;
    }
    private String restoreEnterpriseCreation(String owner){
        if(enterpriseCreationRequest!=null)return "";
        try{
            NativeSessionStore.EnterpriseCreation saved=NativeSessionStore.readEnterpriseCreation(a,owner);
            if(saved!=null){
                enterpriseCreationRequest=saved.request;
                enterpriseCreationDraft=enterpriseCreationName=saved.name;
            }
            return "";
        }catch(Exception error){return "暂时无法读取本机企业创建记录。";}
    }
    private void homeCompanyActions(){
        LinearLayout strip=line(),create=enterpriseCreationItem(),join=line();
        join.setPadding(dp(10),0,dp(10),0);join.setMinimumHeight(dp(48));
        join.addView(uiLabel("加入企业",16,INK,false),weight(-2));
        tap(join,host.uiLanguage().copy("加入企业"),this::showCompanyInvitations);
        strip.addView(create,weight(-2));
        LinearLayout.LayoutParams slot=weight(-2);slot.setMarginStart(dp(12));strip.addView(join,slot);
        main.addView(strip,lp(-1,-2,0));
        invitationBadge=new InvitationBadge(join);
        invitationBadge.read();
    }
    private void enterpriseCreationEntry(){
        main.addView(enterpriseCreationItem());main.addView(divider(),lp(-1,dp(1),0));
    }
    private LinearLayout enterpriseCreationItem(){
        boolean pending=!restoreEnterpriseCreation(host.personalAccount()).isEmpty()||enterpriseCreationRequest!=null;
        String label=pending?"核对创建结果":"新建企业";
        LinearLayout item=line();
        item.setPadding(dp(2),0,dp(2),0);item.setMinimumHeight(dp(51));
        TextView title=uiLabel(label,16,INK,false);
        item.addView(title,weight(-2));item.addView(text("›",16,INK,false));
        tap(item,host.uiLanguage().copy(label),()->showEnterpriseCreation(()->{
            String currentLabel=enterpriseCreationRequest==null?"新建企业":"核对创建结果";
            host.uiLanguage().text(title,currentLabel);
            host.uiLanguage().description(item,currentLabel);
        }));
        return item;
    }
    private void showEnterpriseCreation(Runnable pendingEntry){
        if((!active("home")&&!active("company"))||host.frozen()||overlayShowing())return;
        String origin=page;
        java.util.function.BooleanSupplier account=host.currentChat();
        if(!account.getAsBoolean())return;
        final String owner=host.personalAccount();
        String recordIssue=restoreEnterpriseCreation(owner);
        final LinearLayout body=col();
        body.setPadding(dp(4),dp(4),dp(4),dp(8));
        TextView label=text("企业名称",15,INK,true);
        body.addView(label,lp(-1,-2,4));
        TextView notice=text(recordIssue,13,0xff506487,false);
        notice.setVisibility(recordIssue.isEmpty()?View.GONE:View.VISIBLE);
        notice.addTextChangedListener(watch(value->notice.setVisibility(value.isEmpty()?View.GONE:View.VISIBLE)));
        notice.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        EditText details=input("请输入企业名称",false);
        details.setSaveEnabled(false);
        details.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        details.setId(View.generateViewId());label.setLabelFor(details.getId());
        details.setSingleLine(true);
        details.setTextSize(16*scale());
        details.setBackground(bg(0xfff6faff,12,0xffabcaff));
        details.setPadding(dp(14),dp(10),dp(14),dp(10));
        details.setMinHeight(dp(52));
        details.setImeOptions(android.view.inputmethod.EditorInfo.IME_ACTION_DONE);
        details.setText(enterpriseCreationDraft);
        details.setSelection(details.length());
        final boolean verifying=enterpriseCreationRequest!=null||!recordIssue.isEmpty();
        final TextView submit=button(verifying?"核对创建结果":"创建并进入企业",true,()->{});
        submit.setGravity(Gravity.CENTER);
        submit.setMinHeight(dp(50));
        submit.setTextSize(16*scale());
        submit.setBackground(bg(BLUE,14,BLUE));
        submit.setTextColor(WHITE);
        if(recordIssue.isEmpty()&&enterpriseCreationRequest!=null)
            notice.setText("已保存上次申请，请核对结果，无需重新创建。");
        Runnable reflectName=()->{
            if(enterpriseCreationRequest!=null||!recordIssue.isEmpty())return;
            boolean ready=!details.getText().toString().trim().isEmpty();
            submit.setEnabled(ready);submit.setAlpha(ready?1f:.5f);
        };
        details.addTextChangedListener(watch(value->reflectName.run()));
        reflectName.run();
        if(!recordIssue.isEmpty())host.uiLanguage().text(submit,"重新读取");
        details.setEnabled(!verifying);
        body.addView(details,lp(-1,-2,8));
        body.addView(notice,lp(-1,-2,8));
        body.addView(submit,lp(-1,-2,18));
        dialog(verifying?"核对创建结果":"新建企业",body);
        final android.app.Dialog window=overlay;
        java.util.function.BooleanSupplier visible=()->overlay==window&&window.isShowing()&&
            active(origin)&&account.getAsBoolean();
        window.setOnDismissListener(ignored->{
            if(account.getAsBoolean()&&createdEnterpriseOrg==null)
                enterpriseCreationDraft=details.getText().toString();
        });
        final boolean[] retryOriginal={false};
        submit.setOnClickListener(ignored->{
            if(!submit.isEnabled()||!visible.getAsBoolean())return;
            if(!recordIssue.isEmpty()){
                window.dismiss();
                a.getWindow().getDecorView().post(()->{
                    if(account.getAsBoolean()&&active(origin)&&!overlayShowing())showEnterpriseCreation(pendingEntry);
                });
                return;
            }
            boolean creating=enterpriseCreationRequest==null;
            if(creating){
                String draft=details.getText().toString();
                String company=java.text.Normalizer.normalize(draft,java.text.Normalizer.Form.NFKC).trim();
                if(company.isEmpty()||company.codePointCount(0,company.length())>80||company.codePoints().anyMatch(Character::isISOControl)){
                    notice.setText("请输入有效的企业名称，最多 80 字。");
                    details.requestFocus();
                    return;
                }
                String request=java.util.UUID.randomUUID().toString().replace("-","");
                try{NativeSessionStore.saveEnterpriseCreation(a,owner,request,company);}
                catch(Exception error){
                    notice.setText("无法保存本机创建记录，本次未提交。");
                    return;
                }
                enterpriseCreationName=company;
                enterpriseCreationRequest=request;
                pendingEntry.run();
                enterpriseCreationDraft=draft;
            }
            submit.setEnabled(false);submit.setAlpha(.6f);details.setEnabled(false);
            boolean submitting=creating||retryOriginal[0];
            retryOriginal[0]=false;
            notice.setText(submitting?"正在创建企业…":"正在核对创建结果…");
            Runnable pending=()->{
                String reason=host.companyAccessIssue();
                notice.setText((reason==null||reason.isEmpty()?"暂未取得创建结果。":reason)+"原申请已保留，可稍后核对。");
                submit.setText("核对创建结果");
                submit.setAlpha(1f);
                submit.setEnabled(true);
            };
            String submittedRequest=enterpriseCreationRequest;
            host.createEnterprise(submitting?enterpriseCreationName:null,submittedRequest,visible,org->{
                if(org==null){
                    pending.run();
                    if(!submitting){
                        retryOriginal[0]=true;
                        submit.setText("按原申请重试创建");
                        notice.setText("未查到这次创建记录。请核对企业名称，重试将沿用原申请号。");
                    }
                    return;
                }
                createdEnterpriseOrg=org;
                window.dismiss();
                if(active("company"))companyChooser();else show("company");
            },()->{
                if(!submittedRequest.equals(enterpriseCreationRequest))return;
                try{NativeSessionStore.clearEnterpriseCreation(a,owner,submittedRequest);}
                catch(Exception error){
                    pending.run();
                    notice.setText("该企业名称已存在，本次未创建。暂时无法清除本机申请记录，请稍后核对。");
                    return;
                }
                enterpriseCreationRequest=enterpriseCreationName=null;
                pendingEntry.run();
                details.setEnabled(true);
                details.requestFocus();
                notice.setText("该企业名称已存在，本次未创建。请修改名称后重新提交。");
                submit.setText("创建并进入企业");
                submit.setAlpha(1f);
                submit.setEnabled(true);
            },pending);
        });
    }
    private void showCompanyInvitations(){
        if(!(active("company")||active("home"))||host.frozen()||overlayShowing())return;
        new CompanyInvitationSheet().open();
    }
    private InvitationBadge invitationBadge;
    private void invitationEntry(){
        row("加入企业",host.uiLanguage().copy("查看邀请"),this::showCompanyInvitations);
        bindInvitationBadge();
    }
    private void bindInvitationBadge(){
        LinearLayout target=(LinearLayout)main.getChildAt(main.getChildCount()-2);
        invitationBadge=new InvitationBadge(target);
        invitationBadge.read();
    }
    private final class InvitationBadge{
        final String origin=page;
        final LinearLayout target;
        final TextView count=text("",13,WHITE,true);
        final CharSequence original;
        final java.util.function.BooleanSupplier account=host.currentChat();
        int revision;
        InvitationBadge(LinearLayout target){
            this.target=target;original=target.getContentDescription();
            count.setGravity(Gravity.CENTER);
            count.setPadding(dp(8),dp(3),dp(8),dp(3));
            count.setBackground(bg(BLUE,14,0));
            count.setVisibility(View.GONE);
            LinearLayout.LayoutParams slot=lp(-2,-2,0);slot.setMarginStart(dp(6));
            target.addView(count,slot);
            target.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
                public void onViewAttachedToWindow(View view){}
                public void onViewDetachedFromWindow(View view){
                    if(invitationBadge==InvitationBadge.this)invitationBadge=null;
                }
            });
        }
        boolean current(){
            return invitationBadge==this&&active(origin)&&target.getParent()!=null&&
                (target.getParent()==main||target.getParent().getParent()==main)&&account.getAsBoolean();
        }
        void paint(int size){
            if(!current())return;
            revision++;
            count.setVisibility(size!=0?View.VISIBLE:View.GONE);
            count.setText(size>0?String.valueOf(size):size<0?host.uiLanguage().copy("待核"):"");
            count.setTextColor(size>0?WHITE:INK);
            count.setBackground(bg(size>0?BLUE:0xffedf5ff,14,0));
            target.setBackground(size>0?bg(0xffedf5ff,12,0):null);
            target.setContentDescription(size>0?original+" · "+host.uiLanguage().copy("待处理邀请")+" "+size:
                size<0?original+" · "+host.uiLanguage().copy("邀请待核"):original);
        }
        void read(){
            if(!current())return;
            int attempt=++revision;
            host.companyInvitations("invitations",null,null,response->{
                if(!current()||attempt!=revision)return;
                try{paint(CompanyInvitation.parse(response).size());}
                catch(Exception invalid){paint(-1);}
            },()->{if(attempt==revision)paint(-1);});
        }
    }
    private static final class CompanyInvitation{
        final String id,org,company,name;
        static List<CompanyInvitation> parse(org.json.JSONObject response)throws Exception{
            org.json.JSONArray rows=response.getJSONArray("items");
            List<CompanyInvitation> invitations=new ArrayList<>();
            java.util.Set<String> seen=new java.util.HashSet<>();
            for(int index=0;index<rows.length();index++){
                CompanyInvitation invite=new CompanyInvitation(rows.getJSONObject(index));
                if(!seen.add(invite.id))throw new java.io.IOException("Duplicate invitation");
                invitations.add(invite);
            }
            return invitations;
        }
        CompanyInvitation(org.json.JSONObject row)throws Exception{
            if(!"pending".equals(row.opt("state"))||!"staff".equals(row.opt("role")))
                throw new java.io.IOException("Invalid invitation");
            id=required(row,"id");org=required(row,"org");company=required(row,"company");name=required(row,"name");
        }
        private static String required(org.json.JSONObject row,String field)throws java.io.IOException{
            Object value=row.opt(field);
            if(!(value instanceof String)||((String)value).trim().isEmpty())
                throw new java.io.IOException("Invalid invitation field");
            return (String)value;
        }
    }
    private final class CompanyInvitationSheet{
        final String origin=page;
        final java.util.function.BooleanSupplier account=host.currentChat();
        final InvitationBadge badge=invitationBadge;
        final LinearLayout body=col(),items=col();
        final TextView notice=text("",14,INK,false);
        final TextView refresh=button("刷新",false,()->load(""));
        final TextView companyList=button("返回企业列表",false,this::returnToCompanyList);
        android.app.Dialog window;
        boolean busy,accepted;
        void open(){
            if(!account.getAsBoolean())return;
            notice.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
            body.addView(notice,lp(-1,-2,0));body.addView(items,lp(-1,-2,8));
            body.addView(refresh,lp(-2,dp(44),8));
            companyList.setVisibility(View.GONE);
            body.addView(companyList,lp(-2,dp(44),8));
            dialog("加入企业",body);
            window=companyInvitationWindow=overlay;
            window.setOnDismissListener(ignored->{
                if(companyInvitationWindow!=window)return;
                companyInvitationWindow=null;
                items.removeAllViews();
                if(accepted&&account.getAsBoolean()&&active(origin)){
                    if(active("home"))openWorkspaceArea("company");else companyChooser();
                }
                else if(busy&&badge!=null)badge.read();
            });
            load("");
        }
        boolean visible(){
            return window!=null&&companyInvitationWindow==window&&overlay==window&&window.isShowing()&&
                account.getAsBoolean()&&active(origin);
        }
        void returnToCompanyList(){
            if(accepted&&visible())window.dismiss();
        }
        void setBusy(boolean pending){
            busy=pending;refresh.setEnabled(!pending);
        }
        void load(String outcome){
            if(!visible()||busy||host.frozen())return;
            if(badge!=null)badge.revision++;
            items.removeAllViews();setBusy(true);notice.setText("正在读取企业邀请…");
            host.companyInvitations("invitations",null,null,response->{
                if(!visible())return;
                try{
                    List<CompanyInvitation> invitations=CompanyInvitation.parse(response);
                    if(badge!=null)badge.paint(invitations.size());
                    for(CompanyInvitation invite:invitations){
                        boolean duplicate=false;
                        for(CompanyInvitation other:invitations)
                            if(!other.org.equals(invite.org)&&other.company.equals(invite.company)){
                                duplicate=true;break;
                            }
                        LinearLayout row=col();
                        row.setPadding(dp(12),dp(10),dp(12),dp(12));
                        row.setBackground(bg(0xffedf5ff,12,0xffc4daff));
                        row.addView(text(duplicate?invite.company+" · "+invite.org:invite.company,15,INK,true));
                        row.addView(text(invite.name+" · 员工",14,INK,false));
                        LinearLayout buttons=line();
                        TextView accept=button("接受邀请",true,()->decide(invite,true));
                        TextView decline=button("拒绝邀请",false,()->decide(invite,false));
                        String who=(duplicate?invite.company+" · "+invite.org:invite.company)+" · "+invite.name;
                        accept.setContentDescription(accept.getText()+" · "+who);
                        decline.setContentDescription(decline.getText()+" · "+who);
                        accept.setPadding(dp(4),dp(6),dp(4),dp(6));
                        decline.setPadding(dp(4),dp(6),dp(4),dp(6));
                        buttons.addView(accept,weight(-2));
                        LinearLayout.LayoutParams second=weight(-2);second.setMarginStart(dp(10));
                        buttons.addView(decline,second);
                        row.addView(buttons,lp(-1,-2,4));items.addView(row,lp(-1,-2,9));
                    }
                    notice.setTextColor(invitations.isEmpty()?INK:BLUE);
                    notice.setText(outcome+(invitations.isEmpty()?"暂无待接受的企业邀请。":
                        "待处理邀请 "+invitations.size()+" 项，请选择接受或拒绝。"));
                    setBusy(false);
                }catch(Exception invalid){unavailable(outcome+"邀请列表无法核实，请刷新。");}
            },()->unavailable(outcome+"无法读取企业邀请，请刷新。"));
        }
        void decide(CompanyInvitation invite,boolean accept){
            if(!visible()||busy||host.frozen())return;
            if(badge!=null)badge.revision++;
            items.removeAllViews();setBusy(true);
            notice.setText(accept?"正在接受邀请…":"正在拒绝邀请…");
            host.companyInvitations(accept?"accept_invitation":"decline_invitation",invite.id,invite.org,response->{
                if(!visible())return;
                if(!invite.id.equals(response.opt("id"))||!invite.org.equals(response.opt("org"))||
                    !(accept?"accepted":"declined").equals(response.opt("state"))){
                    unavailable("邀请处理结果未确认，请刷新核对。");return;
                }
                accepted|=accept;
                if(accepted)companyList.setVisibility(View.VISIBLE);
                setBusy(false);
                load(accept?"已接受邀请。返回企业列表核对授权后，可选择该企业。":"已拒绝邀请。");
            },()->unavailable("邀请处理结果未确认，请刷新核对。"));
        }
        void unavailable(String message){
            if(!visible())return;
            if(badge!=null)badge.paint(-1);
            notice.setTextColor(INK);
            items.removeAllViews();notice.setText(message);setBusy(false);
        }
    }
    private UnifiedMembership sectionOwner;
    private UnifiedMembership applicationOwner;
    private final java.util.LinkedHashMap<String,String> applicationLinks=new java.util.LinkedHashMap<>();
    private Runnable updateCompanyDrawer;
    private int restoredDrawerOffset=-1;
    private void bindCompanyDrawer(Dialog dialog,ScrollView sc,String[] routes,String[] labels){
        int y=restoredDrawerOffset;
        restoredDrawerOffset=-1;
        if(y>0)sc.post(()->{if(overlay==dialog&&dialog.isShowing())sc.scrollTo(0,y);});
        Runnable refresh=()->{
            if(overlay!=dialog||!dialog.isShowing()||host.frozen()||!enterpriseDrawer())return;
            java.util.LinkedHashMap<String,String> current=companyNavigation();
            if(Arrays.equals(routes,current.keySet().toArray(new String[0]))&&
                    Arrays.equals(labels,current.values().toArray(new String[0])))return;
            restoredDrawerOffset=sc.getScrollY();
            drawer();
        };
        updateCompanyDrawer=refresh;
        dialog.setOnDismissListener(ignored->{if(updateCompanyDrawer==refresh)updateCompanyDrawer=null;});
        // The home page already starts these reads. A chat or secondary page can be opened
        // directly, or before the home reads finish. Rebuilding the list must not dispatch again.
        UnifiedMembership member=host.selectedCompany();
        if(y>=0||member==null||active("company")&&"company".equals(companyDrawerRoute)||
                !(active("company")||active("company-chat")))return;
        if(member.localContent)
            host.enterprise("drawer_sections",null,null,result->loadSections(member,result),
                ()->drawerReadFailed(true));
        if(member==host.selectedCompany())
            host.enterprise("drawer_applications",null,null,result->useApplicationLinks(member,result),
                ()->drawerReadFailed(false));
    }
    private void drawerReadFailed(boolean sections){
        if(host.selectedCompany()!=null){
            if(sections){sectionOwner=null;companySections.clear();}
            else{applicationOwner=null;applicationLinks.clear();}
            refreshCompanyDrawer();return;
        }
        if(overlayShowing())overlay.dismiss();
        if(active("company-chat")){clearCompanyDirectories();open("company");}
        else if(active("company"))companyUnavailable();
    }
    private void refreshCompanyDrawer(){
        Runnable refresh=updateCompanyDrawer;
        if(refresh!=null)main.post(refresh);
    }
    private void clearCompanyDirectories(){
        sectionOwner=null;companySections.clear();
        applicationOwner=null;applicationLinks.clear();
        refreshCompanyDrawer();
    }
    private void useApplicationLinks(UnifiedMembership member,org.json.JSONObject result){
        if(member!=host.selectedCompany())return;
        applicationLinks.clear();applicationOwner=null;
        refreshCompanyDrawer();
        if(result==null||Boolean.FALSE.equals(result.opt("applicationsAvailable")))return;
        org.json.JSONArray applications=result.optJSONArray("applications");
        if(applications==null)return;
        for(int i=0;i<applications.length();i++){
            org.json.JSONObject app=applications.optJSONObject(i);
            if(app==null||!Boolean.TRUE.equals(app.opt("active"))||
                    !(app.opt("subject") instanceof String)||!(app.opt("name") instanceof String))continue;
            String subject=app.optString("subject"),name=app.optString("name");
            if(ApplicationWorkspace.validSubject(subject)&&!name.trim().isEmpty())applicationLinks.put("application:"+subject,name);
        }
        applicationOwner=member;
    }
    private final java.util.LinkedHashMap<String,String> companySections=new java.util.LinkedHashMap<>();
    private java.util.LinkedHashMap<String,String> companyNavigation(){
        java.util.LinkedHashMap<String,String> menu=new java.util.LinkedHashMap<>();
        menu.put("projects","项目");menu.put("company-chat-entry","玄钧AI新");menu.put("company","企业服务");
        UnifiedMembership member=host.selectedCompany();
        if(member!=null){
            if(member==applicationOwner)menu.putAll(applicationLinks);
            menu.put("my_applications","全部应用");menu.put("chat_list","聊天历史");
            if(member.localContent)menu.put("optimization","智能优化");
            if(member==sectionOwner)menu.putAll(companySections);
            menu.put("employee_directory","数字员工");
            if("admin".equals(member.role))menu.put("enterprise_plan","企业版维护");
            if(member.canReadBills)menu.put("bills","钱包与账单");
        }
        menu.put("company-select","选择企业");
        return menu;
    }
    private int companyGlyph(String route,String title){
        if(route.startsWith("application:"))return 0xf3fc;
        switch(route){
            case "projects":return 0xf3d9;
            case "company-chat-entry":return 0xf252;
            case "company":case "my_applications":return 0xf3fc;
            case "chat_list":return 0xf292;
            case "employee_directory":return 0xf3fb;
            case "company-select":return 0xf1dd;
            case "optimization":return 0xf56b;
            case "enterprise_plan":return 0xf5db;
            case "bills":return 0xf615;
            default:return "财务管理".equals(title)?0xf50f:"采购管理".equals(title)?0xf242:"销售管理".equals(title)?0xf3f2:0xf1cc;
        }
    }
    private String companyGroup(String route,String previous){
        if(("my_applications".equals(route)||route.startsWith("application:"))&&!previous.startsWith("application:"))return "我的应用";
        if("chat_list".equals(route))return "聊天";
        if((route.startsWith("section:")||"employee_directory".equals(route))&&!previous.startsWith("section:"))return "企业管理";
        if("enterprise_plan".equals(route)||"bills".equals(route)&&!"enterprise_plan".equals(previous))return "服务";
        return null;
    }
    private void loadSections(UnifiedMembership member,org.json.JSONObject result){
        if(member!=host.selectedCompany())return;
        sectionOwner=member;companySections.clear();
        refreshCompanyDrawer();
        org.json.JSONArray sections=result.optJSONArray("sections");
        if(sections==null||!member.localContent)return;
        for(int i=0;i<sections.length();i++){
            org.json.JSONObject item=sections.optJSONObject(i);
            if(item==null)continue;
            String key=item.optString("id",""),title=item.optString("title","");
            if(UnifiedMembership.localSection(item,key)||
                    key.matches("[a-f0-9]{32}")&&!Boolean.TRUE.equals(item.opt("localOnly"))&&!title.trim().isEmpty())
                companySections.put("section:"+key,title);
        }
    }
    void companyHome(){
        UnifiedMembership current=host.selectedCompany();
        if(createdEnterpriseOrg!=null){
            if(current==null||!createdEnterpriseOrg.equals(current.org)||!"admin".equals(current.role)){
                companyChooser();return;
            }
            try{
                NativeSessionStore.clearEnterpriseCreation(a,host.personalAccount(),enterpriseCreationRequest);
                clearEnterpriseCreation();
            }catch(Exception error){
                // A later open can still safely check the same locally retained request.
                createdEnterpriseOrg=null;
            }
        }
        if(current==null){companyChooser(true);return;}
        if((applicationOwner!=null&&current!=applicationOwner)||(sectionOwner!=null&&current!=sectionOwner))
            clearCompanyDirectories();
        companyDrawerRoute="company";
        refreshCompanyDrawer();
        companyHeader(current);
        main.removeAllViews();
        heading.setText("主页");
        scroll.scrollTo(0,0);
        row(current.company,"admin".equals(current.role)?"管理员":"成员",this::companyChooser);
        row("新建对话","›",()->choosePrivate(null));
        row("聊天记录","›",()->companyRows("聊天记录","chat_list"));
        row("我的应用","›",()->companyRows("我的应用","my_applications"));
        group("企业服务");
        LinearLayout catalogue=col();
        catalogue.setClipChildren(false);main.addView(catalogue,lp(-1,-2,0));
        if("admin".equals(current.role))row("企业版维护","›",()->companyService("enterprise_plan","企业版维护"));
        row("数字员工","›",()->companyRows("数字员工","employee_directory"));
        if(current.localContent)row("智能优化","›",this::companyOptimization);
        if(current.canReadBills)row("钱包与账单","›",()->companyService("bills","钱包与账单"));
        int number=0;
        for(CompanyThread thread:companyThreads)if(thread.employee==null&&thread.belongs(host.personalAccount(),current)&&thread.businessKey==null){
            row("企业私聊 "+(++number),"继续",()->choosePrivate(thread));
        }
        int ticket=++privateChoice;
        if(!current.localContent){sectionOwner=null;companySections.clear();}
        else host.enterprise("company_sections",null,null,result->{
            if(ticket!=privateChoice||current!=host.selectedCompany()||!"company".equals(companyDrawerRoute))return;
            loadSections(current,result);
            companySections.forEach((key,title)->row(title,"›",()->companyService(key,title)));
        },()->{
            if(ticket!=privateChoice)return;
            sectionOwner=null;companySections.clear();refreshCompanyDrawer();
            if(host.selectedCompany()!=current)companyUnavailable();
            else row("暂未取得企业管理栏目","重新读取",this::companyHome);
        });
        if(ticket!=privateChoice||current!=host.selectedCompany())return;
        // Issue directory reads before the badge so none invalidate its authorization generation.
        loadCompanyCatalogue(current,ticket,catalogue);
        host.enterprise("drawer_applications",null,null,result->useApplicationLinks(current,result),
            ()->drawerReadFailed(false));
        enterpriseCreationEntry();
        invitationEntry();
        row("刷新企业授权","›",this::refreshCompanyAuthorization);
    }
    private final com.xuanjun.enterprise.IpOrderBridge ipOrders=new com.xuanjun.enterprise.IpOrderBridge();
    private UnifiedMembership ipOwner;
    private int ipExportRequest=-1,ipExportSequence;
    private java.util.function.Consumer<android.net.Uri> ipExport;
    boolean ipPicking(){
        return ipOwner!=null&&(ipOrders.pendingPicker()>=0||ipExportRequest>=0)&&overlayShowing()&&active("company");
    }
    void clearIpOrder(){
        ipOrders.clear();ipOwner=null;ipExportRequest=-1;ipExport=null;
    }
    boolean ipFileResult(int request,int result,android.content.Intent data){
        if(request>=0&&request==ipExportRequest){
            java.util.function.Consumer<android.net.Uri> callback=ipExport;
            ipExportRequest=-1;ipExport=null;
            if(ipOwner==null||ipOwner!=host.selectedCompany()||!active("company")||!overlayShowing()){
                clearIpOrder();
                if(overlayShowing())overlay.dismiss();
                root.setVisibility(View.VISIBLE);
                return true;
            }
            root.setVisibility(View.VISIBLE);
            overlay.getWindow().getDecorView().setVisibility(View.VISIBLE);
            if(callback!=null)callback.accept(result==android.app.Activity.RESULT_OK&&data!=null?data.getData():null);
            return true;
        }
        if(request<0||request!=ipOrders.pendingPicker())return false;
        final android.app.Dialog sheet=overlay;
        final UnifiedMembership owner=ipOwner;
        java.util.function.BooleanSupplier same=()->sheet!=null&&sheet==overlay&&sheet.isShowing()
            &&owner!=null&&ipOwner==owner&&ipOrders.pendingPicker()==request;
        Runnable abandon=()->{
            if(!same.getAsBoolean())return;
            clearIpOrder();sheet.dismiss();root.setVisibility(View.VISIBLE);
            if(active("company"))open("company");
        };
        if(!same.getAsBoolean()||owner!=host.selectedCompany()||!active("company")||host.frozen()){
            abandon.run();return true;
        }
        host.enterprise("services",null,null,fresh->{
            if(!same.getAsBoolean())return;
            if(owner!=host.selectedCompany()||!active("company")||!ipOrders.resume(fresh)){
                clearIpOrder();sheet.dismiss();root.setVisibility(View.VISIBLE);
                if(active("company"))open("company");
                return;
            }
            root.setVisibility(View.VISIBLE);
            sheet.getWindow().getDecorView().setVisibility(View.VISIBLE);
            ipOrders.result(request,result,data);
        },abandon);
        return true;
    }
    private void offerIpMaterial(LinearLayout actions,android.widget.TextView detail,UnifiedMembership member,
            org.json.JSONObject order,org.json.JSONObject entry,org.json.JSONObject response,String message,
            String notice,java.util.function.BooleanSupplier current){
        boolean software="copyright".equals(order.opt("service"));
        boolean correction="needs_material".equals(response.optJSONObject("reply").opt("state"));
        String operation=correction?"补正":"首次递交";
        String[] kinds=software?new String[]{"original","signed"}:new String[]{"artwork"};
        for(String kind:kinds){
            boolean image="artwork".equals(kind);
            String label=image?"商标图样":"original".equals(kind)?"签章页原件":"签章成品";
            actions.addView(button(operation+" · 选择"+label,false,()->{
                if(!current.getAsBoolean()||ipPicking())return;
                android.content.Intent pick=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT)
                    .addCategory(android.content.Intent.CATEGORY_OPENABLE)
                    .putExtra(android.content.Intent.EXTRA_LOCAL_ONLY,true)
                    .setType(image?"image/*":"application/pdf");
                if(image)pick.putExtra(android.content.Intent.EXTRA_MIME_TYPES,new String[]{"image/png","image/jpeg"});
                ipExportRequest=0x6e00|(ipExportSequence++&255);
                ipExport=uri->{
                    if(!current.getAsBoolean()||uri==null)return;
                    actions.removeAllViews();
                    detail.setText(message+"\n正在核对本案回执和本机文件，尚未递交。");
                    host.transferIpFile(member,order,entry,response,kind,uri,null,digest->{
                        if(!current.getAsBoolean())return;
                        if(digest==null){
                            detail.setText(message+"\n未能核对回执或文件。请重新查询本案后选择有效文件。");return;
                        }
                        detail.setText(message+"\n原订单 "+order.optString("reference")+" · 案件号 "+entry.optString("caseId")
                            +(correction?"\n补正通知 ":"\n办理方回执 ")+notice+"\n待递交："+label+" · 文件摘要 "+digest.substring(0,12)
                            +"\n仅向本案办理方递交此文件，不新建申请。");
                        actions.addView(button(correction?"确认递交补正":"确认递交材料",true,()->{
                            if(!current.getAsBoolean()||actions.getChildCount()==0)return;
                            actions.removeAllViews();
                            detail.setText(message+"\n正在复核文件与通知，请勿重复递交。");
                            host.transferIpFile(member,order,entry,response,kind,uri,digest,receipt->{
                                if(current.getAsBoolean())detail.setText(message+(receipt==null?
                                    "\n材料签收未确认。请先重新查询本案进度。":"\n办理方已签收"+label+"，材料回执 "+receipt+"。请刷新本案进度。"));
                            });
                        }),lp(-1,dp(44),6));
                        actions.addView(button("取消递交",false,()->{
                            if(!current.getAsBoolean())return;
                            detail.setText(message);actions.removeAllViews();
                            offerIpMaterial(actions,detail,member,order,entry,response,message,notice,current);
                        }),lp(-1,dp(44),6));
                    });
                };
                try{a.startActivityForResult(pick,ipExportRequest);}
                catch(RuntimeException failure){
                    ipExportRequest=-1;ipExport=null;
                    detail.setText(message+"\n无法打开文件选择器，请重试。");
                }
            }),lp(-1,dp(44),6));
        }
    }
    private void offerIpOrders(LinearLayout body,UnifiedMembership member,String code,
            org.json.JSONArray rights,java.util.function.BooleanSupplier visible){
        if(!"admin".equals(member.role)||rights==null)return;
        if(ipOwner!=member){ipOrders.clear();ipOwner=member;}
        final Object[] opening={null};
        for(int index=0;index<rights.length();index++){
            org.json.JSONObject row=rights.optJSONObject(index);
            if(row==null||!code.equals(row.opt("service")))continue;
            String ref=row.optString("reference","");
            if(ref.trim().isEmpty())continue;
            if(row.optLong("submitted",0)>0&&("submitted".equals(row.opt("state"))||"available".equals(row.opt("state")))){
                LinearLayout history=col();
                java.util.function.BooleanSupplier live=()->visible.getAsBoolean()&&member==host.selectedCompany()
                    &&member==ipOwner&&history.isAttachedToWindow()&&!host.frozen();
                history.addView(button("查看已提交申请 · "+ref,false,()->{
                    if(!live.getAsBoolean())return;
                    LinearLayout results=col();
                    while(history.getChildCount()>1)history.removeViewAt(1);
                    history.addView(results);
                    results.addView(text("正在核对本单申请…",14,INK,false));
                    host.readIpCase(member,code,ref,null,envelope->{
                        if(!live.getAsBoolean()||results.getParent()!=history)return;
                        results.removeAllViews();
                        org.json.JSONArray cases=com.xuanjun.enterprise.IpOrderBridge.cases(row,envelope);
                        if(cases==null||cases.length()==0){
                            results.addView(text(cases==null?"暂未取得相符的案件列表，请刷新企业服务。":"本单暂无案件记录。",14,INK,false));
                            return;
                        }
                        for(int n=0;n<cases.length();n++){
                            org.json.JSONObject entry=cases.optJSONObject(n);
                            String id=entry.optString("caseId");
                            results.addView(text("本单第 "+(n+1)+" 件 · "+entry.optString("title"),15,INK,true));
                            results.addView(text("案件号 "+id,14,INK,false));
                            android.widget.TextView detail=text("平台已登记，办理方回执待核实。",14,INK,false);
                            detail.setSaveEnabled(false);
                            results.addView(detail);
                            if(!envelope.optJSONObject("catalog").optBoolean("ipCasesAvailable"))continue;
                            LinearLayout delivery=col();
                            results.addView(button("查询本案进度",false,()->{
                                if(!live.getAsBoolean()||results.getParent()!=history)return;
                                delivery.removeAllViews();
                                Object query=new Object();detail.setTag(query);
                                detail.setText("正在核对本案回执…");
                                host.readIpCase(member,code,ref,id,reply->{
                                    if(!live.getAsBoolean()||results.getParent()!=history||detail.getTag()!=query)return;
                                    String message=com.xuanjun.enterprise.IpOrderBridge.receipt(row,entry,reply);
                                    if(message==null){
                                        results.removeAllViews();
                                        results.addView(text("未取得相符回执，请重新读取本单申请。",14,INK,false));
                                    }else{
                                        detail.setText(message);
                                        String notice=com.xuanjun.enterprise.IpOrderBridge.materialReceipt(row,entry,reply);
                                        if(notice!=null){
                                            offerIpMaterial(delivery,detail,member,row,entry,reply,message,notice,
                                                ()->live.getAsBoolean()&&results.getParent()==history&&detail.getTag()==query);
                                            return;
                                        }
                                        String receipt=com.xuanjun.enterprise.IpOrderBridge.deliveryReceipt(row,entry,reply);
                                        if(receipt==null)return;
                                        delivery.addView(button("保存办结文件",false,()->{
                                            if(!live.getAsBoolean()||detail.getTag()!=query||ipPicking())return;
                                            android.content.Intent save=new android.content.Intent(android.content.Intent.ACTION_CREATE_DOCUMENT)
                                                .addCategory(android.content.Intent.CATEGORY_OPENABLE).setType("application/pdf")
                                                .putExtra(android.content.Intent.EXTRA_LOCAL_ONLY,true)
                                                .putExtra(android.content.Intent.EXTRA_TITLE,"办结文件.pdf");
                                            ipExportRequest=0x6e00|(ipExportSequence++&255);
                                            ipExport=uri->{
                                                if(!live.getAsBoolean()||results.getParent()!=history||detail.getTag()!=query)return;
                                                if(uri==null){detail.setText(message+"\n未保存文件。");return;}
                                                delivery.removeAllViews();
                                                detail.setText(message+"\n正在核对原案和文件内容…");
                                                host.saveIpDelivery(member,row,entry,receipt,uri,ok->{
                                                    if(live.getAsBoolean()&&results.getParent()==history&&detail.getTag()==query)
                                                        detail.setText(message+(ok?"\n已保存并核对办结文件。":"\n无法确认保存内容，请检查目标文件并重新查询。"));
                                                });
                                            };
                                            try{a.startActivityForResult(save,ipExportRequest);}
                                            catch(RuntimeException failure){
                                                ipExportRequest=-1;ipExport=null;
                                                detail.setText(message+"\n无法打开文件选择器。");
                                            }
                                        }),lp(-1,dp(44),6));
                                    }
                                });
                            }),lp(-1,dp(44),4));
                            results.addView(delivery);
                        }
                    });
                }),lp(-1,dp(44),8));
                body.addView(history);
            }
            if(!"available".equals(row.opt("state"))||row.optInt("remaining")<=0)continue;
            Runnable start=()->{
                java.util.function.BooleanSupplier current=()->visible.getAsBoolean()&&member==host.selectedCompany()&&
                    member==ipOwner&&body.isAttachedToWindow()&&!host.frozen();
                if(!current.getAsBoolean()||opening[0]!=null)return;
                final android.app.Dialog orderSheet=overlay;
                if(orderSheet==null||!orderSheet.isShowing())return;
                final Object attempt=new Object();
                opening[0]=attempt;
                Runnable failed=()->{
                    if(opening[0]!=attempt)return;
                    opening[0]=null;
                    if(current.getAsBoolean())body.addView(text("未取得有效订单，请返回企业服务刷新。",14,INK,false));
                };
                host.enterprise("services",null,null,fresh->{
                    if(opening[0]!=attempt||overlay!=orderSheet||!current.getAsBoolean())return;
                    android.widget.TextView progress=text("本次仅整理申请资料，尚未提交。",14,INK,false);
                    progress.setSaveEnabled(false);
                    LinearLayout confirmation=col();
                    boolean[] registering={false};
                    final Object[] previewRequest={null};
                    try{
                        android.view.View form=ipOrders.open(a,member.org,member.id,code,row,fresh,
                            new com.xuanjun.enterprise.IpOrderBridge.Actions(){
                                public boolean active(){return current.getAsBoolean();}
                                public void fill(String name){
                                    confirmation.removeAllViews();
                                    previewRequest[0]=null;
                                    progress.setText(name.isEmpty()?"资料已修改，请重新核对。":"原单 "+ref+" · "+name+" · 未提交");
                                }
                                public void wallet(String order){progress.setText("请从原订单查看钱包。");}
                                public boolean focusPreparedOrder(String order,String name){
                                    if(!active()||!ref.equals(order)||registering[0])return false;
                                    confirmation.removeAllViews();
                                    final Object ticket=new Object();
                                    previewRequest[0]=ticket;
                                    java.util.function.BooleanSupplier live=()->previewRequest[0]==ticket&&active()
                                        &&overlay==orderSheet&&progress.isAttachedToWindow();
                                    java.util.function.Consumer<String> display=value->{
                                        if(!live.getAsBoolean())return;
                                        progress.setText(value);
                                        progress.post(()->{
                                            if(live.getAsBoolean())progress.requestRectangleOnScreen(
                                                new android.graphics.Rect(0,0,progress.getWidth(),Math.min(dp(100),progress.getHeight())),true);
                                        });
                                    };
                                    java.util.function.Consumer<org.json.JSONObject> preview=ipOrders.preview(order,name,display,shown->{
                                        if(!live.getAsBoolean()||registering[0])return;
                                        confirmation.removeAllViews();
                                        confirmation.addView(button("确认向平台提交",true,()->{
                                            if(!live.getAsBoolean()||registering[0]||!shown.current())return;
                                            new android.app.AlertDialog.Builder(a).setTitle("请本人确认")
                                                .setMessage("向平台登记「"+name+"」并发送已核对的表单资料。成功后扣除本单 1 次申请额度，不等同于官方申报。")
                                                .setNegativeButton("返回核对",null)
                                                .setPositiveButton("确认提交",(dialog,which)->{
                                                    if(!live.getAsBoolean()||registering[0]||!shown.current())return;
                                                    registering[0]=true;
                                                    confirmation.removeAllViews();
                                                    display.accept("正在复核申请资料和原订单…");
                                                    Runnable changed=()->{
                                                        registering[0]=false;
                                                        display.accept("未提交。请核对原单和材料后重新预览。");
                                                    };
                                                    java.util.function.Consumer<org.json.JSONObject> verify=ipOrders.preview(order,name,
                                                        note->{if(!note.startsWith("原单预览")||note.contains("资料接收服务暂不可用"))changed.run();},
                                                        checked->{
                                                            if(!live.getAsBoolean()||!registering[0]||!shown.same(checked)){changed.run();return;}
                                                            display.accept("正在登记并查询原案，请勿重复提交。");
                                                            host.registerIp(member,checked,result->{
                                                                if(!live.getAsBoolean())return;
                                                                display.accept(result==null?"登记结果待核实，请刷新原订单，不要重复提交。":result);
                                                                confirmation.addView(button("刷新原订单",false,()->{
                                                                    if(!live.getAsBoolean())return;
                                                                    orderSheet.dismiss();open("company");
                                                                }),lp(-1,dp(44),6));
                                                            });
                                                        });
                                                    if(verify==null){changed.run();return;}
                                                    host.enterprise("services",null,null,latest->{
                                                        if(live.getAsBoolean())verify.accept(latest);
                                                        else registering[0]=false;
                                                    },changed);
                                                }).show();
                                        }),lp(-1,dp(44),6));
                                    });
                                    if(preview==null)return false;
                                    display.accept("正在核对原订单与申请资料…");
                                    progress.post(()->{
                                        if(live.getAsBoolean())
                                            host.enterprise("services",null,null,reply->{
                                                if(live.getAsBoolean())preview.accept(reply);
                                            },()->display.accept("原订单暂不可用，请重新核对。"));
                                    });
                                    return true;
                                }
                                public java.util.List<String> readLocalImage(android.graphics.Bitmap image){
                                    return host.readIpImage(image);
                                }
                            },(query,done)->host.lookupIp(member,ref,query,done));
                        if(form==null){failed.run();return;}
                        body.removeAllViews();body.addView(progress);body.addView(confirmation);body.addView(form,lp(-1,-2,8));
                        orderSheet.setOnDismissListener(ignored->{
                            previewRequest[0]=null;
                            progress.setText("");
                            ipOrders.leave(form);
                        });
                    }catch(org.json.JSONException bad){failed.run();}
                },failed);
            };
            body.addView(button("继续填写 · "+ref,false,start),lp(-1,-2,8));
        }
    }
    private void loadCompanyCatalogue(UnifiedMembership member,int ticket,LinearLayout box){
        java.util.function.BooleanSupplier visible=()->active("company")&&ticket==privateChoice&&
            "company".equals(companyDrawerRoute)&&box.getParent()==main;
        if(!visible.getAsBoolean()||member!=host.selectedCompany())return;
        box.removeAllViews();
        box.addView(text("正在读取企业服务…",14,INK,false));
        Runnable unavailable=()->{
            if(!visible.getAsBoolean())return;
            if(member!=host.selectedCompany()){companyUnavailable();return;}
            box.removeAllViews();
            box.addView(text("暂未取得企业服务目录。",14,INK,false));
            box.addView(button("重新读取",false,()->loadCompanyCatalogue(member,ticket,box)),lp(-2,dp(44),6));
        };
        host.enterprise("services",null,null,data->{
            if(!visible.getAsBoolean()||member!=host.selectedCompany())return;
            org.json.JSONObject prices=Boolean.FALSE.equals(data.opt("pricesAvailable"))?null:data.optJSONObject("prices");
            org.json.JSONArray rights=Boolean.FALSE.equals(data.opt("rightsAvailable"))?null:data.optJSONArray("items");
            String[] codes={"patent","copyright","trademark","geo"};
            String[] names={"专利申请","软著申请","商标申请","GEO 优化"};
            int[] glyph={0xf3d1,0xf263,0xf1f7,0xf3fb},colors={0xff14998b,0xff7259c5,0xff2074ae,0xff2673dc};
            box.removeAllViews();
            LinearLayout strip=null;
            int shown=0;
            for(int i=0;i<codes.length;i++){
                String code=codes[i],name=names[i];
                Object raw=prices==null?null:prices.opt(code);
                boolean priced=(raw instanceof Long||raw instanceof Integer)&&((Number)raw).longValue()>0;
                int records=0;
                for(int j=0;rights!=null&&j<rights.length();j++){
                    org.json.JSONObject item=rights.optJSONObject(j);
                    if(item!=null&&code.equals(item.opt("service")))records++;
                }
                if(!priced&&records==0)continue;
                String fee=priced?dualPriceFromFen(((Number)raw).longValue())+
                    ("geo".equals(code)?"/30天":"/件"):"暂未取得服务报价";
                String summary=rights==null?"暂未取得服务权益记录":"权益记录 "+records+" 条";
                if(shown%2==0){
                    strip=line();strip.setClipChildren(false);
                    box.addView(strip,lp(-1,-2,shown==0?0:14));
                }
                LinearLayout tile=col();
                tile.setPadding(dp(16),dp(16),dp(16),dp(16));
                tile.setBackground(bg(WHITE,20,0xffdbe7fa));cardShadow(tile,20,12,3,0x10243e63);
                tile.addView(uiLabel(name,17,INK,true),lp(-1,-2,0));
                tile.addView(new View(a),new LinearLayout.LayoutParams(-1,0,1));
                tile.addView(icon(glyph[i],24,colors[i]),lp(dp(26),dp(26),0));
                tap(tile,host.uiLanguage().copy(name),()->{
                    if(!visible.getAsBoolean()||member!=host.selectedCompany()||host.frozen())return;
                    LinearLayout body=col();
                    body.addView(text(member.company,15,INK,true));
                    body.addView(text(fee,16,BLUE,true),lp(-1,-2,10));
                    body.addView(text(summary,14,INK,false),lp(-1,-2,8));
                    if("copyright".equals(code)||"trademark".equals(code))offerIpOrders(body,member,code,rights,visible);
                    dialog(name,body);
                });
                LinearLayout.LayoutParams cell=weight(dp(114));
                if(shown%2==1)cell.setMarginStart(dp(14));
                strip.addView(tile,cell);shown++;
            }
            if(shown==0){unavailable.run();return;}
            if(shown%2!=0)strip.addView(new View(a),weight(dp(114)));
            if(shown<codes.length||prices==null||rights==null){
                box.addView(button("重新读取企业服务",false,()->loadCompanyCatalogue(member,ticket,box)),lp(-2,dp(44),8));
            }
        },unavailable);
    }
    private void companyOptimization(){
        UnifiedMembership member=host.selectedCompany();
        if(member==null||!member.localContent)return;
        int ticket=++privateChoice;
        companyDrawerRoute="optimization";
        main.removeAllViews();heading.setText("智能优化");
        row("返回企业主页",member.company,this::companyHome);
        String[] titles={"智能优化","新增系统","新增工具","系统报价"};
        String[] prompts={"描述你现在用的功能、遇到的问题和期望的效果。","新系统要解决什么问题？谁来使用？",
            "你想添加什么工具？需要接入哪个业务环节？","你希望报价包含哪些功能和服务？"};
        for(int i=0;i<titles.length;i++){
            String title=titles[i],key="optimization:"+i;
            LinearLayout panel=card(title);
            panel.addView(text(prompts[i],14,INK,false));
            panel.addView(button("进入对话",false,()->{
                if(ticket==privateChoice)businessTopic(member,key,title);
            }));
        }
    }
    private void businessTopic(UnifiedMembership member,String key,String label){
        if(member!=host.selectedCompany()||!member.localContent||!active("company"))return;
        String account=host.personalAccount();
        CompanyThread topic=null;
        for(CompanyThread existing:companyThreads)
            if(existing.belongs(account,member)&&key.equals(existing.businessKey)){topic=existing;break;}
        if(topic==null){
            topic=new CompanyThread(account,member,"awaiting-service",null,key,label);
            companyThreads.add(0,topic);
        }
        if(!topic.localSection()){choosePrivate(topic);return;}
        // This route is entered from the just-verified section_open response.
        if(!label.equals(topic.businessTitle)||host.frozen())return;
        privateChoice++;
        companyThread=topic;
        show("company-chat");
    }
    private String companyAmount(org.json.JSONObject data,String key)throws org.json.JSONException{
        Object amount=data.get(key);
        if(!(amount instanceof Integer||amount instanceof Long))throw new org.json.JSONException("Invalid amount");
        return "¥"+java.math.BigDecimal.valueOf(((Number)amount).longValue(),2).toPlainString();
    }
    private void companyService(String key,String title){
        UnifiedMembership member=host.selectedCompany();
        if(member==null||!title.equals(companyNavigation().get(key)))return;
        int ticket=++privateChoice;
        companyDrawerRoute=key;
        main.removeAllViews();heading.setText(title);
        row("返回企业主页",member.company,this::companyHome);
        TextView status=text("正在读取…",14,INK,false);main.addView(status);
        host.enterprise(key,null,null,result->{
            if(ticket!=privateChoice||member!=host.selectedCompany()||!key.equals(companyDrawerRoute))return;
            try{
                if(key.startsWith("section:")){
                    if(key.startsWith("section:local-default-v1-")){
                        if(!UnifiedMembership.localSection(result,key.substring(8))||!title.equals(result.opt("title")))
                            throw new org.json.JSONException("Section changed");
                        businessTopic(member,key,title);
                    }else businessTopic(member,"room:"+result.getString("chat"),result.getString("title"));
                    return;
                }
                if("enterprise_plan".equals(key)){
                    String summary="席位 "+result.getInt("seats")+" · 在用 "+result.getInt("employees")+
                        "\n基础维护费 "+companyAmount(result,"baseFee")+"\n席位费 "+companyAmount(result,"seatFee")+
                        "\n每月合计 "+companyAmount(result,"monthly")+"\n抵扣 "+companyAmount(result,"deduction")+
                        "\n应付 "+companyAmount(result,"due");
                    status.setText(summary);
                }else{
                    org.json.JSONArray items=result.getJSONArray("items"),pending=result.optJSONArray("meetingPending");
                    String summary=result.getString("period")+"\n本月合计 "+companyAmount(result,"total")+
                        "\n全部未结 "+companyAmount(result,"outstanding");
                    if(pending!=null)for(int i=0;i<pending.length();i++){
                        org.json.JSONObject item=pending.getJSONObject(i);
                        card("会议 AI · 用量待核").addView(text(item.getString("reference"),14,INK,false));
                    }
                    for(int i=0;i<items.length();i++){
                        org.json.JSONObject item=items.getJSONObject(i);
                        String reference=item.getString("reference");
                        String detail=reference+"\n应收 "+companyAmount(item,"billed")+" · 已付 "+
                            companyAmount(item,"paid")+"\n退款 "+companyAmount(item,"refunded");
                        card(item.optString("displayNo",reference)+" · "+item.getString("service")).addView(text(detail,14,INK,false));
                    }
                    status.setText(summary);
                    if(items.length()==0&&(pending==null||pending.length()==0))empty("本月暂无账单");
                }
                row("刷新",title,()->companyService(key,title));
            }catch(org.json.JSONException error){
                main.removeAllViews();row("返回企业主页",member.company,this::companyHome);
                empty("未能读取完整的"+title+"，请重新读取。");
                row("重新读取",title,()->companyService(key,title));
            }
        },()->{
            if(ticket!=privateChoice)return;
            if(member!=host.selectedCompany()){companyUnavailable();return;}
            status.setText("未能读取"+title+"，请重新核对企业授权。");
            row("重新读取企业授权",member.company,this::refreshCompanyAuthorization);
        });
    }
    private final List<CompanyThread> companyThreads=new ArrayList<>();
    private CompanyThread companyThread;
    private int privateChoice;
    private int privateWatch;
    private void choosePrivate(CompanyThread previous){
        choosePrivate(previous,null);
    }
    private void choosePrivate(CompanyThread previous,EmployeeRole employee){
        choosePrivate(previous,employee,null,()->true);
    }
    private void choosePrivate(CompanyThread previous,EmployeeRole employee,ConversationList.Entry entry,
                               java.util.function.BooleanSupplier originCurrent){
        UnifiedMembership member=host.selectedCompany();
        final String origin=page;
        final CompanyThread originalThread=companyThread;
        boolean inboxEntry="messages".equals(origin)&&previous!=null&&entry!=null;
        if(member==null||host.frozen()||!(inboxEntry||"company".equals(origin)||"company-chat".equals(origin)))return;
        if("company-chat".equals(origin)&&(originalThread==null||
                !originalThread.belongs(host.personalAccount(),member)))return;
        final int attempt=++privateChoice;
        final String account=host.personalAccount();
        final java.util.function.BooleanSupplier current=host.currentChat();
        final java.util.function.Supplier<UnifiedMembership.PrivateAccess> authority=host.privateAuthority(member,employee,previous);
        new Thread(()->{
            UnifiedMembership.PrivateAccess access=authority.get();
            a.runOnUiThread(()->{
                if(attempt!=privateChoice||!current.getAsBoolean()||!active(origin)||!originCurrent.getAsBoolean()||
                        originalThread!=companyThread||member!=host.selectedCompany())return;
                if(access!=UnifiedMembership.PrivateAccess.ALLOWED){
                    closePrivate(member,employee,access);
                    return;
                }
                if(previous!=null&&!previous.belongs(account,member))return;
                if(inboxEntry){
                    if(!companyThreads.contains(previous)||!previous.records.inboxRows().contains(entry))return;
                    previous.records.enter(entry);
                    if(previous.records.active!=entry)return;
                }
                companyThread=previous!=null?previous:new CompanyThread(account,member,"awaiting-service",employee);
                if(previous==null)companyThreads.add(0,companyThread);
                if(active("company-chat"))open("company-chat");else show("company-chat");
            });
        },"U1-private-authorization").start();
    }
    private void privateDenied(UnifiedMembership member){
        if(!member.sameGrant(host.selectedCompany()))return;
        leaveCustomerChat();host.releaseCompany();
        companyThreads.removeIf(item->item.belongs(host.personalAccount(),member));
        companyThread=null;
        open("company");
        android.widget.Toast.makeText(a,"企业私聊授权无法确认，已停止本次连接。",android.widget.Toast.LENGTH_LONG).show();
    }
    private void employeeDenied(UnifiedMembership member,EmployeeRole employee){
        if(!member.sameGrant(host.selectedCompany()))return;
        leaveCustomerChat();
        String account=host.personalAccount();
        companyThreads.removeIf(item->item.belongs(account,member)&&employee.sameGrant(item.employee));
        companyThread=null;host.releaseCompany();
        open("company");
        android.widget.Toast.makeText(a,"数字员工已停用或授权资料已变化，请重新选择。",android.widget.Toast.LENGTH_LONG).show();
    }
    private void closePrivate(UnifiedMembership member,EmployeeRole employee,UnifiedMembership.PrivateAccess access){
        if(access==UnifiedMembership.PrivateAccess.UNAVAILABLE){
            if(!member.sameGrant(host.selectedCompany()))return;
            // Do not render the draft again until choosePrivate verifies the same grant.
            leaveCustomerChat();host.releaseCompany();companyThread=null;
            open("company");
            android.widget.Toast.makeText(a,"暂时无法连接企业授权服务。请恢复网络后重新选择企业，核验后可继续原草稿。",
                android.widget.Toast.LENGTH_LONG).show();
        }else if(employee==null)privateDenied(member);else employeeDenied(member,employee);
    }
    private void companyChatDenied(CompanyThread thread,UnifiedMembership.PrivateAccess access){
        if(thread!=companyThread)return;
        closePrivate(thread.member,thread.employee,access);
    }
    private void watchPrivate(CompanyThread thread,java.util.function.BooleanSupplier current,
                              java.util.function.Supplier<UnifiedMembership.PrivateAccess> allowed){
        main.postDelayed(()->{
            if(!current.getAsBoolean()||thread!=companyThread)return;
            new Thread(()->{
                UnifiedMembership.PrivateAccess access=allowed.get();
                a.runOnUiThread(()->{
                    if(!current.getAsBoolean()||thread!=companyThread)return;
                    if(access!=UnifiedMembership.PrivateAccess.ALLOWED)companyChatDenied(thread,access);
                    else watchPrivate(thread,current,allowed);
                });
            },"U1-active-membership").start();
        },4000L);
    }
    private void companyActionRow(TextView... actions){
        LinearLayout line=line();
        int width=a.getResources().getDisplayMetrics().widthPixels-main.getPaddingLeft()-main.getPaddingRight();
        int used=0;
        for(TextView item:actions){
            item.setPadding(dp(12),dp(8),dp(12),dp(8));
            item.setMinHeight(dp(48));
            item.measure(View.MeasureSpec.makeMeasureSpec(Math.max(0,width),View.MeasureSpec.AT_MOST),
                View.MeasureSpec.makeMeasureSpec(0,View.MeasureSpec.UNSPECIFIED));
            if(used>0&&used+dp(10)+item.getMeasuredWidth()>width){
                main.addView(line,lp(-1,-2,10));line=line();used=0;
            }
            LinearLayout.LayoutParams cell=lp(-2,-2,0);
            if(used>0)cell.setMarginStart(dp(10));
            line.addView(item,cell);used+=cell.getMarginStart()+item.getMeasuredWidth();
        }
        main.addView(line,lp(-1,-2,10));
    }
    private void companyRows(String caption,String action){
        companyRows(caption,action,false);
    }
    private void companyRows(String caption,String action,boolean meetingPicker){
        UnifiedMembership member=host.selectedCompany();
        if(member==null){companyChooser();return;}
        companyDrawerRoute=action;
        int attempt=++privateChoice;
        String account=host.personalAccount();
        boolean history="chat_list".equals(action),applications="my_applications".equals(action);
        main.removeAllViews();scroll.scrollTo(0,0);
        companyLogo.setVisibility(View.GONE);
        host.uiLanguage().text(heading,history&&!meetingPicker?"聊天历史":caption);
        TextView back=uiLabel("工作区",15,BLUE,false);
        tap(back,host.uiLanguage().copy("返回企业主页"),this::companyHome);
        main.addView(back,lp(-1,dp(44),0));
        main.addView(uiLabel(history&&!meetingPicker?"聊天历史":caption,26,INK,true),lp(-1,-2,8));
        TextView refresh=button("刷新",false,()->companyRows(caption,action,meetingPicker));
        if(meetingPicker){
            companyActionRow(button("返回对话",false,this::resumeCompanyChat),refresh);
        }else if(history){
            TextView start=button("新建对话",true,()->choosePrivate(null));
            TextView services=button("企业服务",false,this::companyHome);
            if(member.canReadBills)
                companyActionRow(start,button("钱包与账单",false,()->companyService("bills","钱包与账单")),services);
            else companyActionRow(start,services);
            companyActionRow(button("我的应用",false,()->companyRows("我的应用","my_applications")),
                button("设置管理",false,()->show("settings")),refresh);
        }else if(applications){
            companyActionRow(button("返回聊天历史",false,()->companyRows("聊天历史","chat_list")),refresh);
        }else companyActionRow(button("返回企业主页",false,this::companyHome),refresh);
        TextView progress=uiLabel("正在读取…",14,INK,false);
        progress.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        main.addView(progress,lp(-1,-2,14));
        host.enterprise(action,null,null,result->{
            if(attempt!=privateChoice||member!=host.selectedCompany()||progress.getParent()!=main)return;
            boolean employeeDirectory="employee_directory".equals(action);
            if(history)loadSections(member,result);
            if(applications)useApplicationLinks(member,result);
            org.json.JSONArray items=result.optJSONArray(employeeDirectory?"employees":
                history?"chats":"applications");
            if(items==null||applications&&Boolean.FALSE.equals(result.opt("applicationsAvailable"))||
                    employeeDirectory&&!(result.opt("revision") instanceof Integer||result.opt("revision") instanceof Long)){
                host.uiLanguage().text(progress,"暂时无法读取此页数据，请重试。");return;
            }
            if(meetingPicker){
                org.json.JSONArray groups=new org.json.JSONArray();
                for(int i=0;i<items.length();i++){
                    org.json.JSONObject room=items.optJSONObject(i);
                    if(room!=null&&Boolean.TRUE.equals(room.opt("groupChat"))&&!room.optBoolean("external"))
                        groups.put(room);
                }
                if(groups.length()==0){
                    progress.setText("暂无可用的企业群聊。可返回对话邀请成员，或直接使用 AI 通话。");
                    return;
                }
                items=groups;
            }
            if(items.length()==0){
                host.uiLanguage().text(progress,applications?"暂无已授权应用。":history?"暂无聊天记录。":"暂无可对话的数字员工。");
                return;
            }
            main.removeView(progress);
            boolean incomplete=false,pinnedShown=false,regularShown=false;
            for(int i=0;i<items.length();i++){
                org.json.JSONObject item=items.optJSONObject(i);
                String field=history?"title":"name";
                if(item==null||!(item.opt(field) instanceof String)||item.optString(field).trim().isEmpty()){
                    incomplete=true;continue;
                }
                String label=item.optString(field);
                if(history){
                    boolean pinned=item.optBoolean("pinned",false)||item.optInt("pinned",0)>0;
                    if(pinned&&!pinnedShown){group("置顶");pinnedShown=true;}
                    if(!pinned&&!regularShown){group("聊天记录");regularShown=true;}
                    if(Boolean.TRUE.equals(item.opt("external"))){
                        row(label,"消息",()->show("messages"));continue;
                    }
                    try{
                        MessageInbox.Link target=new MessageInbox.Link(new org.json.JSONObject()
                            .put("chat",item.get("id")).put("org",member.org).put("member",member.id)
                            .put("company",member.company).put("role",member.role).put("grantRevision",member.revision)
                            .put("roomRevision",item.opt("roomRevision")==null?org.json.JSONObject.NULL:item.opt("roomRevision"))
                            .put("lastMessageAt",item.has("lastMessageAt")?item.get("lastMessageAt"):item.get("created")));
                        row(label,"›",()->{
                            if(host.frozen()||attempt!=privateChoice||member!=host.selectedCompany())return;
                            historyTarget=target;
                            launchMeetingFromHistory=meetingPicker;
                            try{show("messages");}finally{historyTarget=null;launchMeetingFromHistory=false;}
                        });
                    }catch(Exception invalid){incomplete=true;}
                    continue;
                }
                if(employeeDirectory&&(!(item.opt("id") instanceof String)||item.optString("id").isEmpty()||
                        !(item.opt("enabled") instanceof Boolean)||!(item.opt("canChat") instanceof Boolean))||
                        applications&&!(item.opt("active") instanceof Boolean)){
                    incomplete=true;continue;
                }
                String employeeId=employeeDirectory?item.optString("id",""):"";
                String displayLabel=label;
                boolean sameName=false;
                if(employeeDirectory&&!employeeId.isEmpty())for(int j=0;j<items.length();j++){
                    org.json.JSONObject other=items.optJSONObject(j);
                    if(j!=i&&other!=null&&label.equals(other.opt("name"))){
                        sameName=true;displayLabel=label+" · "+employeeId;break;
                    }
                }
                LinearLayout card=card(null);
                card.addView(text(displayLabel,17,INK,true),lp(-1,-2,0));
                if(employeeDirectory){
                    EmployeeRole employee=EmployeeRole.pick(result,employeeId);
                    if(employee==null&&item.optBoolean("enabled")&&item.optBoolean("canChat")){
                        card.addView(uiLabel("暂未取得岗位资料，请刷新。",14,INK,false));continue;
                    }
                    card.addView(employee==null?uiLabel(item.optBoolean("enabled")?"本人未授权":"已停用",14,INK,false):
                        text(employee.role+(employee.unit.isEmpty()?"":" · "+employee.unit),14,INK,false));
                    org.json.JSONArray limits=result.optJSONArray("limits");
                    org.json.JSONObject usage=limits==null?null:limits.optJSONObject(i);
                    if(!sameName&&usage!=null&&label.equals(usage.opt("name"))){
                        Object value=usage.opt("used");
                        boolean measured=(value instanceof Integer||value instanceof Long)&&((Number)value).longValue()>=0;
                        card.addView(text(host.uiLanguage().copy("本人已核用量")+" · "+
                            (measured?formatProTokens(((Number)value).longValue()):host.uiLanguage().copy("待核")),14,INK,false));
                    }
                    if(employee!=null){
                        CompanyThread previous=null;
                        for(CompanyThread thread:companyThreads)
                            if(thread.belongs(account,member)&&employee.sameGrant(thread.employee)){previous=thread;break;}
                        CompanyThread existing=previous;
                        String captionForAction=existing==null?"开始对话":"继续对话";
                        TextView entry=button(captionForAction,true,()->{
                            if(attempt==privateChoice&&member==host.selectedCompany())choosePrivate(existing,employee);
                        });
                        entry.setContentDescription(captionForAction+" · "+displayLabel+" · "+employee.role);
                        card.addView(entry);
                    }
                }
                if("my_applications".equals(action)){
                    boolean enabled=Boolean.TRUE.equals(item.opt("active"));
                    card.addView(uiLabel(enabled?"已授权":"未开通",14,INK,false));
                    String subject=item.opt("subject") instanceof String?item.optString("subject"):null;
                    if(enabled&&ApplicationWorkspace.validSubject(subject)){
                        TextView project=button("核对绑定项目",false,()->{
                            if(attempt==privateChoice&&member==host.selectedCompany())
                                openCompanyApplication(member,subject,label);
                        });
                        project.setContentDescription(host.uiLanguage().copy("核对绑定项目")+" · "+label);
                        card.addView(project);
                    }else if(enabled)incomplete=true;
                }
            }
            if(incomplete)empty("部分记录未能核对，请刷新。");
        },this::companyUnavailable);
    }
    private void openCompanyApplication(UnifiedMembership member,String subject,String label){
        int attempt=++privateChoice;
        main.removeAllViews();heading.setText(label);
        row("返回我的应用",member.company,()->companyRows("我的应用","my_applications"));
        TextView notice=text("正在核对应用绑定…",14,INK,false);
        main.addView(notice);
        host.openApplication(member,subject,route->{
            if(attempt!=privateChoice||member!=host.selectedCompany())return;
            notice.setText("已核对当前企业和成员的项目绑定。");
            LinearLayout details=card("应用与项目");
            details.addView(text("应用 "+label,14,INK,false));
            details.addView(text("项目 "+route.project,14,INK,false));
            details.addView(text("功能 "+route.feature,14,INK,false));
            details.addView(text("产品 "+route.product+" · 修订 "+route.revision,14,INK,false));
        },()->{
            if(attempt==privateChoice&&member==host.selectedCompany())
                notice.setText("未能确认应用绑定。请返回刷新授权后重试。");
        });
    }
    private boolean sharedHeaderWithoutDrawer(){
        return Arrays.asList("messages","settings","account","language","backup","appearance","updates").contains(page);
    }
    private void openCompanyNavigation(String route,String label){
        if(route.startsWith("application:")){
            UnifiedMembership member=host.selectedCompany();
            if(member==null||member!=applicationOwner||!label.equals(applicationLinks.get(route)))return;
            if(!active("company"))show("company");
            if(active("company")&&member==host.selectedCompany()){
                companyDrawerRoute=route;
                openCompanyApplication(member,route.substring("application:".length()),label);
            }
            return;
        }
        if("projects".equals(route)){
            enterpriseNavigation=true;
            if(!active("projects")&&!active("project"))show("projects");
            return;
        }
        if("company-chat-entry".equals(route)&&active("company-chat"))return;
        if("company".equals(route)&&active("company")){
            if("company-select".equals(companyDrawerRoute)){refreshCompanyAuthorization();return;}
            privateChoice++;companyHome();return;
        }
        if(!active("company"))show("company");
        if(!active("company")||"company".equals(route))return;
        if("company-select".equals(route)){companyChooser();return;}
        if(host.selectedCompany()==null)return;
        if("company-chat-entry".equals(route)){resumeCompanyChat();return;}
        if("optimization".equals(route)){companyOptimization();return;}
        if(route.startsWith("section:")||"enterprise_plan".equals(route)||"bills".equals(route)){
            companyService(route,label);return;
        }
        companyRows("my_applications".equals(route)?"我的应用":label,route);
    }
    private void newDrawerConversation(boolean enterprise){
        if(!enterprise){
            newChat();
            show("chat");
        }else{
            if(!active("company-chat")&&!active("company"))show("company");
            if((active("company")||active("company-chat"))&&host.selectedCompany()!=null)choosePrivate(null);
        }
    }
    private View navigationControl(){
        String label=navigationLabel();
        View control=circle(0xf479,label,this::drawer);
        workspaceNavigationControl=control;
        host.uiLanguage().description(control,label);
        return control;
    }

    private void unifiedHeader(LinearLayout top){
        top.removeAllViews();
        top.addView(navigationControl(),lp(dp(46),dp(46),0));
        TextView area=text("通用区",14,BLUE,false);area.setGravity(Gravity.CENTER);
        host.uiLanguage().text(area,"通用区");
        area.setSingleLine(true);area.setEllipsize(android.text.TextUtils.TruncateAt.END);
        tap(area,host.uiLanguage().copy("通用区"),()->openWorkspaceArea("home"));
        top.addView(area,lp(dp(57),dp(44),0));
        HorizontalScrollView shortcuts=new HorizontalScrollView(a);
        shortcuts.setFillViewport(true);
        LinearLayout actions=line();
        actions.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);
        shortcuts.addView(actions);
        top.addView(shortcuts,weight(dp(46)));
        String[] choices={"服务包","钱包","我的权益"},routes={"packages","wallet","my-benefits"};
        for(int i=0;i<routes.length;i++){
            String route=routes[i];
            if("packages".equals(route)&&"chat".equals(page)){
                LinearLayout gift=line();
                gift.setGravity(Gravity.CENTER);
                gift.setPadding(dp(7),0,dp(7),0);
                gift.setBackground(bg(0xffeef5ff,10,0xffd7e7ff));
                ImageView art=new ImageView(a);
                art.setImageResource(R.drawable.unified_pack_art);
                art.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
                gift.addView(art,lp(dp(24),dp(24),0));
                TextView caption=text(choices[i],14,0xff164e93,true);
                host.uiLanguage().text(caption,choices[i]);
                caption.setSingleLine(true);
                caption.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
                gift.addView(caption,lp(-2,-1,0));
                tap(gift,choices[i],()->show(route));
                host.uiLanguage().description(gift,choices[i]);
                actions.addView(gift,lp(-2,dp(44),0));
                shortcuts.addOnLayoutChangeListener((v,l,t,r,b,oldL,oldT,oldR,oldB)->{
                    int needed=gift.getPaddingLeft()+gift.getPaddingRight()+art.getMeasuredWidth();
                    needed+=(int)Math.ceil(android.text.Layout.getDesiredWidth(caption.getText(),caption.getPaint()));
                    for(int k=1;k<actions.getChildCount();k++)needed+=actions.getChildAt(k).getMeasuredWidth();
                    caption.setVisibility(needed>r-l?View.GONE:View.VISIBLE);
                });
                continue;
            }
            TextView link=text(choices[i],14,BLUE,false);
            link.setPadding(dp(7),0,dp(7),0);
            link.setSingleLine(true);
            tap(link,choices[i],()->show(route));
            host.uiLanguage().text(link,choices[i]);
            host.uiLanguage().description(link,choices[i]);
            actions.addView(link,lp(-2,dp(42),0));
        }
    }
    private Long benefitNumber(org.json.JSONObject source,String key){
        Object value=source==null?null:source.opt(key);
        return (value instanceof Integer||value instanceof Long)&&((Number)value).longValue()>=0
            ?Long.valueOf(((Number)value).longValue()):null;
    }
    private String benefitExpiry(Long seconds){
        if(seconds==null||seconds<=0||seconds>=253402300800L)return "—";
        return java.text.DateFormat.getDateTimeInstance(java.text.DateFormat.SHORT,java.text.DateFormat.SHORT)
            .format(new java.util.Date(seconds*1000L));
    }
    private void personalBenefits(){
        LinearLayout owner=root;
        TextView refresh=button("重新读取",false,()->open("my-benefits"));
        main.addView(refresh,lp(-2,dp(45),0));
        host.personalBenefits(data->{
            if(owner!=root||!active("my-benefits"))return;
            if(data.optBoolean("empty")&&data.isNull("coupon")&&data.isNull("invitationCoupons")&&data.isNull("walletVouchers")
                    &&data.isNull("newcomerVoucher")&&!Boolean.FALSE.equals(data.opt("invitationCouponsAvailable"))
                    &&!Boolean.FALSE.equals(data.opt("walletVouchersComplete"))
                    &&data.isNull("registrationECV")&&data.isNull("referralECV")&&data.isNull("serviceGifts")){
                empty("暂无记录");return;
            }
            WalletViewData ownVouchers=new WalletViewData();
            ownVouchers.readVouchers(data);
            couponSummary(false,ownVouchers);
            org.json.JSONObject coupon=data.optJSONObject("coupon");
            Long fen=benefitNumber(coupon,"remainingFen"),uses=benefitNumber(coupon,"remainingUses");
            Long expiry=benefitNumber(coupon,"expires");
            long now=System.currentTimeMillis()/1000L;
            String amount=fen!=null&&"CNY".equals(coupon.opt("currency"))
                ?"¥"+java.math.BigDecimal.valueOf(fen,2).toPlainString():"—";
            String availability=expiry!=null&&expiry>0&&expiry<=now?"已过期":
                coupon==null||!(coupon.opt("usable") instanceof Boolean)?"—":
                coupon.optBoolean("usable")?"可用":"不可用";
            ledger(card("新人礼抵扣券"),"剩余额度",amount,"剩余次数",uses==null?"—":uses.toString(),
                "有效期至",benefitExpiry(expiry),"状态",availability);
            org.json.JSONObject invites=data.optJSONObject("invitationCoupons");
            Long count=benefitNumber(invites,"count");
            if(count!=null&&!ownVouchers.invitationVouchersUnknown)ledger(card("邀请券"),"剩余张数",count.toString(),
                "最近到期",benefitExpiry(benefitNumber(invites,"nextExpiry")));
            Long registration=benefitNumber(data,"registrationECV"),referral=benefitNumber(data,"referralECV");
            ledger(card("生态权益值"),"注册 ECV",registration==null?"—":registration.toString(),
                "推荐 ECV",referral==null?"—":referral.toString());
            org.json.JSONArray gifts=data.optJSONArray("serviceGifts");
            for(int i=0;gifts!=null&&i<gifts.length();i++){
                org.json.JSONObject gift=gifts.optJSONObject(i);
                if(gift==null)continue;
                String key=gift.optString("key","");
                if(!"geo".equals(key)&&!"patent-research".equals(key))continue;
                org.json.JSONArray lots=gift.optJSONArray("lots");
                for(int j=0;lots!=null&&j<lots.length();j++){
                    org.json.JSONObject lot=lots.optJSONObject(j);
                    Long left=benefitNumber(lot,"remaining"),end=benefitNumber(lot,"expires");
                    if(left==null||left==0||end==null||end<=now||end>=253402300800L)continue;
                    boolean geo="geo".equals(key);
                    ledger(card(geo?"GEO 系统":"专利系统"),geo?"首月免费品牌数":"免费件数",
                        left.toString(),"有效期至",benefitExpiry(end));
                }
            }
        });
    }
    private MessageInbox.Link historyTarget;
    private boolean launchMeetingFromHistory;
    private void unifiedMessages(){
        host.uiLanguage().text(heading,"消息");
        new MessagePanel().mount();
    }
    private static final class DiscussionDraft{
        String text="";
        final Map<String,String> pending=new HashMap<>();
    }
    private final Map<String,DiscussionDraft> discussionDrafts=new HashMap<>();
    private String discussionDraftOwner;
    private java.util.function.BooleanSupplier discussionDraftSession;
    private final class MessagePanel{
        MessageInbox.Link requested=historyTarget;
        final MessageInbox.Link meetingRequest=launchMeetingFromHistory?historyTarget:null;
        final LinearLayout pageRoot=root,items=col();
        final String account=host.personalAccount();
        final java.util.function.BooleanSupplier sessionCurrent=host.currentChat();
        final EditText query=input("搜索名称或所属区域",false);
        final TextView status=text("",13,INK,false);
        final TextView reload=button("重新核对",false,this::refresh);
        final TextView more=button("加载更早的共享会话",false,this::more);
        List<UnifiedMembership> grants=Collections.emptyList();
        List<MessageInbox.Link> shared=Collections.emptyList();
        List<PersonalDiscussion> discussions=Collections.emptyList();
        boolean readingDiscussions,discussionsRead;
        String discussionProblem="";
        android.app.Dialog discussionWindow;
        String openDiscussionId;
        org.json.JSONArray sharedCursor;
        int sharedPages;
        boolean loading,selecting;
        String problem="";
        SharedRoomView sharedRoom;

        boolean current(){return active("messages")&&root==pageRoot&&sessionCurrent.getAsBoolean();}
        void mount(){
            if(!Objects.equals(account,discussionDraftOwner)||discussionDraftSession==null||
                !discussionDraftSession.getAsBoolean()){
                discussionDrafts.clear();
                discussionDraftOwner=account;
                discussionDraftSession=sessionCurrent;
            }
            main.addView(query,lp(-1,dp(47),5));
            main.addView(status,lp(-1,-2,5));
            main.addView(reload,lp(-1,dp(42),5));
            main.addView(items);
            main.addView(more,lp(-1,dp(42),8));
            query.addTextChangedListener(watch(value->render()));
            render();refresh();checkAgain();
        }
        void checkAgain(){
            items.postDelayed(()->{
                if(!current())return;
                refresh();checkAgain();
            },15000L);
        }
        void refresh(){
            refreshDiscussions();
            if(!current()||loading||selecting||host.frozen())return;
            loading=true;renderStatus();
            host.messageMemberships(available->{
                if(!current())return;
                if(!sameGrants(available)){grants=available;render();}
                MessageInbox.Link returning=takeMeetingReturn();
                if(requested!=null){returning=requested;requested=null;}
                if(returning!=null&&!overlayShowing()){
                    if(grantFor(returning)!=null)openShared(returning);
                    else android.widget.Toast.makeText(a,host.uiLanguage().copy("企业授权已变化，请重新选择。"),android.widget.Toast.LENGTH_LONG).show();
                }
                if(sharedRoom!=null&&sharedRoom.visible())sharedRoom.recheck();
                readShared(null,new ArrayList<>(),Math.max(1,sharedPages),0);
            },()->{
                if(!current())return;
                grants=Collections.emptyList();shared=Collections.emptyList();sharedCursor=null;loading=false;
                if(sharedRoom!=null&&sharedRoom.visible())sharedRoom.close();
                problem="暂时无法核对企业授权，相关记录已隐藏。";render();
            });
        }
        final class PersonalDiscussion{
            final String id,title,area;
            final long millis;
            PersonalDiscussion(org.json.JSONObject row)throws Exception{
                id=row.getString("id");title=row.getString("title");
                if(!id.matches("[a-f0-9]{32}")||title.trim().isEmpty())throw new java.io.IOException();
                String source=row.opt("area") instanceof String?row.optString("area").trim():"";
                area=source.isEmpty()?host.uiLanguage().copy("归属待核"):
                    "通用区".equals(source)?host.uiLanguage().copy("通用区"):source;
                long seconds=row.has("lastMessageAt")?row.getLong("lastMessageAt"):row.getLong("created");
                if(seconds<0||seconds>Long.MAX_VALUE/1000)throw new java.io.IOException();
                millis=seconds*1000;
            }
        }
        void refreshDiscussions(){
            if(!current()||readingDiscussions||host.frozen())return;
            readingDiscussions=true;
            Runnable failed=()->{
                discussions=Collections.emptyList();readingDiscussions=false;
                if(discussionWindow!=null&&discussionWindow.isShowing())discussionWindow.dismiss();
                discussionProblem="暂时无法读取受邀讨论。";render();
            };
            host.readPersonalDiscussions(null,0,this::current,result->{
                try{
                    List<PersonalDiscussion> found=new ArrayList<>();
                    org.json.JSONArray rooms=result.getJSONArray("chats");
                    for(int i=0;i<rooms.length();i++)found.add(new PersonalDiscussion(rooms.getJSONObject(i)));
                    if(discussionWindow!=null&&discussionWindow.isShowing()&&
                        found.stream().noneMatch(item->item.id.equals(openDiscussionId)))discussionWindow.dismiss();
                    discussionDrafts.keySet().removeIf(id->found.stream().noneMatch(item->item.id.equals(id)));
                    discussions=found;readingDiscussions=false;discussionsRead=true;discussionProblem="";render();
                }catch(Exception error){failed.run();}
            },failed);
        }
        void openDiscussion(PersonalDiscussion discussion){
            if(!current()||overlayShowing()||host.frozen())return;
            LinearLayout body=col();
            TextView state=text("正在核对讨论权限…",14,INK,false);
            LinearLayout transcript=col();
            TextView more=button("加载后续记录",false,()->{});
            more.setVisibility(View.GONE);
            body.addView(state);body.addView(transcript);
            body.addView(more,lp(-1,dp(44),8));
            DiscussionDraft draft=discussionDrafts.computeIfAbsent(discussion.id,id->new DiscussionDraft());
            EditText input=input("输入讨论消息",true);
            input.setText(draft.text);input.setEnabled(false);
            body.addView(input,lp(-1,dp(65),8));
            TextView send=button("发送",true,()->{});
            send.setEnabled(false);
            body.addView(send,lp(-1,dp(44),8));
            TextView sendStatus=text("",13,INK,false);
            sendStatus.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
            body.addView(sendStatus);
            input.addTextChangedListener(watch(value->draft.text=value));
            dialog(discussion.title,body);
            final android.app.Dialog window=overlay;
            discussionWindow=window;openDiscussionId=discussion.id;
            java.util.function.BooleanSupplier visible=()->current()&&overlay==window&&window.isShowing();
            final long[] after={0};
            final class ActivityState{
                boolean reading,sending,moreResults;
            }
            ActivityState activity=new ActivityState();
            Runnable failed=()->{
                activity.reading=false;activity.moreResults=false;after[0]=0;
                transcript.removeAllViews();more.setVisibility(View.GONE);
                input.setEnabled(false);send.setEnabled(false);
                state.setText("暂时无法核对讨论权限或读取记录，正在等待重试。");
            };
            Runnable fetch=()->{
                if(!visible.getAsBoolean()||activity.reading||activity.sending||host.frozen())return;
                activity.reading=true;
                more.setEnabled(false);
                send.setEnabled(false);
                host.readPersonalDiscussions(discussion.id,after[0],visible,result->{
                    try{
                        if(!discussion.id.equals(result.getString("chat")))throw new java.io.IOException();
                        org.json.JSONArray messages=result.getJSONArray("messages");
                        List<MessageInbox.Message> parsed=new ArrayList<>();
                        long last=after[0];
                        for(int i=0;i<messages.length();i++){
                            MessageInbox.Message message=new MessageInbox.Message(messages.getJSONObject(i));
                            if(message.seq<=last)throw new java.io.IOException();
                            parsed.add(message);last=message.seq;
                        }
                        boolean hasMore=result.getBoolean("more");
                        if(hasMore&&parsed.isEmpty())throw new java.io.IOException();
                        for(MessageInbox.Message message:parsed)transcript.addView(text(
                            (message.own?"我":message.author)+" · "+(message.content==null?"此消息暂不可用。":message.content),14,INK,false));
                        after[0]=last;
                        activity.reading=false;activity.moreResults=hasMore;
                        state.setText(transcript.getChildCount()==0?"暂无可读消息":discussion.area);
                        more.setVisibility(hasMore?View.VISIBLE:View.GONE);more.setEnabled(hasMore);
                        input.setEnabled(true);send.setEnabled(true);
                    }catch(Exception error){failed.run();}
                },failed);
            };
            send.setOnClickListener(view->{
                if(!visible.getAsBoolean()||host.frozen()||!send.isEnabled()||activity.reading||activity.sending)return;
                String content=input.getText().toString();
                if(content.trim().isEmpty()){sendStatus.setText("请输入讨论消息。");return;}
                if(content.getBytes(java.nio.charset.StandardCharsets.UTF_8).length>7000){
                    sendStatus.setText("当前讨论服务每条消息最多 7000 字节，原稿已保留。");return;
                }
                String request=draft.pending.computeIfAbsent(content,text->UUID.randomUUID().toString().replace("-",""));
                activity.sending=true;
                send.setEnabled(false);input.setEnabled(false);more.setEnabled(false);
                sendStatus.setText("正在发送…");
                host.sharePersonalDiscussion(discussion.id,content,request,visible,()->{
                    activity.sending=false;
                    draft.pending.remove(content);
                    input.setText("");
                    sendStatus.setText("已发送。");
                    fetch.run();
                },()->{
                    activity.sending=false;
                    sendStatus.setText("发送未确认，草稿已保留。可用同一请求重试。");
                    input.setEnabled(true);send.setEnabled(true);more.setEnabled(activity.moreResults);
                });
            });
            more.setOnClickListener(view->fetch.run());fetch.run();
            transcript.postDelayed(new Runnable(){
                @Override public void run(){
                    if(!visible.getAsBoolean())return;
                    if(!activity.moreResults)fetch.run();
                    transcript.postDelayed(this,15000L);
                }
            },15000L);
        }
        void more(){
            if(!current()||loading||selecting||host.frozen()||sharedCursor==null)return;
            loading=true;renderStatus();
            readShared(sharedCursor,new ArrayList<>(shared),1,sharedPages);
        }
        void readShared(org.json.JSONArray cursor,List<MessageInbox.Link> snapshot,int remaining,int completed){
            host.messageInbox(cursor,page->{
                if(!current())return;
                for(MessageInbox.Link candidate:page.items){
                    boolean known=false;
                    for(MessageInbox.Link old:snapshot)if(candidate.sameRoom(old)){known=true;break;}
                    if(!known)snapshot.add(candidate);
                }
                if(remaining>1&&page.next!=null){
                    readShared(page.next,snapshot,remaining-1,completed+1);
                    return;
                }
                boolean changed=!sameShared(snapshot);
                shared=snapshot;sharedCursor=page.next;sharedPages=completed+1;loading=false;problem="";
                if(changed||items.getChildCount()==0)render();else renderStatus();
            },()->{
                if(!current())return;
                shared=Collections.emptyList();sharedCursor=null;loading=false;
                problem="共享会话暂未同步。";render();
            });
        }
        boolean sameShared(List<MessageInbox.Link> incoming){
            if(incoming.size()!=shared.size())return false;
            for(int i=0;i<shared.size();i++)if(!shared.get(i).sameRecord(incoming.get(i)))return false;
            return true;
        }
        boolean sameGrants(List<UnifiedMembership> available){
            if(available.size()!=grants.size())return false;
            for(int i=0;i<grants.size();i++)
                if(!grants.get(i).sameGrant(available.get(i))||!grants.get(i).company.equals(available.get(i).company))return false;
            return true;
        }
        void renderStatus(){
            String business=selecting?"正在核对所选企业…":problem;
            if(!business.isEmpty()&&!discussionProblem.isEmpty()){
                host.uiLanguage().rawText(status,host.uiLanguage().copy(business)+"\n"+host.uiLanguage().copy(discussionProblem));
            }else{
                String notice=business.isEmpty()?discussionProblem:business;
                if(notice.isEmpty()&&sharedPages==0)notice="正在读取共享会话…";
                if(notice.isEmpty()&&!discussionsRead&&readingDiscussions)notice="正在读取受邀讨论…";
                host.uiLanguage().text(status,notice);
            }
            status.setVisibility(status.length()==0?View.GONE:View.VISIBLE);
            reload.setVisibility(problem.isEmpty()&&discussionProblem.isEmpty()?View.GONE:View.VISIBLE);
            reload.setEnabled(!selecting&&!loading);
            more.setVisibility(sharedCursor==null?View.GONE:View.VISIBLE);
            more.setEnabled(!selecting&&!loading);
        }
        UnifiedMembership grantFor(MessageInbox.Link link){
            for(UnifiedMembership member:grants)if(link.belongs(member))return member;
            return null;
        }
        String area(UnifiedMembership member){
            for(UnifiedMembership other:grants)
                if(!member.org.equals(other.org)&&member.company.equals(other.company))return member.company+" · "+member.org;
            return member.company;
        }
        String roomLabel(MessageInbox.Link item,java.util.Set<String> collisions){
            String suffix=item.chat.substring(Math.max(0,item.chat.length()-6));
            return host.uiLanguage().copy("企业共享会话")+" · "+
                (collisions.contains(item.org+"|"+suffix)?item.chat:suffix);
        }
        void render(){
            items.removeAllViews();renderStatus();
            String filter=query.getText().toString().trim().toLowerCase(Locale.ROOT);
            List<MessageRow> rows=new ArrayList<>();
            for(ConversationList.Entry entry:conversations.inboxRows())
                rows.add(new MessageRow(entry.title,host.uiLanguage().copy("通用区"),entry.latestMessageMillis,()->{
                    if(current()&&!selecting){conversations.rememberDraft();openConversation(entry);}
                }));
            for(CompanyThread thread:companyThreads){
                for(UnifiedMembership member:grants)if(thread.belongs(account,member)){
                    for(ConversationList.Entry entry:thread.records.inboxRows()){
                        // Do not disclose a role's name or topic until the original role grant is checked on open.
                        String title=thread.employee==null?entry.title:host.uiLanguage().copy("数字员工对话");
                        rows.add(new MessageRow(title,area(member),entry.latestMessageMillis,()->openEnterprise(thread,member,entry)));
                    }
                    break;
                }
            }
            Set<String> knownLabels=new HashSet<>(),collisions=new HashSet<>();
            for(MessageInbox.Link link:shared)if(grantFor(link)!=null){
                String key=link.org+"|"+link.chat.substring(Math.max(0,link.chat.length()-6));
                if(!knownLabels.add(key))collisions.add(key);
            }
            for(MessageInbox.Link link:shared){
                UnifiedMembership member=grantFor(link);
                if(member!=null){
                    String label=roomLabel(link,collisions);
                    rows.add(new MessageRow(label,area(member),link.millis(),()->openShared(link)));
                }
            }
            for(PersonalDiscussion discussion:discussions)
                if(shared.stream().noneMatch(link->link.chat.equals(discussion.id)&&grantFor(link)!=null))
                    rows.add(new MessageRow(discussion.title,discussion.area,discussion.millis,()->openDiscussion(discussion)));
            rows.sort((first,second)->Long.compare(second.millis,first.millis));
            for(MessageRow record:rows){
                if(!(record.title+" "+record.area).toLowerCase(Locale.ROOT).contains(filter))continue;
                String time=record.millis==0?"":" · "+
                    android.text.format.DateFormat.getMediumDateFormat(a).format(new Date(record.millis))+
                    " "+android.text.format.DateFormat.getTimeFormat(a).format(new Date(record.millis));
                LinearLayout item=col();
                item.addView(text(record.title,16,INK,true),lp(-1,-2,0));
                item.addView(text(record.area+time,13,BLUE,false),lp(-1,-2,6));
                item.setBackground(bg(WHITE,16,0xffdbe8ff));item.setPadding(dp(14),dp(14),dp(14),dp(14));
                tap(item,record.title+"，"+record.area+time,record.open);
                items.addView(item,lp(-1,-2,12));
            }
            if(items.getChildCount()==0&&!selecting&&problem.isEmpty()&&sharedPages>0&&
                discussionsRead&&discussionProblem.isEmpty()){
                String emptyLabel=filter.isEmpty()?"暂无消息":"暂无匹配的消息";
                items.addView(uiLabel(emptyLabel,14,INK,false),lp(-1,dp(52),12));
            }
        }
        void openEnterprise(CompanyThread thread,UnifiedMembership member,ConversationList.Entry entry){
            if(!current()||host.frozen()||selecting||!grants.contains(member)||!companyThreads.contains(thread)||
                !thread.records.inboxRows().contains(entry))return;
            selecting=true;renderStatus();
            host.selectMessageCompany(member,()->{
                if(!current())return;
                selecting=false;renderStatus();
                if(!thread.belongs(account,host.selectedCompany()))return;
                host.rememberCompany(member.org);
                choosePrivate(thread,thread.employee,entry,()->current()&&grants.contains(member));
            },()->{
                if(!current())return;
                selecting=false;grants=Collections.emptyList();
                problem="暂时无法核对所选企业授权，相关记录已隐藏。";render();
            });
        }
        void openShared(MessageInbox.Link link){
            UnifiedMembership member=grantFor(link);
            if(!current()||host.frozen()||selecting||member==null||overlayShowing())return;
            selecting=true;renderStatus();
            host.openMessageRoom(member,link,link.roomRevision,0,room->{
                if(!current())return;
                selecting=false;renderStatus();
                if(grantFor(link)==null)return;
                if(meetingRequest==link){
                    if(room.groupChat)openMeeting(link,room);
                    else{problem="所选会话已不是群聊，请重新选择。";renderStatus();}
                    return;
                }
                sharedRoom=new SharedRoomView(link,room);
                sharedRoom.mount();
            },()->{
                if(!current())return;
                selecting=false;
                problem="暂时无法核对所选共享会话。";render();
            });
        }
        final class SharedRoomView{
            final MessageInbox.Link link;
            final LinearLayout panel=col(),roomDetails=col(),content=col(),groupActions=col();
            final TextView next=button("加载后续记录",false,this::loadMore);
            final String revision,title;
            android.app.Dialog window;
            MessageInbox.Room page;
            boolean groupVerified;
            boolean reading;
            final LinearLayout questions=col();
            final List<String> personalHistory=new ArrayList<>();
            final java.util.Set<String> pendingQuestions=new java.util.HashSet<>();
            CustomerTurn questionTurn;
            volatile boolean questionsOpen;
            SharedRoomView(MessageInbox.Link link,MessageInbox.Room room){
                this.link=link;page=room;revision=room.revision;title=room.title;groupVerified=room.groupChat;
            }
            boolean visible(){return current()&&window!=null&&overlay==window&&window.isShowing();}
            void mount(){
                UnifiedMembership member=grantFor(link);
                if(member==null)return;
                roomDetails.addView(text(area(member),14,INK,false));
                groupActions.addView(button("会议通话",false,()->{
                    if(!visible()||reading||!groupVerified||grantFor(link)==null)return;
                    window.dismiss();
                    openMeeting(link,page);
                }),lp(-1,dp(44),8));
                groupActions.addView(button("本人问答（@AI）",false,this::openQuestions),lp(-1,dp(44),8));
                groupActions.addView(questions);
                groupActions.setVisibility(groupVerified?View.VISIBLE:View.GONE);
                roomDetails.addView(groupActions);
                roomDetails.addView(content);
                roomDetails.addView(next,lp(-1,dp(44),10));
                panel.addView(roomDetails);
                append(page);
                dialog(title,panel);window=overlay;
                View.OnAttachStateChangeListener lifetime=new View.OnAttachStateChangeListener(){
                    @Override public void onViewAttachedToWindow(View view){}
                    @Override public void onViewDetachedFromWindow(View view){close();}
                };
                pageRoot.addOnAttachStateChangeListener(lifetime);
                window.setOnDismissListener(ignored->{
                    pageRoot.removeOnAttachStateChangeListener(lifetime);
                    clearQuestions();
                    content.removeAllViews();
                });
            }
            void append(MessageInbox.Room room){
                if(room.messages.isEmpty()&&content.getChildCount()==0)
                    content.addView(text("暂无可读消息",14,INK,false));
                else if(!room.messages.isEmpty()&&page.after==0)content.removeAllViews();
                for(MessageInbox.Message entry:room.messages){
                    TextView message=text((entry.own?"本人":entry.author)+"\n"+
                        (entry.content==null?"消息正文暂不可读":entry.content),14,INK,false);
                    content.addView(message,lp(-1,-2,9));
                }
                page=room;next.setVisibility(room.more?View.VISIBLE:View.GONE);
            }
            void close(){
                clearQuestions();
                if(window!=null&&window.isShowing())window.dismiss();
                content.removeAllViews();
            }
            void recheck(){read(false);}
            void loadMore(){read(true);}
            void read(boolean append){
                if(!visible()||reading||host.frozen()||append&&!page.more)return;
                UnifiedMembership member=grantFor(link);
                if(member==null){close();return;}
                reading=true;next.setEnabled(false);
                // Leave pending history to the load button; at the end, fetch only new messages.
                boolean loadMessages=append||!page.more;
                host.openMessageRoom(member,link,revision,loadMessages?page.after:Long.MAX_VALUE,room->{
                    if(!visible())return;
                    reading=false;next.setEnabled(true);
                    if(grantFor(link)==null){close();return;}
                    groupVerified=room.groupChat;
                    if(!groupVerified)clearQuestions();
                    groupActions.setVisibility(groupVerified?View.VISIBLE:View.GONE);
                    if(loadMessages)append(room);
                },()->{
                    if(!visible())return;
                    close();problem="共享会话权限无法核对，已关闭。";renderStatus();
                });
            }

            void clearQuestions(){
                questionsOpen=false;
                if(questionTurn!=null)questionTurn.cancel();
                questionTurn=null;
                personalHistory.clear();
                pendingQuestions.clear();
                questions.removeAllViews();
            }
            void openQuestions(){
                if(!visible()||!groupVerified||grantFor(link)==null||host.frozen())return;
                if(questionsOpen){questions.setVisibility(questions.getVisibility()==View.VISIBLE?View.GONE:View.VISIBLE);return;}
                questionsOpen=true;
                questions.setVisibility(View.VISIBLE);
                TextView note=text("正在核对本人问答权限…",13,INK,false);
                questions.addView(note,lp(-1,-2,8));
                java.util.function.BooleanSupplier authority=host.personalGroupAuthority(link,page);
                new Thread(()->{
                    boolean approved=authority.getAsBoolean();
                    CustomerSettings.Selection model=null;
                    if(approved){
                        try{model=CustomerSettings.current(a,account);}
                        catch(Exception unavailable){/* Report missing access without switching models. */}
                    }
                    final CustomerSettings.Selection selected=model;
                    a.runOnUiThread(()->{
                        if(!visible()||!questionsOpen||note.getParent()!=questions)return;
                        if(!approved||!groupVerified||grantFor(link)==null||selected==null){
                            clearQuestions();
                            Toast.makeText(a,approved&&selected==null?"当前账号没有可用的本人模型。":"未能核对本群的本人问答权限。",Toast.LENGTH_LONG).show();
                            return;
                        }
                        showQuestions(note,selected);
                    });
                },"U1-personal-group-check").start();
            }
            void showQuestions(TextView note,CustomerSettings.Selection selected){
                UnifiedMembership owner=grantFor(link);
                if(owner==null){clearQuestions();return;}
                CustomerTurn.TopicUsage usage=new CustomerTurn.TopicUsage(a,account,owner,"group:"+link.chat,selected);
                bindTopicUsage(questions,usage,()->questionsOpen&&visible()&&groupVerified&&grantFor(link)!=null&&
                    CustomerSettings.isCurrent(a,account,selected));
                note.setText("仅本人可见 · 使用本人模型 "+selected.profile.model+" 计费。只发送本人问题和本次问答历史。");
                LinearLayout history=col();
                questions.addView(history);
                EditText draft=input("输入本人问题",true);
                draft.setSaveEnabled(false);
                draft.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
                questions.addView(draft,lp(-1,-2,8));
                TextView receipt=text("",13,INK,false);
                TextView ask=button("向 AI 提问",true,()->{});
                questions.addView(ask,lp(-1,dp(44),8));
                TextView stop=button("停止接收",false,()->{});
                questions.addView(stop,lp(-1,dp(44),8));
                questions.addView(receipt);
                Runnable paint=()->{
                    ask.setEnabled(questionTurn==null&&!draft.getText().toString().trim().isEmpty());
                    ask.setVisibility(questionTurn==null?View.VISIBLE:View.GONE);
                    stop.setVisibility(questionTurn==null?View.GONE:View.VISIBLE);
                };
                draft.addTextChangedListener(watch(value->paint.run()));
                paint.run();
                ask.setOnClickListener(view->{
                    if(!visible()||host.frozen()||questionTurn!=null||!questionsOpen)return;
                    if(!groupVerified||grantFor(link)==null||!CustomerSettings.isCurrent(a,account,selected)){
                        clearQuestions();return;
                    }
                    String question=draft.getText().toString();
                    if(question.trim().isEmpty())return;
                    if(isLocalTaskCommand(question)){receipt.setText("请在本人对话中执行任务命令。");return;}
                    String digest=DirectReceipt.key(question,Collections.emptyList());
                    if(!pendingQuestions.add(digest)){receipt.setText("上次提问仍待核对，本次未重复发送。");return;}
                    CustomerTurn turn=new CustomerTurn(a,account,selected,
                        ()->questionsOpen&&sessionCurrent.getAsBoolean(),host.personalGroupAuthority(link,page),this::close);
                    turn.meter=usage;turn.usageKind="群内本人问答";
                    questionTurn=turn;
                    draft.setEnabled(false);paint.run();
                    stop.setOnClickListener(ignored->{
                        if(questionTurn!=turn)return;
                        turn.cancel();questionTurn=null;
                        if(!turn.dispatched())pendingQuestions.remove(digest);
                        receipt.setText(turn.dispatched()?"已停止接收，原请求用量待核。":"已取消，未发送。");
                        draft.setEnabled(true);paint.run();
                    });
                    receipt.setText("正在核对权限并向本人模型提问…");
                    boolean[] received={false};
                    boolean stream=selected.profile.protocol!=CustomerTransport.Protocol.GEMINI||selected.profile.geminiStream();
                    turn.start(new ArrayList<>(personalHistory),question,stream,delta->{
                        if(!visible()||questionTurn!=turn)return;
                        if(!received[0]){receipt.setText("");received[0]=true;}
                        receipt.append(delta);
                    },result->{
                        if(!visible()||questionTurn!=turn)return;
                        questionTurn=null;
                        receipt.setText(DirectReceipt.describe(result,selected.profile.model));
                        String fragment=DirectReceipt.partial(result,selected.profile.model);
                        if(!fragment.isEmpty())receipt.append("\n"+fragment);
                        if(result.usage!=null)pendingQuestions.remove(digest);
                        if(DirectReceipt.complete(result,selected.profile.model)){
                            personalHistory.add(question);personalHistory.add(result.text);
                            history.addView(text(question,14,INK,true),lp(-1,-2,8));
                            history.addView(text(result.text,14,INK,false),lp(-1,-2,8));
                            draft.setText("");
                        }
                        draft.setEnabled(true);paint.run();
                    },failure->{
                        if(!visible()||questionTurn!=turn)return;
                        questionTurn=null;
                        if(!turn.dispatched())pendingQuestions.remove(digest);
                        receipt.setText(failure);draft.setEnabled(true);paint.run();
                    });
                });
            }
        }
    }
    private static final class MessageRow{
        final String title,area;
        final long millis;
        final Runnable open;
        MessageRow(String title,String area,long millis,Runnable open){
            this.title=title;this.area=area;this.millis=millis;this.open=open;
        }
    }
    static boolean isLocalTaskCommand(String draft){
        int start=0;
        while(start<draft.length()&&(Character.isWhitespace(draft.charAt(start))||
              Character.isSpaceChar(draft.charAt(start))))start++;
        int end=start;
        while(end<draft.length()&&!Character.isWhitespace(draft.charAt(end))&&
              !Character.isSpaceChar(draft.charAt(end)))end++;
        String token=java.text.Normalizer.normalize(draft.substring(start,end),java.text.Normalizer.Form.NFKC)
                .toLowerCase(java.util.Locale.ROOT);
        return token.matches("/(?:g|goal|swarm)(?:#[0-9]+)?");
    }

    private final class PendingPicker{
        final String account=host.personalAccount();
        final CompanyThread company=companyThread;
        final ConversationList.Entry entry;
        android.content.Intent returned;
        boolean done;
        PendingPicker(ConversationList.Entry entry){this.entry=entry;}
    }
    private PendingPicker pendingPicker;
    final CustomerToolPicker toolPicker=new CustomerToolPicker();
    private final java.util.WeakHashMap<ConversationList.Entry,String> textToolGrants=new java.util.WeakHashMap<>();
    boolean pickerOpen(){return pendingPicker!=null||iconPickerOwner!=null||toolPicker.open();}
    boolean blocksUpdate(){return pickerOpen()||overlayShowing()||meetingActive()||PersonalDrafts.busy();}
    void pickerResult(android.content.Intent data){
        if(pendingPicker==null)return;
        pendingPicker.done=true;pendingPicker.returned=data;finishPicker();
    }
    void finishPicker(){
        if(toolPicker.open()){
            root.setVisibility(View.VISIBLE);
            toolPicker.resume();
            return;
        }
        if(iconPickerOwner!=null){
            if(iconReturned&&host.currentChat().getAsBoolean())finishAppIcon();
            return;
        }
        final PendingPicker picker=pendingPicker;
        final java.util.function.BooleanSupplier current=host.currentChat();
        if(picker==null||!picker.done||!current.getAsBoolean())return;
        pendingPicker=null;
        final CompanyThread thread=picker.company;
        final ConversationList records=thread==null?conversations:thread.records;
        final String target=thread==null?"chat":"company-chat";
        if(picker.entry!=records.active||!picker.account.equals(host.personalAccount())||companyThread!=thread||!active(target)){
            open(thread==null?"home":"company");return;
        }
        if(thread!=null&&!thread.belongs(picker.account,host.selectedCompany())){open("company");return;}
        final java.util.function.Supplier<UnifiedMembership.PrivateAccess> authority=
            thread==null?null:host.privateAuthority(thread.member,thread.employee,thread);
        new Thread(()->{
            UnifiedMembership.PrivateAccess before=authority==null?UnifiedMembership.PrivateAccess.ALLOWED:authority.get();
            if(before!=UnifiedMembership.PrivateAccess.ALLOWED){
                a.runOnUiThread(()->{if(current.getAsBoolean())companyChatDenied(thread,before);});return;
            }
            java.util.function.BooleanSupplier valid=()->current.getAsBoolean()&&
                (thread==null||thread.belongs(picker.account,host.selectedCompany()));
            List<CustomerFiles.Item> read=null;
            try{
                if(valid.getAsBoolean())read=picker.returned==null?Collections.emptyList():
                    CustomerFiles.read(a,picker.returned,valid);
            }catch(java.io.IOException|RuntimeException unchecked){/* One invalid item rejects the entire batch. */}
            final List<CustomerFiles.Item> items=read;
            UnifiedMembership.PrivateAccess after=authority==null?UnifiedMembership.PrivateAccess.ALLOWED:authority.get();
            if(after!=UnifiedMembership.PrivateAccess.ALLOWED){
                a.runOnUiThread(()->{if(current.getAsBoolean())companyChatDenied(thread,after);});return;
            }
            a.runOnUiThread(()->{
                if(!current.getAsBoolean()||thread!=companyThread||picker.entry!=records.active)return;
                if(items==null)picker.entry.receipt="无法读取附件，请重新选择。";
                else if(!items.isEmpty()){
                    picker.entry.documents.addAll(items);
                    if(thread==null)keepPersonalDraft(picker.entry);
                    picker.entry.receipt="已选择 "+picker.entry.documents.size()+" 个附件，仅本轮发送。";
                }
                open(target);
            });
        },"U1-read-selection").start();
    }
    private Runnable cancelSavedDirectSend;
    private void leaveCustomerChat(){
        privateChoice++;
        if(cancelSavedDirectSend!=null)cancelSavedDirectSend.run();
    }
    private void keepPersonalDraft(ConversationList.Entry entry){
        conversations.keepText(entry,!entry.asked.isEmpty()&&
                entry.asked.contains(DirectReceipt.key(entry.draft,Collections.emptyList())));
    }
    private final Map<ConversationList.Entry,CustomerSettings.ModelChoice> topicModels=new java.util.WeakHashMap<>();
    private final Set<String> missingTopicModels=new HashSet<>();
    private final Map<ConversationList.Entry,Map<String,String>> pendingTyping=new java.util.WeakHashMap<>();
    private void directComposer(EditText field,LinearLayout compose,TextView freeButton){
        final CompanyThread thread=companyThread;
        final ConversationList conversations=thread==null?this.conversations:thread.records;
        final ConversationList.Entry entry=conversations.active;
        final View frame=root;
        final boolean personal=thread==null&&conversations.ordinary(entry);
        final CustomerSettings.ModelChoice choice=topicModels.get(entry);
        field.setSaveEnabled(false);
        field.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        final String account=host.personalAccount();
        final java.util.function.BooleanSupplier current=host.currentChat();
        if(thread!=null){
            final int watch=++privateWatch;
            watchPrivate(thread,()->privateWatch==watch&&root==frame&&current.getAsBoolean(),
                          host.privateAuthority(thread.member,thread.employee,thread));
        }
        // Text entered while storage is loading belongs to this topic and selection.
        final String earlyScope=choice==null?entry.customerBinding:choice.draftScope();
        final Map<String,String> earlyDrafts=pendingTyping.computeIfAbsent(entry,k->new java.util.HashMap<>());
        if(earlyDrafts.containsKey(earlyScope)){
            field.setText(earlyDrafts.get(earlyScope));field.setSelection(field.length());
        }
        android.text.TextWatcher typing=watch(value->{
            if(root!=frame||!current.getAsBoolean()||thread!=companyThread||entry!=conversations.active)return;
            if(value.isEmpty())earlyDrafts.remove(earlyScope);else earlyDrafts.put(earlyScope,value);
        });
        field.addTextChangedListener(typing);
        TextView loading=text("正在读取草稿…",13,INK,false);compose.addView(loading,lp(-1,dp(44),0));
        new Thread(()->{
            if(!current.getAsBoolean())return;
            CustomerSettings.Selection selection=null;
            if(personal||thread!=null&&choice!=null){
                try{selection=CustomerSettings.forChat(a,account,choice);}
                catch(Exception unavailable){/* Keep existing drafts untouched. */}
            }
            final CustomerSettings.Selection result=selection;
            final boolean unbound=personal&&choice==null&&result==null&&CustomerSettings.isUnbound(account);
            PersonalDrafts restored=null;
            Map<UUID,String> originals=Collections.emptyMap();
            if(personal&&(result!=null||unbound)&&current.getAsBoolean()){
                try{restored=PersonalDrafts.open(a,account,result);}
                catch(Exception unavailable){/* Keep the original file untouched until it can be read. */}
                if(result!=null&&restored!=null&&current.getAsBoolean()){
                    try{originals=PersonalDrafts.originals(a,account,result);}
                    catch(Exception unavailable){originals=null;}
                }
            }
            final PersonalDrafts local=restored;
            final Map<UUID,String> saved=originals;
            a.runOnUiThread(()->{
                if(!current.getAsBoolean()||thread!=companyThread||conversations.active!=entry||root!=frame)return;
                if(freeButton!=null){
                    boolean selected=result!=null&&result.profile.freeZone();
                    freeButton.setSelected(selected);
                    freeButton.setTextColor(selected?WHITE:SECONDARY_INK);
                    freeButton.setBackground(bg(selected?0xff175bbf:WHITE,10,selected?0:0xffb6cfff));
                    freeButton.setEnabled(true);
                    freeButton.setOnClickListener(v->{
                        if(current.getAsBoolean()&&root==frame&&companyThread==null&&conversations.active==entry)
                            showTopicModels(entry,result,true);
                    });
                }
                if(result!=null&&!CustomerSettings.isCurrent(a,account,result)){open(thread==null?"chat":"company");return;}
                if(unbound&&!CustomerSettings.isUnbound(account)){open("chat");return;}
                if(thread!=null&&!thread.belongs(account,host.selectedCompany())){
                    show("company");return;
                }
                compose.removeView(loading);
                field.removeTextChangedListener(typing);
                boolean editing=field.hasFocus();
                // Only an explicitly selected first model can take an unbound draft.
                // Never transfer a previous model's conversation or documents.
                boolean firstChoice=personal&&choice!=null&&choice.matches(result)&&"".equals(entry.customerBinding);
                String unboundText=firstChoice?entry.draft:"";
                List<CustomerFiles.Item> unboundFiles=firstChoice?new ArrayList<>(entry.documents):Collections.emptyList();
                if(personal)entry.selectConnection(result!=null?result.binding:unbound?"":"!unreadable",result==null?null:result.revision);
                if(thread==null){
                    conversations.useDrafts(local,()->a.runOnUiThread(()->{
                        if(current.getAsBoolean()&&conversations.local==local)
                            Toast.makeText(a,"本机草稿未保存，请检查存储后重试。",Toast.LENGTH_LONG).show();
                    }));
                    if(firstChoice&&local!=null&&entry.canLoadOriginal()&&entry.messages.isEmpty()&&entry.asked.isEmpty()&&
                       (!unboundText.isEmpty()||!unboundFiles.isEmpty())){
                        entry.draft=unboundText;
                        entry.documents.addAll(unboundFiles);
                        keepPersonalDraft(entry);
                        entry.receipt="草稿已载入，未发送。请核对后点发送。";
                    }
                    if(personal&&local==null)entry.receipt="暂时无法读取本机草稿，文字仅暂存。请重开聊天重试。";
                }
                String early=earlyDrafts.get(earlyScope);
                boolean sameSelection=choice!=null?choice.matches(result):
                    earlyScope==null||java.util.Objects.equals(earlyScope,entry.customerBinding);
                if(early!=null&&entry.draft.isEmpty()&&sameSelection){
                    entry.draft=early;earlyDrafts.remove(earlyScope);
                    if(thread==null)keepPersonalDraft(entry);
                }
                if(!entry.draft.contentEquals(field.getText())){
                    field.setText(entry.draft);field.setSelection(field.length());
                }
                if(!entry.messages.isEmpty()){
                    if(main.getChildCount()>1)main.removeViews(1,main.getChildCount()-1);
                    for(int i=0;i<entry.messages.size();i++){
                        if(i%2==0)outgoing(entry.messages.get(i));else incoming(entry.messages.get(i));
                    }
                    ScrollView timeline=scroll;
                    timeline.post(()->{if(root==frame)timeline.scrollTo(0,main.getHeight());});
                }
                field.addTextChangedListener(watch(value->{
                    if(!current.getAsBoolean()||root!=frame||thread!=companyThread||entry!=conversations.active)return;
                    entry.draft=value;
                    if(thread==null)keepPersonalDraft(entry);
                }));
                if(earlyDrafts.containsKey(earlyScope)){
                    TextView restore=button("追加刚输入的文字",false,()->{});
                    restore.setOnClickListener(v->{
                        if(!current.getAsBoolean()||root!=frame||thread!=companyThread||entry!=conversations.active||
                            !field.isEnabled()||entry.sending)return;
                        String savedText=earlyDrafts.remove(earlyScope);
                        if(savedText!=null)field.append((field.length()==0?"":"\n")+savedText);
                        compose.removeView(restore);
                    });
                    compose.addView(restore,lp(-1,-2,4));
                }
                directControls(field,compose,entry,result,saved);
                if(editing)field.requestFocus();
            });
        },"U1-load-draft").start();
    }
    private static final class ChatDraftInput extends EditText {
        private TextView sendAction;
        ChatDraftInput(android.content.Context context){super(context);}
        @Override public android.view.inputmethod.InputConnection onCreateInputConnection(android.view.inputmethod.EditorInfo info){
            android.view.inputmethod.InputConnection connection=super.onCreateInputConnection(info);
            if(connection!=null&&sendAction!=null&&isEnabled()){
                info.imeOptions=(info.imeOptions & ~(android.view.inputmethod.EditorInfo.IME_MASK_ACTION |
                    android.view.inputmethod.EditorInfo.IME_FLAG_NO_ENTER_ACTION)) |
                    android.view.inputmethod.EditorInfo.IME_ACTION_SEND;
            }
            return connection;
        }
    }
    private static boolean composingChatDraft(EditText field){
        android.text.Editable value=field.getText();
        return android.view.inputmethod.BaseInputConnection.getComposingSpanStart(value)>=0 &&
            android.view.inputmethod.BaseInputConnection.getComposingSpanEnd(value)>=0;
    }
    private void bindChatDraftKeys(EditText field,TextView send){
        if(field instanceof ChatDraftInput)((ChatDraftInput)field).sendAction=send;
        Runnable keyboardSend=()->{
            if(!host.frozen()&&field.isAttachedToWindow()&&field.hasFocus()&&
                field.isEnabled()&&send.isEnabled()&&!overlayShowing()&&!composingChatDraft(field))
                send.performClick();
        };
        field.setOnEditorActionListener((v,action,event)->{
            if(event!=null||action!=android.view.inputmethod.EditorInfo.IME_ACTION_SEND)return false;
            keyboardSend.run();
            return true;
        });
        field.setOnKeyListener(new View.OnKeyListener(){
            private boolean intercepted;
            @Override public boolean onKey(View view,int key,KeyEvent event){
                if(key!=KeyEvent.KEYCODE_ENTER&&key!=KeyEvent.KEYCODE_NUMPAD_ENTER)return false;
                if(event.getAction()==KeyEvent.ACTION_UP){
                    boolean consumed=intercepted;
                    intercepted=false;
                    return consumed;
                }
                if(event.getAction()!=KeyEvent.ACTION_DOWN)return false;
                if(event.getRepeatCount()==0)intercepted=false;
                if(!field.isEnabled()||composingChatDraft(field)||(event.getFlags()&KeyEvent.FLAG_SOFT_KEYBOARD)!=0)
                    return false;
                if(event.hasModifiers(KeyEvent.META_SHIFT_ON)){
                    android.text.Editable value=field.getText();
                    int start=field.getSelectionStart(),end=field.getSelectionEnd();
                    if(start<0||end<0)return false;
                    value.replace(Math.min(start,end),Math.max(start,end),"\n");
                    android.text.Selection.setSelection(value,Math.min(start,end)+1);
                }else if(event.hasNoModifiers()){
                    if(event.getRepeatCount()==0)keyboardSend.run();
                }else return false;
                intercepted=true;
                return true;
            }
        });
    }
    private void showTopicModels(ConversationList.Entry entry,CustomerSettings.Selection selection,boolean free){
        if(free&&companyThread!=null)return;
        if(entry.sending||pendingPicker!=null||host.frozen()||overlayShowing())return;
        String account=host.personalAccount();
        View frame=root;
        java.util.function.BooleanSupplier signedIn=host.currentChat();
        if(!signedIn.getAsBoolean())return;
        LinearLayout body=col();
        final CompanyThread origin=companyThread;
        final ConversationList records=origin==null?conversations:origin.records;
        final java.util.function.Supplier<UnifiedMembership.PrivateAccess> authority=origin==null?null:
            host.privateAuthority(origin.member,origin.employee,origin);
        TextView note=text(free?"正在读取 Claw 免费专区…":"正在读取本人可用的模型…",14,INK,false);
        body.addView(note);
        dialog(free?"选模型 · 免费算力":"选模型",body);
        Dialog window=overlay;
        CustomerSettings.Directory directory=new CustomerSettings.Directory();
        window.setOnDismissListener(ignored->directory.close());
        java.util.function.BooleanSupplier visible=()->overlay==window&&window.isShowing()&&root==frame&&
            signedIn.getAsBoolean()&&active(origin==null?"chat":"company-chat")&&companyThread==origin&&entry==records.active&&
            (origin==null?records.ordinary(entry):origin.belongs(account,host.selectedCompany()))&&
            !entry.sending&&pendingPicker==null&&!host.frozen();
        Runnable retry=()->{
            if(!visible.getAsBoolean())return;
            window.dismiss();
            showTopicModels(entry,selection,free);
        };
        if(origin==null){
            Runnable switchZone=()->{
                if(!visible.getAsBoolean())return;
                window.dismiss();
                showTopicModels(entry,selection,!free);
            };
            if(!free)body.addView(button("免费算力",false,switchZone),lp(-1,-2,8));
            if(free)body.addView(button("查看其他授权模型",false,switchZone),lp(-1,-2,8));
        }
        new Thread(()->{
            try{
                List<CustomerSettings.ModelChoice> choices=directory.choices(a,account,signedIn,free);
                a.runOnUiThread(()->{
                    if(!visible.getAsBoolean())return;
                    // Only an explicit, successful read of this zone can invalidate its selected model.
                    boolean removed=false;
                    if(selection!=null&&selection.profile.freeZone()==free&&selection.profile.hasClawDirectory()&&
                            CustomerSettings.isCurrent(a,account,selection)){
                        if(choices.stream().anyMatch(candidate->candidate.matches(selection)))
                            missingTopicModels.remove(selection.binding);
                        else if(!directory.failed&&(!choices.isEmpty()||directory.empty)){
                            missingTopicModels.add(selection.binding);removed=true;
                        }
                    }
                    if(choices.isEmpty()){
                        note.setText((removed?"原模型已不在可用目录中。":directory.failed?"模型目录读取失败，请重新读取。":
                            directory.empty?"当前授权目录没有可用模型。":
                            free?"此账号在本机尚无免费算力授权，可查看其他授权模型。":
                            "此账号在本机尚无可用模型授权。")+"未发送，草稿和附件已保留。");
                        body.addView(button("重新读取",true,retry),lp(-1,-2,8));
                        return;
                    }
                    note.setText(free?"Claw 免费专区，仅切换本话题。草稿、附件和历史分别保留。":origin==null?"仅切换本话题。各模型的草稿、附件和历史分别保留。":
                        "尚未接通企业额度。可明确选择本人已授权的模型开新私聊，由本人连接计费，原话题内容不会转交。");
                    if(removed)note.append("\n原模型已不在可用目录中，请重新选择。原稿已保留。");
                    if(directory.failed||directory.empty){
                        note.append(directory.failed?"\n部分连接的目录暂不可用。":"\n部分连接未返回可用模型。");
                        body.addView(button("重新读取",false,retry),lp(-1,-2,8));
                    }
                    for(CustomerSettings.ModelChoice choice:choices){
                        boolean selected=choice.matches(selection)&&CustomerSettings.isCurrent(a,account,selection);
                        String label=choice.model+" · "+choice.destination;
                        if(choices.stream().anyMatch(other->other!=choice&&choice.model.equals(other.model)&&
                                choice.destination.equals(other.destination)))
                            label+=" · 连接 "+choice.connection;
                        final String destination=label;
                        TextView option=button((selected?"当前已选 · ":"")+label,selected,()->{
                            if(!visible.getAsBoolean())return;
                            if(selected){window.dismiss();return;}
                            Runnable apply=()->{
                            if(!visible.getAsBoolean())return;
                            for(int i=1;i<body.getChildCount();i++)body.getChildAt(i).setEnabled(false);
                            note.setText("正在核对所选模型…");
                            new Thread(()->{
                                try{
                                    CustomerSettings.Selection checked=CustomerSettings.forChat(a,account,choice);
                                    UnifiedMembership.PrivateAccess grant=authority==null?UnifiedMembership.PrivateAccess.ALLOWED:authority.get();
                                    a.runOnUiThread(()->{
                                        if(!visible.getAsBoolean())return;
                                        if(grant!=UnifiedMembership.PrivateAccess.ALLOWED){
                                            window.dismiss();companyChatDenied(origin,grant);return;
                                        }
                                        if(!choice.matches(checked)||!CustomerSettings.isCurrent(a,account,checked)){
                                            note.setText("模型连接已变化，请关闭后重新选择。");return;
                                        }
                                        if(origin!=null){
                                            CompanyThread fresh=new CompanyThread(account,origin.member,checked.revision,origin.employee,
                                                origin.businessKey,origin.businessTitle);
                                            topicModels.put(fresh.records.active,choice);
                                            companyThreads.add(0,fresh);
                                            window.dismiss();companyThread=fresh;open("company-chat");return;
                                        }
                                        topicModels.put(entry,choice);
                                        window.dismiss();
                                        open("chat");
                                    });
                                }catch(Exception failure){
                                    a.runOnUiThread(()->{
                                        if(visible.getAsBoolean())note.setText("无法核对该模型，请关闭后重新选择。");
                                    });
                                }
                            },"U1-select-model").start();
                            };
                            if(origin==null){
                                if(!"".equals(entry.customerBinding)||entry.draft.isEmpty()&&entry.documents.isEmpty()){
                                    apply.run();return;
                                }
                                body.removeAllViews();body.addView(note);
                                note.setText(destination+"\n将未连接时的草稿和 "+entry.documents.size()+
                                    " 个附件载入该模型的空白对话。不会覆盖已有内容，仍需手动发送。");
                                body.addView(button("选择并载入草稿",true,apply),lp(-1,-2,8));
                                body.addView(button("取消",false,window::dismiss),lp(-1,-2,8));
                                return;
                            }
                            body.removeAllViews();body.addView(note);
                            note.setText(origin.member.company+" · "+destination+
                                "\n使用本人的模型连接，由本人连接计费，不扣企业额度。仅发送新私聊中你主动提交的内容"+
                                (origin.employee==null?"。":"及数字员工的名称、岗位和部门。")+
                                "不复制旧记录、草稿或附件。");
                            body.addView(button("确认使用本人连接并新建私聊",true,apply),lp(-1,-2,8));
                            body.addView(button("取消",false,window::dismiss),lp(-1,-2,8));
                        });
                        option.setSingleLine(false);
                        option.setMinHeight(dp(44));
                        body.addView(option,lp(-1,-2,8));
                    }
                });
            }catch(Exception unavailable){
                a.runOnUiThread(()->{
                    if(!visible.getAsBoolean())return;
                    note.setText((free?"暂未取得免费模型。":"暂时无法读取当前账号的模型。")+"未发送，草稿和附件已保留。");
                    body.addView(button("重新读取",true,retry),lp(-1,-2,8));
                });
            }
        },"U1-model-choices").start();
    }
    private void directControls(EditText field,LinearLayout compose,ConversationList.Entry entry,
            CustomerSettings.Selection selection,Map<UUID,String> originals){
        final CompanyThread thread=companyThread;
        final ConversationList conversations=thread==null?this.conversations:thread.records;
        final String chatPage=thread==null?"chat":"company-chat";
        LinearLayout inputRow=line();
        inputRow.setGravity(Gravity.CENTER_VERTICAL);
        inputRow.setMinimumHeight(dp(56));
        inputRow.setBackground(bg(WHITE,28,0xffdce4f1));
        inputRow.setPadding(dp(6),0,dp(6),0);
        compose.setClipChildren(false);
        cardShadow(inputRow,28,14,3,0x0f1a426d);
        TextView attach=icon(0xf64d,25,0xff14447e);
        inputRow.addView(attach,lp(dp(48),dp(48),0));
        Runnable selectFiles=()->{
            if(entry.sending||pickerOpen()||host.frozen()||!active(chatPage)||entry!=conversations.active)return;
            pendingPicker=new PendingPicker(entry);
            try{a.startActivityForResult(CustomerFiles.intent(),2462);}
            catch(android.content.ActivityNotFoundException|SecurityException unavailable){
                pendingPicker=null;entry.receipt="无法打开本机文件选择器。";open(chatPage);
            }
        };
        tap(attach,"附件与本机工具",()->{
            if(entry.sending||pickerOpen()||host.frozen()||!active(chatPage)||entry!=conversations.active)return;
            if(selection==null){selectFiles.run();return;}
            boolean enabled=selection.revision.equals(textToolGrants.get(entry));
            new android.app.AlertDialog.Builder(a).setItems(new String[]{"选择本轮附件",
                enabled?"关闭本机文本工具":"启用本机文本工具（每次选档并确认）"},(d,index)->{
                if(entry.sending||pickerOpen()||!active(chatPage)||entry!=conversations.active||
                    !CustomerSettings.isCurrent(a,host.personalAccount(),selection))return;
                if(index==0){selectFiles.run();return;}
                if(enabled)textToolGrants.remove(entry);else textToolGrants.put(entry,selection.revision);
                open(chatPage);
            }).show();
        });
        compose.removeView(field);
        compose.setBackground(null);
        compose.setPadding(dp(10),dp(6),dp(10),dp(8));
        field.setPadding(dp(4),0,dp(4),0);
        field.setGravity(Gravity.CENTER_VERTICAL|Gravity.START);
        field.setTextSize((a.getResources().getConfiguration().screenWidthDp<=360?15:16)*scale());
        lineHeight(field,22);
        field.setMinHeight(dp(46));field.setMaxLines(5);
        field.setVerticalScrollBarEnabled(true);
        inputRow.addView(field,weight(-2));
        LinearLayout controls=line();
        final boolean modelReady=selection!=null&&(thread==null?conversations.ordinary(entry)&&conversations.local!=null:
            thread.belongs(host.personalAccount(),host.selectedCompany())&&thread.revision.equals(selection.revision)&&
                topicModels.get(entry)!=null&&topicModels.get(entry).matches(selection));
        String connectionStatus=modelReady?(selection.profile.freeZone()?"免费算力 · ":thread==null?"当前模型：":"本人连接计费 · ")+selection.profile.model:thread!=null?
            "暂无企业模型。点「选模型」查看本人可用的模型。":
            selection!=null?"草稿读取失败。点发送可重试。":"可先写草稿，点「选模型」查看可用模型。";
        if(!entry.receipt.isEmpty())connectionStatus=entry.receipt+"\n"+connectionStatus;
        if(modelReady&&selection.revision.equals(textToolGrants.get(entry)))connectionStatus+="\n本机文本工具已启用，逐次选档确认";
        TextView status=text(connectionStatus,12,0xff536986,false);
        TextView invite=button("邀请成员",false,()->{
            if(host.frozen()||!active(chatPage)||entry!=conversations.active)return;
            showDiscussionInvite(entry,thread);
        });
        host.uiLanguage().description(invite,"邀请成员");
        final java.util.function.BooleanSupplier voiceCurrent=host.currentChat();
        TextView dictate=thread==null?icon(0xf490,23,0xff14447e):button("语音转文字",false,()->{});
        tap(dictate,"语音转文字",()->requestChatDictation(field,entry,modelReady?selection:null,()->
            voiceCurrent.getAsBoolean()&&active(chatPage)&&entry==conversations.active&&
            thread==companyThread&&field.isAttachedToWindow()&&field.isEnabled()&&!host.frozen()));
        host.uiLanguage().description(dictate,"语音转文字");
        TextView screen=button("看屏协助",false,()->showChatScreenAssist(field,attach,invite,entry,thread,modelReady?selection:null));
        if(thread==null){
            inputRow.addView(dictate,lp(dp(46),dp(48),0));
            controls.addView(invite,weight(-2));
            controls.addView(screen,mobileToolSlot());
        }else{
            host.uiLanguage().text(dictate,"语音转文字");
            java.util.function.BooleanSupplier available=()->voiceCurrent.getAsBoolean()&&!host.frozen()&&
                thread==companyThread&&thread.belongs(host.personalAccount(),host.selectedCompany())&&
                active(chatPage)&&field.isAttachedToWindow()&&entry==conversations.active&&
                !overlayShowing()&&!pickerOpen()&&!entry.sending;
            TextView optimize=button("智能优化",false,()->{
                if(!available.getAsBoolean())return;
                openCompanyNavigation("optimization","智能优化");
            });
            TextView meeting=button("会议通话",false,()->{
                if(!available.getAsBoolean())return;
                show("company");
                if(active("company")&&thread.belongs(host.personalAccount(),host.selectedCompany()))
                    companyRows("选择会议群聊","chat_list",true);
            });
            TextView mention=button("@AI",true,()->{
                if(!available.getAsBoolean()||!field.isEnabled())return;
                android.text.Editable draft=field.getText();
                if(!java.util.regex.Pattern.compile("(?iu)(?:^|\\s)[@＠]\\s*[aａ][iｉ](?=\\s|$)").matcher(draft).find()){
                    draft.insert(0,"@AI ");
                    field.setSelection(draft.length());
                }
                field.requestFocus();
                ((android.view.inputmethod.InputMethodManager)a.getSystemService(android.content.Context.INPUT_METHOD_SERVICE))
                    .showSoftInput(field,android.view.inputmethod.InputMethodManager.SHOW_IMPLICIT);
            });
            LinearLayout tools=col();
            tools.addView(thread.member.localContent?companyChatTools(invite,optimize,meeting):
                companyChatTools(invite,meeting),lp(-1,-2,0));
            tools.addView(companyChatTools(screen,mention,dictate),lp(-1,-2,6));
            main.addView(tools,1,lp(-1,-2,6));
        }
        field.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
            public void onViewAttachedToWindow(View view){}
            public void onViewDetachedFromWindow(View view){stopChatDictation();}
        });
        TextView models=button("选模型",false,()->{
            if(host.frozen()||!active(chatPage)||entry!=conversations.active||thread!=companyThread||overlayShowing())return;
            if(thread!=null||conversations.ordinary(entry)){
                showTopicModels(entry,selection,thread==null&&(selection==null||selection.profile.freeZone()));return;
            }
            LinearLayout body=col();
            body.addView(text(thread==null?"暂未取得当前账号可用的模型连接，请稍后再试。":
                "企业身份已核验，本机尚未取得可用的企业模型连接。不会使用个人额度，也不会自动发送草稿或附件。",14,INK,false));
            dialog("选模型",body);
        });
        TextView call=button("AI 通话",false,()->{
            if(entry.sending||pendingPicker!=null||overlayShowing()||host.frozen()||
               !active(chatPage)||thread!=companyThread||entry!=conversations.active)return;
            if(!modelReady||missingTopicModels.contains(selection.binding)||
                    !CustomerSettings.isCurrent(a,host.personalAccount(),selection)){models.performClick();return;}
            openAssistantCall(field,entry,thread,selection,voiceCurrent);
        });
        controls.addView(call,thread==null?mobileToolSlot():weight(-2));
        controls.addView(models,mobileToolSlot());
        for(int i=0;i<controls.getChildCount();i++){
            TextView tool=(TextView)controls.getChildAt(i);
            tool.setBackground(bg(0xfff2f6fc,18,0));
            tool.setTextColor(0xff184b91);
            tool.setTextSize((a.getResources().getConfiguration().screenWidthDp<=360?13:14)*scale());
            tool.setMinHeight(dp(44));
            tool.setPadding(dp(4),dp(4),dp(4),dp(4));
        }
        TextView send=icon(0xf139,30,0xff14447e);
        tap(send,"发送",()->{});
        host.uiLanguage().description(send,"发送");
        inputRow.addView(send,lp(dp(46),dp(48),0));
        if(thread==null){
            Runnable reflectDraft=()->{
                boolean empty=field.getText().toString().trim().isEmpty()&&entry.documents.isEmpty();
                dictate.setVisibility(empty?View.VISIBLE:View.GONE);
                send.setVisibility(empty?View.GONE:View.VISIBLE);
            };
            field.addTextChangedListener(watch(value->reflectDraft.run()));
            reflectDraft.run();
        }
        status.setMaxLines(3);status.setEllipsize(android.text.TextUtils.TruncateAt.END);
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        status.setVisibility(connectionStatus.isEmpty()?View.GONE:View.VISIBLE);
        if(originals==null)compose.addView(text("暂时无法读取未连接时的草稿，请重开聊天重试。",13,INK,false));
        Map<UUID,String> choices=thread==null&&selection!=null&&conversations.local!=null&&
            conversations.ordinary(entry)&&originals!=null?entry.originals(originals):Collections.emptyMap();
        if(!choices.isEmpty()){
            java.util.function.BooleanSupplier canRead=()->voiceCurrent.getAsBoolean()&&active(chatPage)&&
                entry==conversations.active&&field.isAttachedToWindow()&&!host.frozen()&&
                CustomerSettings.isCurrent(a,host.personalAccount(),selection);
            TextView recover=button("查看未连接时的草稿",false,()->{
                if(!canRead.getAsBoolean())return;
                LinearLayout body=col();
                body.addView(text(entry.canLoadOriginal()?"载入会保留原稿，发送前可继续编辑。":
                    "当前已有内容，清空输入框并移除附件后才能载入。",13,INK,false));
                int index=0;
                for(Map.Entry<UUID,String> item:choices.entrySet()){
                    String saved=item.getValue();
                    if(choices.size()>1)body.addView(text("草稿 "+(++index),14,INK,true),lp(-1,-2,12));
                    body.addView(text(saved.trim().isEmpty()?"（仅含空白字符）":saved,14,INK,false));
                    if(entry.canLoadOriginal())body.addView(button("载入草稿",true,()->{
                        if(!canRead.getAsBoolean()||!entry.canLoadOriginal()||field.length()!=0)return;
                        overlay.dismiss();field.setText(saved);field.setSelection(field.length());
                    }),lp(-1,dp(46),8));
                }
                dialog("未连接时的草稿",body);
            });
            compose.addView(recover,lp(-1,dp(42),0));
        }
        if(!entry.documents.isEmpty()){
            HorizontalScrollView tray=new HorizontalScrollView(a);
            LinearLayout chips=line();tray.addView(chips);
            for(int i=0;i<entry.documents.size();i++){
                final int index=i;
                String name=CustomerFiles.label(entry.documents,i);
                TextView chip=button(name+"  ×",false,()->{
                    if(entry.sending||index>=entry.documents.size())return;
                    entry.documents.remove(index);
                    if(thread==null)keepPersonalDraft(entry);
                    entry.receipt=entry.latestReceipt;open(chatPage);
                });
                chip.setContentDescription("移除 "+name);chips.addView(chip);
            }
            compose.addView(tray,lp(-1,dp(47),0));
        }
        compose.addView(inputRow,lp(-1,-2,0));
        compose.addView(controls,lp(-1,-2,12));
        compose.addView(status,lp(-1,-2,10));
        if(modelReady)bindSavedDirectSend(field,send,status,entry,selection,voiceCurrent,models);
        else{
            boolean reloadDraft=thread==null&&selection!=null&&conversations.local==null;
            host.uiLanguage().description(send,reloadDraft?"重新读取草稿":"发送前选择模型");
            Runnable paint=()->{
                boolean enabled=!entry.sending&&(!field.getText().toString().trim().isEmpty()||!entry.documents.isEmpty());
                send.setEnabled(enabled);send.setAlpha(enabled?1f:.5f);
            };
            field.addTextChangedListener(watch(value->paint.run()));
            send.setOnClickListener(v->{
                if(!send.isEnabled()||!voiceCurrent.getAsBoolean()||host.frozen()||overlayShowing()||
                   !field.isAttachedToWindow()||!field.isEnabled()||!active(chatPage)||thread!=companyThread||
                   conversations.active!=entry||entry.sending||pendingPicker!=null)return;
                if(openGoalCommand(field,entry,null,voiceCurrent,status))return;
                if(reloadDraft){open(chatPage);return;}
                models.performClick();
            });
            bindChatDraftKeys(field,send);
            paint.run();
        }
    }
    private void bindTopicUsage(LinearLayout parent,CustomerTurn.TopicUsage usage,java.util.function.BooleanSupplier visible){
        TextView link=text("本话题用量",13,BLUE,false);
        link.setPadding(0,dp(4),0,dp(4));
        link.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);
        class UsageLabel implements android.content.SharedPreferences.OnSharedPreferenceChangeListener,
                View.OnAttachStateChangeListener {
            int revision;
            Dialog sheet;
            public void onViewAttachedToWindow(View view){
                usage.journal.registerOnSharedPreferenceChangeListener(this);refresh();
            }
            public void onViewDetachedFromWindow(View view){
                ++revision;
                usage.journal.unregisterOnSharedPreferenceChangeListener(this);
                if(sheet!=null)sheet.dismiss();
            }
            public void onSharedPreferenceChanged(android.content.SharedPreferences store,String key){refresh();}
            void refresh(){
                int attempt=++revision;
                link.postDelayed(()->{
                    if(attempt!=revision||!link.isAttachedToWindow())return;
                    new Thread(()->{
                        String summary=usage.describe(false);
                        a.runOnUiThread(()->{
                            if(attempt!=revision||!link.isAttachedToWindow()||!visible.getAsBoolean())return;
                            String value="用量明细 · "+summary;
                            link.setText(value);link.setContentDescription(value);
                        });
                    },"U1-topic-usage").start();
                },120);
            }
            void details(){
                if(!link.isAttachedToWindow()||!visible.getAsBoolean()||host.frozen()||sheet!=null)return;
                LinearLayout body=col();
                ScrollView sc=new ScrollView(a);
                TextView report=text("正在读取…",14,INK,false);
                report.setTextIsSelectable(true);report.setPadding(dp(20),dp(12),dp(20),dp(16));sc.addView(report);
                body.addView(sc,lp(-1,Math.min(dp(360),a.getResources().getDisplayMetrics().heightPixels/2),0));
                Dialog view=host.uiLanguage().dialog(a).titleKey("本话题用量").setView(body).create();
                body.addView(button("关闭",false,view::dismiss),lp(-1,dp(44),6));
                sheet=view;
                view.setOnDismissListener(ignored->{if(sheet==view)sheet=null;});
                view.show();
                new Thread(()->{
                    String history=usage.describe(true);
                    a.runOnUiThread(()->{
                        if(sheet!=view||!view.isShowing())return;
                        if(!visible.getAsBoolean()||!link.isAttachedToWindow()){view.dismiss();return;}
                        host.uiLanguage().rawText(report,history);
                    });
                },"U1-topic-history").start();
            }
        }
        UsageLabel label=new UsageLabel();
        tap(link,"本话题用量",label::details);
        link.addOnAttachStateChangeListener(label);
        parent.addView(link,lp(-1,-2,2));
    }
    private void bindSavedDirectSend(EditText field,TextView send,TextView status,ConversationList.Entry entry,
            CustomerSettings.Selection selection,java.util.function.BooleanSupplier accountCurrent,TextView models){
        final String account=host.personalAccount();
        final View frame=root;
        final CompanyThread thread=companyThread;
        final ConversationList records=thread==null?conversations:thread.records;
        final ConversationList.Drafts store=records.local;
        final java.util.function.Supplier<UnifiedMembership.PrivateAccess> verify=thread==null?null:
            host.privateAuthority(thread.member,thread.employee,thread);
        final java.util.function.BooleanSupplier samePage=()->accountCurrent.getAsBoolean()&&root==frame&&
            active(thread==null?"chat":"company-chat")&&companyThread==thread&&entry==records.active&&
            (thread==null?records.ordinary(entry)&&store!=null&&store==records.local:
                thread.belongs(account,host.selectedCompany())&&thread.revision.equals(selection.revision));
        final java.util.function.BooleanSupplier current=()->samePage.getAsBoolean()&&
            CustomerSettings.isCurrent(a,account,selection);
        CustomerTurn.TopicUsage usage=new CustomerTurn.TopicUsage(a,account,thread==null?null:thread.member,
            entry.localId.toString(),selection);
        bindTopicUsage((LinearLayout)status.getParent(),usage,current);
        status.setOnClickListener(view->{
            if(!current.getAsBoolean()||host.frozen()||overlayShowing()||entry.sending||
               entry.latestReceipt.isEmpty())return;
            LinearLayout details=col();
            TextView original=text("",14,INK,false);
            host.uiLanguage().rawText(original,entry.latestReceipt);
            original.setTextIsSelectable(true);
            details.addView(original);
            dialog("请求与用量",details);
        });
        Runnable paint=()->{
            boolean enabled=samePage.getAsBoolean()&&!entry.sending&&
                (!field.getText().toString().trim().isEmpty()||!entry.documents.isEmpty());
            send.setEnabled(enabled);send.setAlpha(enabled?1f:.5f);
        };
        final CustomerTurn[] running={null};
        field.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
            public void onViewAttachedToWindow(View view){}
            public void onViewDetachedFromWindow(View view){
                if(running[0]!=null&&cancelSavedDirectSend!=null)cancelSavedDirectSend.run();
            }
        });
        field.addTextChangedListener(watch(value->paint.run()));
        send.setOnClickListener(view->{
            if(!send.isEnabled()||!field.isAttachedToWindow()||host.frozen()||overlayShowing()||
                !samePage.getAsBoolean()||entry.sending||pendingPicker!=null)return;
            String question=field.getText().toString();
            if(openGoalCommand(field,entry,selection,samePage,status))return;
            if(!current.getAsBoolean()||missingTopicModels.contains(selection.binding)){
                status.setText("模型授权已变化，未发送。请重新选择模型。");
                models.performClick();return;
            }
            List<CustomerFiles.Item> files=new ArrayList<>(entry.documents);
            List<String> history=new ArrayList<>(entry.messages);
            String digest=DirectReceipt.key(question,files);
            if(entry.asked.contains(digest)){
                status.setText("相同请求已有一笔待核，本次未重复发送。");return;
            }
            UUID request=UUID.randomUUID();
            ConversationList.PendingText pending=new ConversationList.PendingText(request,entry.localId,digest,
                question.isEmpty()?"（附件消息）":question);
            Runnable storageFailed=()->a.runOnUiThread(()->{
                if(current.getAsBoolean())status.setText("暂未保存本机用量核对记录。");
            });
            final java.util.concurrent.atomic.AtomicReference<UnifiedMembership.PrivateAccess> lastAccess=
                new java.util.concurrent.atomic.AtomicReference<>(UnifiedMembership.PrivateAccess.UNAVAILABLE);
            CustomerTurn turn=new CustomerTurn(a,account,selection,samePage,verify==null?null:()->{
                UnifiedMembership.PrivateAccess access=verify.get();
                lastAccess.set(access);return access==UnifiedMembership.PrivateAccess.ALLOWED;
            },()->{
                if(thread!=null&&samePage.getAsBoolean())companyChatDenied(thread,lastAccess.get());
            },thread==null?null:thread.employee);
            turn.meter=usage;turn.usageRequest=request.toString();
            turn.allowTextTool=selection.revision.equals(textToolGrants.get(entry));
            turn.toolPicker=toolPicker;
            turn.usageKind=files.stream().anyMatch(CustomerFiles.Item::isChatFrame)?"看屏问答":
                thread==null?"对话":thread.employee!=null?"数字员工":thread.businessKey==null?"企业对话":"企业业务";
            if(thread==null){
                turn.beforeDispatch=()->store.beforeSend(pending);
                turn.cancelledBeforeSend=()->store.resolve(request,!question.isEmpty(),storageFailed);
            }
            running[0]=turn;entry.sending=true;entry.asked.add(digest);
            field.setEnabled(false);paint.run();
            status.setText("正在向 "+selection.profile.model+" 发送…");
            TextView partial=text("",17,INK,false);
            partial.setBackground(bg(0xfff0f3f7,18,0));partial.setPadding(dp(16),dp(13),dp(16),dp(13));
            partial.setMaxWidth(dp(308));partial.setVisibility(View.GONE);main.addView(partial,lp(-2,-2,10));
            cancelSavedDirectSend=()->{
                turn.cancel();running[0]=null;cancelSavedDirectSend=null;entry.sending=false;
                if(turn.dispatched()){
                    entry.receipt="已停止接收回复，原请求与用量待核。";entry.latestReceipt=entry.receipt;
                }else entry.asked.remove(digest);
                if(partial.getParent() instanceof LinearLayout)((LinearLayout)partial.getParent()).removeView(partial);
                field.setEnabled(true);paint.run();
            };
            boolean stream=selection.profile.protocol!=CustomerTransport.Protocol.GEMINI||selection.profile.geminiStream();
            turn.start(history,question,stream,files,delta->{
                if(!current.getAsBoolean()||running[0]!=turn)return;
                boolean following=partial.getVisibility()!=View.VISIBLE||!scroll.canScrollVertically(1);
                partial.setVisibility(View.VISIBLE);partial.append(delta);
                if(following)partial.post(()->{
                    if(current.getAsBoolean()&&running[0]==turn)scroll.scrollTo(0,main.getHeight());
                });
            },result->{
                if(!current.getAsBoolean()||running[0]!=turn)return;
                String fragment=DirectReceipt.partial(result,selection.profile.model);
                if(fragment.isEmpty())main.removeView(partial);
                else{partial.setText(fragment);partial.setVisibility(View.VISIBLE);}
                running[0]=null;cancelSavedDirectSend=null;entry.sending=false;
                entry.receipt=(thread==null?"":"本人连接计费 · ")+DirectReceipt.describe(result,selection.profile.model)+turn.toolSummary();
                entry.latestReceipt=entry.receipt;
                boolean complete=DirectReceipt.complete(result,selection.profile.model);
                if(complete){
                    records.receive(question,result.text);entry.documents.clear();
                    if(turn.allUsageKnown(result)){
                        entry.asked.remove(digest);
                        if(thread==null)store.resolve(request,false,storageFailed);
                    }
                    open(thread==null?"chat":"company-chat");
                }else{field.setEnabled(true);status.setText(entry.receipt);paint.run();}
            },failure->{
                if(running[0]!=turn)return;
                main.removeView(partial);running[0]=null;cancelSavedDirectSend=null;entry.sending=false;
                if(!turn.dispatched())entry.asked.remove(digest);
                if(samePage.getAsBoolean()){
                    boolean unchanged=current.getAsBoolean();
                    if(unchanged){entry.receipt=failure;entry.latestReceipt=failure;}
                    field.setEnabled(true);
                    status.setText(unchanged?failure:turn.dispatched()?
                        "连接已变更，原请求用量待核。草稿已保留。":"连接已变更，未发送。草稿已保留。");
                    paint.run();
                }
            });
        });
        bindChatDraftKeys(field,send);
        paint.run();
    }
    private LinearLayout companyChatTools(TextView... tools){
        LinearLayout row=line();
        for(TextView tool:tools){
            boolean primary="@AI".contentEquals(tool.getText());
            tool.setBackground(bg(primary?0xff175bbf:0xfff2f6fc,18,0));
            tool.setTextColor(primary?WHITE:0xff184b91);
            tool.setTextSize((a.getResources().getConfiguration().screenWidthDp<=360?13:14)*scale());
            tool.setMinHeight(dp(44));tool.setPadding(dp(4),dp(5),dp(4),dp(5));
            tool.setSingleLine(false);
            row.addView(tool,row.getChildCount()==0?weight(-2):mobileToolSlot());
        }
        return row;
    }
    private LinearLayout.LayoutParams mobileToolSlot(){
        LinearLayout.LayoutParams slot=weight(-2);
        slot.setMarginStart(dp(6));
        return slot;
    }
    private void showPersonalProState(){
        if(companyThread!=null||!active("chat")||overlayShowing()||host.frozen())return;
        final java.util.function.BooleanSupplier account=host.currentChat();
        if(!account.getAsBoolean())return;
        LinearLayout body=col();
        TextView status=text("正在读取本账号的 Pro 权益…",14,INK,false);
        body.addView(status);
        dialog("超能力 Pro",body);
        final Dialog window=overlay;
        final Runnable read=new Runnable(){
            @Override public void run(){
                if(overlay!=window||!window.isShowing()||!account.getAsBoolean()||!active("chat"))return;
                body.removeAllViews();
                body.addView(status);
                status.setText("正在读取本账号的 Pro 权益…");
                host.personalProState(state->{
                    if(overlay!=window||!window.isShowing()||!account.getAsBoolean()||!active("chat"))return;
                    status.setText("已读取本人 Pro 权益。本次仅查看，未切换模型。");
                    org.json.JSONArray grants=state.optJSONArray("grants");
                    boolean usable=false;
                    for(int i=0;i<grants.length();i++){
                        org.json.JSONObject grant=grants.optJSONObject(i);
                        if(grant==null)continue;
                        String kind=grant.optString("kind","");
                        String label;
                        switch(kind){
                            case "once":label="一次性赠送";break;
                            case "monthly":label="每月赠送";break;
                            case "super":label="超级 VIP";break;
                            case "purchased":label="已购额度";break;
                            default:continue;
                        }
                        Object remaining=grant.opt("remaining");
                        boolean unlimited="super".equals(kind)&&Boolean.TRUE.equals(grant.opt("unlimited"))&&remaining==org.json.JSONObject.NULL;
                        if(unlimited)label+=" · 不限额";
                        else if(Boolean.FALSE.equals(grant.opt("unlimited"))&&(remaining instanceof Integer||remaining instanceof Long)
                            &&((Number)remaining).longValue()>0)label+=" · "+formatProTokens(((Number)remaining).longValue());
                        else continue;
                        usable=true;
                        body.addView(text(label,14,INK,true),lp(-1,-2,8));
                    }
                    if(!usable)body.addView(text("当前没有可用的 Pro 额度。",14,INK,false),lp(-1,-2,8));
                    Object pending=state.opt("pendingRequests");
                    if((pending instanceof Integer||pending instanceof Long)&&((Number)pending).longValue()>0)
                        body.addView(text("待核对用量 "+pending+" 笔",13,INK,false),lp(-1,-2,6));
                    body.addView(text("授权模型",14,INK,true),lp(-1,-2,12));
                    org.json.JSONArray models=state.optJSONArray("models");
                    boolean displayedModel=false;
                    for(int i=0;i<models.length();i++){
                        org.json.JSONObject model=models.optJSONObject(i);
                        if(model==null)continue;
                        String id=proModelLabel(model,"id");
                        if(id.isEmpty())continue;
                        String title=proModelLabel(model,"title");
                        String heading=title.isEmpty()?id:title;
                        String provider=proModelLabel(model,"provider");
                        String version=proModelLabel(model,"version");
                        body.addView(text(heading,14,INK,true),lp(-1,-2,8));
                        String details=id;
                        if(!provider.isEmpty())details+=" · "+provider;
                        if(!version.isEmpty())details+=" · "+version;
                        if(!details.equals(heading))
                            body.addView(text(details,13,INK,false),lp(-1,-2,2));
                        String inputPrice=proModelLabel(model,"inputPrice");
                        String outputPrice=proModelLabel(model,"outputPrice");
                        String serviceFee=proModelLabel(model,"serviceFee");
                        body.addView(text("输入："+(inputPrice.isEmpty()?"未提供":inputPrice)+
                            "\n输出："+(outputPrice.isEmpty()?"未提供":outputPrice)+
                            "\n服务费："+(serviceFee.isEmpty()?"未提供":serviceFee),13,INK,false),lp(-1,-2,4));
                        displayedModel=true;
                    }
                    if(!displayedModel)body.addView(text(models.length()==0?"当前没有可用的授权模型。":
                        "暂未取得可显示的授权模型信息。",14,INK,false),lp(-1,-2,8));
                    body.addView(button("重新读取",false,this),lp(-2,dp(40),10));
                },()->{
                    if(overlay!=window||!window.isShowing()||!account.getAsBoolean()||!active("chat"))return;
                    status.setText("暂未能读取本账号的 Pro 权益。");
                    body.addView(button("重新读取",false,this),lp(-2,dp(40),10));
                });
            }
        };
        read.run();
    }
    private static String formatProTokens(long available){
        return java.text.NumberFormat.getIntegerInstance().format(available)+" Token";
    }
    private static String proModelLabel(org.json.JSONObject model,String field){
        Object value=model.opt(field);
        return value instanceof String&&!((String)value).trim().isEmpty()?(String)value:"";
    }
    private void showDiscussionInvite(ConversationList.Entry entry,CompanyThread thread){
        final ConversationList records=thread==null?conversations:thread.records;
        java.util.function.BooleanSupplier samePage=()->active(thread==null?"chat":"company-chat")&&
            companyThread==thread&&records.active==entry&&
            (thread==null||thread.belongs(host.personalAccount(),host.selectedCompany()));
        if(!samePage.getAsBoolean()||overlayShowing())return;
        final java.util.function.BooleanSupplier account=host.currentChat();
        if(!account.getAsBoolean())return;
        LinearLayout body=col();
        String note=thread==null?"邀请对方加入独立讨论。":
            "使用「"+thread.member.company+"」身份邀请对方加入独立企业讨论。对方仅可见加入后的新消息。";
        body.addView(text(note+"当前私聊的标题、历史和附件不会共享。",14,INK,false));
        EditText email=input("对方注册邮箱",false);
        email.setInputType(android.text.InputType.TYPE_CLASS_TEXT|android.text.InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
        body.addView(email,lp(-1,dp(46),8));
        TextView status=text("",13,INK,false);
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        body.addView(status);
        TextView confirm=button("发送邀请",true,()->{});
        body.addView(confirm,lp(-1,dp(44),8));
        dialog("邀请成员",body);
        final android.app.Dialog invitation=overlay;
        java.util.concurrent.atomic.AtomicBoolean opened=new java.util.concurrent.atomic.AtomicBoolean(true);
        invitation.setOnDismissListener(ignored->opened.set(false));
        java.util.function.BooleanSupplier current=()->account.getAsBoolean()&&samePage.getAsBoolean()&&
            overlay==invitation&&invitation.isShowing();
        java.util.function.BooleanSupplier validEmail=()->android.util.Patterns.EMAIL_ADDRESS.matcher(
            email.getText().toString().trim()).matches();
        Runnable refresh=()->confirm.setEnabled(current.getAsBoolean()&&email.isEnabled()&&validEmail.getAsBoolean());
        email.addTextChangedListener(watch(value->refresh.run()));
        refresh.run();
        confirm.setOnClickListener(view->{
            if(!current.getAsBoolean()||host.frozen()||!confirm.isEnabled())return;
            String address=email.getText().toString().trim();
            if(!validEmail.getAsBoolean())return;
            confirm.setEnabled(false);email.setEnabled(false);
            status.setText("正在发送邀请…");
            java.util.function.Consumer<String> complete=message->{
                if(!current.getAsBoolean())return;
                status.setText(message);
                email.setEnabled(true);refresh.run();
            };
            if(thread==null)host.invitePersonalDiscussion(entry.localId.toString().replace("-",""),address,current,complete);
            else host.inviteCompanyDiscussion(thread.member,thread.discussionRequest,address,opened::get,complete);
        });
    }
    private void showChatScreenAssist(EditText field,View attach,View invite,ConversationList.Entry entry,
                                      CompanyThread thread,CustomerSettings.Selection selected){
        final ConversationList conversations=thread==null?this.conversations:thread.records;
        final String chatPage=thread==null?"chat":"company-chat";
        if(thread!=companyThread||!active(chatPage)||overlayShowing()||host.frozen()||
           thread!=null&&!thread.belongs(host.personalAccount(),host.selectedCompany())||
           entry!=conversations.active||!field.isAttachedToWindow()||pendingPicker!=null)return;
        java.util.function.BooleanSupplier account=host.currentChat();
        if(!account.getAsBoolean())return;
        LinearLayout body=col();
        body.addView(text(selected==null?"仅操作当前对话，未读取画面。":
            "仅操作当前对话。画面需加入附件并手动发送。",14,INK,false));
        String voiceIssue=voiceUnavailable(selected);
        TextView status=text(voiceIssue==null?"可说“向下翻页”“选择附件”或“停止协助”。":
            "可输入“向下翻页”“选择附件”或“停止协助”。",13,INK,false);
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        EditText command=input("本页操作指令",false);
        command.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        body.addView(command,lp(-1,dp(48),8));
        body.addView(status,lp(-1,-2,6));
        TextView run=button("执行指令",true,()->{});
        TextView voice=button("开启语音",false,()->{});
        voice.setEnabled(voiceIssue==null);
        voice.setAlpha(voiceIssue==null?1f:.55f);
        TextView stop=button("停止协助",false,()->{});
        for(TextView action:new TextView[]{run,voice,stop}){
            action.setMinHeight(dp(48));
            action.setPadding(dp(6),dp(8),dp(6),dp(8));
            action.setSingleLine(false);
            action.setGravity(Gravity.CENTER);
        }
        LinearLayout actions=line();
        LinearLayout.LayoutParams voiceSlot=weight(-2);
        voiceSlot.setMarginStart(dp(10));
        actions.addView(run,weight(-2));actions.addView(voice,voiceSlot);
        body.addView(actions,lp(-1,-2,8));body.addView(stop,lp(-1,-2,8));
        TextView capture=button("预览当前对话画面",false,()->{});
        if(selected!=null)body.addView(capture,lp(-1,-2,8));
        body.addView(text(voiceIssue!=null?voiceIssue:voiceRoute(selected)+
            "。开启语音即同意录音逐句直发该模型转写并执行本页指令。点“暂停语音”关闭麦克风。",13,INK,false),lp(-1,-2,8));
        dialog("看屏协助",body);
        final Dialog window=overlay;
        final ScrollView chat=scroll;
        final View pageRoot=root;
        final ConversationList.Drafts drafts=conversations.local;
        window.getWindow().setGravity(Gravity.BOTTOM);
        window.getWindow().setDimAmount(.12f);
        class Session {
            VoiceTurn listener;
            Runnable request;
            android.app.AlertDialog preview;
            boolean ended,paused;
            boolean current(){
                return !ended&&account.getAsBoolean()&&!host.frozen()&&active(chatPage)&&companyThread==thread&&
                    (thread==null||thread.belongs(host.personalAccount(),host.selectedCompany()))&&
                    root==pageRoot&&conversations.local==drafts&&conversations.active==entry&&chat==scroll&&
                    field.isAttachedToWindow()&&pendingPicker==null;
            }
            boolean visible(){return current()&&overlay==window&&window.isShowing()&&body.hasWindowFocus();}
            boolean canAttach(){
                return current()&&overlay==window&&window.isShowing()&&!entry.sending&&selected!=null&&
                    selected.revision.equals(entry.customerRevision)&&
                    (thread==null?selected.binding.equals(entry.customerBinding):
                        thread.revision.equals(selected.revision)&&topicModels.get(entry)!=null&&topicModels.get(entry).matches(selected))&&
                    CustomerSettings.isCurrent(a,host.personalAccount(),selected);
            }
            void closePreview(){
                android.app.AlertDialog old=preview;
                preview=null;
                if(old!=null)old.dismiss();
            }
            void previewFrame(){
                if(!visible()||paused||preview!=null||chat.getChildCount()==0)return;
                if(!canAttach()){status.setText("请先核对当前对话和模型，未读取画面。");return;}
                stopVoice();
                int width=chat.getWidth(),height=chat.getHeight();
                if(width<=0||height<=0)return;
                android.graphics.Bitmap bitmap=android.graphics.Bitmap.createBitmap(width,height,android.graphics.Bitmap.Config.ARGB_8888);
                try{
                    android.graphics.Canvas canvas=new android.graphics.Canvas(bitmap);
                    canvas.drawColor(android.graphics.Color.WHITE);
                    if(chat.getClipToPadding())canvas.clipRect(chat.getPaddingLeft(),chat.getPaddingTop(),
                            width-chat.getPaddingRight(),height-chat.getPaddingBottom());
                    View content=chat.getChildAt(0);
                    canvas.translate(content.getLeft()-chat.getScrollX(),content.getTop()-chat.getScrollY());
                    content.draw(canvas);
                }catch(RuntimeException failed){
                    bitmap.recycle();status.setText("画面读取失败，未添加附件。");return;
                }
                android.widget.ImageView picture=new android.widget.ImageView(a);
                picture.setImageBitmap(bitmap);picture.setAdjustViewBounds(true);
                android.app.AlertDialog sheet=new android.app.AlertDialog.Builder(a)
                    .setTitle("仅添加这张画面 · "+selected.profile.model)
                    .setView(picture).setNegativeButton("取消",null)
                    .setPositiveButton("加入附件",null).create();
                preview=sheet;
                sheet.setOnDismissListener(ignored->{
                    if(preview==sheet)preview=null;
                    // The renderer can still hold a frame after dismissal. Drop references, don't recycle a displayed bitmap.
                    picture.setImageDrawable(null);
                });
                try{sheet.show();}
                catch(android.view.WindowManager.BadTokenException expired){
                    picture.setImageDrawable(null);preview=null;end();return;
                }
                picture.getViewTreeObserver().addOnWindowFocusChangeListener(focused->{
                    if(preview==sheet&&(!focused||!canAttach()))closePreview();
                });
                sheet.getButton(android.content.DialogInterface.BUTTON_POSITIVE).setOnClickListener(v->{
                    if(preview!=sheet||!sheet.isShowing()||!picture.hasWindowFocus())return;
                    if(!canAttach()){closePreview();status.setText("对话或模型已变化，未添加画面。");return;}
                    try{
                        java.io.ByteArrayOutputStream out=new java.io.ByteArrayOutputStream();
                        if(!bitmap.compress(android.graphics.Bitmap.CompressFormat.PNG,100,out))throw new java.io.IOException();
                        CustomerFiles.Item item=CustomerFiles.chatFrame(out.toByteArray());
                        if(!canAttach()){closePreview();return;}
                        entry.documents.add(item);
                    }catch(java.io.IOException failure){
                        closePreview();status.setText("未能添加画面，请重试。");return;
                    }
                    if(thread==null)keepPersonalDraft(entry);
                    end();open(chatPage);
                });
            }
            void stopVoice(){
                if(request!=null&&pendingDictation==request)pendingDictation=null;
                request=null;paused=false;
                VoiceTurn old=listener;listener=null;
                if(old!=null)old.cancel();
                host.uiLanguage().text(voice,"开启语音");
                host.uiLanguage().description(voice,"开启语音");
            }
            void end(){
                if(ended)return;
                ended=true;closePreview();stopVoice();
                if(window.isShowing())window.dismiss();
            }
            String normalize(String phrase){
                return phrase.trim().replaceFirst("[。！？.!?]+$","").trim();
            }
            boolean stopping(String value){
                return "停止".equals(value)||"停止协助".equals(value)||"立即停止".equals(value)||
                    "停止看屏".equals(value)||"停止操作".equals(value)||"立即停止协助".equals(value)||
                    "取消".equals(value)||"取消操作".equals(value)||"取消协助".equals(value);
            }
            void listeningStatus(){
                status.setText(paused?"协助已暂停，仅监听“继续协助”和“停止协助”。":"正在听取本页指令…");
            }
            void execute(String phrase){
                String value=normalize(phrase);
                if(stopping(value)||!visible()){end();return;}
                if("暂停语音".equals(value)||"关闭麦克风".equals(value)){
                    stopVoice();status.setText("麦克风已关闭，可手动开启语音。");return;
                }
                if("暂停".equals(value)||"暂停协助".equals(value)||"暂停操作".equals(value)){
                    if(listener==null){stopVoice();status.setText("麦克风已关闭。");return;}
                    paused=true;listeningStatus();return;
                }
                if(paused){
                    if("继续协助".equals(value)||"恢复协助".equals(value))paused=false;
                    listeningStatus();return;
                }
                int y=chat.getScrollY();
                int step=Math.max(1,chat.getHeight()-chat.getPaddingTop()-chat.getPaddingBottom());
                switch(value){
                    case "预览当前对话画面":case "预览画面":previewFrame();return;
                    case "向上翻页":case "上一页":chat.scrollBy(0,-step);break;
                    case "向下翻页":case "下一页":chat.scrollBy(0,step);break;
                    case "回到顶部":chat.scrollTo(0,0);break;
                    case "回到底部":chat.scrollTo(0,chat.getChildAt(0).getHeight());break;
                    case "定位输入框":case "选择附件":case "邀请成员":
                        View target="定位输入框".equals(value)?field:"选择附件".equals(value)?attach:invite;
                        if(entry.sending||!target.isShown()||!target.isEnabled()){
                            status.setText("当前操作暂不可用。");return;
                        }
                        stopVoice();window.dismiss();
                        if(current()&&target.isAttachedToWindow()){
                            if(target==field)field.requestFocus();else target.performClick();
                        }
                        ended=true;return;
                    default:status.setText("未匹配本页指令，未执行。");return;
                }
                status.setText(chat.getScrollY()==y?"已到页面边界。":"已执行："+value);
            }
            void microphone(){
                if(!visible())return;
                if(listener!=null){stopVoice();status.setText("语音已暂停。");return;}
                String reason=voiceUnavailable(selected);
                if(reason!=null){status.setText(reason);return;}
                if(a.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)!=android.content.pm.PackageManager.PERMISSION_GRANTED){
                    if(pendingDictation!=null)return;
                    request=new Runnable(){
                        public void run(){
                            if(request!=this||listener!=null)return;
                            request=null;
                            if(visible())microphone();
                            else if(current())status.setText("麦克风已授权，可开启语音。");
                        }
                    };
                    pendingDictation=request;
                    try{a.requestPermissions(new String[]{android.Manifest.permission.RECORD_AUDIO},DICTATION_PERMISSION);}
                    catch(RuntimeException unavailable){stopVoice();status.setText("未取得麦克风权限。");}
                    return;
                }
                try{
                    request=null;
                    host.uiLanguage().text(voice,"暂停语音");
                    host.uiLanguage().description(voice,"暂停语音");
                    listen();
                }catch(RuntimeException unavailable){stopVoice();status.setText("无法启动语音转写。");}
            }
            void listen(){
                if(!visible()||voiceUnavailable(selected)!=null){stopVoice();return;}
                VoiceTurn owner=new VoiceTurn(entry,selected);
                owner.usageKind="看屏语音";
                listener=owner;
                owner.start(true,progress->{
                    if(listener==owner&&visible())status.setText(paused?"协助已暂停，仅监听继续和停止。":progress);
                },result->{
                    if(listener!=owner||!visible())return;
                    String receipt="看屏语音 · "+DirectReceipt.describe(result,selected.profile.model);
                    entry.receipt=receipt;entry.latestReceipt=receipt;
                    if(!DirectReceipt.complete(result,selected.profile.model)){
                        stopVoice();status.setText(receipt);
                        String fragment=DirectReceipt.partial(result,selected.profile.model);
                        if(!fragment.isEmpty())status.append("\n"+fragment);
                        return;
                    }
                    String value=normalize(result.text);
                    if(!stopping(value)&&(value.startsWith("别")||value.startsWith("不")||value.startsWith("请别")||
                        value.startsWith("请不")||value.startsWith("取消")))status.setText("听到否定指令，未执行。");
                    else execute(value);
                    if(listener==owner&&visible())listen();
                },error->{
                    if(listener!=owner)return;
                    stopVoice();if(visible())status.setText(error);
                });
            }
        }
        Session session=new Session();
        capture.setOnClickListener(v->session.previewFrame());
        run.setOnClickListener(v->{
            if(session.listener!=null)session.stopVoice();
            session.execute(command.getText().toString());
        });
        voice.setOnClickListener(v->session.microphone());
        stop.setOnClickListener(v->session.end());
        View.OnAttachStateChangeListener lifetime=new View.OnAttachStateChangeListener(){
            public void onViewAttachedToWindow(View v){}
            public void onViewDetachedFromWindow(View v){session.end();}
        };
        field.addOnAttachStateChangeListener(lifetime);
        window.setOnDismissListener(ignored->{
            field.removeOnAttachStateChangeListener(lifetime);
            session.end();
        });
        body.getViewTreeObserver().addOnWindowFocusChangeListener(focused->{
            if(!focused&&session.listener!=null){session.stopVoice();status.setText("语音已暂停。");}
        });
    }
    private void unifiedChat(){
        final CompanyThread thread=companyThread;
        LinearLayout actions=line();
        TextView freeButton=null;
        if(thread==null){
            freeButton=button("免费算力",false,()->showTopicModels(conversations.active,null,true));
            actions.addView(freeButton,weight(dp(46)));
            LinearLayout.LayoutParams proLayout=weight(dp(46));
            proLayout.setMarginStart(dp(10));
            actions.addView(button("超能力 Pro",false,this::showPersonalProState),proLayout);
        }else{
            actions.addView(text(thread.businessTitle!=null?thread.businessTitle:thread.employee==null?"私聊":thread.employee.name,
                17,INK,true),weight(dp(44)));
            actions.addView(button("企业主页",false,()->show("company")));
        }
        main.addView(actions);
        incoming(host.uiLanguage().copy(thread==null?"你好，今天想一起做什么？":"今天先从哪项工作开始？"));
        LinearLayout compose=col();compose.setBackground(bg(WHITE,18,0xff7cafff));compose.setPadding(dp(12),dp(6),dp(12),dp(6));
        ChatDraftInput field=new ChatDraftInput(a);
        input(field,"向玄钧 AI 新发消息",true);
        field.setBackground(null);field.setTextSize(16*scale());
        compose.addView(field,lp(-1,dp(51),0));
        directComposer(field,compose,freeButton);
        LinearLayout.LayoutParams bounds=lp(-1,-2,0);bounds.setMarginStart(dp(10));bounds.setMarginEnd(dp(10));root.addView(compose,bounds);
    }
