using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Workspace {
    // A thread belongs to the grant under which it was created, independent of the toolbar.
    sealed class UnifiedChatState {
        public string Org="",Revision,Room,RoomRevision,Project,PendingText,Request;
        public string ReplyHint;
        public int PendingFiles;
        public ProChoice Pro;
        public CustomerChatSelection CustomerModel;
        public DirectEmployee Employee;
        public Dictionary<Tuple<string,string,string,string,string>,CustomerChatSelection> CustomerConnections;
        public Dictionary<string,ProRequestSnapshot> ProRequests;
        public Dictionary<int,string> TurnUsage;
        public readonly List<string> ProTurns=new List<string>(), LocalTurns=new List<string>();
        public bool Owner=true,Unread,Busy,Pinned,DefaultTitle;
        public long LastSeq,MessageTime;

        public int Caret;
        public double? Top;
        public double InputTop;
        public readonly List<bool> Own=new List<bool>();
    }
    string unifiedChatIdentity="",unifiedMessageQuery="",unifiedMessageInput="";
    readonly Dictionary<string,string> unifiedChatNames=new Dictionary<string,string>();
    readonly Dictionary<string,int> companyNumbers=new Dictionary<string,int>();
    readonly Dictionary<string,string> unifiedChatVersions=new Dictionary<string,string>();
    readonly Dictionary<string,EnterpriseClient.Item[]> unifiedProjects=new Dictionary<string,EnterpriseClient.Item[]>();
    StackPanel unifiedProjectsPage;
    CenterSession unifiedProjectOwner;
    string unifiedProjectOrg,unifiedProjectGrant,unifiedProjectId;
    readonly HashSet<string> unifiedMuted=new HashSet<string>();
    readonly HashSet<string> unifiedRoomErrors=new HashSet<string>();
    readonly HashSet<string> unifiedProjectDenied=new HashSet<string>();
    readonly Dictionary<string,int> unifiedReadTickets=new Dictionary<string,int>();
    readonly HashSet<Tuple<string,string>> unifiedExpanded=new HashSet<Tuple<string,string>>();
    readonly StackPanel unifiedProjectList=new StackPanel();
    int unifiedOpen,unifiedSync;
    ChatThread openingUnifiedThread;
    Action releaseUnifiedComposer;
    void EndUnifiedSwitch(){
        if(releaseUnifiedComposer==null)return;
        var release=releaseUnifiedComposer;
        releaseUnifiedComposer=null;openingUnifiedThread=null;
        release();
    }
    void BeginUnifiedSwitch(ChatThread target,FrameworkElement origin){
        if(target==chatThread||origin==null||chatHint==null||!draft.IsLoaded||
           !origin.IsAncestorOf(draft)||!origin.IsEnabled)return;
        var composer=chatHint.Parent as StackPanel;
        if(composer==null)return;
        StopChatDictation();
        var hint=chatHint;
        var label=UnifiedChatTitle(target)+" · "+UnifiedChatOrigin(target);
        var notice=Text(String.Format(EnterpriseAccountText("正在打开 {0}…"),label),13,true);
        notice.Name="OpeningConversation";
        notice.TextWrapping=TextWrapping.NoWrap;notice.TextTrimming=TextTrimming.CharacterEllipsis;
        notice.ToolTip=notice.Text;
        var visibility=hint.Visibility;
        RoutedEventHandler detached=null;
        detached=(s,a)=>{if(openingUnifiedThread==target)EndUnifiedSwitch();};
        openingUnifiedThread=target;
        releaseUnifiedComposer=()=>{
            origin.Unloaded-=detached;
            composer.Children.Remove(notice);
            hint.Visibility=visibility;
            origin.ClearValue(IsEnabledProperty);
        };
        origin.Unloaded+=detached;
        hint.Visibility=Visibility.Collapsed;
        composer.Children.Insert(0,notice);
        origin.IsEnabled=false;
    }
    Button unifiedNewChat,unifiedSelectedChat;
    bool checkingUnifiedDenial;
    ScrollViewer unifiedMessages,unifiedHistory;
    Action updateUnifiedMessages;
    double unifiedMessageTop;

    static bool IsUnifiedEnterprise(ChatThread item){
        return item!=null&&item.Unified.Org.Length!=0;
    }
    bool UnifiedGrant(string org,string revision){
        string current;
        return session!=null&&(org==""||unifiedChatVersions.TryGetValue(org,out current)&&current==revision);
    }
    bool UnifiedChatAllowed(ChatThread item){
        return item!=null&&chatThreads.Contains(item)&&UnifiedGrant(item.Unified.Org,item.Unified.Revision);
    }
    string UnifiedOwner(string org){
        string name;
        if(org=="")return WalletCopy("通用版");
        if(!unifiedChatNames.TryGetValue(org,out name))return "";
        int number;
        return companyNumbers.TryGetValue(org,out number)?name+" · "+number:name;
    }
    void BindUnifiedChat(ChatThread item,string org){
        item.Unified.Org=org;
        item.Unified.Revision=org==""?null:unifiedChatVersions[org];
    }
    void ClearUnifiedConversations(){
        if(closeCustomerGroup!=null)closeCustomerGroup();
        foreach(var thread in chatThreads){
            var selection=thread.Unified.CustomerModel;
            if(selection!=null&&selection.Request!=null)selection.Request.Cancel();
        }
        StopUnifiedMedia();
        EndUnifiedSwitch();
        ++unifiedOpen;++unifiedSync;
        unifiedChatIdentity=unifiedMessageQuery=unifiedMessageInput="";
        unifiedNewChat=unifiedSelectedChat=null;
        companyNumbers.Clear();unifiedChatNames.Clear();unifiedChatVersions.Clear();unifiedMuted.Clear();unifiedRoomErrors.Clear();
        unifiedProjects.Clear();unifiedProjectDenied.Clear();unifiedExpanded.Clear();unifiedProjectList.Children.Clear();unifiedReadTickets.Clear();
        if(unifiedProjectsPage!=null)unifiedProjectsPage.Children.Clear();
        unifiedProjectsPage=null;unifiedProjectOwner=null;unifiedProjectOrg=unifiedProjectGrant=unifiedProjectId=null;
        unifiedMessages=unifiedHistory=null;updateUnifiedMessages=null;unifiedMessageTop=0;
        unifiedRoomSurface=null;
        unifiedChatHost=null;
        customerDraftOpened.Clear();
        draft.TextChanged-=UnifiedDraftChanged;
    }
    void RemoveUnifiedChat(ChatThread item){
        unassignedFiles.Remove(item);
        ForgetCustomerDraft(item);
        var selection=item.Unified.CustomerModel;
        if(selection!=null&&selection.Request!=null)selection.Request.Cancel();
        if(item==openingUnifiedThread)EndUnifiedSwitch();
        if(item==chatThread){
            DismissAccountDialog();
            SelectChat(null);
        }
        threadInvites.Remove(item.Id);
        if(item.Unified.Room!=null)enterpriseInvitationNotices.Remove(item.Unified.Room);
        chatThreads.Remove(item);
    }
    void DropUnifiedCompany(string org,bool redrawProjects=true){
        RevokeUnifiedMedia(org);
        unifiedProjects.Remove(org);
        unifiedProjectDenied.Remove(org);
        unifiedExpanded.RemoveWhere(key=>key.Item1==org);
        unifiedMuted.Remove(org);
        unifiedRoomErrors.Remove(org);
        unifiedReadTickets.Remove(org);
        foreach(var item in chatThreads.Where(t=>t.Unified.Org==org).ToArray())RemoveUnifiedChat(item);
        if(redrawProjects)DrawUnifiedProjectPage(org);
    }
    internal void SetUnifiedChatIdentities(string selectedId,IDictionary<string,string> names,IDictionary<string,string> versions){
        if(session==null){ClearUnifiedConversations();return;}
        draft.TextChanged-=UnifiedDraftChanged;
        draft.TextChanged+=UnifiedDraftChanged;
        bool changed=unifiedChatIdentity!=selectedId;
        if(changed){
            if(closeCustomerGroup!=null)closeCustomerGroup();
            if(IsUnifiedEnterprise(chatThread)&&chatThread.Unified.CustomerModel!=null){
                var pending=chatThread.Unified.CustomerModel.Request;
                if(pending!=null)pending.Cancel();
            }
            unifiedNewChat=null;
            if(openingUnifiedThread!=null){++unifiedOpen;EndUnifiedSwitch();}
        }
        var before=unifiedChatVersions.ToArray();
        foreach(var previous in unifiedChatNames){
            string next;
            if(!names.TryGetValue(previous.Key,out next)||next!=previous.Value)companyNumbers.Remove(previous.Key);
        }
        unifiedChatNames.Clear();unifiedChatVersions.Clear();
        foreach(var pair in names){
            string revision;
            if(String.IsNullOrWhiteSpace(pair.Key)||String.IsNullOrWhiteSpace(pair.Value)||
               !versions.TryGetValue(pair.Key,out revision)||String.IsNullOrEmpty(revision))continue;
            unifiedChatNames[pair.Key]=pair.Value;unifiedChatVersions[pair.Key]=revision;
        }
        // Keep the visible number stable when a different membership disappears.
        foreach(var group in unifiedChatNames.GroupBy(x=>x.Value).Where(g=>g.Count()>1)){
            int last=group.Select(x=>companyNumbers.ContainsKey(x.Key)?companyNumbers[x.Key]:0).Max();
            foreach(var org in group.Select(x=>x.Key).OrderBy(x=>x,StringComparer.Ordinal))
                if(!companyNumbers.ContainsKey(org))companyNumbers[org]=++last;
        }
        unifiedChatIdentity=selectedId!=null&&unifiedChatNames.ContainsKey(selectedId)?selectedId:"";
        foreach(var pair in before.Where(x=>!UnifiedGrant(x.Key,x.Value)))DropUnifiedCompany(pair.Key);
        bool viewing=history!=null&&history.IsLoaded&&currentView==labels["assistant"]&&active==null;
        if(viewing&&chatThread==null){
            OpenUnifiedBlank(unifiedChatIdentity);
            ChatView();
        }
        DrawChatList();
        if(updateUnifiedMessages!=null)updateUnifiedMessages();
        if(!checkingUnifiedDenial&&unifiedChatVersions.Count>0){
            if(!limitStartupRoomSync)RefreshUnifiedRooms();
            else if(unifiedChatIdentity!="")RefreshUnifiedCompanyRooms(unifiedChatIdentity);
        }
    }
    bool UnifiedFresh(ChatThread item){
        return item!=null&&item.Scope.Equals(generalChat)&&item.SharedRoom==null&&!item.GroupChat&&
               item.Unified.Room==null&&item.Unified.Project==null&&!item.Unified.Busy&&item.Title=="新对话"&&
               (item==chatThread?conversation.Count==0:item.Draft==null||item.Draft.turns.Length==0);
    }
    bool unifiedHadDraft;
    void UnifiedDraftChanged(object sender,TextChangedEventArgs e){
        SaveCustomerDraft();
        if(chatThread!=null&&chatThread.Unified.Pro!=null&&!chatThread.Unified.Busy&&chatHint!=null)
            chatHint.Text=ProDraftHint(chatThread);
        if(chatThread==null||!draft.IsKeyboardFocusWithin||!draft.IsLoaded)return;
        bool pending=HasUnifiedDraft(chatThread);
        if(unifiedHadDraft==pending)return;
        unifiedHadDraft=pending;
        DrawChatList();
    }
    void OpenUnifiedBlank(string org){
        var target=chatThreads.LastOrDefault(t=>t.Unified.Org==org&&UnifiedFresh(t));
        if(target==null){target=CreateChat(generalChat,"");BindUnifiedChat(target,org);}
        SelectChat(target);
    }
    void SaveUnifiedPosition(){
        EndUnifiedSwitch();
        ++unifiedOpen;
        if(chatThread==null)return;
        var state=chatThread.Unified;
        if(IsUnifiedEnterprise(chatThread)&&state.CustomerModel!=null&&state.CustomerModel.Request!=null)
            state.CustomerModel.Request.Cancel();
        state.Caret=draft.CaretIndex;state.InputTop=draft.VerticalOffset;
        if(unifiedHistory!=null&&unifiedHistory.IsLoaded)state.Top=UnifiedHistoryPosition(unifiedHistory);
        unifiedHistory=null;
    }
    static double? UnifiedHistoryPosition(ScrollViewer viewer){
        return viewer.ScrollableHeight-viewer.VerticalOffset<16?(double?)null:viewer.VerticalOffset;
    }
    void RestoreUnifiedPosition(ScrollViewer viewer){
        unifiedHistory=viewer;
        var item=chatThread;
        unifiedHadDraft=item!=null&&HasUnifiedDraft(item);
        viewer.Loaded+=(sender,args)=>{
            if(viewer!=unifiedHistory||chatThread!=item)return;
            if(item!=null&&item.Unified.Top.HasValue)viewer.ScrollToVerticalOffset(item.Unified.Top.Value);
            else viewer.ScrollToEnd();
            if(item==null)return;
            draft.CaretIndex=Math.Min(item.Unified.Caret,draft.Text.Length);
            draft.ScrollToVerticalOffset(item.Unified.InputTop);
        };
        viewer.ScrollChanged+=(sender,args)=>{
            if(viewer==unifiedHistory&&item!=null&&item==chatThread&&args.VerticalChange!=0&&args.ExtentHeightChange==0)
                item.Unified.Top=UnifiedHistoryPosition(viewer);
        };
    }
    static string UnifiedSummary(string value){
        if(String.IsNullOrEmpty(value))return "";
        int start=0,end=value.Length;
        while(start<end&&Char.IsWhiteSpace(value[start]))start++;
        while(end>start&&Char.IsWhiteSpace(value[end-1]))end--;
        int stop=start;
        while(stop<end&&stop-start<=20&&value[stop]!='\n'&&value[stop]!='\r')stop++;
        if(stop-start<=20)return value.Substring(start,stop-start);
        return value.Substring(start,Char.IsHighSurrogate(value[start+19])?19:20)+"…";
    }
    bool HasUnifiedDraft(ChatThread item){
        if(item==null)return false;
        if(HasUnassignedFiles(item)||item.Unified.CustomerModel!=null&&item.Unified.CustomerModel.Files.Count>0)return true;
        return item==chatThread?draft.Text.Length!=0||attached.Count!=0:
            item.Draft!=null&&(!String.IsNullOrEmpty(item.Draft.text)||item.Draft.files.Length>0);
    }
    string UnifiedDisplayTitle(ChatThread item){
        bool placeholder=item.Unified.Room==null?item.Title=="新对话":item.Unified.DefaultTitle&&item.Title=="新聊天";
        return placeholder?EnterpriseAccountText("新对话"):item.Title;
    }
    string UnifiedChatTitle(ChatThread item){
        var state=item.Unified;
        string title=UnifiedDisplayTitle(item);
        var same=chatThreads.Where(t=>t.Scope.Equals(item.Scope)&&UnifiedDisplayTitle(t)==title&&
            t.Unified.Org==state.Org&&t.Unified.Project==state.Project&&(t==item||!IsBlankChat(t))).ToList();
        var suffix=same.Count>1?" "+(same.IndexOf(item)+1):"";
        return (state.Unread&&!unifiedMuted.Contains(state.Org)?EnterpriseAccountText("未读")+" · ":"")+
            (item.GroupChat?"\U0001F465  ":"")+title+suffix+(HasUnifiedDraft(item)?" · "+EnterpriseAccountText("草稿"):"");
    }
    string UnifiedChatOrigin(ChatThread item){
        var owner=UnifiedOwner(item.Unified.Org);
        if(String.IsNullOrEmpty(item.Project))return owner;
        if(!IsUnifiedEnterprise(item)&&item.Project.EndsWith(" · "+owner,StringComparison.Ordinal))return item.Project;
        return owner+" · "+item.Project;
    }
    bool SelectedChatInView(){
        var viewport=unifiedRail==null?null:unifiedRail.Parent as ScrollViewer;
        var link=unifiedSelectedChat;
        if(link==null||!link.IsVisible||viewport==null||!viewport.IsAncestorOf(link))return false;
        double top=link.TranslatePoint(new Point(),viewport).Y;
        return top<viewport.ViewportHeight&&top+link.ActualHeight>0;
    }
    void LabelUnifiedChat(ChatThread item,Button link){
        if(item==chatThread&&active==null&&currentView==labels["assistant"]){
            unifiedSelectedChat=link;
            link.Loaded+=(s,e)=>{
                if(item!=chatThread||!link.IsVisible||unifiedRail==null||active!=null||
                   currentView!=labels["assistant"]||(unifiedMessages!=null&&panel.Children.Contains(unifiedMessages)))return;
                var viewport=unifiedRail.Parent as ScrollViewer;
                if(viewport==null||viewport.ViewportHeight<=0)return;
                double top=link.TranslatePoint(new Point(),viewport).Y;
                double bottom=top+link.ActualHeight;
                // A repaint may replace the selected two-line row. Preserve manual scrolling.
                if(top<viewport.ViewportHeight&&bottom>0&&(top<0||bottom>viewport.ViewportHeight))
                    link.BringIntoView();
            };
        }
        var state=item.Unified;
        string label=UnifiedChatTitle(item),owner=UnifiedOwner(state.Org);
        var lines=new StackPanel{MaxWidth=148};
        foreach(string part in new[]{label,owner}){
            var line=new TextBlock{Text=part,TextTrimming=TextTrimming.CharacterEllipsis};
            if(part==owner){
                line.FontSize=12;line.Foreground=Ink("#546785");
                if(enterpriseLanguageIndex==14&&owner.Any(c=>c>='A'&&c<='Z'||c>='a'&&c<='z')){
                    line.FlowDirection=FlowDirection.LeftToRight;line.TextAlignment=TextAlignment.Right;
                }
            }
            lines.Children.Add(line);
        }
        link.Content=lines;link.ToolTip=label+" · "+UnifiedChatOrigin(item);
        System.Windows.Automation.AutomationProperties.SetName(link,(string)link.ToolTip);
        if(state.Room!=null){
            var menu=new ContextMenu();
            if(state.Owner){
                var rename=new MenuItem{Header="重命名"};
                rename.Click+=(s,e)=>RenameUnifiedRoom(item);menu.Items.Add(rename);
            }
            var pin=new MenuItem{Header=state.Pinned?"取消置顶":"置顶"};
            pin.Click+=(s,e)=>PinUnifiedRoom(item);menu.Items.Add(pin);
            link.ContextMenu=menu;
        }
    }
    Button incomingFiles;
    void AddUnifiedSender(StackPanel bottom){
        incomingFiles=null;
        var item=chatThread;
        if(!UnifiedChatAllowed(item))return;
        var row=new DockPanel{LastChildFill=false};
        if(IsUnifiedEnterprise(item)){
            var sender=Text("",13);
            WalletValue(sender,"",UnifiedOwner(item.Unified.Org));
            Add(row,sender,Dock.Left);
            var receive=ChatNavigation("",()=>{
                if(item==chatThread&&UnifiedChatAllowed(item)&&item.Unified.Room!=null)ShowUnifiedSharedFiles(item);
            });
            receive.Name="IncomingFiles";receive.Visibility=Visibility.Collapsed;
            receive.Padding=new Thickness(5,0,5,0);receive.Margin=new Thickness(2,0,2,0);
            receive.MinHeight=0;receive.HorizontalAlignment=HorizontalAlignment.Right;
            incomingFiles=receive;
            Add(row,receive,Dock.Right);
        }
        if(UnifiedFresh(item)&&unifiedChatNames.Count>0){
            var choose=ChatNavigation(EnterpriseAccountText("更换身份"),()=>{});
            choose.Name="ChatSenderChoice";
            choose.HorizontalAlignment=HorizontalAlignment.Right;
            choose.Click+=(s,e)=>{
                if(!UnifiedChatAllowed(item)||item!=chatThread||!UnifiedFresh(item))return;
                var options=new ContextMenu{PlacementTarget=choose};
                foreach(string key in new[]{""}.Concat(unifiedChatNames.Keys)){
                    var option=new MenuItem{Header=UnifiedOwner(key),IsChecked=key==item.Unified.Org};
                    option.Click+=(o,a)=>{
                        if(item!=chatThread||!UnifiedFresh(item)||key!=""&&!unifiedChatNames.ContainsKey(key))return;
                        OpenUnifiedBlank(key);ChatView();
                    };
                    options.Items.Add(option);
                }
                options.IsOpen=true;
            };
            Add(row,choose,Dock.Right);
        }
        if(IsUnifiedEnterprise(item)){
            chatHint.Text=item.Unified.ReplyHint??(item.GroupChat?"群消息仅发给成员。群共享 AI 待授权快照，个人提问请用本人问答。":"");
            AddCustomerEnterpriseChoice(row,item);
        }
        if(row.Children.Count>0)bottom.Children.Add(row);
    }
    internal void OpenUnifiedConversations(){
        if(session==null)return;
        if((chatThread==null||UnifiedFresh(chatThread)&&chatThread.Unified.Org==unifiedChatIdentity&&
            !HasUnifiedDraft(chatThread))&&TryRestoreCustomerDraft()){
            OpenChat(chatThread);
            return;
        }
        if(chatThread==null)OpenUnifiedBlank(unifiedChatIdentity);
        OpenChat(chatThread);
    }

    FrameworkElement unifiedRoomSurface;
    internal void OpenUnifiedMessages(){
        if(session==null)return;
        string previousRoom=!privateMarket&&unifiedRoomSurface!=null&&unifiedRoomSurface.IsVisible?recentRoom:null;
        var owner=session;
        ShowView(labels["assistant"]);
        if(currentView!=labels["assistant"])return;
        panel.Children.Clear();
        var viewer=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        unifiedMessages=viewer;
        int fetch=0;
        var rooms=new Room[0];
        var notice=Text("");
        bool readingMessages=true;
        Func<bool> current=()=>unifiedMessages==viewer&&session==owner&&panel.Children.Contains(viewer);
        Action refresh=async()=>{
            int request=++fetch;
            readingMessages=true;
            notice.Text="";
            if(updateUnifiedMessages!=null)updateUnifiedMessages();
            try{
                var response=await Task.Run(()=>owner.PublicMarket<MarketResponse>(new{op="self"}));
                if(!current()||request!=fetch)return;
                if(response==null||response.rooms==null)throw new InvalidDataException();
                rooms=response.rooms.Where(r=>r!=null&&r.canChat&&
                    !String.IsNullOrWhiteSpace(r.title)&&ValidWalletKey(r.source)&&r.source.Length>=6&&
                    (r.unread>0||r.posted.HasValue||!String.IsNullOrWhiteSpace(r.preview)||roomDrafts.ContainsKey(r.source))).ToArray();
            }catch(CenterSession.Expired){if(current())ForgetAccount();return;}
            catch{
                if(!current()||request!=fetch)return;
                rooms=new Room[0];notice.Text="暂未取得协作消息，请刷新。";
            }
            readingMessages=false;
            updateUnifiedMessages();
        };
        Action<string> enter=async source=>{
            if(!current())return;
            int request=++fetch;
            try{
                var room=await Task.Run(()=>owner.PublicMarket<Room>(new{op="get",source}));
                if(!current()||request!=fetch)return;
                if(room==null||room.source!=source||!room.canChat)throw new UnauthorizedAccessException();
                privateMarket=false;showMyCollaboration=true;
                ShowView("任务协作");
                if(owner==session&&currentView=="任务协作")RoomView(room);
            }catch(CenterSession.Expired){if(current())ForgetAccount();}
            catch{
                if(!current()||request!=fetch)return;
                if(previousRoom==source)previousRoom=null;
                rooms=rooms.Where(r=>r.source!=source).ToArray();
                notice.Text="暂时无法进入该协作，请刷新核对。";
                updateUnifiedMessages();
            }
        };
        var toolbar=new DockPanel{LastChildFill=false};
        Add(toolbar,Text("消息",22,true),Dock.Left);
        Add(toolbar,Btn("返回对话",()=>{if(previousRoom!=null)enter(previousRoom);else OpenUnifiedConversations();}),Dock.Right);
        Add(toolbar,Btn("刷新",()=>{RefreshUnifiedRooms();refresh();}),Dock.Right);
        panel.Children.Add(toolbar);
        var searchHint=EnterpriseAccountText("搜索对话、项目或身份");
        var searchBar=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
        var query=new TextBox{Text=unifiedMessageInput,ToolTip=searchHint,Margin=new Thickness(4),Padding=new Thickness(8),Width=220};
        System.Windows.Automation.AutomationProperties.SetName(query,searchHint);
        query.TextChanged+=(s,e)=>{if(unifiedMessages==viewer)unifiedMessageInput=query.Text;};
        Action search=()=>{
            if(unifiedMessages!=viewer||updateUnifiedMessages==null)return;
            unifiedMessageQuery=query.Text;
            unifiedMessageTop=0;
            updateUnifiedMessages();
        };
        searchBar.Children.Add(query);
        searchBar.Children.Add(Btn(EnterpriseAccountText("搜索消息"),search));
        searchBar.Children.Add(Btn(EnterpriseAccountText("清除搜索"),()=>{query.Clear();search();}));
        query.KeyDown+=(s,e)=>{
            if(e.Key!=System.Windows.Input.Key.Enter)return;
            e.Handled=true;
            search();
        };
        panel.Children.Add(searchBar);
        var rows=new StackPanel();
        viewer.Content=rows;
        viewer.SetBinding(MaxHeightProperty,new System.Windows.Data.Binding("ViewportHeight"){Source=scroll});
        panel.Children.Add(viewer);
        DrawChatList();
        updateUnifiedMessages=()=>{
            if(unifiedMessages!=viewer||!panel.Children.Contains(viewer))return;
            rows.Children.Clear();
            var seen=new HashSet<string>();
            var records=new List<Tuple<long,FrameworkElement>>();
            foreach(var item in chatThreads.Where(UnifiedChatAllowed).OrderByDescending(t=>t.Unified.MessageTime)){
                var org=item.Unified.Org;
                if(UnifiedFresh(item)&&!HasUnifiedDraft(item))continue;
                EnterpriseClient.Item[] projects;
                var projectName=String.IsNullOrEmpty(item.Unified.Project)||!unifiedProjects.TryGetValue(org,out projects)
                    ?item.Project:projects.Where(project=>project.id==item.Unified.Project).Select(project=>project.title).FirstOrDefault()??item.Project;
                string label=UnifiedChatTitle(item)+" · "+
                    (String.IsNullOrEmpty(org)?EnterpriseAccountText("通用区")+
                    (String.IsNullOrEmpty(projectName)?"":" · "+projectName):UnifiedChatOrigin(item));
                if(item.Unified.PendingFiles>0)
                    label=String.Format(EnterpriseAttachmentText("{0} 个文件待接收"),item.Unified.PendingFiles)+" · "+label;
                if((label+" "+projectName+" "+UnifiedOwner(org)).IndexOf(unifiedMessageQuery.Trim(),StringComparison.CurrentCultureIgnoreCase)<0)continue;
                var row=new DockPanel();
                if(seen.Add(org)){
                    var mute=Btn(unifiedMuted.Contains(org)?"已静音":"静音",()=>{
                        if(!UnifiedChatAllowed(item))return;
                        if(!unifiedMuted.Remove(org))unifiedMuted.Add(org);
                        DrawChatList();updateUnifiedMessages();
                    });
                    Add(row,mute,Dock.Right);
                }
                var open=Btn(label,()=>OpenChat(item));
                open.HorizontalContentAlignment=HorizontalAlignment.Left;open.HorizontalAlignment=HorizontalAlignment.Stretch;
                row.Children.Add(open);records.Add(Tuple.Create(item.Unified.MessageTime,(FrameworkElement)row));
            }
            foreach(var room in rooms.OrderByDescending(r=>r.unread>0)){
                string key=room.source;
                string label=(room.unread>0?"未读 "+room.unread+" · ":"")+"任务协作 · "+room.title+
                    " · "+key.Substring(key.Length-6)+" · "+EnterpriseAccountText("通用区");
                if(label.IndexOf(unifiedMessageQuery.Trim(),StringComparison.CurrentCultureIgnoreCase)<0)continue;
                var open=Btn(label,()=>enter(key));
                open.Name="UnifiedMarketRoom";open.Tag=key;
                open.HorizontalAlignment=HorizontalAlignment.Left;
                records.Add(Tuple.Create(room.posted??0,(FrameworkElement)open));
            }
            foreach(var record in records.OrderByDescending(record=>record.Item1))rows.Children.Add(record.Item2);
            if(notice.Text!="")rows.Children.Add(notice);
            foreach(string org in unifiedRoomErrors.Union(unifiedProjectDenied).Where(unifiedChatVersions.ContainsKey))
                rows.Children.Add(Text(UnifiedOwner(org)+" · 消息读取失败，请刷新。"));
            if(rows.Children.Count==0){
                bool loading=readingMessages||unifiedChatVersions.Keys.Any(org=>!unifiedProjects.ContainsKey(org));
                rows.Children.Add(Text(loading?"正在读取消息…":"没有匹配的记录"));
            }
            viewer.ScrollToVerticalOffset(unifiedMessageTop);
        };
        viewer.ScrollChanged+=(s,e)=>{if(unifiedMessages==viewer)unifiedMessageTop=viewer.VerticalOffset;};
        viewer.Unloaded+=(s,e)=>{
            if(unifiedMessages!=viewer)return;
            unifiedMessages=null;updateUnifiedMessages=null;
            if(session==owner&&currentView==labels["assistant"]&&active==null)DrawChatList();
        };
        updateUnifiedMessages();
        RefreshUnifiedRooms();
        refresh();
    }
    void OpenUnifiedProjectPage(string projectId=null,string organization=null){
        var org=organization??unifiedChatIdentity;
        string revision=null;
        if(org!=""&&!unifiedChatVersions.TryGetValue(org,out revision))return;
        if(panel.Children.Contains(unifiedBusinessBody))LeaveUnifiedBusiness();
        ++unifiedOpen;EndUnifiedSwitch();
        LeaveFeature();
        currentView="项目";
        SetFrameSelection(null,null);
        HighlightNavigation("");
        SelectUnifiedShortcut(unifiedProjectsButton);
        projectTree.Visibility=Visibility.Visible;
        panel.Children.Clear();
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        scroll.ScrollToTop();
        ScaleSettingsPage();
        unifiedProjectOwner=session;
        unifiedProjectOrg=org;
        unifiedProjectGrant=revision;
        unifiedProjectId=projectId;
        panel.Children.Add(unifiedProjectsPage=new StackPanel());
        DrawUnifiedProjectPage();
        DrawUnifiedProjects();
        if(org!=""&&(!unifiedProjects.ContainsKey(org)||unifiedRoomErrors.Contains(org)||unifiedProjectDenied.Contains(org)))
            RefreshUnifiedCompanyRooms(org);
    }
    void DrawUnifiedProjectPage(string changedOrg=null){
        if(changedOrg!=null&&refreshEnterpriseProjectSettings!=null)refreshEnterpriseProjectSettings(changedOrg);
        var page=unifiedProjectsPage;
        if(page==null||currentView!="项目"||!panel.Children.Contains(page))return;
        var org=unifiedProjectOrg;
        if(changedOrg!=null&&changedOrg!=org)return;
        var revision=unifiedProjectGrant;
        var projectId=unifiedProjectId;
        page.Children.Clear();
        page.Children.Add(Text(WalletCopy("项目"),27,true));
        if(unifiedProjectOwner!=session||(org!=""&&!UnifiedGrant(org,revision))){
            page.Children.Add(Text(EnterpriseAccountText("当前企业或项目授权已变更。")));
            return;
        }
        if(org==""){ProjectOverview(page);return;}
        EnterpriseClient.Item[] projects;
        if(unifiedRoomErrors.Contains(org)||unifiedProjectDenied.Contains(org)){
            page.Children.Add(Text(EnterpriseAccountText("项目读取失败，请重试")));
            page.Children.Add(Btn(EnterpriseAccountText("刷新项目"),()=>{
                if(unifiedProjectsPage==page&&panel.Children.Contains(page)&&
                   unifiedProjectOwner==session&&UnifiedGrant(org,revision))RefreshUnifiedCompanyRooms(org);
            }));
            return;
        }
        if(!unifiedProjects.TryGetValue(org,out projects)){
            page.Children.Add(Text(EnterpriseAccountText("正在读取项目…")));
            return;
        }
        if(projectId==null){
            if(projects.Length==0){
                page.Children.Add(Text(EnterpriseAccountText("当前没有项目")));
                page.Children.Add(Btn(WalletCopy("新建项目"),()=>NewUnifiedProjectFor(org,revision)));
            }
            foreach(var project in projects){
                var id=project.id;
                page.Children.Add(Btn(project.title,()=>{
                    if(unifiedProjectsPage==page&&panel.Children.Contains(page)&&UnifiedGrant(org,revision)&&
                       !unifiedRoomErrors.Contains(org)&&!unifiedProjectDenied.Contains(org))OpenUnifiedProjectPage(id,org);
                }));
            }
            return;
        }
        var selected=projects.FirstOrDefault(project=>project.id==projectId);
        page.Children.Add(Btn(EnterpriseAccountText("返回项目列表"),()=>OpenUnifiedProjectPage(null,org)));
        if(selected==null){
            page.Children.Add(Text(EnterpriseAccountText("当前没有已授权项目")));
            return;
        }
        page.Children.Add(Text(selected.title,22,true));
        var rooms=chatThreads.Where(item=>item.Unified.Org==org&&item.Unified.Project==projectId&&
           !String.IsNullOrEmpty(item.Unified.Room)&&UnifiedChatAllowed(item)).OrderByDescending(item=>item.Unified.MessageTime).ToArray();
        if(rooms.Length==0)page.Children.Add(Text(EnterpriseAccountText("当前项目没有对话")));
        foreach(var room in rooms){
            var item=room;
            page.Children.Add(Btn(UnifiedChatTitle(item),()=>{
                Func<bool> projectCurrent=()=>{
                    EnterpriseClient.Item[] latest;
                    return unifiedProjectsPage==page&&panel.Children.Contains(page)&&session==unifiedProjectOwner&&
                        UnifiedGrant(org,revision)&&UnifiedChatAllowed(item)&&item.Unified.Project==projectId&&
                        !unifiedRoomErrors.Contains(org)&&!unifiedProjectDenied.Contains(org)&&
                        unifiedProjects.TryGetValue(org,out latest)&&latest.Any(project=>project.id==projectId);
                };
                if(projectCurrent())OpenUnifiedThread(item,projectCurrent);
            }));
        }
    }
    void DrawUnifiedProjects(){
        unifiedProjectList.Children.Clear();
        if(unifiedProjectList.Parent==null)projectTree.Children.Add(unifiedProjectList);
        EnterpriseClient.Item[] currentProjects;
        if(unifiedChatIdentity!=""&&!unifiedProjectDenied.Contains(unifiedChatIdentity)&&(currentView=="项目"||
            (unifiedProjects.TryGetValue(unifiedChatIdentity,out currentProjects)&&currentProjects.Length>0)))
            unifiedProjectList.Children.Add(ChatNavigation("新建项目",NewUnifiedProject));
        foreach(var pair in unifiedProjects){
            var org=pair.Key;
            foreach(var project in pair.Value){
                var key=Tuple.Create(org,project.id);
                var header=ChatNavigation(project.title+"\n"+UnifiedOwner(org),()=>{
                    if(unifiedChatVersions.ContainsKey(org)&&!unifiedProjectDenied.Contains(org)){
                        unifiedExpanded.Add(key);
                        OpenUnifiedProjectPage(project.id,org);
                        return;
                    }
                    if(!unifiedExpanded.Remove(key))unifiedExpanded.Add(key);
                    DrawUnifiedProjects();
                });
                if(currentView=="项目"&&unifiedProjectsPage!=null&&panel.Children.Contains(unifiedProjectsPage)&&
                   unifiedProjectOrg==org&&unifiedProjectId==project.id)
                    header.Background=Ink("#dceafb");
                unifiedProjectList.Children.Add(header);
                if(!unifiedExpanded.Contains(key))continue;
                var rows=new StackPanel{Margin=new Thickness(14,0,0,2)};
                unifiedProjectList.Children.Add(rows);
                rows.Children.Add(ChatNavigation("新建对话",()=>{
                    if(!unifiedProjects.ContainsKey(org)||!unifiedProjects[org].Contains(project))return;
                    var item=CreateChat(generalChat,project.title);
                    BindUnifiedChat(item,org);item.Unified.Project=project.id;
                    OpenChat(item);
                }));
                foreach(var thread in chatThreads.Where(t=>t.Unified.Org==org&&t.Unified.Project==project.id)){
                    var link=ChatNavigation(thread.Title,()=>OpenChat(thread));
                    LabelUnifiedChat(thread,link);
                    if(thread==chatThread&&currentView==labels["assistant"]&&
                       (unifiedMessages==null||!panel.Children.Contains(unifiedMessages)))link.Background=Ink("#dceafb");
                    rows.Children.Add(link);
                }
            }
        }
    }
    void NewUnifiedProject(){
        string org=unifiedChatIdentity,revision;
        if(unifiedChatVersions.TryGetValue(org,out revision))NewUnifiedProjectFor(org,revision);
    }
    async void NewUnifiedProjectFor(string org,string revision){
        if(!UnifiedGrant(org,revision)||unifiedProjectDenied.Contains(org))return;
        var title=EnterpriseChatLabel("project_new","");
        if(title==null||!UnifiedGrant(org,revision))return;
        try{
            var client=await UnifiedChatClient(org,revision);
            var project=await client.Send(new{action="project_new",title});
            if(!UnifiedGrant(org,revision)||String.IsNullOrEmpty(project.id))return;
            unifiedExpanded.Add(Tuple.Create(org,project.id));
            RefreshUnifiedCompanyRooms(org);
        }catch(UnauthorizedAccessException){if(UnifiedGrant(org,revision))HandleUnifiedDenial();}
        catch(Exception){if(UnifiedGrant(org,revision))MessageBox.Show(this,"新建项目未确认，请刷新后核对。");}
    }
    ChatThread UnifiedRoom(string org,string id){
        var item=chatThreads.FirstOrDefault(t=>t.Unified.Org==org&&t.Unified.Room==id);
        if(item==null){
            item=CreateChat(generalChat,"");BindUnifiedChat(item,org);
            item.Unified.Room=id;item.Title="新聊天";
        }
        return item;
    }
    void RefreshUnifiedRooms(){limitStartupRoomSync=false;RefreshUnifiedCompanyRooms(null);}
    async void RefreshUnifiedCompanyRooms(string onlyOrg){
        var source=session;
        if(source==null)return;
        int sync=++unifiedSync;
        bool denied=false;
        var targets=unifiedChatVersions.Where(p=>onlyOrg==null||p.Key==onlyOrg).OrderByDescending(p=>p.Key==unifiedChatIdentity).ToArray();
        foreach(var entry in targets)unifiedReadTickets[entry.Key]=sync;
        foreach(var pair in targets){
            string org=pair.Key;
            Func<bool> current=()=>{
                int ticket;
                return source==session&&unifiedReadTickets.TryGetValue(org,out ticket)&&ticket==sync&&UnifiedGrant(org,pair.Value);
            };
            if(!current())continue;
            try{
                var client=await UnifiedChatClient(org,pair.Value);
                if(!current())continue;
                if(client==null)throw new InvalidDataException();
                var previous=chatThreads.Where(t=>t.Unified.Org==org&&t.Unified.Room!=null&&!t.Unified.Busy).ToArray();
                var data=await client.Send(new{action="chat_list"});
                if(!current())continue;
                if(data.chats==null||data.projects==null||data.projects.Any(project=>project==null||
                   String.IsNullOrWhiteSpace(project.id)||String.IsNullOrWhiteSpace(project.title))||
                   data.projects.Select(project=>project.id).Distinct().Count()!=data.projects.Length)throw new InvalidDataException();
                unifiedRoomErrors.Remove(org);
                unifiedProjectDenied.Remove(org);
                SyncUnifiedManagement(org,pair.Value,data);
                bool seen=unifiedProjects.ContainsKey(org);
                unifiedProjects[org]=data.projects;
                var projectsById=data.projects.ToDictionary(project=>project.id,StringComparer.Ordinal);
                var rooms=data.chats.Where(r=>!r.external&&!String.IsNullOrEmpty(r.id)&&
                    (data.sections==null||!data.sections.Any(s=>s.chat==r.id))).ToArray();
                var roomIds=new HashSet<string>(rooms.Select(room=>room.id),StringComparer.Ordinal);
                foreach(var old in previous.Where(t=>!t.Unified.Busy&&!roomIds.Contains(t.Unified.Room)))RemoveUnifiedChat(old);
                foreach(var direct in chatThreads.Where(t=>t.Unified.Org==org&&t.Unified.CustomerModel!=null&&
                    t.Unified.Employee!=null&&!t.Unified.Employee.InRoom(rooms)).ToArray())RemoveUnifiedChat(direct);
                foreach(var room in rooms){
                    var item=UnifiedRoom(org,room.id);
                    var state=item.Unified;
                    if(room.groupChat||state.RoomRevision!=null&&state.RoomRevision!=room.roomRevision)
                        unassignedFiles.Remove(item);
                    if(seen&&!state.Busy&&room.seq>state.LastSeq)state.Unread=true;
                    state.PendingFiles=room.pendingFiles;
                    if(room.lastMessageAt>0)state.MessageTime=room.lastMessageAt;
                    else state.MessageTime=Math.Max(state.MessageTime,room.created);
                    state.LastSeq=Math.Max(state.LastSeq,room.seq);
                    state.DefaultTitle=room.defaultTitle;item.Title=room.title;item.GroupChat=room.groupChat;state.Owner=room.own;state.Pinned=room.pinned==1;
                    EnterpriseClient.Item project;
                    if(room.project!=null&&projectsById.TryGetValue(room.project,out project)){state.Project=project.id;item.Project=project.title;}
                    else if(!state.Busy){state.Project=null;item.Project="";}
                }
            }catch(UnauthorizedAccessException){
                if(!current())continue;
                DropUnifiedCompany(org,false);unifiedProjectDenied.Add(org);denied=true;
            }catch(Exception){
                if(!current())continue;
                unifiedRoomErrors.Add(org);
            }
            if(chatThread==null&&history!=null&&history.IsLoaded)ChatView();
            DrawChatList();
            DrawUnifiedProjectPage(org);
            if(updateUnifiedMessages!=null)updateUnifiedMessages();
        }
        if(denied&&source==session&&!checkingUnifiedDenial){
            checkingUnifiedDenial=true;
            try{
                // A background chat_list denial belongs to that company's inbox, not the active page.
                await RefreshUnifiedIdentities(source);
                if(source!=session)return;
                if(updateUnifiedMessages!=null)updateUnifiedMessages();
            }
            finally{checkingUnifiedDenial=false;}
        }
    }
    async Task<EnterpriseClient> UnifiedChannel(ChatThread item){
        if(!IsUnifiedEnterprise(item)||!UnifiedChatAllowed(item))throw new UnauthorizedAccessException();
        var client=await UnifiedChatClient(item.Unified.Org,item.Unified.Revision);
        if(client==null||client.UnifiedMember==null||client.UnifiedMember.org!=item.Unified.Org||
           client.UnifiedMember.grantRevision!=item.Unified.Revision||!UnifiedChatAllowed(item))throw new UnauthorizedAccessException();
        return client;
    }
    static Task<ChatFile> TransferInRoom(EnterpriseClient client,object packet,string revision){
        if(String.IsNullOrEmpty(revision))return client.Transfer(packet);
        var fields=packet.GetType().GetProperties().ToDictionary(p=>p.Name,p=>p.GetValue(packet,null));
        fields["roomRevision"]=revision;
        return client.Transfer(fields);
    }
    FrameworkElement relayView;
    void BindUnifiedFileRelay(ChatThread item){
        if(history==null||history==relayView||item!=chatThread||!IsUnifiedEnterprise(item)||
           !UnifiedChatAllowed(item)||String.IsNullOrEmpty(item.Unified.Room))return;
        var view=relayView=history;
        var room=item.Unified.Room;
        var owner=session;
        Func<bool> current=()=>owner==session&&view==history&&item==chatThread&&
            item.Unified.Room==room&&UnifiedChatAllowed(item)&&currentView==labels["assistant"]&&active==null;
        var receive=incomingFiles;
        BindFileRelay(view,room,current,async packet=>{
            var client=await UnifiedChannel(item);
            if(!current()||!view.IsLoaded||!client.UnifiedMember.localContent)throw new OperationCanceledException();
            ChatFile response;
            try{response=await TransferInRoom(client,packet,item.Unified.RoomRevision);}
            catch(UnauthorizedAccessException){response=null;}
            if(response==null||(response.roomRevision!=null&&item.Unified.RoomRevision!=null&&
               response.roomRevision!=item.Unified.RoomRevision)){
                if(current()&&view.IsLoaded)await RecheckUnifiedRoom(item,client,current);
                throw new UnauthorizedAccessException();
            }
            if(current()&&view.IsLoaded&&receive!=null&&response.pendingCount.HasValue){
                var count=response.pendingCount.Value;
                item.Unified.PendingFiles=count;
                receive.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
                if(count>0){
                    var label=String.Format(EnterpriseAttachmentText("{0} 个文件待接收"),count);
                    receive.Content=label;
                    System.Windows.Automation.AutomationProperties.SetName(receive,label);
                }
            }
            return response;
        });
        view.Unloaded+=(s,e)=>{if(relayView==view)relayView=null;};
    }
    async Task RecheckUnifiedRoom(ChatThread item,EnterpriseClient client,Func<bool> current){
        try{
            var rooms=await client.Send(new{action="chat_list"});
            if(!current()||rooms.chats==null)return;
            var grant=rooms.chats.FirstOrDefault(r=>r.id==item.Unified.Room&&!r.external);
            if(grant!=null&&(item.Unified.RoomRevision==null||grant.roomRevision==item.Unified.RoomRevision))return;
            string org=item.Unified.Org;
            RemoveUnifiedChat(item);
            OpenUnifiedBlank(unifiedChatIdentity);
            DrawChatList();ChatView();
            chatHint.Text=UnifiedOwner(org)+" · 原会话授权已结束。";
            if(grant!=null)RefreshUnifiedCompanyRooms(org);
            return;
        }catch(UnauthorizedAccessException){}
        if(current())await RefreshUnifiedIdentities(session);
    }

    async Task<string> EnsureUnifiedEnterpriseRoom(ChatThread item,EnterpriseClient client){
        var state=item.Unified;
        if(state.CustomerModel!=null)throw new InvalidOperationException("客户直连私聊不能转为企业共享会话。");
        if(state.Room!=null)return state.Room;
        var room=await client.Send(new{action="chat_new",request_id=item.Id.ToString("N")});
        if(!UnifiedChatAllowed(item)||String.IsNullOrEmpty(room.chat))throw new UnauthorizedAccessException();
        if(state.Project!=null){
            var result=await client.Send(new{action="chat_move",chat=room.chat,project=state.Project});
            if(!UnifiedChatAllowed(item)||result.project!=state.Project)throw new UnauthorizedAccessException();
        }
        state.Room=room.chat;
        BindUnifiedFileRelay(item);
        return state.Room;
    }
    internal async Task OpenUnifiedEnterpriseChat(string chatId){
        if(session==null||unifiedChatIdentity==""||String.IsNullOrEmpty(chatId))throw new UnauthorizedAccessException();
        await LoadUnifiedThread(UnifiedRoom(unifiedChatIdentity,chatId));
    }
    async void OpenUnifiedThread(ChatThread item,Func<bool> projectCurrent=null){
        if(!UnifiedChatAllowed(item)||(projectCurrent!=null&&!projectCurrent()))return;
        if(item.Unified.CustomerModel!=null&&item.Unified.Employee!=null){
            var previous=chatThread;
            int visit=unifiedOpen;
            var view=currentView;
            if(!await RecheckDirectEmployee(item)||chatThread!=previous||unifiedOpen!=visit||currentView!=view||
               (projectCurrent!=null&&!projectCurrent()))return;
        }
        if(item.Unified.Room==null||item.Unified.Busy){
            ShowView(labels["assistant"]);SelectChat(item);ChatView();return;
        }
        await LoadUnifiedThread(item,projectCurrent);
    }
    async Task LoadUnifiedThread(ChatThread item,Func<bool> projectCurrent=null){
        // A send finishing in the previous room must not supersede a user switch.
        if(openingUnifiedThread!=null&&item==chatThread&&item.Unified.Busy)return;
        EndUnifiedSwitch();
        int ticket=++unifiedOpen;
        var state=item.Unified;
        var previous=currentView;
        var origin=panel.Children.OfType<FrameworkElement>().FirstOrDefault();
        Func<bool> current=()=>UnifiedChatAllowed(item)&&ticket==unifiedOpen&&currentView==previous&&
            (origin==null||panel.Children.Contains(origin))&&(projectCurrent==null||projectCurrent());
        try{
            BeginUnifiedSwitch(item,origin);
            var client=await UnifiedChannel(item);
            if(!current())return;
            var messages=new List<EnterpriseClient.Item>();
            long cursor=0;
            string roomRevision=null;
            EnterpriseClient.Item result;
            do{
                result=await client.Send(new{action="chat_open",chat=state.Room,after=cursor});
                if(!current())return;
                if(result.chat!=state.Room||result.messages==null||result.more&&result.messages.Length==0)
                    throw new InvalidDataException();
                if(cursor==0)roomRevision=result.roomRevision;
                else if(roomRevision!=result.roomRevision)throw new UnauthorizedAccessException();
                foreach(var message in result.messages){
                    if(message.seq<=cursor)throw new InvalidDataException();
                    await StoreMemberMessage(client,client.UnifiedMember,state.Room,message);
                    if(!current())return;
                    messages.Add(message);cursor=message.seq;
                }
            }while(result.more);
            if(result.groupChat||state.RoomRevision!=null&&state.RoomRevision!=roomRevision)
                unassignedFiles.Remove(item);
            if(state.RoomRevision!=null&&state.RoomRevision!=roomRevision){
                item.Draft=null;
                if(chatThread==item){draft.Clear();attached.Clear();}
                state.Request=state.PendingText=null;state.ReplyHint="群聊授权已更新，原草稿已清除。";
                state.Caret=0;state.Top=null;state.InputTop=0;
            }
            state.RoomRevision=roomRevision;
            state.Unread=false;state.LastSeq=cursor;
            if(messages.Count>0)state.MessageTime=messages.Max(message=>message.created);
            state.DefaultTitle=result.defaultTitle;item.Title=result.title;item.GroupChat=result.groupChat;state.Owner=result.memberIds!=null;
            EndUnifiedSwitch();
            ShowView(labels["assistant"]);
            if(!UnifiedChatAllowed(item)||currentView!=labels["assistant"])return;
            SelectChat(item);
            conversation.Clear();displayed.Clear();state.Own.Clear();
            state.TurnUsage=null;
            foreach(var msg in messages){
                if(client.UnifiedMember.canReadBills&&!msg.own&&msg.inputTokens>=0&&msg.outputTokens>=0&&
                   msg.inputTokens<=long.MaxValue-msg.outputTokens){
                    if(state.TurnUsage==null)state.TurnUsage=new Dictionary<int,string>();
                    state.TurnUsage[displayed.Count]=UnifiedOwner(state.Org)+"\n"+
                        TurnTokenDetail(msg.inputTokens.Value,msg.outputTokens.Value);
                }
                conversation.Add(msg.content);state.Own.Add(msg.own);
                displayed.Add((msg.own?"":msg.name+"\n")+msg.content);
            }
            // History reads never dispatch, cancel, or change the original request.
            if(state.ReplyHint==QueueWaiting||state.ReplyHint==QueuePending)state.ReplyHint=null;
            if(result.groupChat&&!result.external){
                if(result.waitingForTurn)state.ReplyHint=QueueWaiting;
                else if(result.pendingSeq>0&&!String.IsNullOrEmpty(result.pendingRequest))state.ReplyHint=QueuePending;
            }
            DrawChatList();ChatView();
        }catch(UnauthorizedAccessException){
            if(current()){
                RemoveUnifiedChat(item);DrawChatList();
                if(updateUnifiedMessages!=null)updateUnifiedMessages();
                else if(chatThread==null&&history!=null&&history.IsLoaded)ChatView();
                HandleUnifiedDenial();
            }
        }catch(Exception){
            if(!current())return;
            if(state.Busy&&item==chatThread)
                chatHint.Text=state.ReplyHint??"消息已提交，对话更新失败，请重新打开本对话核对结果。";
            else MessageBox.Show(this,"暂时无法读取企业对话，请重新打开。");
        }finally{
            if(ticket==unifiedOpen)EndUnifiedSwitch();
        }
    }

    const string QueueWaiting="原请求仍在排队，不会自动重发。可重新打开群聊核对结果。";
    const string QueuePending="原待办尚未执行，不会自动重发。群共享 AI 待授权快照，可用本人问答。";

    static string UnifiedProjectTitle(Feature feature,Feature[] available){
        var same=available.Where(f=>f.Title==feature.Title).Select(f=>f.Project).Distinct()
            .OrderBy(id=>id,StringComparer.Ordinal).ToList();
        return feature.Title+(same.Count>1?" "+(same.IndexOf(feature.Project)+1):"")+" · 通用版";
    }
    Grid unifiedChatHost;
    async void InviteUnifiedMember(ChatThread item){
        if(item!=chatThread||!UnifiedChatAllowed(item)||openingUnifiedThread!=null)return;
        if(item.Unified.CustomerModel!=null){chatHint.Text="客户直连仅限本人。请点新建企业对话后邀请成员。";return;}
        var host=unifiedChatHost;
        var origin=account;
        var org=item.Unified.Org;
        var revision=item.Unified.Revision;
        var target=item.Unified.Room;
        var roomRevision=item.Unified.RoomRevision;
        int visit=unifiedOpen;
        Func<bool> current=()=>visit==unifiedOpen&&openingUnifiedThread==null&&item.Unified.Owner&&
            item.Unified.Room==target&&item.Unified.RoomRevision==roomRevision&&
            host!=null&&host.IsLoaded&&item==chatThread&&UnifiedChatAllowed(item)&&unifiedChatHost==host&&
            account==origin&&item.Unified.Org==org&&item.Unified.Revision==revision&&item.Unified.CustomerModel==null;
        if(!item.Unified.Owner){chatHint.Text="仅对话发起人可邀请成员。";return;}
        if(!current())return;
        try{
            var client=await UnifiedChannel(item);
            if(!current())return;
            var project=item.Unified.Project;
            await InviteInConversation(target,client,client.UnifiedMember,host,current,
                ()=>LoadUnifiedThread(item),notice=>{
                    if(item==chatThread&&account==origin&&UnifiedChatAllowed(item)&&item.Unified.Room==target&&
                       openingUnifiedThread==null)chatHint.Text=notice();
                },
                async ()=>{
                    if(!current()||!item.Unified.Owner||item.Unified.Busy||item.Unified.Room!=null||item.Unified.Project!=project)
                        throw new OperationCanceledException();
                    target=await EnsureUnifiedEnterpriseRoom(item,client);
                    if(!current())throw new OperationCanceledException();
                    return target;
                });
        }catch(Exception){if(current())chatHint.Text="成员名单或邀请结果未确认，请重试。";}
    }
    async void ShowUnifiedAttachments(ChatThread item){
        if(!item.GroupChat&&item.SharedRoom==null){
            await PickEmployeeFiles(item);return;
        }
        ShowUnifiedSharedFiles(item);
    }
    async void ShowUnifiedSharedFiles(ChatThread item){
        if(item!=chatThread||!UnifiedChatAllowed(item)||item.Unified.CustomerModel!=null||
           item.Unified.Room==null&&!item.GroupChat&&item.SharedRoom==null)return;
        try{
            var client=await UnifiedChannel(item);
            if(chatThread!=item)return;
            var room=await EnsureUnifiedEnterpriseRoom(item,client);
            if(item!=chatThread||history==null||!history.IsLoaded)return;
            var revision=item.Unified.RoomRevision;
            ShowChatFiles(room,packet=>{
                if(item!=chatThread||!UnifiedChatAllowed(item)||item.Unified.RoomRevision!=revision)
                    throw new UnauthorizedAccessException();
                return TransferInRoom(client,packet,revision);
            },true,translate:EnterpriseAttachmentText);
        }catch(Exception){if(item==chatThread)chatHint.Text="无法读取企业附件，请核对权限后重试。";}
    }
    async void PinUnifiedRoom(ChatThread item){
        try{
            var client=await UnifiedChannel(item);
            var state=item.Unified;
            var result=await client.Send(new{action="chat_pin",chat=state.Room,pinned=!state.Pinned});
            if(!UnifiedChatAllowed(item))return;
            state.Pinned=result.pinned==1;DrawChatList();
            if(updateUnifiedMessages!=null)updateUnifiedMessages();
        }catch(Exception){if(UnifiedChatAllowed(item))MessageBox.Show(this,"置顶状态未确认，请刷新消息。");}
    }
    async void RenameUnifiedRoom(ChatThread item){
        if(!UnifiedChatAllowed(item))return;
        string previous=item.Title;
        string title=EnterpriseChatLabel("chat_rename",UnifiedDisplayTitle(item));
        if(title==null||title==UnifiedDisplayTitle(item)||!UnifiedChatAllowed(item))return;
        try{
            var client=await UnifiedChannel(item);
            var result=await client.Send(new{action="chat_rename",chat=item.Unified.Room,title});
            if(!UnifiedChatAllowed(item)||item.Title!=previous)return;
            item.Unified.DefaultTitle=false;item.Title=result.title;DrawChatList();
            if(chatThread==item&&history!=null&&history.IsLoaded)ChatView();
        }catch(Exception){
            if(UnifiedChatAllowed(item))MessageBox.Show(this,"重命名未确认，请刷新消息。");
        }
    }
    async Task SendUnifiedEnterprise(string input){
        var item=chatThread;
        var state=item.Unified;
        if(state.Busy||openingUnifiedThread!=null||!UnifiedChatAllowed(item))return;
        if(state.CustomerModel!=null){await SendCustomerEnterprise(item,input);return;}
        if(String.IsNullOrWhiteSpace(input)&&(item.GroupChat||!HasUnassignedFiles(item)))return;
        if(!item.GroupChat){
            if(state.Org!=unifiedChatIdentity)chatHint.Text=EnterpriseAccountText("请先切回本对话所属企业，草稿已保留。");
            else if(!CustomerEnterpriseScope(session,item))
                chatHint.Text=EnterpriseAccountText("请新建企业对话并选择客户直连。原会话和草稿已保留。");
            else if(!HasCustomerEnterpriseProfile(session.Id,null)&&!HasCustomerEnterpriseProfile(session.Id,CustomerMessages)&&
                    !HasCustomerEnterpriseProfile(session.Id,CustomerGenerateContent))
                chatHint.Text=EnterpriseAccountText("当前 AI 服务暂不可用。草稿已保留。");
            else chatHint.Text=state.Employee==null?EnterpriseAccountText("请选择客户直连后在新私聊提问。原草稿已保留。"):
                EnterpriseAccountText("请选择基础岗位直连后在新私聊提问。原草稿已保留。");
            return;
        }
        // Preserve explicit AI questions in the composer, away from the shared discussion.
        if(System.Text.RegularExpressions.Regex.IsMatch(input,@"(?<![A-Za-z0-9_Ａ-Ｚａ-ｚ０-９＿])[@＠][\s\p{Cf}]*[aａ][\p{Cf}]*[iｉ](?![A-Za-z0-9_Ａ-Ｚａ-ｚ０-９＿])",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant)){
            chatHint.Text="群共享 AI 待授权快照。未发送，草稿已保留。个人提问请用本人问答。";
            return;
        }
        if(String.IsNullOrEmpty(state.Room)||String.IsNullOrEmpty(state.RoomRevision)){
            chatHint.Text="请重新打开群聊核对授权，草稿已保留。";return;
        }
        int epoch=chatEpoch;
        var transcript=history;
        var room=state.Room;
        var roomRevision=state.RoomRevision;
        string original=draft.Text;
        int visit=unifiedOpen;
        Func<bool> current=()=>visit==unifiedOpen&&openingUnifiedThread==null&&
            state.Room==room&&state.RoomRevision==roomRevision&&
            UnifiedChatAllowed(item)&&chatThread==item&&epoch==chatEpoch&&
            transcript==history&&transcript.IsLoaded&&currentView==labels["assistant"];
        Action<string> notice=text=>{if(current())chatHint.Text=state.ReplyHint=text;};
        if(System.Text.Encoding.UTF8.GetByteCount(input)>7000){chatHint.Text="企业消息太长，请分开发送。";return;}
        state.Busy=true;draft.IsReadOnly=thinking=true;submit.IsEnabled=false;
        state.ReplyHint=null;chatHint.Text="正在发送给群成员…";
        bool shared=false;
        try{
            var client=await UnifiedChannel(item);
            if(!current()||!item.GroupChat||draft.Text!=original)return;
            if(!client.UnifiedMember.localContent){chatHint.Text="当前服务尚未支持本地保存，草稿已保留。";return;}
            if(state.PendingText!=input){state.PendingText=input;state.Request=Guid.NewGuid().ToString("N");}
            EnterpriseClient.Item result;
            try{
                result=await client.Send(new{action="chat_share",chat=room,request_id=state.Request,
                    content=input,roomRevision});
            }catch(UnauthorizedAccessException){
                if(state.RoomRevision==null||!current())throw;
                result=null;
            }
            if(result==null){
                state.ReplyHint="消息未发送，请核对当前会话权限。";
                await LoadUnifiedThread(item);
                return;
            }
            if(!UnifiedChatAllowed(item)||state.Room!=room||state.RoomRevision!=roomRevision)return;
            if(result.seq<=0)throw new InvalidDataException();
            shared=true;result.content=input;
            await StoreMemberMessage(client,client.UnifiedMember,room,result);
            if(!UnifiedChatAllowed(item)||state.Room!=room||state.RoomRevision!=roomRevision)return;
            if(item==chatThread){if(chatEpoch==epoch&&draft.Text==original)draft.Clear();}
            else if(item.Draft!=null&&item.Draft.text==original)item.Draft.text="";
            state.Request=state.PendingText=null;
            if(current()){
                state.Top=null;
                if(result.seq>state.LastSeq){
                    conversation.Add(input);displayed.Add(original);state.Own.Add(true);
                    state.LastSeq=result.seq;DrawMessages();unifiedHistory.ScrollToEnd();
                }
            }
            if(current())await LoadUnifiedThread(item);
        }catch(UnauthorizedAccessException){
            notice(shared?"消息已提交，无法重新读取群聊，请核对企业授权。":"消息发送被拒绝，请核对企业授权。");
            if(current())HandleUnifiedDenial();
        }catch(EnterpriseClient.RateLimitedException){
            notice(shared?"消息已提交，请稍后重新打开群聊。":"请求过于频繁，发送未确认。");
        }catch(Exception){
            notice(shared?"消息已提交，请重新打开群聊核对结果。":"发送未确认，原草稿已保留。");
        }finally{
            state.Busy=false;
            if(item==chatThread&&UnifiedChatAllowed(item)){
                draft.IsReadOnly=thinking=false;submit.IsEnabled=true;
            }
            if(UnifiedChatAllowed(item))DrawChatList();
        }
    }
}
