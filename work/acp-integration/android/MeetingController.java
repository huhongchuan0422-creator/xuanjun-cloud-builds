package com.xuanjun.enterprise;

import android.app.*;
import android.content.Intent;
import android.os.*;
import android.speech.*;
import android.webkit.*;
import android.widget.Toast;
import com.xuanjun.mobile.CenterApi;
import com.xuanjun.mobile.UiLanguage;
import java.io.*;
import java.util.*;
import java.util.concurrent.*;
import org.json.JSONObject;
import org.json.JSONArray;

final class MeetingController implements MeetingInvite.Actions {
    interface Ask {boolean draft(String chat,String text);}
    private final ArrayList<String> captions=new ArrayList<>();
    private AlertDialog selection;
    private void clearSelection(){
        captions.clear();
        if(selection!=null){selection.dismiss();selection=null;}
    }
    static String selectedText(String[] lines,boolean[] checked){
        if(lines.length!=checked.length)return "";
        StringBuilder result=new StringBuilder();
        for(int i=0;i<lines.length;i++)if(checked[i]&&!lines[i].trim().isEmpty()){
            if(result.length()>0)result.append('\n');
            result.append(lines[i]);
        }
        return result.toString();
    }
    static boolean putSelection(Map<String,String> drafts,String chat,String text){
        if(chat==null||text.trim().isEmpty()||!drafts.getOrDefault(chat,"").isEmpty())return false;
        drafts.put(chat,"@AI "+text);
        return true;
    }
    private void chooseCaptions(){
        if(call==null||chat==null||!consent||captions.isEmpty()){
            notice("请在全员同意转写并有字幕后选择内容");return;
        }
        if(selection!=null&&selection.isShowing())return;
        String session=call,room=chat;
        String[] lines=captions.toArray(new String[0]);
        boolean[] checked=new boolean[lines.length];
        UiLanguage ui=language.get();
        selection=new AlertDialog.Builder(host).setTitle(ui.copy("选择要向 AI 提问的字幕"))
            .setMultiChoiceItems(lines,checked,(d,i,on)->checked[i]=on)
            .setNegativeButton(ui.copy("取消"),null)
            .setPositiveButton(ui.copy("预览"),(d,b)->{
                if(selection!=d||!consent||!session.equals(call)||!room.equals(chat))return;
                String text=selectedText(lines,checked);
                if(text.isEmpty()){notice("尚未选择字幕");return;}
                selection=new AlertDialog.Builder(host).setTitle(ui.copy("仅将以下内容放入聊天草稿"))
                    .setMessage("@AI "+text).setNegativeButton(ui.copy("取消"),null)
                    .setPositiveButton(ui.copy("确认放入草稿"),(preview,which)->{
                        if(selection!=preview||!consent||!session.equals(call)||!room.equals(chat))return;
                        notice(ask.draft(room,text)?"已放入原聊天草稿，挂断后可编辑发送":"原聊天已有草稿，请先处理后再试");
                    }).show();
            }).show();
    }
    private final Activity host;
    private final java.util.function.Supplier<UiLanguage> language;
    private final Ask ask;
    private final ScheduledExecutorService worker=Executors.newSingleThreadScheduledExecutor();
    private String token,chat,call;
    private WebView web;
    private Dialog dialog;
    private MeetingInvite invite;
    private ScheduledFuture<?> watch;
    private SpeechRecognizer speech;
    private boolean consent,muted,checking;
    private static final String ORIGIN="https://voice.xuanjun.invalid/";

