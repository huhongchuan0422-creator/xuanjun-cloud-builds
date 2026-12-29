import os, subprocess, sys, hashlib, json, zipfile
from pathlib import Path
pins={
"general":("86f7d026d8cdc250694bf932277e56c9c23f8f89",52620327384,18187086294,647188480,"92924afe506784a21b56deb95e018b7873919ed3e17807b0142d5997a2512300","XuanjunNativePreview/Xuanjun.exe","476d5ccdf8361629f6ecf14b39ffbd2a0e3aa3d6bdc558c9f5e43f77f4172e1d")}
revision,run,asset,length,pin,relative,exe_sha=pins[sys.argv[1]]
assert os.environ["RUNNER_ENVIRONMENT"]=="github-hosted"
def sha(p):
 with p.open('rb') as f:return hashlib.file_digest(f,"sha256").hexdigest()
url="repos/"+os.environ["GITHUB_REPOSITORY"]+"/actions/artifacts/"+str(asset)
info=json.loads(subprocess.check_output(["gh","api",url]))
assert info["workflow_run"]["head_sha"]==revision and info["workflow_run"]["id"]==run
os.chdir(os.environ["RUNNER_TEMP"])
z=Path("legal-archive.zip")
with z.open("xb") as f:subprocess.run(["gh","api",url+"/zip"],stdout=f,check=True)
os.environ.pop("GH_TOKEN",None)
os.environ.pop("PSModulePath",None)
assert info["digest"]=="sha256:"+sha(z)
with zipfile.ZipFile(z) as a:
 m,=[n for n in a.namelist() if n.lower().endswith('.msi')]
 assert Path(m).name==m
 msi=Path(a.extract(m))
assert msi.stat().st_size==length and sha(msi)==pin
exe=Path(os.environ['LOCALAPPDATA'])/relative
assert not exe.exists()
def install(op):
 subprocess.run(["msiexec.exe",op,str(msi),"/qn","/norestart"],check=True)
