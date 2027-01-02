package com.xuanjun.customer.review;

import android.app.Activity;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Bundle;
import android.text.InputType;
import android.view.Gravity;
import android.widget.*;
import org.json.*;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.Map;
import java.util.concurrent.Executors;
import java.util.concurrent.ExecutorService;
import javax.net.ssl.HttpsURLConnection;
import com.xuanjun.mobile.UiLanguage;

public final class NativeWorkspaceActivity extends Activity {
    private final com.xuanjun.assist.FreefallCapture.Session screenAssist = new com.xuanjun.assist.FreefallCapture.Session();
    private static final String ORIGIN="https://xuanjunai.xin";
    private static final int INK=0xff142947, BLUE=0xff0757ba, BACKGROUND=0xfff2f6fc;
    private final CookieManager cookies=new CookieManager(null,CookiePolicy.ACCEPT_ORIGINAL_SERVER);
    private final ExecutorService network=Executors.newSingleThreadExecutor();
    private LinearLayout root,content;
    private TextView feedback;
    private UiLanguage ui;
    private String proof;
    private String account;
    private WalletOrder pending;
    private final Map<Map<String,Long>,WalletOrder> orders=new java.util.LinkedHashMap<>();
    private boolean busy;
    private WorkspacePages pages;
    private WorkspaceState display;
    private JSONObject servicePackData;

    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        ui=new UiLanguage(this);
        if(getPackageName().equals("com.xuanjun.customer.review"))
            com.xuanjun.mobile.ClientUpdates.attach(this,()->busy||getCurrentFocus() instanceof EditText);
        if("com.xuanjun.customer.nativeqa".equals(getPackageName())&&getIntent().getBooleanExtra("workspace_layout",false)){
            android.content.Intent frame=new android.content.Intent();
            frame.setClassName(this,"com.xuanjun.customer.review.ReviewActivity");
            frame.putExtra("page",getIntent().getStringExtra("review_page"));
            startActivity(frame);finish();return;
        }
        login();
    }
    @Override public void onConfigurationChanged(android.content.res.Configuration config){
        super.onConfigurationChanged(config);
        ui.update(config);
    }
    @Override protected void onDestroy(){screenAssist.stop(this);network.shutdownNow();super.onDestroy();}
    private int dp(int value){return Math.round(value*getResources().getDisplayMetrics().density);}
    private LinearLayout column(){LinearLayout view=new LinearLayout(this);view.setOrientation(LinearLayout.VERTICAL);return view;}
    private GradientDrawable rounded(int color,int radius){
        GradientDrawable drawable=new GradientDrawable();drawable.setColor(color);drawable.setCornerRadius(dp(radius));return drawable;
    }
    private TextView label(String value,int size,boolean strong){
        TextView label=new TextView(this);label.setText(value);label.setTextSize(size);label.setTextColor(INK);
        if(strong)label.setTypeface(Typeface.DEFAULT,Typeface.BOLD);
        return label;
    }
    private TextView labelCopy(String key,int size,boolean strong){
        TextView label=label(key,size,strong);ui.text(label,key);return label;
    }
    private Button actionCopy(String key,boolean primary,Runnable handler){
        Button button=action(key,primary,handler);ui.text(button,key);return button;
    }
    private Button action(String value,boolean primary,Runnable handler){
        Button button=new Button(this);button.setAllCaps(false);button.setMinHeight(dp(48));
        button.setText(value);button.setTextColor(primary?Color.WHITE:BLUE);
        button.setBackground(rounded(primary?BLUE:Color.TRANSPARENT,12));
        button.setOnClickListener(v->{if(!busy)handler.run();});return button;
    }
    private void layout(){
        root=column();root.setBackgroundColor(BACKGROUND);
        root.setOnApplyWindowInsetsListener((view,insets)->{
            view.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),
                insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets;
        });
        ScrollView scroll=new ScrollView(this);scroll.setFillViewport(true);
        content=column();content.setPadding(dp(20),dp(24),dp(20),dp(20));scroll.addView(content);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        feedback=label("",14,false);feedback.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);
        feedback.setPadding(dp(20),0,dp(20),0);root.addView(feedback);
        setContentView(root);
        root.requestApplyInsets();
    }
    @Override protected void onActivityResult(int request,int result,android.content.Intent data){
        super.onActivityResult(request,result,data);
        if(request==2461){
            if(result==RESULT_OK&&pages!=null)pages.picked(data);
            return;
        }
        screenAssist.result(this,request,result,data);
    }
    private float accountScale(){
        return Math.max(.82f,Math.min(1.08f,getResources().getConfiguration().screenWidthDp/390f));
    }
    private int unit(int value){
        return Math.round(value*accountScale()*getResources().getDisplayMetrics().density);
    }
    private TextView accountText(String key,int size,boolean bold){
        TextView view=labelCopy(key,size,bold);view.setTextSize(size*accountScale());
        view.getPaint().setFakeBoldText(bold);
        if(bold)emphasize(view);
        return view;
    }
    private void emphasize(TextView v){
        v.setTypeface(Typeface.DEFAULT_BOLD);
        v.getPaint().setStyle(Paint.Style.FILL_AND_STROKE);
        v.getPaint().setStrokeWidth(v.getTextSize()*.023f);
    }
    private boolean recoveryOpen;
    private static final int AUTH_BLUE=0xff1758c1;
    private LinearLayout.LayoutParams box(int width,int height,int top){
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(width,height);
        p.topMargin=unit(top);return p;
    }
    private Button authButton(String key,boolean primary,Runnable task){
        Button b=actionCopy(key,primary,task);
        b.setStateListAnimator(null);b.setElevation(0);b.setTranslationZ(0);b.setIncludeFontPadding(false);
        b.setMinWidth(0);b.setMinimumWidth(0);b.setMinHeight(0);b.setMinimumHeight(0);
        b.setPadding(unit(8),0,unit(8),0);b.setLetterSpacing(0);b.setTextSize((primary?16:14)*accountScale());
        b.setTypeface(Typeface.DEFAULT,primary?Typeface.BOLD:Typeface.NORMAL);
        if(primary)emphasize(b);
        b.getPaint().setFakeBoldText(primary);
        b.setTextColor(primary?Color.WHITE:AUTH_BLUE);
        b.setBackground(rounded(primary?AUTH_BLUE:Color.TRANSPARENT,10));return b;
    }
    // Multiply only the artwork into its own opaque background, as in the approved CSS.
    // Compositing an Android hardware layer used to leave an opaque white rectangle.
    private final class AuthArt extends android.view.View {
        private android.graphics.Bitmap fitArt(int id,float fraction){
            android.graphics.Bitmap image=android.graphics.BitmapFactory.decodeResource(getResources(),id);
            int width=Math.max(1,Math.round(getResources().getDisplayMetrics().widthPixels*fraction));
            if(image.getWidth()<=width)return image;
            while(image.getWidth()/2>width*2){
                image=android.graphics.Bitmap.createScaledBitmap(image,image.getWidth()/2,image.getHeight()/2,true);
            }
            int height=Math.max(1,Math.round(image.getHeight()*width/(float)image.getWidth()));
            return android.graphics.Bitmap.createScaledBitmap(image,width,height,true);
        }
        private final android.graphics.Bitmap mark=fitArt(R.drawable.account_mark,.42f);
        private final android.graphics.Bitmap letter=fitArt(R.drawable.login_letter,.49f);
        private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG);
        private final android.graphics.PorterDuffXfermode multiply=new android.graphics.PorterDuffXfermode(android.graphics.PorterDuff.Mode.MULTIPLY);
        private boolean small;
        AuthArt(){super(NativeWorkspaceActivity.this);setLayerType(LAYER_TYPE_SOFTWARE,null);
            setContentDescription("玄钧AI新 "+ui.copy("连接你的未来"));}
        protected void onDraw(android.graphics.Canvas canvas){
            float w=getWidth(),h=getHeight(),d=getResources().getDisplayMetrics().density;
            float x=.10452846f,y=.9945219f,span=w*x+h*y;
            paint.setShader(new android.graphics.LinearGradient((w-span*x)/2,(h-span*y)/2,(w+span*x)/2,(h+span*y)/2,
                new int[]{0xffffffff,0xffe0eeff,0xfff3f7ff},new float[]{.12f,.66f,1f},android.graphics.Shader.TileMode.CLAMP));
            canvas.drawRect(0,0,w,h,paint);paint.setShader(null);
            float bw=Math.min(w*.42f,unit(small?112:190)),iw=Math.min(w*.49f,unit(270)),left=(w-bw-iw)/2;
            float font=small?13*d:Math.min(21*d,Math.max(16*d,w*.0465f));
            float line=font*1.55f,top=(h-bw*.5f-(small?0:unit(6))-line)*.5f;
            paint.setStyle(Paint.Style.FILL);paint.setFilterBitmap(true);paint.setColor(Color.WHITE);paint.setXfermode(multiply);
            if(Math.abs(mark.getWidth()-bw)<1)canvas.drawBitmap(mark,(int)left,Math.round(top),paint);
            else canvas.drawBitmap(mark,null,new android.graphics.RectF(left,top,left+bw,top+bw*.5f),paint);
            paint.setXfermode(null);
            float scale=Math.min(iw/letter.getWidth(),h/letter.getHeight());
            float mx=left+bw+iw/2,my=h/2+(small?0:w*.04f),dx=letter.getWidth()*scale/2,dy=letter.getHeight()*scale/2;
            if(Math.abs(letter.getWidth()-dx*2)<1)canvas.drawBitmap(letter,Math.round(mx-dx),Math.round(my-dy),paint);
            else canvas.drawBitmap(letter,null,new android.graphics.RectF(mx-dx,my-dy,mx+dx,my+dy),paint);
            paint.setTypeface(Typeface.DEFAULT_BOLD);paint.setFakeBoldText(true);
            paint.setStyle(Paint.Style.FILL_AND_STROKE);paint.setStrokeWidth(font*.034f);paint.setTextSize(font);paint.setColor(0xff112747);
            String words=ui.copy("连接你的未来");
            float tx=left+bw*.071f,space=bw*.866f;
            if(paint.measureText(words)>space)paint.setTextSize(font*space/paint.measureText(words));
            float baseline=top+bw*.5f+(small?0:unit(6))+(line-paint.ascent()-paint.descent())/2;
            if(words.equals("连接你的未来")||words.equals("連接你的未來")){
                float gap=(space-paint.measureText(words))/(words.length()-1);
                for(int i=0;i<words.length();i++){
                    canvas.drawText(words,i,i+1,tx,baseline,paint);
                    tx+=paint.measureText(words,i,i+1)+gap;
                }
            }else canvas.drawText(words,tx,baseline,paint);
        }
    }
    private void accountLayout(String title){
        layout();
        recoveryOpen=title!=null;
        root.setBackgroundColor(0xfff3f7ff);
        root.removeView(feedback);
        content.setFocusableInTouchMode(true);content.requestFocus();
        content.setPadding(0,0,0,unit(20));
        if(recoveryOpen){
            FrameLayout bar=new FrameLayout(this);bar.setBackgroundColor(Color.WHITE);
            TextView heading=accountText(title,17,true);heading.setGravity(Gravity.CENTER);heading.setTranslationY(-unit(1));
            bar.addView(heading,new FrameLayout.LayoutParams(-1,-1));
            Button back=authButton("←",false,this::onBackPressed);
            back.setTypeface(Typeface.createFromAsset(getAssets(),"review-icons.ttf"));
            back.setText("");back.setIncludeFontPadding(false);back.setPadding(0,0,0,0);
            back.setTextSize(22*accountScale());back.setTextColor(INK);back.setBackground(rounded(0xfff4f8fd,23));
            back.setContentDescription(ui.copy("返回登录"));
            FrameLayout.LayoutParams bp=new FrameLayout.LayoutParams(unit(46),unit(46),Gravity.START|Gravity.CENTER_VERTICAL);
            bp.setMarginStart(unit(15));bar.addView(back,bp);
            android.view.View border=new android.view.View(this);border.setBackgroundColor(0xffebeff5);
            bar.addView(border,new FrameLayout.LayoutParams(-1,Math.max(1,unit(1)),Gravity.BOTTOM));
            root.addView(bar,0,box(-1,unit(66),0));
        }
        AuthArt hero=new AuthArt();
        content.addView(hero,box(-1,unit(150),0));
        final boolean recovery=recoveryOpen;
        root.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            int w=v.getWidth()-v.getPaddingLeft()-v.getPaddingRight();
            int h=v.getHeight()-v.getPaddingTop()-v.getPaddingBottom();
            if(w<=0||h<=0)return;
            boolean small=recovery&&h<=dp(680)&&w<dp(720);
            int a=small?unit(84):recovery?Math.max(unit(112),Math.min(h-unit(464),Math.round((h-unit(66))*.33f))):
                    Math.max(unit(150),Math.min(dp(284),Math.round((h+dp(24))*.28f)));
            hero.small=small;
            if(hero.getLayoutParams().height!=a)hero.setLayoutParams(box(-1,a,0));
        });
    }
    private LinearLayout authCard(boolean login){
        LinearLayout card=column();
        GradientDrawable frame=rounded(Color.WHITE,login?18:16);
        if(login)frame.setColors(new int[]{0xfff7faff,Color.WHITE});
        frame.setCornerRadius(unit(login?18:16));
        frame.setStroke(unit(1),login?0xffd8e6fa:0xffe1e9f3);
        card.setBackground(frame);card.setElevation(0);
        int pad=login?23:17;
        card.setPadding(unit(pad),unit(pad),unit(pad),unit(login?27:17));
        LinearLayout.LayoutParams bounds=box(-1,-2,login?26:12);
        bounds.gravity=Gravity.CENTER_HORIZONTAL;
        bounds.leftMargin=bounds.rightMargin=unit(login?16:20);
        content.addView(card,bounds);
        // CSS shadows are drawn behind the card, without Material elevation or focus shadows.
        content.setBackground(new android.graphics.drawable.Drawable(){
            final android.graphics.Paint shadow=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            {
                shadow.setColor(Color.WHITE);
                shadow.setShadowLayer(unit(login?18:5),0,unit(login?14:2),login?0x101a4a95:0x08233c57);
            }
            public void draw(android.graphics.Canvas c){
                float radius=unit(login?18:16);
                if(card.getWidth()>0)c.drawRoundRect(card.getLeft(),card.getTop(),card.getRight(),card.getBottom(),radius,radius,shadow);
            }
            public void setAlpha(int alpha){shadow.setAlpha(alpha);}
            public void setColorFilter(android.graphics.ColorFilter f){shadow.setColorFilter(f);}
            public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
        });
        card.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->((android.view.View)v.getParent()).invalidate());
        if(!login)content.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            int width=Math.min(unit(380),v.getWidth()-unit(40));
            if(width>0&&bounds.width!=width){bounds.width=width;card.setLayoutParams(bounds);}
        });
        return card;
    }
    private void inlineNotice(LinearLayout card){
        feedback.setTextColor(0xffa51e2c);feedback.setPadding(0,0,0,0);
        feedback.setVisibility(android.view.View.GONE);
        feedback.addTextChangedListener(new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(android.text.Editable s){
                feedback.setVisibility(s.length()==0?android.view.View.GONE:android.view.View.VISIBLE);
            }
        });
        card.addView(feedback,box(-1,-2,6));
    }
    private EditText field(String hint,int type){
        EditText edit=new EditText(this);edit.setSingleLine();edit.setInputType(type);
        if(!hint.isEmpty())ui.hint(edit,hint);
        edit.setTextColor(INK);edit.setHintTextColor(0xff757575);edit.setTextSize((recoveryOpen?16:15)*accountScale());edit.setLetterSpacing(0);
        edit.setMinHeight(0);edit.setMinimumWidth(0);edit.setPadding(unit(11),0,unit(11),0);
        GradientDrawable bg=rounded(Color.WHITE,11);bg.setStroke(unit(1),0xffadc6f5);bg.setCornerRadius(unit(12));edit.setBackground(bg);
        edit.setSaveEnabled(false);return edit;
    }
    private void fieldLabel(LinearLayout parent,String title,EditText edit,int margin,boolean strong){
        TextView caption=accountText(title,strong?14:15,strong);
        edit.setId(android.view.View.generateViewId());caption.setLabelFor(edit.getId());
        caption.setIncludeFontPadding(false);caption.setGravity(Gravity.CENTER_VERTICAL);
        caption.getPaint().setFakeBoldText(strong);
        parent.addView(caption,box(-1,unit(strong?22:21),margin));
    }
    private JSONObject authenticate(String email,String password) throws Exception{
        cookies.getCookieStore().removeAll();proof=null;
        JSONObject data=http("login",new JSONObject().put("email",email).put("password",password));
        String uid=WalletOrder.id(data.opt("user_id"));proof=data.getString("csrf");account=uid;
        return data;
    }
    private void login(){
        if(pages!=null)pages.clear();
        pages=null;display=null;servicePackData=null;
        account=null;pending=null;orders.clear();screenAssist.stop(this);
        accountLayout(null);LinearLayout card=authCard(true);
        TextView heading=accountText("登录",25,true);heading.getPaint().setFakeBoldText(true);heading.setTextSize(25*accountScale());heading.setTranslationY(-unit(2));
        heading.setIncludeFontPadding(false);heading.setGravity(Gravity.CENTER_VERTICAL);
        card.addView(heading,box(-1,unit(31),6));
        TextView note=accountText("使用邮箱登录，继续你的工作。",13,false);note.setTextColor(0xff526783);
        note.setIncludeFontPadding(false);note.setGravity(Gravity.CENTER_VERTICAL);
        card.addView(note,box(-1,unit(20),9));
        EditText email=field("请输入邮箱地址",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
        EditText password=field("请输入密码，至少 8 位",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
        email.setAutofillHints(android.view.View.AUTOFILL_HINT_EMAIL_ADDRESS);
        password.setAutofillHints(android.view.View.AUTOFILL_HINT_PASSWORD);
        fieldLabel(card,"邮箱",email,23,true);card.addView(email,box(-1,unit(49),9));
        fieldLabel(card,"密码",password,17,true);
        FrameLayout secret=new FrameLayout(this);
        password.setTypeface(Typeface.DEFAULT);password.setPaddingRelative(unit(11),0,unit(46),0);
        secret.addView(password,new FrameLayout.LayoutParams(-1,-1));
        android.view.View eye=new android.view.View(this){
            final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
            protected void onDraw(android.graphics.Canvas canvas){
                float x=getWidth()/2f,y=getHeight()/2f;p.setColor(0xff587296);p.setStrokeWidth(unit(1));p.setStyle(Paint.Style.STROKE);
                android.graphics.Path shape=new android.graphics.Path();
                shape.moveTo(x-unit(10),y);shape.quadTo(x,y-unit(11),x+unit(10),y);
                shape.quadTo(x,y+unit(11),x-unit(10),y);canvas.drawPath(shape,p);
                if(isSelected())p.setStyle(Paint.Style.FILL);canvas.drawCircle(x,y,unit(3),p);
            }
        };
        eye.setContentDescription(ui.copy("显示密码"));eye.setFocusable(true);
        eye.setOnClickListener(v->{
            int pos=password.getSelectionStart();v.setSelected(!v.isSelected());
            password.setTransformationMethod(v.isSelected()?null:android.text.method.PasswordTransformationMethod.getInstance());
            if(pos>=0)password.setSelection(Math.min(pos,password.length()));
            v.setContentDescription(ui.copy(v.isSelected()?"隐藏密码":"显示密码"));v.invalidate();
        });
        secret.addView(eye,new FrameLayout.LayoutParams(unit(46),-1,Gravity.END));card.addView(secret,box(-1,unit(49),8));
        Button forgot=authButton("忘记密码？",false,()->accountForm(false,email.getText().toString().trim()));
        emphasize(forgot);forgot.setPadding(0,0,0,unit(7));
        LinearLayout.LayoutParams right=box(-2,unit(45),0);right.gravity=Gravity.END;card.addView(forgot,right);
        inlineNotice(card);
        Button login=authButton("登录",true,()->{
            String address=email.getText().toString().trim(),secretValue=password.getText().toString();
            if(address.isEmpty()||secretValue.isEmpty()){ui.text(feedback,"请输入邮箱地址和密码。");return;}
            request(()->authenticate(address,secretValue),result->{password.setText("");workspace("项目");});
        });
        login.setBackground(rounded(0xff2056db,10));card.addView(login,box(-1,unit(50),6));
        LinearLayout links=new LinearLayout(this);links.setGravity(Gravity.CENTER);
        TextView hint=accountText("还没有账号？",14,false);hint.setTextColor(0xff53647e);links.addView(hint);
        Button register=authButton("注册账号",false,()->accountForm(true,email.getText().toString().trim()));
        emphasize(register);links.addView(register,box(-2,unit(36),0));
        card.addView(links,box(-1,-2,13));
        LinearLayout legal=new LinearLayout(this);legal.setGravity(Gravity.CENTER);
        for(int i=0;i<2;i++){
            final int key=i;
            Button btn=authButton(key==0?"用户协议":"隐私政策",false,()->legalDocument(key));
            btn.setTextSize(13*accountScale());btn.setPaintFlags(btn.getPaintFlags()|Paint.UNDERLINE_TEXT_FLAG);
            legal.addView(btn,box(-2,unit(34),0));
        }
        card.addView(legal);
    }
    private void legalDocument(int index){
        try{AccountReader.present(this,index);}
        catch(java.io.IOException|org.json.JSONException e){ui.text(feedback,"暂时无法打开，请稍后重试。");}
    }
    private void accountForm(boolean register,String address){
        accountLayout(register?"注册账号":"忘记密码");
        LinearLayout card=authCard(false);
        EditText email=field("",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
        email.setAutofillHints(android.view.View.AUTOFILL_HINT_EMAIL_ADDRESS);email.setText(address);
        fieldLabel(card,register?"邮箱":"注册邮箱",email,0,false);card.addView(email,box(-1,unit(47),6));
        LinearLayout line=new LinearLayout(this);line.setGravity(Gravity.CENTER_VERTICAL);
        EditText code=field("邮箱验证码",register?InputType.TYPE_CLASS_NUMBER:
            InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        code.setContentDescription(ui.copy("邮箱验证码"));
        code.setPaddingRelative(unit(10),0,unit(10),unit(2));
        code.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(register?6:43)});
        line.addView(code,new LinearLayout.LayoutParams(0,unit(47),1));
        Button send=authButton("发送验证码",false,()->{
            String mail=email.getText().toString().trim();
            if(!android.util.Patterns.EMAIL_ADDRESS.matcher(mail).matches()){
                ui.text(feedback,"请输入有效的邮箱地址。");email.requestFocus();return;
            }
            request(()->http(register?"register":"request_reset",new JSONObject().put("email",mail)),result->{
                if(!mail.equals(email.getText().toString().trim()))return;
                ui.text((Button)line.getChildAt(1),"重新发送");code.setText("");code.requestFocus();
                ui.text(feedback,"请检查邮箱并继续。");
            });
        });
        GradientDrawable edge=rounded(Color.WHITE,10);edge.setStroke(unit(1),0xffb5cdff);send.setBackground(edge);send.setTextSize(13*accountScale());send.setTextScaleX(1.06f);
        send.setPadding(unit(11),0,unit(11),unit(3));
        LinearLayout.LayoutParams sp=box("zh".equals(getResources().getConfiguration().getLocales().get(0).getLanguage())?unit(92):-2,unit(44),0);sp.setMarginStart(unit(8));line.addView(send,sp);
        card.addView(line,box(-1,-2,10));
        int kind=InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD;
        EditText password=field("",kind),repeat=field("",kind);
        password.setAutofillHints("newPassword");
        repeat.setAutofillHints("newPassword");
        fieldLabel(card,"新密码",password,10,false);card.addView(password,box(-1,unit(47),6));
        fieldLabel(card,"确认新密码",repeat,10,false);card.addView(repeat,box(-1,unit(47),6));
        inlineNotice(card);
        email.addTextChangedListener(new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(android.text.Editable s){
                code.setText("");ui.text(send,"发送验证码");feedback.setText("");
            }
        });
        Button complete=authButton(register?"注册并登录":"重设密码",true,()->{
            String mail=email.getText().toString().trim(),token=code.getText().toString().trim();
            String secret=password.getText().toString();
            if(!android.util.Patterns.EMAIL_ADDRESS.matcher(mail).matches()){
                ui.text(feedback,"请输入有效的邮箱地址。");email.requestFocus();return;
            }
            if(!token.matches(register?"[0-9]{6}":"(?:[0-9]{6}|[A-Za-z0-9_-]{43})")){
                ui.text(feedback,"请输入邮箱验证码。");code.requestFocus();return;
            }
            int length=secret.codePointCount(0,secret.length());
            if(length<8||length>128){ui.text(feedback,"请输入 8 至 128 位密码。");password.requestFocus();return;}
            if(!secret.equals(repeat.getText().toString())){
                ui.text(feedback,"两次输入的新密码不一致。");repeat.requestFocus();return;
            }
            request(()->{
                JSONObject body=new JSONObject().put("token",token).put("password",secret);
                if(!register)return http("reset",body);
                if(!http("verify",body.put("email",mail)).optBoolean("verified"))throw new IOException();
                try{return authenticate(mail,secret);}
                catch(IOException|SecurityException failure){return new JSONObject().put("needsLogin",true);}
            },result->{
                password.setText("");repeat.setText("");code.setText("");
                if(register&&!result.optBoolean("needsLogin"))workspace("项目");
                else{login();ui.text(feedback,register?"邮箱已验证，请登录。":"密码已重置，请登录。");}
            },"请检查验证码及密码后重试。");
        });
        complete.setPadding(0,0,0,unit(2));
        card.addView(complete,box(-1,unit(44),10));
    }
    @Override public void onBackPressed(){
        if(busy)return;
        if(recoveryOpen&&pages!=null){recoveryOpen=false;pages.open("account");return;}
        if(pages!=null){pages.back();return;}
        if(recoveryOpen)login();else super.onBackPressed();
    }
    // Signed-in text only. Login and its artwork keep their own typography.
    private static final int BODY_SP=13, SECTION_SP=15, PAGE_SP=19;
    private Button workspaceAction(String value,boolean primary,Runnable handler){
        Button button=action(value,primary,handler);
        button.setTextSize(BODY_SP);
        button.setTypeface(Typeface.DEFAULT,Typeface.NORMAL);
        button.setLetterSpacing(0f);
        return button;
    }
    private Button workspaceActionCopy(String key,boolean primary,Runnable handler){
        Button button=workspaceAction(key,primary,handler);ui.text(button,key);return button;
    }
    // Shared native layout, with data owned by the signed-in Activity only.
    private final class AccountHost implements WorkspacePages.Host {
        public WalletViewData walletData(){return display.wallet;}
        public JSONArray catalogData(){return new JSONArray();}
        public boolean frozen(){return busy||account==null||pages==null;}
        public void account(String route){
            if(frozen())return;
            if("forgot".equals(route)){accountForm(false,"");return;}
            pages.open("account");
        }
        public void legal(int index){legalDocument(index);}
        public void wallet(){if(!frozen())workspace("钱包");}
        public void catalog(){if(!frozen())pages.open("catalog");}
        public void share(){if(!frozen())workspace("共建共享");}
        public void logout(){
            if(frozen())return;
            request(()->{
                try{return http("logout",new JSONObject());}
                finally{cookies.getCookieStore().removeAll();proof=null;}
            },result->login());
        }
        public void frame(String route,LinearLayout frame,LinearLayout body){
            root=frame;content=body;
            feedback=label("",BODY_SP,false);
            feedback.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);
            feedback.setPadding(dp(20),0,dp(20),0);feedback.setVisibility(android.view.View.GONE);
            feedback.addTextChangedListener(new android.text.TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(android.text.Editable v){
                    feedback.setVisibility(v.length()==0?android.view.View.GONE:android.view.View.VISIBLE);
                }
            });
            frame.addView(feedback);
        }
        public void beforeBody(String route){
            if("wallet".equals(route)&&pending!=null&&pending.current()==null)orderCard();
        }
        public void afterBody(String route){
            if(("wallet".equals(route)||"orders".equals(route))&&pending!=null&&pending.current()!=null){
                WalletOrder target=pending;
                WalletOrder.Quote quote=target.current();
                pages.addOrderRow(quote.reference,yuan(quote.due),()->showWalletSheet(target));
            }
            if("package-balance".equals(route)&&servicePackData!=null)servicePacks(servicePackData);
        }
        public void form(String action){
            if(frozen())return;
            switch(action){
                case "service-pack":prepare(WalletOrder.pack(account));break;

                case "catalog":loadOffers();break;
                case "cashier":
                    if(pending!=null)orderCard();
                    else content.addView(labelCopy("暂无待支付订单",BODY_SP,false));
                    break;
            }
        }
    }
    private void workspace(String tab){
        if(account==null||proof==null){login();return;}
        recoveryOpen=false;
        if(pages==null){
            display=new WorkspaceState();
            try{display.release="Android "+getPackageManager().getPackageInfo(getPackageName(),0).versionName;}
            catch(android.content.pm.PackageManager.NameNotFoundException missing){display.release="Android";}
            display.updateNote=display.release;
            pages=new WorkspacePages(this,new AccountHost(),display);
        }
        if("项目".equals(tab)){
            pages.open("home");
            WorkspaceState owner=display;
            request(()->http("me",null),result->{
                if(display!=owner)return;
                JSONArray projects=result.optJSONArray("projects");
                owner.projects.clear();
                if(projects!=null)for(int i=0;i<projects.length();i++){
                    JSONObject item=projects.optJSONObject(i);
                    if(item==null)continue;
                    String title=item.optString("name",item.optString("title","")).trim();
                    if(!title.isEmpty())owner.projects.add(title);
                }
                pages.projectsChanged();
            });
        }else if("钱包".equals(tab)||"共建共享".equals(tab)){
            final String id=tab.equals("钱包")?"wallet":"share";
            WorkspaceState owner=display;
            owner.wallet=new WalletViewData();servicePackData=null;
            pages.open(id);
            request(()->{
                JSONObject response=http("benefits",null);
                if(account==null||!account.equals(response.opt("user_id")))throw new SecurityException();
                return response;
            },result->{
                if(display!=owner||!pages.active(id))return;
                JSONObject data=result.optJSONObject("benefits");
                if(data==null){ui.text(feedback,"暂时无法读取权益。");return;}
                presentBenefits(data,owner);
                pages.open(id);
            });
        }
    }
    private void presentBenefits(JSONObject data,WorkspaceState owner){
        WalletViewData view=owner.wallet;
        JSONObject stored=data.optJSONObject("storedWallet");
        if(stored!=null){
            try{
                long value=WalletOrder.amount(stored.opt("availableBalance"));
                String currency=stored.optString("currency","CNY");
                if("CNY".equals(currency))view.stored[0]=yuan(value);

            }catch(IllegalArgumentException invalid){/* Amount unavailable, keep the field unset. */}
        }
        servicePackData=data.optJSONObject("servicePacks");
        if(servicePackData!=null){
            try{
                long available=0;
                for(JSONObject lot:WalletOrder.activePacks(servicePackData,System.currentTimeMillis()/1000))
                    available+=WalletOrder.amount(lot.opt("availableFen"));
                view.pack[0]=yuan(available);
            }catch(IllegalArgumentException invalid){servicePackData=null;}
        }
        JSONObject coupon=data.optJSONObject("coupon");
        if(coupon!=null&&!coupon.isNull("remainingFen")){
            try{
                view.freeCoupon=ui.copy("新人抵扣券")+" · "+yuan(WalletOrder.amount(coupon.opt("remainingFen")));
                if(!coupon.isNull("remainingUses"))view.freeCoupon+=" · "+ui.format("剩余 {0} 次",String.valueOf(coupon.optInt("remainingUses")));
            }catch(IllegalArgumentException invalid){view.freeCoupon=null;}
        }
        JSONObject invitation=data.optJSONObject("invitationCoupons");
        if(invitation!=null&&invitation.optInt("count")>0)
            view.invitedCoupons=ui.copy("邀请券")+" · "+ui.format("剩余 {0} 张",String.valueOf(invitation.optInt("count")));
        owner.registration=data.isNull("registrationECV")?null:data.optString("registrationECV");
        owner.referral=data.isNull("referralECV")?null:data.optString("referralECV");
    }
    private void servicePacks(JSONObject packs){
        try{
            List<JSONObject> active=WalletOrder.activePacks(packs,System.currentTimeMillis()/1000);
            if(active.isEmpty())content.addView(labelCopy("暂无可用服务包",BODY_SP,false));
            for(JSONObject lot:active){
                String end=lot.isNull("expires")?ui.copy("无固定到期日"):
                    java.text.DateFormat.getDateTimeInstance().format(new java.util.Date(lot.optLong("expires")*1000));
                String scope="platform".equals(lot.optString("scope"))?ui.copy("全平台"):productName(lot.optString("scope"));
                cardCopy("服务包余额",()->scope+" · "+yuan(lot.optLong("availableFen"))+" · "+end);
            }
        }catch(IllegalArgumentException unavailable){
            content.addView(labelCopy("暂时无法读取服务包",BODY_SP,false));
        }

    }
    private void loadOffers(){
        request(()->http("catalog",null),data->{
            Map<String,Long> prices;
            try{prices=WalletOrder.offers(data.optJSONArray("items"));}
            catch(IllegalArgumentException invalid){ui.text(feedback,"暂时无法读取商品目录");return;}
            if(prices.isEmpty()){ui.text(feedback,"暂无可购买的服务");return;}
            content.removeAllViews();
            content.addView(labelCopy("功能超市",PAGE_SP,true));
            Map<String,Long> selected=new java.util.TreeMap<>();
            for(Map.Entry<String,Long> item:prices.entrySet()){
                CheckBox box=new CheckBox(this);
                box.setTextColor(INK);box.setTextSize(BODY_SP);box.setMinHeight(dp(48));
                box.setText(productName(item.getKey())+" · "+yuan(item.getValue()));
                box.setOnCheckedChangeListener((v,on)->{
                    if(on)selected.put(item.getKey(),item.getValue());else selected.remove(item.getKey());
                });
                content.addView(box);
            }
            content.addView(workspaceActionCopy("核对订单",true,()->{
                if(selected.isEmpty()){ui.text(feedback,"请选择要购买的服务");return;}
                try{prepare(new WalletOrder(account,selected));}
                catch(IllegalArgumentException invalid){ui.text(feedback,"请核对商品和金额");}
            }));
        });
    }
    private String productName(String key){
        switch(key){
            case "service-pack":return ui.copy("服务包");
            case "geo":return ui.copy("GEO 系统");
            case "patent-research":return ui.copy("专利检索");
            case "trademark":return ui.copy("商标注册");
            case "copyright":return ui.copy("软件著作权登记");
            case "video-studio":return ui.copy("视频镜头拆解与素材替换");
            case "chapter-editor":return ui.copy("小说双语创作与审校");
            default:return key;
        }
    }
    private void prepare(WalletOrder created){
        WalletOrder existing=orders.get(created.basket);
        pending=existing==null?created:existing;
        orders.put(pending.basket,pending);
        WalletOrder.Quote quote=pending.current();
        submitChoice(quote==null?WalletOrder.NONE:quote.benefit);
    }
    private void submitChoice(String choice){
        submitChoice(choice,false);
    }
    private void submitChoice(String choice,boolean refresh){
        WalletOrder order=pending;
        request(()->{
            if(!order.account.equals(account))throw new SecurityException();
            JSONObject response=http("wallet_order",refresh?order.prepare():order.request(choice));
            if(refresh)order.readBack(response);else order.accept(response,choice);
            return response;
        },data->{
            if(pending==order && order.account.equals(account)&&pages!=null){
                if(pages.active("packages")||pages.active("catalog")||pages.active("saas-detail"))showWalletSheet(order);
                else workspace("钱包");
            }
        },"订单暂时无法核实，请重试。");
    }
    private String choiceName(String choice){
        switch(choice){
            case "newcomer":return "新人抵扣券";
            case "invitation":return "邀请券";
            case "service_pack":return "服务包";
            default:return "不使用优惠";
        }
    }
    private void showWalletSheet(WalletOrder order){
        WalletOrder.Quote quote=order.current();
        if(quote==null||account==null||order!=pending||!account.equals(order.account))return;
        boolean pack=order.basket.containsKey(WalletOrder.PACK);
        StringBuilder names=new StringBuilder();
        for(String key:order.basket.keySet()){
            if(names.length()>0)names.append("、");
            names.append(productName(key));
        }
        String title=pack?"购买服务包 · 1 份":names.toString();
        WalletPresentation.Sheet sheet=new WalletPresentation.Sheet(title,yuan(quote.due),
                ui.format("原价 {0} · 优惠 {1} · 应付 {2}",yuan(quote.gross),yuan(quote.discount),yuan(quote.due)));
        for(String option:WalletOrder.CHOICES){
            if(!quote.choices.contains(option)||pack&&"service_pack".equals(option))continue;
            sheet.options.put(option,choiceName(option));
        }
        sheet.select(quote.benefit);
        pages.presentPayment(sheet,choice->{
            if(!busy&&pages!=null&&pending==order&&order.account.equals(account)&&order.current()==quote&&sheet.options.containsKey(choice))
                submitChoice(choice);
        });
    }
    private void orderCard(){
        WalletOrder order=pending;
        WalletOrder.Quote quote=order.current();
        if(quote==null){
            content.addView(labelCopy("订单尚未核实",SECTION_SP,true));
            content.addView(workspaceActionCopy("重试",false,()->submitChoice(WalletOrder.NONE)));
            return;
        }
        StringBuilder names=new StringBuilder();
        for(String key:order.basket.keySet()){
            if(names.length()>0)names.append("、");
            names.append(productName(key));
        }
        cardCopy("待支付订单",()->quote.reference+"\n"+names+"\n"+
            ui.format("原价 {0} · 优惠 {1} · 应付 {2}",yuan(quote.gross),yuan(quote.discount),yuan(quote.due)));
        GradientDrawable frame=rounded(Color.WHITE,16);
        frame.setStroke(dp(2),BLUE);
        content.getChildAt(content.getChildCount()-1).setBackground(frame);
        if(quote.choices.size()>1){
            content.addView(labelCopy("每单限用一项优惠",BODY_SP,false));
            for(String choice:WalletOrder.CHOICES)if(quote.choices.contains(choice)){
                boolean selected=quote.benefit.equals(choice);
                Button button=workspaceActionCopy(choiceName(choice),selected,()->submitChoice(choice));
                button.setSelected(selected);button.setEnabled(!selected);
                content.addView(button);
            }
        }
        content.addView(workspaceActionCopy("刷新订单",false,()->submitChoice(quote.benefit,true)));
    }
    private String yuan(long fen){return "¥"+java.math.BigDecimal.valueOf(fen,2).toPlainString();}
    private void cardCopy(String title,java.util.function.Supplier<String> info){
        card(title,info,true);
    }
    private void card(String title,String info){card(title,()->info,false);}
    private void card(String title,java.util.function.Supplier<String> info,boolean localized){
        LinearLayout card=column();card.setBackground(rounded(Color.WHITE,16));
        card.setPadding(dp(16),dp(14),dp(16),dp(14));card.addView(localized?labelCopy(title,SECTION_SP,true):label(title,SECTION_SP,true));
        String current=info.get();
        if(!current.isEmpty()){
            TextView body=label(current,BODY_SP,false);
            if(localized)ui.text(body,info);
            card.addView(body);
        }
        LinearLayout.LayoutParams space=new LinearLayout.LayoutParams(-1,-2);space.topMargin=dp(10);content.addView(card,space);
    }
    private interface Call {JSONObject run() throws Exception;}
    private interface Result {void accept(JSONObject data);}
    private void request(Call call,Result result){
        request(call,result,"连接未完成，请稍后重试。");
    }
    private void request(Call call,Result result,String error){
        if(busy)return;
        busy=true;ui.text(feedback,"正在连接…");
        network.submit(()->{
            try{
                JSONObject data=call.run();
                runOnUiThread(()->{if(isDestroyed())return;busy=false;feedback.setText("");result.accept(data);});
            }catch(SecurityException denied){
                runOnUiThread(()->{
                    if(isDestroyed())return;
                    busy=false;
                    if(recoveryOpen){ui.text(feedback,"请检查验证码及邮箱后重试。");return;}
                    if(account!=null)login();
                    ui.text(feedback,"请核对账号、密码或重新登录。");
                });
            }catch(Exception failure){
                runOnUiThread(()->{if(isDestroyed())return;busy=false;ui.text(feedback,error);});
            }
        });
    }
    private JSONObject http(String action,JSONObject input)throws Exception{
        boolean catalog=action.equals("catalog");
        URI uri=new URI(catalog?ORIGIN+"/api/public/saas/catalog/v1":ORIGIN+"/customer/center/api/"+action);
        HttpsURLConnection c=(HttpsURLConnection)uri.toURL().openConnection();
        try{
            c.setConnectTimeout(12000);c.setReadTimeout(15000);c.setInstanceFollowRedirects(false);
            c.setRequestProperty("Origin",ORIGIN);c.setRequestProperty("Accept","application/json");
            c.setUseCaches(false);
            if(!catalog && proof!=null)c.setRequestProperty("X-CSRF-Token",proof);
            if(action.equals("wallet_order")){
                if(account==null || proof==null || input==null)throw new SecurityException();
                c.setRequestProperty("X-Desktop-Account",account);
            }
            if(action.equals("benefits"))c.setRequestProperty("X-XJ-Benefits-View","workspace-v1");
            // A versioned cookie may arrive as separate $Version and session fragments.
            // Send one field, preserving the URI and expiry checks made by CookieManager.
            if(!catalog){
                List<String> values=cookies.get(uri,java.util.Collections.emptyMap()).get("Cookie");
                if(values!=null && !values.isEmpty())c.setRequestProperty("Cookie",String.join("; ",values));
            }
            if(input!=null){
                byte[] body=input.toString().getBytes(StandardCharsets.UTF_8);
                c.setRequestMethod("POST");c.setDoOutput(true);
                c.setRequestProperty("Content-Type","application/json");c.setFixedLengthStreamingMode(body.length);
                try(OutputStream out=c.getOutputStream()){out.write(body);}
            }
            int status=c.getResponseCode();
            if(!catalog && (status==401||status==403))throw new SecurityException();
            if(status!=200)throw new IOException("Unexpected account response");
            if(!catalog)cookies.put(uri,c.getHeaderFields());
            try(InputStream stream=c.getInputStream();ByteArrayOutputStream output=new ByteArrayOutputStream()){
                byte[] buffer=new byte[4096];int count;
                while((count=stream.read(buffer))!=-1){
                    if(output.size()+count>1024*1024)throw new IOException("Account response too large");
                    output.write(buffer,0,count);
                }
                return new JSONObject(output.toString("UTF-8"));
            }
        }finally{c.disconnect();}
    }
}