    MeetingController(Activity host,java.util.function.Supplier<UiLanguage> language,Ask ask){
        this.host=host;this.language=language;this.ask=ask;
    }
    boolean inCall(){return call!=null||dialog!=null||checking||invite!=null;}
    void login(String bearer){
        logout();
        token=bearer;
        watch=worker.scheduleWithFixedDelay(()->host.runOnUiThread(()->{
            if(token!=null&&call==null&&!checking&&invite==null&&host.hasWindowFocus())request(null);
        }),2,4,TimeUnit.SECONDS);
    }
    public void start(String room){if(token!=null&&call==null&&!checking)request(room);}
    void showMeeting(String room,Runnable home,Runnable settings,Runnable drawer){
        if(token==null||invite!=null||call!=null||checking){notice("语音讨论暂不可用");return;}
        MeetingInvite view=new MeetingInvite(host,language.get(),this,room,home,settings,drawer);
        invite=view;
        view.setOnDismissListener(d->{if(invite==view)invite=null;});
        view.show();
    }
    public void loadPeople(MeetingInvite view,String room){
        String auth=token;
        if(auth==null||view!=invite)return;
        for(String action:new String[]{"call_candidates","call_history"}){
            worker.execute(()->{
                JSONArray found=null;
                try{
                    JSONObject response=CenterApi.post(false,auth,action,new String[]{"chat",room});
                    if(room.equals(response.optString("chat",room)))found=response.getJSONArray("items");
                }catch(Exception unavailable){/* Never substitute the full company directory. */}
                final JSONArray items=found;
                host.runOnUiThread(()->{
                    if(auth.equals(token)&&view==invite&&view.isShowing())view.render(action,items);
                });
            });
        }
    }
    public void invitePeople(MeetingInvite view,String room,String requestId,Set<String> selected,JSONArray candidates){
        if(token==null||invite!=view||checking||call!=null){view.failed();return;}
        String auth=token;
        Set<String> targets=new HashSet<>(selected);
        checking=true;
        worker.execute(()->{
            String confirmed=null;
            try{
                String[] args=EnterpriseEntry.invite(room,requestId,targets,candidates,null);
                JSONObject reply=CenterApi.post(false,auth,"call_invite",args);
                confirmed=EnterpriseEntry.verifiedCall(reply,room,targets,null);
            }catch(Exception rejected){/* A failed directed invite must never ring the whole chat. */}
            final String id=confirmed;
            host.runOnUiThread(()->{
                if(!auth.equals(token))return;
                checking=false;
                if(view!=invite||!view.isShowing()||call!=null)return;
                if(id==null){view.failed();return;}
                call=id;chat=room;view.dismiss();microphone();
            });
        });
    }
    private void request(String room){
        checking=true;
        String auth=token;
        worker.execute(()->{
            try{
                JSONObject response=room==null?CenterApi.post(false,auth,"call_check",new String[0]):
                    CenterApi.post(false,auth,"call_start",new String[]{"chat",room});
                host.runOnUiThread(()->{
                    checking=false;
                    if(!auth.equals(token)||!response.has("call")||call!=null)return;
                    call=response.optString("call");chat=response.optString("chat");
                    if(room!=null){microphone();return;}
                    AlertDialog incoming=language.get().dialog(host).titleKey("语音来电").messageKey("聊天成员邀请你加入语音讨论。")
                        .positiveKey("接听",(d,i)->microphone())
                        .negativeKey("拒绝",(d,i)->leave()).create();
                    incoming.setOnCancelListener(d->leave());
                    incoming.show();
                });
            }catch(Exception error){host.runOnUiThread(()->{checking=false;if(room!=null)notice("语音讨论暂不可用");});}
        });
    }
    private void microphone(){
        if(host.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)==0)permission(true);
        else host.requestPermissions(new String[]{android.Manifest.permission.RECORD_AUDIO},745);
    }
    void permission(boolean granted){
        if(call==null)return;
        if(!granted){leave();return;}
        String html;
        try(InputStream in=host.getAssets().open("meeting.html");ByteArrayOutputStream out=new ByteArrayOutputStream()){
            byte[] buffer=new byte[8192];
            int n;
            while((n=in.read(buffer))!=-1)out.write(buffer,0,n);
            html=out.toString("UTF-8");
        }catch(IOException error){leave();return;}
        web=new WebView(host);
        web.getSettings().setJavaScriptEnabled(true);
        web.getSettings().setMediaPlaybackRequiresUserGesture(false);
        web.getSettings().setAllowFileAccess(false);
        web.getSettings().setAllowContentAccess(false);
        web.setWebViewClient(new WebViewClient(){
            @Override public void onPageFinished(WebView view,String url){
                if(view==web)view.evaluateJavascript("document.getElementById('ask').onclick=()=>{bridge({action:'chooseCaptions'})}",null);
            }
            @Override public boolean shouldOverrideUrlLoading(WebView view,WebResourceRequest request){return true;}
        });
        web.setWebChromeClient(new WebChromeClient(){
            @Override public void onPermissionRequest(PermissionRequest req){
                if(web!=null&&ORIGIN.equals(req.getOrigin().toString())&&Arrays.asList(req.getResources()).contains(PermissionRequest.RESOURCE_AUDIO_CAPTURE))
                    req.grant(new String[]{PermissionRequest.RESOURCE_AUDIO_CAPTURE});
                else req.deny();
            }
        });
        String current=call;
        WebView source=web;
        web.addJavascriptInterface(new Object(){
            @JavascriptInterface public void post(String raw){
                host.runOnUiThread(()->{if(current.equals(call)&&MeetingController.this.web==source)message(raw);});
            }
        },"Meeting");
        dialog=new Dialog(host);
        dialog.requestWindowFeature(android.view.Window.FEATURE_NO_TITLE);
        dialog.setContentView(web);
        dialog.setOnDismissListener(d->{if(current.equals(call))leave();});
        dialog.show();
        dialog.getWindow().setLayout(-1,(int)(host.getResources().getDisplayMetrics().heightPixels*.72));
        web.loadDataWithBaseURL(ORIGIN,html,"text/html","UTF-8",null);
    }
    private void message(String raw){
        try{
            JSONObject m=new JSONObject(raw);
            String action=m.getString("action");
            if(action.equals("leave")){leave();return;}
            if(action.equals("chooseCaptions")){chooseCaptions();return;}
            if(action.equals("note")){
                if(consent&&!m.optString("text","").trim().isEmpty())captions.add(m.getString("text"));
                if(consent)try(FileOutputStream out=host.openFileOutput("meeting-"+call+".txt",Activity.MODE_APPEND)){
                    out.write((m.getString("text")+"\n").getBytes("UTF-8"));
                }
                return;
            }
            if(action.equals("mute")||action.equals("record")){
                if(action.equals("mute"))muted=m.getBoolean("enabled");
                else {consent=m.getBoolean("enabled");if(!consent)clearSelection();}
                updateSpeech();return;
            }
            if(!Arrays.asList("call_join","call_signal","call_poll","call_consent").contains(action))return;
            int id=m.getInt("id");
            String auth=token,current=call;
            ArrayList<String> args=new ArrayList<>(Arrays.asList("chat",chat,"call",call));
            for(String key:new String[]{"signal","target","after","consent"})
                if(m.has(key)){args.add(key);args.add(m.getString(key));}
            worker.execute(()->{
                try{
                    JSONObject value=CenterApi.post(false,auth,action,args.toArray(new String[0]));
                    host.runOnUiThread(()->{
                        if(current.equals(call)&&web!=null)web.evaluateJavascript("reply("+id+","+value+")",null);
                    });
                }catch(Exception error){host.runOnUiThread(()->{if(current.equals(call))leave();});}
            });
        }catch(Exception error){notice("通话操作未完成");}
    }
    private void updateSpeech(){
        if(speech!=null){speech.cancel();speech.destroy();speech=null;}
        if(!consent||muted)return;
        if(Build.VERSION.SDK_INT<31||!SpeechRecognizer.isOnDeviceRecognitionAvailable(host)){
            notice("本机离线转写不可用，通话继续");return;
        }
        SpeechRecognizer engine=SpeechRecognizer.createOnDeviceSpeechRecognizer(host);
        speech=engine;
        Intent intent=new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
        intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE,"zh-CN");
        intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL,RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
        engine.setRecognitionListener(new RecognitionListener(){
            public void onResults(Bundle b){
                if(speech!=engine||web==null)return;
                ArrayList<String> lines=b.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
                if(lines!=null&&!lines.isEmpty())web.evaluateJavascript("caption("+JSONObject.quote(lines.get(0))+")",null);
                engine.startListening(intent);
            }
            public void onError(int code){
                if(speech!=engine)return;
                if(code==SpeechRecognizer.ERROR_NO_MATCH||code==SpeechRecognizer.ERROR_SPEECH_TIMEOUT)engine.startListening(intent);
                else notice("本机转写中断，通话继续");
            }
            public void onReadyForSpeech(Bundle b){} public void onBeginningOfSpeech(){}
            public void onRmsChanged(float f){} public void onBufferReceived(byte[] b){}
            public void onEndOfSpeech(){} public void onPartialResults(Bundle b){}
            public void onEvent(int i,Bundle b){}
        });
        engine.startListening(intent);
    }
    private void notice(String text){Toast.makeText(host,language.get().copy(text),Toast.LENGTH_SHORT).show();}
    private void leave(){
        if(call==null)return;
        String current=call,room=chat,auth=token;
        call=null;chat=null;consent=false;muted=false;
        clearSelection();
        updateSpeech();
        if(dialog!=null){dialog.dismiss();dialog=null;}
        if(web!=null){web.destroy();web=null;}
        worker.execute(()->{
            try{CenterApi.post(false,auth,"call_leave",new String[]{"chat",room,"call",current});}
            catch(Exception ignored){/* Server expires inactive participants. */}
        });
    }
    void logout(){
        if(watch!=null)watch.cancel(false);
        if(invite!=null){invite.dismiss();invite=null;}
        checking=false;leave();token=null;
    }
    void destroy(){logout();worker.shutdown();}
}
