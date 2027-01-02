using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

sealed partial class EnterpriseClient {
    internal Item UnifiedMember {get;private set;}
    internal async Task BindMember(Item choice) {
        bearer=choice.token;
        choice.token=null;
        ++sessionRevision;
        var me=await Send(new{action="me"});
        if(me.id!=choice.id||me.org!=choice.org||me.grantRevision!=choice.grantRevision)
            throw new UnauthorizedAccessException();
        UnifiedMember=me;
    }
    internal void UseMember(EnterpriseClient source){
        bearer=source.bearer;
        UnifiedMember=source.UnifiedMember;
        ++sessionRevision;
    }
}

partial class Workspace {
    sealed partial class CenterSession {
        internal EnterpriseClient.Item[] Memberships(){
            var result=Call<EnterpriseClient.Item>("enterprise_identity",new{action="memberships"});
            if(result==null||result.members==null)throw new InvalidDataException();
            return result.members;
        }
        internal EnterpriseClient.Item SelectMember(EnterpriseClient.Item member){
            var result=Call<EnterpriseClient.Item>("enterprise_identity",
                new{action="select",member.id,member.org,member.grantRevision});
            if(result==null||String.IsNullOrEmpty(result.token)||!SameMember(result,member))
                throw new UnauthorizedAccessException();
            return result;
        }
    }

