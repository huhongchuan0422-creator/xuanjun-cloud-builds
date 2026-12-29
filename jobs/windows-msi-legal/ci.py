import os, subprocess, sys, hashlib, json, zipfile
from pathlib import Path
pins={
"general":("1cae46fea28087a45df558e9c3b4ed85aac92949",52630522729,18191276585,647192576,"870abe1e1f94ec52e4255a9b705226a18f77d93c15c30277884b15758247f7c1","XuanjunNativePreview/Xuanjun.exe","08eaaf5c1fd6fcdb15eefc6e4b53e7a4fc359a9ed8ef5013758b69b6c09fb9c0")}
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
 assert exe.stat().st_size==3652096 and sha(exe)==exe_sha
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
static string[] shown={"A001","ZZ918","xyz9","AA９","AAA1","A1\n","1","A 5","Z1 ","",null};
static string WalletSample(){
 var rows=new List<Dictionary<string,object>>();
 for(int i=0;i<shown.Length;i++){
  var row=new Dictionary<string,object>{{"reference","REF-"+(100+i)},{"at",DateTimeOffset.UtcNow.ToUnixTimeSeconds()-i},{"kind","sample"},{"title","row"+i},{"amount","0.00"},{"status","sample"}};
  if(shown[i]!=null)row["displayNo"]=shown[i];
  rows.Add(row);
 }
 return new JavaScriptSerializer().Serialize(new {user_id="ui-demo",benefits=new{rule="WEB-23",statement=new{entries=rows}}});
}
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
      byte[] b=op=="/me"?Encoding.UTF8.GetBytes("{\"user_id\":\"ui-demo\",\"account_masked\":\"sample\"}"):op=="/benefits"?Encoding.UTF8.GetBytes(WalletSample()):catalogue;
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
      var combo=(ComboBox)get("languages");
var room=Guid.NewGuid().ToString("N");
type.GetField("SharedRoom").SetValue(thread,room);
var apply=t.GetMethod("ApplyMemberLabels",flags);
var codec=new JavaScriptSerializer();
((TextBox)get("draft")).Text="QA-note";
foreach(string key in new[]{"conversation","displayed"})((List<string>)get(key)).Add("QA-message");
foreach(bool reverse in new[]{false,true}){
 var sample=new{chat=room,groupChat=true,memberLabels=new[]{"林晓  已加入 · 12月22日 09:03"},pendingMemberLabels=new[]{"已邀请  待加入 · 12月21日 07:41 "+(reverse?"已邀請":"已邀请")},pastMemberLabels=new[]{"已離開  "+(reverse?"已離開":"已离开")+" · 12月20日 18:57"}};
 apply.Invoke(w,new[]{thread,codec.Deserialize(codec.Serialize(sample),apply.GetParameters()[1].ParameterType)});
 await Task.Delay(350);
 foreach(int index in new[]{1,0}){
  await Tap(combo,"menu");
  var menu=(ListBox)get("languageList");
  await Tap((ListBoxItem)menu.ItemContainerGenerator.ContainerFromIndex(index),"locale");
  await Tap(button("查看更多"),"roster");
  var hist=(StackPanel)get("history");
  var text=Tree(hist).OfType<TextBlock>().Where(x=>x.IsVisible).Select(x=>x.Text).ToArray();
  var expected=new[]{"QA-message","林晓","已邀请","已離開","已加入 · 12月22日 09:03","待加入 · 12月21日 07:41 "+(index==1?"已邀請":"已邀请"),(index==1?"已離開":"已离开")+" · 12月20日 18:57"};
  if(!expected.All(x=>text.Contains(x))||((TextBox)get("draft")).Text!="QA-note")throw new Exception("member labels missing index="+Array.FindIndex(expected,x=>!text.Contains(x)));
  await Tap(button(index==1?"收起名單":"收起名单"),"close");
  Console.WriteLine("PASS roster names time state sourceTraditional="+reverse+" target="+index);
 }
}
go((string)labels["wallet"]);await Task.Delay(1600);
var owner=get("balance");
if(owner==null||owner.GetType().GetProperty("statement").GetValue(owner,null)==null){
 owner=await Task.Run(()=>st.GetMethod("Read",flags).Invoke(session,null));
 t.GetField("balance",flags).SetValue(w,owner);
 ((Action)get("refreshStatement"))();await Task.Delay(500);
}
var report=owner.GetType().GetProperty("statement").GetValue(owner,null);
var entries=(Array)report.GetType().GetProperty("entries").GetValue(report,null);
var visible=Tree(w).OfType<TextBlock>().Where(x=>x.IsVisible).Select(x=>x.Text).ToArray();
for(int i=0;i<shown.Length;i++){
 string reference="REF-"+(100+i);
 string expected=i<2?shown[i]:reference;
 var entry=entries.GetValue(i);
 if((string)entry.GetType().GetProperty("reference").GetValue(entry,null)!=reference)throw new Exception("reference changed "+i);
 if(!visible.Contains(expected)||(i<2&&visible.Contains(reference)))throw new Exception("wallet display "+i);
 Console.WriteLine("PASS wallet "+i+" original retained");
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
