package com.xuanjun.customer.review;

import android.app.*;
import android.content.*;
import android.graphics.Bitmap;
import android.graphics.Color;
import android.net.Uri;
import android.net.http.SslError;
import android.os.Bundle;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import java.io.ByteArrayInputStream;
import java.util.Collections;

public final class MainActivity extends Activity {
    private LinearLayout bar;
    private HorizontalScrollView shortcuts;
    private void showTools(boolean visible){
        int state=visible?View.VISIBLE:View.GONE;
        bar.setVisibility(state);
        status.setVisibility(state);
        if(shortcuts!=null)shortcuts.setVisibility(state);
    }
    // Watch only the public login section's visibility. No native bridge or form access.
    private static final String LOGIN_LAYOUT =
        "(()=>{const a=document.querySelector('main #auth');if(!a)return null;"+
        "if(!window.__xjLoginLayout){const nodes=[...document.querySelectorAll('body>header,body>footer')];"+
        "const heading=document.getElementById('auth-title');if(heading){"+
        "const title=()=>{if(heading.textContent.split(' ').join('')==='登录玄钧AI新')heading.textContent='登录';};"+
        "new MutationObserver(title).observe(heading,{childList:true,characterData:true,subtree:true});title();}"+
        "const hero=document.createElement('div');hero.id='xj-login-brand';"+
        "Object.assign(hero.style,{height:'clamp(150px,28svh,284px)',display:'flex',alignItems:'center',justifyContent:'center',background:'linear-gradient(174deg,#fff 12%,#e0eeff 66%,#f3f7ff)',overflow:'hidden'});"+
        "const brand=document.createElement('div');brand.style.flex='0 0 42%';"+
        "const mark=document.createElement('img');mark.alt='玄钧AI新';mark.src='/customer/center/xj-mobile-logo.png';"+
        "Object.assign(mark.style,{width:'100%',display:'block',maxWidth:'190px',mixBlendMode:'multiply',filter:'brightness(1.025)'});"+
        "const line=document.createElement('div');line.textContent='连接你的未来';"+
        "Object.assign(line.style,{fontSize:'clamp(16px,5vw,23px)',fontWeight:'600',marginLeft:'4%',color:'#112747'});"+
        "brand.append(mark,line);const art=document.createElement('img');art.alt='';art.src='/customer/center/xj-mobile-letter.png';"+
        "Object.assign(art.style,{width:'49%',maxWidth:'270px',marginTop:'8%'});hero.append(brand,art);"+
        "document.body.insertBefore(hero,document.querySelector('main'));"+
        "const old=nodes.map(n=>[n.style.display,n.style.getPropertyPriority('display')]);"+
        "let previous=null;const sync=()=>{const login=!a.hidden;if(login===previous)return;"+
        "hero.style.display=login?'flex':'none';"+
        "nodes.forEach((n,i)=>n.style.setProperty('display',login?'none':old[i][0],login?'important':old[i][1]));"+
        "if(previous!==null)console.debug('xj:auth-visibility');previous=login;};"+
        "window.__xjLoginLayout=new MutationObserver(sync);"+
        "const flags={attributes:true,attributeFilter:['hidden']};"+
        "window.__xjLoginLayout.observe(a,flags);"+
        "document.querySelectorAll('main #account,main #my-projects,main #workspace,main #benefits,main #project').forEach(n=>"+
        "new MutationObserver(()=>console.debug('xj:auth-visibility')).observe(n,flags));sync();}"+
        "if(!a.hidden)return true;"+
        "if([...document.querySelectorAll('main #account,main #my-projects,main #workspace,main #benefits,main #project')].some(n=>!n.hidden))return false;"+
        "return null;})()";
    private int pageGeneration;
    private boolean waitingForCenter;
    private final Runnable centerTimeout=()->{
        if(waitingForCenter&&!isFinishing())error("登录页面未能加载，请检查网络后重试。");
    };
    private void coverCenter(WebView view){
        pageGeneration++;
        waitingForCenter=true;
        view.setVisibility(View.INVISIBLE);
        showTools(false);
        root.removeCallbacks(centerTimeout);
        root.postDelayed(centerTimeout,25000);
    }
    private void syncLayout(WebView view){
        if(view!=page||failed||view.getUrl()==null||!view.getUrl().startsWith(Routes.CENTER))return;
        int generation=pageGeneration;
        view.evaluateJavascript(LOGIN_LAYOUT,result->{
            if(view!=page||failed||generation!=pageGeneration||
                    (!"true".equals(result)&&!"false".equals(result)))return;
            if(!waitingForCenter){showTools(!"true".equals(result));return;}
            view.postVisualStateCallback(generation,new WebView.VisualStateCallback(){
                @Override public void onComplete(long request){
                    if(view!=page||failed||generation!=pageGeneration)return;
                    waitingForCenter=false;
                    root.removeCallbacks(centerTimeout);
                    showTools(!"true".equals(result));
                    view.setVisibility(View.VISIBLE);
                }
            });
        });
    }
    private WebView page;
    private TextView status;
    private LinearLayout root;
    private boolean failed;
    private boolean initialLanding;
    private final Runnable retryLanding = () -> {
        if (page!=null && failed && !isFinishing() && hasWindowFocus()) home();
    };
    private int dp(int x) { return Math.round(getResources().getDisplayMetrics().density*x); }
    private Button button(String text, View.OnClickListener action){
        Button b = new Button(this);
        b.setText(text); b.setOnClickListener(action); b.setTextColor(0xff1259ac);
        b.setBackgroundColor(Color.WHITE); b.setMinimumHeight(dp(48)); return b;
    }
    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        com.xuanjun.mobile.ClientUpdates.attach(this,()->{
            if(page==null||page.getProgress()<100)return true;
            WindowInsets insets=page.getRootWindowInsets();
            if(android.os.Build.VERSION.SDK_INT>=30&&insets!=null&&insets.isVisible(WindowInsets.Type.ime()))return true;
            WebView.HitTestResult hit=page.getHitTestResult();
            return page.hasFocus()&&hit!=null&&hit.getType()==WebView.HitTestResult.EDIT_TEXT_TYPE;
        });
        root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(0xfff3f7fc);
        root.setOnApplyWindowInsetsListener((v,i)->{
            v.setPadding(i.getSystemWindowInsetLeft(), i.getSystemWindowInsetTop(),
                         i.getSystemWindowInsetRight(), i.getSystemWindowInsetBottom());
            return i;
        });
        bar = new LinearLayout(this);
        bar.setGravity(Gravity.CENTER_VERTICAL);
        bar.setBackgroundColor(Color.WHITE);
        bar.addView(button("返回",v->back()));
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.xuanjun);
        logo.setContentDescription("玄钧AI新");
        logo.setAdjustViewBounds(true);
        bar.addView(logo,new LinearLayout.LayoutParams(0,dp(36),1));
        bar.addView(button("玄钧AI新",v->home()));
        bar.addView(button("ACP",v->com.xuanjun.agent.AcpClient.check(this,null,
            CookieManager.getInstance().getCookie(Routes.CENTER),null)));
        bar.addView(button("重试",v->home()));
        root.addView(bar);
        if (Routes.VERIFIED!=0) {
            shortcuts=new HorizontalScrollView(this);
            LinearLayout choices=new LinearLayout(this);
            String[] names={"云端桌面","管理后台","交付中心","汇总","GEO"};
            for(int i=0;i<names.length;i++){
                final String destination=Routes.entry(i,Routes.VERIFIED);
                if(destination!=null)choices.addView(button(names[i],v->{
                    initialLanding=false;
                    root.removeCallbacks(retryLanding);
                    if(page==null)initPage();
                    failed=false;
                    page.setVisibility(View.VISIBLE);
                    status.setText("正在通过官网核对账号和项目权限…");
                    page.loadUrl(destination);
                }));
            }
            shortcuts.addView(choices);
            root.addView(shortcuts,new LinearLayout.LayoutParams(-1,dp(48)));
        }
        status = new TextView(this);
        status.setTextColor(0xff174b81);
        status.setPadding(dp(16),dp(10),dp(16),dp(10));
        root.addView(status);
        showTools(false);
        setContentView(root);
        WebView.setWebContentsDebuggingEnabled(false);
        home();
        initialLanding=true;
    }
    private void home() {
        initialLanding=false;
        root.removeCallbacks(retryLanding);
        if (page==null) initPage();
        failed=false; coverCenter(page);
        status.setText("正在连接玄钧AI新…");
        page.loadUrl(Routes.HOME);
    }
    private void initPage() {
        page = new WebView(this);
        root.addView(page,new LinearLayout.LayoutParams(-1,0,1));
        WebSettings s=page.getSettings();
        s.setAllowContentAccess(false); s.setAllowFileAccess(false);
        s.setAllowFileAccessFromFileURLs(false); s.setAllowUniversalAccessFromFileURLs(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        s.setJavaScriptCanOpenWindowsAutomatically(false); s.setSupportMultipleWindows(true);
        s.setJavaScriptEnabled(true); s.setDomStorageEnabled(true);
        s.setGeolocationEnabled(false); s.setCacheMode(WebSettings.LOAD_NO_CACHE);
        s.setSaveFormData(false);
        CookieManager.getInstance().setAcceptThirdPartyCookies(page,false);
        page.setWebChromeClient(new WebChromeClient(){
            @Override public boolean onConsoleMessage(ConsoleMessage message){
                if(!"xj:auth-visibility".equals(message.message()))return false;
                if(page!=null)syncLayout(page);
                return true;
            }
            @Override public boolean onCreateWindow(WebView v,boolean d,boolean g,android.os.Message m){
                status.setText("已阻止新窗口。请在官网办理外部操作。");return false;
            }
            @Override public boolean onShowFileChooser(WebView v,ValueCallback<Uri[]> cb,FileChooserParams p){
                cb.onReceiveValue(null);status.setText("当前版本暂不支持文件上传。");return true;
            }
        });
        page.setDownloadListener((url,ua,cd,mime,size)->status.setText("当前版本暂不支持附件下载。"));
        page.setWebViewClient(new WebViewClient(){
            @Override public boolean shouldOverrideUrlLoading(WebView v,WebResourceRequest req){
                String raw=req.getUrl().toString();
                Routes.Action a=Routes.navigation(raw,req.getMethod(),req.isForMainFrame(),req.hasGesture(),req.isRedirect());
                if(a==Routes.Action.CENTER)return false;
                if(a==Routes.Action.CONFIRM) confirm(raw);
                else if(req.isForMainFrame()) status.setText("已阻止未经允许的跳转。");
                return true;
            }
            @Override public WebResourceResponse shouldInterceptRequest(WebView v,WebResourceRequest req){
                if(!req.isForMainFrame()&&"GET".equals(req.getMethod())){
                    String resource=req.getUrl().toString();
                    int id=resource.equals(Routes.CENTER+"xj-mobile-logo.png")?R.drawable.xuanjun:
                        resource.equals(Routes.CENTER+"xj-mobile-letter.png")?R.drawable.login_letter:0;
                    if(id!=0)return new WebResourceResponse("image/png",null,getResources().openRawResource(id));
                }
                if(Routes.resource(req.getUrl().toString(),req.getMethod(),req.isForMainFrame()))return null;
                return new WebResourceResponse("text/plain","utf-8",403,"Blocked",
                    Collections.emptyMap(),new ByteArrayInputStream(new byte[0]));
            }
            @Override public void onPageStarted(WebView v,String url,Bitmap icon){
                if(v==page && !Routes.landing(url))initialLanding=false;
                if(v!=page)return;
                if(url.startsWith(Routes.CENTER))coverCenter(v);
                else{
                    pageGeneration++;waitingForCenter=false;root.removeCallbacks(centerTimeout);
                    showTools(true);v.setVisibility(View.VISIBLE);
                }
                if(!Routes.resource(url,"GET",true)) { v.stopLoading(); error("已拦截外部页面。"); }
            }
            @Override public void onPageFinished(WebView v,String url){
                if(v==page)initialLanding=false;
                if(v==page && !failed)status.setText(url.startsWith(Routes.CENTER)
                    ? "玄钧AI新 · xuanjunai.xin" : "官网工作区 · xuanjunai.xin");
                syncLayout(v);
            }
            @Override public void onReceivedError(WebView v,WebResourceRequest r,WebResourceError e){
                if(v!=page || !r.isForMainFrame())return;
                boolean coldDns=initialLanding && e.getErrorCode()==ERROR_HOST_LOOKUP &&
                    "GET".equals(r.getMethod()) && Routes.landing(r.getUrl().toString());
                initialLanding=false;
                if(coldDns){
                    error("域名解析失败，稍后将重试一次。");
                    root.postDelayed(retryLanding,6500);
                    return;
                }
                String reason;
                switch(e.getErrorCode()){
                    case ERROR_HOST_LOOKUP: reason="域名解析失败"; break;
                    case ERROR_TIMEOUT: reason="连接超时"; break;
                    case ERROR_CONNECT: reason="连接失败"; break;
                    case ERROR_FAILED_SSL_HANDSHAKE: reason="证书验证失败"; break;
                    case ERROR_IO: reason="网络读写失败"; break;
                    default: reason="页面加载失败"; break;
                }
                error("无法连接官网。"+reason+"，请检查网络后点重试。");
            }
            @Override public void onReceivedHttpError(WebView v,WebResourceRequest r,WebResourceResponse resp){
                if(v!=page)return;
                if(r.isForMainFrame()) error("玄钧AI新暂不可用，请稍后重试。");
                else if(resp.getStatusCode()>=500 && Routes.resource(r.getUrl().toString(),r.getMethod(),false)){
                    failed=true;showTools(true);status.setText("官网服务暂不可用。点重试重新打开玄钧AI新。");
                }
            }
            @Override public void onReceivedSslError(WebView v,SslErrorHandler h,SslError e){
                h.cancel(); if(v==page)error("证书验证失败，已停止连接。请核对设备时间和网络。");
            }
            @Override public boolean onRenderProcessGone(WebView v,RenderProcessGoneDetail detail){
                if(v==page){ dispose(); error("页面已中断，请点重试重新打开。"); }
                return true;
            }
        });
    }
    private void error(String msg){
        initialLanding=false;
        root.removeCallbacks(retryLanding);
        failed=true; showTools(true); status.setText(msg);
        if(page!=null)page.setVisibility(View.GONE);
    }
    private void confirm(String raw) {
        Uri uri=Uri.parse(raw);
        new AlertDialog.Builder(this).setTitle("离开玄钧AI新？")
            .setMessage("将在外部应用打开 HTTPS 网站\n"+uri.getHost()+"\n不会附带玄钧AI新的登录信息。")
            .setNegativeButton("取消",null).setPositiveButton("继续打开",(d,i)->{
                try { startActivity(new Intent(Intent.ACTION_VIEW,uri).addCategory(Intent.CATEGORY_BROWSABLE)); }
                catch(ActivityNotFoundException|SecurityException e){status.setText("没有可用的外部浏览器。");}
            }).show();
    }
    private void back(){
        if(page!=null && page.canGoBack()){
            WebBackForwardList list=page.copyBackForwardList();
            int prev=list.getCurrentIndex()-1;
            if(prev>=0 && Routes.resource(list.getItemAtIndex(prev).getUrl(),"GET",true)){
                failed=false; page.setVisibility(View.VISIBLE); page.goBack();return;
            }
        }
        finish();
    }
    @Override public void onBackPressed(){back();}
    private void dispose(){if(page!=null){root.removeView(page);page.destroy();page=null;}}
    @Override protected void onDestroy(){
        if(root!=null)root.removeCallbacks(retryLanding);
        dispose();super.onDestroy();
    }
}
