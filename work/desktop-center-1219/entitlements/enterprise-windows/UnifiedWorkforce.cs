using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Workspace {
    // Keep only the navigation position when leaving for the shared conversation.
    int workforceSession=-1;
    DigitalEmployeeTab workforceTab;
    bool workforceManagement;
    readonly double[] workforceOffsets=new double[4];
    // No employee data or management actions are attached to a rejected read.
    static readonly DigitalEmployeeDirectory deniedWorkforceRead=new DigitalEmployeeDirectory();
    static readonly DigitalEmployeeDirectory throttledWorkforceRead=new DigitalEmployeeDirectory();

    sealed class WorkforceMember {
        public string id { get; set; }
        public string name { get; set; }
    }

    sealed class WorkforceEmployee {
        public string id { get; set; }
        public string name { get; set; }
        public string unit { get; set; }
        public string role { get; set; }
        public string duties { get; set; }
        public string experience { get; set; }
        public bool enabled { get; set; }
        public bool canChat { get; set; }
        public string[] users { get; set; }
    }

    sealed class WorkforceReply {
        public string org { get; set; }
        public string member { get; set; }
        public long? revision { get; set; }
        public bool canManageEmployees { get; set; }
        public WorkforceMember[] users { get; set; }
        public WorkforceEmployee[] employees { get; set; }
        public DigitalEmployeeRoom[] rooms { get; set; }
        public DigitalEmployeeInvitation[] invitations { get; set; }
        public DigitalEmployeeLimit[] limits { get; set; }
        public bool saved { get; set; }
        public string chat { get; set; }
    }

    internal async Task OpenUnifiedWorkforce(bool manage=false){
        var owner=account;
        if(owner==null||String.IsNullOrEmpty(owner.org)||String.IsNullOrEmpty(owner.id)||
           (owner.role!="admin"&&owner.role!="staff"))throw new UnauthorizedAccessException();
        var org=owner.org;
        var member=owner.id;
        int session=enterprise.SessionRevision;
        Func<bool> current=()=>UnifiedBusinessActive()&&session==enterprise.SessionRevision&&account==owner&&
            owner.org==org&&owner.id==member;
        Func<object,Task<WorkforceReply>> request=async body=>{
            if(!current())throw new OperationCanceledException();
            long generation=enterpriseNavigationGeneration;
            var result=await enterprise.SendWorkforce<WorkforceReply>(body);
            if(!current()||generation!=enterpriseNavigationGeneration)throw new OperationCanceledException();
            if(result.org!=org||result.member!=member)throw new UnauthorizedAccessException();
            return result;
        };

        WorkforceReply data=null;
        Func<Task<DigitalEmployeeDirectory>> load=async()=>{
            data=null;
            long readGeneration=enterpriseNavigationGeneration;
            WorkforceReply reply=null;
            DigitalEmployeeDirectory failure=null;
            try{reply=await request(new{action="employee_directory"});}
            catch(UnauthorizedAccessException){failure=deniedWorkforceRead;}
            catch(EnterpriseClient.RateLimitedException){failure=throttledWorkforceRead;}
            catch(WebException){}
            catch(InvalidDataException){}
            if(!current()||readGeneration!=enterpriseNavigationGeneration)throw new OperationCanceledException();
            if(failure==deniedWorkforceRead){
                await RefreshUnifiedIdentities(this.session);
                if(!current()||readGeneration!=enterpriseNavigationGeneration)throw new OperationCanceledException();
            }
            if(reply==null)return failure;
            if(reply.employees==null||reply.employees.Any(x=>x==null||String.IsNullOrEmpty(x.id))||
               reply.employees.Select(x=>x.id).Distinct().Count()!=reply.employees.Length)
                return null;
            data=reply;
            return new DigitalEmployeeDirectory{
                CanManageEmployees=owner.role=="admin"&&data.canManageEmployees&&data.revision.HasValue,
                Employees=data.employees.Select(x=>new DigitalEmployeeSummary{
                    Id=x.id,Name=x.name,Role=x.role,Duties=x.duties,Enabled=x.enabled,CanChat=x.canChat
                }).ToArray(),
                Rooms=data.rooms,Invitations=data.invitations,Limits=data.limits
            };
        };
        var route=BeginEnterpriseNavigation();
        var directory=await load();
        if(!current()||!route())return;
        Func<string,WorkforceEmployee> find=id=>{
            if(!current()||data==null)throw new OperationCanceledException();
            var employee=data.employees.FirstOrDefault(x=>x.id==id);
            if(employee==null)throw new InvalidOperationException("名单已变化，请重新读取。");
            return employee;
        };
        Func<bool> administrator=()=>current()&&data!=null&&data.canManageEmployees&&
            owner.role=="admin"&&data.revision.HasValue&&
            enterprisePageSurface is DigitalEmployeePage&&enterprisePageSurface.IsLoaded;
        Func<object,Task> commit=async body=>{
            if(!administrator())throw new OperationCanceledException();
            var receipt=await request(body);
            if(!receipt.saved||receipt.revision!=data.revision+1)throw new InvalidDataException();
            // A change to employee access can revoke an existing shared conversation.
            if(data.rooms!=null&&data.rooms.Length>0)RefreshUnifiedCompanyRooms(org);
        };
        Func<object,Task> change=async body=>{
            bool confirmed=true;
            try{await commit(body);}
            catch(WebException){confirmed=false;}
            catch(InvalidDataException){confirmed=false;}
            if(!current())return;
            await OpenUnifiedWorkforce(true);
            if(!confirmed&&current())ShowAccountNotice("操作结果未确认，请核对最新名单。");
        };
        Func<string,Task> edit=async id=>{
            if(!administrator())return;
            var item=id==null?null:find(id);
            var surface=enterprisePageSurface;
            Func<bool> active=()=>administrator()&&surface==enterprisePageSurface;
            if(EditUnifiedEmployee(data,item,active,commit)&&active())
                await OpenUnifiedWorkforce(true);
        };
        Func<string,Task> openRoom=id=>{
            if(!current()||unifiedChatIdentity!=org||!UnifiedGrant(org,owner.grantRevision))
                throw new UnauthorizedAccessException();
            return OpenUnifiedEnterpriseChat(id);
        };
        Func<string,Task> chat=async id=>{
            var item=find(id);
            if(!item.enabled||!item.canChat)throw new InvalidOperationException("当前无权使用该数字员工。");
            var room=await request(new{action="employee_chat",id});
            if(String.IsNullOrEmpty(room.chat))throw new InvalidDataException();
            // Only this server reply binds an employee id to this member's actual room.
            UnifiedRoom(org,room.chat).Unified.Employee=new DirectEmployee(item,room.chat);
            await openRoom(room.chat);
        };
        var actions=new DigitalEmployeeActions();
        actions.OnShown=(tab,management,viewport)=>{
            if(!current())return;
            if(workforceSession!=session)Array.Clear(workforceOffsets,0,workforceOffsets.Length);
            workforceSession=session;
            workforceTab=tab;
            workforceManagement=management;
            int index=management?3:(int)tab;
            viewport.Loaded+=(s,e)=>{if(current())viewport.ScrollToVerticalOffset(workforceOffsets[index]);};
            viewport.ScrollChanged+=(sender,scrollEvent)=>{
                if(current()&&viewport.IsLoaded&&scrollEvent.OriginalSource==viewport&&scrollEvent.VerticalChange!=0)
                    workforceOffsets[index]=viewport.VerticalOffset;
            };
        };
        actions.OpenRoom=async (id,back)=>{
            if(!current()||data==null||data.rooms==null||!data.rooms.Any(x=>x.Id==id&&x.Allowed))
                throw new OperationCanceledException();
            await openRoom(id);
        };
        actions.RespondToInvitation=async (id,accepted)=>{
            if(!current()||data==null||data.invitations==null||!data.invitations.Any(x=>x.Id==id))
                throw new OperationCanceledException();
            if(!(await request(new{action="employee_invitation",id,accepted})).saved)throw new InvalidDataException();
            return await load();
        };
        actions.OpenEdit=edit;
        actions.OpenKnowledge=async()=>{
            if(!administrator())return;
            await OpenManagedLocalEmployeeSources(this,administrator);
            if(current())await OpenUnifiedWorkforce(true);
        };
        actions.SetEnabled=async (id,enabled)=>{
            if(!administrator())return;
            var item=find(id);
            string verb=enabled?"恢复":"停用";
            if(item.enabled==enabled||!ConfirmEnterpriseAction(verb+"数字员工",item.name+"\n"+
                (enabled?"恢复前请核对模型和资料权限。":"停用后停止工作和模型调用，保留资料及历史。"),"确认"+verb))return;
            await change(new{action="employee_toggle",id,enabled,data.revision});
        };
        actions.TransferAndDelete=async id=>{
            if(!administrator())return;
            var item=find(id);
            if(!data.employees.Any(x=>x.enabled&&x.id!=item.id)){
                ConfirmEnterpriseAction("删除数字员工","请先创建或恢复另一名数字员工，接收资料和工作经验。",null);
                return;
            }
            if(item.enabled){
                if(ConfirmEnterpriseAction("删除数字员工","请先停用 "+item.name+"，再选择接收资料的员工。","先停用"))
                    await change(new{action="employee_toggle",id,enabled=false,data.revision});
                return;
            }
            var recipient=SelectWorkforceRecipient(item,data.employees);
            if(recipient==null)return;
            await change(new{action="employee_transfer_delete",id,transferTo=recipient,data.revision});
        };
        bool resume=workforceSession==session&&!manage;
        var initialTab=resume?workforceTab:DigitalEmployeeTab.Directory;
        bool emptyRoster=initialTab==DigitalEmployeeTab.Directory&&directory!=null&&
            directory.CanManageEmployees&&data!=null&&data.employees.Length==0;
        RenderDigitalEmployees(directory,load,chat,()=>edit(null),actions,
            initialTab,manage||emptyRoster||(resume&&workforceManagement));
    }

    const string EmployeeDirectoryChanged="岗位目录版本已变化，请重新核对本机引用。";

    async Task<WorkforceReply> FreshEmployeeSourceDirectory(CenterSession owner,EnterpriseClient.Item member,
                                                            Func<bool> current,bool management){
        if(!current()||owner==null||owner!=session||!SameMember(member,account))throw new OperationCanceledException();
        var client=await UnifiedChatClient(member.org,member.grantRevision);
        if(!current())throw new OperationCanceledException();
        var me=await client.Send(new{action="me"});
        if(!current())throw new OperationCanceledException();
        if(!SameMember(member,me)||!me.localContent||me.role!=member.role||management&&me.role!="admin")
            throw new UnauthorizedAccessException();
        var directory=await client.SendWorkforce<WorkforceReply>(new{action="employee_directory"});
        if(!current())throw new OperationCanceledException();
        if(directory==null||directory.org!=me.org||directory.member!=me.id||!directory.revision.HasValue||
           management&&!directory.canManageEmployees||directory.employees==null||
           directory.employees.Any(x=>x==null||String.IsNullOrWhiteSpace(x.id))||
           directory.employees.Select(x=>x.id).Distinct().Count()!=directory.employees.Length)
            throw new UnauthorizedAccessException();
        return directory;
    }

    static UnifiedEmployeeSources.Scope EmployeeSourceScope(CenterSession owner,EnterpriseClient.Item member,
                                                            WorkforceReply directory,string id){
        var employee=directory.employees.SingleOrDefault(x=>x.id==id);
        if(employee==null||!employee.enabled||!employee.canChat||String.IsNullOrWhiteSpace(employee.role))
            throw new UnauthorizedAccessException();
        return new UnifiedEmployeeSources.Scope(owner.Id,member.org,member.id,id,member.grantRevision,
            directory.revision.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    async Task OpenManagedLocalEmployeeSources(Window parent,Func<bool> current,string subject=null){
        var owner=session;
        var member=account;
        Func<bool> authorized=()=>parent.IsVisible&&current()&&ReferenceEquals(owner,session)&&SameMember(member,account);
        WorkforceReply directory;
        try{directory=await FreshEmployeeSourceDirectory(owner,member,authorized,true);}
        catch(Exception){if(authorized())ShowAccountNotice(EmployeeDirectoryChanged);return;}
        if(!authorized())return;
        var people=directory.employees.Where(x=>x.enabled&&x.canChat&&!String.IsNullOrWhiteSpace(x.role)&&
            (subject==null||x.id==subject)).ToArray();
        var form=new StackPanel{Margin=new Thickness(18)};
        var dialog=WorkforceDialog("本机岗位资料",form);dialog.Owner=parent;
        var choose=new ComboBox{Name="LocalEmployeeSourceEmployee",MinHeight=32};
        foreach(var person in people)choose.Items.Add(new ComboBoxItem{Content=person.name+" · "+person.role+" · "+person.unit,Tag=person.id});
        form.Children.Add(choose);
        var files=new StackPanel();form.Children.Add(files);
        var tip=EnterpriseLabel(people.Length==0?"当前账号没有可配置的岗位。":
            "本机引用只属于当前成员。目录版本改变后须重新核对。");form.Children.Add(tip);
        var commands=new WrapPanel();form.Children.Add(commands);
        form.Children.Add(EnterpriseLabel("本机岗位工作经验"));
        var experience=new TextBox{MinHeight=88,MaxHeight=160,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,IsEnabled=false};
        form.Children.Add(experience);
        form.Children.Add(EnterpriseLabel("保存后仅留在本机。对话中须选入本轮，模型才会收到。清空后保存可移除。"));
        UnifiedEmployeeSources store=null;
        UnifiedEmployeeSources.Snapshot visible=null;
        bool busy=false;
        Func<bool> live=()=>authorized()&&dialog.IsVisible;
        Action draw=()=>{
            files.Children.Clear();
            if(visible==null)return;
            foreach(var file in visible.Files)
                files.Children.Add(new CheckBox{Content=file.Name+" · "+file.Size+" B",Tag=file.Id,Margin=new Thickness(4)});
        };
        Func<bool,Task> save=async add=>{
            if(busy||store==null||visible==null||!live())return;
            var snapshot=visible;
            var source=store;
            string[] picked=new string[0],removed=new string[0];
            if(add){
                var picker=new Microsoft.Win32.OpenFileDialog{Title="选择本机岗位资料",Multiselect=true,
                    CheckFileExists=true,DereferenceLinks=false};
                if(picker.ShowDialog(dialog)!=true)return;
                picked=picker.FileNames;
            }else{
                removed=files.Children.OfType<CheckBox>().Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToArray();
                if(removed.Length==0)return;
            }
            busy=true;choose.IsEnabled=false;
            try{
                var verified=await FreshEmployeeSourceDirectory(owner,member,live,true);
                if(verified.revision!=directory.revision){visible=null;experience.Clear();experience.IsEnabled=false;draw();tip.Text=EmployeeDirectoryChanged;return;}
                EmployeeSourceScope(owner,member,verified,people[choose.SelectedIndex].id);
                if(!live()||store!=source||visible!=snapshot)return;
                visible=source.Save(snapshot,picked,removed,null);
                draw();tip.Text="本机引用已更新。";
            }catch(Exception){if(live())tip.Text="本机引用未更新，请重新核对岗位和文件。";}
            finally{busy=false;choose.IsEnabled=true;}
        };
        commands.Children.Add(Btn("添加本机资料",async ()=>await save(true)));
        commands.Children.Add(Btn("移除选中引用",async ()=>await save(false)));
        form.Children.Add(Btn("确认保存工作经验",async ()=>{
            if(busy||store==null||visible==null||!live())return;
            var source=store;
            var snapshot=visible;
            var text=experience.Text;
            busy=true;choose.IsEnabled=false;experience.IsEnabled=false;
            try{
                var verified=await FreshEmployeeSourceDirectory(owner,member,live,true);
                if(verified.revision!=directory.revision){visible=null;experience.Clear();draw();tip.Text=EmployeeDirectoryChanged;return;}
                EmployeeSourceScope(owner,member,verified,people[choose.SelectedIndex].id);
                if(!live()||store!=source||visible!=snapshot)return;
                visible=source.Save(snapshot,new string[0],new string[0],text);
                draw();tip.Text="工作经验已保存到本机。";
            }catch(Exception){if(live())tip.Text="工作经验未保存，请重新核对岗位。";}
            finally{busy=false;choose.IsEnabled=true;experience.IsEnabled=visible!=null;}
        }));
        if(subject==null)commands.Children.Add(Btn("查看原企业共享资料",async ()=>{
            if(busy||!live())return;
            busy=true;choose.IsEnabled=false;
            try{
                await FreshEmployeeSourceDirectory(owner,member,live,true);
                if(live())await OpenSharedKnowledgePreview(dialog,live);
            }catch(Exception){if(live())tip.Text="暂时无法读取原企业共享资料，请核对权限。";}
            finally{busy=false;choose.IsEnabled=true;}
        }));
        commands.Children.Add(Btn("关闭",()=>dialog.Close()));
        choose.SelectionChanged+=async(s,e)=>{
            if(!live()||busy||choose.SelectedIndex<0)return;
            busy=true;choose.IsEnabled=false;store=null;visible=null;experience.IsEnabled=false;experience.Clear();draw();
            var who=people[choose.SelectedIndex];
            try{
                var verified=await FreshEmployeeSourceDirectory(owner,member,live,true);
                if(verified.revision!=directory.revision){tip.Text=EmployeeDirectoryChanged;return;}
                var scope=EmployeeSourceScope(owner,member,verified,who.id);
                if(!live())return;
                store=new UnifiedEmployeeSources(scope,_=>live());
                var snapshot=store.Load();
                experience.Text=store.ReadExperience(snapshot);
                visible=snapshot;experience.IsEnabled=true;draw();
                tip.Text="本机引用只属于当前成员。目录版本改变后须重新核对。";
            }catch(Exception){if(live())tip.Text=EmployeeDirectoryChanged;}
            finally{busy=false;choose.IsEnabled=true;}
        };
        if(people.Length==1)dialog.Loaded+=(s,e)=>choose.SelectedIndex=0;
        ShowWorkforceDialog(dialog);
    }

    Window WorkforceDialog(string title,StackPanel form){
        return new Window{Owner=this,Title=title,FontFamily=NativeTypeface,FontSize=BodySize,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
            Language=Language,FlowDirection=FlowDirection,Width=Math.Min(540,SystemParameters.WorkArea.Width),
            MaxHeight=Math.Min(720,SystemParameters.WorkArea.Height),SizeToContent=SizeToContent.Height,
            Background=Brushes.White,Content=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
    }

    bool EditUnifiedEmployee(WorkforceReply data,WorkforceEmployee item,
                                        Func<bool> current,Func<object,Task> commit){
        bool create=item==null;
        if(create)item=new WorkforceEmployee{enabled=true};
        var form=new StackPanel{Margin=new Thickness(22)};
        var dialog=WorkforceDialog(create?"创建数字员工":"编辑数字员工",form);
        Func<string,string,int,bool,TextBox> field=(caption,value,limit,multiline)=>{
            form.Children.Add(EnterpriseLabel(caption,BodySize,true));
            var box=new TextBox{Text=value??"",MaxLength=limit,Padding=new Thickness(10,7,10,7),
                AcceptsReturn=multiline,TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap,
                Foreground=Ink("#18324F"),MaxHeight=138,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            System.Windows.Automation.AutomationProperties.SetName(box,caption);
            var frame=LoginField(box);
            box.MinHeight=multiline?64:32;
            frame.Width=Double.NaN;frame.MaxWidth=Double.PositiveInfinity;
            frame.HorizontalAlignment=HorizontalAlignment.Stretch;
            frame.Margin=new Thickness(0,0,0,10);
            form.Children.Add(frame);
            return box;
        };
        var name=field("名称",item.name,80,false);
        var unit=field("部门",item.unit,80,false);
        var role=field("岗位职责",item.role,1000,true);
        if(!current())return false;
        form.Children.Add(EnterpriseLabel("本机岗位资料",BodySize,true));
        if(create)form.Children.Add(EnterpriseLabel("保存新岗位后，可从编辑页选择本机资料。"));
        else form.Children.Add(Btn("本机岗位资料",async ()=>{
            if(current()&&dialog.IsVisible)
                await OpenManagedLocalEmployeeSources(dialog,()=>current()&&dialog.IsVisible,item.id);
        }));
        bool preserveSharedExperience=!create&&item.experience!="";
        if(preserveSharedExperience)form.Children.Add(EnterpriseLabel(
            (item.experience==null?"原企业工作经验状态未核。":"此岗位已有原企业工作经验。")+
            "当前接口无法安全保留原经验并更新岗位配置，本机资料可单独修改。"));
        var everyone=new CheckBox{Content="全体成员",IsChecked=item.users==null,Margin=new Thickness(4)};
        var choices=new WrapPanel();
        if(data.users!=null){
            form.Children.Add(EnterpriseLabel("可使用的成员",BodySize,true));
            form.Children.Add(everyone);
            foreach(var user in data.users)choices.Children.Add(new CheckBox{
                Content=user.name,Tag=user.id,Margin=new Thickness(4),IsChecked=item.users!=null&&item.users.Contains(user.id)});
            choices.IsEnabled=everyone.IsChecked!=true;
            everyone.Click+=(s,e)=>choices.IsEnabled=everyone.IsChecked!=true;
            form.Children.Add(choices);
        }
        var error=EnterpriseLabel("");
        error.TextWrapping=TextWrapping.Wrap;
        var footer=new StackPanel{Margin=new Thickness(22,8,22,18)};
        footer.Children.Add(error);
        var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,6,0,0)};
        var cancel=Btn("返回管理列表",()=>dialog.DialogResult=false);
        cancel.IsCancel=true;
        buttons.Children.Add(cancel);
        var save=EnterprisePrimary("保存",()=>{});
        Action updateSave=()=>{
            var label=name.Text.Trim();
            save.IsEnabled=!preserveSharedExperience&&label.Length>0&&!String.IsNullOrWhiteSpace(role.Text)&&
                !data.employees.Any(x=>x.id!=item.id&&String.Equals(x.name,label,StringComparison.OrdinalIgnoreCase));
        };
        name.TextChanged+=(s,e)=>updateSave();
        role.TextChanged+=(s,e)=>updateSave();
        updateSave();
        buttons.Children.Add(save);
        footer.Children.Add(buttons);
        form.Margin=new Thickness(22,22,22,0);
        var fields=(ScrollViewer)dialog.Content;
        var page=new DockPanel();
        dialog.Content=page;
        Add(page,footer,Dock.Bottom);
        page.Children.Add(fields);

        bool busy=false,denied=false,reload=false;
        dialog.Closing+=(s,e)=>{if(busy&&current())e.Cancel=true;};
        save.Click+=async (s,e)=>{
            if(preserveSharedExperience)return;
            if(busy||!current()){if(!busy)dialog.DialogResult=false;return;}
            string label=name.Text.Trim();
            if(label.Length==0||data.employees.Any(x=>x.id!=item.id&&String.Equals(x.name,label,StringComparison.OrdinalIgnoreCase))){
                error.Text="请填写不重复的名称。";name.Focus();return;
            }
            if(String.IsNullOrWhiteSpace(role.Text)){error.Text="请填写岗位职责。";role.Focus();return;}
            string[] users=data.users==null?item.users:everyone.IsChecked==true?null:
                choices.Children.OfType<CheckBox>().Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToArray();
            var body=new Dictionary<string,object>{
                {"action","employee_save"},{"revision",data.revision},
                {"employee",new{id=item.id??"",name=label,unit=unit.Text.Trim(),role=role.Text.Trim(),duties=item.duties??"",item.enabled,users}}
            };
            busy=true;buttons.IsEnabled=form.IsEnabled=false;error.Text="正在保存…";
            bool close=false;
            try{
                if(!current()||!dialog.IsVisible)throw new OperationCanceledException();
                await commit(body);
                reload=close=true;
            }catch(UnauthorizedAccessException){denied=close=true;}
            catch(OperationCanceledException){close=true;}
            catch(WebException ex){
                var response=ex.Response as HttpWebResponse;
                if(response!=null&&response.StatusCode==HttpStatusCode.BadRequest){
                    error.Text="请核对姓名、岗位职责和成员权限。";
                }else{
                    error.Text=response!=null&&response.StatusCode==HttpStatusCode.Conflict?
                        "名单已更新，请返回管理列表重新编辑。":"保存结果未确认，请返回管理列表核对。";
                    reload=true;save.IsEnabled=false;
                }
            }
            catch(InvalidOperationException ex){error.Text=ex.Message;}
            catch(Exception){
                error.Text="保存结果未确认，请返回管理列表核对后再操作。";
                reload=true;save.IsEnabled=false;
            }finally{
                busy=false;buttons.IsEnabled=form.IsEnabled=true;
                if(dialog.IsVisible&&(close||!current()))dialog.DialogResult=reload;
            }
        };
        ShowWorkforceDialog(dialog);
        if(denied)throw new UnauthorizedAccessException();
        return reload;
    }

    string SelectWorkforceRecipient(WorkforceEmployee item,WorkforceEmployee[] employees){
        var recipients=employees.Where(x=>x.enabled&&x.id!=item.id);
        var form=new StackPanel{Margin=new Thickness(22)};
        var dialog=WorkforceDialog("删除数字员工",form);
        form.Children.Add(EnterpriseLabel(item.name,BodySize,true));
        form.Children.Add(EnterpriseLabel("移交资料给"));
        string selected=null;
        foreach(var other in recipients){
            var button=Btn(other.name+" · 移交并删除",()=>{
                if(!ConfirmEnterpriseAction("删除数字员工","将资料移交给 "+other.name+"，并删除 "+item.name+"？","确认删除",dialog))return;
                selected=other.id;dialog.DialogResult=true;
            });
            form.Children.Add(button);
        }
        var cancel=Btn("取消",()=>dialog.DialogResult=false);cancel.IsCancel=true;
        form.Children.Add(cancel);
        ShowWorkforceDialog(dialog);
        return selected;
    }

    void ShowWorkforceDialog(Window dialog){
        var page=enterprisePageSurface;
        RoutedEventHandler leave=(s,e)=>{if(dialog.IsVisible)dialog.Close();};
        page.Unloaded+=leave;
        try{dialog.ShowDialog();}
        finally{page.Unloaded-=leave;}
    }
}
