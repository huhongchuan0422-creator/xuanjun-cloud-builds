using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.Runtime.InteropServices;

// Test-only adapter for the two production consent surfaces. No account, network, payment or microphone.
partial class Workspace : Window {
    const int BodySize=14;
    string activeChat="synthetic";
    int enterpriseLanguageIndex=0;
    sealed class FixtureScope {internal int SessionRevision=1;internal bool localContent=true; internal string chat="synthetic"; internal bool external=false; internal int checks; internal Task<FixtureScope> Send(object request){checks++;return Task.FromResult(this);}}
    FixtureScope enterprise=new FixtureScope(),account=new FixtureScope();
    static Button Btn(string label,Action onClick){var b=new Button{Content=label};b.Click+=(s,e)=>onClick();return b;}
    static Button Primary(string label,Action click){return Btn(label,click);}
    static Button EnterprisePrimary(string label,Action click){return Btn(label,click);}
    static TextBlock Text(string label,int size){return new TextBlock{Text=label,FontSize=size};}
    static TextBlock EnterpriseLabel(string label,int size){return Text(label,size);}
    static string ModelPath(){return AppDomain.CurrentDomain.BaseDirectory;}
    static void Add(DockPanel panel,UIElement element,Dock position){DockPanel.SetDock(element,position);panel.Children.Add(element);}
    StackPanel AccountPage(string name){var page=new StackPanel();Content=page;return page;}
    sealed class EnterpriseClient {internal class ChatBalanceException:Exception{}}
    string VoiceCaption(){return "合成";}
    Action BindDictation(TextBox text,Button start,Button ask,Action update,Func<string,bool> voice){return ()=>{};}
    static int remoteCalls=0;
    static class BusinessOcr {internal static Task<string> Recognize(byte[] bytes){throw new NotSupportedException();}}
    static string ScreenInstruction(string request,string controls,string excerpt,bool canControl){remoteCalls++;throw new NotSupportedException();}
    Task<string> RequestIsolatedAssistantReply(string prompt,Func<bool> allowed,System.Threading.CancellationToken token){remoteCalls++;throw new NotSupportedException();}
    void ShowAccountNotice(string text){throw new InvalidOperationException("Unexpected identity loss");}
}

