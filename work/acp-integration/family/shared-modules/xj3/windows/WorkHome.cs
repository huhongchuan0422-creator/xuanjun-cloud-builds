using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
partial class Workspace {
 StackPanel workHome;
 long workExpiry;
 bool HasOperations(){
  var data=session==null?null:session.Applications;
  return data!=null&&data.projects!=null&&data.projects.Any(x=>x.operations!=null&&x.operations.expires>Now());
 }
 void WorkHome(){
  workHome=new StackPanel();panel.Children.Add(workHome);DrawWork();
 }
 void DrawWorkPending(string status,bool canRefresh=true){
  workExpiry=0;landingOrbit=null;workHome.Children.Clear();
  AddWorkProjectStatus(status,canRefresh);
 }
 void AddWorkProjectStatus(string status,bool canRefresh){
  var row=Card(Translate("我的项目"),ProjectOverviewText(status),workHome);
  if(!canRefresh)return;
  AddProjectRetry((StackPanel)row.Child);
 }
 void DrawWork(){
  if(workHome==null||session==null||active!=null||(currentView!="工作台"&&currentView!="我的应用"))return;
  workExpiry=0;landingOrbit=null;workHome.Children.Clear();ScaleSettingsPage();
  if(currentView=="工作台")scroll.Padding=new Thickness(0,10,16,10);
  var view=session.Applications;
  if(view==null){
   if(currentView=="工作台")DrawWorkPending(projectHint);
   else workHome.Children.Add(Text(ProjectOverviewText(projectHint)));
   return;
  }
  long epoch=generation;
  var rows=view.projects??new CenterSession.Row[0];
  bool overview=currentView=="我的应用";
  bool projectsReady=SourceReady(view,"projects");
  if(!overview&&!projectsReady)AddWorkProjectStatus(projectHint,true);
  if(overview){
   scroll.MaxHeight=666;
   scroll.VerticalAlignment=VerticalAlignment.Top;
   scroll.Margin=new Thickness(0,0,13,0);scroll.Padding=new Thickness(24,18,27,20);SetSurface("#f3f7fd");
  }
  var systems=new UniformGrid{Columns=1,Margin=overview?new Thickness(-2,0,1,0):new Thickness(-8,0,0,0)};
  var pending=new StackPanel();
  var featuresByProject=featureButtons.Keys.ToLookup(f=>Tuple.Create(f.Project,f.Revision));
  foreach(var p in rows){
   var feature=featuresByProject[Tuple.Create(p.id,p.draft_scope)].FirstOrDefault();
   if(feature==null)continue;
   var op=p.operations;
   bool live=op!=null&&op.expires>Now();
   var box=new StackPanel();
   var header=new DockPanel();
   var go=Primary(live?"进入项目":"继续工作",()=>{
    if(epoch!=generation||session==null||!featureButtons.ContainsKey(feature))return;
    Feature last;OpenFeature(lastFeature.TryGetValue(feature.Project,out last)?last:feature);
   });
   go.MinHeight=37.5;go.Margin=new Thickness(4,6.5,5,2.5);go.Padding=new Thickness(13.5,5,13.5,5);
   if(overview){go.VerticalAlignment=VerticalAlignment.Top;go.Margin=new Thickness(0,-5,0,0);go.Template=FlatLoginButton;go.Background=Brushes.White;go.Foreground=Ink("#0759c7");go.MinHeight=38;go.Padding=new Thickness(14,5,14,5);}
   Add(header,go,Dock.Right);
   var names=new StackPanel();
   var projectTitle=Text(p.title,overview?17:20,true);
   if(!overview&&live){
    projectTitle.FontSize=16;
    projectTitle.Margin=new Thickness(4,4,4,5.5);
   }
   names.Children.Add(projectTitle);
   header.Children.Add(names);
   box.Children.Add(header);
   if(live){
    if(workExpiry==0||workExpiry>op.expires)workExpiry=op.expires;
    if(op.metrics!=null&&op.metrics.Length>0&&op.asOf>0&&op.asOf<=Now()){
     var period=Text(op.period+(op.comparison==null?"":" 对比"+op.comparison)+(overview?" · 更新于 "+Beijing(op.asOf):" · "+Beijing(op.asOf).Replace(" 北京时间","")+" 更新"));
     period.ToolTip="北京时间";
     period.Margin=new Thickness(4,overview?15:0,4,5);names.Children.Add(period);
     var facts=new UniformGrid{Columns=3};
     if(!overview)facts.Margin=new Thickness(0,0,3.2,0);
     int start=op.trend!=null&&op.trend.points.Length>1&&op.trend.metric==op.metrics[0].label?1:0;
     foreach(var m in op.metrics.Skip(start).Take(7-start)){
      var cell=new StackPanel();cell.Children.Add(Text(m.label,14));
      var amounts=new WrapPanel();
      var number=SizedText(m.value.ToString("N0"),overview?18:17,true);
      if(overview){number.Foreground=Ink("#2056df");number.Margin=new Thickness(4,7,4,6);}
      else number.Margin=new Thickness(4,1,4,6);
      amounts.Children.Add(number);
      if(m.delta!=null){var delta=ChangeBadge(m);if(!overview)delta.Margin=new Thickness(2,0,0,4);amounts.Children.Add(delta);}
      if(m.previous.HasValue)cell.ToolTip=op.comparison+" · "+m.previous;
      cell.Children.Add(amounts);
      facts.Children.Add(new Border{Background=Ink("#f1f6fc"),Padding=new Thickness(7,7,7,7),Margin=new Thickness(3),CornerRadius=new CornerRadius(10),Child=cell});
     }
     box.Children.Add(facts);Analytics(box,op,systems.Children.Count%2==1,overview);
     if(op.metrics.Length>7){
      var more=new StackPanel();
      foreach(var m in op.metrics.Skip(7))more.Children.Add(Text(m.label+"    "+m.value.ToString("N0")+"    "+m.delta));
      box.Children.Add(new Expander{Header="查看其余 "+(op.metrics.Length-7)+" 项及分析",Content=more,Margin=new Thickness(3,9,3,0)});
     }
    }else box.Children.Add(Text("暂未取得运营数据"));
   }else box.Children.Add(Text(p.requirements>0?"已验收 "+p.accepted+" / "+p.requirements+" 项":feature.Area+" · "+feature.Name,14));
   var card=new Border{Child=box,Background=Brushes.White,BorderBrush=Ink("#dce8fb"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16),Padding=new Thickness(14,7,14,13),Margin=new Thickness(6)};
   if(overview){
    card.Padding=new Thickness(14,23,14,18);card.BorderThickness=new Thickness(0);card.Margin=new Thickness(5,6,5,6);
   }
   if(live)systems.Children.Add(card);else pending.Children.Add(card);
  }
  int count=systems.Children.Count;
  if(count>0){
   systems.SizeChanged+=(s,e)=>{
    int columns=count==1||systems.ActualWidth<904?1:count==2||count==4||systems.ActualWidth<1356?2:3;
    if(systems.Columns!=columns)systems.Columns=columns;
   };
   workHome.Children.Add(systems);
  }
  if(pending.Children.Count>0){workHome.Children.Add(Text(Translate("我的项目"),18,true));workHome.Children.Add(pending);}
#if UNIFIED
  // Entitlements and trials belong to My Applications. Only real projects feed the dashboard.
  if(!overview){
   if(count==0&&pending.Children.Count==0&&projectsReady){
    scroll.MaxHeight=double.PositiveInfinity;scroll.Padding=new Thickness(0);SetSurface("#f1f6fc");
    Globe(true);
   }
   return;
  }
#endif
  Action<string,string> app=(name,kind)=>{
   var row=Card(name,kind,workHome);
   if(overview){row.Margin=new Thickness(3,5,5,6);row.Padding=new Thickness(14,14,14,25);row.BorderThickness=new Thickness(0);}
#if UNIFIED
   if(overview){((StackPanel)row.Child).Children.Add(Btn("返回工作台",()=>ShowView("工作台")));return;}
#endif
   ((StackPanel)row.Child).Children.Add(Btn("查看应用",()=>ShowView("我的应用")));
  };
  if(SourceReady(view,"custom")&&view.custom!=null)
   foreach(var x in view.custom)if(x!=null&&x.role=="OWNER"&&!rows.Any(r=>r.id==x.id))app(x.title,"定制项目");
  if(SourceReady(view,"purchases")&&view.purchases!=null)
   foreach(var x in view.purchases)if(x!=null&&x.expires>Now()&&(x.kind=="system"||x.kind=="module")){
#if UNIFIED
    if(String.IsNullOrWhiteSpace(x.key)||String.IsNullOrWhiteSpace(x.title)||x.expires>=253401000000L)continue;
    if(overview){
     var card=Card(x.title,(x.kind=="system"?"已购系统":"已购模块")+" · "+Beijing(x.expires)+" 到期",workHome);
     card.Margin=new Thickness(3,5,5,6);card.Padding=new Thickness(14,14,14,25);card.BorderThickness=new Thickness(0);
     AddUnifiedPurchaseAction((StackPanel)card.Child,x);
    }else
#endif
    app(x.title,x.kind=="system"?"已购系统":"已购模块");
    if(workExpiry==0||workExpiry>x.expires)workExpiry=x.expires;
   }
  if(SourceReady(view,"trials")&&view.trials!=null&&view.trials.Any(x=>x!=null&&x.key=="geo")){
#if UNIFIED
   var entitlement=CurrentGeoTrial();
   if(entitlement!=null){
    if(entitlement.expires>0&&(workExpiry==0||entitlement.expires<workExpiry))
     workExpiry=entitlement.expires;
    var trial=Card(GeoTrialView,WalletCopy("体验权限"),workHome);
    ((StackPanel)trial.Child).Children.Add(Btn("查看应用",OpenGeoTrial));
   }
#else
   app("GEO 系统","体验权限");
#endif
  }
  if(workHome.Children.Count==0&&currentView=="工作台"&&projectsReady){
   scroll.MaxHeight=double.PositiveInfinity;scroll.Padding=new Thickness(0);SetSurface("#f1f6fc");
   Globe(true);
  }
 }
}
