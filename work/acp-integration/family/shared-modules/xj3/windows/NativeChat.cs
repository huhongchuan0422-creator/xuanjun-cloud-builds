using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Diagnostics;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;
using System.Speech.Recognition;

partial class Workspace {
 static string TraditionalAttachmentText(string text){
  switch(text){
   case "原文件保存在本机。":return "原始檔案儲存在本機。";
   case "支持多选和拖入文件 · 点附件下载到本机":return "支援多選和拖入檔案 · 點選附件下載到本機";
   case "取消传输":return "取消傳輸";
   case "选择文件":return "選擇檔案";
   case "上传":return "上傳";
   case "刷新":return "重新整理";
   case "加载更多":return "載入更多";
   case "已上传":return "已上傳";
   case "另存为":return "另存新檔";
   case "请先选择文件。":return "請先選擇檔案。";
   case "传输已取消。":return "傳輸已取消。";
   case "传输进度 {0}%":return "傳輸進度 {0}%";
   case "已列出 {0} 个附件":return "已列出 {0} 個附件";
   case "核对文件 {0}":return "正在核對檔案 {0}";
   case "未上传，保留待重试：{0}":return "未上傳，已保留供重試：{0}";
   case "发送设备暂未响应，请在对方上线后重试。":return "傳送端裝置尚未回應，請在對方上線後重試。";
   case "所有文件":return "所有檔案";
   case "文档、图片、音视频和压缩包":return "文件、圖片、音訊、影片和壓縮檔";
   case "传输未确认，请核对账号权限、文件大小和网络后重试。":return "傳輸未確認，請核對帳號權限、檔案大小和網路後重試。";
   default:return text;
  }
 }
 readonly List<string> conversation=new List<string>();
 readonly List<string> displayed=new List<string>();
 readonly List<string> attached=new List<string>();
 int chatEpoch;
 bool thinking;
 StackPanel history;
 TextBlock chatHint;
 Button submit;
 sealed class ThreadDraft{
  public string[] turns,rendered,files;
  public string text;
 }
 sealed class ChatThread{
  public Guid Id=Guid.NewGuid();
  public Tuple<string,string> Scope;
  public string Project;
  public string Title="新对话";
  public ThreadDraft Draft;
  public string SharedRoom;
  public bool GroupChat;
  public string[] MemberLabels{get;set;}
  public string[] PendingMemberLabels{get;set;}
  public string[] PastMemberLabels{get;set;}
 }
 static readonly Tuple<string,string> generalChat=Tuple.Create("","");
 readonly List<ChatThread> chatThreads=new List<ChatThread>();
 readonly StackPanel chatList=new StackPanel();
 ChatThread chatThread;
 Tuple<string,string> chatScope=generalChat;
 string chatProject="";
 void SwitchChat(Feature target){
  var scope=target==null?generalChat:Tuple.Create(target.Project,target.Revision);
  if(chatThread!=null&&chatScope.Equals(scope))return;
  SelectChat(chatThreads.LastOrDefault(item=>item.Scope.Equals(scope))??
   CreateChat(scope,target==null?"":target.Title));
 }
 ChatThread CreateChat(Tuple<string,string> scope,string project){
  var thread=new ChatThread{Scope=scope,Project=project};
  chatThreads.Add(thread);
  return thread;
 }
 void SelectChat(ChatThread thread){
  if(chatThread==thread)return;
  if(chatThread!=null)
   chatThread.Draft=new ThreadDraft{turns=conversation.ToArray(),rendered=displayed.ToArray(),files=attached.ToArray(),text=draft.Text};
  ClearChatView();
  chatThread=thread;
  chatScope=thread==null?generalChat:thread.Scope;
  chatProject=thread==null?"":thread.Project;
  var previous=thread==null?null:thread.Draft;
  if(previous!=null){
   conversation.AddRange(previous.turns);displayed.AddRange(previous.rendered);
   attached.AddRange(previous.files);draft.Text=previous.text;
  }
  DrawChatList();
 }
 void OpenChat(ChatThread item){
  if(session==null)return;
  if(item.SharedRoom!=null){OpenReceivedDiscussion(session,item.SharedRoom);return;}
  ShowView(labels["assistant"]);
  SelectChat(item);ChatView();
 }
 // Only the empty chat carries a selection stripe. The language sheet owns
 // selection while open. Binding the visual avoids rebuilding the chat list.
 static void StyleCurrentNewChat(Button link,ComboBox selector){
  var style=new Style(typeof(Button));
  style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));
  style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
  var selected=new DataTrigger{
   Binding=new System.Windows.Data.Binding{Path=new PropertyPath(LanguageOverlayOpenProperty),Source=selector},
   Value=false
  };
  selected.Setters.Add(new Setter(Control.BackgroundProperty,Ink("#dceafb")));
  selected.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(2,0,0,0)));
  selected.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.Bold));
  style.Triggers.Add(selected);
  link.ClearValue(Control.BackgroundProperty);
  link.ClearValue(Control.BorderThicknessProperty);
  link.BorderBrush=Ink("#1765e6");
  link.Style=style;
 }
 void DrawChatList(){
  chatList.Children.Clear();
  if(session==null)return;
  var received=new StackPanel();
  var chats=ChatNavigation("我的聊天",async()=>await LoadReceivedDiscussions(received));
  chats.FontWeight=FontWeights.Bold;chats.Foreground=Ink("#10243f");chats.Padding=new Thickness(10,0,0,0);
  chats.ToolTip="受邀讨论";chatList.Children.Add(chats);
  bool activeChat=active==null&&currentView==labels["assistant"];
  bool empty=chatThread!=null&&chatThread.Title=="新对话"&&!chatThread.GroupChat&&chatThread.SharedRoom==null&&conversation.Count==0&&draft.Text.Length==0&&attached.Count==0;
  var create=ChatNavigation("新建聊天",()=>OpenChat(CreateChat(chatScope,chatProject)));
  create.Padding=new Thickness(8,0,8,0);
  if(activeChat&&empty)StyleCurrentNewChat(create,languages);
  chatList.Children.Add(create);chatList.Children.Add(received);
  foreach(var item in chatThreads){
   bool blank=item==chatThread?empty:item.Title=="新对话"&&!item.GroupChat&&item.SharedRoom==null&&item.Draft!=null&&
    String.IsNullOrEmpty(item.Draft.text)&&(item.Draft.files==null||item.Draft.files.Length==0)&&(item.Draft.turns==null||item.Draft.turns.Length==0);
   if(blank)continue;
   var row=new DockPanel();
   var menu=new ContextMenu();
   var rename=new MenuItem{Header="重命名"};
   rename.Click+=(s,e)=>RenameChat(item);
   var remove=new MenuItem{Header="删除"};
   remove.Click+=(s,e)=>{
    if(MessageBox.Show(this,"删除这条对话？","删除对话",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
    chatThreads.Remove(item);
    if(item==chatThread){SelectChat(chatThreads.LastOrDefault());if(currentView==labels["assistant"])ChatView();}
    else DrawChatList();
   };
   menu.Items.Add(rename);menu.Items.Add(remove);

   var entry=ChatNavigation((item.GroupChat?"\U0001F465  ":"")+item.Title,()=>OpenChat(item));entry.ToolTip=String.IsNullOrEmpty(item.Project)?"右键管理对话":item.Project;entry.ContextMenu=menu;
   if(active==null&&currentView==labels["assistant"]&&item==chatThread){
    entry.FontWeight=FontWeights.Bold;entry.Background=Ink("#dceafb");entry.BorderThickness=new Thickness(2,0,0,0);entry.BorderBrush=Ink("#1765e6");
   }
   row.Children.Add(entry);chatList.Children.Add(row);
  }
 }
 static Button ChatNavigation(string title,Action open){
  var b=Btn(title,open);b.Margin=new Thickness(0);b.Padding=new Thickness(5,0,5,0);
  b.BorderThickness=new Thickness(0);b.Background=Brushes.Transparent;b.MinHeight=28;
  b.HorizontalContentAlignment=HorizontalAlignment.Left;b.HorizontalAlignment=HorizontalAlignment.Stretch;
  return b;
 }
 sealed class ReceivedRoom{
  public string[] memberLabels{get;set;}
  public string[] pendingMemberLabels{get;set;}
  public string[] pastMemberLabels{get;set;}
  public string id,title,chat;
  public bool groupChat,more,changed,unavailable;
  public ReceivedMessage[] messages;
  public ReceivedRoom[] chats;
 }
 sealed class ReceivedMessage{
  public string name,content;
  public long seq;
 }
 async Task LoadReceivedDiscussions(StackPanel target){
  var source=session;
  if(source==null)return;
  target.Children.Clear();
  try{
   var data=await Task.Run(()=>source.ReceivedDiscussions<ReceivedRoom>(new{action="chat_list"}));
   if(session!=source||!chatList.Children.Contains(target))return;
   var chats=data.chats??new ReceivedRoom[0];
   foreach(var room in chats.Where(item=>!chatThreads.Any(local=>local.SharedRoom==item.id))){
    var button=Btn((room.groupChat?"\U0001F465  ":"")+room.title,async()=>await OpenReceivedDiscussion(source,room.id));
    button.HorizontalContentAlignment=HorizontalAlignment.Left;
    target.Children.Add(button);
   }
   if(chats.Length==0)target.Children.Add(Text("暂无受邀讨论"));
  }catch(Exception){
   if(session==source&&chatList.Children.Contains(target))target.Children.Add(Text("暂时无法加载受邀讨论。"));
  }
 }
 async Task OpenReceivedDiscussion(CenterSession source,string room){
  if(session!=source)return;
  ShowView(labels["assistant"]);
  var view=new StackPanel{Margin=new Thickness(14)};
  panel.Children.Clear();panel.Children.Add(view);
  var heading=Text("受邀讨论",22,true);
  view.Children.Add(heading);
  view.Children.Add(Btn("返回聊天",()=>{panel.Children.Clear();ChatView();}));
  var ownThread=chatThreads.Find(item=>item.SharedRoom==room);
  if(ownThread!=null)view.Children.Add(Btn("邀请成员",()=>InvitePersonalMember(ownThread)));
  var messages=new StackPanel();
  view.Children.Add(new ScrollViewer{Content=messages,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  long after=0;
  var more=Btn("继续加载",()=>{});
  more.Visibility=Visibility.Collapsed;
  view.Children.Add(more);
  Func<Task> load=async()=>{
   more.IsEnabled=false;
   try{
    long cursor=after;
    var data=await Task.Run(()=>source.ReceivedDiscussions<ReceivedRoom>(new{action="chat_open",chat=room,after=cursor}));
    if(session!=source||!panel.Children.Contains(view))return;
    if(data.chat!=room)throw new InvalidDataException();
    heading.Text=data.title;
    foreach(var message in data.messages??new ReceivedMessage[0]){
     if(message.seq<=after)throw new InvalidDataException();
     messages.Children.Add(Text(message.name+" · "+(message.content??"此消息暂不可用。")));
     after=message.seq;
    }
    more.Visibility=data.more?Visibility.Visible:Visibility.Collapsed;
   }catch(Exception){
    if(session==source&&panel.Children.Contains(view)){
     messages.Children.Clear();after=0;
     messages.Children.Add(Text("暂时无法打开这条讨论。"));
     more.Visibility=Visibility.Visible;
    }
   }finally{more.IsEnabled=true;}
  };
  var entry=new TextBox{MaxLength=1600,Margin=new Thickness(4),AcceptsReturn=true};
  var status=Text("");
  view.Children.Add(entry);
  view.Children.Add(status);
  string previous=null,request=null;
  var send=Primary("发送",()=>{});
  view.Children.Add(send);
  send.Click+=async(s,e)=>{
   string content=entry.Text.Trim();
   if(session!=source||content.Length==0)return;
   if(content!=previous){previous=content;request=Guid.NewGuid().ToString("N");}
   string nonce=request;
   send.IsEnabled=false;
   try{
    await Task.Run(()=>source.ReceivedDiscussions<ReceivedRoom>(new{action="chat_share",chat=room,content,request_id=nonce}));
    if(session!=source||!panel.Children.Contains(view))return;
    if(entry.Text.Trim()==content)entry.Clear();
    status.Text="";previous=request=null;
    await load();
   }catch(Exception){
    if(session==source&&panel.Children.Contains(view))status.Text="发送未确认，原输入已保留。";
   }finally{send.IsEnabled=true;}
  };
  more.Click+=async(s,e)=>await load();
  await load();
 }

 void InvitePersonalMember(){InvitePersonalMember(chatThread);}
 readonly List<string> personalInvites=new List<string>();
 readonly Dictionary<Guid,List<string>> threadInvites=new Dictionary<Guid,List<string>>();
 static bool ValidMemberAddress(string address){
  if(address.Length>254||address.Any(Char.IsWhiteSpace)||address.Any(Char.IsControl))return false;
  try{
   var parsed=new System.Net.Mail.MailAddress(address);
   return parsed.Address==address&&parsed.User.Length<=64&&parsed.Host.Contains(".")&&
    !parsed.Host.EndsWith(".")&&!address.Contains("..")&&parsed.Host.Split('.').All(part=>
     part.Length>0&&part.Length<=63&&part[0]!='-'&&part[part.Length-1]!='-'&&
     part.All(c=>Char.IsLetterOrDigit(c)||c=='-'));
  }catch(FormatException){return false;}
  catch(ArgumentException){return false;}
 }
 void InvitePersonalMember(ChatThread thread){
  var source=session;
  if(source==null||thread==null||!chatThreads.Contains(thread)||closeAccountDialog!=null)return;
  var origin=System.Windows.Input.Keyboard.FocusedElement as UIElement;
  StopChatDictation();
  bool traditional=words[0]=="zh-hant",past=false,sending=false;
  Func<string,string,string> tr=(cn,tw)=>traditional?tw:cn;
  var shade=new Grid{Name="PersonalInviteDialog",Background=Ink("#5C152A45")};
  var form=new StackPanel();
  var viewport=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var box=new Border{Background=Brushes.White,BorderThickness=new Thickness(1),BorderBrush=Ink("#C8D7E9"),
   Padding=new Thickness(24,20,24,20),CornerRadius=new CornerRadius(12),Child=viewport,
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  Action resize=()=>{box.Width=Math.Min(430,ActualWidth*.92);box.MaxHeight=ActualHeight*.86;};
  resize();shade.SizeChanged+=(s,e)=>resize();shade.Children.Add(box);
  System.Windows.Input.KeyboardNavigation.SetTabNavigation(shade,System.Windows.Input.KeyboardNavigationMode.Cycle);
  var top=new DockPanel{Margin=new Thickness(0,0,0,14)};
  var close=Btn("×",()=>DismissAccountDialog());close.Name="InviteClose";
  close.MinHeight=close.Height=26;close.Width=28;close.Margin=close.Padding=new Thickness(0);
  close.BorderThickness=new Thickness(0);close.FontSize=19;
  System.Windows.Automation.AutomationProperties.SetName(close,tr("关闭","關閉"));
  Add(top,close,Dock.Right);
  var heading=SizedText(tr("邀请加入聊天","邀請加入聊天"),17,true);
  heading.Margin=new Thickness(0);heading.VerticalAlignment=VerticalAlignment.Center;top.Children.Add(heading);form.Children.Add(top);
  var tabs=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(-4,8,-4,6)};
  var emailTab=Btn(tr("对方注册邮箱","對方註冊郵箱"),()=>{});emailTab.Name="InviteEmailTab";
  var historyTab=Btn(tr("历史记录","歷史記錄"),()=>{});historyTab.Name="InviteHistoryTab";
  foreach(var tab in new[]{emailTab,historyTab}){
   tab.Height=36;tab.HorizontalAlignment=HorizontalAlignment.Stretch;tabs.Children.Add(tab);
  }
  form.Children.Add(tabs);
  var emails=new StackPanel();var historyList=new StackPanel();
  form.Children.Add(emails);form.Children.Add(historyList);
  var send=Primary(tr("发送邀请","發送邀請"),()=>{});send.Name="InviteConfirm";
  send.Margin=new Thickness(0,4,0,0);send.Padding=new Thickness(12,6,12,6);form.Children.Add(send);
  var notice=Text("");notice.Name="InviteNotice";notice.Margin=new Thickness(0,4,0,0);form.Children.Add(notice);
  var tracking=new StackPanel();
  form.Children.Add(new Border{BorderBrush=Ink("#DBE6F3"),BorderThickness=new Thickness(0,1,0,0),Child=tracking,Margin=new Thickness(0,10,0,0)});
  var fields=new List<TextBox>();
  var selection=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var counter=Text("");
  Func<string[]> addresses=()=>past?personalInvites.Where(selection.Contains).ToArray():
   fields.Select(x=>x.Text.Trim().ToLowerInvariant()).ToArray();
  Action check=()=>{
   var list=addresses();
   bool duplicate=list.Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=list.Count(x=>x.Length>0);
   notice.Text=duplicate?tr("请移除重复邮箱。","請移除重複郵箱。"):"";
   counter.Text=tr("已选 ","已選 ")+selection.Count+" 人";
   send.IsEnabled=!sending&&!duplicate&&list.Length>0&&list.Length<=12&&list.All(ValidMemberAddress);
   send.Background=Ink(send.IsEnabled?"#155bbc":"#f3f7ff");send.Foreground=send.IsEnabled?Brushes.White:Ink("#155bbc");
  };
  Action renderHistory=()=>{
   historyList.Children.Clear();
   foreach(string address in personalInvites){
    var line=new DockPanel{Margin=new Thickness(1,8,1,8)};
    var flag=new CheckBox{IsChecked=selection.Contains(address),VerticalAlignment=VerticalAlignment.Center,Name="InviteHistoryChoice"};
    flag.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'><Border x:Name='Circle' Width='18' Height='18' Background='White' CornerRadius='9' BorderThickness='1' BorderBrush='#7994b8'/><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Circle' Property='BorderThickness' Value='5'/><Setter TargetName='Circle' Property='BorderBrush' Value='#155bbc'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    System.Windows.Automation.AutomationProperties.SetName(flag,tr("选择 ","選擇 ")+address);
    flag.Click+=(s,e)=>{if(flag.IsChecked==true)selection.Add(address);else selection.Remove(address);check();};
    Add(line,flag,Dock.Right);var name=Text("—",13,true);name.Width=96;Add(line,name,Dock.Left);
    line.Children.Add(Text(address));line.MouseLeftButtonUp+=(s,e)=>{if(!e.Handled){flag.IsChecked=flag.IsChecked!=true;flag.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
    historyList.Children.Add(new Border{Child=line,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ink("#dbe6f3")});
   }
   historyList.Children.Add(counter);
  };
  Action renderStatus=()=>{
   tracking.Children.Clear();
   var title=Text(tr("本次邀请","本次邀請"),15,true);title.Margin=new Thickness(0,10,0,5);tracking.Children.Add(title);
   List<string> previous;
   if(!threadInvites.TryGetValue(thread.Id,out previous))return;
   foreach(var address in previous){
    var row=new DockPanel();
    Add(row,Text("待加入"),Dock.Right);row.Children.Add(Text(address));tracking.Children.Add(row);
   }
  };
  Action<bool> select=historyMode=>{
   past=historyMode;
   emails.Visibility=past?Visibility.Collapsed:Visibility.Visible;
   historyList.Visibility=past?Visibility.Visible:Visibility.Collapsed;
   foreach(var tab in new[]{emailTab,historyTab}){
    bool chosen=(tab==historyTab)==past;
    tab.Background=Ink(chosen?"#155bbc":"#f3f7ff");tab.Foreground=chosen?Brushes.White:Ink("#155bbc");tab.IsTabStop=chosen;
   }
   check();
  };
  emailTab.Click+=(s,e)=>select(false);historyTab.Click+=(s,e)=>select(true);
  tabs.PreviewKeyDown+=(s,e)=>{
   if(e.Key!=System.Windows.Input.Key.Left&&e.Key!=System.Windows.Input.Key.Right)return;
   e.Handled=true;select(!past);(past?historyTab:emailTab).Focus();
  };
  Action append=null,refresh=null;
  refresh=()=>{
   for(int i=0;i<fields.Count;i++){
    var field=fields[i];var row=(Grid)field.Parent;
    System.Windows.Automation.AutomationProperties.SetName(field,tr("注册邮箱 ","註冊郵箱 ")+(i+1));
    row.Children[1].Visibility=i==fields.Count-1&&fields.Count<12?Visibility.Visible:Visibility.Collapsed;
    row.Children[2].Visibility=fields.Count>1?Visibility.Visible:Visibility.Collapsed;
   }
   check();
  };
  append=()=>{
   var row=new Grid{Margin=new Thickness(0,3,0,3)};
   row.ColumnDefinitions.Add(new ColumnDefinition{MaxWidth=300});
   row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   var field=new TextBox{Name="InviteEmail",Height=32,MaxLength=254,Padding=new Thickness(6,0,6,0),VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=Ink("#C8D7E9")};
   fields.Add(field);row.Children.Add(field);
   var plus=Btn("＋",()=>{if(fields.Count>=12)return;append();fields.Last().Focus();});plus.Name="InviteAdd";
   var minus=Btn("−",()=>{if(fields.Count<2)return;fields.Remove(field);emails.Children.Remove(row);refresh();fields.Last().Focus();});minus.Name="InviteRemove";
   System.Windows.Automation.AutomationProperties.SetName(plus,tr("添加邮箱","新增郵箱"));
   System.Windows.Automation.AutomationProperties.SetName(minus,tr("移除邮箱","移除郵箱"));
   foreach(var b in new[]{plus,minus}){
    b.Width=b.MinHeight=b.Height=32;b.Padding=new Thickness(0);b.Margin=new Thickness(6,0,0,0);b.Background=Ink("#f3f7ff");
    Grid.SetColumn(b,b==plus?1:2);row.Children.Add(b);
   }
   var placeholder=Text(tr("请输入对方已注册或绑定的邮箱","請輸入對方已註冊或綁定的郵箱"));placeholder.IsHitTestVisible=false;
   placeholder.VerticalAlignment=VerticalAlignment.Center;placeholder.Margin=new Thickness(7,0,4,0);row.Children.Add(placeholder);
   field.TextChanged+=(s,e)=>{placeholder.Visibility=field.Text.Length==0?Visibility.Visible:Visibility.Collapsed;check();};
   emails.Children.Add(row);refresh();
  };
  append();renderHistory();renderStatus();select(false);
  Func<bool> current=()=>session==source&&chatThreads.Contains(thread)&&layers.Children.Contains(shade);
  send.Click+=async(s,e)=>{
   if(sending||!current()||!send.IsEnabled)return;
   var list=addresses();
   if(list.Length==0||list.Length>12||!list.All(ValidMemberAddress)||list.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=list.Length)return;
   var local=thread.Id.ToString("N");var topic=thread.Title;
   sending=true;send.IsEnabled=tabs.IsEnabled=emails.IsEnabled=historyList.IsEnabled=false;
   string message=tr("邀请未确认，请重试。","邀請未確認，請重試。");
   try{
    var result=await Task.Run(()=>source.ReceivedDiscussions<ReceivedRoom>(new{action="personal_invite_many",local_chat=local,title=topic,emails=list}));
    if(!current())return;
    Guid roomId;
    if(result!=null&&!result.unavailable&&Guid.TryParseExact(result.chat,"N",out roomId)&&roomId.ToString("N")==result.chat&&(thread.SharedRoom==null||result.chat==thread.SharedRoom)){
     thread.SharedRoom=result.chat;
     ApplyMemberLabels(thread,result);
     List<string> previous;
     if(!threadInvites.TryGetValue(thread.Id,out previous))threadInvites[thread.Id]=previous=new List<string>();
     foreach(var address in list)if(!previous.Contains(address))previous.Add(address);
     var recent=list.Concat(personalInvites).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToArray();
     personalInvites.Clear();personalInvites.AddRange(recent);
     renderHistory();renderStatus();DrawChatList();
     message=tr("已选择 ","已選擇 ")+list.Length+" 位邀请对象。";
    }
   }catch(CenterSession.Expired){if(current())ForgetAccount();}
   catch(Exception){/* Preserve the draft on a rejected or unavailable request. */}
   finally{if(current()){sending=false;tabs.IsEnabled=emails.IsEnabled=historyList.IsEnabled=true;check();notice.Text=message;}}
  };
  closeAccountDialog=()=>{
   layers.Children.Remove(shade);layers.Children[0].IsEnabled=true;closeAccountDialog=null;
   if(session==source&&origin!=null&&origin.IsVisible&&origin.IsEnabled)origin.Focus();
  };
  shade.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;DismissAccountDialog();}};
  layers.Children[0].IsEnabled=false;layers.Children.Add(shade);fields[0].Focus();
 }
 void RenameChat(ChatThread item){
  var dialog=new Window{Owner=this,Title="重命名对话",SizeToContent=SizeToContent.WidthAndHeight,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
  var body=new StackPanel{Width=320,Margin=new Thickness(16)};
  var name=new TextBox{Text=item.Title,MaxLength=80};body.Children.Add(name);
  body.Children.Add(Primary("保存",()=>{
   var title=name.Text.Trim();if(title.Length==0)return;
   item.Title=title;dialog.DialogResult=true;
  }));
  dialog.Content=body;dialog.Loaded+=(s,e)=>{name.Focus();name.SelectAll();};
  if(dialog.ShowDialog()==true){DrawChatList();if(item==chatThread&&currentView==labels["assistant"])ChatView();}
 }
 void ReconcileChats(Feature[] rows){
  var valid=new HashSet<Tuple<string,string>>(rows.Select(f=>Tuple.Create(f.Project,f.Revision)));
  valid.Add(generalChat);
  chatThreads.RemoveAll(item=>!valid.Contains(item.Scope));
  if(!valid.Contains(chatScope))SelectChat(null);
  else DrawChatList();
 }
 void ResetChat(){
  personalInvites.Clear();threadInvites.Clear();
  chatThreads.Clear();chatThread=null;chatScope=generalChat;chatProject="";ClearChatView();DrawChatList();
 }
 void ClearChatView(){
  StopScreenView();
  StopChatDictation();
  chatEpoch++;conversation.Clear();displayed.Clear();attached.Clear();draft.Clear();thinking=false;draft.IsReadOnly=false;
  if(history!=null)history.Children.Clear();
 }
 static string ModelPath(){return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local-ai");}
 static string[] LocalChatTurns(string[] history,string question){
  int budget=1100-question.Length;
  var turns=LocalContextBridge.Compact(Path.Combine(ModelPath(),"context-mode"),LocalContextBridge.BundledHashes,
      history,question,budget).ToList();
  while(turns.Count>=2&&turns.Sum(x=>x.Length)>budget)turns.RemoveRange(0,2);
  turns.Add(question);
  return turns.ToArray();
 }
 static string Respond(string[] turns){
  var dir=ModelPath();
  var json=new JavaScriptSerializer();
  var manifest=json.Deserialize<Dictionary<string,string>>(Read("localmodel"));
  var files=Directory.GetFiles(dir,"*",SearchOption.AllDirectories);
  if(files.Length!=manifest.Count)throw new InvalidDataException();
  using(var hasher=SHA256.Create()){
   foreach(var pair in manifest){
    var path=Path.Combine(dir,pair.Key);
    if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
    using(var f=File.OpenRead(path)){
     var digest=BitConverter.ToString(hasher.ComputeHash(f)).Replace("-","").ToLowerInvariant();
     if(digest!=pair.Value)throw new InvalidDataException();
    }
   }
  }
  var start=new ProcessStartInfo(Path.Combine(dir,"python.exe"),"-B -X utf8 offline-chat.py"){
   WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,
   RedirectStandardOutput=true,StandardOutputEncoding=new UTF8Encoding(false),RedirectStandardError=true
  };
  using(var proc=Process.Start(start)){
   var output=proc.StandardOutput.ReadToEndAsync();var errors=proc.StandardError.ReadToEndAsync();
   var input=Encoding.UTF8.GetBytes(json.Serialize(turns));
   proc.StandardInput.BaseStream.Write(input,0,input.Length);proc.StandardInput.Close();
   if(!proc.WaitForExit(270000)){proc.Kill();throw new TimeoutException();}
   errors.Wait();
   if(proc.ExitCode!=0||String.IsNullOrWhiteSpace(output.Result))throw new InvalidDataException();
   return output.Result;
  }
 }
 System.Windows.Media.Imaging.BitmapSource chatMark;
 Image ChatMark(double height){
  if(chatMark==null){
   var source=TransparentMark();
   int w=source.PixelWidth,h=source.PixelHeight;
   var pixels=new byte[w*h*4];source.CopyPixels(pixels,w*4,0);
   int left=w,right=-1,top=h,bottom=-1;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++){
    if(pixels[(y*w+x)*4+3]<36)continue;
    left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
   }
   chatMark=right<left?source:new System.Windows.Media.Imaging.CroppedBitmap(source,new Int32Rect(left,top,right-left+1,bottom-top+1));
   chatMark.Freeze();
  }
  var mark=new Image{Source=chatMark,Height=height,HorizontalAlignment=HorizontalAlignment.Left,Stretch=Stretch.Uniform,FlowDirection=FlowDirection.LeftToRight};
  RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
  System.Windows.Automation.AutomationProperties.SetName(mark,"玄钧AI新");
  return mark;
 }
 void ApplyMemberLabels(ChatThread thread,ReceivedRoom result){
  if(thread==null||result==null||String.IsNullOrEmpty(thread.SharedRoom)||thread.SharedRoom!=result.chat)return;
  thread.GroupChat=result.groupChat;
  thread.MemberLabels=result.memberLabels;
  thread.PendingMemberLabels=result.pendingMemberLabels;
  thread.PastMemberLabels=result.pastMemberLabels;
  if(thread==chatThread&&history!=null&&history.IsLoaded&&currentView==labels["assistant"])DrawMessages();
 }
 void DrawMessages(){
  history.Children.Clear();
  for(int i=0;i<conversation.Count;i++){
   bool mine=i%2==0;
   if(!mine)history.Children.Add(ChatMark(32));
   var bubble=new Border{CornerRadius=new CornerRadius(14),Background=mine?Ink("#e9f1ff"):Brushes.White,
    Padding=new Thickness(10,3,10,3),Margin=new Thickness(0,4,0,8),MaxWidth=530,
    HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left,Child=Text(displayed[i])};
   history.Children.Add(bubble);
  }
  var details=chatThread==null?null:chatThread.MemberLabels;
  if(conversation.Count==0||(details!=null&&details.Length>0)){
   var header=new DockPanel{LastChildFill=conversation.Count==0};
   if(details!=null&&details.Length>0){
    bool traditional=words[0]=="zh-hant";
    var people=new StackPanel();
    var bar=new DockPanel();
    var leave=Btn(traditional?"退出討論":"退出讨论",()=>{});leave.Template=ChatToolButton;leave.Foreground=Ink("#9a3434");leave.Cursor=System.Windows.Input.Cursors.Arrow;leave.IsEnabled=false;
    leave.ToolTip="当前讨论未提供退出操作";ToolTipService.SetShowOnDisabled(leave,true);
    leave.FontSize=12.6;leave.BorderBrush=Ink("#bcd3f1");leave.MinHeight=23;leave.Padding=new Thickness(5,1,5,1);leave.Margin=new Thickness(0);
    Add(bar,leave,Dock.Right);var teamTitle=SizedText((traditional?"團隊協作 · ":"团队协作 · ")+details.Length+" 人",13,true);teamTitle.Margin=new Thickness(0,4,0,4);teamTitle.Foreground=Ink("#18324f");bar.Children.Add(teamTitle);people.Children.Add(bar);
    var members=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
    Func<string,FrameworkElement> memberRow=entry=>{
     var row=new DockPanel{MinHeight=37};
     var parts=(entry??"").Split(new[]{"  "},2,StringSplitOptions.None);
     if(parts.Length==2){
      var name=SizedText(parts[0],13,true);name.Width=39;name.Margin=new Thickness(0,4,6,4);name.Foreground=Ink("#18324f");name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
      Add(row,name,Dock.Left);
     }
     var status=parts[parts.Length-1];
     if(parts.Length==2){
      if(status.StartsWith("已离开 · ",StringComparison.Ordinal)||status.StartsWith("已離開 · ",StringComparison.Ordinal))
       status=(traditional?"已離開":"已离开")+status.Substring(3);
      if(status.StartsWith("待加入 · ",StringComparison.Ordinal)&&(status.EndsWith(" 已邀请",StringComparison.Ordinal)||status.EndsWith(" 已邀請",StringComparison.Ordinal)))
       status=status.Substring(0,status.Length-3)+(traditional?"已邀請":"已邀请");
     }
     var memberState=SizedText(status,13,false);memberState.FontSize=12.6;memberState.Margin=new Thickness(0,4,0,4);memberState.Foreground=Ink("#18324f");row.Children.Add(memberState);
     return row;
    };
    foreach(string member in details.Concat(chatThread.PendingMemberLabels??new string[0]))members.Children.Add(memberRow(member));
    people.Children.Add(members);
    var earlier=chatThread.PastMemberLabels;
    if(earlier!=null&&earlier.Length!=0){
     var pastRows=earlier.Select(memberRow).ToArray();
     bool expanded=false;
     var toggle=Btn("查看更多",()=>{});toggle.HorizontalAlignment=HorizontalAlignment.Left;toggle.FontSize=12.6;toggle.Foreground=Ink("#155bbc");toggle.BorderBrush=Ink("#bcd3f1");toggle.MinHeight=23;toggle.Padding=new Thickness(6,1,6,1);toggle.Margin=new Thickness(0,4,0,0);
     toggle.Click+=(o,e)=>{
      expanded=!expanded;
      foreach(var row in pastRows){
       if(expanded)members.Children.Add(row);else members.Children.Remove(row);
      }
      toggle.Content=expanded?(traditional?"收起名單":"收起名单"):"查看更多";
     };
     people.Children.Add(toggle);
    }
    var group=new Border{Child=people,Background=Ink("#f5f9ff"),BorderThickness=new Thickness(1),BorderBrush=Ink("#d6e4f6"),
     CornerRadius=new CornerRadius(10),Padding=new Thickness(12,8,12,8),Margin=new Thickness(0,-6,-1,0),Width=Math.Max(270,Math.Min(491,ActualWidth*.39))};
    Add(header,group,Dock.Right);
   }
   history.Children.Insert(0,header);
   if(conversation.Count!=0)return;
   var intro=new StackPanel();
   var greet=Text(words[0]=="zh-hant"?"今天想做什麼？":"今天想做什么？",28,true);greet.FontSize=18.3;greet.Margin=new Thickness(4,6,4,7);intro.Children.Add(greet);
   intro.Children.Add(Text(words[0]=="zh-hant"?"說說你的目標，或者發一段文字，一起整理需求。":"说说你的目标，或者发一段文字，一起整理需求。"));
   header.Children.Add(intro);
  }
 }
 async Task ChatSend(){
  var input=draft.Text.Trim();
  if(dictation!=null||thinking||input.Length==0&&attached.Count==0)return;
  if(!File.Exists(Path.Combine(ModelPath(),"python.exe"))){chatHint.Text="本机未安装离线模型，草稿已保留。";return;}
  var epoch=chatEpoch;
  try{
   foreach(var name in attached){
    if(!name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)){chatHint.Text="本机模型只支持文字。请移除图片后再发送。";return;}
    using(var stream=File.OpenRead(name)){
     if(stream.Length>4096)throw new InvalidDataException();
     using(var reader=new StreamReader(stream,new UTF8Encoding(false,true)))input+="\n"+reader.ReadToEnd();
    }
   }
   if(input.Length>1000||String.IsNullOrWhiteSpace(input)){chatHint.Text="请将正文和附件控制在 1 至 1000 字。";return;}
   var historySnapshot=conversation.Skip(Math.Max(0,conversation.Count-4)).ToArray();
   thinking=true;submit.IsEnabled=false;draft.IsReadOnly=true;
   chatHint.Text="正在本机生成回答…";
   var turns=await Task.Run(()=>LocalChatTurns(historySnapshot,input));
   if(epoch!=chatEpoch)return;
   var answer=await Task.Run(()=>Respond(turns));
   if(epoch!=chatEpoch)return;
   displayed.Add((draft.Text.Trim()+String.Concat(attached.Select(f=>"\n[附件："+Path.GetFileName(f)+"]"))).Trim());
   displayed.Add(answer);
   conversation.Add(input);conversation.Add(answer);draft.Clear();attached.Clear();thinking=false;
   if(currentView==labels["assistant"]&&active==null){DrawChatList();ChatView();}
  }catch{if(epoch==chatEpoch)chatHint.Text="本机模型或附件读取失败，请检查后重试。草稿已保留。";}
  finally{if(epoch==chatEpoch){thinking=false;submit.IsEnabled=true;draft.IsReadOnly=false;}}
 }
 async Task ChatTest(){
  ShowView(labels["assistant"]);UpdateLayout();
  var file=Path.GetTempFileName();var text=Path.Combine(Path.GetDirectoryName(file),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(text);text=Path.Combine(text,"项目资料.txt");
  try{
   File.WriteAllText(text,"项目代号是青竹。",new UTF8Encoding(false));
   attached.Add(text);draft.Text="根据下面的资料，项目代号是什么？只回答代号。";
   await ChatSend();
   if(conversation.Count!=2)throw new Exception(chatHint.Text);
   File.WriteAllText("chat-answer.txt",conversation[1]);
   await Task.Delay(250);UpdateLayout();
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
   bmp.Render(this);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
   png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
   using(var f=File.Create("chat-native.png"))png.Save(f);
   if(!conversation[1].Contains("青竹"))throw new Exception("attachment answer");
   ForgetAccount();if(conversation.Count!=0||draft.Text!=""||attached.Count!=0)throw new Exception("isolation");
  }finally{File.Delete(file);File.Delete(text);Directory.Delete(Path.GetDirectoryName(text));}
 }
 Button ChatPill(string name,Action click,bool accent=false){
  var b=Btn(name,click);b.VerticalAlignment=VerticalAlignment.Center;
  b.Padding=new Thickness(14,5,14,5);b.Background=Ink(accent?"#0759c7":"#eff5ff");
  b.Foreground=accent?Brushes.White:Ink("#174bc4");
  b.Template=PillButton;
  return b;
 }
 static readonly ControlTemplate ChatInputTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                  xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
   <Border x:Name='Outline' CornerRadius='16' BorderThickness='1' BorderBrush='#758BA8'
           Background='White' Padding='12,9' SnapsToDevicePixels='True'>
     <ScrollViewer x:Name='PART_ContentHost' Focusable='False' BorderThickness='0'
                   HorizontalScrollBarVisibility='Disabled' VerticalScrollBarVisibility='Auto'/>
   </Border>
   <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Outline' Property='BorderBrush' Value='#3673BC'/></Trigger>
     <Trigger Property='IsKeyboardFocused' Value='True'>
       <Setter TargetName='Outline' Property='BorderBrush' Value='#0759C7'/>
       <Setter TargetName='Outline' Property='BorderThickness' Value='2'/>
       <Setter TargetName='Outline' Property='Padding' Value='11,8'/>
     </Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Outline' Property='Background' Value='#F1F5FA'/></Trigger>
   </ControlTemplate.Triggers>
 </ControlTemplate>");
 static void StyleChatInput(TextBox field){
  field.Template=ChatInputTemplate;
  field.FocusVisualStyle=null;
  field.Padding=new Thickness(0);
  field.MinHeight=48;
 }
 sealed class ChatDictation {
  public SpeechRecognitionEngine Engine;
  public CenterSession Owner;
  public ChatThread Thread;
  public Button Button,Send;
  public TextBlock Hint;
  public string Caption,PreviousHint,RunningHint;
  public int Epoch;
  public double ButtonWidth;
  public bool SendWasEnabled,SeparateWords;
 }
 ChatDictation dictation;
 bool CurrentChatDictation(ChatDictation run){
  return dictation==run&&session==run.Owner&&chatThread==run.Thread&&chatEpoch==run.Epoch&&
   run.Button.IsLoaded&&draft.IsLoaded&&currentView==labels["assistant"];
 }
 void AddChatDictationText(ChatDictation run,string words){
  if(!CurrentChatDictation(run)||draft.IsReadOnly||String.IsNullOrWhiteSpace(words))return;
  string addition=words.Trim();
  if(run.SeparateWords&&draft.Text.Length>0&&!Char.IsWhiteSpace(draft.Text[draft.Text.Length-1]))addition=" "+addition;
  draft.AppendText(addition);
  draft.CaretIndex=draft.Text.Length;
 }
 void StopChatDictation(string notice=null){
  var run=dictation;
  if(run==null)return;
  // Invalidate dispatcher work before cancelling the audio source or clearing the draft.
  dictation=null;
  Closing-=StopChatDictationOnClose;
  if(run.Engine!=null){
   try{run.Engine.RecognizeAsyncCancel();}catch(Exception error){Trace.WriteLine(error.GetType().Name);}
   try{run.Engine.Dispose();}catch(Exception error){Trace.WriteLine(error.GetType().Name);}
  }
  run.Button.Width=run.ButtonWidth;run.Button.Content=run.Caption;
  run.Button.ToolTip=run.Caption;
  System.Windows.Automation.AutomationProperties.SetName(run.Button,run.Caption);
  run.Send.IsEnabled=run.SendWasEnabled&&!thinking;
  if(notice!=null||run.Hint.Text==run.RunningHint)run.Hint.Text=notice??run.PreviousHint;
 }
 void StopChatDictationOnClose(object sender,System.ComponentModel.CancelEventArgs args){StopChatDictation();}
 void ToggleChatDictation(Button button,Button send,TextBlock hint,string caption,bool traditional){
  if(dictation!=null){StopChatDictation();return;}
  if(thinking||draft.IsReadOnly||!button.IsLoaded||currentView!=labels["assistant"])return;
  var run=new ChatDictation{Owner=session,Thread=chatThread,Epoch=chatEpoch,Button=button,Send=send,Hint=hint,
   Caption=caption,PreviousHint=hint.Text,ButtonWidth=button.Width,SendWasEnabled=send.IsEnabled,
   RunningHint=traditional?"正在本機聽寫，文字僅加入草稿。再次點擊停止。":"正在本机听写，文字仅加入草稿。再次点击停止。"};
  try{
   var culture=CultureInfo.GetCultureInfo(words[0]);
   var recognizer=SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(item=>
    item.Culture.Equals(culture)||culture.IsNeutralCulture&&item.Culture.Parent.Equals(culture));
   if(recognizer==null){
    hint.Text=(traditional?"未安裝匹配的 Windows 語音識別語言套件：":"未安装匹配的 Windows 语音识别语言包：")+culture.NativeName;
    return;
   }
   var engine=new SpeechRecognitionEngine(recognizer.Id);
   run.Engine=engine;run.SeparateWords=recognizer.Culture.TwoLetterISOLanguageName!="zh";
   dictation=run;Closing+=StopChatDictationOnClose;
   engine.LoadGrammar(new DictationGrammar());
   engine.SpeechRecognized+=(sender,result)=>{
    var text=result.Result.Text;
    if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>AddChatDictationText(run,text)));
   };
   engine.RecognizeCompleted+=(sender,result)=>{
    if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>{
     if(dictation!=run)return;
     StopChatDictation(result.Error==null?null:traditional?"本機聽寫已中斷，請檢查麥克風。":"本机听写已中断，请检查麦克风。");
    }));
   };
   engine.SetInputToDefaultAudioDevice();
   string stop=traditional?"停止聽寫":"停止听写";
   if(button.ActualWidth>0)button.Width=button.ActualWidth;
   button.Content=stop;button.ToolTip=stop;
   System.Windows.Automation.AutomationProperties.SetName(button,stop);
   send.IsEnabled=false;hint.Text=run.RunningHint;
   engine.RecognizeAsync(RecognizeMode.Multiple);
  }catch{
   string error=traditional?"無法啟動本機聽寫，請檢查麥克風與 Windows 語音設定。":"无法启动本机听写，请检查麦克风及 Windows 语音设置。";
   if(dictation==run)StopChatDictation(error);else hint.Text=error;
  }
 }
 Window screenDialog;
 void StopScreenView(){if(screenDialog!=null)screenDialog.Close();}
 sealed class ScreenTarget{
  public IntPtr Handle;public int Pid;public long Started;
 }
 static class WindowPicker{
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
  [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int size);
  static readonly string[] PrivateTitles={"无痕","無痕","隐私浏览","隱私瀏覽","私密浏览","私密瀏覽","Incognito","InPrivate","Private Browsing","Password Manager","密码管理","密碼管理"};
  static readonly string[] ProtectedProcesses={"LockApp","LogonUI","CredentialUIBroker","consent"};
  internal static IntPtr ForegroundHandle(){return GetForegroundWindow();}
  internal static ScreenTarget Foreground(){
   var handle=GetForegroundWindow();
   int pid;
   if(handle==IntPtr.Zero||!IsWindowVisible(handle)||GetWindowThreadProcessId(handle,out pid)==0)return null;
   var title=new StringBuilder(512);
   if(GetWindowText(handle,title,title.Capacity)==0||
      PrivateTitles.Any(marker=>title.ToString().IndexOf(marker,StringComparison.OrdinalIgnoreCase)>=0))return null;
   try{
    using(var own=Process.GetCurrentProcess())
    using(var target=Process.GetProcessById(pid)){
     if(pid==own.Id||target.SessionId!=own.SessionId||
        ProtectedProcesses.Contains(target.ProcessName,StringComparer.OrdinalIgnoreCase))return null;
     return new ScreenTarget{Handle=handle,Pid=pid,Started=target.StartTime.ToUniversalTime().Ticks};
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   return null;
  }
 }
 void ShowScreenView(Button origin,bool traditional){
  if(screenDialog!=null){screenDialog.Activate();return;}
  var owner=session;var thread=chatThread;var epoch=chatEpoch;
  if(owner==null||thread==null||!origin.IsLoaded)return;
  Func<bool> authorized=()=>session==owner&&chatThread==thread&&chatEpoch==epoch&&
   origin.IsLoaded&&currentView==labels["assistant"];
  DesktopSkydive.Show(this,authorized,traditional,()=>{if(authorized())ShowFreefallScreenView(origin,traditional,authorized);});
 }
 void ShowFreefallScreenView(Button origin,bool traditional,Func<bool> authorized){
  if(!authorized())return;
  if(screenDialog!=null){screenDialog.Activate();return;}
  Func<string,string,string> tr=(cn,tw)=>traditional?tw:cn;
  var win=new Window{Owner=this,Title=tr("看屏协助","看屏協助"),Width=490,Height=425,MinWidth=420,MinHeight=365,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brushes.White,ShowInTaskbar=false};
  var box=new DockPanel{Margin=new Thickness(18)};
  win.Content=box;
  var line=new WrapPanel();Add(box,line,Dock.Top);
  var status=Text("",14);status.Name="ScreenState";Add(box,status,Dock.Top);
  var image=new Image{Name="ScreenPreview",Stretch=Stretch.Uniform};
  var commands=new StackPanel{Visibility=Visibility.Collapsed};
  Add(box,commands,Dock.Top);box.Children.Add(image);
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
  var exe=Path.Combine(ModelPath(),"freefall","freefall-view.exe");
  FreefallWindowBridge viewer=null;
  var waiting=false;var next=DateTime.MinValue;
  ScreenTarget last=null,verified=null,controlTarget=null;
  DateTime verifiedAt=DateTime.MinValue;
  long executeBefore=0;
  var previewLifetime=new System.Threading.CancellationTokenSource();
  EnterpriseWindowActions actions=null;
  ScreenStep step=null;
  bool reading=false,running=false,confirmed=false,returnCapture=false;
  var operation=new CheckBox{Content=tr("允许操作","允許操作"),IsEnabled=false,Margin=new Thickness(8,10,4,4)};
  var command=new TextBox{MaxLength=240,IsUndoEnabled=false,Margin=new Thickness(4),MinHeight=30};
  System.Windows.Automation.AutomationProperties.SetName(command,tr("操作指令","操作指令"));
  var prepare=Btn(tr("准备操作","準備操作"),()=>{});
  var confirm=Btn(tr("确认操作","確認操作"),()=>{});
  confirm.IsEnabled=false;
  var result=Text("",14);
  result.TextWrapping=TextWrapping.Wrap;
  var controls=new WrapPanel();
  controls.Children.Add(prepare);controls.Children.Add(confirm);
  commands.Children.Add(command);commands.Children.Add(controls);commands.Children.Add(result);
  Func<bool> current=()=>screenDialog==win&&authorized();
  Func<ScreenTarget,ScreenTarget,bool> same=(left,right)=>left!=null&&right!=null&&left.Handle==right.Handle&&
   left.Pid==right.Pid&&left.Started==right.Started;
  Func<ScreenTarget,bool> bound=target=>target!=null&&EnterpriseWindowCapture.Matches(target.Handle,target.Pid,target.Started);
  Func<ScreenTarget,bool> foreground=target=>bound(target)&&EnterpriseWindowCapture.Active(target.Handle,target.Pid,target.Started);
  Action discard=()=>{
   if(actions!=null)actions.Stop();
   actions=null;step=null;confirmed=false;confirm.IsEnabled=false;executeBefore=0;
  };
  Action dropControl=()=>{
   discard();controlTarget=null;returnCapture=false;operation.IsChecked=false;commands.Visibility=Visibility.Collapsed;
   command.Clear();result.Text="";
   if(viewer!=null)status.Text=tr("看屏已设为只读。","看屏已設為唯讀。");
  };
  Action invalidateView=()=>{
   var stale=previewLifetime;
   previewLifetime=new System.Threading.CancellationTokenSource();
   stale.Cancel();stale.Dispose();
   image.Source=null;verified=null;verifiedAt=DateTime.MinValue;operation.IsEnabled=false;
   next=DateTime.MinValue;
   if(controlTarget!=null||confirmed||actions!=null)dropControl();
  };
  operation.Checked+=(s,e)=>{
   if(!current()||viewer==null||!bound(verified)||DateTime.UtcNow-verifiedAt>TimeSpan.FromSeconds(15)){
    dropControl();status.Text=tr("请先回到目标窗口并取得画面。","請先回到目標視窗並取得畫面。");return;
   }
   controlTarget=verified;commands.Visibility=Visibility.Visible;
  };
  operation.Unchecked+=(s,e)=>{if(controlTarget!=null)dropControl();};
  command.TextChanged+=(s,e)=>{
   discard();result.Text="";
  };
  prepare.Click+=async(s,e)=>{
   var target=controlTarget;
   if(!current()||operation.IsChecked!=true||!bound(target)||reading||running||confirmed)return;
   var request=command.Text.Trim();
   if(String.IsNullOrWhiteSpace(request)){
    result.Text=tr("请输入一条操作指令。","請輸入一條操作指令。");return;
   }
   discard();reading=true;prepare.IsEnabled=false;
   result.Text=tr("正在核对当前窗口。","正在核對目前視窗。");
   try{
    var candidate=new EnterpriseWindowActions(target.Handle);
    actions=candidate;
    string inventory=await Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(target.Handle,target.Pid,
     System.Threading.CancellationToken.None)?candidate.Read():"");
    if(!current()||operation.IsChecked!=true||!same(controlTarget,target)||actions!=candidate||!bound(target))return;
    var plan=ScreenFieldStep(inventory,request)??ScreenNavigationStep(inventory,request);
    if(plan==null||plan.Number<=0){
     discard();
     result.Text=plan==null?tr("未找到可确认的单步操作。","未找到可確認的單步操作。"):plan.Explanation;
     return;
    }
    step=plan;confirm.IsEnabled=true;
    result.Text=plan.Action+"\n"+tr("核对后确认，再切回原窗口。","核對後確認，再切回原視窗。");
   }catch(Exception){
    discard();
    if(current())result.Text=tr("无法安全读取窗口，请重试。","無法安全讀取視窗，請重試。");
   }finally{reading=false;prepare.IsEnabled=true;}
  };
  confirm.Click+=(s,e)=>{
   if(!current()||operation.IsChecked!=true||!bound(controlTarget)||step==null||actions==null||confirmed||running)return;
   confirmed=true;confirm.IsEnabled=false;
   executeBefore=System.Diagnostics.Stopwatch.GetTimestamp()+12L*System.Diagnostics.Stopwatch.Frequency;
   result.Text=tr("请在 12 秒内切回同一窗口。","請在 12 秒內切回同一視窗。");
  };
  bool available=File.Exists(exe);
  status.Text=available?tr("尚未授权看屏。","尚未授權看屏。"):
   tr("本机缺少 Freefall 组件。","本機缺少 Freefall 元件。");
  var grant=Primary(tr("授权看屏","授權看屏"),()=>{});
  grant.IsEnabled=available;
  grant.Click+=(s,e)=>{
   if(!current()||viewer!=null)return;
   if(!File.Exists(exe)){
    grant.IsEnabled=false;status.Text=tr("本机缺少 Freefall 组件。","本機缺少 Freefall 元件。");return;
   }
   viewer=new FreefallWindowBridge(exe);
   grant.IsEnabled=false;
   status.Text=tr("切换到要查看的窗口。","切換到要查看的視窗。");
   timer.Start();
  };
  line.Children.Add(grant);
  line.Children.Add(operation);
  line.Children.Add(Btn(tr("停止看屏","停止看屏"),()=>win.Close()));
  timer.Tick+=async(s,e)=>{
   if(!current()){win.Close();return;}
   var target=WindowPicker.Foreground();
   var assistHandle=new System.Windows.Interop.WindowInteropHelper(win).Handle;
   var rawForeground=WindowPicker.ForegroundHandle();
   if((verified!=null&&!bound(verified))||
      (rawForeground!=assistHandle&&((last!=null&&!same(target,last))||
       (verified!=null&&!same(target,verified))||(controlTarget!=null&&!same(target,controlTarget)))))invalidateView();
   if(confirmed&&System.Diagnostics.Stopwatch.GetTimestamp()>=executeBefore){
    dropControl();status.Text=tr("操作确认已超时 · 只读","操作確認已逾時 · 唯讀");
   }
   if(confirmed&&!running&&same(target,controlTarget)&&foreground(target)){
    var targetActions=actions;var plan=step;
    var deadline=executeBefore;var activeToken=previewLifetime.Token;
    confirmed=false;step=null;running=true;prepare.IsEnabled=false;confirm.IsEnabled=false;
    // Each authorized request may be consumed at most once.
    result.Text=tr("正在执行已确认的操作。","正在執行已確認的操作。");
    try{
     var response=await Task.Run(()=>!activeToken.IsCancellationRequested&&foreground(target)&&
      System.Diagnostics.Stopwatch.GetTimestamp()<deadline?targetActions.Execute(plan.Number,plan.Text,true):
      tr("目标已变化，未执行。","目標已變更，未執行。"));
     if(current()&&same(controlTarget,target)&&actions==targetActions){
      result.Text=response;returnCapture=true;next=DateTime.MinValue;
     }
    }catch(Exception){
     if(current()&&actions==targetActions)result.Text=tr("执行结果未确认，请回看。","執行結果未確認，請回看。");
    }finally{
     if(actions==targetActions)discard();
     running=false;prepare.IsEnabled=true;
    }
    if(!current())return;
    target=WindowPicker.Foreground();
   }
   if(rawForeground==assistHandle)return;
   if(!same(target,last)){image.Source=null;next=DateTime.MinValue;}
   last=target;
   if(target==null||!FreefallWindowBridge.Active(target.Handle,target.Pid,target.Started)){
    image.Source=null;status.Text=tr("已暂停。切换到允许查看的窗口。","已暫停。切換到允許查看的視窗。");return;
   }
   if(waiting||DateTime.UtcNow<next)return;
   waiting=true;
   var token=previewLifetime.Token;
   try{
    var safe=await Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(target.Handle,target.Pid,token));
    if(token.IsCancellationRequested||!current())return;
    var frame=safe?await viewer.CaptureAsync(target.Handle,target.Pid,target.Started):null;
    if(token.IsCancellationRequested||!current()||!same(WindowPicker.Foreground(),target))return;
    var desktop=frame==null?null:await EnterpriseWindowCapture.LocalDesktopAsync(target.Handle,target.Pid,target.Started,token);
    if(token.IsCancellationRequested||!current()||!same(WindowPicker.Foreground(),target)||!FreefallWindowBridge.Active(target.Handle,target.Pid,target.Started))return;
    if(frame==null)invalidateView();
    image.Source=desktop??frame;
    if(frame!=null){
     verified=target;verifiedAt=DateTime.UtcNow;operation.IsEnabled=true;
     if(returnCapture&&same(controlTarget,target)){
      result.Text+="\n"+tr("已回看当前窗口画面。","已回看目前視窗畫面。");returnCapture=false;
     }
    }
    bool mayOperate=operation.IsChecked==true&&same(controlTarget,target);
    status.Text=frame==null?tr("未取得当前窗口画面。","未取得目前視窗畫面。"):
     (desktop==null?tr("仅当前窗口","僅目前視窗"):tr("全屏","全螢幕"))+
      (mayOperate?tr(" · 允许操作"," · 允許操作"):tr(" · 只读"," · 唯讀"));
    next=DateTime.UtcNow.AddSeconds(frame==null?3:1);
   }finally{waiting=false;}
  };
  RoutedEventHandler leave=(s,e)=>{if(screenDialog==win)win.Close();};
  win.Closed+=(s,e)=>{timer.Stop();previewLifetime.Cancel();previewLifetime.Dispose();dropControl();verified=null;image.Source=null;if(viewer!=null)viewer.Dispose();
   origin.Unloaded-=leave;if(screenDialog==win)screenDialog=null;};
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;win.Close();}};
  screenDialog=win;origin.Unloaded+=leave;win.Show();
 }

 void ChatView(){
  StopScreenView();
  StopChatDictation();
  if(session!=null&&chatThread==null)SwitchChat(null);
  panel.Children.Clear();
  bool traditional=words[0]=="zh-hant";
  var body=new DockPanel{Margin=new Thickness(19,18,12,0)};
  var frame=new Border{Background=Brushes.White,BorderThickness=new Thickness(1),BorderBrush=Ink("#d9e3ef"),CornerRadius=new CornerRadius(18),Child=body};
  frame.MaxHeight=633;
  frame.SetBinding(HeightProperty,new System.Windows.Data.Binding("ViewportHeight"){Source=scroll});
  panel.Children.Add(frame);
  var bar=new DockPanel{LastChildFill=false};
  var mark=ChatMark(29);mark.Margin=new Thickness(5,6.5,5,6.5);Add(bar,mark,Dock.Left);
  if(chatThread!=null&&chatThread.Title!="新对话")Add(bar,Text(chatThread.Title,16,true),Dock.Left);
  var pro=ChatPill("超能力 Pro",()=>ShowView(labels["benefits"]),true);
  pro.Margin=new Thickness(4,5,10.4,4);pro.Padding=new Thickness(12.3,5,12.3,5);pro.MinHeight=33;
  Add(bar,pro,Dock.Right);
  Add(bar,ChatPill("免费算力",()=>chatHint.Text="本机文本模型 · 不消耗平台 Token"),Dock.Right);
  Add(body,bar,Dock.Top);
  if(!chatScope.Equals(generalChat)){
   var context=new DockPanel();
   Add(context,Btn("切回通用对话",()=>{SwitchChat(null);ChatView();}),Dock.Right);
   context.Children.Add(Text("当前项目 · "+chatProject,14,true));
   Add(body,context,Dock.Top);
  }
  var bottom=new StackPanel();
  chatHint=Text(thinking?"正在本机生成回答…":File.Exists(Path.Combine(ModelPath(),"python.exe"))?"本机文本模型 · Qwen2.5 · 对话不会上传":"本机未安装离线模型，当前可编辑草稿。",13);
  bottom.Children.Add(chatHint);
  var actions=new WrapPanel{Margin=new Thickness(0,0,0,1)};
  foreach(string name in new[]{"改功能","加功能","开发新工具","开发新系统"}){
   string k=name;
   var action=ChatPill(k,()=>{if(!thinking){draft.Text=k+"："+draft.Text;draft.Focus();draft.CaretIndex=draft.Text.Length;}});
   action.Padding=new Thickness(13,5,13,5);
   actions.Children.Add(action);
  }
  Action showAttachments=()=>{
   var source=session;
   if(source==null){chatHint.Text=traditional?"請先登入，再上傳聊天附件。":"请先登录，再上传聊天附件。";return;}
   string key;
   using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new[]{chatScope.Item1,chatScope.Item2,chatThread.Id.ToString("N")}))))
    key=FileTransfer.Hash(stream);
   ShowChatFiles(key,packet=>{
    if(session!=source)throw new UnauthorizedAccessException();
    return Task.Run(()=>source.TransferFile(packet));
   },false,translate:traditional?(Func<string,string>)TraditionalAttachmentText:null);
  };
  bottom.Children.Add(actions);
  foreach(string file in attached){
   string item=file;bottom.Children.Add(Btn(Path.GetFileName(item)+"   ×",()=>{if(!thinking){attached.Remove(item);ChatView();}}));
  }
  var compose=new DockPanel{LastChildFill=false};
  Action addLocalText=()=>{
   if(thinking)return;
   var picker=new Microsoft.Win32.OpenFileDialog{Filter=traditional?"本機文字|*.txt":"本机文本|*.txt",Multiselect=true};
   if(picker.ShowDialog(this)==true){
    foreach(var path in picker.FileNames)if(!attached.Contains(path)&&attached.Count<3)attached.Add(path);
    ChatView();
   }
  };
  var attachmentsMenu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.Top};
  var uploadItem=new MenuItem{Header=traditional?"加入附件、圖片、音訊或影片":"添加附件、图片、音频或视频"};
  uploadItem.Click+=(s,e)=>showAttachments();
  var textItem=new MenuItem{Header=traditional?"加入本機文字":"添加本机文本"};
  textItem.Click+=(s,e)=>addLocalText();
  attachmentsMenu.Items.Add(uploadItem);
  attachmentsMenu.Items.Add(textItem);
  var add=ChatPill("＋",()=>{if(!thinking)attachmentsMenu.IsOpen=true;});
  attachmentsMenu.PlacementTarget=add;
  add.ToolTip=traditional?"加入附件":"添加附件";
  System.Windows.Automation.AutomationProperties.SetName(add,(string)add.ToolTip);
  Add(compose,add,Dock.Left);
  Func<string,Button> unavailable=caption=>{
   var feature=ChatPill(caption,()=>{});feature.IsEnabled=false;feature.Cursor=System.Windows.Input.Cursors.Arrow;feature.Foreground=Ink("#0759c7");
   feature.ToolTip="当前未接入此服务";ToolTipService.SetShowOnDisabled(feature,true);return feature;
  };
  Button screen=null;
  screen=ChatPill(traditional?"看屏協助":"看屏协助",()=>ShowScreenView(screen,traditional));
  screen.Name="ScreenAssist";screen.IsEnabled=session!=null&&chatThread!=null;
  Add(compose,screen,Dock.Left);
  if(session!=null)Add(compose,ChatPill(traditional?"邀請成員":"邀请成员",InvitePersonalMember),Dock.Left);
  Add(compose,ChatPill("@ AI",()=>{if(!draft.IsReadOnly){draft.SelectedText="@ AI ";draft.CaretIndex=draft.SelectionStart+draft.SelectionLength;draft.Focus();}}),Dock.Left);
  submit=ChatPill(traditional?"傳送":"发送",async()=>await ChatSend(),true);submit.IsEnabled=!thinking;Add(compose,submit,Dock.Right);
  Add(compose,unavailable(traditional?"會議通話":"会议通话"),Dock.Right);
  string voiceCaption=traditional?"語音轉文字":"语音转文字";
  var voice=ChatPill(voiceCaption,()=>{});voice.Name="ChatVoiceDictation";voice.ToolTip=voiceCaption;voice.Foreground=Ink("#0759c7");
  System.Windows.Automation.AutomationProperties.SetName(voice,voiceCaption);
  var voiceSend=submit;var voiceHint=chatHint;
  voice.Click+=(s,e)=>ToggleChatDictation(voice,voiceSend,voiceHint,voiceCaption,traditional);
  voice.Unloaded+=(s,e)=>{if(dictation!=null&&dictation.Button==voice)StopChatDictation();};
  Add(compose,voice,Dock.Right);
  foreach(Button action in compose.Children){action.Template=ChatToolButton;action.MinHeight=action.Height=26;action.Padding=new Thickness(7,1,7,1);action.Margin=new Thickness(3,0,3,0);}
  add.Width=29;add.Margin=new Thickness(1,0,3,0);
  submit.Width=49;submit.Margin=new Thickness(3,0,0,0);
  var old=draft.Parent as Panel;if(old!=null)old.Children.Remove(draft);
  StyleChatInput(draft);
  draft.Height=61;draft.Margin=new Thickness(2,2,2,4);draft.BorderBrush=Ink("#91acf6");
  draft.ToolTip="给玄钧AI新发消息";
  var inputArea=new Grid();inputArea.Children.Add(draft);
  var hint=Text(traditional?"給玄鈞AI新發訊息":"给玄钧AI新发消息",14);hint.Margin=new Thickness(18,12,0,0);hint.VerticalAlignment=VerticalAlignment.Top;hint.IsHitTestVisible=false;
  var hintStyle=new Style(typeof(TextBlock));
  hintStyle.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));
  var empty=new DataTrigger{Binding=new System.Windows.Data.Binding("Text"){Source=draft},Value=""};
  empty.Setters.Add(new Setter(VisibilityProperty,Visibility.Visible));hintStyle.Triggers.Add(empty);
  hint.Style=hintStyle;inputArea.Children.Add(hint);bottom.Children.Add(inputArea);
  bottom.Children.Add(compose);Add(body,bottom,Dock.Bottom);
  history=new StackPanel{Margin=new Thickness(8,14,1,0)};
  var messages=new ScrollViewer{Content=history,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  body.Children.Add(messages);DrawMessages();messages.Loaded+=(s,e)=>messages.ScrollToEnd();
 }
}
