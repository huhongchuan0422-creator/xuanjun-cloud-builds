using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
// A Windows activation request only. The external app owns the account, consent and task.
internal static class DesktopSkydive {
    internal const string Family="OpenAI.Codex_2p2nqsd0c76g0";
    const string Publisher="CN=50BDFD77-8903-4850-9FFE-6E8522F64D5B";
    internal const string Download="https://apps.microsoft.com/detail/9PLM9XGG6VKS";
    internal enum Availability { Missing, Update, Ready, Unverified }
    const int More=122,Store=3;

    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint chars,IntPtr buffer);
    [System.Runtime.InteropServices.DllImport("kernelbase.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
    static extern int GetStagedPackageOrigin(string package,out int origin);
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string package,ref uint chars,System.Text.StringBuilder path);

    [System.Runtime.InteropServices.ComImport,System.Runtime.InteropServices.Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),
     System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    interface Activation {
        [System.Runtime.InteropServices.PreserveSig]
        int ActivateApplication([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]string app,
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]string args,
            uint options,out uint pid);
    }
    internal static Availability InspectManifest(Stream xml, int origin){
        if(origin!=Store)return Availability.Unverified;
        var doc=new System.Xml.XmlDocument{XmlResolver=null};
        using(var reader=System.Xml.XmlReader.Create(xml,new System.Xml.XmlReaderSettings{
            XmlResolver=null,DtdProcessing=System.Xml.DtdProcessing.Prohibit,MaxCharactersInDocument=2097152
        }))doc.Load(reader);
        var identity=doc.SelectSingleNode("/*[local-name()='Package']/*[local-name()='Identity']") as System.Xml.XmlElement;
        if(identity==null||identity.GetAttribute("Name")!="OpenAI.Codex"||
           identity.GetAttribute("Publisher")!=Publisher)return Availability.Unverified;
        var apps=doc.SelectNodes("/*[local-name()='Package']/*[local-name()='Applications']/*[local-name()='Application' and @Id='Skydive']");
        if(apps.Count==0)return Availability.Update;
        if(apps.Count!=1)return Availability.Unverified;
        var app=(System.Xml.XmlElement)apps[0];
        if(app.GetAttribute("EntryPoint")!="Windows.FullTrustApplication"||
           app.GetAttribute("Executable").Replace('\\','/')!="app/ChatGPT.exe"||
           app.GetAttribute("Parameters","http://schemas.microsoft.com/appx/manifest/uap/windows10/10")!="--open-skydive")
            return Availability.Unverified;
        return Availability.Ready;
    }
    internal static Availability Probe(){
        IntPtr names=IntPtr.Zero,buffer=IntPtr.Zero;
        try {
            uint count=0,chars=0;
            int result=GetPackagesByPackageFamily(Family,ref count,names,ref chars,buffer);
            if(result==0&&count==0)return Availability.Missing;
            if(result!=More||count==0||count>64||chars==0||chars>65536)return Availability.Unverified;
            names=System.Runtime.InteropServices.Marshal.AllocHGlobal(checked((int)count*IntPtr.Size));
            buffer=System.Runtime.InteropServices.Marshal.AllocHGlobal(checked((int)chars*2));
            if(GetPackagesByPackageFamily(Family,ref count,names,ref chars,buffer)!=0)return Availability.Unverified;
            Availability? resolved=null;
            for(int i=0;i<count;i++){
                var package=System.Runtime.InteropServices.Marshal.PtrToStringUni(
                    System.Runtime.InteropServices.Marshal.ReadIntPtr(names,i*IntPtr.Size));
                // Package full names have five fields. Ignore resource packs.
                var parts=package.Split('_');
                if(parts.Length!=5||parts[0]!="OpenAI.Codex"||parts[4]!="2p2nqsd0c76g0")return Availability.Unverified;
                if(parts[3].Length!=0)continue;
                int origin;
                if(resolved.HasValue||GetStagedPackageOrigin(package,out origin)!=0||origin!=Store)
                    return Availability.Unverified;
                uint length=0;
                if(GetPackagePathByFullName(package,ref length,null)!=More||length<2||length>32768)return Availability.Unverified;
                var dir=new System.Text.StringBuilder((int)length);
                if(GetPackagePathByFullName(package,ref length,dir)!=0)return Availability.Unverified;
                using(var source=File.OpenRead(Path.Combine(dir.ToString(),"AppxManifest.xml")))
                    resolved=InspectManifest(source,origin);
                if(resolved==Availability.Ready&&!File.Exists(Path.Combine(dir.ToString(),"app","ChatGPT.exe")))
                    return Availability.Unverified;
            }
            return resolved??Availability.Missing;
        }catch(Exception){return Availability.Unverified;}
        finally{
            if(names!=IntPtr.Zero)System.Runtime.InteropServices.Marshal.FreeHGlobal(names);
            if(buffer!=IntPtr.Zero)System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
        }
    }
    static bool Activate(string app){
        object manager=null;
        try{
            manager=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"),true));
            uint pid;
            return ((Activation)manager).ActivateApplication(app,null,2,out pid)>=0;
        }finally{if(manager!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(manager);}
    }
    internal static bool Open(Availability seen,Func<bool> current,Func<Availability> probe,Func<string,bool> activate){
        return seen==Availability.Ready&&current()&&probe()==seen&&current()&&activate(Family+"!Skydive");
    }
    static System.Windows.Media.Brush Color(string s){
        return (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(s);
    }
    // Only the external application can stop its task. Never assume a cancelled
    // handoff ended that task, or launch either provider on window activation.
    static bool externalStarted;
    internal static bool RequiresStop(){
        if(externalStarted)return true;
        try{
            using(var self=System.Diagnostics.Process.GetCurrentProcess()){
                var apps=System.Diagnostics.Process.GetProcessesByName("Skydive");
                try{return apps.Any(p=>p.SessionId==self.SessionId&&!p.HasExited);}
                finally{foreach(var process in apps)process.Dispose();}
            }
        }catch(Exception){return true;}
    }
    internal static void Show(Window owner,Func<bool> authorized,bool traditional,Action fallback){
        if(!owner.IsVisible)return;
        Func<string,string,string> tr=(cn,tw)=>traditional?tw:cn;
        var win=new Window{Owner=owner,Title=tr("看屏协助","看屏協助"),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            AllowsTransparency=true,Background=System.Windows.Media.Brushes.Transparent,
            Width=Math.Min(440,owner.ActualWidth*.94),SizeToContent=SizeToContent.Height};
        var body=new StackPanel{Margin=new Thickness(20,20,20,24)};
        var title=new TextBlock{Text=win.Title,FontSize=17,FontWeight=FontWeights.Bold,Foreground=Color("#18324F"),
            Margin=new Thickness(0,0,0,16)};
        body.Children.Add(title);
        var bar=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Rows=1};
        body.Children.Add(bar);
        var style=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='6' Padding='{TemplateBinding Padding}'>
  <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.85'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.55'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
        Func<string,bool,Button> btn=(text,primary)=>new Button{Content=text,Template=style,Height=32,FontSize=14,
            Margin=primary?new Thickness(0,0,4,0):new Thickness(4,0,0,0),Padding=new Thickness(6,0,6,0),
            Foreground=Color(primary?"#FFFFFF":"#18324F"),Background=Color(primary?"#1356B5":"#FFFFFF"),
            BorderBrush=Color(primary?"#1356B5":"#B9CCE3"),Cursor=System.Windows.Input.Cursors.Hand};
        var start=btn("",true);var local=btn("",false);
        bar.Children.Add(start);bar.Children.Add(local);
        var close=btn("×",false);
        close.Width=32;close.Padding=new Thickness(0);close.BorderBrush=System.Windows.Media.Brushes.Transparent;
        close.VerticalAlignment=VerticalAlignment.Top;close.HorizontalAlignment=HorizontalAlignment.Right;
        close.Margin=new Thickness(0,7,8,0);
        System.Windows.Automation.AutomationProperties.SetName(close,tr("关闭","關閉"));
        close.Click+=(s,e)=>win.Close();
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;win.Close();}};
        var grid=new Grid();grid.Children.Add(body);grid.Children.Add(close);
        win.Content=new Border{Child=grid,Background=Color("#FFFFFF"),BorderBrush=Color("#C6D7E9"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10)};
        bool opening=false,confirm=false,useFreefall=false;
        Func<bool> current=()=>owner.IsVisible&&win.IsVisible&&authorized();
        Action choose=()=>{
            confirm=false;title.Text=win.Title;
            start.Content=tr("打开 Skydive","開啟 Skydive");
            local.Content=tr("打开 Freefall","開啟 Freefall");
            start.IsEnabled=authorized();local.IsEnabled=start.IsEnabled&&fallback!=null;
        };
        choose();
        local.Click+=(s,e)=>{
            if(opening||!current()||fallback==null)return;
            if(!confirm&&RequiresStop()){
                confirm=true;title.Text=tr("Skydive 已停止？","Skydive 已停止？");
                start.Content=tr("返回","返回");local.Content=tr("确认已停止","確認已停止");
                start.Focus();return;
            }
            externalStarted=false;useFreefall=true;win.Close();
        };
        start.Click+=(s,e)=>{
            if(opening||!current())return;
            if(confirm){choose();return;}
            opening=true;
            try{
                var seen=Probe();
                if(!current())return;
                if(seen!=Availability.Ready){
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Download){UseShellExecute=true});
                    return;
                }
                if(Open(seen,current,Probe,Activate)){
                    externalStarted=true;win.Close();return;
                }
            }catch(Exception){}
            finally{opening=false;}
            title.Text=tr("未能打开 Skydive","未能開啟 Skydive");
        };
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
        timer.Tick+=(s,e)=>{if(win.IsVisible&&!authorized()&&start.IsEnabled)win.Close();};
        timer.Start();
        try{win.ShowDialog();}finally{timer.Stop();}
        if(useFreefall&&owner.IsVisible&&authorized())fallback();
    }
}
