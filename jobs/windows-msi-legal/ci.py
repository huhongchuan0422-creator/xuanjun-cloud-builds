import os, subprocess, sys, hashlib, json, zipfile
from pathlib import Path
pins={
"general":("71184ebef4f9a02a1d99e234acda8da9ba40c358",52627168616,18189781752,647192576,"3f5a0b34e9cf245460c5349fc186c568a3616228d06ab87d6646791bdb7a09d3","XuanjunNativePreview/Xuanjun.exe","95288d0c60a595764a9dc57d32015a2ebdf6cee3e363c0eba1b60d9f6f41aabd")}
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
 assert exe.stat().st_size==3651584 and sha(exe)==exe_sha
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
      var combo=(ComboBox)get("languages");
Action<bool> accent=open=>{
 var b=button("新建聊天");var left=b.BorderThickness.Left;
 Console.WriteLine("ACCENT menu="+open+" left="+left+" bold="+(b.FontWeight==FontWeights.Bold)+" color="+b.Background);
 if(open?(left!=0||b.FontWeight==FontWeights.Bold||b.Background.ToString()!="#00FFFFFF"):(left!=2||b.FontWeight!=FontWeights.Bold||b.Background.ToString()!="#FFDCEAFB"))throw new Exception("accent");
};
foreach(int width in new[]{1276,868}){
 w.Width=width;w.Height=width==1276?874:641;w.Activate();await Task.Delay(520);accent(false);
 await Tap(combo,"open");accent(true);
 keybd_event(27,0,0,UIntPtr.Zero);keybd_event(27,0,2,UIntPtr.Zero);await Task.Delay(340);
 if(get("languageList")!=null||!combo.IsKeyboardFocusWithin)throw new Exception("esc");accent(false);
 await Tap(combo,"reopen");accent(true);
 var menu=(ListBox)get("languageList");
 await Tap((ListBoxItem)menu.ItemContainerGenerator.ContainerFromIndex(0),"select-current");
 if(get("languageList")!=null)throw new Exception("close");
 accent(false);Console.WriteLine("PASS accent "+width);
}
var activeRoom=Guid.NewGuid().ToString("N");
var otherRoom=Guid.NewGuid().ToString("N");
var apply=t.GetMethod("ApplyMemberLabels",flags);
var json=new JavaScriptSerializer();
Action<object,string,string> receive=(which,room,name)=>{
 object payload=new {chat=room,groupChat=true,memberLabels=new[]{"甲  已加入",name+"  已加入"},pendingMemberLabels=new[]{"丁  待加入"},pastMemberLabels=new[]{"戊  已离开"}};
 if(name=="")payload=new {chat=room};
 apply.Invoke(w,new object[]{which,json.Deserialize(json.Serialize(payload),apply.GetParameters()[1].ParameterType)});
};
Action<string> seed=label=>{
 ((TextBox)get("draft")).Text="draft-"+label;
 foreach(string field in new[]{"conversation","displayed"})((List<string>)get(field)).AddRange(new[]{"first-"+label,"second-"+label,"third-"+label});
 t.GetMethod("DrawMessages",flags).Invoke(w,null);
};
Action<string,string> check=(label,person)=>{
 var hist=(StackPanel)get("history");
 var text=Tree(hist).OfType<TextBlock>().Where(x=>x.IsVisible).Select(x=>x.Text).ToArray();
 if(!hist.IsLoaded||((TextBox)get("draft")).Text!="draft-"+label||!new[]{"first-"+label,"second-"+label,"third-"+label}.All(x=>text.Count(y=>y==x)==1))throw new Exception("messages or draft "+label);
 if(text.Contains("串号")||text.Contains("first-"+(label=="A"?"B":"A")))throw new Exception("crossed");
 if(person!=""&&!text.Contains(person))throw new Exception("missing "+person);
 if(person==""&&(text.Contains("甲")||text.Contains("乙")||text.Contains("丁")||Tree(hist).OfType<Button>().Any(x=>Equals(x.Content,"查看更多"))))throw new Exception("stale");
};
type.GetField("SharedRoom").SetValue(thread,activeRoom);
seed("A");await Task.Delay(280);check("A","");
receive(thread,activeRoom,"乙");await Task.Delay(300);
foreach(int width in new[]{868,1276}){
 w.Width=width;w.Height=width==1276?874:641;await Task.Delay(400);check("A","乙");
 await Tap(button("查看更多"),"expand");check("A","戊");
 await Tap(button("收起名单"),"collapse");check("A","乙");
 Console.WriteLine("PASS history roster "+width);
}
receive(thread,otherRoom,"串号");await Task.Delay(280);check("A","乙");
Console.WriteLine("PASS foreign receipt ignored");
var second=t.GetMethod("CreateChat",flags).Invoke(w,new[]{get("chatScope"),get("chatProject")});
type.GetField("SharedRoom").SetValue(second,otherRoom);
Action<object> select=x=>t.GetMethod("SelectChat",flags).Invoke(w,new[]{x});
select(second);seed("B");receive(second,otherRoom,"丙");await Task.Delay(300);check("B","丙");
receive(thread,activeRoom,"");await Task.Delay(300);check("B","丙");
Console.WriteLine("PASS background clear isolated");
select(thread);t.GetMethod("DrawMessages",flags).Invoke(w,null);await Task.Delay(350);check("A","");
receive(thread,activeRoom,"乙");await Task.Delay(300);check("A","乙");
receive(thread,activeRoom,"");await Task.Delay(300);check("A","");
Console.WriteLine("PASS foreground clear preserved messages and draft");
select(second);t.GetMethod("DrawMessages",flags).Invoke(w,null);await Task.Delay(350);check("B","丙");
Console.WriteLine("PASS B restored");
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
