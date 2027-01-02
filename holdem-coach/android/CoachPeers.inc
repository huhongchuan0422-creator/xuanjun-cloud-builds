    // Only signed local assets can use this message channel. The Center cookie stays native.
    private android.webkit.WebView coachPeerView;
    private android.webkit.WebMessagePort coachPeerPort;
    private android.app.Dialog coachPeerDialog;
    private android.webkit.PermissionRequest coachMicPermission;
    private volatile boolean coachPeerSharing;
    private volatile long coachShareUntil;
    private String coachShareRoom,coachPeerOwner,coachPeerRef,coachPeerBinding;
    private JSONObject coachPeerLeave;
    private final java.util.concurrent.atomic.AtomicBoolean coachFrameBusy=new java.util.concurrent.atomic.AtomicBoolean();
    private boolean coachPeerCanShare(){
        return coachPeerSharing&&coachPeerView!=null&&coachPeerPort!=null&&!coachGuest&&!isDestroyed()
          &&account!=null&&account.equals(coachPeerOwner)&&sessionRef!=null&&sessionRef.equals(coachPeerRef)
          &&android.os.SystemClock.elapsedRealtime()<coachShareUntil;
    }
    private void coachPeerFrame(final String image){
        if(image!=null&&(!coachPeerCanShare()||image.length()>1600000||coachFrameBusy.getAndSet(true)))return;
        final android.webkit.WebMessagePort port=coachPeerPort;
        runOnUiThread(()->{
            try{
                if(port==null||port!=coachPeerPort)return;
                if(image==null){coachPeerSharing=false;coachShareUntil=0;}
                else if(!coachPeerCanShare())return;
                port.postMessage(new android.webkit.WebMessage(new JSONObject().put("op","frame")
                    .put("image",image==null?JSONObject.NULL:image).toString()));
            }catch(Exception ignored){}finally{if(image!=null)coachFrameBusy.set(false);}
        });
    }
    private void coachStopProjection(){
        boolean stop=coachPeerSharing;
        coachPeerSharing=false;coachShareUntil=0;coachShareRoom=null;
        if(stop)coachPeerProjection(false);
    }
    private boolean coachPeerPermission(int code,int[] results){
        if(code!=40701)return false;
        android.webkit.PermissionRequest request=coachMicPermission;coachMicPermission=null;
        if(request!=null){
            if(results!=null&&results.length==1&&results[0]==android.content.pm.PackageManager.PERMISSION_GRANTED
               &&coachPeerView!=null&&coachPeerPort!=null&&!coachGuest&&account!=null&&account.equals(coachPeerOwner)
               &&!coachChatHidden&&!recheckAccount&&sessionRef!=null&&sessionRef.equals(coachPeerRef))
                request.grant(new String[]{android.webkit.PermissionRequest.RESOURCE_AUDIO_CAPTURE});
            else request.deny();
        }
        return true;
    }
    private void coachClosePeers(){
        coachStopProjection();
        if(coachMicPermission!=null){coachMicPermission.deny();coachMicPermission=null;}
        final JSONObject hang=coachPeerLeave;coachPeerLeave=null;
        final String owner=coachPeerOwner,ref=coachPeerRef,binding=coachPeerBinding;
        if(hang!=null&&owner!=null&&binding!=null&&!network.isShutdown())network.submit(()->{
            if(owner.equals(account)&&ref!=null&&ref.equals(sessionRef))coachSend(owner,1,binding,"peer",hang);
        });
        coachPeerOwner=null;coachPeerRef=null;coachPeerBinding=null;
        if(coachPeerPort!=null){coachPeerPort.close();coachPeerPort=null;}
        android.app.Dialog dialog=coachPeerDialog;coachPeerDialog=null;
        if(dialog!=null){dialog.setOnDismissListener(null);dialog.dismiss();}
        if(coachPeerView!=null){coachPeerView.stopLoading();coachPeerView.destroy();coachPeerView=null;}
    }
    private void coachRunPeer(android.webkit.WebView w,android.webkit.WebMessagePort port,String owner,String ref,JSONObject msg){
        if(w!=coachPeerView||port!=coachPeerPort||coachGuest||!owner.equals(account)||!ref.equals(sessionRef))return;
        String op=msg.optString("op");
        if("dismiss".equals(op)){coachClosePeers();return;}
        if("stop".equals(op)){coachStopProjection();return;}
        if("project".equals(op)){
            coachPeerSharing=true;
            if(!coachChatHidden&&!recheckAccount&&coachPeerCanShare())coachPeerProjection(true);
            else coachPeerFrame(null);
            return;
        }
        final int serial=msg.optInt("serial",0);
        final String path=msg.optString("path"),binding=msg.optString("binding");
        final JSONObject body=msg.optJSONObject("body");
        if(serial<1||!("session".equals(path)&&body==null&&binding.isEmpty()||
            "peer".equals(path)&&body!=null&&body.toString().length()<=45000&&binding.matches("[a-zA-Z0-9%_.!~*'()-]{1,2500}")))return;
        network.submit(()->{
            if(!owner.equals(account)||!ref.equals(sessionRef))return;
            final JSONObject result=coachSend(owner,serial,binding,path,body);
            runOnUiThread(()->{
                if(w!=coachPeerView||port!=coachPeerPort||!owner.equals(account)||!ref.equals(sessionRef))return;
                try{
                    int status=result.optInt("status");
                    if(status==401){coachClosePeers();coachLogout();return;}
                    if(body!=null){
                        JSONObject data=result.optJSONObject("data");
                        String action=body.optString("op");
                        if(status==200&&"join".equals(action)){
                            coachPeerBinding=binding;
                            coachPeerLeave=new JSONObject().put("op","hangup").put("id",body.getString("id")).put("nonce",body.getString("nonce"));
                        }
                        if("leave".equals(action)||"hangup".equals(action)){coachPeerLeave=null;coachStopProjection();}
                        if(status!=200)coachStopProjection();
                        else if("poll".equals(action)||"share".equals(action)){
                            boolean same=coachPeerLeave!=null&&data!=null&&data.getString("id").equals(coachPeerLeave.getString("id"))
                               &&data.getString("selfId").equals(data.optString("share"));
                            JSONArray peers=same?data.optJSONArray("participants"):null;
                            int joined=0;
                            if(peers!=null)for(int i=0;i<peers.length();i++)if("joined".equals(peers.getJSONObject(i).optString("state")))joined++;
                            if(same&&joined==2){
                                coachShareRoom=data.getString("id");coachShareUntil=android.os.SystemClock.elapsedRealtime()+5500;
                            }else coachStopProjection();
                        }
                    }
                    port.postMessage(new android.webkit.WebMessage(result.toString()));
                }catch(Exception failure){coachClosePeers();}
            });
        });
    }
    private void coachOpenPeers(String mode){
        if(coachGuest||account==null||sessionRef==null||coachChatHidden||recheckAccount)return;
        coachClosePeers();
        final String owner=coachPeerOwner=account,ref=coachPeerRef=sessionRef;
        final android.webkit.WebView w=coachPeerView=new android.webkit.WebView(this);
        final android.app.Dialog dlg=coachPeerDialog=new android.app.Dialog(this);
        dlg.requestWindowFeature(android.view.Window.FEATURE_NO_TITLE);
        dlg.setContentView(w);dlg.setOnDismissListener(ignored->{if(dlg==coachPeerDialog)coachClosePeers();});
        final String page=APP_ORIGIN+"/peers.html#"+mode;
        android.webkit.WebSettings cfg=w.getSettings();
        cfg.setAllowFileAccess(false);cfg.setAllowContentAccess(false);cfg.setDomStorageEnabled(false);
        cfg.setMediaPlaybackRequiresUserGesture(false);cfg.setJavaScriptEnabled(true);
        cfg.setMixedContentMode(android.webkit.WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        cfg.setCacheMode(android.webkit.WebSettings.LOAD_NO_CACHE);
        w.setWebChromeClient(new android.webkit.WebChromeClient(){
            @Override public void onPermissionRequest(android.webkit.PermissionRequest request){
                String[] wanted=request.getResources();
                if(w!=coachPeerView||coachPeerPort==null||coachMicPermission!=null||!ref.equals(sessionRef)||!owner.equals(account)
                   ||!page.equals(w.getUrl())||!"https".equals(request.getOrigin().getScheme())||!"coach.local.invalid".equals(request.getOrigin().getAuthority())
                   ||wanted.length!=1||!android.webkit.PermissionRequest.RESOURCE_AUDIO_CAPTURE.equals(wanted[0])){
                    request.deny();return;
                }
                coachMicPermission=request;
                if(checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)==android.content.pm.PackageManager.PERMISSION_GRANTED)
                    coachPeerPermission(40701,new int[]{android.content.pm.PackageManager.PERMISSION_GRANTED});
                else requestPermissions(new String[]{android.Manifest.permission.RECORD_AUDIO},40701);
            }
            @Override public void onPermissionRequestCanceled(android.webkit.PermissionRequest req){
                if(req==coachMicPermission)coachMicPermission=null;
            }
        });
        w.setWebViewClient(new android.webkit.WebViewClient(){
            boolean sent=false;
            @Override public boolean shouldOverrideUrlLoading(android.webkit.WebView v,android.webkit.WebResourceRequest r){return true;}
            @Override public android.webkit.WebResourceResponse shouldInterceptRequest(android.webkit.WebView v,android.webkit.WebResourceRequest r){
                android.net.Uri u=r.getUrl();String path=u.getPath();
                if("GET".equals(r.getMethod())&&APP_ORIGIN.equals(u.getScheme()+"://"+u.getAuthority())&&
                   ("/peers.html".equals(path)||"/peer-page.mjs".equals(path)||"/peer-android.mjs".equals(path))){
                    try{
                        Map<String,String> headers=new java.util.HashMap<>();
                        headers.put("Content-Security-Policy","default-src 'none'; script-src 'self'; img-src data:; media-src blob:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'");
                        return new android.webkit.WebResourceResponse(path.endsWith(".html")?"text/html":"application/javascript","UTF-8",200,"OK",headers,getAssets().open("coach"+path));
                    }catch(Exception ignored){}
                }
                return new android.webkit.WebResourceResponse("text/plain","UTF-8",404,"Not found",null,null);
            }
            @Override public void onPageFinished(android.webkit.WebView v,String url){
                if(sent||w!=coachPeerView||!page.equals(w.getUrl()))return;
                sent=true;
                final android.webkit.WebMessagePort[] ports=w.createWebMessageChannel();
                coachPeerPort=ports[0];
                ports[0].setWebMessageCallback(new android.webkit.WebMessagePort.WebMessageCallback(){
                    @Override public void onMessage(android.webkit.WebMessagePort port,android.webkit.WebMessage msg){
                        try{coachRunPeer(w,port,owner,ref,new JSONObject(msg.getData()));}
                        catch(Exception invalid){if(w==coachPeerView)coachClosePeers();}
                    }
                });
                w.postWebMessage(new android.webkit.WebMessage("meeting",new android.webkit.WebMessagePort[]{ports[1]}),android.net.Uri.parse(APP_ORIGIN));
            }
        });
        dlg.show();dlg.getWindow().setLayout(-1,-1);w.loadUrl(page);
    }
