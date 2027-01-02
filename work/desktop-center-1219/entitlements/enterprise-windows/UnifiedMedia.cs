using System;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
    string sharedScreenOrg, unifiedMeetingOrg;
    int mediaGeneration;
    Window incomingCallDialog;
    Window privateVoiceDialog;
    string privateVoiceOrg;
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
        if(privateVoiceDialog!=null&&privateVoiceOrg==org)privateVoiceDialog.Close();
        if(org==sharedScreenOrg)StopScreenView();
        if(org==unifiedMeetingOrg){
            ++mediaGeneration;
            if(incomingCallDialog!=null)incomingCallDialog.Close();
            EndMeeting();
        }
    }
    void StopUnifiedMedia(){
        ++mediaGeneration;
        if(privateVoiceDialog!=null)privateVoiceDialog.Close();
        callWatcher.Stop();callWatcher.Tick-=CheckUnifiedCall;
        if(incomingCallDialog!=null)incomingCallDialog.Close();
        StopScreenView();EndMeeting();
        activeComposer=meetingEntry=null;
        unifiedMeetingSend=null;sharedScreenOrg=unifiedMeetingOrg=null;
    }

    string PrivateVoiceCaption(){
        return enterpriseLanguageIndex==0?"与 AI 通话":enterpriseLanguageIndex==1?"與 AI 通話":"AI · "+MeetingText("会议通话");
    }
    Button UnifiedMeetingButton(bool traditional){
        var item=chatThread;
        var caption=traditional?"會議通話":MeetingText("会议通话");
        if(!item.GroupChat)caption=PrivateVoiceCaption();
        var button=ChatPill(caption,()=>{});
        button.Name="ChatMeeting";button.ToolTip=caption;
        button.IsEnabled=UnifiedChatAllowed(item);
        button.Click+=async(s,e)=>{
            if(!button.IsLoaded||item!=chatThread||!UnifiedChatAllowed(item))return;
            if(meetingWindow!=null){meetingWindow.Activate();return;}
            StopChatDictation();
            string room=IsUnifiedEnterprise(item)?item.Unified.Room:item.SharedRoom;
            if(!item.GroupChat){OpenPrivateVoice(item);return;}
            if(String.IsNullOrEmpty(room)){chatHint.Text="暂未取得共享对话，请重新打开。";return;}
            await StartUnifiedCall(button,item,room);
        };
        return button;
    }
    void ChoosePrivateEnterpriseVoice(ChatThread source,Func<bool> visible){
        var owner=session;
        var member=account;
        var employee=source==null?null:source.Unified.Employee;
        var revision=enterprise.SessionRevision;
        Func<bool> current=()=>visible()&&owner!=null&&session==owner&&UnifiedBusinessActive()&&
            SameMember(member,account)&&enterprise.SessionRevision==revision&&account.localContent&&
            HasUnifiedMember(account)&&unifiedChatIdentity==member.org&&UnifiedGrant(member.org,member.grantRevision)&&
            !thinking&&!startingMeeting&&meeting==null&&privateVoiceDialog==null&&incomingCallDialog==null&&
            (source==null||source==chatThread&&UnifiedChatAllowed(source)&&!source.GroupChat&&
             source.Unified.Org==member.org&&source.Unified.Employee==employee&&
             source.Unified.CustomerModel==null&&!source.Unified.Busy);
        if(!current()){
            if(source!=null)chatHint.Text="请切回此企业并核对当前私聊授权后再通话。";
            else ShowAccountNotice("请核对当前企业授权后再通话。");
            return;
        }
        CustomerModelSettings settings;
        try{settings=ChooseCustomerEnterpriseProfile(owner.Id);}
        catch(Exception){MessageBox.Show(this,"暂时无法读取通话模型，未启用麦克风。","与 AI 通话");return;}
        if(settings==null||!current())return;
        string role=employee==null?"":"将随发言发送岗位名称、职责和部门。";
        if(!ConfirmEnterpriseAction("与 AI 通话",UnifiedOwner(member.org)+" · "+settings.Model+
            "\n使用本人连接计费，不扣企业余额。新建独立私聊，不带入原记录、草稿或附件。"+role+
            "打开后点击开始通话才会启用麦克风。","新建私聊")||!current())return;
        CustomerModelSettings latest;
        try{latest=ReadCustomerProfile(owner.Id,CustomerRawOnly(settings.Protocol)?settings.Protocol:null);}
        catch(Exception){latest=null;}
        if(latest==null||CustomerDraftBinding(latest)!=CustomerDraftBinding(settings)){
            MessageBox.Show(this,"所选模型连接已变化，请重新选择。","与 AI 通话");return;
        }
        if(!current())return;
        var thread=CreateChat(generalChat,"");
        SelectCustomerConnection(owner,thread,latest);
        if(employee!=null)thread.Unified.Employee=employee.Bind(source.Unified.RoomRevision);
        thread.Title=employee==null?"与 AI 通话":employee.Name+" · 与 AI 通话";
        OpenChat(thread);
        if(chatThread==thread&&CustomerEnterpriseScope(owner,thread))OpenPrivateVoice(thread);
    }
    void OpenPrivateVoice(ChatThread item){
        if(privateVoiceDialog!=null){privateVoiceDialog.Activate();return;}
        if(startingMeeting||incomingCallDialog!=null||meeting!=null||thinking||item.Unified.Busy){
            chatHint.Text="请等当前请求或通话结束。";return;
        }
        var owner=session;
        var state=item.Unified;
        bool corporate=IsUnifiedEnterprise(item);
        var selected=state.CustomerModel;
        bool local=!corporate&&selected==null&&state.Pro==null&&state.LocalComputeExplicit&&HasLocalModel();
        if(!local&&selected==null){
            if(!corporate&&CustomerChatActive(owner,item)){
                var choices=new StackPanel{Margin=new Thickness(18)};
                var picker=new Window{Owner=this,Title="与 AI 通话",Content=choices,Width=408,
                    SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,FontFamily=NativeTypeface};
                choices.Children.Add(Text("请选择通话模型",17,true));
                choices.Children.Add(Text(state.Pro==null?"当前未选择模型。选择后再打开麦克风，原草稿和附件保留。":
                    "当前 Pro 直连尚不可用，未切换模型或扣费。"));
                var pick=Primary("选模型",()=>picker.DialogResult=true);
                choices.Children.Add(pick);
                bool offline=false;
                if(HasLocalModel())choices.Children.Add(Btn("使用本机 Qwen2.5 通话（不扣平台额度）",()=>{
                    offline=true;picker.DialogResult=true;
                }));
                choices.Children.Add(Btn("取消",picker.Close));
                if(picker.ShowDialog()!=true||chatThread!=item||!CustomerChatActive(owner,item)||state.Busy||
                   state.CustomerModel!=null)return;
                if(!offline){ShowDirectModels();return;}
                state.LocalComputeExplicit=true;
                state.Pro=null;
                local=true;
                ChatView();
            }else if(corporate){
                var startEpoch=chatEpoch;
                ChoosePrivateEnterpriseVoice(item,()=>chatEpoch==startEpoch&&currentView==labels["assistant"]&&active==null);
                return;
            }else chatHint.Text="请回到当前身份的私聊发起 AI 通话。";
            if(!local)return;
        }
        var epoch=chatEpoch;
        Func<bool> authorized=()=>session==owner&&item==chatThread&&item.Unified==state&&
            chatEpoch==epoch&&!item.GroupChat&&state.CustomerModel==selected&&
            currentView==labels["assistant"]&&UnifiedChatAllowed(item)&&
            (corporate?CustomerEnterpriseScope(owner,item):CustomerChatActive(owner,item))&&
            (!local||state.LocalComputeExplicit&&state.Pro==null);
        if(!authorized()){chatHint.Text="请回到当前身份的私聊发起 AI 通话。";return;}
        var panel=new StackPanel{Margin=new Thickness(20)};
        var dialog=new Window{Owner=this,Title="与 AI 通话",Width=460,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Content=panel,
            ResizeMode=ResizeMode.NoResize,FontFamily=NativeTypeface};
        panel.Children.Add(Text(local?"本机模型 · Qwen2.5":selected.Model+" · "+(IsFreeEndpoint(selected.Endpoint)?"免费算力":CustomerModelEndpoint(selected.Endpoint).Authority),17,true));
        panel.Children.Add(Text(local?"使用本机语音识别和播报，保留当前话题，不发送草稿和附件。":
            "开始后，发言在本机转为文字，随本话题历史发送到所选模型。"+(IsFreeEndpoint(selected.Endpoint)?"不扣 Pro 额度。":"由本人连接计费。")+"不会发送未发草稿或附件。"+
            (state.Employee==null?"":"一并发送岗位名称、职责和部门。"),13));
        var status=Text("点击开始通话后才开启麦克风。",14,true);
        panel.Children.Add(status);
        var transcript=new TextBox{IsReadOnly=true,IsReadOnlyCaretVisible=true,TextWrapping=TextWrapping.Wrap,
            Height=158,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8)};
        panel.Children.Add(transcript);
        var meter=Text("",13);
        panel.Children.Add(meter);
        var controls=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var toggle=Primary("开始通话",()=>{});
        toggle.Name="PrivateVoiceStart";
        var end=Btn("挂断",dialog.Close);end.Name="PrivateVoiceEnd";end.IsCancel=true;
        controls.Children.Add(toggle);controls.Children.Add(end);panel.Children.Add(controls);
        var lifetime=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
        bool live=false,closed=false,waiting=false;
        int generation=0;
        SpeechRecognitionEngine mic=null;
        SpeechSynthesizer speaker=null;
        Action silence=()=>{
            var old=mic;mic=null;
            if(old!=null){
                try{old.RecognizeAsyncCancel();}catch(Exception){}
                try{old.Dispose();}catch(Exception){}
            }
            var output=speaker;speaker=null;
            if(output!=null){
                try{output.SpeakAsyncCancelAll();}catch(Exception){}
                try{output.Dispose();}catch(Exception){}
            }
        };
        Action<string> pause=reason=>{
            ++generation;live=false;
            if(waiting&&selected!=null&&selected.Request!=null)selected.Request.Cancel();
            silence();
            status.Text=reason;toggle.Content="继续通话";toggle.IsEnabled=!waiting;
        };
        Func<int,bool> current=n=>!closed&&live&&generation==n&&authorized();
        Action listen=null;
        listen=()=>{
            int n=generation;
            if(!current(n)||waiting)return;
            try{
                var culture=System.Globalization.CultureInfo.GetCultureInfo(Language.IetfLanguageTag);
                var recognizer=SpeechRecognitionEngine.InstalledRecognizers()
                    .Where(x=>SameSpeechLanguage(x.Culture,culture))
                    .OrderByDescending(x=>SpeechLocaleRank(x.Culture,culture)).FirstOrDefault();
                if(recognizer==null){pause("本机缺少当前语言的语音识别组件。");return;}
                var engine=mic=new SpeechRecognitionEngine(recognizer.Id);
                engine.LoadGrammar(new DictationGrammar());
                engine.SetInputToDefaultAudioDevice();
                engine.RecognizeCompleted+=(sender,e)=>Dispatcher.BeginInvoke(new Action(async()=>{
                    if(!current(n)||mic!=engine)return;
                    if(e.Error!=null||e.Cancelled){pause("麦克风不可用，请检查后继续。");return;}
                    if(e.Result==null||String.IsNullOrWhiteSpace(e.Result.Text)){
                        try{engine.RecognizeAsync(RecognizeMode.Single);}
                        catch(Exception){pause("麦克风已停止，请检查后继续。");}
                        return;
                    }
                    string question=e.Result.Text;
                    string command=question.Trim().TrimEnd('。','！','.','!').ToLowerInvariant();
                    if(command=="挂断"||command=="结束通话"||command=="掛斷"||command=="結束通話"||command=="hang up"){
                        dialog.Close();return;
                    }
                    if(command=="暂停通话"||command=="暫停通話"||command=="pause call"){
                        pause("已暂停，麦克风已关闭。");return;
                    }
                    mic=null;
                    try{engine.Dispose();}catch(Exception){}
                    waiting=true;
                    try{
                        transcript.AppendText("我："+question+"\n");transcript.ScrollToEnd();
                        meter.Text="";status.Text="正在等待回答…";
                        var turns=local?state.LocalTurns:selected.Turns;
                        int before=turns.Count;
                        if(local)await SendLocalChatTurn(question,question,()=>current(n));
                        else if(corporate)await SendCustomerEnterpriseTurn(item,question,null,true);
                        else await SendCustomerChatTurn(question,null,null,null,true);
                        if(!closed&&authorized()&&!local)meter.Text=selected.Status??"";
                        if(!current(n))return;
                        if(turns.Count!=before+2||turns[before]!=question){
                            pause(local?chatHint.Text:"未取得完整回答，请先核对本轮状态。");return;
                        }
                        var reply=turns[before+1];
                        transcript.AppendText("AI："+reply+"\n\n");transcript.ScrollToEnd();
                        status.Text="正在播报，麦克风已暂停。";
                        speaker.SpeakAsync(reply);
                    }catch(Exception){
                        if(current(n))pause("通话已暂停，请核对本轮回答和用量。");
                    }finally{
                        waiting=false;if(!closed)toggle.IsEnabled=true;
                    }
                }));
                engine.RecognizeAsync(RecognizeMode.Single);
                status.Text="正在听，请说话。说“挂断”可结束通话。";
            }catch(Exception){pause("无法开启麦克风，请检查设备和录音权限。");}
        };
        toggle.Click+=(sender,e)=>{
            if(live){pause("已暂停。已发送的请求可能产生用量，请核对。");return;}
            if(waiting||closed||!authorized())return;
            live=true;int n=++generation;toggle.Content="暂停通话";
            try{
                var output=speaker=new SpeechSynthesizer();
                var voice=SelectMeetingVoice(output,Language.IetfLanguageTag);
                if(voice==null){pause("本机缺少当前语言的播报语音，本次未发送。");return;}
                output.SelectVoice(voice.VoiceInfo.Name);
                output.SetOutputToDefaultAudioDevice();
                output.SpeakCompleted+=(s,done)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(!current(n)||speaker!=output)return;
                    if(done.Error!=null||done.Cancelled){pause("回答已保留，播报未完成。");return;}
                    listen();
                }));
                listen();
            }catch(Exception){pause("语音设备不可用，本次未发送。");}
        };
        lifetime.Tick+=(s,e)=>{if(!closed&&!authorized())dialog.Close();};
        dialog.Closed+=(s,e)=>{
            closed=true;lifetime.Stop();pause("");
            privateVoiceDialog=null;privateVoiceOrg=null;
        };
        privateVoiceDialog=dialog;privateVoiceOrg=state.Org;
        ++mediaGeneration;
        lifetime.Start();
        try{dialog.ShowDialog();}
        finally{if(!closed){closed=true;lifetime.Stop();pause("");privateVoiceDialog=null;privateVoiceOrg=null;}}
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
        if(owner==null||meeting!=null||privateVoiceDialog!=null||startingMeeting||checkingCalls||!HasMeetingMedia())return;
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
