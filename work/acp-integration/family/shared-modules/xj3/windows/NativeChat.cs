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
   case "无法读取所选文件，请重新选择。":return "無法讀取所選檔案，請重新選擇。";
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
#if UNIFIED
  if(HasUnassignedFiles(item)||item.Unified.CustomerModel!=null&&item.Unified.CustomerModel.Files.Count!=0)return false;
#endif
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
 readonly HashSet<Guid> unconfirmedInvites=new HashSet<Guid>();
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
  var close=Btn("×",()=>{if(!sending)DismissAccountDialog();});close.Name="InviteClose";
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
   bool uncertain=unconfirmedInvites.Contains(invitationId);
   if(sending)tracking.Children.Add(Text(tr("正在发送邀请…","正在發送邀請…")));
   else if(uncertain)tracking.Children.Add(Text(tr("邀请未确认，请重试。","邀請未確認，請重試。")));
   List<string> previous;
   if(!threadInvites.TryGetValue(invitationId,out previous)||previous.Count==0){
    if(!sending&&!uncertain)tracking.Children.Add(Text(tr("本次尚未发送邀请。","本次尚未發送邀請。")));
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
   sending=true;close.IsEnabled=send.IsEnabled=tabs.IsEnabled=emails.IsEnabled=historyList.IsEnabled=false;
   unconfirmedInvites.Add(invitationId);
   renderStatus();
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
     unconfirmedInvites.Remove(invitationId);
     renderHistory();DrawChatList();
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
   finally{if(current()){sending=false;close.IsEnabled=tabs.IsEnabled=emails.IsEnabled=historyList.IsEnabled=true;renderStatus();check();say(message);}}
  };
  closeAccountDialog=()=>{
   layers.Children.Remove(shade);layers.Children[0].IsEnabled=true;closeAccountDialog=null;
   if(session==source&&origin!=null&&origin.IsVisible&&origin.IsEnabled)origin.Focus();
  };
  shade.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;if(!sending)DismissAccountDialog();}};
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
  personalInvites.Clear();threadInvites.Clear();unconfirmedInvites.Clear();
  chatThreads.Clear();chatThread=null;chatScope=generalChat;chatProject="";ClearChatView();DrawChatList();
 }
 void ClearChatView(){
  StopScreenView();
  StopChatDictation();
  chatEpoch++;conversation.Clear();displayed.Clear();attached.Clear();draft.Clear();thinking=false;draft.IsReadOnly=false;
  if(history!=null)history.Children.Clear();
  var panel=history as MessageHistoryPanel;
  if(panel!=null)panel.Owner=null;
 }
 static string ModelPath(){return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local-ai");}
#if !UNIFIED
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
#endif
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
 sealed class MessageHistoryPanel : StackPanel {
  internal ChatThread Owner;
  internal string Language;
 }
 sealed class CommittedChatBubble : Border {}
 void AppendChatMessages(int start){
  for(int i=start;i<conversation.Count;i++){
   if(String.IsNullOrEmpty(displayed[i]))continue;
   bool mine=i%2==0;
#if UNIFIED
   if(IsUnifiedEnterprise(chatThread))mine=chatThread.Unified.Own[i];
#endif
   if(!mine)history.Children.Add(ChatMark(32));
   var bubble=new CommittedChatBubble{CornerRadius=new CornerRadius(14),Background=mine?Ink("#e9f1ff"):Brushes.White,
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
 void DrawMessages(){RefreshMessageRows(history as MessageHistoryPanel);}
 void RefreshMessageRows(MessageHistoryPanel previous){
  var panel=history as MessageHistoryPanel;
  int keep=0,children=0;
  if(panel!=null&&previous!=null&&previous.Owner==chatThread&&previous.Language==words[0]){
   // A stream preview is not a committed row. Reuse only the unchanged prefix.
   if(previous.Children.Count>0&&previous.Children[0] is DockPanel)previous.Children.RemoveAt(0);
   for(;keep<conversation.Count;keep++){
    if(String.IsNullOrEmpty(displayed[keep]))continue;
    bool mine=keep%2==0;
#if UNIFIED
    if(IsUnifiedEnterprise(chatThread))mine=chatThread.Unified.Own[keep];
#endif
    int at=children+(mine?0:1);
    if(at>=previous.Children.Count||(!mine&&!(previous.Children[children] is Image)))break;
    var row=previous.Children[at] as CommittedChatBubble;
    if(row==null||(row.HorizontalAlignment==HorizontalAlignment.Right)!=mine||
       ((TextBlock)row.Child).Text!=displayed[keep])break;
#if UNIFIED
    string usage=null;
    if(!mine&&chatThread!=null&&chatThread.Unified.TurnUsage!=null)chatThread.Unified.TurnUsage.TryGetValue(keep,out usage);
    if(!Object.Equals(row.ToolTip,usage))break;
#endif
    children=at+1;
   }
  }
  if(panel!=null){
   panel.Owner=chatThread;panel.Language=words[0];
   if(previous!=panel&&children>0){
    var prefix=previous.Children.Cast<UIElement>().Take(children).ToArray();
    previous.Children.RemoveRange(0,children);
    foreach(var child in prefix)panel.Children.Add(child);
   }
  }
  if(history.Children.Count>children)history.Children.RemoveRange(children,history.Children.Count-children);
  AppendChatMessages(keep);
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
#else
   var greeting=words[0]=="zh-hant"?"今天想做什麼？":"今天想做什么？";
   var prompt=words[0]=="zh-hant"?"說說你的目標，或者發一段文字，一起整理需求。":"说说你的目标，或者发一段文字，一起整理需求。";
#endif
   var greet=Text(greeting,28,true);greet.FontSize=18.3;greet.Margin=new Thickness(4,6,4,7);intro.Children.Add(greet);
#if !UNIFIED
   intro.Children.Add(Text(prompt));
#endif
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
#if UNIFIED
  if(String.IsNullOrWhiteSpace(original)&&attached.Count==0&&!HasUnassignedFiles(chatThread))return;
  if(IsUnifiedEnterprise(chatThread)){await SendUnifiedEnterprise(original);return;}
  if(chatThread.Unified.Pro!=null){await SendPro(original);return;}
  chatHint.Text=EnterpriseAccountText("请先选择模型。草稿和附件已保留。");
  if(CustomerChatActive(session,chatThread))ShowDirectModels();
#else
  if(String.IsNullOrWhiteSpace(original)&&attached.Count==0)return;
  await SendLocalChat(original);
#endif
 }

#if !UNIFIED
 Task SendLocalChat(string original,string openingCaption=null){
  return SendLocalChatTurn(original,openingCaption,()=>true);
 }
 async Task SendLocalChatTurn(string original,string openingCaption,Func<bool> stillCurrent){
  if(thinking)return;
  if(!HasLocalModel()){chatHint.Text="本机未安装离线模型，草稿已保留。";return;}
  var epoch=chatEpoch;
  try{
   var files=openingCaption==null?attached.ToArray():new string[0];
   if(files.Any(name=>!name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))){
    chatHint.Text="本机模型只支持文字。请移除非文本附件后再发送。";return;
   }
   var historySnapshot=conversation.ToArray();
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
   if(epoch!=chatEpoch||!stillCurrent())return;
   if(String.IsNullOrWhiteSpace(input)){chatHint.Text="请输入正文或添加文字附件。草稿已保留。";return;}
   var turns=await Task.Run(()=>LocalChatTurns(historySnapshot,input));
   if(epoch!=chatEpoch||!stillCurrent())return;
   var answer=await Task.Run(()=>Respond(turns));
   if(epoch!=chatEpoch||!stillCurrent())return;
   displayed.Add(openingCaption??(original+String.Concat(files.Select(f=>"\n[附件："+Path.GetFileName(f)+"]"))));
   displayed.Add(answer);
   conversation.Add(input);conversation.Add(answer);
   if(openingCaption==null){draft.Clear();attached.Clear();}
   thinking=false;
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
#endif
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
#if UNIFIED
 static readonly ControlTemplate ChatSubmenuTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'>
 <Grid>
  <Border x:Name='Face' Background='Transparent' CornerRadius='6' Padding='{TemplateBinding Padding}'>
   <DockPanel LastChildFill='True'>
    <Path DockPanel.Dock='Right' Margin='10,0,0,0' VerticalAlignment='Center' Width='5' Height='8'
     Stretch='Uniform' Stroke='{TemplateBinding Foreground}' StrokeThickness='1.3' Data='M 0,0 L 3,4 L 0,8'/>
    <ContentPresenter ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/>
   </DockPanel>
  </Border>
  <Popup x:Name='PART_Popup' Placement='Right' PlacementTarget='{Binding RelativeSource={RelativeSource TemplatedParent}}'
   IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}' AllowsTransparency='True' Focusable='False'>
   <Border Background='White' BorderBrush='#d9e3ef' BorderThickness='1' CornerRadius='8' Padding='4'>
    <ScrollViewer CanContentScroll='True' HorizontalScrollBarVisibility='Disabled' VerticalScrollBarVisibility='Auto'>
     <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/>
    </ScrollViewer>
   </Border>
  </Popup>
 </Grid>
 <ControlTemplate.Triggers>
  <Trigger Property='IsHighlighted' Value='True'>
   <Setter TargetName='Face' Property='Background' Value='#e7f0ff'/>
  </Trigger>
  <Trigger Property='IsSubmenuOpen' Value='True'>
   <Setter TargetName='Face' Property='Background' Value='#e7f0ff'/>
  </Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");

 static void StyleChatMenuItem(MenuItem item,bool submenu=false){
  item.Template=submenu?ChatSubmenuTemplate:UnifiedAccountMenuItem;
  item.Padding=new Thickness(10,6,10,6);
 }
#endif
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
#if UNIFIED
  public PaidSpeech Engine;
  public Func<bool> Authorized;
#else
  public SpeechRecognitionEngine Engine;
#endif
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
  public bool SendWasEnabled,Stopping;
#if !UNIFIED
  public bool SeparateWords;
#endif
 }
 ChatDictation dictation;
 bool ChatDictationScope(ChatDictation run){
#if UNIFIED
  if(run.Authorized==null||!run.Authorized())return false;
#endif
  return session==run.Owner&&chatThread==run.Thread&&chatEpoch==run.Epoch&&run.Input==draft&&
   run.Button.IsLoaded&&draft.IsLoaded&&currentView==labels["assistant"];
 }
 void AddChatDictationText(ChatDictation run,string words){
  if(dictation!=run||!ChatDictationScope(run)||String.IsNullOrWhiteSpace(words))return;
#if !UNIFIED
  if(run.SeparateWords&&run.Transcript.Length>0&&!Char.IsWhiteSpace(run.Transcript[run.Transcript.Length-1])&&!Char.IsWhiteSpace(words[0]))
   run.Transcript.Append(' ');
#endif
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
#if UNIFIED
  var guard=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
  guard.Tick+=(s,e)=>{if(review.IsVisible&&!ChatDictationScope(run))review.Close();};
  guard.Start();
#endif
  try{
   if(review.ShowDialog()==true&&ChatDictationScope(run)&&!thinking&&!draft.IsReadOnly&&draft.Text==run.OriginalText){
    draft.Select(run.SelectionStart,run.SelectionLength);
    draft.SelectedText=text.Text;
    draft.Select(run.SelectionStart+text.Text.Length,0);
    draft.Focus();
   }
  }finally{
#if UNIFIED
   guard.Stop();
#endif
   run.Button.Unloaded-=unloaded;text.Clear();}
 }
 void StopChatDictation(string notice=null){
  var run=dictation;
  if(run==null)return;
  // Invalidate dispatcher work before cancelling the audio source or clearing the draft.
  dictation=null;
  Closing-=StopChatDictationOnClose;
  if(run.Engine!=null){
#if !UNIFIED
   try{run.Engine.RecognizeAsyncCancel();}catch(Exception error){Trace.WriteLine(error.GetType().Name);}
#endif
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
   try{
#if UNIFIED
    if(pending.Engine==null){StopChatDictation();return;}
    pending.Engine.Finish(()=>{
     if(dictation!=pending)return;
     bool review=ChatDictationScope(pending);
     StopChatDictation();
     if(review)ReviewChatDictation(pending,traditional);
    });
#else
    pending.Engine.RecognizeAsyncStop();
#endif
   }
   catch(Exception){StopChatDictation(traditional?"無法結束聽寫，草稿已保留。":"无法结束听写，草稿已保留。");}
   return;
  }
  if(thinking||draft.IsReadOnly||!button.IsLoaded||currentView!=labels["assistant"])return;
  var run=new ChatDictation{Owner=session,Thread=chatThread,Epoch=chatEpoch,Button=button,Send=send,Hint=hint,Input=draft,
   OriginalText=draft.Text,SelectionStart=draft.SelectionStart,SelectionLength=draft.SelectionLength,
   Caption=caption,PreviousHint=hint.Text,ButtonWidth=button.Width,SendWasEnabled=send.IsEnabled,
#if UNIFIED
   RunningHint=traditional?"正在聽寫。停止後可先校對，再插入草稿。":"正在听写。停止后可先校对，再插入草稿。"};
  try{
   var member=account;
   var thread=run.Thread;
   var model=thread==null?null:thread.Unified.CustomerModel;
   var region=unifiedChatIdentity;
   run.Authorized=()=>account==member&&region==unifiedChatIdentity&&
    (thread==null||UnifiedChatAllowed(thread)&&thread.Unified.CustomerModel==model);
   if(!ChatDictationScope(run))return;
   dictation=run;Closing+=StopChatDictationOnClose;
   Func<bool> current=()=>dictation==run&&ChatDictationScope(run);
   var speech=StartPaidSpeech(current,value=>AddChatDictationText(run,value),message=>{
    if(dictation==run)StopChatDictation(ChatDictationScope(run)?message:null);
   });
   if(!current()||speech==null){
    if(dictation==run)StopChatDictation();
    if(speech!=null)speech.Dispose();
    return;
   }
   run.Engine=speech;
#else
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
#endif
   string stop=traditional?"停止聽寫":"停止听写";
   if(button.ActualWidth>0)button.Width=button.ActualWidth;
   button.Content=stop;button.ToolTip=stop;
   System.Windows.Automation.AutomationProperties.SetName(button,stop);
   send.IsEnabled=false;hint.Text=run.RunningHint;
#if !UNIFIED
   engine.RecognizeAsync(RecognizeMode.Multiple);
#endif
  }catch{
#if UNIFIED
   string error=traditional?"無法啟動聽寫，草稿已保留。":"无法启动听写，草稿已保留。";
#else
   string error=traditional?"無法啟動本機聽寫，請檢查麥克風與 Windows 語音設定。":"无法启动本机听写，请检查麦克风及 Windows 语音设置。";
#endif
   if(dictation==run)StopChatDictation(error);else hint.Text=error;
  }
 }
 Window screenDialog;
 void StopScreenView(){if(screenDialog!=null)screenDialog.Close();}
 void ShowScreenView(Button origin,bool traditional){
  if(screenDialog!=null){screenDialog.Activate();return;}
  var owner=session;var thread=chatThread;var epoch=chatEpoch;
  if(owner==null||thread==null||!origin.IsLoaded)return;
  Func<bool> authorized=()=>session==owner&&chatThread==thread&&chatEpoch==epoch&&
   origin.IsLoaded&&currentView==labels["assistant"];
#if UNIFIED
  Func<bool> scope=UnifiedScreenLifetime(thread);
  Func<bool> active=authorized;
  authorized=()=>active()&&scope();
  DesktopSkydive.Show(this,authorized,traditional,window=>screenDialog=window,()=>OpenVisionPanel(authorized));
#else
  DesktopSkydive.Show(this,authorized,traditional,window=>screenDialog=window);
#endif
 }

#if UNIFIED
 void OpenVisionPanel(Func<bool> authorized){
  if(!authorized()||screenDialog!=null)return;
  StopChatDictation();
  var scope=VisionScope();
  if(scope!=null&&!scope())return;
  var panel=new VisionPanel(this,()=>authorized()&&(scope==null||scope()),scope==null?null:VisionDestination());
  screenDialog=panel.Dialog;
  try{panel.Dialog.ShowDialog();}
  finally{
   panel.Dispose();
   if(screenDialog==panel.Dialog)screenDialog=null;
  }
 }

 sealed class VisionPanel:IDisposable {
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern bool SetForegroundWindow(IntPtr window);
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern IntPtr GetForegroundWindow();
  internal readonly Window Dialog;
  readonly Workspace owner;
  readonly Func<bool> authorized;
  readonly bool modelAvailable;
  readonly TextBlock status=Text("先选择一个窗口。仅在提问时将该窗口的画面和问题发送到所选模型。");
  readonly TextBlock selected=Text("未选择窗口",14,true);
  readonly TextBlock suggestion=Text("");
  readonly TextBlock usage=Text("",13);
  readonly TextBlock pendingSpeech=Text("",13);
  readonly StackPanel priorReplies=new StackPanel();
  string replyToKeep;
  readonly Queue<string> speechQueue=new Queue<string>();
  volatile int speechEpoch;
  readonly TextBox input=new TextBox{MinHeight=54,MaxHeight=120,AcceptsReturn=true,
   TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8)};
  readonly Image preview=new Image{MaxHeight=210,Stretch=Stretch.Uniform};
  readonly CheckBox localScroll=new CheckBox{Content="允许语音直接滚动所选窗口",Margin=new Thickness(4,6,4,6)};
  readonly CheckBox voiceQuestions=new CheckBox{Content="允许连续语音提问并逐句发送所选窗口画面",Margin=new Thickness(4,6,4,6)};
  readonly Button pick,ask,listen,pause,cancel,confirm;
  readonly System.Windows.Threading.DispatcherTimer watch=new System.Windows.Threading.DispatcherTimer{
   Interval=TimeSpan.FromMilliseconds(300)};
  VisionWindowCapture.Target target;
  VisionVoice voice;
  readonly CheckBox spokenApproval=new CheckBox{Content="允许朗读本次预览口令确认点击或输入",Margin=new Thickness(4,6,4,6)};
  string approvalPhrase;
  System.Threading.CancellationTokenSource request;
  volatile VisionReply proposal;
  byte[] digest;
  bool paused,disposed,acting,askingModel;

  internal VisionPanel(Workspace owner,Func<bool> authorized,string destination){
   this.owner=owner;this.authorized=authorized;
   modelAvailable=!String.IsNullOrWhiteSpace(destination);
   Dialog=new Window{Owner=owner,Title="内置看屏协助",Width=460,Height=Math.Min(720,SystemParameters.WorkArea.Height*.9),
    MinWidth=350,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
    Background=Brushes.White,Language=owner.Language,FlowDirection=owner.FlowDirection};
   var frame=new DockPanel{Margin=new Thickness(15)};
   var controls=new WrapPanel();
   listen=Btn("开启语音",ToggleVoice);
   pause=Btn("暂停",()=>Pause(!paused));
   cancel=Btn("取消本次",()=>Interrupt("已取消本次操作。"));
   controls.Children.Add(listen);controls.Children.Add(pause);controls.Children.Add(cancel);
   controls.Children.Add(Btn("停止协助",Dialog.Close));
   Add(frame,controls,Dock.Bottom);
   var body=new StackPanel();
   frame.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
   body.Children.Add(Text(modelAvailable?destination:"当前话题未连接可用的看屏模型",15,true));
   if(!modelAvailable){
    status.Text="未发送画面或语音。语音滚动也需要本话题的转写模型。";
    var thread=owner.chatThread;
    if(thread!=null&&!IsUnifiedEnterprise(thread)&&owner.PrivateProChat(thread)&&owner.CustomerChatActive(owner.session,thread)){
     body.Children.Add(owner.Primary("返回对话选模型",()=>{
      if(disposed||!authorized()||owner.chatThread!=thread)return;
      Dialog.Close();
      owner.Dispatcher.BeginInvoke(new Action(()=>{
       if(authorized()&&owner.chatThread==thread&&owner.CustomerChatActive(owner.session,thread))owner.ShowDirectModels();
      }));
     }));
    }
   }
   body.Children.Add(selected);
   pick=Btn("选择窗口",Pick);
   body.Children.Add(pick);
   body.Children.Add(localScroll);
   localScroll.Unchecked+=(s,e)=>{
    if(voiceQuestions.IsChecked!=true)StopVoice();
    Interrupt("已关闭直接滚动。");
   };
   localScroll.Checked+=(s,e)=>Paint();
   if(modelAvailable){
    body.Children.Add(voiceQuestions);
    body.Children.Add(spokenApproval);
    spokenApproval.Unchecked+=(s,e)=>Interrupt("已关闭语音确认。");
    voiceQuestions.Checked+=(s,e)=>{
     StopVoice();
     Interrupt("请核对所选窗口和模型，再开启语音。");
    };
    voiceQuestions.Unchecked+=(s,e)=>{
     spokenApproval.IsChecked=false;
     StopVoice();
     Interrupt("语音已关闭，不再发送画面。");
    };
   }
   body.Children.Add(Text("语音按本话题所选算力转写并归账，滚动在本机执行。可说暂停协助、取消或停止协助。暂停后关闭收音。",13));
   body.Children.Add(Text(modelAvailable?
    "每次提问发送所选窗口的一帧画面，按所选模型计量。点击和输入默认手动确认。开启语音确认后，请先核对位置和内容。":
    "如需分析画面或操作其他控件，请先在对话中选择支持图片的模型。",13));
   if(modelAvailable)body.Children.Add(input);
   ask=owner.Primary("发送画面并提问",()=>Ask(input.Text));
   if(modelAvailable)body.Children.Add(ask);
   body.Children.Add(status);body.Children.Add(usage);body.Children.Add(pendingSpeech);body.Children.Add(preview);
   body.Children.Add(suggestion);
   confirm=owner.Primary("确认执行本次操作",Execute);
   body.Children.Add(confirm);
   body.Children.Add(priorReplies);
   System.Windows.Automation.AutomationProperties.SetName(input,"本次看屏问题");
   System.Windows.Automation.AutomationProperties.SetName(preview,"所选窗口画面");
   System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
   Dialog.Content=frame;
   Dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;Dialog.Close();}};
   Dialog.Closed+=(s,e)=>Dispose();
   input.TextChanged+=(s,e)=>{
    if(proposal!=null)Interrupt("问题已编辑，原预览已失效。");
    else Paint();
   };
   watch.Tick+=(s,e)=>{
    if(!authorized()){Dialog.Close();return;}
    if(target!=null&&!VisionWindowCapture.IsCurrent(target)){
     StopVoice();ClearReplies();target=null;paused=false;
     localScroll.IsChecked=false;voiceQuestions.IsChecked=false;
     selected.Text="请重新选择窗口";
     Interrupt("窗口已关闭或身份已变化，协助已中止。");
    }
   };
   Dialog.Loaded+=(s,e)=>watch.Start();
   Paint();
  }
  bool Current(){return !disposed&&Dialog.IsVisible&&authorized()&&target!=null&&VisionWindowCapture.IsCurrent(target);}
  void Paint(){
   bool ready=target!=null&&!paused&&request==null;
   pick.IsEnabled=request==null&&!paused;
   input.IsReadOnly=request!=null;
   ask.IsEnabled=ready&&speechQueue.Count==0&&!String.IsNullOrWhiteSpace(input.Text);
   confirm.Visibility=proposal==null?Visibility.Collapsed:Visibility.Visible;
   confirm.IsEnabled=ready&&proposal!=null;
   cancel.IsEnabled=request!=null||proposal!=null||speechQueue.Count!=0;
   cancel.Content=speechQueue.Count==0?"取消本次":"取消全部";
   pendingSpeech.Visibility=speechQueue.Count==0?Visibility.Collapsed:Visibility.Visible;
   pendingSpeech.Text=speechQueue.Count==0?"":"还有 "+speechQueue.Count+" 条语音指令，"+
    (proposal==null?"本次完成后按顺序处理。":"确认当前预览后继续，也可取消全部。");
   pause.IsEnabled=target!=null;
   pause.Content=paused?"继续":"暂停";
   // Existing permissions can always be withdrawn, including during an action.
   localScroll.IsEnabled=localScroll.IsChecked==true||ready;
   voiceQuestions.IsEnabled=voiceQuestions.IsChecked==true||ready;
   spokenApproval.IsEnabled=spokenApproval.IsChecked==true||(ready&&voiceQuestions.IsChecked==true);
   listen.IsEnabled=voice!=null||(ready&&(voiceQuestions.IsChecked==true||localScroll.IsChecked==true));
   listen.Content=voice==null?"开启语音":"关闭语音";
  }
  void Pick(){
   if(request!=null||!authorized())return;
   StopVoice();ClearReplies();Interrupt("请选择窗口。");
   target=null;localScroll.IsChecked=false;voiceQuestions.IsChecked=false;
   selected.Text="未选择窗口";Paint();
   try{
    var picked=VisionWindowCapture.Pick(Dialog);
    if(picked==null||disposed||!authorized())return;
    target=picked;selected.Text=picked.Title;
    status.Text=modelAvailable?"已选定窗口。可手动提问或开启语音。":"已选定窗口。请先勾选允许语音滚动，再开启语音。";
   }catch(Exception){status.Text="无法选择窗口，请重试。";}
   Paint();
  }
  void StopVoice(){
   var old=voice;voice=null;
   if(old!=null)old.Dispose();
  }
  void ToggleVoice(){
   if(voice!=null){StopVoice();Interrupt("语音已关闭。");return;}
   if(!Current()||paused||request!=null)return;
   VisionVoice channel=null;
   channel=new VisionVoice(owner,()=>voice==channel&&Current()&&!paused,
    line=>{
     int epoch=speechEpoch;
     var heardFor=proposal;
     Dialog.Dispatcher.BeginInvoke(new Action(()=>{
      if(voice!=channel||!Current())return;
      if(epoch==speechEpoch||line=="停止协助"||line=="暂停协助"||line=="取消")Hear(line,heardFor);
     }));
    },
    failure=>Dialog.Dispatcher.BeginInvoke(new Action(()=>{
     if(voice==channel){StopVoice();Interrupt(failure);}
    })));
   voice=channel;
   status.Text="正在准备语音转写…";
   bool started=false;
   try{started=channel.Start();}
   catch(Exception){if(voice==channel){StopVoice();Interrupt("未能开启语音转写，请核对模型及麦克风权限。");}return;}
   if(voice!=channel)return;
   if(!started){StopVoice();Interrupt("未开启语音转写。");return;}
   status.Text="正在听取语音指令。说“停止协助”关闭。";
   Paint();
  }
  void Hear(string line,VisionReply heardFor){
   if(line=="停止协助"){Dialog.Close();return;}
   if(line=="暂停协助"){Pause(true);return;}
   if(line=="继续协助"){if(paused)Pause(false);return;}
   if(paused)return;
   if(line=="取消"){Interrupt("已取消本次操作。");return;}
   if(request!=null&&request.IsCancellationRequested){
    status.Text="上次操作正在停止，本条指令未执行。请稍后重说。";return;
   }
   string command=line.Trim().TrimEnd('。','！','.','!').Trim().ToLowerInvariant();
   string spoken=command.Replace(" ","");
   if(spoken=="确认向上滚动"||spoken=="确认向下滚动"){
    if(heardFor!=null&&heardFor==proposal&&voiceQuestions.IsChecked==true&&
       ((proposal.Type=="scroll_up"&&spoken=="确认向上滚动")||
        (proposal.Type=="scroll_down"&&spoken=="确认向下滚动")))Execute();
    else status.Text="当前没有匹配的滚动预览，未执行。";
    return;
   }
   if(spoken.StartsWith("执行点击",StringComparison.Ordinal)||spoken.StartsWith("执行输入",StringComparison.Ordinal)){
    for(int i=0;i<10;i++)spoken=spoken.Replace("零一二三四五六七八九"[i],(char)('0'+i));
    if(voice!=null&&voiceQuestions.IsChecked==true&&spokenApproval.IsChecked==true&&heardFor!=null&&heardFor==proposal&&
       approvalPhrase!=null&&spoken==approvalPhrase)Execute();
    else status.Text="口令与当前预览不符，未执行。";
    return;
   }
   bool scroll=ScrollCommand(command)!=null;
   if(scroll&&localScroll.IsChecked!=true){status.Text="请先勾选允许语音直接滚动。";return;}
   if(!scroll&&(!modelAvailable||voiceQuestions.IsChecked!=true))return;
   speechQueue.Enqueue(line);
   ContinueSpeech();
  }
  static string ScrollCommand(string command){
   if(command=="向上滚动"||command=="向上滾動"||command=="scroll up")return "scroll_up";
   if(command=="向下滚动"||command=="向下滾動"||command=="scroll down")return "scroll_down";
   return null;
  }
  void ContinueSpeech(){
   if(disposed)return;
   Paint();
   if(speechQueue.Count==0||request!=null||proposal!=null)return;
   if(!Current()||paused||voice==null){Interrupt("协助已停止。");return;}
   string line=speechQueue.Dequeue();
   string scroll=ScrollCommand(line.Trim().TrimEnd('。','！','.','!').Trim().ToLowerInvariant());
   if(scroll!=null&&localScroll.IsChecked==true)RunAction(new VisionReply{Type=scroll},true);
   else if(scroll==null&&modelAvailable&&voiceQuestions.IsChecked==true)Ask(line);
   else Interrupt("语音授权已变化，本次未执行。");
  }
  void Pause(bool value){
   paused=value;
   if(value){StopVoice();ClearReplies();}
   Interrupt(value?"已暂停并关闭收音。点击继续后可重新开启语音。":"已继续，请重新提问。");
  }
  void ClearReplies(){
   priorReplies.Children.Clear();replyToKeep=null;usage.Text="";
  }
  void KeepReply(){
   if(String.IsNullOrEmpty(replyToKeep))return;
   priorReplies.Children.Insert(0,Text(replyToKeep,13));
   replyToKeep=null;usage.Text="";
  }
  void ClearProposal(){
   approvalPhrase=null;proposal=null;digest=null;suggestion.Text="";preview.Source=null;
  }
  void Interrupt(string notice,bool cancelActive=true){
   speechEpoch++;
   if(speechQueue.Count!=0){speechQueue.Clear();notice+=" 待执行指令已清空。";}
   if(cancelActive&&request!=null){
    request.Cancel();
    if(acting)notice+=" 请核对原窗口是否已执行。";
    else if(askingModel)notice+=" 已发出的请求可能产生用量。";
   }
   ClearProposal();status.Text=notice;Paint();
  }
  void StopFailedQuestion(string notice){
   if(voice!=null){
    StopVoice();
    notice+=" 已关闭语音，请核对后再开启。";
   }
   Interrupt(notice,false);
  }
  void Preview(byte[] frame){
   using(var source=new MemoryStream(frame,false)){
    var image=new System.Windows.Media.Imaging.BitmapImage();
    image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
    image.StreamSource=source;image.EndInit();image.Freeze();preview.Source=image;
   }
  }
  static byte[] Hash(byte[] frame){using(var hash=SHA256.Create())return hash.ComputeHash(frame);}
  async void Ask(string question){
   if(!modelAvailable||!Current()||paused||request!=null||String.IsNullOrWhiteSpace(question))return;
   KeepReply();ClearProposal();usage.Text="";
   var subject=target;
   var source=request=new System.Threading.CancellationTokenSource();
   var token=source.Token;
   byte[] frame=null;
   bool submitted=false;
   status.Text="正在读取所选窗口…";Paint();
   try{
    frame=await Task.Run(()=>VisionWindowCapture.Capture(subject),token);
    if(token.IsCancellationRequested||!Current())return;
    Preview(frame);
    status.Text="正在向所选模型提问…";
    submitted=askingModel=true;
    var result=await owner.AskVisionAsync(frame,question,token);
    askingModel=false;
    if(token.IsCancellationRequested||!Current())return;
    usage.Text=result.Usage;
    status.Text=result.Text;
    replyToKeep=result.Text+"\n"+result.Usage;
    if(result.Type=="incomplete"){
     StopFailedQuestion(result.Text);
     return;
    }
    if(result.Type=="answer")return;
    if(result.X<0||result.Y<0||result.X>=subject.Width||result.Y>=subject.Height){
     Interrupt("目标位置超出所选窗口，未执行。",false);return;
    }
    var action=result.Type=="click"?"点击":result.Type=="type"?"输入文字":
     result.Type=="scroll_up"?"向上滚动":"向下滚动";
    suggestion.Text="待确认 · "+action+" ("+result.X+", "+result.Y+")"+
     (result.Type=="type"?"\n"+result.Value:"")+
     (voice!=null&&result.Type.StartsWith("scroll_",StringComparison.Ordinal)?"\n可说“确认"+action+"”。":"");
    if(voice!=null&&voiceQuestions.IsChecked==true&&spokenApproval.IsChecked==true&&
       (result.Type=="click"||result.Type=="type")){
     var code=Guid.NewGuid().ToByteArray();
     approvalPhrase=result.Type=="click"?"执行点击":"执行输入";
     for(int i=0;i<4;i++)approvalPhrase+=(code[i]%10).ToString(System.Globalization.CultureInfo.InvariantCulture);
     suggestion.Text+="\n核对后可说“"+approvalPhrase+"”。";
    }
    digest=Hash(frame);proposal=result;
   }catch(Exception){
    if(!token.IsCancellationRequested&&Current())StopFailedQuestion(submitted?
     "未确认模型回复，请核对用量。":"无法读取所选窗口，请确认窗口可见。");
   }finally{
    if(frame!=null)Array.Clear(frame,0,frame.Length);
    askingModel=false;source.Dispose();request=null;ContinueSpeech();
   }
  }
  void Execute(){
   if(!Current()||paused||request!=null||proposal==null)return;
   RunAction(proposal,false);
  }
  async void RunAction(VisionReply action,bool directScroll){
   if(!Current()||paused||request!=null)return;
   var subject=target;var expected=digest;
   var focus=subject.CapturedFocus;int width=subject.Width,height=subject.Height;
   KeepReply();ClearProposal();
   var source=request=new System.Threading.CancellationTokenSource();
   var token=source.Token;
   byte[] before=null,after=null;
   status.Text="正在核对窗口与画面…";Paint();
   try{
    if(GetForegroundWindow()!=subject.Window){
     if(!Dialog.IsActive||!SetForegroundWindow(subject.Window)){
      Interrupt("请将原窗口切到前台后重新提问。",false);return;
     }
     await Task.Delay(150,token);
    }
    if(!Current()||token.IsCancellationRequested)return;
    before=await Task.Run(()=>VisionWindowCapture.Capture(subject),token);
    if(!Current()||token.IsCancellationRequested)return;
    if(directScroll){
     if(voice==null||localScroll.IsChecked!=true)return;
     action.X=subject.Width/2;action.Y=subject.Height/2;
     expected=Hash(before);
    }else if(GetForegroundWindow()!=subject.Window||focus!=subject.CapturedFocus||
       width!=subject.Width||height!=subject.Height||!Hash(before).SequenceEqual(expected)){
     Interrupt("画面或焦点已变化，请重新提问。",false);return;
    }
    acting=true;
    await Task.Run(()=>VisionWindowActions.Execute(subject,action.Type,action.X,action.Y,action.Value,token),token);
    if(!Current()||token.IsCancellationRequested)return;
    await Task.Delay(200,token);
    if(!Current()||token.IsCancellationRequested)return;
    after=await Task.Run(()=>VisionWindowCapture.Capture(subject),token);
    if(!Current()||token.IsCancellationRequested)return;
    Preview(after);
    status.Text=Hash(after).SequenceEqual(expected)?"操作后画面未变化，请核对。":"画面已更新，请核对结果。";
   }catch(Exception){
    if(!token.IsCancellationRequested&&Current())Interrupt(acting?
     "未能核实操作结果，请检查原窗口。":"未能核实目标窗口，未执行。",false);
   }finally{
    if(before!=null)Array.Clear(before,0,before.Length);
    if(after!=null)Array.Clear(after,0,after.Length);
    acting=false;source.Dispose();request=null;ContinueSpeech();
   }
  }
  public void Dispose(){
   if(disposed)return;
   disposed=true;watch.Stop();
   if(request!=null)request.Cancel();
   StopVoice();speechQueue.Clear();ClearProposal();ClearReplies();target=null;
  }
 }

 // Keep rounded strokes inside each button's layout slot at fractional display scales.
 static readonly ControlTemplate ComposerButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
  SoftButtonMarkup.Replace("<Border x:Name=", "<Border Margin='1,0' SnapsToDevicePixels='False' x:Name=")
   .Replace("Value='0.6'","Value='0.87'"));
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
  bool freeSelected=personalSource&&chatThread.Unified.CustomerModel!=null&&IsFreeEndpoint(chatThread.Unified.CustomerModel.Endpoint);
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
   ShowFreeModels();
