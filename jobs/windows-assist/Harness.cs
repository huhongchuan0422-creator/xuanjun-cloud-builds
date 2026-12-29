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
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    static string MyFolder {get{return Path.Combine(Path.GetTempPath(),"xj-ui-"+Environment.GetEnvironmentVariable("GITHUB_RUN_ID"));}}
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
    static IntPtr Foreground(Process p){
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
    static void Targets(string helper){
        Directory.CreateDirectory(MyFolder);
        Process a=null,b=null;
        try{
            a=Start("A");var h=Foreground(a);
            using(var capture=new FreefallWindowBridge(helper)){
                Console.WriteLine("Interactive="+Environment.UserInteractive+" session="+a.SessionId);
                var first=Frame(capture,a,h);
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
                b=Start("B");var next=Foreground(b);
                Demand(!driver.Execute(old.Number,null,true).StartsWith("已执行"),"prior target rejected");
                driver.Stop();capture.Dispose();
                Demand(!driver.Execute(old.Number,null,true).StartsWith("已执行"),"stopped action rejected");
                Demand(capture.CaptureAsync(next,b.Id,b.StartTime.ToUniversalTime().Ticks).GetAwaiter().GetResult()==null,"reader disposed");
                Demand(!Marked("A2")&&!Marked("B1"),"stale actions not replayed");
            }
        }finally{
            foreach(var p in new[]{a,b})if(p!=null){if(!p.HasExited){p.CloseMainWindow();if(!p.WaitForExit(5000))p.Kill();}p.Dispose();}
        }
    }
    [STAThread] static int Main(string[] args){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 4;
        if(args.Length==1&&(args[0]=="A"||args[0]=="B")){ShowTarget(args[0]);return 0;}
        if(args.Length==2&&args[0]=="synthetic"){Targets(args[1]);return 0;}
        DispatchChecks();return 0;
    }
}