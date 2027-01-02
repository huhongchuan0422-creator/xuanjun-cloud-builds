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
import com.xuanjun.assist.FreefallCapture;

public final class NativeWorkspaceActivity extends Activity {
    private ScreenDialog screenDialog;
    private volatile boolean started;
    private static final String ORIGIN="https://xuanjunai.xin";
    private static final int INK=0xff142947, BLUE=0xff0757ba, BACKGROUND=0xfff2f6fc;
    private CookieManager cookies=new CookieManager(null,CookiePolicy.ACCEPT_ORIGINAL_SERVER);
    // As in the isolated Orca router, revisiting the same route is a new lifetime.
    private volatile long generation;
    private java.util.function.Consumer<JSONObject> activeChat;
    private boolean signingOut;
    private void leaveView(){
        generation++;
        if(busy&&feedback!=null)feedback.setText("");
        busy=false;
        java.util.function.Consumer<JSONObject> previous=activeChat;
        activeChat=null;
        // Release the outgoing composer's sending flag without replaying its draft.
        if(previous!=null)previous.accept(null);
    }
    private final class RequestScope {
        final long ticket=generation;
        final String member=account,csrf=proof;
        final CookieManager jar=cookies;
        final boolean logout=signingOut;
        CookieManager loginJar;
        String nextMember,nextProof;
        boolean current(){
            return ticket==generation&&java.util.Objects.equals(member,account)&&java.util.Objects.equals(csrf,proof);
        }
        boolean live(){return current()&&!isFinishing()&&!isDestroyed();}
    }
    private final ExecutorService network=Executors.newSingleThreadExecutor();
    private LinearLayout root,content;
    private TextView feedback;
    private UiLanguage ui;
    private volatile String proof;
    private volatile String account;
    private WalletOrder pending;
    private final Map<Map<String,Long>,WalletOrder> orders=new java.util.LinkedHashMap<>();
    private boolean busy;
    private volatile WorkspacePages pages;
    private WorkspaceState display;
    private JSONObject servicePackData;

    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        ui=new UiLanguage(this);
        if(getPackageName().equals("com.xuanjun.customer.review"))
            com.xuanjun.mobile.ClientUpdates.attach(this,()->busy||getCurrentFocus() instanceof EditText||
                (screenDialog!=null&&screenDialog.session!=null));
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
    @Override protected void onStart(){super.onStart();started=true;}
    @Override protected void onStop(){
        started=false;
        leaveView();
        if(signingOut)login();
        if(screenDialog!=null&&screenDialog.session!=null)screenDialog.end("已离开前台，看屏已停止。");
        super.onStop();
    }
    @Override protected void onDestroy(){leaveView();closeScreen();network.shutdownNow();super.onDestroy();}
    private void closeScreen(){
        if(screenDialog!=null)screenDialog.close();
    }
    private final class ScreenDialog implements android.view.View.OnAttachStateChangeListener {
        private final TextView view,pause,stop,status;
        private final LinearLayout container;
        private ImageView preview;
        private final String member=account;
        private final WorkspacePages workspace=pages;
        private volatile FreefallCapture.Session session;
        private final CharSequence startCaption;
        private boolean paused;
        ScreenDialog(TextView view,TextView pause,TextView stop,TextView status,LinearLayout container){
            this.container=container;
            this.view=view;this.pause=pause;this.stop=stop;this.status=status;
            startCaption=view.getText();
            status.setVisibility(android.view.View.VISIBLE);
            status.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);
            view.setOnClickListener(v->begin());
            if(pause!=null)pause.setOnClickListener(v->{
                if(session==null||!session.active()||session.awaitingConsent())return;
                paused=true;
                end("看屏已暂停，画面已清除。继续前需重新授权。");
            });
            stop.setOnClickListener(v->{paused=false;end("看屏已停止。");});
            view.addOnAttachStateChangeListener(this);
            render(sameSession()?"仅本机验看，未连接远端。\n不外发，不可控制。":"请先登录后再授权看屏。");
        }
        private boolean sameSession(){
            return member!=null&&member.equals(account)&&proof!=null&&workspace!=null&&workspace==pages;
        }
        private void render(String text){
            status.setText(text);
            view.setEnabled(session==null&&sameSession());
            view.setText(paused?"继续协助":startCaption);
            stop.setEnabled(session!=null||paused);
            if(pause!=null){
                pause.setEnabled(session!=null&&session.active()&&!session.awaitingConsent());
                pause.setAlpha(pause.isEnabled()?1f:.45f);
            }
            view.setAlpha(view.isEnabled()?1f:.45f);
            stop.setAlpha(stop.isEnabled()?1f:.45f);
        }
        private void begin(){
            if(session!=null||screenDialog!=this||busy||!started||!sameSession()||
                !workspace.active("chat")||!view.isShown()||isFinishing())return;
            paused=false;
            FreefallCapture.Session next=new FreefallCapture.Session();
            ImageView frame=new ImageView(NativeWorkspaceActivity.this);
            frame.setScaleType(ImageView.ScaleType.FIT_CENTER);
            frame.setSaveEnabled(false);frame.setSaveFromParentEnabled(false);
            frame.setVisibility(android.view.View.GONE);
            frame.setContentDescription("仅本机预览");
            preview=frame;
            container.addView(frame,new LinearLayout.LayoutParams(-1,unit(156)));
            session=next;
            render("等待系统授权。仅在本机验看，不外发。");
            try{
                next.ask(NativeWorkspaceActivity.this,FreefallCapture.localView(
                    ()->session==next&&started&&sameSession(),
                    (width,height)->{
                        if(session==next&&started&&sameSession()){
                            frame.setVisibility(android.view.View.VISIBLE);
                            render("本机画面 "+width+" × "+height+"，未连接远端。\n不外发，不可控制。");
                        }
                    },
                    ()->{if(session==next)end("本机看屏已结束。");},frame));
                if(session==next&&!next.active())end("未能启动系统授权，请重试。");
            }catch(RuntimeException unavailable){end("系统看屏暂不可用。");}
        }
        void result(int code,int result,android.content.Intent data){
            FreefallCapture.Session current=session;
            if(current==null||!current.awaitingConsent())return;
            if(!started||!sameSession()||!view.isShown()){end("授权已失效。");return;}
            if(!current.result(NativeWorkspaceActivity.this,code,result,data)||
                session!=current||current.awaitingConsent())return;
            if(!current.active())end("未获得系统授权或启动失败。");
            else render("系统已授权，等待本机画面。未连接远端。");
        }
        void end(String reason){
            FreefallCapture.Session previous=session;
            session=null;
            if(preview!=null){
                preview.setVisibility(android.view.View.GONE);preview.setImageDrawable(null);
                // Detach dispatch is already traversing the old view tree when closing.
                if(screenDialog==this)container.removeView(preview);
                preview=null;
            }
            if(previous!=null)previous.stop(NativeWorkspaceActivity.this);
            render(reason);
        }
        @Override public void onViewAttachedToWindow(android.view.View v){}
        @Override public void onViewDetachedFromWindow(android.view.View v){close();}
        void close(){
            if(screenDialog!=this)return;
            screenDialog=null;
            view.removeOnAttachStateChangeListener(this);
            end("看屏已停止。");
            view.setOnClickListener(null);stop.setOnClickListener(null);
        }
    }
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
            if(pages!=null)pages.picked(result==RESULT_OK?data:null);
            return;
        }
        if(screenDialog!=null)screenDialog.result(request,result,data);
    }
    private float accountScale(){
        return Math.max(.82f,Math.min(1.08f,getResources().getConfiguration().screenWidthDp/390f));
    }
    private int unit(int value){
        return Math.round(value*accountScale()*getResources().getDisplayMetrics().density);
    }
    private TextView accountText(String key,int size,boolean bold){
        TextView view=labelCopy(key,size,bold);view.setTextSize(size*accountScale());
        view.setTextColor(recoveryOpen?0xff142640:0xff112747);
        view.getPaint().setFakeBoldText(bold);
        if(bold)emphasize(view);
        return view;
    }
    private void emphasize(TextView v){
        v.setTypeface(Typeface.DEFAULT_BOLD);
        v.getPaint().setStyle(Paint.Style.FILL_AND_STROKE);
        v.getPaint().setStrokeWidth(v.getTextSize()*.023f);
    }
    // The two login links are semibold inline text, separate from the primary action.
    private void loginLink(Button link){
        link.setTextColor(0xff1759d2);
        link.setTypeface(android.os.Build.VERSION.SDK_INT>=28
            ?Typeface.create(Typeface.DEFAULT,600,false):Typeface.create("sans-serif-medium",Typeface.NORMAL));
    }
    private boolean recoveryOpen;
    private static final int AUTH_BLUE=0xff175bbf;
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
        private boolean small,compactAuth;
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
            paint.setTypeface(Typeface.DEFAULT_BOLD);paint.setFakeBoldText(!compactAuth);
            paint.setStyle(Paint.Style.FILL_AND_STROKE);paint.setStrokeWidth(font*(compactAuth?.012f:.034f));paint.setTextSize(font);paint.setColor(0xff112747);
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
        leaveView();
        layout();
        recoveryOpen=title!=null;
        root.setBackgroundColor(0xfff3f7ff);
        root.removeView(feedback);
        content.setFocusableInTouchMode(true);content.requestFocus();
        content.setPadding(0,0,0,unit(20));
        if(recoveryOpen){
            FrameLayout bar=new FrameLayout(this);bar.setBackgroundColor(Color.WHITE);
            TextView heading=accountText(title,17,true);heading.setGravity(Gravity.CENTER);heading.setTranslationY(-unit(1));
            heading.getPaint().setFakeBoldText(false);
            bar.addView(heading,new FrameLayout.LayoutParams(-1,-1));
            Button back=authButton("←",false,this::onBackPressed);
            back.setTypeface(Typeface.createFromAsset(getAssets(),"review-icons.ttf"));
            back.setText("");back.setIncludeFontPadding(false);back.setPadding(0,0,0,0);
            back.setTextSize(22*accountScale());back.setTextColor(0xff142640);back.setBackground(rounded(0xfff4f8fd,23));
            back.setContentDescription(ui.copy("返回登录"));
            FrameLayout.LayoutParams bp=new FrameLayout.LayoutParams(unit(46),unit(46),Gravity.START|Gravity.CENTER_VERTICAL);
            bp.setMarginStart(unit(15));bar.addView(back,bp);
            bar.addOnLayoutChangeListener((view,l,t,r,b,ol,ot,or,ob)->{
                android.graphics.Rect target=new android.graphics.Rect();
                back.getHitRect(target);
                target.top=0;
                target.bottom=bar.getHeight();
                if(bar.getLayoutDirection()==android.view.View.LAYOUT_DIRECTION_RTL){
                    target.left=Math.max(0,target.left-unit(10));
                    target.right=bar.getWidth();
                }else{
                    target.left=0;
                    target.right=Math.min(bar.getWidth(),target.right+unit(10));
                }
                bar.setTouchDelegate(new android.view.TouchDelegate(target,back));
            });
            android.view.View border=new android.view.View(this);border.setBackgroundColor(0xffebeff5);
            bar.addView(border,new FrameLayout.LayoutParams(-1,Math.max(1,unit(1)),Gravity.BOTTOM));
            root.addView(bar,0,box(-1,unit(66),0));
        }
        AuthArt hero=new AuthArt();
        hero.compactAuth=title!=null;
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
    private void focusInvalid(EditText field){
        field.requestFocus();
        field.post(()->{
            if(!field.isAttachedToWindow()||!field.hasFocus()||feedback.getText().length()==0)return;
            // A repeated failure can target an already focused field above the viewport.
            field.requestRectangleOnScreen(new android.graphics.Rect(0,0,field.getWidth(),field.getHeight()),true);
            android.graphics.Rect visible=new android.graphics.Rect();
            if(!feedback.getLocalVisibleRect(visible)||visible.height()<feedback.getHeight())
                field.setError(feedback.getText());
        });
    }
    private EditText field(String hint,int type){
        EditText edit=new EditText(this);edit.setSingleLine();edit.setInputType(type);
        if(!hint.isEmpty())ui.hint(edit,hint);
        edit.setTextColor(INK);edit.setHintTextColor(0xff757575);edit.setTextSize((recoveryOpen?16:15)*accountScale());edit.setLetterSpacing(0);
        edit.setMinHeight(0);edit.setMinimumWidth(0);edit.setPadding(unit(11),0,unit(11),0);
        GradientDrawable bg=rounded(Color.WHITE,11);bg.setStroke(unit(1),0xffbacde5);bg.setCornerRadius(unit(12));edit.setBackground(bg);
        edit.setSaveEnabled(false);return edit;
    }
    private void fieldLabel(LinearLayout parent,String title,EditText edit,int margin,boolean strong){
        TextView caption=accountText(title,strong?14:15,strong);
        edit.setId(android.view.View.generateViewId());caption.setLabelFor(edit.getId());
        caption.setIncludeFontPadding(false);caption.setGravity(Gravity.CENTER_VERTICAL);
        caption.getPaint().setFakeBoldText(strong);
        parent.addView(caption,box(-1,unit(strong?22:21),margin));
    }
    private JSONObject authenticate(RequestScope scope,String email,String password) throws Exception{
        scope.loginJar=new CookieManager(null,CookiePolicy.ACCEPT_ORIGINAL_SERVER);
        JSONObject data=http(scope,"login",new JSONObject().put("email",email).put("password",password));
        String uid=WalletOrder.id(data.opt("user_id"));
        scope.nextProof=data.getString("csrf");scope.nextMember=uid;
        return data;
    }
    private void login(){
        signingOut=false;
        proof=null;
        cookies=new CookieManager(null,CookiePolicy.ACCEPT_ORIGINAL_SERVER);
        if(pages!=null)pages.clear();
        pages=null;display=null;servicePackData=null;
        account=null;pending=null;orders.clear();closeScreen();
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
        loginLink(forgot);forgot.setPadding(0,0,0,unit(7));
        LinearLayout.LayoutParams right=box(-2,unit(45),0);right.gravity=Gravity.END;card.addView(forgot,right);
        inlineNotice(card);
        Button login=authButton("登录",true,()->{
            String address=email.getText().toString().trim(),secretValue=password.getText().toString();
            if(address.isEmpty()||secretValue.isEmpty()){
                ui.text(feedback,"请输入邮箱地址和密码。");
                focusInvalid(address.isEmpty()?email:password);
                return;
            }
            request(scope->authenticate(scope,address,secretValue),result->{password.setText("");workspace("项目");});
        });
        login.setBackground(rounded(0xff2056db,10));card.addView(login,box(-1,unit(50),6));
        LinearLayout links=new LinearLayout(this);links.setGravity(Gravity.CENTER);
        TextView hint=accountText("还没有账号？",14,false);hint.setTextColor(0xff53647e);links.addView(hint);
        Button register=authButton("注册账号",false,()->accountForm(true,email.getText().toString().trim()));
        loginLink(register);
        register.setPaddingRelative(Math.round(hint.getPaint().measureText(" ")),0,0,0);
        links.addView(register,box(-2,unit(36),0));
        links.setTranslationY(unit(3));
        card.addView(links,box(-1,-2,13));
        LinearLayout legal=new LinearLayout(this);legal.setGravity(Gravity.CENTER);
        for(int i=0;i<2;i++){
            final int key=i;
            Button btn=authButton(key==0?"用户协议":"隐私政策",false,()->legalDocument(key));
            btn.setTextColor(0xff1452a5);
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
                ui.text(feedback,"请输入有效的邮箱地址。");focusInvalid(email);return;
            }
            request(scope->http(scope,register?"register":"request_reset",new JSONObject().put("email",mail)),result->{
                if(!mail.equals(email.getText().toString().trim()))return;
                ui.text((Button)line.getChildAt(1),"重新发送");code.setText("");code.requestFocus();
                ui.text(feedback,"请检查邮箱并继续。");
            });
        });
        GradientDrawable edge=rounded(Color.WHITE,10);edge.setStroke(unit(1),0xffb5cdff);send.setBackground(edge);send.setTextSize(13*accountScale());send.setTextScaleX(1.06f);
        send.setTextColor(0xff10468f);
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
                ui.text(feedback,"请输入有效的邮箱地址。");focusInvalid(email);return;
            }
            if(!token.matches(register?"[0-9]{6}":"(?:[0-9]{6}|[A-Za-z0-9_-]{43})")){
                ui.text(feedback,"请输入邮箱验证码。");focusInvalid(code);return;
            }
            int length=secret.codePointCount(0,secret.length());
            if(length<8||length>128){ui.text(feedback,"请输入 8 至 128 位密码。");focusInvalid(password);return;}
            if(!secret.equals(repeat.getText().toString())){
                ui.text(feedback,"两次输入的新密码不一致。");focusInvalid(repeat);return;
            }
            request(scope->{
                JSONObject body=new JSONObject().put("token",token).put("password",secret);
                if(!register)return http(scope,"reset",body);
                if(!http(scope,"verify",body.put("email",mail)).optBoolean("verified"))throw new IOException();
                try{return authenticate(scope,mail,secret);}
                catch(IOException|SecurityException failure){return new JSONObject().put("needsLogin",true);}
            },result->{
                password.setText("");repeat.setText("");code.setText("");
                if(register&&!result.optBoolean("needsLogin"))workspace("项目");
                else{login();ui.text(feedback,register?"邮箱已验证，请登录。":"密码已重置，请登录。");}
            },"请检查验证码及密码后重试。");
        });
        complete.setPadding(0,0,0,unit(2));
        complete.getPaint().setStyle(Paint.Style.FILL);
        complete.getPaint().setFakeBoldText(false);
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
        public void personalChat(String project,JSONObject data,java.util.function.Consumer<JSONObject> result){
            WorkspacePages owner=pages;
            String member=account;
            if(frozen()||proof==null||!started||activeChat!=null||!display.chatProjects.containsValue(project)){result.accept(null);return;}
            RequestScope scope=new RequestScope();
            activeChat=result;
            network.submit(()->{
                JSONObject packet=null;
                try{
                    if(!scope.current()||!started||owner!=pages)throw new SecurityException();
                    if("send".equals(data.opt("action"))){
                        // Recheck without any message text before releasing the draft.
                        JSONObject grant=http(scope,"native_conversation",new JSONObject()
                            .put("action","scope").put("project",project));
                        if(!started||!scope.current()||owner!=pages
                            ||!member.equals(grant.opt("user_id"))||!project.equals(grant.opt("project"))
                            ||!data.getString("scope").equals(grant.opt("scope"))
                            ||data.getLong("revision")!=grant.getLong("revision"))throw new SecurityException();
                    }
                    JSONObject reply=http(scope,"native_conversation",data);
                    if(member.equals(reply.opt("user_id"))&&project.equals(reply.opt("project")))
                        packet=reply;
                }catch(Exception unavailable){
                    // Missing capability, denied request or transport failure never triggers a retry.
                }
                JSONObject checked=packet;
                runOnUiThread(()->{
                    if(!scope.live()||activeChat!=result||owner!=pages)return;
                    activeChat=null;
                    result.accept(started?checked:null);
                });
            });
        }
        public Runnable bindScreen(TextView view,TextView stop,TextView status,LinearLayout container){
            return bindScreen(view,null,stop,status,container);
        }
        public Runnable bindScreen(TextView view,TextView pause,TextView stop,TextView status,LinearLayout container){
            closeScreen();
            ScreenDialog owner=new ScreenDialog(view,pause,stop,status,container);
            screenDialog=owner;
            return owner::close;
        }
        public WalletViewData walletData(){return display.wallet;}
        private JSONArray catalog;
        private Map<String,Long> offerPrices=java.util.Collections.emptyMap();
        private final Map<String,Long> selectedOffers=new java.util.TreeMap<>();
        public JSONArray catalogData(){return catalog;}
        public boolean selectedOffer(String key){return selectedOffers.containsKey(key);}
        public void selectOffer(String key,boolean checked){
            if(frozen()||!offerPrices.containsKey(key))return;
            if(checked)selectedOffers.put(key,offerPrices.get(key));else selectedOffers.remove(key);
        }
        public boolean hasSelection(){return !selectedOffers.isEmpty();}
        private void loadOffers(){
            WorkspacePages owner=pages;
            request(scope->http(scope,"catalog",null),data->{
                if(pages!=owner||!owner.active("catalog"))return;
                try{
                    Map<String,Long> prices=WalletOrder.offers(data.optJSONArray("items"));
                    JSONArray cards=catalogCards(prices,data.getJSONArray("items"));
                    selectedOffers.clear();offerPrices=prices;catalog=cards;
                    owner.open("catalog");
                    if(prices.isEmpty())ui.text(feedback,"暂无可购买的服务");
                }catch(IllegalArgumentException|IOException|JSONException invalid){
                    ui.text(feedback,"暂时无法读取商品目录");
                }
            });
        }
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
            closeScreen();
            signingOut=true;
            request(scope->http(scope,"logout",new JSONObject()),result->login());
        }
        public void frame(String route,LinearLayout frame,LinearLayout body){
            leaveView();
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
            if("packages".equals(route)&&!renderingPackQuote)display.wallet.clearPackQuote();
            if("wallet".equals(route)&&pending!=null&&pending.current()==null)orderCard();
        }
        public void afterBody(String route){
            if("packages".equals(route)){
                if(account!=null&&pendingPayments().contains(account))
                    content.addView(workspaceActionCopy("查询原单付款结果",false,()->form("read-pack-payment")));
                if(!renderingPackQuote)loadPackQuote();
            }
            if(("wallet".equals(route)||"orders".equals(route))&&account!=null)restoreUnverifiedPack();
            if(("wallet".equals(route)||"orders".equals(route))&&pending!=null&&pending.current()!=null){
                WalletOrder target=pending;
                WalletOrder.Quote quote=target.current();
                pages.addOrderRow(quote.reference,yuan(quote.due),paymentState(target),()->showWalletSheet(target));
            }
            if("package-balance".equals(route)&&servicePackData!=null)servicePacks(servicePackData);
        }
        public void form(String action){
            if(frozen())return;
            if(action.startsWith("service-pack:")){
                int count=WalletPresentation.quantity(action.substring("service-pack:".length()));
                if(pages.active("packages")&&display.wallet.packUnitFen>0&&count>0&&count<=display.wallet.availablePacks)
                    prepare(WalletOrder.pack(account,count));
                return;
            }
            switch(action){
                case "refresh-pack-offer":if(pages.active("packages"))pages.open("packages");break;
                case "read-pack-payment":
                    if(restoreUnverifiedPack()&&pending!=null&&pending.needsRead())reviewPack(pending,false);
                    else ui.text(feedback,"当前未找到待核付款。");
                    break;

                case "catalog":loadOffers();break;
                case "quote-selection":
                    if(selectedOffers.isEmpty())return;
                    try{prepare(new WalletOrder(account,new java.util.TreeMap<>(selectedOffers)));}
                    catch(IllegalArgumentException invalid){ui.text(feedback,"请核对商品和金额");}
                    break;
                case "cashier":
                    if(pending!=null)orderCard();
                    break;
            }
        }
    }
    private void workspace(String tab){
        if(account==null||proof==null){login();return;}
        recoveryOpen=false;
        if(pages==null){
            display=new WorkspaceState();
            display.updateNote=WorkspaceState.installedVersion(this);
            pages=new WorkspacePages(this,new AccountHost(),display);
        }
        if("项目".equals(tab)){
            pages.open("home");
            WorkspaceState owner=display;
            request(scope->http(scope,"me",null),result->{
                if(display!=owner)return;
                JSONArray projects=result.optJSONArray("projects");
                owner.projects.clear();
                owner.chatProjects.clear();
                if(projects!=null)for(int i=0;i<projects.length();i++){
                    JSONObject item=projects.optJSONObject(i);
                    if(item==null)continue;
                    String title=item.optString("name",item.optString("title","")).trim();
                    if(!title.isEmpty()){
                        boolean duplicate=owner.projects.contains(title);
                        owner.projects.add(title);
                        Object id=item.opt("id");
                        if(duplicate)owner.chatProjects.remove(title);
                        else if(account!=null&&account.equals(result.opt("user_id"))&&id instanceof String&&!((String)id).trim().isEmpty())
                            owner.chatProjects.put(title,(String)id);
                    }
                }
                pages.projectsChanged();
            });
        }else if("钱包".equals(tab)||"共建共享".equals(tab)){
            final String id=tab.equals("钱包")?"wallet":"share";
            WorkspaceState owner=display;
            final WalletViewData wallet=new WalletViewData();
            owner.wallet=wallet;servicePackData=null;
            pages.open(id);
            final String[][][] movements={null};
            request(scope->{
                JSONObject response=http(scope,"benefits",null);
                if(scope.member==null||!scope.member.equals(response.opt("user_id")))throw new SecurityException();
                JSONObject benefits=response.optJSONObject("benefits");
                if("wallet".equals(id)&&benefits!=null){
                    try{
                        movements[0]=WalletStatement.read(scope.member,benefits,cursor->
                            http(scope,"wallet_order",new JSONObject().put("op","statement_page").put("cursor",cursor)));
                    }catch(AccessDenied denied){
                        if(!scope.current()||sessionRejected(scope,denied))throw denied;
                    }catch(SecurityException wrongIdentity){
                        throw wrongIdentity;
                    }catch(Exception missingStatement){
                        if(!scope.current())throw missingStatement;
                    }
                }
                return response;
            },result->{
                if(display!=owner||owner.wallet!=wallet||!pages.active(id))return;
                JSONObject data=result.optJSONObject("benefits");
                if(data==null){ui.text(feedback,"暂时无法读取权益。");return;}
                presentBenefits(data,owner);
                if(movements[0]!=null)wallet.movements=movements[0];
                pages.open(id);
                if("wallet".equals(id)&&movements[0]==null)ui.text(feedback,"暂时无法读取钱包流水，请稍后重试。");
            });
        }
    }
    private boolean renderingPackQuote;
    private void loadPackQuote(){
        WorkspaceState owner=display;
        WalletViewData wallet=owner.wallet;
        request(scope->{
            JSONObject result=http(scope,"benefits",null);
            if(scope.member==null||!scope.member.equals(result.opt("user_id")))throw new IOException();
            return result;
        },result->{
            if(display!=owner||owner.wallet!=wallet||pages==null||!pages.active("packages"))return;
            JSONObject benefits=result.optJSONObject("benefits");
            if(benefits!=null)presentBenefits(benefits,owner);
            if(wallet.packUnitFen==0){
                JSONObject packs=benefits==null?null:benefits.optJSONObject("servicePacks");
                wallet.packIssue=benefits==null?"未取得本人权益，请重新读取。":
                    packs==null?"本人权益未返回服务包信息，请重新读取。":
                    packs.optJSONObject("offer")==null?"未取得服务包报价，请重新读取。":
                    "服务包价格或可购份数未能核实，请重新读取。";
            }
            renderingPackQuote=true;
            try{pages.open("packages");}finally{renderingPackQuote=false;}
        },"服务包报价读取失败，请重新读取。");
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
            JSONObject offer=servicePackData==null?null:servicePackData.optJSONObject("offer");
            if(offer!=null&&"platform".equals(offer.opt("scope"))){
                try{
                    long price=WalletOrder.amount(offer.opt("unitFen")),face=WalletOrder.amount(offer.opt("faceFen"));
                    long left=WalletOrder.amount(servicePackData.opt("remainingPacks")),stock=WalletOrder.amount(offer.opt("availablePacks"));
                    if(price==2000&&face==10000&&stock<=left&&left<=100&&WalletOrder.amount(offer.opt("maxPacks"))==100
                            &&WalletOrder.amount(offer.opt("ecvPerPack"))==1){
                        view.unitPrice=yuan(price)+" ≈ "+java.math.BigDecimal.valueOf(price,2)
                            .divide(new java.math.BigDecimal("6.75"),2,java.math.RoundingMode.HALF_UP).toPlainString()+" USDT";
                        view.unitCredit=yuan(face);
                        view.limit="100 份 · 当前可购 "+stock+" 份";
                        view.packUnitFen=price;
                        view.availablePacks=(int)stock;
                    }
                }catch(IllegalArgumentException invalid){/* Keep a valid balance separate from missing offer details. */}
            }
        }
        view.readVouchers(data);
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
    private String catalogPrice(long fen,JSONObject row){
        String unit=row.optString("billingUnit","");
        String mode=row.optString("billingMode","");
        String suffix="";
        if("case".equals(unit))suffix=" / "+ui.copy("件");
        else if("brand_month".equals(unit))suffix=" / "+ui.copy("品牌每月");
        else if(!unit.isEmpty())suffix=" / "+unit;
        else if("monthly".equals(mode))suffix=" / "+ui.copy("月");
        else if("yearly".equals(mode))suffix=" / "+ui.copy("年");
        else if("usage".equals(mode))suffix=" / "+ui.copy("次");
        String price=yuan(fen)+suffix;
        JSONObject currencies=row.optJSONObject("prices");
        if(!currencies.isNull("USDT")){
            String usdt=currencies.optString("USDT");
            if(usdt.matches("[0-9]+(?:[.][0-9]{1,6})?")&&new java.math.BigDecimal(usdt).signum()>0)
                return price+"\n"+usdt+" USDT"+suffix;
            return price;
        }
        String reference=java.math.BigDecimal.valueOf(fen,2)
            .divide(new java.math.BigDecimal("6.75"),2,java.math.RoundingMode.HALF_UP).toPlainString();
        return price+"\n"+ui.copy("参考")+" ≈ "+reference+" USDT"+suffix;
    }
    JSONArray catalogCards(Map<String,Long> prices,JSONArray items) throws IOException,JSONException {
        JSONObject labels;
        try(InputStream input=getAssets().open("catalog-display.json");
            ByteArrayOutputStream bytes=new ByteArrayOutputStream()){
            byte[] part=new byte[4096];int n;
            while((n=input.read(part))!=-1)bytes.write(part,0,n);
            labels=new JSONObject(new String(bytes.toByteArray(),StandardCharsets.UTF_8));
        }
        Map<String,String> display=new java.util.HashMap<>();
        for(int i=0;i<items.length();i++){
            JSONObject row=items.optJSONObject(i);
            if(row==null||!Boolean.TRUE.equals(row.opt("listed")))continue;
            String key=row.optString("key");
            Long fen=prices.get(key);
            if(fen==null)continue;
            JSONObject currencies=row.optJSONObject("prices");
            Object raw=currencies==null?null:currencies.opt("CNY");
            if(raw instanceof String&&((String)raw).matches("(?:0|[1-9][0-9]{0,11})(?:[.][0-9]{1,2})?")
                    &&new java.math.BigDecimal((String)raw).movePointRight(2).longValueExact()==fen)
                display.put(key,catalogPrice(fen,row));
        }
        JSONArray cards=new JSONArray();
        for(java.util.Iterator<String> keys=labels.keys();keys.hasNext();){
            String key=keys.next();
            if(!prices.containsKey(key))continue;
            JSONObject row=labels.getJSONObject(key);
            cards.put(row.put("key",key).put("price",display.get(key)));
        }
        for(Map.Entry<String,Long> pair:prices.entrySet()){
            String key=pair.getKey();
            if(labels.has(key))continue;
            cards.put(new JSONObject().put("key",key).put("name",productName(key))
                .put("price",display.get(key)).put("details",new JSONArray()));
        }
        return cards;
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
        if(created.basket.containsKey(WalletOrder.PACK)&&restoreUnverifiedPack()){
            if(pending!=null&&pending.needsRead())reviewPack(pending,false);
            return;
        }
        WalletOrder existing=orders.get(created.basket);
        if(existing!=null&&existing.receipt()!=null&&existing.receipt().settled())existing=null;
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
        if(order.current()!=null&&order.basket.containsKey(WalletOrder.PACK)){reviewPack(order,false);return;}
        request(scope->{
            if(!order.account.equals(account))throw new SecurityException();
            JSONObject response=http(scope,"wallet_order",refresh?order.prepare():order.request(choice));
            if(!scope.current())throw new IOException();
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
    private android.content.SharedPreferences pendingPayments(){
        return getSharedPreferences("unverified_pack_orders",MODE_PRIVATE);
    }
    private boolean restoreUnverifiedPack(){
        String raw=pendingPayments().getString(account,null);
        if(raw==null)return false;
        try{
            if(pending==null||!raw.equals(pending.packSource())||!account.equals(pending.account)){
                pending=WalletOrder.resumePack(account,raw);
                orders.put(pending.basket,pending);
            }
        }catch(Exception invalid){
            ui.text(feedback,"原订单无法读取，请核对钱包流水后再付款。");
        }
        return true;
    }
    private String paymentState(WalletOrder order){
        if(order.needsRead())return "付款结果待核";
        WalletOrder.PackReceipt receipt=order.receipt();
        if(receipt==null||!receipt.settled())return "待支付";
        return "PAID".equals(receipt.state)?"已支付":"已退款";
    }
    private void reviewPack(WalletOrder order,boolean pay){
        WalletOrder.Quote quote=order.current();
        if(quote==null||busy||pages==null||pending!=order||!order.account.equals(account)||pay&&!order.mayPay())return;
        request(scope->{
            if(!scope.current()||pending!=order||order.current()!=quote||!order.account.equals(account))throw new IOException();
            android.content.SharedPreferences ledger=pendingPayments();
            if(pay){
                synchronized(ledger){
                    if(ledger.contains(order.account)||!ledger.edit().putString(order.account,order.packSource()).commit())
                        throw new IOException();
                }
            }
            JSONObject data=http(scope,"wallet_order",order.packRequest(pay));
            if(!scope.current())throw new IOException();
            if(pay){
                if(!"PAID".equals(order.validate(data).state))throw new IOException();
                data=http(scope,"wallet_order",order.packRequest(false));
            }
            if(!scope.current()||pay&&!order.validate(data).settled())throw new IOException();
            order.validate(data);
            synchronized(ledger){
                if(order.packSource().equals(ledger.getString(order.account,null))&&
                        !ledger.edit().remove(order.account).commit())throw new IOException();
            }
            return data;
        },data->{
            if(pending!=order||order.current()!=quote||!order.account.equals(account)||pages==null)return;
            WalletOrder.PackReceipt receipt=order.validate(data);
            order.record(receipt);
            boolean canPay=order.mayPay();
            String notice="订单 "+quote.reference+" · "+paymentState(order)+"\n服务包面额 "+yuan(receipt.credit)
                    +"\n储值余额 "+(receipt.stored==null?"暂未取得":yuan(receipt.stored));
            if(!receipt.settled())notice+=canPay?"\n确认支付即同意服务包规则，仅限平台自营服务，不可提现，不抵第三方费用或任务协作保证金。":
                    receipt.stored==null?"\n请重新查询余额。":"\n储值余额不足。";
            WalletPresentation.Sheet sheet=new WalletPresentation.Sheet("服务包 · "+order.units+" 份",yuan(quote.due),notice);
            pages.presentPayment(sheet,null,canPay?()->reviewPack(order,true):null,()->reviewPack(order,false));
        },pay?"付款结果待核，请重新打开原订单查询，勿重复付款。":"暂未取得原订单结果，请重新查询。");
    }
    private void showWalletSheet(WalletOrder order){
        WalletOrder.Quote quote=order.current();
        if(quote==null||account==null||order!=pending||!account.equals(order.account))return;
        boolean pack=order.basket.containsKey(WalletOrder.PACK);
        if(pack){reviewPack(order,false);return;}
        StringBuilder names=new StringBuilder();
        for(String key:order.basket.keySet()){
            if(names.length()>0)names.append("、");
            names.append(productName(key));
        }
        String title=names.toString();
        WalletPresentation.Sheet sheet=new WalletPresentation.Sheet(title,yuan(quote.due),
                ui.format("原价 {0} · 优惠 {1} · 应付 {2}",yuan(quote.gross),yuan(quote.discount),yuan(quote.due)));
        for(String option:WalletOrder.CHOICES){
            if(!quote.choices.contains(option))continue;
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
    private interface Call {JSONObject run(RequestScope scope) throws Exception;}
    private interface Result {void accept(JSONObject data);}
    private static final class AccessDenied extends SecurityException {
        final String action;
        AccessDenied(String action){this.action=action;}
    }
    private boolean sessionRejected(RequestScope scope,AccessDenied denied){
        if("me".equals(denied.action))return true;
        // Confirm the current cookie through the existing read-only account route.
        // A rejected operation is never replayed.
        try{
            Object member=http(scope,"me",null).opt("user_id");
            return member instanceof String&&!scope.member.equals(member);
        }catch(AccessDenied expired){
            return true;
        }catch(Exception unconfirmed){
            return false;
        }
    }
    private void request(Call call,Result result){
        request(call,result,"连接未完成，请稍后重试。");
    }
    private void request(Call call,Result result,String error){
        if(busy)return;
        RequestScope scope=new RequestScope();
        busy=true;ui.text(feedback,"正在连接…");
        network.submit(()->{
            try{
                // A queued logout still revokes the captured old session, never a new one.
                if(!scope.logout&&!scope.current())return;
                JSONObject data=call.run(scope);
                runOnUiThread(()->{
                    if(!scope.live())return;
                    busy=false;feedback.setText("");
                    if(scope.nextMember!=null){
                        cookies=scope.loginJar;proof=scope.nextProof;account=scope.nextMember;
                    }
                    result.accept(data);
                });
            }catch(SecurityException denied){
                boolean remote=denied instanceof AccessDenied;
                boolean returnToLogin=scope.logout||scope.member!=null
                    &&(!remote||scope.current()&&sessionRejected(scope,(AccessDenied)denied));
                runOnUiThread(()->{
                    if(!scope.live())return;
                    busy=false;
                    if(recoveryOpen){ui.text(feedback,"请检查验证码及邮箱后重试。");return;}
                    if(returnToLogin)login();
                    ui.text(feedback,scope.member!=null&&!returnToLogin
                        ?"本次操作未获授权，请核对权限后重试。":"请核对账号、密码或重新登录。");
                });
            }catch(Exception failure){
                runOnUiThread(()->{
                    if(!scope.live())return;
                    busy=false;
                    if(signingOut)login();
                    ui.text(feedback,error);
                });
            }
        });
    }
    private JSONObject http(RequestScope scope,String action,JSONObject input)throws Exception{
        if(!scope.current()&&!(scope.logout&&"logout".equals(action)))throw new IOException();
        CookieManager cookies=scope.loginJar!=null?scope.loginJar:scope.jar;
        String proof=scope.loginJar!=null?null:scope.csrf,account=scope.member;
        boolean catalog=action.equals("catalog");
        URI uri=new URI(catalog?ORIGIN+"/api/public/saas/catalog/v1":ORIGIN+"/customer/center/api/"+action);
        HttpsURLConnection c=(HttpsURLConnection)uri.toURL().openConnection();
        try{
            c.setConnectTimeout(12000);c.setReadTimeout(15000);c.setInstanceFollowRedirects(false);
            c.setRequestProperty("Origin",ORIGIN);c.setRequestProperty("Accept","application/json");
            c.setUseCaches(false);
            if(!catalog && proof!=null)c.setRequestProperty("X-CSRF-Token",proof);
            if(action.equals("wallet_order")||action.equals("native_conversation")){
                if(account==null || proof==null || input==null)throw new SecurityException();
                c.setRequestProperty("X-Desktop-Account",account);
                if(action.equals("native_conversation"))c.setReadTimeout(65000);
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
            if(!catalog && (status==401||status==403))throw new AccessDenied(action);
            if(status!=200)throw new IOException("Unexpected account response");
            if(!scope.current())throw new IOException();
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
