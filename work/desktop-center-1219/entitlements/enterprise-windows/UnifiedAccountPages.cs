using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
    sealed partial class CenterSession {
        public void ChangePassword(string current,string next){
            if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
            var result=Call<Dictionary<string,bool>>("change_password",
                new{current_password=current,new_password=next});
            bool changed;
            if(result==null||!result.TryGetValue("changed",out changed)||!changed)throw new InvalidDataException();
        }
    }

    const string UrgentPrefix="【紧急求助】";
    void ShowAccountHelp(){
        if(session==null||closeAccountDialog!=null)return;
        var owner=session;
        var member=account;
        int revision=enterprise.SessionRevision;
        var shade=new Border{Name="UrgentAccount",Background=Ink("#30000000")};
        Func<bool> current=()=>session==owner&&layers.Children.Contains(shade)&&
            (member==null?account==null:SameMember(member,account)&&enterprise.SessionRevision==revision&&HasUnifiedMember(member));
        var form=new StackPanel();
        var layout=new DockPanel();
        var frame=new Border{Child=layout,
            Background=Ink("#ffffff"),BorderBrush=Ink("#cadef6"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(14),Padding=new Thickness(20),VerticalAlignment=VerticalAlignment.Center};
        shade.Child=frame;
        shade.SizeChanged+=(s,e)=>{
            frame.Width=Math.Min(440,shade.ActualWidth*.92);frame.MaxHeight=shade.ActualHeight*.9;
        };
        var head=new DockPanel();
        var close=Btn("×",DismissAccountDialog);
        close.Name="UrgentClose";close.ToolTip=Translate("关闭");
        System.Windows.Automation.AutomationProperties.SetName(close,Translate("关闭"));
        Add(head,close,Dock.Right);head.Children.Add(Text(EnterpriseAccountText("紧急求助"),20,true));
        Add(layout,head,Dock.Top);
        Add(layout,Text((member==null?EnterpriseAccountText("通用版")+" · "+owner.Label:EnterpriseAccountText("企业版")+" · "+UnifiedOwner(member.org)),14),Dock.Top);
        layout.Children.Add(new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        Func<string,string,Task<string>> send=async (text,request)=>{
            if(!current())throw new OperationCanceledException();
            var data=new{action="feedback_submit",message=UrgentPrefix+text,request_id="urgent-"+request};
            try{
                var id=member==null?(await Task.Run(()=>owner.Feedback(data))).id:(await enterprise.Send(data)).id;
                if(!current())throw new OperationCanceledException();
                return id;
            }catch(CenterSession.Expired){if(current())ForgetAccount();throw;}
            catch(UnauthorizedAccessException){if(current())DismissAccountDialog();throw;}
        };
        AddUrgentHelp(form,true,null,send);
        var list=new StackPanel();
        var read=Btn(EnterpriseAccountText("查看求助记录"),()=>{});
        read.HorizontalAlignment=HorizontalAlignment.Left;
        var more=Btn(EnterpriseAccountText("加载更早记录"),()=>{});
        more.HorizontalAlignment=HorizontalAlignment.Left;more.Visibility=Visibility.Collapsed;
        string cursor="";
        Func<bool,Task> load=async append=>{
            if(!current()||!read.IsEnabled)return;
            read.IsEnabled=more.IsEnabled=false;
            if(!append){list.Children.Clear();more.Visibility=Visibility.Collapsed;cursor="";}
            try{
                var query=new{action="feedback_list",urgent=true,before_id=cursor};
                FeedbackEntry[] entries;
                bool hasMore;
                if(member==null){
                    var result=await Task.Run(()=>owner.Feedback(query));
                    entries=result.items;hasMore=result.more;
                }else{
                    var result=await enterprise.Send(query);
                    entries=result.items.Select(x=>new FeedbackEntry{
                        id=x.id,message=x.message,status=x.status,reply=x.reply}).ToArray();
                    hasMore=result.more;
                }
                if(!current())return;
                int first=list.Children.Count;
                if(entries.Length>0)cursor=entries.Last().id;
                more.Visibility=hasMore&&entries.Length>0?Visibility.Visible:Visibility.Collapsed;
                foreach(var entry in entries){
                    if(entry.message==null||!entry.message.StartsWith(UrgentPrefix,StringComparison.Ordinal)||
                        String.IsNullOrWhiteSpace(entry.id))continue;
                    string label=entry.status=="resolved"?"已解决":entry.status=="working"?"处理中":"待处理";
                    var parts=entry.message.Substring(UrgentPrefix.Length).Split(new[]{'\n'},2);
                    Card(SettingText(label)+" · "+parts[0],
                        (parts.Length==2?parts[1]+"\n":"")+String.Format(CashierText("回执 {0}"),entry.id)+
                        (String.IsNullOrWhiteSpace(entry.reply)?"":"\n"+SettingText("客服回复")+"　"+entry.reply),list);
                }
                if(list.Children.Count==0)list.Children.Add(Text(EnterpriseAccountText("暂无紧急求助记录。"),14));
                if(first<list.Children.Count)((FrameworkElement)list.Children[first]).BringIntoView();
            }catch(CenterSession.Expired){if(current())ForgetAccount();}
            catch(UnauthorizedAccessException){if(current())DismissAccountDialog();}
            catch{if(current())list.Children.Add(Text(EnterpriseAccountText("暂时无法读取求助记录，请稍后重试。"),14));}
            finally{read.IsEnabled=more.IsEnabled=true;}
        };
        read.Click+=async(s,e)=>await load(false);
        more.Click+=async(s,e)=>await load(true);
        form.Children.Add(read);form.Children.Add(list);form.Children.Add(more);
        var previous=layers.Children[0];
        closeAccountDialog=()=>{
            layers.Children.Remove(shade);previous.IsEnabled=true;closeAccountDialog=null;
            if(session==owner&&accountButton.IsVisible)accountButton.Focus();
        };
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(shade,System.Windows.Input.KeyboardNavigationMode.Cycle);
        shade.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;DismissAccountDialog();}};
        previous.IsEnabled=false;layers.Children.Add(shade);close.Focus();
    }
    void ShowUnifiedLoginHelp(Panel host,Action back){
        enterpriseLanguageIndex=Math.Max(0,languages.SelectedIndex);
        var form=new StackPanel();
        var card=LoginCard(form);
        var heading=Text(EnterpriseAccountText("紧急求助"),26,true);heading.Margin=new Thickness(9,6,4,4);
        form.Children.Add(heading);
        form.Children.Add(Text(EnterpriseAccountText("登录受阻或客户端不可用时，可在这里留言。"),14));
        AddUrgentHelp(form,true,()=>{
            host.Children.Remove(card);scroll.ScrollToTop();back();
        });
        host.Children.Add(card);scroll.ScrollToTop();
    }

    async Task ChangeUnifiedPassword(CenterSession owner,Border layer,List<PasswordBox> fields){
        string current=fields[0].Password,next=fields[1].Password;
        if(current.Length==0||next.Length<8||next.Length>128||next!=fields[2].Password){
            MessageBox.Show(this,"请输入当前密码。新密码须为 8 至 128 个字符，且两次输入一致。");
            return;
        }
        layer.IsEnabled=false;
        foreach(var field in fields)field.Clear();
        string message;
        try{
            await Task.Run(()=>owner.ChangePassword(current,next));
            if(session!=owner)return;
            ForgetSavedCenterPassword(owner.Id);
            ForgetAccount();
            MessageBox.Show(this,"密码已修改，请使用新密码重新登录。");
            return;
        }catch(CenterSession.CredentialsRejected){message="当前密码不正确，请重新输入。";}
        catch(CenterSession.Expired){
            if(session==owner)ForgetAccount();
            return;
        }catch(Exception){message="未能确认修改结果，请先核对登录状态。";}
        finally{current=next=null;layer.IsEnabled=true;}
        if(session==owner&&layer.IsLoaded){MessageBox.Show(this,message);fields[0].Focus();}
    }

    bool TryShowUnifiedAccountPage(string page){
        if(page!=labels["wallet"]&&page!=labels["benefits"]&&page!=labels["eco"]&&page!=labels["settings"])return false;
        OpenUnifiedAccountPage(page);
        return true;
    }

    Action<string> refreshEnterpriseProjectSettings;
    FrameworkElement EnterpriseProjectSettings(EnterpriseClient.Item member,Func<bool> current){
        // Enterprise projects are the same grants used by the Projects page. Never attach
        // this view to the personal workspace's connections panel or its backup directory.
        var org=member.org;
        var revision=member.grantRevision;
        var box=new StackPanel{Name="EnterpriseProjectSettings"};
        var status=EnterpriseLabel("");
        var actions=new WrapPanel();
        box.Children.Add(status);box.Children.Add(actions);
        Func<bool> allowed=()=>current()&&account.role=="admin"&&HasUnifiedMember(member)&&UnifiedGrant(org,revision);
        var retry=Btn(EnterpriseAccountText("刷新项目"),()=>{
            if(!allowed()||!box.IsLoaded)return;
            actions.Children.Clear();
            status.Text=EnterpriseAccountText("正在读取项目…");
            RefreshUnifiedCompanyRooms(org);
        });
        Action<string> render=changedOrg=>{
            if(changedOrg!=null&&changedOrg!=org)return;
            actions.Children.Clear();
            if(!allowed()){
                status.Text=EnterpriseAccountText("当前企业或项目授权已变更。");
                return;
            }
            EnterpriseClient.Item[] projects;
            if(unifiedRoomErrors.Contains(org)||unifiedProjectDenied.Contains(org)){
                status.Text=EnterpriseAccountText("项目读取失败，请重试");
            }else if(!unifiedProjects.TryGetValue(org,out projects)){
                status.Text=EnterpriseAccountText("正在读取项目…");
            }else{
                status.Text=projects.Length==0?EnterpriseAccountText("当前没有项目"):WalletCopy("项目");
                foreach(var project in projects){
                    var id=project.id;
                    actions.Children.Add(Btn(project.title,()=>{
                        EnterpriseClient.Item[] latest;
                        if(allowed()&&box.IsLoaded&&!unifiedRoomErrors.Contains(org)&&!unifiedProjectDenied.Contains(org)&&
                           unifiedProjects.TryGetValue(org,out latest)&&latest.Any(x=>x.id==id))
                            OpenUnifiedProjectPage(id,org);
                    }));
                }
            }
            actions.Children.Add(retry);
        };
        box.Loaded+=(s,e)=>{
            refreshEnterpriseProjectSettings=render;
            render(org);
            if(allowed()&&!unifiedProjects.ContainsKey(org)&&!unifiedRoomErrors.Contains(org)&&
               !unifiedProjectDenied.Contains(org))RefreshUnifiedCompanyRooms(org);
        };
        box.Unloaded+=(s,e)=>{if(refreshEnterpriseProjectSettings==render)refreshEnterpriseProjectSettings=null;};
        return box;
    }

    async void OpenUnifiedAccountPage(string page){
        var owner=account;
        var center=session;
        int revision=enterprise.SessionRevision;
        int view=marketGeneration;
        Func<bool> current=()=>session==center&&currentView==page&&marketGeneration==view&&
            enterprise.SessionRevision==revision&&SameMember(account,owner);
        var loading=OpenAccountPage(page,false);
        if(owner==null||center==null||String.IsNullOrEmpty(owner.grantRevision)){
            loading.Children.Add(EnterpriseLabel("当前企业授权已变更，请重新选择身份。"));
            return;
        }
        loading.Children.Add(EnterpriseLabel("正在读取…"));
        bool denied=false;
        try{
            if(page==labels["wallet"]){
                var today=BeijingToday();
                await EnterpriseBills(today,today);
                return;
            }
            var profile=await enterprise.Send(new{action="me"});
            if(!current()||enterprisePageSurface!=loading)return;
            if(!SameMember(profile,owner))throw new UnauthorizedAccessException();
            if(page==labels["settings"]){
                var settings=new UnifiedEnterpriseSettingsContent(owner.org,owner.id,revision);
                settings.AccountAction=title=>{
                    if(current())AccountDialog(title);
                    return Task.CompletedTask;
                };
                settings.Backup=()=>EnterpriseProjectSettings(owner,current);
                if(!ShowUnifiedEnterpriseSettings(settings))throw new UnauthorizedAccessException();
            }else if(page==labels["eco"]){
                var source=new EnterpriseReferralContent(owner.org,owner.id,revision);
                source.Invite=()=>UnifiedReferralPage(owner,current,false);
                source.Details=()=>UnifiedReferralPage(owner,current,true);
                var draft=enterpriseFeedbackDrafts.GetValue(enterprise.UnifiedMember??owner,key=>new RewardDraft());
                source.RewardStatus=()=>draft.Status??"打开反馈查看处理进度。";
                source.OpenFeedback=progress=>OpenUnifiedEnterpriseFeedback(draft,progress,current);
                if(!ShowUnifiedEnterpriseReferral(source))throw new UnauthorizedAccessException();
            }else{
                await UnifiedBenefits(loading,profile,current);
            }
        }catch(OperationCanceledException){}
        catch(UnauthorizedAccessException){denied=true;}
        catch(Exception){
            if(!current())return;
            var body=OpenAccountPage(page,false);
            body.Children.Add(EnterpriseLabel("未能读取当前企业资料，请检查连接。"));
            body.Children.Add(Btn("重新读取",()=>{if(current())ShowView(page);}));
        }
        if(denied&&current()){
            await UnifiedAccessDenied();
            if(!current())return;
            var body=OpenAccountPage(page,false);
            body.Children.Add(EnterpriseLabel("当前企业未授权此操作。"));
            body.Children.Add(Btn("返回聊天",OpenUnifiedConversations));
        }
    }

    static bool SameStage(EnterpriseClient.Item reviewed,EnterpriseClient.Item order){
        return reviewed!=null&&reviewed.reference==order.reference&&reviewed.org==order.org&&
            reviewed.subject==order.subject&&reviewed.projectId==order.projectId&&reviewed.quoteVersion==order.quoteVersion&&
            reviewed.content==order.content&&reviewed.summary==order.summary&&reviewed.price==order.price&&
            reviewed.couponDeduction==order.couponDeduction&&reviewed.netFee==order.netFee&&reviewed.expires==order.expires;
    }

    readonly Dictionary<StackPanel,EnterpriseClient.Item> visibleStages=new Dictionary<StackPanel,EnterpriseClient.Item>();
    DateTime stageStart,stageEnd,nextStageCheck;
    bool stageUserRange,checkingStages;
    void WatchStage(StackPanel panel,EnterpriseClient.Item order,DateTime start,DateTime end,bool userRange){
        stageStart=start;stageEnd=end;stageUserRange=userRange;
        nextStageCheck=DateTime.UtcNow.AddSeconds(2);
        panel.Loaded+=(s,a)=>{if(panel.Tag==order)visibleStages[panel]=order;};
        panel.Tag=order;
        panel.Unloaded+=(s,a)=>visibleStages.Remove(panel);
        if(panel.IsLoaded)visibleStages[panel]=order;
    }

    async void CheckVisibleStages(){
        if(checkingStages||submitting||DateTime.UtcNow<nextStageCheck||visibleStages.Count==0||account==null||!account.canReadBills)return;
        checkingStages=true;
        var owner=account;
        int revision=enterprise.SessionRevision;
        var panels=visibleStages.ToArray();
        var start=stageStart;var end=stageEnd;bool userRange=stageUserRange;
        try{
            EnterpriseClient.Item snapshot=null;
            try{snapshot=await enterprise.Send(new{action="bills",from=Day(start),to=Day(end)});}
            catch(Exception){ /* Missing snapshot cannot establish continuing access. */ }
            if(revision!=enterprise.SessionRevision||!SameMember(owner,account))return;
            foreach(var pair in panels){
                var panel=pair.Key;var order=pair.Value;
                if(!panel.IsLoaded||!visibleStages.ContainsKey(panel))continue;
                var rows=snapshot==null?null:snapshot.pendingOrders;
                var matches=(rows??new EnterpriseClient.Item[0]).Where(x=>x!=null&&x.reference==order.reference).ToArray();
                if(matches.Length==1&&QuotedCustomOrder(matches[0])&&SameStage(order,matches[0])&&
                    !(order.expires<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()))continue;
                panel.Tag=null;
                visibleStages.Remove(panel);
                panel.Children.Clear();
                panel.Children.Add(StageLabel(snapshot==null?"暂时无法核对本期报价，请刷新账单。":"本期订单状态已变更，请核对原单。"));
                AddStageRecovery(panel,owner,start,end,revision,userRange,order);
            }
        }
        finally{checkingStages=false;}
    }

    void AddStageRecovery(StackPanel body,EnterpriseClient.Item owner,DateTime start,DateTime end,
            int revision,bool userRange,EnterpriseClient.Item reviewed){
        if(body.Children.OfType<WrapPanel>().Any(p=>p.Name=="StageRecovery"))return;
        var actions=new WrapPanel{Name="StageRecovery"};
        actions.Children.Add(CommandButton("刷新账单",async()=>{
            if(!body.IsLoaded||revision!=enterprise.SessionRevision||!SameMember(owner,account))return;
            await RenderEnterpriseBills(start,end,reviewed==null?null:reviewed.reference,
                null,null,userRange,false,null,reviewed);
        }));
        actions.Children.Add(CommandButton("返回应用",EnterpriseMyApplications));
        StageActions(actions);
        body.Children.Add(actions);
    }

    void DrawUnifiedStage(StackPanel body,EnterpriseClient.Item owner,EnterpriseClient.Item order,
            DateTime start,DateTime end,int revision,EnterpriseClient.Item reviewed,bool userRange){
        if(!QuotedCustomOrder(order)||String.IsNullOrWhiteSpace(order.summary)||String.IsNullOrWhiteSpace(order.content)||
           order.expires<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()){
            body.Children.Add(StageLabel("本期报价不可用，请刷新账单核对。"));
            AddStageRecovery(body,owner,start,end,revision,userRange,reviewed);
            return;
        }
        var stage=new StackPanel();
        body.Children.Add(stage);
        body=stage;
        WatchStage(body,order,start,end,userRange);
        bool confirmed=SameStage(reviewed,order);
        var line=EnterpriseLabel("",BodySize,true);
        line.TextWrapping=TextWrapping.Wrap;
        StageLocale(()=>WalletValue(line,order.subject+" · "+order.summary+" · "+EnterpriseAccountText("本期应付")+" ",
            Yuan(order.netFee)+EnterprisePriceReference(order.netFee)));
        body.Children.Add(line);
        var number=EnterpriseLabel("");
        StageLocale(()=>WalletValue(number,"",WalletDisplayNumber(order)));
        body.Children.Add(number);
        if(reviewed!=null){
            line.Loaded+=(sender,args)=>line.BringIntoView();
            if(!confirmed)body.Children.Add(StageLabel("本期报价已变更，请重新查看报价和交付范围。"));
            else body.Children.Add(StageLabel("本期报价已核对，暂未取得该阶段的付款渠道。"));
        }
        var actions=new WrapPanel();
        actions.Children.Add(Btn("查看报价和交付范围",()=>{
            if(body.IsLoaded&&revision==enterprise.SessionRevision&&SameMember(owner,account))
                CustomOrderPage(order,start,end,revision,userRange);
        }));
        actions.Children.Add(CommandButton("返回应用",EnterpriseMyApplications));
        StageActions(actions);
        body.Children.Add(actions);
    }

    void StageActions(WrapPanel actions){
        foreach(Button button in actions.Children){
            string key=(string)button.Content;
            StageLocale(()=>button.Content=EnterpriseAccountText(key));
        }
    }

    async Task UnifiedBenefits(StackPanel body,EnterpriseClient.Item profile,Func<bool> current){
        body.Children.Clear();
        var company=UnifiedOwner(profile.org);
        if(String.IsNullOrEmpty(company))company=profile.company;
        var card=Card("我的权益","企业版 · "+company,body);
        BenefitCardStyle(card);
        var content=(StackPanel)card.Child;
        Button refresh=null;
        refresh=Btn(WalletText("刷新权益"),()=>{
            if(!refresh.IsEnabled||!current()||!body.IsLoaded)return;
            refresh.IsEnabled=false;
            ShowView(labels["benefits"]);
        });
        BenefitRefreshStyle(refresh);
        content.Children.Add(refresh);
        if(!profile.canReadBills){
            body.Children.Add(EnterpriseLabel(WalletText("管理员尚未开放账单查看权限。")));
            return;
        }
        var day=Day(BeijingToday());
        refresh.IsEnabled=false;
        EnterpriseClient.Item bills;
        try{bills=await enterprise.Send(new{action="bills",from=day,to=day});}
        finally{if(current()&&enterprisePageSurface==body)refresh.IsEnabled=true;}
        if(!current()||enterprisePageSurface!=body)return;
        var service=bills.wallet==null?null:bills.wallet.serviceBalance;
        if(service>=0)
            ((TextBlock)content.Children[1]).Text+="　服务包余额 "+Yuan(service.Value);
        var plan=bills.planAvailable==false?null:bills.enterprisePlan;
        bool voucherKnown=plan!=null&&plan.voucherAvailable!=false&&plan.issued.HasValue;
        var coupon=voucherKnown&&plan.issued==true&&plan.remaining>=0
            ?AppendUnifiedEnterpriseCoupon(body,company,plan.remaining.Value/100m):null;
        bool hasCoupon=coupon!=null;
        if(!hasCoupon){
            string state=SettingText(!voucherKnown?"暂未取得企业券记录。":plan.issued==false?"尚未发放。":"暂未取得可用余额。");
            coupon=Card(company+" · 企业抵扣券",state,body);
            BenefitCardStyle(coupon);
        }
        var details=(StackPanel)coupon.Child;
        if(hasCoupon&&bills.couponMovements!=null)
            details.Children.Add(WalletDetailButton("查看明细",()=>{
                if(current()&&body.IsLoaded)ShowAssetLedger("企业抵扣券",bills.couponMovements);
            }));
        details.Children.Add(Btn("钱包与账单",()=>{if(current()&&body.IsLoaded)ShowView(labels["wallet"]);}));
    }

    readonly System.Runtime.CompilerServices.ConditionalWeakTable<EnterpriseClient.Item,RewardDraft> enterpriseFeedbackDrafts=
        new System.Runtime.CompilerServices.ConditionalWeakTable<EnterpriseClient.Item,RewardDraft>();

    void OpenUnifiedEnterpriseFeedback(RewardDraft draft,TextBlock status,Func<bool> active){
        if(!active()||!status.IsLoaded||closeAccountDialog!=null)return;
        var origin=System.Windows.Input.Keyboard.FocusedElement;
        Grid dialog=null;
        TextBox input=null;
        RoutedEventHandler departing=null;
        Func<bool> current=()=>active()&&dialog!=null&&layers.Children.Contains(dialog)&&status.IsLoaded;
        Action close=()=>{
            if(dialog==null||!layers.Children.Contains(dialog))return;
            status.Unloaded-=departing;
            if(active()){
                draft.Text=input.Text;
                status.Text=draft.Status??status.Text;
            }
            input.Clear();
            layers.Children.Remove(dialog);
            layers.Children[0].IsEnabled=true;
            closeAccountDialog=null;
            if(active()&&origin!=null)System.Windows.Input.Keyboard.Focus(origin);
        };
        Func<Task<string>> refresh=async()=>{
            if(!current())return null;
            try{
                var reply=await enterprise.Send(new{action="feedback_list"});
                if(!current()||reply.items==null)return null;
                var lines=reply.items.Select(item=>item.message+" · "+
                    SettingText(item.status=="resolved"?"已解决":item.status=="working"?"处理中":"待处理")+
                    (String.IsNullOrEmpty(item.reply)?"":"\n"+SettingText("客服回复")+"　"+item.reply));
                return draft.Status=reply.items.Length==0?"暂无记录":String.Join("\n",lines);
            }catch(UnauthorizedAccessException){if(!current())return null;}
            close();
            await UnifiedAccessDenied();
            return null;
        };
        Func<string,Task<string>> submit=async text=>{
            if(!current()||draft.Sending||String.IsNullOrWhiteSpace(text)||text.Length>4000)return null;
            if(draft.PendingText!=text){draft.PendingText=text;draft.RequestId=Guid.NewGuid().ToString("N");}
            draft.Sending=true;
            try{
                var result=await enterprise.Send(new{action="feedback_submit",message=text,request_id=draft.RequestId});
                if(!current()||String.IsNullOrWhiteSpace(result.id))return null;
                draft.PendingText=draft.RequestId=null;draft.Text="";
                return draft.Status=SettingText("已提交，可在这里查看进度。");
            }catch(UnauthorizedAccessException){if(!current())return null;}
            finally{draft.Sending=false;}
            close();
            await UnifiedAccessDenied();
            return null;
        };
        dialog=RewardFeedbackView.Create(close,submit,refresh,draft.Status,false);
        input=(TextBox)dialog.FindName("RewardDescription");input.Text=draft.Text;
        closeAccountDialog=close;layers.Children[0].IsEnabled=false;layers.Children.Add(dialog);
        departing=(s,e)=>close();
        status.Unloaded+=departing;
    }
}
