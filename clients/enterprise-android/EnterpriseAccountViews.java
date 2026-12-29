package com.xuanjun.enterprise;

import android.app.Activity;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.text.*;
import android.view.*;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;

/** Account controls only. Login, recovery and profile lookups belong to the host. */
abstract class EnterpriseAccountViews extends Activity {
    UiLanguage ui;
    LinearLayout panel;
    TextView status;
    boolean busy;
    int dp(int size){return Math.round(size*getResources().getDisplayMetrics().density);}
    abstract void loginBrand(EditText account,TextView title,LinearLayout banner);
    abstract void onSignIn(EditText account,EditText password);
    abstract void login();
    abstract void resetCode(EditText user,EditText code);
    abstract void resetPassword(EditText user,EditText code,EditText first,EditText repeat);
    abstract void clearAccount();
    private TextView entryLabel(int size){
        TextView label=new TextView(this);label.setTextSize(size);label.setTextColor(Color.rgb(20,49,83));
        panel.addView(label);return label;
    }
    void loginForm(){
        panel.removeAllViews();
        android.util.DisplayMetrics metrics=getResources().getDisplayMetrics();
        int inset=Math.round(metrics.widthPixels*36f/390f);
        if(getResources().getConfiguration().screenWidthDp<=360)
            inset=Math.round(metrics.widthPixels*30f/360f);
        panel.setPadding(inset,0,inset,0);
        LinearLayout banner=new LinearLayout(this);
        banner.setOrientation(LinearLayout.VERTICAL);banner.setGravity(Gravity.CENTER);
        banner.setMinimumHeight(dp(120));
        banner.setPadding(0,dp(68),0,0);
        panel.addView(banner,new LinearLayout.LayoutParams(-1,-2,.64f));
        TextView brand=new TextView(this);
        brand.setGravity(Gravity.CENTER);brand.setTextSize(22*formScale());brand.setLineSpacing(0,1);
        brand.setPadding(0,0,0,dp(3));brand.setTranslationY(-dp(3));
        brand.setTextColor(Color.rgb(16,65,120));
        banner.addView(brand);
        TextView message=status;
        TextView heading=entryLabel(28);heading.setTextSize(28*formScale());ui.text(heading,"企业工作台");
        heading.setTypeface(Typeface.DEFAULT,Typeface.BOLD);heading.setPadding(0,0,0,0);
        EnterprisePages.emphasis(heading);heading.setTextColor(Color.rgb(13,49,82));heading.setMinHeight(dp(42));
        heading.setGravity(Gravity.CENTER_VERTICAL);
        TextView prompt=entryLabel(16);prompt.setTextSize(16*formScale());ui.text(prompt,"使用企业账号登录");prompt.setMinHeight(dp(38));
        prompt.setPadding(0,dp(8),0,dp(9));
        EditText account=loginField("账号",false),password=loginField("密码",true);
        account.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
        ScrollView loginScroll=(ScrollView)panel.getParent();
        loginScroll.setVerticalScrollBarEnabled(false);
        loginScroll.setFillViewport(true);
        loginBrand(account,brand,banner);
        message.setMinHeight(0);message.setIncludeFontPadding(false);hideEmptyMessage(message);
        panel.addView(message,new LinearLayout.LayoutParams(-1,-2));
        Button submit=new Button(this);
        ui.text(submit,"登录");submit.setAllCaps(false);submit.setTextColor(Color.WHITE);submit.setTextSize(16*formScale());
        submit.setMinimumHeight(dp(44));submit.setMinHeight(dp(44));submit.setPadding(0,0,0,0);submit.setStateListAnimator(null);submit.setElevation(0);
        submit.setBackground(loginOutline(Color.rgb(7,77,174),0));
        submit.setTypeface(Typeface.DEFAULT,Typeface.BOLD);submit.getPaint().setFakeBoldText(true);
        LinearLayout.LayoutParams action=new LinearLayout.LayoutParams(-1,Math.max(formDp(48),Math.round(submit.getTextSize()*1.6f)));
        panel.addView(submit,action);
        submit.setOnClickListener(v->onSignIn(account,password));
        Button forgot=new Button(this, null, android.R.attr.borderlessButtonStyle);
        ui.text(forgot,"忘记密码");forgot.setTextColor(Color.rgb(7,77,174));forgot.setMinimumHeight(dp(44));forgot.setMinHeight(dp(44));
        EnterprisePages.emphasis(forgot);
        forgot.setAllCaps(false);forgot.setTextSize(14);forgot.setPadding(dp(14),0,dp(14),0);
        panel.addView(forgot,new LinearLayout.LayoutParams(-2,-2));
        panel.addView(new android.widget.Space(this),new LinearLayout.LayoutParams(-1,0,.36f));
        LinearLayout links=EnterpriseReader.links(this,ui);
        LinearLayout.LayoutParams legal=new LinearLayout.LayoutParams(-1,-2);
        // Put the clearance below the links so their full hit targets fit above the fold.
        legal.bottomMargin=formDp(36);
        panel.addView(links,legal);
        // Keep the login form at viewport height. The legal links follow in the same scroll area.
        LinearLayout loginPanel=panel;
        View.OnLayoutChangeListener resize=(v,l,t,r,b,ol,ot,or,ob)->{
            int target=b-t+legal.topMargin+legal.bottomMargin;
            if(b>t&&loginPanel.getMinimumHeight()!=target)loginPanel.setMinimumHeight(target);
        };
        if(loginScroll.getHeight()>0)loginPanel.setMinimumHeight(loginScroll.getHeight()+legal.topMargin+legal.bottomMargin);
        loginScroll.addOnLayoutChangeListener(resize);
        links.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
            public void onViewAttachedToWindow(View v){
                if(loginScroll.getHeight()>0)loginPanel.setMinimumHeight(loginScroll.getHeight()+legal.topMargin+legal.bottomMargin);
            }
            public void onViewDetachedFromWindow(View v){
                loginScroll.removeOnLayoutChangeListener(resize);loginPanel.setMinimumHeight(0);
            }
        });
        forgot.setOnClickListener(v->forgotPassword(account.getText().toString()));
    }
    private Typeface reviewIcons;
    TextView reviewIcon(String glyph,String label,int size){
        if(reviewIcons==null)reviewIcons=Typeface.createFromAsset(getAssets(),"enterprise-icons.ttf");
        TextView icon=new TextView(this);icon.setTypeface(reviewIcons);icon.setText(glyph);icon.setTextSize(size);
        icon.setGravity(Gravity.CENTER);icon.setTextColor(0xff102344);icon.setContentDescription(ui.copy(label));
        GradientDrawable background=rounded(0xfff4f8fd,0);background.setCornerRadius(dp(24));icon.setBackground(background);
        return icon;
    }
    TextView accountAction(String label,boolean primary,Runnable click){
        TextView action=new TextView(this);
        ui.text(action,label);action.setTextSize(15);action.setMinHeight(dp(44));
        action.setTextColor(primary?Color.WHITE:0xff0c294e);
        action.setGravity(Gravity.CENTER);action.setPadding(dp(11),0,dp(11),0);
        GradientDrawable bg=rounded(primary?0xff1356b5:Color.WHITE,primary?0:0xffcfdef7);
        bg.setCornerRadius(dp(8));action.setBackground(bg);
        action.setOnClickListener(v->{if(!busy)click.run();});
        return action;
    }
    private float formScale(){
        android.util.DisplayMetrics m=getResources().getDisplayMetrics();
        return Math.max(.9f,Math.min(1f,m.widthPixels/(390f*m.density)));
    }
    private int formDp(int n){return Math.round(dp(n)*formScale());}
    private LinearLayout accountScreen(String title,boolean card,Runnable back,boolean recovery){
        clearAccount();panel.removeAllViews();panel.setPadding(0,0,0,0);
        ((ScrollView)panel.getParent()).setFillViewport(true);
        FrameLayout bar=new FrameLayout(this);TextView close=reviewIcon("\uf12f","返回",22);
        close.setOnClickListener(v->{if(!busy)back.run();});
        FrameLayout.LayoutParams leading=new FrameLayout.LayoutParams(formDp(46),formDp(46),Gravity.START|Gravity.CENTER_VERTICAL);
        leading.setMarginStart(formDp(15));bar.addView(close,leading);
        if(!title.isEmpty()){
            TextView top=new TextView(this);ui.text(top,title);top.setTextSize(17);
            top.setTextSize(17*formScale());top.setPadding(formDp(24),0,0,0);
            EnterprisePages.pageHeading(top);
            bar.addView(top,new FrameLayout.LayoutParams(-2,-2,Gravity.CENTER));
        }
        panel.addView(bar,new LinearLayout.LayoutParams(-1,formDp(65)));
        View divider=new View(this);divider.setBackgroundColor(EnterprisePages.HEADER_RULE);panel.addView(divider,-1,dp(1));
        // Draw behind the card inside its existing margins. Keep the edit fields and hit areas unchanged.
        LinearLayout center=new LinearLayout(this){
            private final Paint shadow=new Paint(Paint.ANTI_ALIAS_FLAG);
            {
                if(card){
                    shadow.setColor(Color.WHITE);
                    shadow.setShadowLayer(dp(7),0,dp(2),0x08233c57);
                    setWillNotDraw(false);
                }
            }
            @Override protected void onDraw(Canvas canvas){
                super.onDraw(canvas);
                if(!card||getChildCount()==0)return;
                View content=getChildAt(0);
                canvas.drawRoundRect(content.getLeft(),content.getTop(),content.getRight(),content.getBottom(),
                    dp(16),dp(16),shadow);
            }
        };
        center.setGravity(Gravity.CENTER);
        int padding=recovery?dp(getResources().getConfiguration().screenWidthDp<=360?11:16):formDp(16);
        center.setPadding(padding,padding,padding,padding);
        panel.addView(center,new LinearLayout.LayoutParams(-1,-2,1));
        LinearLayout area=new LinearLayout(this);area.setOrientation(LinearLayout.VERTICAL);center.addView(area,-1,-2);
        if(card){
            GradientDrawable border=rounded(Color.WHITE,0xffdbe7fa);border.setCornerRadius(dp(16));
            int inside=recovery?dp(17):formDp(17);
            area.setBackground(border);area.setPadding(inside,inside,inside,inside);
        }
        return area;
    }
    private EditText accountField(LinearLayout area,String title,boolean hidden,int space){
        TextView caption=new TextView(this);caption.setTextColor(0xff0c294e);caption.setTextSize(15*formScale());
        ui.text(caption,title);caption.setPadding(0,formDp(space),0,formDp(space==0?5:6));area.addView(caption);
        EditText value=new EditText(this);value.setTextSize(16*formScale());value.setSingleLine(true);
        value.setPadding(dp(10),0,dp(10),0);value.setBackground(rounded(Color.WHITE,0xffcfdef7));
        value.setInputType(InputType.TYPE_CLASS_TEXT|(hidden?InputType.TYPE_TEXT_VARIATION_PASSWORD:InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS));
        value.setId(View.generateViewId());caption.setLabelFor(value.getId());area.addView(value,-1,formDp(46));return value;
    }
    void hideEmptyMessage(TextView message){
        message.setVisibility(View.GONE);
        message.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(Editable s){message.setVisibility(s.length()==0?View.GONE:View.VISIBLE);}
        });
    }
    private void accountSubmit(LinearLayout area,String title,Runnable submit,boolean recovery){
        hideEmptyMessage(status);
        area.addView(status);
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=formDp(10);
        TextView button=accountAction(title,true,submit);button.setMinHeight(recovery?dp(44):formDp(44));button.setTextSize(16*formScale());
        area.addView(button,p);
    }
    void forgotPassword(String email){
        LinearLayout area=accountScreen("忘记密码",true,this::login,true);
        EditText user=accountField(area,"注册邮箱",false,0);user.setText(email.trim());
        LinearLayout row=new LinearLayout(this);row.setGravity(Gravity.CENTER_VERTICAL);
        LinearLayout.LayoutParams line=new LinearLayout.LayoutParams(-1,-2);line.topMargin=formDp(10);area.addView(row,line);
        EditText code=new EditText(this);code.setSingleLine(true);code.setTextSize(16*formScale());ui.hint(code,"邮箱验证码");
        code.setInputType(InputType.TYPE_CLASS_NUMBER);code.setBackground(rounded(Color.WHITE,0xffcfdef7));
        code.setPadding(formDp(10),0,formDp(10),0);row.addView(code,new LinearLayout.LayoutParams(0,formDp(46),1));
        TextView sendCode=accountAction("发送验证码",false,()->{
            resetCode(user,code);
        });
        code.setHintTextColor(0xff858585);
        sendCode.setTextSize(14*formScale());sendCode.setMinHeight(dp(44));sendCode.setMinWidth(dp(92));LinearLayout.LayoutParams sendButton=new LinearLayout.LayoutParams(-2,-2);
        sendButton.setMarginStart(formDp(8));row.addView(sendCode,sendButton);
        EditText first=accountField(area,"新密码",true,9),repeat=accountField(area,"确认新密码",true,8);
        for(EditText field:new EditText[]{user,code,first,repeat}){
            com.xuanjun.mobile.InviteFocusRing.bind(area,field,0xff1356b5,formDp(2),formDp(2),dp(12));
            View.OnFocusChangeListener outline=field.getOnFocusChangeListener();
            field.setOnFocusChangeListener((v,focused)->{
                outline.onFocusChange(v,focused);
                if(focused)v.post(()->{
                    if(!v.isAttachedToWindow()||!v.isFocused())return;
                    int edge=formDp(5);
                    v.requestRectangleOnScreen(new android.graphics.Rect(0,-edge,v.getWidth(),v.getHeight()+edge),true);
                });
            });
        }
        accountSubmit(area,"重设密码",()->{
            resetPassword(user,code,first,repeat);
        },true);
    }
    GradientDrawable rounded(int fill,int outline){
        GradientDrawable shape=new GradientDrawable();
        shape.setColor(fill);shape.setCornerRadius(dp(12));
        if(outline!=0)shape.setStroke(dp(1),outline);
        return shape;
    }
    private GradientDrawable loginOutline(int fill,int border){
        GradientDrawable box=rounded(fill,border);box.setCornerRadius(dp(10));return box;
    }
    private EditText loginField(String title,boolean secret){
        EditText input=new EditText(this);input.setSingleLine();ui.hint(input,title);if(secret)input.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);panel.addView(input);input.setTextSize(16);input.setMinHeight(dp(48));
        input.setHintTextColor(0xff808080);input.setMinHeight(formDp(52));input.setTextSize(17*formScale());
        int border=Color.rgb(117,139,168);
        input.setPadding(dp(14),dp(8),dp(14),dp(8));
        input.setBackground(loginOutline(Color.rgb(247,250,255),border));
        input.setOnFocusChangeListener((v,focused)->input.setBackground(loginOutline(
            Color.rgb(247,250,255),focused?Color.rgb(7,77,174):border)));
        LinearLayout.LayoutParams spacing=new LinearLayout.LayoutParams(-1,-2);
        spacing.bottomMargin=formDp(12);input.setLayoutParams(spacing);
        return input;
    }
    void resetDone(){
                    LinearLayout finished=accountScreen("重设完成",false,()->forgotPassword(""),true);
                    TextView hint=new TextView(this);ui.text(hint,"密码已重设");hint.setGravity(Gravity.CENTER);
                    hint.setTextColor(0xff577295);hint.setTextSize(17*formScale());hint.setPadding(0,0,0,dp(5));finished.addView(hint);
                    accountSubmit(finished,"返回登录",this::login,true);
    }

    interface Save {void apply(EditText old,EditText fresh,EditText repeat);}
    void firstPassword(Runnable logout,Save change){
        LinearLayout area;
        EditText old,fresh,repeat;
        area=accountScreen("",true,logout,false);
            TextView title=new TextView(this);ui.text(title,"首次登录修改密码");title.setTextSize(23*formScale());
            title.setTextColor(0xff0c294e);EnterprisePages.homeWeight(title,700,.009f);title.setTranslationY(-formDp(4));area.addView(title);
            old=accountField(area,"当前密码",true,17);fresh=accountField(area,"新密码",true,10);
            repeat=accountField(area,"确认新密码",true,10);
        Runnable save=()->change.apply(old,fresh,repeat);
        accountSubmit(area,"保存并重新登录",save,false);
            LinearLayout.LayoutParams exit=new LinearLayout.LayoutParams(-2,-2);exit.topMargin=dp(19);
            TextView signOut=accountAction("退出登录",false,logout);signOut.setTextSize(16*formScale());signOut.setMinWidth(formDp(90));area.addView(signOut,exit);
    }
}
