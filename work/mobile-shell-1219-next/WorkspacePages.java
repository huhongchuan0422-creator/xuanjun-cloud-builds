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
        default OrbitPanel.ChartData reviewCharts(){return null;}
        WalletViewData walletData();
        org.json.JSONArray catalogData();
        default boolean selectedOffer(String key){return false;}
        default void selectOffer(String key,boolean selected){}
        default boolean hasSelection(){return false;}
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
        default Runnable bindScreen(TextView view,TextView stop,TextView status,LinearLayout container){return ()->{};}
        default Runnable bindScreen(TextView view,TextView pause,TextView stop,TextView status,LinearLayout container){
            pause.setEnabled(false);
            return bindScreen(view,stop,status,container);
        }
        default void personalChat(String project,org.json.JSONObject body,java.util.function.Consumer<org.json.JSONObject> result){result.accept(null);}

    }
    private final WorkspaceState state;
    private final Activity a;
    private final Host host;
    private final Typeface icons;
    private final List<String> projects;
    private final ConversationList conversations;
    private final WorkspaceVisits visits=new WorkspaceVisits();
    private static final int INK=0xff142640, BLUE=0xff1758c1, WHITE=Color.WHITE, LINE=0xffe8edf4;
    private static final int SECONDARY_INK=0xff10468f, CHAT_LINK=0xff155bbc;
    private static final int COUPON_RULE_INK=0xff344964;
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
    private void cardShadow(View view,int radius,int blur,int offset,int color){
        final android.graphics.Paint pen=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
        pen.setColor(WHITE);pen.setShadowLayer(dp(blur)*.7f,0,dp(offset),color);
        final android.graphics.drawable.Drawable fill=view.getBackground();
        view.setBackground(new android.graphics.drawable.Drawable(){
            public void draw(android.graphics.Canvas canvas){
                android.graphics.Rect b=getBounds();
                canvas.drawRoundRect(b.left+1,b.top+1,b.right-1,b.bottom-1,dp(radius),dp(radius),pen);
                fill.setBounds(b);fill.draw(canvas);
            }
            public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
            public void setAlpha(int alpha){pen.setAlpha(alpha);fill.setAlpha(alpha);}
            public void setColorFilter(android.graphics.ColorFilter f){fill.setColorFilter(f);}
        });
    }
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
        v.setGravity(Gravity.CENTER_VERTICAL);if(bold){
            v.setTypeface(android.graphics.Typeface.DEFAULT_BOLD);
            v.getPaint().setStyle(android.graphics.Paint.Style.FILL_AND_STROKE);
            v.getPaint().setStrokeWidth(v.getTextSize()*(size>=17?.031f:.016f));
        }
        return v;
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
        TextView v=text(label,16,primary?WHITE:SECONDARY_INK,primary);v.setGravity(Gravity.CENTER);
        v.setBackground(bg(primary?0xff175bbf:WHITE,10,primary?0:0xffb6cfff));v.setPadding(dp(14),0,dp(14),0);
        v.setMinHeight(dp(45));tap(v,label,click);
        if(!state.offline && Arrays.asList("发送","提交问题","确认修改","绑定微信","提交报价","缴纳保证金","确认","发送邀请","保存正文","提交反馈").contains(label))v.setEnabled(false);
        return v;
    }
    private View circle(int code,String label,Runnable action){
        TextView b=icon(code,code==0xf479?25:code==0xf5c1?23:22,0xff142640);
        b.setBackground(bg(0xfff4f8fd,23,0));tap(b,label,action);return b;
    }
    private View divider(){return divider(LINE);}
    private View divider(int color){View v=new View(a);v.setBackgroundColor(color);return v;}
    private void frame(String title,String back){
        parent=back;
        root=col();root.setBackgroundColor(WHITE);
        root.setOnApplyWindowInsetsListener((v,i)->{
            v.setPadding(i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop(),
                i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());return i;
        });
        LinearLayout top=line();
        int pad=dp(parent==null?15:9);top.setPadding(pad,0,parent==null?dp(17):pad,0);
        top.addView(circle(0xf479,"打开导航",this::drawer),lp(dp(46),dp(46),0));
        if(parent!=null){LinearLayout.LayoutParams b=lp(dp(46),dp(46),0);b.leftMargin=dp(4);
            top.addView(circle(0xf12f,"返回",this::back),b);}
        heading=text(title,17,INK,true);heading.setGravity(Gravity.CENTER);heading.setPadding(0,0,0,dp(2));
        if("SaaS 超市".contentEquals(heading.getText())){
            android.text.SpannableString caption=new android.text.SpannableString(heading.getText());
            caption.setSpan(new android.text.style.ScaleXSpan(1.75f),4,5,android.text.Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            heading.setText(caption);
        }
        heading.setMaxLines(2);top.addView(heading,weight(-1));
        if("wallet".equals(page))top.addView(new View(a),lp(dp(46),-1,0));
        else if("history".equals(page)||"project".equals(page)){
            TextView manage=text(conversations.managing?"完成":"管理",16,CHAT_LINK,false);manage.setGravity(Gravity.CENTER);
            tap(manage,manage.getText().toString(),()->manageRecords(manage));top.addView(manage,lp(dp(46),dp(46),0));
        }else if("chat".equals(page))top.addView(circle(0xf5c1,"会议通话",()->show("meeting")),lp(dp(46),dp(46),0));
        else top.addView(circle(0xf615,"钱包",()->show("wallet")),lp(dp(46),dp(46),0));
        root.addView(top,lp(-1,dp(65),0));root.addView(divider(0xffebeff5),lp(-1,dp(1),0));
        scroll=new ScrollView(a);scroll.setFillViewport(true);scroll.setVerticalScrollBarEnabled(false);
        main=col();main.setClipChildren(false);main.setPadding(dp(20),dp(16),dp(20),dp(20));scroll.addView(main);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
    }
    private void dock(){
        root.addView(divider(0xffeaf0f6),lp(-1,dp(1),0));
        LinearLayout nav=line();nav.setPadding(dp(16),dp(5),dp(16),dp(8));
        String[] labels={"主页","玄钧AI新","设置"},keys={"home","chat","settings"};
        int[] glyph={0xf425,0xf24a,0xf3e5};
        int selected=Arrays.asList("settings","account","language","backup","appearance","updates").contains(page)?2:
            Arrays.asList("chat","meeting","meeting-invite","history").contains(page)?1:
            Arrays.asList("projects","project","home","review-notes","editor","mytasks").contains(page)?0:-1;
        for(int i=0;i<3;i++){
            String key=keys[i];int color=selected==i?0xff155bbb:0xff5b6a7e;
            LinearLayout slot=col();slot.setGravity(Gravity.CENTER);
            if(i==selected)slot.setBackground(bg(0xffedf5ff,18,0));
            slot.setSelected(i==selected);
            slot.addView(icon(glyph[i],22,color),lp(-2,dp(22),0));
            slot.addView(text(labels[i],13,color,i==selected),lp(-2,dp(20),0));
            tap(slot,labels[i],()->show(key));LinearLayout.LayoutParams p=weight(dp(53));
            if(i>0)p.leftMargin=dp(12);nav.addView(slot,p);
        }
        root.addView(nav,lp(-1,dp(66),0));a.setContentView(root);root.requestApplyInsets();
        ScrollView target=scroll;int y=offsets.containsKey(page)?offsets.get(page):0;
        target.post(()->target.scrollTo(0,y));
    }
    // Keep the approved single-line box, but let shared records wrap before the next row.
    private int recordHeight(TextView text,int height){
        if(!"share-records".equals(page)&&!"benefits".equals(page)&&!"invite".equals(page))return dp(height);
        text.setMinHeight(dp(height));
        return ViewGroup.LayoutParams.WRAP_CONTENT;
    }
    private void group(String name){
        TextView title=text(name,17,INK,true);
        if("share-records".equals(page))fitRecordSpacing(title,.033f);
        title.setPadding(0,0,0,dp(4));
        main.addView(title,lp(-1,recordHeight(title,30),20));
    }
    private void row(String label,String detail,Runnable click){
        LinearLayout r=line();r.setPadding(dp(2),0,dp(2),0);r.setMinimumHeight(dp(51));
        r.addView(text(label,16,INK,false),weight(-2));
        if(detail!=null)r.addView("›".equals(detail)?text(detail,16,INK,false):text(detail,13,0xff56708f,false));
        tap(r,label,click);main.addView(r);main.addView(divider(),lp(-1,dp(1),0));
    }
    private void link(String label,String next){row(label,"›",()->show(next));}
    private LinearLayout card(String title){
        LinearLayout v=col();v.setPadding(dp(16),dp(16),dp(16),dp(16));v.setBackground(bg(WHITE,16,0xffe1e9f3));
        if(title!=null){
            TextView heading=text(title,17,INK,true);
            if("share-records".equals(page)&&title.contains(" · "))fitRecordSpacing(heading,.036f);
            v.addView(heading,lp(-1,recordHeight(heading,26),0));
        }
        int gap=main.getChildCount()==0?0:("collab".equals(page)?12:10);
        if(main.getChildCount()>0){
            View last=main.getChildAt(main.getChildCount()-1);
            if(last instanceof EditText)gap=12;
            else if(last instanceof TextView)gap=0;
        }
        cardShadow(v,16,12,3,0x08233c57);
        v.setPadding(dp(17),dp(17),dp(17),dp(17));
        if(shareKeys.contains(page)&&main.getChildCount()==1)gap=12;
        main.addView(v,lp(-1,-2,gap));return v;
    }
    private void pair(LinearLayout target,String first,Runnable primary,String second,Runnable alt){
        boolean active=!page.equals("backup")&&!page.equals("updates");
        LinearLayout r=line();r.addView(button(first,active,primary));
        LinearLayout.LayoutParams p=lp(-2,-2,0);p.leftMargin=dp(8);r.addView(button(second,false,alt),p);
        target.addView(r,lp(-1,"meeting".equals(page)?dp(44):-2,target==main&&"meeting".equals(page)?20:10));
        if(target!=main)target.setMinimumHeight(dp(125));
    }
    private void tileRow(String l,String r,String leftKey,String rightKey,int colorIndex){
        int[] codes={0xf3d1,0xf263,0xf1f7,0xf3fb,0xf17a,0xf4cf};
        int[] colors={0xff14998b,0xff7259c5,0xff2074ae,0xff2673dc,0xff14998b,0xff7259c5};
        LinearLayout row=line();
        boolean small=a.getResources().getConfiguration().screenWidthDp<=340;
        for(int i=0;i<2;i++){
            String title=i==0?l:r,key=i==0?leftKey:rightKey;
            LinearLayout tile=col();tile.setBackground(bg(WHITE,20,0xffdbe7fa));int pad=dp(small?13:18);
            tile.setPadding(pad,dp(small?13:17),pad,dp(small?13:16));cardShadow(tile,20,12,3,0x10243e63);row.setClipChildren(false);
            tile.addView(text(title,small?16:17,INK,true),lp(-1,dp(26),0));
            tile.addView(new View(a),new LinearLayout.LayoutParams(-1,0,1));
            int idx=colorIndex+i;
            tile.addView(icon("overview".equals(key)?0xf3ee:codes[idx],24,colors[idx]),lp(dp(26),dp(26),0));
            tap(tile,title,()->{if("chat".equals(key))newChat();show(key);});LinearLayout.LayoutParams p=weight(dp(small?104:114));
            if(i!=0)p.leftMargin=dp(small?10:14);row.addView(tile,p);
        }
        main.addView(row,lp(-1,-2,main.getChildCount()==0?8:colorIndex==0?12:small?10:14));
    }
    private static final String REWARD_COUPON_TERMS="每单最多抵 50%（上限 ¥50）\n有效期 30 天 · 限用 1 次";
    private void reward(){
        LinearLayout r=line();GradientDrawable g=bg(0xffedf5ff,14,0xffbfd7ff);
        g.setColors(new int[]{0xffe6f1ff,0xfff5f9ff});g.setOrientation(GradientDrawable.Orientation.LEFT_RIGHT);
        r.setBackground(g);r.setPadding(dp(15),0,dp(15),0);
        LinearLayout words=col();words.addView(text("找问题，领奖励",16,0xff11488f,true));
        words.addView(text("2 点生态权益值 + 50 元抵扣券",13,0xff154884,false),lp(-1,-2,2));
        boolean showTerms="bug-reward".equals(page);
        if(showTerms){
            words.addView(text(REWARD_COUPON_TERMS,12,0xff154884,false),lp(-1,-2,4));
            r.setPadding(dp(15),dp(10),dp(15),dp(10));
            r.setMinimumHeight(dp(68));
        }
        r.addView(words,weight(-2));TextView b=button("去反馈",true,this::rewardDialog);
        b.setTextSize((13)*scale());b.setMinHeight(dp(34));b.setPadding(dp(10),0,dp(10),0);r.addView(b);
        r.setOnClickListener(v->b.performClick());
        main.addView(r,lp(-1,showTerms?-2:dp(68),0));
    }
    private EditText input(String hint,boolean multiline){
        return input(new EditText(a),hint,multiline);
    }
    private EditText input(EditText e,String hint,boolean multiline){
        e.setTextSize((16)*scale());e.setTextColor(INK);e.setHintTextColor(0xff778497);
        e.setHint(hint);e.setSingleLine(!multiline);e.setGravity(Gravity.START|(multiline?Gravity.TOP:Gravity.CENTER_VERTICAL));
        e.setPadding(dp(11),dp(8),dp(11),dp(8));e.setBackground(bg(WHITE,12,0xffb5cdff));return e;
    }
    private TextView localOptionText(String message){
        TextView line=text(message,15,0xff142640,false);
        line.setTranslationY(-dp(1));
        line.getPaint().setStyle(android.graphics.Paint.Style.FILL_AND_STROKE);
        line.getPaint().setStrokeWidth(line.getTextSize()*.010f);
        return line;
    }
    private void dialog(String title,LinearLayout body){
        if(overlay!=null)overlay.dismiss();
        Dialog d=overlay=new Dialog(a);d.requestWindowFeature(Window.FEATURE_NO_TITLE);
        boolean compact=title.equals("我要开发");
        LinearLayout wrap=col();int edge=dp(compact?15:19);
        wrap.setPadding(edge,dp(compact?5:18),edge,dp(compact?15:"从备份恢复".equals(title)?18:19));
        wrap.setBackground(bg(WHITE,compact?18:16,0xffdfe9f5));
        LinearLayout top=line();top.addView(text(title,compact?16:17,INK,true),weight(dp(compact?30:26)));
        if(compact){
            TextView close=text("×",24,0xff284564,false);close.setGravity(Gravity.CENTER);
            tap(close,"关闭",d::dismiss);top.addView(close,lp(dp(44),dp(44),0));
            LinearLayout.LayoutParams header=lp(-1,dp(44),0);
            header.setMarginEnd(-dp(10));wrap.setClipToPadding(false);
            wrap.addView(top,header);
        }else wrap.addView(top);
        wrap.addView(body,lp(-1,-2,compact?2:10));
        if(!compact){
            TextView close=button("关闭",false,d::dismiss);close.setMinHeight(0);close.setTextSize(14*scale());
            wrap.addView(close,lp(-2,dp(43),12));
        }
        boolean localOptions="生成备份".equals(title)||
            "从备份恢复".equals(title)||"回退选项".equals(title)||"检查更新".equals(title);
        boolean styledSheet=compact||localOptions||"移入项目".equals(title)||"邀请成员".equals(title);
        ScrollView sc=new ScrollView(a);sc.addView(wrap);
        int width=Math.min(dp(compact?288:351),a.getResources().getDisplayMetrics().widthPixels-dp(36));
        if(localOptions)wrap.setMinimumHeight(dp("从备份恢复".equals(title)?203:150));
        showSheet(d,wrap,sc,width,styledSheet,false,compact?18:17,localOptions);
    }
    private void showSheet(Dialog d,LinearLayout wrap,ScrollView sc,int width,boolean styledSheet,boolean reward,int radius,boolean localOptions){
        if(styledSheet){
            // ScrollView clips drawing to its viewport. Paint the shadow in the
            // enclosing dialog so it stays outside the card even while scrolling.
            android.graphics.Paint shade=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            shade.setColor(WHITE);
            shade.setShadowLayer(dp(40)*.86f,0,dp(12),0x350e263f);
            FrameLayout backdrop=new FrameLayout(a){
                @Override protected void onLayout(boolean changed,int left,int top,int right,int bottom){
                    super.onLayout(changed,left,top,right,bottom);
                    if(!localOptions)return;
                    // Match the review's nearest-pixel centering even with odd spare pixels.
                    int dx=getWidth()-sc.getWidth(),dy=getHeight()-sc.getHeight();
                    if(dx>0)sc.offsetLeftAndRight((dx+1)/2-sc.getLeft());
                    if(dy>0)sc.offsetTopAndBottom((dy+1)/2-sc.getTop());
                }
                @Override protected void onDraw(android.graphics.Canvas canvas){
                    super.onDraw(canvas);
                    canvas.drawRoundRect(sc.getLeft(),sc.getTop(),sc.getRight(),sc.getBottom(),
                        dp(radius),dp(radius),shade);
                }
            };
            backdrop.setWillNotDraw(false);
            if(android.os.Build.VERSION.SDK_INT<28)backdrop.setLayerType(View.LAYER_TYPE_SOFTWARE,null);
            // Android's premultiplied draw path rounds the sheet tint down over white.
            backdrop.setBackgroundColor(reward?0x70122843:localOptions?0x77102641:0x78102641);
            if(reward)backdrop.setPadding(0,dp(20),0,dp(20));
            backdrop.setClipChildren(false);
            sc.setBackground(bg(WHITE,radius,0));
            wrap.setBackground(bg(WHITE,radius,reward?0:0xffdfe9f5));
            backdrop.setOnClickListener(v->d.cancel());
            wrap.setClickable(true);
            backdrop.addView(sc,new FrameLayout.LayoutParams(width,-2,Gravity.CENTER));
            d.setContentView(backdrop);
        }else d.setContentView(sc);
        Window win=d.getWindow();win.setBackgroundDrawableResource(android.R.color.transparent);
        win.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        win.setDimAmount(styledSheet?0f:.46f);d.show();
        win.setLayout(styledSheet?-1:width,styledSheet?-1:-2);
    }
    private final List<String> rewardLines=new ArrayList<>();
    private final List<String> feedbackLines=new ArrayList<>();
    private LinearLayout rewardProgress;
    private String issue="";
    private int screenshotCount;
    private static final String FEEDBACK_UNAVAILABLE="暂时无法提交反馈，内容仅保留在本次会话中，尚未提交。";
    private TextView rewardFile;
    private void showProgress(LinearLayout target,boolean inSheet){
        target.removeAllViews();
        if(rewardLines.isEmpty()){
            paragraphView(target,"暂无记录",inSheet?14:15,0);
        }else{
            for(String line:rewardLines){
                TextView entry=paragraphView(target,line,14,0);
                if(inSheet)entry.setMinHeight(dp(22));
                LinearLayout.LayoutParams params=(LinearLayout.LayoutParams)entry.getLayoutParams();
                params.bottomMargin=dp(12);
                entry.setLayoutParams(params);
            }
        }
    }
    private void rewardDialog(){
        if(overlay!=null)overlay.dismiss();
        Dialog d=overlay=new Dialog(a);d.requestWindowFeature(Window.FEATURE_NO_TITLE);
        LinearLayout body=col();body.setPadding(dp(16),dp(16),dp(16),dp(16));body.setBackground(bg(WHITE,16,0));
        LinearLayout head=line(),label=col();label.addView(text("找问题，领奖励",14,INK,true),lp(-1,dp(22),0));
        paragraphView(label,"每个核实有效的问题奖励 2 点生态权益值和 50 元抵扣券。",14,0);
        paragraphView(label,REWARD_COUPON_TERMS,13,0);
        head.addView(label,weight(-2));
        TextView close=text("×",24,INK,false);close.setGravity(Gravity.CENTER);tap(close,"关闭",d::dismiss);
        LinearLayout.LayoutParams cross=lp(dp(34),dp(44),0);cross.gravity=Gravity.TOP;head.addView(close,cross);body.addView(head);
        body.addView(text("问题描述",14,INK,false),lp(-1,dp(22),13));
        EditText desc=input("在哪个页面，做了什么，出现了什么问题？",true);
        desc.setHintTextColor(0xff757575);
        desc.setSaveEnabled(false);desc.setTextSize(13*scale());desc.setText(issue);
        desc.addTextChangedListener(watch(value->issue=value));
        desc.setBackground(bg(WHITE,8,0xffd1def3));desc.setPadding(dp(8),dp(8),dp(8),dp(8));
        body.addView(desc,lp(-1,dp(104),10));
        body.addView(text("添加截图（选填）",14,INK,false),lp(-1,dp(22),25));
        LinearLayout fileRow=line();fileRow.setBackground(bg(WHITE,8,0xffd1def3));fileRow.setPadding(dp(8),0,dp(8),0);
        TextView choose=text("选择文件",13,Color.BLACK,false);choose.setGravity(Gravity.CENTER);
        choose.setBackground(bg(0xffefefef,2,0xff777777));fileRow.addView(choose,lp(dp(72),dp(25),0));
        TextView name=rewardFile=text("",13,INK,false);
        name.setSingleLine(true);name.setEllipsize(android.text.TextUtils.TruncateAt.MIDDLE);name.setPadding(dp(4),0,0,0);
        fileRow.addView(name,weight(dp(32)));
        tap(fileRow,"添加截图（选填）",()->{chosenFile=name;pickFile();});body.addView(fileRow,lp(-1,dp(43),10));
        LinearLayout progress=col();
        TextView submit=button("提交问题",true,()->{
            if(!state.offline||screenshotCount!=0||rewardFile!=name||!d.isShowing())return;
            if(issue.trim().isEmpty()){desc.requestFocus();return;}
            rewardLines.add(0,issue.trim()+state.rewardSuffix);
            desc.setText("");showProgress(progress,true);
            if(rewardProgress!=null&&active("bug-reward"))showProgress(rewardProgress,false);
        });
        submit.setPadding(dp(9),0,dp(9),0);submit.setMinHeight(0);submit.setTextSize(15*scale());
        submit.setTypeface(Typeface.DEFAULT);submit.getPaint().setStyle(android.graphics.Paint.Style.FILL);
        TextView note=text("",14,INK,false);
        note.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        body.addView(note,lp(-1,-2,10));
        LinearLayout options=line();
        TextView remove=button("移除截图",false,()->{screenshotCount=0;name.setText("未选择文件");});
        TextView cancel=button("取消",false,()->{screenshotCount=0;d.cancel();});
        options.addView(remove,weight(dp(45)));
        LinearLayout.LayoutParams cancelParams=weight(dp(45));cancelParams.leftMargin=dp(8);
        options.addView(cancel,cancelParams);body.addView(options,lp(-1,-2,8));
        ScrollView sc=new ScrollView(a);sc.addView(body);
        // Reveal the local-only notice and both choices together after picking or reopening.
        Runnable revealSelection=()->{
            if(rewardFile!=name||screenshotCount==0||!d.isShowing()||sc.getHeight()==0)return;
            int bottom=options.getBottom()+dp(6);
            if(bottom>sc.getScrollY()+sc.getHeight())sc.scrollTo(0,bottom-sc.getHeight());
            else if(fileRow.getTop()<sc.getScrollY())sc.scrollTo(0,Math.max(fileRow.getTop(),bottom-sc.getHeight()));
        };
        sc.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            if(screenshotCount>0&&b-t!=ob-ot)sc.post(revealSelection);
        });
        options.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            if(screenshotCount>0&&b!=ob)sc.post(revealSelection);
        });
        name.addTextChangedListener(watch(ignored->{
            boolean attached=screenshotCount>0;
            options.setVisibility(attached?View.VISIBLE:View.GONE);
            note.setVisibility(attached||!state.offline?View.VISIBLE:View.GONE);
            note.setText(attached?"截图仅在本机计数，未上传。请移除截图或取消。":state.offline?"":FEEDBACK_UNAVAILABLE);
            submit.setEnabled(state.offline&&!attached);
            submit.setAlpha(submit.isEnabled()?1f:.45f);
        }));
        name.setText(screenshotCount==0?"未选择文件":"已选择 "+screenshotCount+" 张截图");
        body.addView(submit,lp(-2,dp(43),26));
        body.addView(text("处理进度",16,INK,true),lp(-1,dp(25),18));
        progress.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        body.addView(progress,lp(-1,-2,15));showProgress(progress,true);
        d.setOnDismissListener(ignored->{
            if(chosenFile==name){chosenFile=null;fileRequestPage=null;}
            if(rewardFile==name)rewardFile=null;
        });
        showSheet(d,body,sc,Math.min(dp(336),a.getResources().getDisplayMetrics().widthPixels-dp(32)),true,true,16,false);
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
            TextView b=button("新建对话",true,()->{d.dismiss();newChat();show(key);});
            b.setTextSize(16*scale());b.setPadding(0,0,0,0);foot.addView(b,new LinearLayout.LayoutParams(0,dp(44),key.equals("chat")?1.5f:1));
        }
        v.addView(foot);d.setContentView(v);d.getWindow().setGravity(Gravity.START);
        d.getWindow().setBackgroundDrawableResource(android.R.color.transparent);
        d.getWindow().setLayout(Math.min(dp(328),(int)(a.getResources().getDisplayMetrics().widthPixels*.84f)),-1);d.show();
    }
    private void settings(){
        group("账号");link("账号与安全","account");row("语言",drafts.getOrDefault("language","简体中文"),()->show("language"));
        group("设备和应用");
        View deviceHeading=main.getChildAt(main.getChildCount()-1);
        LinearLayout.LayoutParams deviceHeadingLayout=(LinearLayout.LayoutParams)deviceHeading.getLayoutParams();
        deviceHeadingLayout.topMargin+=dp(1);
        deviceHeading.setLayoutParams(deviceHeadingLayout);
        link("交付备份","backup");link("个性化服务","appearance");link("版本与更新","updates");
        main.addView(new View(a),lp(-1,dp(20),0));link("意见直达","feedback");link("退出登录","sign-out");
        LinearLayout footer=line();footer.setGravity(Gravity.CENTER);
        for(int i=0;i<2;i++){
            final int key=i;String name=i==0?"用户协议":"隐私政策";
            TextView b=text(name,13,0xff1452a5,false);b.setPadding(dp(9),0,dp(9),0);
            b.setPaintFlags(b.getPaintFlags()|android.graphics.Paint.UNDERLINE_TEXT_FLAG);
            tap(b,name,()->host.legal(key));footer.addView(b,lp(-2,dp(40),0));
        }
        main.addView(footer);
    }
    private TextView chosenFile;
    private View attachment(boolean restore){
        LinearLayout files=line();files.setBackground(bg(WHITE,12,0xffb5cdff));files.setPadding(dp(11),0,dp(11),0);
        files.setMinimumHeight(dp(restore?48:49));
        int size=restore?15:16;
        TextView choose=text("选择文件",size,Color.BLACK,false);choose.setGravity(Gravity.CENTER);
        choose.setBackground(bg(0xffefefef,2,0xff777777));files.addView(choose,lp(dp(restore?76:80),dp(restore?26:27),0));
        TextView name=text(restore?"未选择文件":"未选择任何文件",size,INK,false);name.setSingleLine(true);
        name.setPadding(dp(4),0,0,0);name.setEllipsize(android.text.TextUtils.TruncateAt.MIDDLE);
        files.addView(name,weight(dp(32)));
        tap(files,"选择文件",()->{chosenFile=name;pickFile();});return files;
    }
    private void pickFile(){
        android.content.Intent i=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT)
            .addCategory(android.content.Intent.CATEGORY_OPENABLE).setType(rewardFile!=null&&chosenFile==rewardFile?"image/*":"*/*").putExtra(android.content.Intent.EXTRA_ALLOW_MULTIPLE,true);
        fileRequestPage=page;
        try{a.startActivityForResult(i,2461);}catch(android.content.ActivityNotFoundException unavailable){fileRequestPage=null;}
    }
    void picked(android.content.Intent result){
        String requested=fileRequestPage;fileRequestPage=null;
        if(chosenFile==null||requested==null||!requested.equals(page))return;
        if(chosenFile==rewardFile){
            TextView label=rewardFile;chosenFile=null;
            if(result==null||!overlayShowing())return;
            android.content.ClipData selected=result.getClipData();
            int count=selected==null?(result.getData()==null?0:1):selected.getItemCount();
            if(count>0){screenshotCount=count;label.setText("已选择 "+count+" 张截图");}
            return;
        }
        if(result==null)return;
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
        chosenFile.setText(display);chosenFile.setVisibility(View.VISIBLE);
    }
    private boolean overlayShowing(){return overlay!=null&&overlay.isShowing();}
    private String selectedChatProject;
    private void newChat(){
        conversations.start();
        if(!state.offline&&selectedChatProject!=null&&selectedChatProject.equals(state.chatProjects.get(project))){
            conversations.active.chatProject=selectedChatProject;
            conversations.active.project=project;
        }
    }
    private void selectProject(String name){
        project=name;
        if(!state.offline){
            selectedChatProject=state.chatProjects.get(name);
            if(!Objects.equals(selectedChatProject,conversations.active.chatProject))newChat();
        }
    }
    private void projectList(boolean expanded){
        for(String name:projects){
            boolean visible=expanded&&project.equals(name);
            row(name,visible?"收起":"展开",()->{selectProject(name);show(visible?"projects":"project");});
            if(!visible)continue;
            group("内容创作");link("编辑正文","editor");link("审校记录","review-notes");
            group("聊天记录");conversationRows(name);group("本地附件");
            main.addView(text("添加附件",16,INK,false),lp(-1,dp(25),5));
            main.addView(attachment(false),lp(-1,dp(49),0));
            for(String file:conversations.files.getOrDefault(name,Collections.emptyList()))paragraph(main,file,15,6);
            main.addView(new View(a),lp(-1,dp(20),0));
        }
    }
    private void empty(String value){
        empty(value,INK,12);
    }
    private void empty(String value,int color,int bottomPadding){
        TextView e=text(value,16,color,false);e.setGravity(Gravity.CENTER);
        e.setBackground(bg(WHITE,16,0xffe1e9f3));cardShadow(e,16,9,2,0x08233c57);
        e.setPadding(0,0,0,dp(bottomPadding));main.addView(e,lp(-1,dp(71),0));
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
    private android.graphics.drawable.Drawable historyCheck(){
        return new android.graphics.drawable.Drawable(){
            final android.graphics.Paint fill=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            final android.graphics.Paint pen=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            final android.graphics.Path tick=new android.graphics.Path();
            @Override public int getIntrinsicWidth(){return dp(20);}
            @Override public int getIntrinsicHeight(){return dp(20);}
            @Override public void setAlpha(int alpha){fill.setAlpha(alpha);pen.setAlpha(alpha);}
            @Override public void setColorFilter(android.graphics.ColorFilter filter){fill.setColorFilter(filter);pen.setColorFilter(filter);}
            @Override public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
            @Override protected void onBoundsChange(android.graphics.Rect b){
                super.onBoundsChange(b);
                fill.setColor(0xff0075ff);
                pen.setColor(WHITE);pen.setStyle(android.graphics.Paint.Style.STROKE);
                pen.setStrokeWidth(b.width()*.15f);
                tick.reset();
                tick.moveTo(b.left+b.width()*.18f,b.top+b.height()*.51f);
                tick.lineTo(b.left+b.width()*.42f,b.top+b.height()*.75f);
                tick.lineTo(b.left+b.width()*.82f,b.top+b.height()*.20f);
            }
            @Override public void draw(android.graphics.Canvas canvas){
                android.graphics.Rect b=getBounds();
                canvas.drawRoundRect(b.left,b.top,b.right,b.bottom,dp(2),dp(2),fill);
                canvas.drawPath(tick,pen);
            }
        };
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
            }
        };
        for(ConversationList.Entry record:rows){
            if(conversations.managing){
                CheckBox c=checkOption(record.title,false,on->{conversations.select(record,on);refresh.run();});
                // Keep the native checkbox and full-row accessibility target in both states.
                boolean history="history".equals(page);
                GradientDrawable emptyBox=new GradientDrawable();
                emptyBox.setSize(dp(20),dp(20));
                emptyBox.setCornerRadius(dp(2));
                emptyBox.setColor(Color.TRANSPARENT);
                emptyBox.setStroke(dp(1),history?0xff767676:0xff777777);
                android.graphics.drawable.StateListDrawable states=new android.graphics.drawable.StateListDrawable();
                android.graphics.drawable.Drawable checked=history?historyCheck():c.getButtonDrawable();
                c.setButtonTintList(null);
                c.setButtonDrawable((android.graphics.drawable.Drawable)null);
                int inset=history?dp(4):Math.max(0,(dp(28)-checked.getIntrinsicWidth())/2);
                states.addState(new int[]{android.R.attr.state_checked},new android.graphics.drawable.InsetDrawable(checked,inset));
                states.addState(new int[]{},new android.graphics.drawable.InsetDrawable(emptyBox,dp(4)));
                c.setButtonDrawable(states);
                if(!history)c.setButtonTintList(new android.content.res.ColorStateList(
                        new int[][]{{android.R.attr.state_checked},{}},new int[]{0xff005fcc,0xff777777}));
                c.setPadding(dp(9),0,dp(2),0);
                if(history)c.setTranslationY(-dp(2));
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
            action.setTextSize(14*scale());action.setTextColor(0xff10468f);
            action.getPaint().setStyle(android.graphics.Paint.Style.FILL_AND_STROKE);
            action.getPaint().setStrokeWidth(action.getTextSize()*.016f);
            action.setBackground(bg(WHITE,10,0xffbed3ef));action.setPadding(0,0,0,0);
            LinearLayout.LayoutParams p=weight(dp(44));if(commands.getChildCount()!=0)p.leftMargin=dp(6);
            commands.addView(action,p);
        }
        refresh.run();main.addView(commands,lp(-1,-2,10));
    }
    private void modeButton(TextView b,boolean active,int size){
        b.setSelected(active);b.setTextSize(size*scale());b.setTypeface(Typeface.DEFAULT);
        b.getPaint().setStyle(android.graphics.Paint.Style.FILL);
        b.setTextColor(active?WHITE:0xff10468f);
        b.setBackground(bg(active?0xff155bbc:WHITE,10,0xffb6cfff));
    }
    private void tabs(String[] names,int active,java.util.function.IntConsumer select){
        LinearLayout r=line();
        for(int i=0;i<names.length;i++){
            int idx=i;TextView b=button(names[i],i==active,()->select.accept(idx));
            modeButton(b,i==active,14);b.setMinHeight(0);b.setPadding(0,0,0,0);LinearLayout.LayoutParams p=weight(dp(44));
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
            modeButton(tab,i==inviteMode,sheet?13:14);tab.setMinHeight(0);tab.setPadding(0,0,0,0);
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
                if(!sheet){
                    field.setHintTextColor(0xff757575);
                    com.xuanjun.mobile.InviteFocusRing.bind(container,field,0xff4194fe,dp(3),dp(2),dp(12));
                }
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
                    op.setPadding(0,sheet?0:dp(plus?2:3),0,0);op.setTextSize(inviteSymbolSize(sheet,plus)*scale());op.setTextColor(0xff10468f);op.setMinHeight(0);op.setContentDescription(plus?"添加邮箱":"移除邮箱");
                    if(!sheet&&!plus)op.setTextScaleX(1.17f);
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
                container.addView(v,lp(-1,dp(46),container.getChildCount()==1?14:12));
            }
        }
        if(sheet){send.setTextSize(14*scale());send.setMinHeight(0);}
        validate.run();container.addView(send,lp(-1,dp(sheet?43:45),inviteMode==1?12:8));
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
        TextView bubble=text(line,17,WHITE,false);
        GradientDrawable background=bg(0xff175bbf,18,0);
        float radius=dp(18),tip=dp(4);
        background.setCornerRadii(new float[]{radius,radius,radius,radius,tip,tip,radius,radius});
        bubble.setBackground(background);bubble.setMaxWidth(dp(308));
        boolean direct="contact-chat".equals(page);
        bubble.setPadding(dp(16),dp(13),dp(16),dp(direct?12:13));bubble.setMinHeight(dp(50));
        LinearLayout.LayoutParams p=lp(-2,-2,direct&&main.getChildCount()==1?18:10);p.gravity=Gravity.END;main.addView(bubble,p);
    }
    private void incoming(String message){
        TextView bubble=text(message,17,INK,false);
        bubble.setBackground(bg(0xfff0f3f7,18,0));bubble.setPadding(dp(16),dp(13),dp(16),dp(13));
        bubble.setMaxWidth(dp(308));main.addView(bubble,lp(-2,-2,10));
    }
    private void personalComposer(EditText field,TextView send,LinearLayout compose){
        ConversationList.Entry chat=conversations.active;
        String target=chat.chatProject;
        TextView note=text("",13,0xff536986,false);
        note.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        compose.addView(note,0,lp(-1,-2,0));
        boolean[] ready={false};
        java.util.function.BooleanSupplier current=()->active("chat")&&conversations.active==chat&&!chat.deleted
            &&!target.isEmpty()&&target.equals(state.chatProjects.get(chat.project));
        Runnable paint=()->{
            boolean blank=chat.draft.trim().isEmpty();
            send.setContentDescription(blank?"语音转文字":"发送");
            send.setText(blank?"\uf490":"\uf139");send.setTextSize((blank?23:30)*scale());
            send.setEnabled(!blank&&ready[0]&&!chat.sending&&current.getAsBoolean()&&chat.attachment.isEmpty());
            send.setAlpha(send.isEnabled()?1f:.45f);
        };
        field.addTextChangedListener(watch(value->{chat.draft=value;paint.run();}));
        send.setOnClickListener(v->{
            if(!send.isEnabled()||!current.getAsBoolean()||host.frozen()||!field.isAttachedToWindow()
                ||!ready[0]||chat.sending||chat.draft.trim().isEmpty())return;
            if(!chat.attachment.isEmpty()){note.setText("当前对话仅支持文字，未发送附件。");return;}
            String prompt=chat.draft;
            int chars=prompt.codePointCount(0,prompt.length());
            if(chars>1100){note.setText("正文超过 1100 字，未发送。");return;}
            int from=chat.messages.size();
            while(from>=2&&chat.messages.size()-from<4){
                String q=chat.messages.get(from-2),a=chat.messages.get(from-1);
                chars+=q.codePointCount(0,q.length())+a.codePointCount(0,a.length());
                if(chars>1100)break;
                from-=2;
            }
            String request=UUID.randomUUID().toString().replace("-","");
            org.json.JSONArray turns=new org.json.JSONArray(chat.messages.subList(from,chat.messages.size()));
            turns.put(prompt);
            org.json.JSONObject packet=new org.json.JSONObject();
            try{
                packet.put("action","send").put("project",target).put("revision",chat.revision)
                    .put("scope",chat.chatScope).put("request",request).put("turns",turns);
            }catch(org.json.JSONException invalid){return;}
            chat.sending=true;paint.run();note.setText("正在等待回复…");
            host.personalChat(target,packet,reply->{
                chat.sending=false;
                if(!current.getAsBoolean()||!field.isAttachedToWindow())return;
                Object answer=reply==null?null:reply.opt("answer");
                if(!(answer instanceof String)||((String)answer).trim().isEmpty()
                    ||!request.equals(reply.opt("request"))||!chat.chatScope.equals(reply.opt("scope"))
                    ||!Long.toString(chat.revision).equals(String.valueOf(reply.opt("revision")))){
                    ready[0]=false;paint.run();note.setText("未取得有效回复，草稿已保留。请重新进入对话核对授权。");return;
                }
                String draft=chat.draft;
                conversations.appendLocal(prompt);chat.messages.add((String)answer);
                chat.draft=prompt.equals(draft)?"":draft;
                if(prompt.equals(draft))field.setText("");
                heading.setText(chat.title);outgoing(prompt);incoming((String)answer);
                note.setText(chat.project);paint.run();
                ScrollView targetScroll=scroll;
                targetScroll.post(()->targetScroll.fullScroll(View.FOCUS_DOWN));
            });
        });
        paint.run();
        if(!current.getAsBoolean()){note.setText("请在我的项目中选择已授权的项目。");return;}
        note.setText("正在核对项目聊天权限…");
        org.json.JSONObject query=new org.json.JSONObject();
        try{query.put("action","scope").put("project",target);}catch(org.json.JSONException invalid){return;}
        host.personalChat(target,query,reply->{
            if(!current.getAsBoolean()||!field.isAttachedToWindow())return;
            Object scope=reply==null?null:reply.opt("scope"),revision=reply==null?null:reply.opt("revision");
            if(!(scope instanceof String)||!((String)scope).matches("[a-f0-9]{64}")||
                !(revision instanceof Integer||revision instanceof Long)||((Number)revision).longValue()<=0||
                (!chat.chatScope.isEmpty()&&(!chat.chatScope.equals(scope)||chat.revision!=((Number)revision).longValue()))){
                note.setText("项目聊天授权不可用，未发送。");return;
            }
            chat.chatScope=(String)scope;chat.revision=((Number)revision).longValue();
            for(int i=0;i<chat.messages.size();i++){
                if(i%2==0)outgoing(chat.messages.get(i));else incoming(chat.messages.get(i));
            }
            ready[0]=true;note.setText(chat.project);paint.run();
        });
    }
    private void chat(){
        LinearLayout align=line();align.setGravity(Gravity.END);
        TextView invite=text("邀请成员",14,CHAT_LINK,false);invite.setPadding(0,0,dp(3),0);
        if(!conversations.active.title.isEmpty())heading.setText(conversations.active.title);
        if(!conversations.active.pending.isEmpty()){
            TextView awaiting=text(android.text.TextUtils.join(" · 待加入  ",conversations.active.pending)+" · 待加入",13,0xff536986,false);
            awaiting.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);awaiting.setPadding(0,0,dp(10),0);align.addView(awaiting,weight(-2));
        }
        tap(invite,"邀请成员",this::inviteSheet);align.addView(invite,lp(-2,dp(42),0));main.addView(align);
        TextView hello=text("你好，今天想一起做什么？",17,INK,false);
        GradientDrawable greeting=bg(0xfff0f3f7,18,0);
        float cr=dp(18),tip=dp(4);greeting.setCornerRadii(new float[]{cr,cr,cr,cr,cr,cr,tip,tip});
        hello.setBackground(greeting);hello.setPadding(dp(16),0,dp(16),0);hello.setMinimumWidth(dp(235));
        main.addView(hello,lp(-2,dp(50),20));
        if(state.offline)for(String msg:conversations.active.messages)outgoing(msg);
        LinearLayout compose=col();compose.setPadding(dp(20),0,dp(20),dp(20));
        chosenFile=text(conversations.active.attachment,12,0xff10468f,false);chatAttachment=chosenFile;
        chosenFile.setPadding(dp(6),0,dp(6),0);chosenFile.setBackground(bg(0xffedf5ff,6,0));
        chosenFile.setMaxLines(1);chosenFile.setEllipsize(android.text.TextUtils.TruncateAt.END);
        chosenFile.setVisibility(chosenFile.length()==0?View.GONE:View.VISIBLE);
        LinearLayout.LayoutParams attached=lp(-2,dp(23),0);attached.leftMargin=dp(13);attached.bottomMargin=dp(4);
        compose.addView(chosenFile,attached);
        LinearLayout box=line();box.setBackground(bg(WHITE,28,0xffdbe6fa));compose.setClipChildren(false);cardShadow(box,28,14,3,0x0f1a426d);box.setPadding(dp(6),0,dp(6),0);
        TextView plus=icon(0xf64d,25,BLUE);tap(plus,"附件",this::pickFile);box.addView(plus,lp(dp(48),dp(48),0));
        EditText field=input("向玄钧 AI 新发消息",true);field.setBackground(null);field.setPadding(dp(5),0,dp(5),0);
        field.setGravity(Gravity.CENTER_VERTICAL);field.setTextSize(16*scale());
        // Keep the composer stationary as the draft wraps. The editor scrolls to the caret.
        lineHeight(field,22);field.setText(conversations.active.draft);
        box.addView(field,weight(dp(44)));
        TextView mic=icon(0xf490,23,BLUE);box.addView(mic,lp(dp(46),dp(48),0));
        Runnable update=()->{
            boolean empty=conversations.active.draft.trim().isEmpty();
            mic.setText(empty?"\uf490":"\uf139");mic.setTextSize((empty?23:30)*scale());
            mic.setTextColor(empty?BLUE:0xff155bbb);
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
        if(state.offline){
            field.addTextChangedListener(watch(value->{conversations.active.draft=value;update.run();}));update.run();
        }else personalComposer(field,mic,compose);
        box.setMinimumHeight(dp(56));compose.addView(box);
        LinearLayout tools=line();
        for(String name:new String[]{"看屏协助","@AI","我要开发"}){
            TextView tool=text(name,14,0xff184b91,false);tool.setGravity(Gravity.CENTER);tool.setBackground(bg(0xfff2f6fc,18,0));
            tap(tool,name,()->{
                if(name.equals("@AI")){if(!field.getText().toString().contains("@玄钧AI新"))field.getText().insert(0,"@玄钧AI新 ");
                    field.requestFocus();field.setSelection(field.length());return;}
                LinearLayout options=col();
                if(name.equals("我要开发")){
                    for(String[] pair:new String[][]{{"改功能","加功能"},{"开发新工具","开发新系统"}}){
                        LinearLayout row=line();
                        for(String key:pair){
                            TextView choice=button(key,false,()->{overlay.dismiss();field.setText(key+"："+conversations.active.draft.replaceFirst("^(改功能|加功能|开发新工具|开发新系统)：",""));field.setSelection(field.length());field.requestFocus();});
                            choice.setTextSize(14*scale());choice.setPadding(0,0,0,0);choice.setMinHeight(0);
                            choice.setTextColor(0xff10468f);
                            LinearLayout.LayoutParams p=weight(dp(44));if(row.getChildCount()>0)p.setMarginStart(dp(8));row.addView(choice,p);
                        }
                        options.addView(row,lp(-1,-2,options.getChildCount()==0?0:8));
                    }
                }else{
                    LinearLayout first=line();options.addView(first);
                    TextView status=text("",14,INK,false);status.setVisibility(View.GONE);
                    String[] modes={"仅看屏","看屏及操作","已停止"};
                    String[] labels={"仅授权看屏","授权点击和输入","停止协助"};
                    TextView[] controls=new TextView[labels.length];
                    for(int i=0;i<3;i++){
                        int which=i;TextView control=button(labels[i],false,()->{
                            if(!state.offline)return;
                            status.setText("预览 · "+modes[which]);status.setVisibility(View.VISIBLE);
                        });
                        controls[i]=control;
                        control.setEnabled(state.offline);control.setTextSize(14*scale());control.setMinHeight(0);
                        LinearLayout.LayoutParams space=lp(-2,dp(43),i==2?8:0);
                        if(i==1)space.leftMargin=dp(8);
                        (i==2?options:first).addView(control,space);
                    }
                    options.addView(status,lp(-1,state.offline?dp(24):-2,10));
                    if(!state.offline){
                        controls[1].setAlpha(.45f);
                        status.setMinHeight(dp(42));
                        dialog(name,options);
                        Runnable release=host.bindScreen(controls[0],controls[2],status,options);
                        overlay.setOnDismissListener(ignored->release.run());
                        return;
                    }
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
        choice.setPaddingRelative(dp(15),0,dp(2),dp(2));
        fieldView(v,title,choice);
        TextView apply=button(save,true,()->{drafts.put(key,choice.getText().toString());back();});
        if("language".equals(key)){
            apply.setBackground(bg(0xff175bbf,10,0));
            apply.getPaint().setStyle(android.graphics.Paint.Style.FILL);
            apply.setPadding(dp(14),0,dp(14),dp(2));
        }
        v.addView(apply,lp(-2,dp(45),12));
    }
    private void home(){
        reward();tileRow("我的项目","新建对话","projects","chat",0);tileRow("任务调度中心","我的应用","tasks","apps",2);
        tileRow("经营助手","任务协作","operations","collab",4);
        group("最近项目");
        if(!projects.isEmpty())row(projects.get(0),state.offline?"进行中":"",()->{selectProject(projects.get(0));show("project");});
        LinearLayout toggle=line();
        toggle.addView(text("聊天记录",16,INK,true),weight(dp(42)));
        toggle.addView(text(historyExpanded?"−":"＋",14,0xff536986,false));
        tap(toggle,"聊天记录",()->{historyExpanded=!historyExpanded;show(page);});
        main.addView(toggle,lp(-1,dp(42),20));main.addView(divider(),lp(-1,dp(1),0));
        if(historyExpanded)conversationRows("");
        link("查看无业务状态","empty-home");
    }
    // The full-width plus occupies more of the em than the minus. Keep the tap areas equal.
    private static int inviteSymbolSize(boolean sheet,boolean plus){return sheet?16:plus?14:20;}
    private void editorResize(final EditText field){
        android.graphics.drawable.StateListDrawable frame=new android.graphics.drawable.StateListDrawable();
        GradientDrawable focused=bg(WHITE,12,0);
        focused.setStroke(dp(2),0xff101010);
        frame.addState(new int[]{android.R.attr.state_focused},focused);
        frame.addState(new int[]{},field.getBackground());
        field.setBackground(frame);
        // Leave all three lines usable in the 72 dp editor when the caret is active.
        field.setOnFocusChangeListener((view,active)->{
            int vertical=active?0:dp(8);
            view.setPadding(dp(11),vertical,dp(11),vertical);
        });
        field.setForeground(new android.graphics.drawable.Drawable(){
            final android.graphics.Paint pen=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            public void draw(android.graphics.Canvas canvas){
                pen.setColor(0xff707070);pen.setStrokeWidth(Math.max(1,dp(.8f)));
                float x=field.getScrollX()+getBounds().right-dp(3),y=field.getScrollY()+getBounds().bottom-dp(3);
                for(int length:new int[]{3,7})canvas.drawLine(x-dp(length),y,x,y-dp(length),pen);
            }
            public void setAlpha(int alpha){pen.setAlpha(alpha);}
            public void setColorFilter(android.graphics.ColorFilter f){pen.setColorFilter(f);}
            public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
        });
        field.setOnTouchListener(new View.OnTouchListener(){
            boolean dragging;
            float start;
            int original;
            public boolean onTouch(View view,MotionEvent event){
                int action=event.getActionMasked();
                if(action==MotionEvent.ACTION_DOWN){
                    dragging=event.getX()>=view.getWidth()-dp(24)&&event.getY()>=view.getHeight()-dp(24);
                    if(!dragging)return false;
                    start=event.getRawY();original=view.getHeight();
                    view.getParent().requestDisallowInterceptTouchEvent(true);
                }
                if(!dragging)return false;
                if(action==MotionEvent.ACTION_MOVE||action==MotionEvent.ACTION_CANCEL){
                    ViewGroup.LayoutParams params=view.getLayoutParams();
                    params.height=action==MotionEvent.ACTION_CANCEL?original:
                        Math.max(dp(72),original+Math.round(event.getRawY()-start));
                    view.setLayoutParams(params);
                }
                if(action==MotionEvent.ACTION_UP||action==MotionEvent.ACTION_CANCEL||action==MotionEvent.ACTION_POINTER_DOWN){
                    dragging=false;view.getParent().requestDisallowInterceptTouchEvent(false);
                }
                return true;
            }
        });
    }
    private void formText(String label,String buttonLabel){
        LinearLayout v=card(null);
        if("feedback".equals(page))((LinearLayout.LayoutParams)v.getLayoutParams()).topMargin=dp(12);
        TextView caption=text(label,16,INK,false);
        if("editor".equals(page))caption.setTranslationY(-dp(1));
        v.addView(caption,lp(-1,dp(24),8));
        EditText e=input("",true);v.addView(e,lp(-1,dp(72),6));String key=page+project;
        boolean feedbackForm="feedback".equals(page);
        if(feedbackForm||"editor".equals(page))editorResize(e);
        if(!feedbackForm)e.setText(drafts.get(key));
        TextView send=button(buttonLabel,true,()->{
            if(feedbackForm&&!state.offline)return;
            if(e.getText().toString().trim().isEmpty()){e.requestFocus();return;}
            if("feedback".equals(page))feedbackLines.add(0,e.getText().toString().trim());
            else drafts.put(key,e.getText().toString());
            if(page.equals("editor"))back();else show(page);
        });
        if(feedbackForm||"editor".equals(page)){
            send.setBackground(bg(0xff175bbf,10,0));
            send.setPadding(dp(14),0,dp(14),dp(2));
        }
        if("editor".equals(page))send.getPaint().setStrokeWidth(send.getTextSize()*.008f);
        if(feedbackForm&&!state.offline){
            send.setEnabled(false);send.setAlpha(.45f);
            paragraphView(v,FEEDBACK_UNAVAILABLE,14,10);
        }
        v.addView(send,lp(-2,feedbackForm?dp(44):-2,12));
    }
    private static final String[] searchKeys={"login:登录","register:注册账号","forgot:忘记密码","home:主页","empty-home:工作台 · 无业务","overview:全平台总览","chat:对话","meeting:会议通话","meeting-invite:邀请参会","chat-invite:邀请成员","history:聊天记录","projects:我的项目","project:我的项目 · 展开导航","editor:编辑正文","review-notes:审校记录","apps:我的应用","empty-apps:我的应用 · 无项目","search:搜索","catalog:SaaS 超市","saas-detail:使用与费用","operations:经营助手","tasks:任务调度中心","mytasks:我的任务","task-detail:任务详情","collab:任务协作","contact-chat:联系人对话","trade:协作报价","trade-confirm:确认协作订单","execution:执行与结算","wallet:钱包","balance:储值明细","income-detail:收入明细","package-balance:服务包余额","withdraw-income:收入提现","deposit:充值","withdraw:提现","withdraw-confirm:提现确认","withdraw-status:提现记录","cashier:收银台","payment-result:支付结果","orders:订单与流水","completed-order:订单明细","order-detail:订单详情","packages:服务包","fund-movement:流水明细","share:共建共享","newcomer:新人权益","benefits:生态权益值","invite:邀请好友","share-records:明细","bug-reward:找问题，领奖励","coupon-list:抵扣券明细","coupon-hundred:百元抵扣券详情","coupon:抵扣券详情","settings:设置","account:账号与安全","change-password:修改密码","sign-out:退出登录","feedback:意见直达","language:语言","backup:交付备份","appearance:个性化服务","theme:图标与配色","nav-settings:导航设置","updates:版本与更新"};
    private void search(){
        main.addView(text("搜索",16,INK,false),lp(-1,dp(24),8));
        EditText e=input("搜索页面或功能",false);e.setHintTextColor(0xff778497);main.addView(e,lp(-1,dp(47),6));
        e.addTextChangedListener(watch(query->{
            if(main.getChildCount()>2)main.removeViews(2,main.getChildCount()-2);
            main.addView(new View(a),lp(-1,dp(12),0));
            
            int hits=0;
            for(String entry:searchKeys){
                String[] item=entry.split(":",2);
                if(item[1].toLowerCase(Locale.ROOT).contains(query.trim().toLowerCase(Locale.ROOT))){
                    link(item[1],item[0]);hits++;
                }
            }
            if(hits==0)main.addView(text("没有找到匹配的页面。",16,0xff142640,false),lp(-1,dp(25),0));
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
            LinearLayout member0=card("我");member0.setMinimumHeight(dp(101));
            member0.addView(text(state.meetingParticipants[0],16,INK,false),lp(-1,dp(25),4));
            LinearLayout member1=card("受邀成员");member1.setMinimumHeight(dp(102));
            member1.addView(text(state.meetingParticipants[1],16,INK,false),lp(-1,dp(25),4));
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
            List<EditText> secrets=new ArrayList<>();
            for(String key:new String[]{"当前密码","新密码","确认新密码"}){
                EditText field=input("",false);
                field.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
                field.setSaveEnabled(false);secrets.add(field);fieldView(passwords,key,field);
            }
            TextView result=text("",16,INK,false);result.setVisibility(View.GONE);
            for(EditText f:secrets)f.addTextChangedListener(new android.text.TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(android.text.Editable s){
                    if(f.getError()!=null)f.setError(null);
                    result.setVisibility(View.GONE);
                }
            });
            passwords.addView(button("确认修改",true,()->{
                if(!state.offline)return;
                for(EditText f:secrets)if(f.length()==0){
                    result.setVisibility(View.GONE);
                    f.requestFocus();
                    f.setError("请填写此字段。");
                    return;
                }
                result.setVisibility(View.VISIBLE);
                if(!android.text.TextUtils.equals(secrets.get(1).getText(),secrets.get(2).getText())){
                    result.setText("两次输入的新密码不一致");return;
                }
                for(EditText f:secrets)f.getText().clear();
                result.setText(state.passwordNotice);result.setVisibility(View.VISIBLE);
            }),lp(-2,-2,12));passwords.addView(result);break;
        case "sign-out":pair(card("确认退出当前账号？"),"确认退出",host::logout,"取消",()->show("settings"));break;
        case "language":settingsForm(id,"界面语言",new String[]{"简体中文","繁體中文","English"},"保存语言");break;
        case "appearance":group("个性化");link("图标与配色","theme");link("导航与其他功能","nav-settings");break;
        case "theme":settingsForm(id,"配色",new String[]{"玄钧蓝白","跟随系统"},"预览配色");break;
        case "nav-settings":settingsForm(id,"首页入口",new String[]{"工作台","对话","我的项目"},"保存首页入口");break;
        case "backup":pair(card("备份和恢复"),"生成备份",()->{
            LinearLayout v=col();v.addView(localOptionText("选择本地目录后可生成交付备份。"));dialog("生成备份",v);
        },"从备份恢复",()->{LinearLayout v=col();v.addView(localOptionText("选择备份文件"));v.addView(attachment(true),lp(-1,-2,6));dialog("从备份恢复",v);});break;
        case "feedback":reward();formText("意见反馈","提交反馈");group("查看进度");
            if(feedbackLines.isEmpty())empty("暂无记录");
            else for(int i=0;i<feedbackLines.size();i++){
                LinearLayout preview=card("预览 · 未提交");
                if(i==0)((LinearLayout.LayoutParams)preview.getLayoutParams()).topMargin=dp(1);
                copyBlock(preview,text(feedbackLines.get(i),16,INK,false),25,4);
            }
            break;
        case "updates":
            ledger(card("当前版本"),"Android",WorkspaceState.installedVersion(a));
            pair(main,"检查更新",()->{LinearLayout v=col();paragraph(v,state.updateNote,15,0);dialog("检查更新",v);},"回退选项",()->{LinearLayout v=col();v.addView(localOptionText("已验证可恢复的历史版本会在此显示。"));dialog("回退选项",v);});break;
        }
    }
    private void walletPrimaryStyle(TextView action){
        action.getPaint().setStrokeWidth(action.getTextSize()*.041f);
        // Preserve the full-width Chinese label and both 14 dp insets across density rounding.
        CharSequence label=action.getText();
        if(label.length()>0&&label.length()<=5&&label.toString().matches("[\u4e00-\u9fff]+"))
            action.setMinWidth(dp(28+16*label.length()));
    }
    private void actions(LinearLayout body,boolean compact,String... pairs){
        LinearLayout r=line();
        for(int i=0;i<pairs.length;i+=2){
            String dest=pairs[i+1];TextView btn=button(pairs[i],i==0,()->show(dest));
            if(i==0&&!compact&&("cashier".equals(page)||"payment-result".equals(page)||"package-balance".equals(page)))
                walletPrimaryStyle(btn);
            if(compact){btn.setTextSize(13*scale());btn.setMinHeight(0);btn.setPadding(dp(11),0,dp(11),0);
                btn.setBackground(bg(i==0?0xff175bbf:WHITE,9,i==0?0:0xffb6cfff));}
            LinearLayout.LayoutParams p=lp(-2,dp(compact?34:45),0);
            if(i>0)p.leftMargin=dp(8);r.addView(btn,p);
        }
        body.addView(r,lp(-1,-2,compact?("wallet".equals(page)&&body.getChildCount()>5?6:4):"package-balance".equals(page)?11:10));
    }
    private LinearLayout compactCard(String title){
        LinearLayout v=col();v.setBackground(bg(WHITE,14,0xffe1e9f3));
        cardShadow(v,14,9,2,0x08233c57);
        v.setPadding(dp(13),dp(9),dp(13),dp(9));
        v.addView(text(title,15,INK,true),lp(-1,dp(20),0));
        main.addView(v,lp(-1,-2,main.getChildCount()==0?0:8));return v;
    }
    private void balanceCard(String title,String[] amounts,String... buttons){
        LinearLayout v=compactCard(title),r=line();
        for(int i=0;i<2;i++){
            LinearLayout group=line();
            group.addView(text(i==0?"人民币":"USDT",13,0xff536986,false));
            TextView amount=text(amounts[i],15,INK,true);
            amount.setPadding(dp(6),0,0,0);group.addView(amount,weight(-2));group.setMinimumHeight(dp(22));
            LinearLayout.LayoutParams half=weight(-2);if(i>0)half.leftMargin=dp(8);r.addView(group,half);
        }
        v.addView(r,lp(-1,-2,main.getChildCount()==2?2:3));actions(v,true,buttons);
    }
    private void balanceDetail(LinearLayout body,String[] amounts){
        LinearLayout line=line();
        for(int i=0;i<2;i++){
            LinearLayout col=col();col.setBackground(bg(WHITE,16,0xffe1e9f3));col.setPadding(dp(17),0,dp(17),0);
            col.addView(text(i==0?"人民币":"USDT",13,0xff536986,false),lp(-1,dp(20),20));
            TextView value=text(amounts[i],22,INK,true);
            value.getPaint().setStrokeWidth(value.getTextSize()*.025f);
            value.setMinimumHeight(dp(34));col.addView(value,lp(-1,-2,5));col.setMinimumHeight(dp(96));
            LinearLayout.LayoutParams p=weight(-2);if(i!=0)p.leftMargin=dp(10);line.addView(col,p);
        }
        body.addView(line,lp(-1,-2,8));
    }
    private void fitRecordSpacing(TextView view,float spacing){
        view.setLetterSpacing(spacing);
        view.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            if(r<=l||r-l==or-ol)return;
            view.setLetterSpacing(spacing);
            if(android.text.Layout.getDesiredWidth(view.getText(),view.getPaint())>r-l)view.setLetterSpacing(0f);
        });
    }
    private void ledger(LinearLayout v,String... fields){
        for(int i=0;i<fields.length;i+=2){
            TextView label=text(fields[i],13,0xff536986,false);
            TextView value=text(fields[i+1],16,INK,false);
            if("share-records".equals(page)){
                String key=label.getText().toString(),amount=value.getText().toString();
                if(key.contains("@")||key.contains(" · "))fitRecordSpacing(label,.035f);
                if(amount.contains(":")||amount.contains("¥"))fitRecordSpacing(value,.036f);
            }else if("coupon".equals(page)&&i==0)fitRecordSpacing(value,.034f);
            else if("coupon-hundred".equals(page)&&(i==0||i==fields.length-2)
                    &&fields[i+1]!=null&&fields[i+1].contains("\u00a5")&&fields[i+1].contains("USDT")){
                // Measure a tabular run at the current font scale. Some system faces
                // already fill the approved 12em column, others need extra tracking.
                String probe="\u00a50,000.00 \u2248 000.00 USDT";
                float em=value.getTextSize();
                float gap=em>0?(12f-value.getPaint().measureText(probe)/em)/(probe.length()-1):0f;
                fitRecordSpacing(value,Math.min(.045f,Math.max(0f,gap)));
            }
            else if(("completed-order".equals(page)||"fund-movement".equals(page))
                    &&fields[i+1]!=null&&fields[i+1].matches("(?=.*[0-9])[0-9A-Za-z:+¥., −-]+")){
                fitRecordSpacing(value,.047f);
            }
            v.addView(label,lp(-1,recordHeight(label,20),i==0?16:8));
            v.addView(value,lp(-1,recordHeight(value,25),0));
        }
        v.addView(new View(a),lp(-1,dp(16),0));
    }
    private void couponLine(LinearLayout v,String label,String amount,boolean large){
        LinearLayout r=line();r.addView(text(label,large?14:"wallet".equals(page)?12:13,INK,false),weight(-2));
        boolean compact="wallet".equals(page);
        TextView total=text(amount,large?15:compact?12:14,INK,true);
        if(!large){
            total.setLetterSpacing(compact?.023f:.024f);
            if(compact)total.getPaint().setStrokeWidth(total.getTextSize()*.039f);
        }
        else if(compact){
            float advance=android.text.Layout.getDesiredWidth(total.getText(),total.getPaint());
            if(advance>dp(178))total.setTextScaleX(Math.max(.95f,dp(178)/advance));
            total.setTextColor(0xff142640);
            total.setTranslationY(dp(1));
        }
        if(!compact&&"coupon-list".equals(page)){
            total.setTextScaleX(large?.963f:.935f);
            if(!large)total.setLetterSpacing(.015f);
        }
        r.addView(total);
        LinearLayout.LayoutParams rowParams=lp(-1,dp(23),large&&compact?2:0);
        if(large&&compact)rowParams.setMarginEnd(-dp(1));
        v.addView(r,rowParams);
    }
    private void lineHeight(TextView view,float height){
        if(android.os.Build.VERSION.SDK_INT>=28)view.setFallbackLineSpacing(false);
        view.setLineSpacing(dp(height)-view.getPaint().getFontMetricsInt(null),1f);
    }
    private void paragraph(LinearLayout v,String copy,int size,int top){
        TextView t=text(copy,size,INK,false);lineHeight(t,size*1.55f);v.addView(t,lp(-1,-2,top));
    }
    private void copyBlock(LinearLayout v,TextView t,int line,int top){
        lineHeight(t,line);
        int vertical=Math.max(0,dp(line)-t.getPaint().getFontMetricsInt(null));
        t.setPadding(0,vertical/2,0,vertical-vertical/2);
        v.addView(t,lp(-1,-2,top));
    }
    private void shareCopy(LinearLayout v,String copy,int gap){
        TextView t=text(copy,14,INK,false);
        if(!"share".equals(page))t.setLetterSpacing(.03f);
        copyBlock(v,t,23,gap);
    }
    private void amountExample(LinearLayout v,String example,int gap){
        TextView t=text(example,13,COUPON_RULE_INK,false);
        t.setBreakStrategy(android.text.Layout.BREAK_STRATEGY_SIMPLE);
        t.setLetterSpacing(.036f);
        t.setTranslationY(dp(1));
        copyBlock(v,t,20,gap);
    }
    private void rule(LinearLayout v){
        android.text.SpannableString s=new android.text.SpannableString("新人券 可抵平台适用自营服务折后价的 最多 50%，不超过剩余券额。第三方费用不抵扣。");
        int start=s.toString().indexOf("最多");
        s.setSpan(new android.text.style.StyleSpan(Typeface.BOLD),0,3,33);
        s.setSpan(new android.text.style.StyleSpan(Typeface.BOLD),start,start+6,33);
        s.setSpan(new android.text.style.ForegroundColorSpan(BLUE),start,start+6,33);
        TextView t=text("",13,COUPON_RULE_INK,false);t.setText(s);t.setLetterSpacing(.022f);
        copyBlock(v,t,20,"coupon".equals(page)?0:"wallet".equals(page)?8:10);
    }
    private void couponSummary(boolean compact){
        couponSummary(compact,host.walletData());
    }
    private void couponSummary(boolean compact,WalletViewData d){
        LinearLayout v=compact?compactCard("抵扣券"):card("抵扣券");
        if(!compact){v.setPadding(dp(17),dp(17),dp(17),dp(22));v.addView(new View(a),lp(-1,dp(11),0));}
        if(d.coupons.length==0){
            couponLine(v,"人民币券可用面额",d.available,true);
            couponLine(v,"USDT",d.rate.isEmpty()?"—":d.rate,false);
            LinearLayout metrics=line();
            String[] names={"累计获赠","已消费","已失效"},amounts={d.granted,d.used,d.expired};
            for(int i=0;i<3;i++){
                LinearLayout cell=col();
                cell.addView(text(names[i],12,INK,false),lp(-1,-2,0));
                cell.addView(text(amounts[i],12,INK,true),lp(-1,-2,4));
                metrics.addView(cell,new LinearLayout.LayoutParams(0,-2,i==0?1.3f:1f));
            }
            v.addView(metrics,lp(-1,-2,5));
            if(d.invitationVouchersUnknown)
                paragraph(v,"邀请券暂未核实，合计仅列已核实的下限。",13,6);
            for(String[] c:d.voucherCards){
                LinearLayout item=col(),title=line(),counts=line();
                item.setBackground(bg(0xfff3f7fd,12,0));
                item.setPadding(dp(6),dp(5),dp(6),dp(5));
                title.addView(text(c[0]+" 抵扣券",13,SECONDARY_INK,true),weight(-2));
                title.addView(text("共 "+c[1]+" 张",13,SECONDARY_INK,false));
                item.addView(title,lp(-1,-2,0));
                for(int i=0;i<3;i++){
                    TextView value=text(new String[]{"可用 ","已用 ","已过期 "}[i]+c[i+2],13,0xff435c79,false);
                    value.setGravity(Gravity.CENTER_VERTICAL|(i==0?Gravity.START:i==1?Gravity.CENTER_HORIZONTAL:Gravity.END));
                    counts.addView(value,weight(-2));
                }
                item.addView(counts,lp(-1,-2,5));
                java.util.List<String> sources=d.voucherSources.get(c[0]);
                if(sources!=null&&!sources.isEmpty()){
                    LinearLayout details=col();
                    for(String source:sources)details.addView(text(source,13,SECONDARY_INK,false),lp(-1,-2,5));
                    details.setVisibility(View.GONE);
                    item.addView(details,lp(-1,-2,0));
                    tap(item,c[0]+" 抵扣券 · 查看来源",()->details.setVisibility(details.getVisibility()==View.VISIBLE?View.GONE:View.VISIBLE));
                }
                v.addView(item,lp(-1,-2,5));
            }
            if(d.voucherCards.isEmpty()&&d.granted.equals("—")){
                if(d.freeCoupon!=null)paragraph(v,d.freeCoupon,14,4);
                if(!d.invitationVouchersUnknown&&d.invitedCoupons!=null)paragraph(v,d.invitedCoupons,14,4);
            }
            if(compact)actions(v,true,"抵扣券明细","coupon-list");
            return;
        }
        couponLine(v,"可用面额",d.available,true);
        TextView conversion=text(d.rate,13,0xff536986,false);
        conversion.setLetterSpacing(.036f);v.addView(conversion,lp(-1,dp(22),compact?1:5));
        v.addView(new View(a),lp(-1,dp(compact?4:9),0));
        couponLine(v,"累计获赠",d.granted,false);couponLine(v,"已消费",d.used,false);couponLine(v,"已失效",d.expired,false);
        for(String[] c:d.coupons){
            LinearLayout item=col();item.setBackground(bg(0xfff3f7fd,12,0));
            int h=compact?21:27,pad=dp(compact?6:9);
            item.setPadding(pad,dp(compact?3:8),pad,dp(compact?3:8));
            TextView face=text(c[0],compact?12:15,SECONDARY_INK,true);
            if(compact){face.setTextScaleX(1.045f);face.setLetterSpacing(.025f);}
            item.addView(face,lp(-1,dp(h),0));
            item.addView(text("共 "+c[1]+" 张",13,SECONDARY_INK,false),lp(-1,dp(h),0));
            LinearLayout counts=line();
            for(int i=0;i<3;i++){
                TextView value=text(new String[]{"可用 ","已用 ","已过期 "}[i]+c[i+2],13,0xff435c79,false);
                value.setGravity(Gravity.CENTER_VERTICAL|(i==0?Gravity.START:i==1?Gravity.CENTER_HORIZONTAL:Gravity.END));
                counts.addView(value,weight(dp(h)));
            }
            if(!compact)item.setMinimumHeight(dp(98));item.addView(counts);tap(item,c[0],()->show(c[5]));v.addView(item,lp(-1,-2,compact?3:10));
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
            rule(v);amountExample(v,d.example,6);
            copyBlock(v,text("到期或第 5 笔成功抵扣后，剩余券额失效。",16,INK,false),25,7);
            v.setPadding(dp(17),dp(17),dp(17),dp(29));
        }else{
            String[] c=d.coupons[1];ledger(v,"每张面额",c[0],"总张数",c[1]+" 张","适用币种","人民币、USDT（等值抵扣）","可用",c[2]+" 张","已用",c[3]+" 张","已过期",c[4]+" 张","可用面额",d.hundredTotal);
            TextView note=text("人民币与 USDT 共用额度。第三方费用不抵扣。",13,COUPON_RULE_INK,false);
            lineHeight(note,13*1.55f);v.addView(note,lp(-1,-2,4));
            v.setPadding(dp(17),dp(17),dp(17),dp(24));
        }
    }
    private static int choiceInset(boolean small){return small?8:15;}
    private TextView selector(String title,boolean small,String[] choices,java.util.function.Consumer<String> changed){
        TextView value=text(choices[0],small?13:16,INK,false);value.setBackground(bg(WHITE,12,0xffb5cdff));
        value.setPadding(dp(choiceInset(small)),0,dp(2),0);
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
    private String datePlaceholder(){
        return "zh".equals(a.getResources().getConfiguration().getLocales().get(0).getLanguage())?"年/月/日":"yyyy/mm/dd";
    }
    private android.graphics.drawable.Drawable calendarGlyph(){
        return new android.graphics.drawable.Drawable(){
            public int getIntrinsicWidth(){return dp(12);}
            public int getIntrinsicHeight(){return dp(12);}
            public void draw(android.graphics.Canvas c){
                android.graphics.Paint p=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
                float line=Math.max(1,dp(1)),half=line/2f;
                float left=getBounds().left+dp(1),top=getBounds().top;
                float right=getBounds().right-dp(1),bottom=getBounds().bottom;
                p.setColor(0xff101010);p.setStrokeWidth(line);p.setStyle(android.graphics.Paint.Style.STROKE);
                // Align the outlines to full physical pixels at odd and even densities.
                c.drawRoundRect(left+half,top+dp(2)+half,right-half,bottom-dp(1)+half,dp(1),dp(1),p);
                c.drawLine(left,top+dp(4)+half,right,top+dp(4)+half,p);
                for(float x:new float[]{left+dp(2)+half,right-dp(2)-half})
                    c.drawLine(x,top+dp(1),x,top+dp(3),p);
            }
            public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
            public void setAlpha(int alpha){}
            public void setColorFilter(android.graphics.ColorFilter filter){}
        };
    }
    private TextView dateField(String title){
        TextView v=text(datePlaceholder(),13,INK,false);v.setBackground(bg(WHITE,12,0xffb5cdff));
        v.setPadding(dp(7),0,dp(7),0);v.setCompoundDrawablesWithIntrinsicBounds(null,null,calendarGlyph(),null);
        tap(v,title,()->{
            Calendar c=Calendar.getInstance();
            new android.app.DatePickerDialog(a,(picker,y,m,d)->v.setText(String.format(Locale.ROOT,"%04d/%02d/%02d",y,m+1,d)),
                c.get(Calendar.YEAR),c.get(Calendar.MONTH),c.get(Calendar.DAY_OF_MONTH)).show();
        });return v;
    }
    private String[] movement;
    private String[] completedMovement(WalletViewData data){
        WalletPresentation.Order order=data.completedOrder;
        if(order==null)return null;
        String[] match=null;
        for(String[] row:data.movements){
            if(!order.id.equals(row[5]))continue;
            if(match!=null||!order.purpose.equals(row[4])||!order.day.equals(row[1])
                ||!order.kind.equals(row[3])||!order.posting.equals(row[8]))return null;
            match=row;
        }
        return match;
    }
    private String[] selectedMovement(WalletViewData data){
        if(movement==null)return state.offline?completedMovement(data):null;
        for(String[] row:data.movements)if(Arrays.equals(row,movement))return row;
        return null;
    }
    private void movementCard(String[] row){
        ledger(card(row[4]),"余额类型",row[0],"发生时间",row[1]+" "+row[2],"关联单号",WalletStatement.label(row),"币种",WalletStatement.currency(row),"资金变动",row[6],"交易后余额",row[7],"状态",row[8]);
    }
    private TextView movementLabel(String label){
        TextView value=text(label,13,0xff56708f,false);
        value.setTextSize(13.333f*scale());value.setLetterSpacing(.038f);return value;
    }
    private LinearLayout orderRows;
    private Runnable refreshLedger;
    private View currentQuote;
    void addOrderRow(String reference,String amount,Runnable details){
        addOrderRow(reference,amount,"待支付",details);
    }
    void addOrderRow(String reference,String amount,String stateLabel,Runnable details){
        if(orderRows==null||refreshLedger==null)return;
        LinearLayout item=line();item.addView(text(reference+" · "+stateLabel,16,INK,false),weight(-2));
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
            for(int i=0;i<4;i++){
                String raw=values[i].getText().toString();
                selection[i]=i>=2&&raw.equals(datePlaceholder())?"":raw.replace('/','-');
            }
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
            WalletViewData ledgerData=host.walletData();
            String[][] rows=ledgerData.movements;
            String[] completed=completedMovement(ledgerData);
            for(int i=rows.length-1;i>=0;i--){
                String[] row=rows[i];
                if(!all&&!scope.equals(row[0]))continue;
                if(!"全部".equals(selection[0])&&!selection[0].equals(WalletStatement.currency(row)))continue;
                if(!"全部".equals(selection[1])&&!selection[1].equals(row[3]))continue;
                if(selection[2].length()==10&&row[1].compareTo(selection[2])<0||selection[3].length()==10&&row[1].compareTo(selection[3])>0)continue;
                LinearLayout line=line(),left=col();line.setPadding(dp(2),0,dp(2),0);
                left.addView(text(row[4],16,INK,false),lp(-1,dp(24),0));left.addView(movementLabel(row[1]+" "+row[2]+" · "+row[8]),lp(-1,dp(24),0));
                left.addView(movementLabel(WalletStatement.label(row)),lp(-1,dp(24),0));
                line.addView(left,weight(-2));line.addView(movementLabel(row[6]));
                tap(line,row[4]+" "+WalletStatement.label(row),()->{movement=row.clone();show(row==completed?"completed-order":"fund-movement");});
                list.addView(line,lp(-1,dp(92),0));list.addView(divider(),lp(-1,dp(1),0));
            }
            if(!state.offline&&!ledgerData.statementLoaded){
                TextView retry=button("暂时无法读取钱包流水，请稍后重试。",false,()->host.wallet());
                list.addView(retry,lp(-1,-2,6));
            }else if(list.getChildCount()==0){TextView t=text("暂无符合条件的记录",16,INK,false);t.setGravity(Gravity.CENTER);list.addView(t,lp(-1,dp(70),0));}
        };
        LinearLayout controls=line();controls.setGravity(Gravity.END);
        TextView apply=button("查询",true,reload),clear=button("清除",false,()->{
            for(int i=0;i<4;i++)values[i].setText(i<2?"全部":datePlaceholder());reload.run();
        });
        for(TextView t:new TextView[]{apply,clear}){
            t.setTextSize(13*scale());t.setMinHeight(0);t.setPadding(0,0,0,0);LinearLayout.LayoutParams p=lp(dp(48),dp(34),0);
            p.leftMargin=dp(8);controls.addView(t,p);
        }
        if(all){orderRows=list;refreshLedger=reload;}
        filters.addView(controls,lp(-1,-2,8));reload.run();
    }
    private void fieldView(LinearLayout target,String title,View child){
        int gap=target.getChildCount()==0?8:12;
        if(("trade".equals(page)&&(target.getChildCount()==4||target.getChildCount()==8))
            ||("change-password".equals(page)&&target.getChildCount()==2))gap=11;
        target.addView(text(title,16,INK,false),lp(-1,dp(25),gap));
        target.addView(child,lp(-1,dp(child instanceof EditText?47:46),5));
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
        presentPayment(sheet,requestQuote,null,null);
    }
    void presentPayment(WalletPresentation.Sheet sheet,java.util.function.Consumer<String> requestQuote,Runnable confirm,Runnable read){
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
        if(!sheet.options.isEmpty())body.addView(grid,lp(-1,-2,14));
        TextView status=paragraphView(body,sheet.notice,14,2);status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        if(read!=null){
            body.addView(button("查询付款结果",false,()->{
                if(overlay==d&&d.isShowing()&&!host.frozen()){d.dismiss();read.run();}
            }),lp(-1,dp(43),10));
            if(confirm==null){centeredPanel(d,body,336);return;}
        }
        TextView pay=button(confirm==null?"确认支付":"确认储值支付 "+sheet.amount,confirm!=null,()->{
            if(confirm!=null&&overlay==d&&d.isShowing()&&!host.frozen()){d.dismiss();confirm.run();}
        });pay.setEnabled(confirm!=null);pay.setTextSize(14*scale());pay.setMinHeight(0);
        body.addView(pay,lp(-2,dp(43),13));centeredPanel(d,body,336);
    }
    private void packForm(WalletViewData data){
        LinearLayout info=card("服务包");
        if(state.examples==null&&!"—".equals(data.pack[0]))ledger(info,"服务包余额",data.pack[0]);
        if(state.examples!=null||data.packUnitFen>0){
            String price=state.examples==null?data.unitPrice.replace(" ≈ "," · 参考价 ≈ "):data.unitPrice;
            ledger(info,"每份实付",price,"每份到账",data.unitCredit,"累计限购",data.limit);
        }
        LinearLayout form=card(null);
        EditText amount=input("",false);amount.setInputType(InputType.TYPE_CLASS_NUMBER);amount.setText(state.examples==null?data.packCount:"1");
        fieldView(form,"购买份数",amount);
        WalletPresentation.Examples sample=state.examples;
        TextView total=text("",16,INK,false);
        TextView currency=sample==null?text("人民币（储值余额）",16,INK,false):selector("币种",false,new String[]{"人民币","USDT"},v->{
            int count=WalletPresentation.quantity(amount.getText().toString());
            if(sample!=null)total.setText(count==0?"":packageTotal(sample,count,"USDT".equals(v)));
        });
        total.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        fieldView(form,"币种",currency);form.addView(total,lp(-1,-2,12));
        if(sample==null){
            info.addView(button("重新读取报价",false,()->host.form("refresh-pack-offer")),lp(-2,dp(43),8));
        }
        TextView submit=button("核对订单",true,()->{
            int count=WalletPresentation.quantity(amount.getText().toString());
            if(count==0){amount.requestFocus();return;}
            if(sample==null){
                if(data.canReviewPack(count))host.form("service-pack:"+count);
                return;
            }
            WalletPresentation.Sheet dialog=new WalletPresentation.Sheet("购买服务包 · "+count+" 份",sample.price(count,"USDT".contentEquals(currency.getText())),"暂未取得钱包核价及可用余额。");
            dialog.options.put("none","不使用优惠");dialog.options.put("coupon","抵扣券");
            presentPayment(dialog,null);
        });
        walletPrimaryStyle(submit);
        form.addView(submit,lp(-2,dp(45),12));
        Runnable update=()->{
            int count=WalletPresentation.quantity(amount.getText().toString());
            if(sample==null)data.packCount=amount.getText().toString();
            if(sample!=null)total.setText(count==0?"":packageTotal(sample,count,"USDT".contentEquals(currency.getText())));
            else if(data.packIssue!=null)total.setText(data.packIssue);
            else if(data.packUnitFen<=0)total.setText("报价待核，暂不能核对订单。");
            else if(data.availablePacks==0)total.setText("当前暂无可购份数");
            else if(count==0)total.setText("请输入 1 至 100 份");
            else if(count>data.availablePacks)total.setText("最多可购 "+data.availablePacks+" 份");
            else {
                java.math.BigDecimal due=java.math.BigDecimal.valueOf(data.packUnitFen,2)
                    .multiply(java.math.BigDecimal.valueOf(count));
                String equivalent=due.divide(new java.math.BigDecimal("6.75"),2,
                    java.math.RoundingMode.HALF_UP).toPlainString();
                total.setText("应付 ¥"+due.toPlainString()+" · 参考价 ≈ "+equivalent+" USDT");
            }
            boolean enabled=sample!=null?count>0:data.canReviewPack(count);
            submit.setContentDescription(enabled?submit.getText():submit.getText()+"，"+total.getText());
            submit.setEnabled(enabled);
            submit.setClickable(enabled);
            submit.setBackground(bg(enabled?0xff175bbf:0xffe7edf5,10,0));
            submit.setTextColor(enabled?WHITE:0xff596d86);
            submit.setPadding(dp(14),0,dp(14),0);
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
        TextView chain=selector("选择链",false,sample==null?new String[]{"BSC（BEP20）","TRON（TRC20）"}:new String[]{"BSC","TRON"},v->{});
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
            bank.addView(binding,lp(-1,dp(24),12));bank.addView(bind,lp(-2,dp(45),12));
            form.addView(bank);form.addView(available,lp(-1,dp(25),0));
        }
        fieldView(form,deposit?"充值金额":"提现金额",amount);
        TextView rules=text("",16,INK,false);rules.setLetterSpacing(.021f);rules.setPadding(0,dp(4),0,0);lineHeight(rules,25);rules.setBreakStrategy(android.text.Layout.BREAK_STRATEGY_SIMPLE);
        TextView[] estimates=new TextView[4];
        if(!deposit){
            form.addView(rules,lp(-1,-2,12));
            for(int i=0;i<4;i++){
                estimates[i]=text("",16,INK,false);
                LinearLayout.LayoutParams row=lp(-1,dp(24),13);
                row.topMargin=dp(12.65f);
                form.addView(estimates[i],row);
            }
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
        walletPrimaryStyle(submit);
        form.addView(submit,lp(-2,dp(45),deposit?11:14));
        if(sample==null&&deposit)paragraph(form,"暂未取得微信或 USDT 收款订单，请勿转账。",14,12);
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
                String rulesCopy=sample==null?"":sample.rules(token);
                if(!token)rulesCopy=rulesCopy.replace("合计最多 ¥","合计最多\n¥").replace("费率最高 6‰。","费率最高\n6‰。");
                rules.setText(rulesCopy);
                rules.setLetterSpacing(.021f);
                rules.setGravity(Gravity.TOP);
                rules.setMinHeight(token?0:dp(73));
                rules.setVisibility(sample==null?View.GONE:View.VISIBLE);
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
            main.setGravity(Gravity.CENTER);
            TextView noRequest=text("暂无提现申请",16,0xff536986,false);
            noRequest.setGravity(Gravity.CENTER);main.addView(noRequest,lp(-1,-2,0));return;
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
        if(order==null)empty("暂无待支付订单",0xff142640,15);
        else if(id.equals("cashier")){cashier(order);return;}
        else ledger(card("订单状态"),"订单编号",order.id,"业务",order.purpose,"应付金额",order.amount,
            "付款方式",order.method,"付款状态",order.status,"入账状态",order.posting);
        if(id.equals("order-detail")){group("关联流水");empty("暂无关联流水",0xff142640,15);}
        else if(id.equals("cashier"))actions(main,false,"返回钱包","wallet");
        else actions(main,false,"订单与流水","orders");
    }
    private void walletView(String id){
        if(id.equals("cashier")&&!state.offline){host.form("cashier");if(main.getChildCount()>0)return;}
        WalletViewData d=host.walletData();
        switch(id){
        case "wallet":
            main.setClipToPadding(false);
            balanceCard("储值余额",d.stored,"充值","deposit","提现","withdraw","储值明细","balance");
            balanceCard("收入余额",d.income,"提现","withdraw-income","收入明细","income-detail");
            couponSummary(true);
            balanceCard("服务包余额",d.pack,"选购服务包","packages","服务包明细","package-balance");
            group("订单与流水");rowsFor("全部");break;
        case "coupon-list":couponSummary(false);break;
        case "coupon":case "coupon-hundred":couponInfo("coupon".equals(id));break;
        case "orders":rowsFor("全部");break;
        case "balance":rowsFor("储值余额");break;
        case "income-detail":LinearLayout income=card("收入余额");balanceDetail(income,d.income);income.setPadding(dp(16),dp(16),dp(16),dp(30));rowsFor("收入余额");break;
        case "package-balance":balanceDetail(main,d.pack);actions(main,false,"选购服务包","packages");rowsFor("服务包");break;
        case "completed-order":
            String[] linked=completedMovement(d);
            if(linked==null||(movement!=null&&!Arrays.equals(movement,linked))){empty("暂无记录");break;}
            WalletPresentation.Order order=d.completedOrder;
            ledger(card(order.purpose),"订单编号",order.id,"金额",order.amount,"支付方式",order.method,"付款状态",order.status,"入账状态",order.posting);
            group("关联流水");movementCard(linked);break;
        case "fund-movement":
            String[] selected=selectedMovement(d);
            if(selected==null)empty("暂无记录");else movementCard(selected);
            break;
        case "withdraw-status":case "withdraw-confirm":withdrawal(id.equals("withdraw-status"));break;
        case "cashier":case "order-detail":case "payment-result":paymentPage(id);break;
        case "packages":packForm(d);break;
        case "deposit":case "withdraw":case "withdraw-income":walletForm(id,d);break;
        }
    }
    private static final List<String> shareKeys=Arrays.asList("share","newcomer","benefits","invite","share-records","bug-reward");
    private void sharing(String id){
        String[] names={"推荐收益","新人权益","生态权益值","邀请好友","明细","找问题，领奖励"};
        main.setPadding(dp(20),0,dp(20),dp(40));
        LinearLayout tabs=col();
        // Keep the original inset opaque while the tabs are pinned.
        tabs.setPadding(0,dp(16),0,0);
        tabs.setBackgroundColor(WHITE);
        // Keep sticky tabs above scrolling content without a platform drop shadow.
        tabs.setOutlineProvider(null);
        tabs.setTranslationZ(dp(2));
        main.addView(tabs,lp(-1,-2,0));
        scroll.setOnScrollChangeListener((v,x,y,oldX,oldY)->tabs.setTranslationY(y));
        for(int row=0;row<2;row++){
            LinearLayout band=line();
            for(int col=0;col<3;col++){
                int idx=row*3+col;String key=shareKeys.get(idx);boolean selected=key.equals(id);
                LinearLayout view=col();
                TextView t=text(names[idx],14,selected?0xff155bbc:0xff435877,selected);t.setGravity(Gravity.CENTER);
                view.addView(t,lp(-1,dp(35),0));View line=divider();line.setBackgroundColor(selected?0xff155bbc:Color.TRANSPARENT);
                view.addView(line,lp(-1,dp(3),0));
                view.setSelected(selected);
                view.setTag("share-tab-"+key);
                tap(view,names[idx],()->{
                    if(host.frozen())return;
                    if(key.equals(page)){
                        scroll.scrollTo(0,0);
                        return;
                    }
                    boolean keyboardFocus=view.isFocused();
                    show(key);
                    if(keyboardFocus&&key.equals(page)){
                        View active=main.findViewWithTag("share-tab-"+key);
                        if(active!=null)active.requestFocus();
                    }
                });
                LinearLayout.LayoutParams tabSpace=weight(dp(38));if(col!=0)tabSpace.leftMargin=dp(2);band.addView(view,tabSpace);
            }
            tabs.addView(band,lp(-1,-2,row==0?0:2));
        }
        View tabRule=divider();
        tabRule.setBackgroundColor(0xffdbe6f4);
        tabs.addView(tabRule,lp(-1,dp(1),0));
        if(id.equals("bug-reward")){
            main.addView(new View(a),lp(-1,dp(12),0));reward();group("处理进度");
            rewardProgress=col();main.addView(rewardProgress);showProgress(rewardProgress,false);return;
        }
        WalletViewData d=host.walletData();
        if(id.equals("share")){
            String[] info=state.referralCopy;
            LinearLayout v=card(info==null?"推荐收益":info[0]);
            if(info!=null){
                shareCopy(v,info[1],9);shareCopy(v,info[2],12);
                v.setPadding(dp(17),dp(17),dp(17),dp(30));
            }
            String[] net=state.netAmounts;
            if(net!=null)ledger(card("累计净返佣"),"已入账",net[0],"退款冲回",net[1],"累计净返佣",net[2]);
            else empty("暂无记录");
        }else if(id.equals("newcomer")){
            if(state.membership!=null){
                LinearLayout m=card(state.membership);shareCopy(m,state.trialDescription,9);m.setMinimumHeight(dp(104));
            }
            if(d.coupons.length>0){
                String label="新人券 · ",amount=d.coupons[0][0];
                LinearLayout v=card(label+amount);
                TextView title=(TextView)v.getChildAt(0);
                android.text.SpannableString value=new android.text.SpannableString(title.getText());
                value.setSpan(new android.text.style.ScaleXSpan(1.10f),label.length(),value.length(),33);
                title.setText(value);
                title.setLayoutParams(lp(-1,-2,0));
                title.setMinHeight(dp(26));
                rule(v);
                shareCopy(v,"注册后 90 天内最多抵扣 5 笔订单。到期或第 5 笔成功抵扣后，剩余券额失效。",6);
                amountExample(v,d.example,12);
                v.setPadding(dp(17),dp(17),dp(17),dp(24));
            }else if(d.freeCoupon!=null)paragraph(card("新人礼抵扣券"),d.freeCoupon,15,8);
            else if(state.membership==null)empty("暂无记录");
        }else if(id.equals("invite")){
            LinearLayout v=card("邀请链接");copyBlock(v,text("暂无可用邀请链接",14,INK,false),23,9);
            TextView copy=button("复制邀请链接",false,()->{});copy.setEnabled(false);v.addView(copy,lp(-2,dp(45),12));
            main.addView(new View(a),lp(-1,dp(1),0));
            group("邀请好友明细");
            for(String[] entry:state.invites)ledger(card(entry[0]),Arrays.copyOfRange(entry,1,entry.length));
            if(state.invites.isEmpty())empty("暂无记录");
        }else{
            if(id.equals("benefits")){
                LinearLayout v=card(state.ecv==null?"当前权益值":"当前权益值 · "+state.ecv);shareCopy(v,"生态权益值用于记录你在平台的贡献，与钱包余额、推荐佣金和服务额度分别记账。",9);
                shareCopy(v,"注册、推荐、合格消费及服务包赠点分别记录。预充值和未消费的余额不计入合格消费。",12);
                v.setPadding(dp(17),dp(17),dp(17),dp(30));group("权益值记录");
            }else{
                main.addView(new View(a),lp(-1,dp(1),0));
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
    private void catalogLine(LinearLayout v,String wording,int gap){
        TextView line=text(wording,16,INK,false);
        line.setLetterSpacing(.014f);
        copyBlock(v,line,25,gap);
    }
    private void catalogView(boolean detail){
        org.json.JSONArray source=host.catalogData();
        boolean loading=source==null;
        org.json.JSONArray items=loading?new org.json.JSONArray():source;
        if(detail){
            if(item>=items.length()){empty("暂无符合条件的记录。");return;}
            org.json.JSONObject entry=items.optJSONObject(item);LinearLayout v=card(entry.optString("name"));
            catalogLine(v,entry.optString("price"),9);
            org.json.JSONArray details=entry.optJSONArray("details");
            for(int j=0;j<details.length();j++){
                catalogLine(v,details.optString(j),12);
            }
            v.setPadding(dp(17),dp(17),dp(17),dp(28));return;
        }
        LinkedHashSet<String> choices=new LinkedHashSet<>();choices.add("全部分类");
        for(int i=0;i<items.length();i++){
            String kind=items.optJSONObject(i).optString("category");
            if(!kind.isEmpty())choices.add(kind);
        }
        if(!choices.contains(category))category="全部分类";
        TextView c=selector("分类",false,choices.toArray(new String[0]),v->{category=v;show(page);});c.setText(category);c.setPadding(dp(15),0,dp(2),0);
        fieldView(main,"分类",c);
        EditText search=input("",false);search.setText(query);fieldView(main,"搜索",search);
        TextView quote=button("核对订单",true,()->host.form("quote-selection"));
        Runnable refresh=()->{
            if(main.getChildCount()>5)main.removeViews(5,main.getChildCount()-5);
            for(int i=0;i<items.length();i++){
                final int position=i;org.json.JSONObject obj=items.optJSONObject(i);
                if(!category.equals("全部分类")&&!category.equals(obj.optString("category")))continue;
                if(!(obj.optString("name")+" "+obj.optString("description")).toLowerCase(Locale.ROOT).contains(query.toLowerCase(Locale.ROOT)))continue;
                LinearLayout v=card(obj.optString("name"));
                String sku=obj.optString("key");
                if(sku.isEmpty())catalogLine(v,obj.optString("price"),12);
                else{
                    // A selectable price exists only on a verified live quote row.
                    CheckBox price=checkOption(obj.optString("price"),host.selectedOffer(sku),selected->{
                        host.selectOffer(sku,selected);
                        quote.setVisibility(host.hasSelection()?View.VISIBLE:View.GONE);
                    });
                    v.addView(price,lp(-1,-2,12));
                }
                TextView b=text("使用与费用",16,SECONDARY_INK,false);b.setPaintFlags(b.getPaintFlags()|android.graphics.Paint.UNDERLINE_TEXT_FLAG);
                tap(b,"使用与费用",()->{item=position;show("saas-detail");});v.addView(b,lp(-1,dp(25),12));
            }
            if(!loading&&main.getChildCount()==5)empty("暂无符合条件的记录。");
            if(!state.offline){
                quote.setVisibility(host.hasSelection()?View.VISIBLE:View.GONE);
                main.addView(quote,lp(-2,-2,12));
            }
        };
        main.addView(button("更新目录",false,()->{
            if(state.offline)refresh.run();else host.form("catalog");
        }),lp(-2,dp(45),11));refresh.run();
        search.addTextChangedListener(watch(v->{query=v;refresh.run();}));
        if(loading&&!state.offline)host.form("catalog");
    }
    private boolean taskTab;
    private String marketQuery="";
    private final Set<List<String>> contacts=new LinkedHashSet<>();
    private final Map<List<String>,List<String>> offerMessages=new LinkedHashMap<>();
    private String contactLabel(String value){
        String name=value.trim();
        int at=name.indexOf('@');
        if(at<0)return name.isEmpty()?"联系人":name;
        return name.substring(0,Math.min(1,at))+"***"+name.substring(at);
    }
    private List<String> current=Collections.emptyList();
    private void post(boolean task){
        LinearLayout body=col();
        EditText subject=input("",false),model=input("",false);
        fieldView(body,task?"任务名称":"厂商",subject);
        if(!task)fieldView(body,"模型型号",model);
        EditText cost=input("",false);cost.setInputType(InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL);
        fieldView(body,task?"预算":"报价",cost);
        body.addView(button("确认",true,()->{
            if(!state.offline)return;
            String name=subject.getText().toString().trim(),spec=model.getText().toString().trim();
            if(name.isEmpty()){subject.requestFocus();return;}
            if(!task&&spec.isEmpty()){model.requestFocus();return;}
            String amount=cost.getText().toString().trim();
            if(!amount.matches("[0-9]+([.][0-9]{1,2})?")||new java.math.BigDecimal(amount).signum()<=0){
                cost.requestFocus();return;
            }
            if(task)state.tasks.add(0,new String[]{name,"¥"+amount,"我"});
            else state.tokens.add(0,new String[]{name,spec,"¥"+amount,"我"});
            marketQuery="";taskTab=task;overlay.dismiss();show("collab");
        }),lp(-2,dp(45),12));dialog(task?"发布任务":"发布 Token",body);
    }
    private void collaborate(){
        String[] labels=taskTab?new String[]{"任务名称","预算","发布者"}:new String[]{"厂商","模型型号","报价","报价方"};
        List<String[]> offers=taskTab?state.tasks:state.tokens;
        for(int i=0;i<2;i++){
            LinearLayout r=line();
            for(int j=0;j<2;j++){
                boolean task=j==1,adding=i==1;
                TextView t=button(adding?task?"＋ 发布任务":"＋ 发布 Token":task?"找任务":"找 Token",!adding&&task==taskTab,()->{
                    if(adding)post(task);else{marketQuery="";taskTab=task;show("collab");}
                });
                modeButton(t,!adding&&task==taskTab,16);
                LinearLayout.LayoutParams p=weight(dp(45));if(j>0)p.leftMargin=dp(8);r.addView(t,p);
            }
            main.addView(r,lp(-1,-2,i==0?0:8));
        }
        EditText search=input(taskTab?"按任务名称搜索":"按厂商或模型型号搜索",false);
        search.setText(marketQuery);
        main.addView(search,lp(-1,dp(46),12));
        Runnable refresh=()->{
            if(main.getChildCount()>3)main.removeViews(3,main.getChildCount()-3);
            String filter=marketQuery.trim().toLowerCase(Locale.ROOT);
            for(String[] row:offers){
                if(!(row[0]+(taskTab?"":" "+row[1])).toLowerCase(Locale.ROOT).contains(filter))continue;
                String[] parts=new String[row.length*2];
                for(int j=0;j<row.length;j++){parts[j*2]=labels[j];parts[j*2+1]=j==row.length-1?contactLabel(row[j]):row[j];}
                LinearLayout v=card(null);ledger(v,parts);
                if(!"我".equals(row[row.length-1]))v.addView(button("联系",false,()->{current=Arrays.asList(row);contacts.add(current);show("contact-chat");}),lp(-1,dp(45),0));
            }
            if(main.getChildCount()==3)empty("暂无符合条件的记录。");
            group("联系记录");if(contacts.isEmpty())empty("暂无联系记录");
            for(List<String> c:contacts){
                List<String> labelsForRow=new ArrayList<>(c);
                labelsForRow.set(c.size()-1,contactLabel(c.get(c.size()-1)));
                row(android.text.TextUtils.join(" · ",labelsForRow),"",()->{current=c;show("contact-chat");});
            }
        };
        search.addTextChangedListener(watch(value->{marketQuery=value;refresh.run();}));refresh.run();
    }
    private void direct(){
        String name=contactLabel(current.get(current.size()-1));heading.setText(name);
        LinearLayout context=line();
        TextView summary=text(android.text.TextUtils.join(" · ",current.subList(0,current.size()-1)),14,INK,false);
        summary.setLetterSpacing(.04f);context.addView(summary,weight(-2));
        TextView b=button("发起交易",true,()->show("trade"));b.setBackground(bg(0xff155bbc,10,0));
        b.setTextSize(14*scale());context.addView(b,lp(-2,dp(43),0));
        main.addView(context);
        List<String> thread=offerMessages.computeIfAbsent(current,k->new ArrayList<>());
        for(String msg:thread)outgoing(msg);
        LinearLayout bar=line();bar.setBackground(bg(WHITE,22,0xffdce4f1));cardShadow(bar,22,14,3,0x0f1a426d);bar.setPadding(dp(10),0,dp(17),0);
        EditText e=input("给"+name+"发消息",true);e.setBackground(null);e.setGravity(Gravity.CENTER_VERTICAL);
        bar.addView(e,weight(dp(46)));TextView send=icon(0xf139,30,WHITE);send.setBackgroundColor(BLUE);
        tap(send,"发送",()->{
            if(e.getText().toString().trim().isEmpty())return;
            if(!state.offline)return;
            String msg=e.getText().toString();thread.add(msg);outgoing(msg);e.setText("");
            e.requestFocus();scroll.post(()->scroll.scrollTo(0,Math.max(0,main.getHeight()-scroll.getHeight())));
        });bar.addView(send,lp(dp(30),dp(30),0));
        LinearLayout.LayoutParams p=lp(-1,dp(62),0);p.leftMargin=p.rightMargin=p.bottomMargin=dp(20);root.addView(bar,p);
    }
    private void business(String id){
        switch(id){
        case "operations":{
            group("业务概览");String[] info=state.summary;
            row("任务概况",info==null?"":info[0],()->show("tasks"));row("订单动态",info==null?"":info[1],()->show("orders"));
            LinearLayout v=card("经营分析");
            ((LinearLayout.LayoutParams)v.getLayoutParams()).topMargin=dp(20);
            paragraph(v,info==null?"暂无记录":info[2],16,9);
            v.setMinimumHeight(dp(156));main.addView(input("想了解哪项经营情况？",true),lp(-1,dp(72),10));
            TextView status=text("",16,INK,false);
            main.addView(button("发送",true,()->{if(state.offline)status.setText(state.analysisNotice);}),lp(-2,dp(45),6));
            main.addView(status);break;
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
    private static final String[] ORBIT_DESTINATIONS={"玄钧自营","客户生态","产品体系","共建共享","技术底座"};
    private Runnable closeOrbit;
    private View orbitSymbol(int index){
        return new View(a){
            final android.graphics.Paint p=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            private void path(android.graphics.Canvas c,float... xy){
                android.graphics.Path track=new android.graphics.Path();
                track.moveTo(xy[0],xy[1]);
                for(int i=2;i<xy.length;i+=2)track.lineTo(xy[i],xy[i+1]);
                c.drawPath(track,p);
            }
            @Override protected void onDraw(android.graphics.Canvas c){
                c.save();c.scale(getWidth()/19f,getHeight()/19f);
                p.setStyle(android.graphics.Paint.Style.STROKE);p.setStrokeWidth(1.3f);
                p.setStrokeJoin(android.graphics.Paint.Join.ROUND);
                p.setColor(0xff76b4f6);
                switch(index){
                    case 0:path(c,2,2,2,16,17,16);path(c,5,12,9,8,12,10,17,4);path(c,13,4,17,4,17,8);break;
                    case 1:c.drawCircle(7,5,3,p);path(c,1,17,1,14,3,11,11,11,13,14,13,17);
                        c.drawArc(9,2,15,8,-70,140,false,p);path(c,14,11,17,13,17,17);break;
                    case 2:for(int y:new int[]{2,11})for(int x:new int[]{2,11})c.drawRect(x,y,x+6,y+6,p);break;
                    case 3:path(c,2,5,9.5f,1,17,5,17,14,9.5f,18,2,14,2,5,9.5f,9,17,5);
                        path(c,9.5f,9,9.5f,18);break;
                    default:path(c,1,5,9.5f,1,18,5,9.5f,9,1,5);
                        path(c,1,9,9.5f,13,18,9);path(c,1,13,9.5f,17,18,13);break;
                }
                c.restore();
            }
        };
    }
    private void orbitInfo(FrameLayout viewport,OrbitPanel chart,int index){
        if(closeOrbit!=null)return;
        FrameLayout dim=new FrameLayout(a);dim.setBackgroundColor(0xaf010716);dim.setClickable(true);
        LinearLayout panel=col();panel.setBackground(bg(0xff0b192d,17,0xff304e72));
        panel.setPadding(dp(25),dp(37),dp(25),dp(25));
        LinearLayout top=line();
        TextView title=text(ORBIT_DESTINATIONS[index],22,0xffeef7ff,true);
        title.setPadding(0,dp(5),0,0);
        top.addView(title,weight(dp(34)));
        TextView exit=text("×",13,0xffd2e5fc,false);exit.setGravity(Gravity.CENTER);
        exit.setBackground(bg(0xff0b192d,8,0xff2a4361));top.addView(exit,lp(dp(36),dp(33),0));
        panel.addView(top);
        panel.addView(text("暂无可核实的数据",14,0xffb3c6df,false),lp(-1,dp(22),22));
        if(index==4)panel.addView(text("地图 · Natural Earth / World Atlas",13,0xff9db5ce,false),lp(-1,dp(20),8));
        panel.setMinimumHeight(dp(index==4?179:159));
        FrameLayout.LayoutParams size=new FrameLayout.LayoutParams(-1,-2,Gravity.CENTER);
        size.leftMargin=size.rightMargin=dp(17);dim.addView(panel,size);
        viewport.addView(dim,new FrameLayout.LayoutParams(-1,-1));
        chart.detailVisible(true);scroll.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
        if(android.os.Build.VERSION.SDK_INT>=31){
            scroll.setRenderEffect(android.graphics.RenderEffect.createBlurEffect(dp(6),dp(6),android.graphics.Shader.TileMode.CLAMP));
        }
        closeOrbit=()->{
            if(android.os.Build.VERSION.SDK_INT>=31)scroll.setRenderEffect(null);
            viewport.removeView(dim);scroll.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_AUTO);
            chart.detailVisible(false);closeOrbit=null;
        };
        tap(exit,"关闭",closeOrbit);
    }
    private void orbit(boolean overview){
        heading.setText(overview?"全平台总览":"");
        main.setPadding(0,0,0,0);
        main.setBackgroundColor(0xff060e1e);
        FrameLayout viewport=new FrameLayout(a);
        int original=root.indexOfChild(scroll);
        ViewGroup.LayoutParams space=scroll.getLayoutParams();
        root.removeView(scroll);viewport.addView(scroll,new FrameLayout.LayoutParams(-1,-1));
        root.addView(viewport,original,space);
        OrbitPanel chart=new OrbitPanel(a,overview,state.offline?host.reviewCharts():null);
        main.addView(chart,lp(-1,-2,0));
        LinearLayout nav=col();nav.setPadding(dp(12),0,dp(12),dp(10));
        View border=divider();border.setBackgroundColor(0xff203551);nav.addView(border,lp(-1,dp(1),0));
        for(int row=0;row<3;row++){
            LinearLayout strip=line();
            for(int column=0;column<(row==2?1:2);column++){
                int i=row*2+column;
                if(i>0&&(column==1||row==2)){
                    View edge=divider();edge.setBackgroundColor(0xff253850);strip.addView(edge,lp(dp(1),-1,0));
                }
                LinearLayout choice=line();choice.setGravity(Gravity.CENTER);
                choice.addView(orbitSymbol(i),lp(dp(19),dp(19),0));
                TextView t=text(ORBIT_DESTINATIONS[i],12,0xffc3d6ee,false);
                t.setPadding(dp(6),0,0,0);choice.addView(t);
                tap(choice,ORBIT_DESTINATIONS[i],()->orbitInfo(viewport,chart,i));
                choice.setOnHoverListener((ignored,event)->{
                    t.setTextColor(event.getActionMasked()==MotionEvent.ACTION_HOVER_EXIT?0xffc3d6ee:0xff62eec3);
                    return false;
                });
                strip.addView(choice,weight(-1));
            }
            nav.addView(strip,lp(-1,dp(42),row==0?10:0));
        }
        main.addView(nav);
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
        if(closeOrbit!=null){closeOrbit.run();return;}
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
        selectedChatProject=null;
        project=projects.isEmpty()?"":projects.get(0);
        if(active("home")||active("apps")||active("projects"))open(page);
    }
    boolean hasOpenPage(){return page!=null;}
    boolean active(String id){return id.equals(page);}
    void clear(){
        selectedChatProject=null;
        movement=null;
        transaction.order=null;transaction.withdrawal=null;transaction.bound=false;issue="";screenshotCount=0;rewardFile=null;rewardLines.clear();feedbackLines.clear();
        if(overlay!=null)overlay.dismiss();
        page=null;parent=null;project=null;drafts.clear();marketQuery="";contacts.clear();offerMessages.clear();resetInvite();conversations.clear();visits.reset();fileRequestPage=null;chosenFile=null;chatAttachment=null;
        if(root!=null)root.removeAllViews();
    }
    boolean open(String id){
        if(host.frozen())return false;
        if(!"completed-order".equals(id)&&!"fund-movement".equals(id))movement=null;
        if(closeOrbit!=null)closeOrbit.run();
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
