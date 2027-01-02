using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

partial class Workspace{
 public sealed class FeedbackEntry{
  public string id{get;set;}
  public string message{get;set;}
  public string reply{get;set;}
  public string status{get;set;}
  public long created{get;set;}
 }
 public sealed class FeedbackReply{
  public bool more{get;set;}
  public string id{get;set;}
  public FeedbackEntry[] items{get;set;}
 }
 const string FeedbackCouponTerms="每单最多抵 50%（上限 ¥50） · 有效期 30 天 · 限用 1 次";
 Expander feedbackPane;
 sealed class RewardDraft {
  public string Text="",PendingText,RequestId,Status;
  public int ReferralTab;
  public long DialogGeneration;
  public bool Sending;
 }
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,RewardDraft> rewardDrafts=
  new System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,RewardDraft>();
 void OpenFeedback(){OpenFeedbackWithStatus(null);}
 void OpenFeedbackWithStatus(TextBlock status){
  var owner=session;
  if(owner==null||closeAccountDialog!=null)return;
  var saved=rewardDrafts.GetValue(owner,key=>new RewardDraft());
  var generation=++saved.DialogGeneration;
  var accountId=owner.Id;
  var view=currentView;
  var origin=System.Windows.Input.Keyboard.FocusedElement;
  Grid dialog=null;
  TextBox input=null;
  Func<bool> current=()=>session==owner&&owner.Id==accountId&&currentView==view&&
   saved.DialogGeneration==generation&&dialog!=null&&dialog.IsLoaded&&layers.Children.Contains(dialog);
  Action close=()=>{
   if(dialog==null||!layers.Children.Contains(dialog))return;
   if(saved.DialogGeneration==generation)++saved.DialogGeneration;
   if(session==owner)saved.Text=input.Text;
   if(session==owner&&status!=null&&status.IsLoaded)status.Text=saved.Status??"暂无记录";
   layers.Children.Remove(dialog);layers.Children[0].IsEnabled=true;closeAccountDialog=null;
   input.Clear();
   if(session==owner&&origin!=null)System.Windows.Input.Keyboard.Focus(origin);
  };
  Func<string,Task<string>> submit=async text=>{
   if(!current()||saved.Sending)return null;
   if(saved.PendingText!=text){saved.PendingText=text;saved.RequestId=Guid.NewGuid().ToString("N");}
   var id=saved.RequestId;
   saved.Sending=true;
   try{
    var result=await Task.Run(()=>owner.Feedback(new{action="feedback_submit",message=text,request_id=id}));
    if(!current()||saved.RequestId!=id||result==null||String.IsNullOrEmpty(result.id))return null;
    saved.PendingText=saved.RequestId=null;
    if(saved.Text.Trim()==text)saved.Text="";
    saved.Status="已提交，可在这里查看进度。";
    return saved.Status;
   }catch(CenterSession.Expired){if(current())ForgetAccount();return null;}
   finally{saved.Sending=false;}
  };
  Func<Task<string>> progress=async()=>{
   if(!current())return null;
   try{
    var data=await Task.Run(()=>owner.Feedback(new{action="feedback_list"}));
    if(!current()||data==null||data.items==null)return null;
    var rows=new System.Text.StringBuilder();
    foreach(var item in data.items){
     rows.AppendLine(item.status=="resolved"?"已解决":item.status=="working"?"处理中":"待处理");
     rows.AppendLine(item.message);
     if(!String.IsNullOrEmpty(item.reply))rows.AppendLine("客服回复　"+item.reply);
    }
    saved.Status=rows.Length==0?"暂无记录":rows.ToString().TrimEnd();
    return saved.Status;
   }catch(CenterSession.Expired){if(current())ForgetAccount();return null;}
  };
  dialog=RewardFeedbackView.Create(close,submit,progress,saved.Status,false);
  input=(TextBox)dialog.FindName("RewardDescription");input.Text=saved.Text;
  closeAccountDialog=close;layers.Children[0].IsEnabled=false;layers.Children.Add(dialog);
 }
 void FeedbackPanel(){
  var owner=session;
  var feedbackCard=Card(SettingsCopy("意见直达"),"");feedbackCard.Margin=new Thickness(5,8,5,6);feedbackCard.Padding=new Thickness(13,15,14,13);
  feedbackCard.BorderBrush=System.Windows.Media.Brushes.Transparent;
  var container=(StackPanel)feedbackCard.Child;container.Children.RemoveAt(1);var feedbackTitle=(TextBlock)container.Children[0];feedbackTitle.FontSize=15.8;
  feedbackTitle.RenderTransform=new System.Windows.Media.TranslateTransform(0,-2);
  var details=new StackPanel();
  var input=new TextBox{AcceptsReturn=true,MaxLength=4000,TextWrapping=TextWrapping.Wrap,MinHeight=84,
   MaxHeight=170,MaxWidth=540,Padding=new Thickness(10),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var info=Text(SettingsCopy("请描述问题，不要填写密码或验证码。"));
  var coupon=Text("50 元奖励抵扣券 · "+FeedbackCouponTerms);
  coupon.TextWrapping=TextWrapping.Wrap;
  details.Children.Add(coupon);
  var actions=new WrapPanel();
  var records=new StackPanel();
  var inputLabel=Text(SettingsCopy("意见反馈"));
  System.Windows.Automation.AutomationProperties.SetLabeledBy(input,inputLabel);
  System.Windows.Automation.AutomationProperties.SetName(input,inputLabel.Text);
  details.Children.Add(info);details.Children.Add(inputLabel);details.Children.Add(input);details.Children.Add(actions);details.Children.Add(records);
  var feedbackLabel=Text(SettingsCopy("提交反馈与查看进度"),13);
  feedbackLabel.RenderTransform=new System.Windows.Media.TranslateTransform(-3,-3);
  var pane=feedbackPane=new Expander{Header=feedbackLabel,Content=details,Margin=new Thickness(0,6,0,0)};
  container.Children.Add(pane);
  Func<bool> current=()=>owner!=null&&session==owner&&pane.IsLoaded&&currentView==labels["settings"];
  bool sending=false;
  string last=null,key=null;
  Func<bool,Task> request=async submit=>{
   if(sending||!current())return;
   string value=input.Text.Trim();
   if(submit&&value.Length==0){info.Text=SettingsCopy("请填写问题描述。");return;}
   if(submit&&value!=last){last=value;key=Guid.NewGuid().ToString("N");}
   sending=true;actions.IsEnabled=false;
   bool saved=false;
   try{
    if(submit){
     var result=await Task.Run(()=>owner.Feedback(new{action="feedback_submit",message=value,request_id=key}));
     if(!current())return;
     if(String.IsNullOrEmpty(result.id))throw new InvalidDataException();
     saved=true;last=key=null;
     if(input.Text.Trim()==value)input.Clear();
    }
    if(!current())return;
    var data=await Task.Run(()=>owner.Feedback(new{action="feedback_list"}));
    if(!current())return;
    info.Text=saved?SettingsCopy("已提交，可在这里查看进度。"):SettingsCopy("请描述问题，不要填写密码或验证码。");
    records.Children.Clear();
    foreach(var item in data.items){
     var state=item.status=="resolved"?"已解决":item.status=="working"?"处理中":"待处理";
     var date=new DateTime(1970,1,1).AddSeconds(item.created).AddHours(8);
     records.Children.Add(Text(state+"　"+date.ToString("yyyy-MM-dd HH:mm"),14,true));
     records.Children.Add(Text(item.message));
     if(!String.IsNullOrEmpty(item.reply))records.Children.Add(Text("客服回复　"+item.reply));
    }
    if(data.items.Length==0)records.Children.Add(Text(SettingsCopy("暂无反馈记录")));
   }catch(CenterSession.Expired){if(current())ForgetAccount();}
   catch{if(current())info.Text=saved?"已提交，进度暂时无法刷新。":submit?"提交未确认，请重试。":SettingsCopy("暂时无法刷新，请重试。");}
   finally{sending=false;actions.IsEnabled=true;}
  };
  pane.Expanded+=async (s,e)=>await request(false);
  actions.Children.Add(Primary(SettingsCopy("提交反馈"),async()=>await request(true)));
  actions.Children.Add(Btn(SettingsCopy("刷新进度"),async()=>await request(false)));
 }
 public sealed class DirectRecord{public string masked{get;set;}public long created{get;set;}}
 public sealed class CommissionRow{
  public long at{get;set;}
  public string title{get;set;}public long? creditedFen{get;set;}
 }
 public sealed class CommissionDetails{
  public long? netFen{get;set;} public CommissionRow[] entries{get;set;}
 }
 public sealed class EcvRow{
  public long at{get;set;} public string source{get;set;}
  public long? deltaUnits{get;set;} public long? balanceUnits{get;set;}
 }
 public sealed class EcvDetails{
  public long? totalUnits{get;set;} public EcvRow[] entries{get;set;}
 }
 public sealed class ReferralState{
  public CommissionRow[] commissions{get;set;}
  public CommissionDetails commissionDetails{get;set;} public EcvDetails ecvDetails{get;set;}
  public string code{get;set;} public string link{get;set;}
  public bool bound{get;set;} public int total{get;set;} public DirectRecord[] direct{get;set;}
 }
 // QRCoder 1.6.0, MIT. The installed application includes the library and its license.
 static readonly Lazy<Assembly> qrLibrary=new Lazy<Assembly>(()=>{
  using(var stream=Resource("qrbin"))using(var copy=new MemoryStream()){
   stream.CopyTo(copy);return Assembly.Load(copy.ToArray());
  }
 });
 static byte[] InviteQr(string url){
  var lib=qrLibrary.Value;
  var gen=lib.GetType("QRCoder.QRCodeGenerator",true);
  var ecc=gen.GetNestedType("ECCLevel");
  var render=lib.GetType("QRCoder.PngByteQRCode",true);
  using(var data=(IDisposable)gen.GetMethod("GenerateQrCode",new[]{typeof(byte[]),ecc})
    .Invoke(null,new object[]{System.Text.Encoding.UTF8.GetBytes(url),Enum.Parse(ecc,"M")}))
  using(var qr=(IDisposable)Activator.CreateInstance(render,new object[]{data}))
   return (byte[])render.GetMethod("GetGraphic",new[]{typeof(int),typeof(bool)}).Invoke(qr,new object[]{6,true});
 }
 void ShowReferralPage(int selected=-1){
  var shared=session==null?null:rewardDrafts.GetValue(session,key=>new RewardDraft());
  if(selected<0)selected=shared==null?0:shared.ReferralTab;
  if(shared!=null)shared.ReferralTab=selected;
  marketGeneration++;
  scroll.VerticalScrollBarVisibility=selected==0?ScrollBarVisibility.Hidden:ScrollBarVisibility.Auto;
  while(panel.Children.Count>1)panel.Children.RemoveAt(1);
  panel.Children.Add(ReferralTabs(selected,session!=null,page=>ShowReferralPage(page)));
  scroll.ScrollToTop();
  if(selected<=2||selected==5)
   AddReferralCard(panel,selected,shared==null?null:shared.Status,OpenFeedbackWithStatus);
  else ReferralPanel(selected==4);
 }
 static WrapPanel ReferralTabs(int selected,bool showReward,Action<int> select,Func<int,bool> available=null){
  var tabs=new WrapPanel{Margin=new Thickness(0,1,0,1)};
  var titles=new[]{"推荐收益","新人权益","生态权益值","邀请好友","明细","找问题，领奖励"};
  for(int i=0;i<(showReward?titles.Length:5);i++){
   int page=i;
   var tab=Btn(titles[i],()=>select(page));tab.Padding=new Thickness(11.5,5,11.5,5);
   tab.FontSize=12.6;tab.MinHeight=32;
   if(available!=null)tab.IsEnabled=available(page);
   if(i==selected){tab.Background=Ink("#0759c7");tab.Foreground=Ink("#ffffff");}
   tabs.Children.Add(tab);
  }
  return tabs;
 }
 Border AddReferralCard(StackPanel parent,int selected,string rewardStatus,Action<TextBlock> openFeedback){
   var card=Card(selected==0?"30%":"7 天",selected==0?
    "累计可计毛利正值的 30% 用于返佣。以好友实际消费的适用自营服务核算，购买服务包和第三方费用不计佣。":
    "注册赠 7 天任务协作会员。新人券有效期为 90 天，到期后未用余额失效。有效期内最多抵扣 5 笔订单，每笔最多抵扣适用自营服务折后价的 50%（第三方费用除外）。",parent);
   card.MaxWidth=846;card.HorizontalAlignment=HorizontalAlignment.Left;card.Margin=new Thickness(card.Margin.Left,card.Margin.Top+1,card.Margin.Right,card.Margin.Bottom);card.Padding=new Thickness(16,18,18,23);
   card.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=parent});
   var content=(StackPanel)card.Child;var title=(TextBlock)content.Children[0];
   title.FontSize=31.7;title.Foreground=Ink("#155bbc");title.Margin=new Thickness(2.5,3,4,15);
   var message=(TextBlock)content.Children[1];message.Foreground=Ink("#15345e");card.CornerRadius=new CornerRadius(10);
   if(selected==0){
    var paragraph=Text("实际返佣金额和结算进度可在明细查看。");paragraph.Margin=new Thickness(4,12,4,10);
    paragraph.Foreground=message.Foreground;content.Children.Add(paragraph);
   }else if(selected==1){
    message.FontSize=12.8;message.LineHeight=19.5;message.Margin=new Thickness(4,4,4,9);
   }else if(selected==2){
    content.Children.Remove(title);message.Text="注册、推荐、合格消费及服务包赠点分别记录。";
    message.Margin=new Thickness(4,13,4,11);
   }else{
    content.Children.Clear();
    var progress=Text(rewardStatus??"暂无记录");progress.Foreground=Ink("#15345e");
    var reward=Btn("",()=>openFeedback(progress));reward.Name="ReferralReward";
    reward.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(SoftButtonMarkup.Replace("CornerRadius='6'","CornerRadius='14'"));
    reward.Background=new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Color.FromRgb(226,239,255),System.Windows.Media.Color.FromRgb(245,250,255),25);
    reward.BorderBrush=Ink("#bdd8ff");reward.HorizontalAlignment=reward.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    reward.Margin=new Thickness(3,0,1,10);reward.Padding=new Thickness(14,12,14,11);
    var face=new DockPanel();var action=SizedText("去反馈",13,true);action.Foreground=System.Windows.Media.Brushes.White;
    action.Margin=new Thickness(10,8,10,8);
    Add(face,new Border{Background=Ink("#155bbc"),CornerRadius=new CornerRadius(9),VerticalAlignment=VerticalAlignment.Center,Child=action},Dock.Right);
    var lines=new StackPanel();var heading=SizedText("找问题，领奖励",16,true);heading.Foreground=Ink("#104b9d");heading.Margin=new Thickness(0,0,0,6);
    var terms=Text("2 点生态权益值＋50 元抵扣券");terms.Margin=new Thickness(0);terms.Foreground=Ink("#104b9d");
    lines.Children.Add(heading);lines.Children.Add(terms);face.Children.Add(lines);reward.Content=face;
    System.Windows.Automation.AutomationProperties.SetName(reward,"找问题，领奖励，去反馈");
    var status=Text("处理进度",16,true);status.Margin=new Thickness(4,4,4,16);
    content.Children.Add(reward);content.Children.Add(status);content.Children.Add(progress);
   }
   return card;
 }
 void ReferralPanel(bool details){
  string hint=session==null?"登录后生成推荐码，查看本人推荐明细。":
   (details?"正在读取推荐和返佣记录…":"正在读取邀请信息…");
  var invite=Card(details?"明细":"邀请好友",hint);
  if(details){
   var host=new Grid{Margin=new Thickness(4,7,5,6)};
   host.ColumnDefinitions.Add(new ColumnDefinition{MaxWidth=846});
   panel.Children.Remove(invite);host.Children.Add(invite);panel.Children.Add(host);
   invite.Margin=new Thickness(0);invite.Padding=new Thickness(19);invite.CornerRadius=new CornerRadius(10);
  }else Accent(invite,"#0759c7");
  var container=(StackPanel)invite.Child;
  if(session==null){container.Children.Add(Btn("登录",()=>ShowView(labels["settings"])));return;}
  LoadReferrals(container,new{op="read"},details);
 }
 static string ReferralTime(long seconds){
  if(seconds<=0||seconds>253402271999L)return "—";
  return new DateTime(1970,1,1).AddSeconds(seconds).AddHours(8).ToString("yyyy-MM-dd HH:mm");
 }
 static void ReferralHeading(StackPanel target,string title,string note){
  var line=new WrapPanel{Margin=new Thickness(0,10,0,6),RenderTransform=new System.Windows.Media.TranslateTransform(0,.8)};
  var name=SizedText(title,14,true);name.Foreground=Ink("#18324f");name.Margin=new Thickness(0);name.LineHeight=21;
  var detail=SizedText(note,12,true);detail.Foreground=Ink("#526780");detail.Margin=new Thickness(5,2,0,0);
  line.Children.Add(name);line.Children.Add(detail);target.Children.Add(line);
 }
 static void ReferralTable(StackPanel target,string[] headings,int[] widths,System.Collections.Generic.List<string[]> rows,string empty){
  var table=new Grid();
  foreach(int width in widths)table.ColumnDefinitions.Add(new ColumnDefinition{
   MinWidth=68,Width=new GridLength(width,GridUnitType.Star)});
  Action<string[],bool> add=(values,header)=>{
   var row=table.RowDefinitions.Count;
   table.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto,MinHeight=27.2});
   for(int i=0;i<values.Length;i++){
    var text=SizedText(String.IsNullOrWhiteSpace(values[i])?"—":values[i],12,header);
    text.Foreground=Ink("#18324f");text.LineHeight=18;text.FontSize=11.6;
    text.Margin=new Thickness(6,4,6,4);text.VerticalAlignment=VerticalAlignment.Center;
    if(!header&&headings[i]=="返佣变动"){
     // Keep the sign, currency and fractional amount together at narrow widths.
     text.TextWrapping=TextWrapping.NoWrap;
     text.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
     var amountColumn=table.ColumnDefinitions[i];
     amountColumn.MinWidth=Math.Max(amountColumn.MinWidth,Math.Ceiling(text.DesiredSize.Width)+4);
    }
    var cell=new Border{Child=text,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ink("#dce8f7")};
    if(header)cell.Background=Ink("#f2f7fd");
    Grid.SetColumn(cell,i);Grid.SetRow(cell,row);
    if(values.Length==1)Grid.SetColumnSpan(cell,widths.Length);
    table.Children.Add(cell);
   }
  };
  add(headings,true);
  if(rows.Count==0)add(new[]{empty},false);
  else foreach(var row in rows)add(row,false);
  target.Children.Add(table);
 }
 void DrawReferralRecords(StackPanel target,ReferralState data){
  if(data==null)throw new InvalidDataException();
  var zone=SizedText("时间为北京时间",11,false);zone.Margin=new Thickness(0,2,0,0);zone.LineHeight=17;
  zone.Foreground=Ink("#526780");target.Children.Add(zone);
  var rows=new System.Collections.Generic.List<string[]>();
  if(data.direct!=null)foreach(var item in data.direct){
   if(item!=null)rows.Add(new[]{item.masked,ReferralTime(item.created),"—"});
  }
  ReferralHeading(target,"推荐记录",data.direct==null?"人数未取得":
   data.total>rows.Count?"共 "+data.total+" 人 · 显示 "+rows.Count+" 条":"共 "+rows.Count+" 人");
  ReferralTable(target,new[]{"好友账号","绑定时间","绑定状态"},new[]{366,287,153},rows,
   data.direct==null||data.total!=0?"未取得推荐记录":"暂无推荐记录");
  rows.Clear();
  var confirmed=data.commissionDetails;
  var commissionRows=confirmed==null?data.commissions:confirmed.entries;
  if(commissionRows!=null)foreach(var item in commissionRows){
   if(item==null)continue;
   var amount=item.creditedFen.HasValue?(item.creditedFen<0?"−":item.creditedFen>0?"+":"")+"¥"+
    Math.Abs(item.creditedFen.Value/100m).ToString("F2",System.Globalization.CultureInfo.InvariantCulture):"—";
   rows.Add(new[]{ReferralTime(item.at),"—",item.title,"—",amount,confirmed==null?"—":"已入账"});
  }
  var net=confirmed!=null&&confirmed.netFen.HasValue
   ? (confirmed.netFen.Value<0?"−":"")+"¥"+Math.Abs(confirmed.netFen.Value/100m).ToString("F2",System.Globalization.CultureInfo.InvariantCulture):"—";
  ReferralHeading(target,"返佣记录","累计净返佣 "+net+(rows.Count>0?" · "+rows.Count+" 条":""));
  ReferralTable(target,new[]{"入账时间","关联订单","返佣事由","贡献者","返佣变动","入账状态"},new[]{158,109,151,220,84,84},rows,
   confirmed!=null&&confirmed.entries!=null&&confirmed.entries.Length==0?"暂无返佣记录":"未取得返佣记录");
  rows.Clear();
  var ecv=data.ecvDetails;
  Func<long?,string> units=value=>value.HasValue?(value.Value/2m).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture):"—";
  if(ecv!=null&&ecv.entries!=null)foreach(var item in ecv.entries){
   if(item==null)continue;
   var source=item.source=="registration"?"注册权益值":item.source=="referral"?"推荐权益值":"—";
   rows.Add(new[]{ReferralTime(item.at),source,(item.deltaUnits>0?"+":"")+units(item.deltaUnits),units(item.balanceUnits),"—"});
  }
  ReferralHeading(target,"生态权益值记录","当前总值 "+units(ecv==null?null:ecv.totalUnits));
  ReferralTable(target,new[]{"发生时间","来源","变动","变动后权益值","关联记录"},new[]{234,125,113,174,161},rows,
   ecv!=null&&ecv.entries!=null&&ecv.entries.Length==0?"暂无生态权益值明细":"未取得生态权益值明细");
  var foot=new DockPanel{Margin=new Thickness(0,8,0,0)};
  Add(foot,Btn("刷新记录",()=>LoadReferrals(target,new{op="read"},true)),Dock.Right);
  var note=SizedText("— 表示当前未取得该项数据。",11,false);note.Margin=new Thickness(0,5,0,0);note.Foreground=Ink("#526780");
  foot.Children.Add(note);target.Children.Add(foot);
 }
 async void LoadReferrals(StackPanel target,object request,bool details=false){
  int seq=marketGeneration;
  var owner=session;
  if(owner==null)return;
  var previousDetails=details?target.Children.OfType<UIElement>()
   .Where(child=>!(child is FrameworkElement)||((FrameworkElement)child).Name!="ReferralReadFailure").ToArray():null;
  bool hasPreviousDetails=previousDetails!=null&&previousDetails.OfType<Grid>().Any();
  target.IsEnabled=false;
  Func<bool> current=()=>session==owner&&seq==marketGeneration&&currentView==labels["eco"];
  try{
   var data=await Task.Run(()=>owner.Referrals(request));
   if(!current())return;
   target.Children.Clear();
   if(!details){
   target.Children.Add(Text("邀请好友",18,true));
   if(data.code==null){
    target.Children.Add(Primary("生成我的推荐码",()=>LoadReferrals(target,new{op="invite"})));
   }else{
    if(!System.Text.RegularExpressions.Regex.IsMatch(data.code,"^xj-[0-9a-f]{16}$")||
       data.link!="https://xuanjunai.xin/customer/center/#invite="+data.code)throw new InvalidDataException();
    var image=new BitmapImage();
    using(var ms=new MemoryStream(InviteQr(data.link))){
     image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=ms;image.EndInit();image.Freeze();
    }
    var row=new WrapPanel();
    row.Children.Add(new Image{Source=image,Width=164,Height=164});
    var right=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
    right.Children.Add(Text(data.code,17,true));
    var actions=new WrapPanel();
    Action<string> copy=value=>{
     if(!current())return;
     try{Clipboard.SetText(value);MessageBox.Show("已复制");}catch{MessageBox.Show("剪贴板暂不可用。");}
    };
    actions.Children.Add(Btn("复制推荐码",()=>copy(data.code)));
    actions.Children.Add(Btn("复制链接",()=>copy(data.link)));
    right.Children.Add(actions);row.Children.Add(right);target.Children.Add(row);
   }
   if(data.bound)target.Children.Add(Text("已绑定直属推荐关系"));
   else{
    var box=new TextBox{MaxLength=19,Width=190,Padding=new Thickness(9),VerticalAlignment=VerticalAlignment.Center};
    var controls=new WrapPanel();
    controls.Children.Add(box);
    controls.Children.Add(Btn("绑定推荐码",()=>{
     var value=box.Text.Trim();
     if(!System.Text.RegularExpressions.Regex.IsMatch(value,"^xj-[0-9a-f]{16}$")){MessageBox.Show("请核对推荐码。");return;}
     if(MessageBox.Show("确认绑定 "+value+"？只能绑定一次，仅适用于后续符合规则的订单。","绑定推荐人",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes&&current())
       LoadReferrals(target,new{op="bind",code=value,confirmed=true});
    }));
    target.Children.Add(controls);
   }
   }else{
   DrawReferralRecords(target,data);
   }
  }catch(CenterSession.Expired){if(current())ForgetAccount();}
  catch{if(current()){
   target.Children.Clear();
   var failure=new StackPanel{Name="ReferralReadFailure"};
   failure.Children.Add(Text(!details?"未能核对推荐记录，请检查服务和推荐码。":
    hasPreviousDetails?"刷新失败，以下为上次取得的记录。":"未能读取推荐和权益记录，请重新读取。"));
   if(!hasPreviousDetails)failure.Children.Add(Btn("重新读取",()=>LoadReferrals(target,new{op="read"},details)));
   target.Children.Add(failure);
   if(hasPreviousDetails)foreach(var child in previousDetails)target.Children.Add(child);
  }}finally{if(current())target.IsEnabled=true;}
 }
}
