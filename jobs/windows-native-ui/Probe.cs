// Native presentation checks only. All identities and UI state are local to the hosted runner.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Automation;

partial class Workspace {
    const int BodySize=13;
    sealed class Participant {
        public string id, name, selfId="A", chat="isolated";
        public bool consent=true,aiConsent=true;
    }
    readonly Participant a=new Participant{id="A",name="测试甲"}, b=new Participant{id="B",name="测试乙"}, c=new Participant{id="C",name="测试丙"};
    sealed class Fixture {public int SessionRevision=1;}
    Fixture enterprise=new Fixture();
    string activeChat="isolated",speechUnavailableLocale,meetingAiPhase=null;
    bool hearing, muted,meetingAiAvailable=true,localTranscriptionAllowed=true,localMeetingAiAllowed=true;
    bool nativeAskBusy,consentRequestPending;
    object transcriptPreview=null;
    Participant meeting;
    Participant[] meetingMembers;
    Dictionary<string,string> nativePeerStates=new Dictionary<string,string>();
    HashSet<string> remoteMeetingAiSpeakers=new HashSet<string>();
    DateTime meetingAiConsentUntil;
    long listeningRevision=1;
    DispatcherTimer askExpiry;
    Button nativeAsk;
    TextBlock nativePeople=new TextBlock{TextWrapping=TextWrapping.Wrap}, nativeAiStatus=new TextBlock{TextWrapping=TextWrapping.Wrap};
    TaskCompletionSource<bool> pending;
    int attempts;
    int checks;
    static Brush Ink(string code){return (Brush)new BrushConverter().ConvertFromString(code);}
    static Button Btn(string title,Action handler){
        var b=new Button{Content=title,Background=Brushes.White,Foreground=Ink("#18324F"),BorderBrush=Ink("#B9CCE3")};
        b.Click+=(s,e)=>handler();return b;
    }
    static string MeetingText(string s){return s;}
    void ShowLocalizedNotice(Func<string> label){throw new Exception(label());}
    bool CanAskMeetingAi(Participant room,long revision,int sessionRevision){
        return room==meeting&&activeChat==room.chat&&hearing&&!muted&&localMeetingAiAllowed&&
            meetingAiAvailable&&DateTime.UtcNow<meetingAiConsentUntil&&revision==listeningRevision&&sessionRevision==1;
    }
    Task AskFromNativeMeeting(Participant room){
        attempts++;
        pending=new TaskCompletionSource<bool>();return pending.Task;
    }
    void Check(bool ok,string name){
        if(!ok)throw new Exception("Check failed: "+name);
        ++checks;Console.WriteLine("PASS "+name);
    }
    static void Wait(int milliseconds){
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};
        timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};
        timer.Start();Dispatcher.PushFrame(frame);
    }
    void Shot(string name){
        UpdateLayout();var content=(FrameworkElement)Content;
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),(int)Math.Ceiling(content.ActualHeight),96,96,PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create(Path.Combine(Environment.GetEnvironmentVariable("XJ_OUT"),name+".png")))encoder.Save(file);
    }
    void Expect(string state,bool allowed,string text){
        RenderMeetingPeople();RenderMeetingAiStatus();UpdateLayout();
        Check(nativeAsk.IsEnabled==allowed&&nativeAiStatus.Text.Contains(text)&&
            AutomationProperties.GetName(nativeAiStatus)==nativeAiStatus.Text,state);
        if(!allowed){
            int old=attempts;nativeAsk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(attempts==old,state+" no action");
        }
        Shot(state);
    }
    void MeetingChecks(){
        Width=550;Height=430;
        meeting=a;CreateQuestionButton(a);
        var layout=new DockPanel{Margin=new Thickness(18)};
        var top=new StackPanel();
        top.Children.Add(nativePeople);top.Children.Add(nativeAiStatus);
        DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        DockPanel.SetDock(nativeAsk,Dock.Bottom);layout.Children.Add(nativeAsk);
        layout.Children.Add(new TextBox{IsReadOnly=true});
        Content=layout;Show();Wait(160);
        Check(!nativeAsk.IsEnabled,"unjoined");
        meetingMembers=new[]{a};
        Expect("waiting",false,"等待其他成员接听");
        meetingMembers=new[]{a,b,c};
        b.aiConsent=false;hearing=true;meetingAiConsentUntil=DateTime.UtcNow.AddMinutes(1);
        Expect("missing-consent",false,"测试乙");
        b.aiConsent=true;hearing=false;
        Expect("starting",false,"等待本机转写就绪");
        speechUnavailableLocale=Language.IetfLanguageTag;
        Expect("unavailable",false,"语音识别不可用");
        speechUnavailableLocale=null;hearing=true;
        nativePeerStates[b.id]="connected";nativePeerStates[c.id]="connecting";
        RenderMeetingPeople();
        Check(nativePeople.Text.Contains("测试乙 · 通话中")&&nativePeople.Text.Contains("测试丙 · 连接中"),"peer states");
        nativePeerStates[c.id]="connected";
        Expect("ready",true,"选中本轮文字");
        nativeAsk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(nativeAskBusy&&attempts==1&&!nativeAsk.IsEnabled,"one question pending");
        RenderMeetingAiStatus();
        nativeAsk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(attempts==1&&!nativeAsk.IsEnabled,"poll cannot reenable busy action");
        localMeetingAiAllowed=false;
        pending.SetResult(true);Wait(30);
        Check(!nativeAskBusy&&!nativeAsk.IsEnabled,"withdraw during question");
        Expect("withdrawn",false,"等待 AI 同意");
        localMeetingAiAllowed=true;consentRequestPending=true;
        Expect("rechecking",false,"核对同意状态");
        consentRequestPending=false;muted=true;
        Expect("muted",false,"静音");
        muted=false;remoteMeetingAiSpeakers.Add(b.id);
        Expect("speaking",false,"正在播报");
        remoteMeetingAiSpeakers.Clear();
        foreach(var phase in new[]{"disconnected","failed","closed"}){
            nativePeerStates[b.id]=phase;
            Expect(phase,false,"连接中断");
            Check(nativePeople.Text.Contains(phase=="failed"?"连接失败":"已断开"),"peer "+phase);
        }
        nativePeerStates[b.id]="connected";
        activeChat="different";Expect("other-chat",false,"回到发起通话");
        activeChat=meeting.chat;
        meetingAiConsentUntil=DateTime.UtcNow.AddMilliseconds(300);
        RenderMeetingAiStatus();Check(nativeAsk.IsEnabled,"fresh consent");
        Wait(600);Check(!nativeAsk.IsEnabled&&nativeAiStatus.Text.Contains("核对"),"expiry without new poll");
        meetingAiAvailable=false;
        Expect("draft-only",true,"带入聊天草稿");hearing=false;
        Expect("draft-without-transcript",false,"带入聊天草稿");
        meeting=null;RenderMeetingAiStatus();Check(!askExpiry.IsEnabled,"timer stopped");
    }
    void ButtonChecks(){
        foreach(int width in new[]{550,320,176}){
            var panel=new StackPanel{Width=width,HorizontalAlignment=HorizontalAlignment.Left};
            var row=new WrapPanel();var legend=new TextBlock();var note=new TextBlock();
            var radios=new[]{new RadioButton(),new RadioButton(),new RadioButton()};
            var back=Btn("取消",()=>{});var retry=Btn("重新核价",()=>{});
            var next=Btn("开通并付款",()=>{});next.Background=Ink("#125BC5");next.MinWidth=86;
            row.Children.Add(back);row.Children.Add(retry);row.Children.Add(next);
            StyleInlineServiceActions(row,back,retry,next,legend,note,radios);
            panel.Children.Add(row);Content=panel;Width=width+60;
            foreach(bool showRetry in new[]{false,true}){
                retry.Visibility=showRetry?Visibility.Visible:Visibility.Collapsed;
                UpdateLayout();
                Check(legend.FontSize==13&&note.FontSize==13&&radios.All(r=>r.FontSize==13),"inline labels");
                var buttons=row.Children.OfType<Button>().Where(t=>t.IsVisible).ToArray();
                Check(buttons.Length==(showRetry?3:2)&&buttons.All(t=>t.ActualHeight==32&&t.FontSize==13&&t.FontWeight==FontWeights.Normal),"inline 32 DIP controls");
                Point prior=new Point();double w=0;
                foreach(var btn in buttons){
                    var pos=btn.TranslatePoint(new Point(),row);
                    Check(pos.X>=0&&pos.X+btn.ActualWidth<=row.ActualWidth+.1,"contained");
                    Check(w==0?pos.X==0:pos.Y>prior.Y?pos.X==0&&pos.Y>=prior.Y+40:Math.Abs(pos.X-prior.X-w-8)<.1,"origin and gap");
                    prior=pos;w=btn.ActualWidth;
                }
                Shot("buttons-"+width+"-"+showRetry);
            }
        }
    }
    [STAThread] static int Main(){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 9;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        var ui=new Workspace{FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13};
        try{
            ui.MeetingChecks();ui.ButtonChecks();ui.GiftChecks();ui.DisclosureChecks();
            Console.WriteLine("WPF_CHECKS "+ui.checks);return 0;
        }finally{ui.Close();app.Shutdown();}
    }
}