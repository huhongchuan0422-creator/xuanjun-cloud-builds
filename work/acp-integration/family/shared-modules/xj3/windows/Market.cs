using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Input;

partial class Workspace{
 sealed class Listing{
  public string provider{get;set;}public string displayName{get;set;}
  public string id{get;set;} public string model{get;set;} public string currency{get;set;}
  public long amount{get;set;} public bool mine{get;set;}
#if UNIFIED
  public string revision{get;set;}
  public SupplyModel[] models{get;set;}
  public string title{get;set;} public string detail{get;set;}
  public long rateFen{get;set;} public long budgetFen{get;set;}
#endif
 }
#if UNIFIED
 sealed class SupplyModel{
  public string id{get;set;} public string provider{get;set;} public string name{get;set;}
  public long rateFen{get;set;} public long available{get;set;}
 }
 static UnifiedTokenQuote[] SupplyQuotes(Listing ad){
  if(ad==null||ad.mine||ad.currency!="CNY"||String.IsNullOrWhiteSpace(ad.id)||
     String.IsNullOrWhiteSpace(ad.revision)||String.IsNullOrWhiteSpace(ad.displayName)||ad.models==null||
     ad.models.Any(m=>m==null||String.IsNullOrWhiteSpace(m.id)||String.IsNullOrWhiteSpace(m.provider)||
      String.IsNullOrWhiteSpace(m.name)||m.rateFen<=0||m.available<0)||
     ad.models.Select(m=>m.id).Distinct(StringComparer.Ordinal).Count()!=ad.models.Length)return new UnifiedTokenQuote[0];
  return ad.models.Select(m=>new UnifiedTokenQuote(m.id,m.provider,m.name,m.rateFen,m.available)).ToArray();
 }
#endif
 sealed class MarketEvent{
  public string id{get;set;}public bool unread{get;set;}
  public string op{get;set;} public string side{get;set;} public Dictionary<string,object> details{get;set;}
 }
 sealed class PriceLine{
  public string kind{get;set;} public string provider{get;set;} public string model{get;set;} public long price{get;set;}
 }
 sealed class Quote{
  public string scope{get;set;}public string deliverable{get;set;}public string acceptance{get;set;}public string schedule{get;set;}
  public long amount{get;set;}public string currency{get;set;}public PriceLine[] rates{get;set;}
 }
 sealed class WorkSettlement{
  public string state{get;set;}public int? revision{get;set;}
  public string proposer{get;set;}public string reason{get;set;}
  public long? amount{get;set;}public long? refund{get;set;}
  public long? paidConfirmed{get;set;}public long? refundConfirmed{get;set;}
 }
 sealed class WorkProject{
  public long id{get;set;}public long rev{get;set;}public string sku{get;set;}public string name{get;set;}
 }
 sealed class WorkSegment{
  public WorkProject[] projects{get;set;}
  public WorkSettlement settlement{get;set;}
  public int number{get;set;}public bool hasNext{get;set;}public string buyerRoot{get;set;}
  public WorkAttachment[] available{get;set;}public WorkAttachment[] deliveries{get;set;}public WorkAttachment[] inherited{get;set;}
 }
 sealed class WorkFile{
  public string title{get;set;}public string sha256{get;set;}public int size{get;set;}public string base64{get;set;}
 }
 sealed class Phase{
  public string checkpoint{get;set;}
  public string state{get;set;}public string[] confirmed{get;set;}
  public long? amount{get;set;}public string currency{get;set;}
 }
 sealed class UsageEntry{
  public string kind{get;set;}public string provider{get;set;}public string model{get;set;}
  public string requested{get;set;}public bool? requestMatches{get;set;}
  public long at{get;set;}public long? tokens{get;set;}public long? input{get;set;}
  public long? output{get;set;}public long? extra{get;set;}public long? price{get;set;}
  public string status{get;set;}public string amount{get;set;}
 }
 sealed class ActualModel{
  public string model{get;set;}public string provider{get;set;}public string status{get;set;}
 }
 sealed class UsageStatement{
  public ActualModel[] rows{get;set;}
  public int version{get;set;}public string currency{get;set;}public long cap{get;set;}
  public bool pending{get;set;}public string eligible{get;set;}public UsageEntry[] entries{get;set;}
  public Dictionary<string,string> daily{get;set;}
 }
 sealed class WorkAttachment{
  public bool accepted{get;set;}public bool? supported{get;set;}
  public string body{get;set;}public string kind{get;set;}public string sha256{get;set;}public int size{get;set;}
  public long id{get;set;}public long version{get;set;}public string title{get;set;}
 }
 sealed class WorkSubmission{
  public string state{get;set;}public WorkAttachment[] attachments{get;set;}
 }
 sealed class HoldCheckout{
  public string source{get;set;}public string state{get;set;}public string path{get;set;}
 }
 sealed class Room{
  public string peer{get;set;}
#if UNIFIED
  public bool? aiConnected{get;set;}
  public WorkSubmission fulfillment{get;set;}
  public WorkSegment segment{get;set;}
  public UsageStatement statement{get;set;}
#endif
  public string preview{get;set;}public long? posted{get;set;}
  public int unread{get;set;}public bool more{get;set;}
  public string reason{get;set;}
  public int version{get;set;}public long? job{get;set;}public string[] confirmed{get;set;}
  public Quote quote{get;set;}public Phase deposit{get;set;}
  public string source{get;set;} public string title{get;set;} public string side{get;set;}
  public bool canChat{get;set;} public MarketEvent[] events{get;set;}
 }
 sealed class MarketResponse{
  public int unread{get;set;}
  public Listing[] listings{get;set;} public Room[] rooms{get;set;}
  public bool eligible{get;set;} public bool withdrawn{get;set;} public string listing{get;set;}
 }
 int marketGeneration;
 readonly Dictionary<string,string> marketRequests=new Dictionary<string,string>();
 readonly Dictionary<string,string> roomDrafts=new Dictionary<string,string>();
 string recentRoom;
 bool privateMarket;
 void ResetMarket(){
#if UNIFIED
  Array.Clear(publicationDrafts,0,publicationDrafts.Length);
  supplyResults.Clear();
#endif
  recentRoom=null;roomDrafts.Clear();privateMarket=false;Array.Clear(offerDraft,0,offerDraft.Length);Array.Clear(requestDraft,0,requestDraft.Length);marketGeneration++;marketRequests.Clear();findTasks=false;showMyCollaboration=false;
 }
 string RequestFor(string key){
  if(!marketRequests.ContainsKey(key))marketRequests[key]=Guid.NewGuid().ToString("N");
  return marketRequests[key];
 }
 async Task<T> MarketCall<T>(object request,TextBlock status,int seq,bool upload=false) where T:class{
  var source=session;
  if(source==null||seq!=marketGeneration)return null;
  try{
   bool internalScope=privateMarket;
   if(upload&&!internalScope)return null;
   var value=await Task.Run(()=>
#if UNIFIED
    upload?source.UploadWorkFile<T>(request):
#endif
    internalScope?source.Collaboration<T>(request):source.PublicMarket<T>(request));
   if(source==session&&seq==marketGeneration&&value is Room&&((Room)(object)value).reason=="MEMBERSHIP_REQUIRED"){
    status.Text="双方会员均有效才能沟通。";return null;
   }
   if(source==session&&seq==marketGeneration)return value;
  }catch(CenterSession.Expired){if(source==session)ForgetAccount();}
#if UNIFIED
  catch(System.IO.InvalidDataException){if(source==session&&seq==marketGeneration)status.Text=upload?"请核对原单、项目授权和文件格式。":"未能确认结果，请更新协作记录后再试。";}
  catch(UnauthorizedAccessException){if(source==session&&seq==marketGeneration)status.Text="报价或授权已变化，请重新读取后再试。";}
#endif
  catch(InvalidOperationException ex){
   if(source==session&&seq==marketGeneration)
    status.Text=ex.Message=="WORKSPACE_ACCESS"?"当前工作区或原单不可访问，请核对权限。":"未能确认结果，请更新协作记录后再试。";
  }
  catch{if(source==session&&seq==marketGeneration)status.Text="未能确认结果，请先刷新记录并核对会员状态。";}
  return null;
 }
 FrameworkElement RoomBadge(string label,int count){
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  var caption=Text(label,14,true);caption.Margin=new Thickness(0,2,4,2);row.Children.Add(caption);
#if UNIFIED
  if(label=="我的协作")caption.ClearValue(TextBlock.ForegroundProperty);
#endif
  if(count>0){
   var n=Text(count.ToString(),12,true);n.Foreground=Ink("#ffffff");n.Margin=new Thickness(6,1,6,1);
   row.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=Ink("#b42036"),Child=n});
  }
  return row;
 }
 void ConversationList(StackPanel list,Button inbox,int seq,string active,string label="我的沟通"){
  var clock=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
  bool busy=false;
  Func<Task> refresh=async()=>{
   if(seq!=marketGeneration||privateMarket||session==null){clock.Stop();return;}
   if(busy||!list.IsVisible||WindowState==WindowState.Minimized)return;
   busy=true;
   try{
#if UNIFIED
    var message=Text("暂未取得协作记录。");
    var data=await MarketCall<MarketResponse>(new{op="self"},message,seq);
    if(seq!=marketGeneration||!list.IsVisible)return;
    if(data==null||data.rooms==null){
     list.Children.Clear();list.Children.Add(message);
     list.Children.Add(Btn("重新读取",()=>ShowView("任务协作")));return;
    }
#else
    var data=await MarketCall<MarketResponse>(new{op="self"},Text(""),seq);
    if(data==null||data.rooms==null||seq!=marketGeneration||!list.IsVisible)return;
#endif
    inbox.Content=RoomBadge(label,data.unread);
    list.Children.Clear();
    foreach(var r in data.rooms){
     var id=r.source;
     var open=Btn("",async()=>{
#if UNIFIED
      var notice=Text("未取得这条记录，请重新读取。");
      var fresh=await MarketCall<Room>(new{op="get",source=id},notice,seq);
      if(seq!=marketGeneration||!list.IsVisible)return;
      if(fresh==null||fresh.source!=id){message.Text=notice.Text;if(!list.Children.Contains(message))list.Children.Insert(0,message);return;}
#else
      var fresh=await MarketCall<Room>(new{op="get",source=id},Text(""),seq);
#endif
      if(fresh!=null&&fresh.source==id)RoomView(fresh);
     });
     open.Background=Ink(active==id?"#e5efff":"#ffffff");
     open.Padding=new Thickness(9,7,9,7);open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
     var row=new StackPanel();var top=new DockPanel();
     if(r.posted.HasValue&&r.posted>0&&r.posted<253402214400L){
      var local=DateTimeOffset.FromUnixTimeSeconds(r.posted.Value).LocalDateTime;
      Add(top,Text(local.ToString(local.Date==DateTime.Today?"HH:mm":"MM/dd"),12),Dock.Right);
     }
     top.Children.Add(RoomBadge((r.side=="A"?"接 · ":"发 · ")+(r.title.Length>10?r.title.Substring(0,9)+"…":r.title)+" · "+id.Substring(id.Length-6),r.unread));
     row.Children.Add(top);
     var preview=Text(roomDrafts.ContainsKey(id)?"[草稿] "+roomDrafts[id]:r.preview??"暂无消息",13);
     preview.TextWrapping=TextWrapping.NoWrap;preview.TextTrimming=TextTrimming.CharacterEllipsis;
     row.Children.Add(preview);open.Content=row;list.Children.Add(open);
    }
    if(data.rooms.Length==0)list.Children.Add(Text("暂无对话"));
   }finally{busy=false;}
  };
  clock.Tick+=async(s,e)=>await refresh();
  list.Loaded+=async(s,e)=>{clock.Start();await refresh();};
  list.Unloaded+=(s,e)=>clock.Stop();
 }
 void ShowConversations(Room room){
  var content=panel.Children.Cast<UIElement>().ToArray();
  panel.Children.Clear();
  var grid=new Grid();
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(296)});
  grid.ColumnDefinitions.Add(new ColumnDefinition());
  var list=new StackPanel();
  var left=new StackPanel();
  var inbox=Btn("我的沟通",()=>ShowView("任务协作"));
  left.Children.Add(inbox);left.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=470});
  grid.Children.Add(left);
  var chat=new StackPanel{Margin=new Thickness(12,0,0,0)};
  foreach(var part in content)chat.Children.Add(part);
  Grid.SetColumn(chat,1);grid.Children.Add(chat);panel.Children.Add(grid);
  ConversationList(list,inbox,marketGeneration,room.source);
 }
