package com.xuanjun.enterprise;

import android.widget.EditText;
import android.widget.TextView;
import android.view.View;
import android.os.Bundle;
import android.content.Intent;
import android.view.WindowInsets;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import com.xuanjun.mobile.UiLanguage;
import java.util.Set;
import java.util.function.Function;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** Included only by --ui-review. No session, chat, directory, update or network client. */
public final class ReviewActivity extends EnterpriseAccountViews implements MeetingInvite.Actions {
    final TrademarkSources trademarkSources=new TrademarkSources();
    private static final String ROOM="local-review";
    private MeetingInvite sheet;
    private String page;
    private EnterprisePages.Data model;
    private String active="project";
    private final EnterpriseDrawer.Position drawerPosition=new EnterpriseDrawer.Position();
    // The frozen language preview changes only the selection in this Activity.
    private String reviewLanguage="简体中文";
    private void reviewLanguagePicker(EditText field){
        field.setText(reviewLanguage);
        field.setOnClickListener(v->{
            String[] labels={"简体中文","繁體中文","English","日本語","한국어","Español","Português","Français",
                "Deutsch","Italiano","Nederlands","Polski","Русский","Українська","العربية","Türkçe",
                "हिन्दी","Bahasa Indonesia","Tiếng Việt","ไทย","বাংলা"};
            android.widget.PopupMenu popup=new android.widget.PopupMenu(this,field);
            for(int i=0;i<labels.length;i++){
                String label=labels[i];
                popup.getMenu().add(0,i+1,i,label).setChecked(label.contentEquals(field.getText()))
                    .setOnMenuItemClickListener(item->{field.setText(label);return true;});
            }
            popup.getMenu().setGroupCheckable(0,true,true);
            popup.show();
        });
    }
    private final java.util.Map<String,String> drafts=new java.util.HashMap<>();
    private EditText composer;
    private String composerKey,chatKey="chat";
    private final java.util.ArrayDeque<String> optimizationHistory=new java.util.ArrayDeque<>();
    private final java.util.ArrayDeque<String> managementHistory=new java.util.ArrayDeque<>();
    private String managementPage;
    private static final int REVIEW_SHOTS=4318,REVIEW_FILES=4319;
    private int pickerRequest;
    private java.util.function.IntConsumer pendingShots;
    private void chooseReviewShots(java.util.function.IntConsumer done){
        chooseLocal(REVIEW_SHOTS,"image/*",done);
    }
    private void chooseLocal(int request,String type,java.util.function.IntConsumer done){
        if(pendingShots!=null)return;
        pendingShots=done;pickerRequest=request;
        Intent pick=new Intent(Intent.ACTION_GET_CONTENT).setType(type).addCategory(Intent.CATEGORY_OPENABLE)
            .putExtra(Intent.EXTRA_LOCAL_ONLY,true).putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true);
        try{startActivityForResult(pick,request);}
        catch(android.content.ActivityNotFoundException|SecurityException unavailable){
            pendingShots=null;done.accept(-1);
        }
    }
    @Override protected void onActivityResult(int request,int result,Intent selected){
        if(ipForm!=null&&CopyrightFlow.ownsRequest(request)){CopyrightFlow.onActivityResult(ipForm,request,result,selected);return;}
        if(ipForm!=null&&TrademarkFlow.ownsRequest(request)){TrademarkFlow.onActivityResult(ipForm,request,result,selected);return;}
        if(request!=pickerRequest){super.onActivityResult(request,result,selected);return;}
        java.util.function.IntConsumer done=pendingShots;pendingShots=null;
        if(done==null)return;
        // Review keeps a count only. Never open or persist the returned files.
        int count=0;
        if(result==RESULT_OK&&selected!=null){
            if(selected.getClipData()!=null)count=selected.getClipData().getItemCount();
            else if(selected.getData()!=null)count=1;
        }
        done.accept(count);
    }
    private String billRef="FW1042";
    private String filterStart="",filterEnd="",filterText="";
    private String walletOrigin="project",giftOrigin="coupon-balance";
    private final java.util.LinkedHashMap<String,String> extraSections=new java.util.LinkedHashMap<>();
    @Override protected void onCreate(Bundle state){
        super.onCreate(state);
        ui=new UiLanguage(this);
        openReviewPage(getIntent());
    }
    @Override protected void onNewIntent(Intent intent){
        super.onNewIntent(intent);
        setIntent(intent);
        openReviewPage(intent);
    }
    private void openReviewPage(Intent intent){
        clearIp();reviewDrafts.clear();
        closeMeetingSheet();
        extraSections.clear();
        billRef="FW1042";
        filterStart=filterEnd=filterText="";
        walletOrigin="project";
        giftOrigin="coupon-balance";
        page=intent.getStringExtra("page");
        if(page==null)page="meeting-invite";
        switch(page){
            case "wallet":case "stored-balance":case "coupon-balance":case "service-balance":case "bill-detail":case "recharge":
            case "checkout-seats":case "checkout-patent":case "checkout":case "checkout-trademark":case "checkout-geo":
            case "checkout-custom":case "checkout-maintenance":case "checkout-seat-payment":case "receipt":
            case "brand":case "staff":case "reward":render(page);return;
            case "optimization":case "optimization-system":case "optimization-feature":case "saas-quote":
                render(page);return;
            case "login":case "first-password":case "reset":case "reset-done":render(page);return;
            case "patent":case "copyright":case "trademark":case "geo":case "lookup":case "maintenance":
            case "patent-submit":case "copyright-flow":case "trademark-flow":case "geo-flow":case "application-progress":
            case "screen-assist":case "profile":case "password":case "ai-name":case "enterprise-info":case "cert":
            case "cert-verified":case "feedback":case "urgent":case "gift":case "languages":
            case "chat":case "management":case "management-finance":case "management-purchase":case "management-sales":
            case "project":case "settings":case "search":case "help":case "login-help":
                render(page);return;
            case "invite":case "meeting":case "meeting-invite":case "meeting-invite-empty":
            case "meeting-invite-denied":case "meeting-invite-history":break;
            default:finish();return;
        }
        render("chat");
        sheet=new MeetingInvite(this,ui,this,ROOM,()->render("project"),()->render("settings"),()->move("drawer"));
        sheet.show();
        if(page.equals("invite"))sheet.chooseMembers();
        else if(!page.equals("meeting"))sheet.choose();
    }
    // Only compiled in the offline review APK.
    private View ipForm;
    private BusinessLink ipLink;
    private final java.util.Map<String,java.util.Map<String,String>> reviewDrafts=new java.util.HashMap<>();
    private void clearIp(){
        if(ipLink!=null)ipLink.revoke();
        if(ipForm!=null){
            if("copyright-flow".equals(active))CopyrightFlow.dispose(ipForm);
            else TrademarkFlow.dispose(ipForm);
        }
        ipLink=null;ipForm=null;
    }
    private TextView ipText(LinearLayout parent,String text,boolean action){
        TextView t=new TextView(this);
        int pad=(int)(12*getResources().getDisplayMetrics().density);
        t.setText(text);t.setTextSize(15);t.setTextColor(action?0xff0757b6:0xff173354);
        t.setBackgroundColor(action?0xffedf5ff:0xffffffff);t.setPadding(pad,pad,pad,pad);
        t.setMinHeight(4*pad);t.setGravity(android.view.Gravity.CENTER_VERTICAL);
        parent.addView(t,-1,-2);return t;
    }
    private void reviewIp(String service,LinearLayout content){
        content.removeAllViews();
        final boolean software="copyright".equals(service);
        String ref="review-"+service;
        TextView note=ipText(content,"当前未连接办理服务。可填写并核对资料，连接后再提交。",false);
        ipLink=new BusinessLink(service,ref,1,new BusinessLink.Host(){
            public boolean active(){return panel==content&&ipLink!=null;}
            private Function<String,String> source(boolean visual,String order,String scope){
                if(!"trademark".equals(service)||!ref.equals(order))return null;
                BusinessLink bound=ipLink;
                return trademarkSources.resolve(visual,order,scope,
                    ()->bound!=null&&ipLink==bound&&active()&&!isFinishing()&&!isDestroyed());
            }
            public Function<String,String> trademarkSearch(String order,String scope){return source(false,order,scope);}
            public Function<String,String> trademarkImageSearch(String order,String scope){return source(true,order,scope);}
            public void fill(String title){
                note.setText(title.isEmpty()?"请重新核对资料。":"名称已回填，尚未提交。请核对申请资料。");
            }
            public void wallet(String ignored){note.setText("当前未连接钱包，请返回企业服务核对订单。");}
        });
        java.util.Map<String,String> draft=reviewDrafts.computeIfAbsent(service,k->new java.util.HashMap<>());
        ipForm=software?CopyrightFlow.createWithDraft(this,ipLink,draft):
            TrademarkFlow.createWithDraft(this,ipLink,(v,s)->v.setText(s),draft);
        content.addView(ipForm,-1,-2);
    }
    private void render(String target){
        boolean fromHelp="help".equals(active)&&("urgent".equals(target)||"feedback".equals(target));
        clearIp();
        if("login".equals(target))reviewDrafts.clear();
        managementPage=target.equals("management")||target.startsWith("management-")?target:null;
        if(managementPage==null)managementHistory.clear();
        if(!optimizationRoute(target))optimizationHistory.clear();
        if(composer!=null){
            if(composer.length()==0)drafts.remove(composerKey);
            else drafts.put(composerKey,composer.getText().toString());
            composer=null;
        }
        if("login".equals(target))drafts.clear();
        LinearLayout root=new LinearLayout(this),header=new LinearLayout(this),content=new LinearLayout(this),footer=new LinearLayout(this);
        for(LinearLayout element:new LinearLayout[]{root,header,content,footer})element.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(android.graphics.Color.WHITE);
        root.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        root.setSaveFromParentEnabled(false);
        if(android.os.Build.VERSION.SDK_INT>=35)root.setOnApplyWindowInsetsListener((v,insets)->{
            android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
            v.setPadding(safe.left,target.equals("login")?0:safe.top,safe.right,safe.bottom);return insets;
        });
        ScrollView scroll=new ScrollView(this);scroll.addView(content);root.addView(header,-1,-2);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));root.addView(footer,-1,-2);
        setContentView(root);
        panel=content;clearAccount();active=target;
        switch(target){
            case "login":loginForm();return;
            case "first-password":firstPassword(this::login,(old,fresh,again)->{});return;
            case "reset":forgotPassword("");return;
            case "reset-done":resetDone();return;
        }
        model=new EnterprisePages.Data();
        if("screen-assist".equals(target))model.reviewAssist=key->{
            switch(key){
                case "view-screen":return "预览 · 仅看屏";
                case "operate-screen":return "预览 · 看屏及操作";
                case "stop-screen":return "已停止协助";
                default:throw new IllegalArgumentException(key);
            }
        };
        model.company="示例企业";model.admin=true;model.bills=true;
        model.languageReviewNotice="此处核对选择与返回路径。全端翻译由语言切换专项验收。";
        model.reviewCertificate=()->render("cert-verified");
        model.reviewLanguageField=this::reviewLanguagePicker;
        model.reviewLanguageCommit=selection->reviewLanguage=selection;
        model.fullNameHint="示例成员";model.assignedName=target.equals("ai-name")?"玄钧AI新":"示例申请";
        model.applicationState=target.equals("cert-verified")?"认证状态 · 示例已认证":"资料待审核";
        model.serviceWindow="2026年12月1日 – 2027年1月1日";model.giftQuote="¥5,000.00 ≈ 740.74 USDT";
        model.counts.put("patent",2L);
        model.prices.put("patent",69900L);model.prices.put("copyright",19900L);
        model.prices.put("trademark",9900L);model.prices.put("geo",99900L);
        model.quotes.put("base","¥99.00 ≈ 14.67 USDT / 30 天");
        model.quotes.put("seat","¥10.00 ≈ 1.48 USDT / 席 / 30 天");
        model.quotes.put("seats","已购 2 席 · 剩余 15 天 / 共 30 天");
        model.quotes.put("expires","统一到期日 2027年1月11日");
        model.quotes.put("checkout-patent","¥699.00 ≈ 103.56 USDT");
        model.quotes.put("checkout","¥199.00 ≈ 29.48 USDT");
        model.quotes.put("checkout-trademark","¥99.00 ≈ 14.67 USDT");
        model.quotes.put("checkout-geo","¥999.00 ≈ 148.00 USDT");
        model.quotes.put("checkout-maintenance","¥99.00 ≈ 14.67 USDT");
        model.quotes.put("checkout-seat-payment","¥5.00 ≈ 0.74 USDT");
        model.seatPreview=n->String.format(java.util.Locale.ROOT,"¥%.2f ≈ %.2f USDT",5.0*n,5.0*n/6.75);
        model.quotes.put("logo","¥9.90 ≈ 1.47 USDT / 次");model.quotes.put("background",model.quotes.get("logo"));
        model.staff.put("local-example","示例员工");
        model.rewardProgress="暂无记录";model.rewardHistory="暂无奖励记录";
        model.reviewRewardPicker=this::chooseReviewShots;
        if(target.equals("receipt"))model.applicationState="模拟数据，未扣款。";
        model.billRef=billRef;model.start=filterStart;model.end=filterEnd;model.search=filterText;
        model.walletOrigin=walletOrigin;model.giftOrigin=giftOrigin;
        model.fromHelp=fromHelp;
        model.balance="¥150.00";model.packageBalance="¥100.00";model.usdt="0.00";model.packageUsdt="0.00";
        model.coupon="¥4,980.00 ≈ 737.78 USDT";
        model.balances.add(new String[]{"退款","+¥30.00"});model.balances.add(new String[]{"支出","−¥80.00"});
        model.packageEntries.add(new String[]{"购入服务包","+¥100.00"});
        model.coupons.add(new String[]{"抵扣券核销","−¥20.00 ≈ 2.96 USDT"});model.coupons.add(new String[]{"企业专属抵扣券发放","+¥5,000.00 ≈ 740.74 USDT"});
        String orderDetails="2026-12-24 · FW1042 · 人民币";
        model.ledger.add(new String[]{"企业版维护费","¥50.00",orderDetails,"部分退款","FW1042"});
        model.ledger.add(new String[]{"员工席位","¥30.00","2026-12-23 · FW1041 · 人民币","已付款","FW1041"});
        model.movements.add(new String[]{"退款","+¥30.00",orderDetails,"余额 ¥150.00","FW1042"});
        model.movements.add(new String[]{"支出","−¥80.00",orderDetails,"余额 ¥120.00","FW1042"});
        model.rooms.put("room:1","企业讨论");model.rooms.put("room:2","财务核对");model.rooms.put("room:3","优化需求");
        model.sections.put("section:0","综合管理");
        model.sections.put("section:1","财务管理");model.sections.put("section:2","采购管理");model.sections.put("section:3","销售管理");
        model.sections.putAll(extraSections);
        model.quotes.put("patent","¥699/件\n≈ 103.56 USDT/件");
        model.quotes.put("copyright","¥199/件\n≈ 29.48 USDT/件");
        model.quotes.put("trademark","¥99/件\n≈ 14.67 USDT/件");
        model.quotes.put("geo","¥999/30天\n≈ 148.00 USDT/30天");
        model.quotes.put("maintenance","¥99/30天\n≈ 14.67 USDT/30天");
        String section=extraSections.get(target);
        switch(target){
            case "optimization":case "optimization-system":case "optimization-feature":case "saas-quote":section=target;break;
            case "management":active="section:0";section=model.sections.get(active);break;
            case "management-finance":active="section:1";section=model.sections.get(active);break;
            case "management-purchase":active="section:2";section=model.sections.get(active);break;
            case "management-sales":active="section:3";section=model.sections.get(active);break;
        }
        if(section!=null||target.equals("chat")){
            EnterpriseChat view=new EnterpriseChat(this,new UiLanguage(this),header,content,footer,section,false,route->{
                if("project".equals(route)&&!managementHistory.isEmpty())render(managementHistory.pop());
                else move(route);
            });
            if(section==null){
                view.allowInvitation();view.phone.setEnabled(true);view.phone.setAlpha(1f);
                view.phone.setOnClickListener(v->move("meeting"));
            }
            composer=view.input;composerKey=target.equals("chat")?chatKey:
                optimizationRoute(target)?chatKey+"\n"+target:target;
            composer.setSaveEnabled(false);
            if(drafts.containsKey(composerKey)){
                composer.setText(drafts.get(composerKey));composer.setSelection(composer.length());
            }
            view.messageBubble(view.prompt(),false);
            view.showComposer(false,true,done->chooseLocal(REVIEW_FILES,"*/*",done));return;
        }
        new EnterprisePages(this,ui,model,key->{billRef=model.billRef;move(key);},header,content,footer,target);
        if("copyright-flow".equals(target)||"trademark-flow".equals(target))
            reviewIp(target.substring(0,target.indexOf('-')),content);
    }
    @Override void loginBrand(EditText user,TextView title,LinearLayout banner){
        title.setText(EnterpriseEntry.banner("远山科技",""));
    }
    @Override void clearAccount(){status=new TextView(this);status.setTextColor(0xff973214);}
    @Override void login(){render("login");}
    @Override void resetCode(EditText user,EditText code){}
    @Override void onSignIn(EditText user,EditText password){}
    @Override void resetPassword(EditText user,EditText code,EditText first,EditText repeat){}
    private static boolean optimizationRoute(String key){
        return "optimization".equals(key)||"optimization-system".equals(key)||
            "optimization-feature".equals(key)||"saas-quote".equals(key);
    }
    private void move(String route){
        if("wallet".equals(route)&&"bill-detail".equals(active)&&model.walletReturnScroll>=0){
            int offset=model.walletReturnScroll;
            render("wallet");
            ScrollView viewport=(ScrollView)panel.getParent();
            viewport.post(()->{if(panel.getParent()==viewport)viewport.scrollTo(0,offset);});
            return;
        }
        if("bill-detail".equals(route)&&"wallet".equals(active)){
            int offset=model.walletReturnScroll;
            render(route);
            model.walletReturnScroll=offset;
            return;
        }
        if(extraSections.containsKey(route)){render(route);return;}
        if("wallet".equals(route)&&("settings".equals(active)||"project".equals(active)))walletOrigin=active;
        if("gift".equals(route))giftOrigin="cert-verified".equals(active)?active:"coupon-balance";
        switch(route){
            case "preview-recharge":if("recharge".equals(active))render("receipt");break;
            case "section-add":
                EnterpriseDialogs.section(this,ui,"",model.sections.values(),name->{
                    String id="section:local-"+extraSections.size();
                    extraSections.put(id,name);render("project");
                    panel.post(()->((ScrollView)panel.getParent()).fullScroll(View.FOCUS_DOWN));
                });break;
            case "filter":
                filterStart=model.start.replace('/','-');filterEnd=model.end.replace('/','-');filterText=model.search;
                render("wallet");break;
            case "drawer":new EnterpriseDrawer(this,ui,active,model,false,key->{
                if(managementPage!=null&&key.matches("section:[0-3]")){
                    if(active.equals(key))return;
                    managementHistory.push(managementPage);
                }
                move(key);
            }).showFrom(drawerPosition);break;
            case "section:0":render("management");break;
            case "wallet":case "stored-balance":case "coupon-balance":case "service-balance":case "bill-detail":case "recharge":
            case "checkout-seats":case "checkout-patent":case "checkout":case "checkout-trademark":case "checkout-geo":
            case "checkout-custom":case "checkout-maintenance":case "checkout-seat-payment":case "receipt":
            case "brand":case "staff":case "reward":render(route);break;
            case "optimization":case "optimization-system":case "optimization-feature":case "saas-quote":
                if(route.equals(active))return;
                if(optimizationRoute(active))optimizationHistory.push(active);
                else optimizationHistory.clear();
                render(route);break;
            case "optimize":optimizationHistory.clear();render("optimization");break;
            case "back":
                if(!optimizationHistory.isEmpty())render(optimizationHistory.pop());
                else render("optimization".equals(active)?"chat":"optimization");
                break;
            case "patent":case "copyright":case "trademark":case "geo":case "maintenance":
            case "patent-submit":case "copyright-flow":case "trademark-flow":case "geo-flow":case "application-progress":
            case "screen-assist":case "profile":case "password":case "ai-name":case "enterprise-info":case "cert":
            case "cert-verified":case "feedback":case "urgent":case "gift":case "languages":render(route);break;
            case "query":render("lookup");break;
            case "assist":render("screen-assist");break;
            case "project":case "settings":case "search":case "help":case "login-help":case "chat":render(route);break;
            case "new-chat":case "room:1":
                chatKey=route;
                if("new-chat".equals(route)){drafts.remove(route);if(route.equals(composerKey))composer=null;}
                render("chat");break;
            case "room:2":case "section:1":render("management-finance");break;
            case "section:2":render("management-purchase");break;
            case "section:3":render("management-sales");break;
            case "login":login();break;
            case "logout":finish();break;
            case "invite":case "meeting":
                sheet=new MeetingInvite(this,new UiLanguage(this),this,ROOM,()->render("project"),()->render("settings"),()->move("drawer"));
                sheet.show();if(route.equals("invite"))sheet.chooseMembers();break;
            default:break;
        }
    }
    private static JSONObject member(String id,String nick,String name,String masked)throws JSONException{
        return new JSONObject().put("id",id).put("kind","member").put("name",name)
            .put("fullname",name).put("nickname",nick).put("maskedEmail",masked);
    }
    @Override public void loadPeople(MeetingInvite view,String room){
        if(view!=sheet||!ROOM.equals(room))return;
        if(page.equals("meeting-invite-denied")){
            view.render("call_candidates",null);view.render("call_history",null);return;
        }
        try{
            JSONArray people=new JSONArray(),history=new JSONArray();
            if(!page.equals("meeting-invite-empty")){
                people.put(member("review-1","小林","林示例","li•••@e•••.invalid"));
                people.put(member("review-2","小周","周示例","zh•••@e•••.invalid"));
                people.put(member("review-3","","陈示例","ch•••@e•••.invalid"));
            }
            if(page.equals("meeting-invite-history")){
                JSONArray earlier=new JSONArray().put(member("review-1","小林","林示例","").put("state","missed"));
                history.put(new JSONObject().put("chat",ROOM).put("caller","review-only").put("participants",earlier));
            }
            view.render("call_candidates",people);view.render("call_history",history);
        }catch(JSONException invalid){finish();}
    }
    @Override public boolean isPreview(){return true;}
    @Override public void start(String room){finish();}
    @Override public void invitePeople(MeetingInvite view,String room,String requestId,Set<String> selected,JSONArray candidates){
        if(view!=sheet||!ROOM.equals(room))return;
        StringBuilder report=new StringBuilder();
        for(int i=0;i<candidates.length();i++){
            JSONObject candidate=candidates.optJSONObject(i);
            if(candidate==null||!selected.contains(candidate.optString("id")))continue;
            if(report.length()!=0)report.append('\n');
            report.append(candidate.optString("name")).append(" · 模拟记录");
        }
        view.reviewSelection("邀请预览 · "+selected.size()+" 人待加入");view.setHistoryText(report.toString());
    }
    private void closeMeetingSheet(){
        if(sheet!=null){sheet.setOnDismissListener(null);sheet.dismiss();sheet=null;}
    }
    @Override protected void onDestroy(){
        clearIp();reviewDrafts.clear();
        pendingShots=null;composer=null;drafts.clear();
        closeMeetingSheet();
        super.onDestroy();
    }
}
