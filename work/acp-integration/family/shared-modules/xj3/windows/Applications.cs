using System;
using System.Collections.Generic;
using System.Windows.Controls;
#if UNIFIED
using System.Linq;
using System.Threading.Tasks;
#endif

partial class Workspace{
 StackPanel applicationsPanel;
 long appExpiry;
 static bool SourceReady(CenterSession.ProjectList view,string key){
  string state;
  return view!=null&&view.sources!=null&&view.sources.TryGetValue(key,out state)&&state=="ready";
 }
 void ApplicationList(){
  applicationsPanel=new StackPanel();
#if UNIFIED
  applicationsPanel.Tag=new Dictionary<Tuple<string,string,long>,PurchaseStatus>();
#endif
  panel.Children.Add(applicationsPanel);
  DrawApplications();
 }
#if UNIFIED
 const string GeoTrialView="GEO 系统";
 sealed partial class CenterSession {
  public sealed class GeoTrialProject {
   public string id{get;set;}public string tenant{get;set;}public string customer{get;set;}public string role{get;set;}
  }
  sealed class GeoTrialAccount {
   public string user_id{get;set;}public bool geo_only{get;set;}public bool geo_tab_ready{get;set;}
   public GeoTrialProject[] projects{get;set;}
  }
  public sealed class GeoTrialEntitlement {
   public bool enabled{get;set;}public string plan{get;set;}public long? quota{get;set;}public long? remaining{get;set;}
  }
  public sealed class GeoTrialBrand {public string name{get;set;}public string website{get;set;}}
  public sealed class GeoTrialSnapshot {
   public string project_id{get;set;}public string tenant_id{get;set;}public string customer_id{get;set;}
   public string connection{get;set;}public GeoTrialEntitlement entitlement{get;set;}public GeoTrialBrand brand{get;set;}
  }
  public GeoTrialSnapshot ReadGeoTrial(){
   var owner=Id;
   if(String.IsNullOrEmpty(owner)||String.IsNullOrEmpty(marketProof))return null;
   var profile=Call<GeoTrialAccount>("me");
   if(owner!=Id||profile==null||profile.user_id!=owner||!profile.geo_only||!profile.geo_tab_ready||
      profile.projects==null||profile.projects.Length!=1)return null;
   var project=profile.projects[0];
   if(project==null||project.role!="OWNER"||String.IsNullOrEmpty(project.id)||String.IsNullOrEmpty(project.tenant)||String.IsNullOrEmpty(project.customer))return null;
   var snapshot=Call<GeoTrialSnapshot>("geo/snapshot",new{project_id=project.id,tenant_id=project.tenant,customer_id=project.customer});
   if(owner!=Id||snapshot==null||snapshot.project_id!=project.id||snapshot.tenant_id!=project.tenant||
      snapshot.customer_id!=project.customer||snapshot.connection!="CONNECTED"||
      snapshot.entitlement==null||!snapshot.entitlement.enabled)return null;
   return snapshot;
  }
 }
 CenterSession.ProductEntry CurrentGeoTrial(){
  var owner=session;
  var view=owner==null?null:owner.Applications;
  if(account!=null||!SourceReady(view,"trials")||view.user_id!=owner.Id||view.trials==null)return null;
  var grants=view.trials.Where(item=>item!=null&&item.key=="geo").ToArray();
  return grants.Length==1&&(grants[0].expires==0||grants[0].expires>Now())?grants[0]:null;
 }
 bool HasGeoTrial(){return CurrentGeoTrial()!=null;}
 void OpenGeoTrial(){
  if(HasGeoTrial())ShowView(GeoTrialView);
 }
 void DrawGeoTrial(){
  var trial=CurrentGeoTrial();
  if(trial==null)return;
  appExpiry=trial.expires;
  var card=Card(GeoTrialView,WalletCopy("体验权限"));
  var body=(StackPanel)card.Child;
  var owner=session;
  var status=Text("正在读取 GEO 体验项目…",14);
  body.Children.Add(status);
  var details=new StackPanel();body.Children.Add(details);
  Button refresh=null;
  Action read=async()=>{
   if(!refresh.IsEnabled||owner!=session||account!=null||currentView!=GeoTrialView||!HasGeoTrial())return;
   refresh.IsEnabled=false;details.Children.Clear();status.Text="正在读取 GEO 体验项目…";
   CenterSession.GeoTrialSnapshot snapshot=null;
   try{snapshot=await Task.Run(()=>owner.ReadGeoTrial());}catch(Exception){}
   if(owner!=session||account!=null||currentView!=GeoTrialView||!card.IsLoaded||!HasGeoTrial())return;
   refresh.IsEnabled=true;
   status.Text=snapshot==null?"暂未能核实 GEO 体验项目，请重新读取。":"已核实 GEO 体验项目";
   if(snapshot==null)return;
   var grant=snapshot.entitlement;
   if(!String.IsNullOrWhiteSpace(grant.plan))details.Children.Add(Text(grant.plan,14));
   if(grant.quota.HasValue&&grant.remaining.HasValue&&grant.remaining>=0&&grant.quota>=grant.remaining)
    details.Children.Add(Text("剩余额度 · "+grant.remaining.Value+" / "+grant.quota.Value,14));
   if(snapshot.brand!=null){
    if(!String.IsNullOrWhiteSpace(snapshot.brand.name))details.Children.Add(Text("品牌 · "+snapshot.brand.name,14));
    if(!String.IsNullOrWhiteSpace(snapshot.brand.website))details.Children.Add(Text("网站 · "+snapshot.brand.website,14));
   }
  };
  refresh=Btn("重新读取",read);
  body.Children.Add(refresh);
  body.Children.Add(Btn(labels["benefits"],()=>{if(HasGeoTrial())ShowView(labels["benefits"]);}));
  System.Windows.RoutedEventHandler load=null;
  load=(s,e)=>{
   card.Loaded-=load;
   read();
  };
  card.Loaded+=load;
 }
 sealed class PurchaseStatus {
  public TextBlock label;
  public int attempt;
  public string notice;
 }
 void AddUnifiedPurchaseAction(StackPanel body,CenterSession.ProductEntry item){
  var owner=session;
  var view=owner.Applications;
  var row=SourceReady(view,"projects")&&view.projects!=null&&!String.IsNullOrWhiteSpace(item.project)
   ?view.projects.FirstOrDefault(p=>p.id==item.project&&p.revision==item.revision):null;
  var feature=row==null?null:featureButtons.Keys.FirstOrDefault(f=>f.Project==row.id&&f.Revision==row.draft_scope);
  var available=feature!=null&&authorized!=null&&authorized(feature);
  // Redrawing a purchase row during refresh must not lose the result of its pending check.
  var host=applicationsPanel;
  var states=(Dictionary<Tuple<string,string,long>,PurchaseStatus>)host.Tag;
  var key=Tuple.Create(item.key,item.project,item.revision);
  PurchaseStatus state;
  if(!available||!states.TryGetValue(key,out state))states[key]=state=new PurchaseStatus();
  var status=state.label=Text(available?state.notice??("项目 · "+row.title):"暂未取得项目授权。",14);
  var actions=new WrapPanel();
  Func<bool> current=()=>session==owner&&account==null&&owner.Applications==view&&
   currentView=="我的应用"&&active==null&&body.IsLoaded;
  if(available){
   Button enter=null;
   enter=Btn("进入项目",async()=>{
    if(!current()||item.expires<=Now())return;
    enter.IsEnabled=false;
    int attempt=++state.attempt;
    status.Text=state.notice="正在核对项目授权…";
    Action<string> refused=message=>{
     if(session==owner&&account==null&&applicationsPanel==host&&currentView=="我的应用"&&active==null&&
        state.attempt==attempt&&states[key]==state)state.label.Text=state.notice=message;
    };
    try{
     var allowed=await Task.Run(()=>owner.VerifyPaidProject(row,item.key));
     if(!allowed||item.expires<=Now()){
      refused("项目授权已变更，请刷新。");return;
     }
     if(!current()){
      refused("授权信息已刷新，请重新进入项目。");return;
     }
     state.notice=null;
     if(!featureButtons.ContainsKey(feature)||!authorized(feature)){
      refused("项目授权已变更，请刷新。");return;
     }
     Feature last;
     OpenFeature(lastFeature.TryGetValue(row.id,out last)&&featureButtons.ContainsKey(last)&&authorized(last)?last:feature);
     if(active!=null)panel.Children.Add(Btn("返回我的应用",()=>ShowView("我的应用")));
    }catch(CenterSession.Expired){if(session==owner)ForgetAccount();}
    catch(Exception){refused("未能确认项目授权，请刷新。");}
    finally{enter.IsEnabled=true;}
   });
   actions.Children.Add(enter);
  }
  actions.Children.Add(Btn("刷新授权",async()=>{if(current())await RefreshAccount();}));
  actions.Children.Add(Btn("查看订单",()=>{
   if(!current())return;
   ShowView(labels["wallet"]);ShowWalletPage(WalletPage.Orders);
  }));
  body.Children.Add(status);
  body.Children.Add(actions);
 }
#endif
 void DrawApplications(){
  appExpiry=0;
#if UNIFIED
  var trial=CurrentGeoTrial();
  if(currentView==GeoTrialView&&trial==null){
   ShowView("我的应用");
   return;
  }
  if(currentView=="我的应用"||currentView==GeoTrialView)UpdateAreaSelection();
  if(trial!=null&&trial.expires>0)appExpiry=trial.expires;
#endif
  if(applicationsPanel==null)return;
  applicationsPanel.Children.Clear();
  var view=session==null?null:session.Applications;
  if(view==null)return;
  var lines=new List<string>();
#if UNIFIED
  var purchases=new List<CenterSession.ProductEntry>();
#endif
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
#if UNIFIED
    purchases.Add(x);
#else
    lines.Add((x.kind=="system"?"已购系统":"已购模块")+" · "+x.title+" · "+Beijing(x.expires)+" 到期");
#endif
    if(appExpiry==0||x.expires<appExpiry)appExpiry=x.expires;
   }
#if !UNIFIED
  if(SourceReady(view,"trials")&&view.trials!=null)
   foreach(var x in view.trials){
    if(x==null||x.key!="geo"||!keys.Add("app:geo"))continue;
    lines.Add("体验权限 · GEO 系统");
   }
#endif
#if UNIFIED
  if(purchases.Count>0||trial!=null){
   var card=Card(Translate("我的应用"),String.Join(Environment.NewLine,lines),applicationsPanel);
   Accent(card,"#0759c7");
   var body=(StackPanel)card.Child;
   if(lines.Count==0)body.Children.RemoveAt(1);
   foreach(var item in purchases){
    body.Children.Add(Text((item.kind=="system"?"已购系统":"已购模块")+" · "+item.title+" · "+Beijing(item.expires)+" 到期",14));
    AddUnifiedPurchaseAction(body,item);
   }
   if(trial!=null){
    body.Children.Add(Text(WalletCopy("体验权限")+" · "+GeoTrialView,14));
    body.Children.Add(Btn("查看应用",OpenGeoTrial));
   }
   return;
  }
#endif
  if(lines.Count==0){
   if(currentView=="我的应用"&&(!SourceReady(view,"custom")||!SourceReady(view,"purchases")||!SourceReady(view,"trials")||keys.Count>0))applicationsPanel.Children.Add(Text(
     SourceReady(view,"custom")&&SourceReady(view,"purchases")&&SourceReady(view,"trials")?
     "暂无其他应用。":"部分应用清单暂不可用，请稍后刷新。",14));
   return;
  }
  Accent(Card(Translate("我的应用"),String.Join(Environment.NewLine,lines),applicationsPanel),"#0759c7");
 }
}
