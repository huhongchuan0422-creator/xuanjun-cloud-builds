using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
partial class Workspace : Window {
    static readonly ControlTemplate EnterpriseButtonFace=CreateEnterpriseButtonFace("0.5");
    static readonly ControlTemplate InviteMemberFace=CreateEnterpriseButtonFace("1");
    static ControlTemplate CreateEnterpriseButtonFace(string disabledOpacity){
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Border x:Name='Plate' CornerRadius='6' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'>
 <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Plate' Property='Opacity' Value='0.86'/></Trigger>
 <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Plate' Property='Opacity' Value='"+disabledOpacity+@"'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate>");
    }

    static void StyleInlineServiceActions(WrapPanel row,Button cancel,Button retry,Button confirm,
                                          TextBlock legend,TextBlock note,params RadioButton[] options){
        row.Margin=new Thickness(0,12,0,4);
        foreach(var button in new[]{cancel,retry,confirm}){
            bool primary=button==confirm;
            button.Template=EnterpriseButtonFace;
            button.FontSize=BodySize;
            button.FontWeight=FontWeights.Normal;
            button.MinHeight=button.Height=32;
            button.Margin=new Thickness(0,0,primary?0:8,8);
            button.Padding=new Thickness(primary?13:12,4,primary?13:12,4);
            button.BorderThickness=new Thickness(primary?0:1);
            button.BorderBrush=Ink(primary?"#125BC5":"#B9CCE3");
            button.Foreground=primary?Brushes.White:Ink("#18324F");
            button.HorizontalContentAlignment=HorizontalAlignment.Center;
        }
        legend.FontSize=note.FontSize=BodySize;
        legend.Foreground=Ink("#18324F");
        note.Foreground=Ink("#526B85");
        note.Margin=new Thickness(0,12,0,0);
        foreach(var option in options){
            option.FontSize=BodySize;
            option.Foreground=Ink("#18324F");
        }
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


    void CreateQuestionButton(Participant room) {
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

    }
}
