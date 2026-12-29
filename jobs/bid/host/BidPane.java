package com.xuanjun.enterprise;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.webkit.*;
import java.io.*;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.*;
import java.util.function.BooleanSupplier;
import javax.net.ssl.HttpsURLConnection;
import org.json.JSONObject;

final class BidPane {
    static final String BASE="https://bid.invalid/";
    static final int PICK=0x5b21;
    private final ExecutorService worker=Executors.newSingleThreadExecutor();
    private final WebView web;
    private WebMessagePort channel;
    private final BooleanSupplier valid;
    private volatile HttpsURLConnection connection;
    private volatile boolean closed;
    private ValueCallback<Uri[]> chooser;
    interface Bind { void set(HttpsURLConnection c) throws Exception; }
    BidPane(Activity owner,BooleanSupplier current,String prefix,Bind bind){
        valid=current;
        web=new WebView(owner);
        web.getSettings().setAllowFileAccess(false);
        // Android's system document picker supplies content:// file descriptors.
        web.getSettings().setAllowContentAccess(true);
        web.getSettings().setJavaScriptEnabled(true);
        web.setWebViewClient(new WebViewClient(){
            @Override public void onPageFinished(WebView w,String url){
                if(closed||channel!=null||!valid.getAsBoolean()||
                   !(BASE+"host/screen.html").equals(url)||!url.equals(w.getUrl()))return;
                WebMessagePort[] ports=w.createWebMessageChannel();
                channel=ports[0];
                channel.setWebMessageCallback(new WebMessagePort.WebMessageCallback(){
                    @Override public void onMessage(WebMessagePort p,WebMessage message){
                        if(!closed&&p==channel&&valid.getAsBoolean()&&url.equals(web.getUrl())
                                &&message.getData()!=null)
                            worker.execute(()->invoke(message.getData(),prefix,bind));
                    }
                });
                w.postWebMessage(new WebMessage("bid-ready",new WebMessagePort[]{ports[1]}),Uri.parse(BASE));
            }
            @Override public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest req){return true;}
            @Override public boolean shouldOverrideUrlLoading(WebView w,String url){return true;}
            @Override public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest req){
                String url=req.getUrl().toString();
                if(!closed&&"GET".equals(req.getMethod())&&url.startsWith(BASE)){
                    String file=url.substring(BASE.length());
                    if(file.matches("host/(screen\\.html|screen\\.js|entry\\.js)|bid\\.(js|css)")){
                        String mime=file.endsWith(".js")?"text/javascript":file.endsWith(".css")?"text/css":"text/html";
                        try{return new WebResourceResponse(mime,"UTF-8",owner.getAssets().open("bid/"+file));}
                        catch(IOException ignored){}
                    }
                }
                return new WebResourceResponse("text/plain","UTF-8",null);
            }
        });
        web.setWebChromeClient(new WebChromeClient(){
            @Override public boolean onShowFileChooser(WebView w,ValueCallback<Uri[]> cb,FileChooserParams params){
                if(closed||!valid.getAsBoolean()||chooser!=null)return false;
                chooser=cb;
                try{owner.startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                    .setType("*/*").putExtra(Intent.EXTRA_MIME_TYPES,new String[]{"application/pdf","text/plain","application/vnd.openxmlformats-officedocument.wordprocessingml.document"}),PICK);}
                catch(RuntimeException ex){chooser=null;cb.onReceiveValue(null);}
                return true;
            }
        });
        web.loadUrl(BASE+"host/screen.html");
    }
    WebView view(){return web;}
    void picked(int result,Intent data){
        ValueCallback<Uri[]> cb=chooser;chooser=null;
        Uri u=data==null?null:data.getData();
        if(cb!=null)cb.onReceiveValue(!closed&&valid.getAsBoolean()&&result==Activity.RESULT_OK&&u!=null&&"content".equals(u.getScheme())?new Uri[]{u}:null);
    }
    private void invoke(String json,String prefix,Bind bind){
        if(closed)return;
        int id=0,status=503;
        JSONObject body=new JSONObject();
        try{
            JSONObject msg=new JSONObject(json);
            id=msg.getInt("id");
            String path=msg.getString("path");
            if(id<1||!path.matches("/api/bid/[A-Za-z][A-Za-z0-9_.-]{0,63}"))return;
            byte[] bytes=msg.getJSONObject("data").toString().getBytes(StandardCharsets.UTF_8);
            HttpsURLConnection c=(HttpsURLConnection)new URL("https://xuanjunai.xin"+prefix+path).openConnection();
            connection=c;
            if(closed)return;
            c.setInstanceFollowRedirects(false);c.setConnectTimeout(12000);c.setReadTimeout(60000);
            c.setRequestMethod("POST");c.setDoOutput(true);c.setFixedLengthStreamingMode(bytes.length);
            bind.set(c);
            c.setRequestProperty("Origin","https://xuanjunai.xin");
            c.setRequestProperty("Content-Type","application/json");
            try(OutputStream out=c.getOutputStream()){if(closed)return;out.write(bytes);}
            int code=c.getResponseCode();
            if(c.getContentType()==null||!c.getContentType().startsWith("application/json"))throw new IOException();
            try(InputStream in=code>=400?c.getErrorStream():c.getInputStream()){
                ByteArrayOutputStream buffer=new ByteArrayOutputStream();
                byte[] buf=new byte[8192];int n;
                while((n=in.read(buf))>=0){if(buffer.size()+n>50000000)throw new IOException();buffer.write(buf,0,n);}
                body=new JSONObject(buffer.toString("UTF-8"));status=code;
            }
        }catch(Exception ignored){status=503;}
        finally{HttpsURLConnection c=connection;connection=null;if(c!=null)c.disconnect();}
        final String reply="{\"id\":"+id+",\"status\":"+status+",\"body\":"+body.toString()+"}";
        web.post(()->{
            if(!closed&&valid.getAsBoolean()&&(BASE+"host/screen.html").equals(web.getUrl()))
                channel.postMessage(new WebMessage(reply));
        });
    }
    void close(){
        closed=true;worker.shutdownNow();
        HttpsURLConnection c=connection;if(c!=null)c.disconnect();
        if(chooser!=null){chooser.onReceiveValue(null);chooser=null;}
        if(channel!=null){channel.close();channel=null;}
        web.stopLoading();
        if(web.getParent() instanceof android.view.ViewGroup)
            ((android.view.ViewGroup)web.getParent()).removeView(web);
        web.destroy();
    }
}
