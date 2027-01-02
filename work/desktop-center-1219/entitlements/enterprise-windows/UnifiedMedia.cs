using System;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
    string sharedScreenOrg, unifiedMeetingOrg;
    int mediaGeneration;
    Window incomingCallDialog;
    Func<object,Task<EnterpriseClient.Item>> unifiedMeetingSend;

    Func<bool> UnifiedScreenLifetime(ChatThread thread){
        var owner=session;
        var epoch=chatEpoch;
        var state=thread.Unified;
        var org=state.Org;
        var revision=state.Revision;
        return ()=>owner!=null&&session==owner&&chatThread==thread&&chatEpoch==epoch&&
            thread.Unified==state&&state.Org==org&&state.Revision==revision&&UnifiedChatAllowed(thread);
    }

    void ShowUnifiedScreen(Button origin,bool traditional){
        var item=chatThread;
        if(!UnifiedChatAllowed(item)||!origin.IsLoaded)return;
        if(screenDialog==null)sharedScreenOrg=item.Unified.Org;
        ShowScreenView(origin,traditional);
    }

    void BindUnifiedMedia(ChatThread item,TextBox entry){
        activeChat=UnifiedChatAllowed(item)?item.Unified.Room??item.SharedRoom:null;
        activeComposer=entry;
        BindUnifiedFileRelay(item);
        if(meeting!=null&&meeting.chat==activeChat)meetingEntry=entry;
        if(session!=null)WatchCalls();
    }
    void RevokeUnifiedMedia(string org){
        if(org==sharedScreenOrg)StopScreenView();
        if(org==unifiedMeetingOrg){
            ++mediaGeneration;
            if(incomingCallDialog!=null)incomingCallDialog.Close();
            EndMeeting();
        }
    }
    void StopUnifiedMedia(){
        ++mediaGeneration;
        callWatcher.Stop();callWatcher.Tick-=CheckUnifiedCall;
        if(incomingCallDialog!=null)incomingCallDialog.Close();
        StopScreenView();EndMeeting();
        activeComposer=meetingEntry=null;
        unifiedMeetingSend=null;sharedScreenOrg=unifiedMeetingOrg=null;
    }

    Button UnifiedMeetingButton(bool traditional){
        var item=chatThread;
        var caption=traditional?"會議通話":MeetingText("会议通话");
        var button=ChatPill(caption,()=>{});
        button.Name="ChatMeeting";button.ToolTip=caption;
        button.IsEnabled=UnifiedChatAllowed(item);
        button.Click+=async(s,e)=>{
            if(!button.IsLoaded||item!=chatThread||!UnifiedChatAllowed(item))return;
            if(meetingWindow!=null){meetingWindow.Activate();return;}
            StopChatDictation();
            string room=IsUnifiedEnterprise(item)?item.Unified.Room:item.SharedRoom;
            if(!item.GroupChat||String.IsNullOrEmpty(room)){
                bool corporate=IsUnifiedEnterprise(item);
                string instruction=corporate&&item.Unified.CustomerModel!=null?
                    (traditional?"客戶直連對話僅限本人。請另開企業共享對話，再從該對話發起會議。":
                                 "客户直连对话仅限本人。请另开企业共享对话，再从该对话发起会议。"):
                    corporate&&!item.Unified.Owner?
                    (traditional?"目前沒有可通話的共享對話。請由對話發起人邀請成員。":
                                 "当前没有可通话的共享对话。请由对话发起人邀请成员。"):
                    (traditional?"請先點擊「邀請成員」，等對方加入共享對話後，再發起會議。":
                                 "请先点击「邀请成员」，等对方加入共享对话后，再发起会议。");
                MessageBox.Show(this,instruction,caption,MessageBoxButton.OK,MessageBoxImage.Information);
                return;
            }
            await StartUnifiedCall(button,item,room);
        };
        return button;
    }
    Button UnifiedDiscussionMeetingButton(string room){
        var button=Btn(MeetingText("会议通话"),()=>{});
        button.Click+=async(s,e)=>await StartUnifiedCall(button,null,room);
        return button;
    }
    static bool HasMeetingMedia(){
        return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"native-meeting","XuanjunMeetingMedia.exe"));
    }
    Func<object,Task<EnterpriseClient.Item>> PersonalMeetingSender(CenterSession source){
        return body=>Task.Run(()=>source.ReceivedDiscussions<EnterpriseClient.Item>(body));
    }
    async Task StartUnifiedCall(Button origin,ChatThread item,string room){
        if(meetingWindow!=null){meetingWindow.Activate();return;}
        if(session==null||startingMeeting||incomingCallDialog!=null||!origin.IsLoaded)return;
        if(!HasMeetingMedia()){
            MessageBox.Show(this,"本机缺少原生会议组件，尚未呼叫成员。",MeetingText("会议通话"));
            return;
        }
        var owner=session;
        var generation=mediaGeneration;
        bool corporate=IsUnifiedEnterprise(item);
        string org=corporate?item.Unified.Org:"";
        Func<bool> current=()=>generation==mediaGeneration&&owner==session&&origin.IsLoaded&&
            (item==null||item==chatThread&&UnifiedChatAllowed(item)&&room==(corporate?item.Unified.Room:item.SharedRoom));
        startingMeeting=true;
        try{
            var send=PersonalMeetingSender(owner);
            if(corporate){
                var client=await UnifiedChannel(item);
                send=client.Send;
            }
            if(!current())return;
            string name=corporate?UnifiedOwner(org):"个人";
            if(MessageBox.Show(this,name+" · 呼叫当前讨论的成员并使用麦克风？",MeetingText("会议通话"),
                MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK||!current())return;
            unifiedMeetingOrg=org;
            var result=await send(new{action="call_start",chat=room});
            if(result==null||result.chat!=room||String.IsNullOrEmpty(result.call))throw new InvalidDataException();
            if(!current()){
                await send(new{action="call_leave",result.chat,result.call});
                return;
            }
            unifiedMeetingSend=send;
            if(item!=null)BindUnifiedMedia(item,draft);
            else{activeChat=null;activeComposer=null;}
            await OpenMeeting(result,item==null?null:draft);
        }catch(OperationCanceledException){}
        catch(CenterSession.Expired){if(owner==session)ForgetAccount();}
        catch(UnauthorizedAccessException){if(current())HandleUnifiedDenial();}
        catch(Exception){if(current())MessageBox.Show(this,MeetingText("语音讨论暂时无法连接。"));}
        finally{startingMeeting=false;}
    }

    async void CheckUnifiedCall(object sender,EventArgs args){
        var owner=session;
        if(owner==null||meeting!=null||startingMeeting||checkingCalls||!HasMeetingMedia())return;
        var member=account;
        int generation=mediaGeneration;
        Func<bool> current=()=>owner==session&&member==account&&generation==mediaGeneration&&meeting==null&&!startingMeeting;
        checkingCalls=true;
        try{
            var send=PersonalMeetingSender(owner);
            if(member!=null){
                var client=await UnifiedChatClient(member.org,member.grantRevision);
                if(!current())return;
                send=client.Send;
            }
            var incoming=await send(new{action="call_check"});
            if(!current()||incoming==null)return;
            callWatcher.Interval=TimeSpan.FromSeconds(4);
            if(String.IsNullOrEmpty(incoming.call)||String.IsNullOrEmpty(incoming.chat))return;
            unifiedMeetingOrg=member==null?"":member.org;
            var caller=incoming.participants.FirstOrDefault(x=>x.id==incoming.caller);
            var who=(member==null?"个人":UnifiedOwner(member.org))+" · "+(caller==null?"会议成员":caller.name);
            incomingCallDialog=IncomingMeetingPrompt(who);
            bool accepted=incomingCallDialog.ShowDialog()==true;
            incomingCallDialog=null;
            if(!accepted||!current()){
                await send(new{action="call_leave",incoming.chat,incoming.call});
                return;
            }
            StopChatDictation();
            unifiedMeetingSend=send;
            await OpenMeeting(incoming,activeChat==incoming.chat?activeComposer:null);
        }catch(CenterSession.Expired){if(owner==session)ForgetAccount();}
        catch(Exception){if(current())callWatcher.Interval=TimeSpan.FromSeconds(10);}
        finally{incomingCallDialog=null;checkingCalls=false;}
    }

    internal static string VisionCommand(RecognitionResult result,RecognizerInfo recognizer,bool accepted){
        if(result==null||String.IsNullOrWhiteSpace(result.Text))return null;
        string command=result.Text.Trim().TrimEnd('。','！','？','.','!','?').Trim();
        var halt=ScreenStopRequest(command);
        if(halt!=null)return halt;
        if(CancelAssistCommand(command)||ManualAssistConfirmation(command))return "取消";
        var normalized=command.ToLowerInvariant();
        switch(normalized){
            case "停":case "停下來":case "停下来":case "停止協助":case "停止看屏":
            case "stop now":case "stop sharing":return "停止协助";
            case "暫停":case "暫停協助":case "暫停操作":case "暫停看屏":return "暂停协助";
            case "取消操作":case "取消协助":case "取消協助":case "cancel":return "取消";
            case "继续":case "繼續":case "继续协助":case "繼續協助":case "继续操作":
            case "恢复协助":case "恢復協助":case "resume":case "continue":
                return accepted?"继续协助":null;
        }
        // A rejected utterance can only interrupt. It must never become a new instruction.
        if(!accepted){
            var interrupt=AssistInterruption(result,recognizer);
            return interrupt=="确认操作"?"取消":interrupt;
        }
        if(System.Text.RegularExpressions.Regex.IsMatch(normalized,
           @"\A(?:请|請|麻烦|麻煩|please\s+)?(?:不要|别|別|不用|不许|不許|取消|禁止|do not\b|don't\b|never\b)"))
            return "取消";
        return result.Text;
    }
}

