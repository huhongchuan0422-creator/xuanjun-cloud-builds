import datetime as dt, json, os, subprocess, sys, shutil
from pathlib import Path
src=Path("work/acp-integration/family/shared-modules/xj3/windows")
work,out,stage=[Path(os.environ["XJ_"+k]) for k in ("WORK","OUT","EXTRACT")]
if sys.argv[1]=="build":
    s=(src/"Orbit.cs").read_text("utf-8-sig")
    assert "applySeries(series);" in s and "applySeries(null);" in s
    harness=s[:s.index(" StackPanel personalTasks;")]+r"""
 [STAThread] public static void Main(){
  OrbitIssued.Statistics x;
  var raw=File.ReadAllBytes("fixture.json");
  if(!OrbitIssued.TryRead(raw,DateTime.UtcNow,out x)||x.DailyIssued.Length!=30||x.Completed7!=7||x.Completed30!=30)throw new Exception("series");
  var stamp=x.GeneratedAtUtc;
  foreach(int ms in new[]{-1,0,59000,59999,60000,119999}){
   OrbitIssued.Statistics check;
   if(OrbitIssued.TryRead(raw,stamp.AddMilliseconds(ms),out check)!=(ms>=0&&ms<60000))throw new Exception("expiry "+ms);
  }
  foreach(var locale in new[]{"zh-cn","zh-hant","en"})foreach(bool cumulative in new[]{true,false}){
   var blank=new TextBlock();var panel=new Border{Child=blank};
   ShowOrbitSeries(panel,x,cumulative,locale,blank);
   var detail=(string)panel.ToolTip;
   if(detail.Split('\n').Length!=31||!detail.EndsWith(cumulative?" 95":" 1"))throw new Exception(detail);
   foreach(int width in new[]{155,276,720}){
    panel.Measure(new Size(width,48));panel.Arrange(new Rect(0,0,width,48));panel.UpdateLayout();
    var content=(DockPanel)panel.Child;var view=(Viewbox)content.Children[1];var chart=(Canvas)view.Child;
    if(chart.Children.Count!=(cumulative?1:2)||view.ActualHeight<1)throw new Exception("layout");
    foreach(System.Windows.Shapes.Polyline l in chart.Children)
     if(l.Points.Count!=30||l.Points.Any(v=>v.Y<0||v.Y>64||double.IsNaN(v.Y)))throw new Exception("axis");
   }
   ShowOrbitSeries(panel,null,cumulative,locale,blank);
   if(panel.Child!=blank||panel.ToolTip!=null)throw new Exception("clear");
  }
  x.DailyCompleted=new long[30];x.DailyIssued=new long[30];x.Completed=x.Completed30=0;
  var b=new Border();var empty=new TextBlock();
  ShowOrbitSeries(b,x,false,"en",empty);
  var line=(System.Windows.Shapes.Polyline)((Canvas)((Viewbox)((DockPanel)b.Child).Children[1]).Child).Children[0];
  if(line.Points.Any(pt=>pt.Y!=32))throw new Exception("zero");
  x.GeneratedAtUtc=DateTime.UtcNow.AddSeconds(-60);
  ShowOrbitSeries(b,x,true,"en",empty);
  if(b.Child!=empty||b.ToolTip!=null)throw new Exception("expired");
  Console.WriteLine("WPF_ISSUED_OK");
 }
}
"""
    p=work/"Check.cs"
    p.write_text(harness,"utf-8-sig")
    fw=Path(os.environ['WINDIR'])/"Microsoft.NET/Framework64/v4.0.30319"
    libs=['WindowsBase','PresentationFramework','PresentationCore']
    subprocess.run([fw/'csc.exe','/nologo','/target:exe','/out:'+str(work/'check.exe'),'/r:System.Runtime.Serialization.dll','/r:System.Xaml.dll','/r:System.Xml.Linq.dll']+['/r:'+str(fw/'WPF'/(a+'.dll')) for a in libs]+[p,src/'OrbitIssued.cs'],check=True)
elif sys.argv[1]=='unpack':
    shutil.copyfile(work/'check.exe',stage/'check.exe')
else:
    data=dict(schemaVersion=1,scope='issued-tickets',coverageVerified=False,timezone='UTC+08:00',generatedAt=dt.datetime.now(dt.timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ'),counts=dict(registered=100,completed=95,failed=1,closed=1,running=1,held=1,waiting=1),issued=[2]*30,completed=[1]*30,delivery=None)
    (stage/'fixture.json').write_text(json.dumps(data),'utf8')
    result=subprocess.check_output([stage/'check.exe'],cwd=stage,timeout=35)
    assert b'WPF_ISSUED_OK' in result
    (out/'result.txt').write_bytes(result)
