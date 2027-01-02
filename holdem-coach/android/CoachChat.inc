    // Native composer. Only the Center's own HTTPS document handles its tab proof.
    // There is no bridge to the local hand database or to arbitrary origins.
    private android.webkit.WebView coachCenterTab;
    private android.webkit.WebMessagePort coachReplyPort;
    private android.os.Handler coachTimeout;
    private static final String COACH_CENTER_PAGE=ORIGIN+"/customer/center/api/me";
    private static final String COACH_COOKIE="__Host-xj_customer";
    private EditText coachDraft;
    private TextView coachFileLabel;
    private android.webkit.WebView coachPicking;
    private boolean coachReading;
    private android.app.AlertDialog coachManageWindow;
    private boolean coachCanUseDraft(EditText draft){
        return draft==coachDraft && draft!=null && draft.isEnabled() && coachCenterTab!=null &&
            coachChatVerified && !coachChatHidden && !recheckAccount && !coachChatSending && !coachReading;
    }
    private void coachDismissHistory(){
        if(coachManageWindow!=null){coachManageWindow.dismiss();coachManageWindow=null;}
        if(coachHistoryWindow!=null){coachHistoryWindow.dismiss();coachHistoryWindow=null;}
    }
    private String coachAttachment="";
    private Button coachSmall(String title,Runnable click){
        Button b=workspaceAction(title,false,click);b.setMinWidth(0);b.setMinimumWidth(0);
        b.setTextSize(14);b.setTextColor(0xff184b91);b.setMinHeight(dp(44));b.setMinimumHeight(dp(44));
        b.setPadding(dp(3),0,dp(3),0);b.setBackground(rounded(0xfff2f6fc,18));return b;
    }
    private android.widget.ImageButton coachIcon(String name,String symbol,Runnable click){
        android.widget.ImageButton b=new android.widget.ImageButton(this);
        b.setContentDescription(name);b.setOnClickListener(v->click.run());b.setPadding(0,0,0,0);
        b.setBackground(rounded("menu".equals(symbol)||"call".equals(symbol)?0xfff4f7fc:Color.TRANSPARENT,24));
        android.graphics.Bitmap bmp=android.graphics.Bitmap.createBitmap(dp(26),dp(26),android.graphics.Bitmap.Config.ARGB_8888);
        android.graphics.Canvas c=new android.graphics.Canvas(bmp);float f=dp(26)/26f;c.scale(f,f);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);p.setStyle(Paint.Style.STROKE);p.setColor(0xff14447e);p.setStrokeWidth(1.4f);p.setStrokeCap(Paint.Cap.ROUND);
        if("menu".equals(symbol)){for(int y:new int[]{7,13,19})c.drawLine(4,y,22,y,p);}
        else if("call".equals(symbol)){
            android.graphics.Path q=new android.graphics.Path();q.moveTo(4,5);q.lineTo(7,3);q.lineTo(12,9);q.lineTo(10,12);
            q.quadTo(12,15,15,16);q.lineTo(18,14);q.lineTo(24,18);q.lineTo(22,22);q.quadTo(18,26,8,16);q.quadTo(1,9,4,5);c.drawPath(q,p);
        }else if("mic".equals(symbol)){
            c.drawRoundRect(10,3,16,16,3,3,p);c.drawArc(6,5,20,19,0,180,false,p);c.drawLine(13,19,13,23,p);c.drawLine(9,23,17,23,p);
        }else if("主页".equals(symbol)){
            c.drawLines(new float[]{3,12,13,3,13,3,23,12,6,10,6,22,6,22,20,22,20,22,20,10},p);
        }else if("牌局库".equals(symbol)){
            c.drawRoundRect(5,4,21,22,2,2,p);c.drawLine(5,17,21,17,p);c.drawLine(9,9,17,9,p);
        }else if("玄钧AI新".equals(symbol)){
            p.setColor(BLUE);c.drawRoundRect(3,4,23,20,8,8,p);c.drawLine(7,19,6,23,p);c.drawLine(6,23,11,20,p);
            p.setStrokeWidth(2.4f);c.drawPoints(new float[]{9,12,13,12,17,12},p);
        }else if("设置".equals(symbol)){
            c.drawCircle(13,13,3.5f,p);c.drawCircle(13,13,8,p);p.setStrokeWidth(2.6f);
            for(int j=0;j<8;j++){c.drawLine(13,3,13,5,p);c.rotate(45,13,13);}
        }else if("send".equals(symbol)){
            p.setStyle(Paint.Style.FILL);p.setColor(BLUE);c.drawCircle(13,13,12,p);p.setColor(Color.WHITE);p.setStrokeWidth(2);
            c.drawLine(13,19,13,7,p);c.drawLine(8,12,13,7,p);c.drawLine(13,7,18,12,p);
        }else{c.drawLine(4,13,22,13,p);c.drawLine(13,4,13,22,p);}
        b.setImageBitmap(bmp);return b;
    }
    private void coachPick(boolean speech){
        if(!coachCanUseDraft(coachDraft)||coachPicking!=null)return;
        android.content.Intent i;
        if(speech){
            i=new android.content.Intent(android.speech.RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
            i.putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE_MODEL,android.speech.RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
            i.putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE,"zh-CN");
        }else{
            i=new android.content.Intent(android.content.Intent.ACTION_OPEN_DOCUMENT).addCategory(android.content.Intent.CATEGORY_OPENABLE);
            i.setType("*/*");i.putExtra(android.content.Intent.EXTRA_MIME_TYPES,new String[]{"text/plain","image/jpeg","image/png"});i.putExtra(android.content.Intent.EXTRA_ALLOW_MULTIPLE,true);
        }
        coachPicking=coachCenterTab;
        try{startActivityForResult(i,speech?40602:40601);}
        catch(RuntimeException unavailable){coachPicking=null;feedback.setText(speech?"当前设备没有可用的语音识别服务。":"无法打开文件选择器。");}
    }
    private boolean coachChatResult(int request,int result,android.content.Intent data){
        if(request!=40601&&request!=40602)return false;
        final android.webkit.WebView active=coachPicking;coachPicking=null;
        if(active==null||active!=coachCenterTab||coachDraft==null||result!=RESULT_OK||data==null)return true;
        if(request==40602){
            List<String> speech=data.getStringArrayListExtra(android.speech.RecognizerIntent.EXTRA_RESULTS);
            if(speech!=null&&!speech.isEmpty())coachDraft.append(speech.get(0));
            return true;
        }
        final java.util.ArrayList<android.net.Uri> files=new java.util.ArrayList<>();
        if(data.getClipData()!=null){
            int count=data.getClipData().getItemCount();
            if(count>3){feedback.setText("请选一张图片或最多 3 个文本文件。");return true;}
            for(int i=0;i<count;i++)files.add(data.getClipData().getItemAt(i).getUri());
        }else if(data.getData()!=null)files.add(data.getData());
        if(files.isEmpty())return true;
        coachPendingFiles=files;coachOpenFiles();return true;
    }
    private android.app.AlertDialog coachImagePreview;
    private java.util.ArrayList<android.net.Uri> coachPendingFiles;
    private void coachDiscardPreview(){
        if(coachImagePreview!=null){coachImagePreview.dismiss();coachImagePreview=null;}
    }
    // No persistent URI grants, file paths, media collection access or upload.
    // The original is held only until decoding completes. Only reviewed words
    // are ever copied into the draft, and the user still has to press Send.
    private String coachReadImage(android.net.Uri uri,String mime)throws Exception{
        final int max=8*1024*1024;
        final byte[] image=new byte[max+1];
        android.graphics.Bitmap bitmap=null;
        try{
            int length=0;
            try(InputStream input=getContentResolver().openInputStream(uri)){
                if(input==null)throw new IOException();
                while(length<=max){
                    int n=input.read(image,length,image.length-length);
                    if(n<0)break;
                    if(n==0)throw new IOException();
                    length+=n;
                }
            }
            if(length<8||length>max)throw new IOException();
            android.graphics.BitmapFactory.Options opt=new android.graphics.BitmapFactory.Options();
            opt.inJustDecodeBounds=true;
            android.graphics.BitmapFactory.decodeByteArray(image,0,length,opt);
            int w=opt.outWidth,h=opt.outHeight;
            if(!mime.equals(opt.outMimeType)||w<=0||h<=0||(long)w*h>20000000L||
                    Math.max(w,h)>32L*Math.min(w,h))throw new IOException();
            opt.inJustDecodeBounds=false;opt.inSampleSize=1;opt.inPreferredConfig=android.graphics.Bitmap.Config.ARGB_8888;
            while(Math.max(w,h)/opt.inSampleSize>2048)opt.inSampleSize*=2;
            bitmap=android.graphics.BitmapFactory.decodeByteArray(image,0,length,opt);
            if(bitmap==null)throw new IOException();
        }finally{java.util.Arrays.fill(image,(byte)0);}
        try{
            ai.onnxruntime.OrtEnvironment.getEnvironment().setTelemetry(false);
            try(com.xuanjun.mobile.DeviceOcr reader=new com.xuanjun.mobile.DeviceOcr(getAssets())){
                String text=String.join("\n",reader.read(bitmap)).trim();
                if(text.isEmpty()||text.length()>12000)throw new IOException();
                return text;
            }
        }finally{bitmap.recycle();}
    }
    private void coachPreviewImage(String text,int epoch){
        final EditText draft=coachDraft;
        if(!coachCanUseDraft(draft)||epoch!=coachChatEpoch)return;
        coachDiscardPreview();
        LinearLayout body=column();body.setPadding(dp(16),dp(4),dp(16),0);
        body.addView(label("仅在本机识字，原图不会上传。请核对识别文字再加入草稿。",14,false));
        EditText words=field("核对识别文字",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_MULTI_LINE);
        words.setSaveEnabled(false);words.setSingleLine(false);words.setMinLines(3);words.setMaxLines(9);words.setText(text);
        body.addView(words);
        final android.app.AlertDialog dialog=coachImagePreview=new android.app.AlertDialog.Builder(this)
          .setTitle("图片识字").setView(body).setPositiveButton("加入草稿",null).setNegativeButton("取消",null).create();
        dialog.setOnDismissListener(d->{words.setText("");if(coachImagePreview==dialog)coachImagePreview=null;});
        dialog.show();
        dialog.getButton(-1).setOnClickListener(v->{
            if(coachImagePreview!=dialog||epoch!=coachChatEpoch||!coachCanUseDraft(draft)){dialog.dismiss();return;}
            String value=words.getText().toString().trim();
            if(value.isEmpty()){words.setError("请先核对识别文字。");return;}
            String current=draft.getText().toString();
            String merged=current+(current.isEmpty()?"":"\n")+value;
            if(merged.length()+coachAttachment.length()>1000){words.setError("请精简内容，正文与附件合计不超过 1000 字。");return;}
            draft.setText(merged);draft.setSelection(draft.length());dialog.dismiss();
        });
    }
    private void coachOpenFiles(){
        final android.webkit.WebView active=coachCenterTab;
        if(coachPendingFiles==null||!coachCanUseDraft(coachDraft)||active==null)return;
        final java.util.ArrayList<android.net.Uri> files=coachPendingFiles;
        coachPendingFiles=null;
        final int epoch=coachChatEpoch;
        coachReading=true;coachDraft.setEnabled(false);feedback.setText("正在本地读取所选附件…");
        network.submit(()->{
            StringBuilder builder=new StringBuilder();
            try{
                for(android.net.Uri uri:files){
                    if(uri==null||!"content".equals(uri.getScheme()))throw new IOException();
                    String mime=getContentResolver().getType(uri);
                    if("image/png".equals(mime)||"image/jpeg".equals(mime)){
                        if(files.size()!=1)throw new IOException();
                        final String text=coachReadImage(uri,mime);
                        runOnUiThread(()->{
                            if(active!=coachCenterTab||epoch!=coachChatEpoch)return;
                            coachReading=false;
                            if(coachChatHidden||recheckAccount||!coachChatVerified)return;
                            coachDraft.setEnabled(true);feedback.setText("");coachPreviewImage(text,epoch);
                        });
                        return;
                    }
                    if(!"text/plain".equals(mime))throw new IOException();
                    try(InputStream stream=getContentResolver().openInputStream(uri);ByteArrayOutputStream out=new ByteArrayOutputStream()){
                        byte[] buf=new byte[1024];int n;
                        while((n=stream.read(buf))!=-1){if(out.size()+n>4096)throw new IOException();out.write(buf,0,n);}
                        String decoded=StandardCharsets.UTF_8.newDecoder().decode(java.nio.ByteBuffer.wrap(out.toByteArray())).toString();
                        if(decoded.trim().isEmpty()||decoded.indexOf(0)>=0)throw new IOException();
                        builder.append("\n").append(decoded);
                    }
                }
                if(builder.toString().trim().isEmpty()||builder.toString().trim().length()>1000)throw new IOException();
                runOnUiThread(()->{
                    if(active!=coachCenterTab||epoch!=coachChatEpoch)return;
                    coachReading=false;
                    if(coachChatHidden||recheckAccount||!coachChatVerified)return;
                    coachAttachment=builder.toString();coachFileLabel.setText("已选 "+files.size()+" 个文本附件，仅本次发送　×");
                    coachFileLabel.setVisibility(0);
                    coachDraft.setEnabled(true);coachDraft.setText(coachDraft.getText().toString());coachDraft.setSelection(coachDraft.length());feedback.setText("");
                });
            }catch(Exception | LinkageError | OutOfMemoryError error){runOnUiThread(()->{
                if(active!=coachCenterTab||epoch!=coachChatEpoch)return;
                coachReading=false;
                if(!coachChatHidden&&!recheckAccount&&coachChatVerified)coachDraft.setEnabled(true);
                feedback.setText("请选 1 张清晰的 PNG/JPEG（8 MB、2000 万像素以内），或最多 3 个 UTF-8 文本（每个 4 KB）。");
            });}
        });
    }
    private void coachInvite(String title){coachOpenPeers("invite");}
    private void coachDevelop(EditText draft){
        LinearLayout options=column();options.setPadding(dp(14),dp(12),dp(14),dp(14));options.setBackground(rounded(Color.WHITE,18));
        android.app.Dialog d=new android.app.Dialog(this);d.requestWindowFeature(android.view.Window.FEATURE_NO_TITLE);
        LinearLayout title=new LinearLayout(this);title.setGravity(Gravity.CENTER_VERTICAL);
        title.addView(label("我要开发",16,true),new LinearLayout.LayoutParams(0,-2,1));title.addView(coachSmall("×",d::dismiss),new LinearLayout.LayoutParams(dp(44),dp(44)));options.addView(title);
        for(String[] pair:new String[][]{{"改功能","加功能"},{"开发新工具","开发新系统"}}){
            LinearLayout row=new LinearLayout(this);options.addView(row);
            for(String name:pair){
                Button item=coachSmall(name,()->{d.dismiss();if(!draft.isEnabled())return;
                    draft.setText(name+"："+draft.getText().toString().replaceFirst("^(改功能|加功能|开发新工具|开发新系统)：",""));
                    draft.requestFocus();draft.setSelection(draft.length());});
                GradientDrawable frame=rounded(Color.WHITE,10);frame.setStroke(dp(1),0xffb8d2ff);item.setBackground(frame);
                LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,dp(44),1);lp.setMargins(dp(3),dp(4),dp(3),dp(4));row.addView(item,lp);
            }
        }
        d.setContentView(options);d.getWindow().setBackgroundDrawable(new android.graphics.drawable.ColorDrawable(Color.TRANSPARENT));d.show();
        d.getWindow().setLayout(Math.min(dp(288),getResources().getDisplayMetrics().widthPixels-dp(36)),-2);
    }
    private static final class CoachThread{
        final java.util.ArrayList<String> lines=new java.util.ArrayList<>();
        final java.util.HashSet<Integer> attachmentTurns=new java.util.HashSet<>();
        String group="全部",draft="";
        String title(){String value=lines.isEmpty()?draft:lines.get(0);return value.isEmpty()?"新建对话":value.substring(0,Math.min(30,value.length()));}
    }
    private void coachResetFiles(){
        coachAttachment="";if(coachFileLabel!=null){coachFileLabel.setText("");coachFileLabel.setVisibility(8);}
    }
    private void coachHistory(java.util.ArrayList<CoachThread> all,CoachThread[] selected,EditText draft,Runnable draw,String group){
        if(!coachCanUseDraft(draft))return;
        final int epoch=coachChatEpoch;
        LinearLayout list=column();ScrollView scroll=new ScrollView(this);scroll.addView(list);
        android.app.AlertDialog d=new android.app.AlertDialog.Builder(this).setTitle("聊天记录").setView(scroll).setNegativeButton("关闭",null).create();
        LinearLayout choices=new LinearLayout(this);list.addView(choices);
        for(String g:new String[]{"全部","已归档","最近删除","本项目"}){
            Button item=coachSmall(g,()->{if(epoch!=coachChatEpoch)return;d.dismiss();coachHistory(all,selected,draft,draw,g);});
            if(g.equals(group))item.setTypeface(Typeface.DEFAULT,Typeface.BOLD);
            choices.addView(item,new LinearLayout.LayoutParams(0,-2,1));
        }
        for(CoachThread t:all)if(t.group.equals(group)){
            LinearLayout row=new LinearLayout(this);list.addView(row);
            Button select=coachSmall(t.title(),()->{
                if(!coachCanUseDraft(draft)||epoch!=coachChatEpoch||"最近删除".equals(t.group))return;
                selected[0].draft=draft.getText().toString();selected[0]=t;coachResetFiles();draft.setText(t.draft);draw.run();d.dismiss();
            });
            row.addView(select,new LinearLayout.LayoutParams(0,-2,1));
            row.addView(coachSmall("管理",()->{
                if(!coachCanUseDraft(draft)||epoch!=coachChatEpoch)return;
                String[] actions="最近删除".equals(group)?new String[]{"恢复"}:new String[]{"已归档".equals(group)?"取消归档":"归档","本项目".equals(group)?"移出项目":"移入项目","删除"};
                coachManageWindow=new android.app.AlertDialog.Builder(this).setTitle("管理").setItems(actions,(picker,i)->{
                    if(!coachCanUseDraft(draft)||epoch!=coachChatEpoch)return;
                    String op=actions[i];t.group="删除".equals(op)?"最近删除":"归档".equals(op)?"已归档":"移入项目".equals(op)?"本项目":"全部";
                    if("最近删除".equals(t.group)&&selected[0]==t){
                        t.draft=draft.getText().toString();selected[0]=new CoachThread();all.add(0,selected[0]);coachResetFiles();draft.setText("");draw.run();
                    }
                    d.dismiss();coachHistory(all,selected,draft,draw,group);
                }).show();
            }),new LinearLayout.LayoutParams(dp(54),-2));
        }
        list.addView(label("仅保存本次项目会话的记录。",14,false));coachHistoryWindow=d;d.show();
    }
    private android.app.Dialog coachHistoryWindow;
    private final java.util.ArrayList<CoachThread> coachThreads=new java.util.ArrayList<>();
    private final CoachThread[] coachCurrent={new CoachThread()};
    private String coachHistoryScope;
    private LinearLayout coachMessages;
    private boolean coachChatHidden,coachChatSending,coachChatVerified;
    private int coachChatEpoch;
    private void coachClearHistory(){
        coachHistoryScope=null;coachChatVerified=false;coachDiscardPreview();coachPendingFiles=null;
        coachThreads.clear();coachCurrent[0]=new CoachThread();
        coachDismissHistory();
        if(coachMessages!=null)coachMessages.removeAllViews();
        if(coachDraft!=null)coachDraft.setText("");
        coachResetFiles();
    }
    private void coachSuspendChat(){
        if(!coachProjectionPrompt())coachClosePeers();
        if(coachCenterTab==null)return;
        // A one-shot statement read has no chat resume protocol.
        if(coachDraft==null){coachCloseChat();return;}
        coachChatEpoch++;coachChatHidden=true;coachReading=false;coachDiscardPreview();coachPendingFiles=null;
        coachDismissHistory();
        if(coachMessages!=null)coachMessages.setVisibility(4);
        if(coachDraft!=null){coachDraft.setEnabled(false);coachDraft.setVisibility(4);}
        if(coachFileLabel!=null)coachFileLabel.setVisibility(8);
    }
    private void coachRecheckChat(){
        if(coachCenterTab==null||!coachChatHidden||coachReplyPort==null)return;
        final int seq=coachChatEpoch;
        final android.webkit.WebView tab=coachCenterTab;
        coachReplyPort.postMessage(new android.webkit.WebMessage("resume:"+seq));
        coachTimeout.postDelayed(()->{
            if(coachCenterTab==tab&&seq==coachChatEpoch&&coachChatHidden){coachLogout();}
        },30000);
    }
    private void coachCloseChat(){
        coachCloseQr();
        coachClosePeers();
        if(coachChatVerified&&coachDraft!=null)coachCurrent[0].draft=coachDraft.getText().toString();
        coachDismissHistory();coachReading=false;coachDiscardPreview();coachPendingFiles=null;
        coachChatHidden=false;coachChatSending=false;coachChatVerified=false;coachMessages=null;coachChatEpoch++;
        coachResetFiles();coachFileLabel=null;coachDraft=null;coachPicking=null;
        android.webkit.WebView tab=coachCenterTab;
        coachCenterTab=null;
        if(coachTimeout!=null){coachTimeout.removeCallbacksAndMessages(null);coachTimeout=null;}
        if(coachReplyPort!=null){coachReplyPort.close();coachReplyPort=null;}
        if(tab!=null){
            tab.stopLoading();
            tab.destroy();
            android.webkit.CookieManager.getInstance().setCookie(ORIGIN+"/",
                COACH_COOKIE+"=; Max-Age=0; Path=/; Secure; HttpOnly; SameSite=Strict");
        }
    }
    private void coachChat(){coachChat(null);}
    private void coachChat(String analysis){
        coachCloseChat();
        if(!coachGuest&&(account==null||account.isEmpty())){coachLogout();return;}
        final String owner=account;
        // Keep a pending review out of the WebView and the previous thread.
        // A pause during authorization invalidates this one-shot handoff.
        final int openedEpoch=coachChatEpoch;
        final String[] pendingReview={analysis};
        final WorkspacePages common=coachCommon();
        final Runnable[] openMenu=new Runnable[1];
        final WorkspacePages.CoachComposer page=common.coachConversation(
            ()->{if(openMenu[0]!=null)openMenu[0].run();},
            ()->coachOpenPeers("meeting"),()->coachInvite("邀请成员"),()->coachPick(false),
            ()->!coachAttachment.isEmpty(),(name,entry)->{
                if("看屏协助".equals(name))coachOpenPeers("screen");
                else if("我要开发".equals(name))coachDevelop(entry);
                else if(coachCanUseDraft(entry)){
                    if(!entry.getText().toString().contains("@玄钧AI新"))entry.setText("@玄钧AI新 "+entry.getText());
                    entry.requestFocus();entry.setSelection(entry.length());
                }
            });
        root=page.frame;content=page.body;
        root.setBackgroundColor(BACKGROUND);
        for(int i=0;i<root.getChildCount();i++)root.getChildAt(i).setBackgroundColor(Color.WHITE);
        root.setOnApplyWindowInsetsListener((v,insets)->{
            v.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),
                insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets.consumeSystemWindowInsets();
        });
        final LinearLayout messages=coachMessages=page.messages;
        final java.util.ArrayList<CoachThread> threads=coachThreads;
        final CoachThread[] thread=coachCurrent;
        final CoachThread[] answeredReview={null};
        final boolean singleReview=analysis!=null&&analysis.startsWith("赛后复盘 · NLH\n");
        final android.webkit.WebView reviewView=singleReview||analysis!=null&&analysis.startsWith("赛后重复局面 · NLH\n")?coachView:null;
        final String ownerSession=sessionRef;
        final EditText draft=coachDraft=page.field;
        draft.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(1000)});
        draft.setEnabled(false);
        final TextView send=page.action;
        send.setEnabled(false);
        coachFileLabel=page.attachment;
        coachFileLabel.setOnClickListener(v->{
            if(coachCanUseDraft(draft)){coachResetFiles();draft.setText(draft.getText().toString());draft.setSelection(draft.length());}
        });
        feedback=label("",BODY_SP,false);
        feedback.setBackgroundColor(Color.WHITE);
        feedback.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);
        feedback.setPadding(dp(20),0,dp(20),0);
        feedback.setVisibility(android.view.View.GONE);
        feedback.addTextChangedListener(new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence v,int start,int count,int after){}
            public void onTextChanged(CharSequence v,int start,int before,int count){}
            public void afterTextChanged(android.text.Editable v){
                if(draft==coachDraft)feedback.setVisibility(v.length()==0?android.view.View.GONE:android.view.View.VISIBLE);
            }
        });
        root.addView(feedback,root.indexOfChild(page.scroller)+1);
        Runnable draw=()->{
            messages.removeAllViews();
            if(thread[0].lines.isEmpty())common.coachGreeting(messages);
            for(int i=0;i<thread[0].lines.size();i++)common.coachMessage(messages,thread[0].lines.get(i),i%2==0);
            if(reviewView!=null&&answeredReview[0]==thread[0])messages.addView(coachSmall(singleReview?"返回原牌决策":"返回样本与训练",()->{
                if(!coachCanUseDraft(draft)||coachChatSending||reviewView!=coachView||
                    !owner.equals(account)||!ownerSession.equals(sessionRef)||answeredReview[0]!=thread[0])return;
                coachOpen();
            }));
            page.scroller.post(()->{if(draft==coachDraft)page.scroller.fullScroll(android.view.View.FOCUS_DOWN);});
        };
        openMenu[0]=()->{
            if(draft!=coachDraft)return;
            new android.app.AlertDialog.Builder(this).setTitle("玄钧AI新").setItems(new String[]{"新建对话","聊天记录","返回牌库"},(d,i)->{
                if(draft!=coachDraft)return;
                if(i==2){coachCloseChat();workspace("项目");return;}
                if(!coachCanUseDraft(draft))return;
                if(i==0){thread[0].draft=draft.getText().toString();thread[0]=new CoachThread();threads.add(0,thread[0]);coachResetFiles();draft.setText("");draw.run();}
                else coachHistory(threads,thread,draft,draw,"全部");
            }).show();
        };
        LinearLayout dock=coachNavBar();
        for(String name:new String[]{"主页","牌局库","玄钧AI新","设置"}){
            Button entry=coachSmall(name,()->{if(!"玄钧AI新".equals(name)){coachCloseChat();coachTab(name);}});
            entry.setTextSize(13);entry.setSingleLine(true);entry.setPadding(0,dp(2),0,dp(2));
            entry.setSelected("玄钧AI新".equals(name));
            if(!"玄钧AI新".equals(name))entry.setBackgroundColor(Color.TRANSPARENT);else {entry.setTypeface(Typeface.DEFAULT,Typeface.BOLD);entry.setTextColor(BLUE);}
            dock.addView(coachNav(name,entry),new LinearLayout.LayoutParams(0,dp(54),1));
        }
        root.addView(dock);
        setContentView(root);root.requestApplyInsets();
        if(coachGuest){
            draw.run();feedback.setText("当前为隔离试用，登录后可发送消息。");
            return;
        }
        feedback.setText("正在核对项目权限…");
        final android.webkit.WebView tab=new android.webkit.WebView(this);
        coachCenterTab=tab;
        final Runnable denied=()->{
            if(coachCenterTab!=tab)return;
            messages.removeAllViews();draft.setText("");coachCloseChat();coachLogout();
        };
        final Runnable offline=()->{
            if(coachCenterTab!=tab)return;
            messages.removeAllViews();draft.setText("");draft.setEnabled(false);send.setEnabled(false);
            coachCloseChat();feedback.setText("当前无法使用统一对话服务。请返回牌库后重试。");
        };
        final android.os.Handler timer=new android.os.Handler(android.os.Looper.getMainLooper());
        coachTimeout=timer;timer.postDelayed(offline,25000);
        final android.webkit.WebSettings cfg=tab.getSettings();
        cfg.setAllowFileAccess(false);cfg.setAllowContentAccess(false);cfg.setDomStorageEnabled(false);
        cfg.setCacheMode(android.webkit.WebSettings.LOAD_NO_CACHE);
        cfg.setMixedContentMode(android.webkit.WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        cfg.setJavaScriptEnabled(true);
        // The same-origin browser supplies Fetch Metadata. Session cookies never enter the composer.
        final String script=
            "(()=>{window.addEventListener('message',e=>{const port=e.ports[0];if(!port)return;"+
            "const id='holdem-coach',uid=e.data,send=x=>port.postMessage(JSON.stringify(x));"+
            "let scope;const require=x=>{if(!x)throw Error('access')};"+
            "async function read(path,headers,data){const r=await fetch('/customer/center/api/'+path,{"+
            "mode:'same-origin',cache:'no-store',redirect:'error',headers,...(data?{method:'POST',body:JSON.stringify(data)}:{})});"+
            "require(r.status!==401&&r.status!==403);if(!r.ok)throw Error('service');return r.json()}"+
            "async function check(){const w=await read('workspace',{'X-XJ-Settings':'1'});require(w.user_id===uid);"+
            "const list=w.projects.filter(p=>p.id===id);if(list.length===0&&!scope)throw Error('project');require(list.length===1);const p=list[0];"+
            "require(Number.isSafeInteger(p.revision)&&p.revision>0&&p.draft_scope);"+
            "const key=JSON.stringify([p.revision,p.draft_scope]);require(!scope||scope===key);scope=key;"+
            "if(!w.settings?.some(s=>s.capability==='chat'&&s.uses?.some(u=>u.project===id&&u.configured>0)))throw Error('service');return p.revision}"+
            "const fail=x=>send({state:x.message==='project'?'unavailable':x.message==='access'?'denied':'offline'});"+
            "port.onmessage=async m=>{try{const revision=await check();"+
            "if(m.data.startsWith('resume:')){send({state:'resume',scope,epoch:Number(m.data.slice(7))});return;}"+
            "const h={'X-XJ-Conversation':'1'},turns=JSON.parse(m.data);"+
            "const proof=await read('conversation',h);require(proof.user_id===uid&&proof.csrf);"+
            "const request=crypto.randomUUID().replace(/-/g,'');"+
            "const r=await read('conversation',{...h,'X-CSRF-Token':proof.csrf,'X-Desktop-Account':uid,'Content-Type':'application/json'},"+
            "{project:id,revision,request,turns});require(r.request===request&&r.user_id===uid&&r.project===id&&r.revision===revision);"+
            "require(typeof r.answer==='string'&&r.answer.trim()&&r.answer.length<=12000);await check();"+
            "send({state:'answer',answer:r.answer,scope})}catch(x){fail(x)}};"+
            "check().then(()=>send({state:'ready',scope})).catch(fail)},{once:true});return true})()";
        tab.setWebViewClient(new android.webkit.WebViewClient(){
            private boolean opened;
            @Override public boolean shouldOverrideUrlLoading(android.webkit.WebView v,android.webkit.WebResourceRequest req){return true;}
            @Override public android.webkit.WebResourceResponse shouldInterceptRequest(android.webkit.WebView v,android.webkit.WebResourceRequest req){
                String url=req.getUrl().toString();
                if(req.isForMainFrame()?COACH_CENTER_PAGE.equals(url):
                    (ORIGIN+"/customer/center/api/workspace").equals(url)||(ORIGIN+"/customer/center/api/conversation").equals(url))return null;
                return new android.webkit.WebResourceResponse("text/plain","UTF-8",new ByteArrayInputStream(new byte[0]));
            }
            @Override public void onPageFinished(android.webkit.WebView v,String url){
                if(coachCenterTab!=tab||opened)return;
                if(!COACH_CENTER_PAGE.equals(url)||!url.equals(v.getUrl())){offline.run();return;}
                opened=true;
                v.evaluateJavascript(script,ok->{
                    if(coachCenterTab!=tab)return;
                    if(!"true".equals(ok)||!COACH_CENTER_PAGE.equals(v.getUrl())){offline.run();return;}
                    final android.webkit.WebMessagePort[] ports=v.createWebMessageChannel();
                    coachReplyPort=ports[0];
                    ports[0].setWebMessageCallback(new android.webkit.WebMessagePort.WebMessageCallback(){
                        @Override public void onMessage(android.webkit.WebMessagePort port,android.webkit.WebMessage msg){
                            if(coachCenterTab!=tab||isDestroyed())return;
                            if(!owner.equals(account)||!java.util.Objects.equals(ownerSession,sessionRef)){denied.run();return;}
                            try{
                                JSONObject data=new JSONObject(msg.getData());String state=data.getString("state");
                                if("denied".equals(state)){denied.run();return;}
                                if("unavailable".equals(state)){
                                    offline.run();
                                    feedback.setText("当前账号尚未开通德州扑克私教的助手权限。可返回牌局继续复盘。");
                                    return;
                                }
                                if("resume".equals(state)&&data.getInt("epoch")!=coachChatEpoch)return;
                                if(!"resume".equals(state))timer.removeCallbacks(offline);
                                String scope=owner+"|"+ownerSession+"|"+data.getString("scope");
                                if("ready".equals(state)){
                                    if(coachChatVerified){if(!scope.equals(coachHistoryScope))denied.run();return;}
                                    if(!scope.equals(coachHistoryScope))coachClearHistory();
                                    coachHistoryScope=scope;
                                    if(pendingReview[0]!=null){
                                        if(openedEpoch==coachChatEpoch&&!coachChatHidden&&!recheckAccount&&!coachInBackground&&!coachChecking){
                                            if(!thread[0].lines.isEmpty()||!thread[0].draft.isEmpty()){
                                                thread[0]=new CoachThread();
                                                threads.add(0,thread[0]);
                                            }
                                            thread[0].draft=pendingReview[0];
                                        }
                                        pendingReview[0]=null;
                                    }
                                    if(threads.isEmpty())threads.add(thread[0]);
                                    coachChatVerified=true;draft.setText(thread[0].draft);draft.setSelection(draft.length());
                                    if(coachChatHidden&&!recheckAccount)coachRecheckChat();
                                }else if(!scope.equals(coachHistoryScope)){denied.run();return;}
                                if("answer".equals(state)){
                                    coachChatSending=false;
                                    if(reviewView!=null&&coachAttachment.isEmpty()&&analysis.equals(draft.getText().toString()))answeredReview[0]=thread[0];
                                    if(!coachAttachment.isEmpty())thread[0].attachmentTurns.add(thread[0].lines.size());
                                    thread[0].lines.add((draft.getText().toString()+(coachAttachment.isEmpty()?"":"\n[文本附件]")).trim());
                                    thread[0].lines.add(data.getString("answer"));coachResetFiles();draft.setText("");
                                }else if("resume".equals(state)){
                                    coachChatHidden=false;
                                }else if(!"ready".equals(state)){offline.run();return;}
                                if(coachChatHidden||!coachChatVerified)return;
                                draw.run();messages.setVisibility(0);draft.setVisibility(0);
                                if(!coachAttachment.isEmpty()){coachFileLabel.setVisibility(0);draft.setText(draft.getText().toString());draft.setSelection(draft.length());}
                                if(coachChatSending||coachReading)return;
                                feedback.setText("");send.setEnabled(true);draft.setEnabled(true);coachOpenFiles();
                            }catch(Exception err){offline.run();}
                        }
                    });
                    send.setOnClickListener(button->{
                        if(coachCenterTab!=tab||!send.isEnabled()||!coachCanUseDraft(draft))return;
                        if(!owner.equals(account)){denied.run();return;}
                        String text=(draft.getText().toString()+coachAttachment).trim();
                        if(text.isEmpty()){coachPick(true);return;}
                        if(text.length()>1000){feedback.setText("正文与附件合计需为 1 至 1000 字。");return;}
                        List<String> lines=thread[0].lines;
                        java.util.ArrayList<String> turns=new java.util.ArrayList<>();
                        int used=text.length();
                        for(int i=lines.size()-2;i>=0&&turns.size()<4;i-=2){
                            if(thread[0].attachmentTurns.contains(i))continue;
                            used+=lines.get(i).length()+lines.get(i+1).length();if(used>1100)break;
                            turns.add(0,lines.get(i+1));turns.add(0,lines.get(i));
                        }
                        turns.add(text);
                        coachChatSending=true;draft.setEnabled(false);send.setEnabled(false);feedback.setText("正在等待回复…");
                        timer.postDelayed(offline,90000);
                        ports[0].postMessage(new android.webkit.WebMessage(new JSONArray(turns).toString()));
                    });
                    v.postWebMessage(new android.webkit.WebMessage(owner,new android.webkit.WebMessagePort[]{ports[1]}),android.net.Uri.parse(ORIGIN));
                });
            }
        });
        android.webkit.CookieManager manager=android.webkit.CookieManager.getInstance();
        manager.setAcceptThirdPartyCookies(tab,false);
        List<HttpCookie> matching=new java.util.ArrayList<>();
        for(HttpCookie item:cookies.getCookieStore().get(URI.create(COACH_CENTER_PAGE)))
            if(COACH_COOKIE.equals(item.getName())&&item.getSecure()&&!item.hasExpired())matching.add(item);
        if(matching.size()!=1||!matching.get(0).getValue().matches("[A-Za-z0-9_-]{43}")){denied.run();return;}
        manager.setCookie(ORIGIN+"/",COACH_COOKIE+"="+matching.get(0).getValue()+"; Path=/; Secure; HttpOnly; SameSite=Strict",
            installed->{if(coachCenterTab!=tab)return;if(installed)tab.loadUrl(COACH_CENTER_PAGE);else offline.run();});
    }