partial class Workspace {
 Window screenDialog;
 void StopScreenView(){if(screenDialog!=null)screenDialog.Close();}
 sealed class ScreenTarget{
  public IntPtr Handle;public int Pid;public long Started;
 }
 static class WindowPicker{
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
  [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int size);
  static readonly string[] PrivateTitles={"无痕","無痕","隐私浏览","隱私瀏覽","私密浏览","私密瀏覽","Incognito","InPrivate","Private Browsing","Password Manager","密码管理","密碼管理"};
  static readonly string[] ProtectedProcesses={"LockApp","LogonUI","CredentialUIBroker","consent"};
  internal static IntPtr ForegroundHandle(){return GetForegroundWindow();}
  internal static ScreenTarget Foreground(){
   var handle=GetForegroundWindow();
   int pid;
   if(handle==IntPtr.Zero||!IsWindowVisible(handle)||GetWindowThreadProcessId(handle,out pid)==0)return null;
   var title=new StringBuilder(512);
   if(GetWindowText(handle,title,title.Capacity)==0||
      PrivateTitles.Any(marker=>title.ToString().IndexOf(marker,StringComparison.OrdinalIgnoreCase)>=0))return null;
   try{
    using(var own=Process.GetCurrentProcess())
    using(var target=Process.GetProcessById(pid)){
     if(pid==own.Id||target.SessionId!=own.SessionId||
        ProtectedProcesses.Contains(target.ProcessName,StringComparer.OrdinalIgnoreCase))return null;
     return new ScreenTarget{Handle=handle,Pid=pid,Started=target.StartTime.ToUniversalTime().Ticks};
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   return null;
  }
 }
 void ShowFreefallScreenView(Button origin,bool traditional,Func<bool> authorized){
  if(!authorized())return;
  if(screenDialog!=null){screenDialog.Activate();return;}
  Func<string,string,string> tr=(cn,tw)=>traditional?tw:cn;
  var win=new Window{Owner=this,Title=tr("看屏协助","看屏協助"),Width=490,Height=425,MinWidth=420,MinHeight=365,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brushes.White,ShowInTaskbar=false};
  var box=new DockPanel{Margin=new Thickness(18)};
  win.Content=box;
  var line=new WrapPanel();Add(box,line,Dock.Top);
  var status=Text("",14);status.Name="ScreenState";Add(box,status,Dock.Top);
  var image=new Image{Name="ScreenPreview",Stretch=Stretch.Uniform};
  var commands=new StackPanel{Visibility=Visibility.Collapsed};
  Add(box,commands,Dock.Top);box.Children.Add(image);
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
  var exe=Path.Combine(ModelPath(),"freefall","freefall-view.exe");
  FreefallWindowBridge viewer=null;
  var waiting=false;var next=DateTime.MinValue;
  ScreenTarget last=null,verified=null,controlTarget=null;
  DateTime verifiedAt=DateTime.MinValue;
  long executeBefore=0;
  var previewLifetime=new System.Threading.CancellationTokenSource();
  EnterpriseWindowActions actions=null;
  ScreenStep step=null;
  bool reading=false,running=false,confirmed=false,returnCapture=false;
  var operation=new CheckBox{Content=tr("允许操作","允許操作"),IsEnabled=false,Margin=new Thickness(8,10,4,4)};
  var command=new TextBox{MaxLength=240,IsUndoEnabled=false,Margin=new Thickness(4),MinHeight=30};
  System.Windows.Automation.AutomationProperties.SetName(command,tr("操作指令","操作指令"));
  var prepare=Btn(tr("准备操作","準備操作"),()=>{});
  var confirm=Btn(tr("确认操作","確認操作"),()=>{});
  confirm.IsEnabled=false;
  var result=Text("",14);
  result.TextWrapping=TextWrapping.Wrap;
  var controls=new WrapPanel();
  controls.Children.Add(prepare);controls.Children.Add(confirm);
  commands.Children.Add(command);commands.Children.Add(controls);commands.Children.Add(result);
  Func<bool> current=()=>screenDialog==win&&authorized();
  Func<ScreenTarget,ScreenTarget,bool> same=(left,right)=>left!=null&&right!=null&&left.Handle==right.Handle&&
   left.Pid==right.Pid&&left.Started==right.Started;
  Func<ScreenTarget,bool> bound=target=>target!=null&&EnterpriseWindowCapture.Matches(target.Handle,target.Pid,target.Started);
  Func<ScreenTarget,bool> foreground=target=>bound(target)&&EnterpriseWindowCapture.Active(target.Handle,target.Pid,target.Started);
  Action discard=()=>{
   if(actions!=null)actions.Stop();
   actions=null;step=null;confirmed=false;confirm.IsEnabled=false;executeBefore=0;
  };
  Action dropControl=()=>{
   discard();controlTarget=null;returnCapture=false;operation.IsChecked=false;commands.Visibility=Visibility.Collapsed;
   command.Clear();result.Text="";
   if(viewer!=null)status.Text=tr("看屏已设为只读。","看屏已設為唯讀。");
  };
  Action invalidateView=()=>{
   var stale=previewLifetime;
   previewLifetime=new System.Threading.CancellationTokenSource();
   stale.Cancel();stale.Dispose();
   image.Source=null;verified=null;verifiedAt=DateTime.MinValue;operation.IsEnabled=false;
   next=DateTime.MinValue;
   if(controlTarget!=null||confirmed||actions!=null)dropControl();
  };
  operation.Checked+=(s,e)=>{
   if(!current()||viewer==null||!bound(verified)||DateTime.UtcNow-verifiedAt>TimeSpan.FromSeconds(15)){
    dropControl();status.Text=tr("请先回到目标窗口并取得画面。","請先回到目標視窗並取得畫面。");return;
   }
   controlTarget=verified;commands.Visibility=Visibility.Visible;
  };
  operation.Unchecked+=(s,e)=>{if(controlTarget!=null)dropControl();};
  command.TextChanged+=(s,e)=>{
   discard();result.Text="";
  };
  prepare.Click+=async(s,e)=>{
   var target=controlTarget;
   if(!current()||operation.IsChecked!=true||!bound(target)||reading||running||confirmed)return;
   var request=command.Text.Trim();
   if(String.IsNullOrWhiteSpace(request)){
    result.Text=tr("请输入一条操作指令。","請輸入一條操作指令。");return;
   }
   discard();reading=true;prepare.IsEnabled=false;
   result.Text=tr("正在核对当前窗口。","正在核對目前視窗。");
   try{
    var candidate=new EnterpriseWindowActions(target.Handle);
    actions=candidate;
    string inventory=await Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(target.Handle,target.Pid,
     System.Threading.CancellationToken.None)?candidate.Read():"");
    if(!current()||operation.IsChecked!=true||!same(controlTarget,target)||actions!=candidate||!bound(target))return;
    var plan=ScreenFieldStep(inventory,request)??ScreenNavigationStep(inventory,request);
    if(plan==null||plan.Number<=0){
     discard();
     result.Text=plan==null?tr("未找到可确认的单步操作。","未找到可確認的單步操作。"):plan.Explanation;
     return;
    }
    step=plan;confirm.IsEnabled=true;
    result.Text=plan.Action+"\n"+tr("核对后确认，再切回原窗口。","核對後確認，再切回原視窗。");
   }catch(Exception){
    discard();
    if(current())result.Text=tr("无法安全读取窗口，请重试。","無法安全讀取視窗，請重試。");
   }finally{reading=false;prepare.IsEnabled=true;}
  };
  confirm.Click+=(s,e)=>{
   if(!current()||operation.IsChecked!=true||!bound(controlTarget)||step==null||actions==null||confirmed||running)return;
   confirmed=true;confirm.IsEnabled=false;
   executeBefore=System.Diagnostics.Stopwatch.GetTimestamp()+12L*System.Diagnostics.Stopwatch.Frequency;
   result.Text=tr("请在 12 秒内切回同一窗口。","請在 12 秒內切回同一視窗。");
  };
  bool available=File.Exists(exe);
  status.Text=available?tr("尚未授权看屏。","尚未授權看屏。"):
   tr("本机缺少 Freefall 组件。","本機缺少 Freefall 元件。");
  var grant=Primary(tr("授权看屏","授權看屏"),()=>{});
  grant.IsEnabled=available;
  grant.Click+=(s,e)=>{
   if(!current()||viewer!=null)return;
   if(!File.Exists(exe)){
    grant.IsEnabled=false;status.Text=tr("本机缺少 Freefall 组件。","本機缺少 Freefall 元件。");return;
   }
   viewer=new FreefallWindowBridge(exe);
   grant.IsEnabled=false;
   status.Text=tr("切换到要查看的窗口。","切換到要查看的視窗。");
   timer.Start();
  };
  line.Children.Add(grant);
  line.Children.Add(operation);
  line.Children.Add(Btn(tr("停止看屏","停止看屏"),()=>win.Close()));
  timer.Tick+=async(s,e)=>{
   if(!current()){win.Close();return;}
   var target=WindowPicker.Foreground();
   var assistHandle=new System.Windows.Interop.WindowInteropHelper(win).Handle;
   var rawForeground=WindowPicker.ForegroundHandle();
   if((verified!=null&&!bound(verified))||
      (rawForeground!=assistHandle&&((last!=null&&!same(target,last))||
       (verified!=null&&!same(target,verified))||(controlTarget!=null&&!same(target,controlTarget)))))invalidateView();
   if(confirmed&&System.Diagnostics.Stopwatch.GetTimestamp()>=executeBefore){
    dropControl();status.Text=tr("操作确认已超时 · 只读","操作確認已逾時 · 唯讀");
   }
   if(confirmed&&!running&&same(target,controlTarget)&&foreground(target)){
    var targetActions=actions;var plan=step;
    var deadline=executeBefore;var activeToken=previewLifetime.Token;
    confirmed=false;step=null;running=true;prepare.IsEnabled=false;confirm.IsEnabled=false;
    // Each authorized request may be consumed at most once.
    result.Text=tr("正在执行已确认的操作。","正在執行已確認的操作。");
    try{
     var response=await Task.Run(()=>!activeToken.IsCancellationRequested&&foreground(target)&&
      System.Diagnostics.Stopwatch.GetTimestamp()<deadline?targetActions.Execute(plan.Number,plan.Text,true):
      tr("目标已变化，未执行。","目標已變更，未執行。"));
     if(current()&&same(controlTarget,target)&&actions==targetActions){
      result.Text=response;returnCapture=true;next=DateTime.MinValue;
     }
    }catch(Exception){
     if(current()&&actions==targetActions)result.Text=tr("执行结果未确认，请回看。","執行結果未確認，請回看。");
    }finally{
     if(actions==targetActions)discard();
     running=false;prepare.IsEnabled=true;
    }
    if(!current())return;
    target=WindowPicker.Foreground();
   }
   if(rawForeground==assistHandle)return;
   if(!same(target,last)){image.Source=null;next=DateTime.MinValue;}
   last=target;
   if(target==null||!FreefallWindowBridge.Active(target.Handle,target.Pid,target.Started)){
    image.Source=null;status.Text=tr("已暂停。切换到允许查看的窗口。","已暫停。切換到允許查看的視窗。");return;
   }
   if(waiting||DateTime.UtcNow<next)return;
   waiting=true;
   var token=previewLifetime.Token;
   try{
    var safe=await Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(target.Handle,target.Pid,token));
    if(token.IsCancellationRequested||!current())return;
    var frame=safe?await viewer.CaptureAsync(target.Handle,target.Pid,target.Started):null;
    if(token.IsCancellationRequested||!current()||!same(WindowPicker.Foreground(),target))return;
    var desktop=frame==null?null:await EnterpriseWindowCapture.LocalDesktopAsync(target.Handle,target.Pid,target.Started,token);
    if(token.IsCancellationRequested||!current()||!same(WindowPicker.Foreground(),target)||!FreefallWindowBridge.Active(target.Handle,target.Pid,target.Started))return;
    if(frame==null)invalidateView();
    image.Source=desktop??frame;
    if(frame!=null){
     verified=target;verifiedAt=DateTime.UtcNow;operation.IsEnabled=true;
     if(returnCapture&&same(controlTarget,target)){
      result.Text+="\n"+tr("已回看当前窗口画面。","已回看目前視窗畫面。");returnCapture=false;
     }
    }
    bool mayOperate=operation.IsChecked==true&&same(controlTarget,target);
    status.Text=frame==null?tr("未取得当前窗口画面。","未取得目前視窗畫面。"):
     (desktop==null?tr("仅当前窗口","僅目前視窗"):tr("全屏","全螢幕"))+
      (mayOperate?tr(" · 允许操作"," · 允許操作"):tr(" · 只读"," · 唯讀"));
    next=DateTime.UtcNow.AddSeconds(frame==null?3:1);
   }finally{waiting=false;}
  };
  RoutedEventHandler leave=(s,e)=>{if(screenDialog==win)win.Close();};
  win.Closed+=(s,e)=>{timer.Stop();previewLifetime.Cancel();previewLifetime.Dispose();dropControl();verified=null;image.Source=null;if(viewer!=null)viewer.Dispose();
   origin.Unloaded-=leave;if(screenDialog==win)screenDialog=null;};
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;win.Close();}};
  screenDialog=win;origin.Unloaded+=leave;win.Show();
 }


}
