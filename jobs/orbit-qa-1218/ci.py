import os,subprocess,zipfile,hashlib,json
from pathlib import Path
assert os.environ["RUNNER_ENVIRONMENT"]=="github-hosted"
url="repos/"+os.environ["GITHUB_REPOSITORY"]+"/actions/artifacts/18196973414/zip"
os.chdir(os.environ["RUNNER_TEMP"])
meta=json.loads(subprocess.check_output(['gh','api',url[:-4]]))
assert meta['workflow_run']['id']==52644916344 and meta['workflow_run']['head_sha']=='457f1bf2323c108d9edd5219b0d1c46b021136a6'
bundle=subprocess.check_output(["gh","api",url])
os.environ.pop("GH_TOKEN",None)
assert hashlib.sha256(bundle).hexdigest()=="1127b0bb3bcaf04ab47cf3cf7a0fca3e731713cfbf4a55ae9f902d2efd966997"
import io
with zipfile.ZipFile(io.BytesIO(bundle)) as z:
 msi=Path(z.extract("Xuanjun-Native-0.1.157-x64.msi"))
exe=Path(os.environ['LOCALAPPDATA'])/'XuanjunNativePreview/Xuanjun.exe'
assert not exe.exists()
with msi.open("rb") as f:assert msi.stat().st_size==647192576 and hashlib.file_digest(f,"sha256").hexdigest()=="cdbffeb5028f23b77fef6c942075faef764ace5acaeb924aac95efebb818030f"
def install(op):
 subprocess.run(["msiexec.exe",op,str(msi),"/qn","/norestart"],check=True)
install('/i')
import atexit
atexit.register(install,'/x')
assert exe.stat().st_size==3656192 and hashlib.sha256(exe.read_bytes()).hexdigest()=="ddd649898941883615ad91a637ff877f5e26a970d29685d06ca92c0b027dbb67"
print("PASS host identity")
subprocess.run(['powershell.exe','-NoProfile','-Command','Set-DisplayResolution -Width 1600 -Height 900 -Force'],check=True)
Path("Probe.cs").write_text(r'''using System;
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

 static string loop;
 static byte[] payload;
 static byte[] Build(DateTime stamp,string scope,int len){
   var issued=Enumerable.Range(0,len).Select(i=>i==0?11:i==22?6:i==23?4:i==29?9:0).ToArray();
   var completed=Enumerable.Range(0,len).Select(i=>i==0?2:i==22?1:i==23?3:i==28?4:i==29?7:0).ToArray();
   var counts=new{registered=80,running=10,completed=50,held=2,waiting=3,failed=9,closed=6};
   var data=new{schemaVersion=1,scope=scope,coverageVerified=false,timezone="UTC+08:00",generatedAt=stamp.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",System.Globalization.CultureInfo.InvariantCulture),counts=counts,issued=issued,completed=completed,delivery=(object)null};
   return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
 }
 public WebRequest Create(Uri u){
  return WebRequest.CreateDefault(new Uri(loop+(u.AbsolutePath.EndsWith("/issued/v1")?"series":"empty")));
 }
 static async Task Data(HttpListener listener){
  while(true){var c=await listener.GetContextAsync();
   var data=c.Request.Url.AbsolutePath=="/series"?payload:null;
   if(data==null){c.Response.StatusCode=404;data=new byte[0];}
   else Console.WriteLine("SYNTHETIC current series supplied");
   c.Response.ContentType="application/json";c.Response.ContentLength64=data.Length;c.Response.Close(data,false);
  }
 }
 static void Assert(bool cond,string name){if(!cond)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static IEnumerable<DependencyObject> Tree(DependencyObject root){
    yield return root;
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var d in Tree(VisualTreeHelper.GetChild(root,i)))yield return d;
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
      
 var now=new DateTime(2028,2,29,16,0,0,DateTimeKind.Utc);
 var bytes=Build(now,"issued-tickets",30);
 foreach(int ms in new[]{-1,0,59999,60000,60001}){
  OrbitIssued.Statistics result;
  bool accept=OrbitIssued.TryRead(bytes,now.AddMilliseconds(ms),out result);
  Assert(accept==(ms>=0&&ms<60000)&&accept==(result!=null),"age="+ms+"ms accept="+accept);
 }
 var stamp=DateTime.UtcNow.AddSeconds(-48);
 stamp=stamp.AddTicks(-(stamp.Ticks%TimeSpan.TicksPerSecond));
 payload=Build(stamp,"issued-tickets",30);
 w.Activate();go("任务调度中心");
 Func<Border[]> graphs=()=>Tree(w).OfType<Border>().Where(z=>z.ToolTip is string&&((string)z.ToolTip).Contains("UTC+8")&&((string)z.ToolTip).Contains("本发布方")).ToArray();
 for(int j=0;j<32&&graphs().Length<2;j++)await Task.Delay(260);
 var pair=graphs();
 Assert(typeof(OrbitIssued).Assembly.Location==w.GetType().Assembly.Location,"installed chart assembly");Console.WriteLine("VIEW "+get("currentView")+" charts="+pair.Length);
 Assert(pair.Length==2,"two issuer panels");
 var cutoff=stamp.AddSeconds(60);
 while(DateTime.UtcNow<cutoff.AddSeconds(-1)){
   if(graphs().Length!=2)throw new Exception("early removal");
   await Task.Delay(100);
 }
 while(DateTime.UtcNow<cutoff.AddSeconds(2.5)&&graphs().Length>0)await Task.Delay(60);
 Console.WriteLine("LAG_MS "+(DateTime.UtcNow-cutoff).TotalMilliseconds);
 Assert(DateTime.UtcNow>=cutoff,"reached expiry");
 Assert(pair.All(z=>z.IsLoaded&&z.ToolTip==null&&System.Windows.Automation.AutomationProperties.GetHelpText(z)==""&&!Tree(z).OfType<System.Windows.Shapes.Polyline>().Any()),"expiry clears mounted curves tooltip accessibility");
Environment.Exit(0);
}catch(Exception ex){Console.WriteLine(ex);Environment.Exit(2);}
}
[STAThread] static void Main(string[] args){
    Console.OutputEncoding=new UTF8Encoding(false);
    loop="http://127.0.0.1:38386/";
    var listener=new HttpListener();listener.Prefixes.Add(loop);listener.Start();
    Task.Run(()=>Data(listener));
    if(!WebRequest.RegisterPrefix("https://xuanjunai.xin/",new Views()))throw new Exception();
    var a=Assembly.LoadFrom(args[0]);AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>new AssemblyName(e.Name).Name==a.GetName().Name?a:null;var app=new Application();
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
subprocess.run([str(fx/"csc.exe"),"/nologo","/r:System.Web.Extensions.dll","/r:System.Xaml.dll","/r:"+str(exe)]+["/r:"+str(fx/"WPF"/(r+".dll")) for r in refs]+["Probe.cs"],check=True)
subprocess.run([str(Path.cwd()/"Probe.exe"),str(exe)],check=True,timeout=80)

atexit.unregister(install)
install('/x')
assert not exe.exists()
print("PASS removed")
