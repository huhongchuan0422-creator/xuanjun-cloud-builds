package com.xuanjun.enterprise;

import android.app.Activity;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.text.*;
import android.view.*;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;
import java.util.*;

/** Native presentation only. The host supplies the authorized entries and operations. */
final class EnterprisePages {
    interface Open {void route(String key);}
    static final class Data {
        String company="",fullName="",fullNameHint="",nickname="",giftQuote="",serviceWindow="",assignedName="",applicationState="";
        boolean admin,bills,hasPending;
        boolean controlsFromHost;
        String walletOrigin="project",giftOrigin="coupon-balance";
        boolean fromHelp;
        String selectedStaff,languageReviewNotice;
        java.util.function.Consumer<EditText> reviewLanguageField;
        java.util.function.Consumer<String> reviewLanguageCommit;
        Runnable reviewCertificate;
        WalletPresentation walletViews;
        WalletPresentation.Quote customQuote;
        java.util.function.BooleanSupplier previewActive;
        java.util.function.Supplier<String> seatInput;
        String rewardHistory="",rewardProgress="",brandHistory="";
        java.util.function.BiConsumer<String,Runnable> rewardSubmit;
        Runnable rewardRefresh;
        java.util.function.Consumer<java.util.function.IntConsumer> reviewRewardPicker;
        java.util.function.Function<String,String> reviewAssist;
        final Map<String,String[]> submitted=new LinkedHashMap<>();
        java.util.function.BiConsumer<String,String> submit;
        java.util.function.IntFunction<String> seatPreview;
        String start="",end="",search="",billRef="",balance="",packageBalance="",coupon="",usdt="",packageUsdt="";
        int walletReturnScroll=-1;
        final Map<String,String> staff=new LinkedHashMap<>();
        final List<String[]> balances=new ArrayList<>(),packageEntries=new ArrayList<>(),coupons=new ArrayList<>();
        boolean movementsKnown=true,couponsKnown=true;
        final List<String[]> ledger=new ArrayList<>(),movements=new ArrayList<>();
        final Map<String,Long> prices=new HashMap<>(),counts=new HashMap<>();
        final Set<String> granted=new HashSet<>();
        final Map<String,String> rooms=new LinkedHashMap<>(),apps=new LinkedHashMap<>(),
            sections=new LinkedHashMap<>(),quotes=new LinkedHashMap<>();
    }
    private final Activity a;
    private final UiLanguage ui;
    private final Open open;
    private final Data data;
    private final Typeface icons;
    private final float scale;
    private final LinearLayout body;
    private final boolean walletPage;
    private static String title(String page){
        switch(page){
            case "project":return "主页";case "settings":return "设置";case "search":return "搜索";
            case "patent":case "patent-submit":return "专利申请";
            case "copyright":case "copyright-flow":return "软著申请";
            case "trademark":case "trademark-flow":return "商标申请";
            case "geo":case "geo-flow":return "GEO 优化";case "lookup":return "知识产权查询";
            case "maintenance":return "企业版维护";case "application-progress":return "办理进度";
            case "gift":return "企业抵扣券";case "profile":return "个人资料";
            case "password":return "账号安全";case "enterprise-info":return "企业资料";
            case "feedback":return "意见直达";case "ai-name":return "AI 昵称";
            case "languages":return "语言选择";case "cert":return "企业认证";case "cert-verified":return "企业认证 · 已认证";
            case "screen-assist":return "看屏协助";
            case "brand":return "个性化服务";case "staff":return "员工权限";case "reward":return "找问题，领奖励";
            case "wallet":return "钱包与账单";case "stored-balance":return "储值余额";case "service-balance":return "服务包余额";
            case "coupon-balance":return "抵扣券明细";case "bill-detail":return "账单明细";case "recharge":return "储值充值";
            case "checkout-seats":return "增购席位";case "checkout-seat-payment":return "席位收银";case "checkout":return "软著收银";
            case "checkout-patent":return "专利收银";case "checkout-trademark":return "商标收银";case "checkout-geo":return "GEO 收银";
            case "checkout-maintenance":return "维护收银";case "checkout-custom":return "定制项目收银";case "receipt":return "支付确认预览";
            default:return "紧急求助";
        }
    }
    private static final int INK=0xff122640,BLUE=0xff155bbb,LINE=0xffe6edf8;
    EnterprisePages(Activity host,UiLanguage copy,Data model,Open actions,LinearLayout header,LinearLayout content,LinearLayout footer,String page){
        a=host;ui=copy;open=actions;data=model;walletPage="wallet".equals(page);
        icons=Typeface.createFromAsset(a.getAssets(),"enterprise-icons.ttf");
        android.util.DisplayMetrics m=a.getResources().getDisplayMetrics();
        boolean fixedControls="screen-assist".equals(page)||"checkout".equals(page)
            ||(page.startsWith("checkout-")&&!"checkout-seats".equals(page));
        scale=fixedControls?1f:Math.max(.9f,Math.min(1f,m.widthPixels/(390f*m.density)));
        int inset=px(fixedControls&&a.getResources().getConfiguration().screenWidthDp<=360?11:16);
        boolean ledger=!model.controlsFromHost&&("stored-balance".equals(page)||"service-balance".equals(page)
            ||"coupon-balance".equals(page)||"bill-detail".equals(page));
        if(ledger){
            // Paint in the existing gutters, without changing the cards' measured bounds or hit targets.
            content.setPadding(0,0,0,0);
            body=new LedgerColumn();
            content.addView(body,-1,-2);
        }else body=content;
        body.setPadding(inset,inset,inset,inset);
        if(content.getParent() instanceof ScrollView)((ScrollView)content.getParent()).setVerticalScrollBarEnabled(false);
        boolean home=page.equals("project"),prefs=page.equals("settings"),loginHelp=page.equals("login-help");
        FrameLayout bar=new FrameLayout(a);
        LinearLayout left=row();left.setPadding(px(15),0,0,0);
        boolean pair=!home&&!prefs&&!loginHelp;
        if(!loginHelp)left.addView(icon("\uf479",25,"打开工作区导航","drawer"),px(pair?40:46),px(46));
        String back=walletPage?data.walletOrigin:page.equals("gift")?data.giftOrigin:EnterpriseDisplayState.parent(page);
        if(data.fromHelp&&("urgent".equals(page)||"feedback".equals(page)))back="help";
        if(pair||loginHelp){
            TextView backIcon=icon("\uf12f",22,"返回",back);
            if(walletPage)backIcon.setPadding(backIcon.getPaddingLeft(),backIcon.getPaddingTop()+px(4),
                backIcon.getPaddingRight(),backIcon.getPaddingBottom());
            left.addView(backIcon,px(pair?40:46),px(46));
        }
        bar.addView(left,new FrameLayout.LayoutParams(-2,-2,Gravity.START|Gravity.CENTER_VERTICAL));
        TextView title=text(title(page),17,true);
        if(page.equals("brand")){title.setTextColor(HEADER_INK);homeWeight(title,600,.009f);}else pageHeading(title);
        if(pair||loginHelp)title.setPadding(px(24),0,0,0);
        if(("geo".equals(page)||"geo-flow".equals(page)||"checkout-geo".equals(page))
                &&("GEO 优化".contentEquals(title.getText())||"GEO 收银".contentEquals(title.getText()))){
            SpannableString caption=new SpannableString(title.getText());
            caption.setSpan(new android.text.style.ScaleXSpan(1.75f),3,4,Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            title.setText(caption);
            title.setPadding(title.getPaddingLeft()+px(1),0,0,0);
        }
        bar.addView(title,new FrameLayout.LayoutParams(-2,-2,Gravity.CENTER));
        if(home&&data.bills){
            FrameLayout.LayoutParams side=new FrameLayout.LayoutParams(px(46),px(46),Gravity.CENTER_VERTICAL|Gravity.END);
            side.setMarginEnd(px(15));bar.addView(icon("\uf615",22,"钱包","wallet"),side);
        }
        header.addView(bar,-1,px(65));divider(header,HEADER_RULE);
        if(!loginHelp)dock(footer,EnterpriseDisplayState.tab(page));
        if(EnterpriseDisplayState.adminPage(page)&&!data.admin){
            LinearLayout deny=card();deny.addView(text("无权进入此设置",16,true));primary(deny,"返回设置","settings",false);return;
        }
        if(data.controlsFromHost)return;
        switch(page){
            case "settings":settings();break;
            case "project":home();break;
            case "search":search();break;
            case "help":case "login-help":help(loginHelp);break;
            case "patent":case "copyright":case "trademark":case "geo":service(page);break;
            case "patent-submit":case "copyright-flow":case "trademark-flow":case "geo-flow":offline(page);break;
            case "maintenance":maintenance();break;
            case "application-progress":progress();break;
            case "gift":gift();break;
            case "lookup":case "profile":case "ai-name":case "enterprise-info":
            case "feedback":case "urgent":case "languages":case "password":form(page);break;
            case "cert":case "cert-verified":certificate(page);break;
            case "screen-assist":assist();break;
            case "wallet":wallet();break;
            case "stored-balance":case "coupon-balance":case "service-balance":case "bill-detail":detail(page);break;
            case "brand":brand();break;
            case "staff":staff();break;
            case "reward":reward();break;
            case "checkout":case "checkout-patent":case "checkout-trademark":case "checkout-geo":case "checkout-maintenance":
            case "checkout-custom":case "checkout-seat-payment":case "checkout-seats":case "receipt":case "recharge":
                checkout(page);break;
            default:throw new IllegalArgumentException("Unknown page");
        }
    }
    private int px(int n){return Math.round(n*scale*a.getResources().getDisplayMetrics().density);}
    private LinearLayout column(){LinearLayout c=new LinearLayout(a);c.setOrientation(LinearLayout.VERTICAL);return c;}
    private LinearLayout row(){LinearLayout r=new LinearLayout(a);r.setGravity(Gravity.CENTER_VERTICAL);return r;}
    private GradientDrawable box(int fill,int line,int radius){
        GradientDrawable b=new GradientDrawable();b.setColor(fill);b.setCornerRadius(px(radius));
        if(line!=0)b.setStroke(Math.max(1,px(1)),line);return b;
    }
    static void emphasis(TextView t){
        t.setTypeface(Typeface.DEFAULT,Typeface.BOLD);t.getPaint().setFakeBoldText(true);
        t.getPaint().setStyle(android.graphics.Paint.Style.FILL_AND_STROKE);
        t.getPaint().setStrokeWidth(t.getTextSize()*.033f);
    }
    private TextView text(String key,int size,boolean bold){
        TextView t=new TextView(a);if(!key.isEmpty())ui.text(t,key);t.setTextSize(size*scale);t.setTextColor(INK);
        if(bold)emphasis(t);
        return t;
    }
    private TextView icon(String code,int size,String label,String route){
        TextView t=text("",size,false);t.setTypeface(icons);t.setText(code);t.setGravity(Gravity.CENTER);
        t.setContentDescription(ui.copy(label));t.setBackground(box(0xfff4f8fd,0,25));
        if(route!=null)t.setOnClickListener(v->open.route(route));return t;
    }
    static final int HEADER_RULE=0xffebeff5,DOCK_RULE=0xffeaf0f6;
    private void divider(LinearLayout parent){divider(parent,LINE);}
    private void divider(LinearLayout parent,int color){View v=new View(a);v.setBackgroundColor(color);parent.addView(v,-1,px(1));}
    static void selectedDockLabel(TextView label){
        homeWeight(label,700,.009f);
    }
    private void dock(LinearLayout parent,int current){
        divider(parent,DOCK_RULE);LinearLayout dock=row();dock.setPadding(px(10),px(5),px(10),px(8));
        String[] words={"主页","玄钧AI新","设置"},targets={"project","chat","settings"},codes={"\uf3d9","\uf24a","\uf3e5"};
        for(int i=0;i<3;i++){
            String route=targets[i];boolean on=i==current;
            LinearLayout tab=column();tab.setGravity(Gravity.CENTER);tab.setSelected(on);
            TextView symbol=icon(codes[i],22,words[i],null),label=text(words[i],13,false);
            if(on)selectedDockLabel(label);
            symbol.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);symbol.setBackground(null);
            // Keep the full label line in the existing tap area. Only shrink an overflowing glyph.
            label.measure(0,0);
            int room=Math.max(1,px(53)-label.getMeasuredHeight());
            symbol.measure(0,0);
            while(symbol.getMeasuredHeight()>room&&symbol.getTextSize()>1f){
                float size=symbol.getTextSize();
                symbol.setTextSize(android.util.TypedValue.COMPLEX_UNIT_PX,
                        Math.max(1f,Math.min(size-1f,size*room/symbol.getMeasuredHeight())));
                symbol.measure(0,0);
            }
            symbol.setTextColor(on?BLUE:DOCK_MUTED);label.setTextColor(symbol.getCurrentTextColor());
            if(walletPage){symbol.setTranslationX(px(1));symbol.setTranslationY(px(2));}
            label.setGravity(Gravity.CENTER);tab.addView(symbol);tab.addView(label);tab.setOnClickListener(v->open.route(route));
            if(on)tab.setBackground(box(0xffedf5ff,0,16));
            dock.addView(tab,new LinearLayout.LayoutParams(0,px(53),1));
        }
        parent.addView(dock,-1,-2);
    }
    private TextView group(String name){
        TextView h=text(name,17,true);h.setMinHeight(px(50));h.setGravity(Gravity.CENTER_VERTICAL);
        h.setPadding(0,px(20),0,px(4));body.addView(h);return h;
    }
    private final class LedgerColumn extends LinearLayout {
        private final android.graphics.Paint shade=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
        LedgerColumn(){
            super(EnterprisePages.this.a);
            setOrientation(VERTICAL);
            setWillNotDraw(false);
            shade.setColor(Color.WHITE);
            shade.setShadowLayer(px(7),0,px(2),0x08233c57);
        }
        @Override protected void onDraw(android.graphics.Canvas canvas){
            super.onDraw(canvas);
            int radius=px(16);
            for(int i=0;i<getChildCount();i++){
                View card=getChildAt(i);
                if(!(card instanceof LinearLayout)||card.getVisibility()!=VISIBLE)continue;
                canvas.drawRoundRect(card.getLeft(),card.getTop(),card.getRight(),card.getBottom(),radius,radius,shade);
            }
        }
    }
    private LinearLayout card(){
        LinearLayout panel=column();panel.setBackground(box(Color.WHITE,0xffdbe7fa,16));
        if(!(body instanceof LedgerColumn))panel.setElevation(px(1));
        int horizontal=px(walletPage?13:17),vertical=px(walletPage?10:17);
        panel.setPadding(horizontal,vertical,horizontal,vertical);
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);lp.topMargin=px(walletPage?(body.getChildCount()==0?0:8):10);
        body.addView(panel,lp);return panel;
    }
    private void append(LinearLayout panel,View view,int gap,int height){
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,height>0?px(height):-2);
        lp.topMargin=px(gap);panel.addView(view,lp);
    }
    private TextView primary(LinearLayout panel,String label,String key,boolean filled){
        TextView button=text(label,walletPage?13:16,false);button.setGravity(Gravity.CENTER);button.setTextColor(filled?Color.WHITE:0xff192e48);
        button.setBackground(box(filled?0xff1356b5:Color.WHITE,filled?0:0xffcfdef7,9));
        if(filled)button.getPaint().setFakeBoldText(true);
        button.setOnClickListener(v->open.route(key));append(panel,button,walletPage?13:10,walletPage?36:44);return button;
    }
    private TextView regularAction(LinearLayout panel,String label,String key){
        TextView action=primary(panel,label,key,true);
        homeWeight(action,400,.004f);
        return action;
    }
    private TextView cardLine(String key,int size,int weight,float line){
        TextView label=text(key,size,false);
        if(weight>400)homeWeight(label,weight,weight==700?.009f:0f);
        int height=Math.round(line*scale*a.getResources().getDisplayMetrics().density);
        label.setIncludeFontPadding(false);
        label.setMinHeight(height);
        label.setGravity(Gravity.CENTER_VERTICAL);
        label.setLineSpacing(Math.max(0,height-label.getLineHeight()),1);
        return label;
    }
    private void service(String key){
        boolean periodic=key.equals("geo");
        LinearLayout use=card();
        use.addView(cardLine(periodic?"服务周期":key.equals("trademark")?"申请商标":"可用申请次数",16,700,24.8f));
        String detail=periodic?data.serviceWindow:key.equals("patent")?data.counts.getOrDefault(key,0L)+" 件":"";
        if(!detail.isEmpty()){
            TextView amount=cardLine("",16,400,24.8f);amount.setText(detail);amount.setLetterSpacing(.02f);append(use,amount,9,0);
        }
        TextView enter=regularAction(use,"进入"+(periodic?" GEO 优化":title(key)+"系统"),key.equals("patent")?"patent-submit":key+"-flow");
        ((LinearLayout.LayoutParams)enter.getLayoutParams()).topMargin=px(9);
        LinearLayout purchase=card();purchase.addView(cardLine(periodic?"续购服务":"增购申请次数",16,700,24.8f));
        TextView price=cardLine("",13,500,18.85f);price.setTextColor(0xff23589b);
        price.setText(data.quotes.getOrDefault(key,ui.copy("暂时无法取得报价，请刷新。")));
        if(price.getText().toString().contains("\n")){
            price.setLineSpacing(0,1);
            price.setMinHeight(Math.round(37.7f*scale*a.getResources().getDisplayMetrics().density));
        }
        price.setLetterSpacing(.025f);append(purchase,price,13,0);
        TextView next=primary(purchase,periodic?"续购服务":"继续购买次数","purchase:"+key,false);
        ((LinearLayout.LayoutParams)next.getLayoutParams()).topMargin=px(13);
        String checkout="copyright".equals(key)?"checkout":"checkout-"+key;
        if(("copyright".equals(key)||"trademark".equals(key))&&data.submit!=null&&data.admin&&data.bills&&data.prices.getOrDefault(key,0L)>0)
            next.setOnClickListener(v->EnterpriseDialogs.walletChoice(a,ui,title(checkout),data.quotes.get(checkout),
                null,0,"购买次数",null,choice->open.route("purchase:"+key+":"+choice)));
        else next.setOnClickListener(v->EnterpriseDialogs.wallet(a,ui,title(checkout),data.quotes.get(checkout),
            periodic?"订阅品牌":"购买次数",data.submit!=null&&data.admin&&data.bills&&data.prices.getOrDefault(key,0L)>0?
            ()->open.route("purchase:"+key):null));
        for(Map.Entry<String,String[]> entry:data.submitted.entrySet()){
            if(key.equals(entry.getValue()[0]))link(body,entry.getValue()[1],"case:"+entry.getKey());
        }
    }
    private void offline(String key){
        LinearLayout panel=card();
        TextView hint=text(key.equals("patent-submit")?"暂未连接专利申请工作区。":key.equals("trademark-flow")?
            "暂未连接商标办理工作区。":key.equals("copyright-flow")?"软著申请服务暂未开放。":"暂未连接当前企业品牌的 GEO 工作区。",16,false);
        hint.setTextColor(0xff526681);hint.setMinHeight(px(44));hint.setGravity(Gravity.CENTER_VERTICAL);hint.setPadding(0,0,0,px(10));panel.addView(hint);
    }
    private void maintenance(){
        for(String key:new String[]{"maintenance","seat"}){
            boolean base=key.equals("maintenance");LinearLayout panel=card();
            panel.setBackground(box(Color.WHITE,0xffe1e9f3,16));
            panel.addView(cardLine(base?"基础服务费":"员工席位",16,700,24.8f));
            TextView quote=cardLine("",16,400,24.8f);quote.setText(data.quotes.getOrDefault(base?"base":"seat",ui.copy("等待订单报价")));
            quote.setLetterSpacing(.035f);append(panel,quote,9,0);
            TextView hint=cardLine(base?"首次登录后的前三个周期免基础费。":"老板不计席。增购按当期剩余天数计价。",13,400,20.15f);
            hint.setTextColor(0xff526681);append(panel,hint,9,0);
            TextView buy=primary(panel,base?"购买维护":"增购席位",base?"service-details":"checkout-seats",base);
            buy.setBackground(box(base?0xff1356b5:Color.WHITE,base?0:0xffd4e0ee,9));
            if(base)homeWeight(buy,400,.004f);
            ((LinearLayout.LayoutParams)buy.getLayoutParams()).topMargin=px(9);
            if(base)buy.setOnClickListener(v->EnterpriseDialogs.wallet(a,ui,title("checkout-maintenance"),
                data.quotes.get("checkout-maintenance"),"购买维护",data.submit!=null&&data.admin&&data.bills?
                ()->open.route("service-details"):null));
        }
    }
    private void progress(){
        LinearLayout panel=card();
        TextView name=text("",16,true),state=text("",16,true);name.setText(data.assignedName);state.setText(data.applicationState);
        LinearLayout line=new LinearLayout(a){
            @Override protected void onMeasure(int w,int h){
                float needed=android.text.Layout.getDesiredWidth(name.getText(),name.getPaint())+
                        android.text.Layout.getDesiredWidth(state.getText(),state.getPaint())+px(10);
                boolean stack=MeasureSpec.getMode(w)!=MeasureSpec.UNSPECIFIED&&needed>MeasureSpec.getSize(w);
                setOrientation(stack?VERTICAL:HORIZONTAL);
                LinearLayout.LayoutParams left=(LinearLayout.LayoutParams)name.getLayoutParams();
                left.width=stack?-1:0;left.weight=stack?0:1;
                ((LinearLayout.LayoutParams)state.getLayoutParams()).topMargin=stack?px(5):0;
                super.onMeasure(w,h);
            }
        };
        line.setGravity(Gravity.CENTER_VERTICAL);
        line.addView(name,new LinearLayout.LayoutParams(0,-2,1));line.addView(state);panel.addView(line);
    }
    private void gift(){
        LinearLayout panel=card();TextView label=text("企业专属抵扣券",13,false);label.setTextColor(0xff526681);panel.addView(label);
        TextView amount=text("",19,false);homeWeight(amount,700,0f);
        amount.setText(data.giftQuote.isEmpty()?ui.copy("暂时无法取得报价，请刷新。"):data.giftQuote);
        if(!data.giftQuote.isEmpty())amount.setTranslationY(-px(2));
        amount.setLetterSpacing(.015f);append(panel,amount,9,0);group("领取条件");
        TextView steps=text("1.  录入至少两名已绑定且启用的员工（不含管理员）。\n2.  通过企业认证。\n3.  企业钱包首笔储值实际到账满人民币 1,000 元。",16,false);
        SpannableString list=new SpannableString(steps.getText());
        boolean chinese=simplifiedChinese();
        if(chinese){
            java.util.regex.Matcher marker=java.util.regex.Pattern.compile("(?m)^[123]\\.  ").matcher(list);
            while(marker.find())list.setSpan(new android.text.style.ScaleXSpan(.25f),
                    marker.end()-2,marker.end()-1,Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
        }
        list.setSpan(new android.text.style.LeadingMarginSpan.Standard(0,px(chinese?17:18)),0,list.length(),Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
        steps.setText(list);steps.setLineSpacing(0,1.05f);
        steps.setPadding(px(chinese?22:21),px(11),0,px(15));body.addView(steps);
        TextView note=text("三项均满足后自动发放，同一认证主体限领一次。",16,false);note.setTextColor(0xff526681);body.addView(note);
        // The approved conditions block ends at the same proportional height on different densities.
        LinearLayout conditions=column();
        int width=a.getResources().getDisplayMetrics().widthPixels;
        conditions.setMinimumHeight(Math.round(width*344f/390f)-body.getPaddingTop());
        while(body.getChildCount()>0){
            View item=body.getChildAt(0);
            body.removeViewAt(0);
            conditions.addView(item);
        }
        body.addView(conditions,-1,-2);
        group("如何抵扣");
        TextView rules=text("平台服务费每笔最多抵扣 50%（第三方费用除外），Token 流量使用费最多抵扣 30%。",16,false);
        rules.setLetterSpacing(.015f);
        if(simplifiedChinese()&&width/a.getResources().getDisplayMetrics().density>=360)
            rules.setText(rules.getText().toString().replace("第三方费用除外），Token","第三方费用除\n外），Token"));
        body.addView(rules);
    }
    private void form(String page){
        LinearLayout card=card();String label="问题说明",value="",button="预览保存";
        switch(page){
            case "lookup":label="搜索名称或申请号";button="预览查询";break;
            case "profile":label="姓名";value=data.fullName;break;
            case "ai-name":label="昵称";value=data.assignedName;button="保存";break;
            case "enterprise-info":label="企业名称";value=data.company;break;
            case "feedback":label="意见";break;
            case "password":label="新密码";break;
            case "languages":label="界面语言";button="预览选择";break;
        }
        TextView caption=text(label,16,false);caption.setMinHeight(px(25));caption.setGravity(Gravity.CENTER_VERTICAL);card.addView(caption);
        boolean multi=page.equals("urgent")||page.equals("feedback");
        EditText input=new EditText(a);input.setTextSize(16*scale);input.setSingleLine(!multi);input.setTextColor(INK);
        input.setId(View.generateViewId());caption.setLabelFor(input.getId());
        input.setBackground(box(Color.WHITE,0xffcfdef7,12));input.setPadding(px(10),px(6),px(10),px(6));input.setText(value);
        input.setHintTextColor(0xff858585);
        if(page.equals("profile")&&!data.fullNameHint.isEmpty())input.setHint(data.fullNameHint);
        if(page.equals("enterprise-info")&&data.submit==null){input.setText("");input.setHint(data.company);}
        input.setSaveEnabled(false);input.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        if(page.equals("password"))input.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
        if(page.equals("urgent"))input.setGravity(Gravity.TOP|Gravity.START);
        if(page.equals("password")||page.equals("profile")||page.equals("enterprise-info")||page.equals("urgent")){
            com.xuanjun.mobile.InviteFocusRing.bind(card,input,0xff1356b5,px(2),px(2),px(12));
        }
        if(page.equals("languages")){
            selectStyle(input);
            if(data.reviewLanguageField!=null){
                input.setKeyListener(null);input.setCursorVisible(false);input.setShowSoftInputOnFocus(false);
                input.setFocusableInTouchMode(false);input.setFocusable(true);
                com.xuanjun.mobile.InviteFocusRing.bind(card,input,0xff1356b5,px(2),px(2),px(12));
                data.reviewLanguageField.accept(input);
            }else{
                android.content.res.Resources resources=a.getResources();
                ui.text(input,()->{
                    Locale lang=resources.getConfiguration().getLocales().get(0);
                    if(!"zh".equals(lang.getLanguage()))return lang.getDisplayName(lang);
                    boolean traditional="Hant".equals(lang.getScript())||
                        (lang.getScript().isEmpty()&&("TW".equals(lang.getCountry())||
                        "HK".equals(lang.getCountry())||"MO".equals(lang.getCountry())));
                    return traditional?"繁體中文":"简体中文";
                });
                input.setFocusable(false);input.setOnClickListener(v->open.route("choose-language"));
            }
        }
        if(page.equals("urgent")){
            int twoLines=2*input.getLineHeight()+input.getPaddingTop()+input.getPaddingBottom();
            LinearLayout.LayoutParams area=new LinearLayout.LayoutParams(-1,Math.max(px(65),twoLines));
            area.topMargin=px(4);card.addView(input,area);
        }else append(card,input,4,multi?65:46);
        if(page.equals("feedback"))fileField(card,"添加截图（选填）","attachment");
        TextView submit=primary(card,button,"form:"+page,true);
        if(multi||page.equals("profile")||page.equals("languages")||page.equals("lookup")||
                page.equals("password")||page.equals("enterprise-info")||page.equals("ai-name"))
            homeWeight(submit,400,page.equals("languages")||page.equals("lookup")?.008f:.004f);
        submit.setOnClickListener(v->{
            if(data.submit!=null)data.submit.accept(page,input.getText().toString());
            else if(page.equals("languages")){
                if(data.reviewLanguageCommit!=null)data.reviewLanguageCommit.accept(input.getText().toString());
                open.route("settings");
            }
            else if(page.equals("lookup")&&input.getText().toString().trim().isEmpty())input.requestFocus();
            else EnterpriseDialogs.notice(a,ui,"操作预览","已预览当前操作的确认路径。");
        });
        if(page.equals("languages")&&data.languageReviewNotice!=null)note(card,data.languageReviewNotice);
    }
    private void fileField(LinearLayout card,String title,String route){
        boolean brandPicker=route.equals("choose-logo")||route.equals("choose-background");
        TextView fieldLabel=text(title,16,false);
        if(brandPicker||route.equals("choose-license")||route.equals("attachment"))
            fieldLabel.setMinHeight(px(25));
        append(card,fieldLabel,brandPicker?9:10,0);
        LinearLayout holder=row();holder.setBackground(box(Color.WHITE,0xffcfdef7,12));holder.setPadding(px(10),0,px(10),0);
        TextView pick=text("选择文件",15,false);pick.setPadding(px(6),px(2),px(6),px(2));pick.setBackground(box(0xffefefef,0xff767676,2));
        pick.setMinWidth(px(80));pick.setGravity(Gravity.CENTER);pick.setTextSize(16*scale);
        TextView empty=text(simplifiedChinese()?" 未选择任何文件":" 未选择文件",brandPicker?16:15,false);
        if(brandPicker){
            pick.setTextColor(0xff192e48);empty.setTextColor(0xff192e48);
            pick.setPadding(px(6),px(1),px(6),px(1));
            empty.setTranslationY(-px(1));
        }
        holder.addView(pick);
        boolean license=route.equals("choose-license");
        if(license){
            holder.setMinimumHeight(px(46));
            holder.addView(empty,new LinearLayout.LayoutParams(0,-2,1));
        }else holder.addView(empty);
        holder.setOnClickListener(v->open.route(route));append(card,holder,4,license?0:46);
    }
    private void certificate(String page){
        LinearLayout panel=card();
        if(page.equals("cert-verified")){
            TextView status=text("",16,false);status.setText(data.applicationState);panel.addView(status);
            ((LinearLayout.LayoutParams)primary(panel,"查看企业权益","gift",false).getLayoutParams()).topMargin=px(9);return;
        }
        panel.addView(cardLine("统一社会信用代码",16,400,24.8f));EditText input=new EditText(a);input.setSingleLine();
        input.setBackground(box(Color.WHITE,0xffcfdef7,12));input.setSaveEnabled(false);input.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        input.setTextSize(16*scale);input.setTextColor(INK);input.setPadding(px(10),px(6),px(10),px(6));
        com.xuanjun.mobile.InviteFocusRing.bind(panel,input,0xff1356b5,px(2),px(2),px(12));
        append(panel,input,4,46);fileField(panel,"选择证明文件","choose-license");
        TextView preview=primary(panel,"预览认证结果","choose-license",true);
        if(data.submit==null&&data.reviewCertificate!=null)preview.setOnClickListener(v->data.reviewCertificate.run());
        homeWeight(preview,400,.004f);
        ((LinearLayout.LayoutParams)preview.getLayoutParams()).topMargin=px(20);
    }
    private void assist(){
        LinearLayout panel=card();panel.setBackground(box(Color.WHITE,0xffe1e9f3,16));
        panel.addView(cardLine("选择本次协助范围",16,400,24.8f));
        TextView view=regularAction(panel,"仅授权看屏","view-screen");
        TextView operate=primary(panel,"授权点击和输入","operate-screen",false);
        TextView stop=primary(panel,"停止协助","stop-screen",false);
        view.setBackground(box(0xff1356b5,0,9));
        operate.setBackground(box(Color.WHITE,0xffd4e0ee,9));
        stop.setBackground(box(Color.WHITE,0xffd4e0ee,9));
        ((LinearLayout.LayoutParams)view.getLayoutParams()).topMargin=px(9);
        ((LinearLayout.LayoutParams)operate.getLayoutParams()).topMargin=px(9);
        LinearLayout.LayoutParams stopLayout=(LinearLayout.LayoutParams)stop.getLayoutParams();
        stopLayout.topMargin=px(18);
        if(data.reviewAssist!=null){
            TextView message=cardLine("",16,400,24.8f);
            message.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
            message.setVisibility(View.GONE);
            LinearLayout.LayoutParams statusLayout=new LinearLayout.LayoutParams(-1,-2);
            statusLayout.topMargin=px(9);
            panel.addView(message,panel.indexOfChild(stop),statusLayout);
            java.util.function.Consumer<String> preview=key->{
                message.setText(data.reviewAssist.apply(key));
                message.setVisibility(View.VISIBLE);
                stopLayout.topMargin=px(9);
                stop.setLayoutParams(stopLayout);
            };
            view.setOnClickListener(v->preview.accept("view-screen"));
            operate.setOnClickListener(v->preview.accept("operate-screen"));
            stop.setOnClickListener(v->preview.accept("stop-screen"));
        }
    }
    private String known(String value){return value==null||value.isEmpty()?ui.copy("暂未取得"):value;}
    private void pair(LinearLayout p,String first,String second,boolean strong,int gap){
        pair(p,first,second,strong,!strong,gap);
    }
    private void pair(LinearLayout p,String first,String second,boolean boldLeft,boolean boldRight,int gap){
        pair(p,first,second,boldLeft,boldRight,gap,false);
    }
    private void amountRow(LinearLayout p,String first,String second,boolean boldLeft,int gap){
        pair(p,first,second,boldLeft,true,gap,true);
    }
    private void pair(LinearLayout p,String first,String second,boolean boldLeft,boolean boldRight,int gap,boolean detailAmount){
        TextView left=text("",16,boldLeft),right=text("",16,boldRight);
        left.setText(first);right.setText(known(second));
        if(detailAmount&&second!=null&&!second.isEmpty())homeWeight(right,700,0f);
        if(boldRight&&right.getText().toString().contains("¥"))right.setLetterSpacing(detailAmount?.012f:.05f);
        for(TextView t:new TextView[]{left,right}){t.setMinHeight(px(25));t.setGravity(Gravity.CENTER_VERTICAL);}
        appendPair(p,left,right,gap,detailAmount);
    }
    private void walletOrderHeader(LinearLayout panel,String title,String amount){
        TextView left=cardLine("",15,700,23.25f),right=cardLine("",16,700,24.8f);
        left.setText(title);
        right.setText(known(amount));
        homeWeight(right,700,0f);
        right.setLetterSpacing(0f);
        LinearLayout line=appendPair(panel,left,right,0,!walletPage);
        // Center the 15sp and 16sp boxes without shifting the amount below the row at narrow widths.
        line.setBaselineAligned(false);
        line.setGravity(Gravity.CENTER_VERTICAL);
    }
    private LinearLayout appendPair(LinearLayout p,TextView left,TextView right,int gap,boolean detail){
        final boolean adjust=detail&&right.getText().toString().contains("¥");
        final float original=right.getLetterSpacing();
        float density=a.getResources().getDisplayMetrics().density;
        // Keep the tracking of signed movement rows independent of the unsigned allowance.
        float wideSpacing=.056f;
        if(detail&&right.getText().toString().startsWith("¥"))
            wideSpacing-=.004f*Math.max(0f,Math.min(2f,density-1f));
        final float expanded=right.getText().length()>12?wideSpacing:.0625f;
        final android.graphics.Paint measured=adjust?new android.graphics.Paint(right.getPaint()):null;
        LinearLayout line=new LinearLayout(a){
            @Override protected void onMeasure(int widthSpec,int heightSpec){
                int w=View.MeasureSpec.getSize(widthSpec);
                float label=left.getPaint().measureText(left.getText().toString());
                String value=right.getText().toString();
                if(adjust){
                    // Respect the original row break and never widen a value past the card.
                    measured.set(right.getPaint());
                    measured.setLetterSpacing(original);
                    float natural=measured.measureText(value);
                    boolean stacked=label+natural+px(10)>w;
                    measured.setLetterSpacing(expanded);
                    float limit=stacked?w:w-label-px(10);
                    float spacing=measured.measureText(value)+px(1)<=limit?expanded:original;
                    if(right.getLetterSpacing()!=spacing)right.setLetterSpacing(spacing);
                }
                boolean wrap=w>0&&label+right.getPaint().measureText(value)+px(10)>w;
                int direction=wrap?VERTICAL:HORIZONTAL;
                if(getOrientation()!=direction){
                    setOrientation(direction);
                    LinearLayout.LayoutParams first=(LinearLayout.LayoutParams)left.getLayoutParams();
                    first.width=wrap?-1:0;first.weight=wrap?0:1;
                    ((LinearLayout.LayoutParams)right.getLayoutParams()).topMargin=wrap?px(5):0;
                }
                super.onMeasure(widthSpec,heightSpec);
            }
        };
        line.addView(left,new LinearLayout.LayoutParams(0,-2,1));
        line.addView(right);append(p,line,gap,0);
        return line;
    }
    private void note(LinearLayout p,String copy){
        TextView line=text("",13,false);line.setText(copy);line.setTextColor(0xff546985);line.setMinHeight(px(20));append(p,line,walletPage?14:9,0);
    }
    private EditText input(LinearLayout panel,String key,String value,boolean numeric){
        TextView caption=text(key,16,false);caption.setMinHeight(px(25));caption.setGravity(Gravity.CENTER_VERTICAL);
        append(panel,caption,walletPage&&panel.getChildCount()==1?14:panel.getChildCount()>0?10:0,0);
        EditText field=new EditText(a);field.setTextSize(16*scale);field.setSingleLine(true);
        field.setBackground(box(Color.WHITE,0xffcfdef7,12));field.setPadding(px(10),0,px(10),0);
        if(numeric)field.setInputType(InputType.TYPE_CLASS_NUMBER);field.setText(value);
        field.setContentDescription(ui.copy(key));field.setSaveEnabled(false);field.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        append(panel,field,4,46);return field;
    }
    private void checkout(String key){
        if(key.equals("receipt")){
            group("订单待确认");TextView state=text("",16,false);state.setText(data.applicationState);state.setTextColor(0xff546985);
            append(body,state,0,0);
            TextView wallet=primary(body,"打开钱包与账单","wallet",true);
            wallet.setPadding(px(13),0,px(13),0);wallet.getLayoutParams().width=-2;
            ((LinearLayout.LayoutParams)wallet.getLayoutParams()).topMargin=px(15);return;
        }
        LinearLayout p=card();
        if(key.equals("recharge")){
            TextView result=text("",15,false);
            TextView currency=selector(p,"币种",new String[]{ui.copy("人民币"),"USDT"},index->{});
            EditText amount=input(p,"储值金额","",true);
            amount.setInputType(InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL);
            TextWatcher invalidatePreview=new TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(Editable e){
                    result.setVisibility(View.GONE);amount.setError(null);
                }
            };
            currency.addTextChangedListener(invalidatePreview);
            amount.addTextChangedListener(invalidatePreview);
            TextView preview=regularAction(p,"预览确认","preview-recharge");
            if(data.walletViews!=null&&data.walletViews.limit>0){
                append(p,result,10,0);result.setVisibility(View.GONE);
                preview.setOnClickListener(v->{
                    if(data.previewActive==null||!data.previewActive.getAsBoolean())return;
                    if("USDT".contentEquals(currency.getText())){
                        String raw=amount.getText().toString().trim();
                        if(!raw.matches("[0-9]{1,17}(?:[.][0-9]{1,2})?")||new java.math.BigDecimal(raw).signum()<=0){
                            amount.setError(ui.copy("请输入有效金额"));return;
                        }
                        result.setText(ui.copy("储值金额")+" "+new java.math.BigDecimal(raw).setScale(2).toPlainString()
                                +" USDT · "+ui.copy("仅预览，未创建充值订单。"));
                        result.setVisibility(View.VISIBLE);return;
                    }
                    long fen=WalletPresentation.previewFen(amount.getText().toString(),data.walletViews.limit);
                    if(fen==0){amount.setError(ui.copy("请输入有效金额")+" · "+ui.copy("最高")+" "+money(data.walletViews.limit));return;}
                    result.setText(ui.copy("储值金额")+" "+money(fen)+" · "+ui.copy("仅预览，未创建充值订单。"));
                    result.setVisibility(View.VISIBLE);
                });
            }else preview.setOnClickListener(v->{
                if(WalletPresentation.previewFen(amount.getText().toString(),Long.MAX_VALUE)==0){
                    amount.setError(ui.copy("请输入有效金额"));return;
                }
                open.route("preview-recharge");
            });
            return;
        }
        boolean periodOrder=key.equals("checkout-maintenance")||key.equals("checkout-seat-payment");
        if(periodOrder||key.equals("checkout-seats"))p.setBackground(box(Color.WHITE,0xffe1e9f3,16));
        if(key.equals("checkout-seats")){
            p.addView(checkoutLine("当前维护周期",true));
            for(String label:new String[]{"seats","expires"}){
                TextView value=checkoutLine("",false);value.setText(known(data.quotes.get(label)));
                if(simplifiedChinese()){
                    value.setLetterSpacing(label.equals("seats")?.025f:.017f);
                    value.setTranslationY(px(1));
                }
                append(p,value,8,0);
            }
            EditText quantity=input(p,"新增席位数","1",true);
            quantity.setBackground(box(Color.WHITE,0xffd4e0ee,12));
            quantity.setTextColor(0xff142640);
            data.seatInput=()->quantity.getText().toString().trim();
            LinearLayout line=row();line.addView(checkoutLine("本次应付",true),new LinearLayout.LayoutParams(0,-2,1));
            TextView amount=text("",16,false);amount.setLetterSpacing(.035f);amount.setText(known(data.quotes.get("checkout-seat-payment")));line.addView(amount);
            append(p,line,8,0);
            quantity.addTextChangedListener(new TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(Editable s){
                    if(data.seatPreview!=null){
                        amount.setText(data.seatPreview.apply(EnterpriseDisplayState.seatPreviewCount(s.toString())));
                    }else amount.setText("1".equals(s.toString())?known(data.quotes.get("checkout-seat-payment")):ui.copy("等待订单报价"));
                }
            });
            TextView preview=regularAction(p,"预览支付","checkout-seat-payment");
            preview.setBackground(box(0xff1356b5,0,9));
            preview.setOnClickListener(v->{
                EnterpriseDialogs.wallet(a,ui,title("checkout-seat-payment"),amount.getText().toString(),
                    "查看增购报价",data.submit!=null&&data.admin&&data.bills?
                    ()->data.submit.accept(key,quantity.getText().toString()):null);
            });return;
        }
        p.addView(checkoutLine("确认订单",true));
        String amount=data.quotes.get(key);
        TextView summary=new TextView(a){
            @Override protected void onMeasure(int widthSpec,int heightSpec){
                super.onMeasure(widthSpec,heightSpec);
                // Keep the same line box for a wrapped quote without clipping larger system fonts.
                int minimum=Math.round(getTextSize()*1.55f*getLineCount());
                if(getMeasuredHeight()<minimum)
                    setMeasuredDimension(getMeasuredWidthAndState(),resolveSizeAndState(minimum,heightSpec,0));
            }
        };
        summary.setTextSize(16*scale);summary.setTextColor(0xff142640);
        summary.setGravity(Gravity.CENTER_VERTICAL);
        summary.setLineSpacing(Math.max(0,px(25)-summary.getLineHeight()),1);
        summary.setText(ui.copy(title(key))+(amount==null?"":" · "+ui.copy("应付")+" "+amount));
        summary.setLetterSpacing(periodOrder&&simplifiedChinese()?.030f:.023f);append(p,summary,8,0);
        if(key.equals("checkout-custom")&&data.customQuote!=null){
            WalletPresentation.Quote order=data.customQuote;
            TextView name=text("",16,true);name.setText(order.subject);append(p,name,10,0);
            if(!order.summary.isEmpty())note(p,ui.copy("本期交付")+" · "+order.summary);
            pair(p,ui.copy("本期款"),money(order.price),false,10);
            pair(p,ui.copy("可用抵扣"),"−"+money(order.deduction),false,10);
            pair(p,ui.copy("本期应付 · 人民币"),money(order.net),true,10);
            TextView more=primary(p,"查看报价和交付范围","scope",false);
            TextView detail=text("",15,false);detail.setText(order.scope);append(p,detail,10,0);detail.setVisibility(View.GONE);
            more.setOnClickListener(v->{if(data.previewActive!=null&&data.previewActive.getAsBoolean())
                detail.setVisibility(detail.getVisibility()==View.VISIBLE?View.GONE:View.VISIBLE);});
            note(p,ui.copy("仅核对报价，返回钱包后按原订单办理。"));
        }
        LinearLayout payment=column();payment.setVisibility(View.GONE);
        payment.addView(cardLine("钱包支付",16,700,24f));
        TextView orderAmount=cardLine("",16,400,25f);orderAmount.setText(amount==null?ui.copy("等待订单报价"):ui.copy("订单金额")+" "+amount);
        payment.addView(orderAmount);payment.addView(cardLine("抵扣券和可用余额暂未取得。",16,400,25f));
        TextView disabled=primary(payment,"确认支付","",false);disabled.setOnClickListener(null);disabled.setEnabled(false);disabled.setAlpha(.6f);
        ((LinearLayout.LayoutParams)disabled.getLayoutParams()).topMargin=0;
        disabled.getLayoutParams().width=-2;disabled.setPadding(px(13),0,px(13),0);
        append(p,payment,10,0);
        TextView confirm=regularAction(p,"确认购买","confirm:"+key);
        if(key.equals("checkout-custom")&&data.customQuote!=null&&data.submit==null){
            confirm.setOnClickListener(null);confirm.setEnabled(false);confirm.setAlpha(.58f);
        }
        if(periodOrder)confirm.setBackground(box(0xff1356b5,0,9));
        if(data.submit==null&&data.customQuote==null)confirm.setOnClickListener(v->{
            ((LinearLayout.LayoutParams)confirm.getLayoutParams()).topMargin=px(9);
            payment.setVisibility(View.VISIBLE);
            payment.post(()->payment.requestRectangleOnScreen(new android.graphics.Rect(0,0,payment.getWidth(),payment.getHeight())));
        });
    }
    private String money(long fen){return String.format(Locale.CHINA,"¥%,d.%02d",fen/100,fen%100);}
    private TextView checkoutLine(String label,boolean bold){
        TextView line=text(label,16,bold);
        line.setMinHeight(px(25));
        return line;
    }
    private boolean simplifiedChinese(){
        Locale lang=a.getResources().getConfiguration().getLocales().get(0);
        return "zh".equals(lang.getLanguage())&&("Hans".equals(lang.getScript())||
            (lang.getScript().isEmpty()&&!("TW".equals(lang.getCountry())||"HK".equals(lang.getCountry())||"MO".equals(lang.getCountry()))));
    }
    private android.graphics.drawable.Drawable fieldIcon(boolean calendar){
        int size=px(calendar?14:12);
        android.graphics.drawable.Drawable glyph=new android.graphics.drawable.Drawable(){
            final android.graphics.Paint pen=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            @Override public void draw(android.graphics.Canvas canvas){
                android.graphics.Rect frame=getBounds();
                canvas.save();canvas.translate(frame.left,frame.top);canvas.scale(frame.width()/14f,frame.height()/14f);
                pen.setStyle(android.graphics.Paint.Style.STROKE);pen.setColor(calendar?Color.BLACK:INK);
                pen.setStrokeWidth(calendar?1.25f:2.1f);
                if(calendar){
                    canvas.drawRoundRect(1.6f,2f,12.4f,13f,1.2f,1.2f,pen);
                    canvas.drawLine(2,4.6f,12,4.6f,pen);
                    canvas.drawLine(4,0,4,3,pen);canvas.drawLine(10,0,10,3,pen);
                }else{
                    android.graphics.Path angle=new android.graphics.Path();angle.moveTo(2,5);angle.lineTo(7,10);angle.lineTo(12,5);
                    canvas.drawPath(angle,pen);
                }
                canvas.restore();
            }
            @Override public void setAlpha(int alpha){pen.setAlpha(alpha);}
            @Override public void setColorFilter(android.graphics.ColorFilter f){pen.setColorFilter(f);}
            @Override public int getIntrinsicWidth(){return size;}
            @Override public int getIntrinsicHeight(){return size;}
            @Override public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
        };
        glyph.setBounds(0,0,size,size);return glyph;
    }
    private void selectStyle(EditText field){
        field.setTextColor(INK);
        field.setPaddingRelative(px(13),field.getPaddingTop(),px(4),field.getPaddingBottom());
        field.setCompoundDrawablesRelative(null,null,fieldIcon(false),null);
    }
    private EditText dateInput(LinearLayout parent,String key,String iso){
        EditText field=input(parent,key,iso.replace('-','/'),false);
        if(simplifiedChinese()){
            SpannableString hint=new SpannableString("年/月/日");
            hint.setSpan(new android.text.style.LeadingMarginSpan.Standard(px(5)),0,hint.length(),Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            hint.setSpan(new android.text.style.ScaleXSpan(1.16f),0,hint.length(),Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            field.setHint(hint);
        }else field.setHint("yyyy/mm/日");
        field.setHintTextColor(INK);
        field.setInputType(InputType.TYPE_CLASS_DATETIME|InputType.TYPE_DATETIME_VARIATION_DATE);
        field.setTextColor(0xff192e48);
        if(simplifiedChinese()){
            // The empty date hint has its own spacing. Only widen entered digits.
            field.setTextScaleX(field.length()==0?1f:1.08f);
            field.addTextChangedListener(new TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(Editable value){field.setTextScaleX(value.length()==0?1f:1.08f);}
            });
        }
        com.xuanjun.mobile.InviteFocusRing.bind(parent,field,0xff1356b5,px(2),px(2),px(12));
        field.setPaddingRelative(px(10),0,px(42),0);
        ViewGroup.LayoutParams layout=field.getLayoutParams();parent.removeView(field);
        FrameLayout date=new FrameLayout(a);date.addView(field,-1,-1);
        ImageButton calendar=new ImageButton(a);calendar.setContentDescription(ui.copy(key));calendar.setBackground(null);
        android.graphics.drawable.Drawable calendarGlyph=fieldIcon(true);calendar.setImageDrawable(calendarGlyph);
        calendar.setPadding(px(13),px(16),px(13),px(16));calendar.setScaleType(ImageView.ScaleType.FIT_CENTER);
        calendar.setOnClickListener(v->{
            java.time.LocalDate current;
            try{current=java.time.LocalDate.parse(field.getText().toString().replace('/','-'));}
            catch(java.time.format.DateTimeParseException invalid){current=java.time.LocalDate.now();}
            android.app.DatePickerDialog picker=new android.app.DatePickerDialog(a,
                (view,y,m,d)->field.setText(String.format(Locale.ROOT,"%04d/%02d/%02d",y,m+1,d)),
                current.getYear(),current.getMonthValue()-1,current.getDayOfMonth());
            picker.setTitle(ui.copy(key));picker.show();
        });
        date.addView(calendar,new FrameLayout.LayoutParams(px(40),-1,Gravity.END|Gravity.CENTER_VERTICAL));
        parent.addView(date,layout);return field;
    }
    private void wallet(){
        if(data.hasPending)link(body,"待付款服务订单","pending-orders");
        for(boolean stored:new boolean[]{true,false}){
            LinearLayout p=card();TextView caption=cardLine(stored?"储值余额":"服务包余额",15,700,23.25f);
            caption.setMinHeight(px(23));p.addView(caption);
            LinearLayout totals=row();
            TextView money=cardLine("",14,600,21.7f),usdt=cardLine("",14,600,21.7f);
            money.setText(ui.copy("人民币")+" "+known(stored?data.balance:data.packageBalance));
            usdt.setText(known(stored?data.usdt:data.packageUsdt)+" USDT");
            homeWeight(money,600,.009f);homeWeight(usdt,600,.009f);
            money.setLetterSpacing(0f);usdt.setLetterSpacing(0f);
            totals.addView(money,new LinearLayout.LayoutParams(0,-2,1));totals.addView(new Space(a),px(8),1);totals.addView(usdt,new LinearLayout.LayoutParams(0,-2,1));
            totals.setMinimumHeight(px(22));append(p,totals,14,0);primary(p,"查看明细",stored?"stored-balance":"service-balance",false);
            if(stored&&data.walletViews!=null&&data.walletViews.limit>0)
                primary(p,"储值充值","recharge",false).getLayoutParams().height=px(36);
        }
        if(data.walletViews!=null)for(WalletPresentation.Quote quote:data.walletViews.orders.values()){
            LinearLayout order=card();pair(order,quote.subject,money(quote.net),true,0);note(order,quote.displayNo);
            primary(order,"查看报价和交付范围","checkout-custom:"+quote.reference,false);
        }
        LinearLayout ticket=card();TextView heading=cardLine("企业抵扣券",15,700,23.25f);ticket.addView(heading);
        TextView remaining=cardLine("",16,700,24.8f);remaining.setText(known(data.coupon));append(ticket,remaining,14,0);
        TextView shared=text("人民币和 USDT 共用一份额度",13,false);shared.setMinHeight(px(20));shared.setTextColor(0xff546985);
        append(ticket,shared,13,0);TextView more=primary(ticket,"抵扣券明细","coupon-balance",false);
        homeWeight(remaining,700,0f);remaining.setLetterSpacing(0f);
        ((LinearLayout.LayoutParams)more.getLayoutParams()).topMargin=px(16);
        LinearLayout p=card();TextView records=cardLine("订单与流水",15,700,23.25f);p.addView(records);
        EditText from=dateInput(p,"起始日期",data.start),until=dateInput(p,"结束日期",data.end),search=input(p,"消费项目或单号",data.search,false);
        TextView query=primary(p,"查询","filter",true);query.getLayoutParams().height=px(36);
        ((LinearLayout.LayoutParams)query.getLayoutParams()).topMargin=px(14);
        query.setOnClickListener(v->{
            data.start=from.getText().toString();data.end=until.getText().toString();data.search=search.getText().toString().trim();open.route("filter");
        });
        boolean found=false;
        for(String[] item:data.ledger){
            if(!EnterpriseDisplayState.matches(item,data.search,data.start,data.end))continue;
            found=true;
            LinearLayout bill=card();walletOrderHeader(bill,item[0],item[1]);note(bill,item[2]);note(bill,item[3]);
            TextView detail=primary(bill,"查看记录","bill-detail",false);((LinearLayout.LayoutParams)detail.getLayoutParams()).topMargin=px(17);
            detail.setOnClickListener(v->{
                data.walletReturnScroll=body.getParent() instanceof ScrollView
                    ?((ScrollView)body.getParent()).getScrollY():-1;
                data.billRef=item[4];
                open.route("bill-detail");
            });
        }
        if(!found)append(body,text("暂无匹配记录",16,false),10,0);
    }
    private void billReference(LinearLayout panel,String value){
        TextView line=text("",13,false);line.setText(value);line.setTextColor(0xff546985);
        line.setMinHeight(px(20));
        line.setBreakStrategy(Layout.BREAK_STRATEGY_BALANCED);
        line.setHyphenationFrequency(Layout.HYPHENATION_FREQUENCY_NONE);
        append(panel,line,9,0);
    }
    private void assetReference(LinearLayout panel,String[] row){
        if(row.length>2&&!row[2].isEmpty())billReference(panel,row[2]);
    }
    private void detail(String page){
        if(page.equals("bill-detail")){
            for(String[] row:data.ledger)if(row[4].equals(data.billRef)){
                LinearLayout panel=card();walletOrderHeader(panel,row[0],row[1]);billReference(panel,row[2]);note(panel,row[3]);
                panel.setMinimumHeight(px(117));
                panel.setPadding(px(17),px(16),px(17),px(16));break;
            }
            homeWeight(group("关联流水"),700,0f);
            List<String[]> matches=EnterpriseDisplayState.related(data.movements,data.billRef);
            boolean firstRecord=true;
            for(String[] row:matches){
                LinearLayout panel=card();walletOrderHeader(panel,row[0],row[1]);billReference(panel,row[2]);note(panel,row[3]);
                panel.setMinimumHeight(px(firstRecord?118:117));
                panel.setPadding(px(17),px(16),px(17),px(firstRecord?17:16));
                if(firstRecord)((LinearLayout.LayoutParams)panel.getLayoutParams()).topMargin=px(6);
                firstRecord=false;
            }
            if(matches.isEmpty()){
                // The heading and the empty line both include native font padding.
                append(body,text(data.movementsKnown?"暂无关联流水":"暂未取得关联流水。",16,false),-1,0);
            }
            return;
        }
        LinearLayout panel=card();
        if(page.equals("coupon-balance")){
            amountRow(panel,ui.copy("可用额度"),data.coupon,false,0);note(panel,ui.copy("人民币和 USDT 共用一份额度"));
            LinearLayout rules=link(panel,"企业专属抵扣券 · 抵扣规则","gift");
            ((LinearLayout.LayoutParams)rules.getLayoutParams()).topMargin=px(8);homeWeight(group("使用记录"),700,0f);
            boolean firstRecord=true;
            for(String[] line:data.coupons){
                LinearLayout item=card();amountRow(item,line[0],line[1],false,0);
                assetReference(item,line);
                if(firstRecord)((LinearLayout.LayoutParams)item.getLayoutParams()).topMargin=px(6);
                firstRecord=false;
            }
            if(data.coupons.isEmpty())note(body,ui.copy(data.couponsKnown?"暂无记录":"暂未取得关联流水。"));return;
        }
        boolean stored=page.equals("stored-balance");
        pair(panel,ui.copy("人民币"),stored?data.balance:data.packageBalance,true,0);
        pair(panel,"USDT",stored?data.usdt:data.packageUsdt,true,9);
        for(String[] row:(stored?data.balances:data.packageEntries)){
            amountRow(panel,row[0],row[1],false,9);
            assetReference(panel,row);
        }
    }
    private void brand(){
        for(boolean logo:new boolean[]{true,false}){
            LinearLayout panel=card();
            TextView heading=brandHeading(logo?"更换 Logo":"更换登录背景");
            heading.setTextColor(0xff142640);heading.setTranslationY(-px(1));
            if(logo&&simplifiedChinese())heading.setLetterSpacing(.055f);
            heading.setMinHeight(px(25));panel.addView(heading);
            TextView value=text("",16,false);value.setText(known(data.quotes.get(logo?"logo":"background")));value.setLetterSpacing(.035f);value.setMinHeight(px(25));append(panel,value,8,0);
            fileField(panel,"选择图片",logo?"choose-logo":"choose-background");
            TextView buy=primary(panel,logo?"购买更换 Logo":"购买更换背景","brand-details",true);
            homeWeight(buy,400,.008f);
            if(logo)((LinearLayout.LayoutParams)buy.getLayoutParams()).topMargin=px(9);
        }
        LinearLayout panel=card();panel.addView(brandHeading("更换效果预览"));
        for(String name:new String[]{"登录页","工作区顶栏"}){
            TextView label=text(name,16,false);label.setBackground(box(0xfff4f8fd,0xffdbe6f4,10));label.setPadding(px(12),px(10),px(12),px(10));append(panel,label,17,name.equals("登录页")?95:46);
        }
        LinearLayout purchased=card();purchased.addView(brandHeading("已购样式 · 免费回退"));
        append(purchased,text("暂未取得已购样式记录。",16,false),9,0);
        LinearLayout history=card();history.addView(brandHeading("预览历史"));
        if(!data.brandHistory.isEmpty())note(history,data.brandHistory);
        else history.setPadding(px(17),px(17),px(17),px(26));
        body.setPadding(px(16),px(16),px(16),px(26));
    }
    private TextView brandHeading(String title){
        TextView heading=text(title,16,false);
        homeWeight(heading,700,0f);
        return heading;
    }
    private void staff(){
        LinearLayout panel=card();
        if(data.staff.isEmpty()){
            panel.addView(text("暂无可选员工。",16,false));
            if(data.submit!=null)primary(panel,"员工权限","manage-staff",false);
            return;
        }
        String[] names=data.staff.values().toArray(new String[0]),ids=data.staff.keySet().toArray(new String[0]);
        data.selectedStaff=ids[0];
        selector(panel,"成员",names,index->data.selectedStaff=ids[index]);
        // A choice in this viewer never changes group membership or role.
        TextView role=selector(panel,"身份",new String[]{ui.copy("员工"),ui.copy("管理员")},index->{});
        TextView preview=primary(panel,"预览授权","manage-staff",true);
        homeWeight(preview,400,.007f);
        preview.setOnClickListener(v->{
            if(data.submit==null)EnterpriseDialogs.notice(a,ui,"操作预览","已预览当前操作的确认路径。");
            else if(ui.copy("管理员").contentEquals(role.getText()))EnterpriseDialogs.notice(a,ui,"预览授权","未修改员工身份。");
            else open.route("manage-staff");
        });
    }
    private TextView selector(LinearLayout panel,String title,String[] choices,java.util.function.IntConsumer selected){
        EditText field=input(panel,title,choices[0],false);
        field.setKeyListener(null);field.setCursorVisible(false);field.setShowSoftInputOnFocus(false);
        field.setFocusableInTouchMode(false);field.setFocusable(true);
        com.xuanjun.mobile.InviteFocusRing.bind(panel,field,0xff1356b5,px(2),px(2),px(12));
        selectStyle(field);
        field.setOnClickListener(v->{
            android.widget.PopupMenu list=new android.widget.PopupMenu(a,v);
            for(int i=0;i<choices.length;i++){
                final int index=i;
                list.getMenu().add(0,i+1,i,choices[i]).setOnMenuItemClickListener(item->{
                    field.setText(choices[index]);selected.accept(index);return true;
                });
            }
            list.show();
        });
        return field;
    }
    private static final String REWARD_LIMITS="每单最多抵 50%（单次上限 ¥50）\n有效期 30 天 · 限用 1 次";
    private void reward(){
        LinearLayout panel=card();LinearLayout banner=row();
        GradientDrawable gradient=box(0xffedf5ff,0xffbdd8ff,14);
        gradient.setColors(new int[]{0xffe2efff,0xfff5faff});
        gradient.setOrientation(GradientDrawable.Orientation.LEFT_RIGHT);banner.setBackground(gradient);
        banner.setPadding(px(15),px(11),px(15),px(11));LinearLayout labels=column();
        TextView title=text("找问题，领奖励",16,false);homeWeight(title,600,0f);
        title.setTextColor(0xff104b9d);labels.addView(title);
        TextView summary=text("2 点生态权益值 + 50 元抵扣券",13,false);
        summary.setTextColor(0xff164d89);summary.setTranslationY(-px(1));
        if(simplifiedChinese())summary.setLetterSpacing(.018f);
        labels.addView(summary);
        TextView limits=text(REWARD_LIMITS,13,false);limits.setTextColor(0xff164d89);labels.addView(limits);
        LinearLayout.LayoutParams labelSpace=new LinearLayout.LayoutParams(0,-2,1);
        labelSpace.setMarginEnd(px(6));banner.addView(labels,labelSpace);
        TextView go=text("去反馈",13,true);go.setTextColor(Color.WHITE);go.setGravity(Gravity.CENTER);go.setBackground(box(0xff155bbc,0,10));
        go.setMinWidth(px(59));go.setMinHeight(px(34));go.setPadding(px(5),0,px(5),0);
        banner.addView(go,-2,-2);panel.addView(banner);
        TextView progressTitle=text("处理进度",15,false);homeWeight(progressTitle,700,0f);append(panel,progressTitle,20,0);
        TextView progress=text("",16,false);progress.setText(known(data.rewardProgress));append(panel,progress,10,0);
        TextView historyTitle=text("奖励记录",15,false);homeWeight(historyTitle,700,0f);append(panel,historyTitle,8,0);
        TextView rewards=text("",16,false);rewards.setText(known(data.rewardHistory));append(panel,rewards,10,0);
        View.OnClickListener openForm=v->rewardDialog(progress);
        banner.setOnClickListener(openForm);go.setOnClickListener(openForm);
        Runnable refresh=()->{
            if(!progress.isAttachedToWindow())return;
            progress.setText(known(data.rewardProgress));
            if(rewardStatus!=null)rewardStatus.setText(progress.getText());
        };
        data.rewardRefresh=refresh;
        progress.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
            public void onViewAttachedToWindow(View v){}
            public void onViewDetachedFromWindow(View v){
                if(data.rewardRefresh==refresh)data.rewardRefresh=null;
                if(rewardWindow!=null)rewardWindow.dismiss();
                rewardDraft=reviewLines="";reviewFiles=0;
            }
        });
    }
    private android.app.Dialog rewardWindow;
    private TextView rewardStatus;
    private EditText rewardInput;
    private String rewardDraft="",reviewLines="";
    private int reviewFiles;
    private void rewardDialog(TextView progress){
        if(rewardWindow!=null||a.isFinishing()||a.isDestroyed()||!progress.isAttachedToWindow())return;
        boolean review=data.reviewRewardPicker!=null&&data.rewardSubmit==null;
        android.app.Dialog popup=new android.app.Dialog(a,android.R.style.Theme_Material_Light_NoActionBar);
        rewardWindow=popup;
        Window w=popup.getWindow();
        w.setBackgroundDrawable(new android.graphics.drawable.ColorDrawable(Color.TRANSPARENT));
        w.clearFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND);
        w.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        FrameLayout shade=new FrameLayout(a);shade.setBackgroundColor(0x70122843);shade.setPadding(0,px(20),0,px(20));
        ScrollView scroll=new ScrollView(a);
        shade.addView(scroll,new FrameLayout.LayoutParams(Math.min(px(336),a.getResources().getDisplayMetrics().widthPixels-px(32)),-2,Gravity.CENTER));
        LinearLayout content=column();content.setBackground(box(Color.WHITE,0,16));content.setPadding(px(16),px(16),px(16),px(16));
        scroll.addView(content,-1,-2);
        LinearLayout head=row(),intro=column();head.setGravity(Gravity.TOP);
        TextView title=text("找问题，领奖励",14,true);title.setMinHeight(px(22));intro.addView(title);
        TextView rewardInfo=text("每个核实有效的问题奖励 2 点生态权益值和 50 元抵扣券。",14,false);
        rewardInfo.setMinHeight(px(43));intro.addView(rewardInfo);
        head.addView(intro,new LinearLayout.LayoutParams(0,-2,1));
        TextView close=text("×",24,false);close.setContentDescription(ui.copy("关闭"));close.setGravity(Gravity.CENTER);
        close.setPaddingRelative(px(10),0,0,0);
        close.setOnClickListener(v->popup.dismiss());head.addView(close,px(44),px(44));content.addView(head);
        append(content,text(REWARD_LIMITS,13,false),0,0);
        TextView caption=text("问题描述",14,false);append(content,caption,0,0);
        EditText desc=new EditText(a);rewardInput=desc;desc.setId(View.generateViewId());caption.setLabelFor(desc.getId());
        desc.setTextSize(14*scale);desc.setTextColor(INK);desc.setGravity(Gravity.TOP|Gravity.START);
        desc.setSingleLine(false);desc.setSaveEnabled(false);desc.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        desc.setFilters(new InputFilter[]{new InputFilter.LengthFilter(4000)});
        desc.setBackground(box(Color.WHITE,0xffd1def3,8));desc.setPadding(px(8),px(8),px(8),px(8));
        ui.hint(desc,"在哪个页面，做了什么，出现了什么问题？");desc.setText(rewardDraft);
        com.xuanjun.mobile.InviteFocusRing.bind(content,desc,0xff1356b5,px(2),px(2),px(8));
        desc.setLines(4);desc.setMinimumHeight(px(105));
        append(content,desc,9,0);
        append(content,text("添加截图（选填）",14,false),23,0);
        LinearLayout files=row();files.setBackground(box(Color.WHITE,0xffd1def3,8));files.setPadding(px(8),px(8),px(8),px(8));
        TextView choose=text("选择文件",13,false);choose.setBackground(box(0xffefefef,0xff777777,2));choose.setGravity(Gravity.CENTER);
        choose.setMinWidth(px(72));choose.setMinHeight(px(26));choose.setPadding(px(6),0,px(6),0);
        files.addView(choose,-2,-2);
        TextView fileState=text("",13,false);fileState.setPadding(px(4),0,0,0);
        files.setMinimumHeight(px(43));
        files.addView(fileState,new LinearLayout.LayoutParams(0,-2,1));
        TextView remove=text("移除",13,false);remove.setTextColor(0xff1356b5);remove.setGravity(Gravity.CENTER);
        remove.setContentDescription(ui.copy("移除已选截图"));remove.setMinWidth(px(44));remove.setMinHeight(px(26));
        files.addView(remove,-2,-2);append(content,files,10,0);
        TextView pickerError=text("暂时无法选择文件。",13,false);
        pickerError.setTextColor(0xff973214);pickerError.setVisibility(View.GONE);
        pickerError.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        append(content,pickerError,4,0);
        if(!review){
            choose.setEnabled(false);choose.setTextColor(0xff65738a);
            choose.setBackground(box(0xfff3f6fa,0xffd1def3,2));
        }
        Runnable refreshFiles=()->{
            pickerError.setVisibility(View.GONE);
            remove.setVisibility(reviewFiles>0?View.VISIBLE:View.GONE);
            if(!review)ui.text(fileState,"当前通道暂不支持截图。");
            else if(reviewFiles>0)ui.text(fileState,"已选择 {0} 张截图（仅预览）",String.valueOf(reviewFiles));
            else ui.text(fileState,"未选择文件");
        };
        refreshFiles.run();
        if(review)files.setOnClickListener(v->{
            data.reviewRewardPicker.accept(count->{
                if(rewardWindow!=popup||!popup.isShowing())return;
                if(count<0){
                    if(reviewFiles==0)ui.text(fileState,"暂时无法选择文件。");
                    else pickerError.setVisibility(View.VISIBLE);
                    return;
                }
                if(count>0)reviewFiles=count;
                refreshFiles.run();
            });
        });
        TextView submit=text("提交问题",15,false);submit.setTextColor(Color.WHITE);submit.setGravity(Gravity.CENTER);
        submit.setBackground(box(0xff155bbc,0,9));submit.setPadding(px(9),0,px(9),0);
        submit.setMinHeight(px(44));append(content,submit,24,0);
        append(content,text("处理进度",15,true),0,0);
        TextView status=text("",14,false);rewardStatus=status;status.setText(progress.getText());append(content,status,0,0);
        remove.setOnClickListener(v->{
            reviewFiles=0;refreshFiles.run();
            if(!review)status.setText(progress.getText());
        });
        submit.setOnClickListener(v->{
            String value=desc.getText().toString().trim();
            if(value.isEmpty()){desc.requestFocus();desc.setError(ui.copy("请填写问题描述"));return;}
            if(review){
                reviewLines=value+(reviewFiles>0?" · "+fileState.getText():"")+" · "+ui.copy("仅供预览，未实际提交或发奖")+(reviewLines.isEmpty()?"":"\n"+reviewLines);
                status.setText(reviewLines);progress.setText(reviewLines);
                desc.setText("");reviewFiles=0;refreshFiles.run();return;
            }
            if(reviewFiles>0){ui.text(status,"当前通道暂不支持截图，请先移除已选截图。");return;}
            if(data.rewardSubmit==null){ui.text(status,"反馈服务暂不可用。");return;}
            data.rewardSubmit.accept(value,()->{
                if(!progress.isAttachedToWindow())return;
                progress.setText(known(data.rewardProgress));
                if(rewardStatus!=null)rewardStatus.setText(progress.getText());
                if(rewardInput!=null&&value.equals(rewardInput.getText().toString().trim()))rewardInput.setText("");
                if(value.equals(rewardDraft.trim()))rewardDraft="";
            });
        });
        popup.setOnDismissListener(d->{
            rewardDraft=progress.isAttachedToWindow()?desc.getText().toString():"";
            desc.setText("");rewardWindow=null;rewardStatus=null;rewardInput=null;
        });
        popup.setContentView(shade);popup.show();w.setLayout(-1,-1);
    }
    private LinearLayout link(LinearLayout parent,String name,String route){
        return link(parent,name,route,LINE);
    }
    private LinearLayout link(LinearLayout parent,String name,String route,int dividerColor){
        LinearLayout line=row();line.setMinimumHeight(px(51));line.setPadding(px(2),0,px(2),0);
        boolean business=route.contains(":");
        TextView value=text(business?"":name,16,false);if(business)value.setText(name);
        line.addView(value,new LinearLayout.LayoutParams(0,-2,1));line.addView(text("›",16,false));
        value.setTextColor(0xff192e48);line.setOnClickListener(v->open.route(route));
        LinearLayout.LayoutParams pos=new LinearLayout.LayoutParams(-1,-2);
        if(parent.getChildCount()>0&&parent.getChildAt(parent.getChildCount()-1).getClass()==View.class)pos.topMargin=px(7);
        parent.addView(line,pos);divider(parent,dividerColor);return line;
    }
    private void settingsLink(String name,String route){
        link(body,name,route,0xffe8edf4);
    }
    private void settings(){
        group("账号");settingsLink("个人资料","profile");settingsLink("账号安全","password");settingsLink("语言选择","languages");
        group("企业");
        TextView enterpriseHeading=(TextView)body.getChildAt(body.getChildCount()-1);
        enterpriseHeading.setMinHeight(px(51));
        if(data.admin){
            settingsLink("AI 昵称","ai-name");
            settingsLink("企业资料","enterprise-info");settingsLink("员工权限","staff");
            settingsLink("企业认证","cert");settingsLink("个性化服务","brand");
        }
        if(data.bills)settingsLink("钱包与账单","wallet");
        group("偏好与帮助");body.getChildAt(body.getChildCount()-1).setOnClickListener(v->open.route("help"));
        settingsLink("意见直达","feedback");settingsLink("找问题，领奖励","reward");settingsLink("紧急求助","urgent");
        TextView exit=text("退出登录",15,false);exit.setGravity(Gravity.CENTER);exit.setPadding(px(12),0,px(12),0);
        exit.setBackground(box(Color.WHITE,0xffcfdef7,8));exit.setOnClickListener(v->open.route("logout"));
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-2,px(44));p.topMargin=px(20);body.addView(exit,p);
        append(body,EnterpriseReader.links(a,ui),1,0);
    }
    private void help(boolean login){
        LinearLayout card=column();card.setBackground(box(Color.WHITE,0xffdbe7fa,16));card.setPadding(px(16),px(16),px(16),px(16));
        if(login){
            card.setMinimumHeight(px(156));
            TextView hint=text("账户登录、邮箱验证或访问异常时，可向企业管理员求助。",16,false);
            hint.setMinHeight(px(55));
            hint.setTextColor(0xff546985);
            hint.setLineSpacing(0,1.05f);
            // Measure the rendered fallback font as well as the default typeface.
            hint.addOnLayoutChangeListener((v,l,t,r,b,oldL,oldT,oldR,oldB)->{
                android.text.Layout layout=hint.getLayout();
                if(layout==null||layout.getLineCount()<2)return;
                int step=layout.getLineBaseline(1)-layout.getLineBaseline(0);
                int missing=Math.round(hint.getTextSize()*25f/16f)-step;
                if(step>0&&missing>0&&hint.getLineSpacingExtra()==0)
                    hint.post(()->hint.setLineSpacing(missing,hint.getLineSpacingMultiplier()));
            });
            hint.setPadding(0,px(6),0,0);card.addView(hint);
            TextView loginLink=text("返回登录",16,false);loginLink.setGravity(Gravity.CENTER);
            loginLink.setTextColor(0xff192e48);
            loginLink.setBackground(box(Color.WHITE,0xffcfdef7,8));loginLink.setOnClickListener(v->open.route("login"));
            LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,px(44));p.topMargin=px(24);card.addView(loginLink,p);
        }else{card.setPadding(px(17),px(17),px(17),px(17));link(card,"提交紧急问题","urgent");link(card,"反馈建议","feedback");}
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=px(10);body.addView(card,p);
    }
    private void search(){
        LinearLayout card=column();card.setBackground(box(Color.WHITE,0xffdbe7fa,16));card.setPadding(px(17),px(16),px(17),px(17));
        LinearLayout.LayoutParams holder=new LinearLayout.LayoutParams(-1,-2);holder.topMargin=px(10);body.addView(card,holder);
        TextView caption=text("搜索企业入口",16,false);caption.setPadding(0,0,0,px(5));card.addView(caption);
        EditText query=new EditText(a);query.setSingleLine();ui.hint(query,"项目、钱包或服务");query.setTextSize(16*scale);
        query.setId(View.generateViewId());caption.setLabelFor(query.getId());
        query.setBackground(box(Color.WHITE,0xffcfdef7,12));query.setTextColor(0xff192e48);
        query.setHintTextColor(0xff757575);
        FrameLayout searchBox=new FrameLayout(a);searchBox.addView(query,-1,-1);
        com.xuanjun.mobile.InviteFocusRing.bind(card,query,0xff1356b5,px(2),px(2),px(12));
        TextView clear=text("×",18,true);clear.setTextColor(0xff365e9b);clear.setGravity(Gravity.CENTER);
        clear.setContentDescription(ui.copy("清空搜索"));
        clear.setOnClickListener(v->{query.getText().clear();query.requestFocus();});
        searchBox.addView(clear,new FrameLayout.LayoutParams(px(44),-1,Gravity.END));
        card.addView(searchBox,-1,px(46));LinearLayout results=column();append(card,results,9,0);
        Map<String,String> options=new LinkedHashMap<>();options.put("project","主页");options.put("chat","对话");
        if(data.bills)options.put("wallet","钱包与账单");
        if(data.admin){options.put("maintenance","企业版维护");options.put("staff","员工权限");}
        options.put("optimization","智能优化");options.put("gift","企业抵扣券");options.putAll(data.apps);
        Runnable update=()->{
            results.removeAllViews();String q=query.getText().toString().toLowerCase(Locale.ROOT).trim();
            clear.setVisibility(query.length()>0?View.VISIBLE:View.GONE);
            query.setPaddingRelative(px(10),0,px(query.length()>0?44:10),0);
            for(Map.Entry<String,String> item:options.entrySet())if(item.getValue().toLowerCase(Locale.ROOT).contains(q))link(results,item.getValue(),item.getKey());
            if(results.getChildCount()==0)results.addView(text("未找到入口",16,false));
        };
        query.addTextChangedListener(new TextWatcher(){
            public void afterTextChanged(Editable e){update.run();}
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
        });update.run();
    }
    private void homeWeight(TextView label,int weight){homeWeight(label,weight,weight==700?.016f:0f);}
    private static final int HEADER_INK=0xff142640;
    static final int DOCK_MUTED=0xff5b6a7e;
    static void pageHeading(TextView label){label.setTextColor(HEADER_INK);homeWeight(label,600,.016f);}
    static void homeWeight(TextView label,int weight,float stroke){
        label.setTypeface(android.os.Build.VERSION.SDK_INT>=28
            ? Typeface.create(Typeface.DEFAULT,weight,false)
            : Typeface.create(weight<600?"sans-serif-medium":"sans-serif",weight>=700?Typeface.BOLD:Typeface.NORMAL));
        label.getPaint().setFakeBoldText(false);
        label.getPaint().setStyle(stroke>0?android.graphics.Paint.Style.FILL_AND_STROKE:android.graphics.Paint.Style.FILL);
        label.getPaint().setStrokeWidth(label.getTextSize()*stroke);
    }
    private void home(){
        body.setClipChildren(false);
        LinearLayout org=row();org.setMinimumHeight(px(31));TextView name=text("",16,true);name.setText(data.company);
        TextView role=text(data.admin?"管理员":"员工",13,false);
        homeWeight(name,600);name.setTranslationY(-px(4));role.setTranslationY(-px(3));
        org.addView(name,new LinearLayout.LayoutParams(0,-2,1));org.addView(role);body.addView(org,-1,-2);
        LinearLayout newChat=link(body,"新建聊天","new-chat");
        newChat.setMinimumHeight(px(44));
        for(int i=0;i<newChat.getChildCount();i++)newChat.getChildAt(i).setTranslationY(-px(3));
        LinearLayout toggle=row();toggle.setMinimumHeight(px(44));TextView historyLabel=text("聊天记录",16,true);
        homeWeight(historyLabel,600,.005f);historyLabel.setTextColor(0xff122b46);
        historyLabel.setTranslationY(px(1));
        toggle.addView(historyLabel,new LinearLayout.LayoutParams(0,-2,1));
        TextView plus=text("",13,false);plus.setTextColor(0xff527197);plus.setText("＋");toggle.addView(plus);body.addView(toggle,-1,-2);divider(body,0xffe5edf7);
        LinearLayout history=column();history.setVisibility(View.GONE);body.addView(history,-1,-2);
        for(Map.Entry<String,String> e:data.rooms.entrySet())link(history,e.getValue(),e.getKey());
        toggle.setOnClickListener(v->{boolean show=history.getVisibility()!=View.VISIBLE;history.setVisibility(show?View.VISIBLE:View.GONE);plus.setText(show?"−":"＋");});
        group("我的应用");homeWeight((TextView)body.getChildAt(body.getChildCount()-1),700);
        for(Map.Entry<String,String> e:data.apps.entrySet())link(body,e.getValue(),e.getKey());
        if(data.admin){
            group("企业服务");homeWeight((TextView)body.getChildAt(body.getChildCount()-1),700);
            Map<String,String> products=new LinkedHashMap<>();
            products.put("patent","专利申请");products.put("copyright","软著申请");products.put("trademark","商标申请");
            products.put("geo","GEO 优化");products.put("maintenance","企业版维护");products.put("query","知识产权查询");
            grid(products,true);
        }
        if(!data.sections.isEmpty()||data.admin){
            group("企业管理");homeWeight((TextView)body.getChildAt(body.getChildCount()-1),700,.007f);Map<String,String> sections=new LinkedHashMap<>(data.sections);
            sections.values().remove("综合管理");
            if(data.admin)sections.put("section-add","＋");grid(sections,false);
        }
        if(data.bills){
            LinearLayout wallet=link(body,"钱包与账单","wallet");
            ((LinearLayout.LayoutParams)wallet.getLayoutParams()).topMargin=px(17);
            TextView caption=(TextView)wallet.getChildAt(0);caption.setTextSize(17*scale);homeWeight(caption,700,.009f);
            wallet.setPadding(0,0,0,0);
            body.getChildAt(body.indexOfChild(wallet)+1).setVisibility(View.GONE);
            body.setPadding(px(16),px(16),px(16),px(33));
        }
    }
    private void grid(Map<String,String> items,boolean service){
        String[] symbols={"\uf3d1","\uf263","\uf1f7","\uf3fb","\uf17a","\uf4cf","\uf199","\uf459"};
        int[] colors={0xff14998b,0xff7259c5,0xff2074ae,0xff2673dc};
        LinearLayout line=null;int index=0;
        for(Map.Entry<String,String> entry:items.entrySet()){
            String key=entry.getKey(),label=entry.getValue();
            if(index%2==0){line=row();line.setClipChildren(false);LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);if(index>0)p.topMargin=px(14);body.addView(line,p);}
            LinearLayout tile=column();tile.setMinimumHeight(px(service?137:108));tile.setPadding(px(service?("query".equals(key)?18:11):17),px(15),px(10),px(14));
            tile.setBackground(serviceTileBackground());
            TextView heading=text("",15,true);heading.setText(service?ui.copy(label):label);
            homeWeight(heading,600,service?(index<2?.006f:.009f):.010f);
            if(service){heading.setTextColor(HEADER_INK);heading.setTranslationY(px(1));}
            tile.addView(heading);
            boolean add=key.equals("section-add");
            if(add){tile.setGravity(Gravity.CENTER_VERTICAL);heading.setTextColor(BLUE);heading.setContentDescription(ui.copy("新增管理板块"));}
            if(service&&data.quotes.containsKey(key)){
                TextView quote=text("",13,false);quote.setText(data.quotes.get(key));quote.setTextColor(0xff23589b);homeWeight(quote,500);
                quote.setLetterSpacing(.025f);append(tile,quote,5,0);
            }
            if(!add)tile.addView(new Space(a),new LinearLayout.LayoutParams(0,px(9),1));
            TextView symbol=icon(symbols[index%symbols.length],24,"",null);symbol.setBackground(null);symbol.setTextColor(colors[index%colors.length]);
            symbol.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
            symbol.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);if(!add)tile.addView(symbol);
            tile.setOnClickListener(v->open.route(key));
            if(!service&&data.admin&&key.startsWith("section:"))tile.setOnLongClickListener(v->{open.route("edit-"+key);return true;});
            if(index%2!=0)line.addView(new Space(a),px(14),1);
            // A horizontally weighted tile must measure its own height inside a vertical ScrollView.
            line.addView(tile,new LinearLayout.LayoutParams(0,-2,1));index++;
        }
        if(index%2!=0&&line!=null){line.addView(new Space(a),px(14),1);line.addView(new Space(a),new LinearLayout.LayoutParams(0,1,1));}
    }
    private android.graphics.drawable.Drawable serviceTileBackground(){
        GradientDrawable fill=box(Color.WHITE,0xffdbe7fa,20);
        android.graphics.Paint paint=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
        paint.setColor(Color.WHITE);
        paint.setShadowLayer(px(8),0,px(4),0x10243e63);
        return new android.graphics.drawable.Drawable(){
            @Override public void draw(android.graphics.Canvas canvas){
                android.graphics.Rect bounds=getBounds();
                canvas.drawRoundRect(bounds.left+1,bounds.top+1,bounds.right-1,bounds.bottom-1,px(20),px(20),paint);
                fill.setBounds(bounds);
                fill.draw(canvas);
            }
            @Override public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
            @Override public void setAlpha(int alpha){paint.setAlpha(alpha);fill.setAlpha(alpha);}
            @Override public void setColorFilter(android.graphics.ColorFilter filter){fill.setColorFilter(filter);}
        };
    }
}
