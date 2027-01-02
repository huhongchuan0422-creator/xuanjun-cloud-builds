using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using System.Xml;
using System.Xml.Linq;

partial class Workspace{
 const string OrbitUrl="https://xuanjunai.xin/api/public/task-center/overview/v1";
 static readonly string[] CountNames={"projects","registered","slices","completed","healthyCompleted","blockedOpen","workbenchResolved"};
 static readonly string[] TimingNames={"claim","delivery","consultation"};
 static void Valid(bool ok){if(!ok)throw new InvalidDataException("overview");}
 static void Keys(XElement x,params string[] names){
  Valid(x!=null&&(string)x.Attribute("type")=="object"&&x.Elements().Count()==names.Length&&names.All(k=>x.Element(k)!=null));
 }
 static decimal? Metric(XElement item,bool integer){
  if((string)item.Attribute("type")=="null")return null;
  decimal n;
  Valid((string)item.Attribute("type")=="number");
  Valid(decimal.TryParse(item.Value,integer?NumberStyles.None:NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&n>=0&&n<=9007199254740991m);
  return n;
 }
 static string[] OrbitValues(byte[] raw,string pending){
  Valid(raw.Length>0&&raw.Length<=16384);
  XElement root;
  using(var reader=JsonReaderWriterFactory.CreateJsonReader(raw,new XmlDictionaryReaderQuotas())){
   root=XElement.Load(reader);
  }
  Keys(root,"schemaVersion","scope","coverageVerified","generatedAt","counts","latency");
  Valid(Metric(root.Element("schemaVersion"),true)==1&&root.Element("scope").Value=="full-task-center"&&
    (string)root.Element("coverageVerified").Attribute("type")=="boolean"&&root.Element("coverageVerified").Value=="true");
  DateTime time;
  Valid(DateTime.TryParseExact(root.Element("generatedAt").Value,new[]{"yyyy-MM-dd'T'HH:mm:ss'Z'","yyyy-MM-dd'T'HH:mm:ss.FFFFFF'Z'"},
   CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time));
  var values=Enumerable.Repeat(pending,11).ToArray();
  values[0]=time.ToString("yyyy-MM-dd HH:mm:ss 'UTC'",CultureInfo.InvariantCulture);
  var counts=root.Element("counts");Keys(counts,CountNames);
  var timing=root.Element("latency");Keys(timing,TimingNames);
  for(int i=0;i<7;i++){
   var count=Metric(counts.Element(CountNames[i]),true);
   if(count.HasValue)values[i+1]=count.Value.ToString("N0");
  }
  for(int i=0;i<3;i++){
   var t=timing.Element(TimingNames[i]);Keys(t,"n","medianSeconds","p90Seconds");
   var n=Metric(t.Element("n"),true);
   var median=Metric(t.Element("medianSeconds"),false);
   var high=Metric(t.Element("p90Seconds"),false);
   Valid(n>0||(!median.HasValue&&!high.HasValue));
   if(median.HasValue&&high.HasValue){
    Valid(high>=median);
    values[i+8]="P50 "+median+"s · P90 "+high+"s · n="+n;
   }
  }
  return values;
 }
 static byte[] OrbitBytes(string url,int limit){
  var r=(HttpWebRequest)WebRequest.Create(url);
  r.AllowAutoRedirect=false;r.Timeout=8000;r.ReadWriteTimeout=8000;
  r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
  r.Accept="application/json";
  using(var response=(HttpWebResponse)r.GetResponse()){
   Valid(response.StatusCode==HttpStatusCode.OK&&response.ContentType.Split(';')[0].Trim()=="application/json"&&response.ContentLength<=limit);
   using(var input=response.GetResponseStream())using(var data=new MemoryStream()){
    var b=new byte[2048];int n;
    while((n=input.Read(b,0,b.Length))>0){Valid(data.Length+n<=limit);data.Write(b,0,n);}
    return data.ToArray();
   }
  }
 }
 static string[] ReadOrbit(string pending,string locale,out DateTime expires,out OrbitIssued.Statistics series,
                           out OrbitIssued.Statistics issuerOverview){
  series=null;
  issuerOverview=null;
  string[] overview=null;
  expires=DateTime.MinValue;
  try{
   var full=OrbitValues(OrbitBytes(OrbitUrl,16384),pending);
   DateTime at=DateTime.ParseExact(full[0],"yyyy-MM-dd HH:mm:ss 'UTC'",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal);
   if(at<=DateTime.UtcNow.AddMinutes(1)&&at>DateTime.UtcNow.AddMinutes(-2)){
    expires=at.AddMinutes(2);overview=full;
   }
  }catch(WebException ex){if(ex.Response!=null)ex.Response.Dispose();}
  catch(InvalidDataException){}catch(XmlException){}
  OrbitIssued.Statistics x;
  try{
   if(!OrbitIssued.TryRead(OrbitBytes("https://xuanjunai.xin/api/public/task-center/issued/v1",32768),DateTime.UtcNow,out x))return overview;
  }catch(WebException ex){if(ex.Response!=null)ex.Response.Dispose();return overview;}
  catch(InvalidDataException){return overview;}
  series=x;
  if(overview!=null)return overview;
  issuerOverview=x;
  expires=x.GeneratedAtUtc.AddSeconds(60);
  bool zh=locale.StartsWith("zh");
  var values=Enumerable.Repeat(pending,11).ToArray();
  values[0]=(zh?"部分统计 · 当前发布方已签发任务 · ":"Partial · Current issuer · ")+x.GeneratedAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'",CultureInfo.InvariantCulture);
  values[0]+=String.Format(zh?" · 已关闭 {0}":" · Closed {0}",x.Closed);
  values[0]+=String.Format(zh?"\n执行中 {0} · 待领 {1} · 挂起 {2} · 失败 {3} · 今日签发 {4} · 今日完成 {5} · 昨日完成 {6}":"\nRunning {0} · Waiting {1} · Held {2} · Failed {3} · Issued today {4} · Completed today {5} · Yesterday {6}",x.Running,x.Waiting,x.Held,x.Failed,x.Issued1,x.CompletedToday,x.CompletedYesterday);
  values[0]+=String.Format(zh?"\n北京时间 · 7天签发/完成 {0}/{1} · 30天签发/完成 {2}/{3}":"\nUTC+8 · Issued/completed 7d {0}/{1} · 30d {2}/{3}",x.Issued7,x.Completed7,x.Issued30,x.Completed30);
  values[2]=x.Registered.ToString("N0");
  values[4]=x.Completed.ToString("N0");
  if(x.WorkbenchResolved.HasValue)values[7]=x.WorkbenchResolved.Value.ToString("N0");
  if(x.ClaimN.HasValue)values[8]="P50 "+x.ClaimMedianSeconds+"s · P90 "+x.ClaimP90Seconds+"s · n="+x.ClaimN;
  if(x.DeliveryN.HasValue)values[9]="P50 "+x.MedianSeconds+"s · P90 "+x.P90Seconds+"s · n="+x.DeliveryN;
  if(x.ConsultationN.HasValue)values[10]="P50 "+x.ConsultationMedianSeconds+"s · P90 "+x.ConsultationP90Seconds+"s · n="+x.ConsultationN;
  return values;
 }
 static void ShowOrbitSeries(Border panel,OrbitIssued.Statistics stats,bool cumulative,string locale,UIElement empty){
  if(panel==null)return;
  panel.Child=empty;
  panel.ToolTip=null;
  System.Windows.Automation.AutomationProperties.SetHelpText(panel,"");
  if(stats==null||stats.GeneratedAtUtc.AddSeconds(60)<=DateTime.UtcNow)return;
  bool zh=locale.StartsWith("zh");
  bool trad=locale=="zh-hant";
  string scope=zh?(trad?"本發布方":"本发布方"):"Issuer";
  string done=zh?"完成":"Done";
  string issued=zh?(trad?"簽發":"签发"):"Issued";
  var values=stats.DailyCompleted.Select(n=>(double)n).ToArray();
  if(cumulative){
   long total=stats.Completed-stats.Completed30;
   for(int i=0;i<30;i++){total+=stats.DailyCompleted[i];values[i]=total;}
  }
  string line=cumulative?
   String.Format("{0} · {1} {2:N0}   7d +{3:N0}   30d +{4:N0}",scope,done,stats.Completed,stats.Completed7,stats.Completed30):
   String.Format("{0} · 30d   {1} {2:N0}    {3} {4:N0}",scope,issued,stats.Issued30,done,stats.Completed30);
  var graph=new DockPanel{Margin=new Thickness(6,2,6,2)};
  var title=new TextBlock{Text=line,FontSize=11,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center};
  var header=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=title,MaxHeight=16};
  DockPanel.SetDock(header,Dock.Top);graph.Children.Add(header);
  var canvas=new Canvas{Width=290,Height=64};
  double high=cumulative?values.Max():Math.Max(values.Max(),stats.DailyIssued.Max());
  double low=cumulative?values.Min():0;
  Action<double[],Color> plot=(rows,tone)=>{
   var curve=new System.Windows.Shapes.Polyline{Stroke=new SolidColorBrush(tone),StrokeThickness=2.5,StrokeLineJoin=PenLineJoin.Round};
   for(int i=0;i<30;i++)curve.Points.Add(new Point(2+286.0*i/29,high==low?32:61-58*(rows[i]-low)/(high-low)));
   canvas.Children.Add(curve);
  };
  if(!cumulative)plot(stats.DailyIssued.Select(n=>(double)n).ToArray(),Color.FromRgb(98,185,255));
  plot(values,Color.FromRgb(87,230,209));
  graph.Children.Add(new Viewbox{Child=canvas,Stretch=Stretch.Fill});
  string detail=line+" · UTC+8\n"+String.Join("\n",Enumerable.Range(0,30).Select(i=>
   stats.BeijingDate.AddDays(i-29).ToString("MM-dd")+"  "+(cumulative?(zh?(trad?"累計":"累计"):"Total")+ " "+values[i].ToString("N0"):
   issued+" "+stats.DailyIssued[i]+"   "+done+" "+stats.DailyCompleted[i])));
  panel.ToolTip=detail;panel.Child=graph;
  System.Windows.Automation.AutomationProperties.SetHelpText(panel,detail);
 }
 StackPanel personalTasks;
 long dispatchExpiry;
 sealed class TaskDisclosure { public bool Expanded; }
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,TaskDisclosure> taskDisclosures=
  new System.Runtime.CompilerServices.ConditionalWeakTable<object,TaskDisclosure>();
 Expander TaskDetails(object item,object header,UIElement content,bool initiallyExpanded){
  // Key by the actual response item so a new snapshot never inherits an old row's choice.
  var state=taskDisclosures.GetValue(item,key=>new TaskDisclosure{Expanded=initiallyExpanded});
  var details=new Expander{Header=header,Content=content,IsExpanded=state.Expanded};
  details.Expanded+=(s,e)=>{if(e.OriginalSource==details)state.Expanded=true;};
  details.Collapsed+=(s,e)=>{if(e.OriginalSource==details)state.Expanded=false;};
  return details;
 }
 void DispatchTabs(bool mine){
  ShowDispatchTabs(mine,false);
 }
 int? dispatchReadGeneration;
 void BeginPersonalTaskRead(int generation){
  dispatchReadGeneration=generation;
  if(dispatchExpiry<=Now())DrawTasks();
 }
 void EndPersonalTaskRead(int generation){
  if(dispatchReadGeneration==generation)dispatchReadGeneration=null;
 }
 void SuspendPersonalTasks(){
  if(personalTasks==null)return;
  personalTasks.Children.Clear();personalTasks.ToolTip=null;dispatchExpiry=0;
  if(session!=null)personalTasks.Children.Add(Text("切回此窗口后刷新任务。"));
 }
 void ShowDispatchTabs(bool mine,bool restoreFocus){
  if(mine)SetSurface("#f3f7fd");
  while(panel.Children.Count>1)panel.Children.RemoveAt(1);
  personalTasks=null;dispatchExpiry=0;
  var tabs=new WrapPanel();
  Action<bool> selectTab=next=>{
   if(next==mine||!panel.Children.Contains(tabs))return;
   ShowDispatchTabs(next,tabs.IsKeyboardFocusWithin);
  };
  var all=Btn("全平台总览",()=>selectTab(false));all.Padding=new Thickness(11,5,11,5);
  var tasks=Btn("我的任务",()=>selectTab(true));tasks.Padding=new Thickness(11,5,11,5);tasks.Name="MyTasks";
  var selected=mine?tasks:all;
  selected.Background=Ink("#0759c7");selected.Foreground=Ink("#ffffff");
  System.Windows.Automation.AutomationProperties.SetItemStatus(selected,"当前页");
  tabs.Children.Add(all);tabs.Children.Add(tasks);panel.Children.Add(tabs);
  if(restoreFocus)Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
   if(selected.IsLoaded&&panel.Children.Contains(tabs))selected.Focus();
  }));
  scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
  tabs.Margin=new Thickness(-4,-1,4,mine?0:17);
  if(!mine){
   var refreshOverview=Btn("刷新总览",()=>{});
   refreshOverview.Name="RefreshOrbitOverview";
   tabs.Children.Add(refreshOverview);
   Globe(refreshOverview:refreshOverview);
   return;
  }
  if(session!=null){
   var owner=session;
   Button refresh=null;
   refresh=Btn("刷新任务",async()=>{
    if(owner!=session||!panel.Children.Contains(tabs)||!refresh.IsEnabled)return;
    refresh.IsEnabled=false;refresh.Content="正在刷新…";
    try{await RefreshAccount();}
    finally{refresh.IsEnabled=true;refresh.Content="刷新任务";}
   });
   refresh.Name="RefreshPersonalTasks";
   refresh.Padding=new Thickness(11,5,11,5);
   tabs.Children.Add(refresh);
   var menu=new ContextMenu();var retry=new MenuItem{Header="刷新任务"};
   retry.Click+=(o,e)=>refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   menu.Items.Add(retry);tasks.ContextMenu=menu;tasks.ToolTip="右键刷新任务";
  }
  personalTasks=new StackPanel{Margin=new Thickness(-4,36,9,0)};
  panel.Children.Add(personalTasks);DrawTasks();
 }
 static string TaskState(string state){
  switch(state){
   case "READY":return "待领取";case "STARTED":case "RUNNING":return "执行中";case "BLOCKED":return "受阻";
   case "PAUSED":return "已暂停";case "IDLE":return "空闲";case "STOPPED":return "已停工";
   case "OFFLINE":return "离线";case "SUCCESS":return "已完成";case "FAILED":return "失败";
   case "CANCELED":return "已取消";case "WAITING":return "等待中";default:return "状态未知";
  }
 }
 void DrawTasks(){
  if(personalTasks==null||currentView!="任务调度中心"||active!=null)return;
  personalTasks.Children.Clear();personalTasks.ToolTip=null;dispatchExpiry=0;
  if(session==null){personalTasks.Children.Add(Btn("登录查看我的任务",()=>ShowView("工作台")));return;}
  if(!IsActive){SuspendPersonalTasks();return;}
  if(dispatchReadGeneration==accountGeneration){
   personalTasks.Children.Add(Text("正在读取本人的调度记录…"));return;
  }
  var data=session.Applications==null?null:session.Applications.dispatch;
  if(data==null||data.isExample||data.expires<=Now()||data.tasks==null||data.agents==null){
   personalTasks.Children.Add(Text("暂未取得本人的调度记录，请刷新任务。"));return;
  }
  dispatchExpiry=data.expires;
  personalTasks.ToolTip="更新于 "+Beijing(data.asOf);
  if(data.tasks.Length==0){
   if(data.issuedOnly)personalTasks.Children.Add(Text("暂无可显示的任务，承接记录暂未取得。"));
   else{
    personalTasks.Children.Add(Text("当前没有任务记录。"));
    personalTasks.Children.Add(Primary("找任务",()=>{
     ResetMarket(); findTasks=true; ShowView("任务协作");
    }));
   }
  }
  else if(data.issuedOnly){
   personalTasks.Children.Add(Text("承接记录暂未取得，当前仅显示我发出的任务。"));
  }
  foreach(var group in data.tasks.GroupBy(x=>x.side=="issued").OrderByDescending(x=>x.Key)){
   var section=SizedText(group.Key?"我发出的":"我承接的",14,true);section.Margin=new Thickness(6,7,4,2);personalTasks.Children.Add(section);
   foreach(var job in group.OrderBy(x=>x.state=="RUNNING"||x.state=="STARTED"?0:1)){
   bool running=job.state=="RUNNING"||job.state=="STARTED";
   var card=Card("",job.zone+" · "+job.counterparty,personalTasks);
   Accent(card,job.state=="BLOCKED"||job.state=="FAILED"?"#a32c30":job.state=="SUCCESS"?"#06694c":"#0759c7");
   var content=(StackPanel)card.Child;
   content.Margin=new Thickness(0,0,0,6);
   content.Children.RemoveAt(0);((TextBlock)content.Children[0]).Margin=new Thickness(4,2,4,4);card.Child=null;
   var cap=new StackPanel{Orientation=Orientation.Horizontal};
   cap.Children.Add(Text(job.title,13,true));var state=SizedText(TaskState(job.state),12,false);state.Foreground=Ink(running?"#0759c7":"#476589");cap.Children.Add(state);
   card.Child=TaskDetails(job,cap,content,running);
   card.CornerRadius=new CornerRadius(7);
   FrameTask(card);
   if(job.blocks!=null&&job.blocks.Length>0){
    int completed=job.blocks.Count(step=>step.state=="SUCCESS");
    card.ToolTip="已完成 "+completed+" / "+job.blocks.Length+" 个步骤 · "+(100.0*completed/job.blocks.Length).ToString("0")+"%";
   }

   if(job.usage!=null&&job.state=="SUCCESS"&&job.side=="issued")
    content.Children.Add(Text("模型调用 "+job.usage.calls+" 次 · 输入 "+job.usage.input_tokens+" · 输出 "+job.usage.output_tokens+" Token",14));
   if(job.blocks==null||job.blocks.Length==0)content.Children.Add(Text("暂未收到拆分记录",13));
   else{
    var steps=new StackPanel{Margin=new Thickness(30,0,0,3)};
    foreach(var step in job.blocks){
     var stage=Text("•  "+step.title+" · "+TaskState(step.state),14);
     stage.Margin=new Thickness(0,1,16,1);
     steps.Children.Add(stage);
    }
    content.Children.Add(steps);
   }
  }
  }
  if(data.agents.Length>0){
   var agentsHeading=SizedText("我的 AI",14,true);
   var gap=agentsHeading.Margin;
   agentsHeading.Margin=new Thickness(gap.Left,gap.Top+3,gap.Right,gap.Bottom);
   personalTasks.Children.Add(agentsHeading);
  }
  foreach(var agent in data.agents){
   var detail=Text(agent.observed.HasValue?Beijing(agent.observed.Value):"暂无状态回报");
   var card=new Border{Background=Ink("#ffffff"),Padding=new Thickness(6,4,6,4),Margin=new Thickness(5,6,5,6),CornerRadius=new CornerRadius(8),
    Child=TaskDetails(agent,Text(agent.name+"    "+TaskState(agent.state),13,true),detail,false)};
   Accent(card,"#0759c7");FrameTask(card);personalTasks.Children.Add(card);
  }
 }
 static void FrameTask(Border card){
  var disclosure=card.Child;card.Child=null;
  card.Padding=new Thickness(0);
  card.Child=new Border{Padding=new Thickness(5,3,5,4),BorderThickness=new Thickness(0,1,1,1),
   BorderBrush=Ink("#d9e7fc"),CornerRadius=new CornerRadius(0,7,7,0),Child=disclosure};
 }
 sealed class GlobeAnnotations:FrameworkElement{
  readonly Viewport3D view;
  readonly Transform3D transform;
  readonly OrthographicCamera camera;
  static readonly Brush[] trailColors={Ink("#5be6ff"),Ink("#79f1b4"),Ink("#ffd777"),Ink("#dbabff")};
  readonly bool landing;
  public double phase=4.2;
  public GlobeAnnotations(Viewport3D globe,bool workspace){
   landing=workspace;
   view=globe;camera=(OrthographicCamera)globe.Camera;
   var model=(Model3DGroup)((ModelVisual3D)globe.Children[0]).Content;
   transform=model.Children.OfType<GeometryModel3D>().Single().Transform;
   IsHitTestVisible=false;ClipToBounds=true;
   transform.Changed+=(s,e)=>InvalidateVisual();camera.Changed+=(s,e)=>InvalidateVisual();
  }
  static Vector3D Location(double longitude,double latitude){
   double a=longitude*Math.PI/180,b=latitude*Math.PI/180;
   return new Vector3D(Math.Sin(a)*Math.Cos(b),Math.Sin(b),Math.Cos(a)*Math.Cos(b));
  }
  static readonly Vector3D BeijingPoint=Location(116.4,39.9),London=Location(-.13,51.51),Washington=Location(-77.04,38.9);
#if XJ_ORBIT_FIXTURE
  // Only isolated design comparisons may render the frozen sample itinerary.
  static readonly Vector3D[][] routes={
   new[]{BeijingPoint,London,Washington},
   new[]{Location(121.47,31.23),Location(103.82,1.35)},
   new[]{Location(139.69,35.68),Location(151.21,-33.87)},
   new[]{Location(151.21,-33.87),Location(174.76,-36.85)},
   new[]{Location(77.21,28.61),Location(55.27,25.2)},
   new[]{Location(100.50,13.75),Location(139.69,35.68)},
   new[]{Location(106.85,-6.21),Location(31.24,30.04)},
   new[]{Location(13.40,52.52),Location(12.50,41.90)},
   new[]{Location(12.50,41.90),Location(-3.70,40.42)},
   new[]{Location(-3.70,40.42),Location(3.38,6.52)},
   new[]{Location(31.24,30.04),Location(36.82,-1.29)},
   new[]{Location(3.38,6.52),Location(18.42,-33.92)},
   new[]{Location(36.82,-1.29),Location(77.21,28.61)},
   new[]{Location(18.42,-33.92),Location(55.27,25.2)},
   new[]{Location(-79.38,43.65),Location(-74.01,40.71)},
   new[]{Location(-99.13,19.43),Location(-77.04,38.9)},
   new[]{Location(-77.04,-12.05),Location(-46.63,-23.55)},
   new[]{Location(-46.63,-23.55),Location(-70.67,-33.45)},
   new[]{Location(-70.67,-33.45),Location(-77.04,-12.05)},
   new[]{Location(-123.12,49.28),Location(-79.38,43.65)}
  };
  static void DrawFlights(DrawingContext dc,Func<Vector3D,Point?> project,double seconds){
   for(int i=0;i<routes.Length;i++){
    var path=routes[i];
    double leg=i==0?2.6:1.15+Vector3D.AngleBetween(path[0],path[1])*Math.PI/180*1.3+i*.049;
    int segment=(int)(seconds/leg);
    if(segment>=path.Length-1)continue;
    double fraction=seconds/leg-segment;
    for(int j=25;j>=0;j--){
     double t=fraction-j*.008;
     if(t<0)continue;
     var p=(1-t)*path[segment]+t*path[segment+1];p.Normalize();
     var at=project(p);if(!at.HasValue)continue;
     double strength=1-j/26.0;
     dc.PushOpacity(strength*.64);double radius=1.1+strength*1.35;
     dc.DrawEllipse(trailColors[i%4],null,at.Value,radius,radius);dc.Pop();
     if(j==0)dc.DrawEllipse(Ink("#fff5d2"),null,at.Value,1.6,1.6);
    }
   }
  }
#endif
  protected override void OnRender(DrawingContext dc){
   double w=view.ActualWidth,h=view.ActualHeight,d=camera.Position.Z;
   if(w<=0||h<=0||d<=1)return;
   var centre=new Point(w/2,h/2);
   var sky=new Random(42);
   var stars=new[]{Ink("#5957a9ff"),Ink("#9476d4ff"),Ink("#393478cb")};
   for(int i=0;i<246;i++){
    double x=sky.NextDouble()*w,y=sky.NextDouble()*h,r=.4+sky.NextDouble()*.55;
    if((x-centre.X)*(x-centre.X)+(y-centre.Y)*(y-centre.Y)>w*w/(camera.Width*camera.Width))
     dc.DrawEllipse(stars[i%stars.Length],null,new Point(x,y),r,r);
   }
   double radius=w/camera.Width;
   var tint=new LinearGradientBrush();tint.StartPoint=new Point(0,0);tint.EndPoint=new Point(0,1);
   tint.GradientStops.Add(new GradientStop(Color.FromArgb(85,119,221,255),0));
   tint.GradientStops.Add(new GradientStop(Color.FromArgb(0,7,84,244),.25));
   tint.GradientStops.Add(new GradientStop(Color.FromArgb(0,3,10,34),.75));
   tint.GradientStops.Add(new GradientStop(Color.FromArgb(170,0,6,39),1));
   dc.DrawEllipse(tint,null,centre,radius,radius);
   var rim=new RadialGradientBrush();
   rim.GradientStops.Add(new GradientStop(Color.FromArgb(0,12,87,236),.72));
   rim.GradientStops.Add(new GradientStop(Color.FromArgb(115,39,152,255),.807));
   rim.GradientStops.Add(new GradientStop(Color.FromArgb(39,17,105,238),.885));
   rim.GradientStops.Add(new GradientStop(Color.FromArgb(0,6,38,93),1));
   dc.DrawEllipse(rim,null,centre,radius*1.24,radius*1.24);
   dc.DrawEllipse(null,new Pen(Ink("#8edaff"),1.4),centre,radius,radius);
   Func<Vector3D,Point?> project=location=>{
    var p=transform.Transform(location);
    if(p.Z<0)return null;
    return new Point(centre.X+p.X*radius,centre.Y-p.Y*radius);
   };
   var occupied=new System.Collections.Generic.List<Rect>();
   Action<Point,string,bool> mark=(pt,label,node)=>{
    var text=new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(NativeTypeface,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),
     node?12:11.5,Ink(node?"#eeffff":"#edf7ff"),VisualTreeHelper.GetDpi(this).PixelsPerDip);
    var box=new Rect(pt.X-text.Width/2,pt.Y-(node?20:8),text.Width+4,text.Height);
    for(int i=0;i<4&&occupied.Any(x=>x.IntersectsWith(box));i++)box.Y+=text.Height+1;
    if(box.Top<0||box.Bottom>h-4||box.Left<0||box.Right>w||occupied.Any(x=>x.IntersectsWith(box)))return;
    occupied.Add(box);
    var origin=new Point(box.X+2,box.Y);
    if(node)dc.DrawRoundedRectangle(Ink("#99091e34"),null,box,3,3);
    else dc.DrawGeometry(null,new Pen(Ink("#0a1d32"),2.8){LineJoin=PenLineJoin.Round},text.BuildGeometry(origin));
    dc.DrawText(text,origin);
   };
#if XJ_ORBIT_FIXTURE
   // The approved snapshot explicitly identifies the itinerary as an example.
   var nodes=new[]{BeijingPoint,London,Washington};
   var labels=new[]{"北京","伦敦","华盛顿"};
   double progress=Math.Min(nodes.Length-1,phase/2.6);
   DrawFlights(dc,project,phase);
   int waypoint=(int)(phase/2.6);
   if(waypoint<nodes.Length&&phase%2.6<.62){
    var pt=project(nodes[waypoint]);
    if(pt.HasValue){dc.DrawEllipse(Ink("#dbf7ff"),null,pt.Value,3.8,3.8);mark(pt.Value,labels[waypoint],true);}
   }
#else
   const double progress=0;
#endif
   Action<double,double,string> place=(lon,lat,name)=>{var point=Location(lon,lat);if(transform.Transform(point).Z<.18)return;var pt=project(point);if(pt.HasValue)mark(pt.Value,name,false);};
   place(85,45,"亚洲");place(20,52,"欧洲");place(18,9,"非洲");place(-101,44,"北美洲");place(-60,-14,"南美洲");place(139,-26,"大洋洲");
   if(d>=3.05){
    if(landing){
     Action<double,double,string> city=(longitude,latitude,caption)=>{
      var pt=project(Location(longitude,latitude));if(!pt.HasValue)return;
      dc.DrawEllipse(Ink("#cef7ff"),null,pt.Value,3.6,3.6);mark(pt.Value,caption,true);
     };
     if(progress<1)city(-.13,51.51,"伦敦");if(progress<2)city(-77.04,38.9,"华盛顿");
     city(139.69,35.68,"东京");city(3.38,6.52,"拉各斯");city(36.82,-1.29,"内罗毕");city(18.42,-33.92,"开普敦");city(-46.63,-23.55,"圣保罗");
    }
   }else{
    place(102,35,"中国");place(79,22,"印度");place(91,60,"俄罗斯");place(30,27,"埃及");place(24,-29,"南非");
    place(138,37,"日本");place(-101,38,"美国");place(-52,-13,"巴西");place(133,-26,"澳大利亚");
   }
   if(d<2.65){place(113.26,23.13,"广州");place(2.35,48.86,"巴黎");place(103.82,1.35,"新加坡");place(-74,40.71,"纽约");}
  }
 }
 bool IsCompactLandingOrbit(){
  return landingOrbit!=null&&layers.ActualWidth>0&&layers.ActualWidth*.84<=860;
 }
 static void ApplyOrbitSummary(TextBlock label,string summary,string pending,string prefix,string locale){
  var partial=summary!=null&&summary.IndexOf('\n')>=0;
  var details=summary==null?null:partial?summary:prefix+summary;
  label.TextTrimming=summary==null?TextTrimming.None:TextTrimming.CharacterEllipsis;
  label.Text=!partial?(details??pending):
   locale=="zh-hant"?"部分統計 · 已簽發":locale.StartsWith("zh")?"部分统计 · 已签发":"Partial · Issued";
  label.ToolTip=details==null?null:new TextBlock{Text=details,TextWrapping=TextWrapping.Wrap,MaxWidth=460};
  System.Windows.Automation.AutomationProperties.SetHelpText(label,details??pending);
 }
 static void ApplyOrbitRunning(StackPanel tag,TextBlock value,TextBlock label,OrbitIssued.Statistics issuer,
                               string pending,string locale){
  bool traditional=locale=="zh-hant", chinese=locale.StartsWith("zh",StringComparison.Ordinal);
  if(issuer==null){
   value.Text=pending;
   label.Text=traditional?"調度中心 · 執行中":chinese?"调度中心 · 执行中":"Task center · Running";
   tag.ToolTip=traditional?"未取得全中心的執行中任務數":chinese?"未取得全中心的执行中任务数":"Full task-center running count unavailable";
  }else{
   value.Text=issuer.Running.ToString("N0");
   label.Text=traditional?"當前發布方 · 執行中":chinese?"当前发布方 · 执行中":"Current issuer · Running";
   tag.ToolTip=label.Text+" · "+issuer.GeneratedAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'",CultureInfo.InvariantCulture);
  }
  System.Windows.Automation.AutomationProperties.SetName(tag,label.Text+" · "+value.Text);
  System.Windows.Automation.AutomationProperties.SetHelpText(tag,(string)tag.ToolTip);
 }
 void OrbitDashboard(Border field,Viewport3D globe,bool landing,System.Windows.Media.Media3D.AxisAngleRotation3D rotation,AxisAngleRotation3D tilt,Button refreshOverview){
  var copy=Read("orbitcopy").Split((char)10).Select(x=>x.Trim().Split('|')).Single(x=>x[0]==words[0]);
  var label=Text(copy[1],14,true);
  label.TextWrapping=TextWrapping.NoWrap;
  var dashboard=new DockPanel{Width=1100,Height=landing?875:697,Margin=new Thickness(22,8,22,10)};
  // Compensate for the Viewbox rasterization at the overview corners without shifting its edges.
  var surface=new Border{Background=Ink("#060e1e"),
   CornerRadius=landing?new CornerRadius(0):new CornerRadius(13.5,15.5,16,14.5),Child=dashboard};
  var fitView=new Viewbox{Child=surface,Stretch=System.Windows.Media.Stretch.Uniform};
  var top=new DockPanel();
  var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
  var overlay=new GlobeAnnotations(globe,landing){phase=landing?2.6:.92};bool manual=false;
  field.MouseLeftButtonDown+=(o,e)=>manual=true;
  clock.Tick+=(o,e)=>{
   if(!IsActive||field.IsMouseCaptured)return;
   overlay.phase=(overlay.phase+.065)%24;
   if(!manual){
    bool first=overlay.phase<2.6;
    double t=Math.Min(1,overlay.phase/2.6-(first?0:1));
    double ease=t*t*(3-2*t);
    rotation.Angle=first?-116.4+116.53*ease:.13+76.91*ease;
    tilt.Angle=first?39.9+11.61*ease:51.51-12.61*ease;
    if(overlay.phase>5.85)rotation.Angle-=overlay.phase-5.85;
   }
   overlay.InvalidateVisual();
  };
  bool rotating=true;
  var pause=Btn("Ⅱ 暂停",()=>{});
  pause.Click+=(o,e)=>{rotating=!rotating;clock.IsEnabled=rotating;pause.Content=rotating?"Ⅱ 暂停":"继续";};
  pause.Foreground=Ink("#c1d4eb");pause.Background=Ink("#0b192d");pause.BorderBrush=Ink("#254462");
  Add(top,pause,Dock.Right);
  label.Foreground=Ink("#8fe0f7");
  Func<FrameworkElement,Border> statusBadge=t=>new Border{Background=Ink("#0b2939"),BorderBrush=Ink("#164d62"),BorderThickness=new Thickness(1),
   Padding=new Thickness(6,0,6,0),CornerRadius=new CornerRadius(6),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,9,0),Child=t};
  var badgeContent=new Grid();
  badgeContent.Children.Add(label);
  Add(top,statusBadge(badgeContent),Dock.Right);
  label.VerticalAlignment=VerticalAlignment.Center;
  var word=ChatMark(30);
  var logoBox=new Border{Background=Ink("#ffffff"),Width=76,Height=34,Margin=new Thickness(4,0,12,0),
   OpacityMask=new System.Windows.Media.ImageBrush(word.Source){Stretch=System.Windows.Media.Stretch.Uniform}};
  Add(top,logoBox,Dock.Left);
  Add(top,new Border{Background=Ink("#30486a"),Height=24,Width=1,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)},Dock.Left);
  var title=SizedText("全球生态数字孪生",landing?19:18,false);title.Foreground=Ink("#d7e6fa");
  if(!landing){
   top.RenderTransform=new TranslateTransform(0,-5);
   logoBox.Margin=new Thickness(6,0,18,0);
   title.FontSize=18.5;
   label.FontSize=14.5;
   pause.MinWidth=78;pause.MinHeight=36;pause.Margin=new Thickness(4,3,0,3);
  }
  // Reserve the original waiting text at the final display font before applying live statistics.
  label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
  label.Width=label.DesiredSize.Width-label.Margin.Left-label.Margin.Right;
  title.VerticalAlignment=VerticalAlignment.Center;
  top.Children.Add(title);
  Func<string,int,TextBlock> caption=(text,size)=>{
   var t=SizedText(text,size,size>=15);t.Foreground=Ink(size>=15?"#e8f1ff":"#a8c1dc");return t;
  };
  var indicators=new UniformGrid{Columns=5};
  int iconIndex=0;
  var shapes=new[]{"M10,2 A4,4 0 1 0 10.01,2 M3,19 V17 Q3,12 10,12 Q17,12 17,17 V19","M10,1 A9,9 0 1 0 10.01,1 M1,10 H19 M10,1 Q2,10 10,19 Q18,10 10,1","M6,3 H3 V18 H17 V3 H14 M6,1 H14 V5 H6 Z M6,11 L9,14 14,8","M12,1 L3,12 H10 L8,19 17,8 H11 Z","M10,1 L18,5 V15 L10,19 2,15 V5 Z M2,5 L10,9 18,5 M10,9 V19"};
  foreach(var name in new[]{"累计服务用户","覆盖国家","累计有效工作量","自动完成率","共享能力"}){
   var item=new StackPanel();var metricTitle=caption(name,14);metricTitle.Margin=new Thickness(4,3,4,1);item.Children.Add(metricTitle);
   if(iconIndex==2&&words[0]=="zh-cn"){
    foreach(string period in new[]{"昨日","今日"}){
     var value=caption(period+"   "+copy[2],11);value.Margin=new Thickness(4,0,4,0);value.Foreground=Ink("#57e6d1");item.Children.Add(value);
    }
   }else item.Children.Add(caption(copy[2],15));
   var cell=new DockPanel();
   var tone=Ink(new[]{"#32d6e9","#7696fa","#4ddbf2","#21ddb9","#baa0ff"}[iconIndex]);
   var symbol=new System.Windows.Shapes.Path{Data=Geometry.Parse(shapes[iconIndex++]),Width=20,Height=20,Stroke=tone,StrokeThickness=1.25,Stretch=Stretch.Uniform};
   Add(cell,new Border{CornerRadius=new CornerRadius(16),Child=symbol,BorderBrush=Ink("#2c4568"),BorderThickness=new Thickness(1),Width=35,Height=35,Background=Ink("#0c2033"),Margin=new Thickness(0,0,6,0)},Dock.Left);
   cell.Children.Add(item);
   if(!landing){
    item.VerticalAlignment=VerticalAlignment.Center;
    var glyph=(Border)cell.Children[0];
    glyph.Width=glyph.Height=38;glyph.Margin=new Thickness(0,0,8,0);
   }
   indicators.Children.Add(new Border{BorderBrush=Ink("#20374f"),BorderThickness=new Thickness(0,1,1,1),Child=cell,Padding=new Thickness(landing?10:12,0,0,0)});
  }
  var grid=new UniformGrid{Columns=5,Margin=new Thickness(0,1,0,2)};
  var numbers=new TextBlock[10];
  for(int i=0;i<10;i++){
   var row=new DockPanel();
   numbers[i]=Text(copy[2],14,true);numbers[i].Foreground=Ink("#bbe0f9");Add(row,numbers[i],Dock.Right);
   var name=Text(copy[i+4]);name.Foreground=Ink("#c1d4eb");row.Children.Add(name);
   grid.Children.Add(new Border{Child=row,Background=Ink("#0b192d"),BorderBrush=Ink("#254462"),BorderThickness=new Thickness(1),
    CornerRadius=new CornerRadius(7),Padding=new Thickness(6,3,6,3),Margin=new Thickness(3)});
  }
  var legend=new UniformGrid{Columns=5,Margin=new Thickness(0,6,0,-9),Height=38};
  var icons=new[]{
   "M2,2 V18 H19 M5,13 L10,8 L13,11 L19,4 M13,4 H19 V10",
   "M7,2 A3.4,3.4 0 1 0 7.01,2 M1,18 V16 Q1,11 7,11 Q13,11 13,16 V18 M14,3 A3,3 0 0 1 14,9 M15,12 Q19,13 19,18",
   "M2,2 H8 V8 H2 Z M12,2 H18 V8 H12 Z M2,12 H8 V18 H2 Z M12,12 H18 V18 H12 Z",
   shapes[4],"M1,6 L10,1 19,6 10,11 Z M1,10 L10,15 19,10 M1,14 L10,19 19,14"};
  Action<string,Button> showDetail=null;
  int legendIndex=0;
  foreach(var name in new[]{"玄钧自营","客户生态","产品体系","共建共享","技术底座"}){
   var key=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   key.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(icons[legendIndex++]),Width=17,Height=17,Stroke=Ink("#92cff4"),StrokeThickness=1.4,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,6,0)});
   key.Children.Add(caption(name,14));
   if(landing){var arrow=caption("↗",12);arrow.Margin=new Thickness(8,4,4,4);key.Children.Add(arrow);}
   var cell=new Border{Child=key,BorderBrush=Ink("#233c58"),BorderThickness=new Thickness(0,1,1,0),Background=Brushes.Transparent};
   if(!landing){legend.Children.Add(cell);continue;}
   var button=new Button{Content=cell,Cursor=Cursors.Hand,Template=OrbitDetailButtonTemplate()};
   System.Windows.Automation.AutomationProperties.SetName(button,name);
   button.Click+=(o,e)=>showDetail(name,button);
   legend.Children.Add(button);
  }
  Func<string,DockPanel> chartHeading=heading=>{
   var block=new DockPanel();
   var line=new Border{Width=3.5,Height=16.5,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,8,0),
    Background=new LinearGradientBrush(Color.FromRgb(124,254,255),Color.FromRgb(27,116,255),90),
    Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=0,BlurRadius=9,Color=Color.FromRgb(62,168,253)}};
   Add(block,line,Dock.Left);block.Children.Add(caption(heading,15));return block;
  };
  var summary=chartHeading("任务调度中心总览");summary.Margin=new Thickness(0,5,0,7);
  var stamp=caption(copy[1],12);stamp.Foreground=label.Foreground;
  stamp.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"){Source=label});
  var captionBox=statusBadge(stamp);DockPanel.SetDock(captionBox,Dock.Right);summary.Children.Insert(0,captionBox);
  // Approved orbit-review.js explicitly labels these three diagrams as examples.
  var completionOffset=landing?new TranslateTransform(-2,0):new TranslateTransform(0,10);
  var completionRule=new TranslateTransform();
  var completionHeading=new TranslateTransform();
  Border growthPanel=null,workPanel=null;
  UIElement growthEmpty=null,workEmpty=null;
  DateTime seriesExpires=DateTime.MinValue;
  Func<string,Border> chart=name=>{
   var slot=new DockPanel();var chartLabel=chartHeading(name);Add(slot,chartLabel,Dock.Top);
   if(!landing){
    bool firstRow=name=="生态增长"||name=="全域业务量";
    chartLabel.RenderTransform=new TranslateTransform(0,firstRow?-3.5:4.6);
   }
#if XJ_ORBIT_FIXTURE
   if(name=="生态增长"||name=="自动完成率"||name=="全域业务量"){
    Add(slot,caption("示例数据",11),Dock.Top);
    if(name=="生态增长"){
     var canvas=new Canvas{Width=300,Height=105};
     foreach(int y in new[]{24,50,76,102})canvas.Children.Add(new System.Windows.Shapes.Line{X2=300,Y1=y,Y2=y,Stroke=Ink("#37526b"),StrokeDashArray=new DoubleCollection{4,5}});
     var curve=new System.Windows.Shapes.Polyline{Stroke=Ink("#62b9ff"),StrokeThickness=3};
     foreach(int y in new[]{91,79,83,61,64,42,36,21,14})curve.Points.Add(new Point(curve.Points.Count*37.25,y));
     canvas.Children.Add(curve);
     slot.Children.Add(new Viewbox{Child=canvas,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,landing?5:10,0,0),Stretch=Stretch.Uniform});
    }else if(name=="自动完成率"){
     var ring=new Grid{Width=94,Height=94};
     ring.Children.Add(new System.Windows.Shapes.Ellipse{Stroke=Ink("#ffd37f"),StrokeThickness=9});
     ring.Children.Add(new System.Windows.Shapes.Path{Stroke=Ink("#45d4ef"),StrokeThickness=9,Data=Geometry.Parse("M77,17 A42,42 0 0 1 18,78")});
     ring.Children.Add(new System.Windows.Shapes.Path{Stroke=Ink("#8e80ff"),StrokeThickness=9,Data=Geometry.Parse("M18,78 A42,42 0 0 1 9,29")});
     var value=caption("94.3%",landing?18:16);value.HorizontalAlignment=HorizontalAlignment.Center;value.VerticalAlignment=VerticalAlignment.Center;ring.Children.Add(value);
     var ringView=new Viewbox{Child=ring,MaxHeight=landing?80:81,VerticalAlignment=VerticalAlignment.Top,
      Margin=new Thickness(5,landing?10:9,5,5),StretchDirection=StretchDirection.DownOnly};
     ringView.RenderTransform=completionOffset;
     slot.Children.Add(ringView);
    }else{
     var areas=new UniformGrid{Rows=5};
     if(landing){areas.Height=116;areas.VerticalAlignment=VerticalAlignment.Top;areas.Margin=new Thickness(0,-2,0,0);}
     var names=new[]{"市场营销","客户服务","产品研发","运营","维护"};int i=0;
     foreach(int pct in new[]{96,74,61,45,39}){
      var line=new DockPanel();var key=caption(names[i++],12);key.Width=63;Add(line,key,Dock.Left);
      var bar=new Border{Background=new LinearGradientBrush(Color.FromRgb(49,106,210),Color.FromRgb(82,212,245),0),CornerRadius=new CornerRadius(4),HorizontalAlignment=HorizontalAlignment.Left};
      var track=new Border{Height=landing?7:8,Background=Ink("#20344f"),CornerRadius=new CornerRadius(4),Child=bar};
      track.SizeChanged+=(o,e)=>bar.Width=pct*track.ActualWidth/100;line.Children.Add(track);areas.Children.Add(line);
     }
     slot.Children.Add(areas);
    }
   }else
