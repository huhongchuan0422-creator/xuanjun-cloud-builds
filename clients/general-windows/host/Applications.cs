using System;
using System.Collections.Generic;
using System.Windows.Controls;

partial class Workspace{
 StackPanel applicationsPanel;
 long appExpiry;
 static bool SourceReady(CenterSession.ProjectList view,string key){
  string state;
  return view!=null&&view.sources!=null&&view.sources.TryGetValue(key,out state)&&state=="ready";
 }
 void ApplicationList(){
  applicationsPanel=new StackPanel();
  panel.Children.Add(applicationsPanel);
  DrawApplications();
 }
 void DrawApplications(){
  appExpiry=0;
  if(applicationsPanel==null)return;
  applicationsPanel.Children.Clear();
  var view=session==null?null:session.Applications;
  if(view==null)return;
  var lines=new List<string>();
  var keys=new HashSet<string>();
  if(SourceReady(view,"projects")&&view.projects!=null)
   foreach(var project in view.projects)keys.Add("project:"+project.id);
  if(SourceReady(view,"custom")&&view.custom!=null)
   foreach(var x in view.custom){
    if(x==null||x.role!="OWNER"||String.IsNullOrWhiteSpace(x.id)||String.IsNullOrWhiteSpace(x.title)||!keys.Add("project:"+x.id))continue;
    lines.Add("定制项目 · "+x.title);
   }
  if(SourceReady(view,"purchases")&&view.purchases!=null)
   foreach(var x in view.purchases){
    if(x==null||(x.kind!="system"&&x.kind!="module")||String.IsNullOrWhiteSpace(x.key)||String.IsNullOrWhiteSpace(x.title)
     ||x.expires<=Now()||x.expires>=253401000000L||!keys.Add("app:"+x.key))continue;
    lines.Add((x.kind=="system"?"已购系统":"已购模块")+" · "+x.title+" · "+Beijing(x.expires)+" 到期");
    if(appExpiry==0||x.expires<appExpiry)appExpiry=x.expires;
   }
  if(SourceReady(view,"trials")&&view.trials!=null)
   foreach(var x in view.trials){
    if(x==null||x.key!="geo"||!keys.Add("app:geo"))continue;
    lines.Add("体验权限 · GEO 系统");
   }
  if(lines.Count==0){
   if(currentView=="我的应用"&&(!SourceReady(view,"custom")||!SourceReady(view,"purchases")||!SourceReady(view,"trials")||keys.Count>0))applicationsPanel.Children.Add(Text(
     SourceReady(view,"custom")&&SourceReady(view,"purchases")&&SourceReady(view,"trials")?
     "暂无其他应用。":"部分应用清单暂不可用，请稍后刷新。",14));
   return;
  }
  Accent(Card(Translate("我的应用"),String.Join(Environment.NewLine,lines),applicationsPanel),"#0759c7");
 }
}
