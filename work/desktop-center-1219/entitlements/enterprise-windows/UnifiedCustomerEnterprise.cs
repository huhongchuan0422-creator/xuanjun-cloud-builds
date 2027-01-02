using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Documents;

partial class Workspace {
    // This is the member-visible profile only. The original room is an authorization
    // reference, never a source of messages, stored experience or knowledge.
    sealed class DirectEmployee {
        public readonly string Id,Room,Name,Role,Unit;
        string Revision;
        public DirectEmployee Bind(string revision){
            var snapshot=(DirectEmployee)MemberwiseClone();
            snapshot.Revision=revision;return snapshot;
        }
        public DirectEmployee(WorkforceEmployee employee,string room){
            Id=employee.id;Room=room;Name=employee.name;Role=employee.role;Unit=employee.unit;
        }
        public bool InRoom(EnterpriseClient.Item[] rooms){
            return !String.IsNullOrEmpty(Revision)&&rooms!=null&&rooms.Any(r=>r.id==Room&&
                !r.external&&!r.groupChat&&r.roomRevision==Revision);
        }
        public async Task<bool> Authorized(EnterpriseClient client){
            var me=client.UnifiedMember;
            var directory=await client.SendWorkforce<WorkforceReply>(new{action="employee_directory"});
            if(directory==null||directory.org!=me.org||directory.member!=me.id||directory.employees==null||
                directory.rooms==null||!directory.rooms.Any(r=>r.Id==Room&&r.Allowed))return false;
            var current=directory.employees.SingleOrDefault(x=>x.id==Id);
            if(current==null||!current.enabled||!current.canChat||current.name!=Name||current.role!=Role||
                current.unit!=Unit||String.IsNullOrWhiteSpace(Role))return false;
            return InRoom((await client.Send(new{action="chat_list"})).chats);
        }
        public byte[] Payload(CustomerModelSettings settings,CustomerChatSelection connection,string input,string[] files,
                              Action<string,string> observed,bool allowTools=true,string experience=null){
            var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue};
            var profile=new Dictionary<string,string>{{"employee",Name},{"role",Role},{"unit",Unit}};
            if(experience!=null)profile.Add("confirmedWorkExperience",experience);
            var basic=json.Serialize(profile);
            if(CustomerRawOnly(settings.Protocol)){
                var payload=CustomerNativeTextPayload(settings,input,connection.Turns,connection.UseStream,files,observed,
                    textTool:allowTools&&connection.AllowTextTool?CustomerNativeReadTextDefinition(settings.Protocol):null);
                try{
                    var requestBody=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(payload));
                    if(settings.Protocol==CustomerMessages)requestBody["system"]=basic;
                    else requestBody["systemInstruction"]=new{parts=new[]{new{text=basic}}};
                    return Encoding.UTF8.GetBytes(json.Serialize(requestBody));
                }finally{Array.Clear(payload,0,payload.Length);}
            }
            object latest=files.Length==0?(object)input:CustomerMediaContent(connection.Protocol,input,files,observed);
            var turns=new[]{new{role="system",content=(object)basic}}
                .Concat(connection.Turns.Select((text,i)=>new{role=i%2==0?"user":"assistant",content=(object)text}))
                .Concat(new[]{new{role="user",content=latest}}).ToArray();
            var request=new System.Collections.Generic.Dictionary<string,object>{{"model",connection.Model}};
            bool responses=connection.Protocol==CustomerResponses;
            request[responses?"input":"messages"]=turns;
            if(responses)request["store"]=false;
            request["stream"]=connection.UseStream;
            if(!responses&&connection.UseStream)request["stream_options"]=new{include_usage=true};
            if(allowTools&&connection.AllowTextTool)request["tools"]=new[]{CustomerReadTextDefinition(connection.Protocol)};
            return System.Text.Encoding.UTF8.GetBytes(json.Serialize(request));
        }
    }

    // A private source may open a separate local thread. Never bind a model to shared history.
    bool CustomerEnterpriseScope(CenterSession owner,ChatThread item){
        return owner!=null&&session==owner&&UnifiedBusinessActive()&&active==null&&
            currentView==labels["assistant"]&&item==chatThread&&UnifiedChatAllowed(item)&&
            IsUnifiedEnterprise(item)&&account.org==item.Unified.Org&&unifiedChatIdentity==account.org&&
            account.grantRevision==item.Unified.Revision&&account.localContent&&HasUnifiedMember(account)&&
            item.Scope.Equals(generalChat)&&!item.GroupChat&&item.SharedRoom==null&&
            (item.Unified.Room==null||item.Unified.CustomerModel==null&&
                (item.Unified.Employee==null?item.Unified.Owner:item.Unified.Employee.Room==item.Unified.Room)&&
                !String.IsNullOrEmpty(item.Unified.RoomRevision))&&
            item.Unified.Project==null&&item.Unified.Request==null;
    }

    sealed class EnterpriseAttachmentDraft:CustomerAttachmentDraft {
        public string User,Org,Member,Grant,Room,Revision;
        public DirectEmployee Employee;
        public bool Matches(CenterSession owner,EnterpriseClient.Item member,ChatThread item){
            return owner!=null&&owner.Id==User&&member!=null&&member.id==Member&&member.org==Org&&
                member.grantRevision==Grant&&item.Unified.Org==Org&&item.Unified.Revision==Grant&&
                item.Unified.Room==Room&&item.Unified.RoomRevision==Revision&&item.Unified.Employee==Employee;
        }
    }
    EnterpriseAttachmentDraft PendingEnterpriseFiles(ChatThread item){
        CustomerAttachmentDraft value;
        if(!unassignedFiles.TryGetValue(item,out value))return null;
        var pending=value as EnterpriseAttachmentDraft;
        return pending!=null&&pending.Matches(session,account,item)?pending:null;
    }

    bool HasDirectEmployeeFiles(ChatThread item){
        if(item==null||item.Unified.Room!=null||!CustomerEnterpriseScope(session,item))return false;
        var selection=item.Unified.CustomerModel;
        EmployeeSourceChoice source;
        return selection!=null&&(selection.Files.Count>0||
            employeeSourceChoices.TryGetValue(selection,out source)&&source.Epoch==chatEpoch);
    }

    async Task PickEmployeeFiles(ChatThread item){
        var owner=session;
        if(item.Unified.Busy||!CustomerEnterpriseScope(owner,item)){
            if(item==chatThread)chatHint.Text="请先切回本对话所属企业，等待当前操作完成。";
            return;
        }
        var selection=item.Unified.CustomerModel;
        var employee=item.Unified.Employee;
        var member=account;
        int epoch=chatEpoch;
        var version=item.Unified.RoomRevision;
        Func<bool> current=()=>epoch==chatEpoch&&SameMember(member,account)&&CustomerEnterpriseScope(owner,item)&&
            !item.Unified.Busy&&employee==item.Unified.Employee&&selection==item.Unified.CustomerModel&&
            version==item.Unified.RoomRevision;
        if(employee!=null&&selection==null){
            try{
                var client=await UnifiedChannel(item);
                if(!current())return;
                if(!await employee.Bind(version).Authorized(client)){
                    if(current())chatHint.Text=EnterpriseAccountText("岗位授权已变化，请重新打开数字员工。");
                    return;
                }
            }catch(Exception){if(current())chatHint.Text=EnterpriseAccountText("暂时无法核对数字员工，请稍后重试。");return;}
        }else if(!await RecheckDirectEmployee(item))return;
        if(!current())return;
        var picker=new Microsoft.Win32.OpenFileDialog{
            Title=employee==null?EnterpriseAccountText("选择本轮本机附件"):EnterpriseAccountText("选择本轮本机岗位资料"),
            Multiselect=true,CheckFileExists=true,DereferenceLinks=false,
            Filter=EnterpriseAccountText("文档和图片")+"|*.txt;*.md;*.csv;*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.json;*.png;*.jpg;*.jpeg;*.webp;*.gif|"+EnterpriseAccountText("所有文件")+"|*.*"
        };
        if(picker.ShowDialog(this)!=true||!current())return;
        var files=picker.FileNames.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var opened=new Dictionary<string,FileStream>(StringComparer.OrdinalIgnoreCase);
        var originalSubmit=submit;
        var wasEnabled=originalSubmit!=null&&originalSubmit.IsEnabled;
        item.Unified.Busy=true;
        if(originalSubmit!=null)originalSubmit.IsEnabled=false;
        Dictionary<string,string> chosen;
        try{
            // Pin the selected handles now. Hashing large files must not block the dispatcher.
            foreach(var path in files){
                CheckCustomerAttachmentPath(path);
                opened.Add(path,new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read));
            }
            chosen=await Task.Run(()=>HashSelectedFiles(opened));
        }catch(Exception){
            if(chatThread==item&&chatEpoch==epoch&&session==owner&&chatHint!=null)
                chatHint.Text=EnterpriseAccountText("资料未能读取，原选择已保留。");
            return;
        }finally{
            foreach(var file in opened.Values)file.Dispose();
            item.Unified.Busy=false;
            if(originalSubmit!=null&&originalSubmit==submit&&chatThread==item&&current())
                originalSubmit.IsEnabled=wasEnabled;
        }
        if(current())AcceptEmployeeFiles(item,owner,employee,selection,files,chosen);
    }

    void AcceptEmployeeFiles(ChatThread item,CenterSession owner,DirectEmployee employee,
            CustomerChatSelection selection,string[] files,Dictionary<string,string> chosen){
        if(!CustomerEnterpriseScope(owner,item)||item.Unified.Busy||
           employee!=item.Unified.Employee||selection!=item.Unified.CustomerModel)return;
        CustomerAttachmentDraft target=selection;
        if(target==null){
            target=PendingEnterpriseFiles(item);
            if(target==null){
                target=new EnterpriseAttachmentDraft{User=owner.Id,Org=account.org,Member=account.id,
                    Grant=account.grantRevision,Room=item.Unified.Room,Revision=item.Unified.RoomRevision,Employee=employee};
                unassignedFiles.Remove(item);
                unassignedFiles.Add(item,target);
            }
        }
        foreach(var path in files){
            if(!target.Files.Contains(path,StringComparer.OrdinalIgnoreCase))target.Files.Add(path);
            target.ReusedFiles[path]=chosen[path];
        }
        if(selection!=null)selection.Status=EnterpriseAccountText("已选本机资料。发送前请核对，附件仅限本轮。");
        ChatView();
    }

    void ShowEmployeeFiles(DockPanel row,ChatThread item,CustomerAttachmentDraft selection){
        var names=CustomerFileLabels(selection.FileLabels,selection.Files);
        Func<bool> current=()=>CustomerEnterpriseScope(session,item)&&!item.Unified.Busy&&
            (item.Unified.CustomerModel!=null?item.Unified.CustomerModel==selection:PendingEnterpriseFiles(item)==selection);
        var button=ChatNavigation(EnterpriseAccountText("本轮附件")+" "+names.Count,()=>{});
        button.Name="EmployeeFiles";
        button.ToolTip=EnterpriseAccountText("查看或移除本轮附件");
        button.Click+=(s,e)=>{
            if(!current())return;
            var menu=new ContextMenu{PlacementTarget=button};
            foreach(var file in selection.Files){
                var remove=new MenuItem{Header=EnterpriseAccountText("移除")+" "+names[file],ToolTip=names[file]};
                remove.Click+=(sender,args)=>{
                    if(!current())return;
                    selection.Files.Remove(file);selection.ReusedFiles.Remove(file);
                    if(item.Unified.CustomerModel!=null)item.Unified.CustomerModel.Status=null;
                    else if(selection.Files.Count==0)unassignedFiles.Remove(item);
                    ChatView();
                };
                menu.Items.Add(remove);
            }
            button.ContextMenu=menu;menu.IsOpen=true;
        };
        Add(row,button,Dock.Right);
    }

    static Dictionary<string,string> SnapshotEnterpriseFiles(string[] files,CancellationToken cancel){
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        using(var sha=SHA256.Create()){
            foreach(var file in files){
                cancel.ThrowIfCancellationRequested();
                var bytes=ReadCustomerAttachment(file);
                try{result.Add(file,Convert.ToBase64String(sha.ComputeHash(bytes)));}
                finally{Array.Clear(bytes,0,bytes.Length);}
            }
        }
        return result;
    }

    bool ConfirmEmployeeFiles(ChatThread item,CustomerChatSelection selection,string[] files,Func<bool> current){
        var names=CustomerFileLabels(selection,files);
        var body=new DockPanel{Margin=new Thickness(16)};
        var employee=item.Unified.Employee;
        var dialog=new Window{Title=employee==null?EnterpriseAccountText("核对本轮附件"):EnterpriseAccountText("核对本轮岗位资料"),Owner=this,Content=body,Width=440,MaxHeight=420,
            SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,FontFamily=NativeTypeface,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        Add(body,Text(UnifiedOwner(item.Unified.Org)+(employee==null?"":" · "+employee.Name)+"\n"+
            selection.Model+" · "+CustomerModelEndpoint(selection.Endpoint).Authority+
            "\n"+EnterpriseAccountText("仅本轮发送至该客户接口，不存入企业知识库，续问不自动重传。"),13),Dock.Top);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=Btn(EnterpriseAccountText("取消"),()=>dialog.DialogResult=false);
        cancel.IsDefault=true;cancel.IsCancel=true;
        actions.Children.Add(cancel);
        var send=Primary(EnterpriseAccountText("确认发送"),()=>dialog.DialogResult=current());
        send.Name="EmployeeFilesConfirm";actions.Children.Add(send);
        Add(body,actions,Dock.Bottom);
        var entries=new StackPanel();
        foreach(var path in files)entries.Children.Add(Text(names[path],13));
        body.Children.Add(new ScrollViewer{Content=entries,MaxHeight=168,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        using(selection.Request.Token.Register(()=>dialog.Dispatcher.BeginInvoke(new Action(()=>{
            if(dialog.IsVisible)dialog.Close();
        }))))return dialog.ShowDialog()==true;
    }

    static bool HasCustomerEnterpriseProfile(string owner,string protocol){
        return File.Exists(CustomerModelPath(CustomerProtocolScope(owner,protocol)))||
            (protocol==null&&File.Exists(CustomerModelPath(FreeScope(owner))));
    }

    // Store the source binding separately from the selected catalog model. No credentials in the UI.
    sealed class EnterpriseModelChoice {
        public string Protocol,Model,Source,Binding;
        public CustomerModelSettings Read(string owner){
            var value=ReadSelectedProfile(owner,Protocol,Source,Model);
            return value!=null&&value.Model==Model&&CustomerDraftBinding(value)==Binding?value:null;
        }
    }

    static string EnterpriseModelPayer(CustomerModelSettings profile){
        return IsFreeEndpoint(profile.Endpoint)?"免费专区，不使用 Pro 额度，不扣企业余额。":"由本人连接的服务计费，不扣企业余额。";
    }

    CustomerModelSettings ChooseCustomerEnterpriseProfile(string owner,out EnterpriseModelChoice choice){
        choice=null;
        var original=session;
        var member=account;
        Func<bool> current=()=>original!=null&&session==original&&original.Id==owner&&
            SameMember(member,account)&&UnifiedBusinessActive()&&HasUnifiedMember(account)&&account.localContent;
        if(!current())return null;
        var choices=new List<EnterpriseModelChoice>();
        var body=new StackPanel{Margin=new Thickness(16)};
        var dialog=new Window{Title=EnterpriseAccountText("选模型"),Owner=this,Content=body,Width=440,
            SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,FontFamily=NativeTypeface,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        var options=new ComboBox{Name="EnterpriseCustomerProtocol",MinHeight=32};
        System.Windows.Automation.AutomationProperties.SetName(options,EnterpriseAccountText("已保存的本人直连模型"));
        body.Children.Add(options);
        var status=Text("",13);
        status.TextWrapping=TextWrapping.Wrap;
        body.Children.Add(status);
        var controls=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=Btn(EnterpriseAccountText("取消"),()=>dialog.DialogResult=false);cancel.IsCancel=true;
        var next=Primary(EnterpriseAccountText("继续"),()=>dialog.DialogResult=options.SelectedIndex>=0);
        next.Name="EnterpriseCustomerProtocolContinue";next.IsEnabled=false;
        options.SelectionChanged+=(s,e)=>next.IsEnabled=options.SelectedIndex>=0;
        controls.Children.Add(cancel);controls.Children.Add(next);body.Children.Add(controls);
        using(var stop=new CancellationTokenSource()){
            var token=stop.Token;
            int outstanding=0,failed=0;
            Action refresh=()=>{
                if(token.IsCancellationRequested)return;
                status.Text=EnterpriseAccountText(outstanding>0?"正在读取本人授权模型…":failed>0?
                    "部分直连模型授权未能读取，请核对当前账号后重试。草稿和附件已保留。":choices.Count==0?
                    "当前没有可用的授权模型。消息未发送，草稿和附件已保留。":"不扣企业余额。");
            };
            Func<bool,string,Task> load=async(free,protocol)=>{
                try{
                    if(!current())return;
                    var profile=ReadCustomerProfile(owner,protocol,free);
                    if(profile==null||free!=IsFreeEndpoint(profile.Endpoint))return;
                    string binding=CustomerDraftBinding(profile);
                    bool catalog=ClawCatalogAvailable(profile);
                    var models=catalog?await ClawAccountModels(profile,token):new[]{profile.Model};
                    if(token.IsCancellationRequested||!current())return;
                    var latest=ReadCustomerProfile(owner,protocol,free);
                    if(latest==null||binding!=CustomerDraftBinding(latest))throw new InvalidDataException();
                    var destination=CustomerModelEndpoint(profile.Endpoint).Authority;
                    foreach(string model in models){
                        latest.Model=model;
                        choices.Add(new EnterpriseModelChoice{Protocol=profile.Protocol,Model=model,
                            Source=free?FreeBinding+binding:catalog?binding:null,Binding=CustomerDraftBinding(latest)});
                        var label=EnterpriseAccountText(free?"免费算力":"本人付费连接")+" · "+model+" · "+destination;
                        if(options.Items.Contains(label))label+=" · "+String.Format(EnterpriseAccountText("连接 {0}"),choices.Count);
                        options.Items.Add(label);
                    }
                }catch(Exception error){
                    var web=error as System.Net.WebException;
                    if(web!=null&&web.Response!=null)web.Response.Close();
                    if(!token.IsCancellationRequested)failed++;
                }finally{outstanding--;refresh();}
            };
            dialog.Loaded+=async(s,e)=>{
                var protocols=new[]{(string)null,CustomerMessages,CustomerGenerateContent};
                outstanding=protocols.Length+1;refresh();
                await Task.WhenAll(protocols.Select(protocol=>load(false,protocol)).Concat(new[]{load(true,null)}));
            };
            dialog.Closed+=(s,e)=>stop.Cancel();
            if(dialog.ShowDialog()!=true||!current()||options.SelectedIndex<0)return null;
            choice=choices[options.SelectedIndex];
            var confirmed=choice.Read(owner);
            if(confirmed==null)throw new InvalidDataException();
            return confirmed;
        }
    }

    static CustomerModelSettings ReadBoundEnterpriseProfile(string owner,CustomerChatSelection selection){
        if(selection.CatalogSource!=null)return ReadSelectedProfile(owner,selection);
        return ReadCustomerProfile(owner,CustomerRawOnly(selection.Protocol)?selection.Protocol:null);
    }

    void AddCustomerEnterpriseChoice(DockPanel row,ChatThread item){
        var owner=session;
        if(item.GroupChat){
            if(CustomerGroupScope(owner,item)){
                var ask=ChatNavigation(EnterpriseAccountText("本人问答"),()=>OpenCustomerGroupQuestion(owner,item));
                ask.Name="CustomerGroupOpen";ask.ToolTip=EnterpriseAccountText("回复仅本人可见");
                Add(row,ask,Dock.Right);
            }
            return;
        }
        var selection=item.Unified.CustomerModel;
        var employee=item.Unified.Employee;
        if(selection==null&&!CustomerEnterpriseScope(owner,item))return;
        var button=ChatNavigation(selection!=null?EnterpriseAccountText("新建企业对话"):EnterpriseAccountText("选模型"),()=>{
            if(!CustomerEnterpriseScope(owner,item)||item.Unified.Busy){
                if(chatThread==item&&!item.Unified.Busy)chatHint.Text=EnterpriseAccountText("请先切回本对话所属企业。");
                return;
            }
            if(selection!=null){OpenUnifiedBlank(item.Unified.Org);ChatView();return;}
            var member=account;
            var pending=PendingEnterpriseFiles(item);
            var revision=item.Unified.RoomRevision;
            int epoch=chatEpoch;
            Func<bool> current=()=>epoch==chatEpoch&&SameMember(member,account)&&CustomerEnterpriseScope(owner,item)&&
                employee==item.Unified.Employee&&revision==item.Unified.RoomRevision&&item.Unified.CustomerModel==null&&
                !item.Unified.Busy&&PendingEnterpriseFiles(item)==pending;
            CustomerModelSettings settings;
            EnterpriseModelChoice chosen;
            try{settings=ChooseCustomerEnterpriseProfile(owner.Id,out chosen);}
            catch(Exception){chatHint.Text=EnterpriseAccountText("当前 AI 服务暂不可用。草稿已保留。");return;}
            if(settings==null||!current())return;
            var org=UnifiedOwner(item.Unified.Org);
            var destination=CustomerModelEndpoint(settings.Endpoint).Authority;
            var description=employee==null?EnterpriseAccountText("仅发送新私聊内容。"):
                String.Format(EnterpriseAccountText("本次为 {0} 的基础岗位对话。将发送员工名称、岗位、部门和新私聊内容，不发送工作记忆或知识库。"),employee.Name);
            var attachments=pending==null?EnterpriseAccountText("不带入原会话、草稿或本机附件。"):
                String.Format(EnterpriseAccountText("仅将本轮已选的 {0} 份本机附件加入新私聊草稿，不带入原对话文字。发送前须再次核对。"),pending.Files.Count);
            if(!ConfirmEnterpriseAction(EnterpriseAccountText("新建私聊"),org+" · "+settings.Model+"\n"+destination+
                "\n"+EnterpriseAccountText(EnterpriseModelPayer(settings))+"\n"+description+"\n"+attachments,EnterpriseAccountText("新建私聊"))||!current())return;
            CustomerModelSettings latest;
            try{latest=chosen.Read(owner.Id);}
            catch(Exception){latest=null;}
            if(latest==null||CustomerDraftBinding(latest)!=CustomerDraftBinding(settings)){
                chatHint.Text=EnterpriseAccountText("模型连接已变化，请重新选择。原对话已保留。");return;
            }
            var thread=CreateChat(generalChat,"");
            BindUnifiedChat(thread,item.Unified.Org);
            SelectCustomerConnection(owner,thread,latest,chosen.Source);
            if(employee!=null)thread.Unified.Employee=employee.Bind(item.Unified.RoomRevision);
            if(pending!=null){
                var target=thread.Unified.CustomerModel;
                foreach(var path in pending.Files){
                    target.Files.Add(path);
                    target.ReusedFiles[path]=pending.ReusedFiles[path];
                }
                unassignedFiles.Remove(item);
            }
            thread.Title=employee==null?EnterpriseAccountText("客户直连"):employee.Name+" · "+EnterpriseAccountText("基础岗位直连");
            SelectChat(thread);ChatView();
        });
        button.Name="EnterpriseCustomerChoice";
        Add(row,button,Dock.Right);
        if(selection!=null){
            if(selection.Files.Count>0)ShowEmployeeFiles(row,item,selection);
            RenderCustomerEnterpriseHint(item);
        }else{
            var waiting=PendingEnterpriseFiles(item);
            if(waiting!=null&&waiting.Files.Count>0){
                ShowEmployeeFiles(row,item,waiting);
                chatHint.Text=EnterpriseAccountText("附件仅留在本机。请先选择模型，发送前核对附件。");
            }
        }
    }

    Action closeCustomerGroup;
    bool CustomerGroupScope(CenterSession owner,ChatThread item){
        return owner!=null&&owner==session&&item==chatThread&&IsUnifiedEnterprise(item)&&item.GroupChat&&
            UnifiedChatAllowed(item)&&UnifiedBusinessActive()&&HasUnifiedMember(account)&&account.localContent&&
            currentView==labels["assistant"]&&active==null&&unifiedChatIdentity==item.Unified.Org&&
            account.org==item.Unified.Org&&account.grantRevision==item.Unified.Revision&&item.SharedRoom==null&&
            !String.IsNullOrEmpty(item.Unified.Room)&&!String.IsNullOrEmpty(item.Unified.RoomRevision);
    }

    // Separate composer and lifetime. Neither group messages nor the underlying draft enter the request.
    void OpenCustomerGroupQuestion(CenterSession owner,ChatThread item){
        if(!CustomerGroupScope(owner,item)||closeCustomerGroup!=null||closeAccountDialog!=null)return;
        var selection=item.Unified.CustomerModel;
        if(selection==null){chatHint.Text=EnterpriseAccountText("当前群聊尚未接通已授权的模型。草稿已保留。");return;}
        Func<CustomerModelSettings,bool> matches=settings=>settings!=null&&
            settings.Endpoint==selection.Endpoint&&settings.Model==selection.Model&&
            settings.Protocol==selection.Protocol&&CustomerChatProfileKey(settings)==selection.Credential;
        CustomerModelSettings saved;
        try{saved=ReadBoundEnterpriseProfile(owner.Id,selection);}catch(Exception){saved=null;}
        if(!matches(saved)){chatHint.Text=EnterpriseAccountText("当前群聊的模型连接已变更。草稿已保留。");return;}
        var turns=new System.Collections.Generic.List<string>();
        var member=account;
        var room=item.Unified.Room;
        var revision=item.Unified.RoomRevision;
        var origin=unifiedChatHost;
        if(origin==null||!origin.IsLoaded)return;
        var shade=new Border{Name="CustomerGroupPanel",Background=Ink("#40000000")};
        var box=new DockPanel();
        var heading=new StackPanel();
        heading.Children.Add(Text(EnterpriseAccountText("本人问答")+" · "+UnifiedOwner(member.org),18,true));
        heading.Children.Add(Text(saved.Model+" · "+CustomerModelEndpoint(saved.Endpoint).Authority,13));
        heading.Children.Add(Text(EnterpriseModelPayer(saved)+"仅使用本面板内的成功问答和本次问题。不带群消息，不发到群里。关闭后清空。",13));
        Add(box,heading,Dock.Top);
        var input=new TextBox{Name="CustomerGroupInput",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Height=68,Padding=new Thickness(8),Margin=new Thickness(4)};
        System.Windows.Automation.AutomationProperties.SetName(input,"本次本人提问");
        Add(box,input,Dock.Top);
        var submitQuestion=Primary("发送至客户模型",()=>{});
        submitQuestion.Name="CustomerGroupSend";
        var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var leave=Btn("关闭",DismissAccountDialog);
        leave.Name="CustomerGroupClose";buttons.Children.Add(leave);buttons.Children.Add(submitQuestion);
        Add(box,buttons,Dock.Bottom);
        var note=Text("",13);note.Name="CustomerGroupStatus";
        Add(box,note,Dock.Bottom);
        var answer=new TextBox{Name="CustomerGroupAnswer",IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(4),Padding=new Thickness(8)};
        box.Children.Add(answer);
        shade.Child=new Border{Child=box,Background=Ink("#FFFFFF"),CornerRadius=new CornerRadius(14),
            MaxWidth=550,Height=Math.Min(490,Math.Max(340,ActualHeight-60)),Margin=new Thickness(18),
            VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(16)};
        var stop=new CancellationTokenSource();
        var watch=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        Action close=null;
        RoutedEventHandler unloaded=(s,e)=>close();
        close=()=>{
            if(closeCustomerGroup!=close)return;
            closeCustomerGroup=null;watch.Stop();origin.Unloaded-=unloaded;
            stop.Cancel();stop.Dispose();turns.Clear();input.Clear();answer.Clear();note.Text="";
            layers.Children.Remove(shade);layers.Children[0].IsEnabled=true;
            if(closeAccountDialog==close)closeAccountDialog=null;
        };
        Func<bool> current=()=>closeCustomerGroup==close&&origin==unifiedChatHost&&origin.IsLoaded&&
            item.Unified.CustomerModel==selection&&
            CustomerGroupScope(owner,item)&&SameMember(member,account)&&room==item.Unified.Room&&revision==item.Unified.RoomRevision;
        Func<Task<bool>> authorized=async()=>{
            if(!current())return false;
            var client=await UnifiedChannel(item);
            if(!current())return false;
            var me=await client.Send(new{action="me"});
            if(!current()||!SameMember(member,me)||!me.localContent)return false;
            var list=await client.Send(new{action="chat_list"});
            return current()&&list.chats!=null&&list.chats.Any(r=>r.id==room&&r.roomRevision==revision&&r.groupChat&&!r.external);
        };
        Func<bool> sameConnection=()=>matches(ReadBoundEnterpriseProfile(owner.Id,selection));
        bool checking=false;
        watch.Tick+=async(s,e)=>{
            if(checking)return;
            checking=true;
            try{if(!await authorized())close();}
            catch(UnauthorizedAccessException){close();}
            catch(Exception){if(current())note.Text="暂时无法核对群聊权限。";}
            finally{checking=false;}
        };
        submitQuestion.Click+=async(s,e)=>{
            var question=input.Text;
            if(!current()||!submitQuestion.IsEnabled||String.IsNullOrWhiteSpace(question))return;
            byte[] data=null;
            bool dispatched=false;
            bool receiving=false;
            submitQuestion.IsEnabled=false;input.IsReadOnly=true;answer.Clear();note.Text="正在核对群聊权限…";
            try{
                if(!await authorized()){close();return;}
                if(!sameConnection()){
                    turns.Clear();note.Text="客户连接已变更，请关闭后重新打开。未发送。";return;
                }
                bool native=CustomerRawOnly(saved.Protocol);
                bool streaming=saved.Protocol==CustomerGenerateContent?ValidateCustomerDestination(saved):selection.UseStream;
                data=native?CustomerNativeTextPayload(saved,question,turns,streaming):
                    CustomerModelPayload(saved.Model,question,streaming,turns,saved.Protocol);
                Action<string> receive=null;
                if(streaming){
                    var nativePreview=native?new CustomerNativeTextStream(saved):null;
                    var preview=native?null:new CustomerStreamPreview(saved.Protocol,saved.Model);
                    receive=part=>{
                        Action append=()=>{
                            if(!receiving||!current())return;
                            var fragment=native?nativePreview.Feed(part):preview.Push(part);
                            if(!String.IsNullOrEmpty(fragment))answer.AppendText(fragment);
                        };
                        if(Dispatcher.CheckAccess())append();
                        else Dispatcher.BeginInvoke(append);
                    };
                }
                note.Text="正在请求客户接口…";dispatched=true;
                receiving=true;
                var reply=await SendTopicModel(item,"对话",saved,data,stop.Token,receive);
                receiving=false;
                if(!await authorized()||!sameConnection()){close();return;}
                string status;
                var text=native?CustomerNativeTextAnswer(reply,saved,out status):
                    reply.IsEventStream?CustomerStreamText(reply,saved.Model,saved.Protocol,out status):
                    CustomerTextAnswer(reply,saved.Model,saved.Protocol,out status);
                note.Text=status;
                if(text!=null){
                    turns.Add(question);turns.Add(text);
                    answer.Text=text;input.Clear();
                }
            }catch(UnauthorizedAccessException){close();}
            catch(Exception){if(current())note.Text=dispatched?"未确认客户接口结果，问题已保留。":"未确认当前授权或配置，未发送。";}
            finally{
                receiving=false;
                if(data!=null)Array.Clear(data,0,data.Length);
                if(current()){submitQuestion.IsEnabled=true;input.IsReadOnly=false;}
            }
        };
        closeAccountDialog=closeCustomerGroup=close;
        origin.Unloaded+=unloaded;
        shade.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;close();}};
        KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
        layers.Children[0].IsEnabled=false;layers.Children.Add(shade);
        input.Focus();watch.Start();
    }

    sealed class EmployeeSourceChoice {
        public UnifiedEmployeeSources.Scope Scope;
        public UnifiedEmployeeSources.Snapshot Snapshot;
        public string[] Ids;
        public bool IncludeExperience;
        public int Epoch;
    }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<CustomerChatSelection,EmployeeSourceChoice>
        employeeSourceChoices=new System.Runtime.CompilerServices.ConditionalWeakTable<CustomerChatSelection,EmployeeSourceChoice>();

    async Task ChooseEmployeeSourceTurn(ChatThread item,CustomerChatSelection selection){
        var owner=session;
        var member=account;
        var employee=item.Unified.Employee;
        int epoch=chatEpoch;
        Func<bool> current=()=>epoch==chatEpoch&&CustomerEnterpriseScope(owner,item)&&
            SameMember(member,account)&&item.Unified.CustomerModel==selection&&item.Unified.Employee==employee&&
            item.Unified.Room==null&&!item.Unified.Busy;
        if(employee==null||!current())return;
        try{
            var directory=await FreshEmployeeSourceDirectory(owner,member,current,false);
            var scope=EmployeeSourceScope(owner,member,directory,employee.Id);
            if(!await RecheckDirectEmployee(item)||!current())return;
            var store=new UnifiedEmployeeSources(scope,_=>current());
            var snapshot=store.Load();
            if(snapshot.Files.Count==0&&!snapshot.HasExperience){
                selection.Status=EnterpriseAccountText("当前岗位目录版本下没有本机引用。岗位目录版本已变化时，请重新核对本机引用。");
                RenderCustomerEnterpriseHint(item);return;
            }
            var form=new StackPanel{Margin=new Thickness(18)};
            var dialog=WorkforceDialog(EnterpriseAccountText("选择本轮本机资料"),form);
            form.Children.Add(EnterpriseLabel(UnifiedOwner(member.org)+" · "+employee.Name+" · "+selection.Model+"\n"+
                CustomerModelEndpoint(selection.Endpoint).Authority+" · "+EnterpriseAccountText("只用于本轮。")));
            var options=snapshot.Files.Select(file=>new CheckBox{Content=file.Name+" · "+file.Size+" B",Tag=file.Id,Margin=new Thickness(4)}).ToArray();
            foreach(var option in options)form.Children.Add(option);
            var experience=new CheckBox{Content=EnterpriseAccountText("选入本机工作经验"),Margin=new Thickness(4)};
            if(snapshot.HasExperience){
                form.Children.Add(experience);
                form.Children.Add(new TextBox{Text=store.ReadExperience(snapshot),IsReadOnly=true,MaxHeight=120,
                    TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            }
            var controls=new WrapPanel();form.Children.Add(controls);
            var cancel=Btn(EnterpriseAccountText("取消"),()=>dialog.DialogResult=false);cancel.IsCancel=true;controls.Children.Add(cancel);
            controls.Children.Add(Primary(EnterpriseAccountText("选入本轮"),()=>dialog.DialogResult=current()&&
                (experience.IsChecked==true||options.Any(x=>x.IsChecked==true))));
            if(dialog.ShowDialog()!=true||!current())return;
            employeeSourceChoices.Remove(selection);
            employeeSourceChoices.Add(selection,new EmployeeSourceChoice{Scope=scope,Snapshot=snapshot,
                Ids=options.Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToArray(),
                IncludeExperience=experience.IsChecked==true,Epoch=epoch});
            selection.Status=EnterpriseAccountText("已选择本机资料，发送前请核对。");
            RenderCustomerEnterpriseHint(item);
        }catch(Exception){if(current()){selection.Status=EmployeeDirectoryChanged;RenderCustomerEnterpriseHint(item);}}
    }

    void RenderCustomerEnterpriseHint(ChatThread item){
        var selection=item.Unified.CustomerModel;
        thinking=draft.IsReadOnly=item.Unified.Busy;
        chatHint.Text=(item.Unified.Employee==null?EnterpriseAccountText("客户直连"):EnterpriseAccountText("基础岗位直连"))+" · "+selection.Model+" · "+
            (selection.Status??(item.Unified.Employee==null?EnterpriseAccountText("仅本次私聊，不共享到企业会话。"):EnterpriseAccountText("不带知识库、工作记忆或原会话。")));
        var owner=session;
        if(item.Unified.Employee!=null&&item.Unified.Room==null&&!item.Unified.Busy){
            EmployeeSourceChoice chosen;
            bool hasChoice=employeeSourceChoices.TryGetValue(selection,out chosen)&&chosen.Epoch==chatEpoch;
            var local=new Hyperlink(new Run(hasChoice?EnterpriseAccountText("清除本轮本机资料"):EnterpriseAccountText("选择本轮本机资料")));
            local.Click+=async(s,e)=>{
                if(!CustomerEnterpriseScope(owner,item)||item.Unified.CustomerModel!=selection||item.Unified.Busy)return;
                if(hasChoice){employeeSourceChoices.Remove(selection);selection.Status=null;RenderCustomerEnterpriseHint(item);}
                else await ChooseEmployeeSourceTurn(item,selection);
            };
            chatHint.Inlines.Add(new Run("  "));chatHint.Inlines.Add(local);
        }
        if(item.Unified.Room==null&&!item.Unified.Busy&&CustomerEnterpriseScope(owner,item)){
            var optimize=new Hyperlink(new Run(MeetingText("智能优化")));
            optimize.Click+=(s,e)=>{
                if(CustomerEnterpriseScope(owner,item)&&item.Unified.CustomerModel==selection&&!item.Unified.Busy)
                    OpenUnifiedOptimization(item,0);
            };
            chatHint.Inlines.Add(new Run("  "));chatHint.Inlines.Add(optimize);
            var caption=selection.AllowTextTool?EnterpriseAccountText("关闭本机文本工具"):EnterpriseAccountText("启用本机文本工具");
            var tool=new Hyperlink(new Run(caption));
            System.Windows.Automation.AutomationProperties.SetName(tool,caption);
            tool.Click+=(s,e)=>{
                if(!CustomerEnterpriseScope(owner,item)||item.Unified.CustomerModel!=selection||item.Unified.Busy)return;
                selection.AllowTextTool=!selection.AllowTextTool;
                RenderCustomerEnterpriseHint(item);
            };
            chatHint.Inlines.Add(new Run("  "));chatHint.Inlines.Add(tool);
        }
    }

    async Task<bool> RecheckDirectEmployee(ChatThread item){
        if(item==null||item.Unified.CustomerModel==null||item.Unified.Employee==null)return true;
        var employee=item.Unified.Employee;
        try{
            var client=await UnifiedChannel(item);
            if(await employee.Authorized(client))return UnifiedChatAllowed(item);
        }catch(UnauthorizedAccessException){}
        catch(Exception){
            if(chatHint!=null&&UnifiedChatAllowed(item))chatHint.Text=EnterpriseAccountText("暂时无法核对数字员工，请稍后重试。");
            return false;
        }
        if(UnifiedChatAllowed(item)){
            if(chatThread==item)RemoveInvalidEmployeeDirect(item);
            else{RemoveUnifiedChat(item);DrawChatList();}
            RefreshUnifiedCompanyRooms(item.Unified.Org);
        }
        return false;
    }

    void RemoveInvalidEmployeeDirect(ChatThread item){
        RemoveUnifiedChat(item);
        OpenUnifiedBlank(unifiedChatIdentity);DrawChatList();ChatView();
        chatHint.Text="数字员工或授权已变更，请从数字员工重新进入。";
    }

    // Only the currently authorized turn may paint a partial result. The complete
    // response parser still decides whether anything is committed to history.
    Action<string> EnterpriseStreamPreview(CustomerModelSettings settings,Func<bool> current,Action<string> show){
        var native=CustomerRawOnly(settings.Protocol);
        var standard=native?null:new CustomerStreamPreview(settings.Protocol,settings.Model);
        var provider=native?new CustomerNativeTextStream(settings):null;
        return chunk=>{
            if(String.IsNullOrEmpty(chunk))return;
            Action append=()=>{
                if(!current())return;
                string fragment=native?provider.Feed(chunk):standard.Push(chunk);
                if(!String.IsNullOrEmpty(fragment))show(fragment);
            };
            if(Dispatcher.CheckAccess())append();
            else Dispatcher.BeginInvoke(append);
        };
    }

    Task SendCustomerEnterprise(ChatThread item,string input,string openingCaption=null){
        return SendCustomerEnterpriseTurn(item,input,openingCaption,false);
    }
    async Task SendCustomerEnterpriseTurn(ChatThread item,string input,string openingCaption,bool voiceTurn){
        var owner=session;
        var member=account;
        var state=item.Unified;
        var selection=state.CustomerModel;
        if(selection==null||state.Busy)return;
        EmployeeSourceChoice sourceChoice=null;
        if(!voiceTurn&&openingCaption==null&&employeeSourceChoices.TryGetValue(selection,out sourceChoice)&&sourceChoice.Epoch!=chatEpoch){
            employeeSourceChoices.Remove(selection);
            selection.Status=EnterpriseAccountText("本轮本机资料选择已失效，请重新选择。");
            RenderCustomerEnterpriseHint(item);return;
        }
        if(String.IsNullOrWhiteSpace(input)&&!HasDirectEmployeeFiles(item)&&sourceChoice==null)return;
        var chosenFiles=openingCaption==null&&!voiceTurn?selection.Files.ToArray():new string[0];
        var files=chosenFiles;
        if(!CustomerEnterpriseScope(owner,item)){
            chatHint.Text="请切回对话所属企业并核对授权。未发送，草稿已保留。";return;
        }
        var epoch=chatEpoch;
        var employee=state.Employee;
        bool native=CustomerRawOnly(selection.Protocol);
        var meter=openingCaption==null&&selection.AllowTextTool?new CustomerToolMeter(selection.Protocol):null;
        var stop=selection.Request=new CancellationTokenSource();
        Func<bool> current=()=>!stop.IsCancellationRequested&&epoch==chatEpoch&&
            state.CustomerModel==selection&&selection.Request==stop&&state.Employee==employee&&
            SameMember(member,account)&&CustomerEnterpriseScope(owner,item);
        state.Busy=thinking=draft.IsReadOnly=true;submit.IsEnabled=false;
        selection.Latest=null;selection.ToolReplies.Clear();
        selection.Status="正在核对企业身份…";
        RenderCustomerEnterpriseHint(item);
        byte[] data=null;
        bool dispatched=false;
        string openingKey=null;
        UnifiedEmployeeSources.Selection sourceFiles=null;
        try{
            var client=await UnifiedChannel(item);
            if(!current())return;
            var me=await client.Send(new{action="me"});
            if(!current())return;
            if(!SameMember(member,me)||!me.localContent)throw new UnauthorizedAccessException();
            if(employee!=null&&!await employee.Authorized(client)){
                if(current())RemoveInvalidEmployeeDirect(item);
                return;
            }
            if(!current())return;
            var settings=ReadBoundEnterpriseProfile(owner.Id,selection);
            if(settings==null||settings.Endpoint!=selection.Endpoint||settings.Model!=selection.Model||
                settings.Protocol!=selection.Protocol||CustomerChatProfileKey(settings)!=selection.Credential){
                selection.Status="客户连接已变更。请重新选择连接并新建私聊。未发送。";return;
            }
            if(sourceChoice!=null){
                try{
                    var directory=await FreshEmployeeSourceDirectory(owner,member,current,false);
                    if(employee==null||employee.Id!=sourceChoice.Scope.Employee||
                        EmployeeSourceScope(owner,member,directory,employee.Id).RoleRevision!=sourceChoice.Scope.RoleRevision)
                        throw new UnauthorizedAccessException();
                    var sources=new UnifiedEmployeeSources(sourceChoice.Scope,_=>current());
                    sourceFiles=sources.ReadSelected(sourceChoice.Snapshot,sourceChoice.Ids,sourceChoice.IncludeExperience,current);
                    if(sourceFiles.Paths.Intersect(chosenFiles,StringComparer.OrdinalIgnoreCase).Any()){
                        selection.Status=EnterpriseAccountText("同一文件已从本机资料和附件各选一次，请去掉重复选择。");return;
                    }
                    files=chosenFiles.Concat(sourceFiles.Paths).ToArray();
                }catch(Exception){
                    employeeSourceChoices.Remove(selection);
                    selection.Status=EmployeeDirectoryChanged;return;
                }
            }
            Action<string,string> observed=null;
            var experience=sourceFiles==null?null:sourceFiles.Experience;
            Func<byte[]> payload=()=>employee!=null?employee.Payload(settings,selection,input,files,observed,openingCaption==null,experience):
                native?CustomerNativeTextPayload(settings,input,selection.Turns,selection.UseStream,files,observed,
                    textTool:meter==null?null:CustomerNativeReadTextDefinition(settings.Protocol)):
                CustomerModelPayload(settings.Model,input,false,selection.Turns,settings.Protocol,files,observed,
                    stream:selection.UseStream,allowTextTool:meter!=null);
            if(files.Length!=0){
                Dictionary<string,string> confirmedFiles;
                try{confirmedFiles=await Task.Run(()=>SnapshotEnterpriseFiles(files,stop.Token),stop.Token);}
                catch(Exception){
                    selection.Status="资料未能读取，请核对本机文件后重试。未发送。";return;
                }
                if(!current()||draft.Text!=input||!selection.Files.SequenceEqual(chosenFiles))return;
                if(confirmedFiles.Where(entry=>chosenFiles.Contains(entry.Key,StringComparer.OrdinalIgnoreCase)).Any(entry=>{
                    string chosen;
                    return !selection.ReusedFiles.TryGetValue(entry.Key,out chosen)||chosen!=entry.Value;
                })){
                    selection.Status=EnterpriseAccountText("本机附件已变化，未发送。请重新选择该文件。草稿已保留。");return;
                }
                observed=(file,digest)=>{
                    string expected;
                    if(!confirmedFiles.TryGetValue(file,out expected)||digest!=expected)
                        throw new CustomerFileChangedException();
                    confirmedFiles.Remove(file);
                    if(sourceFiles!=null&&sourceFiles.Paths.Contains(file,StringComparer.OrdinalIgnoreCase))sourceFiles.Observe(file,digest);
                };
                if(!ConfirmEmployeeFiles(item,selection,files,current)){
                    selection.Status=EnterpriseAccountText("已取消，草稿和选中资料保留。");return;
                }
                if(!current()||draft.Text!=input||!selection.Files.SequenceEqual(chosenFiles))return;
                selection.Status=EnterpriseAccountText("正在读取本次确认的资料…");RenderCustomerEnterpriseHint(item);
                try{
                    data=await Task.Run(payload,stop.Token);
                    if(confirmedFiles.Count!=0)throw new CustomerFileChangedException();
                }catch(CustomerFileChangedException){
                    selection.Status=EnterpriseAccountText("本机附件已变化，未发送。请重新核对并确认本轮附件。草稿已保留。");return;
                }
                catch(Exception){selection.Status="资料未能读取，请核对本机文件后重试。未发送。";return;}
                if(!current())return;
                me=await client.Send(new{action="me"});
                if(!current())return;
                if(!SameMember(member,me)||!me.localContent)throw new UnauthorizedAccessException();
                if(employee!=null&&!await employee.Authorized(client)){
                    if(current())RemoveInvalidEmployeeDirect(item);
                    return;
                }
                if(!current()||draft.Text!=input||!selection.Files.SequenceEqual(chosenFiles))return;
                var latest=ReadBoundEnterpriseProfile(owner.Id,selection);
                if(latest==null||latest.Endpoint!=settings.Endpoint||latest.Model!=settings.Model||
                    latest.Protocol!=settings.Protocol||CustomerChatProfileKey(latest)!=selection.Credential){
                    selection.Status="客户连接已变更，资料未发送。请重新选择连接。";return;
                }
            }else data=payload();
            if(sourceFiles!=null){
                try{
                    var directory=await FreshEmployeeSourceDirectory(owner,member,current,false);
                    if(EmployeeSourceScope(owner,member,directory,sourceChoice.Scope.Employee).RoleRevision!=sourceChoice.Scope.RoleRevision)
                        throw new UnauthorizedAccessException();
                    sourceFiles.VerifyBeforeSend();
                    var latest=ReadBoundEnterpriseProfile(owner.Id,selection);
                    if(latest==null||latest.Endpoint!=selection.Endpoint||latest.Model!=selection.Model||
                        latest.Protocol!=selection.Protocol||CustomerChatProfileKey(latest)!=selection.Credential)
                        throw new UnauthorizedAccessException();
                }catch(Exception){
                    employeeSourceChoices.Remove(selection);
                    selection.Status=EmployeeDirectoryChanged;return;
                }
                employeeSourceChoices.Remove(selection);
            }
            if(openingCaption!=null||voiceTurn){
                using(var hash=new System.Security.Cryptography.HMACSHA256(CustomerConnectionSalt))
                    openingKey=(voiceTurn?"voice:":"guided:")+Convert.ToBase64String(hash.ComputeHash(data));
                if(selection.PendingRequests.ContainsKey(openingKey)){
                    selection.Status="原请求结果仍待核，未再次发送。草稿已保留。";return;
                }
                selection.PendingRequests[openingKey]=Guid.NewGuid().ToString("N");
            }
            selection.Status="正在请求客户接口…";
            RenderCustomerEnterpriseHint(item);
            dispatched=true;
            Func<Task<bool>> stillAuthorized=async ()=>{
                if(!current())return false;
                var activeMember=await client.Send(new{action="me"});
                if(!current())return false;
                if(!SameMember(member,activeMember)||!activeMember.localContent)throw new UnauthorizedAccessException();
                if(employee!=null&&!await employee.Authorized(client)){
                    if(current())RemoveInvalidEmployeeDirect(item);
                    return false;
                }
                if(sourceFiles!=null){
                    var directory=await FreshEmployeeSourceDirectory(owner,member,current,false);
                    if(EmployeeSourceScope(owner,member,directory,sourceChoice.Scope.Employee).RoleRevision!=sourceChoice.Scope.RoleRevision){
                        selection.Status=EmployeeDirectoryChanged;return false;
                    }
                    if(sourceChoice.IncludeExperience){
                        try{
                            var sources=new UnifiedEmployeeSources(sourceChoice.Scope,_=>current());
                            sources.ReadExperience(sourceChoice.Snapshot);
                        }catch(Exception){selection.Status=EnterpriseAccountText("本机工作经验已更新。本轮不再续发。");return false;}
                    }
                }
                return current()&&state.Employee==employee;
            };
            CustomerModelResponse response;
            bool toolContinuation=false;
            while(true){
                if(meter!=null)meter.Begin();
                var live=selection.StreamText=selection.UseStream?new StringBuilder():null;
                Action<string> receive=live==null?null:EnterpriseStreamPreview(settings,
                    ()=>current()&&selection.StreamText==live,fragment=>{
                        live.Append(fragment);
                        RenderCustomerStreamBubble(owner,item,selection,fragment);
                    });
                response=await SendTopicModel(item,toolContinuation?"工具续发":"对话",settings,data,stop.Token,receive);
                toolContinuation=true;
                if(meter!=null)meter.Record(response);
                if(!await stillAuthorized())return;
                selection.Latest=response;
                if(meter==null)break;
                var turn=native?(ICustomerToolReview)CustomerNativeToolTurn.Read(settings,data,response):
                    CustomerToolTurn.Read(settings,data,response);
                if(!CanReviewCustomerTextTools(turn))break;
                var labelsByPath=CustomerFileLabels(selection,files);
                var approved=ReviewCustomerTextTools(turn,current,stop.Token,
                    files.Select(f=>labelsByPath[f]).ToArray(),settings.Protocol);
                if(approved==null||!voiceTurn&&!selection.Files.SequenceEqual(chosenFiles)){
                    selection.Status=EnterpriseAccountText("本机文本未回传。草稿和原始回包已保留。");return;
                }
                if(!await stillAuthorized())return;
                var verified=ReadBoundEnterpriseProfile(owner.Id,selection);
                if(!turn.Matches(verified)){
                    selection.Status=EnterpriseAccountText("客户连接已变更，本机文本未回传。");return;
                }
                var next=native?((CustomerNativeToolTurn)turn).Continue(verified,approved,current,stop.Token):
                    ((CustomerToolTurn)turn).Continue(verified,approved,current,stop.Token);
                Array.Clear(data,0,data.Length);
                data=next;
                selection.ToolReplies.Add(response.Body);
                selection.Latest=null;
                selection.StreamText=null;
                if(customerBubbleOwner==selection)RemoveCustomerStreamBubble();
            }
            string status;
            var answer=native?CustomerNativeTextAnswer(response,settings,out status,meter==null):
                CustomerStreamText(response,settings.Model,settings.Protocol,out status,meter==null);
            selection.Status=status;
            if(openingKey!=null&&(answer!=null||((int)response.Status>=400&&(int)response.Status<500&&(int)response.Status!=408)))
                selection.PendingRequests.Remove(openingKey);
            if(answer==null)return;
            var visible=openingCaption==null?input:"";
            var historyText=input;
            if(files.Length!=0){
                var names=CustomerFileLabels(selection,files);
                visible=String.Join("\n",new[]{input}.Where(x=>!String.IsNullOrEmpty(x)).Concat(files.Select(p=>"["+EnterpriseAccountText(employee==null?"客户附件：":"岗位附件：")+names[p]+"]")));
                historyText=(String.IsNullOrEmpty(input)?"":input+"\n")+"[本轮曾附文件，未随当前请求重传。]";
                selection.Files.Clear();selection.ReusedFiles.Clear();
                selection.Status+=" "+EnterpriseAccountText("续问不会自动重传附件。");
            }
            if(selection.Turns.Count==0)item.Title=(employee==null?EnterpriseAccountText("客户直连"):employee.Name+" · "+EnterpriseAccountText("基础岗位直连"))+" · "+UnifiedSummary(openingCaption??visible);
            var pair=new[]{visible,answer};
            if(sourceFiles==null){selection.Turns.Add(historyText);selection.Turns.Add(answer);}
            else selection.Status+=" "+EnterpriseAccountText("本机资料及本轮回复不会进入续问上下文。");
            state.Own.Add(true);state.Own.Add(false);
            conversation.AddRange(pair);displayed.AddRange(pair);
            if(!voiceTurn&&openingCaption==null&&draft.Text==input)draft.Clear();
            if(files.Length==0)DrawMessages();else ChatView();
            DrawChatList();
        }catch(UnauthorizedAccessException){
            if(current())HandleUnifiedDenial();
        }catch(Exception){
            selection.Status=dispatched?"未确认客户接口结果，请核对后再试。草稿已保留。":"未能核对身份或客户连接，未发送。";
        }finally{
            if(data!=null)Array.Clear(data,0,data.Length);
            if(!current())selection.Status=dispatched?"请求已发出，未接收离开后的结果。":"已停止，未发送。";
            else if(meter!=null)selection.Status+=meter.Summary();
            selection.StreamText=null;
            if(customerBubbleOwner==selection)RemoveCustomerStreamBubble();
            state.Busy=false;selection.Request=null;stop.Dispose();
            if(item==chatThread&&UnifiedChatAllowed(item)){
                draft.IsReadOnly=thinking=false;
                // ChatView replaces the composer before the new history receives Loaded.
                if(currentView==labels["assistant"]&&active==null&&history!=null&&submit!=null){
                    submit.IsEnabled=true;RenderCustomerEnterpriseHint(item);
                }
            }
        }
    }
}
