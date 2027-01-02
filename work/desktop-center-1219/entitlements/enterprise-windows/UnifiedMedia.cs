using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
    string sharedScreenOrg, unifiedMeetingOrg;
    int mediaGeneration;
    Window incomingCallDialog;
    Func<object,Task<EnterpriseClient.Item>> unifiedMeetingSend;

    static string AssistProgram(string request){
        switch(request){
            case "打开记事本":case "開啟記事本":return "notepad.exe";
            case "打开计算器":case "開啟計算機":return "calc.exe";
            default:return null;
        }
    }
    static System.Diagnostics.ProcessStartInfo AssistStartInfo(string request){
        var file=AssistProgram(request);
        if(file==null)return null;
        return new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,file)){
            UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory
        };
    }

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
}
