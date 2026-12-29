import os, subprocess, sys, hashlib, json, zipfile
from pathlib import Path
pins={
"general":("a5a8cccdcbe1dfdae32f7b51792e144df6cc2770",52624111479,18189111009,647188480,"11b0556c87444dbb8de06a5a8ff04410bf34e8549c02864efc48d9928917a277","XuanjunNativePreview/Xuanjun.exe","fd667ba1087132ce40b2c87f2bf9d0752614997fe142774d7b217158cfc42f64")}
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
install('/i')
try:
 assert exe.stat().st_size==3651072 and sha(exe)==exe_sha
 print("PIN",length,pin,exe_sha,flush=True)
 subprocess.run(['powershell.exe','-NoProfile','-Command','Set-DisplayResolution -Width 1600 -Height 900 -Force'],check=True)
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
[System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
[System.Runtime.InteropServices.DllImport("user32.dll")]static extern void mouse_event(uint f,int x,int y,int d,UIntPtr e);
[System.Runtime.InteropServices.DllImport("user32.dll")]static extern void keybd_event(byte k,byte scan,uint f,UIntPtr e);
static async Task Tap(FrameworkElement el,string tag){
 if(el==null||!el.IsVisible||!w.IsActive)throw new Exception(tag+" inactive");
 for(int dy=0;dy<Math.Ceiling(el.ActualHeight);dy++){
  double yy=el.ActualHeight/2+(dy%2==0?dy/2:-((dy+1)/2));
  var pt=el.PointToScreen(new Point(el.ActualWidth/2,yy));
  var h=w.InputHitTest(w.PointFromScreen(pt)) as DependencyObject;
  if(h==null||!(el==h||el.IsAncestorOf(h)))continue;
  if(!SetCursorPos((int)Math.Round(pt.X),(int)Math.Round(pt.Y)))throw new Exception("No pointer");
  await Task.Delay(150);
  if(!el.IsMouseOver)throw new Exception("Pointer blocked "+tag);
  mouse_event(2,0,0,0,UIntPtr.Zero);await Task.Delay(85);mouse_event(4,0,0,0,UIntPtr.Zero);
  await Task.Delay(480);Console.WriteLine("POINTER "+tag+" "+pt);return;
 }
 throw new Exception(tag+" no visible hit");
}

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
 w.Activate();await Task.Delay(250);
 await Tap(combo,"menu-before-escape");
 var first=(ListBox)get("languageList");
 if(first==null||!first.IsKeyboardFocusWithin)throw new Exception("menu initial focus");
 keybd_event(27,0,0,UIntPtr.Zero);keybd_event(27,0,2,UIntPtr.Zero);await Task.Delay(500);
 if(get("languageList")!=null||!combo.IsKeyboardFocusWithin||combo.SelectedIndex!=0)throw new Exception("escape restore");
 Console.WriteLine("PASS Esc restored "+width);
 foreach(int locale in new[]{1,0}){
  await Tap(combo,"menu");
  var menu=(ListBox)get("languageList");
  if(menu==null||!menu.IsKeyboardFocusWithin||menu.Items.Count!=21)throw new Exception("P9 menu");
  var li=(ListBoxItem)menu.ItemContainerGenerator.ContainerFromIndex(locale);
  await Tap(li,"language "+locale);
  Console.WriteLine("FOCUS "+combo.IsKeyboardFocusWithin+" index "+combo.SelectedIndex);
  if(!combo.IsKeyboardFocusWithin||get("languageList")!=null)throw new Exception("selection focus");
  bool tw=locale==1;
  if(combo.SelectedIndex!=locale||menu.IsVisible)throw new Exception("P9 selection");
  Console.WriteLine("STATE "+(get("chatThread")==thread)+" "+(((TextBox)get("draft")).Text=="QA-Roster"));if(get("chatThread")!=thread||((TextBox)get("draft")).Text!="QA-Roster")throw new Exception("state lost");
  var title=tw?"團隊協作 · 3 人":"团队协作 · 3 人";
  if(!Tree(w).OfType<TextBlock>().Any(x=>x.IsVisible&&x.Text==title))throw new Exception("P2/P10 title");
  var exit=button(tw?"退出討論":"退出讨论");Console.WriteLine("EXIT_ENABLED "+exit.IsEnabled);
  var toggle=button("查看更多");
  var grid=((StackPanel)toggle.Parent).Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();
  if(grid.Columns!=2||grid.Children.Count!=4)throw new Exception("initial members");
  await Tap(toggle,"expand");await Task.Delay(200);
  if(grid.Children.Count!=6)throw new Exception("two historical");
  await Tap(button(tw?"收起名單":"收起名单"),"collapse");await Task.Delay(200);
  if(grid.Children.Count!=4||((TextBox)get("draft")).Text!="QA-Roster")throw new Exception("return");
  Console.WriteLine("PASS roster "+width+" locale "+locale+" rows 4-6-4 draft preserved");
 }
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
