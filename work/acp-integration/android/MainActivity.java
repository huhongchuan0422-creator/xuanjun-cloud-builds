package com.xuanjun.enterprise;

import android.app.*;
import android.os.Bundle;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.text.InputType;
import android.view.*;
import android.widget.*;
import org.json.*;
import java.net.URL;
import javax.net.ssl.HttpsURLConnection;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.UUID;
import java.time.*;
import java.util.Locale;
import java.util.HashMap;
import java.util.HashSet;
import android.text.Editable;
import android.text.TextWatcher;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.widget.ImageView;
import com.xuanjun.mobile.CenterApi;
import com.xuanjun.mobile.UiLanguage;
import java.util.concurrent.*;
import java.util.function.BiFunction;
import java.util.function.BooleanSupplier;
import java.util.function.Function;

/** Activity-local, already-authorized snapshots only. No remote calls on the UI thread. */
final class TrademarkSources {
    private static final class Binding {
        final BiFunction<String,String,Function<String,String>> text,image;
        Binding(BiFunction<String,String,Function<String,String>> text,
                BiFunction<String,String,Function<String,String>> image){
            this.text=text;
            this.image=image;
        }
    }
    private volatile Binding binding;

    void bind(BiFunction<String,String,Function<String,String>> text,
              BiFunction<String,String,Function<String,String>> image){
        binding=text==null&&image==null?null:new Binding(text,image);
    }

    Function<String,String> resolve(boolean visual,String order,String scope,BooleanSupplier active){
        Binding grant=binding;
        if(grant==null)return null;
        BiFunction<String,String,Function<String,String>> source=visual?grant.image:grant.text;
        if(source==null||order==null||order.trim().isEmpty()||scope==null||scope.trim().isEmpty()||!active.getAsBoolean())return null;
        Function<String,String> snapshot=source.apply(order,scope);
        BooleanSupplier valid=()->binding==grant&&active.getAsBoolean();
        if(snapshot==null||!valid.getAsBoolean())return null;
        return raw->{
            if(!valid.getAsBoolean()||raw==null||raw.length()>8192)return null;
            try{
                JSONObject q=new JSONObject(raw);
                if(!"risk".equals(q.opt("action"))||!"trademark".equals(q.opt("service"))||
                    !scope.equals(q.opt("scope"))||q.has("reference")&&!order.equals(q.opt("reference"))||
                    !Boolean.TRUE.equals(q.opt("consent"))||visual!=q.has("gray64"))return null;
                String reply=snapshot.apply(raw);
                return valid.getAsBoolean()?reply:null;
            }catch(JSONException|RuntimeException unavailable){return null;}
        };
    }
}

public final class MainActivity extends EnterpriseAccountViews {
    final TrademarkSources trademarkSources=new TrademarkSources();
    private final com.xuanjun.assist.FreefallCapture.Session screenAssist = new com.xuanjun.assist.FreefallCapture.Session();
    private volatile int screenAttempt;
    private boolean screenHostStarted;
    private String screenChat;
    private ImageView localPreview;
    private void clearPreview(){
        if(localPreview==null)return;
        localPreview.setVisibility(View.GONE);
        localPreview.setImageDrawable(null);
        if(localPreview.getParent() instanceof ViewGroup)((ViewGroup)localPreview.getParent()).removeView(localPreview);
        localPreview=null;
    }
    private void stopViewing(){
        screenAttempt++;
        clearPreview();
        screenAssist.stop(this);
    }
    private void startViewing(){
        if(!screenHostStarted||screenAssist.active()||screenChat==null||!screenChat.equals(lastBusinessChat)||
           externalRoom(screenChat)||guest||token==null||memberKey==null||memberKey.isEmpty()||calls.inCall()){
            ui.text(status,"请在当前已授权的企业对话中单独开启看屏。");return;
        }
        final int opened=epoch;
        final String member=memberKey,org=materialTenant,chat=screenChat;
        if(org==null||org.isEmpty()){ui.text(status,"请先核对企业账号。");return;}
        new AlertDialog.Builder(this).setTitle("仅授权看屏")
            .setMessage("仅在本机预览系统授权范围内的画面。未连接远端，不上传、不保存，不允许点击或输入。请避开敏感内容。离开此页或切到后台即停止。")
            .setNegativeButton("取消",null).setPositiveButton("继续授权",(d,i)->{
                if(!screenHostStarted||opened!=epoch||screenAssist.active()||guest||token==null||!member.equals(memberKey)||
                   !org.equals(materialTenant)||!chat.equals(screenChat)||externalRoom(chat)||calls.inCall())return;
                final int attempt=++screenAttempt;
                clearPreview();
                ImageView preview=new ImageView(this);
                preview.setSaveEnabled(false);preview.setScaleType(ImageView.ScaleType.FIT_CENTER);
                preview.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
                preview.setVisibility(View.GONE);localPreview=preview;
                panel.addView(preview,-1,Math.min(dp(230),getResources().getDisplayMetrics().heightPixels/3));
                java.util.function.BooleanSupplier allowed=()->attempt==screenAttempt&&opened==epoch&&
                    token!=null&&!guest&&member.equals(memberKey)&&org.equals(materialTenant)&&chat.equals(screenChat);
                ui.text(status,"等待系统授权，仅限本机看屏。");
                try{
                    screenAssist.ask(this,com.xuanjun.assist.FreefallCapture.localView(allowed,(width,height)->{
                        if(allowed.getAsBoolean()&&screenAssist.active()&&localPreview==preview){
                            preview.setVisibility(View.VISIBLE);
                            ui.text(status,"本机实时预览（{0} × {1}），未连接远端。",String.valueOf(width),String.valueOf(height));
                        }
                    },()->{
                        if(attempt==screenAttempt&&opened==epoch){clearPreview();ui.text(status,"看屏已停止，未连接远端。");}
                    },preview));
                }catch(IllegalStateException unavailable){
                    clearPreview();
                    ui.text(status,"暂时无法开启看屏，请先停止其他协助。");
                }
            }).show();
    }
    private final MeetingController calls=new MeetingController(this,()->ui,(chat,text)->{
        if(!MeetingController.putSelection(this.chatDrafts,chat,text))return false;
        open(chat);
        return true;
    });
    @Override public void onRequestPermissionsResult(int code,String[] permissions,int[] results){
        super.onRequestPermissionsResult(code,permissions,results);
        if(code==745)calls.permission(results.length>0&&results[0]==0);
    }
    private final ExecutorService worker=Executors.newSingleThreadExecutor();
    private final ExecutorService answerStreams=Executors.newFixedThreadPool(3);
    private LinearLayout chatFooter,chatHeader;
    private LinearLayout workspaceRoot;
    private int safeTop,safeBottom,safeLeft,safeRight,loginGestureBottom;
    private boolean loginPage;
    private void applySafeArea(){
        // The login artwork is already spaced above and below the form.
        workspaceRoot.setPadding(safeLeft,loginPage?0:safeTop,safeRight,
            loginPage?Math.max(safeBottom,loginGestureBottom):safeBottom);
    }
    private String token,company,memberKey;
    private boolean localContent;
    private final ScheduledExecutorService relay=Executors.newSingleThreadScheduledExecutor();
    private ScheduledFuture<?> serving;
    private Bitmap companyLogo;
    private boolean administrator,guest,canReadBills;
    private JSONArray projects=new JSONArray(),rooms=new JSONArray();
    private final HashMap<String,String> chatDrafts=new HashMap<>();
    private final HashMap<String,String> sectionRooms=new HashMap<>();
    private final HashMap<String,String> sectionIdsByChat=new HashMap<>();
    private EnterpriseDrawer.Position drawerPosition=new EnterpriseDrawer.Position();
    private final java.util.LinkedHashMap<String,String> sectionNames=new java.util.LinkedHashMap<>();
    private String chatAiName="";
    private boolean nativeDetail;
    private String lastBusinessChat;
    private Dialog walletPreview;
    private final HashSet<String> optimizationDrafts=new HashSet<>();
    private final HashMap<String,String> optimizationInputs=new HashMap<>();
    private final HashMap<String,String> orderRequests=new HashMap<>();
    private volatile int epoch;
    private ChatTurn currentTurn;
    // A page can start another reply while an older stream is still draining.
    // Capture the local grant on the UI thread and check it there on every delivery.
    private final class ChatTurn {
        final int page=epoch;
        final String bearer=token,member=memberKey,tenant=materialTenant,chat,section,project;
        final boolean admin=administrator,visitor=guest,external;
        final EditText editor;
        final JSONObject room,projectRow;
        final Object roomGrant,projectGrant;
        ChatTurn(String chat,EditText editor){
            this.chat=chat;this.editor=editor;
            section=sectionIdsByChat.get(chat);external=externalRoom(chat);
            room=roomForTurn();project=room==null?null:room.optString("project");
            projectRow=projectForTurn();
            roomGrant=room==null?null:room.opt("grantRevision");
            projectGrant=projectRow==null?null:projectRow.opt("grantRevision");
        }
        private JSONObject roomForTurn(){
            for(int i=0;i<rooms.length();i++){
                JSONObject item=rooms.optJSONObject(i);
                if(item!=null&&chat.equals(item.opt("id")))return item;
            }
            return null;
        }
        private JSONObject projectForTurn(){
            if(project==null||project.isEmpty())return null;
            for(int i=0;i<projects.length();i++){
                JSONObject item=projects.optJSONObject(i);
                if(item!=null&&project.equals(item.opt("id")))return item;
            }
            return null;
        }
        boolean valid(){
            return page==epoch&&editor==currentChatInput&&bearer!=null&&bearer.equals(token)
                &&java.util.Objects.equals(member,memberKey)&&java.util.Objects.equals(tenant,materialTenant)
                &&admin==administrator&&visitor==guest&&external==externalRoom(chat)
                &&room==roomForTurn()&&(room==null||(project.equals(room.optString("project"))
                    &&java.util.Objects.equals(roomGrant,room.opt("grantRevision"))))
                &&projectRow==projectForTurn()&&(projectRow==null||
                    java.util.Objects.equals(projectGrant,projectRow.opt("grantRevision")))
                &&java.util.Objects.equals(section,sectionIdsByChat.get(chat))
                &&(section==null||(!section.isEmpty()&&sectionNames.containsKey(section)&&sectionRooms.containsKey(chat)));
        }
        boolean latest(){
            if(currentTurn!=this)return false;
            if(valid())return true;
            currentTurn=null;
            return false;
        }
    }
    private int materialPicker=0x6e00;
    private int pendingMaterial=-1;
    private java.util.function.Consumer<android.net.Uri> materialSelected;
    private Runnable checkoutReturn;
    private static final int PICK_ATTACHMENT=41;
    private static final int SAVE_ATTACHMENT=42;
    private String attachmentChat;
    private int attachmentEpoch;
    private JSONObject saveAttachment;

