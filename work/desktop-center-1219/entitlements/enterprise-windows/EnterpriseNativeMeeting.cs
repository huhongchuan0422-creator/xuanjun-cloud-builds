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
    volatile MeetingAsrBridge meetingAsr;
    EnterpriseClient.Item[] pendingMeetingAsr;
    bool meetingAsrFailed;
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
    string activeSpeechLanguage;
    volatile bool hearing;
    string speechUnavailableLocale;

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
            else if(!hearing)state=speechUnavailableLocale==Language.IetfLanguageTag?
                MeetingText("语音识别不可用"):MeetingText("全员已同意，等待本机转写就绪。");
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
        public long epoch;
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
        nativeConsent.Click+=async(sender,args)=>{
            if(meeting!=room||consentRequestPending)return;
            var consentButton=(Button)sender;
            bool allow=!consented;
            bool allowAi=allow&&meetingAiAvailable&&ConfirmEnterpriseAction(MeetingText("AI 选文协助"),
                MeetingText("是否也允许将本人明确选择并确认的当轮转写片段发给 AI，并在当前会议播报回答？不发送其他转写。取消仅同意本机转写。"),
                MeetingText("同意 AI 选文协助"),meetingWindow);
            if(meeting!=room)return;
            consentRequestPending=true;
            meetingConsentError=null;
            consentButton.IsEnabled=false;
            consentRevision++;
            localTranscriptionAllowed=false;
            localMeetingAiAllowed=false;
            StopNativeListening();
            try{
                if(meetingAiAvailable)await SendMeeting(new{action="call_consent",room.call,room.chat,consent=allow,aiConsent=allowAi});
                else await SendMeeting(new{action="call_consent",room.call,room.chat,consent=allow});
                if(meeting!=room)return;
                consented=allow;
                localTranscriptionAllowed=allow;
                localMeetingAiAllowed=allowAi;
                nativeConsent.Content=MeetingText(consented?"撤回转写同意":"同意转写");
                RenderMeetingAiStatus();
            }catch(Exception){
                if(meeting==room)meetingConsentError=allow?"未能确认同意状态，请重试。":"本机已停止，撤回尚未得到服务器确认，请重试或挂断。";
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
                consented=self.consent;
                if(!self.aiConsent)localMeetingAiAllowed=false;
            }
            if(joined.Length==1&&!state.participants.Any(p=>p.state=="ringing")){EndMeeting();return;}
            bool allConsent=currentConsent&&localTranscriptionAllowed&&joined.Length>1&&joined.All(p=>p.consent);
            meetingAiAvailable=MeetingAiCapability(state);
            meetingMembers=joined;
#if UNIFIED
            RefreshMeetingVideo(room,joined);
#endif
            remoteMeetingAiSpeakers.IntersectWith(joined.Select(p=>p.id));
            bool readyForAi=meetingAiAvailable&&allConsent&&localMeetingAiAllowed&&joined.All(p=>p.aiConsent);
            bool aiScopeChanged=readyForAi!=meetingAiScopeAuthorized;
            meetingAiScopeAuthorized=readyForAi;
            if(aiScopeChanged){
                SetMeetingAiMediaPermission(false);
                InvalidateMeetingAi();
                if(nativeNotes!=null)liveTranscriptStart=nativeNotes.Text.Length;
            }
            string language=Language.IetfLanguageTag;
            if((hearing||pendingMeetingAsr!=null)&&(!allConsent||
                activeSpeechLanguage!=language||!MeetingSpeechMembersMatch(joined)))StopNativeListening();
            if(allConsent){
                if(!hearing&&speechUnavailableLocale!=language)StartNativeListening(joined);
            }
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
                    (hearing?" · "+MeetingText("本机转写中"):
                    allConsent&&pendingMeetingAsr!=null?" · "+MeetingText("转写准备中，尚未开始记录"):
                    allConsent&&speechUnavailableLocale==Language.IetfLanguageTag?" · "+MeetingText("语音识别不可用"):"");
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
            var offline=meetingAsr;
            if(offline!=null){
                if(hearing && packet.pcm!=null && packet.pcm.Length<=8192 &&
                    offline.Matches(room,packet.source,Interlocked.Read(ref listeningRevision)))
                    offline.Feed(line);
                return;
            }
            NativeSpeech speech;
            // A previous media process can finish a line after a new call has opened.
            // Participant ids alone cannot identify a call or a consent epoch.
            if(hearing&&ReferenceEquals(room,Volatile.Read(ref meeting))&&packet.source!=null&&
                packet.pcm!=null&&packet.pcm.Length<=8192&&nativeSpeech.TryGetValue(packet.source,out speech)&&
                speech.Scope.Matches(room,packet.source,Interlocked.Read(ref listeningRevision))){
                try{speech.Input.Feed(Convert.FromBase64String(packet.pcm),packet.epoch);}catch(FormatException){}
            }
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
    bool MeetingSpeechMembersMatch(EnterpriseClient.Item[] joined){
        var pending=pendingMeetingAsr;
        if(pending!=null)return pending.Length==joined.Length&&joined.All(p=>pending.Any(v=>v.id==p.id));
        var offline=meetingAsr;
        if(offline!=null)return offline.MemberCount==joined.Length&&joined.All(p=>offline.Contains(p.id));
        return nativeSpeech.Count==joined.Length&&joined.All(p=>nativeSpeech.ContainsKey(p.id));
    }

    void StartNativeListening(EnterpriseClient.Item[] joined){
        if(pendingMeetingAsr!=null)return;
        string language=Language.IetfLanguageTag;
        var culture=new System.Globalization.CultureInfo(language);
        string family=culture.TwoLetterISOLanguageName;
        if(!meetingAsrFailed&&(family=="zh"||family=="en")&&
            typeof(Workspace).Assembly.GetManifestResourceInfo("Workspace.MeetingAsrManifest")!=null){
            StartMeetingAsr(joined,language);
            return;
        }
        StartSystemMeetingSpeech(joined);
    }

    async void StartMeetingAsr(EnterpriseClient.Item[] joined,string language){
        var room=meeting;
        long revision=Interlocked.Read(ref listeningRevision);
        pendingMeetingAsr=joined;
        activeSpeechLanguage=language;
        MeetingAsrBridge bridge=null;
        try{
            bridge=await Task.Run(()=>MeetingAsrBridge.Start(room,joined,revision,
                ()=>Interlocked.Read(ref listeningRevision)==revision));
            if(!ReferenceEquals(meeting,room)||room==null||pendingMeetingAsr!=joined||
                Interlocked.Read(ref listeningRevision)!=revision){
                bridge.Dispose();
                return;
            }
            meetingAsr=bridge;
            var ready=await Task.WhenAny(bridge.Ready,Task.Delay(TimeSpan.FromSeconds(30)));
            if(!ReferenceEquals(meetingAsr,bridge)||!ReferenceEquals(meeting,room)||
                Interlocked.Read(ref listeningRevision)!=revision)return;
            if(ready!=bridge.Ready||!await bridge.Ready)throw new IOException("Meeting ASR did not start.");
            pendingMeetingAsr=null;
            liveTranscriptStart=nativeNotes.Text.Length;
            bridge.Transcript=(source,text,epoch)=>Dispatcher.BeginInvoke(new Action(()=>{
                if(hearing&&ReferenceEquals(meetingAsr,bridge)&&bridge.Matches(meeting,source,Interlocked.Read(ref listeningRevision))){
                    var member=joined.First(p=>p.id==source);
                    AppendMeetingTranscript(MeetingSpeakerName(member,joined),text,epoch);
                }
            }));
            bridge.Failed=()=>Dispatcher.BeginInvoke(new Action(()=>{
                if(!ReferenceEquals(meetingAsr,bridge)||Interlocked.Read(ref listeningRevision)!=revision)return;
                FallbackMeetingSpeech(joined);
            }));
            if(bridge.IsStopped)throw new IOException("Meeting ASR stopped.");
            hearing=true;
            MediaCommand(new{kind="listen",enabled=true});
        }catch(Exception){
            if(bridge!=null)bridge.Dispose();
            if(ReferenceEquals(meeting,room)&&room!=null&&Interlocked.Read(ref listeningRevision)==revision)
                FallbackMeetingSpeech(joined);
        }
    }

    void FallbackMeetingSpeech(EnterpriseClient.Item[] joined){
        meetingAsrFailed=true;
        StopNativeListening();
        StartSystemMeetingSpeech(joined);
    }

    void StartSystemMeetingSpeech(EnterpriseClient.Item[] joined){
        try{
            var culture=new System.Globalization.CultureInfo(Language.IetfLanguageTag);
            foreach(var member in joined){
                var room=meeting;
                if(room==null||String.IsNullOrWhiteSpace(member.id))throw new InvalidOperationException();
                var speech=new NativeSpeech(culture,new SpeechScope(room,member.id,listeningRevision));
                nativeSpeech[member.id]=speech;
                speech.Engine.SpeechRecognized+=(s,e)=>{
                    var audio=e.Result.Audio;
                    long epoch=audio==null?0:speech.Input.AcquisitionEpoch(audio.AudioPosition,audio.Duration);
                    string text=e.Result.Text;
                    Dispatcher.BeginInvoke(new Action(()=>{
                        NativeSpeech current;
                        if(hearing&&speech.Scope.Matches(meeting,member.id,listeningRevision)&&
                           nativeSpeech.TryGetValue(member.id,out current)&&current==speech)
                            AppendMeetingTranscript(MeetingSpeakerName(member,joined),text,epoch);
                    }));
                };
                speech.Engine.RecognizeAsync(RecognizeMode.Multiple);
            }
            activeSpeechLanguage=Language.IetfLanguageTag;
            liveTranscriptStart=nativeNotes.Text.Length;
            hearing=true;MediaCommand(new{kind="listen",enabled=true});
        }catch(Exception){StopNativeListening();speechUnavailableLocale=Language.IetfLanguageTag;}
    }
    void StopNativeListening(){
        Interlocked.Increment(ref listeningRevision);
        pendingMeetingAsr=null;
        var bridge=Interlocked.Exchange(ref meetingAsr,null);
        if(bridge!=null)bridge.Dispose();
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
        meetingAsrFailed=false;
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

    sealed class MeetingAsrBridge:IDisposable {
        readonly object room;
        readonly long revision;
        readonly HashSet<string> members;
        readonly Process process;
        readonly BlockingCollection<string> packets=new BlockingCollection<string>(128);
        readonly TaskCompletionSource<bool> ready=new TaskCompletionSource<bool>();
        int stopped;
        public Action<string,string,long> Transcript;
        public Action Failed;
        public Task<bool> Ready {get{return ready.Task;}}
        public bool IsStopped {get{return Volatile.Read(ref stopped)!=0;}}
        public int MemberCount {get{return members.Count;}}

        sealed class Reply {
            public string kind {get;set;}
            public string source {get;set;}
            public string text {get;set;}
            public bool final {get;set;}
            public long epoch {get;set;}
        }

        MeetingAsrBridge(object owner,EnterpriseClient.Item[] people,long generation,Process worker){
            room=owner;
            revision=generation;
            members=new HashSet<string>(people.Select(p=>p.id),StringComparer.Ordinal);
            process=worker;
        }

        public bool Contains(string source){return source!=null&&members.Contains(source);}
        public bool Matches(object owner,string source,long generation){
            return !IsStopped&&ReferenceEquals(room,owner)&&revision==generation&&Contains(source);
        }

        static void VerifyFiles(string root,Func<bool> current){
            var required=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
                "python.exe","meeting-asr-worker.py","model/tokens.txt","model/encoder.int8.onnx",
                "model/decoder.onnx","model/joiner.int8.onnx"
            };
            var verified=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            using(var receipt=typeof(Workspace).Assembly.GetManifestResourceStream("Workspace.MeetingAsrManifest"))
            using(var reader=new StreamReader(receipt,Encoding.UTF8))
            using(var hash=System.Security.Cryptography.SHA256.Create()){
                string entry;
                while((entry=reader.ReadLine())!=null){
                    if(!current())throw new OperationCanceledException();
                    if(String.IsNullOrWhiteSpace(entry))continue;
                    if(entry.Length<67||entry.Substring(64,2)!="  ")throw new InvalidDataException();
                    string relative=entry.Substring(66);
                    if(!verified.Add(relative))throw new InvalidDataException();
                    string path=root;
                    foreach(string part in relative.Split('/')){
                        if(part.Length==0||part=="."||part==".."||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                            part.EndsWith(".")||part.EndsWith(" "))throw new InvalidDataException();
                        path=Path.Combine(path,part);
                        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
                    }
                    using(var source=File.OpenRead(path)){
                        string digest=BitConverter.ToString(hash.ComputeHash(source)).Replace("-","");
                        if(!String.Equals(digest,entry.Substring(0,64),StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException();
                    }
                }
            }
            if(!required.IsSubsetOf(verified))throw new InvalidDataException();
            var dirs=new Stack<string>();
            dirs.Push(root);
            while(dirs.Count!=0){
                if(!current())throw new OperationCanceledException();
                foreach(string item in Directory.EnumerateFileSystemEntries(dirs.Pop())){
                    var flags=File.GetAttributes(item);
                    if((flags&FileAttributes.ReparsePoint)!=0)throw new IOException();
                    if((flags&FileAttributes.Directory)!=0){
                        dirs.Push(item);
                        continue;
                    }
                    string relative=item.Substring(root.Length+1).Replace('\\','/');
                    if(String.Equals(relative,"manifest.sha256",StringComparison.OrdinalIgnoreCase)){
                        VerifyMeetingAsrReceipt(item);
                        continue;
                    }
                    if(!verified.Contains(relative))throw new InvalidDataException();
                }
            }
        }

        static void VerifyMeetingAsrReceipt(string path){
            using(var embedded=typeof(Workspace).Assembly.GetManifestResourceStream("Workspace.MeetingAsrManifest"))
            using(var disk=File.OpenRead(path)){
                if(disk.Length!=embedded.Length)throw new InvalidDataException();
                for(int next=embedded.ReadByte();next!=-1;next=embedded.ReadByte())
                    if(disk.ReadByte()!=next)throw new InvalidDataException();
            }
        }

        public static MeetingAsrBridge Start(object room,EnterpriseClient.Item[] people,long revision,Func<bool> current){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"native-meeting","asr");
            VerifyFiles(root,current);
            var info=new ProcessStartInfo(Path.Combine(root,"python.exe"),"-I -B meeting-asr-worker.py --model model"){
                WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            info.EnvironmentVariables.Remove("PYTHONPATH");
            info.EnvironmentVariables.Remove("PYTHONHOME");
            var worker=new Process{StartInfo=info,EnableRaisingEvents=true};
            var bridge=new MeetingAsrBridge(room,people,revision,worker);
            worker.Exited+=(s,e)=>bridge.Fail();
            worker.OutputDataReceived+=(s,e)=>bridge.Read(e.Data);
            worker.ErrorDataReceived+=(s,e)=>{};
            try{
                if(!current())throw new OperationCanceledException();
                if(!worker.Start())throw new IOException();
                if(!current())throw new OperationCanceledException();
                worker.BeginErrorReadLine();
                worker.BeginOutputReadLine();
                Task.Run(()=>bridge.Write());
                return bridge;
            }catch{bridge.Dispose();throw;}
        }

        void Read(string line){
            if(IsStopped||line==null)return;
            try{
                if(line.Length>32768)throw new InvalidDataException();
                var reply=new JavaScriptSerializer().Deserialize<Reply>(line);
                if(reply.kind=="ready"){ready.TrySetResult(true);return;}
                if(reply.kind!="transcript")throw new InvalidDataException();
                var handler=Transcript;
                if(handler!=null&&reply.final&&Contains(reply.source)&&!String.IsNullOrWhiteSpace(reply.text))
                    handler(reply.source,reply.text,reply.epoch);
            }catch(Exception){Fail();}
        }

        public void Feed(string line){
            if(IsStopped)return;
            try{if(!packets.TryAdd(line))Fail();}
            catch(InvalidOperationException){}
        }

        void Write(){
            try{
                var input=process.StandardInput.BaseStream;
                foreach(string packet in packets.GetConsumingEnumerable()){
                    if(IsStopped)return;
                    var utf8=Encoding.UTF8.GetBytes(packet+"\n");
                    input.Write(utf8,0,utf8.Length);
                    input.Flush();
                }
            }catch(Exception){Fail();}
        }

        void Fail(){Stop(true);}
        public void Dispose(){Stop(false);}
        void Stop(bool notify){
            if(Interlocked.Exchange(ref stopped,1)!=0)return;
            packets.CompleteAdding();
            ready.TrySetResult(false);
            try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}
            catch(System.ComponentModel.Win32Exception){}
            process.Dispose();
            var handler=Failed;
            if(notify&&handler!=null)handler();
        }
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
        sealed class Frame {
            public byte[] Bytes;
            public long Epoch;
        }
        sealed class Span {
            public long Start,End,Epoch;
        }
        readonly BlockingCollection<Frame> frames=new BlockingCollection<Frame>(64);
        readonly List<Span> spans=new List<Span>();
        Frame current;
        int offset;
        long position;
        public void Feed(byte[] data,long epoch){
            if(data.Length>0&&data.Length%2==0&&!frames.IsAddingCompleted)
                try{frames.TryAdd(new Frame{Bytes=data,Epoch=epoch});}catch(InvalidOperationException){}
        }
        void RecordSpan(long start,int count,long epoch){
            lock(spans){
                var last=spans.Count==0?null:spans[spans.Count-1];
                if(last!=null&&last.End==start&&last.Epoch==epoch){last.End+=count;return;}
                spans.Add(new Span{Start=start,End=start+count,Epoch=epoch});
                if(spans.Count>128)spans.RemoveAt(0);
            }
        }
        public long AcquisitionEpoch(TimeSpan audioPosition,TimeSpan duration){
            const long ticksPerByte=TimeSpan.TicksPerSecond/16000;
            if(audioPosition.Ticks<0||duration.Ticks<=0||audioPosition.Ticks>Int64.MaxValue-duration.Ticks)return 0;
            long start=audioPosition.Ticks/ticksPerByte;
            long endTicks=audioPosition.Ticks+duration.Ticks;
            long end=endTicks/ticksPerByte+(endTicks%ticksPerByte==0?0:1);
            lock(spans){
                var span=spans.FirstOrDefault(item=>item.Start<=start&&item.End>=end);
                return span==null?0:span.Epoch;
            }
        }
        public override int Read(byte[] buffer,int at,int length){
            int copied=0;
            while(copied<length&&!frames.IsAddingCompleted){
                if(current==null||offset==current.Bytes.Length){
                    if(!frames.TryTake(out current,System.Threading.Timeout.Infinite)||frames.IsAddingCompleted)break;
                    offset=0;
                }
                int take=Math.Min(length-copied,current.Bytes.Length-offset);
                Buffer.BlockCopy(current.Bytes,offset,buffer,at+copied,take);
                RecordSpan(Position+copied,take,current.Epoch);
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
