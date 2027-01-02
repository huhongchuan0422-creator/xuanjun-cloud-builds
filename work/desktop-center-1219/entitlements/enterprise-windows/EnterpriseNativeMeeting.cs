using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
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

    bool PreviewSelectedMeetingDraft(string draft,out string reviewed){
        return PreviewMeetingText(draft,false,out reviewed);
    }

    bool PreviewMeetingText(string draft,bool askDirectly,out string reviewed){
        return PreviewMeetingTextAtDestination(draft,askDirectly,null,out reviewed);
    }

    bool PreviewMeetingTextAtDestination(string draft,bool askDirectly,string destination,out string reviewed){
        var panel=new DockPanel{Margin=new Thickness(16)};
        var preview=new Window{Title=MeetingText("向 AI 提问"),Owner=meetingWindow,
            FontFamily=NativeTypeface,FontSize=NativeBody,Content=panel,Width=480,Height=360,
            MinWidth=320,MinHeight=240,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        string information=destination==null?
            MeetingText(askDirectly?"仅将以下选文发送给 AI，回答会在当前会议中播报。":"仅将以下选文带入聊天草稿，确认后仍需手动发送。"):
            destination+"\n仅将以下确认的选文发送到上述客户接口，由客户接口处理用量，回答会在当前会议中播报。";
        Add(panel,new TextBlock{Text=information,
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)},Dock.Top);
        bool previousPending=askDirectly&&meetingAiUsageUnconfirmed;
        if(previousPending)Add(panel,new TextBlock{
            Text=destination==null?MeetingText("上次用量待核对。请到企业钱包的订单与流水查看；继续会发起一次新提问。"):
                "上次客户接口结果待核对，请查客户接口用量；继续将单独发送一次新提问。",
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)},Dock.Top);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,
            HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
        actions.Children.Add(Btn(MeetingText("取消"),()=>{preview.DialogResult=false;}));
        actions.Children.Add(Btn(MeetingText(previousPending?"另提一次新问题":askDirectly?"确认提问":"确认带入"),()=>{preview.DialogResult=true;}));
        Add(panel,actions,Dock.Bottom);
        var editor=new TextBox{Text=draft,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(editor);
        transcriptPreview=preview;
        reviewed=null;
        try{
            if(preview.ShowDialog()!=true||String.IsNullOrWhiteSpace(editor.Text)||
                (destination==null&&Encoding.UTF8.GetByteCount(editor.Text)>7000))return false;
            reviewed=editor.Text;
            return true;
        }
        finally{transcriptPreview=null;}
    }
    Process nativeMedia;
    EnterpriseClient.Item meeting;
    bool checkingCalls,startingMeeting,muted,consented,microphoneUnavailable,microphoneRetry;
    bool consentRequestPending,localTranscriptionAllowed;
    bool meetingAiAvailable,localMeetingAiAllowed,meetingAiScopeAuthorized;
    bool meetingAiFailed,meetingAiUsageUnconfirmed;
    readonly HashSet<string> remoteMeetingAiSpeakers=new HashSet<string>();
    EnterpriseClient.Item[] meetingMembers=new EnterpriseClient.Item[0];
    string meetingAiPhase,meetingConsentError;
    DateTime meetingAiConsentUntil;
    long meetingAiConsentEpoch;
    CancellationTokenSource meetingAiRequest;
    bool meetingAiSpeaking;
    bool meetingAiMediaPermitted;
    bool meetingAiPlaybackActive,meetingAiPlaybackFinished;
    string meetingAiSpeech;
    int liveTranscriptStart;
    long meetingAudioEpoch, nextMeetingAudioEpoch;
    readonly List<Tuple<int,int>> aiTranscriptRanges=new List<Tuple<int,int>>();
    int consentRevision;
    volatile bool hearing;

    bool CanAskMeetingAi(EnterpriseClient.Item room,long revision,int sessionRevision){
#if UNIFIED
        if(unifiedMeetingSend==null||session==null||String.IsNullOrEmpty(session.Id))return false;
        string org=unifiedMeetingOrg,grant;
        if(org==null||(org!=""&&(!unifiedChatVersions.TryGetValue(org,out grant)||!UnifiedGrant(org,grant))))return false;
#endif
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
    static string MeetingSpeakerName(EnterpriseClient.Item member,EnterpriseClient.Item[] members){
        var matches=members.Where(p=>p.name==member.name&&p.id!=member.id).ToArray();
        if(matches.Length==0)return member.name;
        int length=Math.Min(6,member.id.Length);
        while(length<member.id.Length&&matches.Any(p=>p.id.EndsWith(member.id.Substring(member.id.Length-length),StringComparison.Ordinal)))
            length++;
        return member.name+" · "+member.id.Substring(member.id.Length-length);
    }
    void RenderMeetingPeople(){
        if(meeting==null||nativePeople==null)return;
        nativePeople.Text=String.Join("  ·  ",meetingMembers.Select(p=>{
            if(p.id==meeting.selfId)return MeetingSpeakerName(p,meetingMembers)+" ("+MeetingText("我")+")";
            string state;
            nativePeerStates.TryGetValue(p.id,out state);
            return MeetingSpeakerName(p,meetingMembers)+" · "+MeetingText(PeerStateLabel(state));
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
                var names=waiting.Take(4).Select(member=>member.id==meeting.selfId?MeetingText("我"):MeetingSpeakerName(member,meetingMembers));
                state=MeetingText("等待 AI 同意")+"："+String.Join("、",names)+
                    (waiting.Length>4?" +"+(waiting.Length-4):"");
            }else if(consentRequestPending||!localTranscriptionAllowed)state=MeetingText("正在核对同意状态。");
            else if(!hearing)state=audioNotice??"尚未开始模型转写。";
            else if(activeChat!=meeting.chat)state=MeetingText("请回到发起通话的聊天后再提问。");
            else if(!CanAskMeetingAi(meeting,listeningRevision,enterprise.SessionRevision))
                state=MeetingText("正在核对同意状态。");
            else state=MeetingText("全员已同意。选中本轮文字即可向 AI 提问。");
        }
        if(meetingAiAvailable&&!String.IsNullOrEmpty(meetingAiPhase))state+=" · "+MeetingText(meetingAiPhase);
        if(!String.IsNullOrEmpty(meetingConsentError))state+=" · "+MeetingText(meetingConsentError);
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
        string reviewed;
#if UNIFIED
        var owner=session;
        int generation=mediaGeneration;
        var thread=chatThread;
        var bound=thread==null?null:thread.Unified.CustomerModel;
        var selected=bound==null||(thread.Unified.Room??thread.SharedRoom)!=room.chat?null:
            CurrentMediaCustomerModel(owner,thread);
        if(selected==null){
            ShowLocalizedNotice(()=>MeetingText("此会议暂无已授权的直连模型，选文未发送。"));
            return;
        }
        var endpoint=CustomerModelEndpoint(selected.Endpoint);
        var destination="客户直连 · "+selected.Model+"\n"+endpoint.GetLeftPart(UriPartial.Authority);
        if(!PreviewMeetingTextAtDestination(selection,true,destination,out reviewed)||session!=owner||
            generation!=mediaGeneration||!CanAskMeetingAi(room,revision,sessionRevision))return;
#else
        if(Encoding.UTF8.GetByteCount(selection)>7000){
            ShowLocalizedNotice(()=>MeetingText("请缩短选文后重试。"));return;
        }
        if(!PreviewMeetingText(selection,true,out reviewed)||!CanAskMeetingAi(room,revision,sessionRevision))return;
#endif
        var language=Language.IetfLanguageTag;
        try{
            using(var voice=new SpeechSynthesizer()){
                if(SelectMeetingVoice(voice,language)==null)throw new InvalidOperationException();
            }
        }catch(Exception){
            ShowLocalizedNotice(()=>MeetingText("本机没有可用的播报音色，尚未发送给 AI。"));
            return;
        }
        bool submitted=false,answered=false,notDispatched=false;
        var request=new CancellationTokenSource();
        meetingAiRequest=request;
        meetingAiFailed=false;
        try{
            if(!await RefreshMeetingAiConsent(room,revision,sessionRevision,request.Token))return;
            MeetingAiPhase("AI 正在回答，可随时撤回同意停止。");
#if UNIFIED
            var reply=await RequestCustomerMeetingAiReply(owner,room,thread,bound,selected,reviewed,revision,sessionRevision,generation,request.Token,()=>submitted=true);
#else
            var reply=await RequestMeetingAiReply(room.chat,reviewed,request.Token,()=>submitted=true);
#endif
            answered=!String.IsNullOrWhiteSpace(reply);
            if(!await RefreshMeetingAiConsent(room,revision,sessionRevision,request.Token))return;
            if(String.IsNullOrWhiteSpace(reply))throw new InvalidDataException();
            foreach(var segment in SplitMeetingAnswer(reply,96)){
                if(await SpeakMeetingAnswerSegment(room,revision,sessionRevision,segment,language,request.Token))continue;
                if(CanAskMeetingAi(room,revision,sessionRevision)&&!request.IsCancellationRequested){
                    meetingAiFailed=true;
                    MeetingAiPhase("AI 已回答，播报未完成。请先核对用量。");
                }
                return;
            }
        }catch(OperationCanceledException){}
        catch(EnterpriseClient.MeetingAiNotDispatchedException){
            notDispatched=true;
            if(meeting==room){
            meetingAiFailed=true;
            MeetingAiPhase("会议授权已变更，本次提问未发送给 AI。");
        }}
        catch(Exception){if(meeting==room){
            meetingAiFailed=true;
            MeetingAiPhase(answered?"AI 已回答，播报未完成。请先核对用量。":
                submitted?"AI 请求结果未确认。再次提问前，请先核对用量。":"无法建立本次 AI 提问，请从原会议重试。");
        }}
        finally{
            if(meeting==room){
                if(submitted&&!answered&&!notDispatched)meetingAiUsageUnconfirmed=true;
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

    static InstalledVoice SelectMeetingVoice(SpeechSynthesizer voice,string language){
        var culture=new System.Globalization.CultureInfo(language);
        return voice.GetInstalledVoices().Where(x=>x.Enabled&&SameSpeechLanguage(x.VoiceInfo.Culture,culture))
            .OrderByDescending(x=>SpeechLocaleRank(x.VoiceInfo.Culture,culture)).FirstOrDefault();
    }

    static byte[] SynthesizeMeetingAnswer(string reply,string language){
        using(var voice=new SpeechSynthesizer())
        using(var pcm=new MeetingPcmBuffer()){
            var installed=SelectMeetingVoice(voice,language);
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
        meetingAudioEpoch=permitted?++nextMeetingAudioEpoch:0;
        aiTranscriptRanges.Clear();
        if(nativeMedia!=null&&!nativeMedia.HasExited)
            try{MediaCommand(new{kind="ai_permission",enabled=permitted,epoch=meetingAudioEpoch});}catch(IOException){}
    }

    void AppendMeetingTranscript(string name,string text,long acquisitionEpoch){
        int start=nativeNotes.Text.Length;
        nativeNotes.AppendText(name+"  "+text+Environment.NewLine);
        if(meetingAudioEpoch==0||acquisitionEpoch!=meetingAudioEpoch)return;
        int end=nativeNotes.Text.Length;
        int last=aiTranscriptRanges.Count-1;
        if(last>=0&&aiTranscriptRanges[last].Item2==start){
            aiTranscriptRanges[last]=Tuple.Create(aiTranscriptRanges[last].Item1,end);
        }else aiTranscriptRanges.Add(Tuple.Create(start,end));
    }

    bool MeetingSelectionAiAuthorized(int start,int length){
        return meetingAudioEpoch>0&&length>0&&aiTranscriptRanges.Any(range=>
            start>=range.Item1&&start<=range.Item2&&length<=range.Item2-start);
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
        public long epoch,generation;
        public object signal;
    }

    void WatchCalls(){
        if(callWatcher.IsEnabled)return;
#if UNIFIED
        callWatcher.Tick-=CheckUnifiedCall;
        callWatcher.Tick+=CheckUnifiedCall;
#else
        callWatcher.Tick+=CheckCall;
#endif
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
    Task<EnterpriseClient.Item> SendMeeting(object request){
#if UNIFIED
        if(unifiedMeetingSend!=null)return unifiedMeetingSend(request);
#endif
        return enterprise.Send(request);
    }
    bool MeetingAiCapability(EnterpriseClient.Item room){
#if UNIFIED
        // The meeting service continues to carry explicit participant consent; it does not choose a model.
        return unifiedMeetingSend!=null&&session!=null;
#else
        return room.aiConsentAvailable;
#endif
    }
    async Task OpenMeeting(EnterpriseClient.Item room,TextBox entry){
        var binary=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"native-meeting","XuanjunMeetingMedia.exe");
        if(!File.Exists(binary)){
            await SendMeeting(new{action="call_leave",room.call,room.chat});
            throw new FileNotFoundException();
        }
        meeting=room;meetingEntry=entry;microphoneUnavailable=microphoneRetry=false;muted=false;consented=false;nativePeerStates.Clear();
        nativeAskBusy=false;
        consentRequestPending=false;localTranscriptionAllowed=false;consentRevision++;
        meetingAiAvailable=MeetingAiCapability(room);localMeetingAiAllowed=false;meetingAiScopeAuthorized=false;
        meetingAiMediaPermitted=false;
        meetingAudioEpoch=0;
        aiTranscriptRanges.Clear();
        meetingMembers=new EnterpriseClient.Item[0];remoteMeetingAiSpeakers.Clear();meetingAiPhase=null;meetingConsentError=null;meetingAiFailed=false;
        meetingAiConsentUntil=DateTime.MinValue;liveTranscriptStart=0;meetingAiUsageUnconfirmed=false;
        ResetMeetingAudio();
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
            if(meeting!=room||microphoneRetry)return;
            try{
                if(microphoneUnavailable){
                    microphoneRetry=true;
                    mute.IsEnabled=false;
                    MediaCommand(new{kind="retry_microphone"});
                    return;
                }
                muted=!muted;
                if(muted){
                    SetMeetingAiMediaPermission(false);
                    InvalidateMeetingAi();
                }
                MediaCommand(new{kind="mute",enabled=muted});
                mute.Content=MeetingText(muted?"取消静音":"静音");
                RenderMeetingAiStatus();
            }catch(IOException){NativeMeetingFailed(room);}
        };
        nativeConsent=Btn(MeetingText("同意转写"),()=>{});
        nativeConsent.HorizontalAlignment=HorizontalAlignment.Left;
        nativeConsent.Template=EnterpriseButtonFace;nativeConsent.MinHeight=32;
        nativeConsent.Padding=new Thickness(12,4,12,4);nativeConsent.FontSize=BodySize;
        nativeConsent.Click+=async(sender,args)=>await ChangeMeetingAudioConsent(room);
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
#if UNIFIED
        AddMeetingVideo(room,content);
#endif
        nativeNotes=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        content.Children.Add(nativeNotes);
        meetingWindow=new Window{FontFamily=NativeTypeface,FontSize=NativeBody,Title=MeetingText("语音讨论"),Owner=this,Content=content,Width=550,Height=430,
            MinWidth=370,MinHeight=340,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        meetingWindow.Closed+=(s,e)=>EndMeeting();
        refreshNativeMeetingLanguage=()=>{
            RefreshNativeMeetingControls();
            nativeStatus.Text=MeetingText(microphoneUnavailable?"麦克风不可用，已静音。":"正在连接原生语音");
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
            var joined=await SendMeeting(new{action="call_join",room.call,room.chat});
            if(meeting!=room)return;
            if(joined.call!=room.call||joined.chat!=room.chat||joined.selfId!=room.selfId)throw new IOException();
            meetingAiAvailable=MeetingAiCapability(joined);
#if UNIFIED
            MediaCommand(new{kind="start",self=room.selfId,iceServers=joined.iceServers,videoEnabled=true});
#else
            MediaCommand(new{kind="start",self=room.selfId,iceServers=joined.iceServers});
#endif
            await PollNativeMeeting(room);
        }catch(Exception){
            NativeMeetingFailed(room);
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
        if(meetingAiAvailable){
            if(!MeetingSelectionAiAuthorized(nativeNotes.SelectionStart,nativeNotes.SelectionLength)){
                ShowLocalizedNotice(()=>MeetingText("只能选择本轮有效授权后的转写。"));return;
            }
            await AskMeetingAi(room,selection,revision);
            return;
        }
#if UNIFIED
        ShowLocalizedNotice(()=>MeetingText("正在核对同意状态。"));
#else
        if(activeChat!=room.chat||meetingEntry==null||!meetingEntry.IsLoaded){
#if UNIFIED
            if(String.IsNullOrEmpty(unifiedMeetingOrg)||unifiedMeetingOrg!=unifiedChatIdentity){
                ShowLocalizedNotice(()=>MeetingText("请回到发起通话的聊天后再提问。"));return;
            }
#endif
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
        string reviewed;
        if(!PreviewSelectedMeetingDraft(next,out reviewed)||!hearing||meeting!=room||revision!=listeningRevision||
           activeChat!=room.chat||target!=meetingEntry||target!=activeComposer||!target.IsLoaded||
           next!=SelectedMeetingDraft(activeAssistantMention,selection,target.Text))return;
        target.Text=reviewed;
        Activate();
        meetingEntry.Focus();
#endif
    }
    static bool RetryNativeMeetingPoll(System.Net.WebException error){
        var response=error.Response as System.Net.HttpWebResponse;
        if(response!=null){
            int status=(int)response.StatusCode;
            return status==408||status==502||status==503||status==504;
        }
        switch(error.Status){
            case System.Net.WebExceptionStatus.RequestCanceled: // EnterpriseClient aborts timed-out requests.
            case System.Net.WebExceptionStatus.Timeout:
            case System.Net.WebExceptionStatus.ConnectFailure:
            case System.Net.WebExceptionStatus.ConnectionClosed:
            case System.Net.WebExceptionStatus.ReceiveFailure:
            case System.Net.WebExceptionStatus.SendFailure:
            case System.Net.WebExceptionStatus.KeepAliveFailure:
            case System.Net.WebExceptionStatus.NameResolutionFailure:
                return true;
            default:
                return false;
        }
    }

    async Task PollNativeMeeting(EnterpriseClient.Item room){
        var sinceHealthy=Stopwatch.StartNew();
        long after=0;
        while(meeting==room){
            int pollConsentRevision=consentRevision;
            EnterpriseClient.Item state=null;
            try{
                state=await SendMeeting(new{action="call_poll",room.call,room.chat,after});
            }catch(System.Net.WebException error){
                if(meeting!=room)return;
                if(!RetryNativeMeetingPoll(error)||sinceHealthy.Elapsed>=TimeSpan.FromSeconds(25))throw;
                StopNativeListening();
            }
            if(state==null){
                await Task.Delay(900);
                continue;
            }
            sinceHealthy.Restart();
            if(meeting!=room)return;
            var joined=state.participants.Where(p=>p.state=="joined").ToArray();
            if(!joined.Any(p=>p.id==room.selfId))throw new IOException();
            bool currentConsent=!consentRequestPending&&pollConsentRevision==consentRevision;
            if(currentConsent){
                var self=joined.First(p=>p.id==room.selfId);
                consented=AudioSigned(state,room.selfId);
                if(!self.aiConsent)localMeetingAiAllowed=false;
            }
            if(joined.Length==1&&!state.participants.Any(p=>p.state=="ringing")){EndMeeting();return;}

            meetingAiAvailable=MeetingAiCapability(state);
            meetingMembers=joined;
#if UNIFIED
            RefreshMeetingVideo(room,joined);
#endif
            remoteMeetingAiSpeakers.IntersectWith(joined.Select(p=>p.id));
            bool allConsent=currentConsent&&UpdateAudioGrant(room,state,joined);
            bool readyForAi=meetingAiAvailable&&allConsent&&localMeetingAiAllowed&&joined.All(p=>p.aiConsent);
            bool aiScopeChanged=readyForAi!=meetingAiScopeAuthorized;
            meetingAiScopeAuthorized=readyForAi;
            if(aiScopeChanged){
                SetMeetingAiMediaPermission(false);
                InvalidateMeetingAi();
                if(nativeNotes!=null)liveTranscriptStart=nativeNotes.Text.Length;
            }
            if(!allConsent&&hearing)StopNativeListening();
            if(allConsent)StartNativeListening(joined);
            SetMeetingAiMediaPermission(readyForAi&&hearing&&!muted);
            var allAi=readyForAi&&hearing&&!muted;
            if(allAi){
                meetingAiConsentUntil=DateTime.UtcNow.AddSeconds(2);meetingAiConsentEpoch++;
                if(meetingAiPlaybackActive&&meetingAiSpeech!=null)
                    MediaCommand(new{kind="ai_lease",speech=meetingAiSpeech,until=MeetingAiLeaseUntil()});
            }
            else if(meetingAiConsentUntil!=DateTime.MinValue)InvalidateMeetingAi();
            refreshNativeMeetingLanguage=()=>{
                RefreshNativeMeetingControls();
#if UNIFIED
                RefreshMeetingVideoLabels();
#endif
                RenderMeetingPeople();
                nativeStatus.Text=String.Format(MeetingText("{0} 人已接听"),joined.Length)+
                    (microphoneUnavailable?" · "+MeetingText("麦克风不可用，已静音。"):"")+
                    (hearing?" · 模型转写中":String.IsNullOrEmpty(audioNotice)?"":" · "+audioNotice);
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
        nativeMute.Content=MeetingText(microphoneUnavailable?"重试麦克风":muted?"取消静音":"静音");
        nativeMute.IsEnabled=!microphoneRetry;
        nativeConsent.Content=MeetingText(consented?"撤回转写同意":"同意转写");
        nativeAsk.Content=MeetingText("向 AI 提问");
        nativeHangup.Content=MeetingText("挂断");
    }
    void NativeMeetingFailed(EnterpriseClient.Item room){
        if(meeting!=room)return;
        var message=MeetingText("原生语音连接中断。");
        nativeStatus.Text=message;
        EndMeeting();
        ShowLocalizedNotice(()=>MeetingText("原生语音连接中断。"));
#if UNIFIED
        if(activeChat==room.chat&&chatHint!=null&&chatHint.IsLoaded)chatHint.Text=message;
        else if(IsVisible&&!enterpriseNotice.IsVisible)MessageBox.Show(this,message,MeetingText("会议通话"));
#endif
    }
    void ReceiveNativePacket(EnterpriseClient.Item room,string line){
        if(line==null){
            Dispatcher.BeginInvoke(new Action(()=>NativeMeetingFailed(room)));
            return;
        }
#if UNIFIED
        if(TryReceiveMeetingVideo(room,line))return;
#endif
        if(line.Length>131072)return;
        VoicePacket packet;
        try{packet=new JavaScriptSerializer().Deserialize<VoicePacket>(line);}
        catch(ArgumentException){return;}
        if(packet==null)return;
        if(packet.kind=="pcm"){
#if UNIFIED
            if(hearing&&packet.generation==Interlocked.Read(ref listeningRevision)&&packet.source!=null&&
               packet.pcm!=null&&packet.pcm.Length<=8192&&ReferenceEquals(room,Volatile.Read(ref meeting))){
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(hearing&&meeting==room&&audioRun!=null)audioRun.Feed(packet);
                }));
            }
#endif
            return;
        }
        Dispatcher.BeginInvoke(new Action(async()=>{
            if(meeting!=room)return;
            try{
                if(packet.kind=="signal")
                    await SendMeeting(new{action="call_signal",room.call,room.chat,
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
                    MeetingAiPhase("AI 已回答，播报未完成。请先核对用量。");
                }
                else if(packet.kind=="error"&&packet.code=="MICROPHONE"){
                    muted=microphoneUnavailable=true;
                    microphoneRetry=false;
                    SetMeetingAiMediaPermission(false);
                    InvalidateMeetingAi();
                    nativeStatus.Text=MeetingText("麦克风不可用，已静音。");
                    if(refreshNativeMeetingLanguage!=null)refreshNativeMeetingLanguage();
                }else if(packet.kind=="microphone_ready"&&microphoneRetry){
                    microphoneRetry=microphoneUnavailable=false;
                    if(refreshNativeMeetingLanguage!=null)refreshNativeMeetingLanguage();
                }else if(packet.kind=="error")NativeMeetingFailed(room);
            }catch(Exception){NativeMeetingFailed(room);}
        }));
    }
    EnterpriseClient.Item audioSnapshot;
    string approvedAudioScope,audioNotice;
    EnterpriseClient.Item approvedAudioGrant;
    static bool SameAudioProposal(EnterpriseClient.Item approved,EnterpriseClient.Item current){
        return approved!=null&&current!=null&&approved.audioConsentScope==current.audioConsentScope&&
            approved.audioOwner==current.audioOwner&&approved.audioModel==current.audioModel&&
            approved.audioDestination==current.audioDestination&&SameJoinedMembers(approved,current);
    }
    static bool SameAudioCall(EnterpriseClient.Item room,EnterpriseClient.Item state){
        return room!=null&&state!=null&&state.call==room.call&&state.chat==room.chat&&state.selfId==room.selfId;
    }
    bool AudioSigned(EnterpriseClient.Item state,string id){
        return state!=null&&state.audioConsentAvailable&&!String.IsNullOrWhiteSpace(state.audioConsentScope)&&
            state.participants!=null&&state.participants.Any(p=>p.id==id&&p.state=="joined"&&p.audioConsent&&
                p.consent&&p.audioConsentScope==state.audioConsentScope);
    }
#if UNIFIED
    ChatThread audioThread;
    CustomerModelSettings audioSelection;
    MeetingAudioSession audioRun;

    CustomerModelSettings MeetingAudioModel(EnterpriseClient.Item room){
        var thread=chatThread;
        if(room==null||thread==null||thread.Unified.CustomerModel==null||(thread.Unified.Room??thread.SharedRoom)!=room.chat)return null;
        var model=CurrentMediaCustomerModel(session,thread);
        if(model==null||(model.Protocol!=CustomerChatCompletions&&model.Protocol!=CustomerResponses&&
            model.Protocol!=CustomerGenerateContent))return null;
        var endpoint=CustomerModelEndpoint(model.Endpoint);
        return endpoint.Query.Length==0&&endpoint.Fragment.Length==0?model:null;
    }
#endif
    async Task ChangeMeetingAudioConsent(EnterpriseClient.Item room){
        if(meeting!=room||consentRequestPending)return;
        bool allow=!consented,allowAi=false;
        var prior=audioSnapshot;
        var scope=prior==null?"":prior.audioConsentScope??"";
        string model="",destination="";
#if UNIFIED
        var thread=chatThread;
        CustomerModelSettings chosen=null;
#endif
        if(allow){
            if(!SameAudioCall(room,prior)||!prior.audioConsentAvailable||meetingMembers.Length<2){
                meetingConsentError="需要多人加入并支持独立音频外发授权。未发送音频。";RenderMeetingAiStatus();return;
            }
            string payer;
            if(scope.Length==0){
#if UNIFIED
                chosen=MeetingAudioModel(room);
                if(chosen==null){
                    meetingConsentError="请在本会议对应话题选择支持语音的模型。未发送音频。";RenderMeetingAiStatus();return;
                }
                model=chosen.Model;destination=CustomerModelEndpoint(chosen.Endpoint).AbsoluteUri;
                payer=IsFreeEndpoint(chosen.Endpoint)?"由我发起，使用本话题免费算力。":"由我发起，按本话题选定模型及账户计费。";
#else
                meetingConsentError="当前版本未接入模型音频转写。";RenderMeetingAiStatus();return;
#endif
            }else{
                var proposer=meetingMembers.FirstOrDefault(p=>p.id==prior.audioOwner);
                if(proposer==null||String.IsNullOrWhiteSpace(prior.audioDestination)||String.IsNullOrWhiteSpace(prior.audioModel)){
                    meetingConsentError="无法核对发起人或音频目的地，未同意外发。";RenderMeetingAiStatus();return;
                }
                model=prior.audioModel;destination=prior.audioDestination;
                payer="发起人："+MeetingSpeakerName(proposer,meetingMembers)+"。用量计入发起人的话题。";
            }
            if(!ConfirmEnterpriseAction("允许会议音频外发转写？",
                "全体同意后，发起人的设备将分段发送本轮所有参会人的语音，含我的发言。转写结果在发起人设备显示。\n模型："+model+
                "\n接收地址："+destination+"\n"+payer+"\n撤回后停止后续发送，已发送的内容无法收回。",
                "同意发送音频",meetingWindow))return;
            allowAi=meetingAiAvailable&&ConfirmEnterpriseAction(MeetingText("AI 选文协助"),
                "是否另行允许发起人将本轮明确选出的转写文字发给 AI，并在会议中播报回答？取消仅同意上一步音频转写。",
                MeetingText("同意 AI 选文协助"),meetingWindow);
            if(meeting!=room||consentRequestPending||!SameAudioCall(room,audioSnapshot)||
               (audioSnapshot.audioConsentScope??"")!=scope||!audioSnapshot.audioConsentAvailable||
               (scope.Length!=0&&!SameAudioProposal(prior,audioSnapshot))||
               !SameJoinedMembers(prior,audioSnapshot)){
                if(meeting==room){meetingConsentError="参会人或转写提议已变化，请重新核对。";RenderMeetingAiStatus();}
                return;
            }
#if UNIFIED
            if(chosen!=null&&(thread!=chatThread||!SameMeetingCustomerModel(chosen,MeetingAudioModel(room)))){
                meetingConsentError="话题或模型已变化，请重新核对。";RenderMeetingAiStatus();return;
            }
#endif
        }
        consentRequestPending=true;nativeConsent.IsEnabled=false;consentRevision++;
        localTranscriptionAllowed=localMeetingAiAllowed=false;
        approvedAudioGrant=null;approvedAudioScope=null;meetingConsentError=null;audioNotice=null;
        StopNativeListening();
#if UNIFIED
        audioThread=null;audioSelection=null;
#endif
        try{
            var response=allow?await SendMeeting(new{action="call_consent",room.call,room.chat,consent=true,
                aiConsent=allowAi,audioConsent=true,audioConsentScope=scope,audioModel=model,audioDestination=destination}):
                await SendMeeting(new{action="call_consent",room.call,room.chat,consent=false});
            if(meeting!=room)return;
            if(!SameAudioCall(room,response))throw new IOException();
            if(allow){
                if(!AudioSigned(response,room.selfId)||response.audioModel!=model||response.audioDestination!=destination||
                   response.audioOwner!=(scope.Length==0?room.selfId:prior.audioOwner)||
                   (scope.Length!=0&&response.audioConsentScope!=scope)||!SameJoinedMembers(prior,response))throw new IOException();
                approvedAudioGrant=response;approvedAudioScope=response.audioConsentScope;
#if UNIFIED
                audioThread=thread;audioSelection=chosen;
#endif
            }else if(AudioSigned(response,room.selfId))throw new IOException();
            audioSnapshot=response;
            consented=allow;localTranscriptionAllowed=allow;localMeetingAiAllowed=allowAi;
            RefreshNativeMeetingControls();
        }catch(Exception){
            if(meeting==room)meetingConsentError=allow?"未确认音频外发授权，请核对后重试。":"本机已停止，撤回尚未得到服务器确认，请重试或挂断。";
        }finally{
            if(meeting==room){consentRequestPending=false;nativeConsent.IsEnabled=true;RenderMeetingAiStatus();}
        }
    }
    static bool SameJoinedMembers(EnterpriseClient.Item a,EnterpriseClient.Item b){
        return a!=null&&b!=null&&a.participants!=null&&b.participants!=null&&
            new HashSet<string>(a.participants.Where(p=>p.state=="joined").Select(p=>p.id))
             .SetEquals(b.participants.Where(p=>p.state=="joined").Select(p=>p.id));
    }
    bool UpdateAudioGrant(EnterpriseClient.Item room,EnterpriseClient.Item state,EnterpriseClient.Item[] joined){
        audioSnapshot=state;
        bool verified=SameAudioCall(room,state)&&AudioSigned(state,room.selfId);
        consented=verified;
        if(!verified||!SameAudioProposal(approvedAudioGrant,state)){
            localTranscriptionAllowed=localMeetingAiAllowed=false;
            approvedAudioGrant=null;approvedAudioScope=null;
#if UNIFIED
            audioThread=null;audioSelection=null;
#endif
        }
        if(!state.audioConsentAvailable)audioNotice="当前会议未提供音频外发授权，未发送音频。";
        else if(!verified)audioNotice=String.IsNullOrEmpty(state.audioConsentScope)?"未授权音频外发。":"有新的语音转写提议，请核对模型和地址。";
        else if(!localTranscriptionAllowed)audioNotice="请撤回后重新发起音频授权。";
        else if(!state.audioConsentReady)audioNotice="等待全体成员同意音频外发。";
        else if(state.audioOwner!=room.selfId)audioNotice="全员已同意，由发起端负责转写。";
        else audioNotice="已授权 "+state.audioModel+" 转写。";
        return verified&&localTranscriptionAllowed&&state.audioOwner==room.selfId&&state.audioConsentReady&&
            joined.Length>1&&joined.All(p=>AudioSigned(state,p.id))&&!MeetingPeerInterrupted();
    }
#if UNIFIED
    sealed class MeetingAudioSession:IDisposable {
        sealed class Speaker {
            internal readonly MemoryStream Samples=new MemoryStream();
            internal long Epoch;
            internal long LastVoice;
            internal void Clear(){
                Array.Clear(Samples.GetBuffer(),0,(int)Samples.Length);Samples.SetLength(0);LastVoice=Epoch=0;
            }
        }
        readonly Workspace host;
        readonly ChatThread thread;
        readonly CustomerChatSelection selection;
        readonly CustomerModelSettings model;
        readonly EnterpriseClient.Item room;
        readonly EnterpriseClient.Item[] participants;
        readonly string scope;
        readonly long generation;
        readonly CancellationTokenSource cancel=new CancellationTokenSource();
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        readonly Dictionary<string,Speaker> speakers=new Dictionary<string,Speaker>();
        readonly Queue<Tuple<string,long,byte[]>> queue=new Queue<Tuple<string,long,byte[]>>();
        long renewed,cycle;
        bool disposed,busy;
        internal MeetingAudioSession(Workspace owner,EnterpriseClient.Item[] people,long revision){
            host=owner;thread=host.audioThread;selection=thread.Unified.CustomerModel;
            model=host.audioSelection;room=host.meeting;scope=host.approvedAudioScope;
            participants=people;generation=revision;
            foreach(var member in people)speakers.Add(member.id,new Speaker());
            timer.Tick+=(s,e)=>Tick();timer.Start();
        }
        bool Active(){
            return !disposed&&host.audioRun==this&&host.meeting==room&&host.audioThread==thread&&
                thread==host.chatThread&&thread.Unified.CustomerModel==selection&&
                host.approvedAudioScope==scope&&host.localTranscriptionAllowed&&!host.consentRequestPending&&
                !host.MeetingPeerInterrupted()&&Interlocked.Read(ref host.listeningRevision)==generation;
        }
        internal bool Renew(EnterpriseClient.Item grant,EnterpriseClient.Item[] people){
            if(!Active()||grant.audioConsentScope!=scope||grant.audioOwner!=room.selfId||!grant.audioConsentReady||
               grant.audioModel!=model.Model||grant.audioDestination!=CustomerModelEndpoint(model.Endpoint).AbsoluteUri||
               participants.Length!=people.Length||!people.All(p=>speakers.ContainsKey(p.id))||
               !SameMeetingCustomerModel(model,host.MeetingAudioModel(room)))return false;
            if(renewed!=0&&!Fresh())return false;
            renewed=Stopwatch.GetTimestamp();cycle++;return true;
        }
        bool Fresh(){return Stopwatch.GetTimestamp()-renewed<2*Stopwatch.Frequency;}
        void Halt(string message){
            if(disposed||host.audioRun!=this)return;
            host.localTranscriptionAllowed=false;
            host.StopNativeListening();host.meetingConsentError=message;
            host.RenderMeetingAiStatus();
        }
        internal void Feed(VoicePacket packet){
            Speaker speaker;
            if(packet.generation!=generation||!Active()||!Fresh()||!speakers.TryGetValue(packet.source,out speaker))return;
            byte[] data;
            try{data=Convert.FromBase64String(packet.pcm);}catch(FormatException){return;}
            try{
                if(data.Length==0||data.Length%2!=0)return;
                long power=0;
                for(int i=0;i<data.Length;i+=2){int sample=BitConverter.ToInt16(data,i);power+=(long)sample*sample;}
                bool voiced=power>90L*90*(data.Length/2);
                if(!voiced&&speaker.Samples.Length==0)return;
                if(voiced){
                    if(speaker.Samples.Length==0)speaker.Epoch=packet.epoch;
                    else if(speaker.Epoch!=packet.epoch)speaker.Epoch=0;
                    speaker.LastVoice=Stopwatch.GetTimestamp();
                }
                speaker.Samples.Write(data,0,data.Length);
            }finally{Array.Clear(data,0,data.Length);}
        }
        void Tick(){
            if(!Active()||!Fresh()){Halt("转写授权中断，已停止发送。");return;}
            foreach(var pair in speakers){
                var speaker=pair.Value;
                if(speaker.Samples.Length==0||Stopwatch.GetTimestamp()-speaker.LastVoice<Stopwatch.Frequency*9/10)continue;
                var name=MeetingSpeakerName(participants.First(p=>p.id==pair.Key),participants);
                queue.Enqueue(Tuple.Create(name,speaker.Epoch,speaker.Samples.ToArray()));
                speaker.Clear();
            }
            if(!busy&&queue.Count>0)Pump();
        }
        byte[] Encode(byte[] pcm){
            int size=checked(pcm.Length*2);
            byte[] wave=new byte[44+size];
            using(var output=new BinaryWriter(new MemoryStream(wave))){
                output.Write(0x46464952);output.Write(size+36);output.Write(0x45564157);output.Write(0x20746d66);
                output.Write(16);output.Write((short)1);output.Write((short)1);output.Write(16000);
                output.Write(32000);output.Write((short)2);output.Write((short)16);output.Write(0x61746164);output.Write(size);
                for(int i=0;i<pcm.Length;i+=2){
                    short sample=BitConverter.ToInt16(pcm,i);
                    short next=i+2<pcm.Length?BitConverter.ToInt16(pcm,i+2):sample;
                    output.Write(sample);output.Write((short)((sample+next)/2));
                }
            }
            try{return SpeechPayload(model,wave);}finally{Array.Clear(wave,0,wave.Length);}
        }
        async void Pump(){
            busy=true;
            var turn=queue.Dequeue();
            byte[] payload=null;
            try{
                var token=cancel.Token;
                payload=await Task.Run(()=>Encode(turn.Item3),token);
                long previous=cycle;
                while(Active()&&Fresh()&&previous==cycle)await Task.Delay(40,token);
                if(!Active()||!Fresh()||!SameMeetingCustomerModel(model,host.MeetingAudioModel(room))){
                    Halt("授权或模型已变化，已停止转写。");return;
                }
                var settle=host.BeginSpeechUsage(thread,model);
                CustomerModelResponse response=null;
                try{response=await SendCustomerModel(model,payload,token);}
                finally{settle(response);}
                if(!Active()||!Fresh()||!SameMeetingCustomerModel(model,host.MeetingAudioModel(room)))return;
                string detail;
                string text=CustomerRawOnly(model.Protocol)?CustomerNativeTextAnswer(response,model,out detail,false):
                    response.IsEventStream?CustomerStreamText(response,model.Model,model.Protocol,out detail,false):
                    CustomerTextAnswer(response,model.Model,model.Protocol,out detail,false);
                if(text==null){Halt("未取得完整转写，已停发，请核对本话题用量。");return;}
                if(!String.IsNullOrWhiteSpace(text))host.AppendMeetingTranscript(turn.Item1,text,turn.Item2);
            }catch(Exception){Halt("会议转写中断，未自动重发。请核对本话题用量。");}
            finally{
                Array.Clear(turn.Item3,0,turn.Item3.Length);
                if(payload!=null)Array.Clear(payload,0,payload.Length);
                busy=false;
            }
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;timer.Stop();cancel.Cancel();cancel.Dispose();
            foreach(var speaker in speakers.Values){speaker.Clear();speaker.Samples.Dispose();}
            foreach(var part in queue)Array.Clear(part.Item3,0,part.Item3.Length);
            queue.Clear();
        }
    }
#endif
    void StartNativeListening(EnterpriseClient.Item[] joined){
#if UNIFIED
        if(audioThread==null||audioThread!=chatThread||audioSelection==null||!SameMeetingCustomerModel(audioSelection,MeetingAudioModel(meeting))){
            localTranscriptionAllowed=false;StopNativeListening();meetingConsentError="当前话题或模型已变化，已停止发送音频。";return;
        }
        if(audioRun==null)audioRun=new MeetingAudioSession(this,joined,Interlocked.Increment(ref listeningRevision));
        if(!audioRun.Renew(audioSnapshot,joined)){
            localTranscriptionAllowed=false;StopNativeListening();
            meetingConsentError="转写授权已变化，请撤回后重新发起。";return;
        }
        if(hearing)return;
        liveTranscriptStart=nativeNotes.Text.Length;hearing=true;
        MediaCommand(new{kind="listen",enabled=true,generation=listeningRevision});
#endif
    }
    void StopNativeListening(){
        hearing=false;
        Interlocked.Increment(ref listeningRevision);
#if UNIFIED
        var run=audioRun;audioRun=null;
        if(run!=null)run.Dispose();
#endif
        InvalidateMeetingAi();
        SetMeetingAiMediaPermission(false);
        if(transcriptPreview!=null&&transcriptPreview.IsVisible)transcriptPreview.Close();
        if(nativeMedia!=null&&!nativeMedia.HasExited){
            try{MediaCommand(new{kind="listen",enabled=false});}catch(IOException){}
        }
    }
    void EndMeeting(){
        if(meeting==null)return;
        ResetMeetingAudio();
#if UNIFIED
        EndMeetingVideo();
#endif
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
#if UNIFIED
        unifiedMeetingSend=null;
        unifiedMeetingOrg=null;
#endif
    }

    void ResetMeetingAudio(){
        audioSnapshot=null;approvedAudioGrant=null;approvedAudioScope=null;audioNotice=null;
#if UNIFIED
        audioThread=null;audioSelection=null;
#endif
    }
    async void LeaveNativeCall(EnterpriseClient.Item room){
        try{await SendMeeting(new{action="call_leave",room.chat,room.call});}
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
}