#else
   bool available=HasLocalModel();
   chatHint.Text=available?"本机文本模型 · 不消耗平台 Token":"本机未安装离线模型，免费算力不可用。草稿已保留。";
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
#if UNIFIED
  chatHint=Text(freeSelected?"免费算力":
   personalSource&&PrivateProChat(chatThread)?"请先选择模型。草稿和附件已保留。":"",13);
  chatHint.Text=EnterpriseAccountText(chatHint.Text);
  if(chatThread!=null&&chatThread.Unified.Pro!=null){
   thinking=draft.IsReadOnly=chatThread.Unified.Busy;
   chatHint.Text=thinking?EnterpriseAccountText("正在等待 Pro 回复…"):ProDraftHint(chatThread);
  }
   if(chatThread!=null&&chatThread.Unified.CustomerModel!=null)RenderCustomerChatHint(chatThread);
#else
  chatHint=Text(thinking?"正在本机生成回答…":HasLocalModel()?"本机文本模型 · Qwen2.5 · 对话不会上传":"本机未安装离线模型，当前可编辑草稿。",13);
#endif
  chatHint.Margin=new Thickness(2,0,2,6);
  bottom.Children.Add(chatHint);
#if UNIFIED
  AttachSpeechUsage(chatThread,bottom);
#endif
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
   if(chatThread==null||!chatThread.GroupChat&&chatThread.SharedRoom==null){
    if(chatThread!=null&&CustomerChatActive(session,chatThread))PickCustomerChatFiles(chatThread);
    else chatHint.Text=EnterpriseAccountText("请先打开本人对话。附件未发送。");
    return;
   }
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
   var attachmentRows=new StackPanel();
   var attachmentThread=chatThread;
   var customerSelection=chatThread==null||IsUnifiedEnterprise(chatThread)?null:chatThread.Unified.CustomerModel;
   CustomerAttachmentDraft pending;
   if(chatThread!=null&&CustomerChatActive(session,chatThread)&&unassignedFiles.TryGetValue(chatThread,out pending)&&pending.Files.Count>0){
    var pendingLabels=CustomerFileLabels(pending.FileLabels,pending.Files);
    foreach(var file in pending.Files){
     string path=file;
     attachmentRows.Children.Add(Btn(EnterpriseAccountText("本机待选模型：")+pendingLabels[path]+"   ×",()=>{
      if(!thinking&&chatThread==attachmentThread&&!chatThread.Unified.Busy){pending.Files.Remove(path);pending.ReusedFiles.Remove(path);ChatView();}
     }));
    }
   }
   if(customerSelection!=null){
    var fileNames=CustomerFileLabels(customerSelection,customerSelection.Files);
    foreach(var file in customerSelection.Files){
     string item=file;
     attachmentRows.Children.Add(Btn(EnterpriseAccountText("本轮附件：")+fileNames[item]+"   ×",()=>{
      if(!thinking&&chatThread==attachmentThread&&chatThread.Unified.CustomerModel==customerSelection){
       customerSelection.Files.Remove(item);customerSelection.ReusedFiles.Remove(item);ChatView();
      }
     }));
    }
   }
   if(attachmentRows.Children.Count>0){
    var attachmentsView=new ScrollViewer{Content=attachmentRows,MaxHeight=96,
     VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    System.Windows.Automation.AutomationProperties.SetName(attachmentsView,EnterpriseAccountText("本轮附件"));
    bottom.Children.Add(attachmentsView);
   }
#endif
  foreach(string file in attached){
    string item=file;
    string caption=Path.GetFileName(item)+"   ×";
#if UNIFIED
    if(customerSelection!=null)caption=EnterpriseAccountText("本机附件，不转发：")+caption;
#endif
    bottom.Children.Add(Btn(caption,()=>{if(!thinking){attached.Remove(item);ChatView();}}));
  }
  var compose=new DockPanel{LastChildFill=false,Margin=new Thickness(0,5,0,0)};
#if !UNIFIED
  Action addLocalText=()=>{
   if(thinking)return;
   var picker=new Microsoft.Win32.OpenFileDialog{Filter=traditional?"本機文字|*.txt":"本机文本|*.txt",Multiselect=true};
   if(picker.ShowDialog(this)==true){
    foreach(var path in picker.FileNames)if(!attached.Contains(path)&&attached.Count<3)attached.Add(path);
    ChatView();
   }
  };
#endif
  var attachmentsMenu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.Top,
   Background=Brushes.White,Foreground=Ink("#193452"),BorderBrush=Ink("#d9e3ef"),Padding=new Thickness(4)};
  var uploadItem=new MenuItem{Header=traditional?"加入附件":"添加附件"};
  uploadItem.Click+=(s,e)=>showAttachments();
  attachmentsMenu.Items.Add(uploadItem);
