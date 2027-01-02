using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Workspace{
 sealed class Feature{
  public readonly string Project,Revision,Id,Title,Area,Name;
  public Feature(string project,string revision,string id,string title,string area,string name){
   Project=project;Revision=revision;Id=id;Title=title;Area=area;Name=name;
  }
  public Tuple<string,string,string> Key{get{return Tuple.Create(Project,Revision,Id);}}
 }
 sealed class Position{public string Draft;public int Caret;public double Top;}
 readonly StackPanel projectTree=new StackPanel();
 readonly Dictionary<Tuple<string,string,string>,Position> positions=new Dictionary<Tuple<string,string,string>,Position>();
 readonly Dictionary<string,Feature> lastFeature=new Dictionary<string,Feature>();
 readonly Dictionary<Feature,Button> featureButtons=new Dictionary<Feature,Button>();
 readonly Dictionary<string,Expander> sections=new Dictionary<string,Expander>();
 Feature active;
 TextBox editor;
 long generation;
 Func<Feature,bool> authorized;
 Tuple<string,string,string> identity;
 string projectHint="正在读取项目…";
 sealed class CustomProjectDraft { public string Title="",Requirements=""; }
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,CustomProjectDraft> customProjectDrafts=
  new System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,CustomProjectDraft>();
 void OpenCustomProject(){
  var owner=session;
  if(owner==null||closeAccountDialog!=null)return;
  var origin=System.Windows.Input.Keyboard.FocusedElement;
  var saved=customProjectDrafts.GetValue(owner,key=>new CustomProjectDraft());
  var layer=new Grid{Background=Ink("#1a000000")};
  System.Windows.Input.KeyboardNavigation.SetTabNavigation(layer,System.Windows.Input.KeyboardNavigationMode.Cycle);
  var body=new StackPanel();
  var title=SizedText("定制项目",15,true);title.Margin=new Thickness(0,15,0,15);title.Foreground=Ink("#18324f");
  body.Children.Add(title);
  Func<string,string,string,bool,TextBox> field=(caption,name,value,multiline)=>{
   var label=Text(caption);label.Margin=new Thickness(0,0,0,5);label.Foreground=Ink("#18324f");
   body.Children.Add(label);
   var input=new TextBox{Name=name,Text=value,FontSize=13,AcceptsReturn=multiline,
    TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap,
    VerticalScrollBarVisibility=multiline?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden,
    Background=System.Windows.Media.Brushes.Transparent,Padding=new Thickness(7),BorderThickness=new Thickness(0)};
   System.Windows.Automation.AutomationProperties.SetName(input,caption);
   System.Windows.Automation.AutomationProperties.SetLabeledBy(input,label);
   label.MouseLeftButtonDown+=(s,e)=>input.Focus();
   var border=new Border{Child=input,Height=multiline?80:32,Margin=new Thickness(0,0,0,10),
    BorderBrush=Ink("#cadef6"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5)};
   input.IsKeyboardFocusWithinChanged+=(s,e)=>{
    border.BorderThickness=new Thickness(input.IsKeyboardFocusWithin?2:1);
    border.BorderBrush=Ink(input.IsKeyboardFocusWithin?"#101010":"#cadef6");
   };
   body.Children.Add(border);return input;
  };
  var project=field("项目名称","CustomName",saved.Title,false);
  var requirements=field("定制需求","CustomRequirements",saved.Requirements,true);
  var close=new Button{Name="CustomClose",Content="关闭",HorizontalAlignment=HorizontalAlignment.Left,Width=43,Height=23};
  body.Children.Add(close);
  layer.Children.Add(new Border{Child=body,Width=442,VerticalAlignment=VerticalAlignment.Center,Background=Ink("#ffffff"),
   BorderThickness=new Thickness(1),BorderBrush=Ink("#cadef6"),CornerRadius=new CornerRadius(12),Padding=new Thickness(20)});
  closeAccountDialog=()=>{
   if(session==owner){saved.Title=project.Text;saved.Requirements=requirements.Text;}
   layers.Children.Remove(layer);layers.Children[0].IsEnabled=true;closeAccountDialog=null;
   project.Clear();requirements.Clear();
   if(session==owner&&origin!=null)System.Windows.Input.Keyboard.Focus(origin);
  };
  close.Click+=(s,e)=>DismissAccountDialog();
  layer.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;DismissAccountDialog();}};
  layers.Children[0].IsEnabled=false;layers.Children.Add(layer);layer.UpdateLayout();project.Focus();
 }
 void ShowProjectHint(){
  projectTree.Children.Clear();
  if(session==null)return;
#if !UNIFIED
  var view=session.Applications;
  bool empty=SourceReady(view,"projects")&&view.projects!=null&&view.projects.Length==0;
  projectTree.Children.Add(Text(empty?"0 个项目":projectHint,13));
  if(empty&&currentView=="工作台"){
   projectTree.Children.Add(ChatNavigation("去 SaaS 超市选项目",()=>ShowView("功能超市")));
   var customize=Btn("定制项目",OpenCustomProject);
   customize.Margin=new Thickness(-2,0,0,0);
   customize.Padding=new Thickness(10,4,10,4);
   customize.MinHeight=31;
   projectTree.Children.Add(customize);
  }
#else
  DrawUnifiedProjects();
#endif
 }
 void ProjectOverview(Panel parent=null){
  var rows=featureButtons.Keys.GroupBy(f=>f.Project).Select(g=>g.First()).ToArray();
  if(session!=null&&rows.Length==0&&SourceReady(session.Applications,"projects")&&session.Applications.projects!=null&&session.Applications.projects.Length==0){
   var zero=Card(ProjectOverviewText("当前没有项目"),"",parent);zero.MinHeight=99;zero.Margin=new Thickness(5,2.5,5,6);zero.Padding=new Thickness(13,14,14,9);var empty=(StackPanel)zero.Child;empty.Children.RemoveAt(1);
   if(currentView=="我的应用"){
    zero.CornerRadius=new CornerRadius(10);
    var count=(TextBlock)empty.Children[0];
    count.FontSize=14;count.Margin=new Thickness(4,4,4,7);
   }
   var actions=new WrapPanel();
   var shop=Primary(ProjectOverviewText("去 SaaS 超市选项目"),()=>ShowView("功能超市"));
   var custom=Btn(ProjectOverviewText("定制项目"),OpenCustomProject);
   custom.FontSize=13.2;custom.Margin=new Thickness(4,3,4,5);shop.Margin=new Thickness(4,4.5,4,3.5);shop.MinHeight=33;shop.RenderTransform=new System.Windows.Media.TranslateTransform(0,-2);shop.Padding=custom.Padding=new Thickness(9.75,5,9.75,5);
   actions.Children.Add(shop);actions.Children.Add(custom);
   empty.Children.Add(actions);return;
  }
  var description=session==null?"登录后查看项目和已授权应用。":
   rows.Length==0?projectHint:"选择项目以继续工作。";
  var card=Card(Translate("我的项目"),ProjectOverviewText(description),parent);
  Accent(card,"#0759c7");var container=(StackPanel)card.Child;
  if(session==null)return;
  if(rows.Length==0){
   if(projectHint!="正在读取项目…")AddProjectRetry(container);
   return;
  }
  long epoch=generation;
  var list=new WrapPanel();container.Children.Add(list);
  foreach(var item in rows){
   var f=item;
   var b=Btn(f.Title,()=>{
    if(epoch!=generation||session==null)return;
    Feature last;
    OpenFeature(lastFeature.TryGetValue(f.Project,out last)?last:f);
   });
   b.MaxWidth=260;b.ToolTip=f.Title;list.Children.Add(b);
  }
 }
 void AddProjectRetry(StackPanel card){
  var owner=session;
  var status=(TextBlock)card.Children[1];
  Button refresh=null;
  refresh=Btn(ProjectOverviewText("刷新项目"),async()=>{
   if(!refresh.IsEnabled||!refresh.IsLoaded||owner==null||owner!=session)return;
   refresh.IsEnabled=false;
   status.Text=ProjectOverviewText("正在读取项目…");
   try{await RefreshAccount();}
   finally{
    if(refresh.IsLoaded&&owner==session){
     status.Text=ProjectOverviewText(projectHint);
     refresh.IsEnabled=true;
    }
   }
  });
  card.Children.Add(refresh);
 }
 string ProjectOverviewText(string key){
#if UNIFIED
  return EnterpriseLocaleText(enterpriseAccountRows,key,Math.Max(0,languages.SelectedIndex));
#else
  return key;
#endif
 }
 void LeaveFeature(){
  if(active==null)return;
  CloseNote();
  if(authorized!=null&&authorized(active)){
   positions[active.Key]=new Position{Draft=editor.Text,Caret=editor.CaretIndex,Top=editor.VerticalOffset};
   lastFeature[active.Project]=active;
  }
  active=null;editor=null;
 }

 void ClearAccount(){
  ResetChat();
  CloseNote();
  generation++;active=null;editor=null;identity=null;authorized=null;
  featureButtons.Clear();sections.Clear();positions.Clear();lastFeature.Clear();projectTree.Children.Clear();projectChatLists.Clear();
  draft.Clear();picked.Clear();Array.Clear(requestDraft,0,requestDraft.Length);Array.Clear(offerDraft,0,offerDraft.Length);
#if UNIFIED
  // Losing a project grant must not redirect a signed-in user to the workbench.
  if(session!=null){ShowView(labels["assistant"]);return;}
#endif
  ShowView("工作台");
 }
 void SetProjects(string tenant,string account,string sessionRef,Feature[] grants,Func<Feature,bool> check){
  var owner=Tuple.Create(tenant,account,sessionRef);
  bool sameOwner=owner.Equals(identity);
  var previous=sameOwner?active:null;
  // Login has already cleared the previous account before the first Center project read.
  bool centerOwner=tenant=="center"&&session!=null&&session.Id==account&&session.LocalScope==sessionRef;
  bool firstCenterProjects=centerOwner&&identity==null;
  bool keepView=active==null&&centerOwner&&(sameOwner||firstCenterProjects)&&
   (currentView=="项目"||currentView=="我的应用"||currentView=="经营助手"||currentView=="玄钧AI新服务包"||currentView==labels["wallet"]||
#if UNIFIED
    currentView=="工作台"||currentView==labels["settings"]||currentView==GeoTrialView||
#endif
    currentView==labels["assistant"]&&chatScope.Equals(generalChat));
  var expandedProject=keepView&&sameOwner?sections.FirstOrDefault(x=>x.Value.IsExpanded).Key:null;
  if(!sameOwner&&!firstCenterProjects)ClearAccount();else LeaveFeature();
  try{
   if(new[]{tenant,account,sessionRef}.Any(String.IsNullOrWhiteSpace)||check==null)throw new InvalidDataException();
   identity=owner;authorized=check;
   var rows=grants.Where(check).ToArray();
   if(rows.Any(f=>new[]{f.Project,f.Revision,f.Id,f.Title,f.Area,f.Name}.Any(String.IsNullOrWhiteSpace))||
     rows.Select(f=>Tuple.Create(f.Project,f.Id)).Distinct().Count()!=rows.Length)throw new InvalidDataException();
   ReconcileChats(rows);
   foreach(var k in positions.Keys.Where(k=>!rows.Any(f=>f.Key.Equals(k))).ToList())positions.Remove(k);
   foreach(var k in lastFeature.Keys.ToList()){
    var hit=rows.FirstOrDefault(f=>f.Key.Equals(lastFeature[k].Key));
    if(hit==null)lastFeature.Remove(k);else lastFeature[k]=hit;
   }
   long epoch=++generation;
   featureButtons.Clear();sections.Clear();projectTree.Children.Clear();projectChatLists.Clear();
   foreach(var project in rows.GroupBy(x=>x.Project)){
    if(project.Select(x=>x.Title).Distinct().Count()!=1||project.Select(x=>x.Revision).Distinct().Count()!=1)throw new InvalidDataException();
    var areas=new StackPanel();
    var section=new Expander{Header=new TextBlock{Text=project.First().Title,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=132,HorizontalAlignment=HorizontalAlignment.Left,FontWeight=FontWeights.Normal,Foreground=Ink("#10243f"),ToolTip=project.First().Title},Content=areas,Margin=new Thickness(1,0,3,2)};
    // Restore the sidebar only. Do not run the user-initiated expansion handler during refresh.
    section.IsExpanded=project.Key==expandedProject;
    sections.Add(project.Key,section);projectTree.Children.Add(section);
#if UNIFIED
    var projectLabel=(TextBlock)section.Header;
    projectLabel.Text=UnifiedProjectTitle(project.First(),rows);
    projectLabel.ToolTip=projectLabel.Text;
    projectLabel.PreviewMouseLeftButtonDown+=(s,e)=>{
     if(epoch!=generation||unifiedMessages==null||!panel.Children.Contains(unifiedMessages))return;
     Feature prior;
     OpenFeature(lastFeature.TryGetValue(project.Key,out prior)?prior:project.First());
     e.Handled=true;
    };
#endif
    if(UseUnifiedProjectChatNavigation){
     var feature=project.First();
     var chats=new StackPanel{Tag=feature.Title,Margin=new Thickness(14,0,0,2)};
#if UNIFIED
     chats.Tag=projectLabel.Text;
     foreach(var thread in chatThreads.Where(t=>t.Scope.Item1==feature.Project))thread.Project=projectLabel.Text;
#endif
     projectChatLists.Add(Tuple.Create(feature.Project,feature.Revision),chats);
     areas.Children.Add(chats);
    }
    foreach(var group in project.GroupBy(x=>x.Area)){
     var actions=new StackPanel();
     var area=new Expander{Header=group.Key,Margin=new Thickness(10,0,0,2),Content=actions};
     areas.Children.Add(area);
     area.Expanded+=(s,e)=>{if(epoch==generation)UpdateAreaSelection();};
     area.Collapsed+=(s,e)=>{if(epoch==generation)UpdateAreaSelection();};
     foreach(var f in group){
      var x=f;var b=Btn(x.Name,()=>{if(epoch==generation)OpenFeature(x);});
      var title=new TextBlock{Text=x.Name,TextDecorations=TextDecorations.Underline,TextWrapping=TextWrapping.Wrap};
      // These two labels have fixed positions in the approved content creation view.
      bool approvedContentAction=x.Area=="内容创作"&&(x.Name=="编辑正文"||x.Name=="审校记录");
      if(approvedContentAction)title.RenderTransform=new System.Windows.Media.TranslateTransform(0,-6);
      b.Content=title;
      System.Windows.Automation.AutomationProperties.SetName(b,x.Name);
      b.HorizontalContentAlignment=HorizontalAlignment.Left;b.BorderThickness=new Thickness(0);b.MinHeight=26;b.Margin=new Thickness(4,0,4,0);
      b.Padding=approvedContentAction?new Thickness(8,2,4,2):new Thickness(6,2,6,2);
      b.Background=System.Windows.Media.Brushes.Transparent;
      featureButtons.Add(x,b);actions.Children.Add(b);
     }
    }
    section.Expanded+=(s,e)=>{
     if(e.OriginalSource!=section||epoch!=generation)return;
     foreach(var other in sections.Values)if(other!=section)other.IsExpanded=false;
     Feature prior;
#if UNIFIED
     if(unifiedMessages!=null&&panel.Children.Contains(unifiedMessages)){
      OpenFeature(lastFeature.TryGetValue(project.Key,out prior)?prior:project.First());
      return;
     }
#endif
     if(!UseUnifiedProjectChatNavigation&&lastFeature.TryGetValue(project.Key,out prior)&&prior!=active)OpenFeature(prior);
     UpdateAreaSelection();
    };
    section.Collapsed+=(s,e)=>{
     if(epoch==generation)UpdateAreaSelection();
    };
   }
   if(UseUnifiedProjectChatNavigation)DrawChatList();
#if UNIFIED
   if(updateUnifiedMessages!=null)updateUnifiedMessages();
#endif
   if(keepView){
    if(currentView=="我的应用")ShowView(currentView);
    else UpdateAreaSelection();
    return;
   }
   var target=previous==null?null:rows.FirstOrDefault(f=>f.Key.Equals(previous.Key));
   if(target!=null)OpenFeature(target);
#if UNIFIED
   // A lost grant must not open a different project or change the signed-in landing page.
   else if(centerOwner)ShowView(labels["assistant"]);
#endif
   else if(sections.Count==1&&!HasOperations())OpenFeature(rows[0]);
   else ShowView("工作台");
  }catch{ClearAccount();throw;}
 }
 void UpdateAreaSelection(){
  activeAreas.Children.Clear();activeAreas.Visibility=Visibility.Collapsed;
  if(session==null)return;
  if(active!=null){
   var feature=active;
   if(!featureButtons.ContainsKey(feature)||authorized==null||!authorized(feature))return;
   var name=Text(feature.Area);name.Margin=new Thickness(0,2,0,3);name.Foreground=Ink("#0759c7");
   name.TextWrapping=TextWrapping.Wrap;
   var shortcut=new Button{Content=name,Template=SoftButton,Background=Ink("#dceafb"),BorderBrush=Ink("#1765e6"),
    BorderThickness=new Thickness(2,0,0,0),Padding=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Left,HorizontalContentAlignment=HorizontalAlignment.Left,
    Cursor=System.Windows.Input.Cursors.Hand};
   shortcut.Click+=(s,e)=>{if(active==feature&&featureButtons.ContainsKey(feature))OpenFeature(feature);};
   activeAreas.Children.Add(shortcut);activeAreas.Visibility=Visibility.Visible;
   return;
  }
#if UNIFIED
  if((currentView=="我的应用"||currentView==GeoTrialView)&&HasGeoTrial()){
   var geo=ChatNavigation(GeoTrialView,OpenGeoTrial);
   PaintNavigationLink(geo,currentView==GeoTrialView,false,false,false);
   System.Windows.Automation.AutomationProperties.SetItemStatus(geo,currentView==GeoTrialView?WalletCopy("已选中"):"");
   activeAreas.Children.Add(geo);
   activeAreas.Visibility=Visibility.Visible;
  }
#endif
  if(currentView!="我的应用")return;
  foreach(var group in sections.Values.Where(x=>x.IsExpanded)){
   foreach(var area in ((StackPanel)group.Content).Children.OfType<Expander>()){
    if(!area.IsExpanded)continue;
    var name=Text((string)area.Header);name.Margin=new Thickness(0,2,0,3);name.Foreground=Ink("#0759c7");
    activeAreas.Children.Add(name);
   }
  }
  if(activeAreas.Children.Count>0)activeAreas.Visibility=Visibility.Visible;
 }
 static void PaintNavigationLink(Button button,bool current,bool topShortcut,bool footer,bool login){
  bool side=button.Content is StackPanel;
  button.Foreground=Ink(current||!side?"#0759c7":"#263C56");
  button.FontWeight=FontWeights.Normal;
  button.Background=current&&!topShortcut?Ink("#dceafb"):System.Windows.Media.Brushes.Transparent;
  if(side&&button.Height==28)button.Foreground=Ink("#0759c7");
  button.BorderBrush=Ink("#1765e6");
  bool stripe=current&&side&&!footer;
  button.BorderThickness=new Thickness(stripe?2:0,0,0,0);
  if(side)button.Padding=new Thickness(stripe?7:9,0,0,0);
  if(!footer)return;
#if UNIFIED
  button.Template=SoftButton;
#else
  button.Template=login||current?SoftButton:FooterLinkFace;
#endif
  var label=((StackPanel)button.Content).Children.OfType<TextBlock>().FirstOrDefault();
  if(label!=null)label.FontWeight=current&&!login?FontWeights.Bold:FontWeights.Normal;
 }
 void SetFrameSelection(string n,Feature selected){
  UpdateAreaSelection();
  bool narrow=n==labels["assistant"]||n==labels["benefits"]||n=="桌面工具"||n=="经营助手"||n=="玄钧AI新服务包"||n=="任务调度中心"||n==null;
  bool tall=n==labels["settings"]||n==PersonalizationPage||n=="功能超市"||n=="任务协作"||n=="我的应用";
  SetSurface(tall?"#f1f6fc":"#f3f7fd");
  scroll.Margin=new Thickness(0,0,narrow?13:0,0);
  scroll.MaxHeight=n=="任务调度中心"||n==null&&selected==null?double.PositiveInfinity:
   tall?745:narrow?664:736;
#if UNIFIED
  if(n==labels["assistant"]){
   scroll.Margin=new Thickness(0);
   scroll.MaxHeight=double.PositiveInfinity;
  }
#endif
  scroll.VerticalAlignment=VerticalAlignment.Top;
  scroll.Padding=n=="工作台"&&session!=null?new Thickness(0,10,16,10):n==labels["eco"]?new Thickness(20,12,24,20):
   n==labels["assistant"]?new Thickness(22,16,26,16):new Thickness(24,18,narrow?11:24,20);
#if UNIFIED
  rewardEntry.Visibility=Visibility.Collapsed;
#else
  rewardEntry.Visibility=session!=null&&n=="工作台"?Visibility.Visible:Visibility.Collapsed;
#endif
  if(session!=null)DrawChatList();
  if(session!=null&&featureButtons.Count==0)ShowProjectHint();
  foreach(var row in featureButtons){
   // When the granted area is visible it carries the selection tint, leaving the tree links underlined.
   row.Value.Background=row.Key==selected&&activeAreas.Visibility!=Visibility.Visible?Ink("#E0EDFC"):System.Windows.Media.Brushes.Transparent;
  }
  foreach(var link in links){
   var button=link.Value;
   button.VerticalContentAlignment=VerticalAlignment.Center;
   if(button.Parent is DockPanel)button.VerticalAlignment=VerticalAlignment.Center;
   bool current=selected!=null?link.Key=="我的应用":link.Key==n&&n!=labels["assistant"];
#if UNIFIED
   if(n==GeoTrialView&&link.Key=="我的应用")current=true;
#endif
   PaintNavigationLink(button,current,link.Key==labels["wallet"]||link.Key==labels["benefits"],
                       bottomMenu!=null&&button.Parent==bottomMenu,currentView=="登录");
  }
 }
 void OpenFeature(Feature f){
  if(!featureButtons.ContainsKey(f)||authorized==null||!authorized(f)){ClearAccount();return;}
  if(f==active||!SaveNote())return;
  personalTasks=null;dispatchExpiry=0;workHome=null;workExpiry=0;LeaveFeature();SwitchChat(f);active=f;lastFeature[f.Project]=f;
  var section=sections[f.Project];section.IsExpanded=true;
  foreach(var area in ((StackPanel)section.Content).Children.OfType<Expander>())area.IsExpanded=(string)area.Header==f.Area;
  SetFrameSelection(null,f);
  panel.Children.Clear();scroll.ScrollToTop();
  panel.Children.Add(Text(f.Title+"  /  "+f.Area,14));
  panel.Children.Add(Text(f.Name,27,true));
  Position saved;positions.TryGetValue(f.Key,out saved);
  var box=editor=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(22),Height=Math.Max(260,Math.Min(368,ActualHeight-360)),Margin=new Thickness(0,6,15,0),
    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Text=saved==null?"":saved.Draft,BorderBrush=Ink("#92bcfa"),VerticalContentAlignment=VerticalAlignment.Top};
  panel.Children.Add(box);
  if(session!=null&&identity.Item3==session.LocalScope)OpenNote(f,box);
  else ShowNoteStatus("草稿仅保留在本次登录期间");
  if(saved!=null)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
   if(box==editor){box.CaretIndex=Math.Min(saved.Caret,box.Text.Length);box.ScrollToVerticalOffset(saved.Top);}
  }));
 }
 async Task TestProjects(string folder){
  foreach(int n in new[]{2,20}){
   var rows=Enumerable.Range(1,n).SelectMany(i=>new[]{new Feature("p"+i,"1","text","项目 "+i,"内容创作","编辑正文"),new Feature("p"+i,"1","notes","项目 "+i,"内容创作","审校记录")}).ToArray();
   SetProjects("local","one","session"+n,rows,f=>true);
   Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var stale=featureButtons[rows[0]];
   click(stale);
   ShowView(labels["assistant"]);
   draft.Text="private p1";attached.Add("p1.txt");
   conversation.AddRange(new[]{"first","second"});displayed.AddRange(conversation);
   click(featureButtons[rows[1]]);
   if(draft.Text!="private p1")throw new Exception("same project chat");
   click(featureButtons[rows[2]]);
   ShowView(labels["assistant"]);
   if(draft.Text!=""||attached.Count!=0||conversation.Count!=0)throw new Exception("chat leak");
   draft.Text="private p2";
   click(stale);
   if(draft.Text!="private p1"||attached.Count!=1||conversation.Count!=2)throw new Exception("chat restore");
   ShowView(labels["assistant"]);SwitchChat(null);ChatView();
   if(draft.Text!=""||conversation.Count!=0||attached.Count!=0)throw new Exception("general chat leak");
   click(stale);
   for(int i=0;i<n;i++){
    sections[rows[2*i].Project].IsExpanded=true;
    click(featureButtons[rows[2*i]]);
    if(editor.Text!="")throw new Exception("mixed");
    editor.Text="草稿 "+i;
    click(featureButtons[rows[2*i+1]]);
    if(editor.Text!="")throw new Exception("mixed feature");
    editor.Text="记录 "+i;editor.CaretIndex=2;
   }
   sections["p1"].IsExpanded=true;
   await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
   if(editor.Text!="记录 0"||editor.CaretIndex!=2)throw new Exception("restore");
   if(links.Values.Any(b=>b.Background!=System.Windows.Media.Brushes.Transparent)||
      featureButtons.Any(pair=>(pair.Key==active)==(pair.Value.Background==System.Windows.Media.Brushes.Transparent)))
    throw new Exception("Project navigation must highlight only the current feature");
   click(featureButtons[rows[0]]);
   if(editor.Text!="草稿 0")throw new Exception("draft");
   click(featureButtons[rows[1]]);
   if(editor.Text!="记录 0"||active!=rows[1])throw new Exception("review selection");
   UpdateLayout();
   var bmp=new RenderTargetBitmap((int)layers.ActualWidth,(int)layers.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   bmp.Render(this);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   using(var file=File.Create(Path.Combine(folder,"projects-"+n+".png")))png.Save(file);
   ShowView(labels["assistant"]);
   if(featureButtons.Values.Any(b=>b.Background!=System.Windows.Media.Brushes.Transparent))
    throw new Exception("Stale project selection on return to chat");
   SetProjects("local","one","session"+n,rows,f=>f.Project!="p1");
   click(stale);if(chatScope.Item1=="p1"||chatThreads.Any(thread=>thread.Scope.Item1=="p1")||positions.Keys.Any(k=>k.Item1=="p1"))throw new Exception("revoked");
   var priorIds=new HashSet<Guid>(chatThreads.Select(thread=>thread.Id));
   SetProjects("local","two","other",rows,f=>true);
   if(chatThreads.Any(thread=>thread.Scope.Item1!=""||priorIds.Contains(thread.Id))||
      positions.Count!=0||attached.Count!=0||draft.Text!=""||conversation.Count!=0||displayed.Count!=0)
    throw new Exception("previous account state survived switch");
   click(featureButtons[rows[0]]);
   if(editor.Text!=""||positions.Count!=0||chatThread==null||chatThread.Scope.Item1!="p1"||
      chatThreads.Any(thread=>priorIds.Contains(thread.Id))||chatThreads.Count(thread=>thread.Scope.Item1!="")!=1||
      attached.Count!=0||draft.Text!=""||conversation.Count!=0||displayed.Count!=0)
    throw new Exception("cross account project data");
   ClearAccount();
   File.WriteAllText(Path.Combine(folder,"projects-"+n+".log"),"PASS navigation, feature isolation, restore, revocation, account change, chat and attachment isolation");
  }
 }
}
