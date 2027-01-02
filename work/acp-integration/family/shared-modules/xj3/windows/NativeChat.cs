using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Documents;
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
   case "无法读取附件列表，请刷新重试。":return "無法讀取附件清單，請重新整理後再試。";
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
#if UNIFIED
  public readonly UnifiedChatState Unified=new UnifiedChatState();
  public Guid? InvitationOrigin;
  public string LinkedDiscussion;
#endif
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
 readonly Dictionary<Tuple<string,string>,StackPanel> projectChatLists=new Dictionary<Tuple<string,string>,StackPanel>();
 internal bool UseUnifiedProjectChatNavigation {get;set;}
 ChatThread chatThread;
 Tuple<string,string> chatScope=generalChat;
 string chatProject="";
 void SwitchChat(Feature target){
  var scope=target==null?generalChat:Tuple.Create(target.Project,target.Revision);
#if UNIFIED
  if(target==null&&(chatThread==null||!chatScope.Equals(scope))){
   OpenUnifiedBlank(unifiedChatIdentity);
   return;
  }
#endif
  if(chatThread!=null&&chatScope.Equals(scope))return;
  SelectChat(chatThreads.LastOrDefault(item=>item.Scope.Equals(scope))??
   CreateChat(scope,target==null?"":target.Title));
 }
 ChatThread CreateChat(Tuple<string,string> scope,string project){
  var thread=new ChatThread{Scope=scope,Project=project};
#if UNIFIED
  if(scope.Equals(generalChat))BindUnifiedChat(thread,unifiedChatIdentity);
#endif
  chatThreads.Add(thread);
  return thread;
 }
 void SelectChat(ChatThread thread){
  if(chatThread==thread)return;
#if UNIFIED
  SaveUnifiedPosition();
#endif
  if(chatThread!=null)
   chatThread.Draft=new ThreadDraft{turns=conversation.ToArray(),rendered=displayed.ToArray(),files=attached.ToArray(),text=draft.Text};
#if UNIFIED
  switchingCustomerDraft=true;
  try{ClearChatView();}
  finally{switchingCustomerDraft=false;}
#else
  ClearChatView();
#endif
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
#if UNIFIED
  if(!UnifiedChatAllowed(item))return;
  if(IsUnifiedEnterprise(item)){OpenUnifiedThread(item);return;}
#endif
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
 bool IsBlankChat(ChatThread item){
  if(item==null||item.Title!="新对话"||item.GroupChat||item.SharedRoom!=null)return false;
  if(item==chatThread)return conversation.Count==0&&draft.Text.Length==0&&attached.Count==0;
  return item.Draft!=null&&String.IsNullOrEmpty(item.Draft.text)&&(item.Draft.files==null||item.Draft.files.Length==0)&&
   (item.Draft.turns==null||item.Draft.turns.Length==0);
 }
 Button NewChatLink(bool selected){
#if UNIFIED
  // Room updates must not replace a button being pressed in the same identity.
  if(unifiedNewChat!=null&&(unifiedNewChat.Style!=null)==selected)return unifiedNewChat;
#endif
  var create=ChatNavigation(WalletCopy("新建聊天"),()=>OpenChat(UseUnifiedProjectChatNavigation
   ?CreateChat(generalChat,""):CreateChat(chatScope,chatProject)));
  create.Padding=new Thickness(8,0,8,0);
  if(selected)StyleCurrentNewChat(create,languages);
#if UNIFIED
  unifiedNewChat=create;
#endif
  return create;
 }
 void DrawChatList(){
#if UNIFIED
  unifiedSelectedChat=null;
#endif
  chatList.Children.Clear();
  foreach(var project in projectChatLists.Values)project.Children.Clear();
  if(session==null)return;
  var received=new StackPanel();
  var chats=ChatNavigation(WalletCopy("我的聊天"),async()=>await LoadReceivedDiscussions(received));
  chats.FontWeight=FontWeights.Bold;chats.Foreground=Ink("#10243f");chats.Padding=new Thickness(10,0,0,0);
  chats.ToolTip="受邀讨论";chatList.Children.Add(chats);
  bool activeChat=active==null&&currentView==labels["assistant"];
  var selectedThread=chatThread;
#if UNIFIED
  if(unifiedMessages!=null&&panel.Children.Contains(unifiedMessages))activeChat=false;
  var discussion=panel.Children.OfType<DiscussionView>().FirstOrDefault();
  if(discussion!=null)selectedThread=chatThreads.Find(item=>item.SharedRoom==discussion.Room);
#endif
  bool empty=IsBlankChat(selectedThread);
  var create=NewChatLink(activeChat&&empty&&(!UseUnifiedProjectChatNavigation||chatScope.Equals(generalChat)));
  chatList.Children.Add(create);chatList.Children.Add(received);
  if(UseUnifiedProjectChatNavigation){
   foreach(var project in projectChatLists){
    var scope=project.Key;
    var title=(string)project.Value.Tag;
    var newChat=ChatNavigation(WalletCopy("新建聊天"),()=>OpenChat(CreateChat(scope,title)));
    if(activeChat&&empty&&chatScope.Equals(scope))StyleCurrentNewChat(newChat,languages);
    project.Value.Children.Add(newChat);
   }
  }
#if UNIFIED
  foreach(var item in chatThreads.Where(t=>t.Unified.Project==null&&UnifiedChatAllowed(t)).OrderByDescending(t=>t.Unified.Pinned)){
#else
  foreach(var item in chatThreads){
#endif
   if(IsBlankChat(item))continue;
   var row=new DockPanel();
   var menu=new ContextMenu();
   var rename=new MenuItem{Header="重命名"};
   rename.Click+=(s,e)=>RenameChat(item);
   var remove=new MenuItem{Header="删除"};
   remove.Click+=(s,e)=>{
    if(MessageBox.Show(this,"删除这条对话？","删除对话",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
#if UNIFIED
    if(!UnifiedChatAllowed(item))return;
    RemoveUnifiedChat(item);
    if(chatThread==null&&currentView==labels["assistant"]){OpenUnifiedBlank(unifiedChatIdentity);ChatView();}
    DrawChatList();
#else
    chatThreads.Remove(item);
    if(item==chatThread){SelectChat(chatThreads.LastOrDefault());if(currentView==labels["assistant"])ChatView();}
    else DrawChatList();
#endif
   };
   menu.Items.Add(rename);menu.Items.Add(remove);

   var entry=ChatNavigation((item.GroupChat?"\U0001F465  ":"")+item.Title,()=>OpenChat(item));entry.ToolTip=String.IsNullOrEmpty(item.Project)?"右键管理对话":item.Project;entry.ContextMenu=menu;
#if UNIFIED
   LabelUnifiedChat(item,entry);
#endif
   if(activeChat&&item==selectedThread){
    entry.FontWeight=FontWeights.Bold;entry.Background=Ink("#dceafb");entry.BorderThickness=new Thickness(2,0,0,0);entry.BorderBrush=Ink("#1765e6");
   }
   row.Children.Add(entry);
   StackPanel parent;
   if(UseUnifiedProjectChatNavigation&&!item.Scope.Equals(generalChat)){
    if(projectChatLists.TryGetValue(item.Scope,out parent))parent.Children.Add(row);
   }else chatList.Children.Add(row);
  }
#if UNIFIED
  DrawUnifiedProjects();
#endif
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
#if UNIFIED
  public bool own;
#endif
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
#if UNIFIED
 sealed class DiscussionView:StackPanel {
  public string Room;
 }
 sealed class DiscussionDraft {
  public string Text="",Pending,Request;
 }
 readonly Dictionary<string,DiscussionDraft> discussionDrafts=new Dictionary<string,DiscussionDraft>();
 void OpenDiscussionPrivateChat(CenterSession source,string room,StackPanel view,TextBlock status){
  Func<bool> current=()=>session==source&&currentView==labels["assistant"]&&panel.Children.Contains(view)&&
   active==null&&account==null&&unifiedChatIdentity=="";
  if(!current()){status.Text="请先切回通用版，再使用本人模型。";return;}
  CustomerModelSettings settings;
  try{settings=ReadCustomerModel(source.Id);}catch(Exception){settings=null;}
  if(settings==null){
   status.Text="当前 AI 服务暂不可用。讨论内容未发送。";
   return;
  }
  if(!ConfirmEnterpriseAction("新建本人直连私聊",settings.Model+" · "+CustomerModelEndpoint(settings.Endpoint).Authority+
   "\n只发送你在新私聊中输入的内容，按本人接口计费。讨论、原聊天和附件不会带入，回复不发到讨论。","新建私聊")||!current())return;
  var personal=CreateChat(generalChat,"");
  personal.LinkedDiscussion=room;
  SelectCustomerConnection(source,personal,settings);
  SelectChat(personal);ChatView();
 }
#endif
 async Task OpenReceivedDiscussion(CenterSession source,string room,string invitationReceipt=null){
  if(session!=source)return;
  ShowView(labels["assistant"]);
#if UNIFIED
  if(source==null||session!=source||currentView!=labels["assistant"]||String.IsNullOrEmpty(room))return;
  var previousChat=chatThread;
  SaveUnifiedPosition();
  StopChatDictation();
  var view=new DiscussionView{Room=room,Margin=new Thickness(14)};
  view.Unloaded+=(s,e)=>{if(session==source&&currentView==labels["assistant"])DrawChatList();};
#else
  var view=new StackPanel{Margin=new Thickness(14)};
#endif
  panel.Children.Clear();panel.Children.Add(view);
  var heading=Text("受邀讨论",22,true);
  view.Children.Add(heading);
#if UNIFIED
  DrawChatList();
  var back=Btn("返回聊天",()=>{
   if(session!=source||!panel.Children.Contains(view))return;
   if(UnifiedChatAllowed(previousChat))OpenChat(previousChat);else OpenUnifiedConversations();
  });
  back.Name="DiscussionBack";view.Children.Add(back);
#else
  view.Children.Add(Btn("返回聊天",()=>{panel.Children.Clear();ChatView();}));
#endif
  var ownThread=chatThreads.Find(item=>item.SharedRoom==room);
  if(ownThread!=null)view.Children.Add(Btn("邀请成员",()=>InvitePersonalMember(ownThread)));
#if UNIFIED
  view.Children.Add(UnifiedDiscussionMeetingButton(room));
  var privateStatus=Text(invitationReceipt??"");
  var personal=Btn("新建本人直连私聊",()=>OpenDiscussionPrivateChat(source,room,view,privateStatus));
  personal.Name="DiscussionPrivateChat";personal.IsEnabled=false;
  view.Children.Add(personal);view.Children.Add(privateStatus);
  DiscussionDraft note;
  if(!discussionDrafts.TryGetValue(room,out note))discussionDrafts[room]=note=new DiscussionDraft();
#endif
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
#if UNIFIED
    personal.IsEnabled=true;
#endif
    heading.Text=data.title;
    foreach(var message in data.messages??new ReceivedMessage[0]){
     if(message.seq<=after)throw new InvalidDataException();
     var sender=message.name;
#if UNIFIED
     if(message.own)sender="我";
#endif
     messages.Children.Add(Text(sender+" · "+(message.content??"此消息暂不可用。")));
     after=message.seq;
    }
    more.Visibility=data.more?Visibility.Visible:Visibility.Collapsed;
   }catch(Exception){
    if(session==source&&panel.Children.Contains(view)){
#if UNIFIED
     personal.IsEnabled=false;
#endif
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
#if UNIFIED
  entry.Name="DiscussionDraftText";
  entry.Text=note.Text;
  entry.TextChanged+=(s,e)=>{if(session==source&&panel.Children.Contains(view))note.Text=entry.Text;};
  previous=note.Pending;request=note.Request;
  send.Name="DiscussionSend";send.Content="发送到讨论";
  view.Children.Insert(view.Children.IndexOf(entry),Text("发送到讨论的文字对讨论成员可见，不会调用模型。",13));
#endif
  view.Children.Add(send);
  send.Click+=async(s,e)=>{
   string content=entry.Text.Trim();
   if(session!=source||content.Length==0)return;
   if(content!=previous){previous=content;request=Guid.NewGuid().ToString("N");}
#if UNIFIED
   if(!panel.Children.Contains(view)||!personal.IsEnabled){status.Text="请先重新加载讨论，核对访问权限。";return;}
   note.Pending=previous;note.Request=request;
#endif
   string nonce=request;
   send.IsEnabled=false;
   try{
    await Task.Run(()=>source.ReceivedDiscussions<ReceivedRoom>(new{action="chat_share",chat=room,content,request_id=nonce}));
#if UNIFIED
    if(session==source&&note.Request==nonce){
     if(note.Text.Trim()==content)note.Text="";
     note.Request=note.Pending=null;
    }
#endif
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
#if UNIFIED
  if(IsUnifiedEnterprise(thread)){InviteUnifiedMember(thread);return;}
#endif
  var source=session;
  if(source==null||thread==null||!chatThreads.Contains(thread)||closeAccountDialog!=null)return;
  var invitationId=thread.Id;
#if UNIFIED
  invitationId=thread.InvitationOrigin??thread.Id;
#endif
  var origin=System.Windows.Input.Keyboard.FocusedElement as UIElement;
  StopChatDictation();
  bool traditional=words[0]=="zh-hant",past=false,sending=false;
  Func<string,string,string> tr=(cn,tw)=>traditional?tw:cn;
  var shade=new Grid{Name="PersonalInviteDialog",Background=Ink("#5C152A45")};
  var layout=new DockPanel();
  var header=new StackPanel();
  var footer=new StackPanel();
  Add(layout,header,Dock.Top);Add(layout,footer,Dock.Bottom);
  var form=new StackPanel();
  var viewport=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  layout.Children.Add(viewport);
  var box=new Border{Background=Brushes.White,BorderThickness=new Thickness(1),BorderBrush=Ink("#C8D7E9"),
   Padding=new Thickness(24,20,24,20),CornerRadius=new CornerRadius(12),Child=layout,
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  Action resize=()=>{
   box.Width=Math.Min(430,ActualWidth*.92);
   box.Height=Math.Min(470,ActualHeight*.86);
  };
  resize();shade.SizeChanged+=(s,e)=>resize();shade.Children.Add(box);
  System.Windows.Input.KeyboardNavigation.SetTabNavigation(shade,System.Windows.Input.KeyboardNavigationMode.Cycle);
  var top=new DockPanel{Margin=new Thickness(0,0,0,14)};
  var close=Btn("×",()=>DismissAccountDialog());close.Name="InviteClose";
  close.MinHeight=close.Height=26;close.Width=28;close.Margin=close.Padding=new Thickness(0);
  close.BorderThickness=new Thickness(0);close.FontSize=19;
  System.Windows.Automation.AutomationProperties.SetName(close,tr("关闭","關閉"));
  Add(top,close,Dock.Right);
  var heading=SizedText(tr("邀请加入聊天","邀請加入聊天"),17,true);
  heading.Margin=new Thickness(0);heading.VerticalAlignment=VerticalAlignment.Center;top.Children.Add(heading);header.Children.Add(top);
  var tabs=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(-4,8,-4,6)};
  var emailTab=Btn(tr("对方注册邮箱","對方註冊郵箱"),()=>{});emailTab.Name="InviteEmailTab";
  var historyTab=Btn(tr("历史记录","歷史記錄"),()=>{});historyTab.Name="InviteHistoryTab";
  foreach(var tab in new[]{emailTab,historyTab}){
   tab.Height=36;tab.HorizontalAlignment=HorizontalAlignment.Stretch;tabs.Children.Add(tab);
  }
  header.Children.Add(tabs);
  var emails=new StackPanel{Name="InviteEmailFields"};var historyList=new StackPanel{Name="InviteHistoryList"};
  form.Children.Add(emails);form.Children.Add(historyList);
  var counter=Text("");counter.Name="InviteSelectedCount";counter.Margin=new Thickness(0,4,0,0);footer.Children.Add(counter);
  var notice=Text("");notice.Name="InviteNotice";notice.Margin=new Thickness(0,4,0,0);footer.Children.Add(notice);
  Action<string> say=message=>{
   notice.Text=message;notice.Visibility=message.Length==0?Visibility.Collapsed:Visibility.Visible;
  };
  var send=Primary(tr("发送邀请","發送邀請"),()=>{});send.Name="InviteConfirm";
  send.Margin=new Thickness(0,4,0,0);send.Padding=new Thickness(12,6,12,6);footer.Children.Add(send);
  var tracking=new StackPanel();
  form.Children.Add(new Border{BorderBrush=Ink("#DBE6F3"),BorderThickness=new Thickness(0,1,0,0),Child=tracking,Margin=new Thickness(0,10,0,0)});
  var fields=new List<TextBox>();
  var selection=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  Func<string[]> addresses=()=>past?personalInvites.Where(selection.Contains).ToArray():
   fields.Select(x=>x.Text.Trim().ToLowerInvariant()).Where(x=>x.Length!=0).ToArray();
  Action check=()=>{
   var list=addresses();
   bool duplicate=list.Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=list.Count(x=>x.Length>0);
   bool invalid=list.Any(x=>x.Length>0&&!ValidMemberAddress(x));
   say(duplicate?tr("请移除重复邮箱。","請移除重複郵箱。"):
    invalid?tr("请填写有效的注册邮箱。","請填寫有效的註冊郵箱。"):"");
   counter.Text=tr("已选 ","已選 ")+list.Where(ValidMemberAddress).Distinct(StringComparer.OrdinalIgnoreCase).Count()+" 人";
   send.IsEnabled=!sending&&!duplicate&&list.Length>0&&list.Length<=12&&list.All(ValidMemberAddress);
   send.Background=Ink(send.IsEnabled?"#155bbc":"#f3f7ff");send.Foreground=send.IsEnabled?Brushes.White:Ink("#155bbc");
  };
  Action renderHistory=()=>{
   historyList.Children.Clear();
   selection.IntersectWith(personalInvites);
   if(personalInvites.Count==0){
    var empty=Text(tr("本次登录暂无已确认邀请。请切回「对方注册邮箱」发起邀请。",
                      "本次登入暫無已確認邀請。請切回「對方註冊郵箱」發起邀請。"));
    empty.Margin=new Thickness(0,8,0,8);historyList.Children.Add(empty);
    return;
   }
   foreach(string address in personalInvites){
    var line=new DockPanel{Margin=new Thickness(1,8,1,8)};
    var flag=new CheckBox{IsChecked=selection.Contains(address),VerticalAlignment=VerticalAlignment.Center,Name="InviteHistoryChoice"};
    flag.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'><Border x:Name='Circle' Width='18' Height='18' Background='White' CornerRadius='9' BorderThickness='1' BorderBrush='#7994b8'/><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Circle' Property='BorderThickness' Value='5'/><Setter TargetName='Circle' Property='BorderBrush' Value='#155bbc'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    System.Windows.Automation.AutomationProperties.SetName(flag,tr("选择 ","選擇 ")+address);
    flag.Click+=(s,e)=>{if(flag.IsChecked==true)selection.Add(address);else selection.Remove(address);check();};
    Add(line,flag,Dock.Right);
    line.Children.Add(Text(address));line.MouseLeftButtonUp+=(s,e)=>{
     if(!e.Handled&&!flag.IsMouseOver&&!sending){flag.IsChecked=flag.IsChecked!=true;flag.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    };
    historyList.Children.Add(new Border{Child=line,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ink("#dbe6f3")});
   }
  };
  Action renderStatus=()=>{
   tracking.Children.Clear();
   var title=Text(tr("本次邀请","本次邀請"),15,true);title.Margin=new Thickness(0,10,0,5);tracking.Children.Add(title);
   List<string> previous;
   if(!threadInvites.TryGetValue(invitationId,out previous)||previous.Count==0){
    tracking.Children.Add(Text(tr("本次尚未发送邀请。","本次尚未發送邀請。")));
    return;
   }
   foreach(var address in previous){
    var row=new DockPanel();
    Add(row,Text(tr("已提交","已提交")),Dock.Right);row.Children.Add(Text(address));tracking.Children.Add(row);
   }
  };
  Action<bool> select=historyMode=>{
   if(past!=historyMode)viewport.ScrollToTop();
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
   var local=invitationId.ToString("N");
#if UNIFIED
   // A private title may be derived from the first message. Never publish it with an invite.
   const string topic="受邀讨论";
#else
   var topic=thread.Title;
#endif
   sending=true;send.IsEnabled=tabs.IsEnabled=emails.IsEnabled=historyList.IsEnabled=false;
   say(tr("正在发送邀请…","正在發送邀請…"));
   string message=tr("邀请未确认，请重试。","邀請未確認，請重試。");
   try{
    var result=await Task.Run(()=>source.ReceivedDiscussions<ReceivedRoom>(new{action="personal_invite_many",local_chat=local,title=topic,emails=list}));
    if(!current())return;
    Guid roomId;
    if(result!=null&&!result.unavailable&&Guid.TryParseExact(result.chat,"N",out roomId)&&roomId.ToString("N")==result.chat&&(thread.SharedRoom==null||result.chat==thread.SharedRoom)){
#if UNIFIED
     var room=chatThreads.Find(t=>t.SharedRoom==result.chat);
     if(room==null){
      room=CreateChat(generalChat,"");BindUnifiedChat(room,"");
      room.SharedRoom=result.chat;room.InvitationOrigin=invitationId;room.Title=topic;
     }
     if(thread.SharedRoom==null)thread.LinkedDiscussion=result.chat;
     ApplyMemberLabels(room,result);
#else
     thread.SharedRoom=result.chat;
     ApplyMemberLabels(thread,result);
#endif
     List<string> previous;
     if(!threadInvites.TryGetValue(invitationId,out previous))threadInvites[invitationId]=previous=new List<string>();
     foreach(var address in list)if(!previous.Contains(address))previous.Add(address);
     var recent=list.Concat(personalInvites).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToArray();
     personalInvites.Clear();personalInvites.AddRange(recent);
     renderHistory();renderStatus();DrawChatList();
     message=result.changed?
      tr("已确认 ","已確認 ")+list.Length+tr(" 位邀请对象已获讨论权限。"," 位邀請對象已獲討論權限。"):
      tr("所选对象已获讨论权限，本次没有新增邀请。","所選對象已獲討論權限，本次沒有新增邀請。");
#if UNIFIED
     if(thread.SharedRoom==null){
      DismissAccountDialog();
      if(session==source)await OpenReceivedDiscussion(source,result.chat,message);
     }
#endif
    }
   }catch(CenterSession.Expired){if(current())ForgetAccount();}
   catch(Exception){/* Preserve the draft on a rejected or unavailable request. */}
   finally{if(current()){sending=false;tabs.IsEnabled=emails.IsEnabled=historyList.IsEnabled=true;check();say(message);}}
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
#if UNIFIED
  ClearUnifiedConversations();
  discussionDrafts.Clear();
#endif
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
 static bool HasLocalModel(){
  var dir=ModelPath();
  return File.Exists(Path.Combine(dir,"python.exe"))&&File.Exists(Path.Combine(dir,"offline-chat.py"))&&
   new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(Read("localmodel")).Keys.Any(
    key=>key.EndsWith(".gguf",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(dir,key)));
 }
 static string[] LocalChatTurns(string[] history,string question){
  return history.Concat(new[]{question}).ToArray();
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
   if(proc.ExitCode==74)throw new LocalContextExceededException();
   if(proc.ExitCode==73)throw new LocalIncompleteReplyException(output.Result);
   if(proc.ExitCode!=0||String.IsNullOrWhiteSpace(output.Result))throw new InvalidDataException();
   return output.Result;
  }
 }
 sealed class LocalContextExceededException:Exception{}
 sealed class LocalIncompleteReplyException:Exception{
  internal readonly string Reply;
  internal LocalIncompleteReplyException(string reply){Reply=reply;}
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
 static readonly Lazy<FontFamily> ChatMessageTypeface=
  new Lazy<FontFamily>(()=>new FontFamily(NativeTypeface.Source+", Segoe UI Emoji"));
 static TextBlock ChatMessageText(string value){
  var text=Text(value);
  text.FontFamily=ChatMessageTypeface.Value;
  text.FontSize=14;
  text.LineHeight=21;
  return text;
 }
 void AppendChatMessages(int start){
  for(int i=start;i<conversation.Count;i++){
   if(String.IsNullOrEmpty(displayed[i]))continue;
   bool mine=i%2==0;
#if UNIFIED
   if(IsUnifiedEnterprise(chatThread))mine=chatThread.Unified.Own[i];
#endif
   if(!mine)history.Children.Add(ChatMark(32));
   var bubble=new Border{CornerRadius=new CornerRadius(14),Background=mine?Ink("#e9f1ff"):Brushes.White,
    Padding=new Thickness(10,3,10,3),Margin=new Thickness(0,4,0,8),MaxWidth=530,
    HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left,Child=ChatMessageText(displayed[i])};
#if UNIFIED
   string usage;
   if(!mine&&chatThread!=null&&chatThread.Unified.TurnUsage!=null&&chatThread.Unified.TurnUsage.TryGetValue(i,out usage)){
    bubble.ToolTip=usage;
    System.Windows.Automation.AutomationProperties.SetHelpText(bubble.Child,usage);
   }
#endif
   history.Children.Add(bubble);
  }
 }
 void DrawMessages(){
  history.Children.Clear();
  AppendChatMessages(0);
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
#if UNIFIED
   var greeting=EnterpriseAccountText("今天想做什么？");
   var prompt=EnterpriseAccountText("说说你的目标，或者发一段文字，一起整理需求。");
#else
   var greeting=words[0]=="zh-hant"?"今天想做什麼？":"今天想做什么？";
   var prompt=words[0]=="zh-hant"?"說說你的目標，或者發一段文字，一起整理需求。":"说说你的目标，或者发一段文字，一起整理需求。";
#endif
   var greet=Text(greeting,28,true);greet.FontSize=18.3;greet.Margin=new Thickness(4,6,4,7);intro.Children.Add(greet);
   intro.Children.Add(Text(prompt));
   header.Children.Add(intro);
  }
 }
 async Task ChatSend(){
  var original=draft.Text;
  if(dictation!=null||thinking)return;
#if UNIFIED
  if(openingUnifiedThread!=null||!UnifiedChatAllowed(chatThread))return;
  if(HandleGoalShortcut(original))return;
  if(!IsUnifiedEnterprise(chatThread)&&chatThread.Unified.CustomerModel!=null){await SendCustomerChat(original);return;}
   if(HasDirectEmployeeFiles(chatThread)){await SendUnifiedEnterprise(original);return;}
#endif
  if(String.IsNullOrWhiteSpace(original)&&attached.Count==0)return;
#if UNIFIED
  if(IsUnifiedEnterprise(chatThread)){await SendUnifiedEnterprise(original);return;}
  if(chatThread.Unified.Pro!=null){await SendPro(original);return;}
  if(!chatThread.Unified.LocalComputeExplicit){
   chatHint.Text=EnterpriseAccountText("平台直连暂不可用。草稿已保留。");
   return;
  }
#endif
  await SendLocalChat(original);
 }

 async Task SendLocalChat(string original,string openingCaption=null){
  if(thinking)return;
  if(!HasLocalModel()){chatHint.Text="本机未安装离线模型，草稿已保留。";return;}
  var epoch=chatEpoch;
  try{
   var files=openingCaption==null?attached.ToArray():new string[0];
   if(files.Any(name=>!name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))){
    chatHint.Text="本机模型只支持文字。请移除非文本附件后再发送。";return;
   }
#if UNIFIED
   var localTurns=chatThread.Unified.LocalTurns;
   var historySnapshot=localTurns.ToArray();
#else
   var historySnapshot=conversation.ToArray();
#endif
   thinking=true;submit.IsEnabled=false;draft.IsReadOnly=true;
   chatHint.Text="正在本机生成回答…";
   var input=await Task.Run(()=>{
    var text=new StringBuilder(original);
    foreach(var name in files){
     using(var reader=new StreamReader(name,new UTF8Encoding(false,true)))
      text.Append('\n').Append(reader.ReadToEnd());
    }
    return text.ToString();
   });
   if(epoch!=chatEpoch)return;
   if(String.IsNullOrWhiteSpace(input)){chatHint.Text="请输入正文或添加文字附件。草稿已保留。";return;}
   var turns=await Task.Run(()=>LocalChatTurns(historySnapshot,input));
   if(epoch!=chatEpoch)return;
   var answer=await Task.Run(()=>Respond(turns));
   if(epoch!=chatEpoch)return;
   displayed.Add(openingCaption??(original+String.Concat(files.Select(f=>"\n[附件："+Path.GetFileName(f)+"]"))));
   displayed.Add(answer);
   conversation.Add(input);conversation.Add(answer);
   if(openingCaption==null){draft.Clear();attached.Clear();}
   thinking=false;
#if UNIFIED
   localTurns.Add(input);localTurns.Add(answer);
   chatThread.Unified.MessageTime=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
   if(chatThread.Title=="新对话")chatThread.Title=UnifiedSummary(displayed[0]);
#endif
   if(currentView==labels["assistant"]&&active==null){
    DrawChatList();ChatView();
   }
  }catch(LocalIncompleteReplyException error){
   if(epoch==chatEpoch){
    chatHint.Text="本机模型达到本轮输出边界。草稿和附件已保留。";
    if(!String.IsNullOrEmpty(error.Reply))chatHint.Text+="\n\n"+error.Reply;
   }
  }catch(LocalContextExceededException){
   if(epoch==chatEpoch)chatHint.Text="本轮正文、附件和历史超出本机模型上下文容量。草稿已保留，请缩短本轮内容或另开对话。";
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
  public TextBox Input;
  public string Caption,PreviousHint,RunningHint,OriginalText;
  public readonly StringBuilder Transcript=new StringBuilder();
  public int Epoch;
  public int SelectionStart,SelectionLength;
  public double ButtonWidth;
  public bool SendWasEnabled,SeparateWords,Stopping;
 }
 ChatDictation dictation;
 bool ChatDictationScope(ChatDictation run){
  return session==run.Owner&&chatThread==run.Thread&&chatEpoch==run.Epoch&&run.Input==draft&&
   run.Button.IsLoaded&&draft.IsLoaded&&currentView==labels["assistant"];
 }
 void AddChatDictationText(ChatDictation run,string words){
  if(dictation!=run||!ChatDictationScope(run)||String.IsNullOrWhiteSpace(words))return;
  if(run.SeparateWords&&run.Transcript.Length>0&&!Char.IsWhiteSpace(run.Transcript[run.Transcript.Length-1])&&!Char.IsWhiteSpace(words[0]))
   run.Transcript.Append(' ');
  run.Transcript.Append(words);
 }
 void ReviewChatDictation(ChatDictation run,bool traditional){
  if(!ChatDictationScope(run)||thinking||draft.IsReadOnly)return;
  if(draft.Text!=run.OriginalText){
   run.Hint.Text=traditional?"草稿已變更，未插入聽寫文字。":"草稿已变更，未插入听写文字。";
   return;
  }
  if(run.Transcript.Length==0){
   run.Hint.Text=traditional?"沒有辨識到可插入的文字。":"没有识别到可插入的文字。";
   return;
  }
  string title=traditional?"校對聽寫文字":"校对听写文字";
  var form=new StackPanel{Margin=new Thickness(18)};
  var review=new Window{Title=title,Owner=this,Content=form,ShowInTaskbar=false,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,
   Width=Math.Min(540,SystemParameters.WorkArea.Width),MaxHeight=SystemParameters.WorkArea.Height,FlowDirection=FlowDirection};
  var text=new TextBox{Text=run.Transcript.ToString(),MinHeight=80,MaxHeight=200,AcceptsReturn=true,
   TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  System.Windows.Automation.AutomationProperties.SetName(text,title);
  form.Children.Add(text);
  var controls=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
  var cancel=Btn("取消",()=>review.DialogResult=false);cancel.IsCancel=true;controls.Children.Add(cancel);
  var insert=Primary("插入草稿",()=>{
   if(ChatDictationScope(run)&&!thinking&&!draft.IsReadOnly&&draft.Text==run.OriginalText&&!String.IsNullOrWhiteSpace(text.Text))
    review.DialogResult=true;
  });
  insert.IsEnabled=!String.IsNullOrWhiteSpace(text.Text);
  text.TextChanged+=(s,e)=>insert.IsEnabled=!String.IsNullOrWhiteSpace(text.Text);
  controls.Children.Add(insert);form.Children.Add(controls);
  RoutedEventHandler unloaded=(s,e)=>{if(review.IsVisible)review.Close();};
  run.Button.Unloaded+=unloaded;
  review.Loaded+=(s,e)=>{text.Focus();text.CaretIndex=text.Text.Length;};
  try{
   if(review.ShowDialog()==true&&ChatDictationScope(run)&&!thinking&&!draft.IsReadOnly&&draft.Text==run.OriginalText){
    draft.Select(run.SelectionStart,run.SelectionLength);
    draft.SelectedText=text.Text;
    draft.Select(run.SelectionStart+text.Text.Length,0);
    draft.Focus();
   }
  }finally{run.Button.Unloaded-=unloaded;text.Clear();}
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
  if(dictation!=null){
   var pending=dictation;
   if(!ChatDictationScope(pending)||pending.Stopping){StopChatDictation();return;}
   pending.Stopping=true;
   pending.Button.Content=traditional?"取消聽寫":"取消听写";
   pending.Button.ToolTip=pending.Button.Content;
   System.Windows.Automation.AutomationProperties.SetName(pending.Button,(string)pending.Button.Content);
   try{pending.Engine.RecognizeAsyncStop();}
   catch(Exception){StopChatDictation(traditional?"無法結束聽寫，草稿已保留。":"无法结束听写，草稿已保留。");}
   return;
  }
  if(thinking||draft.IsReadOnly||!button.IsLoaded||currentView!=labels["assistant"])return;
  var run=new ChatDictation{Owner=session,Thread=chatThread,Epoch=chatEpoch,Button=button,Send=send,Hint=hint,Input=draft,
   OriginalText=draft.Text,SelectionStart=draft.SelectionStart,SelectionLength=draft.SelectionLength,
   Caption=caption,PreviousHint=hint.Text,ButtonWidth=button.Width,SendWasEnabled=send.IsEnabled,
   RunningHint=traditional?"正在本機聽寫。停止後可先校對，再插入草稿。":"正在本机听写。停止后可先校对，再插入草稿。"};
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
     bool review=run.Stopping&&result.Error==null&&!result.Cancelled&&ChatDictationScope(run);
     StopChatDictation(result.Error==null?null:traditional?"本機聽寫已中斷，請檢查麥克風。":"本机听写已中断，请检查麦克风。");
     if(review)ReviewChatDictation(run,traditional);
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
#if UNIFIED
  Func<bool> keep=UnifiedScreenLifetime(thread);
  DesktopSkydive.Show(this,authorized,traditional,()=>{if(authorized())ShowFreefallScreenView(origin,traditional,keep);});
#else
  DesktopSkydive.Show(this,authorized,traditional,()=>{if(authorized())ShowFreefallScreenView(origin,traditional,authorized);});
#endif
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
  bool paused=false;
  var grant=Primary(tr("授权看屏","授權看屏"),()=>{});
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
#if UNIFIED
  var mic=Btn(tr("语音指令","語音指令"),()=>{});
  var screenOwner=session;
  var screenThread=chatThread;
  bool personal=screenThread!=null&&!IsUnifiedEnterprise(screenThread)&&account==null&&unifiedChatIdentity=="";
  string screenQuestionDraft="";
  Window screenQuestionWindow=null;
  System.Threading.CancellationTokenSource screenQuestionRequest=null;
  var screenAsk=Btn(tr("客户接口提问","客戶介面提問"),()=>{});
  screenAsk.Name="ScreenCustomerQuestion";
  if(personal)controls.Children.Add(screenAsk);
  string pendingProgram=null;
  mic.Name="ScreenVoiceCommand";
  controls.Children.Insert(0,mic);
#endif
  Action discard=()=>{
#if UNIFIED
   pendingProgram=null;
   mic.IsEnabled=!running&&!reading;
#endif
   if(actions!=null)actions.Stop();
   actions=null;step=null;confirmed=false;confirm.IsEnabled=false;executeBefore=0;
  };
#if UNIFIED
  Action stopAssistSpeech=null;
  FrameworkElement controlPage=null;
  RoutedEventHandler pageLeft=null;
#endif
  Action dropControl=()=>{
#if UNIFIED
   if(controlPage!=null){controlPage.Unloaded-=pageLeft;controlPage=null;}
   if(stopAssistSpeech!=null)stopAssistSpeech();
   controlTarget=null;
   if(screenQuestionRequest!=null)screenQuestionRequest.Cancel();
   if(screenQuestionWindow!=null&&screenQuestionWindow.IsVisible)screenQuestionWindow.Close();
   screenQuestionDraft="";
#endif
   discard();controlTarget=null;returnCapture=false;operation.IsChecked=false;commands.Visibility=Visibility.Collapsed;
   command.Clear();result.Text="";
   if(viewer!=null&&!paused)status.Text=tr("看屏已设为只读。","看屏已設為唯讀。");
  };
  Action invalidateView=()=>{
   var stale=previewLifetime;
   previewLifetime=new System.Threading.CancellationTokenSource();
   stale.Cancel();stale.Dispose();
   image.Source=null;verified=null;verifiedAt=DateTime.MinValue;operation.IsEnabled=false;
   next=DateTime.MinValue;
   if(controlTarget!=null||confirmed||actions!=null)dropControl();
  };
#if UNIFIED
  Action pauseAssist=()=>{
   if(!current()||viewer==null||paused)return;
   paused=true;timer.Stop();viewer.CancelFrame();last=null;
   invalidateView();
   grant.Content=tr("继续看屏","繼續看屏");
   status.Text=tr("已暂停，继续后需重新授权操作。","已暫停，繼續後需重新授權操作。");
  };
  pageLeft=(s,e)=>{if(s==controlPage)dropControl();};
#endif
  operation.Checked+=(s,e)=>{
   if(paused){operation.IsChecked=false;return;}
   if(!current()||viewer==null||!bound(verified)||DateTime.UtcNow-verifiedAt>TimeSpan.FromSeconds(15)){
    dropControl();status.Text=tr("请先回到目标窗口并取得画面。","請先回到目標視窗並取得畫面。");return;
   }
   controlTarget=verified;commands.Visibility=Visibility.Visible;
#if UNIFIED
   controlPage=panel.Children.Count==0?null:panel.Children[0] as FrameworkElement;
   if(controlPage==null||!controlPage.IsLoaded){dropControl();return;}
   controlPage.Unloaded+=pageLeft;
   mic.IsEnabled=true;
#endif
  };
  operation.Unchecked+=(s,e)=>{if(controlTarget!=null)dropControl();};
#if UNIFIED
  Action openTextFile=()=>{
   if(!current()||operation.IsChecked!=true||!bound(controlTarget)||reading||running||confirmed)return;
   var originalTarget=controlTarget;
   timer.Stop();invalidateView();
   bool stopped=false;
   Func<bool> mayEdit=()=>current()&&bound(originalTarget)&&UnifiedChatAllowed(chatThread);
   try{
    var pick=new Microsoft.Win32.OpenFileDialog{Title="打开文件",CheckFileExists=true,
        Filter="文本或 Markdown 文件|*.txt;*.md",Multiselect=false,DereferenceLinks=false};
    if(pick.ShowDialog(win)!=true||!mayEdit())return;
    var file=UnifiedTextFile.Open(pick.FileName);
    if(mayEdit())CreateScopedAssistEditor(win,file,mayEdit,pauseAssist,()=>{
     stopped=true;
     if(viewer!=null){viewer.Dispose();viewer=null;}
     status.Text=tr("协助已停止。","協助已停止。");
    }).ShowDialog();
   }catch(UnauthorizedAccessException){
    status.Text="请选择有权编辑的本机文本文件。";
   }catch(Exception){
    status.Text="未能打开文件，请检查文件类型、编码和占用状态。";
   }finally{
    if(stopped){if(screenDialog==win)win.Close();}
    else if(current()&&viewer!=null&&!paused)timer.Start();
   }
  };
  var openFile=Btn(tr("打开文件","開啟檔案"),openTextFile);
  openFile.Name="ScreenOpenFile";controls.Children.Add(openFile);
  screenAsk.Click+=async(s,e)=>{
   var target=controlTarget;
   Func<bool> valid=()=>personal&&screenOwner!=null&&session==screenOwner&&chatThread==screenThread&&
    account==null&&unifiedChatIdentity==""&&current()&&!paused&&operation.IsChecked==true&&
    !reading&&!running&&!confirmed&&same(controlTarget,target)&&bound(target);
   if(!valid()||reading||running||confirmed||screenQuestionRequest!=null||screenQuestionWindow!=null)return;
   stopAssistSpeech();discard();
   var selected=CurrentMediaCustomerModel(screenOwner,screenThread);
   var reviewContent=new DockPanel{Margin=new Thickness(16)};
   var review=new Window{Owner=win,Title=tr("客户接口提问","客戶介面提問"),Content=reviewContent,Width=440,Height=330,
    MinWidth=380,MinHeight=260,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
   string destination=selected==null?tr("此对话暂无已授权的直连模型，问题不会发送。","此對話暫無已授權的直連模型，問題不會傳送。"):
    selected.Model+"\n"+
    CustomerModelEndpoint(selected.Endpoint).GetLeftPart(UriPartial.Path);
   var info=Text(destination+"\n"+tr("只发送确认的问题文字。窗口画面和操作内容保留在本机。费用由客户接口计算。",
    "只傳送確認的問題文字。視窗畫面和操作內容保留在本機。費用由客戶介面計算。"),14);
   info.TextWrapping=TextWrapping.Wrap;Add(reviewContent,info,Dock.Top);
   var choices=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
   var editor=new TextBox{Name="ScreenCustomerPrompt",Text=screenQuestionDraft,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,8,0,8)};
   var send=Btn(tr("确认发送","確認傳送"),()=>{review.DialogResult=true;});
   Action refresh=()=>send.IsEnabled=selected!=null&&!String.IsNullOrWhiteSpace(editor.Text);
   editor.TextChanged+=(sender,args)=>refresh();refresh();
   choices.Children.Add(Btn(tr("取消","取消"),()=>{review.DialogResult=false;}));
   choices.Children.Add(send);Add(reviewContent,choices,Dock.Bottom);reviewContent.Children.Add(editor);
   bool approved;
   screenQuestionWindow=review;
   try{approved=review.ShowDialog()==true;}finally{screenQuestionWindow=null;}
   if(!valid())return;
   screenQuestionDraft=editor.Text;
   if(!approved||selected==null||String.IsNullOrWhiteSpace(screenQuestionDraft))return;
   var request=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(previewLifetime.Token);
   screenQuestionRequest=request;screenAsk.IsEnabled=false;
   result.Text=tr("正在请求客户接口…","正在請求客戶介面…");
   try{
    var reply=await RequestPersonalScreenCustomerReply(screenOwner,screenThread,selected,screenQuestionDraft,valid,request.Token);
    if(valid()&&!request.IsCancellationRequested)result.Text=reply;
   }catch(OperationCanceledException){
    if(valid()&&!request.IsCancellationRequested)result.Text=tr("客户连接已变化，请重新确认。","客戶連線已變更，請重新確認。");
   }catch(Exception){
    if(valid()&&!request.IsCancellationRequested)result.Text=tr("客户接口结果未确认，问题已保留。","客戶介面結果未確認，問題已保留。");
   }finally{
    if(screenQuestionRequest==request)screenQuestionRequest=null;
    request.Dispose();
    if(current())screenAsk.IsEnabled=true;
   }
  };
  stopAssistSpeech=BindDictation(command,mic,prepare,null,spoken=>{
   if(!current()||operation.IsChecked!=true||!bound(controlTarget)){
    dropControl();return true;
   }
   if(CancelAssistCommand(spoken)){
    stopAssistSpeech();discard();command.Clear();
    result.Text=tr("已取消操作。","已取消操作。");return true;
   }
   var stop=ScreenStopRequest(spoken);
   if(stop=="停止协助"){win.Close();return true;}
   if(stop=="暂停协助"){pauseAssist();return true;}
   if(spoken=="打开文件"||spoken=="编辑文件"){openTextFile();return true;}
   if(AssistProgram(spoken)!=null){
    stopAssistSpeech();command.Text=spoken;
    prepare.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return true;
   }
   if(spoken=="准备操作"||spoken=="準備操作"){
    stopAssistSpeech();
    prepare.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return true;
   }
   // Voice can prepare an action, never authorize execution.
   if(ManualAssistConfirmation(spoken)){
    stopAssistSpeech();
    result.Text=String.IsNullOrWhiteSpace(command.Text)?
     tr("请先输入指令，再点准备操作。","請先輸入指令，再點準備操作。"):
     tr("请点准备操作，核对后手动确认。","請點準備操作，核對後手動確認。");
    return true;
   }
   return false;
  },()=>{StopChatDictation();discard();},notice=>result.Text=notice);
#endif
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
#if UNIFIED
   if(request=="打开文件"||request=="编辑文件"){openTextFile();return;}
   stopAssistSpeech();
   if(AssistProgram(request)!=null){
    discard();pendingProgram=request;confirm.IsEnabled=true;
    executeBefore=System.Diagnostics.Stopwatch.GetTimestamp()+12L*System.Diagnostics.Stopwatch.Frequency;
    result.Text=request+tr(" · 请在 12 秒内确认，打开后仅看屏。"," · 請在 12 秒內確認，開啟後僅看屏。");
    return;
   }
#endif
   discard();reading=true;prepare.IsEnabled=false;
#if UNIFIED
   mic.IsEnabled=false;
#endif
   result.Text=tr("正在核对当前窗口。","正在核對目前視窗。");
   try{
    var candidate=new EnterpriseWindowActions(target.Handle);
    actions=candidate;
    var readToken=previewLifetime.Token;
    string inventory=await Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(target.Handle,target.Pid,
     readToken)&&!readToken.IsCancellationRequested?candidate.Read():"");
    if(!current()||operation.IsChecked!=true||!same(controlTarget,target)||actions!=candidate||!bound(target))return;
#if UNIFIED
    var plan=ScreenFieldStep(inventory,request)??ScreenNavigationStep(inventory,ScreenCommandText(request));
#else
    var plan=ScreenFieldStep(inventory,request)??ScreenNavigationStep(inventory,request);
#endif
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
   }finally{reading=false;prepare.IsEnabled=true;
#if UNIFIED
    mic.IsEnabled=true;
#endif
   }
  };
  confirm.Click+=(s,e)=>{
   if(!current()||operation.IsChecked!=true||!bound(controlTarget)||confirmed||running)return;
#if UNIFIED
   if(pendingProgram!=null){
    var start=AssistStartInfo(pendingProgram);
    if(start==null||pendingProgram!=command.Text.Trim()||System.Diagnostics.Stopwatch.GetTimestamp()>=executeBefore){
     discard();result.Text=tr("请重新准备操作。","請重新準備操作。");return;
    }
    dropControl();
    try{
     using(var launched=System.Diagnostics.Process.Start(start)){
      if(launched==null)throw new InvalidOperationException();
     }
     status.Text=tr("已请求打开应用 · 只读","已要求開啟應用程式 · 唯讀");
    }catch(Exception){status.Text=tr("无法打开应用，请检查是否已安装。","無法開啟應用程式，請檢查是否已安裝。");}
    return;
   }
#endif
   if(step==null||actions==null)return;
#if UNIFIED
   stopAssistSpeech();mic.IsEnabled=false;
#endif
   confirmed=true;confirm.IsEnabled=false;
   executeBefore=System.Diagnostics.Stopwatch.GetTimestamp()+12L*System.Diagnostics.Stopwatch.Frequency;
   result.Text=tr("请在 12 秒内切回同一窗口。","請在 12 秒內切回同一視窗。");
  };
  bool available=File.Exists(exe);
  status.Text=available?tr("尚未授权看屏。","尚未授權看屏。"):
   tr("本机缺少 Freefall 组件。","本機缺少 Freefall 元件。");
  grant.IsEnabled=available;
  grant.Click+=(s,e)=>{
   if(!current())return;
#if UNIFIED
   if(viewer!=null&&!paused){pauseAssist();return;}
#else
   if(viewer!=null)return;
#endif
   if(!File.Exists(exe)){
    grant.IsEnabled=false;status.Text=tr("本机缺少 Freefall 组件。","本機缺少 Freefall 元件。");return;
   }
   if(viewer==null)viewer=new FreefallWindowBridge(exe);
#if UNIFIED
   paused=false;
   grant.Content=tr("暂停看屏","暫停看屏");
#else
   grant.IsEnabled=false;
#endif
   status.Text=tr("切换到要查看的窗口。","切換到要查看的視窗。");
   timer.Start();
  };
  line.Children.Add(grant);
  line.Children.Add(operation);
  line.Children.Add(Btn(tr("停止看屏","停止看屏"),()=>win.Close()));
  timer.Tick+=async(s,e)=>{
   if(!current()){win.Close();return;}
   if(paused)return;
   var target=WindowPicker.Foreground();
   var assistHandle=new System.Windows.Interop.WindowInteropHelper(win).Handle;
   var rawForeground=WindowPicker.ForegroundHandle();
#if UNIFIED
   if(screenQuestionWindow!=null&&rawForeground==new System.Windows.Interop.WindowInteropHelper(screenQuestionWindow).Handle)return;
#endif
   if((verified!=null&&!bound(verified))||
      (rawForeground!=assistHandle&&((last!=null&&!same(target,last))||
       (verified!=null&&!same(target,verified))||(controlTarget!=null&&!same(target,controlTarget)))))invalidateView();
#if UNIFIED
   if(pendingProgram!=null&&System.Diagnostics.Stopwatch.GetTimestamp()>=executeBefore){
    discard();result.Text=tr("确认已超时，请重新准备。","確認已逾時，請重新準備。");
   }
#endif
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
#if UNIFIED
     mic.IsEnabled=true;
#endif
    }
    if(!current()||paused||activeToken.IsCancellationRequested)return;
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
  RoutedEventHandler leave=(s,e)=>{
   if(screenDialog!=win)return;
#if UNIFIED
   if(viewer!=null&&current()){dropControl();return;}
#endif
   win.Close();
  };
  win.Closed+=(s,e)=>{timer.Stop();previewLifetime.Cancel();previewLifetime.Dispose();dropControl();verified=null;image.Source=null;if(viewer!=null)viewer.Dispose();
   origin.Unloaded-=leave;if(screenDialog==win)screenDialog=null;};
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;win.Close();}};
  screenDialog=win;origin.Unloaded+=leave;win.Show();
 }

#if UNIFIED
 void FitChatTools(DockPanel row){
  var keys=new Dictionary<string,string>{
   {"ScreenAssist","屏幕协助（短）"},{"ChatMeeting","会议通话（短）"},
   {"ChatInvite","邀请成员（短）"},{"ChatVoiceDictation","语音输入（短）"}};
  var captions=new Dictionary<Button,string>();
  double full=0;
  foreach(var button in row.Children.OfType<Button>()){
   if(keys.ContainsKey(button.Name)){
    string caption=(string)button.Content;
    captions.Add(button,caption);
    button.ToolTip=caption;
    System.Windows.Automation.AutomationProperties.SetName(button,caption);
   }
   button.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
   full+=button.DesiredSize.Width;
  }
  row.SizeChanged+=(s,e)=>{
   foreach(var pair in captions){
    if(dictation!=null&&dictation.Button==pair.Key)continue;
    pair.Key.Content=row.ActualWidth<full?EnterpriseAccountText(keys[pair.Key.Name]):pair.Value;
   }
  };
 }
#endif
 void ChatView(){
#if UNIFIED
  enterpriseLanguageIndex=Math.Max(0,languages.SelectedIndex);
#else
  StopScreenView();
#endif
  StopChatDictation();
  if(session!=null&&chatThread==null)SwitchChat(null);
  panel.Children.Clear();
  bool traditional=words[0]=="zh-hant";
  var body=new DockPanel{Margin=new Thickness(16,14,16,0)};
  var frame=new Border{Background=Brushes.White,BorderThickness=new Thickness(1),BorderBrush=Ink("#d9e3ef"),CornerRadius=new CornerRadius(18),Child=body};
#if UNIFIED
  body.Margin=new Thickness(16,14,16,6);
#else
  frame.MaxHeight=633;
#endif
  frame.SetBinding(HeightProperty,new System.Windows.Data.Binding("ViewportHeight"){Source=scroll});
#if UNIFIED
  unifiedChatHost=null;
  if(IsUnifiedEnterprise(chatThread)){
   unifiedChatHost=new Grid();unifiedChatHost.Children.Add(frame);panel.Children.Add(unifiedChatHost);
  }else
#endif
  panel.Children.Add(frame);
  var bar=new DockPanel{LastChildFill=false};
  var mark=ChatMark(29);mark.Margin=new Thickness(5,6.5,5,6.5);Add(bar,mark,Dock.Left);
#if UNIFIED
  bool personalSource=chatThread!=null&&session!=null&&UnifiedChatAllowed(chatThread)&&!IsUnifiedEnterprise(chatThread);
  bool platformSelected=personalSource&&chatThread.Unified.CustomerModel==null&&chatThread.Unified.Pro!=null;
  bool freeSelected=personalSource&&chatThread.Unified.LocalComputeExplicit&&
   chatThread.Unified.Pro==null&&chatThread.Unified.CustomerModel==null&&HasLocalModel();
  var pro=ChatPill(EnterpriseAccountText("超能力 Pro"),ShowPro);
  pro.Name="ProOpen";
#else
  var pro=ChatPill("超能力 Pro",()=>ShowView(labels["benefits"]),true);
#endif
  pro.Margin=new Thickness(4,5,10.4,4);pro.Padding=new Thickness(12.3,5,12.3,5);pro.MinHeight=33;
  Add(bar,pro,Dock.Right);
  var free=ChatPill("免费算力",()=>{
   if(thinking)return;
#if UNIFIED
   if(!PersonalComputeAvailable())return;
   chatThread.Unified.LocalComputeExplicit=HasLocalModel();
   chatThread.Unified.Pro=null;
   if(chatThread.Unified.CustomerModel!=null){SwitchCustomerDraft(chatThread,null);ChatView();}
   else ChatView();
#endif
   bool available=HasLocalModel();
   chatHint.Text=available?"本机文本模型 · 不消耗平台 Token":"本机未安装离线模型，免费算力不可用。草稿已保留。";
#if UNIFIED
   chatHint.Text=EnterpriseAccountText(chatHint.Text);
#endif
  });
#if UNIFIED
  free.Content=(freeSelected?"✓ ":"")+EnterpriseAccountText("免费算力");
  if(freeSelected){free.Background=Ink("#0759c7");free.Foreground=Brushes.White;}
#endif
  free.Name="FreeCompute";Add(bar,free,Dock.Right);
#if UNIFIED
  if(chatThread!=null&&chatThread.LinkedDiscussion!=null){
   var source=session;var room=chatThread.LinkedDiscussion;
   var discussion=Btn("进入讨论",async()=>await OpenReceivedDiscussion(source,room));
   discussion.Name="OpenLinkedDiscussion";Add(bar,discussion,Dock.Right);
  }
#endif
#if UNIFIED
  if(chatThread!=null&&(chatThread.Unified.Room!=null||chatThread.Title!="新对话")){
   var title=Text(UnifiedDisplayTitle(chatThread),16,true);
#else
  if(chatThread!=null&&chatThread.Title!="新对话"){
   var title=Text(chatThread.Title,16,true);
#endif
   title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
   title.ToolTip=title.Text;Add(bar,title,Dock.Left);
  }
  Add(body,bar,Dock.Top);
  if(!chatScope.Equals(generalChat)){
   var context=new DockPanel();
   Add(context,Btn("切回通用对话",()=>{SwitchChat(null);ChatView();}),Dock.Right);
   context.Children.Add(Text("当前项目 · "+chatProject,14,true));
   Add(body,context,Dock.Top);
  }
  var bottom=new StackPanel{Margin=new Thickness(0,8,0,12)};
#if UNIFIED
  bottom.Margin=new Thickness(0,8,0,0);
#endif
  chatHint=Text(thinking?"正在本机生成回答…":HasLocalModel()?"本机文本模型 · Qwen2.5 · 对话不会上传":"本机未安装离线模型，当前可编辑草稿。",13);
#if UNIFIED
  chatHint.Text=EnterpriseAccountText(chatHint.Text);
  if(chatThread!=null&&chatThread.Unified.Pro!=null){
   thinking=draft.IsReadOnly=chatThread.Unified.Busy;
   chatHint.Text=thinking?EnterpriseAccountText("正在等待 Pro 回复…"):ProDraftHint(chatThread);
  }
   if(chatThread!=null&&chatThread.Unified.CustomerModel!=null)RenderCustomerChatHint(chatThread);
#endif
  chatHint.Margin=new Thickness(2,0,2,6);
  bottom.Children.Add(chatHint);
  var actions=new WrapPanel{Margin=new Thickness(0,0,0,7)};
  int actionIndex=0;
  foreach(string name in new[]{"改功能","加功能","开发新工具","开发新系统"}){
   string k=name;
#if UNIFIED
   string caption=EnterpriseAccountText(k);
#else
   string caption=k;
#endif
   var action=ChatPill(caption,async()=>{
    if(thinking)return;
#if UNIFIED
    await OpenCustomerGuidedConversation(k,caption);
#else
    draft.Text=caption+(words[0].StartsWith("zh")?"：":": ")+draft.Text;draft.Focus();draft.CaretIndex=draft.Text.Length;
#endif
   });
   action.Name="ChatAction"+(++actionIndex);
   action.Padding=new Thickness(13,5,13,5);
   actions.Children.Add(action);
  }
  Action showAttachments=()=>{
#if UNIFIED
   if(IsUnifiedEnterprise(chatThread)){ShowUnifiedAttachments(chatThread);return;}
    if(chatThread!=null&&chatThread.Unified.CustomerModel!=null){PickCustomerChatFiles(chatThread);return;}
#endif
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
#if UNIFIED
   var customerSelection=chatThread==null||IsUnifiedEnterprise(chatThread)?null:chatThread.Unified.CustomerModel;
   if(customerSelection!=null){
    foreach(var file in customerSelection.Files){
     string item=file;
     bottom.Children.Add(Btn("发往客户接口："+Path.GetFileName(item)+"   ×",()=>{
      if(!thinking){customerSelection.Files.Remove(item);customerSelection.ReusedFiles.Remove(item);ChatView();}
     }));
    }
   }
#endif
  foreach(string file in attached){
    string item=file;
    string caption=Path.GetFileName(item)+"   ×";
#if UNIFIED
    if(customerSelection!=null)caption="本机附件，不转发："+caption;
#endif
    bottom.Children.Add(Btn(caption,()=>{if(!thinking){attached.Remove(item);ChatView();}}));
  }
  var compose=new DockPanel{LastChildFill=false,Margin=new Thickness(0,5,0,0)};
  Action addLocalText=()=>{
   if(thinking)return;
   var picker=new Microsoft.Win32.OpenFileDialog{Filter=traditional?"本機文字|*.txt":"本机文本|*.txt",Multiselect=true};
#if UNIFIED
   picker.Filter=EnterpriseAccountText("本机文本")+"|*.txt";
#endif
   if(picker.ShowDialog(this)==true){
    foreach(var path in picker.FileNames)if(!attached.Contains(path)&&attached.Count<3)attached.Add(path);
    ChatView();
   }
  };
  var attachmentsMenu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.Top,
   Background=Brushes.White,Foreground=Ink("#193452"),BorderBrush=Ink("#d9e3ef"),Padding=new Thickness(4)};
  var uploadItem=new MenuItem{Header=traditional?"加入附件":"添加附件"};
  uploadItem.Click+=(s,e)=>showAttachments();
  var textItem=new MenuItem{Header=traditional?"加入本機文字":"添加本机文本"};
  textItem.Click+=(s,e)=>addLocalText();
  attachmentsMenu.Items.Add(uploadItem);
  attachmentsMenu.Items.Add(textItem);
#if UNIFIED
  if(!traditional){
   uploadItem.Header=EnterpriseAccountText("添加附件");
   textItem.Header=EnterpriseAccountText("添加本机文本");
  }
   if(customerSelection!=null){
    attachmentsMenu.Items.Remove(textItem);
    if(customerSelection.UsedFiles.Count!=0){
     var attachOptions=new MenuItem{Header=uploadItem.Header};
     attachmentsMenu.Items.Remove(uploadItem);
     uploadItem.Header=traditional?"選擇新附件":"选择新附件";
     attachOptions.Items.Add(uploadItem);
     var usedItem=new MenuItem{Header="重新选择已用附件"};
     usedItem.Click+=(s,e)=>PickUsedCustomerChatFiles(chatThread);
     attachOptions.Items.Add(usedItem);
     attachmentsMenu.Items.Insert(0,attachOptions);
    }
   }else if(IsUnifiedEnterprise(chatThread))attachmentsMenu.Items.Remove(textItem);
   else{
    attachmentsMenu.Items.Remove(textItem);
    var attachOptions=new MenuItem{Header=uploadItem.Header};
    var shareItem=new MenuItem{Header=traditional?"會話附件":"会话附件"};
    shareItem.Click+=(s,e)=>showAttachments();
    attachOptions.Items.Add(textItem);
    attachOptions.Items.Add(shareItem);
    attachmentsMenu.Items.Remove(uploadItem);
    attachmentsMenu.Items.Insert(0,attachOptions);
   }
#endif
  var add=ChatPill("＋",()=>{if(!thinking)attachmentsMenu.IsOpen=true;});
  attachmentsMenu.PlacementTarget=add;
  add.ToolTip=traditional?"加入附件":"添加附件";
#if UNIFIED
  if(!traditional)add.ToolTip=EnterpriseAccountText("添加附件");
  var attachmentButtonBackground=add.Background;
  attachmentsMenu.Opened+=(s,e)=>add.Background=Ink("#e0edff");
  attachmentsMenu.Closed+=(s,e)=>add.Background=attachmentButtonBackground;
#endif
  System.Windows.Automation.AutomationProperties.SetName(add,(string)add.ToolTip);
  Add(compose,add,Dock.Left);
#if !UNIFIED
  Func<string,Button> unavailable=caption=>{
   var feature=ChatPill(caption,()=>{});feature.IsEnabled=false;feature.Cursor=System.Windows.Input.Cursors.Arrow;feature.Foreground=Ink("#0759c7");
   feature.ToolTip="当前未接入此服务";ToolTipService.SetShowOnDisabled(feature,true);return feature;
  };
#endif
  Button screen=null;
#if UNIFIED
  screen=ChatPill(MeetingText("看屏协助"),()=>ShowUnifiedScreen(screen,traditional));
#else
  screen=ChatPill(traditional?"看屏協助":"看屏协助",()=>ShowScreenView(screen,traditional));
#endif
  screen.Name="ScreenAssist";screen.IsEnabled=session!=null&&chatThread!=null;
  Add(compose,screen,Dock.Left);
#if UNIFIED
  if(!IsUnifiedEnterprise(chatThread)||chatThread.Unified.Owner)
#endif
  if(session!=null){
   var invite=ChatPill(traditional?"邀請成員":"邀请成员",InvitePersonalMember);
#if UNIFIED
   if(!traditional)invite.Content=InvitationText("邀请成员");
   invite.Name="ChatInvite";
#endif
   Add(compose,invite,Dock.Left);
  }
  Add(compose,ChatPill("@ AI",()=>{if(!draft.IsReadOnly){draft.SelectedText="@ AI ";draft.CaretIndex=draft.SelectionStart+draft.SelectionLength;draft.Focus();}}),Dock.Left);
  submit=ChatPill(traditional?"傳送":"发送",async()=>await ChatSend(),true);submit.IsEnabled=!thinking;Add(compose,submit,Dock.Right);
#if UNIFIED
  submit.Name="ChatSend";
  if(!traditional)submit.Content=MeetingText("发送");
  if(personalSource&&PrivateProChat(chatThread)){
   var selected=platformSelected?chatThread.Unified.Pro.Model.title:null;
   var caption=traditional?"選模型":"选模型";
   var chooseModel=ChatPill(caption,ShowPro);
   chooseModel.Name="ChatSelectCloudModel";
   if(!String.IsNullOrEmpty(selected)){
    chooseModel.Content=new TextBlock{Text=selected,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=100};
    chooseModel.ToolTip=caption+" · "+selected+" · 服务待接通";
   }
   System.Windows.Automation.AutomationProperties.SetName(chooseModel,
       String.IsNullOrEmpty(selected)?caption:caption+" · "+selected);
   Add(compose,chooseModel,Dock.Right);
  }
  Add(compose,UnifiedMeetingButton(traditional),Dock.Right);
#else
  Add(compose,unavailable(traditional?"會議通話":"会议通话"),Dock.Right);
#endif
  string voiceCaption=traditional?"語音轉文字":"语音转文字";
#if UNIFIED
  if(!traditional)voiceCaption=EnterpriseAccountText("语音转文字");
#endif
  var voice=ChatPill(voiceCaption,()=>{});voice.Name="ChatVoiceDictation";voice.ToolTip=voiceCaption;voice.Foreground=Ink("#0759c7");
  System.Windows.Automation.AutomationProperties.SetName(voice,voiceCaption);
  var voiceSend=submit;var voiceHint=chatHint;
  voice.Click+=(s,e)=>ToggleChatDictation(voice,voiceSend,voiceHint,voiceCaption,traditional);
  voice.Unloaded+=(s,e)=>{if(dictation!=null&&dictation.Button==voice)StopChatDictation();};
  Add(compose,voice,Dock.Right);
  foreach(Button action in compose.Children){action.Template=ChatToolButton;action.MinHeight=action.Height=26;action.Padding=new Thickness(7,1,7,1);action.Margin=new Thickness(3,0,3,0);}
  add.Width=29;add.Margin=new Thickness(1,0,3,0);
  submit.Width=49;submit.Margin=new Thickness(3,0,0,0);
#if UNIFIED
  foreach(Button action in compose.Children){
   var spacing=action.Margin;
   action.Margin=new Thickness(spacing.Left,3,spacing.Right,3);
  }
#endif
#if UNIFIED
  if(!words[0].StartsWith("zh")){
   submit.Width=Double.NaN;submit.MinWidth=49;
   FitChatTools(compose);
  }
#endif
  var old=draft.Parent as Panel;if(old!=null)old.Children.Remove(draft);
  StyleChatInput(draft);
  draft.Height=61;draft.Margin=new Thickness(2,2,2,4);draft.BorderBrush=Ink("#91acf6");
  draft.ToolTip="给玄钧AI新发消息";
  var inputArea=new Grid();inputArea.Children.Add(draft);
#if UNIFIED
  // Discover the actions registered by this conversation, then invoke their original handlers.
  var availableActions=new MenuItem{Header=traditional?"本頁可用操作":"本页可用操作"};
  attachmentsMenu.Items.Add(new Separator());
  attachmentsMenu.Items.Add(availableActions);
  attachmentsMenu.Opened+=(s,e)=>{
   availableActions.Items.Clear();
   if(CustomerChatActive(session,chatThread)){
    var goals=new MenuItem{Header=traditional?"本人目標與蜂群  /goal  /swarm":"本人目标与蜂群  /goal  /swarm",Name="ChatGoals"};
    goals.Click+=(sender,args)=>HandleGoalShortcut("/");
    availableActions.Items.Add(goals);
   }
   var captions=new HashSet<string>(StringComparer.CurrentCulture);
   var pageButtons=bar.Children.OfType<Button>().Concat(actions.Children.OfType<Button>())
    .Concat(compose.Children.OfType<Button>())
    .Concat(bottom.Children.OfType<DockPanel>().SelectMany(row=>row.Children.OfType<Button>())).Distinct();
   foreach(var action in pageButtons){
    var target=action;
    if(target==add||target==submit||!target.IsVisible||!target.IsEnabled)continue;
    var caption=System.Windows.Automation.AutomationProperties.GetName(target);
    if(String.IsNullOrWhiteSpace(caption))caption=target.Content as string;
    if(String.IsNullOrWhiteSpace(caption)||!captions.Add(caption))continue;
    var choice=new MenuItem{Header=caption};
    choice.Click+=(sender,args)=>{
     if(target.IsLoaded&&target.IsVisible&&target.IsEnabled&&!thinking)
      target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,target));
    };
    availableActions.Items.Add(choice);
   }
   availableActions.IsEnabled=availableActions.Items.Count!=0;
  };
  add.ToolTip=traditional?"附件與本頁操作":"附件与本页操作";
  System.Windows.Automation.AutomationProperties.SetName(add,(string)add.ToolTip);
  var keyboardSend=submit;
  bool composingChatText=false;
  System.Windows.Input.TextCompositionManager.AddPreviewTextInputStartHandler(inputArea,(s,e)=>composingChatText=true);
  System.Windows.Input.TextCompositionManager.AddPreviewTextInputUpdateHandler(inputArea,(s,e)=>composingChatText=true);
  System.Windows.Input.TextCompositionManager.AddPreviewTextInputHandler(inputArea,(s,e)=>composingChatText=false);
  inputArea.LostKeyboardFocus+=(s,e)=>composingChatText=false;
  inputArea.PreviewKeyDown+=(s,e)=>{
   var key=e.Key==System.Windows.Input.Key.System?e.SystemKey:e.Key;
   var modifiers=System.Windows.Input.Keyboard.Modifiers;
   if(key==System.Windows.Input.Key.Enter&&draft.IsKeyboardFocused&&!composingChatText){
    if(modifiers==System.Windows.Input.ModifierKeys.Shift){
     if(draft.IsReadOnly)return;
     int start=draft.SelectionStart;
     draft.SelectedText=Environment.NewLine;
     draft.CaretIndex=start+Environment.NewLine.Length;
     e.Handled=true;
    }else if(modifiers==System.Windows.Input.ModifierKeys.None){
     e.Handled=true;
     if(!e.IsRepeat&&!thinking&&!draft.IsReadOnly&&submit==keyboardSend&&keyboardSend.IsLoaded&&keyboardSend.IsEnabled)
      keyboardSend.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,keyboardSend));
    }
    return;
   }
   if(key!=System.Windows.Input.Key.OemQuestion||
      modifiers!=System.Windows.Input.ModifierKeys.Alt||thinking)return;
   e.Handled=true;attachmentsMenu.IsOpen=true;
  };
  AddUnifiedSender(bottom);
#endif
  var hint=Text(traditional?"給玄鈞AI新發訊息":"给玄钧AI新发消息",14);hint.Margin=new Thickness(18,12,0,0);hint.VerticalAlignment=VerticalAlignment.Top;hint.IsHitTestVisible=false;
#if UNIFIED
  if(!traditional)hint.Text=EnterpriseAccountText("给玄钧AI新发消息");
  draft.ToolTip=hint.Text;
#endif
  var hintStyle=new Style(typeof(TextBlock));
  hintStyle.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));
  var empty=new DataTrigger{Binding=new System.Windows.Data.Binding("Text"){Source=draft},Value=""};
  empty.Setters.Add(new Setter(VisibilityProperty,Visibility.Visible));hintStyle.Triggers.Add(empty);
  hint.Style=hintStyle;inputArea.Children.Add(hint);
#if UNIFIED
  var composerContent=new StackPanel();
  composerContent.Children.Add(inputArea);
  composerContent.Children.Add(compose);
  bottom.Children.Add(new Border{Name="UnifiedConversationComposer",Background=Ink("#eff5ff"),
   CornerRadius=new CornerRadius(16),Padding=new Thickness(4),Child=composerContent});
#else
  bottom.Children.Add(inputArea);
  bottom.Children.Add(compose);
#endif
  Add(body,bottom,Dock.Bottom);
  history=new StackPanel{Margin=new Thickness(8,14,1,0)};
  var messages=new ScrollViewer{Content=history,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  body.Children.Add(messages);DrawMessages();
#if UNIFIED
  RestoreUnifiedPosition(messages);
  BindUnifiedMedia(chatThread,draft);
#else
  messages.Loaded+=(s,e)=>messages.ScrollToEnd();
#endif
 }
}
