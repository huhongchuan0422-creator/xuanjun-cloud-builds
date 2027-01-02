using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

partial class Workspace {
    StackPanel unifiedRail,unifiedPersonal,unifiedManagement;
    readonly List<Action> unifiedServicePriceLabels=new List<Action>();
    Button unifiedChatButton,unifiedProjectsButton,unifiedMessagesButton;
    Border unifiedBusinessBody;
    ChatThread unifiedSettingsThread;
    int unifiedBusinessRevision=-1;
    const string UnifiedBusinessView="企业业务";

    Button UnifiedRailLink(string caption,string icon){
        var link=Nav(caption,caption,icon);
        ToolTipService.SetIsEnabled(link,false);
        // Fit the approved 24-unit drawings into the original 16-DIP icon slots.
        var path=(System.Windows.Shapes.Path)((StackPanel)link.Content).Children[0];
        path.Stretch=Stretch.Uniform;
        path.StrokeStartLineCap=path.StrokeEndLineCap=PenLineCap.Round;
        // The three shared shortcuts have their own selection state, independent of the logo.
        links.Remove(caption);
        link.Margin=new Thickness(8,0,8,0);
        PaintNavigationLink(link,false,false,false,false);
        return link;
    }
    void SelectUnifiedShortcut(Button selected){
        PaintNavigationLink(unifiedChatButton,selected==unifiedChatButton,false,false,false);
        PaintNavigationLink(unifiedProjectsButton,selected==unifiedProjectsButton,false,false,false);
        PaintNavigationLink(unifiedMessagesButton,selected==unifiedMessagesButton,false,false,false);
    }
    void TranslateUnifiedShortcuts(){
        if(unifiedChatButton==null)return;
        foreach(var pair in new[]{Tuple.Create(unifiedChatButton,"对话"),Tuple.Create(unifiedProjectsButton,"项目"),
                                 Tuple.Create(unifiedMessagesButton,"消息")}){
            string label=WalletCopy(pair.Item2);
            ((TextBlock)((StackPanel)pair.Item1.Content).Children[1]).Text=label;
            pair.Item1.ToolTip=label;
            System.Windows.Automation.AutomationProperties.SetName(pair.Item1,label);
        }
        if(session==null)return;
        int language=Math.Max(0,languages.SelectedIndex);
        if(language!=enterpriseLanguageIndex){
            enterpriseLanguageIndex=language;
            if(UnifiedBusinessActive())ApplyEnterpriseLanguage();
            foreach(var refresh in unifiedServicePriceLabels)refresh();
        }
        UpdateIdentityCaption();
        unifiedNewChat=null;
        DrawChatList();
    }
    void InitializeUnifiedRail(){
        unifiedRail=(StackPanel)projectTree.Parent;
        var railScroll=(ScrollViewer)unifiedRail.Parent;
        railScroll.SizeChanged+=(sender,args)=>{
            if(!args.HeightChanged||args.NewSize.Height>=args.PreviousSize.Height||account==null)return;
            var selected=navigationItems.FirstOrDefault(item=>item.IsVisible&&Equals(item.Tag,currentNavigation));
            if(selected!=null)selected.BringIntoView();
        };
        unifiedPersonal=(StackPanel)projectCaption.Parent;
        unifiedChatButton=UnifiedRailLink("对话","M8 20l-5 2 1-6a9 9 0 1 1 4 4M8 11h.5m3.5 0h.5m3.5 0h.5");
        unifiedProjectsButton=UnifiedRailLink("项目","M2 6h8l2 2h10v12H2z M2 6V4h7l2 2");
        unifiedMessagesButton=UnifiedRailLink("消息","M3 4h18v14H9l-5 3v-3H3z M7 9h10M7 13h6");
        unifiedChatButton.Margin=new Thickness(8,10,8,0);
        enterpriseNavigationRoot=new StackPanel{Margin=new Thickness(2,0,2,0)};
        enterpriseNavigationRoot.SetBinding(IsEnabledProperty,new Binding("IsEnabled"){Source=enterpriseLayout});
        unifiedRail.Children.Insert(0,unifiedChatButton);
        unifiedRail.Children.Insert(1,enterpriseNavigationRoot);
        unifiedRail.Children.Insert(2,unifiedProjectsButton);
        unifiedRail.Children.Insert(unifiedRail.Children.IndexOf(chatList),unifiedMessagesButton);
        projectTree.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
            if(active!=null)SelectUnifiedShortcut(unifiedProjectsButton);
        }));

        // Reuse only the original business surface and notice. The general window owns the frame.
        var shell=EnsureEnterpriseShell();
        shell.Children.Remove(enterpriseLayout);
        shell.Children.Remove(enterpriseNotice);
        var root=(DockPanel)((Border)layers.Children[0]).Child;
        DockPanel.SetDock(enterpriseNotice,Dock.Bottom);
        root.Children.Insert(root.Children.Count-1,enterpriseNotice);
        unifiedBusinessBody=new Border{Child=enterpriseLayout,Background=Brushes.White};
        unifiedBusinessBody.SetBinding(HeightProperty,new Binding("ActualHeight"){Source=scroll});
        unifiedBusinessBody.Unloaded+=(s,e)=>{
            if(enterpriseLayout.Children.Count>0&&!panel.Children.Contains(unifiedBusinessBody))LeaveUnifiedBusiness();
        };
        UnifiedViewRequest=RouteUnifiedView;
        UnifiedConversationRequest=RouteUnifiedConversation;
    }
    bool UnifiedBusinessActive(){
        return session!=null&&account!=null&&enterprise!=null&&enterprise.SessionRevision==unifiedBusinessRevision;
    }
    void ConfigureUnifiedBusinessNavigation(bool enterpriseActive){
        if(unifiedRail==null){
            if(session==null)return;
            InitializeUnifiedRail();
        }
        var loggedIn=session!=null;
        var left=(DockPanel)navigationRail.Child;
        var visible=loggedIn?Visibility.Visible:Visibility.Collapsed;
        unifiedChatButton.Visibility=unifiedProjectsButton.Visibility=unifiedMessagesButton.Visibility=visible;
        if(loggedIn&&unifiedPersonal.Parent==left){
            foreach(string name in OptionalPersonalNavigation)
                ((System.Windows.Shapes.Path)((StackPanel)links[name].Content).Children[0]).Stretch=Stretch.Uniform;
            left.Children.Remove(unifiedPersonal);
            unifiedRail.Children.Insert(1,unifiedPersonal);
            unifiedPersonal.Margin=new Thickness(8,0,8,0);
            projectTree.Visibility=Visibility.Collapsed;
        }else if(!loggedIn&&unifiedPersonal.Parent==unifiedRail){
            foreach(string name in OptionalPersonalNavigation)
                ((System.Windows.Shapes.Path)((StackPanel)links[name].Content).Children[0]).ClearValue(System.Windows.Shapes.Shape.StretchProperty);
            unifiedRail.Children.Remove(unifiedPersonal);
            left.Children.Insert(1,unifiedPersonal);
            unifiedPersonal.Margin=new Thickness(8,10,8,0);
            projectTree.Visibility=Visibility.Visible;
        }
        projectCaption.Visibility=loggedIn?Visibility.Collapsed:Visibility.Visible;
        foreach(var link in links.Values)ToolTipService.SetIsEnabled(link,false);
        int revision=enterpriseActive&&loggedIn&&account!=null?enterprise.SessionRevision:-1;
        if(revision==unifiedBusinessRevision)return;
        LeaveUnifiedBusiness();
        unifiedBusinessRevision=revision;
        navigationItems.Clear();
        unifiedServicePriceLabels.Clear();
        managementLocaleControls.Clear();
        enterpriseNavigationRoot.Children.Clear();
        unifiedManagement=null;
        managementExpanded=false;
        unifiedPersonal.Visibility=revision>=0?Visibility.Collapsed:Visibility.Visible;
        links[PersonalizationPage].Visibility=unifiedPersonal.Visibility;
        if(revision<0||account.role=="guest")return;
        enterpriseLanguageIndex=Math.Max(0,languages.SelectedIndex);
        var group=enterpriseNavigationRoot;
        AddUnifiedBusinessLink(group,"我的应用",()=>OpenUnifiedBusiness("我的应用",EnterpriseMyApplications));
        if(account.role=="admin"){
            var services=new StackPanel{Tag="企业服务",Visibility=Visibility.Collapsed};
            var serviceOrg=account.org;
            var serviceMember=account.id;
            var serviceGrant=account.grantRevision;
            Func<bool> serviceCurrent=()=>services.Parent==group&&revision==unifiedBusinessRevision&&
                UnifiedBusinessActive()&&account.role=="admin"&&account.org==serviceOrg&&
                account.id==serviceMember&&account.grantRevision==serviceGrant;
            int serviceLoad=0;
            AddUnifiedBusinessLink(group,"企业服务",async()=>{
                if(!serviceCurrent())return;
                int load=++serviceLoad;
                bool collapse=services.Visibility==Visibility.Visible;
                // Even a failed read previously created six links. Reopening must fetch
                // the current catalogue, not reuse that first set or its price labels.
                services.Visibility=Visibility.Collapsed;
                navigationItems.RemoveAll(link=>link.Parent==services);
                unifiedServicePriceLabels.Clear();
                services.Children.Clear();
                if(collapse)return;
                Func<bool> currentLoad=()=>load==serviceLoad&&serviceCurrent();
                EnterpriseClient.Item catalog=null;
                try{catalog=await enterprise.Send(new{action="services"});}
                catch(System.Net.WebException){
                    if(currentLoad())
                        ShowLocalizedNotice(()=>InvitationText("服务价格暂不可用，点击服务可重试。"));
                }
                if(!currentLoad())return;
                var railCatalog=catalog;
                if(catalog!=null&&catalog.pricesAvailable==false)
                    railCatalog=new EnterpriseClient.Item{standardCycleRates=catalog.standardCycleRates,standardCycleUsdt=catalog.standardCycleUsdt};
                FillEnterpriseServices(services,left,railCatalog,key=>currentLoad()
                    ?OpenUnifiedBusiness(key=="query"?"知识产权查询":BusinessName(key),()=>EnterpriseServices(key))
                    :Task.CompletedTask);
                foreach(Button link in services.Children){
                    ToolTipService.SetIsEnabled(link,false);
                    var line=link.Content as DockPanel;
                    if(line==null&&Array.Exists(new[]{"patent","copyright","trademark","geo"},key=>Equals(link.Tag,BusinessName(key)))){
                        line=new DockPanel();
                        var missing=EnterpriseLabel("",12);missing.Tag="missing-price";
                        Add(line,missing,Dock.Bottom);
                        var unit=EnterpriseLabel("",12);unit.Tag="service-unit";
                        Add(line,unit,Dock.Right);
                        line.Children.Add(new TextBlock{Text=(string)link.Tag,Tag=link.Tag});
                        link.Content=line;
                        link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    }
                    if(line!=null){
                        // Keep the current quote from FillEnterpriseServices, including its currency estimate.
                        var cells=line.Children.OfType<TextBlock>();
                        var price=cells.First(t=>t.Tag is long||Equals(t.Tag,"missing-price"));
                        var perUnit=cells.First(t=>Equals(t.Tag,"service-unit"));
                        var title=cells.First(t=>Equals(t.Tag,link.Tag));
                        title.TextWrapping=TextWrapping.Wrap;
                        title.TextTrimming=TextTrimming.None;
                        perUnit.Margin=new Thickness(5,1,0,0);
                        perUnit.Foreground=Ink("#526A84");
                        price.Margin=new Thickness(0,3,0,0);
                        price.TextWrapping=TextWrapping.Wrap;
                        link.MinHeight=54.5;
                        var entry=link;
                        bool unavailable=!(price.Tag is long)||(long)price.Tag<=0;
                        unifiedServicePriceLabels.Add(()=>{
                            if(unavailable)price.Text=MeetingText("暂无报价");
                            System.Windows.Automation.AutomationProperties.SetHelpText(entry,perUnit.Text+" · "+price.Text);
                        });
                    }
                    navigationItems.Add(link);
                }
                ApplyEnterpriseNavigationLanguage();
                foreach(var refresh in unifiedServicePriceLabels)refresh();
                HighlightNavigation(currentNavigation);
                services.Visibility=Visibility.Visible;
            });
            group.Children.Add(services);
        }
        unifiedManagement=new StackPanel();
        group.Children.Add(unifiedManagement);
        AddUnifiedBusinessLink(unifiedManagement,"企业管理",async()=>{
            var rooms=await enterprise.Send(new{action="chat_list"});
            if(!UnifiedBusinessActive()||revision!=unifiedBusinessRevision)return;
            managementExpanded=true;
            DrawUnifiedManagement(rooms,null);
            if(unifiedManagement.Children.Count==0)
                ShowLocalizedNotice(()=>"当前企业未授权管理板块。");
        });
        AddUnifiedBusinessLink(group,"数字员工",()=>OpenUnifiedBusiness("数字员工",()=>OpenUnifiedWorkforce()));
        ApplyEnterpriseNavigationLanguage();
    }
    void AddUnifiedBusinessLink(StackPanel parent,string caption,Func<Task> open){
        int revision=unifiedBusinessRevision;
        var button=Quiet(CommandButton(caption,()=>revision==unifiedBusinessRevision?open():Task.CompletedTask));
        button.Tag=caption;
        ToolTipService.SetIsEnabled(button,false);
        if(caption=="我的应用"){
            var row=new DockPanel();
            var icon=new System.Windows.Shapes.Path{
                Data=((System.Windows.Shapes.Path)((StackPanel)links[caption].Content).Children[0]).Data,
                Width=16,Height=16,Stretch=Stretch.Uniform,StrokeThickness=1.55,
                Margin=new Thickness(0,0,9,0),VerticalAlignment=VerticalAlignment.Center};
            icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new Binding("Foreground"){Source=button});
            Add(row,icon,Dock.Left);
            row.Children.Add(new TextBlock{Tag=caption,Text=caption,VerticalAlignment=VerticalAlignment.Center});
            button.Content=row;
        }
        parent.Children.Add(button);
        navigationItems.Add(button);
    }
    void SyncUnifiedManagement(string org,string revision,EnterpriseClient.Item directory){
        if(!UnifiedBusinessActive()||org!=account.org||revision!=account.grantRevision||
            unifiedManagement==null||managementExpanded||directory.sections==null)return;
        DrawUnifiedManagement(directory,null);
    }
    void DrawUnifiedManagement(EnterpriseClient.Item directory,string target){
        if(unifiedManagement==null)return;
        navigationItems.RemoveAll(b=>Equals(b.Tag,"企业管理")||
            ((b.Tag as string)??"").StartsWith("local-section:",StringComparison.Ordinal)||
            ((b.Tag as string)??"").StartsWith("conversation:",StringComparison.Ordinal));
        unifiedManagement.Children.Clear();
        ManagementNavigation(unifiedManagement,directory.sections,target);
        foreach(var button in unifiedManagement.Children.OfType<Button>()){
            ToolTipService.SetIsEnabled(button,false);
            navigationItems.Add(Quiet(button));
        }
        ApplyEnterpriseNavigationLanguage();
    }
    void LeaveUnifiedBusiness(){
        if(activeLedgerDialog!=null)activeLedgerDialog.Close();
        ++enterpriseNavigationGeneration;
        enterprisePageLocaleRefresh=null;
        enterprisePageSurface=null;
        enterpriseLayout.Children.Clear();
        enterpriseNotice.Text="";
        activeChat=null;
        unifiedSettingsThread=null;
        currentNavigation=null;
        if(panel.Children.Contains(unifiedBusinessBody))panel.Children.Remove(unifiedBusinessBody);
        StopEnterpriseScreen();
    }
    bool MountUnifiedBusiness(string caption){
        if(!UnifiedBusinessActive()||!SaveNote())return false;
        // Keep only the room selected on entry. The standalone enterprise view uses activeChat.
        var selected=currentView==labels["settings"]?unifiedSettingsThread:
            currentView==labels["assistant"]&&active==null&&history!=null&&history.IsLoaded?chatThread:null;
        if(currentView==labels["assistant"])SaveUnifiedPosition();else ++unifiedOpen;
        LeaveUnifiedBusiness();
        if(caption==labels["settings"]&&UnifiedChatAllowed(selected)&&selected.Unified.Org==account.org&&
           selected.Unified.Revision==account.grantRevision)unifiedSettingsThread=selected;
        LeaveFeature();
        marketGeneration++;
        ClearWalletRecords();
        workHome=null;landingOrbit=null;personalTasks=null;applicationsPanel=null;connections=null;
        currentView=UnifiedBusinessView;
        SetFrameSelection(caption,null);
        ScaleSettingsPage();
        scroll.Margin=scroll.Padding=new Thickness(0);
        scroll.MaxHeight=Double.PositiveInfinity;
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
        scroll.ScrollToTop();
        panel.Children.Clear();
        panel.Children.Add(unifiedBusinessBody);
        SelectNavigation(caption);
        SelectUnifiedShortcut(null);
        return true;
    }
    async Task OpenUnifiedBusiness(string caption,Func<Task> open){
        if(!MountUnifiedBusiness(caption))return;
        var progress=EnterpriseLabel("正在读取…",SectionSize,true);
        progress.Margin=new Thickness(28,20,28,20);
        enterpriseLayout.Children.Add(progress);
        try{await open();}
        finally{
            if(enterpriseLayout.Children.Contains(progress)){
                enterpriseLayout.Children.Clear();
                var retry=new StackPanel{Margin=new Thickness(28,20,28,20)};
                retry.Children.Add(CommandButton("重新读取",()=>OpenUnifiedBusiness(caption,open)));
                retry.Children.Add(Btn(WalletText("返回聊天"),OpenUnifiedConversations));
                enterpriseLayout.Children.Add(retry);
            }
        }
    }
    bool TryOpenUnifiedOptimization(string action){
        var item=chatThread;
        if(!IsUnifiedEnterprise(item))return false;
        int tab;
        switch(action){
            case "改功能":case "加功能":tab=0;break;
            case "开发新系统":tab=1;break;
            case "开发新工具":tab=2;break;
            default:return false;
        }
        if(!UnifiedBusinessActive()||!UnifiedChatAllowed(item)||account.org!=item.Unified.Org||
            account.grantRevision!=item.Unified.Revision||account.role=="guest"){
            chatHint.Text="请先切换到对话所属企业。";
            return true;
        }
        if(item.Unified.Busy){chatHint.Text="请等待当前消息处理完成。";return true;}
        OpenUnifiedOptimization(item,tab);
        return true;
    }
    async void OpenUnifiedOptimization(ChatThread item,int tab){
        int revision=unifiedBusinessRevision;
        Func<bool> valid=()=>revision==unifiedBusinessRevision&&UnifiedBusinessActive()&&
            chatThread==item&&UnifiedChatAllowed(item)&&account.org==item.Unified.Org&&
            account.grantRevision==item.Unified.Revision;
        try{
            await OpenUnifiedBusiness("智能优化",async()=>{
                if(!valid())throw new OperationCanceledException();
                var current=BeginEnterpriseNavigation();
                // An optimization is private to this device. A new conversation needs no server room.
                string target=item.Unified.Room;
                // Unbound private drafts do not require a group directory. Verify the
                // current membership instead, retaining the directory checks for rooms/projects.
                bool personalDraft=target==null&&item.Unified.Project==null;
                var directory=await enterprise.Send(new{action=personalDraft?"me":"chat_list"});
                if(!current()||!valid())return;
                if((personalDraft&&(!SameMember(account,directory)||directory.role=="guest"))||
                   !OptimizationAllowed(item,directory,target,item.Unified.Project,item.Unified.RoomRevision))
                    throw new UnauthorizedAccessException();
                await RenderEnterpriseConversation(target,directory,tab);
                if(valid()&&activeChat==target)SelectUnifiedShortcut(unifiedChatButton);
            });
        }catch(OperationCanceledException){}
        catch(UnauthorizedAccessException){if(valid())HandleUnifiedDenial();}
        catch(Exception){if(valid()&&panel.Children.Contains(unifiedBusinessBody))ShowAccountNotice("未能打开智能优化，请重试。");}
    }
    static bool LocalManagementGrant(EnterpriseClient.Item item){
        return item!=null&&item.localOnly&&String.IsNullOrEmpty(item.chat)&&String.IsNullOrEmpty(item.roomRevision)&&
            item.id!=null&&System.Text.RegularExpressions.Regex.IsMatch(item.id,@"\Alocal-default-v1-[0-9a-f]{64}\z")&&
            defaultManagementSections.Contains(item.title);
    }
    static bool SameLocalManagementGrant(EnterpriseClient.Item expected,EnterpriseClient.Item actual){
        return LocalManagementGrant(expected)&&LocalManagementGrant(actual)&&
            actual.id==expected.id&&actual.title==expected.title;
    }
    string LocalManagementKey(EnterpriseClient.Item section){
        if(!UnifiedBusinessActive()||!HasUnifiedMember(account)||!LocalManagementGrant(section))
            throw new UnauthorizedAccessException();
        return "local-section:"+new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(
            new[]{session.Id,account.org,account.id,account.grantRevision,section.id});
    }
    async Task OpenLocalManagement(EnterpriseClient.Item expected){
        if(!LocalManagementGrant(expected)||!UnifiedBusinessActive()||!HasUnifiedMember(account)||account.role=="guest")
            throw new UnauthorizedAccessException();
        var owner=session;
        var member=account;
        int epoch=enterprise.SessionRevision;
        Func<bool> valid=()=>owner==session&&SameMember(member,account)&&UnifiedBusinessActive()&&
            epoch==enterprise.SessionRevision&&HasUnifiedMember(member);
        await OpenUnifiedBusiness("local-section:"+expected.id,async()=>{
            if(!valid())return;
            var current=BeginEnterpriseNavigation();
            var directory=await enterprise.Send(new{action="chat_list"});
            if(!current()||!valid())return;
            var section=directory.sections==null?null:directory.sections.SingleOrDefault(
                item=>SameLocalManagementGrant(expected,item));
            if(section==null)throw new UnauthorizedAccessException();
            var grant=await enterprise.Send(new{action="section_open",section=section.id});
            if(!current()||!valid())return;
            if(!SameLocalManagementGrant(section,grant))throw new UnauthorizedAccessException();
            await RenderEnterpriseConversation(null,directory,-1,section);
        });
    }
    static bool OptimizationAllowed(ChatThread item,EnterpriseClient.Item directory,string room,string project,string revision){
        if(item.Unified.Room!=room||item.Unified.Project!=project||directory==null)return false;
        if(project!=null&&(directory.projects==null||!directory.projects.Any(p=>p.id==project)))return false;
        return room==null||directory.chats!=null&&directory.chats.Any(r=>r.id==room&&!r.external&&r.project==project&&
            (revision==null||r.roomRevision==revision));
    }

    // The thread or member is discarded on account or grant changes. No shared chat, attachment relay,
    // saved project text or other model's turns form part of an optimization prompt.
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,
        Dictionary<Tuple<int,string,string,string,string,string,string>,List<string>>> optimizationHistory=
        new System.Runtime.CompilerServices.ConditionalWeakTable<object,
            Dictionary<Tuple<int,string,string,string,string,string,string>,List<string>>>();

    async Task SendCustomerOptimization(ChatThread thread,EnterpriseClient.Item roomInfo,string target,
            OptimizationState view,TextBox entry,StackPanel transcript,EnterpriseClient.Item section=null){
        var owner=session;
        var member=account;
        int tab=view.Tab,epoch=enterprise.SessionRevision;
        bool management=section!=null;
        bool localManagement=management&&section.localOnly;
        if((management?(tab< -1||String.IsNullOrEmpty(section.id)||
                         (localManagement?!LocalManagementGrant(section):
                             section.chat!=target||String.IsNullOrEmpty(section.roomRevision))):
                     tab<0||thread==null||!UnifiedChatAllowed(thread))||
           tab>=OptimizationViews.Length||view.DirectRequest!=null||
           owner==null||member==null||member.role=="guest"||!member.localContent){
            ShowAccountNotice("请从获授权的企业对话进入智能优化。未发送。");return;
        }
        var room=management?section.chat:thread.Unified.Room;
        var project=management?section.id:thread.Unified.Project;
        var revision=localManagement?LocalManagementKey(section):
            management?section.roomRevision:roomInfo==null?null:roomInfo.roomRevision;
        var selected=management?null:thread.Unified.CustomerModel;
        object historyOwner=management?(object)(enterprise.UnifiedMember??member):thread;
        Func<bool> current=()=>{
            OptimizationState shown;
            if(!entry.IsLoaded||!transcript.IsLoaded||owner!=session||!SameMember(member,account)||
               epoch!=enterprise.SessionRevision||!UnifiedBusinessActive()||!HasUnifiedMember(member))return false;
            bool optimizing=enterpriseOptimizationViews.TryGetValue(target,out shown);
            if(tab==-1?optimizing:!optimizing||shown!=view||view.Tab!=tab)return false;
            if(localManagement)return activeChat==null&&target==revision&&LocalManagementKey(section)==revision;
            if(management)return activeChat==target&&section.chat==target&&section.roomRevision==revision;
            return thread==chatThread&&UnifiedChatAllowed(thread)&&thread.Unified.Org==member.org&&
                thread.Unified.Revision==member.grantRevision&&thread.Unified.CustomerModel==selected&&
                thread.Unified.Room==room&&thread.Unified.Project==project&&
                (room==null?roomInfo==null:room==target&&roomInfo!=null&&roomInfo.id==room&&!roomInfo.external);
        };
        if(!current()){ShowAccountNotice("企业或项目已变化，未发送。");return;}
        CustomerModelSettings settings;
        try{
            settings=selected!=null?ReadSelectedProfile(owner.Id,selected):
                management?ReadCustomerModel(owner.Id):ChooseCustomerEnterpriseProfile(owner.Id);
        }catch(Exception){settings=null;}
        if(!current())return;
        if(settings==null){ShowAccountNotice("未选择可用模型，未发送。草稿已保留。");return;}
        string credential=CustomerChatProfileKey(settings);
        if(selected!=null&&(selected.Endpoint!=settings.Endpoint||selected.Model!=settings.Model||
           selected.Protocol!=settings.Protocol||selected.Credential!=credential)){
            ShowAccountNotice("客户连接已变更，请重新选择。未发送，草稿已保留。");return;
        }
        var context=optimizationHistory.GetOrCreateValue(historyOwner);
        var key=Tuple.Create(tab,project,revision,settings.Endpoint,settings.Model,settings.Protocol,credential);
        List<string> prior;
        if(!context.TryGetValue(key,out prior))context.Add(key,prior=new List<string>());
        string original=entry.Text,area=tab<0?section.title:MeetingText(OptimizationViews[tab]);
        string input=original;
        var files=view.DirectFiles.ToArray();
        var versions=new Dictionary<string,string>(view.DirectVersions,StringComparer.OrdinalIgnoreCase);
        var labelsByPath=CustomerFileLabels(view.DirectIds,files);
        Action<string,string> observed=(file,digest)=>{
            string expected;
            if(!versions.TryGetValue(file,out expected)||expected!=digest)throw new CustomerFileChangedException();
            versions.Remove(file);
        };
        var destination=CustomerModelEndpoint(settings.Endpoint).Authority;
        if(!ConfirmEnterpriseAction("确认直连客户模型",UnifiedOwner(member.org)+" · "+area+"\n"+settings.Model+
            " · "+destination+"\n将本次输入和本栏目同一连接的 "+prior.Count/2+" 轮直连记录发往该接口，由客户接口计费。不会发送到企业群聊。"+
            (files.Length==0?"":"\n本次附件："+String.Join("、",files.Select(file=>labelsByPath[file]))),"确认发送")||
            !current()||entry.Text!=original||!view.DirectFiles.SequenceEqual(files))return;

        var stop=view.DirectRequest=new CancellationTokenSource();
        var status=EnterpriseLabel("正在核对企业与项目授权…");
        status.Name="OptimizationDirectStatus";
        status.TextWrapping=TextWrapping.Wrap;
        var cancel=Btn("停止请求",()=>stop.Cancel());
        cancel.Name="StopCustomerOptimization";
        transcript.Children.Add(status);transcript.Children.Add(cancel);
        cancel.BringIntoView();
        RoutedEventHandler leave=(s,e)=>stop.Cancel();
        entry.Unloaded+=leave;
        Func<Task> verify=async()=>{
            stop.Token.ThrowIfCancellationRequested();
            if(!current())throw new OperationCanceledException();
            var me=await enterprise.Send(new{action="me"});
            if(!current())throw new OperationCanceledException();
            if(!SameMember(member,me)||me.role=="guest"||!me.localContent)throw new UnauthorizedAccessException();
            if(localManagement){
                var localGrant=await enterprise.Send(new{action="section_open",section=section.id});
                if(!current())throw new OperationCanceledException();
                if(!SameLocalManagementGrant(section,localGrant))throw new UnauthorizedAccessException();
            }else if(room!=null||project!=null){
                var list=await enterprise.Send(new{action="chat_list"});
                if(!current())throw new OperationCanceledException();
                if(management){
                    if(list.sections==null||!list.sections.Any(r=>r.id==section.id&&r.chat==room&&r.title==section.title))
                        throw new UnauthorizedAccessException();
                    // Request the current grant without fetching the conversation body.
                    var grant=await enterprise.Send(new{action="chat_open",chat=room,after=long.MaxValue});
                    if(!current())throw new OperationCanceledException();
                    if(grant.chat!=room||grant.external||grant.groupChat||grant.roomRevision!=revision)
                        throw new UnauthorizedAccessException();
                }else if(!OptimizationAllowed(thread,list,room,project,revision))throw new UnauthorizedAccessException();
            }
            stop.Token.ThrowIfCancellationRequested();
            var latest=selected!=null?ReadSelectedProfile(owner.Id,selected):
                ReadCustomerProfile(owner.Id,CustomerRawOnly(settings.Protocol)?settings.Protocol:null);
            if(latest==null||latest.Endpoint!=settings.Endpoint||latest.Model!=settings.Model||
               latest.Protocol!=settings.Protocol||CustomerChatProfileKey(latest)!=credential)
                throw new OperationCanceledException();
        };
        byte[] data=null;
        bool sent=false;
        var meter=new CustomerToolMeter(settings.Protocol);
        bool allowTool=selected!=null&&selected.AllowTextTool;
        var partialAnswer=EnterpriseLabel("",BodySize);
        partialAnswer.TextWrapping=TextWrapping.Wrap;
        int previewRound=0;
        Func<bool> live=()=>view.DirectRequest==stop&&!stop.IsCancellationRequested&&current();
        try{
            bool native=CustomerRawOnly(settings.Protocol);
            bool streaming=settings.Protocol==CustomerGenerateContent?ValidateCustomerDestination(settings):
                selected==null||selected.UseStream;
            data=await Task.Run(()=>native?CustomerNativeTextPayload(settings,input,prior,streaming,files,observed,
                allowTool?CustomerNativeReadTextDefinition(settings.Protocol):null):
                CustomerModelPayload(settings.Model,input,false,prior,settings.Protocol,files,observed,streaming,allowTool),stop.Token);
            if(versions.Count!=0)throw new CustomerFileChangedException();
            await verify();
            if(entry.Text!=original||!view.DirectFiles.SequenceEqual(files))throw new OperationCanceledException();
            status.Text="正在直接请求 "+settings.Model+"…";
            CustomerModelResponse response;
            while(true){
                int round=++previewRound;
                partialAnswer.Text="";
                Action<string> receive=streaming?EnterpriseStreamPreview(settings,()=>live()&&previewRound==round,
                    fragment=>{
                        if(!transcript.Children.Contains(partialAnswer))transcript.Children.Add(partialAnswer);
                        partialAnswer.Inlines.Add(new System.Windows.Documents.Run(fragment));
                    }):null;
                sent=true;
                meter.Begin();
                response=!management&&selected!=null?
                    await SendTopicModel(thread,round==1?"对话":"工具续发",settings,data,stop.Token,receive):
                    await SendCustomerModel(settings,data,stop.Token,receive);
                meter.Record(response);
                await verify();
                if(!allowTool)break;
                var turn=native?(ICustomerToolReview)CustomerNativeToolTurn.Read(settings,data,response):
                    CustomerToolTurn.Read(settings,data,response);
                if(!CanReviewCustomerTextTools(turn))break;
                var approved=ReviewCustomerTextTools(turn,live,stop.Token,files.Select(file=>labelsByPath[file]).ToArray(),settings.Protocol);
                if(approved==null){status.Text="已取消工具调用，未回传文件。";return;}
                await verify();
                if(!live()||!selected.AllowTextTool||!view.DirectFiles.SequenceEqual(files))
                    throw new OperationCanceledException();
                var next=native?((CustomerNativeToolTurn)turn).Continue(settings,approved,live,stop.Token):
                    ((CustomerToolTurn)turn).Continue(settings,approved,live,stop.Token);
                Array.Clear(data,0,data.Length);data=next;
            }
            string message;
            var answer=native?CustomerNativeTextAnswer(response,settings,out message,false):
                CustomerStreamText(response,settings.Model,settings.Protocol,out message,false);
            status.Text=message;
            if(answer==null)return;
            prior.Add(input);prior.Add(answer);
            status.Text=area+" · "+settings.Model+" · 仅本人可见\n"+message;
            transcript.Children.Add(EnterpriseLabel(original,BodySize));
            var text=EnterpriseLabel(answer,BodySize);
            text.TextWrapping=TextWrapping.Wrap;
            transcript.Children.Add(text);
            if(entry.Text==original)entry.Clear();
            view.ClearFiles();
            status.BringIntoView();
        }catch(CustomerFileChangedException){
            status.Text="附件已更改，未发送。请移除后重新选择。";
        }catch(UnauthorizedAccessException){
            optimizationHistory.Remove(historyOwner);
            if(current()){status.Text="当前企业或项目授权已变更。";HandleUnifiedDenial();}
        }catch(OperationCanceledException){
            status.Text=sent?"请求已发出，已停止接收结果，草稿已保留。":"已停止，未发送。";
        }catch(Exception){
            status.Text=sent?"未能确认客户接口结果，请核对后再试。草稿已保留。":
                "未能确认授权、客户连接或附件格式。未发送，草稿已保留。";
        }finally{
            ++previewRound;
            transcript.Children.Remove(partialAnswer);
            if(current())status.Text+=meter.Summary();
            entry.Unloaded-=leave;
            transcript.Children.Remove(cancel);
            view.DirectRequest=null;
            if(data!=null)Array.Clear(data,0,data.Length);
            stop.Dispose();
        }
    }

    async Task RouteUnifiedConversation(string target){
        if(!UnifiedBusinessActive())return;
        if(target==null){
            OpenUnifiedConversations();
            if(!managementExpanded)return;
        }
        var current=BeginEnterpriseNavigation();
        var directory=await enterprise.Send(new{action="chat_list"});
        if(!current()||!UnifiedBusinessActive())return;
        DrawUnifiedManagement(directory,target);
        if(String.IsNullOrEmpty(target))return;
        if(directory.sections!=null&&directory.sections.Any(s=>s.chat==target))
            await OpenUnifiedBusiness("conversation:"+target,()=>RenderEnterpriseConversation(target,directory));
        else await OpenUnifiedEnterpriseChat(target);
    }
    bool RouteUnifiedView(string name){
        if(session==null)return false;
        if(name=="项目"){
            OpenUnifiedProjectPage();
            return true;
        }
        if(name=="对话"){OpenUnifiedConversations();return true;}
        if(name=="消息"){
            OpenUnifiedMessages();
            if(unifiedMessages!=null&&panel.Children.Contains(unifiedMessages))SelectUnifiedShortcut(unifiedMessagesButton);
            return true;
        }
        bool enterprisePack=name=="玄钧AI新服务包"&&account!=null;
        if(enterprisePack){
            if(!UnifiedBusinessActive()){HandleUnifiedDenial();return true;}
            name=labels["wallet"];
        }
        if(UnifiedBusinessActive()){
            int language=Math.Max(0,languages.SelectedIndex);
            if(language!=enterpriseLanguageIndex){enterpriseLanguageIndex=language;ApplyEnterpriseLanguage();}
            if(name==UnifiedBusinessView)return true;
            if(name==labels["wallet"]||name==labels["benefits"]||name==labels["eco"]||name==labels["settings"]){
                if(MountUnifiedBusiness(name)){
                    currentView=name;
                    TryShowUnifiedAccountPage(name);
                    if(enterprisePack)
                        ShowAccountNotice("企业版 · "+UnifiedOwner(account.org)+"　服务包仅供查账，暂未开放企业购包。");
                }
                return true;
            }
            if(name=="工作台"){
                if(currentView!=UnifiedBusinessView)OpenUnifiedConversations();
                return true;
            }
        }
        if(panel.Children.Contains(unifiedBusinessBody))LeaveUnifiedBusiness();
        HighlightNavigation("");
        SelectUnifiedShortcut(name==labels["assistant"]?unifiedChatButton:null);
        return false;
    }
}