#if !UNIFIED
  var textItem=new MenuItem{Header=traditional?"加入本機文字":"添加本机文本"};
  textItem.Click+=(s,e)=>addLocalText();
  attachmentsMenu.Items.Add(textItem);
#else
  attachmentsMenu.Template=UnifiedAccountMenu;
  attachmentsMenu.BorderThickness=new Thickness(1);
  attachmentsMenu.FlowDirection=FlowDirection;
  StyleChatMenuItem(uploadItem);
  if(!traditional)uploadItem.Header=EnterpriseAccountText("添加附件");
   if(customerSelection!=null&&customerSelection.UsedFiles.Count!=0){
     var attachOptions=new MenuItem{Header=uploadItem.Header};
     StyleChatMenuItem(attachOptions,true);
     attachmentsMenu.Items.Remove(uploadItem);
     uploadItem.Header=EnterpriseAccountText("选择新附件");
     attachOptions.Items.Add(uploadItem);
     var usedItem=new MenuItem{Header=EnterpriseAccountText("重新选择已用附件")};
     StyleChatMenuItem(usedItem);
     usedItem.Click+=(s,e)=>PickUsedCustomerChatFiles(chatThread);
     attachOptions.Items.Add(usedItem);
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
   var direct=chatThread.Unified.CustomerModel;
   var selected=direct!=null?direct.Model:platformSelected?chatThread.Unified.Pro.Model.title:null;
   var caption=EnterpriseAccountText("选模型");
   var chooseModel=ChatPill(caption,ShowDirectModels);
   chooseModel.Name="ChatSelectCloudModel";
   if(!String.IsNullOrEmpty(selected)){
    chooseModel.Content=new TextBlock{Text=selected,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=100};
    chooseModel.ToolTip=caption+" · "+selected+(platformSelected?" · "+EnterpriseAccountText("服务待接通"):"");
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
   action.Template=ComposerButton;
   action.Padding=new Thickness(6,1,6,1);
   action.BorderThickness=new Thickness(1);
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
  StyleChatMenuItem(availableActions,true);
  attachmentsMenu.Items.Add(new Separator{Template=UnifiedAccountMenuSeparator,Background=Ink("#d9e3ef")});
  attachmentsMenu.Items.Add(availableActions);
  attachmentsMenu.Opened+=(s,e)=>{
   availableActions.Items.Clear();
   if(CustomerChatActive(session,chatThread)){
    var goals=new MenuItem{Header=traditional?"本人目標與蜂群  /goal  /swarm":"本人目标与蜂群  /goal  /swarm",Name="ChatGoals"};
    StyleChatMenuItem(goals);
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
    StyleChatMenuItem(choice);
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
  var previousHistory=history as MessageHistoryPanel;
  history=new MessageHistoryPanel{Margin=new Thickness(8,14,1,0)};
  var messages=new ScrollViewer{Content=history,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  body.Children.Add(messages);RefreshMessageRows(previousHistory);
#if UNIFIED
  RestoreUnifiedPosition(messages);
  messages.ScrollChanged+=(sender,args)=>{
   if(args.OriginalSource!=messages||messages!=unifiedHistory||!messages.IsLoaded||
      chatThread==null||chatThread.Unified.Top.HasValue)return;
   if((args.ViewportHeightChange!=0||args.ExtentHeightChange!=0)&&
      args.VerticalChange>=0&&messages.ScrollableHeight-messages.VerticalOffset>=16)
    messages.ScrollToEnd();
  };
  BindUnifiedMedia(chatThread,draft);
#else
  messages.Loaded+=(s,e)=>messages.ScrollToEnd();
#endif
 }
}