    interface Result { void accept(JSONObject value) throws JSONException; }
    private static final int BODY_SP=13, SECTION_SP=15, DIALOG_SP=17, PAGE_SP=19;
    private static <T extends TextView> T internalText(T text,int sp){
        text.setTextSize(sp);
        text.setTypeface(Typeface.DEFAULT,sp==BODY_SP?Typeface.NORMAL:Typeface.BOLD);
        text.setLetterSpacing(0f);
        return text;
    }
    private TextView label(String title, int size){
        TextView text=new TextView(this);
        text.setText(title);
        if(company==null)text.setTextSize(size);
        else internalText(text,size>=20?PAGE_SP:size>=17?SECTION_SP:BODY_SP);
        if(nativeDetail)text.setTextSize(size>=17?16:14);
        text.setTextColor(Color.rgb(20,49,83));
        text.setPadding(0,dp(10),0,dp(10));panel.addView(text);return text;
    }
    private EditText field(String hint, boolean secret){
        EditText input=new EditText(this);input.setHint(hint);
        input.setSingleLine(true);input.setMinHeight(dp(52));
        if(secret)input.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
        if(company!=null)internalText(input,BODY_SP);
        if(nativeDetail){
            input.setTextSize(16);input.setTextColor(0xff142640);input.setMinHeight(dp(46));
            input.setPadding(dp(10),dp(6),dp(10),dp(6));input.setBackground(rounded(Color.WHITE,0xffcfdef7));
            LinearLayout.LayoutParams spacing=new LinearLayout.LayoutParams(-1,-2);
            spacing.topMargin=dp(8);input.setLayoutParams(spacing);
        }
        panel.addView(input);return input;
    }
    private Button button(String title, View.OnClickListener listener){
        Button b=new Button(this);if(company!=null)internalText(b,BODY_SP);b.setText(title);b.setAllCaps(false);
        b.setTextColor(Color.rgb(7,77,174));b.setMinHeight(dp(48));
        if(nativeDetail){
            b.setTextSize(15);b.setMinimumHeight(dp(44));b.setMinHeight(dp(44));b.setPadding(dp(10),dp(6),dp(10),dp(6));
            b.setStateListAnimator(null);b.setElevation(0);b.setBackground(rounded(Color.WHITE,0xffcfdef7));
            LinearLayout.LayoutParams spacing=new LinearLayout.LayoutParams(-1,-2);
            spacing.topMargin=dp(10);b.setLayoutParams(spacing);
        }
        b.setOnClickListener(v->{if(!busy)listener.onClick(v);});panel.addView(b);return b;
    }
    private void labelCopy(String key,int size,Object... values){ui.text(label(key,size),key,values);}
    private void labelCopy(java.util.function.Supplier<String> value,int size){ui.text(label("",size),value);}
    private EditText fieldCopy(String key,boolean secret){EditText input=field(key,secret);ui.hint(input,key);return input;}
    private void buttonCopy(String key,View.OnClickListener listener){ui.text(button(key,listener),key);}
    private void pageCopy(String key){page(key,true);}
    private void page(String title){page(title,false);}
    private void page(String title,boolean localized){
        if(screenChat!=null){stopViewing();screenChat=null;}
        closeWalletPreview();
        nativeDetail=false;
        loginPage=false;applySafeArea();
        currentTurn=null;currentChatInput=null;chatFooter.removeAllViews();chatHeader.removeAllViews();
        panel.setPadding(dp(20),dp(32),dp(20),dp(36));
        if(serving!=null)serving.cancel(true);
        checkoutReturn=null;
        if(materialSelected!=null)materialSelected.accept(null);
        materialSelected=null;pendingMaterial=-1;
        closeBusiness();epoch++;panel.removeAllViews();
        ((ScrollView)panel.getParent()).setFillViewport(false);
        ((ScrollView)panel.getParent()).setBackgroundColor(Color.WHITE);
        logoDraft=null;coverDraft=null;logoPending=null;coverPending=null;brandEpoch=-1;
        if(company!=null){
            LinearLayout brand=new LinearLayout(this);
            brand.setGravity(android.view.Gravity.CENTER_VERTICAL);
            brand.setPadding(0,dp(8),0,dp(8));
            if(companyLogo!=null){
                ImageView logo=new ImageView(this);
                logo.setImageBitmap(companyLogo);
                logo.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
                LinearLayout.LayoutParams icon=new LinearLayout.LayoutParams(dp(40),dp(40));
                icon.setMarginEnd(dp(8));
                brand.addView(logo,icon);
            }
            TextView name=new TextView(this);
            name.setText(company);
            name.setTextSize(title.equals(company)?23:16);
            name.setTextColor(Color.rgb(20,49,83));
            brand.addView(name,new LinearLayout.LayoutParams(0,LinearLayout.LayoutParams.WRAP_CONTENT,1));
            panel.addView(brand);
        }
        if(!title.equals(company)){
            if(localized)labelCopy(title,23);else label(title,23);
        }
        status=new TextView(this);status.setTextColor(Color.rgb(151,50,20));
        if(company!=null)internalText(status,BODY_SP);
        panel.addView(status);
        ((ScrollView)panel.getParent()).scrollTo(0,0);
    }
    private void chooseOptimization(String chat,EditText input){
        LinearLayout content=new LinearLayout(this);
        content.setOrientation(LinearLayout.VERTICAL);
        content.setPadding(dp(16),dp(10),dp(16),dp(18));
        android.widget.FrameLayout heading=new android.widget.FrameLayout(this);
        TextView title=new TextView(this);
        ui.text(title,"功能优化");internalText(title,DIALOG_SP);
        title.setGravity(Gravity.CENTER);title.setTextColor(Color.rgb(20,49,83));
        heading.addView(title,new android.widget.FrameLayout.LayoutParams(-1,dp(48)));
        Button close=new Button(this);
        close.setText("×");close.setTextSize(22);
        close.setContentDescription("关闭功能优化");
        heading.addView(close,new android.widget.FrameLayout.LayoutParams(dp(48),dp(48),Gravity.END));
        content.addView(heading);
        LinearLayout choices=new LinearLayout(this);
        content.addView(choices);
        AlertDialog dialog=ui.dialog(this).setView(content).create();
        close.setOnClickListener(view->dialog.dismiss());
        for(String label:new String[]{"优化现有功能","新增功能"}){
            Button option=internalText(new Button(this),BODY_SP);
            option.setText(label);option.setAllCaps(false);option.setMinHeight(dp(52));
            LinearLayout.LayoutParams size=new LinearLayout.LayoutParams(0,dp(60),1);
            size.setMargins(dp(3),dp(8),dp(3),0);
            choices.addView(option,size);
            option.setOnClickListener(view->{
                if(input.length()>0)input.append("\n");
                input.append(label+"\n");
                optimizationDrafts.add(chat);
                dialog.dismiss();
                input.requestFocus();
            });
        }
        dialog.setCanceledOnTouchOutside(true);
        dialog.show();
    }
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        ui=new UiLanguage(this);
        com.xuanjun.mobile.ClientUpdates.attach(this,()->busy||screenAssist.active()||activeFlowView!=null||materialDrafts.hasPendingText()||calls.inCall()||checkoutReturn!=null||!chatDrafts.isEmpty()||!optimizationInputs.isEmpty()||logoPending!=null||coverPending!=null);
        ScrollView scroll=new ScrollView(this);
        scroll.setBackgroundColor(Color.WHITE);
        panel=new LinearLayout(this);panel.setOrientation(LinearLayout.VERTICAL);
        panel.setPadding(dp(20),dp(32),dp(20),dp(36));
        scroll.addView(panel);
        LinearLayout workspace=new LinearLayout(this);workspace.setOrientation(LinearLayout.VERTICAL);
        workspaceRoot=workspace;
        if(android.os.Build.VERSION.SDK_INT>=35){
            workspace.setOnApplyWindowInsetsListener((v,insets)->{
                android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
                safeTop=safe.top;safeBottom=safe.bottom;safeLeft=safe.left;safeRight=safe.right;
                loginGestureBottom=insets.getInsets(WindowInsets.Type.mandatorySystemGestures()).bottom;
                applySafeArea();return insets;
            });
        }
        workspace.setBackgroundColor(Color.WHITE);
        chatHeader=new LinearLayout(this);chatHeader.setOrientation(LinearLayout.VERTICAL);
        chatFooter=new LinearLayout(this);chatFooter.setOrientation(LinearLayout.VERTICAL);
        workspace.addView(chatHeader,-1,-2);workspace.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        workspace.addView(chatFooter,-1,-2);setContentView(workspace);login();
    }
    @Override public void onConfigurationChanged(android.content.res.Configuration config){
        super.onConfigurationChanged(config);
        ui.update(config);
    }
    @Override protected void onStart(){super.onStart();screenHostStarted=true;}
    @Override protected void onStop(){
        screenHostStarted=false;
        if(screenAssist.active()&&!screenAssist.awaitingConsent()){
            stopViewing();
            if(screenChat!=null)ui.text(status,"应用已切到后台，看屏已停止。");
        }
        super.onStop();
    }
    @Override protected void onDestroy(){closeWalletPreview();stopViewing();
        if(materialSelected!=null)materialSelected.accept(null);
        closeBusiness();materialDrafts.clear();calls.destroy();
        epoch++;token=null;relay.shutdownNow();worker.shutdownNow();answerStreams.shutdownNow();super.onDestroy();
    }
    @Override protected void onResume(){
        super.onResume();
        Runnable pending=checkoutReturn;
        checkoutReturn=null;
        if(pending!=null)pending.run();
        else if(activeLink!=null&&!busy&&administrator&&token!=null){
            BusinessLink link=activeLink;
            send("services",fresh->{
                if(link==activeLink)link.recheckOnResume(fresh);
            });
        }
    }
    private void send(String action,Result result,String... args){
        sendWithFailure(action,result,null,args);
    }
    private void sendWithFailure(String action,Result result,Runnable failed,String... args){
        sendWithFailure(null,action,result,failed,args);
    }
    private void sendWithFailure(ChatTurn turn,String action,Result result,Runnable failed,String... args){
        if(busy){
            if(failed!=null)failed.run();
            return;
        }
        busy=true;int current=epoch;String bearer=token;
        ui.text(status,"正在连接…");
        worker.submit(()->{
            try{
                JSONObject data=com.xuanjun.mobile.CenterApi.post(false,bearer,action,args);
                runOnUiThread(()->{
                    if(current!=epoch)return;
                    busy=false;
                    if(turn!=null&&!turn.latest())return;
                    status.setText("");
                    if("services".equals(action)&&administrator)
                        materialDrafts.reconcileOrders(materialTenant,memberKey,data.optJSONArray("items"));
                    try{result.accept(data);}catch(JSONException invalid){
                        ui.text(status,"服务数据不完整，请刷新。");
                        if(failed!=null)failed.run();
                    }
                });
            }catch(Exception failure){
                boolean rejected=failure instanceof com.xuanjun.mobile.CenterApi.AccessDenied;
                boolean returnToLogin=rejected&&!action.startsWith("enterprise_reset_")
                        &&(bearer==null||"me".equals(action)||enterpriseSessionDenied(bearer));
                runOnUiThread(()->{
                    if(current!=epoch)return;
                    busy=false;
                    if(turn!=null&&!turn.latest())return;
                    if(action.startsWith("enterprise_reset_")){
                        ui.text(status,"重设未完成，请核对邮箱和验证码后重试。");
                    }else if(returnToLogin){
                        login();ui.text(status,"请核对账号、密码和访问权限。");
                    }else if(rejected){
                        ui.text(status,"本次操作未获授权，请核对权限后重试。");
                        if(failed!=null)failed.run();
                    }else{
                        ui.text(status,"请求未确认，请检查网络并刷新核对。");
                        if(failed!=null)failed.run();
                    }
                });
            }
        });
    }
    private boolean enterpriseSessionDenied(String bearer){
        // The existing API uses the same status for business denials and expired sessions.
        // Confirm through the member profile only; never repeat the original operation.
        try{
            com.xuanjun.mobile.CenterApi.post(false,bearer,"me",new String[0]);
        }catch(com.xuanjun.mobile.CenterApi.AccessDenied expired){
            return true;
        }catch(Exception unconfirmed){
            // Keep the in-progress page when the session check is inconclusive.
        }
        return false;
    }
    @Override void login(){
        screenAssist.stop(this);
        calls.logout();
        chatDrafts.clear();
        materialDrafts.clear();
        materialTenant=null;
        sectionNames.clear();sectionRooms.clear();lastBusinessChat=null;chatAiName="";
        sectionIdsByChat.clear();drawerPosition=new EnterpriseDrawer.Position();
        optimizationDrafts.clear();
        optimizationInputs.clear();
        orderRequests.clear();
        companyLogo=null;brandLogin=null;administrator=false;
        token=null;company=null;projects=new JSONArray();rooms=new JSONArray();
        page("");
        loginPage=true;applySafeArea();
        loginForm();
        status.setOnClickListener(v->{
            if(!busy&&token==null&&status.length()>0){
                page("");panel.removeAllViews();
                new EnterprisePages(this,ui,workspaceData(),key->{if("login".equals(key))login();},
                        chatHeader,panel,chatFooter,"login-help");
            }
        });
    }
    @Override void clearAccount(){trademarkSources.bind(null,null);materialDrafts.clear();materialTenant=null;page("");}
    @Override void onSignIn(EditText account,EditText password){
            if(busy)return;
            String login=account.getText().toString().trim();
            String secret=password.getText().toString();
            if(login.isEmpty()||secret.isEmpty()){ui.text(status,"请输入账号和密码。");return;}
            password.setText("");
            send("login",reply->{
                token=reply.getString("token");
                if(reply.getBoolean("changeRequired"))changePassword(true);
                else send("me",profile->{
                    applyCompany(profile,login);
                    materialDrafts.clear();
                    materialTenant=profile.opt("org") instanceof String?profile.getString("org"):null;
                    memberKey=profile.optString("id");
                    localContent=profile.optBoolean("localContent");
                    administrator="admin".equals(profile.getString("role"));
                    guest="guest".equals(profile.getString("role"));
                    canReadBills=profile.optBoolean("canReadBills");
                    if(localContent)calls.login(token);
                    history(true);
                });
            },"login",login,"password",secret);
    }
    @Override void resetCode(EditText user,EditText code){
            String address=user.getText().toString().trim();
            if(!android.util.Patterns.EMAIL_ADDRESS.matcher(address).matches()){ui.text(status,"请输入完整邮箱。");return;}
            code.setText("");
            send("enterprise_reset_request",ok->ui.text(status,"如该邮箱可用于找回密码，请查收验证码。"),"email",address);
    }
    @Override void resetPassword(EditText user,EditText code,EditText first,EditText repeat){
            String address=user.getText().toString().trim(),digits=code.getText().toString().trim(),value=first.getText().toString();
            if(!android.util.Patterns.EMAIL_ADDRESS.matcher(address).matches()){ui.text(status,"请输入完整邮箱。");return;}
            if(!digits.matches("[0-9]{6}")){ui.text(status,"请输入六位邮箱验证码。");return;}
            if(value.length()<12||value.length()>128||!value.equals(repeat.getText().toString())){
                ui.text(status,"请核对新密码长度及两次输入。");return;
            }
            send("enterprise_reset_verify",verified->{
                String ticket=verified.getString("ticket");code.setText("");
                send("enterprise_reset_complete",done->{
                    if(!done.getBoolean("reset"))throw new JSONException("Reset not confirmed");
                    first.setText("");repeat.setText("");
                    resetDone();
                },"ticket",ticket,"password",value);
            },"email",address,"code",digits);
    }
    private void changePassword(boolean firstLogin){changePassword(firstLogin,"");}
    private void changePassword(boolean firstLogin,String proposed){
        if(firstLogin){firstPassword(()->send("logout",reply->login()),this::savePassword);return;}
        hostControls("password");EditText old=fieldCopy("当前密码",true);
        EditText fresh=fieldCopy("新密码 · 至少 12 个字符",true),repeat=fieldCopy("确认新密码",true);
        fresh.setText(proposed);
        buttonCopy("保存并重新登录",v->savePassword(old,fresh,repeat));buttonCopy("返回设置",v->settings());
    }
    private void savePassword(EditText old,EditText fresh,EditText repeat){
        if(busy)return;
            String value=fresh.getText().toString();
            if(value.trim().length()<12||!value.equals(repeat.getText().toString())||value.equals(old.getText().toString())){
                ui.text(status,"请核对新密码长度及两次输入。");return;
            }
            send("password",reply->{
                old.setText("");fresh.setText("");repeat.setText("");
                login();ui.text(status,"密码已更新，请重新登录。");
            },"current",old.getText().toString(),"new",value);
    }
    private void history(){history(false);}
    private void history(boolean afterLogin){
        if(guest){historyList(afterLogin);return;}
        page(company);
        send("chat_list",result->{
            EnterprisePages.Data data=workspaceData();
            rooms=result.getJSONArray("chats");projects=result.getJSONArray("projects");
            sectionRooms.clear();sectionNames.clear();sectionIdsByChat.clear();
            for(int i=0;i<rooms.length();i++){
                JSONObject room=rooms.getJSONObject(i);
                data.rooms.put("room:"+room.getString("id"),room.getString("title"));
            }
            JSONArray sections=result.optJSONArray("sections");
            for(int i=0;sections!=null&&i<sections.length();i++){
                JSONObject section=sections.getJSONObject(i);
                data.sections.put("section:"+section.getString("id"),section.getString("title"));
                sectionNames.put(section.getString("id"),section.getString("title"));
                if(!section.isNull("chat"))bindSectionRoom(section.getString("id"),section.getString("chat"),section.getString("title"));
            }
            send("my_applications",reply->{
                JSONArray apps=reply.getJSONArray("applications");
                for(int i=0;i<apps.length();i++){
                    JSONObject app=apps.getJSONObject(i);
                    if(app.optBoolean("active")||"buyout".equals(app.optString("mode")))
                        data.apps.put("application:"+i,app.getString("name"));
                }
                if(!administrator){renderPage("project",data);return;}
                send("services",response->{
                    JSONObject prices=response.optJSONObject("prices"),fx=response.optJSONObject("unitUsdtQuotes");
                    JSONArray items=response.optJSONArray("items");
                    for(int i=0;items!=null&&i<items.length();i++){
                        JSONObject item=items.getJSONObject(i);
                        String key=item.optString("service");
                        if(!item.isNull("submitted")&&!item.isNull("reference")){
                            String ref=item.getString("reference");
                            data.submitted.put(ref,new String[]{key,item.optString("title",item.optString("subject",ref)),
                                "平台已收件 · "+serviceTime(item.getLong("submitted"))});
                        }
                        if("available".equals(item.optString("state"))&&item.optLong("remaining")>0){
                            data.counts.put(key,data.counts.getOrDefault(key,0L)+item.optLong("remaining"));
                            data.granted.add(key);
                        }else if("geo".equals(key)&&"active".equals(item.optString("state"))){
                            data.granted.add(key);
                            if(!item.isNull("expires"))data.serviceWindow=serviceTime(item.getLong("expires"))+" 到期";
                        }
                    }
                    for(String code:new String[]{"patent","copyright","trademark","geo","maintenance"}){
                        long amount=prices==null?0:prices.optLong(code);
                        if(amount<=0)continue;
                        data.prices.put(code,amount);
                        String per=code.equals("geo")||code.equals("maintenance")?"/30天":"/件";
                        String base=(amount%100==0?"¥"+amount/100:yuan(amount))+per;
                        String quote=fx==null?"":fx.optString(code,"");
                        if(quote.matches("[0-9]+[.][0-9]{2}"))base+="\n≈ "+quote+" USDT"+per;
                        data.quotes.put(code,base);
                        data.quotes.put(checkoutRoute(code),yuan(amount)+(quote.matches("[0-9]+[.][0-9]{2}")?" ≈ "+quote+" USDT":""));
                        if("maintenance".equals(code))data.quotes.put("base",base.replace("\n"," "));
                    }
                    renderPage("project",data);
                    if(afterLogin)offerWelcomeGift();
                });
            });
        });
    }
    private EnterprisePages.Data workspaceData(){
        EnterprisePages.Data model=new EnterprisePages.Data();
        model.company=company;model.admin=administrator;model.bills=canReadBills&&!guest;
        return model;
    }
    private static String checkoutRoute(String service){return "copyright".equals(service)?"checkout":"checkout-"+service;}
    private void walletOverview(LocalDate start,LocalDate end,String filter){
        walletOverview(start,end,filter,"project");
    }
    private void walletOverview(LocalDate start,LocalDate end,String filter,String origin){
        if(guest||!canReadBills||memberKey==null||memberKey.isEmpty())return;
        final String owner=memberKey;
        final int generation=epoch;
        send("me",profile->{
            if(generation!=epoch||!owner.equals(memberKey)||!owner.equals(profile.opt("id")))return;
            if(!Boolean.TRUE.equals(profile.opt("canReadBills"))){canReadBills=false;ui.text(status,"管理员尚未开放账单查看权限。");return;}
            send("bills",ledger->{
                if(generation!=epoch||!owner.equals(memberKey)||guest||!canReadBills)return;
                EnterprisePages.Data model=workspaceData();
                JSONObject stored=ledger.optJSONObject("wallet"),plan=ledger.optJSONObject("enterprisePlan");
                if(stored!=null&&"CNY".equals(stored.optString("currency","CNY"))){
                    if(!stored.isNull("availableBalance"))model.balance=yuan(stored.getLong("availableBalance"));
                    if(!stored.isNull("serviceBalance"))model.packageBalance=yuan(stored.getLong("serviceBalance"));
                    if(stored.optString("storedUsdt").matches("[0-9]{1,12}[.][0-9]{2}"))model.usdt=stored.optString("storedUsdt");
                    if(stored.optString("serviceUsdt").matches("[0-9]{1,12}[.][0-9]{2}"))model.packageUsdt=stored.optString("serviceUsdt");
                }
                assetRows(ledger,"storedMovements",model.balances);
                assetRows(ledger,"serviceMovements",model.packageEntries);
                model.couponsKnown=administrator&&assetRows(ledger,"couponMovements",model.coupons);
                if(plan!=null&&plan.optBoolean("issued")&&!plan.isNull("remaining"))model.coupon=yuan(plan.getLong("remaining"));
                model.start=start.toString();model.end=end.toString();model.search=filter;model.walletOrigin=origin;
                JSONArray pending=ledger.optJSONArray("pendingOrders");
                model.hasPending=pending!=null&&pending.length()>0;
                if(administrator)model.walletViews=WalletPresentation.read(profile,ledger,memberKey,null);
                JSONArray entries=ledger.getJSONArray("items");
                for(int i=0;i<entries.length();i++){
                    JSONObject item=entries.getJSONObject(i);
                    String ref=item.getString("reference");String service=CenterApi.service(item.getString("service"));
                    LocalDate date=Instant.ofEpochSecond(item.getLong("occurred")).atZone(ZoneId.of("Asia/Shanghai")).toLocalDate();
                    long sum=item.getLong("billed"),paid=item.getLong("paid"),refund=item.getLong("refunded");
                    String state=refund>0?(refund==paid?"已退款":"部分退款"):paid==sum?"已付款":paid>0?"部分付款":"未付款";
                    String number=WalletPresentation.displayNumber(item,ref);
                    model.ledger.add(new String[]{service,yuan(sum-refund),date+" · "+number+" · "+ui.copy("人民币"),ui.copy(state),ref,number});
                }
                java.util.List<WalletPresentation.Movement> flows=WalletPresentation.movements(ledger,"linkedFlows");
                model.movementsKnown=flows!=null;
                if(flows!=null)for(WalletPresentation.Movement flow:flows){
                    String[] original=model.ledger.stream().filter(row->flow.reference.equals(row[4])).findFirst().orElse(null);
                    if(original==null)continue;
                    LocalDate day=Instant.ofEpochSecond(flow.at).atZone(ZoneId.of("Asia/Shanghai")).toLocalDate();
                    model.movements.add(new String[]{ui.copy(flow.label),signedAmount(flow.delta),
                        day+" · "+original[5]+" · "+ui.copy("人民币"),
                        ui.copy("余额")+" "+(flow.after==null?"—":yuan(flow.after)),flow.reference});
                }
                renderPage("wallet",model);
            },"from",start.toString(),"to",end.toString());
        });
    }
    private String signedAmount(long fen){return (fen<0?"−":"+")+yuan(Math.abs(fen));}
    private boolean assetRows(JSONObject ledger,String key,java.util.List<String[]> target){
        java.util.List<WalletPresentation.Movement> rows=WalletPresentation.movements(ledger,key);
        if(rows==null)return false;
        for(WalletPresentation.Movement row:rows){
            String label=ui.copy(row.label),amount=signedAmount(row.delta);
            // The original order may be outside the date range, or share its amount with another.
            if(("refund".equals(row.kind)||"redeem".equals(row.kind))&&!row.reference.isEmpty())
                target.add(new String[]{label,amount,row.displayNo});
            else target.add(new String[]{label,amount});
        }
        return true;
    }
    private void openLedger(EnterprisePages.Data model,boolean original){
        if(!canReadBills||guest)return;
        try{
            LocalDate start=LocalDate.parse(model.start.replace('/','-')),end=LocalDate.parse(model.end.replace('/','-'));
            if(end.isBefore(start)){ui.text(status,"结束日期不得早于起始日期。");return;}
            if(original)bills(start,end);else walletOverview(start,end,model.search,model.walletOrigin);
        }catch(java.time.format.DateTimeParseException invalid){ui.text(status,"请输入有效日期。");}
    }
    private void closeWalletPreview(){
        Dialog previous=walletPreview;walletPreview=null;
        if(previous!=null)previous.dismiss();
    }
    // Keep the authorized wallet and its current scroll position underneath this read-only view.
    private void previewWalletEntry(WalletPresentation offers,String reference){
        if(offers==null||busy||guest||!administrator||!canReadBills||token==null||walletPreview!=null)return;
        WalletPresentation.Quote order=reference==null?null:offers.orders.get(reference);
        if(reference==null?offers.limit<=0:order==null)return;
        EnterprisePages.Data model=workspaceData();model.walletViews=offers;model.customQuote=order;
        showWalletSheet(model,order==null?"recharge":"checkout-custom");
    }
    private void showWalletSheet(EnterprisePages.Data model,String surface){
        if(busy||guest||!administrator||!canReadBills||token==null||walletPreview!=null)return;
        final int current=epoch;
        final String actor=memberKey;
        if(actor==null||actor.isEmpty())return;
        final Dialog window=new Dialog(this,android.R.style.Theme_Material_Light_NoActionBar);
        model.previewActive=()->walletPreview==window&&window.isShowing()&&current==epoch&&
            actor.equals(memberKey)&&token!=null&&administrator&&canReadBills&&!guest&&!isFinishing()&&!isDestroyed();
        LinearLayout root=new LinearLayout(this),header=new LinearLayout(this),content=new LinearLayout(this),footer=new LinearLayout(this);
        for(LinearLayout view:new LinearLayout[]{root,header,content,footer})view.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(Color.WHITE);root.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        if(android.os.Build.VERSION.SDK_INT>=35)root.setOnApplyWindowInsetsListener((v,insets)->{
            android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
            v.setPadding(safe.left,safe.top,safe.right,safe.bottom);return insets;
        });
        ScrollView viewport=new ScrollView(this);viewport.addView(content);
        root.addView(header,-1,-2);root.addView(viewport,new LinearLayout.LayoutParams(-1,0,1));root.addView(footer,-1,-2);
        new EnterprisePages(this,ui,model,action->{
            // No order creation, consent, provider navigation or network refresh in these views.
            if(walletPreview==window)closeWalletPreview();
        },header,content,footer,surface);
        window.setContentView(root);window.setOnDismissListener(v->{if(walletPreview==window)walletPreview=null;});
        walletPreview=window;window.show();window.getWindow().setLayout(-1,-1);
    }
    private void renderPage(String name,EnterprisePages.Data data){
        if(!administrator&&EnterpriseDisplayState.adminPage(name)){
            ui.text(status,"无权进入此设置");return;
        }
        page("");panel.removeAllViews();
        final int opened=epoch;
        data.submit=(key,value)->{
            if(busy||guest||token==null||opened!=epoch||!name.equals(key))return;
            switch(key){
                case "profile":settingsDetails(value);break;
                case "password":changePassword(false,value);break;
                case "urgent":case "feedback":feedback(value);break;
                case "enterprise-info":if(administrator)send("me",entry->brandEditor(entry,value));break;
                case "lookup":if(administrator)services("query");break;
                case "checkout-seats":
                    if(!administrator)return;
                    if(!value.matches("[1-9][0-9]{0,4}|100000")){ui.text(status,"席位数量无效");return;}
                    seatQuote(value,data.seatInput);break;
                case "languages":chooseLanguage();break;
                default:ui.text(status,"当前入口尚未接通。");
            }
        };
        new EnterprisePages(this,ui,data,key->{
            if(opened==epoch&&name.equals("screen-assist")&&key.equals("stop-screen")){
                stopViewing();ui.text(status,"看屏已停止。");return;
            }
            if(busy||guest||token==null||opened!=epoch)return;
            if(name.equals("screen-assist")){
                if(key.equals("view-screen")){startViewing();return;}
                if(key.equals("operate-screen")){
                    ui.text(status,"当前仅支持本机看屏，未授权点击或输入。");return;
                }
                if(key.equals("drawer")&&screenAssist.active()){stopViewing();ui.text(status,"看屏已停止。");}
            }
            if(name.equals("wallet")&&key.equals("recharge")){
                previewWalletEntry(data.walletViews,null);return;
            }
            if(name.equals("wallet")&&key.startsWith("checkout-custom:")){
                previewWalletEntry(data.walletViews,key.substring("checkout-custom:".length()));return;
            }
            if(key.startsWith("purchase:")&&administrator&&canReadBills){
                String[] selection=key.substring(9).split(":",-1);
                String service=selection[0];
                boolean ip="copyright".equals(service)||"trademark".equals(service);
                if(ip?(selection.length!=2||!("coupon".equals(selection[1])||"none".equals(selection[1]))):selection.length!=1)return;
                if(!name.equals(service))return;
                long price=data.prices.getOrDefault(service,0L);
                if(price>0)purchase(service,CenterApi.service(service),price,ip?selection[1]:null);
                return;
            }
            if(key.startsWith("room:")&&data.rooms.containsKey(key)){open(key.substring(5));return;}
            if(key.startsWith("case:")&&administrator){
                String[] receipt=data.submitted.get(key.substring(5));
                if(receipt!=null&&name.equals(receipt[0])){
                    if("copyright".equals(name)||"trademark".equals(name)){
                        String ref=key.substring(5);
                        readBusinessProgress(name,ref,(result,latest)->{
                            if(opened!=epoch||!administrator||latest==null)return;
                            data.applicationState=BusinessLink.orderProgress(name,ref,latest,result);
                            data.assignedName=ref;
                            JSONArray refreshed=latest.optJSONArray("items");
                            String orderLabel=ref;
                            int matching=0;
                            for(int i=0;refreshed!=null&&i<refreshed.length();i++){
                                JSONObject row=refreshed.optJSONObject(i);
                                if(row==null||!ref.equals(row.opt("reference")))continue;
                                matching++;
                                if(name.equals(row.opt("service"))&&!row.isNull("submitted")&&
                                    ("available".equals(row.opt("state"))||"submitted".equals(row.opt("state")))){
                                    orderLabel=WalletPresentation.displayNumber(row,ref);
                                    data.assignedName=row.optString("title",orderLabel);
                                }
                            }
                            if(matching!=1)data.assignedName=ref;
                            renderPage("application-progress",data);
                            if(BusinessLink.canListCases(name,ref,latest)){
                                int generation=epoch;
                                final String number=matching==1?orderLabel:ref;
                                buttonCopy("逐件办理进度",v->{
                                    if(generation==epoch&&administrator&&!busy)showIpCases(name,ref,Boolean.TRUE.equals(latest.opt("ipCasesAvailable")),number);
                                });
                            }
                        });
                    }else{
                        data.assignedName=receipt[1];data.applicationState=receipt[2];renderPage("application-progress",data);
                    }
                }
                return;
            }
            if(key.startsWith("application:")){myApplications();return;}
            if(key.startsWith("section:")&&data.sections.containsKey(key)){
                send("section_open",room->{String chat=room.getString("chat");bindSectionRoom(key.substring(8),chat,room.getString("title"));open(chat);},
                    "section",key.substring(8));return;
            }
            if(key.startsWith("edit-section:")&&administrator){
                String id=key.substring(5);
                if(data.sections.containsKey(id))manageSection(id.substring(8),data.sections.get(id));return;
            }
            switch(key){
                case "project":history();break;
                case "optimization":
                    if(lastBusinessChat==null){ui.text(status,"请先打开要优化的对话。");break;}
                    optimizationPage(lastBusinessChat,"optimization");break;
                case "drawer":chatDrawer(null,name);break;
                case "settings":settings();break;
                case "chat":if(lastBusinessChat!=null){open(lastBusinessChat);break;}
                    if(rooms.length()>0){open(rooms.optJSONObject(0).optString("id"));break;}
                case "new-chat":send("chat_new",r->open(r.getString("chat")),"request_id",UUID.randomUUID().toString());break;
                case "section-add":if(administrator)manageSection(null,"");break;
                case "wallet":if(canReadBills){
                    if("bill-detail".equals(name)&&data.walletReturnScroll>=0){
                        int offset=data.walletReturnScroll;
                        data.walletReturnScroll=-1;
                        renderPage("wallet",data);
                        ScrollView viewport=(ScrollView)panel.getParent();
                        viewport.post(()->{if(panel.getParent()==viewport)viewport.scrollTo(0,offset);});
                    }else if(data.start.isEmpty()){LocalDate now=LocalDate.now(ZoneId.of("Asia/Shanghai"));walletOverview(now,now,"",name.equals("settings")?"settings":"project");}
                    else openLedger(data,false);
                }break;
                case "stored-balance":case "service-balance":case "coupon-balance":case "bill-detail":
                    if(canReadBills)renderPage(key,data);break;
                case "filter":openLedger(data,false);break;
                case "pending-orders":openLedger(data,true);break;
                case "patent":case "copyright":case "trademark":case "geo":case "maintenance":
                    if(administrator)renderPage(key,data);break;
                case "query":if(administrator)renderPage("lookup",data);break;
                case "patent-submit":case "copyright-flow":case "trademark-flow":case "geo-flow":
                    if(administrator){
                        String subject=key.substring(0,key.indexOf('-'));
                        if(data.granted.contains(subject))services(subject);else renderPage(key,data);
                    }
                    break;
                case "service-details":if(administrator&&canReadBills)services("maintenance");break;
                case "checkout-seats":if(administrator)send("enterprise_plan",plan->{
                    long end=plan.getLong("periodEnd");
                    long days=Math.max(0,(end-Instant.now().getEpochSecond()+86399)/86400);
                    data.quotes.put("seats","已购 "+plan.getInt("seats")+" 席 · 剩余 "+days+" 天 / 共 30 天");
                    data.quotes.put("expires","统一到期日 "+serviceTime(end));renderPage("checkout-seats",data);
                });break;
                case "password":case "feedback":case "urgent":case "ai-name":case "languages":
                    if("ai-name".equals(key)){if(!administrator)return;data.assignedName=chatAiName;}
                    renderPage(key,data);break;
                case "profile":send("me",r->{data.fullName=r.optString("fullname",r.optString("name"));renderPage("profile",data);});break;
                case "staff":if(administrator)send("staff",response->{
                    JSONArray list=response.getJSONArray("members");data.staff.clear();
                    for(int i=0;i<list.length();i++){
                        JSONObject m=list.getJSONObject(i);
                        String id=m.optString("id","").trim(),label=m.optString("name","").trim();
                        if(!id.isEmpty()&&!label.isEmpty()&&!m.isNull("name")&&!m.isNull("id"))data.staff.put(id,label);
                    }
                    renderPage("staff",data);
                });break;
                case "manage-staff":if(administrator)settingsDetails(null,data.selectedStaff);break;
                case "brand":if(administrator)send("enterprise_plan",plan->{
                    JSONObject prices=plan.optJSONObject("brandPrices");
                    for(String k:new String[]{"logo","background"}){
                        JSONObject quote=prices==null?null:prices.optJSONObject(k);if(quote==null||quote.isNull("netFee"))continue;
                        String fx=quote.optString("usdtQuote","");
                        data.quotes.put(k,yuan(quote.getLong("netFee"))+(fx.matches("[0-9]+[.][0-9]{2}")?" ≈ "+fx+" USDT":"")+" / 次");
                    }
                    renderPage("brand",data);
                });break;
                case "choose-logo":case "choose-background":case "brand-details":if(administrator)send("me",this::brandEditor);break;
                case "reward":rewardPage();break;
                case "enterprise-info":if(administrator)renderPage(key,data);break;
                case "cert-verified":
                    if(administrator&&"gift".equals(name)&&"cert-verified".equals(data.giftOrigin))renderPage("cert-verified",data);
                    break;
                case "cert":if(administrator&&"cert-verified".equals(name)){renderPage("cert",data);break;}
                    if(administrator)send("enterprise_plan",plan->{
                    boolean ok=plan.optBoolean("verified");data.applicationState=ok?"认证状态 · 已认证":"";
                    renderPage(ok?"cert-verified":"cert",data);
                });break;
                case "choose-license":if(administrator)licensePage();break;
                case "gift":if(administrator)send("enterprise_plan",plan->{
                    data.giftOrigin=name.equals("cert-verified")?name:"coupon-balance";
                    String fx=plan.optString("faceUsdtQuote","");
                    long face=plan.optLong("face",0);
                    data.giftQuote=face>0?yuan(face)+(fx.matches("[0-9]+[.][0-9]{2}")?" ≈ "+fx+" USDT":""):"";
                    renderPage("gift",data);
                });break;
                case "logout":send("logout",reply->login());break;
                case "help":renderPage("help",data);break;
                case "choose-language":chooseLanguage();break;
                default:ui.text(status,"当前入口尚未接通。");
            }
        },chatHeader,panel,chatFooter,name);
        nativeDetail=data.controlsFromHost;data.controlsFromHost=false;
        hideEmptyMessage(status);panel.addView(status,0);
    }
    private void hostControls(String route){
        EnterprisePages.Data model=workspaceData();model.controlsFromHost=true;renderPage(route,model);
    }
    private void chooseLanguage(){
        try{startActivity(new android.content.Intent("android.settings.APP_LOCALE_SETTINGS",
            android.net.Uri.parse("package:"+getPackageName())));}
        catch(android.content.ActivityNotFoundException e){ui.text(status,"系统暂不支持单独设置应用语言。");}
    }
    private void manageSection(String id,String title){
        final int opened=epoch;
        EnterpriseDialogs.section(this,ui,title,sectionNames.values(),text->{
            if(opened!=epoch||token==null||!administrator||guest||busy)return;
            if(id==null)send("section_add",done->history(),"title",text);
            else send("section_rename",done->history(),"section",id,"title",text);
        });
    }
    private void historyList(boolean afterLogin){
        page(company);
        if(!guest)buttonCopy("新建聊天",v->send("chat_new",reply->open(reply.getString("chat")),"request_id",UUID.randomUUID().toString()));
        if(!guest&&canReadBills)buttonCopy("钱包与账单",v->{
            LocalDate today=LocalDate.now(ZoneId.of("Asia/Shanghai"));
            bills(today,today);
        });
        if(administrator)buttonCopy("企业服务",v->services(""));
        if(!guest)buttonCopy("我的应用",v->myApplications());
        LinearLayout sections=new LinearLayout(this);
        sections.setOrientation(LinearLayout.VERTICAL);
        panel.addView(sections);
        if(!guest)buttonCopy("设置管理",v->settings());
        buttonCopy("退出登录",v->send("logout",reply->login()));
        send("chat_list",reply->{
            sectionRooms.clear();sectionNames.clear();sectionIdsByChat.clear();
            JSONArray entries=reply.optJSONArray("sections");
            if(entries!=null&&entries.length()>0)management(sections,entries);
            rooms=reply.getJSONArray("chats");projects=reply.getJSONArray("projects");
            boolean pinned=false;
            for(int i=0;i<rooms.length();i++){
                JSONObject row=rooms.getJSONObject(i);
                if(row.getInt("pinned")!=1)continue;
                if(!pinned)labelCopy("置顶",17);
                pinned=true;roomButton(row);
            }
            if(!guest)labelCopy("项目",17);
            if(!guest)buttonCopy("新建项目",v->editTitle("project_new",null,"",null));
            for(int i=0;i<projects.length();i++){
                JSONObject project=projects.getJSONObject(i);
                String id=project.getString("id"),title=project.getString("title");
                button(title,v->projectPage(id,title));
            }
            labelCopy("聊天历史",17);
            for(int i=0;i<rooms.length();i++)roomButton(rooms.getJSONObject(i));
            if(afterLogin)offerWelcomeGift();
        });
    }
    private void roomButton(JSONObject row){
        button((row.optBoolean("external")?"外部 · ":"")+row.optString("title"),v->open(row.optString("id")));
    }
    private void projectPage(String id,String title){
        page(title);
        buttonCopy("返回聊天历史",v->history());
        buttonCopy("重命名项目",v->editTitle("project_rename",id,title,null));
        for(int i=0;i<rooms.length();i++){
            JSONObject row=rooms.optJSONObject(i);
            if(id.equals(row.optString("project")))roomButton(row);
        }
    }
    private void editTitle(String action,String id,String title,String assign){
        EditText field=internalText(new EditText(this),BODY_SP);field.setSingleLine(true);field.setText(title);field.selectAll();
        ui.dialog(this).titleKey(action.equals("chat_rename")?"聊天名称":"项目名称")
            .setView(field).negativeKey("取消",null).positiveKey("保存",(popup,which)->{
                String name=field.getText().toString().trim();
                if(name.isEmpty()||name.length()>100){ui.text(status,"请输入 1 至 100 字的名称。");return;}
                if(action.equals("chat_rename"))send(action,r->{
                    for(int i=0;i<rooms.length();i++){
                        JSONObject row=rooms.getJSONObject(i);
                        if(id.equals(row.getString("id")))row.put("title",name);
                    }
                    open(id);
                },"chat",id,"title",name);
                else if(action.equals("project_new"))send(action,r->{
                    if(assign==null)history();else move(assign,r.getString("id"));
                },"title",name);
                else send(action,r->history(),"project",id,"title",name);
            }).show();
    }
    private void move(String chat,String project){
        send("chat_move",r->history(),"chat",chat,"project",project);
    }
    private void chooseProject(String chat){
        String[] names=new String[projects.length()+2];
        names[0]="不归入项目";names[names.length-1]="新建项目";
        for(int i=0;i<projects.length();i++)names[i+1]=projects.optJSONObject(i).optString("title");
        ui.dialog(this).titleKey("归入项目").setItems(names,(popup,index)->{
            if(index==names.length-1)editTitle("project_new",null,"",chat);
            else move(chat,index==0?null:projects.optJSONObject(index-1).optString("id"));
        }).show();
    }
    private View activeFlowView;
    private BusinessLink activeLink;
    private final BusinessLink.Drafts materialDrafts=new BusinessLink.Drafts();
    private String materialTenant;
    private String activeService;
    private EditText flowTitle;

    private void closeBusiness(){
        if(activeLink!=null)activeLink.revoke();
        activeLink=null;
        View old=activeFlowView;
        activeFlowView=null;
        if(old!=null){
            if("copyright".equals(activeService))CopyrightFlow.dispose(old);
            else TrademarkFlow.dispose(old);
            if(old.getParent() instanceof ViewGroup)((ViewGroup)old.getParent()).removeView(old);
        }
        if(flowTitle!=null)flowTitle.setText("");
        flowTitle=null;activeService=null;
    }
    private void showIpCases(String service,String ref,boolean statusAvailable,String orderLabel){
        final int generation=epoch;
        send("ip_cases",reply->{
            if(generation!=epoch||!administrator||!service.equals(reply.opt("service"))||!ref.equals(reply.opt("reference")))return;
            JSONArray rows=reply.getJSONArray("items");
            if(rows.length()==0){ui.text(status,"暂无已提交申请。");return;}
            String[] labels=new String[rows.length()];
            HashSet<String> ids=new HashSet<>();
            for(int i=0;i<rows.length();i++){
                JSONObject entry=rows.getJSONObject(i);
                String id=entry.getString("caseId");
                long submitted=BusinessOrder.number(entry,"submitted",0);
                if(id.trim().isEmpty()||!ids.add(id)||submitted<=0||submitted>253402271999L)
                    throw new JSONException("INVALID_CASE_LIST");
                labels[i]=entry.getString("title")+" · "+serviceTime(submitted);
            }
            // Keep the server's case order and selection index. Only ambiguous labels need a qualifier.
            java.util.HashMap<String,Integer> counts=new java.util.HashMap<>();
            for(String label:labels)counts.put(label,counts.getOrDefault(label,0)+1);
            HashSet<String> used=new HashSet<>(counts.keySet());
            for(int i=0;i<labels.length;i++){
                if(counts.get(labels[i])<2)continue;
                String distinct="本单第 "+(i+1)+" 件 · "+labels[i];
                if(!used.add(distinct)){
                    distinct+=" · "+rows.getJSONObject(i).getString("caseId");
                    while(!used.add(distinct))distinct+=" ·";
                }
                labels[i]=distinct;
            }
            new AlertDialog.Builder(this).setTitle("原订单 "+orderLabel).setItems(labels,(dialog,index)->{
                if(generation!=epoch||!administrator||busy)return;
                JSONObject row=rows.optJSONObject(index);
                if(!statusAvailable){
                    new AlertDialog.Builder(this).setTitle("本单第 "+(index+1)+" 件 · 办理进度")
                        .setMessage("案件号 "+row.optString("caseId")+"\n"+row.optString("title")+"\n平台已登记。办理方暂不可用，案件回执待核实。")
                        .setNegativeButton("关闭",null).show();
                    return;
                }
                showIpStatus(service,ref,row,index+1);
            }).setNegativeButton("关闭",null).show();
        },"service",service,"reference",ref);
    }
    private void showIpStatus(String service,String ref,JSONObject row,int position){
        final int generation=epoch;
        String id=row.optString("caseId");
        send("ip_case_status",proof->{
            if(generation!=epoch||!administrator||!id.equals(proof.opt("caseId"))||
                row.getLong("submitted")!=proof.getLong("submitted"))throw new JSONException("MISMATCHED_CASE");
            send("services",latest->{
                if(generation!=epoch||!administrator)return;
                JSONObject order=null;
                JSONArray rows=latest.getJSONArray("items");
                for(int i=0;i<rows.length();i++){
                    JSONObject item=rows.getJSONObject(i);
                    if(!ref.equals(item.opt("reference")))continue;
                    if(order!=null)throw new JSONException("DUPLICATE_ORDER");
                    order=item;
                }
                if(Boolean.TRUE.equals(latest.opt("ipCasesAvailable"))&&order!=null&&service.equals(order.opt("service"))&&
                   BusinessLink.matchesMaterialOnly(order,row,proof)){
                    new AlertDialog.Builder(this).setTitle("本单第 "+position+" 件 · 办理进度")
                        .setMessage("案件号 "+id+"\n"+row.getString("title")+"\n办理方案件回执待核实。\n材料签收记录\n"+proof.getString("summary"))
                        .setNegativeButton("关闭",null).show();
                    return;
                }
                if(order==null||!service.equals(order.opt("service"))||!BusinessLink.matchesBusinessReceipt(order,proof)||
                    !Boolean.TRUE.equals(latest.opt("ipCasesAvailable"))||proof.getLong("updated")<proof.getLong("submitted")){
                    ui.text(status,"订单状态已变化，请刷新后重试。");return;
                }
                final String orderLabel=WalletPresentation.displayNumber(order,ref);
                String state=proof.getString("state");
                String notice="needs_material".equals(state)?proof.getString("receipt"):null;
                boolean allowed=notice!=null?Boolean.TRUE.equals(latest.opt("ipCorrectionsAvailable")):
                    ("processing".equals(state)||"received".equals(state))&&Boolean.TRUE.equals(latest.opt("ipMaterialsAvailable"));
                String title="本单第 "+position+" 件 · 办理进度";
                AlertDialog.Builder view=new AlertDialog.Builder(this).setTitle(title)
                    .setMessage("案件号 "+id+"\n"+row.getString("title")+"\n"+BusinessLink.progressLabel(state)+"\n办理方回执 "+proof.getString("receipt")+
                        "\n"+serviceTime(proof.getLong("updated"))+
                        (proof.optString("officialSummary","").isEmpty()?"":"\n官方回执\n"+proof.getString("officialSummary"))+
                        (proof.optString("summary","").isEmpty()?"":"\n材料签收记录\n"+proof.getString("summary")))
                    .setNegativeButton("关闭",null);
                if("completed".equals(state)&&(!latest.has("ipDeliveryAvailable")||Boolean.TRUE.equals(latest.opt("ipDeliveryAvailable")))){
                    String receipt=proof.getString("receipt");
                    view.setPositiveButton("保存办结文件",(d,w)->{
                        if(generation!=epoch||!administrator||busy||pendingMaterial!=-1)return;
                        String access=token;
                        busy=true;
                        ui.text(status,"正在核对办结文件…");
                        worker.submit(()->{
                            java.util.function.BooleanSupplier valid=()->generation==epoch&&!Thread.currentThread().isInterrupted();
                            final byte[] document;
                            try{
                                document=CopyrightFlow.Rules.deliveryPdf(BusinessLink.readDelivery(service,ref,id,receipt,valid,body->CenterApi.ipMaterial(access,body)));
                            }catch(Exception failure){
                                runOnUiThread(()->{if(generation==epoch){busy=false;status.setText("未能核实办结文件，请重新查看办理进度。");}});
                                return;
                            }
                            Runnable clear=()->java.util.Arrays.fill(document,(byte)0);
                            runOnUiThread(()->{
                                if(generation!=epoch){clear.run();return;}
                                busy=false;
                                if(!administrator||pendingMaterial!=-1){clear.run();return;}
                                android.content.Intent save=new android.content.Intent(android.content.Intent.ACTION_CREATE_DOCUMENT)
                                    .addCategory(android.content.Intent.CATEGORY_OPENABLE).setType("application/pdf")
                                    .putExtra(android.content.Intent.EXTRA_LOCAL_ONLY,true)
                                    .putExtra(android.content.Intent.EXTRA_TITLE,"办结文件.pdf");
                                pendingMaterial=0x6e00|(materialPicker++&255);
                                materialSelected=uri->{
                                    if(uri==null||generation!=epoch||!administrator||busy||!"content".equals(uri.getScheme())){
                                        clear.run();
                                        if(generation==epoch)status.setText("未保存办结文件。");
                                        return;
                                    }
                                    busy=true;
                                    worker.submit(()->{
                                        String message="未能核实或保存办结文件，请检查目标文件并重新查看办理进度。";
                                        try{
                                            BusinessLink.confirmDelivery(service,ref,id,receipt,document,valid,body->CenterApi.ipMaterial(access,body));
                                            try(java.io.OutputStream output=getContentResolver().openOutputStream(uri,"wt")){
                                                if(output==null||!valid.getAsBoolean())throw new IOException();
                                                for(int pos=0;pos<document.length;pos+=40960){
                                                    if(!valid.getAsBoolean())throw new IOException();
                                                    output.write(document,pos,Math.min(40960,document.length-pos));
                                                }
                                                output.flush();
                                            }
                                            message="已写入，但无法确认保存内容，请核对目标文件。";
                                            if(!valid.getAsBoolean())throw new IOException();
                                            try(java.io.InputStream saved=getContentResolver().openInputStream(uri)){
                                                BusinessLink.verifySavedDelivery(saved,document,valid);
                                            }
                                            if(valid.getAsBoolean())message="已核对并保存办结文件。";
                                        }catch(Exception failure){/* Never delete a user-selected URI. */}
                                        finally{clear.run();}
                                        String outcome=message;
                                        runOnUiThread(()->{if(generation==epoch){busy=false;status.setText(outcome);}});
                                    });
                                };
                                try{startActivityForResult(save,pendingMaterial);}
                                catch(RuntimeException failure){clear.run();pendingMaterial=-1;materialSelected=null;ui.text(status,"无法打开文件选择器。");}
                            });
                        });
                    });
                }
                if(allowed)view.setPositiveButton(notice==null?"递交材料":"递交补正",(d,w)->{
                    if(generation!=epoch||!administrator||busy)return;
                    String[] kinds="copyright".equals(service)?new String[]{"original","signed"}:new String[]{"artwork"};
                    String[] types="copyright".equals(service)?new String[]{"签章页原件","签章成品"}:new String[]{"商标图样"};
                    new AlertDialog.Builder(this).setTitle("选择材料").setItems(types,(picker,i)->{
                        if(generation!=epoch||busy||pendingMaterial!=-1)return;
                        android.content.Intent intent=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT)
                            .addCategory(android.content.Intent.CATEGORY_OPENABLE).putExtra(android.content.Intent.EXTRA_LOCAL_ONLY,true)
                            .setType("artwork".equals(kinds[i])?"image/*":"application/pdf");
                        pendingMaterial=0x6e00|(materialPicker++&255);
                        materialSelected=uri->{
                            if(uri==null||!"content".equals(uri.getScheme())||generation!=epoch||!administrator||busy)return;
                            String prompt=title+"\n原订单 "+orderLabel+"\n"+types[i]+(notice==null?"":"\n补正通知 "+notice);
                            new AlertDialog.Builder(this).setTitle("确认递交给办理方").setMessage(prompt)
                                .setNegativeButton("取消",null).setPositiveButton("确认递交",(a,b)->{
                                    if(generation!=epoch||!administrator||busy)return;
                                    send("ip_case_status",latestProof->{
                                        if(generation!=epoch||!administrator)return;
                                        if(!service.equals(latestProof.opt("service"))||!ref.equals(latestProof.opt("reference"))||
                                            !id.equals(latestProof.opt("caseId"))||!state.equals(latestProof.opt("state"))||
                                            !proof.getString("receipt").equals(latestProof.opt("receipt"))||
                                            proof.getLong("submitted")!=latestProof.getLong("submitted")||
                                            proof.getLong("updated")!=latestProof.getLong("updated")){
                                            ui.text(status,"案件进度已变化，请重新核对。");return;
                                        }
                                        uploadIpMaterial(service,ref,id,kinds[i],notice,uri);
                                    },"service",service,"reference",ref,"caseId",id);
                                }).show();
                        };
                        try{startActivityForResult(intent,pendingMaterial);}
                        catch(RuntimeException failed){pendingMaterial=-1;materialSelected=null;ui.text(status,"无法打开文件选择器。");}
                    }).show();
                });
                view.show();
            });
        },"service",service,"reference",ref,"caseId",id);
    }
    private void sendConfirmedFields(BusinessLink link,String preparation,String fieldDigest,String service,String ref,
            String request,String title,EditText name,View button,JSONObject proof)throws JSONException{
        final int generation=epoch;
        final String bearer=token;
        if(link==null||link!=activeLink||flowTitle!=name||!administrator||bearer==null||
           !link.preparationCurrent(preparation)||!name.isAttachedToWindow()||
           !title.equals(name.getText().toString().trim())||!BusinessLink.hasSubmittedCase(proof,service,ref,request,title,true)){
            ui.text(status,"平台已登记，资料已变化，请核对原案。");return;
        }
        java.util.function.Consumer<JSONObject> deliver=fields->{
            if(busy||generation!=epoch||!administrator||link!=activeLink||flowTitle!=name||
               !name.isAttachedToWindow()||!link.preparationCurrent(preparation)||
               !title.equals(name.getText().toString().trim()))return;
            button.setEnabled(false);
            busy=true;
            ui.text(status,"平台已登记，正在核对资料签收。");
            worker.submit(()->{
                String receipt=null;
                boolean interruptedTransfer=false;
                try{
                    JSONObject result=BusinessLink.transferPreparedFields(proof,true,service,ref,request,title,fields,
                        ()->generation==epoch&&link.preparationCurrent(preparation)&&!Thread.currentThread().isInterrupted(),
                        body->{
                            if(fieldDigest==null||!fieldDigest.equals(body.opt("sha256")))
                                throw new JSONException("CASE_FIELDS_CONFLICT");
                            return CenterApi.ipMaterial(bearer,body);
                        });
                    if("received".equals(result.opt("state")))receipt=result.getString("receipt");
                }catch(java.net.SocketTimeoutException|java.net.SocketException|java.io.EOFException lost){
                    interruptedTransfer=!Thread.currentThread().isInterrupted();
                }catch(Exception unavailable){/* Unknown delivery must not replay submit_case. */}
                final boolean mayResume=interruptedTransfer;
                final String verified=receipt;
                runOnUiThread(()->{
                    if(generation!=epoch)return;
                    busy=false;
                    if(!administrator||activeLink!=link||flowTitle!=name||!name.isAttachedToWindow())return;
                    boolean current=link.preparationCurrent(preparation);
                    if(mayResume&&current&&title.equals(name.getText().toString().trim())){
                        button.setEnabled(true);
                        ui.text(status,"平台已登记，资料传输中断。请留在本页点“查询原单”续办。");
                        return;
                    }
                    closeBusiness();
                    ui.dialog(this).messageKey(verified!=null&&current?
                        "平台已登记，申请资料已签收。材料回执 {0}。办理进度请查看原案。":
                        "平台已登记，申请资料签收待核实。请查看原案记录，勿重复提交。",verified==null?"":verified)
                        .positiveKey("关闭",(dialog,which)->history()).show();
                });
            });
        };
        if("copyright".equals(service)){
            if(!CopyrightFlow.preparedFields(activeFlowView,ref,title,preparation,deliver))
                ui.text(status,"平台已登记，请核对原案材料。");
        }else{
            JSONObject fields=TrademarkFlow.preparedFields(activeFlowView,ref,title,preparation);
            if(fields==null){ui.text(status,"平台已登记，请核对原案材料。");return;}
            deliver.accept(fields);
        }
    }
    private void uploadIpMaterial(String service,String ref,String id,String kind,String notice,android.net.Uri uri){
        final int generation=epoch;
        String bearer=token;
        busy=true;
        ui.text(status,"正在核对并传输材料…");
        worker.submit(()->{
            byte[] bytes=null;
            String message="签收待核实，请重新查看本案办理进度。";
            try(InputStream input=getContentResolver().openInputStream(uri)){
                if(input==null)throw new IOException();
                if("artwork".equals(kind)){
                    bytes=TrademarkFlow.readArtwork(input);
                    BitmapFactory.Options options=new BitmapFactory.Options();
                    options.inJustDecodeBounds=true;
                    BitmapFactory.decodeByteArray(bytes,0,bytes.length,options);
                    TrademarkFlow.previewSample(options.outWidth,options.outHeight);
                }else{
                    ByteArrayOutputStream output=new ByteArrayOutputStream();
                    byte[] block=new byte[16384];
                    int count;
                    while((count=input.read(block))!=-1){
                        if(generation!=epoch||count==0||output.size()+count>15*1024*1024)throw new IOException();
                        output.write(block,0,count);
                    }
                    bytes=output.toByteArray();
                    CopyrightFlow.Rules.fingerprint(new ByteArrayInputStream(bytes));
                }
                JSONObject result=BusinessLink.transferMaterial(service,ref,id,kind,notice,bytes,
                    ()->generation==epoch&&!Thread.currentThread().isInterrupted(),body->CenterApi.ipMaterial(bearer,body));
                if("received".equals(result.opt("state")))message="办理方已收件，回执 "+result.getString("receipt");
            }catch(SecurityException denied){message="请重新核对订单权限和文件授权。";}
            catch(Exception failure){message="材料签收未确认，请先重新查询本案办理进度。";}
            finally{if(bytes!=null)java.util.Arrays.fill(bytes,(byte)0);}
            String outcome=message;
            runOnUiThread(()->{if(generation==epoch){busy=false;status.setText(outcome);}});
        });
    }
    private boolean readBusinessProgress(String service,String ref,BusinessLink.Progress callback){
        if(busy||!administrator||token==null||memberKey==null)return false;
        int generation=epoch;
        String owner=memberKey;
        java.util.function.BooleanSupplier live=()->generation==epoch&&administrator&&token!=null&&owner.equals(memberKey);
        Runnable failed=()->{if(live.getAsBoolean())callback.complete(null,null);};
        sendWithFailure("services",catalog->{
            if(!live.getAsBoolean())return;
            JSONArray rows=catalog.getJSONArray("items");
            JSONObject submitted=null;
            for(int i=0;i<rows.length();i++){
                JSONObject row=rows.getJSONObject(i);
                if(!ref.equals(row.opt("reference")))continue;
                if(submitted!=null||!service.equals(row.opt("service"))){
                    callback.complete(null,catalog);return;
                }
                submitted=row;
            }
            if(submitted==null||submitted.isNull("submitted")||
                !("submitted".equals(submitted.opt("state"))||"available".equals(submitted.opt("state")))||
                !Boolean.TRUE.equals(catalog.opt("caseStatusAvailable"))){
                callback.complete(null,catalog);return;
            }
            long stamp=BusinessOrder.number(submitted,"submitted",0);
            if(stamp<=0){callback.complete(null,catalog);return;}
            long units=BusinessOrder.number(submitted,"units",0);
            long remaining=BusinessOrder.number(submitted,"remaining",-1);
            if(remaining>=0&&units>remaining&&units-remaining>1&&BusinessLink.canListCases(service,ref,catalog)){
                callback.complete(null,catalog);
                return;
            }
            Runnable refreshList=()->{
                if(!live.getAsBoolean())return;
                sendWithFailure("services",latest->{
                    if(live.getAsBoolean())callback.complete(null,latest);
                },failed);
            };
            sendWithFailure("case_status",result->{
                if(!live.getAsBoolean())return;
                sendWithFailure("services",latest->{
                    if(!live.getAsBoolean())return;
                    JSONArray current=latest.getJSONArray("items");
                    JSONObject verified=null;
                    for(int i=0;i<current.length();i++){
                        JSONObject row=current.getJSONObject(i);
                        if(ref.equals(row.opt("reference"))&&!row.isNull("submitted")&&
                            BusinessOrder.number(row,"submitted",0)==stamp&&BusinessLink.matchesBusinessReceipt(row,result))
                            verified=result;
                    }
                    callback.complete(verified,latest);
                },failed);
            },refreshList,"reference",ref);
        },failed);
        return true;
    }
    private void trackTrademarkStep(ViewGroup form,View orderStart,int generation){
        ScrollView viewport=(ScrollView)panel.getParent();
        form.addOnLayoutChangeListener(new View.OnLayoutChangeListener(){
            final android.util.SparseIntArray offsets=new android.util.SparseIntArray();
            int previous=-1;
            @Override public void onLayoutChange(View v,int l,int t,int r,int b,int ol,int ot,int or,int ob){
                if(generation!=epoch||activeFlowView!=v||!v.isAttachedToWindow())return;
                // The form rebuilds the registration tabs on each step. Do not reset
                // the scroll position on keyboard resize or validation of the same step.
                int step=-1,index=0;
                for(int i=0;i<form.getChildCount();i++){
                    View child=form.getChildAt(i);
                    if(!(child instanceof LinearLayout))continue;
                    LinearLayout row=(LinearLayout)child;
                    for(int j=0;j<row.getChildCount();j++){
                        View tab=row.getChildAt(j);
                        if(!(tab instanceof Button))continue;
                        if(tab.isSelected())step=index;
                        index++;
                    }
                }
                if(step==previous)return;
                offsets.put(previous,viewport.getScrollY());
                // Keep the purchase control above the first order fully visible too.
                int start=orderStart==null?0:Math.max(0,orderStart.getTop()-panel.getPaddingTop());
                int y=step<previous?offsets.get(step,start):start;
                previous=step;
                viewport.scrollTo(0,y);
            }
        });
    }
    private void attachIpAssistant(LinearLayout slot,View form,BusinessLink link,String service,String ref,JSONObject displayed,int current){
        TextView advice=new TextView(this);internalText(advice,BODY_SP);
        advice.setText("仅向原 AI 助手发送填写状态与材料字数，在新对话中生成核对建议。不会提交申请。");
        Button ask=new Button(this);ask.setText("AI 核对本案准备进度");
        ask.setTag("ipAdvisor");
        form.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
            public void onViewAttachedToWindow(View v){}
            public void onViewDetachedFromWindow(View v){
                advice.setText("");slot.post(()->{slot.removeView(advice);slot.removeView(ask);});
            }
        });
        slot.addView(advice,-1,-2);slot.addView(ask,-1,-2);
        java.util.function.Supplier<String> facts=()->"copyright".equals(service)?CopyrightFlow.assistantFacts(form):TrademarkFlow.assistantFacts(form);
        java.util.function.BooleanSupplier active=()->current==epoch&&activeLink==link&&activeFlowView==form&&form.isAttachedToWindow()&&administrator&&token!=null;
        ask.setOnClickListener(v->{
            if(!active.getAsBoolean()||busy||!ask.isEnabled())return;
            String snapshot=facts.get();if(snapshot.isEmpty())return;
            final Object run=new Object();advice.setTag(run);
            ask.setEnabled(false);advice.setText(snapshot+"\n正在核对原单权限…");
            Runnable fail=()->{
                if(!active.getAsBoolean()||advice.getTag()!=run)return;
                advice.setTag(null);advice.setText(snapshot.equals(facts.get())?"未取得完整建议，请核对原单权限与助手对话。已填资料保留。":"资料已变化，请重新核对。");ask.setEnabled(true);
            };
            java.util.function.BooleanSupplier valid=()->{
                if(advice.getTag()!=run)return false;
                if(active.getAsBoolean()&&snapshot.equals(facts.get()))return true;
                fail.run();return false;
            };
            sendWithFailure("services",fresh->{
                if(!valid.getAsBoolean())return;
                if(!localContent||!BusinessLink.canOpenOrder(displayed,fresh.getJSONArray("items"),service,ref)
                    ||BusinessLink.grant(fresh.getJSONArray("items"),service,ref)<=0){fail.run();return;}
                sendWithFailure("chat_new",room->{
                    if(!valid.getAsBoolean())return;
                    String chat=room.getString("chat"),req=UUID.randomUUID().toString();
                    if(chat.isEmpty()||room.optBoolean("groupChat")){fail.run();return;}
                    String prompt="只依据下列填写状态，按已完成、缺项、下一步三项简短说明。已填不代表核验通过。不要推测注册率、费用或受理结果，不索取身份信息。"+snapshot;
                    sendWithFailure("chat_share",saved->{
                        if(!valid.getAsBoolean())return;
                        if(saved.optBoolean("groupChat")){fail.run();return;}
                        long seq=saved.getLong("seq");
                        getSharedPreferences("local_messages",0).edit().putString(memberKey+":"+chat+":"+seq,prompt).apply();
                        sendWithFailure("chat_run",start->{
                            if(!valid.getAsBoolean())return;
                            if(!start.optBoolean("streamAvailable")||!chat.equals(start.optString("chat"))){fail.run();return;}
                            String reference=start.getString("reference"),bearer=token;
                            advice.setText(snapshot+"\nAI 正在核对…");
                            answerStreams.submit(()->{
                                StringBuilder reply=new StringBuilder();
                                try{
                                    String terminal=CenterApi.streamReply(bearer,chat,reference,delta->{
                                        if(reply.length()+delta.length()>4096)throw new IllegalArgumentException();
                                        reply.append(delta);
                                        String partial=reply.toString();
                                        runOnUiThread(()->{if(valid.getAsBoolean())advice.setText(snapshot+"\nAI 建议（生成中）\n"+partial);});
                                    });
                                    runOnUiThread(()->{
                                        if(!valid.getAsBoolean())return;
                                        if(!"completed".equals(terminal)||reply.length()==0){fail.run();return;}
                                        advice.setTag(null);advice.setText("本次核对快照 · "+snapshot+"\nAI 建议（修改后请重新核对）\n"+reply);ask.setEnabled(true);
                                    });
                                }catch(Exception e){runOnUiThread(fail);}
                            });
                        },fail,"chat",chat,"request_id",req,"seq",Long.toString(seq),"service","chat");
                    },fail,"chat",chat,"request_id",req,"content",prompt);
                },fail,"request_id",UUID.randomUUID().toString());
            },fail);
        });
    }
    private void attachBusiness(String service,String ref,JSONObject displayed,EditText title,View orderStart){
        String tenant=materialTenant;
        int current=epoch;
        String owner=memberKey;
        LinearLayout slot=new LinearLayout(this);
        slot.setOrientation(LinearLayout.VERTICAL);
        Button open=button("copyright".equals(service)?"整理软著申请材料":"整理商标申请材料",v->{});
        View.OnClickListener launch=v->{
            if(activeFlowView!=null){
                status.setText("请先关闭正在整理的申请材料。");return;
            }
            send("services",fresh->{
                if(current!=epoch||!administrator||token==null||owner==null||owner.trim().isEmpty()||
                   tenant==null||tenant.trim().isEmpty()||!tenant.equals(materialTenant)||!owner.equals(memberKey)){
                    if(current==epoch)ui.text(status,"企业身份已变化，请重新核对。");
                    return;
                }
                int left=BusinessLink.grant(fresh.getJSONArray("items"),service,ref);
                if(left<=0){title.setText("");status.setText("当前订单已无可用申请次数，请刷新。");return;}
                if(!BusinessLink.canOpenOrder(displayed,fresh.getJSONArray("items"),service,ref)){
                    title.setText("");history();return;
                }
                BusinessLink link=new BusinessLink(service,ref,left,new BusinessLink.Host(){
                    public boolean active(){
                        return current==epoch&&token!=null&&administrator&&!isFinishing()&&!isDestroyed()&&
                            tenant.equals(materialTenant)&&owner.equals(memberKey)&&flowTitle==title&&title.isAttachedToWindow();
                    }
                    public void fill(String name){title.setText(name);}
                    private Function<String,String> source(boolean visual,String order,String scope){
                        if(!"trademark".equals(service)||!ref.equals(order))return null;
                        BusinessLink bound=activeLink;
                        return trademarkSources.resolve(visual,order,scope,
                            ()->bound!=null&&activeLink==bound&&active());
                    }
                    public Function<String,String> trademarkSearch(String order,String scope){return source(false,order,scope);}
                    public Function<String,String> trademarkImageSearch(String order,String scope){return source(true,order,scope);}
                    public boolean focusPreparedOrder(String order,String expected){
                        if(!active()||!ref.equals(order)||!expected.contentEquals(title.getText()))return false;
                        title.post(()->{
                            if(active()&&expected.contentEquals(title.getText()))
                                title.requestRectangleOnScreen(new android.graphics.Rect(0,0,title.getWidth(),title.getHeight()),true);
                        });
                        return true;
                    }
                    public boolean queryProgress(String order,BusinessLink.Progress callback){
                        return active()&&ref.equals(order)&&readBusinessProgress(service,order,callback);
                    }
                    public boolean openCaseList(String order,boolean statusAvailable){
                        if(!active()||busy||!ref.equals(order))return false;
                        showIpCases(service,ref,statusAvailable,WalletPresentation.displayNumber(displayed,ref));
                        return true;
                    }
                    public void showProgress(String message){
                        if(active())status.setText(message);
                    }
                    public void orderChanged(){
                        if(active()){closeBusiness();history();}
                    }
                    public void wallet(String order){
                        title.post(()->{
                            if(!active()||busy)return;
                            LocalDate now=LocalDate.now(ZoneId.of("Asia/Shanghai"));
                            ui.dialog(MainActivity.this).messageKey("打开钱包将清除本次未提交的材料。")
                                .negativeKey("取消",null).positiveKey("查看原单钱包",(d,w)->{
                                    if(active()&&!busy){
                                        materialDrafts.discardOrder(materialTenant,owner,service,ref);
                                        bills(now.minusDays(365),now,order,null);
                                    }
                                }).show();
                        });
                    }
                });
                link.enableProgress(fresh);
                activeService=service;activeLink=link;flowTitle=title;
                java.util.Map<String,String> draft=materialDrafts.openOrder(materialTenant,owner,service,ref,fresh.getJSONArray("items"));
                activeFlowView="copyright".equals(service)?CopyrightFlow.createWithDraft(this,link,draft):
                    TrademarkFlow.createWithDraft(this,link,(text,key)->ui.text(text,key),draft);
                if("trademark".equals(service)&&activeFlowView instanceof ViewGroup)
                    trackTrademarkStep((ViewGroup)activeFlowView,orderStart,current);
                slot.addView(activeFlowView,-1,-2);
                if("trademark".equals(service)&&Boolean.TRUE.equals(fresh.opt("trademarkTextAvailable"))){
                    View lookupView=activeFlowView;
                    TrademarkFlow.connectText(lookupView,(query,done)->{
                        java.util.function.BooleanSupplier valid=()->current==epoch&&activeLink==link&&activeFlowView==lookupView
                            &&administrator&&token!=null&&!isFinishing()&&!isDestroyed()&&tenant.equals(materialTenant)
                            &&owner.equals(memberKey)&&lookupView.isAttachedToWindow();
                        Runnable fail=()->done.accept(null);
                        if(!valid.getAsBoolean()){fail.run();return;}
                        // A tab can outlive its grant. Check before sending any fields and before displaying the reply.
                        java.util.function.Consumer<Runnable> withGrant=next->sendWithFailure("services",latest->{
                            if(!valid.getAsBoolean()||!Boolean.TRUE.equals(latest.opt("trademarkTextAvailable"))||
                                !BusinessLink.canOpenOrder(displayed,latest.getJSONArray("items"),service,ref)||
                                BusinessLink.grant(latest.getJSONArray("items"),service,ref)<=0){fail.run();return;}
                            next.run();
                        },fail);
                        withGrant.accept(()->sendWithFailure("ip_trademark_lookup",reply->{
                            if(!valid.getAsBoolean()){fail.run();return;}
                            String raw=reply.getString("lookup");
                            withGrant.accept(()->done.accept(raw));
                        },fail,"reference",ref,"query",query));
                    });
                }
                attachIpAssistant(slot,activeFlowView,link,service,ref,displayed,current);
                ((Button)v).setText("关闭本次材料");
                activeFlowView.post(()->{if(current==epoch&&slot.getChildCount()>0)slot.requestRectangleOnScreen(
                    new android.graphics.Rect(0,0,slot.getWidth(),dp(120)));});
            });
        };
        open.setOnClickListener(v->{
            if(busy)return;
            if(flowTitle==title&&activeFlowView!=null){
                ui.dialog(this).messageKey("关闭后将清除本次未提交的材料。")
                    .negativeKey("取消",null).positiveKey("确认关闭",(dialog,which)->{
                        if(current!=epoch||flowTitle!=title)return;
                        materialDrafts.discardOrder(materialTenant,owner,service,ref);
                        closeBusiness();open.setText("copyright".equals(service)?"整理软著申请材料":"整理商标申请材料");
                    }).show();
            }else launch.onClick(v);
        });
        panel.addView(slot);
    }
    private static boolean available(JSONArray items,String service)throws JSONException{
        for(int i=0;i<items.length();i++){
            JSONObject item=items.getJSONObject(i);
            if(service.equals(item.optString("service"))&&"available".equals(item.optString("state"))&&
                item.optInt("remaining")>0)return true;
        }
        return false;
    }

    private void addSeatPurchase(){
        EditText quantity=fieldCopy("增购员工席位",false);
        quantity.setInputType(InputType.TYPE_CLASS_NUMBER);
        quantity.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(6)});
        buttonCopy("查看增购报价",v->{
            String n=quantity.getText().toString().trim();
            if(!n.matches("[1-9][0-9]{0,4}|100000")){ui.text(status,"席位数量无效");return;}
            seatQuote(n,()->quantity.getText().toString().trim());
        });
    }
    private void seatQuote(String n,java.util.function.Supplier<String> currentQuantity){
            if(!administrator||guest||busy||token==null||currentQuantity==null||!n.equals(currentQuantity.get()))return;
            String actor=memberKey;
            send("seat_increase_quote",q->{
                int count=Integer.parseInt(n);
                long end=BusinessOrder.number(q,"periodEnd",-1);
                long price=BusinessOrder.number(q,"amount",-1),due=BusinessOrder.number(q,"due",-1);
                long discount=BusinessOrder.number(q,"deduction",0);
                if(q.getInt("seats")!=count||end<=Instant.now().getEpochSecond()||due<=0||price-due!=discount||
                   !"CNY".equals(q.getString("currency"))||!administrator||!java.util.Objects.equals(actor,memberKey)||!n.equals(currentQuantity.get())){
                    status.setText("报价已变化，请重新查询。");return;
                }
                BusinessOrder.due(new JSONObject(q.toString()).put("price",price).put("netFee",due).put("couponDeduction",discount));
                String key="seat:"+n+":"+end+":"+price+":"+due;
                String text="增购 "+count+" 席 · 剩余 "+q.getInt("remainingDays")+" 天\n原价 "+yuan(price)+
                    " · 预计抵扣 "+yuan(discount)+" · 待付 "+yuan(due);
                final int current=epoch;
                EnterpriseDialogs.wallet(this,ui,"席位收银",yuan(due),text,discount,"开通并付款",()->{
                        if(current!=epoch||busy||!administrator||token==null||!java.util.Objects.equals(actor,memberKey)||!n.equals(currentQuantity.get()))return;
                        if(end<=Instant.now().getEpochSecond()){ui.text(status,"报价已变化，请重新查询。");return;}
                        String request=orderRequests.computeIfAbsent(key,ignored->UUID.randomUUID().toString());
                        send("seat_increase_order",created->{
                            BusinessOrder expected=BusinessOrder.created(created,"seat_add","企业版增购席位",count,price,due);
                            LocalDate today=LocalDate.now(ZoneId.of("Asia/Shanghai"));
                            orderRequests.remove(key);bills(today,today,expected.reference,expected);
                        },"seats",n,"periodEnd",Long.toString(end),"price",Long.toString(price),"due",Long.toString(due),"request_id",request);
                    });
            },"seats",n);
    }

    private void services(String selected){
        send("services",data->{
            JSONObject prices=data.getJSONObject("prices");
            JSONArray items=data.getJSONArray("items");
            if(prices.has(selected)&&prices.optLong(selected)>0&&!"maintenance".equals(selected)){
                boolean granted=false;
                for(int i=0;i<items.length();i++){
                    JSONObject item=items.getJSONObject(i);
                    if(selected.equals(item.getString("service"))&&
                        (("available".equals(item.getString("state"))&&item.optInt("remaining")>0)||"active".equals(item.getString("state"))))granted=true;
                }
                if(!granted){purchase(selected,CenterApi.service(selected),prices.getLong(selected));return;}
            }
            if(!selected.isEmpty()){
                String route="query".equals(selected)?"lookup":"maintenance".equals(selected)?selected:
                    "patent".equals(selected)?"patent-submit":selected+"-flow";
                EnterprisePages.Data live=workspaceData();live.controlsFromHost=true;
                for(String code:new String[]{"patent","copyright","trademark","geo","maintenance"}){
                    long price=prices.optLong(code);if(price<=0)continue;
                    live.prices.put(code,price);live.quotes.put(code,yuan(price)+("geo".equals(code)||"maintenance".equals(code)?"/30天":"/件"));
                    live.quotes.put(checkoutRoute(code),yuan(price));
                }
                for(int i=0;i<items.length();i++){
                    JSONObject item=items.getJSONObject(i);String code=item.optString("service");
                    if("available".equals(item.optString("state"))&&item.optLong("remaining")>0){
                        live.counts.put(code,live.counts.getOrDefault(code,0L)+item.optLong("remaining"));live.granted.add(code);
                    }else if("active".equals(item.optString("state")))live.granted.add(code);
                }
                renderPage(route,live);
            }else{
                pageCopy("企业服务");
                buttonCopy("返回聊天历史",v->history());
            }
            if(selected.isEmpty())for(String key:new String[]{"patent","copyright","trademark","geo","maintenance","query"}){
                String title="query".equals(key)?"知识产权查询":
                    "maintenance".equals(key)?"应用维护":CenterApi.service(key);
                if(prices.optLong(key)>0)title+="  "+yuan(prices.getLong(key))+("geo".equals(key)?"/品牌/30 天":"/件");
                else if("trademark".equals(key)&&!available(items,key)){
                    button(title+"  ¥99/件 · 预览",v->ui.dialog(this)
                        .titleKey("商标申请").messageKey("办理服务费 ¥99 / 件，官费另计。仅供预览，暂未开放付款。")
                        .positiveKey("关闭",null).show());continue;
                }
                button(title,v->services(key));
            }
            if(selected.isEmpty())return;
            if("query".equals(selected)){
                official("专利申请查询","https://cponline.cnipa.gov.cn/");
                official("软件著作权查询","https://www.ccopyright.com.cn/");
                official("商标查询","https://wcjs.sbj.cnipa.gov.cn/");
                return;
            }
            if("maintenance".equals(selected)){
                if(administrator)addSeatPurchase();
                JSONArray offers=data.optJSONArray("applications");
                if(offers==null||offers.length()==0)labelCopy("暂无已配置的维护服务。",15);
                else for(int i=0;i<offers.length();i++){
                    JSONObject offer=offers.getJSONObject(i);
                    String subject=offer.getString("subject");
                    long price=offer.optLong("price",0);
                    boolean active=offer.getBoolean("active");
                    String mode=offer.optString("mode"), name=offer.optString("name",subject);
                    String state="buyout".equals(mode)?"已买断":
                        active?"服务中":"未开通";
                    label(name+(price>0?" · "+yuan(price)+" / 30 天":"")+" · "+state,17);
                    if(!"buyout".equals(mode)&&price>0)button(active?"续订":"开通",v->purchase(selected,subject,price));
                    if("buyout".equals(mode)||"maintenance".equals(mode))
                        buttonCopy("成员权限",v->applicationAccess(subject,name));
                }
            }else if(prices.optLong(selected)>0){
                long price=prices.getLong(selected);
                button("geo".equals(selected)?"订阅品牌":"购买次数",v->purchase(selected,CenterApi.service(selected),price));
            }
            int count=0;
            for(int i=0;i<items.length();i++){
                JSONObject item=items.getJSONObject(i);
                String service=item.getString("service"),state=item.getString("state");
                if(!selected.equals(service))continue;
                count++;
                String ref=item.getString("reference");
                String title=item.isNull("title")?item.getString("subject"):item.getString("title");
                label(com.xuanjun.mobile.CenterApi.service(service)+" · "+title,17);
                View orderStart=count==1?null:panel.getChildAt(panel.getChildCount()-1);
                label("订单 "+WalletPresentation.displayNumber(item,ref),14);
                if("refunded".equals(state))labelCopy("已退款，使用权限已收回。",15);
                else if(!item.isNull("submitted")&&!"available".equals(state))
                    label("平台已收件 · "+serviceTime(item.getLong("submitted")),15);
                else if(!item.isNull("expires"))label(("active".equals(state)?"服务中":"已到期")+" · "+serviceTime(item.getLong("expires"))+" 到期",15);
                else if("available".equals(state)&&item.optInt("remaining")>0){
                    label("剩余 "+item.getInt("remaining")+" 次 · 本次提交使用 1 次",14);
                    EditText name=fieldCopy("申请名称",false);
                    boolean materials="copyright".equals(service)||"trademark".equals(service);
                    int remaining=item.getInt("remaining");
                    if(materials)attachBusiness(service,ref,item,name,orderStart);
                    String request=materials?BusinessLink.caseRequestId(service,ref,remaining):UUID.randomUUID().toString();
                    String[] submittedTitle={null};
                    boolean[] awaitingReceipt={false};
                    boolean[] platformReceived={false};
                    boolean offerFields=materials&&Boolean.TRUE.equals(data.opt("ipFieldsAvailable"))&&Boolean.TRUE.equals(data.opt("ipCasesAvailable"));
                    String[] confirmed={null},fieldDigest={null};
                    BusinessLink[] confirmedLink={null};
                    java.util.function.Consumer<View> readOriginal=v->{
                            send("services",fresh->{
                                if(!administrator||!name.isAttachedToWindow())return;
                                BusinessLink.Submission readback=BusinessLink.submissionStatus(item,fresh.optJSONArray("items"));
                                if(readback==BusinessLink.Submission.UNCONFIRMED){
                                    ui.text(status,"提交结果待核实，请再次查询原单。");return;
                                }
                                if(readback==BusinessLink.Submission.UNCHANGED){
                                    if(platformReceived[0]){
                                        ui.text(status,"平台已登记，原单更新中，请稍后查询原单。");return;
                                    }
                                    awaitingReceipt[0]=false;
                                    ui.text((Button)v,"提交这一件申请");
                                    ui.text(status,"原单暂未显示新增收件，申请材料已保留。");return;
                                }
                                if(readback==BusinessLink.Submission.RECEIVED){
                                    int proofEpoch=epoch;
                                    send("ip_cases",proof->{
                                        if(proofEpoch!=epoch||!administrator||!name.isAttachedToWindow())return;
                                        boolean matched=BusinessLink.hasSubmittedCase(proof,service,ref,request,submittedTitle[0]);
                                        if(matched&&confirmed[0]!=null&&
                                           BusinessLink.hasSubmittedCase(proof,service,ref,request,submittedTitle[0],true)&&
                                           Boolean.TRUE.equals(fresh.opt("ipFieldsAvailable"))&&
                                           Boolean.TRUE.equals(fresh.opt("ipCasesAvailable"))){
                                            sendConfirmedFields(confirmedLink[0],confirmed[0],fieldDigest[0],service,ref,request,submittedTitle[0],name,v,proof);
                                            return;
                                        }
                                        if(flowTitle==name)closeBusiness();
                                        v.setEnabled(false);
                                        String outcome=matched&&confirmed[0]!=null?"平台已登记，申请资料签收待核实，请查询原案。":matched?"原单已收件，剩余次数已更新。":"原单状态已变化，请核对最新服务记录。";
                                        ui.dialog(this).messageKey(outcome).positiveKey("关闭",(dialog,which)->history()).show();
                                    },"service",service,"reference",ref);
                                    return;
                                }
                                if(flowTitle==name)closeBusiness();
                                v.setEnabled(false);
                                String message=readback==BusinessLink.Submission.REFUNDED?"已退款，使用权限已收回。":
                                    "原单授权已变化，请核对最新服务记录。";
                                ui.dialog(this).messageKey(message).positiveKey("关闭",(dialog,which)->history()).show();
                            });
                    };
                    buttonCopy("提交这一件申请",v->{
                        if(busy)return;
                        if(materials&&awaitingReceipt[0]){readOriginal.accept(v);return;}
                        if(materials&&!offerFields){
                            ui.text(status,"资料接收服务暂不可用，请刷新后重试。");return;
                        }
                        confirmed[0]=null;confirmedLink[0]=null;fieldDigest[0]=null;
                        String value=name.getText().toString().trim();
                        if(value.isEmpty()||value.length()>160){ui.text(status,"请填写 1 至 160 字的申请名称。");return;}
                        int generation=epoch;
                        BusinessLink link=activeLink;
                        if(materials&&(link==null||flowTitle!=name)){ui.text(status,"请先核对申请材料。");return;}
                        java.util.function.BiPredicate<String,JSONArray> check=materials?link.captureMaterialCheck(value):null;
                        Runnable unresolved=()->{
                            if(generation!=epoch||!name.isAttachedToWindow())return;
                            submittedTitle[0]=value;
                            awaitingReceipt[0]=true;
                            ui.text((Button)v,"查询原单");
                            ui.text(status,"提交结果待核实，请勿重复提交。");
                        };
                        Runnable submit=()->{
                            if(materials&&(fieldDigest[0]==null||fieldDigest[0].isEmpty())){
                                ui.text(status,"请重新核对申请材料。");return;
                            }
                            sendWithFailure("submit_case",result->{
                            if(materials?!BusinessLink.submissionReceipt(item,result):
                                !ref.equals(result.getString("reference"))||result.getLong("submitted")<=0)
                                throw new JSONException("CASE_RECEIPT_MISMATCH");
                            if(materials&&confirmed[0]!=null){
                                platformReceived[0]=true;submittedTitle[0]=value;awaitingReceipt[0]=true;
                                ui.text((Button)v,"查询原单");readOriginal.accept(v);return;
                            }
                            if(materials)materialDrafts.discardOrder(materialTenant,memberKey,service,ref);
                            history();
                        },materials?unresolved:null,fieldDigest[0]!=null?
                            new String[]{"reference",ref,"title",value,"request_id",request,"expectedRemaining",Integer.toString(remaining),"fieldDigest",fieldDigest[0]}:materials?
                            new String[]{"reference",ref,"title",value,"request_id",request,"expectedRemaining",Integer.toString(remaining)}:
                            new String[]{"reference",ref,"title",value,"request_id",request});
                        };
                        ui.dialog(this).messageKey("确认向平台提交「{0}」？本次扣除 1 次申请额度。"+
                            (offerFields?("copyright".equals(service)?
                                "\n登记后将向本企业办理方发送申请人、企业代码（如适用）、软件信息、权属和功能说明。":
                                "\nAI 辅助申请人办理。请本人核对并向官方提交。\n平台登记后将向本企业配置的资料接收服务发送申请人、联系方式、地址、商标名称、类别和商品项目。"):""),value)
                            .negativeKey("取消",null).positiveKey("确认提交",(dialog,which)->{
                                if(generation!=epoch||!administrator||!name.isAttachedToWindow())return;
                                if(!materials){submit.run();return;}
                                send("services",fresh->{
                                    if(activeLink!=link||flowTitle!=name||!administrator||generation!=epoch)return;
                                    JSONArray rows=fresh.getJSONArray("items");
                                    if(BusinessLink.grant(rows,service,ref)!=remaining){
                                        closeBusiness();history();return;
                                    }
                                    Runnable advance=()->{
                                        if(activeLink!=link||flowTitle!=name||!administrator||generation!=epoch||
                                            !name.isAttachedToWindow())return;
                                        if(offerFields){
                                        if(!Boolean.TRUE.equals(fresh.opt("ipFieldsAvailable"))||!Boolean.TRUE.equals(fresh.opt("ipCasesAvailable"))){
                                            ui.text(status,"资料接收服务暂不可用，请刷新后重试。");return;
                                        }
                                        confirmed[0]=link.confirmedPreparation(name.getText().toString().trim(),rows,check);
                                        if(confirmed[0]==null){ui.text(status,"材料已变更，请重新核对。");return;}
                                        final String id=confirmed[0];
                                        java.util.function.Consumer<JSONObject> bind=fields->{
                                            if(busy||generation!=epoch||activeLink!=link||!administrator||flowTitle!=name||
                                               !name.isAttachedToWindow()||!link.preparationCurrent(id)||!value.equals(name.getText().toString().trim()))return;
                                            try{
                                                fieldDigest[0]=BusinessLink.registrationDigest(service,ref,request,value,fields);
                                                if(!link.retainFieldReadback(id,item)){
                                                    ui.text(status,"授权已变化，请重新核对。");return;
                                                }
                                                confirmedLink[0]=link;
                                                submit.run();
                                            }catch(JSONException|IllegalArgumentException invalid){ui.text(status,"申请资料有误，请重新核对。");}
                                        };
                                        if("copyright".equals(service)){
                                            if(!CopyrightFlow.preparedFields(activeFlowView,ref,value,id,bind))ui.text(status,"材料已变更，请重新核对。");
                                        }else try{
                                            JSONObject fields=TrademarkFlow.preparedFields(activeFlowView,ref,value,id);
                                            if(fields!=null)bind.accept(fields);
                                            else ui.text(status,"材料已变更，请重新核对。");
                                        }catch(JSONException invalid){ui.text(status,"申请资料有误，请重新核对。");}
                                    }else if(check.test(name.getText().toString().trim(),rows))submit.run();
                                        else ui.text(status,"材料已变更，请重新核对。");
                                    };
                                    if(!offerFields&&"copyright".equals(service)){
                                        if(!CopyrightFlow.verifyBeforeSubmission(activeFlowView,advance))
                                            ui.text(status,"材料已变更，请重新核对。");
                                    }else advance.run();
                                });
                            }).show();
                    });
                }
            }
            if(count==0&&!"maintenance".equals(selected))labelCopy("暂无已付订单。",15);
        });
    }
    private void official(String title,String url){
        button(title+" ↗",v->{
            try{startActivity(new android.content.Intent(android.content.Intent.ACTION_VIEW,android.net.Uri.parse(url)));}
            catch(android.content.ActivityNotFoundException e){status.setText("请用浏览器访问 "+url);}
        });
    }
    private void purchase(String service,String subject,long price){
        purchase(service,subject,price,("copyright".equals(service)||"trademark".equals(service))?"none":null);
    }
    private void purchase(String service,String subject,long price,String choice){
        if(price<=0){ui.text(status,"暂时无法取得报价，请刷新。");return;}
        boolean geo="geo".equals(service),period=geo||"maintenance".equals(service);
        LinearLayout panel=new LinearLayout(this);panel.setOrientation(LinearLayout.VERTICAL);
        panel.setGravity(Gravity.CENTER_HORIZONTAL);
        int gap=(int)(16*getResources().getDisplayMetrics().density);
        panel.setPadding(gap,gap,gap,gap);
        AlertDialog dialog=ui.dialog(this).setView(panel).create();
        Button close=new Button(this,null,android.R.attr.borderlessButtonStyle);
        close.setText("×");close.setContentDescription("关闭");close.setOnClickListener(v->dialog.dismiss());
        LinearLayout.LayoutParams corner=new LinearLayout.LayoutParams(gap*3,gap*3);
        corner.gravity=Gravity.END;panel.addView(close,corner);
        for(String line:new String[]{CenterApi.service(service), "maintenance".equals(service)?"维护费":"办理服务费",
                yuan(price)+(geo?" / 品牌 / 30 天":period?" / 30 天":" / 件")}) {
            TextView text=new TextView(this);text.setText(line);internalText(text,line.equals(CenterApi.service(service))?DIALOG_SP:line.startsWith("¥")?SECTION_SP:BODY_SP);
            text.setPadding(0,0,0,gap/2);panel.addView(text);
        }
        if("patent".equals(service)||"trademark".equals(service)){
            TextView fee=internalText(new TextView(this),BODY_SP);ui.text(fee,"官费另计");panel.addView(fee);
        }
        EditText brand=internalText(new EditText(this),BODY_SP);
        if(geo){brand.setHint("品牌编号");brand.setSingleLine(true);panel.addView(brand,-1,-2);}
        LinearLayout row=new LinearLayout(this);panel.addView(row);
        EditText qty=internalText(new EditText(this),BODY_SP);qty.setInputType(android.text.InputType.TYPE_CLASS_NUMBER);
        qty.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(6)});
        qty.setText("1");qty.setGravity(Gravity.CENTER);qty.setContentDescription(period?"订阅期数":"购买件数");
        Button minus=new Button(this),plus=new Button(this);minus.setText("−");plus.setText("+");
        row.addView(minus,gap*3,-2);row.addView(qty,gap*5,-2);row.addView(plus,gap*3,-2);
        minus.setOnClickListener(v->qty.setText(String.valueOf(Math.max(1,quantity(qty)-1))));
        plus.setOnClickListener(v->qty.setText(String.valueOf(Math.min(999999,quantity(qty)+1))));
        TextView total=internalText(new TextView(this),BODY_SP);panel.addView(total);
        LinearLayout actions=new LinearLayout(this);panel.addView(actions,-1,-2);
        Button cancel=internalText(new Button(this),BODY_SP),pay=internalText(new Button(this),BODY_SP);
        ui.text(cancel,"取消");ui.text(pay,"去付款");
        for(Button action:new Button[]{cancel,pay})actions.addView(action,new LinearLayout.LayoutParams(0,-2,1));
        cancel.setOnClickListener(v->dialog.dismiss());
        Runnable update=()->{
            int n=quantity(qty);
            boolean ok=n>0&&price<=Long.MAX_VALUE/n;
            pay.setEnabled(ok);total.setText(ok?(period?n*30+" 天":n+" 件")+" · 合计 "+yuan(price*n):"请输入有效数量");
        };
        qty.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(Editable s){update.run();}
        });update.run();
        pay.setOnClickListener(v->{
            String id=geo?brand.getText().toString().trim():subject;
            if(geo&&(id.isEmpty()||id.length()>160)){brand.setError("请填写品牌编号");return;}
            int n=quantity(qty);dialog.dismiss();prepareServiceOrder(service,id,n,n*price,choice);
        });
        dialog.setCanceledOnTouchOutside(true);dialog.show();
    }
    private static int quantity(EditText qty){
        try{return Integer.parseInt(qty.getText().toString());}catch(NumberFormatException e){return 0;}
    }
    private void myApplications(){
        pageCopy("我的应用");
        buttonCopy("返回聊天历史",v->history());
        buttonCopy("刷新",v->myApplications());
        send("my_applications",reply->{
            JSONArray apps=reply.getJSONArray("applications");
            for(int i=0;i<apps.length();i++){
                JSONObject app=apps.getJSONObject(i);
                String state="buyout".equals(app.getString("mode"))?"已买断":
                    app.getBoolean("active")?"服务中":"待开通或续费";
                label(app.getString("name")+" · "+state,17);
            }
            if(apps.length()==0)labelCopy("暂无已授权应用。",15);
        });
    }
    private void applicationAccess(String subject,String name){
        pageCopy("应用成员权限");
        label(name,18);
        buttonCopy("返回应用维护",v->services("maintenance"));
        send("application_staff",reply->{
            JSONArray list=reply.getJSONArray("members");
            for(int i=0;i<list.length();i++){
                JSONObject member=list.getJSONObject(i);
                String id=member.getString("id");
                boolean allowed=member.getBoolean("allowed");
                label(member.getString("name")+" · "+(allowed?"已授权":"未授权"),16);
                button(allowed?"收回权限":"授权",v->send("application_access",updated->applicationAccess(subject,name),
                    "subject",subject,"member",id,"allowed",String.valueOf(!allowed)));
            }
            if(list.length()==0)labelCopy("暂无已启用员工。",15);
        },"subject",subject);
    }
    private void prepareServiceOrder(String service,String subject,int units,long expected,String choice){
        if(subject.isEmpty()||subject.length()>160){
            ui.text(status,"请填写 1 至 160 字的申请名称或品牌编号。");return;
        }
        send("service_quote",quote->{
            long price=BusinessOrder.number(quote,"price",-1);
            if(!service.equals(quote.getString("service"))||!subject.equals(quote.opt("subject"))||price!=expected||BusinessOrder.number(quote,"units",-1)!=units){
                ui.text(status,"报价与当前申请不匹配，请重新查询。");return;
            }
            LocalDate today=LocalDate.now(ZoneId.of("Asia/Shanghai"));
            long net=choice==null?BusinessOrder.due(quote):BusinessOrder.selectedDue(quote,service,choice);
            // Re-quoting an unresolved order must not create another request.
            // The service checks benefit, gross and expectedNetFee on replay.
            String key=service+"\n"+subject+"\n"+units;
            String request=orderRequests.computeIfAbsent(key,ignored->UUID.randomUUID().toString());
            send("service_order",order->{
                if(choice!=null&&BusinessOrder.selectedDue(order,service,choice)!=net)throw new JSONException("PRICE_CHANGED");
                BusinessOrder expectedOrder=BusinessOrder.created(order,service,subject,units,price,net);
                orderRequests.remove(key);
                bills(today,today,expectedOrder.reference,expectedOrder);
            },
                choice==null?new String[]{"service",service,"subject",subject,"units",Integer.toString(units),"request_id",request,"price",Long.toString(price)}:
                    new String[]{"service",service,"subject",subject,"units",Integer.toString(units),"request_id",request,"price",Long.toString(price),
                        "benefit",choice,"expectedNetFee",Long.toString(net)});
        },choice==null?new String[]{"service",service,"subject",subject,"units",Integer.toString(units)}:
            new String[]{"service",service,"subject",subject,"units",Integer.toString(units),"benefit",choice});
    }
    private String serviceTime(long seconds){
        return Instant.ofEpochSecond(seconds).atZone(ZoneId.of("Asia/Shanghai"))
            .format(java.time.format.DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm"))+"（北京时间）";
    }
    private void management(LinearLayout parent,JSONArray entries)throws JSONException{
        Button heading=internalText(new Button(this,null,android.R.attr.borderlessButtonStyle),SECTION_SP);
        ui.text(heading,"企业管理  ＋");parent.addView(heading);
        LinearLayout list=new LinearLayout(this);
        list.setOrientation(LinearLayout.VERTICAL);list.setVisibility(View.GONE);
        parent.addView(list);
        heading.setOnClickListener(v->{
            boolean show=list.getVisibility()!=View.VISIBLE;
            list.setVisibility(show?View.VISIBLE:View.GONE);
            heading.setText(show?"企业管理  −":"企业管理  ＋");
        });
        for(int i=0;i<entries.length();i++){
            JSONObject entry=entries.getJSONObject(i);
            String key=entry.getString("id"),title=entry.getString("title");
            sectionNames.put(key,title);
            if(!entry.isNull("chat"))bindSectionRoom(key,entry.getString("chat"),title);
            Button row=internalText(new Button(this,null,android.R.attr.borderlessButtonStyle),BODY_SP);
            row.setText(title);
            row.setOnClickListener(v->send("section_open",room->{
                String chat=room.getString("chat");
                bindSectionRoom(key,chat,room.getString("title"));open(chat);
            },"section",key));
            if(administrator)row.setOnLongClickListener(v->{
                editSection(list,row,key,title);return true;
            });
            list.addView(row);
        }
        if(administrator){
            Button plus=new Button(this,null,android.R.attr.borderlessButtonStyle);
            plus.setText("＋");plus.setContentDescription("添加板块");
            plus.setOnClickListener(v->editSection(list,plus,null,""));list.addView(plus);
        }
    }
    private void editSection(LinearLayout list,Button row,String key,String title){
        EditText edit=internalText(new EditText(this),BODY_SP);
        edit.setSingleLine();edit.setText(title);edit.setHint("板块名称");
        edit.setImeOptions(android.view.inputmethod.EditorInfo.IME_ACTION_DONE);
        list.addView(edit,list.indexOfChild(row));row.setVisibility(View.GONE);
        edit.setOnEditorActionListener((v,action,event)->{
            String value=edit.getText().toString().trim();
            if(value.isEmpty()||value.length()>24){edit.setError("请输入 1 至 24 个字");return true;}
            if(key==null)send("section_add",ok->history(),"title",value);
            else send("section_rename",ok->history(),"section",key,"title",value);
            return true;
        });
        edit.setOnFocusChangeListener((v,focused)->{
            if(!focused){row.setVisibility(View.VISIBLE);list.post(()->list.removeView(edit));}
        });
        edit.requestFocus();edit.selectAll();
        ((android.view.inputmethod.InputMethodManager)getSystemService(INPUT_METHOD_SERVICE)).showSoftInput(edit,0);
    }
    private String brandLogin;
    private int brandEpoch=-1;
    private ImageView logoDraft,coverDraft;
    private String logoPending,coverPending;
    private static final int PICK_LOGO=61,PICK_COVER=62;
    private void applyCompany(JSONObject value,String login)throws JSONException{
        brandLogin=login;company=value.getString("company");
        companyLogo=CompanyBrand.decode(value.optString("logo"),false);
        worker.submit(()->CompanyBrand.store(getApplicationContext(),login,value));
    }
    @Override void loginBrand(EditText account,TextView title,LinearLayout banner){
        ImageView icon=new ImageView(this);icon.setScaleType(ImageView.ScaleType.FIT_CENTER);
        icon.setVisibility(View.GONE);banner.addView(icon,0,new LinearLayout.LayoutParams(dp(52),dp(52)));
        ScrollView scroll=(ScrollView)panel.getParent();
        final int current=epoch;
        String appLabel=getApplicationInfo().loadLabel(getPackageManager()).toString().trim();
        String supplied="玄钧AI新企业版".equals(appLabel)?"":appLabel;
        android.content.SharedPreferences last=getSharedPreferences("login-brand",MODE_PRIVATE);
        String name=last.getString("company","");
        String publicBanner=EnterpriseEntry.banner(name.isEmpty()?supplied:name,last.getString("slogan",""));
        title.setText(publicBanner);
        account.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(Editable s){
                String address=s.toString().trim();

                title.setText(address.isEmpty()?publicBanner:EnterpriseEntry.banner(supplied,""));
                icon.setImageDrawable(null);icon.setVisibility(View.GONE);
                scroll.setBackgroundColor(Color.WHITE);
                if(address.isEmpty())return;
                worker.submit(()->{
                    JSONObject cache=CompanyBrand.load(getApplicationContext(),address);
                    if(cache==null)return;
                    Bitmap logo=CompanyBrand.decode(cache.optString("logo"),false);
                    Bitmap bg=CompanyBrand.decode(cache.optString("background"),true);
                    runOnUiThread(()->{
                        if(current!=epoch||!account.getText().toString().trim().equals(address))return;
                        title.setText(EnterpriseEntry.banner(cache.optString("company",""),cache.optString("slogan","")));
                        if(logo!=null){icon.setImageBitmap(logo);icon.setVisibility(View.VISIBLE);}
                        if(bg!=null){
                            android.graphics.drawable.BitmapDrawable cover=new android.graphics.drawable.BitmapDrawable(getResources(),bg);
                            cover.setGravity(Gravity.FILL);
                            cover.setColorFilter(0xbfffffff,android.graphics.PorterDuff.Mode.SRC_ATOP);
                            scroll.setBackground(cover);
                        }
                    });
                });
            }
        });
    }
    private void selectBrand(boolean cover){
        android.content.Intent picker=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT);
        picker.addCategory(android.content.Intent.CATEGORY_OPENABLE);picker.setType("image/*");
        brandEpoch=epoch;
        try{startActivityForResult(picker,cover?PICK_COVER:PICK_LOGO);}
        catch(android.content.ActivityNotFoundException error){ui.text(status,"未找到图片选择器。");}
    }
    private void brandResult(boolean cover,android.net.Uri uri){
        if(epoch!=brandEpoch||token==null||!administrator||busy)return;
        final int current=epoch;busy=true;ui.text(status,"正在准备图片…");
        worker.submit(()->{
            try{
                String encoded=CompanyBrand.encode(getApplicationContext(),uri,cover);
                Bitmap preview=CompanyBrand.decode(encoded,cover);
                if(preview==null)throw new IOException();
                runOnUiThread(()->{
                    if(current!=epoch)return;
                    busy=false;ui.text(status,"图片已预览，保存后生效。");
                    if(cover){coverPending=encoded;coverDraft.setImageBitmap(preview);}
                    else{logoPending=encoded;logoDraft.setImageBitmap(preview);}
                });
            }catch(Exception error){
                runOnUiThread(()->{if(current==epoch){busy=false;ui.text(status,"无法处理图片，请重新选择。");}});
            }
        });
    }
    private void brandEditor(JSONObject profile){brandEditor(profile,profile.optString("company"));}
    private void brandEditor(JSONObject profile,String display){
        hostControls("brand");
        EditText name=fieldCopy("企业名称",false);name.setText(display);
        labelCopy("登录页宣传语",15);
        EditText slogan=fieldCopy("留空使用默认宣传语",false);
        slogan.setText(profile.optString("slogan"));
        slogan.setSingleLine(false);slogan.setMaxLines(3);
        slogan.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(100)});

        logoPending=null;coverPending=null;
        logoDraft=new ImageView(this);coverDraft=new ImageView(this);
        for(boolean cover:new boolean[]{false,true}){
            ImageView preview=cover?coverDraft:logoDraft;
            preview.setScaleType(ImageView.ScaleType.FIT_CENTER);
            preview.setImageBitmap(CompanyBrand.decode(profile.optString(cover?"background":"logo"),cover));
            panel.addView(preview,new LinearLayout.LayoutParams(cover?-1:dp(72),dp(cover?140:72)));
            LinearLayout actions=new LinearLayout(this);panel.addView(actions);
            Button choose=internalText(new Button(this),BODY_SP);choose.setText(cover?"选择登录背景图":"选择企业 Logo");choose.setAllCaps(false);
            choose.setOnClickListener(v->{if(!busy)selectBrand(cover);});actions.addView(choose);
            Button remove=internalText(new Button(this),BODY_SP);ui.text(remove,"移除");actions.addView(remove);
            remove.setOnClickListener(v->{
                if(busy)return;
                if(cover)coverPending="";else logoPending="";
                preview.setImageDrawable(null);
            });
        }
        buttonCopy("购买名称修改 · ¥9.90",v->{
            String title=name.getText().toString().trim();
            if(title.isEmpty()||title.equals(profile.optString("company"))){name.setError("请填写新的企业名称");return;}
            confirmBrandOrder("name",title);
        });
        buttonCopy("购买 Logo 修改 · ¥9.90",v->{
            if(logoPending==null||logoPending.isEmpty()){ui.text(status,"请先选择新的企业 Logo。");return;}
            confirmBrandOrder("logo",logoPending);
        });
        buttonCopy("保存宣传语和背景",v->{
            String title=name.getText().toString().trim();
            if(title.isEmpty()){name.setError("请填写企业名称");return;}
            java.util.ArrayList<String> fields=new java.util.ArrayList<>();
            fields.add("company");fields.add(profile.optString("company"));
            fields.add("slogan");fields.add(slogan.getText().toString().trim().replaceAll("[\\r\\n]+"," "));
            if(coverPending!=null){fields.add("background");fields.add(coverPending);}
            send("update_brand",ok->send("me",latest->{
                applyCompany(latest,brandLogin);settings();
            }),fields.toArray(new String[0]));
        });
    }
    private void confirmBrandOrder(String kind,String value){
        String key="brand:"+kind+":"+value;
        ui.dialog(this)
            .titleKey(kind.equals("name")?"修改企业名称":"修改企业 Logo")
            .messageKey("¥9.90 / 次。企业抵扣券最高抵扣 50%，实际应付金额以收银台为准。")
            .negativeKey("取消",null)
            .positiveKey("确认下单",(dialog,which)->send("brand_order",order->{
                orderRequests.remove(key);
                String reference=order.getString("reference");
                pageCopy("企业形象订单");
                label(order.getString("subject"),18);
                if(!order.optBoolean("checkoutAvailable"))labelCopy("收银暂不可用，订单已保留。",14);
                if(order.optBoolean("checkoutAvailable"))buttonCopy("去付款",v->send("service_checkout",checkout->{
                    String path=checkout.getString("path");
                    if(!reference.equals(checkout.getString("reference"))||!path.matches("/customer/center/checkout/[A-Za-z0-9_-]{16,128}")){
                        ui.text(status,"收银地址暂无法确认。");return;
                    }
                    try{startActivity(new android.content.Intent(android.content.Intent.ACTION_VIEW,
                         android.net.Uri.parse("https://xuanjunai.xin"+path)));}
                    catch(android.content.ActivityNotFoundException missing){ui.text(status,"设备没有可用的浏览器。");}
                },"reference",reference));
                if(order.optBoolean("paymentStatusAvailable"))buttonCopy("核对付款",v->send("service_payment_status",receipt->{
                    if(receipt.getLong("paid")==receipt.getLong("netFee")&&receipt.getLong("refunded")==0)
                        send("me",latest->{applyCompany(latest,brandLogin);settings();});
                    else ui.text(status,"尚未确认足额付款。");
                },"reference",reference));
                buttonCopy("返回设置",v->settings());
            },"kind",kind,"value",value,"request_id",orderRequests.computeIfAbsent(key,ignored->UUID.randomUUID().toString())))
            .show();
    }
    private void rewardPage(){
        if(busy||guest||token==null)return;
        EnterprisePages.Data model=workspaceData();
        model.rewardProgress="正在查询处理进度…";
        renderPage("reward",model);
        final int owner=epoch;
        final String[] pending={"",""};
        java.util.function.Consumer<String> progress=text->{
            if(epoch!=owner||guest||token==null)return;
            model.rewardProgress=text;
            if(model.rewardRefresh!=null)model.rewardRefresh.run();
        };
        Runnable refresh=()->sendWithFailure("feedback_list",result->{
            JSONArray rows=result.getJSONArray("items");
            StringBuilder lines=new StringBuilder();
            for(int i=0;i<rows.length();i++){
                if(i!=0)lines.append("\n\n");
                lines.append(feedbackLine(rows.getJSONObject(i)));
            }
            progress.accept(lines.length()==0?"暂无记录":lines.toString());
        },()->progress.accept("暂未取得处理进度，请稍后再查。"));
        model.rewardSubmit=(raw,accepted)->{
            if(epoch!=owner||busy||guest||token==null||raw==null)return;
            String value=raw.trim();
            if(value.isEmpty()||value.length()>4000)return;
            if(!value.equals(pending[0])){pending[0]=value;pending[1]=UUID.randomUUID().toString();}
            Runnable uncertain=()->progress.accept("提交结果待核实，请保留问题描述并核对处理进度。");
            sendWithFailure("feedback_submit",reply->{
                if(!(reply.opt("id") instanceof String)||reply.getString("id").trim().isEmpty()){
                    uncertain.run();return;
                }
                pending[0]="";pending[1]="";
                progress.accept("已提交，正在查询处理进度…");
                accepted.run();
                if(owner==epoch)refresh.run();
            },uncertain,"message",value,"request_id",pending[1]);
        };
        refresh.run();
    }
    private static String feedbackLine(JSONObject row)throws JSONException{
        String state=row.getString("status"),answer=row.optString("reply");
        return ("resolved".equals(state)?"已解决":"working".equals(state)?"处理中":"待处理")+"　"+
            android.text.format.DateFormat.format("yyyy-MM-dd HH:mm",row.getLong("created")*1000L)+
            "\n"+row.getString("message")+(answer.isEmpty()?"":"\n客服回复　"+answer);
    }
    private void feedback(){feedback("");}
    private void feedback(String proposed){
        if(busy)return;
        hostControls("feedback");
        EditText input=fieldCopy("请描述问题，不要填写密码或验证码",false);
        input.setSingleLine(false);input.setMinLines(3);input.setMaxLines(6);
        input.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(4000)});
        input.setText(proposed);
        LinearLayout list=new LinearLayout(this);list.setOrientation(LinearLayout.VERTICAL);
        Runnable refresh=()->send("feedback_list",result->{
            org.json.JSONArray rows=result.getJSONArray("items");list.removeAllViews();
            if(rows.length()==0){TextView empty=internalText(new TextView(this),BODY_SP);ui.text(empty,"暂无反馈记录");list.addView(empty);}
            for(int i=0;i<rows.length();i++){
                JSONObject row=rows.getJSONObject(i);
                TextView line=new TextView(this);internalText(line,BODY_SP);line.setPadding(0,dp(14),0,dp(12));
                line.setText(feedbackLine(row));
                list.addView(line);
            }
        });
        String[] draft={"",""};
        buttonCopy("提交反馈",v->{
            if(busy)return;
            String value=input.getText().toString().trim();
            if(value.isEmpty()){input.setError("请填写问题描述");return;}
            if(!value.equals(draft[0])){draft[0]=value;draft[1]=UUID.randomUUID().toString();}
            send("feedback_submit",ok->{
                if(value.equals(input.getText().toString().trim()))input.setText("");
                draft[0]="";draft[1]="";refresh.run();
            },"message",value,"request_id",draft[1]);
        });
        buttonCopy("刷新进度",v->refresh.run());
        panel.addView(list);refresh.run();
    }
    private static final int PICK_LICENSE=75;
    private int licenseEpoch=-1;
    private String licenseRegion;
    private static com.xuanjun.mobile.DeviceOcr licenseReader;
    static synchronized com.xuanjun.mobile.DeviceOcr reader(android.content.res.AssetManager assets)throws Exception{
        if(licenseReader==null)licenseReader=new com.xuanjun.mobile.DeviceOcr(assets);
        return licenseReader;
    }
    private void offerWelcomeGift(){
        if(!administrator||memberKey.isEmpty())return;
        String key=memberKey;
        android.content.SharedPreferences seen=getSharedPreferences("enterprise-gift-intro",MODE_PRIVATE);
        if(seen.getBoolean(key,false))return;
        send("enterprise_plan",plan->{
            if(!administrator||!key.equals(memberKey)||plan.optBoolean("issued")||plan.optBoolean("claimedElsewhere"))return;
            String quote=plan.optString("faceUsdtQuote","");
            String amount="USDT".equals(plan.optString("faceCurrency"))
                ?(quote.matches("[0-9]+\\.[0-9]{2}")?quote+" USDT":"USDT 报价暂不可用")
                :"¥5,000";
            showGiftDialog(false,amount);
            seen.edit().putBoolean(key,true).apply();
        });
    }
    private void showGiftDialog(boolean conditions,String amount){
        LinearLayout content=new LinearLayout(this);
        content.setOrientation(LinearLayout.VERTICAL);
        content.setPadding(dp(16),dp(12),dp(16),dp(12));
        TextView ticket=new TextView(this);
        ticket.setText(amount);
        ticket.setTextSize(amount.length()>10?28:44);
        ticket.setTypeface(Typeface.DEFAULT,Typeface.BOLD);
        ticket.setTextColor(0xffffe5a8);
        ticket.setGravity(Gravity.CENTER);
        ticket.setPadding(dp(8),dp(22),dp(8),dp(22));
        android.graphics.drawable.GradientDrawable background=new android.graphics.drawable.GradientDrawable(
            android.graphics.drawable.GradientDrawable.Orientation.TL_BR,new int[]{0xffc72b39,0xff791524});
        background.setCornerRadius(dp(14));
        ticket.setBackground(background);
        content.addView(ticket,new LinearLayout.LayoutParams(-1,-2));
        TextView details=new TextView(this);
        details.setText(conditions?"1. 录入至少两名已绑定且启用的员工（不含管理员）。\n2. 通过企业认证。\n3. 企业钱包首笔储值实际到账满人民币 1,000 元。\n\n三项均满足后自动发放，同一认证主体限领一次。":"企业大礼包已为您准备好，查看领取条件。");
        details.setTextSize(15);
        details.setTextColor(0xff132d54);
        details.setPadding(0,dp(16),0,0);
        content.addView(details);
        ScrollView scroll=new ScrollView(this);
        scroll.addView(content);
        android.app.AlertDialog dialog=ui.dialog(this)
            .setTitle(conditions?"领取条件":"企业专属抵扣券")
            .setView(scroll)
            .setNegativeButton(conditions?"取消":"稍后",null)
            .setPositiveButton(conditions?"确认，去设置":"领取",(window,which)->{
                if(conditions)licensePage();else showGiftDialog(true,amount);
            }).show();
        dialog.getWindow().setLayout(Math.min(dp(408),getResources().getDisplayMetrics().widthPixels-dp(32)),-2);
        dialog.getButton(android.app.AlertDialog.BUTTON_POSITIVE).setTextColor(conditions?0xff1556e9:0xffad1c2a);
    }
    private void licensePage(){
        hostControls("cert");
        labelCopy("至少两名已绑定且启用的员工、企业认证及企业钱包首笔储值实际到账满人民币 1,000 元。三项均满足后自动发放，同一认证主体限领一次。",15);
        labelCopy("知识产权服务费、GEO、系统定制和维护费可抵 50%，Token 使用费可抵 30%。",14);
        EditText region=fieldCopy("注册国家或地区二字代码",false);
        region.setText("CN");
        buttonCopy("识别营业执照",v->{
            licenseRegion=region.getText().toString().trim().toUpperCase(java.util.Locale.ROOT);
            if(!licenseRegion.matches("[A-Z]{2}")){ui.text(status,"请填写注册地二字代码。");return;}
            licenseEpoch=epoch;
            try{startActivityForResult(new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT)
                .addCategory(android.content.Intent.CATEGORY_OPENABLE).setType("image/*"),PICK_LICENSE);}
            catch(android.content.ActivityNotFoundException missing){ui.text(status,"未找到图片选择器。");}
        });
        send("enterprise_plan",data->{
            label(data.optBoolean("issued")?"剩余抵扣券 "+yuan(data.getLong("remaining")):
                data.optBoolean("claimedElsewhere")?"该营业执照已领取过企业专属抵扣券。":
                data.optBoolean("verified")?"已识别营业执照，三项领取条件均满足后自动发券。":"待识别营业执照",16);
        });
    }
    private void readLicense(android.net.Uri uri){
        if(uri==null||!"content".equals(uri.getScheme())||epoch!=licenseEpoch||!administrator||busy||token==null)return;
        int current=epoch;
        String country=licenseRegion;
        busy=true;ui.text(status,"正在本机识别营业执照…");
        worker.submit(()->{
            Bitmap image=null;
            try{
                android.graphics.BitmapFactory.Options opts=new android.graphics.BitmapFactory.Options();
                opts.inJustDecodeBounds=true;
                try(java.io.InputStream in=getContentResolver().openInputStream(uri)){
                    android.graphics.BitmapFactory.decodeStream(in,null,opts);
                }
                if(opts.outWidth<1||opts.outHeight<1)throw new IOException();
                opts.inSampleSize=1;
                while(Math.max(opts.outWidth,opts.outHeight)/opts.inSampleSize>2400)opts.inSampleSize*=2;
                opts.inJustDecodeBounds=false;
                try(java.io.InputStream in=getContentResolver().openInputStream(uri)){
                    image=android.graphics.BitmapFactory.decodeStream(in,null,opts);
                }
                if(image==null)throw new IOException();
                java.util.List<String> lines=reader(getAssets()).read(image);
                String number=com.xuanjun.mobile.BusinessFields.number(lines,country);
                runOnUiThread(()->{
                    if(current!=epoch)return;
                    busy=false;status.setText("");
                    if(number==null){ui.text(status,"未识别到唯一注册号，请截取注册号区域重试。");return;}
                    ui.dialog(this).titleKey("核对营业执照")
                        .setMessage("注册地 "+country+"\n注册号 "+number+"\n仅提交号码和注册地查重，原图留在本机。")
                        .negativeKey("取消",null).positiveKey("确认",(dialog,which)->{
                            if(current==epoch&&administrator&&token!=null)
                                send("license_ocr",result->licensePage(),"country",country,"registration",number);
                        }).show();
                });
            }catch(Exception|LinkageError e){
                runOnUiThread(()->{if(current==epoch){busy=false;ui.text(status,"识别未完成，请重试或更换清晰图片。");}});
            }finally{if(image!=null)image.recycle();}
        });
    }
    private void settings(){
        if(token!=null&&!guest)renderPage("settings",workspaceData());
    }
    private void settingsDetails(String proposed){settingsDetails(proposed,null);}
    private void settingsDetails(String proposed,String selectedStaff){
        hostControls(proposed==null?"staff":"profile");
        send("me",profile->{
            if(proposed!=null){
                EditText full=fieldCopy("姓名",false),nick=fieldCopy("昵称",false);
                full.setText(proposed);nick.setText(profile.optString("nickname"));
                buttonCopy("保存个人资料",v->send("save_profile",ok->settings(),"fullname",full.getText().toString().trim(),"nickname",nick.getText().toString().trim()));
                return;
            }
            if(!"admin".equals(profile.getString("role"))){
                label("员工账号 · "+profile.getString("name"),16);
                return;
            }
            send("staff",data->{
                boolean visible=data.getBoolean("staffBills");
                EditText seats=fieldCopy("员工席位",false);
                seats.setInputType(InputType.TYPE_CLASS_NUMBER);
                seats.setText(String.valueOf(data.getInt("seats")));
                buttonCopy("保存席位",v->{
                    String value=seats.getText().toString();
                    if(!value.matches("[1-9][0-9]{0,4}|100000")){ui.text(status,"席位数量无效");return;}
                    send("seats",ok->settings(),"seats",value);
                });
                button(visible?"全部关闭账单查看":"全部开放账单查看",v->
                    ui.dialog(this).messageKey("将替换所有员工的账单查看权限，确认继续？")
                        .negativeKey("取消",null).positiveKey("确认",(d,w)->
                            send("billing_access",ok->settings(),"visible",String.valueOf(!visible))).show());
                buttonCopy("添加员工",v->addEmployee());
                JSONArray members=data.getJSONArray("members");
                HorizontalScrollView scroll=new HorizontalScrollView(this);
                LinearLayout table=new LinearLayout(this);
                table.setOrientation(LinearLayout.VERTICAL);
                scroll.addView(table);panel.addView(scroll);
                String[] headers={"姓名 / 昵称","登录邮箱","账号状态","企业管理","查看账单","操作"};
                int[] widths={108,208,90,86,86,66};
                LinearLayout head=new LinearLayout(this);
                head.setBackgroundColor(Color.rgb(239,245,253));
                for(int j=0;j<headers.length;j++)staffCell(head,headers[j],widths[j]);
                table.addView(head);
                for(int i=0;i<members.length();i++){
                    JSONObject member=members.getJSONObject(i);
                    String id=member.getString("id"),name=member.getString("name");
                    boolean enabled=member.getInt("enabled")==1;
                    String state=!enabled?"已停用":member.getInt("initial")==1?"首次登录需改密":"已启用";
                    LinearLayout row=new LinearLayout(this);
                    table.addView(row);
                    if(selectedStaff!=null&&selectedStaff.equals(id)){
                        row.setBackgroundColor(0xffedf5ff);
                        row.post(()->{if(row.isAttachedToWindow())row.requestRectangleOnScreen(
                            new android.graphics.Rect(0,0,row.getWidth(),row.getHeight())) ;});
                    }
                    staffCell(row,name,widths[0]);
                    staffCell(row,member.getString("login"),widths[1]);
                    staffCell(row,state,widths[2]);
                    staffPermission(row,id,"section_grant",enabled,member.optInt("management")==1,widths[3]);
                    staffPermission(row,id,"member_bills",enabled,member.optBoolean("canReadBills"),widths[4]);
                    Button more=new Button(this,null,android.R.attr.borderlessButtonStyle);
                    more.setText("…");more.setContentDescription("管理 "+name);
                    row.addView(more,new LinearLayout.LayoutParams(dp(widths[5]),dp(48)));
                    PopupMenu menu=new PopupMenu(this,more);
                    more.setOnClickListener(v->menu.show());
                    menu.getMenu().add(enabled?"停用":"启用").setOnMenuItemClickListener(v->{
                        send(enabled?"disable":"enable",ok->settings(),"member",id);
                        return true;
                    });
                    if(!member.optBoolean("linked"))menu.getMenu().add("重置初始密码").setOnMenuItemClickListener(v->{
                        EditText temporary=internalText(new EditText(this),BODY_SP);
                        temporary.setInputType(129);
                        temporary.setHint("至少 12 个字符");
                        AlertDialog reset=ui.dialog(this).titleKey("重置初始密码").setView(temporary)
                            .messageKey("旧登录会失效，员工下次登录须修改密码。")
                            .negativeKey("取消",null).positiveKey("重置",null).show();
                        reset.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(view->{
                            String secret=temporary.getText().toString();
                            if(secret.trim().length()<12||secret.length()>128){
                                temporary.setError("请输入 12 至 128 个字符");
                                return;
                            }
                            temporary.setText("");
                            reset.dismiss();
                            send("reset_password",ok->settings(),"member",id,"password",secret);
                        });
                        return true;
                    });
                    menu.getMenu().add("移除").setOnMenuItemClickListener(v->{
                        ui.dialog(this).setMessage("确认移除 "+name+"？")
                        .negativeKey("取消",null).positiveKey("移除",(d,w)->
                            send("remove",ok->settings(),"member",id)).show();
                        return true;
                    });
                }
            });
        });
    }
    private void staffCell(LinearLayout row,String value,int width){
        TextView cell=new TextView(this);
        cell.setText(value);internalText(cell,BODY_SP);cell.setGravity(Gravity.CENTER);
        cell.setTextColor(Color.rgb(25,54,86));
        cell.setSingleLine();cell.setEllipsize(android.text.TextUtils.TruncateAt.END);
        row.addView(cell,new LinearLayout.LayoutParams(dp(width),dp(48)));
    }
    private void staffPermission(LinearLayout row,String id,String action,boolean enabled,boolean current,int width){
        CheckBox box=internalText(new CheckBox(this),BODY_SP);
        box.setEnabled(enabled);box.setChecked(current);
        LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(dp(48),dp(48));
        params.leftMargin=dp((width-48)/2);params.rightMargin=dp((width-48)/2);
        row.addView(box,params);
        box.setOnClickListener(v->{
            box.setChecked(current);
            if(!busy)send(action,ok->settings(),"member",id,"allowed",String.valueOf(!current));
        });
    }
    private void addEmployee(){
        pageCopy("添加员工");
        EditText name=fieldCopy("姓名或昵称",false),login=fieldCopy("登录邮箱",false);
        login.setInputType(android.text.InputType.TYPE_CLASS_TEXT|android.text.InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
        EditText pass=fieldCopy("初始密码 · 至少 12 个字符",true),repeat=fieldCopy("确认初始密码",true);
        pass.setVisibility(View.GONE);repeat.setVisibility(View.GONE);
        final String[] checked={null};
        final int[] emailRevision={0};
        login.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(Editable s){
                emailRevision[0]++;
                checked[0]=null;pass.setText("");repeat.setText("");
                pass.setVisibility(View.GONE);repeat.setVisibility(View.GONE);status.setText("");
            }
        });
        buttonCopy("确认添加",v->{
            if(busy)return;
            String email=login.getText().toString().trim(),display=name.getText().toString().trim();
            if(display.isEmpty()||!android.util.Patterns.EMAIL_ADDRESS.matcher(email).matches()){
                ui.text(status,"请填写姓名和有效邮箱。");return;
            }
            if(!email.equals(checked[0])){
                int revision=++emailRevision[0];
                send("enterprise_email_status",result->{
                    if(revision!=emailRevision[0]||!email.equals(login.getText().toString().trim())||!login.isAttachedToWindow())return;
                    String state=result.getString("accountState");
                    if("registered".equals(state)){
                        checked[0]=email;
                        ui.text(status,"该邮箱已注册，无需设置密码或更换邮箱，直接点击「确认添加」即可。");
                    }else if("new".equals(state)){
                        checked[0]=email;pass.setVisibility(View.VISIBLE);repeat.setVisibility(View.VISIBLE);
                        ui.text(status,"请设置初始密码并确认添加。");pass.requestFocus();
                    }else status.setText("pending".equals(state)?"请先完成邮箱验证。":"该账号已关联企业，请核对成员关系。");
                },"email",email);return;
            }
            if(pass.getVisibility()!=View.VISIBLE){
                send("add",ok->settings(),"login",email,"name",display);return;
            }
            String value=pass.getText().toString();
            if(value.trim().length()<12||!value.equals(repeat.getText().toString())){
                ui.text(status,"请核对密码长度和两次输入。");return;
            }
            pass.setText("");repeat.setText("");
            send("add",ok->settings(),"login",email,"name",display,"password",value);
        });
        buttonCopy("返回",v->settings());
    }
    private String yuan(long fen){return String.format(Locale.CHINA,"¥%,d.%02d",fen/100,fen%100);}
    private void addStoredPayment(JSONObject order,JSONObject wallet,LocalDate start,LocalDate end)throws JSONException{
        if(wallet==null||!BusinessOrder.canPayStored(order,BusinessOrder.number(wallet,"availableBalance",0)))return;
        final String ref=order.getString("reference");
        final long expected=BusinessOrder.due(order);
        final int current=epoch;
        final String actor=memberKey;
        buttonCopy("余额支付",button->{
            if(current!=epoch||token==null||!java.util.Objects.equals(actor,memberKey))return;
            String summary="订单 "+WalletPresentation.displayNumber(order,ref)+"\n"+CenterApi.service(order.optString("service"))+
                "\n本次从钱包余额支付 "+yuan(expected)+"。";
            new AlertDialog.Builder(this).setTitle("确认余额支付").setMessage(summary)
              .setNegativeButton("取消",null)
              .setPositiveButton("确认支付",(dialog,which)->{
                if(current!=epoch||busy||token==null||!java.util.Objects.equals(actor,memberKey))return;
                button.setEnabled(false);
                send("service_checkout",receipt->{
                    if(!BusinessOrder.storedPaid(order,receipt,expected)){
                        status.setText("付款回执待核对，请先查询原单。");return;
                    }
                    bills(start,end,ref,null);
                },"reference",ref,"useStoredBalance","true","expectedAmount",Long.toString(expected),
                    "expectedStored",Long.toString(expected));
              }).show();
        });
    }

    private void bills(LocalDate start,LocalDate end){bills(start,end,null,null);}
    private void bills(LocalDate start,LocalDate end,String focus,BusinessOrder expected){
        hostControls("wallet");
        send("me",profile->{
            if(!profile.getBoolean("canReadBills")){ui.text(status,"管理员尚未开放账单查看权限。");return;}
            LocalDate today=LocalDate.now(ZoneId.of("Asia/Shanghai"));
            LocalDate month=today.withDayOfMonth(1),monday=today.with(java.time.DayOfWeek.MONDAY);
            String[] names={"今天","昨天","本周","上周","本月","上月"};
            LocalDate[] starts={today,today.minusDays(1),monday,monday.minusWeeks(1),month,month.minusMonths(1)};
            LocalDate[] ends={today,today.minusDays(1),today,monday.minusDays(1),today,month.minusDays(1)};
            button(start+" 至 "+end,v->ui.dialog(this).titleKey("查询日期")
                .optionLabels(names,names,(dialog,index)->bills(starts[index],ends[index])).show());
            buttonCopy("自选日期",v->new DatePickerDialog(this,(picker,y,m,d)->{
                LocalDate from=LocalDate.of(y,m+1,d);
                DatePickerDialog to=new DatePickerDialog(this,(q,yy,mm,dd)->bills(from,LocalDate.of(yy,mm+1,dd)),
                    from.getYear(),from.getMonthValue()-1,from.getDayOfMonth());
                to.setTitle(ui.copy("结束日期"));to.getDatePicker().setMinDate(from.atStartOfDay(ZoneId.systemDefault()).toInstant().toEpochMilli());to.show();
            },start.getYear(),start.getMonthValue()-1,start.getDayOfMonth()).show());
            send("bills",data->{
                final int statementEpoch=epoch;
                WalletPresentation previews=administrator&&!guest&&expected==null
                    ?WalletPresentation.read(profile,data,memberKey,focus):null;
                if(previews!=null&&previews.limit>0&&focus==null)
                    buttonCopy("储值充值",v->{if(statementEpoch==epoch)previewWalletEntry(previews,null);});
                JSONObject wallet=data.optJSONObject("wallet");
                if(wallet!=null&&wallet.has("availableBalance")){
                    String available=yuan(wallet.getLong("availableBalance"));
                    labelCopy(()->ui.copy("可用余额")+"　"+available,19);
                }
                String outstanding=yuan(data.getLong("outstanding"));
                labelCopy(()->ui.copy("当前未付")+"　"+outstanding,19);
                JSONObject plan=data.optJSONObject("enterprisePlan");
                if(plan!=null){
                    String base=yuan(plan.getLong("baseFee")), seats=yuan(plan.getLong("seatFee"));
                    String deduction=yuan(plan.getLong("deduction")), due=yuan(plan.getLong("due"));
                    labelCopy("本期维护费预估　基础费 {0}　员工席位 {1}",15,base,seats);
                    labelCopy("预计抵扣 {0}　预计应付 {1}",15,deduction,due);
                    if(plan.optBoolean("issued")){
                        String remaining=yuan(plan.getLong("remaining"));
                        labelCopy("企业抵扣券余额 {0}",15,remaining);
                    }
                }
                JSONArray pending=data.optJSONArray("pendingOrders");
                if(expected!=null){
                    JSONObject locked=expected.find(pending);
                    if(locked==null){
                        label("原订单已不在待付款列表，请核对账单状态。",15);
                        pending=null;
                    }else pending=new JSONArray().put(locked);
                }
                if(focus!=null&&expected==null&&pending!=null){
                    JSONArray filtered=new JSONArray();
                    for(int i=0;i<pending.length();i++)
                        if(focus.equals(pending.getJSONObject(i).optString("reference")))filtered.put(pending.getJSONObject(i));
                    pending=filtered;
                }
                if(pending!=null&&pending.length()>0){
                    labelCopy("待付款服务订单",18);
                    for(int i=0;i<pending.length();i++){
                        JSONObject order=pending.getJSONObject(i);
                        String service=order.getString("service");
                        if(previews!=null&&"custom".equals(service)&&previews.orders.containsKey(order.optString("reference"))){
                            String quoted=order.getString("reference");
                            label(previews.orders.get(quoted).subject,16);
                            buttonCopy("查看报价和交付范围",v->{if(statementEpoch==epoch)previewWalletEntry(previews,quoted);});
                        }
                        int units=order.optInt("units",1);
                        String subject=order.getString("subject");
                        long discount=order.optLong("couponDeduction");
                        long net=BusinessOrder.due(order),paidAlready=BusinessOrder.number(order,"paid",0);
                        if(paidAlready>=net||BusinessOrder.number(order,"refunded",0)!=0)throw new JSONException("invalid balance");
                        String remaining=yuan(net-paidAlready);
                        boolean periodic="geo".equals(service)||"maintenance".equals(service);
                        labelCopy(()->ui.copy(CenterApi.service(service))+" · "+subject+" · "+
                            (periodic?ui.format("{0} 天",String.valueOf(30L*units)):ui.format("{0} 件",String.valueOf(units)))+" · "+
                            (discount>0?ui.copy("预计抵扣")+" "+yuan(discount)+" · ":"")+
                            ui.copy("待付")+" "+remaining,16);
                        if(order.has("usdtQuote")){
                            String quote=order.getString("usdtQuote");
                            labelCopy(()->ui.copy("USDT 报价")+" "+quote,15);
                        }
                        String reference=order.getString("reference");
                        boolean seat="seat_add".equals(service);
                        String target=seat?"maintenance":service;
                        boolean canVerify=data.optBoolean("paymentStatusAvailable");
                        Runnable verifyPayment=()->send("service_payment_status",receipt->{
                            if(!reference.equals(receipt.optString("reference"))){status.setText("回执与订单不符，请核对原单。");return;}
                            if(BusinessOrder.confirmed(receipt,reference,service,net)&&BusinessOrder.matchesPayment(
                                receipt,reference,service,order.getLong("price"),net,net))services(target);
                            else bills(start,end,reference,null);
                        },"reference",reference);
                        String displayNumber=WalletPresentation.displayNumber(order,reference);
                        TextView focusLabel=label(displayNumber,13);
                        focusLabel.setOnClickListener(v->{
                            if(busy||!canReadBills||token==null||statementEpoch!=epoch||!administrator||
                                !"admin".equals(profile.optString("role"))||!java.util.Objects.equals(memberKey,profile.optString("id")))return;
                            EnterprisePages.Data current=workspaceData();
                            current.start=start.toString();current.end=end.toString();current.billRef=reference;
                            current.applicationState=displayNumber+" · "+ui.copy("待付")+" "+remaining;
                            showWalletSheet(current,"receipt");
                        });
                        if(reference.equals(focus)){
                            focusLabel.setTypeface(Typeface.DEFAULT_BOLD);
                            focusLabel.post(()->focusLabel.requestRectangleOnScreen(
                                new android.graphics.Rect(0,-dp(120),focusLabel.getWidth(),dp(175))));
                        }
                        buttonCopy("返回服务",v->services(target));
                        if(seat&&"pending".equals(order.optString("seatOrderState"))&&paidAlready==0)
                            buttonCopy("取消",v->send("seat_increase_cancel",receipt->{
                                if(!"cancelled".equals(receipt.optString("state"))||
                                   !reference.equals(receipt.optString("reference",reference)))throw new JSONException("wrong cancellation");
                                services("maintenance");
                            },"reference",reference));
                        addStoredPayment(order,wallet,start,end);
                        if(data.optBoolean("checkoutAvailable")&&(!seat||"pending".equals(order.optString("seatOrderState"))))buttonCopy("去付款",v->
                            send("service_checkout",checkout->{
                                String path=checkout.getString("path");
                                if(!BusinessOrder.matchesPayment(checkout,reference,service,order.getLong("price"),net,net-paidAlready)||
                                        !path.matches("/customer/center/checkout/[A-Za-z0-9_-]{16,128}")){
                                    ui.text(status,"收银地址暂无法确认。");return;
                                }
                                try{
                                    checkoutReturn=canVerify?verifyPayment:()->bills(start,end,reference,null);
                                    startActivity(new android.content.Intent(android.content.Intent.ACTION_VIEW,
                                        android.net.Uri.parse("https://xuanjunai.xin"+path)));
                                }catch(android.content.ActivityNotFoundException missing){
                                    checkoutReturn=null;
                                    ui.text(status,"设备没有可用的浏览器。");
                                }
                            },"reference",reference));
                        if(canVerify)buttonCopy("查询到账",v->verifyPayment.run());
                    }
                }
                JSONArray entries=data.getJSONArray("items");
                if(entries.length()==0)labelCopy("所选时段暂无账单",15);
                for(int i=0;i<entries.length();i++){
                    JSONObject row=entries.getJSONObject(i);
                    LocalDate date=Instant.ofEpochSecond(row.getLong("occurred")).atZone(ZoneId.of("Asia/Shanghai")).toLocalDate();
                    TextView entry=label(date+" · "+WalletPresentation.displayNumber(row,row.getString("reference")),14);
                    if(row.getString("reference").equals(focus)){
                        entry.setTypeface(Typeface.DEFAULT_BOLD);
                        if(expected==null)entry.post(()->entry.requestRectangleOnScreen(new android.graphics.Rect(0,0,entry.getWidth(),entry.getHeight())));
                    }
                    long paid=row.getLong("paid"),sum=row.getLong("billed"),refund=row.getLong("refunded");
                    String state=refund>0&&refund==paid?"实收已全部退回":
                        paid==sum?"已付款":paid>0?"部分付款":"未付款";
                    String service=CenterApi.service(row.getString("service"));
                    labelCopy(()->ui.copy(service)+" · "+ui.copy(state)+
                        (refund>0?" · "+ui.copy("退款")+" "+yuan(refund):"")+" · "+yuan(sum-refund),16);
                    if(refund>0)labelCopy(()->ui.copy("原账单")+" "+yuan(sum),14);
                }
                String total=yuan(data.getLong("total"));
                labelCopy(()->ui.copy("区间账单合计（扣除退款）")+"　"+total,17);
            },"from",start.toString(),"to",end.toString());
        });
    }
    private void invite(String chat){
        send("directory",reply->{
            JSONArray members=reply.getJSONArray("members");
            for(int i=0;i<members.length();i++)members.getJSONObject(i).put("kind","member");
            final int opened=epoch;
            MeetingInvite.Actions membership=new MeetingInvite.Actions(){
                public void start(String room){}
                public void loadPeople(MeetingInvite view,String room){
                    if(opened!=epoch||!chat.equals(room))return;
                    view.render("call_candidates",members);
                    view.render("call_history",null);
                }
                public void invitePeople(MeetingInvite view,String room,String request,java.util.Set<String> chosen,JSONArray available){
                    if(opened!=epoch||!chat.equals(room)||!view.isShowing())return;
                    if(chosen.size()!=1){view.reviewSelection("请逐人核对共享范围。");return;}
                    for(int i=0;i<members.length();i++){
                        JSONObject person=members.optJSONObject(i);
                        if(person!=null&&chosen.contains(person.optString("id"))){
                            view.dismiss();inviteScope(chat,"member",person.optString("id"),person.optString("name"));return;
                        }
                    }
                    view.reviewSelection("请核对成员权限。");
                }
                public void addresses(MeetingInvite view,java.util.List<String> emails){
                    if(opened!=epoch||!view.isShowing())return;
                    if(emails.size()!=1){view.problem("请逐人核对共享范围。");return;}
                    String email=emails.get(0);view.dismiss();inviteScope(chat,"email",email,email);
                }
            };
            MeetingInvite view=new MeetingInvite(this,ui,membership,chat,this::history,this::settings,()->chatDrawer(chat));
            view.show();view.chooseMembers();
        });
    }
    private void inviteScope(String chat,String key,String value,String name){
        CheckBox all=internalText(new CheckBox(this),BODY_SP);ui.text(all,"允许查看此窗口全部共享历史");
        ui.dialog(this).setTitle(name).messageKey("默认仅可查看加入后的消息。").setView(all)
            .negativeKey("取消",null)
            .neutralKey("移除成员",(d,i)->send("chat_revoke",r->status.setText(
                r.optBoolean("changed")?"已移除本窗口成员":"未找到该成员"),"chat",chat,key,value))
            .positiveKey("邀请",(d,i)->send("chat_invite",r->status.setText(
                r.optBoolean("unavailable")?"请核对对方的注册邮箱。":r.optBoolean("changed")?"已邀请成员":"成员权限未改变"),
                "chat",chat,key,value,"history",all.isChecked()?"all":"new")).show();
    }
    private boolean externalRoom(String chat){
        for(int i=0;i<rooms.length();i++){
            JSONObject room=rooms.optJSONObject(i);
            if(room!=null&&chat.equals(room.optString("id")))return room.optBoolean("external");
        }
        return guest;
    }
    private void bindSectionRoom(String id,String chat,String title){
        if(guest||id==null||id.isEmpty()||chat==null||chat.isEmpty()||!sectionNames.containsKey(id))return;
        sectionRooms.put(chat,title);
        String existing=sectionIdsByChat.get(chat);
        sectionIdsByChat.put(chat,existing==null||existing.equals(id)?id:"");
    }
    // Only a consecutive run of management pages shares these IDs. No views or message bodies.
    private final class SectionTrail {
        final String tenant=materialTenant,member=memberKey;
        final java.util.ArrayDeque<android.util.Pair<String,String>> prior=new java.util.ArrayDeque<>();
        boolean valid(){
            return !guest&&token!=null&&tenant!=null&&!tenant.isEmpty()&&tenant.equals(materialTenant)&&
                member!=null&&!member.isEmpty()&&member.equals(memberKey);
        }
        boolean bound(String chat){
            String id=sectionIdsByChat.get(chat);
            return valid()&&id!=null&&!id.isEmpty()&&sectionNames.containsKey(id)&&sectionRooms.containsKey(chat);
        }
        void back(){
            if(!valid()){prior.clear();return;}
            if(prior.isEmpty()){history();return;}
            String previous=prior.peek().first,expected=prior.peek().second;
            if(!bound(previous)||!expected.equals(sectionIdsByChat.get(previous))){prior.clear();history();return;}
            // Read the current grant without recreating a missing section room.
            send("chat_list",reply->{
                if(!valid())return;
                JSONArray rows=reply.optJSONArray("sections");
                JSONObject match=null;
                for(int i=0;rows!=null&&i<rows.length();i++){
                    JSONObject row=rows.optJSONObject(i);
                    if(row==null)continue;
                    boolean sameId=expected.equals(row.opt("id")),sameChat=previous.equals(row.opt("chat"));
                    if(!sameId&&!sameChat)continue;
                    if(!sameId||!sameChat||match!=null){match=null;break;}
                    match=row;
                }
                if(match==null||!bound(previous)||!expected.equals(sectionIdsByChat.get(previous))){
                    prior.clear();chatDrafts.remove(previous);history();return;
                }
                prior.pop();
                sectionRooms.put(previous,match.getString("title"));
                open(previous,this);
            });
        }
    }
    private void chatDrawer(String chat){chatDrawer(chat,(SectionTrail)null);}
    private void chatDrawer(String chat,SectionTrail trail){
        String id=guest||chat==null?null:sectionIdsByChat.get(chat);
        String selected=id!=null&&!id.isEmpty()&&sectionNames.containsKey(id)?"section:"+id:chat==null?"project":"chat";
        chatDrawer(chat,selected,trail);
    }
    private void chatDrawer(String chat,String selected){
        chatDrawer(chat,selected,null);
    }
    private void chatDrawer(String chat,String selected,SectionTrail trail){
        if(token==null||busy)return;
        final int opened=epoch;
        EnterprisePages.Data model=workspaceData();
        for(java.util.Map.Entry<String,String> section:sectionNames.entrySet())model.sections.put("section:"+section.getKey(),section.getValue());
        JSONObject current=null;
        for(int i=0;i<rooms.length();i++){
            JSONObject room=rooms.optJSONObject(i);
            if(room==null||room.isNull("id"))continue;
            model.rooms.put("room:"+room.optString("id"),room.optString("title"));
            if(chat!=null&&chat.equals(room.optString("id")))current=room;
        }
        boolean pinned=current!=null&&current.optInt("pinned")==1;
        boolean own=current==null||current.optBoolean("own");
        String name=current==null?"新聊天":current.optString("title");
        EnterpriseDrawer drawer=new EnterpriseDrawer(this,ui,selected,model,guest,key->{
            if(opened!=epoch||busy||token==null)return;
            if(model.rooms.containsKey(key)){open(key.substring(5));return;}
            if(!guest&&model.sections.containsKey(key)){
                if(trail!=null&&!trail.valid())return;
                if(trail!=null&&key.equals(selected))return;
                send("section_open",room->{
                    if(trail!=null&&!trail.valid())return;
                    String id=room.getString("chat");bindSectionRoom(key.substring(8),id,room.getString("title"));
                    if(trail!=null&&trail.bound(chat)&&trail.bound(id)&&!chat.equals(id)){
                        trail.prior.push(android.util.Pair.create(chat,sectionIdsByChat.get(chat)));open(id,trail);
                    }else open(id);
                },"section",key.substring(8));return;
            }
            if(guest&&!java.util.Arrays.asList("chat","history","refresh","pin").contains(key))return;
            switch(key){
                case "project":history();break;
                case "chat":if(chat==null)historyList(false);break;
                case "history":historyList(false);break;
                case "apps":myApplications();break;
                case "optimization":if(lastBusinessChat!=null)optimizationPage(lastBusinessChat,"optimization");
                    else ui.text(status,"请先打开要优化的对话。");break;
                case "maintenance":if(administrator)services("maintenance");break;
                case "wallet":if(canReadBills){LocalDate today=LocalDate.now(ZoneId.of("Asia/Shanghai"));walletOverview(today,today,"");}break;
                case "new-chat":send("chat_new",r->open(r.getString("chat")),"request_id",UUID.randomUUID().toString());break;
                case "search":renderPage("search",model);break;
                case "settings":settings();break;
                case "move":if(chat!=null&&!externalRoom(chat))chooseProject(chat);break;
                case "pin":if(chat!=null)send("chat_pin",r->history(),"chat",chat,"pinned",String.valueOf(!pinned));break;
                case "rename":if(chat!=null&&own)editTitle("chat_rename",chat,name,null);break;
                case "progress":if(chat!=null&&!externalRoom(chat))taskProgress(chat);break;
                case "acp":if(chat!=null&&!externalRoom(chat))com.xuanjun.agent.AcpClient.check(this,token,null,chat);break;
                case "refresh":if(chat!=null)open(chat);break;
            }
        });
        if(chat!=null&&!sectionRooms.containsKey(chat)){
            if(!externalRoom(chat))drawer.entry("归入项目","","move");
            drawer.entry(pinned?"取消置顶":"置顶","","pin");
            if(own&&!guest)drawer.entry("重命名","","rename");
        }
        if(chat!=null&&!externalRoom(chat)){
            drawer.entry("任务进度","","progress");drawer.entry("检查 ACP 执行端","","acp");
        }
        if(chat!=null)drawer.entry("刷新","","refresh");
        drawer.showFrom(drawerPosition);
    }
    private EditText currentChatInput;
    private void open(String chat){
        SectionTrail next=new SectionTrail();
        open(chat,next.bound(chat)?next:null);
    }
    private void open(String chat,SectionTrail trail){
        page(company);
        panel.removeViewAt(0);hideEmptyMessage(status);
        String[] pending=new String[2];
        int currentPage=epoch;
        EnterpriseChat view=new EnterpriseChat(this,ui,chatHeader,panel,chatFooter,sectionRooms.get(chat),guest,action->{
            if(busy||currentPage!=epoch||token==null||(trail!=null&&!trail.valid()))return;
            switch(action){
                case "drawer":chatDrawer(chat,trail);break;
                case "invite":invite(chat);break;
                case "upload":uploadInChat(chat);break;
                case "files":listAttachments(chat);break;
                case "project":if(trail==null)history();else trail.back();break;
                case "settings":if(!guest)settings();break;
                case "chat":historyList(false);break;
                case "optimize":if(!guest&&!externalRoom(chat))optimizationPage(chat,"optimization");break;
                case "assist":if(!guest&&!externalRoom(chat)&&chat.equals(lastBusinessChat)){
                    renderPage("screen-assist",workspaceData());screenChat=chat;
                }break;
                case "send":submitChatMessage(chat,currentChatInput,pending,optimizationDrafts.contains(chat)?"optimization":"chat");break;
            }
        });
        currentChatInput=view.input;
        String senderToken=token;
        if(localContent)serving=relay.scheduleWithFixedDelay(()->{
            try{ChatAttachments.supply(getApplicationContext(),senderToken,chat);}
            catch(Exception ignored){ /* The next poll rechecks the active session. */ }
        },1,1,TimeUnit.SECONDS);
        if(!sectionRooms.containsKey(chat)){
        JSONObject current=null;
        for(int i=0;i<rooms.length();i++){
            if(chat.equals(rooms.optJSONObject(i).optString("id")))current=rooms.optJSONObject(i);
        }
        if(current==null||current.optBoolean("own")){
            view.allowInvitation();
        }
        }
        load(chat,0,view);
    }
    private void optimizationPage(String chat,String pageKey){
        // Only the current optimization view holds this route stack; leaving drops it.
        optimizationPage(chat,pageKey,new java.util.ArrayDeque<>());
    }
    private void optimizationPage(String chat,String pageKey,java.util.ArrayDeque<String> trail){
        if(token==null||guest||externalRoom(chat))return;
        page(company);panel.removeViewAt(0);hideEmptyMessage(status);
        final int opened=epoch;
        final String key=chat+"\n"+pageKey;
        String[] pending=new String[2];
        EnterpriseChat view=new EnterpriseChat(this,ui,chatHeader,panel,chatFooter,pageKey,false,route->{
            if(busy||epoch!=opened||token==null||guest||externalRoom(chat))return;
            switch(route){
                case "optimization":case "optimization-system":case "optimization-feature":case "saas-quote":
                    if(!route.equals(pageKey)){
                        trail.push(pageKey);
                        optimizationPage(chat,route,trail);
                    }
                    return;
                case "drawer":chatDrawer(chat);return;
                case "upload":uploadInChat(chat);return;
                case "files":listAttachments(chat);return;
                case "project":history();return;
                case "settings":settings();return;
                case "back":
                    if(!trail.isEmpty()){optimizationPage(chat,trail.pop(),trail);return;}
                    if(!"optimization".equals(pageKey)){optimizationPage(chat,"optimization",trail);return;}
                case "chat":open(chat);return;
                case "send":
                    if(currentChatInput.length()==0)return;
                    submitChatMessage(chat,currentChatInput,pending,"optimization",key);
                    return;
            }
        });
        currentChatInput=view.input;view.input.setText(optimizationInputs.get(key));
        view.input.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence text,int start,int count,int after){}
            public void onTextChanged(CharSequence text,int start,int before,int count){}
            public void afterTextChanged(Editable value){
                if(epoch!=opened||token==null||guest||externalRoom(chat))return;
                if(value.length()==0)optimizationInputs.remove(key);else optimizationInputs.put(key,value.toString());
            }
        });
        view.messageBubble(view.prompt(),false);view.showComposer(false,false);
    }
    private void uploadInChat(String chat){
            attachmentChat=chat;attachmentEpoch=epoch;
            android.content.Intent picker=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT);
            picker.addCategory(android.content.Intent.CATEGORY_OPENABLE);
            picker.setType("*/*");
            startActivityForResult(picker,PICK_ATTACHMENT);
    }
    @Override protected void onActivityResult(int request,int result,android.content.Intent data){
        super.onActivityResult(request,result,data);
        if((request&~255)==0x6e00){
            if(request!=pendingMaterial)return;
            java.util.function.Consumer<android.net.Uri> selected=materialSelected;
            pendingMaterial=-1;materialSelected=null;
            if(selected!=null)selected.accept(result==RESULT_OK&&data!=null?data.getData():null);
            return;
        }
        if(CopyrightFlow.ownsRequest(request)||TrademarkFlow.ownsRequest(request)){
            BusinessLink link=activeLink;
            View original=activeFlowView;
            if(link==null||original==null)return;
            java.util.function.Consumer<Boolean> finish=allowed->{
                if(link!=activeLink||original!=activeFlowView)return;
                int code=allowed?result:RESULT_CANCELED;
                android.content.Intent content=allowed?data:null;
                if(!CopyrightFlow.onActivityResult(original,request,code,content))
                    TrademarkFlow.onActivityResult(original,request,code,content);
            };
            if(result!=RESULT_OK||data==null||!administrator||token==null)finish.accept(false);
            else sendWithFailure("services",fresh->{
                if(link==activeLink)finish.accept(link.recheckGrant(fresh));
            },()->finish.accept(false));
            return;
        }
        boolean awaiting=screenAssist.awaitingConsent();
        if(awaiting&&!screenHostStarted){
            if(screenAssist.result(this,request,RESULT_CANCELED,null))return;
        }
        if(screenAssist.result(this,request,result,data)){
            if(awaiting&&!screenAssist.awaitingConsent()&&screenChat!=null){
                if(screenAssist.active())ui.text(status,"系统已授权，等待本机首帧。");
                else{
                    screenAttempt++;
                    clearPreview();
                    ui.text(status,result==RESULT_OK?"未能启动看屏，授权已释放。":"未获得系统授权，未开启看屏。");
                }
            }
            return;
        }
        if(request==PICK_LICENSE){
            if(result==RESULT_OK&&data!=null)readLicense(data.getData());
            licenseEpoch=-1;return;
        }
        if(request==PICK_LOGO||request==PICK_COVER){
            if(result==RESULT_OK&&data!=null&&data.getData()!=null)brandResult(request==PICK_COVER,data.getData());
            return;
        }
        if(request!=PICK_ATTACHMENT&&request!=SAVE_ATTACHMENT)return;
        String destination=attachmentChat;
        JSONObject file=saveAttachment;
        attachmentChat=null;
        saveAttachment=null;
        if(result!=RESULT_OK||data==null||data.getData()==null||destination==null||
                token==null||attachmentEpoch!=epoch||busy)return;
        boolean download=request==SAVE_ATTACHMENT;
        if(download&&file==null)return;
        String bearer=token;
        int current=epoch;
        android.net.Uri uri=data.getData();
        busy=true;status.setText(download?"正在下载附件…":"正在上传附件…");
        worker.submit(()->{
            try{
                if(download)ChatAttachments.download(getApplicationContext(),uri,bearer,destination,file);
                else ChatAttachments.upload(getApplicationContext(),uri,bearer,destination);
                runOnUiThread(()->{
                    if(epoch!=current)return;
                    busy=false;status.setText(download?"附件已保存。":"附件已上传到此聊天。");
                });
            }catch(Exception failed){
                runOnUiThread(()->{
                    if(epoch!=current)return;
                    busy=false;status.setText(download?"下载未完成，请核对权限后重试。":
                        "上传未完成，请核对权限或文件格式后重试。");
                });
            }
        });
    }
    private void listAttachments(String chat){
        int current=epoch;
        String bearer=token;
        busy=true;ui.text(status,"正在读取附件…");
        worker.submit(()->{
            try{
                JSONArray list=new JSONArray();
                String before="";
                do{
                    JSONObject page=ChatAttachments.request(bearer,chat,"list",new JSONObject().put("before",before));
                    JSONArray files=page.getJSONArray("files");
                    for(int i=0;i<files.length();i++)list.put(files.getJSONObject(i));
                    before=page.optString("before");
                }while(!before.isEmpty());
                String[] names=new String[list.length()];
                for(int i=0;i<names.length;i++)names[i]=list.getJSONObject(i).getString("name");
                runOnUiThread(()->{
                    if(epoch!=current)return;
                    busy=false;status.setText("");
                    UiLanguage.DialogBuilder dialog=ui.dialog(this).titleKey("当前聊天附件");
                    if(names.length==0)dialog.messageKey("暂无附件。");
                    else dialog.setItems(names,(view,index)->{
                        if(epoch!=current||token==null)return;
                        saveAttachment=list.optJSONObject(index);
                        attachmentChat=chat;attachmentEpoch=epoch;
                        android.content.Intent picker=new android.content.Intent(android.content.Intent.ACTION_CREATE_DOCUMENT);
                        picker.addCategory(android.content.Intent.CATEGORY_OPENABLE);
                        picker.setType("application/octet-stream");
                        picker.putExtra(android.content.Intent.EXTRA_TITLE,names[index]);
                        startActivityForResult(picker,SAVE_ATTACHMENT);
                    });
                    dialog.positiveKey("关闭",null).show();
                });
            }catch(Exception failed){
                runOnUiThread(()->{
                    if(epoch!=current)return;
                    busy=false;ui.text(status,"附件读取失败。");
                });
            }
        });
    }
    private void taskProgress(String chat){
        pageCopy("任务进度");
        buttonCopy("返回聊天",v->open(chat));
        buttonCopy("刷新",v->taskProgress(chat));
        send("chat_progress",reply->{
            if(!chat.equals(reply.getString("chat")))throw new JSONException("chat");
            JSONArray approvals=reply.optJSONArray("approvals");
            if(approvals!=null)for(int i=0;i<approvals.length();i++){
                JSONObject item=approvals.getJSONObject(i);
                String action=approvalKind(item.getString("kind"));
                if(action==null)continue;
                String reference=item.getString("reference"),id=item.getString("action_id");
                label("待确认 · "+action,17);
                label(item.getString("summary"),16);
                button("确认"+action,v->decideApproval(chat,reference,id,"approve"));
                buttonCopy("拒绝",v->decideApproval(chat,reference,id,"deny"));
            }
            JSONArray progress=reply.getJSONArray("progress");
            for(int i=0;i<progress.length();i++){
                JSONObject item=progress.getJSONObject(i);
                String state;
                switch(item.getString("state")){
                    case "running":state="执行中";break;
                    case "waiting":state="等待处理";break;
                    case "completed":state="已完成";break;
                    case "failed":state="失败";break;
                    case "cancelled":state="已取消";break;
                    default:state="状态待核";
                }
                label(state+" · "+item.getString("summary")+" · "+serviceTime(item.getLong("updated")),16);
            }
            if(progress.length()==0)labelCopy("暂无任务进度。",15);
        },"chat",chat);
    }
    private void decideApproval(String chat,String reference,String id,String decision){
        send("chat_approval_decide",reply->taskProgress(chat),"chat",chat,"reference",reference,
            "action_id",id,"decision",decision);
    }
    private static String approvalKind(String kind){
        switch(kind){
            case "payment":return "支付";
            case "publish":return "发布";
            case "submit":return "正式提交";
            case "delete":return "删除";
            default:return null;
        }
    }
    private void load(String chat,long after,EnterpriseChat view){
        TextView phone=view.phone;
        send("chat_open",reply->{
            if(!chat.equals(reply.getString("chat")))throw new JSONException("chat");
            if(!guest&&!reply.optBoolean("external")&&!sectionRooms.containsKey(chat)){
                lastBusinessChat=chat;chatAiName=reply.optString("aiNickname","").trim();
            }
            if(after==0)phone.setTooltipText(reply.getString("title"));
            JSONArray messages=reply.getJSONArray("messages");
            if(after==0&&messages.length()==0)view.messageBubble(view.prompt(),false);
            long cursor=after;
            for(int i=0;i<messages.length();i++){
                JSONObject item=messages.getJSONObject(i);
                String key=memberKey+":"+chat+":"+item.getLong("seq");
                android.content.SharedPreferences history=getSharedPreferences("local_messages",0);
                if(!item.isNull("content"))history.edit().putString(key,item.getString("content")).apply();
                view.messageBubble(item.getString("name")+" · "+history.getString(key,"等待来源设备同步"),memberKey!=null&&memberKey.equals(item.optString("author")));
                cursor=item.getLong("seq");
            }
            if(reply.getBoolean("more")&&cursor>after){load(chat,cursor,view);return;}
            EditText input=view.input;
            if(reply.optBoolean("groupChat")&&localContent){
                phone.setEnabled(true);phone.setAlpha(1f);
                if(guest||reply.optBoolean("external"))phone.setOnClickListener(v->{if(!busy)calls.start(chat);});
                else phone.setOnClickListener(v->{if(!busy)calls.showMeeting(chat,this::history,this::settings,()->chatDrawer(chat));});
            }
            input.setText(chatDrafts.get(chat));
            final int inputEpoch=epoch;
            input.addTextChangedListener(new TextWatcher(){
                public void beforeTextChanged(CharSequence text,int start,int count,int after){}
                public void onTextChanged(CharSequence text,int start,int before,int count){}
                public void afterTextChanged(Editable text){
                    if(epoch!=inputEpoch||input!=currentChatInput)return;
                    if(text.length()==0){chatDrafts.remove(chat);optimizationDrafts.remove(chat);}
                    else chatDrafts.put(chat,text.toString());
                }
            });
            if(reply.optBoolean("external"))labelCopy("外部讨论 · 由本企业成员唤醒 AI",14);
            view.showComposer(reply.optBoolean("external"),reply.optBoolean("groupChat"));
        },"chat",chat,"after",Long.toString(after));
    }
    private void submitChatMessage(String chat,EditText input,String[] pending,String service){
        submitChatMessage(chat,input,pending,service,null);
    }
    private void submitChatMessage(String chat,EditText input,String[] pending,String service,String optimizationKey){
        if(busy||input==null||input!=currentChatInput)return;
        String content=input.getText().toString();
        if(content.trim().isEmpty())return;
        if(!content.equals(pending[0])){pending[0]=content;pending[1]=UUID.randomUUID().toString();}
        String request=pending[1];
        Runnable finish=()->{
            if(optimizationKey!=null){
                optimizationInputs.remove(optimizationKey,content);
            }else if(content.equals(chatDrafts.get(chat))){
                chatDrafts.remove(chat);
                optimizationDrafts.remove(chat);
            }
            open(chat);
        };
        if(!localContent){ui.text(status,"服务端尚未支持本地保存，消息保留在本机。");return;}
        ChatTurn turn=new ChatTurn(chat,input);
        if(!turn.valid())return;
        currentTurn=turn;
        sendWithFailure(turn,"chat_share",saved->{
            getSharedPreferences("local_messages",0).edit().putString(memberKey+":"+chat+":"+saved.getLong("seq"),content).apply();
            if(saved.optBoolean("groupChat")&&!saved.optBoolean("wakeAI"))finish.run();
            else sendWithFailure(turn,"chat_run",started->{
                if(started.optBoolean("streamAvailable")&&chat.equals(started.getString("chat"))){
                    if(content.equals(optimizationKey==null?chatDrafts.get(chat):optimizationInputs.get(optimizationKey)))input.setText("");
                    pending[0]=pending[1]=null;
                    label("我 · "+content,16);
                    labelCopy("AI · 实时回复",16);
                    TextView preview=new TextView(this);internalText(preview,BODY_SP);panel.addView(preview);
                    String bearer=token,reference=started.getString("reference");
                    String running=started.getString("state");
                    if(started.optBoolean("cancelAvailable")&&("running".equals(running)||"waiting".equals(running)))
                        buttonCopy("停止执行",v->{
                          if(!turn.valid())return;
                          send("chat_cancel",stopped->{
                            if(!turn.latest())return;
                            String terminal=stopped.getString("state");
                            open(chat);
                            if("cancelled".equals(terminal))ui.text(status,"任务已取消。");
                          },"chat",chat,"reference",reference);
                        });
                    answerStreams.submit(()->{
                        try{
                            String terminal=CenterApi.streamReply(bearer,chat,reference,delta->runOnUiThread(()->{
                                if(turn.latest())preview.append(delta);
                            }));
                            if(terminal!=null)runOnUiThread(()->{
                                if(!turn.latest()||busy)return;
                                currentTurn=null;
                                if("completed".equals(terminal))open(chat);
                                else if("failed".equals(terminal))ui.text(status,"任务执行失败。");
                                else if("cancelled".equals(terminal))ui.text(status,"任务已取消。");
                            });
                        }catch(Exception interrupted){
                            runOnUiThread(()->{
                                if(turn.latest()&&!busy){
                                    currentTurn=null;
                                    ui.text(status,"实时回复中断，可刷新查看已保存结果。");
                                }
                            });
                        }
                    });
                }else finish.run();
            },null,"chat",chat,"request_id",request,
                "seq",Long.toString(saved.getLong("seq")),"service",service);
        },null,"chat",chat,"request_id",request,"content",content);
    }
}