internal sealed class VisionVoice : IDisposable {
    readonly Action<string> phrase,fault;
    volatile SpeechRecognitionEngine listener;
    bool disposed;

    internal VisionVoice(Action<string> phrase,Action<string> fault){
        this.phrase=phrase;
        this.fault=fault;
    }

    internal void Start(){Start(System.Globalization.CultureInfo.CurrentUICulture.Name);}

    internal void Start(string languageTag){
        if(disposed||listener!=null)return;
        try{
            var culture=System.Globalization.CultureInfo.GetCultureInfo(languageTag);
            var installed=SpeechRecognitionEngine.InstalledRecognizers();
            var recognizer=installed.FirstOrDefault(item=>item.Culture.Equals(culture));
            if(recognizer==null&&culture.IsNeutralCulture)
                recognizer=installed.FirstOrDefault(item=>item.Culture.TwoLetterISOLanguageName==culture.TwoLetterISOLanguageName);
            if(recognizer==null){fault("本机没有当前语言的语音识别器，请使用文字指令。");return;}
            var engine=new SpeechRecognitionEngine(recognizer.Id);
            listener=engine;
            var language=recognizer.Culture.TwoLetterISOLanguageName;
            if(language=="zh"||language=="en"){
                var controls=new GrammarBuilder{Culture=recognizer.Culture};
                controls.Append(language=="zh"?
                    new Choices("停止","停止协助","停止看屏","立即停止","暂停","暂停协助","暂停操作","取消","取消操作",
                        "继续","继续协助","继续操作","别继续","不要继续","不要继续操作","别动","不要动"):
                    new Choices("stop","stop now","pause","cancel","resume","continue","do not resume","do not continue"));
                engine.LoadGrammar(new Grammar(controls){Priority=10});
            }
            engine.LoadGrammar(new DictationGrammar());
            Action<RecognitionResult,bool> hear=(result,accepted)=>{
                if(listener!=engine)return;
                var text=Workspace.VisionCommand(result,recognizer,accepted);
                if(listener==engine&&!String.IsNullOrWhiteSpace(text))phrase(text);
            };
            engine.SpeechRecognized+=(sender,e)=>hear(e.Result,true);
            engine.SpeechRecognitionRejected+=(sender,e)=>hear(e.Result,false);
            engine.RecognizeCompleted+=(sender,e)=>{
                if(listener==engine)fault("语音监听已中断，请检查麦克风后重新开启。");
            };
            engine.SetInputToDefaultAudioDevice();
            engine.RecognizeAsync(RecognizeMode.Multiple);
        }catch(Exception){
            Dispose();
            fault("无法开启语音监听，请检查本机语音识别和麦克风权限。");
        }
    }

    public void Dispose(){
        disposed=true;
        var engine=listener;
        listener=null;
        if(engine==null)return;
        try{engine.RecognizeAsyncCancel();}
        catch(InvalidOperationException){}
        finally{engine.Dispose();}
    }
}
