using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Workspace {
    sealed partial class CenterSession {
        internal EnterpriseClient.Item MembershipRequest(object body){
            return Call<EnterpriseClient.Item>("enterprise_identity",body);
        }
    }

    Window membershipDialog;
    sealed class EnterpriseCreationDraft {
        internal string Text="",RequestId,Organization,Status;
        internal bool Sending;
        internal Action RefreshOpenForm;
    }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,EnterpriseCreationDraft> enterpriseApplicationDrafts=
        new System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,EnterpriseCreationDraft>();

    static byte[] EnterpriseCreationScope(string accountId){
        return Encoding.UTF8.GetBytes("Xuanjun/enterprise-creation/v1/"+accountId);
    }
    static void RestoreEnterpriseCreation(string accountId,EnterpriseCreationDraft draft){
        var scope=EnterpriseCreationScope(accountId);
        var path=CustomerDraftPath(scope);
        if(!File.Exists(path))return;
        var plain=ProtectedData.Unprotect(File.ReadAllBytes(path),scope,DataProtectionScope.CurrentUser);
        try{
            using(var stream=new MemoryStream(plain))
            using(var reader=new BinaryReader(stream)){
                var request=reader.ReadString();
                var name=reader.ReadString();
                Guid id;
                if(!Guid.TryParseExact(request,"N",out id)||String.IsNullOrWhiteSpace(name)||stream.Position!=stream.Length)
                    throw new InvalidDataException();
                draft.RequestId=request;draft.Text=name;
            }
        }finally{Array.Clear(plain,0,plain.Length);}
    }
    static void SaveEnterpriseCreation(string accountId,string request,string name){
        var scope=EnterpriseCreationScope(accountId);
        var path=CustomerDraftPath(scope);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        byte[] plain;
        using(var stream=new MemoryStream())
        using(var writer=new BinaryWriter(stream)){
            writer.Write(request);writer.Write(name);writer.Flush();
            plain=stream.ToArray();
        }
        var temporary=path+"."+Guid.NewGuid().ToString("N");
        try{
            using(var access=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose)){
                var encrypted=ProtectedData.Protect(plain,scope,DataProtectionScope.CurrentUser);
                using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    file.Write(encrypted,0,encrypted.Length);
                    file.Flush(true);
                }
                // No replacement in case another window already recorded a pending request.
                File.Move(temporary,path);
            }
        }finally{
            Array.Clear(plain,0,plain.Length);
            if(File.Exists(temporary))File.Delete(temporary);
        }
    }
    static void ClearEnterpriseCreation(string accountId,string request){
        var path=CustomerDraftPath(EnterpriseCreationScope(accountId));
        using(var access=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose)){
            var saved=new EnterpriseCreationDraft();
            RestoreEnterpriseCreation(accountId,saved);
            if(saved.RequestId==request)File.Delete(path);
        }
    }

    void ShowEnterpriseApplication(){
        var owner=session;
        if(owner==null||membershipDialog!=null)return;
        var ownerId=owner.Id;
        var origin=account;
        identityPopup.IsOpen=false;
        var draft=enterpriseApplicationDrafts.GetOrCreateValue(owner);
        try{if(draft.RequestId==null)RestoreEnterpriseCreation(owner.Id,draft);}
        catch(Exception){
            ShowLocalizedNotice(()=>"暂时无法读取本机企业创建记录。");
            return;
        }
        var form=new StackPanel{Margin=new Thickness(20)};
        var title=WalletCopy("新建企业");
        var dialog=new Window{Title=title,Owner=this,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            FontFamily=NativeTypeface,FontSize=BodySize,Language=Language,FlowDirection=FlowDirection,
            Background=Brushes.White,Width=Math.Min(500,SystemParameters.WorkArea.Width),
            SizeToContent=SizeToContent.Height,Content=form};
        Func<bool> current=()=>membershipDialog==dialog&&dialog.IsVisible&&session==owner&&owner.Id==ownerId&&account==origin;
        var label=Text(WalletCopy("企业名称"),BodySize,true);
        form.Children.Add(label);
        var input=new TextBox{Text=draft.Text,MaxLength=80,Template=RoundedInput,MinHeight=34,
            Padding=new Thickness(8),Margin=new Thickness(4,5,4,8)};
        System.Windows.Automation.AutomationProperties.SetLabeledBy(input,label);
        form.Children.Add(input);
        var actions=new WrapPanel();
        var create=Btn(WalletCopy("创建并进入企业版"),()=>{});
        var retry=Btn(WalletCopy("按原申请重试创建"),()=>{});
        string retryRequest=null,retryName=null;
        actions.Children.Add(create);
        actions.Children.Add(retry);
        actions.Children.Add(Btn(WalletCopy("关闭"),()=>dialog.Close()));
        form.Children.Add(actions);
        if(draft.RequestId!=null&&String.IsNullOrEmpty(draft.Status))draft.Status=CreationStatus(draft);
        var status=Text(draft.Status??"");status.TextWrapping=TextWrapping.Wrap;
        form.Children.Add(status);
        Func<bool> canRetry=()=>retryRequest!=null&&retryRequest==draft.RequestId&&
            draft.Organization==null&&retryName==input.Text.Trim()&&retryName==draft.Text.Trim();
        Action refresh=()=>{
            create.Content=WalletCopy(draft.RequestId==null?"创建并进入企业版":
                draft.Organization==null?"核对创建结果":"核对企业列表");
            create.IsEnabled=!draft.Sending&&!String.IsNullOrWhiteSpace(input.Text);
            retry.Visibility=!draft.Sending&&canRetry()?Visibility.Visible:Visibility.Collapsed;
            input.IsReadOnly=draft.Sending||draft.RequestId!=null;
            status.Visibility=String.IsNullOrEmpty(status.Text)?Visibility.Collapsed:Visibility.Visible;
        };
        // A reopened form shares this request, but has different controls.
        draft.RefreshOpenForm=()=>{
            if(!current())return;
            status.Text=canRetry()?WalletCopy("尚未查到创建记录。请核对企业名称，重试将沿用原申请号。"):draft.Status??"";
            refresh();
        };
        dialog.Closed+=(s,e)=>draft.RefreshOpenForm=null;
        input.TextChanged+=(s,e)=>{draft.Text=input.Text;refresh();};
        RoutedEventHandler run=async(s,e)=>{
            var name=input.Text.Trim();
            if(!current()||draft.Sending||name.Length==0)return;
            bool retrying=s==retry;
            if(retrying&&!canRetry())return;
            retryRequest=retryName=null;
            bool submit=draft.RequestId==null||retrying;
            if(retrying){
                // Another open client may have resolved or replaced the local request.
                var saved=new EnterpriseCreationDraft();
                try{RestoreEnterpriseCreation(ownerId,saved);}
                catch(Exception){
                    status.Text=draft.Status=WalletCopy("暂时无法读取本机企业创建记录。");
                    refresh();return;
                }
                if(saved.RequestId!=draft.RequestId||saved.Text!=name){
                    status.Text=draft.Status=WalletCopy("原申请已变化，未重试。请重新核对。");
                    refresh();return;
                }
            }else if(submit){
                var request=Guid.NewGuid().ToString("N");
                try{SaveEnterpriseCreation(owner.Id,request,name);}
                catch(Exception){
                    status.Text=WalletCopy("无法保存本机创建记录，本次未提交。");refresh();
                    return;
                }
                draft.RequestId=request;
            }
            draft.Sending=true;
            status.Text=draft.Status=WalletCopy(submit?"正在创建企业…":
                draft.Organization==null?"正在核对创建结果…":"正在核对企业列表…");
            refresh();
            try{
                if(submit){
                    var request=draft.RequestId;
                    var result=await Task.Run(()=>owner.MembershipRequest(new CenterSession.CreateCompanyRequest{
                        company=name,request_id=request}));
                    if(result==null||String.IsNullOrWhiteSpace(result.org))throw new InvalidDataException();
                    draft.Organization=result.org;
                }else if(String.IsNullOrEmpty(draft.Organization)){
                    var request=draft.RequestId;
                    var result=await Task.Run(()=>owner.MembershipRequest(new{
                        action="enterprise_create_self_status",request_id=request}));
                    if(result!=null&&result.state=="created"&&!String.IsNullOrWhiteSpace(result.org))
                        draft.Organization=result.org;
                    else if(result!=null&&result.state=="not_confirmed"&&String.IsNullOrEmpty(result.org)){
                        draft.Status=WalletCopy("尚未查到创建记录。");
                        if(current()&&draft.RequestId==request&&draft.Text.Trim()==name&&input.Text.Trim()==name){
                            retryRequest=request;retryName=name;
                        }
                        return;
                    }else throw new InvalidDataException();
                }
                if(!current())return;
                await RefreshUnifiedIdentities(owner);
                if(!current())return;
                EnterpriseClient.Item member;
                if(membershipStatus==MembershipReadFailed||!memberships.TryGetValue(draft.Organization,out member)||member.role!="admin")
                    throw new UnauthorizedAccessException();
                await ApplyIdentitySelection(draft.Organization,true);
                if(session==owner&&SameMember(account,member)&&account.role=="admin"&&HasUnifiedMember(member)){
                    try{
                        ClearEnterpriseCreation(owner.Id,draft.RequestId);
                        draft.Text="";draft.Organization=null;draft.RequestId=null;draft.Status=null;
                    }catch(IOException){}
                    catch(UnauthorizedAccessException){}
                    if(dialog.IsVisible)dialog.Close();
                }else if(current()){
                    status.Text=draft.Status=CreationStatus(draft);
                }
            }catch(CenterSession.CompanyNameUnavailable conflict){
                if(session!=owner||owner.Id!=ownerId||draft.RequestId!=conflict.RequestId)return;
                try{
                    ClearEnterpriseCreation(ownerId,conflict.RequestId);
                    draft.RequestId=null;
                    draft.Status=WalletCopy("该企业名称不可用。请修改名称后重新提交。");
                }catch(Exception){
                    draft.Status=WalletCopy("该企业名称不可用。本机申请记录未清除，请重新核对。");
                }
            }catch(CenterSession.Expired){
                if(current()){dialog.Close();ForgetAccount();}
            }catch(UnauthorizedAccessException){
                draft.Status=draft.Organization!=null?CreationStatus(draft):WalletCopy(submit?
                    "创建申请未获确认，请核对原申请。":"核对请求被拒绝，请稍后重试。");
            }catch(Exception){
                draft.Status=CreationStatus(draft);
                if(current())status.Text=draft.Status;
            }finally{
                draft.Sending=false;
                if(!current()&&draft.RequestId!=null&&draft.Organization!=null)draft.Status=CreationStatus(draft);
                if(draft.RefreshOpenForm!=null)draft.RefreshOpenForm();
            }
        };
        create.Click+=run;
        retry.Click+=run;
        refresh();
        dialog.Loaded+=(s,e)=>input.Focus();
        ShowMembershipWindow(dialog);
    }

    string CreationStatus(EnterpriseCreationDraft draft){
        return draft.Organization!=null?WalletCopy("企业已创建，暂未进入。请核对企业列表。"):
            WalletCopy("未能确认创建结果。请核对原申请。");
    }

    bool ShowMembershipWindow(Window dialog){
        if(membershipDialog!=null||session==null)return false;
        membershipDialog=dialog;
        try{return dialog.ShowDialog()==true;}
        finally{membershipDialog=null;}
    }

    void CloseMembershipInvitations(){
        if(membershipDialog!=null&&membershipDialog.IsVisible)membershipDialog.Close();
    }

    async Task InviteUnifiedEmployee(string email,string name){
        var owner=account;
        int revision=enterprise.SessionRevision;
        if(session==null||owner==null||owner.role!="admin")return;
        var reply=await enterprise.Send(new{action="staff_invitation",op="invite",email,name});
        if(revision!=enterprise.SessionRevision||!SameMember(account,owner))return;
        if(reply==null||String.IsNullOrWhiteSpace(reply.id)||reply.state!="pending")
            throw new InvalidDataException();
        ShowLocalizedNotice(()=>"邀请已提交，可在“待处理邀请”查看或撤回。");
    }

    void ShowMembershipInvitations(){
        identityPopup.IsOpen=false;
        DisplayMembershipInvitations(false);
    }

    void DisplayMembershipInvitations(bool managing){
        var center=session;
        var owner=account;
        int revision=enterprise.SessionRevision;
        if(center==null||managing&&(owner==null||owner.role!="admin"))return;
        string title=managing?"待处理邀请":WalletCopy("加入企业");
        var pane=new DockPanel{Margin=new Thickness(20)};
        var dialog=new Window{Title=title,Owner=this,Content=pane,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            FontFamily=NativeTypeface,FontSize=BodySize,Language=Language,FlowDirection=FlowDirection,
            Background=Brushes.White,Width=Math.Min(514,SystemParameters.WorkArea.Width),
            MaxHeight=Math.Min(550,SystemParameters.WorkArea.Height*.85),SizeToContent=SizeToContent.Height};
        Func<bool> current=()=>membershipDialog==dialog&&dialog.IsVisible&&session==center&&
            (!managing||revision==enterprise.SessionRevision&&SameMember(account,owner));
        if(managing){
            var heading=EnterpriseLabel(owner.company,SectionSize,true);
            heading.TextWrapping=TextWrapping.Wrap;
            Add(pane,heading,Dock.Top);
        }
        var notice=EnterpriseLabel("");
        notice.TextWrapping=TextWrapping.Wrap;
        var bar=new WrapPanel{Margin=new Thickness(0,10,0,0),HorizontalAlignment=HorizontalAlignment.Right};
        var reload=Btn(EnterpriseAccountText("刷新"),()=>{});
        var back=Btn(EnterpriseAccountText("返回"),()=>dialog.Close());
        var switchIdentity=Btn(WalletCopy("切换版本"),()=>{});
        switchIdentity.Visibility=Visibility.Collapsed;
        switchIdentity.Click+=(s,e)=>{
            if(current()&&reload.IsEnabled)dialog.DialogResult=true;
        };
        back.IsCancel=true;
        bar.Children.Add(reload);bar.Children.Add(switchIdentity);bar.Children.Add(back);
        Add(pane,bar,Dock.Bottom);Add(pane,notice,Dock.Bottom);
        var rows=new StackPanel();
        var viewport=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Margin=new Thickness(0,8,0,4)};
        pane.Children.Add(viewport);

        Func<EnterpriseClient.Item,string,Task> run=null;
        run=async (selected,op)=>{
            if(!current()||!reload.IsEnabled)return;
            reload.IsEnabled=rows.IsEnabled=false;
            notice.Text=selected==null?"正在读取邀请…":"正在处理…";
            string outcome="";
            try{
                if(selected!=null){
                    var result=managing
                        ?await enterprise.Send(new{action="staff_invitation",op="revoke",selected.id})
                        :await Task.Run(()=>center.MembershipRequest(new{action=op,selected.id,selected.org}));
                    bool accept=op=="accept_invitation";
                    var expected=managing?"revoked":accept?"accepted":"declined";
                    if(result==null||result.id!=selected.id||result.state!=expected||
                        !managing&&result.org!=selected.org)throw new InvalidDataException();
                    if(accept&&session==center)await RefreshUnifiedIdentities(center);
                    if(!current())return;
                    bool joined=accept&&membershipStatus==""&&memberships.ContainsKey(selected.org);
                    if(joined)switchIdentity.Visibility=Visibility.Visible;
                    outcome=managing?"邀请已撤回。":!accept?"已拒绝邀请。":
                        joined?"已加入企业，可在顶部切换身份。":"已接受邀请，请刷新企业列表。";
                }
                var reply=managing
                    ?await enterprise.Send(new{action="staff_invitation",op="list"})
                    :await Task.Run(()=>center.MembershipRequest(new{action="invitations"}));
                if(!current())return;
                if(reply==null||reply.items==null)throw new InvalidDataException();
                var offset=viewport.VerticalOffset;
                rows.Children.Clear();
                foreach(var item in reply.items){
                    if(item==null||item.state!="pending"||item.role!="staff"||String.IsNullOrWhiteSpace(item.id)
                        ||String.IsNullOrWhiteSpace(item.org)||String.IsNullOrWhiteSpace(item.name)
                        ||String.IsNullOrWhiteSpace(item.company)||managing&&item.org!=owner.org)
                        throw new InvalidDataException();
                    var row=new DockPanel();
                    var actions=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
                    if(managing){
                        actions.Children.Add(Btn("撤回",async()=>await run(item,"revoke")));
                    }else{
                        actions.Children.Add(EnterprisePrimary("接受",async()=>await run(item,"accept_invitation")));
                        actions.Children.Add(Btn("拒绝",async()=>await run(item,"decline_invitation")));
                    }
                    Add(row,actions,Dock.Right);
                    string label=managing?item.name:item.company;
                    string detail=managing?item.maskedEmail:item.name+" · 员工";
                    var caption=EnterpriseLabel(label,BodySize,true);
                    caption.TextWrapping=TextWrapping.Wrap;
                    var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                    info.Children.Add(caption);
                    if(!String.IsNullOrWhiteSpace(detail)){
                        var line=EnterpriseLabel(detail);
                        line.TextWrapping=TextWrapping.Wrap;line.Foreground=Ink("#546785");
                        info.Children.Add(line);
                    }
                    row.Children.Add(info);
                    rows.Children.Add(new Border{Background=Ink("#F3F7FD"),CornerRadius=new CornerRadius(8),
                        Margin=new Thickness(0,0,0,8),Padding=new Thickness(10,8,6,8),Child=row});
                }
                viewport.ScrollToVerticalOffset(offset);
                notice.Text=outcome!=""?outcome:rows.Children.Count>0?"":managing?"暂无待处理的邀请。":
                    "暂无待接受的企业邀请。请由企业管理员向您的注册邮箱发出邀请，然后刷新。";
            }catch(CenterSession.Expired){
                if(session==center)ForgetAccount();
            }catch(UnauthorizedAccessException){
                if(!current())return;
                rows.Children.Clear();
                notice.Text=outcome!=""?outcome+"请刷新其余邀请。":
                    selected==null?"邀请读取请求被拒绝，请刷新。":"邀请或权限已变更，请刷新。";
                if(managing)HandleUnifiedDenial();
            }catch(Exception){
                if(!current())return;
                rows.Children.Clear();
                notice.Text=outcome!=""?outcome+"请刷新其余邀请。":
                    selected==null?"邀请读取失败，请刷新。":"操作结果未确认，请刷新核对。";
            }finally{
                if(current())reload.IsEnabled=rows.IsEnabled=true;
            }
        };
        reload.Click+=async(s,e)=>await run(null,null);
        dialog.Loaded+=async(s,e)=>await run(null,null);
        if(ShowMembershipWindow(dialog)&&session==center)ShowIdentityChoices();
    }
}
