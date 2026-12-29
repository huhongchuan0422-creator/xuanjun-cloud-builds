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
 }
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
 sealed class Phase{public string state{get;set;}public string[] confirmed{get;set;}}
 sealed class Room{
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
 void ResetMarket(){recentRoom=null;roomDrafts.Clear();privateMarket=false;Array.Clear(offerDraft,0,offerDraft.Length);Array.Clear(requestDraft,0,requestDraft.Length);marketGeneration++;marketRequests.Clear();findTasks=false;}
 string RequestFor(string key){
  if(!marketRequests.ContainsKey(key))marketRequests[key]=Guid.NewGuid().ToString("N");
  return marketRequests[key];
 }
 async Task<T> MarketCall<T>(object request,TextBlock status,int seq) where T:class{
  var source=session;
  if(source==null||seq!=marketGeneration)return null;
  try{
   bool internalScope=privateMarket;
   var value=await Task.Run(()=>internalScope?source.Collaboration<T>(request):source.PublicMarket<T>(request));
   if(source==session&&seq==marketGeneration&&value is Room&&((Room)(object)value).reason=="MEMBERSHIP_REQUIRED"){
    status.Text="双方会员均有效才能沟通。";return null;
   }
   if(source==session&&seq==marketGeneration)return value;
  }catch(CenterSession.Expired){if(source==session)ForgetAccount();}
  catch(InvalidOperationException){if(source==session&&seq==marketGeneration)status.Text="当前账号尚未接入协作工作区。";}
  catch{if(source==session&&seq==marketGeneration)status.Text="未能确认结果，请先刷新记录并核对会员状态。";}
  return null;
 }
 FrameworkElement RoomBadge(string label,int count){
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  var caption=Text(label,14,true);caption.Margin=new Thickness(0,2,4,2);row.Children.Add(caption);
  if(count>0){
   var n=Text(count.ToString(),12,true);n.Foreground=Ink("#ffffff");n.Margin=new Thickness(6,1,6,1);
   row.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=Ink("#b42036"),Child=n});
  }
  return row;
 }
 void ConversationList(StackPanel list,Button inbox,int seq,string active){
  var clock=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
  bool busy=false;
  Func<Task> refresh=async()=>{
   if(seq!=marketGeneration||privateMarket||session==null){clock.Stop();return;}
   if(busy||!list.IsVisible||WindowState==WindowState.Minimized)return;
   busy=true;
   try{
    var data=await MarketCall<MarketResponse>(new{op="self"},Text(""),seq);
    if(data==null||data.rooms==null||seq!=marketGeneration||!list.IsVisible)return;
    inbox.Content=RoomBadge("我的沟通",data.unread);
    list.Children.Clear();
    foreach(var r in data.rooms){
     var id=r.source;
     var open=Btn("",async()=>{
      var fresh=await MarketCall<Room>(new{op="get",source=id},Text(""),seq);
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
 async void MarketList(TextBox search,Func<Task<MarketResponse>> browse){
  int seq=++marketGeneration;var side=findTasks?"B":"A";
  var status=Text("正在读取报价…",14);var rows=new StackPanel();
  var controls=new WrapPanel();panel.Children.Add(rows);panel.Children.Add(status);
  var historyTitle=Text("联系记录",14);
  historyTitle.Foreground=Ink("#18324f");historyTitle.Margin=new Thickness(0,4,4,4);
  var emptyStatus=new Trigger{Property=TextBlock.TextProperty,Value=""};
  emptyStatus.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Collapsed));
  var statusStyle=new Style(typeof(TextBlock));statusStyle.Triggers.Add(emptyStatus);status.Style=statusStyle;
  panel.Children.Add(new Expander{Header=historyTitle,Content=controls,Margin=new Thickness(3,9,4,0)});
  int request=0;
  Button inbox=null;
  Func<Task> load=async()=>{
   int serial=++request;rows.Children.Clear();status.Text="正在读取报价…";
   var value=browse!=null?await browse():await MarketCall<MarketResponse>(new{op="browse",side,search=search.Text.Trim()},status,seq);
   if(value==null||serial!=request||value.listings==null)return;
   inbox.Content=RoomBadge("我的沟通",value.unread);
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
    cell(Text(item.model));
    var amount=Text((item.currency=="CNY"?"¥":item.currency+" ")+(item.amount/100m).ToString("0.##",CultureInfo.InvariantCulture)+(tasks?"":" / 百万 Token")+(item.mine?" · 我的":""),14);
    cell(amount);cell(Text(item.mine?"我":item.displayName??"—"));
    var open=Btn(item.mine?"撤下":"联系",()=>{});open.Template=SoftButton;open.MinWidth=52.4;open.MinHeight=36.4;open.Padding=new Thickness(12,5,12,5);cell(open);
    open.Click+=async(s,e)=>{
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
  controls.Children.Add(Primary("查找",async()=>await load()));
  inbox=Btn("我的沟通",async()=>{
   if(!privateMarket){++request;status.Text="";rows.Children.Clear();var list=new StackPanel();ConversationList(list,inbox,seq,null);rows.Children.Add(list);return;}
   int serial=++request;rows.Children.Clear();status.Text="正在读取协作记录…";
   var value=await MarketCall<MarketResponse>(new{op="self"},status,seq);
   if(value==null||serial!=request||value.rooms==null)return;
   inbox.Content=RoomBadge("我的沟通",value.unread);
   rows.Children.Clear();status.Text=value.rooms.Length==0?"暂无协作记录":"选择一条记录继续沟通。";
   foreach(var room in value.rooms)rows.Children.Add(Btn(privateMarket?room.title:room.title+" · "+(room.side=="A"?"我接单":"我发单")+" · "+room.source.Substring(room.source.Length-6)+(room.unread>0?" · "+room.unread+" 未读":""),async()=>{
    if(seq!=marketGeneration)return;
    var fresh=await MarketCall<Room>(new{op="get",source=room.source},status,seq);
    if(fresh!=null&&fresh.source==room.source&&serial==request)RoomView(fresh);
   }));
  });controls.Children.Add(inbox);
  search.KeyDown+=async(s,e)=>{if(e.Key==Key.Enter)await load();};
  await load();
 }
 void PublishButton(bool supplier,string[] values,ComboBox currency,TextBlock status){
  int seq=marketGeneration;
  var send=Primary("确认发布",()=>{});
  send.Click+=async(s,e)=>{
   decimal price;
   if(String.IsNullOrWhiteSpace(values[0])||!Decimal.TryParse(values[1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out price)||
      price<0||price>10000000000m||Decimal.Round(price,2)!=price){status.Text="请填写模型和报价，最多两位小数。";return;}
   var model=values[0].Trim();var unit=(string)currency.SelectedItem;
   var side=supplier?"A":"B";var amount=(long)(price*100);
   string key=side+"/"+unit+"/"+amount+"/"+model;
   if(MessageBox.Show(model+" · "+unit+" "+price.ToString("F2")+(supplier?" / 百万 Token":" / 任务"),privateMarket?"确认向工作区发布":"确认公开给全平台已验证客户",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   send.IsEnabled=false;
   var result=await MarketCall<MarketResponse>(new{op="publish",side,model,amount,currency=unit,request=RequestFor(key)},status,seq);
   send.IsEnabled=true;
   if(result!=null&&result.listing!=null){marketRequests.Remove(key);Array.Clear(values,0,values.Length);findTasks=!supplier;ShowView("任务协作");}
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
 void Agreement(Room room,TextBlock status,int seq){
  var q=room.quote;
  if(q!=null){
   string details=QuoteDetails(q);
   var summary=(StackPanel)Card("协作报价 · 第 "+room.version+" 版",details).Child;
   if(room.job.HasValue){
    var state=room.deposit==null?"":room.deposit.state;
    string label=state=="running"?"执行中":state=="paused"?"已暂停":state=="awaiting_deposit"?"等待保证金到账":state=="awaiting_start"?"等待双方确认开工":"等待核对";
    summary.Children.Add(Text("原任务 #"+room.job+" · "+label,14,true));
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
  var box=new Expander{Header=q==null?"填写协作报价":"调整报价，双方需重新确认",Content=fields,Margin=new Thickness(6)};
  panel.Children.Add(box);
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
  if(!privateMarket&&room.canChat)panel.Children.Add(Btn("另开任务",async()=>{
   var request="another:"+room.source;
   var fresh=await MarketCall<Room>(new{op="another",source=room.source,request=RequestFor(request)},Text(""),seq);
   if(fresh!=null&&fresh.source!=null){marketRequests.Remove(request);RoomView(fresh);}
  }));
  var status=Text(room.canChat?"协作沟通":"成交前双方会员均须有效。");
  panel.Children.Add(status);
  panel.Children.Add(Btn("更新协作记录",async()=>{var fresh=await MarketCall<Room>(new{op="get",source=room.source},status,seq);if(fresh!=null)RoomView(fresh);}));
  if(privateMarket)Agreement(room,status,seq);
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
   if(ev.op=="say"&&ev.details!=null&&ev.details.ContainsKey("text"))
   {
    bool mine=ev.side==room.side;
    var msg=Text(Convert.ToString(ev.details["text"]));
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
  var send=Primary("发送",()=>{});send.IsEnabled=room.canChat;panel.Children.Add(send);
  if(!privateMarket)ShowConversations(room);
  string last=null,key=null;
  send.Click+=async(s,e)=>{
   if(String.IsNullOrWhiteSpace(body.Text))return;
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