#if UNIFIED
 FrameworkElement TokenSelection(Listing ad,string query,Func<Task<MarketResponse>> browse,TextBlock status,int seq,Func<bool> current){
  var quotes=SupplyQuotes(ad);
  if(!quotes.Any(m=>m.AvailableTokens>0))
   return Text(quotes.Length==0?"暂无可核实的模型余量，可联系报价方。":"模型余量不足，请返回列表重新选择。");
  Func<bool> active=()=>seq==marketGeneration&&current();
  return CreateUnifiedTokenSelection(ad.id,ad.displayName,quotes,async listing=>{
   if(!active())return null;
   status.Text="正在核对报价和余量…";
   var data=browse!=null?await browse():await MarketCall<MarketResponse>(new{op="browse",side="A",search=query},status,seq);
   if(!active())return null;
   if(data==null){
    if(status.Text=="正在核对报价和余量…")status.Text="未取得报价，请返回重新查找。";
    return null;
   }
   status.Text="";
   var latest=(data.listings??new Listing[0]).SingleOrDefault(x=>x.id==listing);
   if(latest==null||latest.revision!=ad.revision||latest.displayName!=ad.displayName||
      latest.model!=ad.model||latest.amount!=ad.amount)return new UnifiedTokenQuote[0];
   return SupplyQuotes(latest);
  },async (listing,selected,quantity,budgetFen)=>{
   if(!active())return;
   var request=new Dictionary<string,object>{
    {"op","connect"},{"listing",listing},{"revision",ad.revision},
    {"models",selected.Select(m=>new{id=m.Id,rateFen=m.RateFen}).ToArray()}
   };
   if(quantity.HasValue)request["quantity"]=quantity.Value;
   else request["budgetFen"]=budgetFen.Value;
   var key=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(request);
   request["request"]=RequestFor(key);
   status.Text="正在读取供应方对话…";
   var room=await MarketCall<Room>(request,status,seq);
   if(!active())return;
   if(room==null){
    if(status.Text=="正在读取供应方对话…")status.Text="未取得回执，请查看我的协作。";
    return;
   }
   if(!String.IsNullOrEmpty(room.reason)||String.IsNullOrEmpty(room.source)||!room.canChat||room.side!="B"){
    switch(room.reason){
     case "QUOTE_CHANGED":status.Text="报价已变化，请返回重新查找。";break;
     case "INSUFFICIENT_QUOTA":status.Text="所选模型余量不足，请减少用量或重新选择。";break;
     case "SUPPLY_UNAVAILABLE":status.Text="当前供应已不可用，请重新查找。";break;
     default:status.Text="未取得供应方对话，请重新核对报价和权限。";break;
    }
    return;
   }
   marketRequests.Remove(key);
   RoomView(room);
  });
 }
#endif
 async void MarketList(TextBox search,WrapPanel searchRow,Func<Task<MarketResponse>> browse){
  int seq=++marketGeneration;var side=findTasks?"B":"A";
  var status=Text("正在读取报价…",14);var rows=new StackPanel();
  var controls=new WrapPanel();panel.Children.Add(rows);panel.Children.Add(status);
  var historyTitle=Text("联系记录",14);
  historyTitle.Foreground=Ink("#18324f");historyTitle.Margin=new Thickness(0,4,4,4);
  var emptyStatus=new Trigger{Property=TextBlock.TextProperty,Value=""};
  emptyStatus.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Collapsed));
  var statusStyle=new Style(typeof(TextBlock));statusStyle.Triggers.Add(emptyStatus);status.Style=statusStyle;
  int request=0;
  Button inbox=null;
