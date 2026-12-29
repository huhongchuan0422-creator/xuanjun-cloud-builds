using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using System.Security.Cryptography;

internal static class DesktopToolPins {
    internal static string Freefall {get{return Environment.GetEnvironmentVariable("FIXTURE_HELPER_HASH");}}
}
partial class Workspace {
    internal static void Demand(bool ok,string scope){
        if(!ok)throw new InvalidDataException(scope);
        Console.WriteLine("PASS "+scope);
    }
    internal static void DispatchChecks(){
        var state=DesktopSkydive.Probe();
        Console.WriteLine("SKYDIVE_REGISTRATION="+state+"; authenticated control untested");
        int checks=0;
        foreach(DesktopSkydive.Availability seen in Enum.GetValues(typeof(DesktopSkydive.Availability)))
        foreach(DesktopSkydive.Availability fresh in Enum.GetValues(typeof(DesktopSkydive.Availability)))
        foreach(bool control in new[]{true,false}){
            int calls=0;
            bool ok=DesktopSkydive.Open(seen,()=>control,()=>fresh,id=>{
                calls++;
                if(id!="OpenAI.Codex_2p2nqsd0c76g0!Skydive")throw new Exception("Unexpected app");
                return true;
            });
            if(ok!=(control&&fresh==DesktopSkydive.Availability.Ready&&fresh==seen)||calls!=(ok?1:0))
                throw new Exception("Invalid activation decision");
            checks++;
        }
        int turn=0;
        Demand(checks==32&&!DesktopSkydive.Open(DesktopSkydive.Availability.Ready,()=>++turn==1,()=>DesktopSkydive.Availability.Ready,id=>{throw new Exception("revoked");}),"activation-decision-and-revocation; mock dispatch only");
        const string controls="1. 按钮：查看详情\n2. 按钮：下一页\n3. 输入：搜索";
        foreach(var req in new[]{"暂停协助","停止协助","请清理磁盘","请勿点击查看详情","删除全部","请点击查看详情再付款","查看详情在哪里？","请点击查看详情按钮？","请点击下一页并确认","请不要操作","点击查看详情\n点击下一页","#1"}){
            Demand(ScreenNavigationStep(controls,req)==null&&ParseScreenStep("#1",controls,req,true).Number==0,"no implicit operation");
        }
        Demand(ScreenNavigationStep(controls+"\n4. 按钮：查看详情","请点击查看详情按钮").Number==0,"duplicate target");
        Demand(ScreenNavigationStep(controls+"\n1. 按钮：预览","点击查看详情").Number==0,"duplicate id");
        Demand(ScreenNavigationStep(controls,"点击「查看详情」").Number==1,"named click");
        Demand(ScreenNavigationStep(controls,"请点击下一页按钮").Number==2,"next");
        Demand(ParseScreenStep("#1\n#2",controls,"点击查看详情",true).Number==0,"multiple suggestions");
        Demand(ScreenFieldStep(controls,"在搜索框输入 春季").Number==3,"named input");
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    static string MyFolder {get{return Path.Combine(Path.GetTempPath(),"xj-ui-"+Environment.GetEnvironmentVariable("GITHUB_RUN_ID")+"-"+Environment.GetEnvironmentVariable("ASSIST_FIXTURE"));}}
    static void Marker(string name){File.WriteAllText(Path.Combine(MyFolder,name),"1");}
    static bool Marked(string name){return File.Exists(Path.Combine(MyFolder,name));}
    static void ShowTarget(string label){
        var app=new Application();
        var stack=new StackPanel{Margin=new Thickness(12)};
        var b=new Button{Content="查看详情",MinHeight=40};
        var field=new TextBox{MinHeight=40};
        AutomationProperties.SetName(field,"搜索");
        var result=new TextBlock{Text="Synthetic window "+label,FontSize=22};
        int count=0;
        b.Click+=(s,e)=>{count++;result.Text="Visible result "+count;Marker(label+count);};
        field.TextChanged+=(s,e)=>{if(field.Text=="春季")Marker(label+"input");};
        stack.Children.Add(result);stack.Children.Add(b);stack.Children.Add(field);
        if(label=="Protected")stack.Children.Add(new PasswordBox{Height=34});
        var w=new Window{Title="Synthetic "+label,Content=stack,Width=500,Height=270,
            Left=label=="A"?20:40,Top=label=="A"?20:55,Topmost=false};
        w.ContentRendered+=(s,e)=>{w.Activate();Marker(label+"ready");};
        app.Run(w);
    }
    static Process Start(string label){
        var p=Process.Start(new ProcessStartInfo(typeof(Workspace).Assembly.Location,label){UseShellExecute=false,CreateNoWindow=true});
        try {
            var until=Stopwatch.StartNew();
            while(until.ElapsedMilliseconds<20000){
                if(p.HasExited)throw new Exception("Fixture closed "+p.ExitCode);
                p.Refresh();
                if(Marked(label+"ready")&&p.MainWindowHandle!=IntPtr.Zero)return p;
                Thread.Sleep(100);
            }
            throw new TimeoutException("Fixture never reported a rendered HWND");
        }catch{if(!p.HasExited)p.Kill();p.Dispose();throw;}
    }
    static IntPtr OwnForeground(Process p){
        p.Refresh();var h=p.MainWindowHandle;
        if(h==IntPtr.Zero)throw new Exception("No interactive HWND on this runner");
        SetForegroundWindow(h);Thread.Sleep(400);
        Demand(GetForegroundWindow()==h,"own foreground");
        return h;
    }
    static byte[] Frame(FreefallWindowBridge reader,Process p,IntPtr h){
        Demand(GetForegroundWindow()==h&&h==p.MainWindowHandle,"own target only");
        var image=reader.CaptureAsync(h,p.Id,p.StartTime.ToUniversalTime().Ticks).GetAwaiter().GetResult();
        Demand(image!=null&&image.PixelWidth>100&&image.PixelHeight>100,"frame returned");
        int stride=(image.PixelWidth*image.Format.BitsPerPixel+7)/8;
        var data=new byte[stride*image.PixelHeight];image.CopyPixels(data,stride,0);
        using(var hash=SHA256.Create())return hash.ComputeHash(data);
    }
    static void DesktopHealth(EnterpriseWindowCapture.ScreenBounds bounds,IntPtr owned){
        // Emit only bounded diagnostics. Never log window names, text, process IDs or pixels.
        var t=typeof(EnterpriseWindowCapture);
        var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
        var ordinary=t.GetMethod("OrdinaryDesktop",flags).Invoke(null,null);
        Console.WriteLine("Desktop interactive="+ordinary);
        foreach(var inspect in new[]{false,true}){
            var list=(System.Collections.IList)t.GetMethod("DesktopWindows",flags).Invoke(null,new object[]{bounds,CancellationToken.None,inspect});
            Console.WriteLine("Inventory inspected="+inspect+" count="+(list==null?-1:list.Count));
            if(list==null||inspect)continue;
            foreach(var w in list){
                var hwnd=(IntPtr)w.GetType().GetField("Handle").GetValue(w);
                var pid=(int)w.GetType().GetField("Process").GetValue(w);
                bool ok=EnterpriseWindowActions.FrameSurfaceSafe(hwnd,pid,CancellationToken.None);
                StringBuilder b=new StringBuilder(128);
                GetClassName(hwnd,b,b.Capacity);
                var cat=hwnd==owned?"own":new[]{"WorkerW","Progman","Shell_TrayWnd","Shell_SecondaryTrayWnd","ConsoleWindowClass","ApplicationFrameWindow","Windows.UI.Core.CoreWindow"}.Contains(b.ToString())?b.ToString():"other";
                Console.WriteLine("Surface "+cat+" safe="+ok);
            }
        }
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder type,int len);
    static void CleanRunnerDesktop(Action test){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||
           Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||
           Environment.GetEnvironmentVariable("XJ_CLOUD_ONLY")!="1")throw new InvalidOperationException("Hosted only");
        // The ephemeral image starts with a console owned by the runner service. Use
        // the standard Show Desktop action before opening either synthetic app.
        // Do not alter how product code inspects any surface.
        var shellType=Type.GetTypeFromProgID("Shell.Application",true);
        var shell=Activator.CreateInstance(shellType);
        try{
            shellType.InvokeMember("MinimizeAll",System.Reflection.BindingFlags.InvokeMethod,null,shell,null);
            Thread.Sleep(1000);
            test();
        }finally{
            try{shellType.InvokeMember("UndoMinimizeAll",System.Reflection.BindingFlags.InvokeMethod,null,shell,null);}
            finally{Marshal.FinalReleaseComObject(shell);}
        }
    }
    static void Targets(string helper){
        Directory.CreateDirectory(MyFolder);
        Process a=null,b=null;
        try{
            a=Start("A");var h=OwnForeground(a);
            using(var capture=new FreefallWindowBridge(helper)){
                Console.WriteLine("Interactive="+Environment.UserInteractive+" session="+a.SessionId);
                var first=Frame(capture,a,h);
                EnterpriseWindowCapture.ScreenBounds bounds;
                Demand(EnterpriseWindowCapture.DesktopBounds(out bounds),"desktop bounds");
                Demand(EnterpriseWindowCapture.CaptureDesktop(new CancellationToken(true))==null,"cancel before desktop capture");
                var entire=EnterpriseWindowCapture.LocalDesktopAsync(h,a.Id,a.StartTime.ToUniversalTime().Ticks,CancellationToken.None).GetAwaiter().GetResult();
                if(entire==null){
                    DesktopHealth(bounds,h);
                    Thread.Sleep(850);
                    entire=EnterpriseWindowCapture.LocalDesktopAsync(h,a.Id,a.StartTime.ToUniversalTime().Ticks,CancellationToken.None).GetAwaiter().GetResult();
                }
                var complete=entire!=null&&entire.PixelWidth==bounds.Width&&entire.PixelHeight==bounds.Height;
                Console.WriteLine("Entire desktop checked="+complete);
                entire=null;
                var driver=new EnterpriseWindowActions(h);
                var step=ScreenNavigationStep(driver.Read(),"请点击查看详情按钮");
                Demand(step!=null&&step.Number>0&&!Marked("A1"),"click pending");
                Demand(driver.Execute(step.Number,null,true).StartsWith("已执行"),"click");
                Thread.Sleep(500);Demand(Marked("A1")&&!Marked("A2"),"one click");
                var input=ScreenFieldStep(driver.Read(),"在搜索框输入 春季");
                Demand(input!=null&&input.Number>0,"input pending");
                Demand(driver.Execute(input.Number,input.Text,true).StartsWith("已执行"),"input");
                Thread.Sleep(400);Demand(Marked("Ainput")&&!first.SequenceEqual(Frame(capture,a,h)),"visual change");
                var old=ScreenNavigationStep(driver.Read(),"点击查看详情");Demand(old.Number>0,"second suggestion");
                b=Start("B");var next=OwnForeground(b);
                Demand(!driver.Execute(old.Number,null,true).StartsWith("已执行"),"prior target rejected");
                Demand(EnterpriseWindowCapture.LocalDesktopAsync(h,a.Id,a.StartTime.ToUniversalTime().Ticks,CancellationToken.None).GetAwaiter().GetResult()==null,"reject previous fullscreen source");
                driver.Stop();capture.Dispose();
                Demand(!driver.Execute(old.Number,null,true).StartsWith("已执行"),"stopped action rejected");
                Demand(capture.CaptureAsync(next,b.Id,b.StartTime.ToUniversalTime().Ticks).GetAwaiter().GetResult()==null,"reader disposed");
                Demand(!Marked("A2")&&!Marked("B1"),"stale actions not replayed");
                var second=new EnterpriseWindowActions(next);
                var fresh=ScreenNavigationStep(second.Read(),"请点击查看详情按钮");
                Demand(fresh!=null&&fresh.Number>0&&!Marked("B1"),"fresh second proposal");
                Demand(second.Execute(fresh.Number,null,true).StartsWith("已执行"),"new confirmation on second window");
                Thread.Sleep(500);
                Demand(Marked("B1")&&!Marked("A2")&&!Marked("B2"),"independent second window state");
                var pending=ScreenNavigationStep(second.Read(),"点击查看详情");
                second.Stop();
                Demand(pending!=null&&pending.Number>0&&!second.Execute(pending.Number,null,true).StartsWith("已执行")&&!Marked("B2"),"stop while original target is still active");
                var protectedTarget=Start("Protected");
                try{
                    var blocked=OwnForeground(protectedTarget);
                    Demand(!EnterpriseWindowActions.FrameSurfaceSafe(blocked,protectedTarget.Id,CancellationToken.None),"protected field refused");
                    Demand(EnterpriseWindowCapture.CaptureDesktop()==null,"protected field blocked full desktop preview");
                }finally{
                    if(!protectedTarget.HasExited){protectedTarget.CloseMainWindow();if(!protectedTarget.WaitForExit(4000))protectedTarget.Kill();}
                    protectedTarget.Dispose();
                }
                Demand(complete,"entire hosted desktop frame in memory");
            }
        }finally{
            foreach(var p in new[]{a,b})if(p!=null){if(!p.HasExited){p.CloseMainWindow();if(!p.WaitForExit(5000))p.Kill();}p.Dispose();}
        }
    }
    static void CheckStoreBinding(){
        const string xml=@"<Package xmlns:uap10='http://schemas.microsoft.com/appx/manifest/uap/windows10/10'><Identity Name='OpenAI.Codex' Publisher='CN=50BDFD77-8903-4850-9FFE-6E8522F64D5B'/><Applications><Application Id='Skydive' Executable='app/ChatGPT.exe' EntryPoint='Windows.FullTrustApplication' uap10:Parameters='--open-skydive'/></Applications></Package>";
        Func<string,int,DesktopSkydive.Availability> inspect=(s,origin)=>{
            using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(s)))return DesktopSkydive.InspectManifest(stream,origin);
        };
        Demand(inspect(xml,3)==DesktopSkydive.Availability.Ready,"recognized store manifest fixture");
        foreach(var bad in new[]{xml.Replace("OpenAI.Codex","Other"),xml.Replace("8903","8904"),xml.Replace("Skydive","Other"),xml.Replace("ChatGPT.exe","Other.exe"),xml.Replace("open-skydive","open"),xml.Replace("Application'","Other'")}){
            Demand(inspect(bad,3)!=DesktopSkydive.Availability.Ready,"reject unrecognized manifest");
        }
        Demand(inspect(xml,1)!=DesktopSkydive.Availability.Ready,"reject untrusted package origin");
    }
    static void Choose(){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var owner=new Window{Width=800,Height=520,Title="Isolated native chooser"};
        owner.Show();
        var external=typeof(DesktopSkydive).GetField("externalStarted",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
        int entered=0;
        try{
            foreach(var scenario in new[]{"cancel","revoke","accept","direct"}){
                if(scenario!="direct")external.SetValue(null,true);
                var grant=true;
                bool observed=false;Exception failure=null;
                owner.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                    Window dialog=null;
                    try{
                        dialog=owner.OwnedWindows.Cast<Window>().Single();
                        var grid=(Grid)((Border)dialog.Content).Child;
                        var body=(StackPanel)grid.Children[0];
                        var buttons=(System.Windows.Controls.Primitives.UniformGrid)body.Children[1];
                        var first=(Button)buttons.Children[0];var second=(Button)buttons.Children[1];
                        Demand(body.Children.Count==2&&buttons.Children.Count==2&&(string)first.Content=="打开 Skydive"&&(string)second.Content=="打开 Freefall","native pair without provider descriptions");
                        second.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        if(scenario!="direct"){
                            Demand(dialog.IsVisible&&entered==0&&(string)second.Content=="确认已停止","no handoff without explicit stop");
                            if(scenario=="cancel")first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            else{
                                if(scenario=="revoke")grant=false;
                                second.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            }
                        }
                        observed=true;
                    }catch(Exception e){failure=e;}finally{if(dialog!=null&&dialog.IsVisible)dialog.Close();}
                }));
                DesktopSkydive.Show(owner,()=>grant,false,()=>entered++);
                if(failure!=null)throw failure;
                Demand(observed&&entered==(scenario=="direct"?2:scenario=="accept"?1:0),"chooser "+scenario);
            }
        }finally{owner.Close();app.Shutdown();}
    }
    static void Push(Button button){
        Demand(button!=null&&button.IsVisible&&button.IsEnabled,"native control enabled");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void WaitFrame(Func<bool> state,string stage){
        var sw=Stopwatch.StartNew();
        while(!state()&&sw.ElapsedMilliseconds<18000){
            var f=new System.Windows.Threading.DispatcherFrame();
            var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
            tick.Tick+=(s,e)=>{tick.Stop();f.Continue=false;};
            tick.Start();System.Windows.Threading.Dispatcher.PushFrame(f);
        }
        Demand(state(),stage);
    }
    static void Spin(int ms){
        var w=Stopwatch.StartNew();WaitFrame(()=>w.ElapsedMilliseconds>ms,"settled");
    }
    static bool Full(Image image){
        EnterpriseWindowCapture.ScreenBounds b;
        var frame=image.Source as BitmapSource;
        return frame!=null&&EnterpriseWindowCapture.DesktopBounds(out b)&&frame.PixelWidth==b.Width&&frame.PixelHeight==b.Height;
    }
    static void UiSession(string side){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher));
        var w=new Workspace{Width=650,Height=460,Title="QA assistant"};
        var origin=new Button{Content="看屏协助"};w.Content=origin;
        Process a=null,b=null;
        Directory.CreateDirectory(MyFolder);
        bool granted=true;
        try{
            w.Show();Spin(300);
            if(side=="enterprise"){
                w.ShowBackupScreen("synthetic");Spin(350);
                var page=(StackPanel)w.Content;
                var row=page.Children.OfType<WrapPanel>().Single();
                var buttons=row.Children.OfType<Button>().ToArray();
                var preview=w.enterprisePreview;
                Demand(preview.Source==null&&!w.screenConsent.ViewGranted,"enterprise starts without a frame");
                Push(buttons[0]);a=Start("C");OwnForeground(a);
                WaitFrame(()=>preview.Source!=null,"enterprise first frame");
                Demand(!w.screenConsent.ControlGranted&&w.screenConsent.ViewGranted,"enterprise read only");
                Demand(Full(preview),"enterprise full screen");
                Push(buttons[1]);
                WaitFrame(()=>preview.Source!=null&&w.screenConsent.ControlGranted,"enterprise control grant");
                var body=page.Children.OfType<StackPanel>().Single();
                var controls=body.Children.OfType<WrapPanel>().Single();
                controls.Children.OfType<CheckBox>().Single().IsChecked=false;
                var prompt=body.Children.OfType<TextBox>().First();
                var ask=controls.Children.OfType<Button>().Single(v=>(string)v.Content=="询问 AI");
                var confirmation=body.Children.OfType<Button>().Single();
                w.Activate();Spin(300);
                prompt.Text="请点击查看详情按钮";
                Push(ask);
                WaitFrame(()=>confirmation.IsVisible&&confirmation.IsEnabled,"enterprise explicit proposal");
                Demand(!Marked("C1")&&w.enterprise.checks==0,"no act before confirmation");
                Push(confirmation);
                WaitFrame(()=>Marked("C1")&&ask.IsEnabled,"enterprise confirmed one click and readback");
                Demand(!Marked("C2")&&w.enterprise.checks==1,"enterprise single authorization recheck");
                prompt.Text="在搜索框输入 春季";Push(ask);
                WaitFrame(()=>confirmation.IsVisible&&confirmation.IsEnabled,"enterprise input pending");
                Demand(!Marked("Cinput"),"no input before confirmation");
                Push(confirmation);
                WaitFrame(()=>Marked("Cinput")&&ask.IsEnabled,"enterprise confirmed input and readback");
                Demand(w.enterprise.checks==2&&remoteCalls==0,"two scope checks, no provider call");
                w.Activate();Spin(220);prompt.Text="请点击查看详情按钮";Push(ask);
                WaitFrame(()=>confirmation.IsVisible&&confirmation.IsEnabled,"enterprise proposal before target switch");
                b=Start("D");OwnForeground(b);
                WaitFrame(()=>w.screenConsent.Allows("synthetic",b.MainWindowHandle,b.Id,b.StartTime.ToUniversalTime().Ticks,true)&&preview.Source!=null,"enterprise binds new process");
                Demand(!confirmation.IsVisible&&prompt.Text==""&&!Marked("C2")&&!Marked("D1"),"prior proposal cleared on switch");
                Demand(!w.screenConsent.Allows("synthetic",a.MainWindowHandle,a.Id,a.StartTime.ToUniversalTime().Ticks,true),"enterprise previous process rejected");
                Push(buttons.Single(t=>(string)t.Content=="停止并撤销"));Spin(1100);
                Demand(preview.Source==null&&!w.screenConsent.ViewGranted&&!w.screenConsent.ControlGranted,"enterprise stop cleared frame and consent");
            }else{
                w.ShowFreefallScreenView(origin,false,()=>granted);Spin(350);
                var old=w.screenDialog;
                var page=(DockPanel)old.Content;
                var line=page.Children.OfType<WrapPanel>().First();
                var checkbox=line.Children.OfType<CheckBox>().Single();
                var preview=page.Children.OfType<Image>().Single();
                var view=line.Children.OfType<Button>().First();
                Demand(preview.Source==null&&!checkbox.IsEnabled,"general no frame before grant");
                Push(view);a=Start("C");OwnForeground(a);
                WaitFrame(()=>preview.Source!=null&&checkbox.IsEnabled,"general first frame");
                Demand(Full(preview),"general full screen");
                old.Activate();Spin(300);checkbox.IsChecked=true;Demand(checkbox.IsChecked==true,"general control grant");
                var commands=page.Children.OfType<StackPanel>().Single();
                var prompt=commands.Children.OfType<TextBox>().First();
                var cmdButtons=commands.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().ToArray();
                prompt.Text="请点击查看详情按钮";Spin(200);Push(cmdButtons[0]);
                WaitFrame(()=>cmdButtons[1].IsEnabled,"general confirmable named action");
                Demand(!Marked("C1"),"general confirmation required");
                Push(cmdButtons[1]);OwnForeground(a);
                WaitFrame(()=>Marked("C1")&&cmdButtons[0].IsEnabled,"general confirmed one click");
                Demand(!Marked("C2"),"general no duplicate click");
                old.Activate();Spin(400);prompt.Text="在搜索框输入 春季";Push(cmdButtons[0]);
                WaitFrame(()=>cmdButtons[1].IsEnabled,"general explicit input");
                Push(cmdButtons[1]);OwnForeground(a);
                WaitFrame(()=>Marked("Cinput")&&cmdButtons[0].IsEnabled,"general confirmed input");
                b=Start("D");OwnForeground(b);
                WaitFrame(()=>checkbox.IsChecked!=true&&preview.Source!=null&&checkbox.IsEnabled,"general old grant invalid on switch");
                granted=false;
                WaitFrame(()=>w.screenDialog==null,"general authority revoked");
                Spin(600);Demand(!old.IsVisible&&preview.Source==null,"general stopped frame cannot return");
            }
        }finally{
            w.StopEnterpriseScreen();w.StopScreenView();w.Close();
            foreach(var proc in new[]{a,b})if(proc!=null){if(!proc.HasExited){proc.CloseMainWindow();if(!proc.WaitForExit(4000))proc.Kill();}proc.Dispose();}
            app.Shutdown();
        }
    }
    [STAThread] static int Main(string[] args){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 4;
        if(args.Length==1&&(args[0]=="A"||args[0]=="B"||args[0]=="C"||args[0]=="D"||args[0]=="Protected")){ShowTarget(args[0]);return 0;}
        if(args.Length==2&&args[0]=="synthetic"){CleanRunnerDesktop(()=>Targets(args[1]));return 0;}
        if(args.Length==1&&(args[0]=="enterprise"||args[0]=="general")){CleanRunnerDesktop(()=>UiSession(args[0]));return 0;}
        if(args.Length==1&&args[0]=="chooser"){Choose();return 0;}
        CheckStoreBinding();DispatchChecks();return 0;
    }
}