    static bool SameMember(EnterpriseClient.Item a,EnterpriseClient.Item b){
        return a!=null&&b!=null&&a.org==b.org&&a.id==b.id&&a.grantRevision==b.grantRevision;
    }
    // A local routing hint only. No login state, addresses, names or credentials are persisted.
    static string EditionKey(string user,EnterpriseClient.Item member){
        var data=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(
            member==null?new[]{user}:new[]{user,member.org,member.id});
        using(var hash=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(data))).Replace("-","");
    }
    static string EditionPath(string user){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "XuanjunU1","Identity",EditionKey(user,null)+".pref");
    }
    static string LastEdition(string user){
        try{
            string path=EditionPath(user);
            if(!File.Exists(path))return null;
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            using(var reader=new StreamReader(file))
                return file.Length==64?reader.ReadToEnd():"-";
        }catch(IOException){return "-";}
        catch(UnauthorizedAccessException){return "-";}
    }
    static void RememberEdition(string user,EnterpriseClient.Item member){
        try{
            string path=EditionPath(user);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Multiple windows share the last explicit choice, never the active navigation.
            string pending=path+"."+Guid.NewGuid().ToString("N");
            try{
                File.WriteAllText(pending,member==null?"-":EditionKey(user,member));
                if(File.Exists(path))File.Replace(pending,path,null);
                else{
                    try{File.Move(pending,path);}
                    catch(IOException){if(!File.Exists(path))throw;File.Replace(pending,path,null);}
                }
            }finally{if(File.Exists(pending))File.Delete(pending);}
        }catch(IOException){}
        catch(UnauthorizedAccessException){}
    }
    bool limitStartupRoomSync;
    async Task<EnterpriseClient> RestoreEdition(CenterSession owner,string key){
        if(key==null||key.Length!=64)return null;
        try{
            var member=await Task.Run(()=>owner.Memberships().SingleOrDefault(m=>m!=null&&
                !String.IsNullOrWhiteSpace(m.org)&&!String.IsNullOrWhiteSpace(m.id)&&
                !String.IsNullOrWhiteSpace(m.company)&&!String.IsNullOrWhiteSpace(m.grantRevision)&&
                EditionKey(owner.Id,m)==key));
            if(member==null)return null;
            var selected=await Task.Run(()=>owner.SelectMember(member));
            var client=new EnterpriseClient();
            await client.BindMember(selected);
            return client;
        }catch(CenterSession.Expired){throw;}
        catch(Exception){return null;}
    }
    void StartUnifiedEdition(string key,EnterpriseClient restored){
        limitStartupRoomSync=key!=null;
        if(restored==null)return;
        var member=restored.UnifiedMember;
        memberships.Add(member.org,member);
        memberClients.Add(member.org,Task.FromResult(restored));
        lastCompanies.Add(member.org);
        enterprise.UseMember(restored);
        account=member;
        ApplyUnifiedIdentity(false);
    }
    readonly Dictionary<string,EnterpriseClient.Item> memberships=new Dictionary<string,EnterpriseClient.Item>();
    readonly Dictionary<string,Task<EnterpriseClient>> memberClients=new Dictionary<string,Task<EnterpriseClient>>();
    readonly List<string> lastCompanies=new List<string>();
    readonly HashSet<string> pinnedCompanies=new HashSet<string>();
    Button identityButton;
    readonly Popup identityPopup=new Popup{Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
    int membershipRead,memberSelection;
    const string MembershipReadFailed="暂时无法核对企业授权，请刷新。";
    string membershipStatus="尚未读取企业授权。";
    Action refreshIdentityChoices;

    // Match the two edition icons and the switch mark in the approved desktop header.
    static readonly ControlTemplate editionSwitch=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Border x:Name='Face' Background='#eff6ff' CornerRadius='8' Padding='{TemplateBinding Padding}' BorderBrush='Transparent' BorderThickness='1'>
  <StackPanel Orientation='Horizontal' VerticalAlignment='Center' HorizontalAlignment='Center'>
   <Viewbox Width='18' Height='18'><Canvas Width='24' Height='24'>
    <Path x:Name='EditionIcon' Stroke='#104e9c' StrokeThickness='1.7' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
     Data='M16 8a4 4 0 1 1-8 0a4 4 0 0 1 8 0M4 21a8 6 0 0 1 16 0'/>
   </Canvas></Viewbox>
   <TextBlock Text='{TemplateBinding Content}' Foreground='#104e9c' FontSize='14' VerticalAlignment='Center' Margin='6,0' MaxWidth='88' TextTrimming='CharacterEllipsis'/>
   <Viewbox Width='18' Height='18'><Canvas Width='24' Height='24'>
    <Path Stroke='#104e9c' StrokeThickness='1.7' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
     Data='M3 8h18l-4-4M21 16H3l4 4'/>
   </Canvas></Viewbox>
  </StackPanel>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='Tag' Value='企业版'>
   <Setter TargetName='EditionIcon' Property='Data' Value='M3 21V4h12v17M15 10h6v11M1 21h22M7 8h4m-4 4h4m-4 4h4'/>
  </Trigger>
  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='#e0edff'/></Trigger>
  <Trigger Property='IsPressed' Value='True'><Setter TargetName='Face' Property='Background' Value='#d4e6ff'/></Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Face' Property='BorderBrush' Value='#0759c7'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
    void UpdateIdentityCaption(){
        var key=account==null?"通用版":"企业版";
        identityButton.Tag=key;
        var edition=WalletCopy(key);
        var name=account==null?edition:edition+" · "+UnifiedOwner(account.org);
        identityButton.Content=edition;
        identityButton.ToolTip=name+" · "+WalletCopy("切换版本");
        System.Windows.Automation.AutomationProperties.SetName(identityButton,name+"，"+WalletCopy("切换版本"));
    }
    void AddUnifiedIdentityButton(DockPanel head){
        expireBenefit.Tick+=CheckDisplayedBillAccess;
        identityButton=Btn("通用版",ShowIdentityChoices);
        identityButton.Name="UnifiedIdentity";
        identityButton.Template=editionSwitch;
        identityButton.FocusVisualStyle=null;
        identityButton.UseLayoutRounding=true;
        identityButton.SnapsToDevicePixels=true;
        identityButton.Height=36;
        identityButton.Margin=new Thickness(6,0,4,0);
        identityButton.VerticalAlignment=VerticalAlignment.Center;
        identityButton.Visibility=Visibility.Collapsed;
        identityPopup.PlacementTarget=identityButton;
        identityPopup.Closed+=(s,e)=>{++memberSelection;refreshIdentityChoices=null;identityPopup.Child=null;};
        Add(head,identityButton,Dock.Left);
        Action fit=()=>{
            bool small=identityButton.Visibility==Visibility.Visible&&head.ActualWidth<970;
            accountButton.MaxWidth=small?68:106;
            identityButton.Padding=new Thickness(small?6:12,5,small?6:12,5);
            if(session!=null)UpdateIdentityCaption();
        };
        head.SizeChanged+=(s,e)=>fit();
        identityButton.IsVisibleChanged+=(s,e)=>fit();
        Closed+=(s,e)=>identityPopup.IsOpen=false;
    }
    static readonly DataTemplate numberedCompany=(DataTemplate)System.Windows.Markup.XamlReader.Parse(@"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
 <DockPanel DataContext='{Binding DataContext,RelativeSource={RelativeSource AncestorType=Button}}'>
  <TextBlock DockPanel.Dock='Right' Text='{Binding Suffix}'/>
  <TextBlock Text='{Binding Company}' TextTrimming='CharacterEllipsis'/>
 </DockPanel>
</DataTemplate>");
    static Button IdentityChoiceButton(string label,Action action){
        var button=Btn(label,action);
        button.BorderThickness=new Thickness(1);
        button.FocusVisualStyle=null; // The shared rounded template draws its own keyboard-focus outline.
        return button;
    }
    void ShowIdentityChoices(){
        if(session==null)return;
        if(identityPopup.IsOpen){identityPopup.IsOpen=false;return;}
        var form=new StackPanel();
        var search=new TextBox{Name="UnifiedOrgSearch",Template=RoundedInput,FocusVisualStyle=null,Padding=new Thickness(8),
            Background=Ink("#ffffff"),BorderBrush=Ink("#c9d9ec"),BorderThickness=new Thickness(1),
            Margin=new Thickness(0,4,0,6),ToolTip=WalletCopy("搜索企业")};
        var items=new StackPanel();
        var note=Text(membershipStatus);
        form.Children.Add(Text(WalletCopy("切换版本"),17,true));
        var searchLabel=Text(WalletCopy("搜索企业"));
        System.Windows.Automation.AutomationProperties.SetLabeledBy(search,searchLabel);
        form.Children.Add(searchLabel);
        form.Children.Add(search);
        var list=new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            BorderThickness=new Thickness(0),Background=System.Windows.Media.Brushes.Transparent,
            MaxHeight=Math.Max(100,Math.Min(338,ActualHeight-330))};
        form.Children.Add(list);
        form.Children.Add(note);
        var joinTitle=WalletCopy("加入企业");
        var join=IdentityChoiceButton(joinTitle,ShowMembershipInvitations);
        var joinLayer=new Grid();
        joinLayer.Children.Add(join);
        var badgeText=new TextBlock{FontSize=11,FontWeight=FontWeights.SemiBold,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var badge=new Border{Child=badgeText,MinWidth=17,Height=17,Padding=new Thickness(4,0,4,0),
            CornerRadius=new CornerRadius(9),HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,Margin=new Thickness(0,-2,0,0)};
        joinLayer.Children.Add(badge);
        var idleBackground=join.Background;
        var idleBorder=join.BorderBrush;
        var idleForeground=join.Foreground;
        Action<int?> showInvitations=count=>{
            bool pending=count.GetValueOrDefault()>0;
            join.Background=pending?Ink("#0759c7"):idleBackground;
            join.BorderBrush=pending?Ink("#0759c7"):idleBorder;
            join.Foreground=pending?System.Windows.Media.Brushes.White:idleForeground;
            badge.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;
            badge.Background=pending?Ink("#CC391F"):Ink("#E7EEF8");
            badgeText.Foreground=pending?System.Windows.Media.Brushes.White:Ink("#526B85");
            badgeText.Text=count.HasValue?count.Value.ToString():"…";
            var status=count.HasValue?
                String.Format(EnterpriseAccountText("待处理邀请：{0}"),count.Value):
                EnterpriseAccountText("邀请数量未核实");
            join.ToolTip=status;
            System.Windows.Automation.AutomationProperties.SetName(join,joinTitle+" · "+status);
        };
        int inviteRead=0;
        Func<Task> refreshInvitations=async()=>{
            var source=session;
            int attempt=++inviteRead;
            showInvitations(null);
            if(source==null)return;
            Func<bool> active=()=>session==source&&attempt==inviteRead&&identityPopup.IsOpen&&
                ReferenceEquals(identityPopup.Child,form.Parent);
            try{
                var reply=await Task.Run(()=>source.MembershipRequest(new{action="invitations"}));
                if(!active()||reply==null||reply.items==null)return;
                var ids=new HashSet<string>(StringComparer.Ordinal);
                foreach(var item in reply.items){
                    if(item==null||item.state!="pending"||item.role!="staff"||String.IsNullOrWhiteSpace(item.id)||
                       String.IsNullOrWhiteSpace(item.org)||String.IsNullOrWhiteSpace(item.company)||
                       String.IsNullOrWhiteSpace(item.name)||!ids.Add(item.id))return;
                }
                showInvitations(ids.Count);
            }catch(CenterSession.Expired){if(active())ForgetAccount();}
            catch(Exception){if(active())showInvitations(null);}
        };
        var reload=IdentityChoiceButton(WalletCopy("刷新企业列表"),()=>{});
        reload.Click+=async(s,e)=>{
            var owner=session;
            if(owner==null||!reload.IsEnabled)return;
            reload.IsEnabled=false;
            membershipStatus=WalletCopy("正在读取企业授权…");
            if(refreshIdentityChoices!=null)refreshIdentityChoices();
            try{await Task.WhenAll(RefreshUnifiedIdentities(owner),refreshInvitations());}
            finally{reload.IsEnabled=true;}
        };
        var actions=new WrapPanel();
        actions.Children.Add(joinLayer);
        actions.Children.Add(IdentityChoiceButton(WalletCopy("新建企业"),ShowEnterpriseApplication));
        actions.Children.Add(reload);
        form.Children.Add(actions);
        identityPopup.Child=new Border{Width=328,Child=form,Background=Ink("#ffffff"),
            UseLayoutRounding=true,SnapsToDevicePixels=true,
            Padding=new Thickness(14),BorderThickness=new Thickness(1),BorderBrush=Ink("#dce9ff"),CornerRadius=new CornerRadius(12)};
        refreshIdentityChoices=()=>{
            var offset=list.VerticalOffset;
            items.Children.Clear();
            var q=search.Text.Trim();
            Action<string,string> row=(org,name)=>{
                var item=new DockPanel();
                bool pinned=pinnedCompanies.Contains(org);
                if(org.Length>0){
                    var pin=IdentityChoiceButton(WalletCopy(pinned?"取消置顶":"置顶"),()=>{
                        if(!pinnedCompanies.Remove(org))pinnedCompanies.Add(org);
                        if(refreshIdentityChoices!=null)refreshIdentityChoices();
                    });
                    Add(item,pin,Dock.Right);
                }
                bool current=org==(account==null?"":account.org);
                var title=name+(current?" · "+WalletCopy("当前"):lastCompanies.Contains(org)?" · "+WalletCopy("最近使用"):"");
                var pick=IdentityChoiceButton(title,()=>{});
                pick.Tag=org;pick.ToolTip=title;pick.HorizontalContentAlignment=HorizontalAlignment.Left;
                pick.HorizontalAlignment=HorizontalAlignment.Stretch;
                System.Windows.Automation.AutomationProperties.SetName(pick,title);
                if(companyNumbers.ContainsKey(org)){
                    var company=memberships[org].company;
                    pick.DataContext=new{Company=company,Suffix=title.Substring(company.Length)};
                    pick.ContentTemplate=numberedCompany;
                }
                if(current){
                    pick.Background=Ink("#e6f1ff");
                    pick.BorderBrush=Ink("#0759c7");
                }
                pick.Click+=async(s,e)=>await ApplyIdentitySelection(org,true);
                item.Children.Add(pick);
                items.Children.Add(item);
            };
            var general=WalletCopy("通用版");var business=WalletCopy("企业版");
            if(general.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0)row("",general);
            var companies=memberships.Values.Where(m=>business.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0||m.company.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0);
            if(companies.Any())items.Children.Add(Text(business,14,true));
            else if(memberships.Count==0&&membershipStatus==""&&business.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0){
                items.Children.Add(Text(business,14,true));
                items.Children.Add(Text(WalletCopy("尚未加入企业。")));
            }
            foreach(var m in companies
                .OrderByDescending(m=>pinnedCompanies.Contains(m.org))
                .ThenBy(m=>lastCompanies.Contains(m.org)?lastCompanies.IndexOf(m.org):Int32.MaxValue)
                .ThenBy(m=>m.company))
                row(m.org,UnifiedOwner(m.org));
            note.Text=membershipStatus!=""?membershipStatus:items.Children.Count==0?WalletCopy("没有匹配的身份"):"";
            note.Visibility=note.Text==""?Visibility.Collapsed:Visibility.Visible;
            list.ScrollToVerticalOffset(offset);
        };
        search.TextChanged+=(s,e)=>{if(refreshIdentityChoices!=null)refreshIdentityChoices();};
        form.Loaded+=async(s,e)=>await refreshInvitations();
        refreshIdentityChoices();identityPopup.IsOpen=true;search.Focus();
    }

    bool checkingBillAccess;
    DateTime nextBillCheck;
    async void CheckDisplayedBillAccess(object sender,EventArgs args){
        if(session==null||checkingBillAccess||DateTime.UtcNow<nextBillCheck)return;
        bool wallet=account!=null&&account.canReadBills&&
            (activeLedgerDialog!=null||currentView==labels["wallet"]);
        bool usage=chatThread!=null&&IsUnifiedEnterprise(chatThread)&&chatThread.Unified.TurnUsage!=null&&
            history!=null&&history.IsLoaded;
        bool help=account!=null&&layers.Children.OfType<Border>().Any(x=>x.Name=="UrgentAccount");
        bool direct=IsUnifiedEnterprise(chatThread)&&chatThread.Unified.CustomerModel!=null&&history!=null&&history.IsLoaded;
        if(!wallet&&!usage&&!help&&!direct&&visibleStages.Count==0)return;
        CheckVisibleStages();
        checkingBillAccess=true;
        try{
            var visible=chatThread;
            await ReadUnifiedIdentities(session,true);
            if(direct&&visible==chatThread&&history!=null&&history.IsLoaded)await RecheckDirectEmployee(visible);
        }
        finally{nextBillCheck=DateTime.UtcNow.AddSeconds(3);checkingBillAccess=false;}
    }

    void ForgetUnifiedBusiness(){
        if(layers.Children.OfType<Border>().Any(x=>x.Name=="UrgentAccount"))DismissAccountDialog();
        if(activeLedgerDialog!=null)activeLedgerDialog.Close();
        CloseMembershipInvitations();
        ++enterpriseNavigationGeneration;
        StopUnifiedMedia();StopEnterpriseScreen();
        enterprise.Forget();account=null;activeChat=null;
        trademarkSnapshotBinding=null;trademarkTextSnapshot=trademarkImageSnapshot=null;
        rewardDraftText=rewardDraftOrg=rewardDraftMember=null;rewardDraftRevision=-1;
        CurrentMaterialSession(null);materialChecks.Clear();currentSettingsSection="profile";
        enterpriseDrafts.Clear();enterpriseOptimizationDrafts.Clear();enterpriseOptimizationViews.Clear();
        enterpriseOrderRequests.Clear();enterpriseInvitationNotices.Clear();
    }
    void ClearUnifiedIdentity(){
        CloseMembershipInvitations();
        limitStartupRoomSync=false;
        ++membershipRead;++memberSelection;
        identityPopup.IsOpen=false;
        identityButton.Visibility=Visibility.Collapsed;
        identityButton.Content="通用版";identityButton.ToolTip=null;
        System.Windows.Automation.AutomationProperties.SetName(identityButton,"通用版，切换版本");
        if(account!=null)ForgetUnifiedBusiness();
        else StopUnifiedMedia();
        foreach(var task in memberClients.Values)
            if(task.Status==TaskStatus.RanToCompletion)task.Result.Forget();
        memberships.Clear();memberClients.Clear();lastCompanies.Clear();pinnedCompanies.Clear();
        membershipStatus="尚未读取企业授权。";
        ClearUnifiedConversations();
        ConfigureUnifiedBusinessNavigation(false);
    }
    void ApplyUnifiedIdentity(bool switching){
        var keep=switching&&currentView==labels["assistant"]&&active==null&&SelectedChatInView()?chatThread:null;
        if(switching)ClearWalletRecords();
        RefreshPromotion();
        var org=account==null?"":account.org;
        SetUnifiedChatIdentities(org,memberships.ToDictionary(x=>x.Key,x=>x.Value.company),
            memberships.ToDictionary(x=>x.Key,x=>x.Value.grantRevision));
        UpdateIdentityCaption();
        identityButton.Visibility=Visibility.Visible;
        ConfigureUnifiedBusinessNavigation(account!=null);
        if(keep!=null)Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
            if(chatThread==keep&&currentView==labels["assistant"]&&active==null&&
               unifiedSelectedChat!=null&&unifiedSelectedChat.IsVisible&&!SelectedChatInView())
                unifiedSelectedChat.BringIntoView();
        }));
        WatchCalls();
        if(switching&&currentView!=labels["assistant"]&&currentView!="消息"&&currentView!="项目")OpenUnifiedConversations();
        if(refreshIdentityChoices!=null)refreshIdentityChoices();
    }
    Task RefreshUnifiedIdentities(CenterSession source){return ReadUnifiedIdentities(source,false);}
    void ApplyUnifiedCompanyName(EnterpriseClient.Item profile){
        if(!SameMember(account,profile)||!SameMember(enterprise.UnifiedMember,profile)||
           !HasUnifiedMember(profile)||profile.role!="admin")throw new UnauthorizedAccessException();
        // A rename does not change the grant. Ignore directory reads begun before the save.
        ++membershipRead;
        memberships[profile.org].company=profile.company;
        enterprise.UnifiedMember.company=profile.company;
        account.company=profile.company;
        ApplyUnifiedIdentity(false);
    }
    async Task ReadUnifiedIdentities(CenterSession source,bool monitor){
        if(source==null||source!=session)return;
        int seq=monitor?membershipRead:++membershipRead;
        Dictionary<string,EnterpriseClient.Item> result;
        try{
            var rows=await Task.Run(()=>source.Memberships());
            if(seq!=membershipRead||session!=source)return;
            if(rows.Any(x=>x==null||String.IsNullOrWhiteSpace(x.org)||String.IsNullOrWhiteSpace(x.id)||
                String.IsNullOrWhiteSpace(x.company)||String.IsNullOrWhiteSpace(x.grantRevision)))
                throw new InvalidDataException();
            result=rows.ToDictionary(x=>x.org);
            if(monitor&&result.Count==memberships.Count&&result.Values.All(item=>
                HasUnifiedMember(item)&&memberships[item.org].company==item.company)){
                if(membershipStatus==MembershipReadFailed){
                    membershipStatus="";
                    if(refreshIdentityChoices!=null)refreshIdentityChoices();
                }
                return;
            }
            membershipStatus="";
        }catch(CenterSession.Expired){
            if(session==source&&seq==membershipRead)ForgetAccount();
            return;
        }catch(Exception){
            if(monitor||session!=source||seq!=membershipRead)return;
            membershipStatus=MembershipReadFailed;
            if(account==null&&memberships.Count==0)ApplyUnifiedIdentity(false);
            if(refreshIdentityChoices!=null)refreshIdentityChoices();
            return;
        }
        // Reuse only unsent text after a billing change. Room access is checked again below.
        var changedBills=memberships.Values.Where(prior=>{
            EnterpriseClient.Item next;
            return result.TryGetValue(prior.org,out next)&&prior.id==next.id&&prior.role==next.role&&
                prior.canReadBills!=next.canReadBills;
        }).ToDictionary(prior=>prior.org,prior=>result[prior.org]);
        var previous=currentView==labels["assistant"]&&history!=null&&history.IsLoaded?chatThread:null;
        var drafts=chatThreads.Where(t=>changedBills.ContainsKey(t.Unified.Org)&&!t.Unified.Busy&&
            (t.Unified.Room!=null?t==previous||HasUnifiedDraft(t):
             t.Scope.Equals(generalChat)&&t.SharedRoom==null&&!t.GroupChat&&t.Unified.Request==null&&HasUnifiedDraft(t)))
            .GroupBy(t=>t.Unified.Org).ToArray();
        var selected=account==null?null:account.org;
        foreach(var prior in memberships.Values){
            EnterpriseClient.Item current;
            Task<EnterpriseClient> client;
            if(result.TryGetValue(prior.org,out current)&&SameMember(prior,current)){
                if(SameMember(account,current))account.company=current.company;
                if(memberClients.TryGetValue(prior.org,out client)&&client.Status==TaskStatus.RanToCompletion&&
                   SameMember(client.Result.UnifiedMember,current))client.Result.UnifiedMember.company=current.company;
                continue;
            }
            if(memberClients.TryGetValue(prior.org,out client)&&client.Status==TaskStatus.RanToCompletion)client.Result.Forget();
            memberClients.Remove(prior.org);lastCompanies.Remove(prior.org);pinnedCompanies.Remove(prior.org);
        }
        memberships.Clear();
        foreach(var item in result)memberships.Add(item.Key,item.Value);
        bool revoked=account!=null&&!HasUnifiedMember(account);
        if(revoked){++memberSelection;ForgetUnifiedBusiness();}
        ApplyUnifiedIdentity(revoked);
        int startView=unifiedOpen;
        var startThread=chatThread;
        var startText=draft.Text;
        if(revoked){
            if(!changedBills.ContainsKey(selected)){
                ShowAccountNotice("企业授权已变更，请重新选择身份。");
                return;
            }
            await SelectUnifiedIdentity(selected);
            if(session!=source||!SameMember(account,changedBills[selected]))return;
        }
        var fallback=chatThread;
        int view=unifiedOpen;
        bool unchanged=(startView==view&&fallback==startThread&&draft.Text==startText)||
            (revoked&&view==startView+1&&UnifiedFresh(fallback)&&fallback.Unified.Org==selected&&!HasUnifiedDraft(fallback));
        var fallbackText=draft.Text;
        foreach(var group in drafts){
            var updated=changedBills[group.Key];
            if(session!=source||!HasUnifiedMember(updated))continue;
            try{
                var client=await UnifiedChatClient(updated.org,updated.grantRevision);
                var directory=await client.Send(new{action="chat_list"});
                if(session!=source||!HasUnifiedMember(updated)||directory.chats==null)continue;
                ChatThread target=null;
                foreach(var prior in group){
                    string room=prior.Unified.Room;
                    ChatThread restored;
                    if(room==null){
                        if(prior.Draft==null||String.IsNullOrEmpty(prior.Draft.text))continue;
                        var project=prior.Unified.Project;
                        var match=project==null||directory.projects==null?null:
                            directory.projects.FirstOrDefault(p=>p.id==project);
                        if(project!=null&&match==null)continue;
                        restored=CreateChat(generalChat,match==null?"":match.title);
                        BindUnifiedChat(restored,updated.org);
                        restored.Unified.Project=project;
                        restored.Title=prior.Title;
                        var binding=prior.Unified.CustomerModel;
                        if(binding!=null){
                            var employee=prior.Unified.Employee;
                            if(!client.UnifiedMember.localContent||employee!=null&&!employee.InRoom(directory.chats)){
                                RemoveUnifiedChat(restored);continue;
                            }
                            restored.Unified.Employee=employee;
                            restored.Unified.CustomerModel=new CustomerChatSelection(binding.Endpoint,binding.Model,
                                binding.Credential,binding.Protocol);
                            restored.Title=employee==null?"客户直连":employee.Name+" · 基础岗位直连";
                        }
                    }else{
                        var revision=prior.Unified.RoomRevision;
                        if(String.IsNullOrEmpty(revision)||!directory.chats.Any(r=>r.id==room&&!r.external&&r.roomRevision==revision)||
                           (directory.sections!=null&&directory.sections.Any(s=>s.chat==room)))continue;
                        restored=UnifiedRoom(updated.org,room);
                    }
                    if(restored==chatThread||restored.Unified.Busy||HasUnifiedDraft(restored))continue;
                    restored.Unified.RoomRevision=prior.Unified.RoomRevision;
                    if(prior.Draft!=null&&!String.IsNullOrEmpty(prior.Draft.text)){
                        restored.Draft=new ThreadDraft{text=prior.Draft.text,files=new string[0],
                            turns=new string[0],rendered=new string[0]};
                        restored.Unified.Caret=prior.Unified.Caret;
                        restored.Unified.InputTop=prior.Unified.InputTop;
                    }
                    if(prior==previous)target=restored;
                }
                DrawChatList();
                if(target!=null&&unchanged&&currentView==labels["assistant"]&&history!=null&&history.IsLoaded&&
                   selected==(account==null?null:account.org)&&chatThread==fallback&&view==unifiedOpen&&draft.Text==fallbackText)
                {
                    if(target.Unified.Room==null)OpenUnifiedThread(target);
                    else await LoadUnifiedThread(target);
                }
            }catch(OperationCanceledException){}
            catch(Exception){if(session==source&&HasUnifiedMember(updated))ShowAccountNotice("企业权限已更新，请重新打开对话。");}
        }
    }
    bool HasUnifiedMember(EnterpriseClient.Item member){
        EnterpriseClient.Item current;
        return member!=null&&memberships.TryGetValue(member.org,out current)&&SameMember(member,current);
    }
    async Task<EnterpriseClient> ConnectUnifiedMember(CenterSession source,EnterpriseClient.Item member){
        var selected=await Task.Run(()=>source.SelectMember(member));
        if(source!=session||!HasUnifiedMember(member))throw new OperationCanceledException();
        var client=new EnterpriseClient();
        await client.BindMember(selected);
        if(source!=session||!HasUnifiedMember(member)){client.Forget();throw new OperationCanceledException();}
        client.UnifiedMember.company=memberships[member.org].company;
        return client;
    }
    async Task<EnterpriseClient> UnifiedChatClient(string org,string grantRevision){
        EnterpriseClient.Item member;
        if(session==null||!memberships.TryGetValue(org,out member)||member.grantRevision!=grantRevision)
            throw new UnauthorizedAccessException();
        Task<EnterpriseClient> task;
        if(!memberClients.TryGetValue(org,out task))memberClients.Add(org,task=ConnectUnifiedMember(session,member));
        try{
            var client=await task;
            if(!HasUnifiedMember(member)||!memberClients.ContainsKey(org)||memberClients[org]!=task)
                throw new OperationCanceledException();
            return client;
        }catch{
            if(memberClients.ContainsKey(org)&&memberClients[org]==task)memberClients.Remove(org);
            throw;
        }
    }
    Task SelectUnifiedIdentity(string org){return ApplyIdentitySelection(org,false);}
    async Task ApplyIdentitySelection(string org,bool rememberEdition){
        var source=session;
        if(source==null||!SaveNote())return;
        int request=++memberSelection;
        EnterpriseClient client=null;
        if(org!=""){
            EnterpriseClient.Item member;
            if(!memberships.TryGetValue(org,out member))return;
            try{
                client=await UnifiedChatClient(org,member.grantRevision);
                var me=await client.Send(new{action="me"});
                if(!SameMember(me,member)||!HasUnifiedMember(member))throw new UnauthorizedAccessException();
            }catch(CenterSession.Expired){if(session==source)ForgetAccount();return;}
            catch(OperationCanceledException){return;}
            catch(Exception){
                if(request!=memberSelection||session!=source)return;
                membershipStatus=WalletCopy("无法确认企业权限，请刷新后重试。");
                if(refreshIdentityChoices!=null)refreshIdentityChoices();
                client=null;
            }
            if(request!=memberSelection||session!=source)return;
            if(client==null){await RefreshUnifiedIdentities(source);return;}
            lastCompanies.Remove(org);lastCompanies.Insert(0,org);
        }
        if(rememberEdition)RememberEdition(source.Id,client==null?null:client.UnifiedMember);
        identityPopup.IsOpen=false;
        if(org==(account==null?"":account.org))return;
        if(account==null&&layers.Children.OfType<Border>().Any(x=>x.Name=="UrgentAccount"))DismissAccountDialog();
        if(account!=null)ForgetUnifiedBusiness();
        else StopUnifiedMedia();
        if(client!=null){enterprise.UseMember(client);account=client.UnifiedMember;}
        ApplyUnifiedIdentity(true);
    }
    async void HandleUnifiedDenial(){await UnifiedAccessDenied();}
    async Task UnifiedAccessDenied(){
        var source=session;
        var previous=account;
        await RefreshUnifiedIdentities(source);
        if(source==session&&previous==account&&previous!=null)
            ShowAccountNotice("当前企业未授权此操作。");
    }
}
