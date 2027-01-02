package com.xuanjun.customer.review;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Bundle;
import android.text.InputType;
import android.util.TypedValue;
import android.view.*;
import android.widget.*;
import java.util.*;

// Native views. The caller supplies the user-visible state; this class has no transport.
final class WorkspacePages {
    interface Host {
        WalletViewData walletData();
        org.json.JSONArray catalogData();
        void account(String page);
        void legal(int doc);
        void wallet();
        void catalog();
        void logout();
        default boolean frozen(){return false;}
        default void frame(String id,LinearLayout root,LinearLayout main){}
        default void form(String action){}
        default void beforeBody(String id){}
        default void share(){}
        default void afterBody(String id){}

    }
    private final WorkspaceState state;
    private final Activity a;
    private final Host host;
    private final Typeface icons;
    private final List<String> projects;
    private final ConversationList conversations;
    private final WorkspaceVisits visits=new WorkspaceVisits();
    private static final int INK=0xff142947, BLUE=0xff1758c1, WHITE=Color.WHITE, LINE=0xffe8edf4;
    private LinearLayout root,main;
    private TextView heading;
    private ScrollView scroll;
    private String page,parent,project;
    private final Map<String,String> drafts=new HashMap<>();
    private final Map<String,Integer> offsets=new HashMap<>();
    private View chatAttachment;
    private String fileRequestPage;
    private boolean historyExpanded;
    private Dialog overlay;
    WorkspacePages(Activity activity,Host callbacks,WorkspaceState state){
        this.a=activity;this.host=callbacks;this.state=state;this.projects=state.projects;this.conversations=new ConversationList(state.history);
        conversations.invites.addAll(state.pastInvites);
        if(state.defaultContact!=null)current=Arrays.asList(state.defaultContact);
        icons=Typeface.createFromAsset(a.getAssets(),"review-icons.ttf");
        project=projects.isEmpty()?"":projects.get(0);
    }
    private float scale(){return Math.max(.82f,Math.min(1.08f,a.getResources().getConfiguration().screenWidthDp/390f));}
    private int dp(float n){return Math.round(n*scale()*a.getResources().getDisplayMetrics().density);}
    private LinearLayout col(){LinearLayout v=new LinearLayout(a);v.setOrientation(LinearLayout.VERTICAL);return v;}
    private LinearLayout line(){LinearLayout v=new LinearLayout(a);v.setGravity(Gravity.CENTER_VERTICAL);return v;}
    private LinearLayout.LayoutParams lp(int width,int height,int top){
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(width,height);p.topMargin=dp(top);return p;
    }
    private LinearLayout.LayoutParams weight(int h){return new LinearLayout.LayoutParams(0,h,1);}
    private GradientDrawable bg(int color,int radius,int border){
        GradientDrawable g=new GradientDrawable();g.setColor(color);g.setCornerRadius(dp(radius));
        if(border!=0)g.setStroke(dp(1),border);return g;
    }
    private TextView text(String s,int size,int color,boolean bold){
        TextView v=new TextView(a);v.setText(s);v.setTextSize((size)*scale());v.setTextColor(color);v.setIncludeFontPadding(false);
        v.setGravity(Gravity.CENTER_VERTICAL);v.getPaint().setFakeBoldText(bold);return v;
    }
    private TextView icon(int code,int size,int color){
        TextView v=text(String.valueOf((char)code),size,color,false);v.setTypeface(icons);
        v.setGravity(Gravity.CENTER);v.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);return v;
    }
    private void tap(View v,String description,Runnable click){
        v.setContentDescription(description);v.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_YES);
        v.setFocusable(true);v.setOnClickListener(x->click.run());
    }
    private TextView button(String label,boolean primary,Runnable click){
        TextView v=text(label,16,primary?WHITE:BLUE,primary);v.setGravity(Gravity.CENTER);
        v.setBackground(bg(primary?BLUE:WHITE,10,primary?0:0xffb6cfff));v.setPadding(dp(13),0,dp(13),0);
        v.setMinHeight(dp(45));tap(v,label,click);
        if(!state.offline && Arrays.asList("发送","提交问题","确认修改","绑定微信","提交报价","缴纳保证金","确认","发送邀请","生成备份","从备份恢复","回退选项","保存正文","提交反馈").contains(label))v.setEnabled(false);
        return v;
    }
    private View circle(int code,String label,Runnable action){
        TextView b=icon(code,code==0xf479?25:22,0xff142640);
        b.setBackground(bg(0xfff4f8fd,23,0));tap(b,label,action);return b;
    }
    private View divider(){View v=new View(a);v.setBackgroundColor(LINE);return v;}
    private void frame(String title,String back){
        parent=back;
        root=col();root.setBackgroundColor(WHITE);
        root.setOnApplyWindowInsetsListener((v,i)->{
            v.setPadding(i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop(),
                i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());return i;
        });
        LinearLayout top=line();
        int pad=dp(parent==null?15:9);top.setPadding(pad,0,pad,0);
        top.addView(circle(0xf479,"打开导航",this::drawer),lp(dp(46),dp(46),0));
        if(parent!=null){LinearLayout.LayoutParams b=lp(dp(46),dp(46),0);b.leftMargin=dp(4);
            top.addView(circle(0xf12f,"返回",this::back),b);}
        heading=text(title,17,INK,true);heading.setGravity(Gravity.CENTER);
        heading.setMaxLines(2);top.addView(heading,weight(-1));
        if("wallet".equals(page))top.addView(new View(a),lp(dp(46),-1,0));
        else if("history".equals(page)||"project".equals(page)){
            TextView manage=text(conversations.managing?"完成":"管理",16,BLUE,false);manage.setGravity(Gravity.CENTER);
            tap(manage,manage.getText().toString(),()->manageRecords(manage));top.addView(manage,lp(dp(46),dp(46),0));
        }else if("chat".equals(page))top.addView(circle(0xf5c1,"会议通话",()->show("meeting")),lp(dp(46),dp(46),0));
        else top.addView(circle(0xf615,"钱包",()->show("wallet")),lp(dp(46),dp(46),0));
        root.addView(top,lp(-1,dp(65),0));root.addView(divider(),lp(-1,dp(1),0));
        scroll=new ScrollView(a);scroll.setFillViewport(true);scroll.setVerticalScrollBarEnabled(false);
        main=col();main.setPadding(dp(20),dp(16),dp(20),dp(20));scroll.addView(main);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
    }
    private void dock(){
        root.addView(divider(),lp(-1,dp(1),0));
        LinearLayout nav=line();nav.setPadding(dp(10),dp(5),dp(10),dp(8));
        String[] labels={"主页","玄钧AI新","设置"},keys={"home","chat","settings"};
        int[] glyph={0xf3d9,0xf24a,0xf3e5};
        int selected=Arrays.asList("settings","account","language","backup","appearance","updates").contains(page)?2:
            Arrays.asList("chat","meeting","meeting-invite","history").contains(page)?1:
            Arrays.asList("projects","project","home","review-notes","editor","mytasks").contains(page)?0:-1;
        for(int i=0;i<3;i++){
            String key=keys[i];int color=selected==i?0xff155bbb:0xff5b6a7e;
            LinearLayout slot=col();slot.setGravity(Gravity.CENTER);
            if(i==selected)slot.setBackground(bg(0xffedf5ff,18,0));
            slot.setSelected(i==selected);
            slot.addView(icon(glyph[i],22,color),lp(-2,dp(22),0));
            slot.addView(text(labels[i],13,color,false),lp(-2,dp(16),3));
            tap(slot,labels[i],()->show(key));LinearLayout.LayoutParams p=weight(dp(53));
            if(i>0)p.leftMargin=dp(6);nav.addView(slot,p);
        }
        root.addView(nav,lp(-1,dp(66),0));a.setContentView(root);root.requestApplyInsets();
        ScrollView target=scroll;int y=offsets.containsKey(page)?offsets.get(page):0;
        target.post(()->target.scrollTo(0,y));
    }
    private void group(String name){
        main.addView(text(name,17,INK,true),lp(-1,dp(30),20));
    }
    private void row(String label,String detail,Runnable click){
        LinearLayout r=line();r.setPadding(dp(2),0,dp(2),0);r.setMinimumHeight(dp(51));
        r.addView(text(label,16,INK,false),weight(-2));
        if(detail!=null)r.addView(text(detail,13,0xff56708f,false));
        tap(r,label,click);main.addView(r);main.addView(divider(),lp(-1,dp(1),0));
    }
    private void link(String label,String next){row(label,"›",()->show(next));}
    private LinearLayout card(String title){
        LinearLayout v=col();v.setPadding(dp(16),dp(16),dp(16),dp(16));v.setBackground(bg(WHITE,16,0xffe1e9f3));
        if(title!=null)v.addView(text(title,17,INK,true),lp(-1,dp(26),0));
        int gap=main.getChildCount()==0?0:10;
        if(main.getChildCount()>0 && (main.getChildAt(main.getChildCount()-1) instanceof TextView))gap=0;
        v.setPadding(dp(17),dp(17),dp(17),dp(17));
        if(shareKeys.contains(page)&&main.getChildCount()==3)gap=12;
        main.addView(v,lp(-1,-2,gap));return v;
    }
    private void pair(LinearLayout target,String first,Runnable primary,String second,Runnable alt){
        boolean active=!page.equals("backup")&&!page.equals("updates");
        LinearLayout r=line();r.addView(button(first,active,primary));
        LinearLayout.LayoutParams p=lp(-2,-2,0);p.leftMargin=dp(8);r.addView(button(second,false,alt),p);
        target.addView(r,lp(-1,-2,10));
        if(target!=main)target.setMinimumHeight(dp(125));
    }
    private void tileRow(String l,String r,String leftKey,String rightKey,int colorIndex){
        int[] codes={0xf3d1,0xf263,0xf1f7,0xf3fb,0xf17a,0xf4cf};
        int[] colors={0xff14998b,0xff7259c5,0xff2074ae,0xff2673dc,0xff14998b,0xff7259c5};
        LinearLayout row=line();
        boolean small=a.getResources().getConfiguration().screenWidthDp<=340;
        for(int i=0;i<2;i++){
            String title=i==0?l:r,key=i==0?leftKey:rightKey;
            LinearLayout tile=col();tile.setBackground(bg(WHITE,20,0xffdbe7fa));int pad=dp(small?13:16);
            tile.setPadding(pad,pad,pad,pad);tile.setElevation(dp(1));
            tile.addView(text(title,small?16:17,INK,true),lp(-1,dp(26),0));
            tile.addView(new View(a),new LinearLayout.LayoutParams(-1,0,1));
            int idx=colorIndex+i;
            tile.addView(icon("overview".equals(key)?0xf3ee:codes[idx],24,colors[idx]),lp(dp(26),dp(26),0));
            tap(tile,title,()->{if("chat".equals(key))conversations.start();show(key);});LinearLayout.LayoutParams p=weight(dp(small?104:114));
            if(i!=0)p.leftMargin=dp(small?10:14);row.addView(tile,p);
        }
        main.addView(row,lp(-1,-2,main.getChildCount()==0?8:colorIndex==0?12:small?10:14));
    }
    private void reward(){
        LinearLayout r=line();GradientDrawable g=bg(0xffedf5ff,14,0xffbfd7ff);
        g.setColors(new int[]{0xffe6f1ff,0xfff5f9ff});g.setOrientation(GradientDrawable.Orientation.LEFT_RIGHT);
        r.setBackground(g);r.setPadding(dp(15),0,dp(15),0);
        LinearLayout words=col();words.addView(text("找问题，领奖励",16,0xff11488f,true));
        words.addView(text("2 点生态权益值 + 50 元抵扣券",13,0xff154884,false),lp(-1,-2,2));
        r.addView(words,weight(-2));TextView b=button("去反馈",true,this::rewardDialog);
        b.setTextSize((13)*scale());b.setMinHeight(dp(34));b.setPadding(dp(10),0,dp(10),0);r.addView(b);
        main.addView(r,lp(-1,dp(68),0));
    }
    private EditText input(String hint,boolean multiline){
        EditText e=new EditText(a);e.setTextSize((16)*scale());e.setTextColor(INK);e.setHintTextColor(0xff737373);
        e.setHint(hint);e.setSingleLine(!multiline);e.setGravity(Gravity.START|(multiline?Gravity.TOP:Gravity.CENTER_VERTICAL));
        e.setPadding(dp(11),dp(8),dp(11),dp(8));e.setBackground(bg(WHITE,12,0xffb5cdff));return e;
    }
    private void dialog(String title,LinearLayout body){
        if(overlay!=null)overlay.dismiss();
        Dialog d=overlay=new Dialog(a);d.requestWindowFeature(Window.FEATURE_NO_TITLE);
        boolean compact=title.equals("我要开发");
        LinearLayout wrap=col();int edge=dp(compact?15:19);
        wrap.setPadding(edge,dp(compact?10:18),edge,dp(compact?12:19));
        wrap.setBackground(bg(WHITE,compact?18:16,0xffdfe9f5));
        LinearLayout top=line();top.addView(text(title,compact?16:17,INK,true),weight(dp(compact?30:26)));
        if(compact){
            TextView close=text("×",23,INK,false);close.setGravity(Gravity.CENTER);
            tap(close,"关闭",d::dismiss);top.addView(close,lp(dp(30),dp(30),0));
        }
        wrap.addView(top);wrap.addView(body,lp(-1,-2,compact?6:10));
        if(!compact){
            TextView close=button("关闭",false,d::dismiss);close.setMinHeight(0);close.setTextSize(14*scale());
            wrap.addView(close,lp(-2,dp(43),12));
        }
        ScrollView sc=new ScrollView(a);sc.addView(wrap);d.setContentView(sc);
        Window win=d.getWindow();win.setBackgroundDrawableResource(android.R.color.transparent);
        win.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        win.setDimAmount(.46f);d.show();
        win.setLayout(Math.min(dp(compact?288:351),a.getResources().getDisplayMetrics().widthPixels-dp(36)),-2);
    }
    private final List<String> rewardLines=new ArrayList<>();
    private final List<String> feedbackLines=new ArrayList<>();
    private LinearLayout rewardProgress;
    private String issue="",screenshots="";
    private TextView rewardFile;
    private void showProgress(LinearLayout target,boolean inSheet){
        target.removeAllViews();
        if(rewardLines.isEmpty()){
            paragraphView(target,"暂无记录",inSheet?14:15,0);
        }else{
            for(String line:rewardLines)paragraphView(target,line,14,0);
        }
    }
    private void rewardDialog(){
        if(overlay!=null)overlay.dismiss();
        Dialog d=overlay=new Dialog(a);d.requestWindowFeature(Window.FEATURE_NO_TITLE);
        LinearLayout body=col();body.setPadding(dp(16),dp(16),dp(16),dp(16));body.setBackground(bg(WHITE,16,0));
        LinearLayout head=line(),label=col();label.addView(text("找问题，领奖励",14,INK,true),lp(-1,dp(22),0));
        paragraphView(label,"每个核实有效的问题奖励 2 点生态权益值和 50 元抵扣券。",14,0);
        head.addView(label,weight(-2));
        TextView close=text("×",24,INK,false);close.setGravity(Gravity.CENTER);tap(close,"关闭",d::dismiss);
        LinearLayout.LayoutParams cross=lp(dp(34),dp(44),0);cross.gravity=Gravity.TOP;head.addView(close,cross);body.addView(head);
        body.addView(text("问题描述",14,INK,false),lp(-1,dp(22),13));
        EditText desc=input("在哪个页面，做了什么，出现了什么问题？",true);
        desc.setSaveEnabled(false);desc.setTextSize(13*scale());desc.setText(issue);
        desc.addTextChangedListener(watch(value->issue=value));
        desc.setBackground(bg(WHITE,8,0xffd1def3));desc.setPadding(dp(8),dp(8),dp(8),dp(8));
        body.addView(desc,lp(-1,dp(104),10));
        body.addView(text("添加截图（选填）",14,INK,false),lp(-1,dp(22),25));
        LinearLayout fileRow=line();fileRow.setBackground(bg(WHITE,8,0xffd1def3));fileRow.setPadding(dp(8),0,dp(8),0);
        TextView choose=text("选择文件",13,Color.BLACK,false);choose.setGravity(Gravity.CENTER);
        choose.setBackground(bg(0xffefefef,2,0xff777777));fileRow.addView(choose,lp(dp(72),dp(25),0));
        TextView name=rewardFile=text(screenshots.isEmpty()?"未选择文件":screenshots,13,INK,false);
        name.setSingleLine(true);name.setEllipsize(android.text.TextUtils.TruncateAt.MIDDLE);name.setPadding(dp(4),0,0,0);
        fileRow.addView(name,weight(dp(32)));
        tap(fileRow,"添加截图（选填）",()->{chosenFile=name;pickFile();});body.addView(fileRow,lp(-1,dp(43),10));
        LinearLayout progress=col();
        TextView submit=button("提交问题",true,()->{
            if(!state.offline||issue.trim().isEmpty()){desc.requestFocus();return;}
            rewardLines.add(0,issue.trim()+state.rewardSuffix);
            desc.setText("");screenshots="";name.setText("未选择文件");showProgress(progress,true);
            if(rewardProgress!=null&&active("bug-reward"))showProgress(rewardProgress,false);
        });
        submit.setPadding(dp(9),0,dp(9),0);submit.setMinHeight(0);submit.setTextSize(15*scale());
        body.addView(submit,lp(-2,dp(43),26));
        body.addView(text("处理进度",16,INK,true),lp(-1,dp(25),18));
        progress.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        body.addView(progress,lp(-1,-2,15));showProgress(progress,true);
        d.setOnDismissListener(ignored->{if(chosenFile==name)chosenFile=null;rewardFile=null;});
        centeredPanel(d,body,336);
    }
    private void drawer(){
        if(overlay!=null)overlay.dismiss();
        Dialog d=overlay=new Dialog(a);d.requestWindowFeature(Window.FEATURE_NO_TITLE);
        LinearLayout v=col();v.setPadding(dp(14),dp(20),dp(14),dp(14));v.setBackgroundColor(WHITE);
        LinearLayout head=line();ImageView brand=new ImageView(a);brand.setImageResource(R.drawable.xuanjun);
        brand.setScaleType(ImageView.ScaleType.FIT_START);head.addView(brand,weight(dp(42)));
        TextView close=text("×",22,INK,false);close.setGravity(Gravity.CENTER);tap(close,"关闭导航",d::dismiss);
        head.addView(close,lp(dp(44),dp(44),0));v.addView(head);
        LinearLayout list=col();ScrollView sc=new ScrollView(a);sc.addView(list);
        v.addView(sc,new LinearLayout.LayoutParams(-1,0,1));
        String[] route={"home","chat","apps","projects","history","tasks","collab","operations","catalog","wallet","packages","share"};
        String[] copy={"主页","玄钧AI新","我的应用","我的项目","管理聊天记录","任务调度中心","任务协作","经营助手","SaaS 超市","钱包","服务包","共建共享"};
        int[] glyph={0xf425,0xf252,0xf3fc,0xf3d9,0xf292,0xf1f8,0xf4d0,0xf673,0xf179,0xf615,0xf615,0xf4d0};
        for(int i=0;i<route.length;i++){
            String key=route[i],label=copy[i];
            if(i==3||i==4||i==5||i==9)list.addView(text(i==3?"项目":i==4?"聊天":i==5?"业务":"服务",14,0xff597291,true),lp(-1,dp(36),8));
            LinearLayout r=line();r.setPadding(dp(14),0,dp(14),0);int color=key.equals(page)?BLUE:INK;
            if(color==BLUE)r.setBackground(bg(0xffedf5ff,22,0));
            r.addView(icon(glyph[i],20,color),lp(dp(20),dp(20),0));
            TextView title=text(label,16,color,false);title.setPadding(dp(13),0,0,0);r.addView(title);
            tap(r,label,()->{d.dismiss();show(key);});list.addView(r,lp(-1,dp(48),3));
        }
        LinearLayout foot=line();
        for(String key:new String[]{"chat","search","settings"}){
            if(!key.equals("chat")){
                View option=circle(key.equals("search")?0xf52a:0xf3e5,key.equals("search")?"搜索":"设置",()->{d.dismiss();show(key);});
                LinearLayout.LayoutParams params=lp(dp(46),dp(46),0);params.leftMargin=dp(8);foot.addView(option,params);continue;
            }
            TextView b=button("新建对话",true,()->{d.dismiss();conversations.start();show(key);});
            b.setTextSize(16*scale());b.setPadding(0,0,0,0);foot.addView(b,new LinearLayout.LayoutParams(0,dp(44),key.equals("chat")?1.5f:1));
        }
        v.addView(foot);d.setContentView(v);d.getWindow().setGravity(Gravity.START);
        d.getWindow().setBackgroundDrawableResource(android.R.color.transparent);
        d.getWindow().setLayout(Math.min(dp(328),(int)(a.getResources().getDisplayMetrics().widthPixels*.84f)),-1);d.show();
    }
    private void settings(){
        group("账号");link("账号与安全","account");row("语言",drafts.getOrDefault("language","简体中文"),()->show("language"));
        group("设备和应用");link("交付备份","backup");link("个性化服务","appearance");link("版本与更新","updates");
        link("意见直达","feedback");link("退出登录","sign-out");
        LinearLayout footer=line();footer.setGravity(Gravity.CENTER);
        for(int i=0;i<2;i++){
            final int key=i;String name=i==0?"用户协议":"隐私政策";
            TextView b=text(name,13,BLUE,false);b.setPadding(dp(9),0,dp(9),0);
            b.setPaintFlags(b.getPaintFlags()|android.graphics.Paint.UNDERLINE_TEXT_FLAG);
            tap(b,name,()->host.legal(key));footer.addView(b,lp(-2,dp(40),0));
        }
        main.addView(footer);
    }
    private TextView chosenFile;
    private View attachment(){
        TextView f=button("选择文件    未选择任何文件",false,this::pickFile);f.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        f.setTextSize((14)*scale());chosenFile=f;return f;
    }
    private void pickFile(){
        android.content.Intent i=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT)
            .addCategory(android.content.Intent.CATEGORY_OPENABLE).setType(rewardFile!=null&&chosenFile==rewardFile?"image/*":"*/*").putExtra(android.content.Intent.EXTRA_ALLOW_MULTIPLE,true);
        fileRequestPage=page;
        try{a.startActivityForResult(i,2461);}catch(android.content.ActivityNotFoundException unavailable){fileRequestPage=null;}
    }
    void picked(android.content.Intent result){
        String requested=fileRequestPage;fileRequestPage=null;
        if(result==null||chosenFile==null||requested==null||!requested.equals(page))return;
        List<String> names=new ArrayList<>();
        android.content.ClipData clip=result.getClipData();
        for(int i=0;i<(clip==null?1:clip.getItemCount());i++){
            android.net.Uri uri=clip==null?result.getData():clip.getItemAt(i).getUri();
            if(uri==null||!"content".equals(uri.getScheme()))continue;
            try(android.database.Cursor c=a.getContentResolver().query(uri,new String[]{android.provider.OpenableColumns.DISPLAY_NAME},null,null,null)){
                if(c!=null&&c.moveToFirst())names.add(c.getString(0));
            }catch(RuntimeException ignored){}
        }
        if(names.isEmpty())return;
        String display=android.text.TextUtils.join("、",names);
        if("project".equals(page)&&!overlayShowing()){
            conversations.files.computeIfAbsent(project,n->new ArrayList<>()).addAll(names);
            open(page);return;
        }
        if(chosenFile==chatAttachment)conversations.active.attachment=display;
        if(chosenFile==rewardFile)screenshots=display;
        chosenFile.setText(display);chosenFile.setVisibility(View.VISIBLE);
    }
    private boolean overlayShowing(){return overlay!=null&&overlay.isShowing();}
    private void projectList(boolean expanded){
        for(String name:projects){
            boolean visible=expanded&&project.equals(name);
            row(name,visible?"收起":"展开",()->{project=name;show(visible?"projects":"project");});
            if(!visible)continue;
            group("内容创作");link("编辑正文","editor");link("审校记录","review-notes");
            group("聊天记录");conversationRows(name);group("本地附件");
            main.addView(text("添加附件",15,INK,false),lp(-1,-2,8));
            main.addView(attachment(),lp(-1,dp(49),6));
            for(String file:conversations.files.getOrDefault(name,Collections.emptyList()))paragraph(main,file,15,6);
            main.addView(new View(a),lp(-1,dp(20),0));
        }
    }
    private void empty(String value){
        TextView e=text(value,16,INK,false);e.setGravity(Gravity.CENTER);
        e.setBackground(bg(WHITE,16,0xffe1e9f3));main.addView(e,lp(-1,dp(70),2));
    }
    private CheckBox checkOption(String value,boolean active,java.util.function.Consumer<Boolean> changed){
        CheckBox c=new CheckBox(a);
        c.setText(value);c.setTextSize(16*scale());c.setTextColor(INK);c.setChecked(active);
        c.setPadding(dp(7),0,dp(2),0);
        c.setButtonTintList(new android.content.res.ColorStateList(
                new int[][]{{android.R.attr.state_checked},{}},new int[]{BLUE,0xff777777}));
        c.setOnCheckedChangeListener((view,on)->changed.accept(on));
        return c;
    }
    private void openConversation(ConversationList.Entry row){
        conversations.enter(row);show("chat");
    }
    private void manageRecords(TextView button){
        conversations.toggle();open(page);
    }
    private void conversationRows(String scope){
        boolean local=!scope.isEmpty();
        int view=local?0:conversations.filter;
        List<ConversationList.Entry> rows=conversations.rows(scope,view);
        if(rows.isEmpty()){empty("暂无聊天记录");return;}
        LinearLayout commands=line();
        Runnable refresh=()->{
            for(int i=0;i<commands.getChildCount();i++){
                View option=commands.getChildAt(i);
                option.setEnabled(conversations.hasSelection());
                option.setAlpha(option.isEnabled()?1:.45f);
            }
        };
        for(ConversationList.Entry record:rows){
            if(conversations.managing){
                CheckBox c=checkOption(record.title,false,on->{conversations.select(record,on);refresh.run();});
                main.addView(c,lp(-1,dp(48),12));
            }else if(view==2){
                main.addView(text(record.title,16,INK,false),lp(-1,dp(51),0));main.addView(divider(),lp(-1,dp(1),0));
            }else row(record.title,"",()->openConversation(record));
        }
        if(!conversations.managing)return;
        String[] labels=local?new String[]{"移入项目","移出项目","归档","删除"}:
                view==2?new String[]{"恢复"}:new String[]{"移入项目",view==1?"取消归档":"归档","删除"};
        for(String op:labels){
            TextView action=button(op,false,()->{
                if(op.equals("移入项目")){
                    LinearLayout body=col();
                    for(String name:projects){
                        TextView dest=button(name,false,()->{});dest.setTextColor(INK);dest.setTextSize(14*scale());
                        tap(dest,name,()->{conversations.change(op,name);open(page);});
                        body.addView(dest,lp(-2,dp(48),body.getChildCount()==0?0:8));
                    }
                    dialog(op,body);
                }else{conversations.change(op,null);open(page);}
            });
            action.setTextSize(13*scale());action.setPadding(0,0,0,0);
            LinearLayout.LayoutParams p=weight(dp(44));if(commands.getChildCount()!=0)p.leftMargin=dp(6);
            commands.addView(action,p);
        }
        refresh.run();main.addView(commands,lp(-1,-2,10));
    }
    private void tabs(String[] names,int active,java.util.function.IntConsumer select){
        LinearLayout r=line();
        for(int i=0;i<names.length;i++){
            int idx=i;TextView b=button(names[i],i==active,()->select.accept(idx));
            b.setTextSize((14)*scale());b.setMinHeight(0);b.setPadding(0,0,0,0);LinearLayout.LayoutParams p=weight(dp(43));
            if(i!=0)p.leftMargin=dp(6);r.addView(b,p);
        }
        main.addView(r);
    }
    private int inviteMode;
    private final List<String> emails=new ArrayList<>();
    private final Set<String> checkedInvites=new LinkedHashSet<>();
    private void resetInvite(){
        inviteMode=0;emails.clear();emails.add("");checkedInvites.clear();
    }
    private void inviteSheet(){
        resetInvite();
        LinearLayout body=col();
        invite(body,true,-1);
        dialog("邀请成员",body);
    }
    private void invite(LinearLayout container,boolean sheet,int focus){
        container.removeAllViews();
        if(emails.isEmpty())emails.add("");
        LinearLayout selectors=line();container.addView(selectors);
        for(int i=0;i<2;i++){
            int target=i;
            TextView tab=button(i==0?"对方注册邮箱":"历史记录",i==inviteMode,()->{
                checkedInvites.clear();inviteMode=target;invite(container,sheet,-1);
            });
            tab.setTextSize(13*scale());tab.setMinHeight(0);tab.setPadding(0,0,0,0);
            tab.setSelected(i==inviteMode);LinearLayout.LayoutParams p=weight(dp(43));
            if(i==1)p.leftMargin=dp(6);selectors.addView(tab,p);
        }
        TextView status=text("",15,INK,false);
        TextView send=button("发送邀请",true,()->{
            if(!state.offline)return;
            Set<String> selected=new LinkedHashSet<>();
            if(inviteMode==1)selected.addAll(checkedInvites);
            else for(String email:emails)selected.add(email.trim().toLowerCase(Locale.ROOT));
            conversations.invites.addAll(selected);
            if(sheet||"chat-invite".equals(page)){
                conversations.active.pending.addAll(selected);
                if(sheet)overlay.dismiss();
                show("chat");
            }else status.setText("邀请预览 · "+selected.size()+" 人待加入");
        });
        Runnable validate=()->{
            Set<String> unique=new HashSet<>();boolean ready=!emails.isEmpty(),duplicate=false;
            if(inviteMode==0){
                for(String raw:emails){
                    String email=raw.trim().toLowerCase(Locale.ROOT);
                    if(!unique.add(email))duplicate=true;
                    if(!android.util.Patterns.EMAIL_ADDRESS.matcher(email).matches())ready=false;
                }
            }else ready=!checkedInvites.isEmpty();
            status.setText(duplicate?"邮箱重复，请核对。":"");
            ready=ready&&!duplicate&&state.offline;
            send.setEnabled(ready);send.setAlpha(ready?1:.45f);
        };
        if(inviteMode==0){
            for(int i=0;i<emails.size();i++){
                int idx=i;LinearLayout r=line();
                EditText field=input("对方绑定邮箱",false);
                field.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
                field.setSaveEnabled(false);field.setText(emails.get(i));
                if(sheet)field.setTextSize(14*scale());
                field.addTextChangedListener(watch(v->{emails.set(idx,v);validate.run();}));
                r.addView(field,weight(dp(sheet?44:47)));
                for(boolean plus:new boolean[]{true,false}){
                    TextView op=button(plus?"＋":"−",false,()->{
                        if(plus)emails.add(idx+1,"");else if(emails.size()>1)emails.remove(idx);
                        invite(container,sheet,plus?idx+1:-1);
                    });
                    op.setPadding(0,0,0,0);op.setMinHeight(0);op.setContentDescription(plus?"添加邮箱":"移除邮箱");
                    if(!plus&&emails.size()==1){op.setEnabled(false);op.setAlpha(.45f);}
                    LinearLayout.LayoutParams p=lp(dp(44),dp(sheet?44:47),0);p.leftMargin=dp(5);r.addView(op,p);
                }
                container.addView(r,lp(-1,-2,i==0?14:6));
                if(i==focus)field.post(field::requestFocus);
            }
        }else{
            List<String> options=new ArrayList<>(conversations.invites);Collections.reverse(options);
            for(String email:options){
                CheckBox v=checkOption(email,checkedInvites.contains(email),on->{
                    if(on)checkedInvites.add(email);else checkedInvites.remove(email);
                    validate.run();
                });
                container.addView(v,lp(-1,dp(46),12));
            }
        }
        if(sheet){send.setTextSize(14*scale());send.setMinHeight(0);}
        validate.run();container.addView(send,lp(-1,dp(sheet?43:45),8));
        status.setMinHeight(0);status.setIncludeFontPadding(false);
        status.addTextChangedListener(watch(value->status.setVisibility(value.isEmpty()?View.GONE:View.VISIBLE)));
        status.setVisibility(status.length()==0?View.GONE:View.VISIBLE);
        container.addView(status,lp(-1,-2,10));
        if(sheet)for(String email:conversations.active.pending)paragraph(container,email+" · 待加入",14,6);
    }
    private android.text.TextWatcher watch(java.util.function.Consumer<String> change){
        return new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(android.text.Editable s){change.accept(s.toString());}
        };
    }
    private void outgoing(String line){
        TextView bubble=text(line,16,WHITE,false);
        GradientDrawable background=bg(0xff175bbf,18,0);
        float radius=dp(18),tip=dp(4);
        background.setCornerRadii(new float[]{radius,radius,radius,radius,tip,tip,radius,radius});
        bubble.setBackground(background);bubble.setMaxWidth(dp(308));
        bubble.setPadding(dp(16),dp(13),dp(16),dp(13));bubble.setMinHeight(dp(50));
        LinearLayout.LayoutParams p=lp(-2,-2,10);p.gravity=Gravity.END;main.addView(bubble,p);
    }
    private void chat(){
        LinearLayout align=line();align.setGravity(Gravity.END);
        TextView invite=text("邀请成员",14,BLUE,false);
        if(!conversations.active.title.isEmpty())heading.setText(conversations.active.title);
        if(!conversations.active.pending.isEmpty()){
            TextView awaiting=text(android.text.TextUtils.join(" · 待加入  ",conversations.active.pending)+" · 待加入",13,0xff536986,false);
            awaiting.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);awaiting.setPadding(0,0,dp(10),0);align.addView(awaiting,weight(-2));
        }
        tap(invite,"邀请成员",this::inviteSheet);align.addView(invite,lp(-2,dp(42),0));main.addView(align);
        TextView hello=text("你好，今天想一起做什么？",16,INK,false);
        GradientDrawable greeting=bg(0xfff0f3f7,18,0);
        float cr=dp(18),tip=dp(4);greeting.setCornerRadii(new float[]{cr,cr,cr,cr,cr,cr,tip,tip});
        hello.setBackground(greeting);hello.setPadding(dp(16),0,dp(16),0);
        main.addView(hello,lp(-2,dp(50),20));
        for(String msg:conversations.active.messages)outgoing(msg);
        LinearLayout compose=col();compose.setPadding(dp(20),0,dp(20),dp(20));
        chosenFile=text(conversations.active.attachment,12,0xff10468f,false);chatAttachment=chosenFile;
        chosenFile.setPadding(dp(6),0,dp(6),0);chosenFile.setBackground(bg(0xffedf5ff,6,0));
        chosenFile.setMaxLines(1);chosenFile.setEllipsize(android.text.TextUtils.TruncateAt.END);
        chosenFile.setVisibility(chosenFile.length()==0?View.GONE:View.VISIBLE);
        LinearLayout.LayoutParams attached=lp(-2,dp(23),0);attached.leftMargin=dp(13);attached.bottomMargin=dp(4);
        compose.addView(chosenFile,attached);
        LinearLayout box=line();box.setBackground(bg(WHITE,28,0xffdbe6fa));box.setPadding(dp(6),0,dp(6),0);
        TextView plus=icon(0xf64d,25,BLUE);tap(plus,"附件",this::pickFile);box.addView(plus,lp(dp(48),dp(48),0));
        EditText field=input("向玄钧 AI 新发消息",true);field.setBackground(null);field.setPadding(dp(5),0,dp(5),0);
        field.setGravity(Gravity.CENTER_VERTICAL);field.setMaxLines(4);field.setTextSize((15)*scale());field.setText(conversations.active.draft);
        box.addView(field,weight(-2));
        TextView mic=icon(0xf490,23,BLUE);box.addView(mic,lp(dp(46),dp(48),0));
        Runnable update=()->{
            boolean empty=conversations.active.draft.trim().isEmpty();
            mic.setText(empty?"\uf490":"\uf139");mic.setTextSize((empty?23:30)*scale());
            mic.setTextColor(empty?BLUE:0xff155bbb);
            if(!state.offline){mic.setContentDescription(empty?"语音转文字":"发送");mic.setEnabled(false);return;}
            tap(mic,empty?"语音转文字":"发送",()->{
                if(empty){LinearLayout v=col();v.addView(text(state.micNote,15,INK,false));dialog("语音转文字",v);}
                else{
                    String line=conversations.active.draft.trim();
                    conversations.appendLocal(line);heading.setText(conversations.active.title);
                    outgoing(line);field.setText("");
                    scroll.post(()->scroll.fullScroll(View.FOCUS_DOWN));
                }
            });
        };
        field.addTextChangedListener(watch(value->{conversations.active.draft=value;update.run();}));update.run();
        box.setMinimumHeight(dp(56));compose.addView(box);
        LinearLayout tools=line();
        for(String name:new String[]{"看屏协助","@AI","我要开发"}){
            TextView tool=text(name,14,BLUE,false);tool.setGravity(Gravity.CENTER);tool.setBackground(bg(0xfff2f6fc,18,0));
            tap(tool,name,()->{
                if(name.equals("@AI")){if(!field.getText().toString().contains("@玄钧AI新"))field.getText().insert(0,"@玄钧AI新 ");
                    field.requestFocus();field.setSelection(field.length());return;}
                LinearLayout options=col();
                if(name.equals("我要开发")){
                    for(String[] pair:new String[][]{{"改功能","加功能"},{"开发新工具","开发新系统"}}){
                        LinearLayout row=line();
                        for(String key:pair){
                            TextView choice=button(key,false,()->{overlay.dismiss();field.setText(key+"："+conversations.active.draft.replaceFirst("^(改功能|加功能|开发新工具|开发新系统)：",""));field.setSelection(field.length());field.requestFocus();});
                            choice.setTextSize((14)*scale());choice.setPadding(0,0,0,0);
                            LinearLayout.LayoutParams p=weight(dp(45));p.setMargins(dp(3),dp(3),dp(3),dp(3));row.addView(choice,p);
                        }
                        options.addView(row);
                    }
                }else{
                    LinearLayout first=line();options.addView(first);
                    TextView status=text("",14,INK,false);status.setVisibility(View.GONE);
                    String[] modes={"仅看屏","看屏及操作","已停止"};
                    String[] labels={"仅授权看屏","授权点击和输入","停止协助"};
                    for(int i=0;i<3;i++){
                        int which=i;TextView control=button(labels[i],false,()->{
                            if(!state.offline)return;
                            status.setText("预览 · "+modes[which]);status.setVisibility(View.VISIBLE);
                        });
                        control.setEnabled(state.offline);control.setTextSize(14*scale());control.setMinHeight(0);
                        LinearLayout.LayoutParams space=lp(-2,dp(43),i==2?8:0);
                        if(i==1)space.leftMargin=dp(8);
                        (i==2?options:first).addView(control,space);
                    }
                    options.addView(status,lp(-1,dp(24),10));
                }
                dialog(name,options);
            });
            LinearLayout.LayoutParams p=weight(dp(44));if(tools.getChildCount()>0)p.leftMargin=dp(6);tools.addView(tool,p);
        }
        compose.addView(tools,lp(-1,-2,8));root.addView(compose);
    }
    private void settingsForm(String key,String title,String[] choices,String save){
        LinearLayout v=card(null);
        TextView choice=selector(title,false,choices,name->{});
        choice.setText(drafts.getOrDefault(key,choices[0]));
        fieldView(v,title,choice);
        v.addView(button(save,true,()->{drafts.put(key,choice.getText().toString());back();}),lp(-2,dp(45),12));
    }
    private void home(){
        reward();tileRow("我的项目","新建对话","projects","chat",0);tileRow("任务调度中心","我的应用","tasks","apps",2);
        tileRow("经营助手","任务协作","operations","collab",4);
        group("最近项目");
        if(!projects.isEmpty())row(projects.get(0),state.offline?"进行中":"",()->{project=projects.get(0);show("project");});
        LinearLayout toggle=line();
        toggle.addView(text("聊天记录",16,INK,true),weight(dp(42)));
        toggle.addView(text(historyExpanded?"−":"＋",14,0xff536986,false));
        tap(toggle,"聊天记录",()->{historyExpanded=!historyExpanded;show(page);});
        main.addView(toggle,lp(-1,dp(42),20));main.addView(divider(),lp(-1,dp(1),0));
        if(historyExpanded)conversationRows("");
        link("查看无业务状态","empty-home");
    }
    private void formText(String label,String buttonLabel){
        LinearLayout v=card(null);v.addView(text(label,16,INK,false),lp(-1,dp(24),8));
        EditText e=input("",true);v.addView(e,lp(-1,dp(72),6));String key=page+project;
        if(!"feedback".equals(page))e.setText(drafts.get(key));v.addView(button(buttonLabel,true,()->{
            if(e.getText().toString().trim().isEmpty()){e.requestFocus();return;}
            if("feedback".equals(page))feedbackLines.add(0,e.getText().toString().trim());
            else drafts.put(key,e.getText().toString());
            if(page.equals("editor"))back();else show(page);
        }),lp(-2,-2,12));
    }
    private static final String[] searchKeys={"login:登录","register:注册账号","forgot:忘记密码","home:主页","empty-home:工作台 · 无业务","overview:全平台总览","chat:对话","meeting:会议通话","meeting-invite:邀请参会","chat-invite:邀请成员","history:聊天记录","projects:我的项目","project:我的项目 · 展开导航","editor:编辑正文","review-notes:审校记录","apps:我的应用","empty-apps:我的应用 · 无项目","search:搜索","catalog:SaaS 超市","saas-detail:使用与费用","operations:经营助手","tasks:任务调度中心","mytasks:我的任务","task-detail:任务详情","collab:任务协作","contact-chat:联系人对话","trade:协作报价","trade-confirm:确认协作订单","execution:执行与结算","wallet:钱包","balance:储值明细","income-detail:收入明细","package-balance:服务包余额","withdraw-income:收入提现","deposit:充值","withdraw:提现","withdraw-confirm:提现确认","withdraw-status:提现记录","cashier:收银台","payment-result:支付结果","orders:订单与流水","completed-order:订单明细","order-detail:订单详情","packages:服务包","fund-movement:流水明细","share:共建共享","newcomer:新人权益","benefits:生态权益值","invite:邀请好友","share-records:明细","bug-reward:找问题，领奖励","coupon-list:抵扣券明细","coupon-hundred:百元抵扣券详情","coupon:抵扣券详情","settings:设置","account:账号与安全","change-password:修改密码","sign-out:退出登录","feedback:意见直达","language:语言","backup:交付备份","appearance:个性化服务","theme:图标与配色","nav-settings:导航设置","updates:版本与更新"};
    private void search(){
        main.addView(text("搜索",16,INK,false),lp(-1,dp(24),8));
        EditText e=input("搜索页面或功能",false);main.addView(e,lp(-1,dp(47),6));
        e.addTextChangedListener(watch(query->{
            if(main.getChildCount()>2)main.removeViews(2,main.getChildCount()-2);
            
            int hits=0;
            for(String entry:searchKeys){
                String[] item=entry.split(":",2);
                if(item[1].toLowerCase(Locale.ROOT).contains(query.trim().toLowerCase(Locale.ROOT))){
                    link(item[1],item[0]);hits++;
                }
            }
            if(hits==0)paragraph(main,"没有找到匹配的页面。",15,12);
        }));e.setText("");
    }
    private void showBody(String id){
        if(shareKeys.contains(id)){heading.setText("共建共享");sharing(id);return;}
        switch(id){
        case "catalog":case "saas-detail":catalogView(id.equals("saas-detail"));break;
        case "operations":case "collab":case "contact-chat":case "execution":case "trade":case "trade-confirm":business(id);break;
        default:walletView(id);break;
        case "home":home();break;
        case "empty-home":case "overview":orbit(id.equals("overview"));break;
        case "chat":chat();break;
        case "meeting":
            group("会议成员");
            if(state.meetingParticipants==null){empty("暂无记录");break;}
            card("我").addView(text(state.meetingParticipants[0],16,INK,false),lp(-1,dp(32),6));
            card("受邀成员").addView(text(state.meetingParticipants[1],16,INK,false),lp(-1,dp(32),6));
            pair(main,"邀请成员",()->show("meeting-invite"),"退出会议",()->show("chat"));break;
        case "meeting-invite":case "chat-invite":resetInvite();invite(main,false,-1);break;
        case "history":
            main.setPadding(dp(20),dp(26),dp(20),dp(20));
            tabs(new String[]{"全部","已归档","最近删除"},conversations.filter,n->{
                conversations.filter=n;conversations.resetSelection();open(page);
            });
            if(!conversations.managing)main.addView(new View(a),lp(-1,dp(10),0));
            conversationRows("");break;
        case "projects":case "project":case "apps":
            if(projects.isEmpty()&&!id.equals("apps")){empty("0 个项目");break;}
            if(projects.isEmpty()){showBody("empty-apps");break;}
            projectList(id.equals("project"));
            if(id.equals("apps"))pair(main,"去 SaaS 超市选项目",()->show("catalog"),"定制项目",()->show("chat"));
            break;
        case "empty-apps":{
            empty("0 个项目");LinearLayout actions=line();
            TextView catalog=button("去 SaaS 超市选项目",true,()->show("catalog"));
            TextView custom=button("定制项目",false,()->show("chat"));
            for(TextView b:new TextView[]{catalog,custom}){b.setTextSize(14*scale());b.setPadding(0,0,0,0);}
            actions.addView(catalog,weight(dp(44)));LinearLayout.LayoutParams p=weight(dp(44));p.leftMargin=dp(6);
            actions.addView(custom,p);main.addView(actions,lp(-1,-2,10));break;
        }
        case "editor":group(project+" · 内容创作");formText("正文","保存正文");break;
        case "review-notes":group(project+" · 内容创作");empty("暂无审校记录");break;
        case "search":search();break;
        case "tasks":tileRow("全平台总览","我的任务","overview","mytasks",0);
        case "mytasks":
            group(id.equals("tasks")?"待验收":"进行中");
            if(state.job==null)empty("暂无记录");
            else row(state.job[0],state.job[id.equals("tasks")?3:1],()->show("task-detail"));break;
        case "task-detail":
            if(state.job==null){empty("暂无记录");break;}
            ledger(card(state.job[0]),"当前状态",state.job[1],"项目",project,"交付内容",state.job[2]);
            main.addView(button("联系负责人",true,()->show("chat")),lp(-2,-2,10));break;
        case "settings":settings();break;
        case "account":group("账号安全");link("修改密码","change-password");row("忘记密码","›",()->host.account("forgot"));break;
        case "change-password":
            LinearLayout passwords=card(null);
            for(String key:new String[]{"当前密码","新密码","确认新密码"}){
                EditText field=input("",false);
                field.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
                field.setSaveEnabled(false);fieldView(passwords,key,field);
            }
            passwords.addView(button("确认修改",true,()->{}),lp(-2,-2,12));break;
        case "sign-out":pair(card("确认退出当前账号？"),"确认退出",host::logout,"取消",()->show("settings"));break;
        case "language":settingsForm(id,"界面语言",new String[]{"简体中文","繁體中文","English"},"保存语言");break;
        case "appearance":group("个性化");link("图标与配色","theme");link("导航与其他功能","nav-settings");break;
        case "theme":settingsForm(id,"配色",new String[]{"玄钧蓝白","跟随系统"},"预览配色");break;
        case "nav-settings":settingsForm(id,"首页入口",new String[]{"工作台","对话","我的项目"},"保存首页入口");break;
        case "backup":pair(card("备份和恢复"),"生成备份",()->{
            LinearLayout v=col();v.addView(text("选择本地目录后可生成交付备份。",15,INK,false));dialog("生成备份",v);
        },"从备份恢复",()->{LinearLayout v=col();v.addView(text("选择备份文件",15,INK,false));v.addView(attachment());dialog("从备份恢复",v);});break;
        case "feedback":reward();formText("意见反馈","提交反馈");group("查看进度");
            if(feedbackLines.isEmpty())empty("暂无记录");else for(String line:feedbackLines)card("预览 · 未提交").addView(text(line,15,INK,false));
            break;
        case "updates":
            ledger(card("当前版本"),state.offline?"审阅基准":"当前版本",state.release);
            pair(main,"检查更新",()->{LinearLayout v=col();paragraph(v,state.updateNote,15,0);dialog("检查更新",v);},"回退选项",()->{LinearLayout v=col();v.addView(text("已验证可恢复的历史版本会在此显示。",15,INK,false));dialog("回退选项",v);});break;
        }
    }
    private void actions(LinearLayout body,boolean compact,String... pairs){
        LinearLayout r=line();
        for(int i=0;i<pairs.length;i+=2){
            String dest=pairs[i+1];TextView btn=button(pairs[i],i==0,()->show(dest));
            if(compact){btn.setTextSize(13*scale());btn.setMinHeight(0);btn.setPadding(dp(10),0,dp(10),0);}
            LinearLayout.LayoutParams p=lp(-2,dp(compact?34:45),0);
            if(i>0)p.leftMargin=dp(8);r.addView(btn,p);
        }
        body.addView(r,lp(-1,-2,compact?4:10));
    }
    private LinearLayout compactCard(String title){
        LinearLayout v=col();v.setBackground(bg(WHITE,16,0xffe1e9f3));v.setPadding(dp(13),dp(9),dp(13),dp(9));
        v.addView(text(title,14,INK,true),lp(-1,dp(21),0));
        main.addView(v,lp(-1,-2,main.getChildCount()==0?0:8));return v;
    }
    private void balanceCard(String title,String[] amounts,String... buttons){
        LinearLayout v=compactCard(title),r=line();
        for(int i=0;i<2;i++){
            LinearLayout group=line();
            group.addView(text(i==0?"人民币":"USDT",13,0xff536986,false));
            TextView amount=text(amounts[i],15,INK,true);
            amount.setPadding(dp(6),0,0,0);group.addView(amount);r.addView(group,weight(dp(22)));
        }
        v.addView(r,lp(-1,-2,2));actions(v,true,buttons);
    }
    private void balanceDetail(LinearLayout body,String[] amounts){
        LinearLayout line=line();
        for(int i=0;i<2;i++){
            LinearLayout col=col();col.setBackground(bg(WHITE,16,0xffe1e9f3));col.setPadding(dp(17),0,dp(17),0);
            col.addView(text(i==0?"人民币":"USDT",13,0xff536986,false),lp(-1,dp(20),20));
            col.addView(text(amounts[i],23,INK,true),lp(-1,dp(34),0));
            LinearLayout.LayoutParams p=weight(dp(93));if(i!=0)p.leftMargin=dp(10);line.addView(col,p);
        }
        body.addView(line,lp(-1,-2,8));
    }
    private void ledger(LinearLayout v,String... fields){
        for(int i=0;i<fields.length;i+=2){
            v.addView(text(fields[i],13,0xff536986,false),lp(-1,dp(20),i==0?14:9));
            v.addView(text(fields[i+1],16,INK,false),lp(-1,dp(24),0));
        }
        v.addView(new View(a),lp(-1,dp(16),0));
    }
    private void couponLine(LinearLayout v,String label,String amount,boolean large){
        LinearLayout r=line();r.addView(text(label,large?14:13,INK,false),weight(-2));
        r.addView(text(amount,large?15:13,INK,true));v.addView(r,lp(-1,dp(23),0));
    }
    private void paragraph(LinearLayout v,String copy,int size,int top){
        TextView t=text(copy,size,INK,false);t.setLineSpacing(0,1.24f);v.addView(t,lp(-1,-2,top));
    }
    private void rule(LinearLayout v){
        android.text.SpannableString s=new android.text.SpannableString("新人券 可抵平台适用自营服务折后价的 最多 50%，不超过剩余券额。第三方费用不抵扣。");
        int start=s.toString().indexOf("最多");
        s.setSpan(new android.text.style.StyleSpan(Typeface.BOLD),0,3,33);
        s.setSpan(new android.text.style.StyleSpan(Typeface.BOLD),start,start+6,33);
        s.setSpan(new android.text.style.ForegroundColorSpan(BLUE),start,start+6,33);
        TextView t=text("",13,INK,false);t.setText(s);t.setLineSpacing(0,1.26f);v.addView(t,lp(-1,-2,10));
    }
    private void couponSummary(boolean compact){
        WalletViewData d=host.walletData();
        LinearLayout v=compact?compactCard("抵扣券"):card("抵扣券");
        if(!compact)v.addView(new View(a),lp(-1,dp(10),0));
        if(d.coupons.length==0){
            if(d.freeCoupon!=null)paragraph(v,d.freeCoupon,14,4);
            if(d.invitedCoupons!=null)paragraph(v,d.invitedCoupons,14,4);
            if(d.freeCoupon==null&&d.invitedCoupons==null)paragraph(v,"暂无记录",14,4);
            if(compact)actions(v,true,"抵扣券明细","coupon-list");
            return;
        }
        couponLine(v,"可用面额",d.available,true);
        v.addView(text(d.rate,13,0xff536986,false),lp(-1,dp(22),compact?1:5));
        v.addView(new View(a),lp(-1,dp(compact?3:9),0));
        couponLine(v,"累计获赠",d.granted,false);couponLine(v,"已消费",d.used,false);couponLine(v,"已失效",d.expired,false);
        for(String[] c:d.coupons){
            LinearLayout item=col();item.setBackground(bg(0xfff3f7fc,12,0));
            int h=compact?21:27,pad=dp(compact?6:9);
            item.setPadding(pad,dp(compact?3:8),pad,dp(compact?3:8));
            item.addView(text(c[0],compact?13:15,0xff164d9f,true),lp(-1,dp(h),0));
            item.addView(text("共 "+c[1]+" 张",13,BLUE,false),lp(-1,dp(h),0));
            LinearLayout counts=line();
            for(int i=0;i<3;i++){
                TextView value=text(new String[]{"可用 ","已用 ","已过期 "}[i]+c[i+2],13,0xff536986,false);
                value.setGravity(Gravity.CENTER_VERTICAL|(i==0?Gravity.START:i==1?Gravity.CENTER_HORIZONTAL:Gravity.END));
                counts.addView(value,weight(dp(h)));
            }
            item.addView(counts);tap(item,c[0],()->show(c[5]));v.addView(item,lp(-1,-2,compact?3:10));
        }
        rule(v);if(compact)actions(v,true,"抵扣券明细","coupon-list");
    }
    private void couponInfo(boolean newcomer){
        WalletViewData d=host.walletData();
        LinearLayout v=card(newcomer?"新人礼抵扣券":"抵扣券");
        if(d.coupons.length< (newcomer?1:2)){
            paragraph(v,newcomer&&d.freeCoupon!=null?d.freeCoupon:"暂无记录",15,6);return;
        }
        if(newcomer){
            ledger(v,"面额",d.coupons[0][0],"适用币种","人民币、USDT（等值抵扣）","有效期","发放后 90 天","最多使用","5 笔","抵扣上限","适用自营服务折后价的 50%");
            rule(v);paragraph(v,d.example,13,8);
            paragraph(v,"到期或第 5 笔成功抵扣后，剩余券额失效。",15,8);
        }else{
            String[] c=d.coupons[1];ledger(v,"每张面额",c[0],"总张数",c[1]+" 张","适用币种","人民币、USDT（等值抵扣）","可用",c[2]+" 张","已用",c[3]+" 张","已过期",c[4]+" 张","可用面额",d.hundredTotal);
            paragraph(v,"人民币与 USDT 共用额度。第三方费用不抵扣。",13,4);
        }
    }
    private TextView selector(String title,boolean small,String[] choices,java.util.function.Consumer<String> changed){
        TextView value=text(choices[0],small?13:16,INK,false);value.setBackground(bg(WHITE,12,0xffb5cdff));
        value.setPadding(dp(small?8:12),0,dp(8),0);
        value.setCompoundDrawablesWithIntrinsicBounds(null,null,new android.graphics.drawable.Drawable(){
            public int getIntrinsicWidth(){return dp(12);}
            public int getIntrinsicHeight(){return dp(10);}
            public void draw(android.graphics.Canvas c){
                android.graphics.Paint paint=new android.graphics.Paint(1);paint.setColor(INK);paint.setStyle(android.graphics.Paint.Style.STROKE);
                paint.setStrokeWidth(dp(1.5f));paint.setStrokeCap(android.graphics.Paint.Cap.ROUND);
                android.graphics.Path p=new android.graphics.Path();p.moveTo(dp(2),dp(3));p.lineTo(dp(6),dp(7));p.lineTo(dp(10),dp(3));c.drawPath(p,paint);
            }
            public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
            public void setAlpha(int alpha){}
            public void setColorFilter(android.graphics.ColorFilter f){}
        },null);
        tap(value,title,()->new android.app.AlertDialog.Builder(a).setSingleChoiceItems(choices,Arrays.asList(choices).indexOf(value.getText()),(dialog,n)->{
            value.setText(choices[n]);dialog.dismiss();changed.accept(choices[n]);
        }).show());return value;
    }
    private TextView dateField(String title){
        TextView v=text("yyyy/mm/日",13,INK,false);v.setBackground(bg(WHITE,12,0xffb5cdff));
        v.setPadding(dp(7),0,dp(7),0);v.setCompoundDrawablesWithIntrinsicBounds(null,null,a.getDrawable(android.R.drawable.ic_menu_today),null);
        tap(v,title,()->{
            Calendar c=Calendar.getInstance();
            new android.app.DatePickerDialog(a,(picker,y,m,d)->v.setText(String.format(Locale.ROOT,"%04d/%02d/%02d",y,m+1,d)),
                c.get(Calendar.YEAR),c.get(Calendar.MONTH),c.get(Calendar.DAY_OF_MONTH)).show();
        });return v;
    }
    private String[] movement;
    private void movementCard(String[] row){
        ledger(card(row[4]),"余额类型",row[0],"发生时间",row[1]+" "+row[2],"关联单号",row[5],"币种","人民币","资金变动",row[6],"交易后余额",row[7],"状态",row[8]);
    }
    private LinearLayout orderRows;
    private Runnable refreshLedger;
    private View currentQuote;
    void addOrderRow(String reference,String amount,Runnable details){
        if(orderRows==null||refreshLedger==null)return;
        LinearLayout item=line();item.addView(text(reference+" · 待支付",16,INK,false),weight(-2));
        item.addView(text(amount,13,0xff536986,false));item.setMinimumHeight(dp(52));
        tap(item,reference,details);currentQuote=item;refreshLedger.run();
    }
    private void rowsFor(String scope){
        LinearLayout filters=card(null);filters.setPadding(dp(9),dp(9),dp(9),dp(9));
        String[] names={"币种","记录","开始日期","结束日期"};
        TextView[] values={selector(names[0],true,new String[]{"全部","人民币","USDT"},v->{}),
            selector(names[1],true,new String[]{"全部","充值","提现","购买","消费","返佣","冲回","保证金"},v->{}),dateField(names[2]),dateField(names[3])};
        for(int i=0;i<4;i+=2){
            LinearLayout line=line();
            for(int j=0;j<2;j++){
                LinearLayout v=col();v.addView(text(names[i+j],12,INK,false),lp(-1,dp(18),0));v.addView(values[i+j],lp(-1,dp(36),8));
                LinearLayout.LayoutParams p=weight(-2);if(j>0)p.leftMargin=dp(6);line.addView(v,p);
            }
            filters.addView(line,lp(-1,-2,i==0?0:7));
        }
        boolean all="全部".equals(scope);
        if(!all)group("资金流水");
        LinearLayout list=col();main.addView(list,lp(-1,-2,all?10:0));
        Runnable reload=()->{
            list.removeAllViews();String[] selection=new String[4];
            for(int i=0;i<4;i++)selection[i]=values[i].getText().toString().replace('/','-');
            if(selection[2].length()==10&&selection[3].length()==10&&selection[2].compareTo(selection[3])>0){
                TextView invalid=text("开始日期不能晚于结束日期",16,INK,false);invalid.setGravity(Gravity.CENTER);
                list.addView(invalid,lp(-1,dp(70),0));return;
            }
            if(all&&currentQuote!=null&&"全部".equals(selection[0])&&"全部".equals(selection[1])
                &&selection[2].length()!=10&&selection[3].length()!=10)list.addView(currentQuote);
            WalletPresentation.Order pending=transaction.order;
            if(all&&pending!=null&&pending.matches(selection)){
                LinearLayout entry=line();
                entry.addView(text(pending.purpose+" · 待支付",16,INK,false),weight(-2));entry.addView(text(pending.amount,13,0xff536986,false));
                tap(entry,pending.purpose,()->show("order-detail"));
                list.addView(entry,lp(-1,dp(51),0));list.addView(divider(),lp(-1,dp(1),0));
            }
            String[][] rows=host.walletData().movements;
            for(int i=rows.length-1;i>=0;i--){
                String[] row=rows[i];
                if(!all&&!scope.equals(row[0])||"USDT".equals(selection[0]))continue;
                if(!"全部".equals(selection[1])&&!selection[1].equals(row[3]))continue;
                if(selection[2].length()==10&&row[1].compareTo(selection[2])<0||selection[3].length()==10&&row[1].compareTo(selection[3])>0)continue;
                LinearLayout line=line(),left=col();line.setPadding(dp(2),0,dp(2),0);
                left.addView(text(row[4],16,INK,false),lp(-1,dp(24),0));left.addView(text(row[1]+" "+row[2]+" · "+row[8],13,0xff536986,false),lp(-1,dp(24),0));
                left.addView(text(row[5],13,0xff536986,false),lp(-1,dp(24),0));
                line.addView(left,weight(-2));line.addView(text(row[6],13,0xff536986,false));
                tap(line,row[4]+" "+row[5],()->{movement=row;show(row==rows[0]?"completed-order":"fund-movement");});
                list.addView(line,lp(-1,dp(92),0));list.addView(divider(),lp(-1,dp(1),0));
            }
            if(list.getChildCount()==0){TextView t=text("暂无符合条件的记录",16,INK,false);t.setGravity(Gravity.CENTER);list.addView(t,lp(-1,dp(70),0));}
        };
        LinearLayout controls=line();controls.setGravity(Gravity.END);
        TextView apply=button("查询",true,reload),clear=button("清除",false,()->{
            for(int i=0;i<4;i++)values[i].setText(i<2?"全部":"yyyy/mm/日");reload.run();
        });
        for(TextView t:new TextView[]{apply,clear}){
            t.setTextSize(13*scale());t.setMinHeight(0);t.setPadding(0,0,0,0);LinearLayout.LayoutParams p=lp(dp(48),dp(34),0);
            p.leftMargin=dp(8);controls.addView(t,p);
        }
        if(all){orderRows=list;refreshLedger=reload;}
        filters.addView(controls,lp(-1,-2,8));reload.run();
    }
    private void fieldView(LinearLayout target,String title,View child){
        target.addView(text(title,16,INK,false),lp(-1,dp(24),8));target.addView(child,lp(-1,dp(47),6));
    }
    private final WalletPresentation transaction=new WalletPresentation();
    private static final String[] FEE_LABELS={"提现金额","手续费","实际到账","余额扣除"};
    private TextView paragraphView(LinearLayout box,String value,int size,int top){
        TextView v=text(value,size,INK,false);v.setLineSpacing(0,1.24f);box.addView(v,lp(-1,-2,top));return v;
    }
    private void centeredPanel(Dialog dialog,LinearLayout body,int width){
        ScrollView sc=new ScrollView(a);sc.addView(body);dialog.setContentView(sc);
        Window win=dialog.getWindow();win.setBackgroundDrawableResource(android.R.color.transparent);
        win.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);win.setDimAmount(.46f);
        dialog.show();win.setLayout(Math.min(dp(width),a.getResources().getDisplayMetrics().widthPixels-dp(36)),-2);
    }
    void presentPayment(WalletPresentation.Sheet sheet,java.util.function.Consumer<String> requestQuote){
        if(overlay!=null)overlay.dismiss();
        Dialog d=overlay=new Dialog(a);d.requestWindowFeature(Window.FEATURE_NO_TITLE);
        LinearLayout body=col();body.setPadding(dp(17),dp(17),dp(17),dp(17));body.setBackground(bg(WHITE,16,0xffdce7f3));
        LinearLayout header=line();TextView title=text("钱包支付",17,INK,true);
        header.addView(title,weight(dp(43)));
        TextView close=button("×",false,d::dismiss);close.setContentDescription("关闭");close.setMinHeight(0);
        close.setTextSize(14*scale());close.setPadding(0,0,0,0);header.addView(close,lp(dp(39),dp(43),0));
        body.addView(header);body.addView(text(sheet.title,17,INK,true),lp(-1,dp(28),0));
        paragraphView(body,sheet.amount,15,15);
        FrameLayout grid=new FrameLayout(a);
        LinearLayout options=col();options.setPadding(dp(12),dp(16),dp(12),dp(12));
        options.setBackground(bg(WHITE,0,0xff9e9e9e));
        FrameLayout.LayoutParams fill=new FrameLayout.LayoutParams(-1,-2);fill.topMargin=dp(10);grid.addView(options,fill);
        TextView legend=text("优惠方式",14,INK,false);legend.setBackgroundColor(WHITE);legend.setPadding(dp(2),0,dp(2),0);
        FrameLayout.LayoutParams cap=new FrameLayout.LayoutParams(-2,dp(20));cap.leftMargin=dp(12);grid.addView(legend,cap);
        Map<String,RadioButton> controls=new LinkedHashMap<>();
        for(Map.Entry<String,String> entry:sheet.options.entrySet()){
            final String key=entry.getKey();
            LinearLayout choice=col();choice.setGravity(Gravity.CENTER_HORIZONTAL);
            RadioButton radio=new RadioButton(a);radio.setButtonTintList(new android.content.res.ColorStateList(
                new int[][]{{android.R.attr.state_checked},{}},new int[]{0xff087cfa,0xff787878}));
            radio.setChecked(key.equals(sheet.selected));radio.setContentDescription(entry.getValue());
            radio.setScaleX(.67f);radio.setScaleY(.67f);radio.setPadding(0,0,0,0);
            radio.setMinimumHeight(0);radio.setMinimumWidth(0);controls.put(key,radio);
            choice.addView(radio,lp(dp(32),dp(28),0));choice.addView(text(entry.getValue(),14,INK,false),lp(-1,dp(22),0));
            Runnable select=()->{
                if(host.frozen()||sheet.selected.equals(key)){
                    radio.setChecked(sheet.selected.equals(key));return;
                }
                if(requestQuote!=null){
                    radio.setChecked(false);requestQuote.accept(key);return;
                }
                sheet.select(key);
                for(Map.Entry<String,RadioButton> item:controls.entrySet())item.getValue().setChecked(sheet.selected.equals(item.getKey()));
            };
            tap(choice,entry.getValue(),select);radio.setOnClickListener(v->select.run());
            options.addView(choice,lp(-1,dp(55),0));
        }
        body.addView(grid,lp(-1,-2,14));
        TextView status=paragraphView(body,sheet.notice,14,2);status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        TextView pay=button("确认支付",false,()->{});pay.setEnabled(false);pay.setTextSize(14*scale());pay.setMinHeight(0);
        body.addView(pay,lp(-2,dp(43),13));centeredPanel(d,body,336);
    }
    private void packForm(WalletViewData data){
        LinearLayout info=card("服务包");
        ledger(info,"每份实付",data.unitPrice,"每份到账",data.unitCredit,"累计限购",data.limit);
        LinearLayout form=card(null);
        EditText amount=input("",false);amount.setInputType(InputType.TYPE_CLASS_NUMBER);amount.setText("1");
        fieldView(form,"购买份数",amount);
        WalletPresentation.Examples sample=state.examples;
        TextView total=text("",16,INK,false);
        TextView currency=selector("币种",false,new String[]{"人民币","USDT"},v->{
            int count=WalletPresentation.quantity(amount.getText().toString());
            if(sample!=null)total.setText(count==0?"":packageTotal(sample,count,"USDT".equals(v)));
        });
        fieldView(form,"币种",currency);form.addView(total,lp(-1,dp(24),12));
        amount.setEnabled(sample!=null);currency.setEnabled(sample!=null);
        TextView submit=button("去付款",true,()->{
            if(sample==null){host.form("service-pack");return;}
            int count=WalletPresentation.quantity(amount.getText().toString());
            if(count==0){amount.requestFocus();return;}
            WalletPresentation.Sheet dialog=new WalletPresentation.Sheet("购买服务包 · "+count+" 份",sample.price(count,"USDT".contentEquals(currency.getText())),"暂未取得钱包核价及可用余额。");
            dialog.options.put("none","不使用优惠");dialog.options.put("coupon","抵扣券");
            presentPayment(dialog,null);
        });
        form.addView(submit,lp(-2,dp(45),12));
        Runnable update=()->{
            int count=WalletPresentation.quantity(amount.getText().toString());
            total.setText(sample==null?data.selection:count==0?"":packageTotal(sample,count,"USDT".contentEquals(currency.getText())));
            submit.setEnabled(count>0);
        };
        amount.addTextChangedListener(watch(v->update.run()));update.run();
    }
    private String packageTotal(WalletPresentation.Examples sample,int count,boolean usdt){
        return "实付 "+sample.price(count,usdt)+" · 到账 "+sample.credit(count)+" 服务余额";
    }
    private ImageView locationImage(int size){
        ImageView image=new ImageView(a);image.setAdjustViewBounds(true);
        if(state.examples!=null)try(java.io.InputStream input=a.getAssets().open(state.examples.qrAsset())){
            image.setImageBitmap(android.graphics.BitmapFactory.decodeStream(input));
        }catch(java.io.IOException invalid){throw new IllegalStateException(invalid);}
        image.setContentDescription(state.examples.demoLabel(size==112));
        return image;
    }
    private void bindPreview(Runnable update){
        if(state.examples==null)return;
        LinearLayout body=col();body.addView(locationImage(112),lp(dp(112),dp(112),0));
        paragraph(body,state.examples.demoLabel(true),14,10);
        TextView verify=button("查询绑定状态",false,()->{transaction.bound=true;overlay.dismiss();update.run();});
        verify.setTextSize(14*scale());body.addView(verify,lp(-2,dp(43),12));dialog("绑定微信",body);
    }
    private void walletForm(String id,WalletViewData data){
        boolean deposit="deposit".equals(id),income="withdraw-income".equals(id);
        WalletPresentation.Examples sample=state.examples;
        LinearLayout form=card(null),network=col(),bank=col();
        EditText amount=input("",false);
        amount.setInputType(InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL);
        TextView chain=selector("选择链",false,new String[]{"BSC","TRON"},v->{});
        EditText address=input("",false);address.setSaveEnabled(false);
        String label=deposit?"支付方式":"币种";
        TextView method=selector(label,false,new String[]{deposit?"微信支付（人民币）":"人民币","USDT"},v->{});
        fieldView(form,label,method);
        fieldView(network,"选择链",chain);
        if(!deposit)fieldView(network,"收款钱包地址",address);
        network.setVisibility(View.GONE);form.addView(network);
        TextView binding=text("",16,INK,false),available=text("",16,INK,false);
        TextView bind=button("绑定微信",false,()->{});
        if(!deposit){
            bank.addView(binding,lp(-1,dp(24),12));bank.addView(bind,lp(-2,dp(44),12));
            form.addView(bank);form.addView(available,lp(-1,dp(24),4));
        }
        fieldView(form,deposit?"充值金额":"提现金额",amount);
        TextView rules=text("",16,INK,false);rules.setLineSpacing(0,1.25f);
        TextView[] estimates=new TextView[4];
        if(!deposit){
            form.addView(rules,lp(-1,-2,12));
            for(int i=0;i<4;i++){estimates[i]=text("",16,INK,false);form.addView(estimates[i],lp(-1,dp(24),13));}
        }
        TextView submit=button(deposit?"确认充值":"核对提现",true,()->{
            if(sample==null)return;
            boolean token="USDT".contentEquals(method.getText());
            String raw=amount.getText().toString().trim();
            if(!WalletPresentation.validAmount(raw)){amount.requestFocus();return;}
            if(deposit){
                transaction.order=sample.deposit(raw,token,chain.getText().toString(),false);
                show("cashier");
            }else{
                WalletPresentation.Withdrawal next=new WalletPresentation.Withdrawal();
                next.scope=income?"收入余额":"储值余额";next.unit=method.getText().toString();
                next.network=token?chain.getText().toString():null;
                next.recipient=token?address.getText().toString().trim():sample.boundLabel();
                next.status=sample.resultLabel();
                String balance=(income?data.income:data.stored)[token?1:0].replace("¥","");
                next.fees=sample.estimate(raw,balance,token);
                if("—".equals(next.fees[0])||(token?next.recipient.isEmpty():!transaction.bound))return;
                transaction.withdrawal=next;show("withdraw-confirm");
            }
        });
        form.addView(submit,lp(-2,dp(45),12));
        Runnable sync=()->{
            boolean token="USDT".contentEquals(method.getText());
            network.setVisibility(token?View.VISIBLE:View.GONE);
            String raw=amount.getText().toString().trim();
            if(!deposit){
                bank.setVisibility(token?View.GONE:View.VISIBLE);
                binding.setText("收款微信 "+(sample==null?"—":transaction.bound?sample.boundLabel():"未绑定"));
                bind.setVisibility(transaction.bound?View.GONE:View.VISIBLE);
                String balance=(income?data.income:data.stored)[token?1:0].replace("¥","");
                available.setText("本次可提现 "+(sample==null?"—":balance+(token?" USDT":" 元")));
                rules.setText(sample==null?"":sample.rules(token));rules.setVisibility(sample==null?View.GONE:View.VISIBLE);
                String[] values=sample==null?new String[]{"—","—","—","—"}:sample.estimate(raw,balance,token);
                for(int i=0;i<4;i++)estimates[i].setText(FEE_LABELS[i]+" "+values[i]);
                submit.setEnabled(sample!=null&&!"—".equals(values[0])&&(token?address.getText().toString().trim().length()>0:transaction.bound));
            }else submit.setEnabled(sample!=null);
        };
        method.addTextChangedListener(watch(v->sync.run()));
        address.addTextChangedListener(watch(v->sync.run()));amount.addTextChangedListener(watch(v->sync.run()));
        bind.setOnClickListener(v->bindPreview(sync));sync.run();
    }
    private void withdrawal(boolean status){
        WalletPresentation.Withdrawal item=transaction.withdrawal;
        if(item==null){
            main.setGravity(Gravity.CENTER);main.addView(text("暂无提现申请",16,0xff536986,false));return;
        }
        boolean income="收入余额".equals(item.scope);
        List<String> pairs=new ArrayList<>(Arrays.asList("余额类型",item.scope,"币种",item.unit));
        if(item.network!=null)Collections.addAll(pairs,"选择链",item.network,"收款钱包地址",item.recipient);
        else Collections.addAll(pairs,"收款微信",item.recipient);
        for(int i=0;i<4;i++)Collections.addAll(pairs,FEE_LABELS[i],item.fees[i]);
        if(status)Collections.addAll(pairs,"状态",item.status);
        ledger(card(status?"申请状态":"核对收款信息"),pairs.toArray(new String[0]));
        if(status)actions(main,false,"查看余额明细",income?"income-detail":"balance");
        else actions(main,false,"确认提现","withdraw-status","返回修改",income?"withdraw-income":"withdraw");
    }
    private void cashier(WalletPresentation.Order order){
        LinearLayout summary=card("订单核对");
        summary.setMinimumHeight(dp(169));
        summary.addView(new View(a),lp(-1,dp(10),0));
        for(String[] field:new String[][]{{"用途",order.purpose},{"应付金额",order.amount},{"付款方式",order.method}}){
            LinearLayout row=line();
            row.addView(text(field[0],13,0xff536986,false),weight(dp(28)));
            row.addView(text(field[1],14,INK,false));summary.addView(row);
        }
        boolean transfer="USDT".equals(order.currency);
        LinearLayout body=card(null);body.setGravity(Gravity.CENTER_HORIZONTAL);
        body.addView(text(transfer?"USDT 转账":"微信扫码",17,INK,true),lp(-2,dp(26),0));
        if(transfer){
            if(order.network.isEmpty())fieldView(body,"选择链",selector("选择链",false,new String[]{"BSC","TRON"},v->{}));
            else{
                body.addView(text("选择链",13,0xff536986,false),lp(-1,dp(20),15));
                body.addView(text(order.network,16,INK,false),lp(-1,dp(24),0));
            }
        }else body.addView(locationImage(144),lp(dp(144),dp(144),12));
        TextView note=text(transfer?"收款地址、收款二维码以正式收银台为准。":state.examples.demoLabel(false),13,INK,false);
        note.setGravity(Gravity.CENTER);body.addView(note,lp(-1,dp(24),14));body.setMinimumHeight(dp(transfer?166:257));
        LinearLayout.LayoutParams p=lp(dp(160),dp(45),10);p.gravity=Gravity.CENTER_HORIZONTAL;
        main.addView(button("查看支付结果",true,()->show("payment-result")),p);
    }
    private void paymentPage(String id){
        WalletPresentation.Order order=transaction.order;
        if(order==null)empty("暂无待支付订单");
        else if(id.equals("cashier")){cashier(order);return;}
        else ledger(card("订单状态"),"订单编号",order.id,"业务",order.purpose,"应付金额",order.amount,
            "付款方式",order.method,"付款状态",order.status,"入账状态",order.posting);
        if(id.equals("order-detail")){group("关联流水");empty("暂无关联流水");}
        else if(id.equals("cashier"))actions(main,false,"返回钱包","wallet");
        else actions(main,false,"订单与流水","orders");
    }
    private void walletView(String id){
        if(id.equals("cashier")&&!state.offline){host.form("cashier");return;}
        WalletViewData d=host.walletData();
        switch(id){
        case "wallet":
            balanceCard("储值余额",d.stored,"充值","deposit","提现","withdraw","储值明细","balance");
            balanceCard("收入余额",d.income,"提现","withdraw-income","收入明细","income-detail");
            balanceCard("服务包余额",d.pack,"选购服务包","packages","服务包明细","package-balance");
            couponSummary(true);group("订单与流水");rowsFor("全部");break;
        case "coupon-list":couponSummary(false);break;
        case "coupon":case "coupon-hundred":couponInfo("coupon".equals(id));break;
        case "orders":rowsFor("全部");break;
        case "balance":rowsFor("储值余额");break;
        case "income-detail":LinearLayout income=card("收入余额");balanceDetail(income,d.income);income.setPadding(dp(16),dp(16),dp(16),dp(30));rowsFor("收入余额");break;
        case "package-balance":balanceDetail(main,d.pack);actions(main,false,"选购服务包","packages");rowsFor("服务包");break;
        case "completed-order":
            if(d.movements.length==0){empty("暂无记录");break;}
            String[] first=d.movements[0];ledger(card(first[4]),"订单编号",first[5],"金额",first[7],"支付方式","微信","付款状态","已完成","入账状态",first[8]);
            group("关联流水");movementCard(first);break;
        case "fund-movement":if(d.movements.length==0){empty("暂无记录");break;}movementCard(movement==null?d.movements[0]:movement);break;
        case "withdraw-status":case "withdraw-confirm":withdrawal(id.equals("withdraw-status"));break;
        case "cashier":case "order-detail":case "payment-result":paymentPage(id);break;
        case "packages":packForm(d);break;
        case "deposit":case "withdraw":case "withdraw-income":walletForm(id,d);break;
        }
    }
    private static final List<String> shareKeys=Arrays.asList("share","newcomer","benefits","invite","share-records","bug-reward");
    private void sharing(String id){
        String[] names={"推荐收益","新人权益","生态权益值","邀请好友","明细","找问题，领奖励"};
        main.setPadding(dp(20),dp(14),dp(20),dp(20));
        for(int row=0;row<2;row++){
            LinearLayout band=line();
            for(int col=0;col<3;col++){
                int idx=row*3+col;String key=shareKeys.get(idx);boolean selected=key.equals(id);
                LinearLayout view=col();
                TextView t=text(names[idx],13,selected?BLUE:0xff345175,selected);t.setGravity(Gravity.CENTER);
                view.addView(t,lp(-1,dp(37),0));View line=divider();line.setBackgroundColor(selected?BLUE:Color.TRANSPARENT);
                view.addView(line,lp(-1,dp(3),0));
                view.setSelected(selected);tap(view,names[idx],()->show(key));band.addView(view,weight(dp(40)));
            }
            main.addView(band);
        }
        main.addView(divider(),lp(-1,dp(1),0));
        if(id.equals("bug-reward")){
            main.addView(new View(a),lp(-1,dp(12),0));reward();group("处理进度");
            rewardProgress=col();main.addView(rewardProgress);showProgress(rewardProgress,false);return;
        }
        WalletViewData d=host.walletData();
        if(id.equals("share")){
            String[] info=state.referralCopy;
            LinearLayout v=card(info==null?"推荐收益":info[0]);
            if(info!=null){
                paragraph(v,info[1],15,10);paragraph(v,info[2],15,14);
                v.setPadding(dp(17),dp(17),dp(17),dp(30));
            }
            String[] net=state.netAmounts;
            if(net!=null)ledger(card("累计净返佣"),"已入账",net[0],"退款冲回",net[1],"累计净返佣",net[2]);
            else empty("暂无记录");
        }else if(id.equals("newcomer")){
            if(state.membership!=null){
                LinearLayout m=card(state.membership);paragraph(m,state.trialDescription,15,10);m.setMinimumHeight(dp(104));
            }
            if(d.coupons.length>0){
                LinearLayout v=card("新人券 · "+d.coupons[0][0]);rule(v);
                paragraph(v,"注册后 90 天内最多抵扣 5 笔订单。到期或第 5 笔成功抵扣后，剩余券额失效。",14,9);paragraph(v,d.example,13,13);
            }else if(d.freeCoupon!=null)paragraph(card("新人礼抵扣券"),d.freeCoupon,15,8);
            else if(state.membership==null)empty("暂无记录");
        }else if(id.equals("invite")){
            LinearLayout v=card("邀请链接");paragraph(v,"暂无可用邀请链接",15,10);
            TextView copy=button("复制邀请链接",false,()->{});copy.setEnabled(false);v.addView(copy,lp(-2,dp(45),14));
            group("邀请好友明细");
            for(String[] entry:state.invites)ledger(card(entry[0]),Arrays.copyOfRange(entry,1,entry.length));
            if(state.invites.isEmpty())empty("暂无记录");
        }else{
            if(id.equals("benefits")){
                LinearLayout v=card(state.ecv==null?"当前权益值":"当前权益值 · "+state.ecv);paragraph(v,"生态权益值用于记录你在平台的贡献，与钱包余额、推荐佣金和服务额度分别记账。",15,10);
                paragraph(v,"注册、推荐、合格消费及服务包赠点分别记录。预充值和未消费的余额不计入合格消费。",15,14);
                v.setPadding(dp(17),dp(17),dp(17),dp(30));group("权益值记录");
            }else{
                group("推荐记录 · 共 "+state.referrals.size()+" 人");
                if(state.referrals.isEmpty())empty("暂无记录");
                else{
                    List<String> pairs=new ArrayList<>();
                    for(String[] p:state.referrals)Collections.addAll(pairs,p);
                    ledger(card("已绑定"),pairs.toArray(new String[0]));
                }
                group(state.netAmounts==null?"返佣记录":"返佣记录 · 累计净返佣 "+state.netAmounts[2]);
                for(String[] c:state.commissions)ledger(card(c[0]),Arrays.copyOfRange(c,1,c.length));
                if(state.commissions.isEmpty())empty("暂无记录");
                group(state.ecv==null?"生态权益值记录":"生态权益值记录 · "+state.ecv);
            }
            for(String[] e:state.ecvLog)ledger(card(e[0]),"发生时间",e[1],"变动后",e[2],"关联记录",e[3]);
            if(state.registration!=null)ledger(card("注册 ECV"),"注册 ECV",state.registration);
            if(state.referral!=null)ledger(card("推荐 ECV"),"推荐 ECV",state.referral);
            if(state.ecvLog.isEmpty()&&state.registration==null&&state.referral==null)empty("暂无记录");
        }
    }
    private int item;
    private String category="全部分类",query="";
    private void catalogView(boolean detail){
        if(!state.offline){host.form("catalog");return;}
        org.json.JSONArray items=host.catalogData();
        if(detail){
            if(item>=items.length()){empty("暂无符合条件的记录。");return;}
            org.json.JSONObject entry=items.optJSONObject(item);LinearLayout v=card(entry.optString("name"));
            org.json.JSONArray details=entry.optJSONArray("details");
            for(int j=0;j<details.length();j++)paragraph(v,details.optString(j),16,j==0?10:13);
            v.setPadding(dp(17),dp(17),dp(17),dp(30));return;
        }
        LinkedHashSet<String> choices=new LinkedHashSet<>();choices.add("全部分类");
        for(int i=0;i<items.length();i++)choices.add(items.optJSONObject(i).optString("category"));
        TextView c=selector("分类",false,choices.toArray(new String[0]),v->{category=v;show(page);});c.setText(category);
        fieldView(main,"分类",c);
        EditText search=input("",false);search.setText(query);fieldView(main,"搜索",search);
        Runnable refresh=()->{
            if(main.getChildCount()>5)main.removeViews(5,main.getChildCount()-5);
            for(int i=0;i<items.length();i++){
                final int position=i;org.json.JSONObject obj=items.optJSONObject(i);
                if(!category.equals("全部分类")&&!category.equals(obj.optString("category")))continue;
                if(!(obj.optString("name")+" "+obj.optString("description")).toLowerCase(Locale.ROOT).contains(query.toLowerCase(Locale.ROOT)))continue;
                LinearLayout v=card(obj.optString("name"));paragraph(v,obj.optString("description"),16,10);paragraph(v,obj.optString("price"),16,14);
                TextView b=text("使用与费用",16,BLUE,false);b.setPaintFlags(b.getPaintFlags()|android.graphics.Paint.UNDERLINE_TEXT_FLAG);
                tap(b,"使用与费用",()->{item=position;show("saas-detail");});v.addView(b,lp(-1,dp(25),14));
            }
            if(main.getChildCount()==5)empty("暂无符合条件的记录。");
        };
        main.addView(button("更新目录",false,refresh),lp(-2,dp(45),12));refresh.run();
        search.addTextChangedListener(watch(v->{query=v;refresh.run();}));
    }
    private boolean taskTab;
    private final Set<List<String>> contacts=new LinkedHashSet<>();
    private List<String> current=Collections.emptyList();
    private void post(boolean task){
        LinearLayout body=col();
        fieldView(body,task?"任务名称":"厂商",input("",false));
        if(!task)fieldView(body,"模型型号",input("",false));
        EditText cost=input("",false);cost.setInputType(InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL);
        fieldView(body,task?"预算":"报价",cost);
        body.addView(button("确认",true,()->overlay.dismiss()),lp(-2,dp(45),12));dialog(task?"发布任务":"发布 Token",body);
    }
    private void collaborate(){
        String[] labels=taskTab?new String[]{"任务名称","预算","发布者"}:new String[]{"厂商","模型型号","报价","报价方"};
        List<String[]> offers=taskTab?state.tasks:state.tokens;
        for(int i=0;i<2;i++){
            LinearLayout r=line();
            for(int j=0;j<2;j++){
                boolean task=j==1,adding=i==1;
                TextView t=button(adding?task?"＋ 发布任务":"＋ 发布 Token":task?"找任务":"找 Token",!adding&&task==taskTab,()->{
                    if(adding)post(task);else{taskTab=task;show("collab");}
                });LinearLayout.LayoutParams p=weight(dp(45));if(j>0)p.leftMargin=dp(8);r.addView(t,p);
            }
            main.addView(r,lp(-1,-2,i==0?0:8));
        }
        EditText search=input(taskTab?"按任务名称搜索":"按厂商或模型型号搜索",false);
        main.addView(search,lp(-1,dp(46),12));
        Runnable refresh=()->{
            if(main.getChildCount()>3)main.removeViews(3,main.getChildCount()-3);
            String filter=search.getText().toString().trim().toLowerCase(Locale.ROOT);
            for(String[] row:offers){
                if(!(row[0]+(taskTab?"":" "+row[1])).toLowerCase(Locale.ROOT).contains(filter))continue;
                String[] parts=new String[row.length*2];
                for(int j=0;j<row.length;j++){parts[j*2]=labels[j];parts[j*2+1]=row[j];}
                LinearLayout v=card(null);ledger(v,parts);
                v.addView(button("联系",false,()->{current=Arrays.asList(row);contacts.add(current);show("contact-chat");}),lp(-1,dp(45),0));
            }
            if(main.getChildCount()==3)empty("暂无符合条件的记录。");
            group("联系记录");if(contacts.isEmpty())empty("暂无联系记录");
            for(List<String> c:contacts)row(c.get(c.size()-1),"",()->{current=c;show("contact-chat");});
        };
        search.addTextChangedListener(watch(v->refresh.run()));refresh.run();
    }
    private void direct(){
        String name=current.get(current.size()-1);heading.setText(name);
        LinearLayout context=line();
        context.addView(text(android.text.TextUtils.join(" · ",current.subList(0,current.size()-1)),14,INK,false),weight(-2));
        TextView b=button("发起交易",true,()->show("trade"));b.setTextSize(14*scale());context.addView(b,lp(-2,dp(43),0));
        main.addView(context);
        LinearLayout bar=line();bar.setBackground(bg(WHITE,22,0xffdce4f1));bar.setPadding(dp(10),0,dp(17),0);
        EditText e=input("给"+name+"发消息",true);e.setBackground(null);e.setGravity(Gravity.CENTER_VERTICAL);
        bar.addView(e,weight(dp(46)));TextView send=icon(0xf139,30,WHITE);send.setBackgroundColor(BLUE);
        tap(send,"发送",()->{
            if(e.getText().toString().trim().isEmpty())return;
            TextView t=text(e.getText().toString(),16,WHITE,false);t.setPadding(dp(14),dp(11),dp(14),dp(11));t.setBackground(bg(BLUE,18,0));
            LinearLayout.LayoutParams p=lp(-2,-2,12);p.gravity=Gravity.END;main.addView(t,p);e.setText("");
        });bar.addView(send,lp(dp(30),dp(30),0));
        LinearLayout.LayoutParams p=lp(-1,dp(62),0);p.leftMargin=p.rightMargin=p.bottomMargin=dp(20);root.addView(bar,p);
    }
    private void business(String id){
        switch(id){
        case "operations":{
            group("业务概览");String[] info=state.summary;
            row("任务概况",info==null?"":info[0],()->show("tasks"));row("订单动态",info==null?"":info[1],()->show("orders"));
            LinearLayout v=card("经营分析");paragraph(v,info==null?"暂无记录":info[2],16,10);
            v.setMinimumHeight(dp(156));main.addView(input("想了解哪项经营情况？",true),lp(-1,dp(72),10));main.addView(button("发送",true,()->{}),lp(-2,dp(45),8));break;
        }
        case "collab":collaborate();break;
        case "contact-chat":if(current.isEmpty())empty("暂无联系记录");else direct();break;
        case "trade":{
            LinearLayout v=card(null);
            TextView role=selector("角色",false,new String[]{"需求方","供给方"},x->{}),currency=selector("币种",false,new String[]{"人民币","USDT"},x->{});
            fieldView(v,"角色",role);fieldView(v,"币种",currency);
            EditText model=input("",false),price=input("",false),description=input("",false);
            price.setInputType(InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL);
            fieldView(v,"约定模型",model);fieldView(v,"报价",price);fieldView(v,"报价说明",description);
            v.addView(button("提交报价",true,()->{
                if(model.length()==0||price.length()==0||description.length()==0)return;
                drafts.put("role",role.getText().toString());drafts.put("model",model.getText().toString());
                transaction.tradeValue=price.getText().toString();
                transaction.tradeUnit=currency.getText().toString();
                drafts.put("quote",price.getText()+" "+currency.getText());show("trade-confirm");
            }),lp(-2,dp(45),12));break;
        }
        case "trade-confirm":
            ledger(card("订单约定"),"角色",drafts.getOrDefault("role","待选择"),"约定模型",drafts.getOrDefault("model","待填写"),"报价",drafts.getOrDefault("quote","待确认"));
            actions(main,false,"缴纳保证金","cashier","修改报价","trade");break;
        case "execution":
            if(state.usage==null){empty("暂无记录");break;}
            String[] use=state.usage;
            ledger(card("用量明细"),"约定模型",use[0],"实际模型",use[1],"单次用量",use[2],"状态",use[3]);
            actions(main,false,"查看结算订单","order-detail");break;
        }
    }
    private void orbit(boolean overview){
        heading.setText(overview?"全平台总览":"");
        main.setPadding(0,0,0,0);main.addView(new OrbitPanel(a,overview,state.offline),lp(-1,-2,0));
    }
    private static final String[][] pages={
        {"empty-home","工作台 · 无业务","home"},{"overview","全平台总览","tasks"},
        {"share","共建共享",null},{"newcomer","新人权益",null},{"benefits","生态权益值",null},
        {"invite","邀请好友",null},{"share-records","明细",null},{"bug-reward","找问题，领奖励",null},
        {"catalog","SaaS 超市","home"},{"saas-detail","使用与费用","catalog"},{"operations","经营助手","home"},
        {"collab","任务协作","home"},{"contact-chat","联系人对话","collab"},{"trade","协作报价","contact-chat"},
        {"trade-confirm","确认协作订单","trade"},{"execution","执行与结算","collab"},
        {"wallet","钱包","home"},{"balance","储值明细","wallet"},{"income-detail","收入明细","wallet"},
        {"package-balance","服务包余额","wallet"},{"withdraw-income","收入提现","wallet"},
        {"deposit","充值","wallet"},{"withdraw","提现","wallet"},{"withdraw-confirm","提现确认","withdraw"},
        {"withdraw-status","提现记录","wallet"},{"cashier","收银台","wallet"},{"payment-result","支付结果","cashier"},
        {"orders","订单与流水","wallet"},{"completed-order","订单明细","orders"},{"order-detail","订单详情","orders"},
        {"packages","服务包","wallet"},{"fund-movement","流水明细","balance"},{"coupon-list","抵扣券明细","wallet"},
        {"coupon-hundred","百元抵扣券详情","wallet"},{"coupon","抵扣券详情","coupon-list"},
        {"home","主页",null},{"chat","对话",null},{"settings","设置",null},
        {"chat-invite","邀请成员","chat"},{"meeting","会议通话","chat"},{"meeting-invite","邀请参会","meeting"},
        {"history","聊天记录","chat"},{"projects","我的项目","home"},{"project","我的项目","projects"},
        {"editor","编辑正文","project"},{"review-notes","审校记录","project"},{"apps","我的应用","home"},
        {"empty-apps","我的应用 · 无项目","apps"},{"search","搜索","home"},{"tasks","任务调度中心","home"},
        {"mytasks","我的任务","tasks"},{"task-detail","任务详情","mytasks"},{"account","账号与安全","settings"},
        {"sign-out","退出登录","settings"},{"feedback","意见直达","settings"},{"change-password","修改密码","account"},
        {"language","语言","settings"},{"backup","交付备份","settings"},{"appearance","个性化服务","settings"},
        {"theme","图标与配色","appearance"},{"nav-settings","导航设置","appearance"},{"updates","版本与更新","settings"}
    };
    void back(){
        if(host.frozen())return;
        if(overlayShowing()){overlay.dismiss();return;}
        String target=visits.previous(parent);
        if(target!=null)navigate(target,true);
        else if(!"home".equals(page))navigate("home",true);
        else a.finish();
    }
    void show(String id){
        if(host.frozen())return;
        boolean inAccount="login".equals(id)||"register".equals(id)||"forgot".equals(id);
        boolean replaced=shareKeys.contains(page)&&shareKeys.contains(id);
        if(!inAccount)visits.visit(page,id,replaced);
        navigate(id,false);
    }
    private void navigate(String id,boolean returning){
        if(!returning&&!id.equals(page))offsets.remove(id);
        if(!returning&&"cashier".equals(id)&&"trade-confirm".equals(page)&&state.examples!=null){
            transaction.order=WalletPresentation.validAmount(transaction.tradeValue)
                ?state.examples.deposit(transaction.tradeValue,"USDT".equals(transaction.tradeUnit),"",true):null;
        }
        if("login".equals(id)||"register".equals(id)||"forgot".equals(id))host.account(id);
        else if("share".equals(id)&&!state.offline)host.share();
        else if("wallet".equals(id))host.wallet();
        else if("catalog".equals(id))host.catalog();
        else open(id);
    }
    void projectsChanged(){
        project=projects.isEmpty()?"":projects.get(0);
        if(active("home")||active("apps")||active("projects"))open(page);
    }
    boolean hasOpenPage(){return page!=null;}
    boolean active(String id){return id.equals(page);}
    void clear(){
        transaction.order=null;transaction.withdrawal=null;transaction.bound=false;issue="";screenshots="";rewardLines.clear();feedbackLines.clear();
        if(overlay!=null)overlay.dismiss();
        page=null;parent=null;project=null;drafts.clear();contacts.clear();resetInvite();conversations.clear();visits.reset();fileRequestPage=null;chosenFile=null;chatAttachment=null;
        if(root!=null)root.removeAllViews();
    }
    boolean open(String id){
        if(host.frozen())return false;
        if(overlay!=null)overlay.dismiss();
        if(page!=null&&scroll!=null)offsets.put(page,scroll.getScrollY());


        for(String[] def:pages)if(def[0].equals(id)){
            if(!id.equals(page)){
                conversations.resetSelection();conversations.filter=0;
                chosenFile=null;chatAttachment=null;fileRequestPage=null;
            }
            orderRows=null;refreshLedger=null;currentQuote=null;rewardProgress=null;
            page=id;frame(def[1],def[2]);host.frame(id,root,main);
            host.beforeBody(id);showBody(id);host.afterBody(id);dock();return true;
        }
        return false;
    }
}
