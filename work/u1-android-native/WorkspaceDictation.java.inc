    private TextView dictationButton(String label,boolean primary,Runnable click){
        TextView view=button(label,primary,click);
        host.uiLanguage().text(view,label);
        host.uiLanguage().description(view,label);
        return view;
    }

    private static final int DICTATION_PERMISSION=2465;
    private ChatDictation dictation;
    private Runnable pendingDictation;
    void stopChatDictation(){
        pendingDictation=null;
        pauseChatDictation();
    }
    void pauseChatDictation(){
        if(dictation!=null)dictation.window.dismiss();
    }
    void chatDictationPermission(int request,int[] results){
        if(request!=DICTATION_PERMISSION)return;
        Runnable start=pendingDictation;
        pendingDictation=null;
        if(start!=null&&results.length==1&&results[0]==android.content.pm.PackageManager.PERMISSION_GRANTED)
            a.getWindow().getDecorView().post(start);
        else if(start!=null)Toast.makeText(a,host.uiLanguage().copy("未获麦克风权限，仍可手动输入。"),Toast.LENGTH_SHORT).show();
    }
    private boolean localDictationAvailable(){
        if(android.os.Build.VERSION.SDK_INT<31)return false;
        try{return android.speech.SpeechRecognizer.isOnDeviceRecognitionAvailable(a);}
        catch(RuntimeException unavailable){return false;}
    }
    private void requestChatDictation(EditText field,java.util.function.BooleanSupplier current){
        if(!current.getAsBoolean()||dictation!=null||pendingDictation!=null||overlayShowing())return;
        if(!localDictationAvailable()){
            Toast.makeText(a,host.uiLanguage().copy("本机语音识别不可用，仍可手动输入。"),Toast.LENGTH_SHORT).show();
            return;
        }
        Runnable start=()->{
            if(!current.getAsBoolean()||dictation!=null||overlayShowing())return;
            ChatDictation session=new ChatDictation(field,current);
            dictation=session;
            session.window.show();
            session.start();
        };
        if(a.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)
                !=android.content.pm.PackageManager.PERMISSION_GRANTED){
            pendingDictation=start;
            a.requestPermissions(new String[]{android.Manifest.permission.RECORD_AUDIO},DICTATION_PERMISSION);
        }else start.run();
    }
    private final class ChatDictation implements android.speech.RecognitionListener{
        final Dialog window;
        final EditText field;
        final java.util.function.BooleanSupplier current;
        final TextView status,stop,insert;
        final EditText review;
        final String originalDraft;
        final int selectionStart,selectionEnd;
        android.speech.SpeechRecognizer recognizer;
        boolean finishing;
        ChatDictation(EditText field,java.util.function.BooleanSupplier current){
            this.field=field;
            this.current=current;
            originalDraft=field.getText().toString();
            int from=field.getSelectionStart(),to=field.getSelectionEnd();
            if(from<0||to<0){from=originalDraft.length();to=from;}
            selectionStart=Math.min(from,to);selectionEnd=Math.max(from,to);
            LinearLayout body=col();
            status=text("",14,INK,false);
            host.uiLanguage().text(status,"正在启动本机语音识别…");
            stop=dictationButton("停止听写",true,this::stopListening);
            review=input(host.uiLanguage().copy("语音转文字"),true);
            review.setMinLines(2);
            review.setMaxLines(4);
            review.setVisibility(View.GONE);
            insert=dictationButton("插入草稿",true,this::insertReview);
            insert.setVisibility(View.GONE);
            body.addView(status,lp(-1,-2,8));
            body.addView(stop,lp(-1,dp(44),8));
            body.addView(review,lp(-1,-2,8));
            body.addView(insert,lp(-1,dp(44),8));
            body.addView(dictationButton("取消",false,()->close()),lp(-1,dp(44),8));
            window=host.uiLanguage().dialog(a).titleKey("语音转文字").setView(body).create();
            window.setOnDismissListener(ignored->{
                if(dictation==this)dictation=null;
                releaseRecognizer();
            });
        }
        void releaseRecognizer(){
            android.speech.SpeechRecognizer old=recognizer;
            recognizer=null;
            if(old==null)return;
            try{old.cancel();}catch(RuntimeException unavailable){}
            try{old.destroy();}catch(RuntimeException unavailable){}
        }
        void close(){window.dismiss();}
        boolean live(){return dictation==this&&window.isShowing()&&current.getAsBoolean();}
        boolean listening(){return live()&&recognizer!=null&&!finishing;}
        void insertReview(){
            if(!live()){close();return;}
            if(review.getVisibility()!=View.VISIBLE)return;
            String value=review.getText().toString();
            if(value.trim().isEmpty()){
                review.requestFocus();return;
            }
            android.text.Editable draft=field.getText();
            if(!originalDraft.contentEquals(draft)){
                host.uiLanguage().text(status,"原草稿已变化。请取消后重新听写。");
                insert.setEnabled(false);
                return;
            }
            draft.replace(selectionStart,selectionEnd,value);
            field.setSelection(Math.min(draft.length(),selectionStart+value.length()));
            close();
        }
        void start(){
            if(!live()){close();return;}
            try{
                recognizer=android.speech.SpeechRecognizer.createOnDeviceSpeechRecognizer(a);
                recognizer.setRecognitionListener(this);
                android.content.Intent intent=new android.content.Intent(android.speech.RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
                intent.putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE_MODEL,android.speech.RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
                intent.putExtra(android.speech.RecognizerIntent.EXTRA_PARTIAL_RESULTS,true);
                intent.putExtra(android.speech.RecognizerIntent.EXTRA_PREFER_OFFLINE,true);
                recognizer.startListening(intent);
            }catch(RuntimeException unavailable){onError(0);}
        }
        void awaitFinalResult(){
            finishing=true;
            stop.setEnabled(false);
            host.uiLanguage().text(status,"正在整理听写结果…");
        }
        void stopListening(){
            if(!listening())return;
            awaitFinalResult();
            try{recognizer.stopListening();}catch(RuntimeException unavailable){onError(0);}
        }
        String transcript(android.os.Bundle data){
            ArrayList<String> lines=data==null?null:data.getStringArrayList(android.speech.SpeechRecognizer.RESULTS_RECOGNITION);
            return lines==null||lines.isEmpty()||lines.get(0)==null?"":lines.get(0);
        }
        public void onReadyForSpeech(android.os.Bundle params){if(listening())host.uiLanguage().text(status,"请说话");}
        public void onBeginningOfSpeech(){}
        public void onRmsChanged(float rms){}
        public void onBufferReceived(byte[] buffer){}
        public void onEndOfSpeech(){if(listening())awaitFinalResult();}
        public void onPartialResults(android.os.Bundle data){
            String value=transcript(data);
            if(listening()&&!value.trim().isEmpty())host.uiLanguage().rawText(status,value);
        }
        public void onResults(android.os.Bundle data){
            String value=transcript(data);
            if(!live()){close();return;}
            if(recognizer==null)return;
            if(value.trim().isEmpty()){onError(0);return;}
            stop.setVisibility(View.GONE);
            host.uiLanguage().text(status,"请核对或修改听写结果，再插入草稿。");
            review.setText(value);
            review.setVisibility(View.VISIBLE);
            insert.setVisibility(View.VISIBLE);
            releaseRecognizer();
        }
        public void onError(int error){
            if(!live()){close();return;}
            if(review.getVisibility()==View.VISIBLE)return;
            stop.setEnabled(false);
            releaseRecognizer();
            host.uiLanguage().text(status,"本机未取得转写结果，请关闭后重试或手动输入。");
        }
        public void onEvent(int type,android.os.Bundle params){}
    }
