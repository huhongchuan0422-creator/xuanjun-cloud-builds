using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using System.Xml;
using System.Xml.Linq;

partial class Workspace {
 internal sealed class ActivityLayer : FrameworkElement {
  internal const string Url="https://xuanjunai.xin/api/public/task-center/activity/v1";
  internal class Frame {
   public DateTime Cut;
   public Dictionary<string,OrbitActivity.Point> Dots=new Dictionary<string,OrbitActivity.Point>();
   public Dictionary<string,string> States=new Dictionary<string,string>();
   public List<Tuple<DateTime,OrbitActivity.Point[]>> Tracks=new List<Tuple<DateTime,OrbitActivity.Point[]>>();
  }
  static string Str(XElement e){
   Valid((string)e.Attribute("type")=="string");return e.Value;
  }
  static DateTime Utc(XElement e){
   DateTime value;
   Valid(DateTime.TryParseExact(Str(e),new[]{"yyyy-MM-dd'T'HH:mm:ss'Z'","yyyy-MM-dd'T'HH:mm:ss.FFFFFF'Z'"},
    CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out value));
   Valid(!e.Value.Contains(".Z"));return value;
  }
  internal static Frame Parse(byte[] bytes){
   Valid(bytes.Length>0&&bytes.Length<=262144);
   XElement root;
   using(var rdr=JsonReaderWriterFactory.CreateJsonReader(bytes,new XmlDictionaryReaderQuotas()))root=XElement.Load(rdr);
   Keys(root,"schemaVersion","generatedAt","nodes","transfers");
   Valid(Metric(root.Element("schemaVersion"),true)==1);
   Frame f=new Frame{Cut=Utc(root.Element("generatedAt"))};
   var nodes=root.Element("nodes");var transfers=root.Element("transfers");
   Valid((string)nodes.Attribute("type")=="array"&&(string)transfers.Attribute("type")=="array");
   foreach(var n in nodes.Elements()){
    Keys(n,"id","state","issuedAt");
    string id=Str(n.Element("id")),state=Str(n.Element("state"));OrbitActivity.Point p;
    Valid(OrbitActivity.TryPoint(id,out p));
    Valid(f.Dots.Count<96&&!f.Dots.ContainsKey(id)&&Utc(n.Element("issuedAt"))<=f.Cut);
    Valid(state=="running"||state=="issued"||state=="held");
    f.Dots.Add(id,p);f.States.Add(id,state);
   }
   foreach(var e in transfers.Elements()){
    Keys(e,"from","to","at");var at=Utc(e.Element("at"));
    Valid(at<=f.Cut&&f.Tracks.Count<32);
    OrbitActivity.Point[] path;
    Valid(OrbitActivity.TryTrail(true,Str(e.Element("from")),Str(e.Element("to")),out path));
    f.Tracks.Add(Tuple.Create(at,path));
   }
   return f;
  }
  internal static Frame ReadFrame(){
   var r=(HttpWebRequest)WebRequest.Create(Url);
   r.AllowAutoRedirect=false;r.Timeout=8000;r.ReadWriteTimeout=8000;
   r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
   r.Accept="application/json";
   using(var res=(HttpWebResponse)r.GetResponse()){
    Valid(res.StatusCode==HttpStatusCode.OK&&res.ContentType.Split(';')[0].Trim()=="application/json"&&res.ContentLength<=262144);
    using(var input=res.GetResponseStream())using(var dest=new MemoryStream()){
     byte[] b=new byte[4096];int n;
     while((n=input.Read(b,0,b.Length))>0){Valid(dest.Length+n<=262144);dest.Write(b,0,n);}
     return Parse(dest.ToArray());
    }
   }
  }
  readonly OrthographicCamera camera;
  readonly Transform3D rotation;
  readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
  readonly DispatcherTimer displayTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  Frame frame; DateTime cut;int generation;bool busy;
  static readonly Brush issued=new SolidColorBrush(Color.FromRgb(91,230,255)),running=new SolidColorBrush(Color.FromRgb(121,241,180)),held=new SolidColorBrush(Color.FromRgb(255,215,119));
  static readonly Pen line=new Pen(issued,1.4){DashStyle=DashStyles.Dash},ring=new Pen(held,2);
  internal ActivityLayer(OrthographicCamera c,AxisAngleRotation3D longitude,AxisAngleRotation3D latitude){
   camera=c;
   var transforms=new Transform3DGroup();
   transforms.Children.Add(new RotateTransform3D(longitude));
   transforms.Children.Add(new RotateTransform3D(latitude));
   rotation=transforms;IsHitTestVisible=false;ClipToBounds=true;
   timer.Tick+=(s,e)=>Refresh();
   displayTimer.Tick+=(s,e)=>RefreshDisplay(DateTime.UtcNow);
   Loaded+=(s,e)=>{timer.Start();displayTimer.Start();Refresh();};
   Unloaded+=(s,e)=>{timer.Stop();displayTimer.Stop();generation++;frame=null;busy=false;InvalidateVisual();};
  }
  internal void RefreshDisplay(DateTime now){
   if(frame==null)return;
   if(now>=frame.Cut.AddMinutes(2))frame=null;
   InvalidateVisual();
  }
  internal bool Accept(Frame next,DateTime now){
   if(next.Cut<cut||next.Cut>now.AddMinutes(1)||next.Cut<=now.AddMinutes(-2))return false;
   frame=next;cut=next.Cut;InvalidateVisual();return true;
  }
  async void Refresh(){
   if(busy||!IsVisible)return;
   int epoch=generation;busy=true;
   try{var next=await Task.Run(()=>ReadFrame());if(epoch==generation)Accept(next,DateTime.UtcNow);}
   catch(Exception){if(epoch==generation){frame=null;InvalidateVisual();}}
   finally{if(epoch==generation)busy=false;}
  }
  internal Point? Project(OrbitActivity.Point p){
   var v=rotation.Transform(new Point3D(p.X,p.Y,p.Z));
   if(v.Z<0||ActualWidth<=0||camera.Width<=0)return null;
   double scale=ActualWidth/camera.Width;
   return new Point(ActualWidth*.5+scale*v.X,ActualHeight*.5-scale*v.Y);
  }
  protected override void OnRender(DrawingContext dc){
   RenderFrame(dc,frame,DateTime.UtcNow);
  }
  internal void RenderFrame(DrawingContext dc,Frame f,DateTime now){
   if(f==null||now>=f.Cut.AddMinutes(2))return;
   foreach(var edge in f.Tracks){
    if(now>=edge.Item1.AddSeconds(60))continue;
    Point? prev=null;
    foreach(var p in edge.Item2){
     var xy=Project(p);if(prev.HasValue&&xy.HasValue)dc.DrawLine(line,prev.Value,xy.Value);
     prev=xy;
    }
   }
   foreach(var pair in f.Dots){
    var pt=Project(pair.Value);if(!pt.HasValue)continue;
    string state=f.States[pair.Key];
    if(state=="held"){dc.DrawEllipse(null,ring,pt.Value,4,4);continue;}
    var color=state=="running"?running:issued;
    double radius=state=="running"?7+Math.Sin(now.TimeOfDay.TotalSeconds*3):6;
    dc.PushOpacity(.28);dc.DrawEllipse(color,null,pt.Value,radius,radius);dc.Pop();
    dc.DrawEllipse(color,null,pt.Value,3.5,3.5);
   }
  }
 }
}
