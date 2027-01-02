    private static final int MEETING_MIC=2471,MEETING_CAMERA=2472;
    private NativeMeetingController meeting,meetingPermissionOwner;
    private MessageInbox.Link meetingOrigin,meetingReturn;
    private String meetingReturnAccount;
    private int meetingPermissionCode;
    private String meetingPermissionCall;
    private boolean meetingExperts;
    private int meetingInvitationRevision;
    private final Set<String> meetingSelected=new LinkedHashSet<>();
    private static final int ASSISTANT_MIC=2473;
    private AssistantCall assistantCall,permissionCall;

    private void openAssistantCall(EditText field,ConversationList.Entry entry,CompanyThread thread,
            CustomerSettings.Selection selected,java.util.function.BooleanSupplier accountLive){
        if(assistantCall!=null||meetingActive()||!accountLive.getAsBoolean()||!field.isAttachedToWindow())return;
        stopChatDictation();
        assistantCall=new AssistantCall(entry,thread,selected,accountLive);
        assistantCall.openCall();
    }
    // One client-side ASR -> current model -> local playback conversation. No group room or invitation.
    private final class AssistantCall {
        final String account=host.personalAccount();
        final ConversationList.Entry entry;
        final CompanyThread thread;
        final CustomerSettings.Selection selected;
        final ConversationList records;
        final java.util.function.BooleanSupplier accountLive;
        final java.util.function.Supplier<UnifiedMembership.PrivateAccess> verify;
        final LinearLayout panel=col();
        final TextView state=text("开始后请说话。说“挂断通话”或点挂断即可结束。",14,INK,false);
        final TextView words=text("",15,INK,false),meter=text("",13,INK,false);
        final TextView action=button("开始通话",true,this::toggle);
        final StringBuilder receipts=new StringBuilder();
        Dialog window;
        VoiceTurn mic;
        android.speech.tts.TextToSpeech audio;
        CustomerTurn running;
        String key,playId;
        volatile boolean closed;
        boolean activeCall,changed;
        int generation;
        long known;
        int unknown;
        AssistantCall(ConversationList.Entry entry,CompanyThread thread,CustomerSettings.Selection selected,
                      java.util.function.BooleanSupplier accountLive){
            this.entry=entry;this.thread=thread;this.selected=selected;this.accountLive=accountLive;
            records=thread==null?conversations:thread.records;
            verify=thread==null?null:host.privateAuthority(thread.member,thread.employee,thread);
        }
        boolean current(){
            return !closed&&assistantCall==this&&accountLive.getAsBoolean()&&companyThread==thread&&
                active(thread==null?"chat":"company-chat")&&records.active==entry&&
                (thread==null||thread.belongs(account,host.selectedCompany()))&&
                CustomerSettings.isCurrent(a,account,selected);
        }
        boolean ready(){
            return activeCall&&current()&&window==overlay&&window.isShowing()&&panel.hasWindowFocus()&&!host.frozen();
        }
        void openCall(){
            panel.addView(text(selected.profile.model+" · "+(thread==null?"当前话题":"企业私聊"),16,INK,true));
            panel.addView(text("开始通话即同意录音逐句直发当前模型转写，再交同一模型回答。"+(selected.profile.freeZone()?"使用免费算力。":"由本人连接计费。")+"沿用本话题问答，不发送草稿或待选附件。"+
                (thread!=null&&thread.employee!=null?"包含当前数字员工的名称、岗位和部门。":""),13,INK,false),lp(-1,-2,6));
            state.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
            panel.addView(state,lp(-1,-2,10));
            LinearLayout bar=line();
            bar.addView(action,weight(-2));
            bar.addView(button("挂断",false,this::hangup),mobileToolSlot());
            panel.addView(bar,lp(-1,-2,10));
            panel.addView(meter,lp(-1,-2,6));
            words.setTextIsSelectable(true);
            panel.addView(words,lp(-1,-2,8));
            dialog("AI 通话",panel);window=overlay;
            window.setOnDismissListener(ignored->hangup());
            panel.getViewTreeObserver().addOnWindowFocusChangeListener(focused->{
                if(!focused&&activeCall)pause("通话已暂停。");
            });
        }
        void toggle(){
            if(activeCall){pause("已暂停。");return;}
            if(!current()){hangup();return;}
            String reason=voiceUnavailable(selected);
            if(reason!=null){state.setText(reason);return;}
            if(a.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)!=android.content.pm.PackageManager.PERMISSION_GRANTED){
                if(permissionCall!=null)return;
                permissionCall=this;
                try{a.requestPermissions(new String[]{android.Manifest.permission.RECORD_AUDIO},ASSISTANT_MIC);}
                catch(RuntimeException issue){permissionCall=null;state.setText("无法申请麦克风权限。");}
                return;
            }
            if(!panel.hasWindowFocus()){state.setText("请点开始通话。");return;}
            activeCall=true;int session=++generation;
            action.setText("暂停");state.setText("正在启动本机语音…");
            try{
                audio=new android.speech.tts.TextToSpeech(a,code->panel.post(()->{
                    if(session!=generation||!ready())return;
                    try{
                        if(code!=android.speech.tts.TextToSpeech.SUCCESS)throw new IllegalStateException();
                        java.util.Locale locale=a.getResources().getConfiguration().getLocales().get(0);
                        android.speech.tts.Voice best=null;
                        for(android.speech.tts.Voice v:audio.getVoices()){
                            if(v.isNetworkConnectionRequired()||!v.getLocale().getLanguage().equals(locale.getLanguage()))continue;
                            if(v.getFeatures()!=null&&v.getFeatures().contains(android.speech.tts.TextToSpeech.Engine.KEY_FEATURE_NOT_INSTALLED))continue;
                            if(best==null||v.getLocale().equals(locale))best=v;
                        }
                        if(best==null||audio.setVoice(best)!=android.speech.tts.TextToSpeech.SUCCESS)
                            throw new IllegalStateException();
                        audio.setOnUtteranceProgressListener(new android.speech.tts.UtteranceProgressListener(){
                            public void onStart(String id){}
                            public void onDone(String id){panel.post(()->{
                                if(ready()&&id.equals(playId)){playId=null;listen();}
                            });}
                            public void onError(String id){panel.post(()->{
                                if(ready()&&session==generation&&playId!=null)pause("答复已收到，播报失败。请查看本次用量。");
                            });}
                        });
                        listen();
                    }catch(RuntimeException issue){pause("未找到当前语言可用的本机音色，未发送。");}
                }));
            }catch(RuntimeException unavailable){pause("本机语音启动失败，未发送。");}
        }
        void releaseMic(){
            VoiceTurn old=mic;mic=null;
            if(old!=null)old.cancel();
        }
        void listen(){
            if(!ready()||mic!=null||running!=null||playId!=null)return;
            String reason=voiceUnavailable(selected);
            if(reason!=null){pause(reason);return;}
            int session=generation;
            VoiceTurn owner=new VoiceTurn(entry,selected);
            owner.usageKind="AI 通话转写";
            mic=owner;
            java.util.function.BooleanSupplier live=()->mic==owner&&session==generation&&ready();
            owner.start(true,progress->{if(live.getAsBoolean())state.setText(progress);},result->{
                if(!live.getAsBoolean())return;
                mic=null;
                if(result.usage!=null)known+=result.usage.total;else unknown++;
                String receipt="语音转文字 · "+DirectReceipt.describe(result,selected.profile.model);
                record(receipt);
                if(!DirectReceipt.complete(result,selected.profile.model)){
                    pausePartial(result,receipt);return;
                }
                String phrase=result.text;
                if(phrase.trim().isEmpty()){pause("未识别到语音，已暂停。");return;}
                String command=phrase.trim().replaceFirst("[。！？.!?]+$","");
                if(command.matches("挂断(通话)?|掛斷(通話)?|结束通话|結束通話|(?i:hang up|end call)")){hangup();return;}
                if(command.matches("暂停通话|暫停通話|(?i:pause call)")){pause("已暂停。");return;}
                ask(phrase);
            },error->{
                if(mic!=owner||session!=generation||closed)return;
                mic=null;
                if(owner.issued){unknown++;record("语音转文字 · 用量待核");}
                pause(error);
            });
        }
        void ask(String phrase){
            if(!ready()||running!=null)return;
            String digest=DirectReceipt.key(phrase,Collections.emptyList());
            if(entry.asked.contains(digest)){pause("该问题仍待核，未重复发送。");return;}
            key=digest;entry.asked.add(key);
            words.setText(phrase+"\n");state.setText("正在回答…");
            final java.util.concurrent.atomic.AtomicReference<UnifiedMembership.PrivateAccess> access=
                new java.util.concurrent.atomic.AtomicReference<>(UnifiedMembership.PrivateAccess.UNAVAILABLE);
            int session=generation;
            CustomerTurn turn=new CustomerTurn(a,account,selected,this::current,verify==null?null:()->{
                access.set(verify.get());return access.get()==UnifiedMembership.PrivateAccess.ALLOWED;
            },()->{
                if(session!=generation||!current())return;
                changed=false;hangup();companyChatDenied(thread,access.get());
            },thread==null?null:thread.employee);
            turn.meter=new CustomerTurn.TopicUsage(a,account,thread==null?null:thread.member,entry.localId.toString(),selected);
            turn.usageKind="AI 通话回答";
            running=turn;
            boolean stream=selected.profile.protocol!=CustomerTransport.Protocol.GEMINI||selected.profile.geminiStream();
            turn.start(new ArrayList<>(entry.messages),phrase,stream,delta->{
                // Enterprise replies are displayed only after the post-response authority check.
                if(thread==null&&ready()&&running==turn)words.append(delta);
            },result->{
                if(!ready()||running!=turn)return;
                running=null;
                if(result.usage!=null){known+=result.usage.total;entry.asked.remove(key);}
                else unknown++;
                String receipt=DirectReceipt.describe(result,selected.profile.model);
                record(receipt);
                if(!DirectReceipt.complete(result,selected.profile.model)){
                    pausePartial(result,receipt);return;
                }
                entry.messages.add(phrase);entry.messages.add(result.text);entry.latestMessageMillis=System.currentTimeMillis();
                words.setText(phrase+"\n"+result.text);
                speak(result.text);
            },error->{
                if(running!=turn)return;
                running=null;
                if(turn.dispatched()){unknown++;record(error);}else entry.asked.remove(key);
                pause(error);
            });
        }
        void pausePartial(CustomerTransport.Result result,String receipt){
            if(!ready()){hangup();return;}
            words.setText(DirectReceipt.partial(result,selected.profile.model));
            pause(receipt);
        }
        void record(String line){
            changed=true;
            receipts.append("\n").append(line);
            String sum="本次通话"+(unknown==0?"合计 ":"已知 ")+known+" Token"+(unknown==0?"":"，待核 "+unknown+" 笔");
            entry.receipt=sum;entry.latestReceipt=sum+receipts;
            meter.setText(sum);
        }
        void speak(String answer){
            state.setText("正在播报…");
            try{
                for(int start=0;start<answer.length();){
                    int end=Math.min(answer.length(),start+android.speech.tts.TextToSpeech.getMaxSpeechInputLength());
                    if(end<answer.length()&&Character.isHighSurrogate(answer.charAt(end-1)))end--;
                    playId=UUID.randomUUID().toString();
                    if(audio.speak(answer.substring(start,end),android.speech.tts.TextToSpeech.QUEUE_ADD,null,playId)
                        !=android.speech.tts.TextToSpeech.SUCCESS)throw new IllegalStateException();
                    start=end;
                }
            }catch(RuntimeException issue){pause("答复已收到，播报失败，请核对用量。");}
        }
        void pause(String message){
            activeCall=false;generation++;releaseMic();
            if(running!=null){
                running.cancel();
                if(running.dispatched()){unknown++;record("已停止接收，原请求用量待核。");}
                else entry.asked.remove(key);
                running=null;
            }
            playId=null;
            android.speech.tts.TextToSpeech old=audio;audio=null;
            if(old!=null){
                try{old.stop();}catch(RuntimeException ignored){}
                try{old.shutdown();}catch(RuntimeException ignored){}
            }
            state.setText(message);action.setText("继续通话");
        }
        void hangup(){
            if(closed)return;
            boolean repaint=(changed||running!=null)&&current()&&overlay==window;
            closed=true;words.setText("");pause("已挂断");
            if(assistantCall==this)assistantCall=null;
            if(window!=null&&window.isShowing())window.dismiss();
            if(repaint)WorkspacePages.this.open(thread==null?"chat":"company-chat");
        }
    }

    private boolean meetingPage(String route){
        return "meeting".equals(route)||"meeting-invite".equals(route);
    }
    boolean meetingActive(){
        return assistantCall!=null||meeting!=null&&meeting.available()&&(meeting.preparing()||meeting.room!=null);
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
        if(assistantCall!=null){assistantCall.changed=false;assistantCall.hangup();}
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
        if(!current.available()){
            card.addView(button("返回聊天",false,()->{if(meeting==current&&active("meeting"))back();}),lp(-1,dp(44),10));
            return;
        }
        int revision=current.invitationRevision;
        boolean ready=current.available()&&!current.preparing();
        NativeMeetingSignaling.Snapshot snapshot=current.room;
        boolean canInvite=snapshot==null||current.joined&&snapshot.selfId.equals(snapshot.caller);
        TextView invite=button("邀请通话",false,()->{
            if(meeting!=current||!current.available()||revision!=current.invitationRevision)return;
            meetingSelected.clear();meetingExperts=false;
            meetingInvitationRevision=revision;
            show("meeting-invite");current.loadChoices();
        });
        invite.setEnabled(ready&&canInvite);
        card.addView(invite,lp(-1,dp(44),10));
        TextView start=button(snapshot!=null?"接听通话":"开始通话",true,()->{
            if(meeting!=current||revision!=current.invitationRevision)return;
            if(snapshot!=null){if(current.canJoin())current.join(snapshot.call);return;}
            LinearLayout note=col();note.addView(text("将呼叫本对话内全部成员。",15,INK,false));
            note.addView(button("开始通话",true,()->{overlay.dismiss();if(meeting==current&&active("meeting"))current.startAll(revision);}),
                lp(-1,dp(44),10));
            dialog("开始通话",note);
        });
        start.setEnabled(ready&&!current.joined);
        card.addView(start,lp(-1,dp(44),10));
        TextView end=button(current.incoming()?"拒绝":"结束通话",false,()->{
            if(meeting==current&&revision==current.invitationRevision)current.end();
        });
        end.setEnabled(current.available()&&(current.room!=null||current.preparing()));
        card.addView(end,lp(-1,dp(44),10));
        if(!current.joined||snapshot==null)return;
        LinearLayout controls=line();
        controls.addView(button(current.microphone?"关闭麦克风":"开启麦克风",false,()->{
            if(!sameMeetingCall(current,snapshot.call))return;
            if(current.microphone)current.microphone(false);else meetingCapture(current,MEETING_MIC);
        }),weight(dp(44)));
        controls.addView(button(current.camera?"关闭摄像头":"开启摄像头",false,()->{
            if(!sameMeetingCall(current,snapshot.call))return;
            if(current.camera)current.camera(false,null);else meetingCapture(current,MEETING_CAMERA);
        }),weight(dp(44)));
        card.addView(controls,lp(-1,dp(44),10));
        NativeMeetingSignaling.Participant self=snapshot.self();
        TextView transcription=button(self.consent?"撤回转写同意":"同意会议转写",false,()->{
            if(sameMeetingCall(current,snapshot.call))current.consent(snapshot,!self.consent,false);
        });
        transcription.setEnabled(!current.busy);
        card.addView(transcription,lp(-1,-2,8));
        if(snapshot.aiConsentAvailable||self.aiConsent){
            TextView ai=button(self.aiConsent?"撤回会议 AI 同意":"同意会议 AI 使用确认的选文",false,()->{
                if(sameMeetingCall(current,snapshot.call))current.consent(snapshot,true,!self.aiConsent);
            });
            ai.setEnabled(!current.busy&&self.consent);
            card.addView(ai,lp(-1,-2,8));
        }
        for(NativeMeetingSignaling.Participant peer:snapshot.participants.values()){
            if(snapshot.selfId.equals(peer.id))continue;
            String media=current.peers.get(peer.id);
            String consentState=!peer.joined()?"":!peer.consent?" · 未同意转写":
                peer.aiConsent?" · 已同意转写和会议 AI":" · 仅同意转写";
            card.addView(text(peer.name+" · "+meetingPeerState(peer.state,media)+consentState,14,INK,false),lp(-1,-2,10));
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
            if(meeting==current&&active("meeting-invite"))current.invite(new LinkedHashSet<>(meetingSelected),meetingInvitationRevision);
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
    private boolean sameMeetingCall(NativeMeetingController current,String call){
        if(current==null||meeting!=current||!active("meeting")||!current.available()||!current.joined)return false;
        NativeMeetingSignaling.Snapshot room=current.room;
        return room!=null&&room.call.equals(call)&&room.self().joined();
    }
    private void meetingCapture(NativeMeetingController current,int request){
        if(meeting!=current||!active("meeting")||!current.available()||!current.joined||meetingPermissionCode!=0)return;
        String permission=request==MEETING_MIC?android.Manifest.permission.RECORD_AUDIO:android.Manifest.permission.CAMERA;
        if(a.checkSelfPermission(permission)==android.content.pm.PackageManager.PERMISSION_GRANTED){
            enableMeetingCapture(current,request);return;
        }
        meetingPermissionOwner=current;meetingPermissionCode=request;meetingPermissionCall=current.room.call;
        try{a.requestPermissions(new String[]{permission},request);}
        catch(RuntimeException unavailable){
            meetingPermissionOwner=null;meetingPermissionCode=0;
            android.widget.Toast.makeText(a,"暂时无法申请采集权限，请重试。",android.widget.Toast.LENGTH_SHORT).show();
        }
    }
    boolean meetingPermission(int request,int[] result){
        if(request==ASSISTANT_MIC){
            AssistantCall call=permissionCall;permissionCall=null;
            if(call!=null&&call.current()){
                if(result.length==1&&result[0]==android.content.pm.PackageManager.PERMISSION_GRANTED)
                    call.panel.post(()->{if(call.current()&&!call.activeCall)call.toggle();});
                else call.state.setText("麦克风未授权，未拨出。");
            }
            return true;
        }
        if(request!=MEETING_MIC&&request!=MEETING_CAMERA)return false;
        NativeMeetingController owner=meetingPermissionOwner;
        if(request!=meetingPermissionCode)return true;
        meetingPermissionOwner=null;meetingPermissionCode=0;
        if(!sameMeetingCall(owner,meetingPermissionCall))return true;
        if(result.length==1&&result[0]==android.content.pm.PackageManager.PERMISSION_GRANTED)
            enableMeetingCapture(owner,request);
        else android.widget.Toast.makeText(a,"未授权，本次未开启采集。",android.widget.Toast.LENGTH_SHORT).show();
        return true;
    }
    private void enableMeetingCapture(NativeMeetingController current,int request){
        if(meeting!=current||!active("meeting")||!current.available()||!current.joined)return;
        if(request==MEETING_MIC){current.microphone(true);return;}
        String call=current.room.call;
        List<String> devices=current.cameras();
        if(devices.isEmpty()){
            android.widget.Toast.makeText(a,"未找到可用的摄像头。",android.widget.Toast.LENGTH_SHORT).show();return;
        }
        LinearLayout options=col();
        for(String device:devices)options.addView(button("摄像头 "+device,false,()->{
            overlay.dismiss();if(sameMeetingCall(current,call))current.camera(true,device);
        }),lp(-1,dp(44),8));
        dialog("选择摄像头",options);
    }
