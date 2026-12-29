using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Workspace {
    readonly DispatcherTimer callWatcher=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
    readonly JavaScriptSerializer voiceJson=new JavaScriptSerializer{MaxJsonLength=131072};
    readonly ConcurrentDictionary<string,NativeSpeech> nativeSpeech=new ConcurrentDictionary<string,NativeSpeech>();
    readonly Dictionary<string,string> nativePeerStates=new Dictionary<string,string>();
    TextBox activeComposer, meetingEntry, nativeNotes;
    TextBlock nativePeople,nativeStatus,nativeAiStatus;
    Button nativeConsent,nativeMute,nativeAsk,nativeHangup;
    bool nativeAskBusy;
    DispatcherTimer askExpiry;
    Action refreshNativeMeetingLanguage;
    Action refreshIncomingMeetingLanguage;
    Window meetingWindow;
    Window transcriptPreview;
    long listeningRevision;

    static string SelectedMeetingDraft(string mention,string selection,string existing){
        if(string.IsNullOrWhiteSpace(mention)||string.IsNullOrWhiteSpace(selection)||
           !string.IsNullOrEmpty(existing))return null;
        string draft=mention+" "+selection;
        return Encoding.UTF8.GetByteCount(draft)<=7000?draft:null;
    }

    bool PreviewSelectedMeetingDraft(string draft){return PreviewMeetingText(draft,false);}

    bool PreviewMeetingText(string draft,bool askDirectly){
        var panel=new DockPanel{Margin=new Thickness(16)};
        var preview=new Window{Title=MeetingText("向 AI 提问"),Owner=meetingWindow,
            FontFamily=NativeTypeface,FontSize=NativeBody,Content=panel,Width=480,Height=360,
            MinWidth=320,MinHeight=240,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        Add(panel,new TextBlock{Text=MeetingText(askDirectly?"仅将以下选文发送给 AI，回答会在当前会议中播报。":"仅将以下选文带入聊天草稿，确认后仍需手动发送。"),
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)},Dock.Top);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,
            HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
        actions.Children.Add(Btn(MeetingText("取消"),()=>{preview.DialogResult=false;}));
        actions.Children.Add(Btn(MeetingText(askDirectly?"确认提问":"确认带入"),()=>{preview.DialogResult=true;}));
        Add(panel,actions,Dock.Bottom);
        panel.Children.Add(new TextBox{Text=draft,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        transcriptPreview=preview;
        try{return preview.ShowDialog()==true;}
        finally{transcriptPreview=null;}
    }
    Process nativeMedia;
    EnterpriseClient.Item meeting;
    bool checkingCalls,startingMeeting,muted,consented;
    bool consentRequestPending,localTranscriptionAllowed;
    bool meetingAiAvailable,localMeetingAiAllowed,meetingAiScopeAuthorized;
    bool meetingAiFailed;
    readonly HashSet<string> remoteMeetingAiSpeakers=new HashSet<string>();
    EnterpriseClient.Item[] meetingMembers=new EnterpriseClient.Item[0];
    string meetingAiPhase;
    DateTime meetingAiConsentUntil;
    long meetingAiConsentEpoch;
    CancellationTokenSource meetingAiRequest;
    bool meetingAiSpeaking;
    bool meetingAiMediaPermitted;
    bool meetingAiPlaybackActive,meetingAiPlaybackFinished;
    string meetingAiSpeech;
    int liveTranscriptStart;
    int consentRevision;
    string activeSpeechLanguage;
    volatile bool hearing;
    string speechUnavailableLocale;

    bool CanAskMeetingAi(EnterpriseClient.Item room,long revision,int sessionRevision){
        return meeting==room&&meetingAiAvailable&&meetingAiScopeAuthorized&&localMeetingAiAllowed&&hearing&&!muted&&
            revision==listeningRevision&&enterprise.SessionRevision==sessionRevision&&
            activeChat==room.chat&&DateTime.UtcNow<meetingAiConsentUntil;
    }

    void MeetingAiPhase(string phase){
        meetingAiPhase=phase;
        RenderMeetingAiStatus();
    }

    static string PeerStateLabel(string state){
        switch(state){
        case "connected":return "通话中";
        case "failed":return "连接失败";
        case "disconnected":
        case "closed":return "已断开";
        default:return "连接中";
        }
    }
    bool MeetingPeerInterrupted(){
        return meetingMembers.Any(p=>{
            string state;
            return p.id!=meeting.selfId&&nativePeerStates.TryGetValue(p.id,out state)&&
                (state=="failed"||state=="disconnected"||state=="closed");
        });
    }
    void RenderMeetingPeople(){
        if(meeting==null||nativePeople==null)return;
        nativePeople.Text=String.Join("  ·  ",meetingMembers.Select(p=>{
            if(p.id==meeting.selfId)return p.name+" ("+MeetingText("我")+")";
            string state;
            nativePeerStates.TryGetValue(p.id,out state);
            return p.name+" · "+MeetingText(PeerStateLabel(state));
        }));
    }
    bool NativeAskReady(){
        if(meeting==null||nativeAskBusy||transcriptPreview!=null||consentRequestPending||
           !hearing||!localTranscriptionAllowed||muted||meetingMembers.Length<2||
           remoteMeetingAiSpeakers.Count!=0||MeetingPeerInterrupted())return false;
        // Legacy rooms can only bring a selected excerpt into a draft.
        if(!meetingMembers.All(member=>member.consent))return false;
        return !meetingAiAvailable||(localMeetingAiAllowed&&meetingMembers.All(member=>member.aiConsent)&&
            CanAskMeetingAi(meeting,listeningRevision,enterprise.SessionRevision));
    }
    void RenderMeetingAiStatus(){
        if(askExpiry!=null)askExpiry.Stop();
        if(nativeAiStatus==null||meeting==null)return;
        if(nativeAsk!=null)nativeAsk.IsEnabled=NativeAskReady();
        var remaining=meetingAiConsentUntil-DateTime.UtcNow;
        if(meetingAiAvailable&&remaining>TimeSpan.Zero){
            if(askExpiry==null){
                askExpiry=new DispatcherTimer();
                askExpiry.Tick+=(s,e)=>RenderMeetingAiStatus();
            }
            askExpiry.Interval=remaining+TimeSpan.FromMilliseconds(1);
            askExpiry.Start();
        }
        string state;
        if(!meetingAiAvailable)state=MeetingText("本会议仅支持选文带入聊天草稿，需手动发送。");
        else if(remoteMeetingAiSpeakers.Count>0)state=MeetingText("AI 正在播报，此段不计入本机选文转写。");
        else if(muted)state=MeetingText("本机静音，AI 提问和播报暂停。");
        else if(meetingMembers.Length<2)state=MeetingText("等待其他成员接听。");
        else if(MeetingPeerInterrupted())state=MeetingText("原生语音连接中断。");
        else{
            var waiting=meetingMembers.Where(member=>!member.consent||!member.aiConsent||
                member.id==meeting.selfId&&!localMeetingAiAllowed).ToArray();
            if(waiting.Length>0){
                var names=waiting.Take(4).Select(member=>member.id==meeting.selfId?MeetingText("我"):member.name);
                state=MeetingText("等待 AI 同意")+"："+String.Join("、",names)+
                    (waiting.Length>4?" +"+(waiting.Length-4):"");
            }else if(consentRequestPending||!localTranscriptionAllowed)state=MeetingText("正在核对同意状态。");
            else if(!hearing)state=speechUnavailableLocale==Language.IetfLanguageTag?
                MeetingText("语音识别不可用"):MeetingText("全员已同意，等待本机转写就绪。");
            else if(activeChat!=meeting.chat)state=MeetingText("请回到发起通话的聊天后再提问。");
            else if(!CanAskMeetingAi(meeting,listeningRevision,enterprise.SessionRevision))
                state=MeetingText("正在核对同意状态。");
            else state=MeetingText("全员已同意。选中本轮文字即可向 AI 提问。");
        }
        if(meetingAiAvailable&&!String.IsNullOrEmpty(meetingAiPhase))state+=" · "+MeetingText(meetingAiPhase);
        nativeAiStatus.Text=state;
        System.Windows.Automation.AutomationProperties.SetName(nativeAiStatus,state);
    }

    async Task<bool> RefreshMeetingAiConsent(EnterpriseClient.Item room,long revision,int sessionRevision,CancellationToken ct){
        long prior=meetingAiConsentEpoch;
        var deadline=DateTime.UtcNow.AddSeconds(2);
        while(prior==meetingAiConsentEpoch&&DateTime.UtcNow<deadline&&CanAskMeetingAi(room,revision,sessionRevision))
            await Task.Delay(40,ct);
        return prior!=meetingAiConsentEpoch&&CanAskMeetingAi(room,revision,sessionRevision);
    }

    async Task AskMeetingAi(EnterpriseClient.Item room,string selection,long revision){
        int sessionRevision=enterprise.SessionRevision;
        if(meetingAiRequest!=null||!CanAskMeetingAi(room,revision,sessionRevision)){
            ShowLocalizedNotice(()=>MeetingText("需要全体已接听成员明确同意 AI 选文协助。"));return;
        }
        if(Encoding.UTF8.GetByteCount(selection)>7000){
            ShowLocalizedNotice(()=>MeetingText("请缩短选文后重试。"));return;
        }
        if(!PreviewMeetingText(selection,true)||!CanAskMeetingAi(room,revision,sessionRevision))return;
        var request=new CancellationTokenSource();
        meetingAiRequest=request;
        meetingAiFailed=false;
        try{
            if(!await RefreshMeetingAiConsent(room,revision,sessionRevision,request.Token))return;
            MeetingAiPhase("AI 正在回答，可随时撤回同意停止。");
            var reply=await RequestMeetingAiReply(room.chat,selection,request.Token);
            if(!await RefreshMeetingAiConsent(room,revision,sessionRevision,request.Token))return;
            if(String.IsNullOrWhiteSpace(reply))throw new InvalidDataException();
            var language=Language.IetfLanguageTag;
            foreach(var segment in SplitMeetingAnswer(reply,96))
                if(!await SpeakMeetingAnswerSegment(room,revision,sessionRevision,segment,language,request.Token))return;
        }catch(OperationCanceledException){}
        catch(Exception){if(meeting==room){
            meetingAiFailed=true;
            MeetingAiPhase("AI 回答或播报未完成。请核对状态后重新选文提问。");
        }}
        finally{
            if(meeting==room){
                StopMeetingAiPlayback();
                if(!meetingAiFailed)MeetingAiPhase(null);
            }
            if(ReferenceEquals(meetingAiRequest,request))meetingAiRequest=null;
            request.Dispose();
        }
    }

    static IEnumerable<string> SplitMeetingAnswer(string reply,int limit){
        if(limit<1)throw new ArgumentOutOfRangeException("limit");
        var positions=System.Globalization.StringInfo.ParseCombiningCharacters(reply);
        for(int first=0;first<positions.Length;){
            int end=Math.Min(first+limit,positions.Length);
            if(end<positions.Length){
                int sentence=-1,word=-1;
                for(int at=first;at<end;at++){
                    char ch=reply[positions[at]];
                    if("。！？；.!?;\r\n".IndexOf(ch)>=0)sentence=at+1;
                    else if(Char.IsWhiteSpace(ch))word=at+1;
                }
                if(sentence>first)end=sentence;
                else if(word>first)end=word;
            }
            int last=end==positions.Length?reply.Length:positions[end];
            yield return reply.Substring(positions[first],last-positions[first]);
            first=end;
        }
    }

    async Task<bool> SpeakMeetingAnswerSegment(EnterpriseClient.Item room,long revision,int sessionRevision,
        string segment,string language,CancellationToken ct){
        if(String.IsNullOrWhiteSpace(segment))return true;
        if(!await RefreshMeetingAiConsent(room,revision,sessionRevision,ct))return false;
        MeetingAiPhase("AI 已回答，正在准备下一段语音播报。");
        var pcm=await Task.Run(()=>SynthesizeMeetingAnswer(segment,language),ct);
        if(pcm==null){
            int size=System.Globalization.StringInfo.ParseCombiningCharacters(segment).Length;
            if(size<=1)throw new InvalidDataException("Meeting voice segment exceeds its audio limit.");
            foreach(var smaller in SplitMeetingAnswer(segment,Math.Max(1,size/2)))
                if(!await SpeakMeetingAnswerSegment(room,revision,sessionRevision,smaller,language,ct))return false;
            return true;
        }
        try{
            if(!await RefreshMeetingAiConsent(room,revision,sessionRevision,ct))return false;
            var speech=Guid.NewGuid().ToString("N");
            meetingAiSpeech=speech;
            meetingAiPlaybackFinished=false;
            MeetingAiPhase("等待其他成员的语音播报通道就绪。");
            for(int offset=0;offset<pcm.Length;offset+=48000){
                ct.ThrowIfCancellationRequested();
                if(!CanAskMeetingAi(room,revision,sessionRevision))return false;
                var chunk=Convert.ToBase64String(pcm,offset,Math.Min(48000,pcm.Length-offset));
                MediaCommand(new{kind="ai_buffer",speech,offset,pcm=chunk});
                await Task.Yield();
            }
            ct.ThrowIfCancellationRequested();
            if(meetingAiSpeech!=speech||!CanAskMeetingAi(room,revision,sessionRevision))return false;
            MediaCommand(new{kind="ai_speech",enabled=true,speech});
            var playbackDeadline=DateTime.UtcNow.AddSeconds(4);
            while(!meetingAiSpeaking&&DateTime.UtcNow<playbackDeadline&&CanAskMeetingAi(room,revision,sessionRevision))
                await Task.Delay(30,ct);
            if(!CanAskMeetingAi(room,revision,sessionRevision))return false;
            if(!meetingAiSpeaking){
                meetingAiFailed=true;
                MeetingAiPhase("有成员的播报通道未确认。请让所有人更新客户端并重新加入会议。");
                return false;
            }
            if(!await RefreshMeetingAiConsent(room,revision,sessionRevision,ct))return false;
            MediaCommand(new{kind="ai_play",speech,until=MeetingAiLeaseUntil()});
            meetingAiPlaybackActive=true;
            var finishDeadline=DateTime.UtcNow.AddSeconds(60);
            while(!meetingAiPlaybackFinished&&DateTime.UtcNow<finishDeadline&&CanAskMeetingAi(room,revision,sessionRevision))
                await Task.Delay(60,ct);
            if(!CanAskMeetingAi(room,revision,sessionRevision))return false;
            if(!meetingAiPlaybackFinished)throw new IOException("Meeting voice playback did not complete.");
            await Task.Delay(140,ct);
            return true;
        }finally{
            if(meeting==room)StopMeetingAiPlayback();
        }
    }

    sealed class MeetingPcmBuffer : MemoryStream {
        public bool LimitExceeded {get;private set;}
        void CheckLimit(long length){
            if(length>45*16000){
                LimitExceeded=true;
                throw new IOException("Meeting voice segment exceeds its audio limit.");
            }
        }
        public override void Write(byte[] data,int offset,int count){
            CheckLimit(Position+count);
            base.Write(data,offset,count);
        }
        public override void WriteByte(byte value){CheckLimit(Position+1);base.WriteByte(value);}
        public override void SetLength(long value){CheckLimit(value);base.SetLength(value);}
    }

    static byte[] SynthesizeMeetingAnswer(string reply,string language){
        using(var voice=new SpeechSynthesizer())
        using(var pcm=new MeetingPcmBuffer()){
            var culture=new System.Globalization.CultureInfo(language);
            var installed=voice.GetInstalledVoices().Where(x=>x.Enabled&&SameSpeechLanguage(x.VoiceInfo.Culture,culture))
                .OrderByDescending(x=>SpeechLocaleRank(x.VoiceInfo.Culture,culture)).FirstOrDefault();
            if(installed==null)throw new InvalidOperationException("No local voice for this meeting language.");
            voice.SelectVoice(installed.VoiceInfo.Name);
            voice.SetOutputToAudioStream(pcm,new SpeechAudioFormatInfo(8000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
            try{voice.Speak(reply);}
            catch(Exception){if(!pcm.LimitExceeded)throw;}
            if(pcm.LimitExceeded)return null;
            var audio=pcm.ToArray();
            if(audio.Length==0||audio.Length%2!=0||audio.Length>45*16000)throw new InvalidDataException();
            return audio;
        }
    }

    void StopMeetingAiPlayback(){
        meetingAiSpeaking=false;
        meetingAiPlaybackActive=false;
        string speech=meetingAiSpeech;
        meetingAiSpeech=null;
        if(speech!=null&&nativeMedia!=null&&!nativeMedia.HasExited)
            try{MediaCommand(new{kind="ai_speech",enabled=false,speech});}catch(IOException){}
    }

    static long MeetingAiLeaseUntil(){return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+1800;}

    void SetMeetingAiMediaPermission(bool permitted){
        if(meetingAiMediaPermitted==permitted)return;
        meetingAiMediaPermitted=permitted;
        if(nativeMedia!=null&&!nativeMedia.HasExited)
            try{MediaCommand(new{kind="ai_permission",enabled=permitted});}catch(IOException){}
    }

    void InvalidateMeetingAi(){
        meetingAiConsentUntil=DateTime.MinValue;
        if(transcriptPreview!=null&&transcriptPreview.IsVisible)transcriptPreview.Close();
        if(meetingAiRequest!=null)meetingAiRequest.Cancel();
        StopMeetingAiPlayback();
        MeetingAiPhase(null);
    }
    static readonly string[][] nativeMeetingRows=Read("enterprise.meeting.locales").Replace("\r","")
        .Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>line.Split('|')).ToArray();
    string MeetingText(string source){return EnterpriseLocaleText(nativeMeetingRows,source);}
    Window IncomingMeetingPrompt(string caller){
        var form=new StackPanel{Margin=new Thickness(20)};
        var dialog=new Window{FontFamily=NativeTypeface,FontSize=NativeBody,Title=MeetingText("语音来电"),Content=form,Width=420,
            SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        if(IsLoaded)dialog.Owner=this;
        var message=EnterpriseLabel("",BodySize);
        message.TextWrapping=TextWrapping.Wrap;
        form.Children.Add(message);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        var decline=Btn(MeetingText("拒绝"),()=>dialog.DialogResult=false);
        decline.IsCancel=true;
        actions.Children.Add(decline);
        var accept=Primary(MeetingText("接听"),()=>dialog.DialogResult=true);
        actions.Children.Add(accept);
        form.Children.Add(actions);
        Action refresh=()=>{
            string sender=String.IsNullOrWhiteSpace(caller)?MeetingText("会议成员"):caller;
            dialog.Title=MeetingText("语音来电");
            dialog.Language=Language;
            dialog.FlowDirection=FlowDirection;
            message.Text=String.Format(MeetingText("{0} 邀请你加入语音讨论。"),sender);
            decline.Content=MeetingText("拒绝");
            accept.Content=MeetingText("接听");
        };
        refreshIncomingMeetingLanguage=refresh;
        dialog.Closed+=(s,e)=>{if(refreshIncomingMeetingLanguage==refresh)refreshIncomingMeetingLanguage=null;};
        refresh();
        return dialog;
    }
    class VoicePacket {
        public string kind,target,source,state,pcm,code,speech;
        public bool enabled;
        public object signal;
    }

    void WatchCalls(){
        if(callWatcher.IsEnabled)return;
        callWatcher.Tick+=CheckCall;
        callWatcher.Start();
    }
    async void CheckCall(object sender,EventArgs args){
        if(meeting!=null||account==null||checkingCalls||startingMeeting||!account.localContent)return;
        checkingCalls=true;
        var identity=account.id;
        try{
            var incoming=await enterprise.Send(new{action="call_check"});
            if(incoming.call==null||account==null||account.id!=identity||meeting!=null)return;
            var caller=Array.Find(incoming.participants,x=>x.id==incoming.caller);
            if(IncomingMeetingPrompt(caller==null?null:caller.name).ShowDialog()!=true){
                await enterprise.Send(new{action="call_leave",incoming.call,incoming.chat});
                return;
            }
            await Conversations(incoming.chat);
            await OpenMeeting(incoming,activeComposer);
        }catch(Exception){callWatcher.Interval=TimeSpan.FromSeconds(10);}
        finally{checkingCalls=false;}
    }
    async Task StartMeeting(string chat,TextBox entry){
        if(meetingWindow!=null){meetingWindow.Activate();return;}
        if(startingMeeting)return;
        startingMeeting=true;
        try{
            var result=await enterprise.Send(new{action="call_start",chat});
            if(result.call==null||result.chat!=chat)throw new InvalidDataException();
            await OpenMeeting(result,entry);
        }catch(Exception){ShowLocalizedNotice(()=>MeetingText("语音讨论暂时无法连接。"));}
        finally{startingMeeting=false;}
    }
    void MediaCommand(object command){
        if(nativeMedia==null||nativeMedia.HasExited)throw new IOException("会议媒体进程不可用。");
        nativeMedia.StandardInput.WriteLine(voiceJson.Serialize(command));
        nativeMedia.StandardInput.Flush();
    }
    async Task OpenMeeting(EnterpriseClient.Item room,TextBox entry){
        var binary=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"native-meeting","XuanjunMeetingMedia.exe");
        if(!File.Exists(binary)){
            await enterprise.Send(new{action="call_leave",room.call,room.chat});
            throw new FileNotFoundException();
        }
        meeting=room;meetingEntry=entry;muted=false;consented=false;nativePeerStates.Clear();
        nativeAskBusy=false;
        consentRequestPending=false;localTranscriptionAllowed=false;consentRevision++;
        meetingAiAvailable=room.aiConsentAvailable;localMeetingAiAllowed=false;meetingAiScopeAuthorized=false;
        meetingAiMediaPermitted=false;
        meetingMembers=new EnterpriseClient.Item[0];remoteMeetingAiSpeakers.Clear();meetingAiPhase=null;meetingAiFailed=false;
        meetingAiConsentUntil=DateTime.MinValue;liveTranscriptStart=0;
        speechUnavailableLocale=null;
        var content=new DockPanel{Margin=new Thickness(18)};
        var heading=new StackPanel();
        nativeStatus=EnterpriseLabel(MeetingText("正在连接原生语音"),SectionSize,true);
        nativePeople=EnterpriseLabel("");
        heading.Children.Add(nativeStatus);heading.Children.Add(nativePeople);
        nativeAiStatus=EnterpriseLabel("",BodySize);
        nativeAiStatus.TextWrapping=TextWrapping.Wrap;
        heading.Children.Add(nativeAiStatus);RenderMeetingAiStatus();
        Add(content,heading,Dock.Top);
        var buttons=new WrapPanel();
        var mute=nativeMute=Btn(MeetingText("静音"),()=>{});
        mute.Click+=(s,e)=>{
            try{
                muted=!muted;
                if(muted)InvalidateMeetingAi();
                MediaCommand(new{kind="mute",enabled=muted});
                mute.Content=MeetingText(muted?"取消静音":"静音");
                RenderMeetingAiStatus();
            }catch(IOException){EndMeeting();}
        };
        nativeConsent=Btn(MeetingText("同意转写"),()=>{});
        nativeConsent.HorizontalAlignment=HorizontalAlignment.Left;
        nativeConsent.Template=EnterpriseButtonFace;nativeConsent.MinHeight=32;
        nativeConsent.Padding=new Thickness(12,4,12,4);nativeConsent.FontSize=BodySize;
        nativeConsent.Click+=async(sender,args)=>{
            if(meeting!=room||consentRequestPending)return;
            var consentButton=(Button)sender;
            bool allow=!consented;
            bool allowAi=allow&&meetingAiAvailable&&ConfirmEnterpriseAction(MeetingText("AI 选文协助"),
                MeetingText("是否也允许将本人明确选择并确认的当轮转写片段发给 AI，并在当前会议播报回答？不发送其他转写。取消仅同意本机转写。"),
                MeetingText("同意 AI 选文协助"),meetingWindow);
            if(meeting!=room)return;
            consentRequestPending=true;
            consentButton.IsEnabled=false;
            consentRevision++;
            localTranscriptionAllowed=false;
            localMeetingAiAllowed=false;
            StopNativeListening();
            try{
                if(meetingAiAvailable)await enterprise.Send(new{action="call_consent",room.call,room.chat,consent=allow,aiConsent=allowAi});
                else await enterprise.Send(new{action="call_consent",room.call,room.chat,consent=allow});
                if(meeting!=room)return;
                consented=allow;
                localTranscriptionAllowed=allow;
                localMeetingAiAllowed=allowAi;
                nativeConsent.Content=MeetingText(consented?"撤回转写同意":"同意转写");
                RenderMeetingAiStatus();
            }catch(Exception){
                if(meeting==room)MeetingAiPhase(allow?"未能确认同意状态，请重试。":"本机已停止，撤回尚未得到服务器确认，请重试或挂断。");
            }finally{
                if(meeting==room){consentRequestPending=false;consentButton.IsEnabled=true;RenderMeetingAiStatus();}
            }
        };
        buttons.Children.Add(mute);buttons.Children.Add(nativeConsent);
        nativeAsk=Btn(MeetingText("向 AI 提问"),()=>{});
        nativeAsk.IsEnabled=false;
        nativeAsk.HorizontalAlignment=HorizontalAlignment.Left;
        nativeAsk.Template=EnterpriseButtonFace;nativeAsk.MinHeight=32;
        nativeAsk.Padding=new Thickness(12,4,12,4);nativeAsk.FontSize=BodySize;
        nativeAsk.Click+=async(sender,args)=>{
            var question=(Button)sender;
            if(meeting!=room||nativeAsk!=question||!question.IsEnabled)return;
            if(!NativeAskReady()){RenderMeetingAiStatus();return;}
            nativeAskBusy=true;
            question.IsEnabled=false;
            try{await AskFromNativeMeeting(room);}
            catch(OperationCanceledException){}
            catch(Exception){if(meeting==room)ShowLocalizedNotice(()=>MeetingText("无法建立本次 AI 提问，请从原会议重试。"));}
            finally{if(meeting==room&&nativeAsk==question){nativeAskBusy=false;RenderMeetingAiStatus();}}
        };
        buttons.Children.Add(nativeAsk);
        nativeHangup=Btn(MeetingText("挂断"),EndMeeting);
        buttons.Children.Add(nativeHangup);
        Add(content,buttons,Dock.Bottom);
        nativeNotes=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        content.Children.Add(nativeNotes);
        meetingWindow=new Window{FontFamily=NativeTypeface,FontSize=NativeBody,Title=MeetingText("语音讨论"),Owner=this,Content=content,Width=550,Height=430,
            MinWidth=370,MinHeight=340,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        meetingWindow.Closed+=(s,e)=>EndMeeting();
        refreshNativeMeetingLanguage=()=>{
            RefreshNativeMeetingControls();
            nativeStatus.Text=MeetingText("正在连接原生语音");
        };
        try{
            nativeMedia=new Process{StartInfo=new ProcessStartInfo(binary){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,RedirectStandardError=true}};
            nativeMedia.OutputDataReceived+=(s,e)=>ReceiveNativePacket(room,e.Data);
            nativeMedia.ErrorDataReceived+=(s,e)=>{};
            if(!nativeMedia.Start())throw new IOException();
            nativeMedia.BeginOutputReadLine();nativeMedia.BeginErrorReadLine();
            meetingWindow.Show();
            var joined=await enterprise.Send(new{action="call_join",room.call,room.chat});
            if(meeting!=room)return;
            if(joined.call!=room.call||joined.chat!=room.chat||joined.selfId!=room.selfId)throw new IOException();
            meetingAiAvailable=joined.aiConsentAvailable;
            MediaCommand(new{kind="start",self=room.selfId,iceServers=joined.iceServers});
            await PollNativeMeeting(room);
        }catch(Exception){
            if(meeting==room)EndMeeting();
            ShowLocalizedNotice(()=>MeetingText("原生语音连接中断。"));
        }
    }

    async Task AskFromNativeMeeting(EnterpriseClient.Item room){
        var revision=listeningRevision;
        string selection=nativeNotes.SelectedText;
        if(string.IsNullOrWhiteSpace(selection)){
            ShowLocalizedNotice(()=>MeetingText("请先在转写中选中要提问的文字。"));
            return;
        }
        if(nativeNotes.SelectionStart<liveTranscriptStart){
            ShowLocalizedNotice(()=>MeetingText("只能选择本轮有效授权后的转写。"));return;
        }
        if(meetingAiAvailable){await AskMeetingAi(room,selection,revision);return;}
        if(activeChat!=room.chat||meetingEntry==null||!meetingEntry.IsLoaded){
            await Conversations(room.chat);meetingEntry=activeComposer;
        }
        if(!hearing||meeting!=room||revision!=listeningRevision||activeChat!=room.chat||
           meetingEntry==null||meetingEntry!=activeComposer||!meetingEntry.IsLoaded)return;
        var target=meetingEntry;
        if(target.Text.Length!=0){
            ShowLocalizedNotice(()=>MeetingText("聊天中已有草稿，请先处理草稿再带入选文。"));
            return;
        }
        string next=SelectedMeetingDraft(activeAssistantMention,selection,target.Text);
        if(next==null){
            ShowLocalizedNotice(()=>MeetingText("请核对当前助手并缩短选文后重试。"));
            return;
        }
        if(!PreviewSelectedMeetingDraft(next)||!hearing||meeting!=room||revision!=listeningRevision||
           activeChat!=room.chat||target!=meetingEntry||target!=activeComposer||!target.IsLoaded||
           next!=SelectedMeetingDraft(activeAssistantMention,selection,target.Text))return;
        target.Text=next;
        Activate();
        meetingEntry.Focus();
    }
    async Task PollNativeMeeting(EnterpriseClient.Item room){
        long after=0;
        while(meeting==room){
            int pollConsentRevision=consentRevision;
            var state=await enterprise.Send(new{action="call_poll",room.call,room.chat,after});
            if(meeting!=room)return;
            var joined=state.participants.Where(p=>p.state=="joined").ToArray();
            if(!joined.Any(p=>p.id==room.selfId))throw new IOException();
            bool currentConsent=!consentRequestPending&&pollConsentRevision==consentRevision;
            if(currentConsent){
                var self=joined.First(p=>p.id==room.selfId);
                consented=self.consent;
                if(!self.aiConsent)localMeetingAiAllowed=false;
            }
            if(joined.Length==1&&!state.participants.Any(p=>p.state=="ringing")){EndMeeting();return;}
            bool allConsent=currentConsent&&localTranscriptionAllowed&&joined.Length>1&&joined.All(p=>p.consent);
            meetingAiAvailable=state.aiConsentAvailable;
            meetingMembers=joined;
            remoteMeetingAiSpeakers.IntersectWith(joined.Select(p=>p.id));
            bool readyForAi=meetingAiAvailable&&allConsent&&localMeetingAiAllowed&&joined.All(p=>p.aiConsent);
            bool aiScopeChanged=readyForAi!=meetingAiScopeAuthorized;
            meetingAiScopeAuthorized=readyForAi;
            string language=Language.IetfLanguageTag;
            if(hearing&&(aiScopeChanged||!allConsent||activeSpeechLanguage!=language||nativeSpeech.Count!=joined.Length||
                joined.Any(p=>!nativeSpeech.ContainsKey(p.id))))StopNativeListening();
            if(allConsent){
                if(!hearing&&speechUnavailableLocale!=language)StartNativeListening(joined);
            }
            SetMeetingAiMediaPermission(readyForAi&&hearing);
            var allAi=readyForAi&&hearing&&!muted;
            if(allAi){
                meetingAiConsentUntil=DateTime.UtcNow.AddSeconds(2);meetingAiConsentEpoch++;
                if(meetingAiPlaybackActive&&meetingAiSpeech!=null)
                    MediaCommand(new{kind="ai_lease",speech=meetingAiSpeech,until=MeetingAiLeaseUntil()});
            }
            else if(meetingAiConsentUntil!=DateTime.MinValue)InvalidateMeetingAi();
            refreshNativeMeetingLanguage=()=>{
                RefreshNativeMeetingControls();
                RenderMeetingPeople();
                nativeStatus.Text=String.Format(MeetingText("{0} 人已接听"),joined.Length)+
                    (hearing?" · "+MeetingText("本机转写中"):allConsent&&speechUnavailableLocale==Language.IetfLanguageTag?
                    " · "+MeetingText("语音识别不可用"):"");
                RenderMeetingAiStatus();
            };
            refreshNativeMeetingLanguage();
            MediaCommand(new{kind="peers",ids=joined.Select(p=>p.id).ToArray()});
            foreach(var packet in state.signals??new EnterpriseClient.Item[0]){
                MediaCommand(new{kind="signal",source=packet.source,signal=voiceJson.DeserializeObject(packet.signal)});
                after=packet.index;
            }
            await Task.Delay(550);
        }
    }
    void RefreshNativeMeetingControls(){
        meetingWindow.Title=MeetingText("语音讨论");
        nativeMute.Content=MeetingText(muted?"取消静音":"静音");
        nativeConsent.Content=MeetingText(consented?"撤回转写同意":"同意转写");
        nativeAsk.Content=MeetingText("向 AI 提问");
        nativeHangup.Content=MeetingText("挂断");
    }
    void ReceiveNativePacket(EnterpriseClient.Item room,string line){
        if(line==null||line.Length>131072)return;
        VoicePacket packet;
        try{packet=new JavaScriptSerializer().Deserialize<VoicePacket>(line);}
        catch(ArgumentException){return;}
        if(packet==null)return;
        if(packet.kind=="pcm"){
            NativeSpeech speech;
            // A previous media process can finish a line after a new call has opened.
            // Participant ids alone cannot identify a call or a consent epoch.
            if(hearing&&ReferenceEquals(room,Volatile.Read(ref meeting))&&packet.source!=null&&
                packet.pcm!=null&&packet.pcm.Length<=8192&&nativeSpeech.TryGetValue(packet.source,out speech)&&
                speech.Scope.Matches(room,packet.source,Interlocked.Read(ref listeningRevision))){
                try{speech.Input.Feed(Convert.FromBase64String(packet.pcm));}catch(FormatException){}
            }
            return;
        }
        Dispatcher.BeginInvoke(new Action(async()=>{
            if(meeting!=room)return;
            try{
                if(packet.kind=="signal")
                    await enterprise.Send(new{action="call_signal",room.call,room.chat,
                        target=packet.target,signal=voiceJson.Serialize(packet.signal)});
                else if(packet.kind=="state"&&packet.source!=null){
                    nativePeerStates[packet.source]=packet.state;
                    RenderMeetingPeople();
                    RenderMeetingAiStatus();
                }
                else if(packet.kind=="ai_peer"&&packet.source!=null){
                    if(packet.enabled)remoteMeetingAiSpeakers.Add(packet.source);
                    else remoteMeetingAiSpeakers.Remove(packet.source);
                    RenderMeetingAiStatus();
                }else if(packet.kind=="ai_started"&&meetingAiSpeech!=null&&packet.speech==meetingAiSpeech){
                    meetingAiSpeaking=true;
                }else if(packet.kind=="ai_playing"&&meetingAiSpeech!=null&&packet.speech==meetingAiSpeech){
                    MeetingAiPhase("AI 正在播报，可随时撤回同意停止。");
                }else if(packet.kind=="ai_finished"&&meetingAiSpeech!=null&&packet.speech==meetingAiSpeech){
                    meetingAiPlaybackFinished=true;
                    meetingAiPlaybackActive=false;
                }else if(packet.kind=="ai_error"&&meetingAiSpeech!=null&&packet.speech==meetingAiSpeech){
                    InvalidateMeetingAi();meetingAiFailed=true;
                    MeetingAiPhase(packet.code=="AI_PEER_UNAVAILABLE"||packet.code=="AI_PEER_REJECTED"?
                        "有成员的播报通道未确认。请检查成员连接、同意状态及客户端版本后重新加入。":
                        packet.code=="AI_BUSY"?"另一名成员的 AI 正在播报，请稍后重新选文提问。":
                        "AI 回答或播报未完成。请核对状态后重新选文提问。");
                }
                else if(packet.kind=="error")throw new IOException();
            }catch(Exception){if(meeting==room)EndMeeting();}
        }));
    }
    void StartNativeListening(EnterpriseClient.Item[] joined){
        try{
            var culture=new System.Globalization.CultureInfo(Language.IetfLanguageTag);
            foreach(var member in joined){
                var room=meeting;
                if(room==null||String.IsNullOrWhiteSpace(member.id))throw new InvalidOperationException();
                var speech=new NativeSpeech(culture,new SpeechScope(room,member.id,listeningRevision));
                nativeSpeech[member.id]=speech;
                speech.Engine.SpeechRecognized+=(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{
                    NativeSpeech current;
                    if(hearing&&speech.Scope.Matches(meeting,member.id,listeningRevision)&&
                       nativeSpeech.TryGetValue(member.id,out current)&&current==speech)
                        nativeNotes.AppendText(member.name+"  "+e.Result.Text+Environment.NewLine);
                }));
                speech.Engine.RecognizeAsync(RecognizeMode.Multiple);
            }
            activeSpeechLanguage=Language.IetfLanguageTag;
            liveTranscriptStart=nativeNotes.Text.Length;
            hearing=true;MediaCommand(new{kind="listen",enabled=true});
        }catch(Exception){StopNativeListening();speechUnavailableLocale=Language.IetfLanguageTag;}
    }
    void StopNativeListening(){
        Interlocked.Increment(ref listeningRevision);
        InvalidateMeetingAi();
        SetMeetingAiMediaPermission(false);
        if(transcriptPreview!=null&&transcriptPreview.IsVisible)transcriptPreview.Close();
        hearing=false;
        activeSpeechLanguage=null;
        if(nativeMedia!=null&&!nativeMedia.HasExited){
            try{MediaCommand(new{kind="listen",enabled=false});}catch(IOException){}
        }
        foreach(var pair in nativeSpeech.ToArray()){
            NativeSpeech speech;
            if(nativeSpeech.TryRemove(pair.Key,out speech))speech.Dispose();
        }
    }
    void EndMeeting(){
        if(meeting==null)return;
        var room=meeting;meeting=null;
        refreshNativeMeetingLanguage=null;
        StopNativeListening();
        var media=nativeMedia;nativeMedia=null;
        if(media!=null){
            try{
                if(!media.HasExited){media.StandardInput.Close();if(!media.WaitForExit(500))media.Kill();}
            }catch(InvalidOperationException){}
            finally{media.Dispose();}
        }
        var window=meetingWindow;meetingWindow=null;
        nativeAsk=null;nativeAskBusy=false;
        nativeAiStatus=null;meetingMembers=new EnterpriseClient.Item[0];remoteMeetingAiSpeakers.Clear();
        if(window!=null&&window.IsVisible)window.Close();
        LeaveNativeCall(room);
    }
    async void LeaveNativeCall(EnterpriseClient.Item room){
        try{await enterprise.Send(new{action="call_leave",room.chat,room.call});}
        catch(Exception){ShowLocalizedNotice(()=>MeetingText("本机已挂断，服务端等待连接超时清理。"));}
    }
    static bool SameSpeechLanguage(System.Globalization.CultureInfo offered,System.Globalization.CultureInfo requested){
        return offered.TwoLetterISOLanguageName==requested.TwoLetterISOLanguageName;
    }
    static int SpeechLocaleRank(System.Globalization.CultureInfo offered,System.Globalization.CultureInfo requested){
        if(offered.Name.Equals(requested.Name,StringComparison.OrdinalIgnoreCase))return 3;
        if(!SameSpeechLanguage(offered,requested))return 0;
        if(requested.TwoLetterISOLanguageName!="zh")return 1;
        bool traditional=requested.Name.IndexOf("Hant",StringComparison.OrdinalIgnoreCase)>=0||
            requested.Name=="zh-TW"||requested.Name=="zh-HK"||requested.Name=="zh-MO";
        return (traditional?(offered.Name=="zh-TW"||offered.Name=="zh-HK"):
            (offered.Name=="zh-CN"||offered.Name=="zh-SG"))?2:1;
    }
    sealed class SpeechScope {
        readonly object room;
        readonly string source;
        readonly long revision;
        public SpeechScope(object owner,string member,long generation){
            room=owner;source=member;revision=generation;
        }
        public bool Matches(object owner,string member,long generation){
            return owner!=null&&ReferenceEquals(room,owner)&&!String.IsNullOrWhiteSpace(member)&&
                String.Equals(source,member,StringComparison.Ordinal)&&generation==revision;
        }
    }
    sealed class NativeSpeech:IDisposable {
        public readonly SpeechRecognitionEngine Engine;
        public readonly PcmInput Input=new PcmInput();
        public readonly SpeechScope Scope;
        public NativeSpeech(System.Globalization.CultureInfo culture,SpeechScope scope){
            Scope=scope;
            var locale=SpeechRecognitionEngine.InstalledRecognizers().Where(x=>SameSpeechLanguage(x.Culture,culture))
                .OrderByDescending(x=>SpeechLocaleRank(x.Culture,culture)).FirstOrDefault();
            if(locale==null)throw new InvalidOperationException("No local recognizer for this meeting language.");
            Engine=new SpeechRecognitionEngine(locale.Id);
            try{
                Engine.LoadGrammar(new DictationGrammar());
                Engine.SetInputToAudioStream(Input,new SpeechAudioFormatInfo(8000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
            }catch{Input.Dispose();Engine.Dispose();throw;}
        }
        public void Dispose(){Input.Dispose();Engine.RecognizeAsyncCancel();Engine.Dispose();}
    }
    sealed class PcmInput:Stream {
        readonly BlockingCollection<byte[]> frames=new BlockingCollection<byte[]>(64);
        byte[] current;
        int offset;
        long position;
        public void Feed(byte[] data){if(data.Length>0&&!frames.IsAddingCompleted)try{frames.TryAdd(data);}catch(InvalidOperationException){}}
        public override int Read(byte[] buffer,int at,int length){
            int copied=0;
            while(copied<length&&!frames.IsAddingCompleted){
                if(current==null||offset==current.Length){
                    if(!frames.TryTake(out current,System.Threading.Timeout.Infinite)||frames.IsAddingCompleted)break;
                    offset=0;
                }
                int take=Math.Min(length-copied,current.Length-offset);
                Buffer.BlockCopy(current,offset,buffer,at+copied,take);
                offset+=take;
                copied+=take;
            }
            if(frames.IsAddingCompleted)return 0;
            System.Threading.Interlocked.Add(ref position,copied);
            return copied;
        }
        protected override void Dispose(bool disposing){if(disposing)frames.CompleteAdding();base.Dispose(disposing);}
        public override bool CanRead{get{return true;}}
        public override bool CanSeek{get{return false;}}
        public override bool CanWrite{get{return false;}}
        // SAPI snapshots the length at startup. The live stream ends when Read returns zero.
        public override long Length{get{return Int64.MaxValue;}}
        public override long Position{get{return System.Threading.Interlocked.Read(ref position);}set{throw new NotSupportedException();}}
        public override void Flush(){}
        public override long Seek(long offset,SeekOrigin origin){
            long currentPosition=Position;
            if((origin==SeekOrigin.Current&&offset==0)||(origin==SeekOrigin.Begin&&offset==currentPosition))
                return currentPosition;
            throw new NotSupportedException();
        }
        public override void SetLength(long value){throw new NotSupportedException();}
        public override void Write(byte[] buffer,int offset,int count){throw new NotSupportedException();}
    }
}