#if UNIFIED
  Func<Task> load=null;
  load=async()=>{
#else
  Func<Task> load=async()=>{
#endif
   int serial=++request;rows.Children.Clear();status.Text="正在读取报价…";
   string query=search.Text.Trim();
   var value=browse!=null?await browse():await MarketCall<MarketResponse>(new{op="browse",side,search=query},status,seq);
#if UNIFIED
   if(seq!=marketGeneration||serial!=request)return;
   if(value==null||value.listings==null){
    if(status.Text=="正在读取报价…")status.Text="未取得报价，请重新查找。";
    rows.Children.Add(Btn("重新查找",async()=>await load()));return;
   }
#else
   if(value==null||serial!=request||value.listings==null)return;
#endif
   if(inbox!=null)inbox.Content=RoomBadge("我的沟通",value.unread);
   rows.Children.Clear();status.Text=value.listings.Length==0?"暂无匹配的发布。":"";
   status.Margin=new Thickness(0);status.MinHeight=0;
   foreach(var item in value.listings){
    var line=new Grid{Background=Ink("#ffffff")};
    bool tasks=side=="B";
    for(int col=0;col<(tasks?4:5);col++)line.ColumnDefinitions.Add(MarketColumn(col,tasks));
    int column=0;
    Action<FrameworkElement> cell=control=>{
     var text=control as TextBlock;if(text!=null)text.Foreground=Ink("#18324f");
     Grid.SetColumn(control,column++);control.VerticalAlignment=VerticalAlignment.Center;
     control.Margin=text==null?new Thickness(13.5,10.5,4,11):new Thickness(13.5,9.5,4,12);
     line.Children.Add(control);
    };
    if(!tasks)cell(Text(item.provider??"—"));
#if UNIFIED
    var match=tasks||item.models==null||query==""?null:item.models.FirstOrDefault(m=>m!=null&&
      !String.IsNullOrWhiteSpace(m.name)&&m.rateFen>0&&m.name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
    var title=tasks&&!String.IsNullOrWhiteSpace(item.title)?item.title:match!=null?match.name:item.model;
    cell(Text(title));
    var unit=item.currency=="CNY"?"¥":item.currency+" ";
    var quoted=tasks&&item.budgetFen>0?item.budgetFen:match!=null?match.rateFen:item.amount;
    var price=unit+(quoted/100m).ToString("F2",CultureInfo.InvariantCulture)+(tasks?"":" / 百万 Token");
    var amount=Text(price+(item.mine?" · 我的":""),14);
#else
    cell(Text(item.model));
    var amount=Text((item.currency=="CNY"?"¥":item.currency+" ")+(item.amount/100m).ToString("0.##",CultureInfo.InvariantCulture)+(tasks?"":" / 百万 Token")+(item.mine?" · 我的":""),14);
#endif
    cell(amount);cell(Text(item.mine?"我":item.displayName??"—"));
    var open=Btn(item.mine?"撤下":"联系",()=>{});open.Template=SoftButton;open.MinWidth=52.4;open.MinHeight=36.4;open.Padding=new Thickness(12,5,12,5);cell(open);
#if UNIFIED
    Func<Task> openListing=async()=>{
#else
    open.Click+=async(s,e)=>{
#endif
     if(seq!=marketGeneration||serial!=request||!open.IsEnabled)return;
     open.IsEnabled=false;
     try{
      if(item.mine){
       if(MessageBox.Show("撤下本条报价？已建立的协作记录会保留。","撤下发布",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
       var done=await MarketCall<MarketResponse>(new{op="withdraw",listing=item.id},status,seq);
       if(done!=null&&done.withdrawn&&seq==marketGeneration)ShowView("任务协作");
      }else{
       var room=await MarketCall<Room>(new{op="contact",listing=item.id},status,seq);
       if(serial==request&&room!=null&&room.source!=null)RoomView(room);
      }
     }finally{open.IsEnabled=true;}
    };
#if UNIFIED
    open.Click+=async(s,e)=>await openListing();
    if(ShowCollaborationTab&&!item.mine&&!privateMarket){
     line.Focusable=true;line.Cursor=Cursors.Hand;
     System.Windows.Automation.AutomationProperties.SetName(line,(tasks?"查看任务 ":"查看报价 ")+title+" "+price);
     Action details=()=>{
      if(serial!=request||seq!=marketGeneration||!open.IsEnabled)return;
      var original=rows.Children.Cast<UIElement>().ToArray();
      rows.Children.Clear();status.Text="";
      var detail=new StackPanel();
      rows.Children.Add(detail);
      detail.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=open});
      detail.Children.Add(Text(title,18,true));
      if(tasks&&!String.IsNullOrWhiteSpace(item.detail)){
       detail.Children.Add(Text(item.detail));
       detail.Children.Add(Text(item.provider+" · "+item.model+"　"+unit+
        (item.rateFen/100m).ToString("F2",CultureInfo.InvariantCulture)+" / 百万 Token"));
      }
      detail.Children.Add(Text((tasks?"预算 ":"报价 ")+price));
      if(tasks&&!String.IsNullOrEmpty(item.displayName))detail.Children.Add(Text(item.displayName));
      var actions=new WrapPanel();
      if(!tasks){
       var picker=TokenSelection(item,query,browse,status,seq,()=>serial==request&&rows.Children.Contains(detail));
       detail.Children.Add(picker);
       actions.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=picker});
      }
      actions.Children.Add(Btn("返回列表",()=>{
       if(serial!=request||seq!=marketGeneration)return;
       rows.Children.Clear();status.Text="";
       foreach(var element in original)rows.Children.Add(element);
       line.Focus();
      }));
      actions.Children.Add(Primary("联系",async()=>await openListing()));
      detail.Children.Add(actions);
     };
     line.MouseLeftButtonUp+=(s,e)=>{if(!open.IsMouseOver){e.Handled=true;details();}};
     line.KeyDown+=(s,e)=>{if(line.IsKeyboardFocused&&(e.Key==Key.Enter||e.Key==Key.Space)){e.Handled=true;details();}};
    }
#endif
    rows.Children.Add(new Border{BorderBrush=Ink(MarketRowRuleColor),BorderThickness=new Thickness(0,0,0,1),
     Margin=new Thickness(4,0,4,0),Child=line});
   }
  };
  if(!String.IsNullOrEmpty(recentRoom)){
   var id=recentRoom;
   controls.Children.Add(Primary("继续聊天",async()=>{
    int serial=++request;
    var fresh=await MarketCall<Room>(new{op="get",source=id},status,seq);
    if(fresh!=null&&fresh.source==id&&serial==request)RoomView(fresh);
   }));
  }
  var find=Primary("查找",async()=>await load());
  find.Name="MarketFind";
  find.MinHeight=search.MinHeight;
  find.Margin=search.Margin;
  searchRow.Children.Add(find);
  if(!ShowCollaborationTab){
   inbox=Btn("我的沟通",async()=>{
    int serial=++request;
    await ReadCollaborationHistory(rows,status,inbox,"我的沟通",seq,()=>serial==request);
   });
   controls.Children.Add(inbox);
  }
  if(controls.Children.Count>0)
   panel.Children.Add(new Expander{Header=historyTitle,Content=controls,Margin=new Thickness(3,9,4,0)});
  search.KeyDown+=async(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;await load();}};
  await load();
 }
 async void RenderCollaborationHistory(Button inbox){
  int seq=++marketGeneration;
  var rows=new StackPanel();var status=Text("",14);panel.Children.Add(rows);panel.Children.Add(status);
  await ReadCollaborationHistory(rows,status,inbox,"我的协作",seq,()=>seq==marketGeneration);
 }
 async Task ReadCollaborationHistory(StackPanel rows,TextBlock status,Button inbox,string label,int seq,Func<bool> current){
  rows.Children.Clear();
  if(!privateMarket){
   status.Text="";
   var list=new StackPanel();ConversationList(list,inbox,seq,null,label);rows.Children.Add(list);
   return;
  }
  status.Text="正在读取协作记录…";
  var value=await MarketCall<MarketResponse>(new{op="self"},status,seq);
  if(value==null||!current()||value.rooms==null)return;
  inbox.Content=RoomBadge(label,value.unread);
  status.Text=value.rooms.Length==0?"暂无协作记录":"选择一条记录继续沟通。";
  foreach(var room in value.rooms)rows.Children.Add(Btn(room.title,async()=>{
   if(seq!=marketGeneration)return;
   var fresh=await MarketCall<Room>(new{op="get",source=room.source},status,seq);
   if(fresh!=null&&fresh.source==room.source&&current())RoomView(fresh);
  }));
 }
 void PublishButton(bool supplier,string[] values,ComboBox currency,TextBlock status){
  int seq=marketGeneration;
  var send=Primary("确认发布",()=>{});
  send.Click+=async(s,e)=>{
   decimal price;
   if(String.IsNullOrWhiteSpace(values[0])||!Decimal.TryParse(values[1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out price)||
      price<0||price>10000000000m||Decimal.Round(price,2)!=price){status.Text="请填写模型和报价，最多两位小数。";return;}
#if UNIFIED
   if(price==0){status.Text="请输入大于零的报价。";return;}
#endif
   var model=values[0].Trim();var unit=(string)currency.SelectedItem;
   var side=supplier?"A":"B";var amount=(long)(price*100);
   string key=side+"/"+unit+"/"+amount+"/"+model;
   if(MessageBox.Show(model+" · "+unit+" "+price.ToString("F2")+(supplier?" / 百万 Token":" / 任务"),privateMarket?"确认向工作区发布":"确认公开给全平台已验证客户",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   send.IsEnabled=false;
   var result=await MarketCall<MarketResponse>(new{op="publish",side,model,amount,currency=unit,request=RequestFor(key)},status,seq);
   send.IsEnabled=true;
   if(result!=null&&result.listing!=null){
#if UNIFIED
    showMyCollaboration=false;
#endif
    marketRequests.Remove(key);Array.Clear(values,0,values.Length);findTasks=!supplier;ShowView("任务协作");}
  };
  panel.Children.Add(send);
 }
 static string QuoteDetails(Quote q){
  var lines=new List<string>{"工作范围　"+q.scope,"交付内容　"+q.deliverable,"验收条件　"+q.acceptance,"工期　"+q.schedule,
    "约定金额　"+q.currency+" "+(q.amount/100m).ToString("F2",CultureInfo.InvariantCulture)};
  foreach(var r in q.rates??new PriceLine[0]){
   var category=r.kind=="chat"?"对话":r.kind=="execution"?"执行":r.kind=="image"?"绘图":"其他";
   lines.Add(category+" · "+r.provider+" · "+r.model+" · "+q.currency+" "+(r.price/100m).ToString("F2",CultureInfo.InvariantCulture)+" / 百万 Token");
  }
  return String.Join(Environment.NewLine,lines);
 }
#if UNIFIED
 Button WorkButton(Button button,string label){
  button.Content=WalletCopy(label);return button;
 }
 void SetWorkNotice(TextBlock status,string label){status.Text=WalletCopy(label);status.BringIntoView();}
 void WorkSection(StackPanel parent,StackPanel body,string label){
  body.Visibility=Visibility.Collapsed;
  var toggle=Btn(WalletCopy(label),()=>{});
  toggle.Click+=(s,e)=>{
   bool opening=body.Visibility!=Visibility.Visible;
   body.Visibility=opening?Visibility.Visible:Visibility.Collapsed;
   toggle.Content=(opening?WalletCopy("收起"):"")+WalletCopy(label);
   if(opening)toggle.BringIntoView();
  };
  parent.Children.Add(toggle);parent.Children.Add(body);
 }
 static readonly System.Text.RegularExpressions.Regex MarketModelId=new System.Text.RegularExpressions.Regex(@"\A[A-Za-z0-9][A-Za-z0-9_./:+=-]{0,255}\z");
 static bool ValidMarketModel(string value){
  return value!=null&&MarketModelId.IsMatch(value)&&
   !new[]{"unknown","null","undefined"}.Contains(value,StringComparer.OrdinalIgnoreCase)&&
   !value.StartsWith("sk-",StringComparison.OrdinalIgnoreCase)&&!value.StartsWith("aiza",StringComparison.OrdinalIgnoreCase);
 }
 static string UsageKind(string kind){
  return kind=="chat"?"对话":kind=="execution"?"执行":kind=="image"?"绘图":"其他";
 }
 void ShowOrderUsage(StackPanel summary,Room room){
  var statement=room.statement;
  var quote=room.quote;
  if(statement==null||statement.version!=room.version||statement.currency!=quote.currency||statement.cap!=quote.amount){
   summary.Children.Add(Text("原单用量待核",14));
   return;
  }
  var body=new StackPanel();
  WorkSection(summary,body,"原单用量与按约核算");
  if(statement.pending)body.Children.Add(Text("部分回执或约定待核",14));
  if(statement.eligible!=null)
   body.Children.Add(BindDesktopCopy(Text("",14,true),TextBlock.TextProperty,()=>String.Format(
    WalletCopy("累计按约核算 · {0} {1}"),statement.currency,statement.eligible)));
  foreach(var day in (statement.daily??new Dictionary<string,string>()).OrderByDescending(row=>row.Key)){
   var subtotal=day;
   body.Children.Add(BindDesktopCopy(Text("",14),TextBlock.TextProperty,()=>String.Format(
    WalletCopy("{0} · 按日核算 {1} {2}"),subtotal.Key,statement.currency,subtotal.Value)));
  }
  foreach(var entry in statement.entries??new UsageEntry[0]){
   if(entry==null)continue;
   var call=entry;
   body.Children.Add(BindDesktopCopy(Text("",14),TextBlock.TextProperty,()=>{
    var model=ValidMarketModel(call.model)?call.model:WalletCopy("实际模型待核");
    var row=WalletCopy(UsageKind(call.kind))+" · "+call.provider+" · "+WalletCopy("实际模型")+" "+model;
    if(ValidMarketModel(call.requested))row+=" · "+WalletCopy("约定请求模型")+" "+call.requested;
    if(call.requestMatches==false)row+=" · "+WalletCopy("请求与实际模型不同");
    if(call.tokens.HasValue)row+=" · "+String.Format(WalletCopy("{0} Token"),call.tokens.Value);
    if(call.input.HasValue&&call.output.HasValue)
     row+=" · "+String.Format(WalletCopy("输入 {0} / 输出 {1}"),call.input.Value,call.output.Value);
    if(call.extra>0)row+=" · "+String.Format(WalletCopy("独立报告用量 {0}"),call.extra.Value);
    if(call.price.HasValue)row+=" · "+WalletCopy("约定单价")+" "+statement.currency+" "+
     (call.price.Value/100m).ToString("F2",CultureInfo.InvariantCulture)+WalletCopy(" / 百万 Token");
    if(call.amount!=null)row+=" · "+statement.currency+" "+call.amount;
    if(call.at>0&&call.at<=253402271999)row+=" · "+Beijing(call.at);
    return row+" · "+WalletCopy(call.status);
   }));
  }
 }
 void ShowWorkSubmission(StackPanel summary,Room room,TextBlock status,int seq){
  var work=room.fulfillment;
  if(work==null)return;
  if(work.state!="awaiting_submission"){
   summary.Children.Add(Text(work.state=="delivered"?"原单结果已交付":
    work.state=="submitted"?"原单任务已提交，待供应方执行":"原单履约回执待核",14));
   return;
  }
  if(room.side!="B"||room.deposit==null||room.deposit.state!="running")return;
  var fields=new StackPanel();

  string draftKey="work:"+room.source+":"+room.job+":"+room.version;
  string savedText;
  var task=new TextBox{MaxLength=8000,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=68,
   MaxHeight=165,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(7)};
  if(roomDrafts.TryGetValue(draftKey,out savedText))task.Text=savedText;
  task.TextChanged+=(s,e)=>{
   if(seq!=marketGeneration)return;
   if(task.Text.Length==0)roomDrafts.Remove(draftKey);else roomDrafts[draftKey]=task.Text;
  };
  fields.Children.Add(Text("任务说明",14));fields.Children.Add(task);
  var selected=(work.attachments??new WorkAttachment[0]).Select(item=>
   new CheckBox{Content=item.title,Tag=item,Margin=new Thickness(4)}).ToArray();
  if(selected.Length>0)fields.Children.Add(Text("仅包含你勾选的已授权文本附件",14));
  foreach(var choice in selected)fields.Children.Add(choice);
  var submit=WorkButton(Primary("",()=>{}),"确认提交任务");
  submit.Click+=async(s,e)=>{
   if(!submit.IsEnabled||seq!=marketGeneration)return;
   var text=task.Text.Trim();
   if(text.Length==0){SetWorkNotice(status,"请填写任务说明。");return;}
   var artifacts=selected.Where(choice=>choice.IsChecked==true).Select(choice=>(WorkAttachment)choice.Tag)
    .Select(item=>new{id=item.id,version=item.version}).ToArray();
   var payload=new{source=room.source,version=room.version,text,artifacts};
   string request=WorkRequest("work:",payload);
   string key=RequestFor(request);
   fields.IsEnabled=false;
   var result=await MarketCall<Room>(new{op="submit_work",payload.source,payload.version,payload.text,payload.artifacts,key},status,seq);
   fields.IsEnabled=true;
   if(seq!=marketGeneration)return;
   if(result!=null&&result.source==room.source&&result.version==room.version&&result.job==room.job&&
       result.fulfillment!=null&&new[]{"submitted","pending","delivered"}.Contains(result.fulfillment.state)){
    roomDrafts.Remove(draftKey);marketRequests.Remove(request);RoomView(result);
   }else{
    if(result!=null)status.Text="提交状态待核对，请更新协作记录。";
    status.BringIntoView();
   }
  };
  fields.Children.Add(submit);
  WorkSection(summary,fields,"提交原单任务");
 }
 static string WorkVersion(WorkAttachment item){
  return item.title+" · 版本 "+item.version+" · #"+item.id;
 }
 void HandoffWork(Room room,StackPanel summary,TextBlock status,int seq){
  var seg=room.segment;
  if(seg==null||room.deposit.state!="paused")return;
  if(seg.hasNext){
   summary.Children.Add(Text("已另开新段。本段按原报价独立结算。",14));return;
  }
  if(room.side!="B")return;
  var form=new StackPanel();
  form.Children.Add(Text("新段单独报价、缴纳保证金并确认开工。只填写可向新接单方披露的内容。",14));
  var peer=new TextBox{MaxLength=32,Padding=new Thickness(7)};
  var title=new TextBox{MaxLength=200,Padding=new Thickness(7),TextWrapping=TextWrapping.Wrap};
  form.Children.Add(Text("新接单方联系码",14));form.Children.Add(peer);
  form.Children.Add(Text("新段主题",14));form.Children.Add(title);
  var choices=(seg.deliveries??new WorkAttachment[0]).Where(x=>x.accepted).Select(x=>
   new CheckBox{Content=Text(WorkVersion(x),14),Tag=x,Margin=new Thickness(4)}).ToArray();
  if(choices.Length>0){
   form.Children.Add(Text("仅转交勾选的已验收版本，新接单方开工后可查看。复制不重复计费。",14));
   foreach(var box in choices)form.Children.Add(box);
  }
  var send=WorkButton(Primary("",()=>{}),"发起下一段协商");
  send.Click+=async(sender,args)=>{
   if(seq!=marketGeneration||!form.IsEnabled)return;
   if(String.IsNullOrWhiteSpace(peer.Text)||String.IsNullOrWhiteSpace(title.Text)){
    SetWorkNotice(status,"请填写新接单方联系码和新段主题。");return;
   }
   var artifacts=choices.Where(x=>x.IsChecked==true).Select(x=>((WorkAttachment)x.Tag).id).ToArray();
   var payload=new{op="handoff",source=room.source,version=room.version,peer=peer.Text.Trim(),title=title.Text.Trim(),artifacts};
   string request=WorkRequest("handoff:",payload);
   form.IsEnabled=false;
   var next=await MarketCall<Room>(new{payload.op,payload.source,payload.version,payload.peer,payload.title,
    payload.artifacts,key=RequestFor(request)},status,seq);
   if(seq!=marketGeneration)return;
   form.IsEnabled=true;
   if(next==null){status.BringIntoView();return;}
   if(next.side!="B"||String.IsNullOrWhiteSpace(next.source)||next.source==room.source||
      next.segment==null||next.segment.number!=seg.number+1||next.segment.buyerRoot!=(seg.buyerRoot??room.source)){
    SetWorkNotice(status,"未确认下一段，请更新协作记录。");return;
   }
   marketRequests.Remove(request);RoomView(next);
  };
  form.Children.Add(send);
  WorkSection(summary,form,"换接单方，重新议价");
 }
 static string WorkRequest(string prefix,object payload){
  using(var stream=new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(
    new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(payload))))
   return prefix+FileTransfer.Hash(stream);
 }
 async Task SaveWorkVersion(Room room,WorkAttachment item,string path,TextBlock status,int seq){
  Func<bool> current=()=>seq==marketGeneration&&privateMarket&&recentRoom==room.source;
  if(!current())return;
  string part=null;
  try{
   if(!String.Equals(System.IO.Path.GetExtension(path),System.IO.Path.GetExtension(item.title),StringComparison.OrdinalIgnoreCase)){
    SetWorkNotice(status,"请保留原文件扩展名。");return;
   }
   if(System.IO.File.Exists(path)){SetWorkNotice(status,"同名文件已存在，请换一个文件名。");return;}
   var result=await MarketCall<WorkFile>(new{op="download_artifact",room.source,room.version,
    artifact=item.id,artifactVersion=item.version},status,seq);
   if(!current())return;
   if(result==null){status.BringIntoView();return;}
   if(result.title!=item.title||result.size!=item.size||result.sha256!=item.sha256||
      result.size<1||result.size>8*1024*1024)throw new System.IO.InvalidDataException();
   var bytes=await Task.Run(()=>{
    var data=Convert.FromBase64String(result.base64);
    using(var stream=new System.IO.MemoryStream(data))
     if(data.Length!=item.size||FileTransfer.Hash(stream)!=item.sha256)throw new System.IO.InvalidDataException();
    return data;
   });
   if(!current())return;
   string temp=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".part");
   using(var file=new System.IO.FileStream(temp,System.IO.FileMode.CreateNew,System.IO.FileAccess.Write,System.IO.FileShare.None,65536,true)){
    part=temp;
    await file.WriteAsync(bytes,0,bytes.Length);
    await file.FlushAsync();
   }
   if(!current())return;
   System.IO.File.Move(part,path);
   part=null;
   SetWorkNotice(status,"已保存此版本。");
  }catch(System.IO.InvalidDataException){if(current())SetWorkNotice(status,"文件与所选版本不一致，请更新协作记录。");}
  catch(System.IO.IOException){if(current())SetWorkNotice(status,"未完成保存，请检查文件位置并使用新文件名。");}
  catch{if(current())SetWorkNotice(status,"未能保存，请核对此版本并重试。");}
  finally{
   if(part!=null)try{System.IO.File.Delete(part);}catch{if(current())SetWorkNotice(status,"临时文件未能清理，请检查保存目录。");}
  }
 }
 ListBox WorkProjects(Room room,StackPanel fields){
  var projects=room.segment.projects;
  var choices=new ListBox{MaxHeight=116,SelectionMode=SelectionMode.Single};
  foreach(var p in projects)
   choices.Items.Add(new ListBoxItem{Content=Text(p.name+" · #"+p.id+" · 修订 "+p.rev,14),Tag=p});
  fields.Children.Add(Text("已授权项目",14,true));fields.Children.Add(choices);
  return choices;
 }
 void SelectWorkFile(Button pick,TextBlock description,string path){
  pick.Tag=null;
  try{
   var file=new System.IO.FileInfo(path);
   if(!file.Exists||file.Length<1||file.Length>8*1024*1024||file.Name.Length>128||
      !new[]{".txt",".md",".pdf",".docx",".xlsx",".pptx",".png",".jpg",".jpeg",".zip"}.Contains(file.Extension,StringComparer.OrdinalIgnoreCase)){
    description.Text="请选择支持的非空文件，最大 8 MiB，文件名不超过 128 个字符。";return;
   }
   description.Text=file.Name+" · "+file.Length+" 字节";
   pick.Tag=file;
  }catch{description.Text="无法读取文件信息，请重新选择。";}
 }
 void PrepareWorkFile(Room room,StackPanel parent,TextBlock status,int seq){
  var fields=new StackPanel();
  var choices=WorkProjects(room,fields);
  var pick=WorkButton(Btn("",()=>{}),"选择文件");
  var description=Text("支持 TXT、MD、PDF、Office 文档、PNG、JPG、ZIP，最大 8 MiB。",14);
  description.Name="WorkFileDescription";
  fields.Children.Add(pick);fields.Children.Add(description);
  pick.Click+=(sender,args)=>{
   if(seq!=marketGeneration)return;
   var open=new Microsoft.Win32.OpenFileDialog{CheckFileExists=true,Multiselect=false,
    Filter="成果文件|*.txt;*.md;*.pdf;*.docx;*.xlsx;*.pptx;*.png;*.jpg;*.jpeg;*.zip"};
   if(open.ShowDialog(this)==true&&seq==marketGeneration)SelectWorkFile(pick,description,open.FileName);
  };
  fields.Children.Add(Text("本段发单方 · "+room.peer+"　保存时上传副本，核对后再交付。",14));
  var save=WorkButton(Primary("",()=>{}),"保存文件副本");
  System.IO.FileInfo pending=null;string prior=null;
  save.Click+=async(sender,args)=>{
   if(seq!=marketGeneration||!fields.IsEnabled)return;
   var file=pick.Tag as System.IO.FileInfo;
   var option=choices.SelectedItem as ListBoxItem;
   if(option==null||file==null){SetWorkNotice(status,"请选择已授权项目和文件。");return;}
   var selected=(WorkProject)option.Tag;
   fields.IsEnabled=false;
   try{
    var content=await Task.Run(()=>{
     using(var stream=System.IO.File.Open(file.FullName,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.Read)){
      if(stream.Length!=file.Length||System.IO.File.GetLastWriteTimeUtc(file.FullName)!=file.LastWriteTimeUtc)
       throw new System.IO.InvalidDataException();
      var bytes=new byte[stream.Length];
      for(int offset=0;offset<bytes.Length;){
       int read=stream.Read(bytes,offset,bytes.Length-offset);
       if(read<=0)throw new System.IO.InvalidDataException();
       offset+=read;
      }
      using(var snapshot=new System.IO.MemoryStream(bytes))
       return new{sha256=FileTransfer.Hash(snapshot),base64=Convert.ToBase64String(bytes)};
     }
    });
    if(seq!=marketGeneration||pick.Tag!=file)return;
    if(pending==file&&prior!=content.sha256)throw new System.IO.InvalidDataException();
    pending=file;prior=content.sha256;
    var payload=new{action="artifact_file_create",room.source,room.version,selected.sku,project=selected.id,
     project_rev=selected.rev,title=file.Name,content.sha256};
    string request=WorkRequest("prepare-file:",payload);
    var latest=await MarketCall<Room>(new{payload.action,payload.source,payload.version,payload.sku,payload.project,
     payload.project_rev,payload.title,payload.sha256,content.base64,key=RequestFor(request)},status,seq,true);
    if(seq!=marketGeneration)return;
    if(latest==null){status.BringIntoView();return;}
    if(latest.source!=room.source||latest.version!=room.version||latest.job!=room.job||latest.side!="A"){
     SetWorkNotice(status,"原单已变化，请更新协作记录。");return;
    }
    marketRequests.Remove(request);RoomView(latest);
   }catch(System.IO.InvalidDataException){if(seq==marketGeneration)SetWorkNotice(status,"文件已变化，请重新选择并核对原记录。");}
   catch{if(seq==marketGeneration)SetWorkNotice(status,"未能读取文件，请重新选择。");}
   finally{fields.IsEnabled=true;}
  };
  fields.Children.Add(save);WorkSection(parent,fields,"新建文件成果");
 }
 void PrepareWork(Room room,StackPanel parent,TextBlock status,int seq){
  var projects=room.segment.projects;
  if(projects==null)return;
  if(projects.Length==0){
   parent.Children.Add(Text("当前工作区暂无可用项目，请在项目获授权后更新协作记录。",14));return;
  }
  var fields=new StackPanel();
  var choices=WorkProjects(room,fields);
  var title=new TextBox{MaxLength=80,Padding=new Thickness(7)};
  var note=new TextBox{MaxLength=4000,Padding=new Thickness(7),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
   MinHeight=68,MaxHeight=165,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  fields.Children.Add(Text("成果标题",14));fields.Children.Add(title);
  fields.Children.Add(Text("成果正文",14));fields.Children.Add(note);
  fields.Children.Add(Text("本段发单方 · "+room.peer+"　保存后请核对版本，再点交付。",14));
  var save=WorkButton(Primary("",()=>{}),"保存成果版本");
  save.Click+=async(sender,args)=>{
   if(seq!=marketGeneration||!fields.IsEnabled)return;
   var option=choices.SelectedItem as ListBoxItem;
   if(option==null||String.IsNullOrWhiteSpace(title.Text)||String.IsNullOrWhiteSpace(note.Text)){
    SetWorkNotice(status,"请选择已授权项目并填写成果标题和正文。");return;
   }
   var selected=(WorkProject)option.Tag;
   var payload=new{op="prepare_artifact",room.source,room.version,selected.sku,project=selected.id,
    project_rev=selected.rev,title=title.Text.Trim(),body=note.Text};
   string request=WorkRequest("prepare:",payload);
   fields.IsEnabled=false;
   var latest=await MarketCall<Room>(new{payload.op,payload.source,payload.version,payload.sku,payload.project,
    payload.project_rev,payload.title,payload.body,key=RequestFor(request)},status,seq);
   if(seq!=marketGeneration)return;
   fields.IsEnabled=true;
   if(latest==null){status.BringIntoView();return;}
   if(latest.source!=room.source||latest.version!=room.version||latest.job!=room.job||latest.side!="A"){
    SetWorkNotice(status,"原单已变化，请更新协作记录。");return;
   }
   marketRequests.Remove(request);RoomView(latest);
  };
  fields.Children.Add(save);
  WorkSection(parent,fields,"新建文本成果");
  PrepareWorkFile(room,parent,status,seq);
 }
 void WorkDeliveries(Room room,StackPanel summary,TextBlock status,int seq){
  var seg=room.segment;
  if(seg==null||(room.deposit.state!="running"&&room.deposit.state!="paused"))return;
  var source=room.source;var version=room.version;
  Action<StackPanel,WorkAttachment,bool> submit=(parent,item,accept)=>{
   var button=WorkButton(Btn("",()=>{}),accept?"验收此版本":"交付此版本");
   button.Click+=async(sender,args)=>{
    if(seq!=marketGeneration||!button.IsEnabled)return;
    button.IsEnabled=false;
    var latest=await MarketCall<Room>(new{op=accept?"accept_artifact":"deliver_artifact",source,version,
     artifact=item.id,artifactVersion=item.version},status,seq);
    if(seq!=marketGeneration)return;
    button.IsEnabled=true;
    if(latest==null){status.BringIntoView();return;}
    if(latest.source!=source||latest.job!=room.job||latest.version!=version||latest.side!=room.side){
     SetWorkNotice(status,"原单已变化，请更新协作记录。");return;
    }
    RoomView(latest);
   };
   parent.Children.Add(button);
  };
  if(room.side=="A"&&!seg.hasNext){
   var panel=new StackPanel();
   panel.Children.Add(Text("仅交付所选版本。验收后，发单方可以将该版本转交下一位接单方。",14));
   PrepareWork(room,panel,status,seq);
   foreach(var choice in seg.available??new WorkAttachment[0]){
    panel.Children.Add(Text(WorkVersion(choice),14,true));
    if(choice.supported==false)panel.Children.Add(Text("此版本暂不支持交付",14));
    else submit(panel,choice,false);
   }
   WorkSection(summary,panel,"交付成果");
  }
  Action<WorkAttachment[],bool> show=(items,inherited)=>{
   if(items==null||items.Length==0)return;
   var list=new StackPanel();
   foreach(var item in items){
    list.Children.Add(Text(WorkVersion(item),14,true));
    if(item.kind=="file"){
     list.Children.Add(Text("文件 · "+item.size+" 字节",14));
     var download=WorkButton(Btn("",()=>{}),"下载此版本");
     download.Click+=async(sender,args)=>{
      if(seq!=marketGeneration||!download.IsEnabled)return;
      var ext=System.IO.Path.GetExtension(item.title);
      var save=new Microsoft.Win32.SaveFileDialog{FileName=System.IO.Path.GetFileName(item.title),
       DefaultExt=ext,Filter="原格式 (*"+ext+")|*"+ext};
      save.OverwritePrompt=false;
      save.FileOk+=(owner,eventArgs)=>{
       if(System.IO.File.Exists(save.FileName)){
        eventArgs.Cancel=true;
        MessageBox.Show("请使用新文件名，原文件将保留。","下载此版本",MessageBoxButton.OK,MessageBoxImage.Information);
       }
      };
      if(save.ShowDialog(this)!=true||seq!=marketGeneration)return;
      download.IsEnabled=false;
      try{await SaveWorkVersion(room,item,save.FileName,status,seq);}
      finally{download.IsEnabled=true;}
     };
     list.Children.Add(download);
    }else list.Children.Add(Text(item.body??"",14));
    list.Children.Add(Text("SHA-256　"+item.sha256,13));
    if(item.accepted)list.Children.Add(Text("已验收",14,true));
    else if(!inherited&&room.side=="B"){
     list.Children.Add(Text("验收后保留本版副本，不自动付款。",14));
     submit(list,item,true);
    }else list.Children.Add(Text("待验收",14));
   }
   WorkSection(summary,list,inherited?"上段转交的成果":"本段交付");
  };
  show(seg.inherited,true);show(seg.deliveries,false);
 }
 sealed class ChainTotal{
  public decimal held;
  public decimal? paid,returned;
 }
 static string SegmentMoney(string currency,decimal? amount){
  return amount.HasValue?currency+" "+(amount.Value/100m).ToString("F2",CultureInfo.InvariantCulture):"待核对";
 }
 void ChainLedger(Room current,TextBlock status,int seq){
  if(current.side!="B"||current.segment==null||String.IsNullOrWhiteSpace(current.segment.buyerRoot))return;
  string root=current.segment.buyerRoot;
  var button=Btn("整单对账",()=>{});
  var body=new StackPanel{Visibility=Visibility.Collapsed};
  panel.Children.Add(button);panel.Children.Add(body);
  button.Click+=async(sender,args)=>{
   if(seq!=marketGeneration||!button.IsEnabled)return;
   if(body.Visibility==Visibility.Visible){
    body.Visibility=Visibility.Collapsed;body.Children.Clear();button.Content="整单对账";return;
   }
   button.IsEnabled=false;
   var result=await MarketCall<MarketResponse>(new{op="self"},status,seq);
   if(seq!=marketGeneration)return;
   button.IsEnabled=true;
   if(result==null){status.BringIntoView();return;}
   var rooms=(result.rooms??new Room[0]).Where(x=>x!=null&&x.side=="B"&&x.segment!=null&&x.segment.buyerRoot==root)
    .OrderBy(x=>x.segment.number).ToArray();
   if(rooms.Length<2||rooms[0].source!=root||!rooms.Any(x=>x.source==current.source)||
      rooms.Select(x=>x.source).Distinct().Count()!=rooms.Length||
      rooms.Where((x,i)=>x.segment.number!=i+1||x.segment.hasNext!=(i+1<rooms.Length)).Any()){
    SetWorkNotice(status,"分段记录不完整，请更新记录后核对。");return;
   }
   var totals=new Dictionary<string,ChainTotal>();
   var details=new StackPanel();
   foreach(var room in rooms){
    var seg=room.segment;var z=seg.settlement;var d=room.deposit;var q=room.quote;
    var unit=q==null?"":q.currency;
    bool bound=room.job.HasValue&&q!=null&&q.amount>0&&(unit=="CNY"||unit=="USDT")&&
     d!=null&&d.currency==unit&&d.amount==q.amount;
    bool funded=bound&&new[]{"awaiting_start","running","paused"}.Contains(d.state);
    string state=!room.job.HasValue?"协商中":!bound?"待核对":d.state=="awaiting_deposit"?"待缴保证金":!funded?"到账待核":
     d.state=="paused"?"暂停待对账":d.state=="running"?"执行中":"待开工";
    long? paid=null,returned=null;
    if(funded&&z!=null){
     bool closed=z.state=="settled",agreed=z.state=="agreed";
     bool valid=z.amount>=0&&z.refund>=0&&z.amount<=q.amount&&z.refund==q.amount-z.amount;
     if((closed||agreed)&&(!valid||(z.paidConfirmed.HasValue&&z.paidConfirmed!=z.amount)||
        (z.refundConfirmed.HasValue&&z.refundConfirmed!=z.refund)))state="结算待核";
     else{
      paid=closed?z.amount:agreed?z.paidConfirmed:null;
      returned=closed?z.refund:agreed?z.refundConfirmed:null;
      if(closed)state="已结算";
      else if(agreed)state=paid.HasValue||returned.HasValue?"部分到账，待结清":"方案已确认，款项待核";
      else if(z.state=="disputed")state="结算有异议";
      ChainTotal sum;
      if(!totals.TryGetValue(unit,out sum))totals[unit]=sum=new ChainTotal();
      sum.held+=q.amount-(paid??0)-(returned??0);
      if(paid.HasValue)sum.paid=(sum.paid??0)+paid.Value;
      if(returned.HasValue)sum.returned=(sum.returned??0)+returned.Value;
     }
    }
    var part=(StackPanel)Card("第 "+seg.number+" 段 · "+room.peer+" · "+state,room.title,details).Child;
    if(q!=null){
     part.Children.Add(Text((room.job.HasValue?"约定 ":"报价 ")+SegmentMoney(unit,q.amount)+" · 第 "+room.version+" 版",14,true));
     foreach(var rate in q.rates??new PriceLine[0])
      part.Children.Add(Text("约定单价 · "+rate.provider+" · "+rate.model+" · "+SegmentMoney(unit,rate.price)+" / 百万 Token",14));
    }
    if(paid.HasValue||returned.HasValue)
     part.Children.Add(Text("已付 "+SegmentMoney(unit,paid)+"　已退 "+SegmentMoney(unit,returned),14));
    var st=room.statement;
    if(bound&&st!=null&&st.currency==unit&&st.version==room.version&&st.cap==q.amount){
     var rows=st.rows??new ActualModel[0];
     foreach(var line in rows.Where(x=>ValidMarketModel(x.model)).Select(x=>x.provider+" · "+x.model+" · "+x.status).Distinct())
      part.Children.Add(Text("实际使用　"+line,14));
     if(!rows.Any(x=>ValidMarketModel(x.model)))part.Children.Add(Text("实际模型待核",14));
     if(rows.Any(x=>x.status=="未约定此模型或单价"))part.Children.Add(Text("模型或单价不符，相关用量未计费",14,true));
     if(st.eligible!=null)part.Children.Add(Text("按约核算 "+unit+" "+st.eligible+(st.pending?" · 另有待核项":""),14));
    }
    if(seg.inherited!=null&&seg.inherited.Length>0)part.Children.Add(Text("承接上段 "+seg.inherited.Length+" 件成果 · 复制不计 Token 费",14));
    part.Children.Add(Text("本段已验收 "+(seg.deliveries??new WorkAttachment[0]).Count(x=>x.accepted)+" 件",14));
    if(room.source==current.source)part.Children.Add(Text("当前段",14,true));
    else part.Children.Add(Btn("查看本段",async()=>{
     var fresh=await MarketCall<Room>(new{op="get",source=room.source},status,seq);
     if(fresh!=null&&fresh.side=="B"&&fresh.source==room.source&&fresh.segment!=null&&fresh.segment.buyerRoot==root)RoomView(fresh);
    }));
   }
   foreach(var pair in totals){
    var sum=pair.Value;
    body.Children.Add(Text("待结清 "+SegmentMoney(pair.Key,sum.held),15,true));
    body.Children.Add(Text(sum.paid.HasValue||sum.returned.HasValue?
     "已付 "+SegmentMoney(pair.Key,sum.paid)+"　已退 "+SegmentMoney(pair.Key,sum.returned):"尚无结算回执",14));
   }
   if(totals.Count==0)body.Children.Add(Text("尚无可核实的到账记录",14));
   body.Children.Add(Text("按币种汇总已核实资金，分段报价和用量核算不重复相加。",14));
   body.Children.Add(details);button.Content="收起整单对账";body.Visibility=Visibility.Visible;button.BringIntoView();
  };
 }
 void SegmentActions(Room room,StackPanel summary,TextBlock status,int seq){
  bool running=room.deposit.state=="running";
  if(!running&&room.deposit.state!="paused")return;
  var body=new StackPanel();
  var s=room.segment==null?null:room.segment.settlement;
  var source=room.source;var version=room.version;
  var key="segment:"+source+":"+room.job+":"+version+":"+(running?"pause":s==null?"":s.revision.ToString());
  Func<long?,string> money=x=>x.HasValue?room.quote.currency+" "+(x.Value/100m).ToString("F2",CultureInfo.InvariantCulture):"待核对";
  Action<string,Func<object>> action=(label,request)=>{
   var button=WorkButton(Btn("",()=>{}),label);
   button.Click+=async(sender,args)=>{
    if(!body.IsEnabled||seq!=marketGeneration)return;
    var payload=request();if(payload==null)return;
    body.IsEnabled=false;
    var latest=await MarketCall<Room>(payload,status,seq);
    if(seq!=marketGeneration)return;
    body.IsEnabled=true;
    if(latest==null){status.BringIntoView();return;}
    if(latest.source!=source||latest.version!=version||latest.job!=room.job||latest.side!=room.side){
     SetWorkNotice(status,"原单已变化，请更新协作记录。");return;
    }
    roomDrafts.Remove(key);roomDrafts.Remove(key+":amount");
    RoomView(latest);
   };
   body.Children.Add(button);
  };
  if(!running){
   summary.Children.Add(Text("断点或交付　"+room.deposit.checkpoint,14));
   if(s==null||!s.revision.HasValue){summary.Children.Add(Text("本段结算待核对",14));return;}
   var revision=s.revision.Value;
   string state=s.state=="pending"?"待提议":s.state=="proposed"?"待对方确认":s.state=="agreed"?"双方已同意 · 款项待核":
    s.state=="disputed"?"有异议 · 暂缓结算":s.state=="settled"?"已结算":"待核对";
   summary.Children.Add(Text("本段结算 · "+state,14,true));
   if(s.proposer=="A"||s.proposer=="B"){
    body.Children.Add(Text((s.proposer==room.side?"本人":"对方")+"提议　"+s.reason,14));
    body.Children.Add(Text("接单方所得　"+money(s.amount)+"　退回发单方　"+money(s.refund),14));
    if(s.state=="agreed"&&(s.paidConfirmed.HasValue||s.refundConfirmed.HasValue))
     body.Children.Add(Text("实际到账　"+money(s.paidConfirmed)+"　实际退款　"+money(s.refundConfirmed),14));
    if(s.state=="proposed"&&s.proposer!=room.side&&s.amount>=0&&s.refund>=0&&s.amount<=room.quote.amount&&s.refund==room.quote.amount-s.amount){
     action("提出异议",()=>new{op="dispute_settlement",source,version,revision});
     action("确认结算方案",()=>new{op="accept_settlement",source,version,revision});
    }
   }
  }
  if(running||s.state=="pending"||s.state=="disputed"){
   Func<string,int,TextBox> field=(id,max)=>{
    string saved;roomDrafts.TryGetValue(id,out saved);
    var box=new TextBox{Text=saved??"",MaxLength=max,Padding=new Thickness(7),TextWrapping=TextWrapping.Wrap,
     AcceptsReturn=max>14,MaxHeight=135,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    box.TextChanged+=(sender,args)=>{if(seq==marketGeneration)roomDrafts[id]=box.Text;};
    body.Children.Add(box);return box;
   };
   TextBox price=null;
   if(!running){
    body.Children.Add(Text("拟付接单方金额（"+room.quote.currency+"） · 保证金 "+money(room.quote.amount),14));
    price=field(key+":amount",14);
   }
   body.Children.Add(Text(running?"断点说明或交付引用":"验收与计费依据",14));
   var note=field(key,running?2000:500);
   if(!running)body.Children.Add(Text("剩余保证金拟退回发单方。双方确认方案后仍需核实付款回执。",14));
   action(running?"暂停或提交验收":"提交结算方案",()=>{
    var reason=note.Text.Trim();
    if(reason.Length==0){SetWorkNotice(status,running?"请填写断点说明或交付引用":"请填写验收与计费依据");return null;}
    if(running)return new{op="pause",source,version,checkpoint=reason};
    decimal value;
    if(!System.Text.RegularExpressions.Regex.IsMatch(price.Text,@"\A[0-9]{1,11}(\.[0-9]{1,2})?\z")||
     !Decimal.TryParse(price.Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value)||value*100>room.quote.amount){
     SetWorkNotice(status,"金额须在保证金范围内，最多两位小数。");return null;
    }
    return new{op="propose_settlement",source,version,revision=s.revision.Value,amount=(long)(value*100),reason};
   });
  }
  if(body.Children.Count>0)WorkSection(summary,body,running?"暂停与验收":"本段结算方案");
 }
 void PrivateWorkActions(Room room,StackPanel summary,TextBlock status,int seq){
    var q=room.quote;
    var state=room.deposit==null?"":room.deposit.state;
    bool boundFunding=room.deposit!=null&&room.deposit.amount==q.amount&&room.deposit.currency==q.currency;
    if(!boundFunding||!room.canChat){
     summary.Children.Add(Text("原单金额、币种或授权待核对，请更新协作记录。",14));
     return;
    }
    if(state=="awaiting_deposit"){
     summary.Children.Add(BindDesktopCopy(Text("",14),TextBlock.TextProperty,()=>String.Format(
      WalletCopy("需求方待缴保证金 · {0} {1}"),q.currency,(q.amount/100m).ToString("F2",CultureInfo.InvariantCulture))));
     summary.Children.Add(Text("保证金仅以平台原单到账为准",14));
     if(room.side=="B"){
      var open=WorkButton(Primary("",()=>{}),"打开平台保证金订单");
      open.Click+=async(s,e)=>{
       if(!open.IsEnabled||seq!=marketGeneration)return;
       open.IsEnabled=false;
       try{
        var order=await MarketCall<HoldCheckout>(new{op="hold_checkout",source=room.source,version=room.version},status,seq);
        if(seq!=marketGeneration)return;
        if(order==null||order.source!=room.source){
         SetWorkNotice(status,"未确认原单，请更新协作记录后再试。");return;
        }
        var destination=order.state=="ready"?CenterSession.CollaborationCheckoutUri(order.path):null;
        if(destination!=null){
         System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(destination.AbsoluteUri){UseShellExecute=true});
        }else SetWorkNotice(status,order.state=="checking"?"正在核对原付款，请勿重复支付。":
            order.state=="closed"?"请更新原单，核对到账状态。":"当前未取得平台保证金订单。");
       }catch(System.ComponentModel.Win32Exception){SetWorkNotice(status,"未能打开平台保证金订单。");}
       finally{open.IsEnabled=true;}
      };
      summary.Children.Add(open);
     }
    }
    if(state=="awaiting_start"&&(room.side=="A"||room.side=="B")&&
       !(room.deposit.confirmed??new string[0]).Contains(room.side)){
     var start=WorkButton(Primary("",()=>{}),"确认开工");
     start.Click+=async(s,e)=>{
      if(!start.IsEnabled||seq!=marketGeneration)return;
      start.IsEnabled=false;
      var latest=await MarketCall<Room>(new{op="start",source=room.source,version=room.version},status,seq);
      start.IsEnabled=true;
      if(latest!=null&&latest.source==room.source&&latest.version==room.version&&latest.job==room.job)RoomView(latest);
      else if(seq==marketGeneration){if(latest!=null)status.Text="原单已变化，请更新协作记录。";status.BringIntoView();}
     };
     summary.Children.Add(start);
    }
    if(state=="awaiting_start"&&(room.deposit.confirmed??new string[0]).Contains(room.side))
     summary.Children.Add(Text("本人已确认，等待对方开工。",14));
    ShowOrderUsage(summary,room);
    ShowWorkSubmission(summary,room,status,seq);
    WorkDeliveries(room,summary,status,seq);
    SegmentActions(room,summary,status,seq);
    HandoffWork(room,summary,status,seq);
 }
#endif
 void Agreement(Room room,TextBlock status,int seq){
  var q=room.quote;
  if(q!=null){
   string details=QuoteDetails(q);
   var summary=(StackPanel)Card("协作报价 · 第 "+room.version+" 版",details).Child;
   if(room.job.HasValue){
    var state=room.deposit==null?"":room.deposit.state;
    string label=state=="running"?"执行中":state=="paused"?"已暂停":state=="awaiting_deposit"?"等待保证金到账":state=="awaiting_start"?"等待双方确认开工":"等待核对";
    summary.Children.Add(Text("原任务 #"+room.job+" · "+label,14,true));
#if UNIFIED
    PrivateWorkActions(room,summary,status,seq);
#endif
    if(room.side=="A" && state=="running")summary.Children.Add(AcpCheckButton());
    return;
   }
   var confirmed=room.confirmed??new string[0];
   summary.Children.Add(Text((confirmed.Contains("A")?"接单方已确认":"接单方待确认")+" · "+(confirmed.Contains("B")?"发单方已确认":"发单方待确认"),14));
   if(room.canChat&&!confirmed.Contains(room.side)){
    var confirm=Primary("确认本版报价",()=>{});summary.Children.Add(confirm);
    confirm.Click+=async(s,e)=>{
     if(seq!=marketGeneration||MessageBox.Show(details+Environment.NewLine+"双方确认后生成任务，保证金到账并经双方确认开工后执行。此处不扣款。","核对第 "+room.version+" 版报价",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     confirm.IsEnabled=false;
     var updated=await MarketCall<Room>(new{op="confirm",source=room.source,version=room.version},status,seq);
     confirm.IsEnabled=true;if(updated!=null)RoomView(updated);
    };
   }
  }
  if(!room.canChat||room.job.HasValue)return;
  var fields=new StackPanel{Margin=new Thickness(8)};
#if UNIFIED
  WorkSection(panel,fields,q==null?"填写协作报价":"调整报价，双方需重新确认");
#else
  var box=new Expander{Header=q==null?"填写协作报价":"调整报价，双方需重新确认",Content=fields,Margin=new Thickness(6)};
  panel.Children.Add(box);
#endif
  var entries=new List<TextBox>();
  var names=new[]{"工作范围","交付内容","验收条件","工期","约定金额"};
  var values=q==null?new string[5]:new[]{q.scope,q.deliverable,q.acceptance,q.schedule,(q.amount/100m).ToString("F2",CultureInfo.InvariantCulture)};
  for(int i=0;i<5;i++){
   fields.Children.Add(Text(names[i],14));var entry=new TextBox{Text=values[i]??"",MaxLength=1000,Padding=new Thickness(11)};
   fields.Children.Add(entry);entries.Add(entry);
  }
  fields.Children.Add(Text("币种",14));
  var currency=new ComboBox{ItemsSource=new[]{"CNY","USDT"},SelectedIndex=q!=null&&q.currency=="USDT"?1:0,Padding=new Thickness(7)};
  fields.Children.Add(currency);
  if(q!=null&&q.rates!=null&&q.rates.Length>0){
   currency.IsEnabled=false;
   fields.Children.Add(Text("沿用上方模型单价和币种。",13));
  }
  var submitQuote=Primary("提交报价",()=>{});fields.Children.Add(submitQuote);
  submitQuote.Click+=async(s,e)=>{
   decimal amount;
   if(entries.Any(x=>String.IsNullOrWhiteSpace(x.Text))||!Decimal.TryParse(entries[4].Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount)||amount<0||amount>10000000000m||Decimal.Round(amount,2)!=amount){status.Text="请填写完整约定和有效金额。";return;}
   var args=new Dictionary<string,object>{{"op","quote"},{"source",room.source},{"version",room.version},{"scope",entries[0].Text},{"deliverable",entries[1].Text},{"acceptance",entries[2].Text},{"schedule",entries[3].Text},{"currency",currency.SelectedItem},{"amount",(long)(amount*100)}};
   if(q!=null&&q.rates!=null&&q.rates.Length>0)args["rates"]=q.rates;
   args["key"]=RequestFor(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(args));
   submitQuote.IsEnabled=false;
   var updated=await MarketCall<Room>(args,status,seq);submitQuote.IsEnabled=true;
   if(updated!=null)RoomView(updated);
  };
 }
 void RoomView(Room room){
  int seq=++marketGeneration;
#if UNIFIED
  var tabs=ShowCollaborationTab?panel.Children.OfType<DockPanel>().FirstOrDefault(p=>p.Children.OfType<Button>().Count()==5):null;
#endif
  panel.Children.Clear();scroll.ScrollToTop();
  recentRoom=room.source;
  panel.Children.Add(Btn("最小化",()=>{
   if(privateMarket){ShowView("任务协作");return;}
   int serial=++marketGeneration;panel.Children.Clear();
   var back=Btn("返回任务协作",()=>ShowView("任务协作"));panel.Children.Add(back);
   var inbox=Btn("我的沟通",()=>ShowView("任务协作"));panel.Children.Add(inbox);
   var list=new StackPanel();ConversationList(list,inbox,serial,null);panel.Children.Add(list);
  }));
  panel.Children.Add(Text(room.title,20,true));
  var status=Text(room.canChat?"协作沟通":"成交前双方会员均须有效。");
  if(!privateMarket&&room.canChat){
   var another=Btn("另开任务",()=>{});
   another.Click+=async(s,e)=>{
    if(seq!=marketGeneration||!another.IsEnabled)return;
    var request="another:"+room.source;
    another.IsEnabled=false;
    status.Text="正在读取新任务…";
    var fresh=await MarketCall<Room>(new{op="another",source=room.source,request=RequestFor(request)},status,seq);
    if(seq!=marketGeneration)return;
    another.IsEnabled=true;
    if(fresh!=null&&!String.IsNullOrWhiteSpace(fresh.source)&&fresh.source!=room.source&&fresh.side==room.side){
     marketRequests.Remove(request);RoomView(fresh);
    }else if(status.Text=="正在读取新任务…")status.Text="未确认新任务，请更新协作记录后重试。";
   };
   panel.Children.Add(another);
  }
#if UNIFIED
  unifiedRoomSurface=privateMarket?null:status;
  status.Unloaded+=(s,e)=>{if(unifiedRoomSurface==status)unifiedRoomSurface=null;};
  if(room.canChat&&room.aiConnected.HasValue)
   status.Text=room.aiConnected.Value?"供应方 AI 已接通":"供应方对话 · AI 未接通，仅可沟通。";
#endif
  panel.Children.Add(status);
  panel.Children.Add(Btn("更新协作记录",async()=>{var fresh=await MarketCall<Room>(new{op="get",source=room.source},status,seq);if(fresh!=null)RoomView(fresh);}));
  if(privateMarket){
#if UNIFIED
   ChainLedger(room,status,seq);
#endif
   Agreement(room,status,seq);
  }
  else if(room.events!=null&&room.events.Length>0){
   if(room.more)panel.Children.Add(Btn("更早消息",async()=>{
    var page=await MarketCall<Room>(new{op="older",source=room.source,before=room.events[0].id},status,seq);
    if(page!=null&&page.source==room.source)RoomView(page);
   }));
   var ids=room.events.Where(m=>m.unread&&m.id!=null).Select(m=>m.id).ToArray();
   if(ids.Length>0){
    Button mark=null;
    mark=Btn("本页已读 · "+ids.Length,async()=>{
     var ok=await MarketCall<MarketResponse>(new{op="seen",source=room.source,ids=ids},status,seq);
     if(ok!=null)mark.Visibility=Visibility.Collapsed;
    });
    panel.Children.Add(mark);
   }
  }
  foreach(var ev in room.events??new MarketEvent[0]){
   if((ev.op=="say"||privateMarket&&(ev.op=="submit_work"||ev.op=="fulfillment_result"))&&ev.details!=null&&ev.details.ContainsKey("text"))
   {
    bool mine=ev.side==room.side;
    var msg=Text(Convert.ToString(ev.details["text"]));
    if(ev.op!="say")panel.Children.Add(Text(ev.op=="submit_work"?"需求方提交的原单任务":"原单模型交付结果",14,true));
    msg.Foreground=Ink(mine?"#ffffff":"#17345e");
    panel.Children.Add(new Border{Child=msg,MaxWidth=530,CornerRadius=new CornerRadius(12),
     Margin=new Thickness(5),Padding=new Thickness(9,4,9,4),Background=Ink(mine?"#0759c7":"#ffffff"),
     HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left});
   }
  }
  var body=new TextBox{TextWrapping=TextWrapping.Wrap,MaxLength=privateMarket?4000:1000,Padding=new Thickness(12),IsEnabled=room.canChat};
  StyleChatInput(body);
  if(room.canChat&&roomDrafts.ContainsKey(room.source))body.Text=roomDrafts[room.source];
  body.TextChanged+=(s,e)=>{
   if(seq!=marketGeneration)return;
   if(body.Text.Length==0)roomDrafts.Remove(room.source);else roomDrafts[room.source]=body.Text;
   marketRequests.Remove("draft:"+room.source);
  };
  panel.Children.Add(body);
  var send=Primary("发送",()=>{});send.IsEnabled=room.canChat;
#if UNIFIED
            if(!privateMarket)body.MaxLength=0; // The service counts Unicode code points, WPF counts UTF-16 units.
  if(!privateMarket&&room.canChat&&room.side=="B"&&room.aiConnected.HasValue)
   AddSupplyExecution(room,seq,body,send,status);
  else
#endif
  panel.Children.Add(send);
  if(!privateMarket)ShowConversations(room);
#if UNIFIED
  if(tabs!=null){
   showMyCollaboration=true;
   SelectCollaborationTab(tabs,tabs.Children.OfType<Button>().Last());
   panel.Children.Insert(0,tabs);
  }
#endif
  string last=null,key=null;
  send.Click+=async(s,e)=>{
   if(String.IsNullOrWhiteSpace(body.Text))return;
#if UNIFIED
                if(!privateMarket&&body.Text.Length>1000&&body.Text.Where(ch=>!Char.IsLowSurrogate(ch)).Skip(1000).Any()){
    status.Text="人工消息最多 1000 个字符，请缩短后再发送。草稿已保留。";
    status.BringIntoView();
    return;
   }
#endif
   if(body.Text!=last){last=body.Text;key=RequestFor("draft:"+room.source);}
   send.IsEnabled=false;body.IsReadOnly=true;
   var result=await MarketCall<Room>(new{op="say",source=room.source,key,text=last},status,seq);
   if(result!=null&&result.source==room.source){
    roomDrafts.Remove(room.source);marketRequests.Remove("draft:"+room.source);RoomView(result);
   }
   else{send.IsEnabled=true;body.IsReadOnly=false;}
  };
 }
}
