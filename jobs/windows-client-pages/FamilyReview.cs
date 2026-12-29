using System;
using System.IO;
using System.Linq;
using Expression=System.Linq.Expressions.Expression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows.Threading;

class ArtifactReview : System.Net.IWebRequestCreate {
 public System.Net.WebRequest Create(Uri uri){throw new System.Net.WebException("Offline visual review");}
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static Window w;
 static string stage="start",controlKey="none";
 static Type kind;
 static object Field(string key){return kind.GetField(key,Flags).GetValue(w);}
 static void Set(string key,object value){kind.GetField(key,Flags).SetValue(w,value);}
 static object Call(string name,params object[] args){return kind.GetMethod(name,Flags).Invoke(w,args);}
 static object ConvertValue(Type target,object source){
  var json=new JavaScriptSerializer();return json.Deserialize(json.Serialize(source),target);
 }
 static void Property(object target,string key,object value){
  var p=target.GetType().GetProperty(key,Flags);p.SetValue(target,ConvertValue(p.PropertyType,value),null);
 }
 static IEnumerable<DependencyObject> Tree(DependencyObject e){
  yield return e;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(e);i++)
   foreach(var child in Tree(VisualTreeHelper.GetChild(e,i)))yield return child;
 }
 static void Press(string caption){
  controlKey=caption;
  w.UpdateLayout();var b=Tree(w).OfType<Button>().FirstOrDefault(x=>x.IsVisible&&(x.Name==caption||Object.Equals(x.Content,caption)||System.Windows.Automation.AutomationProperties.GetName(x)==caption));
  if(b==null)throw new InvalidOperationException("Missing visible button: "+caption);
  b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
 }
 static void Save(FrameworkElement element,string name){
  stage="frame-"+name;controlKey="none";
  w.UpdateLayout();element.UpdateLayout();
  if(element.ActualWidth<1||element.ActualHeight<1){
   w.Dispatcher.Invoke(DispatcherPriority.Loaded,new Action(()=>{}));
   element.UpdateLayout();
   if(element.ActualWidth<1||element.ActualHeight<1){
    File.AppendAllText("missing-states.log",name+" has no rendered surface"+Environment.NewLine);return;
   }
  }
  var bmp=new RenderTargetBitmap((int)element.ActualWidth,(int)element.ActualHeight,96,96,PixelFormats.Pbgra32);
  var backdrop=new DrawingVisual();
  using(var drawing=backdrop.RenderOpen())drawing.DrawRectangle(w.Background,null,new Rect(0,0,element.ActualWidth,element.ActualHeight));
  bmp.Render(backdrop);bmp.Render(element);var png=new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create("native-"+name+".png"))png.Save(stream);
 }
 static void Snap(string name){w.UpdateLayout();ReviewViewport.Check(w,"native-"+name);Save((FrameworkElement)w.Content,name);}
 static void View(string page,string name){stage="view-"+name;controlKey="none";Call("ShowView",page);Snap(name);}
 static object Fact(string label,long value,long previous){return new{label,value,previous,delta=((value-previous)*1d/previous).ToString("+0.0%;-0.0%;0.0%")};}
 static object Project(bool first,long now){
  string metric=first?"访问次数":"播放次数";
  int[] values=first?new[]{31,42,36,53,45,61,48}:new[]{240,310,285,420,335,466,354};
  object[] slices=first?new[]{Fact("直接",145,1),Fact("搜索",101,1),Fact("分享",70,1)}:new[]{Fact("推荐",1311,1),Fact("关注",680,1),Fact("搜索",419,1)};
  var facts=first?new[]{Fact(metric,316,244),Fact("访问人数",128,117),Fact("新增用户",42,36),Fact("回访用户",86,81),Fact("订单数",39,28),Fact("支付订单",32,26),Fact("退款订单",2,3)}:
   new[]{Fact(metric,2410,2100),Fact("发布作品",8,6),Fact("观看人数",1090,827),Fact("完播次数",924,850),Fact("分享次数",123,102),Fact("评论次数",38,43),Fact("新增关注",42,27)};
  return new{id=first?"p1":"p2",title=first?"项目 1":"项目 2",draft_scope="1",
   operations=new{asOf=now-600,expires=now+300,period="近7天",comparison="前7天",
    metrics=facts.Concat(Enumerable.Range(1,5).Select(i=>Fact("分项 "+i,i,1))).ToArray(),
    trend=new{metric,points=values.Select((x,i)=>Fact("第"+(i+1)+"天",x,1)).ToArray()},
    composition=new{metric,points=slices},insights=new[]{first?"订单数从 28 增至 39（+39.3%）":"新增关注从 27 增至 42（+55.6%）"}}};
 }
 static Delegate Fixture(string name,object data){
  Type t=kind.GetNestedType(name,BindingFlags.NonPublic);
  var read=typeof(System.Threading.Tasks.Task).GetMethod("FromResult").MakeGenericMethod(t);
  return Expression.Lambda(Expression.Call(read,Expression.Constant(ConvertValue(t,data),t))).Compile();
 }
 static Array Projects(object source,bool empty,bool single=false){
  long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
  var projections=empty?new object[0]:single?new[]{Project(true,now)}:new[]{Project(true,now),Project(false,now)};
  if(single)projections[0]=new{id="p1",title="示例项目",draft_scope="1",operations=new{asOf=now-600,expires=now+300,period="近七天 · 示例数据",metrics=new[]{new{label="项目任务",value=24,previous=19},new{label="已交付",value=16,previous=14},new{label="待处理",value=8,previous=5}},insights=new[]{"两项任务等候反馈。"}}};
  var dispatch=new{isExample=true,expires=now+300,asOf=now-30,
   tasks=new object[]{new{side="issued",title="内容审核",state="RUNNING",zone="客户专用区",counterparty="协作方 A",
    blocks=new[]{new{title="核对素材",state="SUCCESS"},new{title="复核文案",state="RUNNING"}}},new{side="accepted",title="字幕校对",state="READY"}},
   agents=new[]{new{name="校对助手",state="IDLE"}}};
  Property(source,"Applications",new{projects=projections,sources=new{projects="ready",custom="ready",purchases="ready",trials="ready"},custom=new object[0],purchases=single?new object[]{new{title="示例系统",key="sample",kind="system",expires=now+3600}}:new object[0],trials=new object[0],dispatch});
  Property(source,"Settings",new[]{new{group="backup",capability="backup",stamp="preview",history=new[]{new{name="交付清单.pdf",completed="2026-12-26 10:30",result="已完成"},new{name="验收记录.docx",completed="2026-12-25 16:15",result="已完成"}},uses=new[]{new{project="p1",required=1}},choices=new[]{new{id="offline",label="示例项目 · 交付文件夹"}}}});
  var type=kind.GetNestedType("Feature",BindingFlags.NonPublic);var rows=Array.CreateInstance(type,empty?0:single?2:4);
  for(int i=0;i<rows.Length;i++)rows.SetValue(Activator.CreateInstance(type,new object[]{"p"+(1+i/2),"1",i%2==0?"edit":"review",single?"示例项目":"项目 "+(1+i/2),"内容创作",i%2==0?"编辑正文":"审校记录"}),i);
  var check=Expression.Lambda(typeof(Func<,>).MakeGenericType(type,typeof(bool)),Expression.Constant(true),Expression.Parameter(type,"row")).Compile();
  Call("SetProjects","isolated","offline","review",rows,check);return rows;
 }
 [STAThread] static int Main(string[] args){
  try{
   if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 9;
   foreach(string prefix in new[]{"http","https"})if(!System.Net.WebRequest.RegisterPrefix(prefix+"://",new ArtifactReview()))return 10;
   var app=new Application();kind=Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("Workspace",true);
   w=(Window)Activator.CreateInstance(kind,true);w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-6000;w.Top=-5000;
   w.ShowInTaskbar=false;w.ShowActivated=false;Set("useStandaloneLogin",true);
   Call("ShowLogin");w.Show();ReviewViewport.Set(w,1260,760);Snap("01");ReviewViewport.Set(w,852,602);Snap("01-small");ReviewViewport.Set(w,1260,760);
   Press("用户协议");Snap("01-terms");Press("×");Press("隐私政策");Snap("01-privacy");Press("×");
   Press("LoginSubmit");Snap("01-error");Press("Join");Snap("01-register");Press("返回登录");Press("Forgot");Snap("01-forgot");Press("返回登录");
   Set("useStandaloneLogin",false);
   var source=Activator.CreateInstance(kind.GetNestedType("CenterSession",BindingFlags.NonPublic),true);
   Property(source,"Label","示例账号");Set("session",source);
   ReviewViewport.Set(w,1260,835);var rows=Projects(source,false);
   var general=Tuple.Create("","");
   var discussion=Call("CreateChat",general,"示例项目");
   discussion.GetType().GetField("Title",Flags).SetValue(discussion,"项目讨论（示例）");
   discussion.GetType().GetField("GroupChat",Flags).SetValue(discussion,true);
   Call("SelectChat",Call("CreateChat",general,""));Snap("03");ReviewViewport.Set(w,1260,844);Snap("03-tall");ReviewViewport.Set(w,852,602);Snap("03-small");
   var reward=Tree(w).OfType<Button>().Single(x=>x.IsVisible&&x.Name=="FindReward");
   var compactRules=Tree(reward).OfType<TextBlock>().Where(x=>x.IsVisible).Select(x=>x.Text).ToArray();
   if(!compactRules.Contains("2 点生态权益值 · 50 元券")||!compactRules.Contains("最多抵 50% · 上限 ¥50")||!compactRules.Contains("30 天有效 · 限用 1 次"))throw new Exception("Missing narrow reward terms");
   Press("FindReward");Snap("03-small-feedback");
   ReviewViewport.Set(w,1260,835);
   Snap("03-reward-wide");Press("RewardClose");w.UpdateLayout();rows=Projects(source,false,true);
   var labels=(Dictionary<string,string>)Field("labels");
   var links=(Dictionary<string,Button>)Field("links");
   links[labels["assistant"]].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Snap("02-empty");
   var thread=Field("chatThread");
   Property(thread,"MemberLabels",new[]{"我  已加入 · 12月23日 14:00","林晓  已加入 · 12月23日 14:01","周宁  已加入 · 12月23日 14:02"});
   Property(thread,"PendingMemberLabels",new[]{"陈晨  待加入 · 12月23日 14:01 已邀请"});
   Property(thread,"PastMemberLabels",new[]{"许言  已离开 · 12月22日 16:15"});
   Call("DrawMessages");Snap("02");ReviewViewport.Set(w,1260,844);Snap("02-tall");ReviewViewport.Set(w,1260,835);Press("查看更多");Snap("02-more");Press("收起");
   Property(thread,"MemberLabels",null);Call("DrawMessages");
   var language=(ComboBox)Field("languages");language.IsDropDownOpen=true;w.UpdateLayout();Snap("09");
   var popup=(ListBox)Field("languageList");
   if(popup==null||!popup.IsVisible||popup.Items.Count!=21)throw new Exception("language choices");
   var anchor=popup.TranslatePoint(new Point(0,0),(FrameworkElement)w.Content);
   File.WriteAllText("language-position.txt","x="+anchor.X+" y="+anchor.Y+" width="+popup.ActualWidth+" height="+popup.ActualHeight);
   popup.ScrollIntoView(popup.Items[20]);Snap("09-scroll");
   language.IsDropDownOpen=false;Snap("09-return");language.IsDropDownOpen=true;Snap("09-reopen");language.IsDropDownOpen=false;language.SelectedIndex=1;Snap("10");language.SelectedIndex=0;
   foreach(string key in new[]{"conversation","displayed"}){
    var messages=(IList<string>)Field(key);messages.Clear();messages.Add("你好");messages.Add("你好，请说说你的目标。");
   }
   Call("DrawMessages");Snap("02-reply");Call("ClearChatView");
   View("工作台","03-chat");rows=Projects(source,false,true);Snap("18-workbench");Call("ShowView","我的应用");var section=((Dictionary<string,Expander>)Field("sections"))["p1"];section.IsExpanded=true;
   ((Expander)((StackPanel)section.Content).Children[0]).IsExpanded=true;Snap("18");ReviewViewport.Set(w,1260,844);Snap("18-tall");ReviewViewport.Set(w,1260,835);Call("OpenFeature",rows.GetValue(0));Snap("19");
   long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
   var statement=new{couponReceivedFen=600000,couponSpentFen=0,couponExpiredFen=0,cnyPerUsdt=6.75m,quoteExpires=now+1800,storedUsdt=0,earningsFen=0,earningsUsdt=0,entries=new[]{
    new{at=now-100,kind="流水",title="退款退回",reference="SR-1002",amount="+¥30.00",status="已冲回"},
    new{at=now-200,kind="流水",title="微信提现",reference="TX-1001",amount="−¥12.00",status="已到账"},
    new{at=now-300,kind="流水",title="充值入账",reference="CZ-1001",amount="+¥100.00",status="已到账"},
    new{at=now-400,kind="流水",title="服务包抵扣",reference="FW-1001",amount="−¥30.00",status="已抵扣"},
    new{at=now-500,kind="订单",title="服务包购买",reference="FW-1001",amount="实付 ¥20 · 到账 ¥100",status="已完成"},
    new{at=now-600,kind="订单",title="储值充值",reference="CZ-1001",amount="¥100.00",status="已完成"}}};
   var state=ConvertValue(kind.GetField("balance",Flags).FieldType,new{verifiedOwner=true,statement,storedWallet=new{currency="CNY",availableBalance=19800},
    coupon=new{currency="CNY",remainingFen=100000,remainingUses=5,expires=now+86400,usable=true},
    invitationCoupons=new{faceFen=10000,count=50,nextExpiry=now+86400},
    servicePacks=new{currency="CNY",lots=new object[0],availableFen=0,remainingPacks=100,offer=new{faceFen=10000,scope="platform",availablePacks=100,unitFen=2000,ecvPerPack=1,maxPacks=100}}});
   Set("balance",state);View(labels["wallet"],"06");
   var dates=Tree(w).OfType<DatePicker>().Where(x=>x.IsVisible).ToArray();
   if(dates.Length!=2||dates.Any(x=>x.SelectedDate.HasValue))throw new Exception("Wallet date defaults");
   for(int d=0;d<dates.Length;d++){
    var date=dates[d];date.ApplyTemplate();
    var button=(Button)date.Template.FindName("PART_Button",date);
    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    var datePopup=(System.Windows.Controls.Primitives.Popup)date.Template.FindName("PART_Popup",date);
    if(!date.IsDropDownOpen||datePopup==null||!(datePopup.Child is FrameworkElement))throw new Exception("Wallet calendar did not open");
    var calendar=(FrameworkElement)datePopup.Child; calendar.UpdateLayout(); if(calendar.ActualWidth<1||calendar.ActualHeight<1){calendar.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity)); calendar.Arrange(new Rect(calendar.DesiredSize));} Save(calendar,"06-calendar-"+d); var dateLocation=date.TranslatePoint(new Point(0,0),(FrameworkElement)w.Content); File.AppendAllText("calendar-origins.txt",d+":"+dateLocation.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+date.IsDropDownOpen+Environment.NewLine); Snap("06-calendar-owner-"+d);
    date.SelectedDate=DateTime.Today.AddDays(d-1);date.IsDropDownOpen=false;
   }
   Snap("06-date-selected");Press("清除");
   if(dates.Any(x=>x.SelectedDate.HasValue))throw new Exception("Wallet date clear");
   Snap("06-date-cleared");ReviewViewport.Set(w,1260,844);Snap("06-tall");ReviewViewport.Set(w,1260,835);((ScrollViewer)Field("scroll")).ScrollToEnd();Snap("06-records");Set("balance",null);View(labels["eco"],"07");View(labels["settings"],"21");Snap("11-settings-context");ReviewViewport.Set(w,852,602);Snap("21-narrow");var compact=Tree(w).OfType<ComboBox>().First(x=>x!=language&&x.IsVisible);compact.SelectedIndex=1;Snap("21-narrow-selected");compact.SelectedIndex=0;Snap("21-narrow-returned");ReviewViewport.Set(w,1260,835);
   // The opinions panel belongs to Settings. The workbench reward dialog is a separate route.
   w.UpdateLayout();
   var feedbackSection=(Expander)Field("feedbackPane");
   var settingsView=(ScrollViewer)Field("scroll");
   if(!feedbackSection.IsVisible||feedbackSection.IsExpanded)throw new Exception("Unexpected initial feedback state");
   var feedbackToggle=(System.Windows.Controls.Primitives.ToggleButton)feedbackSection.Template.FindName("Toggle",feedbackSection);
   var feedbackPeer=new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(feedbackToggle);
   var toggleProvider=(System.Windows.Automation.Provider.IToggleProvider)feedbackPeer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
   var initialOffset=settingsView.VerticalOffset;
   Snap("21-feedback-before");
   toggleProvider.Toggle();w.UpdateLayout();
   if(!feedbackSection.IsExpanded||!Tree(feedbackSection).OfType<TextBox>().Any(t=>t.IsVisible&&t.AcceptsReturn))
    throw new Exception("Opinions input did not open in Settings");
   Snap("21-feedback");settingsView.ScrollToEnd();w.UpdateLayout();Snap("21-feedback-bottom");
   toggleProvider.Toggle();settingsView.ScrollToVerticalOffset(initialOffset);w.UpdateLayout();
   if(feedbackSection.IsExpanded||!Object.ReferenceEquals(feedbackSection,Field("feedbackPane"))||
      Math.Abs(initialOffset-settingsView.VerticalOffset)>.1)throw new Exception("Settings return state changed");
   Snap("21-feedback-returned");
   foreach(var dialog in new[]{"修改密码","忘记密码","退出登录"}){
    Press(dialog);Snap(dialog=="修改密码"?"21-change":dialog=="忘记密码"?"21-reset":"21-logout");
    Press("取消");
   }
   Set("session",source);View(labels["settings"],"21-restored");
   var target=Tree(w).OfType<ComboBox>().FirstOrDefault(x=>x.IsVisible&&Object.Equals(x.Tag,"BackupTarget"));
   if(target!=null){
   var backupFrame=Tree(w).OfType<Border>().Where(b=>b.IsAncestorOf(target)&&
          Tree(b).OfType<Button>().Any(button=>Equals(button.Content,"确认备份目标"))).LastOrDefault();
   target.BringIntoView();w.UpdateLayout();
   if(backupFrame!=null)Save(backupFrame,"11-component");
   Snap("21-backup-visible");
   target.Focus();target.IsDropDownOpen=true;target.UpdateLayout();
   var dropdown=(System.Windows.Controls.Primitives.Popup)target.Template.FindName("PART_Popup",target);
   var surface=(FrameworkElement)dropdown.Child;
   for(int turn=0;turn<40 && (!surface.IsVisible||surface.ActualWidth<1||surface.ActualHeight<1);turn++){
    var frame=new DispatcherFrame();
    var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
    timer.Tick+=(sender,evt)=>{timer.Stop();frame.Continue=false;};
    timer.Start();Dispatcher.PushFrame(frame);surface.UpdateLayout();
   }
   File.WriteAllText("backup-popup.txt","visible="+surface.IsVisible+" opened="+dropdown.IsOpen+" size="+surface.ActualWidth+"x"+surface.ActualHeight+" count="+target.Items.Count);
   if(dropdown.IsOpen&&surface.IsVisible&&target.Items.Count==2)Save(surface,"21-backup-options");
   target.IsDropDownOpen=false;target.SelectedIndex=1;if(target.SelectedIndex!=1)throw new Exception("Backup target selection");Snap("21-target-selected");if(backupFrame!=null)Save(backupFrame,"11-component-selected");
   target.SelectedIndex=0;Snap("21-returned");if(backupFrame!=null)Save(backupFrame,"11-component-returned");
   }else File.WriteAllText("missing-target-picker.txt","No visible extra picker in this fixture");
   View("任务调度中心","04");
   var area=(FrameworkElement)w.Content;
   ReviewViewport.Set(w,1260,910);
   if(Math.Abs(area.ActualHeight-910)<1)Snap("04-910");
   else File.WriteAllText("height-limit.txt",area.ActualHeight.ToString());
   ReviewViewport.Set(w,1260,844);Snap("04-tall");ReviewViewport.Set(w,1260,835);
   Press("＋");Snap("04-zoom");Press("⟳");Snap("04-reset");
   Press("Ⅱ 暂停");Snap("04-pause");Press("继续");ReviewViewport.Set(w,1260,836);Set("session",source);Call("DispatchTabs",true);Snap("05");ReviewViewport.Set(w,1260,835);
   View("经营助手","14");View(labels["benefits"],"20");Set("session",source);Set("balance",state);View("个性化服务","22");
   var money=Tree(w).OfType<RadioButton>().First(x=>x.IsVisible&&x.Content.ToString().Contains("USDT"));
   money.IsChecked=true;Snap("22-usdt");
   Tree(w).OfType<RadioButton>().First(x=>x.IsVisible&&x.Content.ToString().StartsWith("人民币")).IsChecked=true;
   foreach(string tab in new[]{"更换电脑版图标","更换 App 版面颜色","更换电脑版颜色","隐藏左侧导航"}){
    Press(tab);Snap(tab=="隐藏左侧导航"?"23":"22-"+tab);
    if(tab=="隐藏左侧导航"){
     var fields=Tree(w).OfType<CheckBox>().Where(x=>x.IsVisible).ToArray();
     var work=Tree(w).OfType<Grid>().First(x=>x.Name=="NavigationPreviewBody");
     var pay=Tree(w).OfType<Button>().Single(x=>x.Name=="NavigationPurchase");
     var radios=Tree(w).OfType<RadioButton>().Where(x=>x.IsVisible).ToArray();
     Action<int> assertSelection=quantity=>{
      w.UpdateLayout();string first="人民币 ¥"+(quantity*9.90m).ToString("0.00"),second=(quantity*9.90m/6.75m).ToString("0.00")+" USDT";
      string row=String.Join("|",radios.Select(x=>x.Content.ToString()));
      File.AppendAllText("navigation-amounts.log",quantity+" "+row+" "+pay.IsEnabled+Environment.NewLine);
      File.AppendAllText("navigation-heights.log",quantity+" "+work.ActualHeight+Environment.NewLine);
      if(work.ActualHeight<244.5)throw new Exception("Preview collapsed");
      if(fields.Length!=6||row!=first+"|"+second||pay.IsEnabled!=(quantity!=0))throw new Exception("Navigation totals "+row);
     };
     assertSelection(0);
     // The P18 exercise expanded the project. Reproduce P23's separate, collapsed
     // reference through the original disclosure control without changing the app.
     var project=((Dictionary<string,Expander>)Field("sections"))["p1"];
     bool expanded=project.IsExpanded;
     var toggle=Tree(project).OfType<System.Windows.Controls.Primitives.ToggleButton>()
        .First(x=>x.Name=="Toggle"&&x.IsVisible);
     var automation=new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(toggle);
     var togglePattern=(System.Windows.Automation.Provider.IToggleProvider)
        automation.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
     try{
      if(expanded)togglePattern.Toggle();
      w.UpdateLayout();
      if(project.IsExpanded||!project.IsVisible||fields.Any(x=>x.IsChecked==true))throw new Exception("P23 precondition");
      assertSelection(0);Snap("23-zero-project-closed");
     }finally{
      if(project.IsExpanded!=expanded)togglePattern.Toggle();
      w.UpdateLayout();
     }
     if(project.IsExpanded!=expanded)throw new Exception("P23 project state restoration");
     assertSelection(0);fields[0].IsChecked=true;Snap("23-selected");assertSelection(1);ReviewViewport.Set(w,852,602);Snap("23-narrow");assertSelection(1);((ScrollViewer)Field("scroll")).ScrollToEnd();Snap("23-end");((ScrollViewer)Field("scroll")).ScrollToTop();ReviewViewport.Set(w,1260,835);Snap("23-restored");assertSelection(1);
     foreach(var option in fields)option.IsChecked=true;Snap("23-all");assertSelection(6);
     foreach(var option in fields)option.IsChecked=false;Snap("23-clear");assertSelection(0);
    }else if(tab.Contains("颜色")){
     var palette=Tree(w).OfType<ComboBox>().Single(x=>x.IsVisible&&x.Name.EndsWith("Palette"));
     var sample=Tree(w).OfType<Border>().Single(x=>x.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(x).EndsWith("完整配色预览"));
     string tag=tab.Contains("App")?"mobile":"desktop";
     if(sample.ActualWidth!=(tag=="mobile"?205:720)||sample.ActualHeight!=(tag=="mobile"?365:450)){
      File.AppendAllText("sample-sizes.log",tag+" "+sample.ActualWidth+" "+sample.ActualHeight+Environment.NewLine);
      if(sample.ActualWidth<200||sample.ActualHeight<350)throw new Exception("Color preview size");
     }
     palette.SelectedIndex=2;Snap("22-"+tag+"-green");
     if(((SolidColorBrush)sample.Background).Color.ToString()!="#FFEEF8EF")throw new Exception("Color change");
     Press("恢复原版（免费）");Snap("22-"+tag+"-restored");
     var confirmation=Tree(w).OfType<TextBlock>().First(t=>t.IsVisible&&t.Text=="已恢复原版预览");
     var scroller=(ScrollViewer)Field("scroll");
     double firstY=confirmation.TranslatePoint(new Point(0,0),scroller).Y;
     if(firstY<0||firstY+10>scroller.ActualHeight-scroller.Padding.Bottom||scroller.VerticalOffset!=0)throw new Exception("Restoration below fold");
     File.AppendAllText("restore-first-screen.log",tag+" "+firstY+" "+confirmation.ActualHeight+" "+scroller.ActualHeight+" "+scroller.VerticalOffset+Environment.NewLine);
     if(!Tree(w).OfType<TextBlock>().Any(t=>t.IsVisible&&t.Text=="已恢复原版预览"))throw new Exception("No reset message");
     if(palette.SelectedIndex!=0||((SolidColorBrush)sample.Background).Color.ToString()!="#FFF1F6FC")throw new Exception("Color restoration");
    }
   }
   Set("balance",state);View("玄钧AI新服务包","08");Press("USDT");Snap("08-usdt");Press("人民币");Press("1 份");Snap("24");Press("10 份");Snap("24-ten");Set("balance",null);
   Projects(source,true);View("工作台","12");ReviewViewport.Set(w,1260,844);Snap("12-tall");ReviewViewport.Set(w,1260,835);((ScrollViewer)Field("scroll")).ScrollToEnd();Snap("12-bottom");View("我的应用","17");View("桌面工具","16");
   var listing=Fixture("MarketResponse",new{listings=new[]{new{id="local-a",provider="阿里云",model="Qwen2.5",currency="CNY",amount=1200,displayName="云秀算力"},new{id="local-b",provider="DeepSeek",model="DeepSeek-V3",currency="CNY",amount=2800,displayName="星河算力"}}});
   Call("RenderView","任务协作",null,listing);Snap("13");Call("RenderView","任务协作",null,Fixture("MarketResponse",new{listings=new object[0]}));Snap("13-empty");Call("RenderView","任务协作",null,listing);Snap("13-returned");
   Press("＋ 发布 Token");Snap("13-token");Call("RenderView","任务协作",null,listing);Press("＋ 发布任务");Snap("13-task");
   var products=(string[][])Field("products");
   var catalog=Fixture("Catalog",new{revision=0,items=products.Select(x=>new{key=x[0],listed=true}).ToArray()});
   Call("RenderView","功能超市",catalog,null);Snap("15");
   var catalogScroll=(ScrollViewer)Field("scroll");
   catalogScroll.ScrollToEnd();w.UpdateLayout();
   if(catalogScroll.VerticalOffset<=0)throw new Exception("Catalog lost scrolling");
   Snap("15-bottom");catalogScroll.ScrollToTop();w.UpdateLayout();
   Snap("15-returned");if(catalogScroll.VerticalOffset!=0)throw new Exception("Catalog did not return to top");
   var usage=Tree(w).OfType<Button>().First(b=>b.Name=="UsageTerms");
   var detailPanel=(Panel)usage.Parent;
   var terms=(FrameworkElement)detailPanel.Children[detailPanel.Children.IndexOf(usage)+1];
   if(terms.Visibility!=Visibility.Collapsed)throw new Exception("Catalog disclosure default");
   Press("UsageTerms");Snap("15-detail");
   if(terms.Visibility!=Visibility.Visible)throw new Exception("Catalog disclosure did not open");
   Press("UsageTerms");Snap("15-detail-closed");
   if(terms.Visibility!=Visibility.Collapsed)throw new Exception("Catalog disclosure did not close");
   Call("ForgetAccount",false);View("任务协作","13-guest");
   w.Close();return 0;
  }catch(Exception error){var failure=error.GetBaseException();
   File.WriteAllText("first-error.json",new JavaScriptSerializer().Serialize(new {stage=stage,control=controlKey,type=failure.GetType().Name}));return 1;}
 }
}