#endif
   {
    var wait=caption(copy[2],14);wait.HorizontalAlignment=HorizontalAlignment.Center;wait.VerticalAlignment=VerticalAlignment.Center;
    var seriesPanel=new Border{Background=Ink("#091527"),CornerRadius=new CornerRadius(9),Child=wait};
    if(name=="生态增长"){growthPanel=seriesPanel;growthEmpty=wait;}
    if(name=="工作量趋势"){workPanel=seriesPanel;workEmpty=wait;}
    slot.Children.Add(seriesPanel);
   }
   if(landing&&name=="自动完成率"){
    // Keep the caption and dial in their measured slots while aligning only the heading and rule.
    chartLabel.RenderTransform=completionHeading;
    var rule=new Border{Height=1,Background=Ink("#233c58"),VerticalAlignment=VerticalAlignment.Top,RenderTransform=completionRule};
    slot.Margin=new Thickness(0,1,0,0);
    return new Border{Child=new Grid{Children={rule,slot}},Margin=new Thickness(2,5,2,5)};
   }
   return new Border{Child=slot,BorderBrush=Ink("#233c58"),BorderThickness=new Thickness(0,1,0,0),Margin=new Thickness(2,5,2,5)};
  };
  var timeline=chart("工作量趋势");timeline.Height=landing?74:85;
  if(landing)timeline.Margin=new Thickness(-3,6,-1,4);
  var west=new UniformGrid{Rows=2,Width=276};west.Children.Add(chart("生态增长"));west.Children.Add(chart("自动完成率"));
  var east=new UniformGrid{Rows=2,Width=276};east.Children.Add(chart("全域业务量"));east.Children.Add(chart("生态健康"));
  var credit=caption("地图 · Natural Earth / World Atlas",landing?13:12);
  credit.ToolTip=new TextBlock{Text=Read("earthcredit").Replace("Adapted by projection and shading for the local review.","Adapted using projection and shading.")+Environment.NewLine+@"Boundaries — Natural Earth / World Atlas
https://github.com/topojson/world-atlas
Copyright 2013-2019 Michael Bostock

Permission to use, copy, modify, and/or distribute this software for any purpose
with or without fee is hereby granted, provided that the above copyright notice
and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED ""AS IS"" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH
REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY AND
FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT,
INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS
OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER
TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF
THIS SOFTWARE.",MaxWidth=600,TextWrapping=TextWrapping.Wrap};
  ToolTipService.SetShowDuration(credit,60000);
  credit.HorizontalAlignment=HorizontalAlignment.Center;var mapStrip=new LinearGradientBrush();
  foreach(var stop in new[]{new GradientStop(Color.FromArgb(0,15,40,64),0),new GradientStop(Color.FromArgb(220,18,49,75),.5),new GradientStop(Color.FromArgb(0,15,40,64),1)})mapStrip.GradientStops.Add(stop);
  credit.VerticalAlignment=VerticalAlignment.Center;
  var creditStrip=new Border{Background=mapStrip,BorderBrush=Ink("#153858"),BorderThickness=new Thickness(0,1,0,1),Child=credit};
  var overviewCreditTransform=new TransformGroup();
  var overviewCreditScale=new ScaleTransform();
  var overviewCreditPosition=new TranslateTransform();
  if(landing){
   creditStrip.Height=34;
   credit.RenderTransform=new TranslateTransform(0,-2);
   var creditEdge=new LinearGradientBrush();
   creditEdge.GradientStops.Add(new GradientStop(Colors.Transparent,0));
   creditEdge.GradientStops.Add(new GradientStop(Color.FromRgb(21,56,88),.5));
   creditEdge.GradientStops.Add(new GradientStop(Colors.Transparent,1));
   creditStrip.BorderBrush=creditEdge;
  }else{
   overviewCreditTransform.Children.Add(overviewCreditScale);
   overviewCreditTransform.Children.Add(overviewCreditPosition);
   credit.RenderTransformOrigin=new Point(.5,.5);
   credit.RenderTransform=overviewCreditTransform;
  }
  globe.Height=double.NaN;
  field.Background=new RadialGradientBrush(Color.FromRgb(20,57,113),Color.FromRgb(6,14,30));
  var scene=new Grid();
  field.Margin=overlay.Margin=new Thickness(0,0,0,landing?27:15);
  scene.Children.Add(field);scene.Children.Add(overlay);
  // The full overview does not publish a running count. Only the issuer fallback can supply this figure.
  var tag=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,landing?6:16)};
  var pending=caption(copy[2],16);pending.Foreground=Ink("#b7cde7");
  var runningText=SizedText("",13,true);
  runningText.Foreground=Ink("#c1e6ff");
  foreach(var text in new[]{pending,runningText}){
   text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0,1,0,1);
   text.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=0,BlurRadius=5,Color=Colors.Black};
   tag.Children.Add(text);
  }
  ApplyOrbitRunning(tag,pending,runningText,null,copy[2],words[0]);scene.Children.Add(tag);
  var controls=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom};
  controls.Margin=new Thickness(0,0,0,landing?13:20);
  var camera=(OrthographicCamera)globe.Camera;
  var activity=new ActivityLayer(camera,rotation,tilt){Margin=field.Margin};
  scene.Children.Insert(2,activity);
  rotation.Changed+=(o,e)=>activity.InvalidateVisual();
  tilt.Changed+=(o,e)=>activity.InvalidateVisual();
  camera.Changed+=(o,e)=>activity.InvalidateVisual();
  Action scaleGlobe=()=>{
   double w=globe.ActualWidth,h=globe.ActualHeight;
   if(w<=0||h<=0)return;
   double radius=Math.Min(w*.331,h*(landing?.444:.429))*3.3/camera.Position.Z;
   camera.Width=w/radius;
  };
  globe.SizeChanged+=(o,e)=>scaleGlobe();
  foreach(string glyph in new[]{"＋","−","⟳"}){
   var b=Btn(glyph,()=>{
    double distance=glyph=="⟳"?3.3:Math.Max(2.1,Math.Min(6,camera.Position.Z+(glyph=="＋"?-.3:.3)));
    camera.Position=new System.Windows.Media.Media3D.Point3D(0,0,distance);
    scaleGlobe();
    if(glyph=="⟳"){rotation.Angle=-69;tilt.Angle=18;manual=false;overlay.phase=0;overlay.InvalidateVisual();}
   });
   b.ToolTip=glyph=="⟳"?"复位":glyph=="＋"?"放大":"缩小";
   b.Template=PillButton;b.Width=b.Height=b.MinHeight=31;b.Margin=new Thickness(3,4,3,8);b.FontSize=15;b.Foreground=Ink("#c1d4eb");b.Background=Ink("#0b192d");b.BorderBrush=Ink("#254462");b.Padding=new Thickness(0);controls.Children.Add(b);
  }
  scene.Children.Add(controls);
  var orbitHost=new Grid();
  if(landing){
   landingOrbit=orbitHost;
   showDetail=(detailTitle,button)=>ShowOrbitDetail(orbitHost,detailTitle,button);
  }
  (landing?workHome:panel).Children.Add(orbitHost);
  var compactFlow=new StackPanel();
  var compactSurface=new Border{Background=surface.Background,Child=compactFlow};
  var compactKpis=new Grid();
  var overviewKpis=new Grid{MinHeight=61};
  var compactNav=new Grid{Margin=new Thickness(0,13,0,10)};
  var compactCharts=new UniformGrid{Columns=2,Margin=new Thickness(0,10,0,0)};
  var compactOverview=new StackPanel{Margin=new Thickness(0,8,0,0)};
  var compactOverviewHeading=new StackPanel{MinHeight=104,Margin=new Thickness(0,10,0,0)};
  var kpiCells=indicators.Children.Cast<UIElement>().ToArray();
  var legendCells=legend.Children.Cast<UIElement>().ToArray();
  var overviewKpiWidths=new[]{1.05,.95,1.2,1d,1d};
  foreach(double ratio in overviewKpiWidths)overviewKpis.ColumnDefinitions.Add(new ColumnDefinition());
  for(int column=0;column<6;column++)compactKpis.ColumnDefinitions.Add(new ColumnDefinition());
  compactKpis.RowDefinitions.Add(new RowDefinition{Height=new GridLength(90)});
  compactKpis.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto,MinHeight=39});
  for(int column=0;column<2;column++)compactNav.ColumnDefinitions.Add(new ColumnDefinition());
  for(int row=0;row<3;row++)compactNav.RowDefinitions.Add(new RowDefinition{Height=new GridLength(42)});
  int layoutMode=-1;
  Action<int> arrange=mode=>{
   if(layoutMode==mode)return;
   layoutMode=mode;
   bool compact=mode!=0,small=mode==1;
   if(landing)completionOffset.Y=compact?0:1;
   completionRule.Y=compact?0:2;
   completionHeading.Y=compact?0:3;
   orbitHost.Children.Clear();dashboard.Children.Clear();compactFlow.Children.Clear();
   compactOverview.Children.Clear();compactOverviewHeading.Children.Clear();
   compactCharts.Children.Clear();compactKpis.Children.Clear();compactNav.Children.Clear();
   indicators.Children.Clear();overviewKpis.Children.Clear();legend.Children.Clear();
   summary.Children.Remove(captionBox);scene.Children.Remove(creditStrip);
   for(int i=0;i<kpiCells.Length;i++){
    var cell=kpiCells[i];
    if(small){
     Grid.SetRow(cell,i<3?0:1);Grid.SetColumn(cell,i<3?i*2:(i-3)*3);Grid.SetColumnSpan(cell,i<3?2:3);
     compactKpis.Children.Add(cell);
    }else if(landing){
     cell.ClearValue(Grid.RowProperty);cell.ClearValue(Grid.ColumnProperty);cell.ClearValue(Grid.ColumnSpanProperty);
     indicators.Children.Add(cell);
    }else{
     Grid.SetColumn(cell,i);overviewKpis.Children.Add(cell);
    }
   }
   for(int i=0;i<legendCells.Length;i++){
    var cell=legendCells[i];
    if(small){
     Grid.SetRow(cell,i/2);Grid.SetColumn(cell,i%2);Grid.SetColumnSpan(cell,i==4?2:1);
     compactNav.Children.Add(cell);
    }else legend.Children.Add(cell);
   }
   top.Height=compact?37:double.NaN;
   indicators.MinHeight=compact?52:landing?0:61;
   west.Width=east.Width=compact?double.NaN:276;
   west.Height=east.Height=compact?(small?332:353):double.NaN;
   timeline.Height=compact?105:landing?74:85;
   timeline.Margin=compact?new Thickness(0,12,0,0):landing?new Thickness(-3,6,-1,4):new Thickness(2,5,2,5);
   grid.Columns=small?2:5;
   legend.Height=compact?42:38;
   legend.Margin=compact?new Thickness(0,14,0,13):new Thickness(0,6,0,-9);
   controls.Margin=new Thickness(0,0,0,compact?42:landing?13:20);
   tag.Margin=new Thickness(0,0,0,compact?35:landing?6:16);
   foreach(Border card in grid.Children){
    card.MinHeight=compact?61:0;card.Margin=new Thickness(compact?4:3);
    var row=(DockPanel)card.Child;
    DockPanel.SetDock(row.Children[0],compact?Dock.Bottom:Dock.Right);
    ((TextBlock)row.Children[1]).TextWrapping=compact?TextWrapping.Wrap:TextWrapping.NoWrap;
   }
   if(compact){
    creditStrip.Height=24;creditStrip.VerticalAlignment=VerticalAlignment.Bottom;scene.Children.Add(creditStrip);
    compactOverviewHeading.Children.Add(summary);
    captionBox.HorizontalAlignment=HorizontalAlignment.Left;compactOverviewHeading.Children.Add(captionBox);
    compactOverview.Children.Add(compactOverviewHeading);compactOverview.Children.Add(grid);
    compactCharts.Children.Add(west);compactCharts.Children.Add(east);
    foreach(UIElement part in new UIElement[]{top,small?(UIElement)compactKpis:indicators,scene,compactCharts,timeline,compactOverview,small?(UIElement)compactNav:legend})
     compactFlow.Children.Add(part);
    orbitHost.Children.Add(compactSurface);
   }else{
    creditStrip.Height=landing?34:double.NaN;creditStrip.VerticalAlignment=VerticalAlignment.Stretch;
    captionBox.HorizontalAlignment=HorizontalAlignment.Stretch;summary.Children.Insert(0,captionBox);
    Add(dashboard,top,Dock.Top);Add(dashboard,landing?(UIElement)indicators:overviewKpis,Dock.Top);
    Add(dashboard,legend,Dock.Bottom);Add(dashboard,grid,Dock.Bottom);Add(dashboard,summary,Dock.Bottom);
    Add(dashboard,timeline,Dock.Bottom);Add(dashboard,west,Dock.Left);Add(dashboard,east,Dock.Right);
    Add(dashboard,creditStrip,Dock.Bottom);dashboard.Children.Add(scene);orbitHost.Children.Add(fitView);
   }
  };
  Action fit=()=>{
   bool compact=landing&&IsCompactLandingOrbit();
   if(landing){
    ScaleSettingsPage();
    scroll.VerticalScrollBarVisibility=compact?ScrollBarVisibility.Hidden:ScrollBarVisibility.Auto;
   }
   double compactWidth=layers.ActualWidth*.84;
   if(compact&&layoutMode<=0)scroll.ScrollToTop();
   arrange(compact?(compactWidth<=760?1:2):0);
   if(compact){
    compactSurface.Padding=new Thickness(compactWidth*.03,0,compactWidth*.03,0);
    scene.Height=Math.Max(245,Math.Min(375,compactWidth*.64));
    return;
   }
   scene.Height=double.NaN;
   double reserved=landing?0:panel.Children.OfType<FrameworkElement>().Where(e=>e!=orbitHost&&e.Visibility!=Visibility.Collapsed)
    .Sum(e=>e.ActualHeight+e.Margin.Top+e.Margin.Bottom);
   double width=scroll.ActualWidth-scroll.Padding.Left-scroll.Padding.Right;
   double height=scroll.ActualHeight-scroll.Padding.Top-scroll.Padding.Bottom-reserved;
   if(width<=1||height<=1)return;
   if(landing){
    fitView.Width=Math.Floor(width-1);
    fitView.Height=Math.Floor(Math.Min(745,height-1));
   }else{
    // Keep the overview anchored to the tabs, also when the viewport is taller than the globe.
    fitView.Margin=new Thickness(2.5,0,0,0);
    fitView.HorizontalAlignment=HorizontalAlignment.Left;
    fitView.Width=Math.Max(1,Math.Floor(width-22)+.5);
    bool wideOverview=fitView.Width>=860;
    overviewCreditScale.ScaleX=overviewCreditScale.ScaleY=wideOverview?1.15:1;
    overviewCreditPosition.Y=wideOverview?-5:0;
    for(int i=0;i<overviewKpiWidths.Length;i++){
     var column=overviewKpis.ColumnDefinitions[i];
     var target=new GridLength(wideOverview?overviewKpiWidths[i]:1,GridUnitType.Star);
     if(column.Width!=target)column.Width=target;
    }
    // P4 keeps the overview at the tab area's width. Short windows scroll the page.
    fitView.Height=fitView.Width*716/1144;
    if(orbitHost.IsLoaded&&panel.Children.Contains(orbitHost)){
     // The tab band and the narrow left gutter end before the white page below the overview.
     var bounds=new Rect(0,0,scroll.ActualWidth,scroll.ActualHeight);
     var backdrop=new DrawingGroup();
     using(var dc=backdrop.Open()){
      dc.DrawRectangle(Brushes.White,null,bounds);
      var band=Ink("#f3f7fd");
      dc.DrawRectangle(band,null,new Rect(0,0,bounds.Width,scroll.Padding.Top+reserved+32));
      dc.DrawRectangle(band,null,new Rect(0,0,scroll.Padding.Left/2,Math.Min(664,bounds.Height)));
     }
     var brush=new DrawingBrush(backdrop){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=bounds};
     brush.Freeze();
     if(scroll.Background==defaultSurface)scroll.Background=brush;
     defaultSurface=brush;
    }
   }
   if(landing)dashboard.Height=Math.Max(600,Math.Min(875,fitView.Height*1144/fitView.Width-18));
  };
  fit();
  // Refresh before the 60-second issuer snapshot expires, allowing for both HTTP reads.
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(40)};
  bool active=false,busy=false;
  int orbitGeneration=0;
  DateTime orbitExpires=DateTime.MinValue;
  bool showingFullOverview=false;
  var expiryTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  Action<OrbitIssued.Statistics> applySeries=stats=>{
   seriesExpires=stats==null?DateTime.MinValue:stats.GeneratedAtUtc.AddSeconds(60);
   ShowOrbitSeries(growthPanel,stats,true,words[0],growthEmpty);
   ShowOrbitSeries(workPanel,stats,false,words[0],workEmpty);
  };
  Action clearMetrics=()=>{
   showingFullOverview=false;
   ApplyOrbitRunning(tag,pending,runningText,null,copy[2],words[0]);
   ApplyOrbitSummary(label,null,copy[1],copy[3],words[0]);
   for(int i=0;i<10;i++)numbers[i].Text=copy[2];
  };
  expiryTimer.Tick+=(o,e)=>{
   if(seriesExpires!=DateTime.MinValue&&DateTime.UtcNow>=seriesExpires)applySeries(null);
   if(orbitExpires!=DateTime.MinValue&&DateTime.UtcNow>=orbitExpires){
    orbitExpires=DateTime.MinValue;
    clearMetrics();
   }
  };
  SizeChangedEventHandler resize=(o,e)=>fit();
  // The first arrange may still carry the previous page's viewport before Loaded.
  if(landing)orbitHost.SizeChanged+=(o,e)=>{if(!active&&landingOrbit==orbitHost)fit();};
  Func<Task> refresh=async()=>{
   if(!active||busy||!IsActive)return;
   int request=orbitGeneration;
   string locale=words[0].ToLowerInvariant();
   busy=true;string[] value=null;
   if(refreshOverview!=null)refreshOverview.IsEnabled=false;
   DateTime expires=DateTime.MinValue;
   OrbitIssued.Statistics series=null,issuerOverview=null;
   try{value=await Task.Run(()=>ReadOrbit(copy[2],locale,out expires,out series,out issuerOverview));}
   catch(WebException e){if(e.Response!=null)e.Response.Dispose();}
   catch(Exception e){System.Diagnostics.Trace.WriteLine(e.GetType().Name);}
   finally{
    if(request==orbitGeneration){
     busy=false;
     if(refreshOverview!=null)refreshOverview.IsEnabled=true;
    }
   }
   if(!active||request!=orbitGeneration||currentView!=(landing?"工作台":"任务调度中心"))return;
   var now=DateTime.UtcNow;
   // Issuer charts and full-center totals have independent freshness windows.
   if(series!=null&&series.GeneratedAtUtc.AddSeconds(60)>now&&series.GeneratedAtUtc.AddSeconds(60)>seriesExpires)
    applySeries(series);
   else if(seriesExpires!=DateTime.MinValue&&seriesExpires<=now)applySeries(null);
   if(orbitExpires>now&&
      (value==null||expires<=now||showingFullOverview&&issuerOverview!=null))return;
   if(value==null||expires<=now){orbitExpires=DateTime.MinValue;clearMetrics();return;}
   orbitExpires=expires;
   showingFullOverview=issuerOverview==null;
   ApplyOrbitRunning(tag,pending,runningText,issuerOverview,copy[2],locale);
   ApplyOrbitSummary(label,value[0],copy[1],copy[3],locale);
   for(int i=0;i<10;i++)numbers[i].Text=value[i+1];
  };
  EventHandler resume=async(o,e)=>await refresh();
  if(refreshOverview!=null)refreshOverview.Click+=async(o,e)=>await refresh();
  KeyEventHandler scrollBounds=(o,e)=>{
   if(!landing||!IsCompactLandingOrbit()||scroll.ScrollableHeight<=0||Keyboard.Modifiers!=ModifierKeys.None)return;
   if(e.Key==Key.Home)scroll.ScrollToTop();
   else if(e.Key==Key.End)scroll.ScrollToEnd();
   else return;
   e.Handled=true;
  };
  timer.Tick+=resume;
  orbitHost.Loaded+=async(o,e)=>{active=true;fit();scroll.SizeChanged+=resize;panel.SizeChanged+=resize;scroll.PreviewKeyDown+=scrollBounds;Activated+=resume;timer.Start();expiryTimer.Start();clock.IsEnabled=rotating;await refresh();};
  orbitHost.Unloaded+=(o,e)=>{active=false;orbitGeneration++;busy=false;orbitExpires=DateTime.MinValue;clearMetrics();applySeries(null);timer.Stop();expiryTimer.Stop();clock.Stop();scroll.SizeChanged-=resize;panel.SizeChanged-=resize;scroll.PreviewKeyDown-=scrollBounds;Activated-=resume;};
 }
 static ControlTemplate OrbitDetailButtonTemplate(){
  var content=new FrameworkElementFactory(typeof(ContentPresenter));
  return new ControlTemplate(typeof(Button)){VisualTree=content};
 }
 void ShowOrbitDetail(FrameworkElement host,string title,Button origin){
  var shade=new Grid{Name="OrbitDetailLayer",Background=Ink("#af010716"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
  KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
  var card=new Border{Background=Ink("#0b192d"),BorderBrush=Ink("#304e72"),BorderThickness=new Thickness(1),
   CornerRadius=new CornerRadius(17),Padding=new Thickness(24),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  System.Windows.Automation.AutomationProperties.SetName(card,title);
  var content=new StackPanel();
  card.Child=content;
  shade.Children.Add(card);
  bool showMapCredit=title=="技术底座";
  var row=new DockPanel{LastChildFill=true,Height=54};
  content.Children.Add(row);
  var closeLabel=new Border{Background=Ink("#0a1e36"),BorderBrush=Ink("#2a4361"),BorderThickness=new Thickness(1),
   CornerRadius=new CornerRadius(8),Child=new TextBlock{Text="×",FontSize=13,Foreground=Ink("#d2e5fc"),
    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
  var close=new Button{Content=closeLabel,Width=34,Height=32,VerticalAlignment=VerticalAlignment.Top,
   Cursor=Cursors.Hand,Template=OrbitDetailButtonTemplate()};
  System.Windows.Automation.AutomationProperties.SetName(close,"关闭");
  DockPanel.SetDock(close,Dock.Right);
  row.Children.Add(close);
  row.Children.Add(new TextBlock{Text=title,FontSize=22,FontWeight=FontWeights.Bold,Foreground=Ink("#eef7ff"),Margin=new Thickness(0,18,8,0)});
  content.Children.Add(new TextBlock{Text="暂无可核实的数据",FontSize=15,LineHeight=26,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
   Foreground=Ink("#b6cce5"),Margin=new Thickness(0,10,0,showMapCredit?18:18.5)});
  if(showMapCredit)
   content.Children.Add(new TextBlock{Text="地图 · Natural Earth / World Atlas",FontSize=12,LineHeight=20,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,Foreground=Ink("#9db6cf")});
  var effect=scroll.Effect;
  Action position=()=>{
   var point=scroll.TranslatePoint(new Point(),layers);
   double width=scroll.ActualWidth,height=scroll.ActualHeight;
   shade.Margin=new Thickness(point.X,point.Y,0,0);
   shade.Width=width;shade.Height=height;
   card.Width=Math.Min(505,width*.94);card.MaxHeight=height*.85;
  };
  SizeChangedEventHandler resize=(o,e)=>position();
  RoutedEventHandler unloaded=null;
  Action<bool> dismiss=restoreFocus=>{
   host.Unloaded-=unloaded;
   scroll.SizeChanged-=resize;
   layers.SizeChanged-=resize;
   layers.Children.Remove(shade);
   scroll.Effect=effect;
   host.IsEnabled=true;
   if(restoreFocus&&IsActive)origin.Focus();
  };
  unloaded=(o,e)=>dismiss(false);
  close.Click+=(o,e)=>dismiss(true);
  shade.PreviewKeyDown+=(o,e)=>{
   if(e.Key==Key.Escape){e.Handled=true;dismiss(true);}
  };
  host.Unloaded+=unloaded;
  scroll.SizeChanged+=resize;
  layers.SizeChanged+=resize;
  position();
  host.IsEnabled=false;
  scroll.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=6};
  layers.Children.Add(shade);
  if(IsActive)close.Focus();
 }
}
