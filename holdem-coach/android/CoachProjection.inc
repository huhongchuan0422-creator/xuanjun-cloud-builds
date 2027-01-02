    // View-only. One user-initiated OS consent per stream, no persistent frames.
    private volatile boolean coachPromptOpen;
    private volatile int coachProjectionId;
    private volatile boolean coachSharing;
    private boolean coachProjectionPrompt(){return coachPromptOpen;}
    private void coachPeerProjection(boolean start){
        if(!start){
            boolean notify=coachPromptOpen||coachSharing;
            coachProjectionId++;
            coachPromptOpen=false;coachSharing=false;
            screenAssist.stop(this);
            if(notify)coachPeerFrame(null);
            return;
        }
        if(coachSharing||coachPromptOpen)return;
        if(coachGuest||account==null||!coachPeerCanShare()||isFinishing()||isDestroyed()){
            coachPeerFrame(null);return;
        }
        final int ticket=++coachProjectionId;
        coachPromptOpen=true;
        try{
            screenAssist.ask(this,new com.xuanjun.assist.FreefallFrames.Channel(){
                @Override public boolean authorized(){
                    return ticket==coachProjectionId&&(coachPromptOpen||coachSharing)&&coachPeerCanShare();
                }
                @Override public boolean offer(byte[] packet){
                    if(!authorized()||!coachSharing||packet.length<=13||packet[0]!=1)return false;
                    String jpeg=android.util.Base64.encodeToString(packet,13,packet.length-13,android.util.Base64.NO_WRAP);
                    if(!authorized())return false;
                    coachPeerFrame(jpeg);
                    return true;
                }
                @Override public void disconnect(){
                    runOnUiThread(()->{
                        if(ticket!=coachProjectionId)return;
                        coachPromptOpen=false;coachSharing=false;
                        coachPeerFrame(null);
                    });
                }
            });
        }catch(RuntimeException e){coachPeerProjection(false);}
    }
    private void coachProjectionResult(int request,int result,android.content.Intent data){
        if(screenAssist.result(this,request,result,data)&&coachPromptOpen){
            coachPromptOpen=false;
            if(result==RESULT_OK&&data!=null&&coachPeerCanShare())coachSharing=true;
            else coachPeerProjection(false);
        }
    }
    @Override public void onRequestPermissionsResult(int requestCode,String[] permissions,int[] grantResults){
        if(coachPeerPermission(requestCode,grantResults))return;
        super.onRequestPermissionsResult(requestCode,permissions,grantResults);
    }