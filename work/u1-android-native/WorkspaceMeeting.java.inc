    private static final int MEETING_MIC=2471,MEETING_CAMERA=2472;
    private NativeMeetingController meeting,meetingPermissionOwner;
    private MessageInbox.Link meetingOrigin,meetingReturn;
    private String meetingReturnAccount;
    private int meetingPermissionCode;
    private boolean meetingExperts;
    private int meetingInvitationRevision;
    private final Set<String> meetingSelected=new LinkedHashSet<>();

    private boolean meetingPage(String route){
        return "meeting".equals(route)||"meeting-invite".equals(route);
    }
    boolean meetingActive(){
        return meeting!=null&&meeting.available()&&(meeting.preparing()||meeting.room!=null);
    }
    private void openMeeting(MessageInbox.Link link,MessageInbox.Room room){
        closeMeeting();
        try{
            NativeMeetingSignaling signaling=host.meetingRoom(link,room);
            meeting=new NativeMeetingController(a,room.title,signaling,this::refreshMeeting);
            meetingOrigin=link;
            show("meeting");
            if(active("meeting")&&meeting!=null)meeting.listen();
        }catch(java.io.IOException unavailable){
            LinearLayout note=col();note.addView(text("共享群聊授权已变化，请在消息中重新打开。",15,INK,false));
            dialog("会议通话",note);
        }
    }
    void closeMeeting(){
        NativeMeetingController old=meeting;
        // Keep the request slot occupied until Android returns the old permission result.
        meeting=null;meetingOrigin=null;meetingPermissionOwner=null;meetingSelected.clear();
        if(old!=null)old.close();
    }
    private void meetingBackToRoom(){
        meetingReturn=meetingOrigin;
        meetingReturnAccount=host.personalAccount();
    }
    private MessageInbox.Link takeMeetingReturn(){
        MessageInbox.Link returning=java.util.Objects.equals(meetingReturnAccount,host.personalAccount())?meetingReturn:null;
        meetingReturn=null;meetingReturnAccount=null;
        return returning;
    }
    private void refreshMeeting(){
        if(meeting==null||!meetingPage(page))return;
        if(active("meeting-invite")&&meeting.invitationRevision!=meetingInvitationRevision){back();return;}
        main.removeAllViews();
        if(active("meeting-invite"))meetingInvitePage();else meetingRoomPage();
    }
    private void meetingRoomPage(){
        NativeMeetingController current=meeting;
        LinearLayout card=col();card.setPadding(dp(16),dp(16),dp(16),dp(16));
        card.setBackground(bg(WHITE,16,0xffdfe9f5));main.addView(card,lp(-1,-2,20));
        LinearLayout header=line();
        header.addView(text("企业讨论",16,INK,true),weight(-2));
        header.addView(text(current==null?"会议未开始":current.status,14,INK,false),lp(-2,-2,0));
        card.addView(header);
        if(current==null){
            card.addView(text("请从消息里的企业共享群聊进入会议。",14,INK,false),lp(-1,-2,10));return;
        }
        card.addView(text(current.roomTitle,14,INK,false),lp(-1,-2,8));
        boolean ready=current.available()&&!current.preparing();
        NativeMeetingSignaling.Snapshot snapshot=current.room;
        boolean canInvite=snapshot==null||current.joined&&snapshot.selfId.equals(snapshot.caller);
        TextView invite=button("邀请通话",false,()->{
            if(meeting!=current||!current.available())return;
            meetingSelected.clear();meetingExperts=false;
            meetingInvitationRevision=current.invitationRevision;
            show("meeting-invite");current.loadChoices();
        });
        invite.setEnabled(ready&&canInvite);
        card.addView(invite,lp(-1,dp(44),10));
        TextView start=button(current.canJoin()?"接听通话":"开始通话",true,()->{
            if(meeting!=current)return;
            if(current.canJoin()){current.join();return;}
            LinearLayout note=col();note.addView(text("将呼叫本对话内全部成员。",15,INK,false));
            note.addView(button("开始通话",true,()->{overlay.dismiss();if(meeting==current)current.startAll();}),
                lp(-1,dp(44),10));
            dialog("开始通话",note);
        });
        start.setEnabled(ready&&!current.joined);
        card.addView(start,lp(-1,dp(44),10));
        TextView end=button(current.incoming()?"拒绝":"结束通话",false,current::end);
        end.setEnabled(current.available()&&(current.room!=null||current.preparing()));
        card.addView(end,lp(-1,dp(44),10));
        if(!current.joined)return;
        LinearLayout controls=line();
        controls.addView(button(current.microphone?"关闭麦克风":"开启麦克风",false,()->{
            if(current.microphone)current.microphone(false);else meetingCapture(current,MEETING_MIC);
        }),weight(dp(44)));
        controls.addView(button(current.camera?"关闭摄像头":"开启摄像头",false,()->{
            if(current.camera)current.camera(false,null);else meetingCapture(current,MEETING_CAMERA);
        }),weight(dp(44)));
        card.addView(controls,lp(-1,dp(44),10));
        if(snapshot==null)return;
        for(NativeMeetingSignaling.Participant peer:snapshot.participants.values()){
            if(snapshot.selfId.equals(peer.id))continue;
            String media=current.peers.get(peer.id);
            card.addView(text(peer.name+" · "+meetingPeerState(peer.state,media),14,INK,false),lp(-1,-2,10));
            if(!peer.joined())continue;
            View remote=current.renderer(peer.id);
            if(remote==null)continue;
            if(remote.getParent() instanceof android.view.ViewGroup)
                ((android.view.ViewGroup)remote.getParent()).removeView(remote);
            remote.setContentDescription(peer.name+"的视频");
            remote.setVisibility(current.videoFrames.contains(peer.id)?View.VISIBLE:View.GONE);
            card.addView(remote,lp(-1,dp(158),4));
        }
    }
    private String meetingPeerState(String participation,String media){
        if(!"joined".equals(participation)){
            if("ringing".equals(participation))return "等待接听";
            if("declined".equals(participation))return "已拒绝";
            return "已离开";
        }
        if("REMOTE_VIDEO_FRAMES_AVAILABLE".equals(media))return "已收到视频帧";
        if("TRANSPORT_CONNECTED".equals(media))return "媒体传输已连接";
        if("RECONNECTING".equals(media))return "媒体连接暂中断";
        if("PEER_FAILED".equals(media)||"SIGNAL_REJECTED".equals(media))return "媒体连接未完成";
        return "已加入 · 连接中";
    }
    private void meetingInvitePage(){
        NativeMeetingController current=meeting;
        if(current==null){empty("请从企业共享群聊重新进入。");return;}
        LinearLayout tabs=line();
        tabs.addView(button("本企业成员",!meetingExperts,()->{meetingExperts=false;refreshMeeting();}),weight(dp(44)));
        tabs.addView(button("外部专家",meetingExperts,()->{meetingExperts=true;refreshMeeting();}),weight(dp(44)));
        main.addView(tabs,lp(-1,dp(44),6));
        main.addView(text(current.status,14,INK,false),lp(-1,-2,10));
        TextView send=button("邀请通话",true,()->{
            if(meeting==current)current.invite(new LinkedHashSet<>(meetingSelected));
        });
        send.setEnabled(current.available()&&!current.preparing()&&!meetingSelected.isEmpty());
        for(NativeMeetingSignaling.Candidate item:current.candidates){
            if(meetingExperts!="expert".equals(item.kind))continue;
            android.widget.CheckBox member=new android.widget.CheckBox(a);
            String name=item.name.isEmpty()?item.fullname:item.name;
            member.setText(item.maskedEmail.isEmpty()?name:name+"\n"+item.maskedEmail);
            member.setTextColor(INK);member.setGravity(Gravity.CENTER_VERTICAL);
            member.setChecked(meetingSelected.contains(item.id));
            member.setOnCheckedChangeListener((view,checked)->{
                if(checked)meetingSelected.add(item.id);else meetingSelected.remove(item.id);
                send.setEnabled(current.available()&&!current.preparing()&&!meetingSelected.isEmpty());
            });
            main.addView(member,lp(-1,-2,10));
        }
        main.addView(send,lp(-1,dp(44),12));
        main.addView(text("邀请历史",15,INK,true),lp(-1,-2,10));
        if(current.history==null){
            main.addView(text("邀请历史暂未取得。",14,INK,false),lp(-1,-2,3));return;
        }
        int count=0;
        for(int i=0;i<current.history.length();i++){
            org.json.JSONObject record=current.history.optJSONObject(i);
            if(record==null)continue;
            org.json.JSONArray participants=record.optJSONArray("participants");
            if(participants==null)continue;
            for(int j=0;j<participants.length();j++){
                org.json.JSONObject person=participants.optJSONObject(j);
                if(person==null||record.optString("caller").equals(person.optString("id")))continue;
                String name=person.optString("name"),state=person.optString("state");
                if(name.isEmpty())continue;
                String label="missed".equals(state)?"未接听":"joined".equals(state)?"已加入":meetingPeerState(state,"");
                main.addView(text(name+" · "+label,14,INK,false),lp(-1,-2,3));count++;
            }
        }
        if(count==0)main.addView(text("暂无邀请记录",14,INK,false),lp(-1,-2,3));
    }
    private void meetingCapture(NativeMeetingController current,int request){
        if(meeting!=current||!active("meeting")||!current.available()||!current.joined||meetingPermissionCode!=0)return;
        String permission=request==MEETING_MIC?android.Manifest.permission.RECORD_AUDIO:android.Manifest.permission.CAMERA;
        if(a.checkSelfPermission(permission)==android.content.pm.PackageManager.PERMISSION_GRANTED){
            enableMeetingCapture(current,request);return;
        }
        meetingPermissionOwner=current;meetingPermissionCode=request;
        try{a.requestPermissions(new String[]{permission},request);}
        catch(RuntimeException unavailable){
            meetingPermissionOwner=null;meetingPermissionCode=0;
            android.widget.Toast.makeText(a,"暂时无法申请采集权限，请重试。",android.widget.Toast.LENGTH_SHORT).show();
        }
    }
    boolean meetingPermission(int request,int[] result){
        if(request!=MEETING_MIC&&request!=MEETING_CAMERA)return false;
        NativeMeetingController owner=meetingPermissionOwner;
        if(request!=meetingPermissionCode)return true;
        meetingPermissionOwner=null;meetingPermissionCode=0;
        if(owner==null||owner!=meeting||!active("meeting")||!owner.available()||!owner.joined)return true;
        if(result.length==1&&result[0]==android.content.pm.PackageManager.PERMISSION_GRANTED)
            enableMeetingCapture(owner,request);
        else android.widget.Toast.makeText(a,"未授权，本次未开启采集。",android.widget.Toast.LENGTH_SHORT).show();
        return true;
    }
    private void enableMeetingCapture(NativeMeetingController current,int request){
        if(meeting!=current||!active("meeting")||!current.available()||!current.joined)return;
        if(request==MEETING_MIC){current.microphone(true);return;}
        List<String> devices=current.cameras();
        if(devices.isEmpty()){
            android.widget.Toast.makeText(a,"未找到可用的摄像头。",android.widget.Toast.LENGTH_SHORT).show();return;
        }
        LinearLayout options=col();
        for(String device:devices)options.addView(button("摄像头 "+device,false,()->{
            overlay.dismiss();if(meeting==current&&active("meeting"))current.camera(true,device);
        }),lp(-1,dp(44),8));
        dialog("选择摄像头",options);
    }