ps=r'''
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.Encoding]::UTF8
Set-DisplayResolution -Width 1600 -Height 900 -Force
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Pointer {
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(int f,int x,int y,int d,UIntPtr e);
}
"@
function Nodes {
 $top=[Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,[Windows.Automation.Condition]::TrueCondition)
 foreach($w in $top){
   if($w.Current.ProcessId -ne $app.Id){continue}
   foreach($el in $w.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)){
     if(!$el.Current.IsOffscreen -and !$el.Current.IsPassword){$el}
   }
 }
}
function Press-Target($el) {
 $rect=$el.Current.BoundingRectangle
 $x=[int]($rect.X+$rect.Width/2);$y=[int]($rect.Y+$rect.Height/2)
 if(!$el.Current.IsEnabled -or $rect.Width -le 0 -or $rect.Height -le 0){throw 'disabled'}
 if(![Pointer]::SetCursorPos($x,$y)){throw 'pointer'}
 Start-Sleep -Milliseconds 200
 $hit=[Windows.Automation.AutomationElement]::FromPoint([Windows.Point]::new($x,$y))
 if($hit.Current.ProcessId -ne $app.Id){throw 'wrong owner'}
 [Pointer]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
 [Pointer]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
 [void][Pointer]::SetCursorPos(1,1)
 Start-Sleep -Milliseconds 850
}
$app=Start-Process $args[0] -WorkingDirectory (Split-Path $args[0]) -PassThru
try{
 for($n=0;$n -lt 40;$n++){
   Start-Sleep -Seconds 1
   if($app.HasExited){throw 'exit before login'}
   $all=@(Nodes)
   if($all.Current.Name -contains '用户协议' -and $all.Current.Name -contains '隐私政策'){break}
 }
 foreach($name in '用户协议','隐私政策'){
   $all=@(Nodes)
   $link=$all|Where-Object {$_.Current.Name -eq $name}|Select-Object -First 1
   if(!$link){throw 'missing link'}
   $r=$link.Current.BoundingRectangle
   $bmp=[Drawing.Bitmap]::new([int]$r.Width,[int]$r.Height)
   $g=[Drawing.Graphics]::FromImage($bmp)
   $g.CopyFromScreen([int]$r.Left,[int]$r.Top,0,0,$bmp.Size)
   $count=0
   for($y=0;$y -lt $bmp.Height;$y++){for($x=0;$x -lt $bmp.Width;$x++){if(($bmp.GetPixel($x,$y).ToArgb() -band 0xffffff) -eq 0x1452a5){$count++}}}
   $g.Dispose();$bmp.Dispose()
   Write-Output "LINK $name box=$r expected-color-count=$count"
   Press-Target $link
   $open=@(Nodes)
   $close=$open|Where-Object {$_.Current.Name -in @('×','关闭','关闭窗口','关闭阅读','关闭阅读窗口') -or $_.Current.AutomationId -eq 'NoticeClose'}|Select-Object -First 1
   $marker=if($name -eq '用户协议'){'交付边界|实际服务边界'}else{'数据范围|明确目的'}
   if(!$close -or !($open.Current.Name -match $marker)){throw "reader not confirmed close=$([bool]$close) controls=$($open.Count)"}
   Press-Target $close
   $back=@(Nodes)
   if($back.Current.Name -match $marker -or !($back.Current.Name -contains $name)){throw 'return'}
   Write-Output "PASS $name open content and close"
 }
}finally{if(!$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(3000)){Stop-Process -Id $app.Id -Force}}}
'''
install('/i')
try:
 assert sha(exe)==exe_sha
 print("PIN",length,pin,exe_sha,flush=True)
 Path("legal-probe.ps1").write_text(ps,encoding="utf-8-sig")
 # Native login verified at 52621258814 on this same pinned MSI.
 Path("Roster.cs").write_text(r'''using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text;
using System.Web.Script.Serialization;
class Views:IWebRequestCreate {
  static Window w;
  static string loop;static byte[] catalogue;
  public WebRequest Create(Uri uri){
    if(uri.AbsolutePath=="/customer/center/api/me"||uri.AbsolutePath=="/customer/center/api/benefits")return WebRequest.CreateDefault(new Uri(loop+uri.Segments.Last()));
    if(uri.AbsolutePath!="/api/public/saas/catalog/v1")throw new InvalidOperationException("unexpected route");
    return WebRequest.CreateDefault(new Uri(loop));
  }
  static async Task Data(HttpListener l){
    while(true){
      var c=await l.GetContextAsync();
      var op=c.Request.Url.AbsolutePath;
      Console.WriteLine("FIXTURE "+op);
      byte[] b=op=="/me"?Encoding.UTF8.GetBytes("{\"user_id\":\"ui-demo\",\"account_masked\":\"sample\"}"):op=="/benefits"?Encoding.UTF8.GetBytes("{\"user_id\":\"ui-demo\",\"benefits\":{\"rule\":\"WEB-23\"}}"):catalogue;
      c.Response.ContentType="application/json";c.Response.ContentLength64=b.Length;c.Response.Close(b,false);
    }
  }
  static IEnumerable<DependencyObject> Tree(DependencyObject root){
    yield return root;
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var d in Tree(VisualTreeHelper.GetChild(root,i)))yield return d;
  }
  static void Hit(FrameworkElement x,string key){
    var center=x.TranslatePoint(new Point(x.ActualWidth/2,x.ActualHeight/2),w);
    var h=w.InputHitTest(center) as DependencyObject;
    bool ok=h==x || (h!=null && x.IsAncestorOf(h));
    Console.WriteLine("HIT "+key+" "+center+" "+ok);
    if(!ok)throw new Exception("Covered: "+key);
  }
  static async void Run(){
    try{
      await Task.Delay(400);
      var t=w.GetType();
      var flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
      Func<string,object> get=k=>t.GetField(k,flags).GetValue(w);
      var sf=t.GetField("session",flags);
      var st=sf.FieldType;
      var session=Activator.CreateInstance(st,true);
      st.GetProperty("Id",flags).SetValue(session,"ui-demo",null);
      st.GetProperty("Label",flags).SetValue(session,"\u793a\u4f8b\u8d26\u53f7",null);
      var ap=st.GetProperty("Applications",flags);
      ap.SetValue(session,new JavaScriptSerializer().Deserialize("{\"projects\":[],\"sources\":{\"projects\":\"ready\"}}",ap.PropertyType),null);
      sf.SetValue(w,session);
      var labels=(System.Collections.IDictionary)get("labels");
      var links=(System.Collections.IDictionary)get("links");
      var scroll=(ScrollViewer)get("scroll");
      Action<string> go=k=>((Button)links[k]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      go((string)labels["assistant"]);await Task.Delay(800);
      Func<string,Button> button=name=>Tree(w).OfType<Button>().First(x=>x.IsVisible&&(x.Name==name||Equals(x.Content,name)));
      Action<string> press=name=>{var b=button(name);if(!b.IsEnabled)throw new Exception("Disabled "+name);Hit(b,name);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
      var thread=get("chatThread");
      var type=thread.GetType();
      type.GetProperty("MemberLabels").SetValue(thread,new[]{"甲  已加入","乙  已加入","丙  已加入"},null);
type.GetProperty("PendingMemberLabels").SetValue(thread,new[]{"丁  待加入"},null);
type.GetProperty("PastMemberLabels").SetValue(thread,new[]{"戊  已离开","己  已离开"},null);
var draft=(TextBox)get("draft");draft.Text="QA-Roster";
t.GetMethod("DrawMessages",flags).Invoke(w,null);await Task.Delay(400);
var combo=(ComboBox)get("languages");
foreach(int width in new[]{1276,868}){
 w.Width=width;w.Height=width==1276?874:641;await Task.Delay(500);
 foreach(int locale in new[]{0,1,0}){
  combo.Focus();
  var openKey=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(combo),Environment.TickCount,System.Windows.Input.Key.F4);
  openKey.RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent;combo.RaiseEvent(openKey);await Task.Delay(600);
  var menu=(ListBox)get("languageList");
  if(menu==null||!menu.IsVisible||menu.Items.Count<2)throw new Exception("P9 menu");
  Console.WriteLine("P9 list "+menu.Items.Count+" width "+width);
  menu.SelectedIndex=locale;
  var key=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(menu),Environment.TickCount,System.Windows.Input.Key.Enter);
  key.RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent;menu.RaiseEvent(key);
  await Task.Delay(700);
  bool tw=locale==1;
  if(combo.SelectedIndex!=locale||menu.IsVisible)throw new Exception("P9 selection");
  Console.WriteLine("STATE "+(get("chatThread")==thread)+" "+(((TextBox)get("draft")).Text=="QA-Roster"));if(get("chatThread")!=thread||((TextBox)get("draft")).Text!="QA-Roster")throw new Exception("state lost");
  var title=tw?"團隊協作 · 3 人":"团队协作 · 3 人";
  if(!Tree(w).OfType<TextBlock>().Any(x=>x.IsVisible&&x.Text==title))throw new Exception("P2/P10 title");
  var exit=button(tw?"退出討論":"退出讨论");Console.WriteLine("EXIT_ENABLED "+exit.IsEnabled);
  var toggle=button("查看更多");
  var grid=((StackPanel)toggle.Parent).Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();
  if(grid.Columns!=2||grid.Children.Count!=4)throw new Exception("initial members");
  press("查看更多");await Task.Delay(200);
  if(grid.Children.Count!=6)throw new Exception("two historical");
  press(tw?"收起名單":"收起名单");await Task.Delay(200);
  if(grid.Children.Count!=4||((TextBox)get("draft")).Text!="QA-Roster")throw new Exception("return");
  Console.WriteLine("PASS roster "+width+" locale "+locale+" rows 4-6-4 draft preserved");
 }
}
go((string)labels["settings"]);await Task.Delay(850);
var legal=Tree(w).OfType<TextBlock>().Where(x=>x.IsVisible&&(x.Text=="用户协议"||x.Text=="隐私政策")).ToArray();
if(legal.Length!=2||legal.Any(x=>x.Foreground.ToString()!="#FF1452A5"))throw new Exception("settings legal");
foreach(var link in legal){
 var p=(DependencyObject)link;
 while(p!=null&&!(p is Button))p=VisualTreeHelper.GetParent(p);
 var b=(Button)p;b.BringIntoView();await Task.Delay(240);Hit(b,"legal");
 b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(300);
 var close=button("NoticeClose");Hit(close,"close");
 close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(300);
 if(!b.IsVisible||!b.IsEnabled||close.IsVisible)throw new Exception("settings return");
 Console.WriteLine("PASS settings legal "+link.Text);
}
Environment.Exit(0);
}catch(Exception ex){Console.WriteLine(ex);Environment.Exit(2);}
}
[STAThread] static void Main(string[] args){
    Console.OutputEncoding=new UTF8Encoding(false);
    loop="http://127.0.0.1:38386/";
    var listener=new HttpListener();listener.Prefixes.Add(loop);listener.Start();
    Task.Run(()=>Data(listener));
    if(!WebRequest.RegisterPrefix("https://xuanjunai.xin/",new Views()))throw new Exception();
    var a=Assembly.LoadFrom(args[0]);var app=new Application();
    var t=a.GetTypes().Single(x=>x.Name=="Workspace");
    w=(Window)Activator.CreateInstance(t,true);
    w.MaxWidth=1276;w.MaxHeight=874;w.Width=1276;w.Height=874;
    w.ContentRendered+=delegate{if(w.Tag==null){w.Tag="started";Run();}};
    app.Run(w);
  }
}
''',encoding="utf-8-sig")
 fx=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319"
 refs=["WindowsBase","PresentationCore","PresentationFramework","UIAutomationTypes","UIAutomationProvider"]
 subprocess.run([str(fx/"csc.exe"),"/nologo","/r:System.Web.Extensions.dll","/r:System.Xaml.dll"]+["/r:"+str(fx/"WPF"/(r+".dll")) for r in refs]+["Roster.cs"],check=True)
 subprocess.run([str(Path.cwd()/"Roster.exe"),str(exe)],check=True,timeout=110)
finally:
 install('/x')
 assert not exe.exists()
 print("REMOVED")
