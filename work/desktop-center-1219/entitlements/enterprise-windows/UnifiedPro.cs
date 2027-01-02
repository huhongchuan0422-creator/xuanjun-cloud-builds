using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Workspace {
    sealed class ProModel {
        public string id,title,provider,version,inputPrice,outputPrice,serviceFee;
    }
    sealed class ProGrant {
        public string id,kind;
        public long? remaining,expires,nextReset;
        public bool unlimited;
        public long pending;
        public string Label {
            get {
                switch(kind){
                    case "once":return "一次性赠送";
                    case "monthly":return "每月赠送";
                    case "super":return "超级 VIP";
                    case "purchased":return "已购额度";
                    default:throw new InvalidDataException();
                }
            }
        }
    }
    sealed class ProOffer {
        public string id,title,version,currency;
        public long tokens,dueFen;
    }
    sealed class ProCheckedRequest {
        public string request_id,grant,provider,model,version,state;
        public long? inputTokens,outputTokens;
    }
    sealed class ProState {
        public ProCheckedRequest checkedRequest;
        public string user_id;
        public int pendingRequests;
        public ProGrant[] grants;
        public ProModel[] models;
        public ProOffer[] offers;
    }
    static string TurnTokenDetail(long input,long output){
        return "输入 "+input+" · 输出 "+output+" · 合计 "+(input+output)+" Token";
    }
    sealed class ProChoice {
        public ProModel Model;
        public ProGrant Grant;
        public bool ModelWithdrawn;
    }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<ChatThread,ProChoice> savedProChoices=
        new System.Runtime.CompilerServices.ConditionalWeakTable<ChatThread,ProChoice>();
    string ProChoiceHint(ProChoice choice){
        if(choice.ModelWithdrawn)
            return "所选模型 "+choice.Model.title+" 已不在当前授权目录中。请选择可用模型，草稿已保留。";
        return EnterpriseAccountText("超能力 Pro")+" · "+choice.Model.provider+" · "+choice.Model.title+" · "+
            EnterpriseAccountText(choice.Grant.Label)+" · 平台直连暂不可用。草稿已保留。";
    }
    sealed class ProRequestSnapshot {
        public readonly string Id=Guid.NewGuid().ToString("N");
        public ProChoice Choice;
        public string settledHint;
    }
    sealed partial class CenterSession {
        public NavigationReceipt LastProOrder;
        sealed class ProPreparation {
            public readonly string RequestId=Guid.NewGuid().ToString("N");
            public string Reference;
        }
        readonly Dictionary<Tuple<string,string,string>,ProPreparation> proPreparations=
            new Dictionary<Tuple<string,string,string>,ProPreparation>();
        public ProState ReadPro(string request=null){
            var owner=Id;
            if(String.IsNullOrEmpty(owner))throw new Expired();
            object query=request==null?(object)new{op="state"}:new{op="state",request_id=request};
            var data=Call<ProState>("personal_pro",query);
            if(owner!=Id)throw new Expired();
            if(data==null||data.user_id!=owner||data.models==null||data.grants==null||data.offers==null)
                throw new InvalidDataException();
            return data;
        }
        public NavigationReceipt ProOrder(ProOffer offer,NavigationReceipt prior,bool pay){
            var owner=Id;
            if(String.IsNullOrEmpty(owner))throw new Expired();
            if(pay&&(prior==null||prior.state!="QUOTED"||prior.user_id!=owner||!(prior.storedFen>=offer.dueFen)))
                throw new InvalidDataException();
            var key=Tuple.Create(owner,offer.id,offer.version);
            ProPreparation preparation=null;
            if(prior==null)lock(proPreparations){
                if(!proPreparations.TryGetValue(key,out preparation)){
                    preparation=new ProPreparation();
                    proPreparations.Add(key,preparation);
                }
            }
            object request=prior==null?(object)new{op="pro_prepare",offer=offer.id,offer.version,request_id=preparation.RequestId}:
                pay?(object)new{op="pro_pay",prior.reference,prior.version,expectedFen=offer.dueFen}:
                new{op="pro_read",prior.reference,prior.version};
            var result=Call<NavigationReceipt>("wallet_order",request);
            if(Id!=owner)throw new Expired();
            if(result==null||result.user_id!=owner||result.offer!=offer.id||result.version!=offer.version||
               !ValidWalletKey(result.reference)||result.title!=offer.title||result.currency!="CNY"||
               result.tokens!=offer.tokens||result.dueFen!=offer.dueFen||result.storedFen<0||
               (result.state!="QUOTED"&&result.state!="PAID"&&result.state!="REFUNDED")||
               (prior!=null&&(result.reference!=prior.reference||prior.state=="PAID"&&result.state=="QUOTED"||
                             prior.state=="REFUNDED"&&result.state!="REFUNDED"))||
               (pay&&result.state!="PAID"))throw new InvalidDataException();
            lock(proPreparations){
                ProPreparation active;
                if(proPreparations.TryGetValue(key,out active)){
                    if(active==preparation)active.Reference=result.reference;
                    if(result.state!="QUOTED"&&active.Reference==result.reference)proPreparations.Remove(key);
                }
            }
            return result;
        }
    }

    string ProQuantity(long count){
        if(!words[0].StartsWith("zh"))return count.ToString("N0",CultureInfo.InvariantCulture)+" Token";
        long scale=count>=1000000000000L?1000000000000L:count>=100000000?100000000:count>=10000?10000:1;
        if(scale==1)return count.ToString(CultureInfo.InvariantCulture)+" Token";
        var suffix=scale==10000?"万":scale==100000000?"亿":"万亿";
        return (Math.Floor(count*100m/scale)/100m).ToString("0.##",CultureInfo.InvariantCulture)+suffix+" Token";
    }
    bool PersonalComputeAvailable(){
        if(session==null||!UnifiedChatAllowed(chatThread))return false;
        if(unifiedChatIdentity!=""||IsUnifiedEnterprise(chatThread)){
            chatHint.Text="当前为企业工作区。个人算力和额度仅在本人通用对话中使用。";
            return false;
        }
        return true;
    }
    void ShowPro(){ShowProModelPicker(null,null);}
    void ShowDirectModels(){
        var selected=chatThread==null||chatThread.Unified==null?null:chatThread.Unified.CustomerModel;
        ShowProModelPicker(null,null,true,selected!=null&&selected.Endpoint==FreeChat);
    }
    void ShowFreeModels(){ShowProModelPicker(null,null,true,true);}

    sealed class ClawDirectory {
        public ClawEntry[] data;
    }
    sealed class ClawEntry {
        public string id;
    }
    static bool ClawCatalogAvailable(CustomerModelSettings profile){
        if(profile==null||String.IsNullOrWhiteSpace(profile.Key)||profile.Key.Any(Char.IsControl))return false;
        if(profile.Endpoint==FreeChat)return profile.Protocol==CustomerChatCompletions;
        var uri=CustomerModelEndpoint(profile.Endpoint);
        return uri.IsDefaultPort&&uri.Host.Equals("claw.xuanjunai.xin",StringComparison.OrdinalIgnoreCase)&&
            ((profile.Protocol==CustomerChatCompletions&&uri.PathAndQuery=="/v1/chat/completions")||
             (profile.Protocol==CustomerResponses&&uri.PathAndQuery=="/v1/responses"));
    }
    static async Task<string[]> ClawAccountModels(CustomerModelSettings profile,CancellationToken token){
        if(!ClawCatalogAvailable(profile))throw new InvalidDataException();
        var request=(HttpWebRequest)WebRequest.Create(profile.Endpoint==FreeChat?FreeApi+"models":"https://claw.xuanjunai.xin/v1/models");
        request.AllowAutoRedirect=false;
        request.UseDefaultCredentials=false;
        request.Proxy=null;
        request.KeepAlive=false;
        request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        request.Accept="application/json";
        request.Headers["Authorization"]="Bearer "+profile.Key;
        using(token.Register(request.Abort)){
            token.ThrowIfCancellationRequested();
            using(var reply=(HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false)){
                if(reply.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
                using(var reader=new StreamReader(reply.GetResponseStream())){
                    var raw=await reader.ReadToEndAsync().ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    var result=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<ClawDirectory>(raw);
                    if(result==null||result.data==null)throw new InvalidDataException();
                    return result.data.Where(x=>x!=null&&!String.IsNullOrWhiteSpace(x.id)&&!x.id.Any(Char.IsControl))
                        .Select(x=>x.id).Distinct(StringComparer.Ordinal).ToArray();
                }
            }
        }
    }

    void ShowProModelPicker(string openingPrompt,string openingCaption,bool directOnly=false,bool free=false){
        if(thinking||closeAccountDialog!=null||!PersonalComputeAvailable())return;
        if(chatThread.GroupChat||chatThread.SharedRoom!=null||!chatThread.Scope.Equals(generalChat)){
            chatHint.Text="请在通用版个人对话中选择 Pro。当前会话保留原权限和草稿。";
            return;
        }
        Func<string,string> tr=EnterpriseAccountText;
        var owner=session;
        var thread=chatThread;
        if(!CustomerChatActive(owner,thread)||currentView!=labels["assistant"])return;
        var ownerId=owner.Id;
        var shade=new Border{Background=Ink("#40000000")};
        var box=new DockPanel();
        var frame=new Border{Child=box,Background=Brushes.White,CornerRadius=new CornerRadius(14),
            MaxWidth=510,MaxHeight=Math.Min(640,ActualHeight-42),Margin=new Thickness(20),
            VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(20,14,20,16)};
        shade.Child=frame;
        var header=new DockPanel();
        var close=Btn("×",DismissAccountDialog);close.Name="ProClose";close.ToolTip="关闭";
        bool choosingDirect=directOnly||openingPrompt!=null;
        Add(header,close,Dock.Right);header.Children.Add(Text(tr(free?"免费算力":choosingDirect?"选模型":"超能力 Pro"),22,true));
        Add(box,header,Dock.Top);
        var actions=new WrapPanel{Margin=new Thickness(0,9,0,0),HorizontalAlignment=HorizontalAlignment.Right};
        Add(box,actions,Dock.Bottom);
        var content=new StackPanel();
        var scrollArea=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        box.Children.Add(scrollArea);
        var catalogStop=new CancellationTokenSource();
        Func<bool> current=()=>owner.Id==ownerId&&chatThread==thread&&CustomerChatActive(owner,thread)&&
            currentView==labels["assistant"]&&layers.Children.Contains(shade);
        closeAccountDialog=()=>{
            catalogStop.Cancel();catalogStop.Dispose();
            layers.Children.Remove(shade);layers.Children[0].IsEnabled=true;closeAccountDialog=null;
            if(session==owner&&thread==chatThread&&draft.IsVisible)draft.Focus();
        };
        KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
        shade.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;DismissAccountDialog();}};
        layers.Children[0].IsEnabled=false;layers.Children.Add(shade);close.Focus();
        Action reset=()=>{
            content.Children.Clear();actions.Children.Clear();
            content.IsEnabled=actions.IsEnabled=true;scrollArea.ScrollToTop();
        };
        Action<string,string,Action,bool> action=(title,name,click,primary)=>{
            var button=primary?Primary(title,click):Btn(title,click);
            button.Name=name;actions.Children.Add(button);
        };
        Action back=null,load=null,offers=null;
        Action lastOrder=null;
        ProState state=null;
        string checkedHint=null;
        StackPanel personal=null;
        Action savedConnections=()=>{
            if(personal!=null){content.Children.Add(personal);return;}
            var list=personal=new StackPanel();
            content.Children.Add(list);
            bool listed=false,unreadable=false;
            foreach(var protocol in free?new string[]{null}:new[]{(string)null,CustomerMessages,CustomerGenerateContent}){
                CustomerModelSettings profile;
                try{profile=ReadCustomerProfile(ownerId,protocol,free);}
                catch{unreadable=true;continue;}
                if(profile==null||free!=(profile.Endpoint==FreeChat))continue;
                var binding=CustomerDraftBinding(profile);
                var destination=CustomerModelEndpoint(profile.Endpoint).Authority;
                if(!listed){
                    list.Children.Add(Text("本人可用模型",16,true));
                    listed=true;
                }
                Func<string,Button> modelButton=modelName=>{
                var option=Btn(modelName,async()=>{
                    if(!current()||thread.Unified.Busy)return;
                    var startQuestion=openingPrompt!=null;
                    var bringDraft=!startQuestion&&thread.Unified.Pro==null&&thread.Unified.CustomerModel==null&&
                        !thread.Unified.LocalComputeExplicit&&thread.Unified.CustomerConnections==null&&draft.Text.Length!=0;
                    var original=bringDraft?draft.Text:null;
                    string explanation=startQuestion?
                        "\n确认后由该模型发起「"+openingCaption+"」需求对话，按本人已保存的接口计费。原草稿和未发送附件不会随首问发送。":
                        "\n本次选择由本人连接的服务计费，不扣平台 Pro 额度。"+
                        (bringDraft?"将当前文字带入新对话，附件需重新选择。再次点击发送后才会提交。":"原草稿保留，不自动发送。");
                    if(free)explanation="\n免费专区，不使用 Pro 额度。"+(bringDraft?"当前文字将带入所选模型，附件需重新选择。":"原草稿保留。");
                    if(!ConfirmEnterpriseAction(free?"免费算力":"使用本人直连模型",modelName+" · "+destination+
                        explanation,startQuestion?"选择并开始提问":"选择模型")||
                        !current()||thread.Unified.Busy)return;
                    CustomerModelSettings latest;
                    try{latest=ReadCustomerProfile(ownerId,protocol,free);}
                    catch{latest=null;}
                    if(latest==null||CustomerDraftBinding(latest)!=binding||bringDraft&&draft.Text!=original){
                        content.Children.Add(Text("连接已变更，请重新读取后选择。"));
                        return;
                    }
                    var catalogSource=free?FreeBinding+binding:modelName==latest.Model?null:binding;
                    if(catalogSource!=null){
                        if(!ClawCatalogAvailable(latest))return;
                        latest.Model=modelName;
                    }
                    thread.Unified.Pro=null;
                    SelectCustomerConnection(owner,thread,latest,catalogSource);
                    DismissAccountDialog();
                    ChatView();
                    if(bringDraft&&chatThread==thread&&CustomerChatActive(owner,thread)&&draft.Text.Length==0){
                        draft.Text=original;draft.CaretIndex=original.Length;
                    }
                    if(startQuestion&&thread==chatThread&&CustomerChatActive(owner,thread)&&
                       currentView==labels["assistant"]&&thread.Unified.CustomerModel!=null&&
                       thread.Unified.CustomerModel.DraftBinding==CustomerDraftBinding(latest))
                        await SendCustomerChat(openingPrompt,null,null,openingCaption);
                });
                option.ToolTip=destination;
                option.Name="DirectModelChoice";
                System.Windows.Automation.AutomationProperties.SetName(option,modelName+" · "+destination);
                return option;
                };
                var options=new StackPanel();
                list.Children.Add(options);
                if(!ClawCatalogAvailable(profile)){options.Children.Add(modelButton(profile.Model));continue;}
                var loading=Text("正在读取本人授权模型…",14);
                options.Children.Add(loading);
                var token=catalogStop.Token;
                Action discover=async()=>{
                    string[] models;
                    try{
                        models=await ClawAccountModels(profile,token);
                        if(token.IsCancellationRequested||!current()||list!=personal)return;
                        var latest=ReadCustomerProfile(ownerId,protocol,free);
                        if(latest==null||CustomerDraftBinding(latest)!=binding){
                            loading.Text="模型连接已变更，请重新读取。";return;
                        }
                    }catch(Exception error){
                        var lookupError=error as WebException;
                        var response=lookupError==null?null:lookupError.Response as HttpWebResponse;
                        int status=response==null?0:(int)response.StatusCode;
                        if(response!=null)response.Close();
                        if(token.IsCancellationRequested||!current()||list!=personal)return;
                        loading.Text=status==401||status==403?"本人模型连接未获授权，请核对后重新读取。":
                            status==429?"当前请求较多，请稍后重新读取。":"暂时无法读取本人授权模型。";
                        if(!free&&status!=401&&status!=403){
                            options.Children.Add(Text("上次保存的型号，当前授权未核实。",13));
                            options.Children.Add(modelButton(profile.Model));
                        }
                        return;
                    }
                    options.Children.Clear();
                    if(models.Length==0)options.Children.Add(Text("当前连接没有返回可选模型。",14));
                    foreach(var name in models)options.Children.Add(modelButton(name));
                };
                discover();
            }
            if(unreadable)list.Children.Add(Text("部分本机模型连接未能读取，请核对当前账号后重试。",14));
            else if(!listed)list.Children.Add(Text(free?"当前账号尚未连接免费专区。":"当前账号在这台设备上还没有可用的模型连接。原稿已保留。",14));
        };
        Action<string> failure=message=>{
            reset();content.Children.Add(Text(message));
            savedConnections();
            if(lastOrder!=null)lastOrder();
            action(tr("返回对话"),"ProBack",DismissAccountDialog,false);
            action(tr("重新读取"),"ProRefresh",load,true);
        };
        Action<ProOffer,CenterSession.NavigationReceipt> quote=async(offer,previous)=>{
            if(!current()||!content.IsEnabled)return;
            content.IsEnabled=actions.IsEnabled=false;
            try{
                var receipt=await Task.Run(()=>owner.ProOrder(offer,previous,false));
                if(!current())return;
                owner.LastProOrder=receipt;
                DismissAccountDialog();
                ShowNavigationOrder(owner,receipt,null,null,tr("超能力 Pro")+" · "+offer.title+" · "+ProQuantity(offer.tokens),
                    async pay=>{
                        var next=await Task.Run(()=>owner.ProOrder(offer,receipt,pay));
                        if(owner!=session)throw new CenterSession.Expired();
                        owner.LastProOrder=receipt=next;
                        return next;
                    },()=>{
                        if(CustomerChatActive(owner,thread)&&chatThread==thread&&currentView==labels["assistant"])ShowPro();
                    });
            }catch(CenterSession.Expired){if(current())ForgetAccount();}
            catch{if(current())failure(WalletCopy("暂未取得有效报价，请重新核对。"));}
        };
        lastOrder=()=>{
            var previous=owner.LastProOrder;
            if(previous!=null&&previous.user_id==ownerId&&previous.dueFen.HasValue){
                var link=Btn(tr("查询上次订单"),()=>quote(new ProOffer{id=previous.offer,title=previous.title,
                    version=previous.version,tokens=previous.tokens,dueFen=previous.dueFen.Value,currency=previous.currency},previous));
                link.Name="ProLastOrder";content.Children.Add(link);
            }
        };
        offers=()=>{
            reset();lastOrder();
            if(state.offers.Length==0)content.Children.Add(Text(tr("当前账号暂无可购套餐。")));
            foreach(var offer in state.offers){
                var line=new DockPanel{Margin=new Thickness(0,6,0,6)};
                var buy=Btn(tr("核对报价"),()=>quote(offer,null));buy.Name="ProBuy";buy.Tag=offer.id;
                Add(line,buy,Dock.Right);
                line.Children.Add(Text(offer.title+" · "+ProQuantity(offer.tokens)+" · "+WalletYuan(offer.dueFen)+" "+offer.currency,14,true));
                content.Children.Add(line);
            }
            action(tr("返回选模"),"ProBack",back,false);
        };
        back=()=>{
            reset();
            content.Children.Add(Text("平台 Pro 权益",16,true));
            content.Children.Add(Text("暂未取得支持平台额度结算的厂商直连授权。保留选择不会发送消息或扣款。",14));
            savedConnections();
            ProChoice preference;
            if(!savedProChoices.TryGetValue(thread,out preference))preference=thread.Unified.Pro;
            if(preference!=null&&preference.ModelWithdrawn)
                content.Children.Add(Text(ProChoiceHint(preference),14,true));
            var grants=state.grants.Where(g=>g.unlimited||g.remaining>0).ToArray();
            bool balanceUnknown=state.grants.Any(g=>!g.unlimited&&!g.remaining.HasValue);
            if(grants.Length==0&&!balanceUnknown){
                content.Children.Add(Text(tr("当前没有可用的 Pro 额度。"),14,true));
                if(state.offers.Length!=0){
                    action(tr("返回对话"),"ProBack",DismissAccountDialog,false);
                    action(tr("加购额度"),"ProOffers",offers,true);
                    return;
                }
            }
            bool unlimited=grants.Any(g=>g.unlimited);
            if(unlimited)grants=grants.Where(g=>g.unlimited).ToArray();
            ProGrant grant=null;
            ProModel model=null;
            var use=Btn("保留平台选择",()=>{
                if(!current()||model==null||grant==null||thread.Unified.Busy)return;
                var choice=new ProChoice{Model=model,Grant=grant};
                savedProChoices.Remove(thread);savedProChoices.Add(thread,choice);
                thread.Unified.Pro=choice;
                SwitchCustomerDraft(thread,null);
                DismissAccountDialog();ChatView();
            });
            use.Name="ProUse";use.IsEnabled=false;
            content.Children.Add(Text(tr("通用版")+" · "+owner.Label,14,true));
            if(checkedHint!=null)content.Children.Add(Text(checkedHint,14,true));
            if(state.pendingRequests>0)content.Children.Add(Text("待核对用量 "+state.pendingRequests+" 笔，已保留相应额度。"));
            if(grants.Length==0&&balanceUnknown){
                content.Children.Add(Text(tr("暂未取得完整的 Pro 额度，请重新读取。")));
                action(tr("重新读取"),"ProRefresh",load,true);
            }
            foreach(var g in grants){
                var line=tr(g.Label)+" · "+(g.unlimited?tr("无限量"):tr("剩余")+" "+ProQuantity(g.remaining.Value));
                if(g.nextReset>0)line+=" · "+tr("下次恢复")+" "+Beijing(g.nextReset.Value);
                else if(g.expires>0)line+=" · "+tr("到期")+" "+Beijing(g.expires.Value);
                var option=new RadioButton{Name="ProGrant",Tag=g.id,GroupName="ProGrant",Margin=new Thickness(4,6,4,4),
                    Content=Text(line),VerticalContentAlignment=VerticalAlignment.Center};
                option.Checked+=(s,e)=>{grant=g;use.IsEnabled=model!=null;};
                content.Children.Add(option);
                if(grants.Length==1||preference!=null&&preference.Grant.id==g.id)option.IsChecked=true;
            }
            if(state.models.Length==0)content.Children.Add(Text(tr("暂未取得可用的 Pro 模型。")));
            foreach(var m in state.models){
                var words=new StackPanel();
                words.Children.Add(Text(m.provider+" · "+m.title,16,true));
                words.Children.Add(Text(tr("输入")+" "+m.inputPrice+"　"+tr("输出")+" "+m.outputPrice+"　"+tr("服务费")+" "+m.serviceFee,13));
                var option=new RadioButton{Name="ProModel",Tag=m.id,GroupName="ProModel",Content=words,
                    VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(4,7,4,3)};
                option.Checked+=(s,e)=>{model=m;use.IsEnabled=grant!=null;};
                content.Children.Add(option);
                if(preference==null&&state.models.Length==1||preference!=null&&preference.Model.id==m.id&&
                    preference.Model.version==m.version&&preference.Model.provider==m.provider)option.IsChecked=true;
            }
            action(tr("返回对话"),"ProBack",DismissAccountDialog,false);
            if(state.offers.Length!=0||owner.LastProOrder!=null)action(tr("加购额度"),"ProOffers",offers,false);
            else content.Children.Add(Text(tr("当前账号暂无可购套餐。")));
            if(grants.Length!=0&&state.models.Length!=0)actions.Children.Add(use);
        };
        load=async()=>{
            if(!current())return;
            reset();personal=null;savedConnections();content.Children.Add(Text(tr("正在读取本人权益…")));
            try{
                string input=draft.Text;
                ProRequestSnapshot prior=null;
                var requests=thread.Unified.ProRequests;
                if(requests!=null&&!thread.Unified.Busy)requests.TryGetValue(input,out prior);
                state=await Task.Run(()=>owner.ReadPro(prior==null?null:prior.Id));
                if(!current())return;
                if(prior!=null&&input==draft.Text&&!thread.Unified.Busy){
                    checkedHint=ProReceiptHint(thread,input,prior,state.checkedRequest);
                    if(checkedHint!=null)chatHint.Text=checkedHint;
                }
                if(state.offers.Any(o=>o==null||String.IsNullOrWhiteSpace(o.id)||String.IsNullOrWhiteSpace(o.title)||
                    String.IsNullOrWhiteSpace(o.version)||o.tokens<=0||o.dueFen<=0||o.currency!="CNY")||
                   state.grants.Any(g=>g==null||String.IsNullOrWhiteSpace(g.id)||g.unlimited&&g.kind!="super")||
                   state.models.Any(m=>m==null||new[]{m.id,m.version,m.title,m.provider,m.inputPrice,m.outputPrice,m.serviceFee}
                    .Any(String.IsNullOrWhiteSpace)))throw new InvalidDataException();
                ProChoice saved;
                if(!savedProChoices.TryGetValue(thread,out saved))saved=thread.Unified.Pro;
                if(saved!=null)
                    saved.ModelWithdrawn=!state.models.Any(model=>model.id==saved.Model.id&&
                        model.provider==saved.Model.provider&&model.version==saved.Model.version);
                back();
            }catch(CenterSession.Expired){if(current())ForgetAccount();}
            catch(CenterSession.AccountServiceUnavailable){if(current())failure(tr("平台 Pro 服务暂不可用，请稍后重试。"));}
            catch(UnauthorizedAccessException){if(current())failure("平台未开放本次 Pro 权益查询，无法核实额度与平台模型。");}
            catch{if(current())failure(tr("暂未取得本人 Pro 权益和模型清单。当前算力与草稿保持不变。"));}
        };
        if(choosingDirect){
            Action refreshDirect=null;
#if LOCAL_TEST
            Action connectFree=()=>{
                if(!free||!current())return;
                reset();personal=null;
                var input=new PasswordBox{Padding=new Thickness(8),Margin=new Thickness(0,12,0,12)};
                System.Windows.Automation.AutomationProperties.SetName(input,"免费专区 API 密钥");
                content.Children.Add(Text(owner.Label+" · 仅当前账号和本机",14,true));
                content.Children.Add(Text(FreeApi,14));
                content.Children.Add(input);
                var note=Text("仅使用免费专区专用密钥。验证模型目录后加密保存在本机。",13);
                content.Children.Add(note);
                action(tr("取消"),"FreeCancel",()=>{input.Clear();DismissAccountDialog();},false);
                var ticket=catalogStop.Token;
                var save=Primary("验证并保存",async()=>{
                    if(!current()||!input.IsEnabled||!input.IsLoaded)return;
                    var key=input.Password;
                    input.Clear();
                    if(String.IsNullOrWhiteSpace(key)||key.Any(Char.IsWhiteSpace)||key.Any(Char.IsControl)){
                        note.Text="请检查免费专区密钥。";return;
                    }
                    input.IsEnabled=false;
                    var profile=new CustomerModelSettings{Protocol=CustomerChatCompletions,Endpoint=FreeChat,Key=key};
                    note.Text="正在核对免费模型目录…";
                    try{
                        var models=await ClawAccountModels(profile,ticket);
                        if(ticket.IsCancellationRequested||!current())return;
                        if(models.Length==0){note.Text="没有可用的免费模型，未更改原授权。";return;}
                        // This is a directory profile only. A topic must explicitly select a returned model.
                        profile.Model=models[0];
                        SaveCustomerModel(ownerId,profile,true);
                        refreshDirect();
                    }catch(WebException error){
                        if(error.Response!=null)error.Response.Close();
                        if(current())note.Text="未能验证免费专区，请检查连接和密钥。原授权未更改。";
                    }catch(Exception){
                        if(current())note.Text="未完成免费专区验证或保存，请重试。";
                    }finally{
                        profile.Key=null;
                        if(current())input.IsEnabled=true;
                    }
                });
                actions.Children.Add(save);
                input.Unloaded+=(s,e)=>input.Clear();
                input.Focus();
            };
#endif
            refreshDirect=()=>{
                if(!current())return;
                reset();personal=null;
                savedConnections();
                action(tr("返回对话"),"ProBack",DismissAccountDialog,false);
                if(!String.IsNullOrEmpty(openingPrompt)){
                    action(tr("重新读取"),"ProRefresh",refreshDirect,true);
                    return;
                }
                if(!free)action(tr("免费算力"),"FreeModels",()=>{DismissAccountDialog();ShowFreeModels();},false);
                action(tr("超能力 Pro"),"ProOpen",()=>{DismissAccountDialog();ShowPro();},false);
                action(tr("重新读取"),"ProRefresh",refreshDirect,true);
            };
#if LOCAL_TEST
            if(free&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)){
                connectFree();return;
            }
#endif
            refreshDirect();
            return;
        }
        load();
    }

    bool PrivateProChat(ChatThread item){
        return UnifiedChatAllowed(item)&&!IsUnifiedEnterprise(item)&&!item.GroupChat&&item.SharedRoom==null&&item.Scope.Equals(generalChat);
    }
    string ProDraftHint(ChatThread thread){
        ProRequestSnapshot snapshot;
        if(thread.Unified.ProRequests!=null&&thread.Unified.ProRequests.TryGetValue(draft.Text,out snapshot))
            return snapshot.settledHint??"这条消息的原请求尚未确认，请核对用量或输入新问题。草稿已保留。";
        return ProChoiceHint(thread.Unified.Pro);
    }
    string ProReceiptHint(ChatThread thread,string input,ProRequestSnapshot prior,ProCheckedRequest match){
        ProRequestSnapshot saved;
        var requests=thread.Unified.ProRequests;
        if(requests==null||!requests.TryGetValue(input,out saved)||saved!=prior||
           match==null||match.request_id!=prior.Id||match.grant!=prior.Choice.Grant.id||
           match.provider!=prior.Choice.Model.provider||match.model!=prior.Choice.Model.id||
           match.version!=prior.Choice.Model.version)return null;
        if(match.state=="SETTLED"&&match.inputTokens>=0&&match.outputTokens>=0&&
           match.inputTokens<=long.MaxValue-match.outputTokens&&match.inputTokens+match.outputTokens>0)
            return prior.settledHint="原请求用量已核实，未取回回复。"+
                TurnTokenDetail(match.inputTokens.Value,match.outputTokens.Value)+"。草稿已保留。";
        if(match.state=="NOT_SENT"&&!match.inputTokens.HasValue&&!match.outputTokens.HasValue){
            requests.Remove(input);
            return "已确认原请求未发送，额度和草稿已保留。";
        }
        return null;
    }
    // No provider-authorized direct settlement exists for platform grants.
    // Preserve the draft and selection. Never relay text or silently switch payers.
    Task SendPro(string input){
        if(!thinking&&CustomerChatActive(session,chatThread)&&chatThread.Unified.Pro!=null){
            chatHint.Text=ProDraftHint(chatThread);
            ShowPro();
        }
        return Task.FromResult(0);
    }
}
