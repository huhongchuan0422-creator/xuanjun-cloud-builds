using System.Linq;
using System;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class EnterpriseEntry {
    [STAThread] public static int Main(string[] args) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        if(args.Length==1 && args[0]=="--test-acp"){
            AcpSession.Probe().GetAwaiter().GetResult();
            return 0;
        }
        return new Application().Run(new Workspace(new EnterpriseClient()));
    }
}

sealed partial class EnterpriseClient {
    internal sealed class MeetingAiNotDispatchedException:UnauthorizedAccessException {}
    public sealed class ChatBalanceException:InvalidOperationException {}
    public sealed class OrderConflictException:InvalidOperationException {
        public OrderConflictException():base("订单状态已变化，请刷新后重试。"){}
    }
    public sealed class RateLimitedException:InvalidOperationException {
        public RateLimitedException():base("操作频繁，请稍后再试。"){}
    }
    public sealed class IceServer {
        public string urls,username,credential;
    }
    // The wallet may receive only the voucher portion of the enterprise plan.
    public sealed class PlanSnapshot {
        public int seats;
        public long? baseFee,seatFee,deduction,due,remaining;
        public bool? issued,firstTopupAvailable,voucherAvailable,verificationAvailable;
        public string usdtQuote;
    }
    public sealed class PlanSpan {
        public long periodStart,periodEnd,baseFee,seatFee,unitPrice,price;
        public int units,billableSeats,proratedPaidSeats;
    }
    public sealed class MeetingBillUsage {
        public string model;
        public long? inputTokens,outputTokens,totalTokens;
    }
    public sealed class Item {
        public MeetingBillUsage meetingUsage;
        public PlanSpan[] periodSpans;
        public string quoteVersion,periodState;
        public bool periodCovered;
        public long periodStart,seatUnitFee;
        public int periodDays;
        public string unit;
        public IceServer[] iceServers;
        public string message, reply, status;
        public long created,lastMessageAt;
        public string id, name, title, content, role, company, token, chat, project;
        public bool localOnly;
        public string org, projectId, grantRevision;
        public long? paid_at;
        public string logo,background,slogan;
        public PlanSnapshot enterprisePlan;
        public long periodEnd;
        public string seatOrderState;
        public int remainingDays;
        public long baseFee,seatFee,deduction,due,face,couponDeduction,netFee;
        public string benefit;
        public string[] availableBenefits;
        public bool? firstTopupAvailable,voucherAvailable,verificationAvailable,firstTopupQualified;
        public long minimumFirstTopupFen;
        public string faceCurrency,faceUsdtQuote;
        public bool issued,claimedElsewhere,saved;
        public bool? verified;
        public string usdtQuote;
        public string fullname,nickname;
        public int management;
        public bool linked;
        public Item[] sections;
        public bool changeRequired, more, canReadBills, staffBills;
        public bool defaultTitle,groupChat,wakeAI,merged,localContent,external,unavailable,changed;
        public bool aiConsent,aiConsentAvailable;
        public bool audioConsent,audioConsentAvailable,audioConsentReady;
        public string audioConsentScope,audioModel,audioDestination,audioOwner;
        public string pendingRequest,pendingService,roomRevision;
        public long pendingSeq;
        public int pendingFiles;
        public int pinned, enabled, seats, initial;
        public bool own, active, paymentStatusAvailable, checkoutAvailable, allowed;
        public bool storedPaymentAvailable;
        public long? storedPaid,storedRefunded,storedDebit;
        public bool settlementPending,detailOnly;
        public Item[] linkedFlows,meetingPending;
        public Item[] storedMovements,couponMovements,serviceMovements;
        public long? delta,balanceAfter;
        public string currency;
        public long walletTopupLimit,amount;
        public string checkoutState,providerState,codeUrl;
        public Item[] walletTopups;
        public string path;
        public bool caseStatusAvailable, aiAvailable, streamAvailable, cancelAvailable, waitingForTurn;
        public string receipt, caseId, officialSummary;
        public object fieldBound,ipCaseListAvailable;
        public bool ipCasesAvailable, ipMaterialsAvailable, ipCorrectionsAvailable, ipFieldsAvailable;
        public bool trademarkTextAvailable;
        public bool? ipDeliveryAvailable;
        public long updated;
        public string summary, action_id, kind, aiNickname, maskedEmail;
        public string ticket;
        public bool reset;
        public string[] memberIds;
        public long price;
        public long? inputTokens,outputTokens;
        public long seq, billed, paid, refunded, occurred, outstanding;
        // A page may omit the period aggregate. Only the service can supply it.
        public long? total;
        public string login, reference, displayNo;
        // Legacy payment responses omit the service. An explicit null is not an omission.
        string serviceCode;
        internal bool ServiceSpecified { get; private set; }
        public string service {
            get { return serviceCode; }
            set { ServiceSpecified=true; serviceCode=value; }
        }
        string stateCode;
        internal bool StateSpecified { get; private set; }
        public string state {
            get { return stateCode; }
            set { StateSpecified=true; stateCode=value; }
        }
        public string subject, mode;
        public long? expires, submitted,starts;
#if UNIFIED
        public long geoEpoch, geoPrevious, geoHistoryRevision;
        public long? geoRevision;
        public string geoWebsite, geoState, geoQuestion, geoDraft, geoFacts, geoReadAt, geoCheck, geoCheckedAt, geoExport;
#endif
        public int units;
        // Orders use an integer count. A plan without a voucher balance must stay unknown.
        internal int? reportedRemaining;
        public int remaining {get{return reportedRemaining.GetValueOrDefault();} set{reportedRemaining=value;}}
        public string accountState;
        public string call,caller,selfId;
        public Item[] participants;
        public bool consent;
        public Item[] signals;
        public string source,signal;
        public long index;
        public long? availableBalance,serviceBalance;
        public string storedUsdt,serviceUsdt;
        public Item wallet;
        public Dictionary<string,long> prices;
        public Dictionary<string,string> unitUsdtQuotes;
        public Dictionary<string,long> listPrices;
        public Dictionary<string,string> listUsdtReferences;
        public bool? pricesAvailable,rightsAvailable,applicationsAvailable,planAvailable,canPurchase,readOnly;
        public string referenceCnyPerUsdt;
        public Dictionary<string,long> standardCycleRates;
        public Dictionary<string,string> standardCycleUsdt;
        public Item[] chats, members, messages, items, projects, applications, pendingOrders, progress, approvals;
    }
    string bearer;
#if LOCAL_TEST && !UNIFIED
    readonly string url="http://127.0.0.1:"+Int32.Parse(Environment.GetEnvironmentVariable("ENTERPRISE_TEST_PORT"))+"/customer/center/api/enterprise";
#else
    const string url="https://xuanjunai.xin/customer/center/api/enterprise";
#endif
    public Task<Dictionary<string,object>> SendMaterial(Dictionary<string,object> body){
        return Request<Dictionary<string,object>>(url,body);
    }
#if UNIFIED
    public Task<T> SendWorkforce<T>(object body) where T:class {return Request<T>(url,body);}
#endif
    public Task<Item> Send(object body) {return Request<Item>(url,body);}
    internal Task<Item> RunMeetingAi(string chat,string requestId,long seq){
        return Request<Item>(url,new{action="chat_run",chat,request_id=requestId,seq,service="chat"},meetingAiRun:true);
    }
    public Task<Item> PayStoredOrder(string reference,long amount){
        return Request<Item>(url,new{action="service_checkout",reference,useStoredBalance=true,
            expectedAmount=amount,expectedStored=amount},true);
    }
    public Task<Item> RequestResetCode(string email){
        return Request<Item>(url.Replace("/api/enterprise","/api/enterprise_reset_request"),new{email});
    }
    public Task<Item> VerifyResetCode(string email,string code){
        return Request<Item>(url.Replace("/api/enterprise","/api/enterprise_reset_verify"),new{email,code});
    }
    public Task<Item> CompleteReset(string ticket,string password){
        return Request<Item>(url.Replace("/api/enterprise","/api/enterprise_reset_complete"),new{ticket,password});
    }
    public Task<Item> SendLoginHelp(string message,string requestId){
        return Request<Item>(url.Replace("/api/enterprise","/api/enterprise_login_help"),new{message,request_id=requestId});
    }
    public Task<Dictionary<string,object>> Signal(object body) {
        return Request<Dictionary<string,object>>(url,body);
    }
    public Task<ChatFile> Transfer(object body) {return Request<ChatFile>(url.Replace("/api/enterprise","/api/chat-files"),body);}
    sealed class StreamDelta {public string chat,reference,delta,done;public long index;public bool retry;}
    public async Task<string> ReadReply(string chat,string reference,Func<string,bool> display){
        return await ReadReply(chat,reference,display,System.Threading.CancellationToken.None);
    }
    internal async Task<string> ReadReply(string chat,string reference,Func<string,bool> display,System.Threading.CancellationToken token){
        long cursor=0;
        int revision=sessionRevision;
        for(int attempt=0;;attempt++){
            token.ThrowIfCancellationRequested();
            if(revision!=sessionRevision)throw new StaleSessionException();
            try{
                return await ReadReplyFrom(chat,reference,cursor,part=>{
                    cursor=part.index;
                    return display(part.delta);
                },token);
            }catch(WebException ex){
                if(token.IsCancellationRequested){
                    if(ex.Response!=null)ex.Response.Dispose();
                    token.ThrowIfCancellationRequested();
                }
                using(var response=ex.Response as HttpWebResponse){
                    if(response!=null){
                        if(response.StatusCode==HttpStatusCode.Forbidden)throw new UnauthorizedAccessException();
                        throw new InvalidOperationException("回复暂不可读取。");
                    }
                }
                if(attempt>=1)throw;
            }catch(IOException){
                if(attempt>=1)throw;
            }
            await Task.Delay(300,token);
        }
    }
    async Task<string> ReadReplyFrom(string chat,string reference,long after,Func<StreamDelta,bool> display,System.Threading.CancellationToken token){
        var req=(HttpWebRequest)WebRequest.Create(url);
#if LOCAL_TEST
        req.Host="xuanjunai.xin";
#endif
        req.Method="POST";req.AllowAutoRedirect=false;req.Proxy=null;
        req.ContentType="application/json";req.Accept="application/x-ndjson";
        req.Headers["Origin"]="https://xuanjunai.xin";
        req.Headers["Authorization"]="Bearer "+bearer;
        var json=new JavaScriptSerializer{MaxJsonLength=131072};
        var bytes=Encoding.UTF8.GetBytes(json.Serialize(new{action="chat_stream",chat,reference,after}));
        req.ContentLength=bytes.Length;
        using(token.Register(req.Abort))
        using(var timeout=new System.Threading.Timer(_=>req.Abort(),null,32000,-1)){
            using(var output=await req.GetRequestStreamAsync())await output.WriteAsync(bytes,0,bytes.Length);
            using(var response=(HttpWebResponse)await req.GetResponseAsync())
            using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                if(!response.ContentType.StartsWith("application/x-ndjson",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                long index=after,total=0;
                string line;
                while((line=await reader.ReadLineAsync())!=null){
                    var next=json.Deserialize<StreamDelta>(line);
                    if(next==null||next.chat!=chat||next.reference!=reference)throw new InvalidDataException();
                    if(next.retry){
                        if(next.index!=index||next.delta!=null)throw new InvalidDataException();
                        throw new IOException("Reply interrupted");
                    }
                    if(next.done!=null){
                        if(next.index!=index||next.delta!=null||
                            (next.done!="completed"&&next.done!="failed"&&next.done!="cancelled"))
                            throw new InvalidDataException();
                        return next.done;
                    }
                    if(next.index!=++index||
                        String.IsNullOrEmpty(next.delta)||(total+=next.delta.Length)>65536)
                        throw new InvalidDataException();
                    if(!display(next))break;
                }
            }
        }
        return null;
    }
    static bool HasMeetingAiNotDispatchedReceipt(HttpWebResponse response,JavaScriptSerializer json){
        try{
            using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                var buffer=new char[257];
                int length=reader.ReadBlock(buffer,0,buffer.Length);
                if(length==buffer.Length)return false;
                var receipt=json.Deserialize<Dictionary<string,object>>(new string(buffer,0,length));
                object code;
                return receipt!=null&&receipt.TryGetValue("code",out code)&&Object.Equals(code,"MEETING_AI_NOT_DISPATCHED");
            }
        }catch(ArgumentException){return false;}
         catch(InvalidOperationException){return false;}
         catch(IOException){return false;}
    }
    sealed class StaleSessionException : OperationCanceledException {}
    int sessionRevision;
    internal int SessionRevision{get{return sessionRevision;}}
    async Task<T> Request<T>(string endpoint,object body,bool storedCheckout=false,bool meetingAiRun=false) where T:class {
        int revision=sessionRevision;
        var json=new JavaScriptSerializer();
        var req=(HttpWebRequest)WebRequest.Create(endpoint);
#if LOCAL_TEST
        req.Host="xuanjunai.xin";
#endif
        req.Method="POST";req.AllowAutoRedirect=false;
        req.Headers["Origin"]="https://xuanjunai.xin";
        req.ContentType="application/json";
        req.Proxy=null;
        if(bearer!=null&&!endpoint.Contains("/api/enterprise_reset_")&&!endpoint.EndsWith("/api/enterprise_login_help",StringComparison.Ordinal))
            req.Headers["Authorization"]="Bearer "+bearer;
        var bytes=Encoding.UTF8.GetBytes(json.Serialize(body));
        var fields=body as Dictionary<string,string>;
        var upload=body as Dictionary<string,object>;
        object action;
        var actionProperty=body==null||fields!=null||upload!=null?null:body.GetType().GetProperty("action");
        bool meetingPoll=(fields!=null&&fields.ContainsKey("action")&&fields["action"]=="call_poll")||
            (upload!=null&&upload.TryGetValue("action",out action)&&Object.Equals(action,"call_poll"))||
            (actionProperty!=null&&Object.Equals(actionProperty.GetValue(body,null),"call_poll"));
        if((fields!=null && fields.ContainsKey("action") &&
            (fields["action"]=="update_brand"||fields["action"]=="brand_order"))||
            (upload!=null&&upload.TryGetValue("action",out action)&&Object.Equals(action,"brand_order")))
            req.Headers["X-Enterprise-Brand"]="1";
        req.ContentLength=bytes.Length;
        int timeout=20000;
#if UNIFIED
        object operation;
        if(upload!=null&&upload.TryGetValue("action",out action)&&Object.Equals(action,"geo_business")&&
           upload.TryGetValue("operation",out operation)&&Object.Equals(operation,"optimize"))timeout=180000;
#endif
        using(var timer=new System.Threading.Timer(_=>req.Abort(),null,timeout,-1)){
            try{
                using(var stream=await req.GetRequestStreamAsync())await stream.WriteAsync(bytes,0,bytes.Length);
                using(var response=(HttpWebResponse)await req.GetResponseAsync())
                using(var stream=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                    if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
                    var result=json.Deserialize<T>(await stream.ReadToEndAsync());
                    if(result==null)throw new InvalidDataException();
                    var item=result as Item;
                    if(revision!=sessionRevision)throw new StaleSessionException();
                    if(item!=null&&item.token!=null){bearer=item.token;sessionRevision++;}
                    return result;
                }
            }catch(WebException ex){
                if(revision!=sessionRevision){if(ex.Response!=null)ex.Response.Dispose();throw new StaleSessionException();}
                using(var response=ex.Response as HttpWebResponse){
                    if(response!=null&&response.StatusCode==HttpStatusCode.Forbidden){
                        if(meetingAiRun&&HasMeetingAiNotDispatchedReceipt(response,json))
                            throw new MeetingAiNotDispatchedException();
                        throw new UnauthorizedAccessException();
                    }
                    if(response!=null&&meetingPoll){
                        int status=(int)response.StatusCode;
                        if(status==408||status==502||status==503||status==504)
                            throw new WebException("Meeting poll temporarily unavailable.",ex,WebExceptionStatus.ConnectFailure,null);
                        throw new IOException("Meeting poll rejected.",ex);
                    }
                    if(storedCheckout&&response!=null&&response.StatusCode==HttpStatusCode.Conflict&&endpoint==url)
                        throw new OrderConflictException();
                    if(response!=null&&(int)response.StatusCode==402&&endpoint==url){
                        using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                            var failure=json.Deserialize<Dictionary<string,string>>(reader.ReadToEnd());
                            string code;
                            if(failure!=null&&failure.TryGetValue("code",out code)&&code=="CHAT_BALANCE_EXHAUSTED")
                                throw new ChatBalanceException();
                        }
                    }
                    if(response!=null&&(int)response.StatusCode==429)throw new RateLimitedException();
                    throw;
                }
            }
        }
    }
    public void Forget(){
#if UNIFIED
        UnifiedMember=null;
#endif
        bearer=null;sessionRevision++;
    }
}

partial class Workspace {
    const string DefaultAssistantName="玄钧AI新";
    const string AssistantWireMention="@AI";
    string activeAssistantMention="@"+DefaultAssistantName;
    const string EnterprisePreferenceKey=@"HKEY_CURRENT_USER\Software\EnterpriseWorkspace\Preferences";
    static bool StartsWithAssistantMention(string text,string mention){
        return text.StartsWith(mention,StringComparison.Ordinal)&&
            (text.Length==mention.Length||Char.IsWhiteSpace(text[mention.Length]));
    }
    const int BodySize=NativeBody;
    const int SectionSize=NativeSection;
    const int DialogSize=NativeDialog;
    const int PageSize=NativePage;

    static TextBlock EnterpriseLabel(string value,int size=BodySize,bool bold=false){
        var text=SizedText(value,size,bold);
        text.Foreground=Ink("#18324F");return text;
    }

#if UNIFIED
    readonly EnterpriseClient enterprise=new EnterpriseClient();
#else
    readonly EnterpriseClient enterprise;
#endif
    readonly TextBlock enterpriseNotice=EnterpriseLabel("",BodySize);
    readonly DockPanel enterpriseLayout=new DockPanel();
    DockPanel enterpriseShell;
    Func<string> enterpriseNoticeTranslation;
    string enterpriseNoticeRendering;
    DockPanel enterpriseSidebar;
    FrameworkElement enterprisePageSurface;
    long enterpriseNavigationGeneration;
    Func<bool> BeginEnterpriseNavigation(){
        long generation=++enterpriseNavigationGeneration;
        int session=enterprise.SessionRevision;
        return ()=>generation==enterpriseNavigationGeneration&&session==enterprise.SessionRevision;
    }
    void FitEnterpriseWorkspace(){
        if(enterpriseSidebar==null||!enterpriseLayout.Children.Contains(enterpriseSidebar))return;
        double width=enterpriseLayout.ActualWidth;
        // At fractional DPI the arranged panel and its rounded margins need not add up to the viewport.
        var viewport=Content as FrameworkElement;
        double clientWidth=viewport!=null&&viewport.ActualWidth>0?viewport.ActualWidth:width+enterpriseLayout.Margin.Left+enterpriseLayout.Margin.Right;
        bool narrow=width>0&&Math.Round(clientWidth,6)<=900;
        enterpriseSidebar.Width=narrow?Math.Max(150,width*.27):246;
        if(enterprisePageSurface!=null){
            int inset=enterprisePageSurface is DigitalEmployeePage?DigitalEmployeePage.HorizontalInset:28;
            enterprisePageSurface.Margin=narrow?new Thickness(16):new Thickness(inset,20,inset,20);
        }
    }
    StackPanel enterpriseFooter,enterpriseNavigationRoot;
    int enterpriseLanguageIndex;
    static readonly string[][] enterpriseAccountRows=Read("enterprise.account.locales").Replace("\r","")
        .Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>line.Split('|')).ToArray();
    static readonly string[][] enterpriseNavigationRows=Read("enterprise.navigation.locales").Replace("\r","")
        .Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>line.Split('|')).ToArray();
    readonly List<TextBlock> enterpriseNavigationLabels=new List<TextBlock>();
    string EnterpriseAccountText(string source){
        return EnterpriseLocaleText(enterpriseAccountRows,source);
    }
    string EnterpriseAttachmentText(string source){
        if(source=="刷新")return EnterpriseAccountText(source);
        if(source=="传输未确认，请核对账号权限、文件大小和网络后重试。"||
           source=="无法读取附件列表，请刷新重试。")
            return EnterpriseAccountText("请求未确认，请检查连接后刷新核对。");
        return InvitationText(source);
    }
    void ShowAccountNotice(string key){
        ShowLocalizedNotice(()=>EnterpriseAccountText(key));
    }
    void ShowLocalizedNotice(Func<string> translate){
        enterpriseNoticeTranslation=translate;
        enterpriseNoticeRendering=translate();
        enterpriseNotice.Text=enterpriseNoticeRendering;
    }
    string EnterpriseLocaleText(string[][] rows,string source,int? languageIndex=null){
        int key=Array.IndexOf(rows[0],source);
        if(key<1)return source;
        string locale=localeRows[languageIndex??enterpriseLanguageIndex][0];
        var row=rows.Skip(1).FirstOrDefault(item=>item[0]==locale);
        return row!=null&&key<row.Length?row[key]:source;
    }
    string EnterpriseNavigationText(string source){
        if(source=="数字员工")return EnterpriseAccountText(source);
        if(source=="系统维护"&&enterpriseLanguageIndex==0)return "企业版维护";
        string shared=source=="设置管理"?"设置":source;
        int index=Array.IndexOf(localeRows[0],shared);
        if(index<2)return Array.IndexOf(enterpriseNavigationRows[0],source)>0?
            EnterpriseLocaleText(enterpriseNavigationRows,source):null;
        return enterpriseLanguageIndex==0?source:localeRows[enterpriseLanguageIndex][index];
    }
    int ReadEnterpriseLanguage(){
        try{
            var locale=Microsoft.Win32.Registry.GetValue(EnterprisePreferenceKey,"Language",null) as string;
            return Math.Max(0,Array.FindIndex(localeRows,row=>String.Equals(row[0],locale,StringComparison.OrdinalIgnoreCase)));
        }catch(System.Security.SecurityException){return 0;}
        catch(UnauthorizedAccessException){return 0;}
        catch(IOException){return 0;}
    }
    void ApplyEnterpriseLanguage(){
        var locale=localeRows[enterpriseLanguageIndex][0];
        if(locale=="zh-hant")locale="zh-TW";
        Language=System.Windows.Markup.XmlLanguage.GetLanguage(locale);

        ApplyEnterpriseNavigationLanguage();
        if(enterpriseNoticeTranslation!=null&&enterpriseNotice.Text==enterpriseNoticeRendering)
            ShowLocalizedNotice(enterpriseNoticeTranslation);
        else{enterpriseNoticeTranslation=null;enterpriseNoticeRendering=null;}
        RefreshGiftEntry();
        if(enterprisePageLocaleRefresh!=null)enterprisePageLocaleRefresh();
        if(refreshEnterpriseServiceDialog!=null)refreshEnterpriseServiceDialog();
        if(refreshNativeMeetingLanguage!=null)refreshNativeMeetingLanguage();
        if(refreshIncomingMeetingLanguage!=null)refreshIncomingMeetingLanguage();
        desktopLanguageChange.Refresh();
    }
    readonly List<Action> externalRoomLabels=new List<Action>();
    void ApplyEnterpriseNavigationLanguage(){
        foreach(var refresh in externalRoomLabels)refresh();
        foreach(var button in navigationItems){
            var key=button.Tag as string;
            if(String.IsNullOrEmpty(key))continue;
            string label=EnterpriseNavigationText(key);
            if(label==null)continue;
            string content=button.Content as string;
            if(content!=null){
                button.Content=label;
            }else if(button.Content is DockPanel){
                var children=((DockPanel)button.Content).Children.OfType<TextBlock>();
                var title=children.FirstOrDefault(text=>Equals(text.Tag,key));
                if(title==null)continue;
                title.Text=label;
                var price=children.FirstOrDefault(text=>text.Tag is long);
                var unit=children.FirstOrDefault(text=>Equals(text.Tag,"service-unit"));
                if(unit!=null){
                    bool cycle=key=="GEO 优化"||key=="系统维护";
                    unit.Text=enterpriseLanguageIndex==0?(cycle?"每30天":"每件"):
                        String.Format(EnterpriseLocaleText(enterpriseNavigationRows,cycle?"{0}/30天":"{0}/件"),"");
                }else if(price!=null)price.Text=EnterpriseNavigationPrice(key,(long)price.Tag);
            }else continue;
            button.ToolTip=label;
            System.Windows.Automation.AutomationProperties.SetName(button,label);
        }
        foreach(var label in enterpriseNavigationLabels){
            var key=(string)label.Tag;
            label.Text=key=="置顶"?InvitationText(key):EnterpriseNavigationText(key)??key;
        }
        foreach(var control in managementLocaleControls)RefreshManagementControl(control.Key,control.Value);
    }
    string EnterpriseNavigationPrice(string service,long fen){
        string key=service=="GEO 优化"||service=="系统维护"?"{0}/30天":"{0}/件";
        string amount="¥"+(fen/100m).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
        return String.Format(EnterpriseLocaleText(enterpriseNavigationRows,key),amount);
    }
    static readonly ControlTemplate EnterpriseButtonFace=CreateEnterpriseButtonFace("0.5");
    static readonly ControlTemplate InviteMemberFace=CreateEnterpriseButtonFace("1");
    static readonly ControlTemplate EnterpriseNavFace=CreateEnterpriseButtonFace("0.5",7);
    static ControlTemplate CreateEnterpriseButtonFace(string disabledOpacity,int radius=6){
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Border x:Name='Plate' CornerRadius='"+radius+@"' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'>
 <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Plate' Property='Opacity' Value='0.86'/></Trigger>
 <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Plate' Property='Opacity' Value='"+disabledOpacity+@"'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate>");
    }
    static readonly ControlTemplate EnterpriseLanguageFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
 <Grid><ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}' ClickMode='Press'>
 <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border CornerRadius='6' Background='{Binding Background,RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderBrush='{Binding BorderBrush,RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderThickness='1'/></ControlTemplate></ToggleButton.Template></ToggleButton>
 <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' Margin='12,0,22,0' VerticalAlignment='Center'/>
 <Path IsHitTestVisible='False' Data='M0,0 L4,4 L8,0' Stroke='#193756' StrokeThickness='1.5' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,6,0'/>
 <Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}'>
 <Border Background='White' BorderThickness='1' BorderBrush='#C5DAF2' MinWidth='126' MaxHeight='320'><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border>
 </Popup></Grid></ControlTemplate>");
    void AddEnterpriseLanguage(DockPanel bar,Button wallet){
        var selector=new ComboBox{Template=EnterpriseLanguageFace,Width=126,Height=34,Margin=new Thickness(4,0,4,0),
            Background=Ink("#F4F8FE"),BorderBrush=Ink("#C5DAF2"),
            VerticalAlignment=VerticalAlignment.Center,FlowDirection=FlowDirection.LeftToRight};
        foreach(var row in localeRows)selector.Items.Add(row[1]);
        selector.SelectedIndex=enterpriseLanguageIndex;
        Action apply=()=>{
            ApplyEnterpriseLanguage();
            System.Windows.Automation.AutomationProperties.SetName(selector,EnterpriseNavigationText("语言"));
            if(wallet!=null){
                var label=localeRows[enterpriseLanguageIndex][12];
                wallet.Content=label;
                wallet.ToolTip=label;
                System.Windows.Automation.AutomationProperties.SetName(wallet,label);
            }
        };
        selector.SelectionChanged+=(sender,args)=>{
            if(selector.SelectedIndex<0)return;
            enterpriseLanguageIndex=selector.SelectedIndex;
            apply();
#if !LOCAL_TEST
            try{
                Microsoft.Win32.Registry.SetValue(EnterprisePreferenceKey,"Language",localeRows[enterpriseLanguageIndex][0]);
            }catch(System.Security.SecurityException){}
            catch(UnauthorizedAccessException){}
            catch(IOException){}
#endif
        };
        Add(bar,selector,Dock.Right);
        apply();
    }
    readonly DockPanel enterpriseTop=new DockPanel{Height=60,Margin=new Thickness(1,1,1,0),Background=Brushes.White,Visibility=Visibility.Collapsed};
    readonly Dictionary<string,string> enterpriseDrafts=new Dictionary<string,string>();
    readonly Dictionary<Tuple<string,int>,string> enterpriseOptimizationDrafts=new Dictionary<Tuple<string,int>,string>();
    readonly Dictionary<string,List<Tuple<string,object>>> enterpriseInvitationNotices=
        new Dictionary<string,List<Tuple<string,object>>>();
    readonly Dictionary<string,OptimizationState> enterpriseOptimizationViews=new Dictionary<string,OptimizationState>();
    readonly Dictionary<string,string> enterpriseOrderRequests=new Dictionary<string,string>();
    EnterpriseClient.Item account;
    string activeChat;
    bool submitting;
    internal DockPanel EnsureEnterpriseShell(){
        if(enterpriseShell!=null)return enterpriseShell;
        var root=new DockPanel{Background=Brushes.White};
        var shellLine=new Border{BorderThickness=new Thickness(1),BorderBrush=Ink("#C8D7E9"),IsHitTestVisible=false};
        shellLine.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=root});
        shellLine.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=root});
        var shellEdge=new Canvas{Height=0,ClipToBounds=false,IsHitTestVisible=false,Children={shellLine}};
        Panel.SetZIndex(shellEdge,900);Add(root,shellEdge,Dock.Top);
        var fill=new Border{IsHitTestVisible=false};
        var underlay=new Canvas{Height=0,ClipToBounds=false,IsHitTestVisible=false,Children={fill}};
        Add(root,underlay,Dock.Top);
        loginFooter=enabled=>{
            loginFillEnabled=enabled;
            double width=enterpriseLayout.ActualWidth,height=enterpriseLayout.ActualHeight;
            double top=height+enterpriseLayout.Margin.Top;
            if(!enabled||width<1||height<1||root.ActualHeight<=top){
                fill.Background=null;fill.Height=0;return;
            }
            // Continue the absolute gradient behind the capped form without changing its layout.
            if(ReferenceEquals(enterpriseLayout.Background,loginBackdrop)&&loginBackdrop!=null){
                Canvas.SetTop(fill,enterpriseLayout.Margin.Top);
                fill.Width=width;fill.Height=root.ActualHeight-enterpriseLayout.Margin.Top;
                fill.Background=loginBackdrop;
                return;
            }
            // For a custom image, extend its last line without changing the crop.
            var drawing=new GeometryDrawing(enterpriseLayout.Background,null,
                new RectangleGeometry(new Rect(0,0,width,height)));
            fill.Background=new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,
                Viewbox=new Rect(0,height-1,width,1),Stretch=Stretch.Fill};
            Canvas.SetTop(fill,top);fill.Width=width;fill.Height=root.ActualHeight-top;
        };
        root.SizeChanged+=(s,a)=>loginFooter(loginFillEnabled);
        enterpriseLayout.SizeChanged+=(s,a)=>loginFooter(loginFillEnabled);
        enterpriseNotice.Margin=new Thickness(22,4,22,4);
        enterpriseNotice.Visibility=Visibility.Collapsed;
        enterpriseNotice.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Text"){
            Source=enterpriseNotice,Converter=new NoticeVisibility()
        });
        Add(root,enterpriseNotice,Dock.Bottom);
        Add(root,enterpriseTop,Dock.Top);
        var headerRule=new Border{Height=1,Background=Ink("#DBE6F3")};
        headerRule.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=enterpriseTop});
        Add(root,headerRule,Dock.Top);
        enterpriseLayout.SizeChanged+=(sender,args)=>{if(args.WidthChanged)FitEnterpriseWorkspace();};
        root.Children.Add(enterpriseLayout);
        return enterpriseShell=root;
    }
    public Workspace(EnterpriseClient client){
        enterprise=client;
        WindowStyle=WindowStyle.SingleBorderWindow;
        ResizeMode=ResizeMode.CanResize;
        UsePlainCaption();
        FitDesktopFrame(1156,884,820,550);
        FontFamily=NativeTypeface;FontSize=BodySize;Background=Brushes.White;
        FieldStyle(typeof(TextBox));FieldStyle(typeof(PasswordBox));
        var root=EnsureEnterpriseShell();
        Content=root;
        enterpriseLanguageIndex=ReadEnterpriseLanguage();
        ApplyEnterpriseLanguage();
        LoginForm(false);
#if LOCAL_TEST
        var initial = Environment.GetEnvironmentVariable("ENTERPRISE_PREVIEW_INITIAL");
        if(Environment.GetEnvironmentVariable("ENTERPRISE_PAGE_CAPTURE")=="1"){
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;Width=1140;Height=846;
        }
        var updated = Environment.GetEnvironmentVariable("ENTERPRISE_PREVIEW_NEW");
        Environment.SetEnvironmentVariable("ENTERPRISE_PREVIEW_INITIAL",null);
        Environment.SetEnvironmentVariable("ENTERPRISE_PREVIEW_NEW",null);
        if (!String.IsNullOrEmpty(initial) && !String.IsNullOrEmpty(updated))
            Loaded += async (sender,args) => {
                try {
                    if(Environment.GetEnvironmentVariable("ENTERPRISE_RENDER_PREVIEW")=="1")
                        CapturePreview(root,"login-compact");
                    var first = await enterprise.Send(new {action="login",login="demo-owner",password=initial});
                    if (first.changeRequired)
                        await enterprise.Send(new {action="password",current=initial,@new=updated});
                    await enterprise.Send(new {action="login",login="demo-owner",password=updated});
                    account = await enterprise.Send(new {action="me"});
                    if(Environment.GetEnvironmentVariable("ENTERPRISE_PAGE_CAPTURE")=="1"){
                        enterpriseLayout.Background=Brushes.White;
                        await CaptureEnterpriseReview(root);
                        Close();
                        return;
                    }
                    if(Environment.GetEnvironmentVariable("ENTERPRISE_SECTION_PREVIEW")=="1"){
                        var catalog=await enterprise.Send(new{action="chat_list"});
                        var opened=await enterprise.Send(new{action="section_open",section=catalog.sections[0].id});
                        await Conversations(opened.chat);
                        CapturePreview(root,"management");
                        await EnterpriseSettings();
                        CapturePreview(root,"personal");
                        await EnterpriseBills(BeijingToday(),BeijingToday());
                        CapturePreview(root,"wallet-compact");
                        await EnterpriseServices("query");
                        CapturePreview(root,"lookup-compact");
                        await EnterpriseServices("patent");
                        CapturePreview(root,"patent-compact");
                        await EnterpriseServices("maintenance");
                        CapturePreview(root,"maintenance-compact");
                        await EnterpriseMyApplications();
                        CapturePreview(root,"applications-compact");
                        await ShowEnterpriseProgress(opened.chat);
                        CapturePreview(root,"progress-compact");
                        LoginForm(true);
                        CapturePreview(root,"password-compact");
                        await Conversations(opened.chat);
                        return;
                    }
                    var room=await enterprise.Send(new{action="chat_new",request_id=Guid.NewGuid().ToString("N")});
                    await Conversations(room.chat);
                    if(Environment.GetEnvironmentVariable("ENTERPRISE_RENDER_PREVIEW")=="1"){
                        CapturePreview(root,"composer");
                        await EnterpriseSettings();
                        CapturePreview(root,"settings");
                        await EnterpriseServices("query");
                        CapturePreview(root,"lookup");
                        await EnterpriseServices("patent");
                        CapturePreview(root,"patent");
                        await Conversations(room.chat);
                        await EnterpriseServices("copyright");
                        await Task.Delay(180);
                        if(previewPopup!=null){
                            CapturePreview((FrameworkElement)previewPopup.Child,"purchase");
                            previewPopup.IsOpen=false;
                            await Task.Delay(200);
                            previewPopup=null;
                        }
                        CapturePreview(root,"cancelled");
                        Environment.SetEnvironmentVariable("ENTERPRISE_RENDER_PREVIEW",null);
                    }
                } catch (Exception ex) {
                    if(Environment.GetEnvironmentVariable("ENTERPRISE_PAGE_CAPTURE")=="1"){
                        File.WriteAllText("capture-error.txt",ex.GetType().Name+"\n"+ex.StackTrace);
                        Application.Current.Shutdown(1);
                        return;
                    }
                    enterpriseNotice.Text=ex.Message;
                }
                finally { initial=null; updated=null; }
            };
#endif
    }
    Button EnterprisePrimary(string label,Action click){
        var button=Primary(label,click);
        button.Background=button.BorderBrush=Ink("#125BC5");button.SnapsToDevicePixels=true;
        button.BorderThickness=new Thickness(0);button.FontWeight=FontWeights.Normal;
        button.Template=EnterpriseButtonFace;
        button.MinHeight=32;button.Height=32;button.Padding=new Thickness(13,4,13,4);
        return button;
    }
    Button CommandButton(string title,Func<Task> work,bool primary=false,Func<bool> current=null){
        var button=primary?EnterprisePrimary(title,()=>{}):Btn(title,()=>{});
        button.HorizontalAlignment=HorizontalAlignment.Left;
        button.Template=EnterpriseButtonFace;button.MinHeight=32;
        button.Padding=new Thickness(primary?13:12,4,primary?13:12,4);
        button.FontSize=BodySize;
        button.Click+=async(sender,e)=>{
            if(submitting||current!=null&&!current())return;
            submitting=true;enterpriseLayout.IsEnabled=false;enterpriseTop.IsEnabled=false;enterpriseNotice.Text="";
            int requestSession=enterprise.SessionRevision;
            try{await work();}
            catch(OperationCanceledException){}
            catch(UnauthorizedAccessException){
#if UNIFIED
                if(session!=null){if(enterprise.SessionRevision==requestSession)HandleUnifiedDenial();return;}
#endif
                bool loggedIn=account!=null;
                LoginForm(false);
                ShowAccountNotice(loggedIn?"会话或权限已变更，请重新登录。":"账号或密码错误，或账号已停用。");
            }
            catch(EnterpriseClient.RateLimitedException){ShowAccountNotice("操作频繁，请稍后再试。");}
            catch(InvalidOperationException ex){enterpriseNotice.Text=ex.Message;}
            catch(Exception){ShowAccountNotice("请求未确认，请检查连接后刷新核对。");}
            finally{submitting=false;enterpriseLayout.IsEnabled=true;enterpriseTop.IsEnabled=true;}
        };
        return button;
    }
    Action<bool> loginFooter;
    bool loginFillEnabled;
    sealed class LoginViewport : ScrollViewer {
        protected override Size MeasureOverride(Size available){
            var measured=base.MeasureOverride(available);
            // The parent subtracts the native non-client area and any visible notice.
            if(!Double.IsInfinity(available.Height))measured.Height=available.Height;
            return measured;
        }
    }
    void LoginForm(bool change){
#if UNIFIED
        if(!change&&useStandaloneLogin){ForgetAccount();return;}
#endif
        bool inWorkspace=change&&account!=null;
        var workspacePage=inWorkspace?AccountPage(EnterpriseAccountText("修改密码")):null;
        if(!inWorkspace){
            enterprisePageLocaleRefresh=null;
            EndMeeting();
            callWatcher.Stop();
            StopEnterpriseScreen();
            enterpriseTop.Visibility=Visibility.Collapsed;
            enterpriseLayout.Background=LoginBackground();
            enterpriseLayout.MaxHeight=change?Double.PositiveInfinity:640;
            enterpriseLayout.Height=Double.NaN;
            enterpriseLayout.VerticalAlignment=change?VerticalAlignment.Stretch:VerticalAlignment.Top;
            enterpriseLayout.Margin=change?new Thickness(0):new Thickness(0,2,0,0);
            loginFooter(!change);
            enterprisePageSurface=null;
            enterpriseLayout.Children.Clear();
        }
        if(!change){
            enterprise.Forget();account=null;activeChat=null;
            trademarkSnapshotBinding=null;
            trademarkTextSnapshot=trademarkImageSnapshot=null;
            rewardDraftText=rewardDraftOrg=rewardDraftMember=null;rewardDraftRevision=-1;
            CurrentMaterialSession(null);
            materialChecks.Clear();
            currentSettingsSection="profile";
            enterpriseDrafts.Clear();enterpriseOptimizationDrafts.Clear();enterpriseOptimizationViews.Clear();enterpriseOrderRequests.Clear();
            enterpriseInvitationNotices.Clear();
        }
        Image loginLogo=null;TextBlock loginEdition=null;
        var form=new StackPanel();
        var card=new Border{MaxWidth=366,Margin=new Thickness(16),Padding=new Thickness(27),CornerRadius=new CornerRadius(16),
            Background=Brushes.White,BorderBrush=Ink("#d7e2f0"),BorderThickness=new Thickness(1),
            VerticalAlignment=VerticalAlignment.Center,Child=form};
        if(inWorkspace)workspacePage.Children.Add(card);
        else if(!change)enterpriseLayout.Children.Add(new LoginViewport{
            Content=card,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalContentAlignment=HorizontalAlignment.Stretch,
            VerticalContentAlignment=VerticalAlignment.Center,CanContentScroll=false,Padding=new Thickness(0),
            BorderThickness=new Thickness(0),PanningMode=PanningMode.VerticalOnly
        });
        else enterpriseLayout.Children.Add(card);
        if(!change){
            using(var stream=typeof(Workspace).Assembly.GetManifestResourceStream("enterprise.login.brand")){
                using(var imageBytes=new MemoryStream()){
                    stream.CopyTo(imageBytes);
                    var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,16)};
                    loginLogo=new Image{Source=BrandBitmap(imageBytes.ToArray(),300),Width=148,Height=74,Stretch=Stretch.Uniform};brand.Children.Add(loginLogo);
                    var edition=loginEdition=EnterpriseLabel(EnterpriseAccountText("企业版"),BodySize,true);
                    edition.Margin=new Thickness(12,0,0,0);edition.FontSize=15;edition.VerticalAlignment=VerticalAlignment.Center;
                    brand.Children.Add(edition);form.Children.Add(brand);
                }
            }
        }
        var translations=new List<Action>();
        Action<Action> translate=update=>{translations.Add(update);update();};
        Action<string,Control> addLabel=(key,control)=>{
            var label=EnterpriseLabel("",BodySize);
            label.Margin=new Thickness(0);label.Foreground=Ink("#18324F");
            form.Children.Add(label);
            translate(()=>{
                label.Text=EnterpriseAccountText(key);
                System.Windows.Automation.AutomationProperties.SetName(control,label.Text);
            });
        };
        string headingKey=change?(inWorkspace?"修改密码":"首次登录修改密码"):"登录";
        DockPanel languageBar=null;
        if(!inWorkspace){
            languageBar=new DockPanel{Margin=new Thickness(0,0,0,3)};
            var heading=EnterpriseLabel("",PageSize,true);heading.Margin=new Thickness(0);
            translate(()=>heading.Text=EnterpriseAccountText(headingKey));
            languageBar.Children.Add(heading);
            form.Children.Add(languageBar);
        }else{
            var header=(DockPanel)workspacePage.Children[0];
            var caption=header.Children.OfType<TextBlock>().Single();
            var back=header.Children.OfType<Button>().Single();
            translate(()=>{caption.Text=EnterpriseAccountText(headingKey);back.Content=WalletText("返回聊天");});
        }
        var login=new TextBox{Padding=new Thickness(9,4,9,4),VerticalContentAlignment=VerticalAlignment.Center};
        if(!change){
            translate(LoginBrand(loginLogo,loginEdition,login));
            addLabel("邮箱",login);
            var box=LoginField(login);
            box.Child=null;
            var field=new Grid();
            field.Children.Add(login);
            var tip=new TextBlock{Text=EnterpriseAccountText("请输入邮箱地址"),Foreground=Ink("#788497"),IsHitTestVisible=false,
                Margin=new Thickness(login.Padding.Left,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            field.Children.Add(tip);
            login.TextChanged+=(s,e)=>tip.Visibility=login.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            translate(()=>tip.Text=EnterpriseAccountText("请输入邮箱地址"));
            box.Child=field;
            form.Children.Add(box);
        }
        var password=new PasswordBox{Padding=new Thickness(9,4,9,4),MaxLength=128,VerticalContentAlignment=VerticalAlignment.Center};
        addLabel(change?(inWorkspace?"当前密码":"初始密码"):"密码",password);
        var passwordBox=LoginField(password);
        if(!change){
            var field=new Grid();
            passwordBox.Child=null;
            field.Children.Add(password);
            var tip=new TextBlock{Foreground=Ink("#788497"),IsHitTestVisible=false,
                Margin=new Thickness(password.Padding.Left,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            translate(()=>tip.Text=enterpriseLanguageIndex==0?"请输入密码":EnterpriseAccountText("密码"));
            password.PasswordChanged+=(s,e)=>tip.Visibility=password.SecurePassword.Length==0?Visibility.Visible:Visibility.Collapsed;
            field.Children.Add(tip);
            passwordBox.Child=field;
        }
        form.Children.Add(passwordBox);
        var fresh=new PasswordBox{Padding=new Thickness(10),MaxLength=128};
        var repeat=new PasswordBox{Padding=new Thickness(10),MaxLength=128};
        if(change){
            addLabel("新密码 · 至少 12 个字符",fresh);form.Children.Add(LoginField(fresh));
            addLabel("确认新密码",repeat);form.Children.Add(LoginField(repeat));
        }
        var submitButton=CommandButton(change?EnterpriseAccountText("修改并返回登录"):EnterpriseAccountText("登录"),async()=>{
            if(change){
                if(fresh.Password.Trim().Length<12||repeat.Password!=fresh.Password||password.Password==fresh.Password){
                    ShowAccountNotice("请设置与初始密码不同的新密码，两次输入须一致。");return;
                }
                await enterprise.Send(new{action="password",current=password.Password,@new=fresh.Password});
                password.Clear();fresh.Clear();repeat.Clear();LoginForm(false);
                ShowAccountNotice("密码已更新，请重新登录。");return;
            }
            if(String.IsNullOrWhiteSpace(login.Text)||password.Password.Length==0){ShowAccountNotice("请输入邮箱和密码。");return;}
            var result=await enterprise.Send(new{action="login",login=login.Text.Trim(),password=password.Password});
            password.Clear();
            if(result.changeRequired){LoginForm(true);return;}
            account=await enterprise.Send(new{action="me"});
            RememberBrand(login.Text);
            enterpriseLayout.Background=Brushes.White;
            await Conversations(null);
            await OfferWelcomeGift();
        },true);
        translate(()=>submitButton.Content=EnterpriseAccountText(change?"修改并返回登录":"登录"));
        submitButton.IsDefault=true;
        submitButton.HorizontalAlignment=HorizontalAlignment.Left;
        submitButton.MinWidth=96;
        submitButton.MinHeight=38;
        if(!change){
            var loginActions=new DockPanel{LastChildFill=false,Width=310,HorizontalAlignment=HorizontalAlignment.Left,
                Margin=new Thickness(0,12,0,0)};
            var forgot=CommandButton(EnterpriseAccountText("忘记密码"),()=>ForgotPassword(login.Text));
            translate(()=>forgot.Content=EnterpriseAccountText("忘记密码"));
            forgot.BorderBrush=Ink("#B9CCE3");forgot.Foreground=Ink("#18324F");
            foreach(var action in new[]{submitButton,forgot}){
                action.Template=EnterpriseButtonFace;
                action.MinWidth=52;action.MinHeight=32;
                action.MaxWidth=200;
                action.Height=32;
                action.Margin=new Thickness(0);
                action.Padding=new Thickness(12,5,12,5);
                action.FontSize=BodySize;
            }
            submitButton.Margin=new Thickness(0,1,0,0);
            form.Children.Add(submitButton);
            Add(loginActions,forgot,Dock.Left);
            var help=Btn("",ShowLoginHelp);
            help.Template=EnterpriseButtonFace;
            help.MinHeight=30;help.Height=30;help.MinWidth=74;help.Padding=new Thickness(10,4,10,4);
            help.Margin=new Thickness(0);help.FontWeight=FontWeights.SemiBold;
            help.Background=Ink("#E7F1FF");help.BorderThickness=new Thickness(0);
            translate(()=>help.Content=EnterpriseAccountText("紧急求助"));
            Add(loginActions,help,Dock.Right);
            form.Children.Add(loginActions);
            var legalLinks=EnterpriseLegalLinks();
            legalLinks.Margin=new Thickness(0,3,0,3);form.Children.Add(legalLinks);
        }else form.Children.Add(submitButton);
        if(change){
            var returnButton=CommandButton("",async()=>{
                if(account==null){try{await enterprise.Send(new{action="logout"});}finally{LoginForm(false);}}
                else await EnterpriseSettings();
            });
            translate(()=>returnButton.Content=EnterpriseAccountText("返回"));
            form.Children.Add(returnButton);
        }
        enterprisePageLocaleRefresh=()=>{foreach(var update in translations)update();};
        if(languageBar!=null){
            var heading=languageBar.Children[0];
            languageBar.Children.Remove(heading);
            AddEnterpriseLanguage(languageBar,null);
            if(!change){
                var loginSelector=languageBar.Children.OfType<ComboBox>().Single();
                loginSelector.Opacity=0;
                Action reveal=()=>loginSelector.Opacity=languageBar.IsMouseOver||loginSelector.IsKeyboardFocusWithin||loginSelector.IsDropDownOpen?1:0;
                languageBar.MouseEnter+=(s,e)=>reveal();
                languageBar.MouseLeave+=(s,e)=>reveal();
                loginSelector.IsKeyboardFocusWithinChanged+=(s,e)=>reveal();
                loginSelector.DropDownClosed+=(s,e)=>reveal();
            }
            languageBar.Children.Add(heading);
        }
    }
    sealed class NoticeVisibility : System.Windows.Data.IValueConverter{
        public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture){
            return String.IsNullOrWhiteSpace(value as string)?Visibility.Collapsed:Visibility.Visible;
        }
        public object ConvertBack(object value,Type type,object parameter,System.Globalization.CultureInfo culture){
            return System.Windows.Data.Binding.DoNothing;
        }
    }
    WrapPanel EnterpriseLegalLinks(){
        var legal=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,0)};
        foreach(var path in new[]{"terms","privacy"}){
            string page=path;
            var link=Btn("",()=>{
                var docs=Read("enterprise.legal").Replace("\r","").Split(new[]{"\n\n"},StringSplitOptions.None);
                var parts=docs[page=="terms"?0:1].Split('\n');
                var content=new DockPanel();
                var parent=(DockPanel)Content;
                var readerCard=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(16),
                    Padding=new Thickness(18,0,18,18),Child=content};
                var reader=new Window{Owner=this,Title=parts[0],WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,FontFamily=NativeTypeface,
                    Width=Math.Min(500,parent.ActualWidth*.92),Height=Math.Min(516,parent.ActualHeight*.78),Content=readerCard};
                var head=new DockPanel{Height=58};
                var close=Btn("×",()=>reader.Close());close.IsCancel=true;
                close.BorderThickness=new Thickness(0);close.Background=Brushes.Transparent;close.Foreground=Ink("#154370");
                close.FontSize=25;close.FontWeight=FontWeights.Normal;close.Width=42;close.MinWidth=42;
                close.Height=42;close.Padding=new Thickness(0);close.Margin=new Thickness(0);
                System.Windows.Automation.AutomationProperties.SetName(close,CashierText("关闭"));
                Add(head,close,Dock.Right);
                head.Children.Add(new TextBlock{Text=parts[0],FontSize=18,FontWeight=FontWeights.Normal,
                    Foreground=Ink("#18324F"),VerticalAlignment=VerticalAlignment.Center});
                Add(content,head,Dock.Top);
                var article=new StackPanel();
                for(int i=1;i<parts.Length;i++){
                    var line=EnterpriseLabel(parts[i],i%2==0?16:15,i%2==0);
                    line.Margin=i%2==0?new Thickness(0,15,0,0):new Thickness(0,3.5,0,1.5);
                    line.LineHeight=i%2==0?20:25.5;
                    line.Foreground=Ink("#18324F");line.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
                    article.Children.Add(line);
                }
                content.Children.Add(new ScrollViewer{Content=article,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
                var shade=new Border{Background=Ink("#70102440")};
                shade.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=parent});
                shade.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=parent});
                var overlay=new Canvas{Height=0,ClipToBounds=false,Children={shade}};
                DockPanel.SetDock(overlay,Dock.Top);
                Panel.SetZIndex(overlay,1000);parent.Children.Insert(0,overlay);
                try{reader.ShowDialog();}
                finally{parent.Children.Remove(overlay);}
            });
            link.BorderThickness=new Thickness(0);link.Background=Brushes.Transparent;link.MinWidth=0;
            link.Padding=path=="terms"?new Thickness(6,2,5,2):new Thickness(5,2,6,2);link.MinHeight=24;
            link.Content=BindDesktopCopy(new TextBlock{TextDecorations=TextDecorations.Underline,Foreground=Ink("#1452A5")},
                TextBlock.TextProperty,()=>EnterpriseAccountText(page=="terms"?"用户协议":"隐私政策"));
            legal.Children.Add(link);
        }
        return legal;
    }
    LinearGradientBrush loginBackdrop;
    Brush LoginBackground(){
        if(loginBackdrop==null){
            loginBackdrop=new LinearGradientBrush(Colors.White,Color.FromRgb(232,242,255),0){
                MappingMode=BrushMappingMode.Absolute
            };
            // The approved 152-degree CSS gradient projects the entire login rectangle onto its axis.
            double angle=152*Math.PI/180;
            double dx=Math.Sin(angle),dy=-Math.Cos(angle);
            Action fit=()=>{
                double length=enterpriseLayout.ActualWidth*dx+enterpriseLayout.ActualHeight*dy;
                if(length>0)loginBackdrop.EndPoint=new Point(dx*length,dy*length);
            };
            enterpriseLayout.SizeChanged+=(sender,args)=>fit();
            fit();
        }
        return loginBackdrop;
    }
    Border LoginField(Control input){
        input.BorderThickness=new Thickness(0);input.Background=Brushes.Transparent;
        input.MinHeight=34;
        var border=new Border{Child=input,MaxWidth=300,HorizontalAlignment=HorizontalAlignment.Left,
            Width=300,Background=Brushes.White,BorderBrush=Ink("#BECFE1"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Margin=new Thickness(0,4,0,12)};
        input.IsKeyboardFocusWithinChanged+=(sender,args)=>border.BorderBrush=Ink(input.IsKeyboardFocusWithin?"#0759c7":"#BECFE1");
        return border;
    }
    internal DockPanel EnterpriseBrand(EnterpriseClient.Item profile,int fontSize){
        var brand=new DockPanel{Margin=new Thickness(0,8,0,12)};
        if(!String.IsNullOrEmpty(profile.logo)){
            try{
                using(var stream=new MemoryStream(Convert.FromBase64String(profile.logo))){
                    var image=new System.Windows.Media.Imaging.BitmapImage();
                    image.BeginInit();
                    image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    image.StreamSource=stream;
                    image.EndInit();
                    Add(brand,new Image{Source=image,Width=40,Height=40,Margin=new Thickness(0,0,8,0)},Dock.Left);
                }
            }catch(FormatException){}catch(NotSupportedException){}
        }
        var name=EnterpriseLabel(profile.company,fontSize,true);
        name.VerticalAlignment=VerticalAlignment.Center;
        name.TextWrapping=TextWrapping.Wrap;
        brand.Children.Add(name);
        return brand;
    }
#if LOCAL_TEST
    Popup previewPopup;
    async Task CaptureEnterpriseReview(FrameworkElement root){
        var room=await enterprise.Send(new{action="chat_new",request_id=Guid.NewGuid().ToString("N")});
        await Conversations(room.chat);
        CapturePreview(root,"chat");
        var pane=(Grid)enterpriseLayout.Children[1];
        var content=(DockPanel)pane.Children[0];
        var bar=(DockPanel)content.Children[0];
        var controls=(StackPanel)bar.Children[0];
        var trigger=controls.Children.OfType<Button>().Last();
        trigger.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var panel=content.Children.OfType<OptimizationPanel>().Single();
        var form=(StackPanel)panel.Child;
        var toolbar=(DockPanel)form.Children[0];
        int i=0;
        foreach(Button tab in ((WrapPanel)toolbar.Children[1]).Children){
            tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(180);
            CapturePreview(root,new[]{"optimization","optimization-system","optimization-feature","saas-quote"}[i++]);
        }
        ((Button)toolbar.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        foreach(string key in new[]{"patent","copyright","trademark","geo","maintenance","query"}){
            await EnterpriseServices(key);
            CapturePreview(root,key=="query"?"lookup":key);
        }
        foreach(string key in new[]{"profile","company","certification","staff","security","nickname","brand"}){
            currentSettingsSection=key;
            await EnterpriseSettings();
            CapturePreview(root,key);
        }
        await EnterpriseBills(BeijingToday(),BeijingToday());
        CapturePreview(root,"wallet");
        var catalog=await enterprise.Send(new{action="chat_list"});
        i=0;
        foreach(var section in catalog.sections.Take(4)){
            var opened=await enterprise.Send(new{action="section_open",section=section.id});
            await Conversations(opened.chat);
            CapturePreview(root,"management-"+i++);
        }
    }
    void CapturePreview(FrameworkElement view,string name){
        view.UpdateLayout();
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        var folder=Environment.GetEnvironmentVariable("ENTERPRISE_CAPTURE_FOLDER")??".";
        using(var file=File.Create(System.IO.Path.Combine(folder,"native-"+name+".png")))encoder.Save(file);
    }
#endif
    readonly List<Button> navigationItems=new List<Button>();
    string currentNavigation;
    void SelectNavigation(string caption){
        currentNavigation=caption;
        HighlightNavigation(caption);
    }
    void HighlightNavigation(string caption){
        foreach(var button in enterpriseTop.Children.OfType<Button>()){
            string route=button.Tag as string;
            if(route!="wallet"&&route!="benefits")continue;
            bool current=route=="wallet"?caption=="钱包与账单":caption==SettingText("企业专属抵扣券");
            button.Background=Ink(current?"#DDEBFC":"#F4F8FE");
            button.Foreground=Ink(current?"#145CC7":"#18324F");
            button.BorderBrush=Ink(current?"#79AFFF":"#C5DAF2");
            button.FontWeight=current?FontWeights.SemiBold:FontWeights.Normal;
        }
        var selected=navigationItems.FirstOrDefault(b=>Equals(b.Tag,caption));
        var section=selected==null?null:selected.Parent as StackPanel;
        bool service=section!=null&&Equals(section.Tag,"企业服务");
        if(service)section.Visibility=Visibility.Visible;
        foreach(var item in navigationItems){
            bool active=String.Equals(item.Tag as string,caption,StringComparison.Ordinal);
            bool parent=service&&Equals(item.Tag,"企业服务");
            if(parent)item.Content=EnterpriseNavigationText("企业服务");
            PaintEnterpriseNavButton(item,active,parent);
            if(item.Parent is StackPanel&&Equals(((StackPanel)item.Parent).Tag,"企业服务")){
                item.Padding=new Thickness(active?22:24,6,10,6);
                var line=item.Content as DockPanel;
                if(line!=null)foreach(var cell in line.Children.OfType<TextBlock>()){
                    cell.FontWeight=active&&cell.Tag is long?FontWeights.Bold:FontWeights.Normal;
                    if(!(cell.Tag is long)&&!Equals(cell.Tag,"service-unit"))cell.Foreground=Ink("#24425F");
                }
            }else if(item.Parent==enterpriseFooter||item.Parent==enterpriseNavigationRoot)
                item.Padding=new Thickness(active?8:10,6,10,6);
            else if(item.Parent is Grid&&((item.Tag as string)??"").StartsWith("conversation:",StringComparison.Ordinal))
                item.Padding=new Thickness(active?22:24,5,32,5);
        }
    }
    Button HeaderAction(Button button){
        button.HorizontalAlignment=HorizontalAlignment.Left;
        button.Background=Brushes.White;
        button.BorderBrush=Ink("#C5D6EB");
        button.BorderThickness=new Thickness(1);
        button.Foreground=Ink("#18324F");
        button.FontSize=BodySize;
        button.Padding=new Thickness(12,4,12,4);
        button.Margin=new Thickness(4,0,4,0);
        button.MinWidth=78;
        button.MinHeight=32;
        button.Height=32;
        return button;
    }
    static void PaintEnterpriseNavButton(Button item,bool active,bool parent=false){
        item.Template=EnterpriseNavFace;
        item.Background=active?Ink("#DCEAFB"):Brushes.Transparent;
        item.Foreground=Ink(active||parent?"#0754B6":"#24425F");
        item.BorderThickness=new Thickness(active?2:0,0,0,0);
        item.BorderBrush=Ink("#1A66CD");
        item.FontWeight=active||parent?FontWeights.Bold:FontWeights.Normal;
    }
    Button Quiet(Button button,bool selected=false){
        button.HorizontalAlignment=HorizontalAlignment.Stretch;
        PaintEnterpriseNavButton(button,selected);
        button.FontSize=BodySize;
        button.HorizontalContentAlignment=HorizontalAlignment.Left;
        button.Margin=new Thickness(6,0,6,0);button.MinHeight=35.5;
        button.Padding=new Thickness(selected?8:10,6,10,6);
        return button;
    }
    string MessageFile(string chat,long seq){
        return MemberMessageFile(account.id,chat,seq);
    }
    static string MemberMessageFile(string member,string chat,long seq){
        var raw=System.Text.Encoding.UTF8.GetBytes(member+"|"+chat+"|"+seq);
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EnterpriseWorkspace","history",BitConverter.ToString(hash.ComputeHash(raw))+".message");
        }
    }
    Task LocalMessage(string chat,EnterpriseClient.Item message){
        return StoreMemberMessage(enterprise,account,chat,message);
    }
    static async Task StoreMemberMessage(EnterpriseClient client,EnterpriseClient.Item member,string chat,EnterpriseClient.Item message,bool restore=true){
        if(!member.localContent||String.IsNullOrEmpty(member.id))return;
        var path=MemberMessageFile(member.id,chat,message.seq);
        if(message.content!=null){
            if(File.Exists(path))return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytes=System.Text.Encoding.UTF8.GetBytes(message.content);
            var encrypted=System.Security.Cryptography.ProtectedData.Protect(bytes,null,System.Security.Cryptography.DataProtectionScope.CurrentUser);
            var tmp=path+"."+Guid.NewGuid().ToString("N");
            File.WriteAllBytes(tmp,encrypted);
            if(!File.Exists(path))File.Move(tmp,path);else File.Delete(tmp);
        }else if(File.Exists(path)){
            var bytes=System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(path),null,System.Security.Cryptography.DataProtectionScope.CurrentUser);
            var text=System.Text.Encoding.UTF8.GetString(bytes);
            if(restore)await client.Send(new{action="chat_restore",chat,seq=message.seq,content=text});
            message.content=text;
        }else message.content="等待来源设备同步";
    }
    internal Func<string,Task> UnifiedConversationRequest;
    Task Conversations(string target){
        return UnifiedConversationRequest==null?RenderEnterpriseConversation(target,null):UnifiedConversationRequest(target);
    }
    async Task<DockPanel> EnterpriseConversationFrame(EnterpriseClient.Item rooms,string target,
        bool guest,bool noMessages,Func<bool> routeCurrent){
        var previousRail=enterpriseSidebar!=null&&enterpriseLayout.Children.Contains(enterpriseSidebar)
            ?enterpriseSidebar.Children.OfType<ScrollViewer>().FirstOrDefault():null;
        double previousOffset=previousRail==null?0:previousRail.VerticalOffset;
        int railSession=enterprise.SessionRevision;
        enterprisePageSurface=null;
        enterpriseLayout.Children.Clear();
        navigationItems.Clear();
        externalRoomLabels.Clear();
        enterpriseNavigationLabels.Clear();
        managementLocaleControls.Clear();
        currentNavigation="conversation:"+target;
        var left=enterpriseNavigationRoot=new StackPanel{Background=Ink("#F1F6FC"),Margin=new Thickness(2,9,2,0)};
        var sidebar=new DockPanel{Width=246,Background=Ink("#F1F6FC")};
        Add(sidebar,new Border{Width=1,Background=Ink("#DCE6F2")},Dock.Right);
        var footer=enterpriseFooter=new StackPanel{Margin=new Thickness(2,0,2,11)};
        Add(sidebar,footer,Dock.Bottom);
        var navigationScroll=new ScrollViewer{Content=left,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
        sidebar.Children.Add(navigationScroll);
        enterpriseSidebar=sidebar;
        Add(enterpriseLayout,sidebar,Dock.Left);
        var chatPane=new Grid();
        var content=new DockPanel();
        enterprisePageSurface=content;
        chatPane.Children.Add(content);
        enterpriseLayout.Children.Add(chatPane);
        FitEnterpriseWorkspace();
        enterpriseTop.Children.Clear();
        enterpriseTop.Visibility=Visibility.Visible;
        var brand=EnterpriseBrand(account,SectionSize);
        var company=brand.Children.OfType<TextBlock>().Single();
        company.TextWrapping=TextWrapping.NoWrap;company.TextTrimming=TextTrimming.CharacterEllipsis;
        company.ToolTip=account.company;
        string companyName=account.company;
        BindDesktopCopy(company,TextBlock.TextProperty,()=>companyName+" · "+EnterpriseAccountText("企业版"));
        brand.Margin=new Thickness(10,0,8,0);company.Foreground=Ink("#18324F");
        var accountMenu=Btn(new[]{account.nickname,account.fullname,account.name,account.maskedEmail,EnterpriseNavigationText("设置管理")}
            .First(label=>!String.IsNullOrWhiteSpace(label)),()=>{});
        accountMenu.MaxWidth=126;
        var accountCaption=new FrameworkElementFactory(typeof(TextBlock));
        accountCaption.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());
        accountCaption.SetValue(TextBlock.TextWrappingProperty,TextWrapping.NoWrap);
        accountCaption.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        accountMenu.ContentTemplate=new DataTemplate{VisualTree=accountCaption};
        accountMenu.ToolTip=accountMenu.Content;
        var logout=new MenuItem();
        BindDesktopCopy(logout,MenuItem.HeaderProperty,()=>EnterpriseNavigationText("退出登录"));
        logout.Click+=async(s,e)=>{
            try{await enterprise.Send(new{action="logout"});}
            catch(Exception){ShowAccountNotice("请求未确认，请检查连接后刷新核对。");}
            finally{LoginForm(false);}
        };
        accountMenu.ContextMenu=new ContextMenu{PlacementTarget=accountMenu,Placement=PlacementMode.Bottom,Items={logout}};
        accountMenu.Click+=(s,e)=>accountMenu.ContextMenu.IsOpen=true;
        Action fitTop=()=>{
            bool compact=enterpriseTop.ActualWidth>0&&Math.Round(enterpriseTop.ActualWidth+enterpriseTop.Margin.Left+enterpriseTop.Margin.Right,6)<=900;
            brand.Margin=new Thickness(compact?6:10,0,8,0);
            accountMenu.Margin=new Thickness(4,0,compact?10:14,0);
        };
        SizeChangedEventHandler fitCompany=(sender,args)=>{if(args.WidthChanged)fitTop();};
        fitTop();
        enterpriseTop.SizeChanged+=fitCompany;
        brand.Unloaded+=(sender,args)=>enterpriseTop.SizeChanged-=fitCompany;
        Add(enterpriseTop,accountMenu,Dock.Right);
        enterpriseGiftEntry=null;
        enterpriseGiftPlan=null;
        Button walletButton=null;
        if(!guest&&account.canReadBills){
            walletButton=CommandButton("钱包",()=>EnterpriseBills(BeijingToday(),BeijingToday()));
            walletButton.MinWidth=50;walletButton.Tag="wallet";
        }
        AddEnterpriseLanguage(enterpriseTop,walletButton);
        if(account.role=="admin"){
            var rights=CommandButton("",()=>OfferWelcomeGift(true));rights.Tag="benefits";
            BindDesktopCopy(rights,ContentControl.ContentProperty,()=>EnterpriseAccountText("我的权益"));
            Add(enterpriseTop,rights,Dock.Right);
        }
        if(walletButton!=null)Add(enterpriseTop,walletButton,Dock.Right);
        if(account.role=="admin"){
            enterpriseGiftEntry=CommandButton(String.Format(SettingText("企业 {0} 抵扣券"),"¥5,000"),()=>OfferWelcomeGift(true));
            enterpriseGiftEntry.Background=Ink("#FFF1DB");enterpriseGiftEntry.Foreground=Ink("#743409");
            enterpriseGiftEntry.BorderBrush=Ink("#D7A35A");enterpriseGiftEntry.FontWeight=FontWeights.Bold;
            enterpriseGiftEntry.Visibility=Visibility.Collapsed;
            Add(enterpriseTop,enterpriseGiftEntry,Dock.Right);
        }
        // Reserve the actual widths of the right-hand controls before trimming the company name.
        enterpriseTop.LastChildFill=true;
        Add(enterpriseTop,brand,Dock.Left);
        if(account.role=="admin")await ReadGiftEntry(account,enterpriseGiftEntry);
        if(!routeCurrent())return null;
        foreach(var action in enterpriseTop.Children.OfType<Button>()){
            action.Template=EnterpriseButtonFace;
            action.Padding=new Thickness(11,4,11,4);
            action.MinHeight=34;action.Height=34;
            if(action!=enterpriseGiftEntry){action.Background=Ink("#F3F7FF");action.Foreground=Ink("#203959");action.BorderBrush=Ink("#C5D7EC");}
            else action.Padding=new Thickness(12,5,12,5);
        }
        if(!guest)left.Children.Add(CommandButton("新建聊天",async()=>{
            var room=await enterprise.Send(new{action="chat_new",request_id=Guid.NewGuid().ToString("N")});
            await Conversations(room.chat);
        },true));
        left.Children.Add(CommandButton("我的应用",EnterpriseMyApplications));
        var services=new StackPanel{Tag="企业服务"};
        var expand=Btn(EnterpriseNavigationText("企业服务"),()=>{});
        expand.Tag="企业服务";
        expand.Click+=(sender,args)=>{
            bool open=services.Visibility!=Visibility.Visible;
            services.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            expand.Content=EnterpriseNavigationText("企业服务");
            expand.Background=Brushes.Transparent;
        };
        left.Children.Add(expand);
        left.Children.Add(services);
        if(account.role=="admin"){
            EnterpriseClient.Item catalog=null;
            try{catalog=await enterprise.Send(new{action="services"});}
            catch(Exception){if(routeCurrent())ShowLocalizedNotice(()=>InvitationText("服务价格暂不可用，点击服务可重试。"));}
            if(!routeCurrent())return null;
            FillEnterpriseServices(services,sidebar,catalog);
        }
        ManagementNavigation(left,rooms.sections,target);
        if(!guest)footer.Children.Add(CommandButton("设置管理",EnterpriseSettings));
        else footer.Children.Add(CommandButton("退出登录",async()=>{
            try{await enterprise.Send(new{action="logout"});}finally{LoginForm(false);}
        }));
        foreach(var group in new[]{left,services,footer}){
            foreach(UIElement child in group.Children){
                var button=child as Button;
                if(button==null)continue;
                if(button.Tag==null)button.Tag=button.Content as string;
                navigationItems.Add(Quiet(button));
                if(group==left&&button!=expand)button.Margin=new Thickness(6,0,6,4);
                if(group==services){
                    button.Padding=new Thickness(24,6,10,6);
                    if(button.Content is DockPanel){
                        button.MinHeight=54.5;
                        button.Margin=new Thickness(6,0,6,0);
                    }
                }
            }
        }
        ApplyEnterpriseNavigationLanguage();
        Action<EnterpriseClient.Item,Panel> appendRoom=(room,parent)=>{
            string key=room.id;
            var managementRoom=Array.Find(rooms.sections??new EnterpriseClient.Item[0],candidate=>candidate.chat==key);
            var link=CommandButton(room.title,()=>Conversations(key));
            TextBlock teamTitle=null;
            if(room.groupChat){
                var titleRow=new StackPanel{Orientation=Orientation.Horizontal};
                var team=EnterpriseLabel("\U0001F465",BodySize);
                team.FontFamily=new FontFamily("Segoe UI Symbol");
                team.Margin=new Thickness(0,0,6,0);
                titleRow.Children.Add(team);
                teamTitle=EnterpriseLabel(room.title,BodySize);
                titleRow.Children.Add(teamTitle);
                System.Windows.Automation.AutomationProperties.SetName(link,(string)link.Content);
                link.Content=titleRow;
            }
            link.HorizontalContentAlignment=HorizontalAlignment.Left;
            link.ToolTip=room.title;
            if(room.external||managementRoom!=null)externalRoomLabels.Add(()=>{
                string caption=managementRoom!=null&&managementRoom.title==room.title?
                    ManagementSectionTitle(rooms.sections,managementRoom):room.title;
                if(room.external)caption=InvitationText("外部")+" · "+caption;
                if(teamTitle!=null)teamTitle.Text=caption;
                else link.Content=caption;
                link.ToolTip=caption;
                System.Windows.Automation.AutomationProperties.SetName(link,caption);
            });
            var menu=new ContextMenu();
            Action<string,Func<Task>> option=(label,execute)=>{
                Func<string> translated=()=>label=="刷新"?EnterpriseAccountText(label):InvitationText(label);
                var item=new MenuItem{Header=translated()};
                menu.Opened+=(s,e)=>item.Header=translated();
                item.Click+=async(s,e)=>{
                    try{await execute();}
                    catch(Exception){ShowLocalizedNotice(()=>EnterpriseAccountText("请求未确认，请检查连接后刷新核对。"));}
                };
                menu.Items.Add(item);
            };
            option(room.pinned==1?"取消置顶":"置顶",async()=>{
                await enterprise.Send(new{action="chat_pin",chat=key,pinned=room.pinned!=1});
                await Conversations(key);
            });
            if(!room.external)option("归入项目",()=>MoveConversation(room,rooms.projects));
            if(room.own)option("重命名",()=>EditChatLabel("chat_rename",key,room.title));
            option("刷新",()=>Conversations(key));
            link.ContextMenu=menu;
            link.Tag="conversation:"+key;
            navigationItems.Add(link);
            parent.Children.Add(Quiet(link,key==target));
        };
        var projectsHeader=new DockPanel{Margin=new Thickness(12,4,6,0),Height=35.5};
        var newProject=Quiet(CommandButton("新建项目",()=>EditChatLabel("project_new",null,"")));
        newProject.Tag="新建项目";navigationItems.Add(newProject);
        Add(projectsHeader,newProject,Dock.Right);
        newProject.Opacity=0;
        projectsHeader.MouseEnter+=(s,e)=>newProject.Opacity=1;
        projectsHeader.MouseLeave+=(s,e)=>newProject.Opacity=newProject.IsKeyboardFocused?1:0;
        newProject.IsKeyboardFocusWithinChanged+=(s,e)=>newProject.Opacity=projectsHeader.IsMouseOver||newProject.IsKeyboardFocused?1:0;
        var projectLabel=EnterpriseLabel("项目",BodySize);
        projectLabel.Tag="项目";enterpriseNavigationLabels.Add(projectLabel);
        projectLabel.VerticalAlignment=VerticalAlignment.Center;
        projectsHeader.Children.Add(projectLabel);
        if(!guest)left.Children.Add(projectsHeader);
        foreach(var project in rooms.projects){
            var group=new StackPanel();
            var item=project;
            var rename=CommandButton("重命名项目",()=>EditChatLabel("project_rename",item.id,item.title));
            rename.Tag="重命名项目";navigationItems.Add(rename);
            group.Children.Add(rename);
            foreach(var room in rooms.chats)if(room.project==item.id)appendRoom(room,group);
            group.Visibility=Array.Exists(rooms.chats,x=>x.id==target&&x.project==item.id)?Visibility.Visible:Visibility.Collapsed;
            var projectButton=Quiet(Btn(item.title,()=>{
                group.Visibility=group.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
            }));
            left.Children.Add(projectButton);
            left.Children.Add(group);
        }
        var historyLabel=EnterpriseLabel("聊天历史",BodySize);
        historyLabel.Tag="聊天历史";enterpriseNavigationLabels.Add(historyLabel);
        historyLabel.Foreground=projectLabel.Foreground=Ink("#24425F");historyLabel.Margin=new Thickness(16,12,0,8);historyLabel.LineHeight=19.5;
        left.Children.Add(historyLabel);
        // A two-line maintenance rate can push the heading below the viewport.
        // Reclaim only existing gaps; keep every button and long-list scrolling intact.
        var topLinks=left.Children.OfType<Button>().Where(b=>b!=expand).Take(2).ToArray();
        Action fitHistory=()=>{
            if(guest||!historyLabel.IsLoaded||navigationScroll.ViewportHeight<=0)return;
            double baseline=historyLabel.TranslatePoint(new Point(),left).Y+historyLabel.ActualHeight+
                9+(12-historyLabel.Margin.Top)+(4-projectsHeader.Margin.Top)+
                topLinks.Sum(b=>4-b.Margin.Bottom);
            double shortage=Math.Ceiling(baseline+2-navigationScroll.ViewportHeight);
            double trim=shortage>0&&shortage<=25+4*topLinks.Length?shortage:0;
            historyLabel.Margin=new Thickness(16,12-Math.Min(12,trim),0,8);
            projectsHeader.Margin=new Thickness(12,4-Math.Min(4,Math.Max(0,trim-12)),6,0);
            left.Margin=new Thickness(2,9-Math.Min(9,Math.Max(0,trim-16)),2,0);
            foreach(var link in topLinks)
                link.Margin=new Thickness(6,0,6,4-Math.Max(0,trim-25)/topLinks.Length);
        };
        historyLabel.Loaded+=(s,e)=>fitHistory();
        if(previousOffset>0){
            RoutedEventHandler restoreRail=null;
            restoreRail=(s,e)=>{
                historyLabel.Loaded-=restoreRail;
                if(enterprise.SessionRevision!=railSession||enterpriseSidebar!=sidebar)return;
                navigationScroll.ScrollToVerticalOffset(previousOffset);
            };
            historyLabel.Loaded+=restoreRail;
        }
        navigationScroll.ScrollChanged+=(s,e)=>{
            if(e.ViewportHeightChange!=0||e.ExtentHeightChange!=0)fitHistory();
        };
        if(Array.Exists(rooms.chats,x=>x.pinned==1)){
            var pinned=EnterpriseLabel("置顶",BodySize,true);
            pinned.Tag="置顶";enterpriseNavigationLabels.Add(pinned);
            left.Children.Add(pinned);
            foreach(var room in rooms.chats)if(room.pinned==1)appendRoom(room,left);
        }
        foreach(var room in rooms.chats){
            if(room.pinned==1)continue;
            if(room.id==target&&noMessages&&String.IsNullOrWhiteSpace(room.project)&&
               !room.groupChat&&!room.external&&(room.title=="新建聊天"||room.title=="新聊天"))continue;
            appendRoom(room,left);
        }
        ApplyEnterpriseNavigationLanguage();
        return content;
    }
    void FillEnterpriseServices(StackPanel services,DockPanel sidebar,EnterpriseClient.Item catalog,
        Func<string,Task> open=null){
        foreach(string code in new[]{"patent","copyright","trademark","geo","maintenance","query"}){
            string key=code;
            string label=key=="query"?"知识产权查询":BusinessName(key);
            var link=Quiet(CommandButton(label,()=>open==null?EnterpriseServices(key):open(key)));
            long price=0;
            bool cycleRate=key=="maintenance";
            var prices=catalog==null?null:cycleRate?catalog.standardCycleRates:catalog.prices;
            bool available=prices!=null&&prices.TryGetValue(key,out price)&&price>0;
            if(available||cycleRate){
                var line=new DockPanel();
                // The shared rail has a variable-width scrollbar. Stretch its row to the remaining width.
                if(open==null){
                    line.Width=Math.Max(0,sidebar.Width-50);
                    sidebar.SizeChanged+=(s,e)=>{if(e.WidthChanged)line.Width=Math.Max(0,sidebar.Width-50);};
                }
                var fee=EnterpriseLabel(cycleRate?CycleRateText(catalog,key,true):
                    "¥"+(price/100m).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+UnitEstimate(catalog,key),12);
                fee.Tag=price;
                fee.Margin=new Thickness(0,2,0,0);fee.Foreground=Ink("#48627D");
                Add(line,fee,Dock.Bottom);
                var unit=EnterpriseLabel("",12);unit.Tag="service-unit";unit.Foreground=Ink("#526A84");
                unit.Margin=new Thickness(0,2,0,2);
                Add(line,unit,Dock.Right);
                line.Children.Add(new TextBlock{Text=label,Tag=label,TextTrimming=TextTrimming.CharacterEllipsis});
                link.Content=line;
                link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            }
            link.Tag=label;
            services.Children.Add(link);
        }
    }
    static void BindFileRelay(FrameworkElement view,string room,Func<bool> current,Func<object,Task<ChatFile>> transfer){
        var relay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        bool closed=false;
        Func<bool> active=()=>!closed&&view.IsLoaded&&current();
        view.Unloaded+=(s,e)=>{closed=true;relay.Stop();};
        Func<object,Task<ChatFile>> send=body=>{
            if(!active())throw new OperationCanceledException();
            return transfer(body);
        };
        relay.Tick+=async(s,e)=>{
            relay.Stop();
            try{
                var pending=await send(new{action="poll",chat=room});
                bool supplied=false;
                foreach(var file in pending.files){
                    if(!active())return;
                    supplied|=await LocalFiles.Supply(room,file.id,file.offset,send);
                }
                relay.Interval=TimeSpan.FromMilliseconds(supplied?100:2000);
            }catch(OperationCanceledException){return;}
            catch(Exception){relay.Interval=TimeSpan.FromSeconds(5);}
            finally{if(active())relay.Start();}
        };
        if(view.IsLoaded)relay.Start();
        else view.Loaded+=(s,e)=>{if(active())relay.Start();};
    }

    async Task RenderEnterpriseConversation(string target,EnterpriseClient.Item unifiedDirectory,int optimizationTab=-1,
                                            EnterpriseClient.Item localSection=null){
        var routeCurrent=BeginEnterpriseNavigation();
        loginFooter(false);
        enterpriseLayout.Height=Double.NaN;
        enterpriseLayout.MaxHeight=Double.PositiveInfinity;enterpriseLayout.VerticalAlignment=VerticalAlignment.Stretch;
        enterpriseLayout.Margin=new Thickness(1,0,1,1);
        enterpriseLayout.Background=Brushes.White;
        enterprisePageLocaleRefresh=null;
        StopEnterpriseScreen();
        var rooms=unifiedDirectory??await enterprise.Send(new{action="chat_list"});
        if(!routeCurrent())return;
        var section=Array.Find(rooms.sections??new EnterpriseClient.Item[0],x=>target!=null&&!x.localOnly&&x.chat==target);
#if UNIFIED
        if(localSection!=null){
            if(unifiedDirectory==null||target!=null||optimizationTab>=0||!LocalManagementGrant(localSection)||
               rooms.sections==null||!rooms.sections.Contains(localSection))throw new UnauthorizedAccessException();
            section=localSection;
        }
        var optimizationThread=optimizationTab>=0?chatThread:null;
        bool directOptimization=optimizationThread!=null;
        var managementDirect=section==null?null:new OptimizationState{Tab=-1};
#else
        if(localSection!=null)throw new UnauthorizedAccessException();
#endif
        if(optimizationTab>=0){
            if(unifiedDirectory==null||optimizationTab>2||section!=null||
               (target!=null&&(rooms.chats==null||!rooms.chats.Any(room=>room.id==target&&!room.external))))throw new UnauthorizedAccessException();
#if UNIFIED
            if(!directOptimization||!UnifiedChatAllowed(optimizationThread)||account.role=="guest"||
               !OptimizationAllowed(optimizationThread,rooms,target,optimizationThread.Unified.Project,
                    optimizationThread.Unified.RoomRevision))throw new UnauthorizedAccessException();
#endif
        }else if(unifiedDirectory!=null&&section==null)throw new UnauthorizedAccessException();
        int slot=section==null?-1:Array.IndexOf(rooms.sections,section);
        bool standardSection=slot>=0&&slot<defaultManagementSections.Length&&section.title==defaultManagementSections[slot];
        var messages=new List<EnterpriseClient.Item>();
        string title=localSection==null?"新聊天":localSection.title;
        bool groupChat=false,external=false,guest=account.role=="guest";
        string nickname=null;
        long cursor=0;
        // Private optimization must not restore or relay the original room's messages.
        if(target!=null&&optimizationTab<0){
            while(true){
                var result=await enterprise.Send(new{action="chat_open",chat=target,after=cursor});
                if(!routeCurrent())return;
                if(result.chat!=target)throw new InvalidDataException();
                title=result.title;
                groupChat=result.groupChat;external=result.external;
                if(optimizationTab>=0&&external)throw new UnauthorizedAccessException();
#if UNIFIED
                if(managementDirect!=null){
                    if(external||groupChat||String.IsNullOrEmpty(result.roomRevision)||
                       section.roomRevision!=null&&section.roomRevision!=result.roomRevision)
                        throw new UnauthorizedAccessException();
                    section.roomRevision=result.roomRevision;
                }
#endif
                nickname=result.aiNickname;
                foreach(var message in result.messages){
#if UNIFIED
                    // A management page can display a previous local record, never relay it.
                    await StoreMemberMessage(enterprise,account,target,message,managementDirect==null);
#else
                    await LocalMessage(target,message);
#endif
                    if(!routeCurrent())return;
                }
                messages.AddRange(result.messages);
                if(!result.more)break;
                if(messages.Count==0||messages[messages.Count-1].seq<=cursor)throw new InvalidDataException();
                cursor=messages[messages.Count-1].seq;
            }
        }
        string mentionName="@"+(String.IsNullOrWhiteSpace(nickname)?DefaultAssistantName:nickname);
        activeAssistantMention=mentionName;
        if(external)ShowLocalizedNotice(()=>InvitationText("外部讨论 · 仅可访问本窗口，AI 由本企业成员唤醒"));
        else if(target!=null && groupChat)ShowLocalizedNotice(()=>String.Format(
            MeetingText("多人讨论 · 输入或点击 {0} 请助手回复"),mentionName));
        activeChat=target;
        if(localSection==null)WatchCalls();
        DockPanel content;
        if(unifiedDirectory!=null){
            // The U1 rail, projects, messages and account controls stay in place.
            enterpriseLayout.Children.Clear();
            content=new DockPanel{Margin=new Thickness(28,20,28,20)};
            enterprisePageSurface=content;
            enterpriseLayout.Children.Add(content);
            SelectNavigation(localSection==null?"conversation:"+target:"local-section:"+localSection.id);
        }else{
            content=await EnterpriseConversationFrame(rooms,target,guest,messages.Count==0,routeCurrent);
            if(content==null||!routeCurrent())return;
        }
        if(localSection==null&&!guest&&(target==null||section==null&&messages.Count==0))HighlightNavigation("新建聊天");
#if UNIFIED
        // A local draft key only. This is never a chat id or an enterprise API argument.
        if(localSection!=null)target=LocalManagementKey(localSection);
        if(directOptimization&&target==null)target="optimization-local-"+optimizationThread.Id.ToString("N");
#endif
        if(target==null){
            string key=guest?"选择受邀会话":"新建聊天或打开历史记录";
            var empty=EnterpriseLabel(InvitationText(key),DialogSize,true);
            content.Children.Add(empty);
            enterprisePageLocaleRefresh=()=>empty.Text=InvitationText(key);
            return;
        }
        var bar=new DockPanel{LastChildFill=true};
        var controls=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,32,22)};
        Add(bar,controls,Dock.Right);
        var heading=EnterpriseLabel(title,PageSize,true);
        heading.TextTrimming=TextTrimming.CharacterEllipsis;heading.Margin=new Thickness(0,0,0,4);heading.Foreground=Ink("#18324F");
        var headingGroup=new DockPanel();
        Add(headingGroup,heading,Dock.Top);
        bar.Children.Add(headingGroup);
        var selected=localSection==null?Array.Find(rooms.chats??new EnterpriseClient.Item[0],x=>x.id==target):null;
        bool defaultChatHeading=selected!=null&&selected.own&&section==null&&messages.Count==0&&
            !groupChat&&!external&&String.IsNullOrWhiteSpace(selected.project)&&
            (title=="新聊天"||title=="新建聊天");
        Button invite=null;
        if(selected!=null && selected.own){
            invite=HeaderAction(Btn(InvitationText("邀请成员"),()=>{}));
            invite.Click+=async (sender,args)=>{
                if(!invite.IsEnabled)return;
                invite.IsEnabled=false;
                try{await InviteMember(target);}
                catch(UnauthorizedAccessException){ShowAccountNotice("会话或权限已变更，请重新登录。");}
                catch(Exception){ShowAccountNotice("请求未确认，请检查连接后刷新核对。");}
                finally{invite.IsEnabled=true;}
            };
            controls.Children.Add(invite);
        }
        var identity=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,14,0,0)};
        var aiCaption=BindDesktopCopy(EnterpriseLabel(""),TextBlock.TextProperty,()=>EnterpriseAccountText("本对话 AI"));
        aiCaption.VerticalAlignment=VerticalAlignment.Center;aiCaption.Foreground=Ink("#526B85");
        aiCaption.Margin=new Thickness(0,4,13,4);
        identity.Children.Add(aiCaption);
        var assistantIdentity=AssistantIdentity(nickname);
        var chatWordmark=assistantIdentity as Image;
        if(chatWordmark!=null){
            // Clip only the built-in handwritten wordmark in chat. Login and nickname settings share the original.
            var logo=(System.Windows.Media.Imaging.BitmapSource)chatWordmark.Source;
            if(logo.PixelWidth==1774&&logo.PixelHeight==887)
                chatWordmark.Source=new System.Windows.Media.Imaging.CroppedBitmap(logo,new Int32Rect(118,92,1554,699));
            chatWordmark.Margin=new Thickness(0);
            chatWordmark.Height=34;
            RenderOptions.SetBitmapScalingMode(chatWordmark,BitmapScalingMode.HighQuality);
        }
        identity.Children.Add(assistantIdentity);
        headingGroup.Children.Add(identity);
        if(standardSection)identity.Visibility=Visibility.Collapsed;
        if(standardSection)controls.Visibility=Visibility.Collapsed;
        Add(content,bar,Dock.Top);
        string pending;
        enterpriseDrafts.TryGetValue(target,out pending);
        var entry=new TextBox{FontSize=BodySize,MinHeight=76,MaxHeight=140,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,
            Text=pending??"",Padding=new Thickness(10),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        entry.BorderThickness=new Thickness(0);
        entry.TextChanged+=(s,e)=>{
            OptimizationState draftView;
            if(enterpriseOptimizationViews.TryGetValue(target,out draftView)){
                var key=Tuple.Create(target,draftView.Tab);
                if(entry.Text.Length>0)enterpriseOptimizationDrafts[key]=entry.Text;
                else enterpriseOptimizationDrafts.Remove(key);
                return;
            }
            if(entry.Text.Length>0)enterpriseDrafts[target]=entry.Text;
            else enterpriseDrafts.Remove(target);
        };
        Button optimization=null;
        Action<bool> layoutOptimization=null;
        optimization=Btn(MeetingText("智能优化"),()=>ShowOptimizationWorkspace(content,optimization,entry,target,null,layoutOptimization));
        if(!external)controls.Children.Add(HeaderAction(optimization));
        string requestId=null,previous=null;
        var stack=new StackPanel();
        var transcriptTranslations=new List<Action>();
        Action<Action> translateTranscript=update=>{transcriptTranslations.Add(update);update();};
        List<Tuple<string,object>> invitation;
        var invitationLabel=EnterpriseLabel("",BodySize,true);
        if(enterpriseInvitationNotices.TryGetValue(target,out invitation))stack.Children.Add(invitationLabel);
        enterprisePageLocaleRefresh=()=>{
            if(invite!=null)invite.Content=InvitationText("邀请成员");
            if(defaultChatHeading)heading.Text=EnterpriseNavigationText("新建聊天");
            if(section!=null&&title==section.title)heading.Text=ManagementSectionTitle(rooms.sections,section)+(standardSection?" AI":"");
            foreach(var update in transcriptTranslations)update();
            if(invitation!=null)invitationLabel.Text=String.Join(" ",invitation.Select(
                item=>String.Format(InvitationText(item.Item1),item.Item2)));
        };
        enterprisePageLocaleRefresh();
        if(section!=null&&!standardSection){
            var assistant=EnterpriseLabel("",BodySize,true);
            translateTranscript(()=>assistant.Text=InvitationText("AI 助手"));
            stack.Children.Add(assistant);
            var suggestion=EnterpriseLabel("",BodySize);
            translateTranscript(()=>suggestion.Text=String.Format(InvitationText(
                "你希望怎样优化「{0}」？可以先说说现在的流程、遇到的问题，或者想新增的功能。"),ManagementSectionTitle(rooms.sections,section)));
            stack.Children.Add(suggestion);
        }
        Func<Task> sendMessage=async ()=>{
            OptimizationState optimizationView;
            bool optimizing=enterpriseOptimizationViews.TryGetValue(target,out optimizationView);
#if UNIFIED
            if(directOptimization||optimizing||managementDirect!=null){
                var direct=optimizing?optimizationView:managementDirect;
                if(direct!=null&&(!String.IsNullOrWhiteSpace(entry.Text)||direct.DirectFiles.Count!=0))
                    await SendCustomerOptimization(optimizationThread,selected,target,direct,entry,stack,section);
                return;
            }
#endif
            if(String.IsNullOrWhiteSpace(entry.Text))return;
            if(!account.localContent){
                ShowLocalizedNotice(()=>InvitationText("当前服务尚未支持本地保存，消息保留在本机。"));
                return;
            }
            string draft=entry.Text;
            string input=draft;
            var sentPage=optimizing?Tuple.Create(target,optimizationView.Tab):null;
            if(groupChat&&!external){
                if(StartsWithAssistantMention(input,mentionName))
                    input=AssistantWireMention+" "+input.Substring(mentionName.Length).TrimStart();
                else if(optimizing&&!StartsWithAssistantMention(input,AssistantWireMention))
                    input=AssistantWireMention+" "+input;
            }
            if(optimizing){
                var area=MeetingText(OptimizationViews[optimizationView.Tab]);
                input+="\n\n"+String.Format(MeetingText("当前优化方向：{0}"),area);
            }
            if(previous!=input){previous=input;requestId=Guid.NewGuid().ToString("N");}
            var service=section!=null||optimizing?"optimization":"chat";
            var message=await enterprise.Send(new{action="chat_share",chat=target,request_id=requestId,content=input,service});
            message.content=input;
            await LocalMessage(target,message);
            EnterpriseClient.Item started=null;
            if(!message.groupChat||message.wakeAI){
                if(message.groupChat)await Task.Delay(750);
                started=await enterprise.Send(new{action="chat_run",chat=target,request_id=requestId,seq=message.seq,service});
            }
            if(activeChat!=target||!entry.IsLoaded)return;
            string sentText=previous;
            previous=null;requestId=null;
            OptimizationState visibleOptimization;
            var visiblePage=enterpriseOptimizationViews.TryGetValue(target,out visibleOptimization)
                ? Tuple.Create(target,visibleOptimization.Tab):null;
            string storedDraft;
            if(sentPage==null){
                if(enterpriseDrafts.TryGetValue(target,out storedDraft)&&storedDraft==draft)enterpriseDrafts.Remove(target);
            }else if(enterpriseOptimizationDrafts.TryGetValue(sentPage,out storedDraft)&&storedDraft==draft){
                enterpriseOptimizationDrafts.Remove(sentPage);
            }
            if(Equals(sentPage,visiblePage)&&entry.Text==draft)entry.Clear();
            if(started!=null && started.state=="queued")
                ShowLocalizedNotice(()=>InvitationText("AI 正在处理上一轮，已排队。"));
            if(started!=null&&started.streamAvailable&&started.chat==target&&!String.IsNullOrEmpty(started.reference)){
                var sender=EnterpriseLabel("",BodySize,true);
                translateTranscript(()=>sender.Text=MeetingText("我"));
                stack.Children.Add(sender);
                stack.Children.Add(EnterpriseLabel(sentText,BodySize));
                var preview=EnterpriseLabel("",BodySize);
                var liveReply=EnterpriseLabel("",BodySize,true);
                translateTranscript(()=>liveReply.Text=InvitationText("AI · 实时回复"));
                stack.Children.Add(liveReply);stack.Children.Add(preview);
                if(started.cancelAvailable&&started.state!="completed"&&started.state!="failed"&&started.state!="cancelled"){
                    var cancel=CommandButton("",async()=>{
                        var result=await enterprise.Send(new{action="chat_cancel",chat=target,reference=started.reference});
                        await Conversations(target);
                        ShowProgressNotice(result.state);
                    });
                    translateTranscript(()=>cancel.Content=InvitationText("停止执行"));
                    stack.Children.Add(cancel);
                }
                await ReadEnterpriseReply(target,started.reference,preview);
                return;
            }
            await Conversations(target);
        };
        var composer=new DockPanel();
        var icons=new DockPanel{LastChildFill=false};
        var attach=ComposerIcon("\uE710",MeetingText("上传附件"));attach.Width=33;attach.Height=24;attach.FontSize=8;attach.Margin=new Thickness(0,0,4,0);
#if UNIFIED
        Func<string[],bool> directFiles=files=>{
            OptimizationState view;
            if(!enterpriseOptimizationViews.TryGetValue(target,out view))view=managementDirect;
            if(view==null)return directOptimization;
            if(view.DirectRequest!=null)return true;
            if(files==null){
                var picker=new Microsoft.Win32.OpenFileDialog{Title="选择本次直连附件",Multiselect=true,
                    CheckFileExists=true,DereferenceLinks=false};
                if(picker.ShowDialog(this)!=true||!entry.IsLoaded)return true;
                files=picker.FileNames;
            }
            Dictionary<string,string> picked;
            try{picked=SnapshotEnterpriseFiles(files.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                                              System.Threading.CancellationToken.None);}
            catch(Exception){ShowAccountNotice("附件无法读取，请重新选择。");return true;}
            foreach(string file in files){
                if(view.DirectFiles.Contains(file,StringComparer.OrdinalIgnoreCase))continue;
                view.DirectFiles.Add(file);
                view.DirectVersions[file]=picked[file];
                var remove=Btn(Path.GetFileName(file)+"  ×",()=>{});
                remove.Tag=file;
                remove.Click+=(s,e)=>{
                    if(view.DirectRequest!=null)return;
                    view.DirectFiles.Remove(file);
                    view.DirectVersions.Remove(file);
                    view.FileList.Children.Remove(remove);
                };
                view.FileList.Children.Add(remove);
            }
            var names=CustomerFileLabels(view.DirectIds,view.DirectFiles);
            foreach(var button in view.FileList.Children.OfType<Button>()){
                var name=names[(string)button.Tag];
                button.Content=name+"  ×";
                System.Windows.Automation.AutomationProperties.SetName(button,"移除 "+name);
            }
            return true;
        };
#endif
        attach.Click+=(s,e)=>{
#if UNIFIED
            if(directFiles(null))return;
#endif
            ShowChatFiles(target,enterprise.Transfer,true,translate:EnterpriseAttachmentText);
        };
        entry.AllowDrop=true;
        entry.PreviewDragOver+=(s,e)=>{
            if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            e.Effects=DragDropEffects.Copy;e.Handled=true;
        };
        entry.PreviewDrop+=(s,e)=>{
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files==null)return;
            e.Handled=true;
#if UNIFIED
            if(directFiles(files))return;
#endif
            ShowChatFiles(target,enterprise.Transfer,true,Array.FindAll(files,File.Exists),EnterpriseAttachmentText);
        };
        DataObject.AddPastingHandler(entry,(sender,args)=>{
            if(args.DataObject.GetDataPresent(DataFormats.UnicodeText))return;
            var files=args.DataObject.GetData(DataFormats.FileDrop) as string[];
            if(files!=null){
                args.CancelCommand();
#if UNIFIED
                if(directFiles(files))return;
#endif
                ShowChatFiles(target,enterprise.Transfer,true,Array.FindAll(files,File.Exists),EnterpriseAttachmentText);
                return;
            }
            if(!Clipboard.ContainsImage())return;
            args.CancelCommand();
#if UNIFIED
            if(directOptimization||managementDirect!=null||enterpriseOptimizationViews.ContainsKey(target)){
                ShowAccountNotice("请从本机选择要发送到客户接口的图片。");
                return;
            }
#endif
            try{
                var image=Clipboard.GetImage();
                if(image==null)return;
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                Directory.CreateDirectory(LocalFiles.Root);
                var file=Path.Combine(LocalFiles.Root,"截图-"+Guid.NewGuid().ToString("N")+".png");
                using(var output=File.Create(file))encoder.Save(output);
                ShowChatFiles(target,enterprise.Transfer,true,new[]{file},EnterpriseAttachmentText);
            }catch(Exception){ShowLocalizedNotice(()=>InvitationText("无法读取截图，请从本地选择图片。"));}
        });
        Add(icons,attach,Dock.Left);
        var screen=Btn(MeetingText("看屏协助"),()=>{});
        ComposerTooltip(screen,MeetingText("看屏协助"));screen.Content="▣ "+MeetingText("看屏协助");
        if(localSection==null)screen.Click+=(s,e)=>ShowEnterpriseScreen(target);
        Add(icons,screen,Dock.Left);
        Button mention=null;
        if(!external){
            Action insertMention=()=>{
                if(!StartsWithAssistantMention(entry.Text,mentionName))entry.Text=mentionName+" "+entry.Text;
                entry.CaretIndex=entry.Text.Length;
                entry.Focus();
            };
            var promptAI=Btn(AssistantWireMention,insertMention);
            promptAI.IsEnabled=groupChat;
            promptAI.MinWidth=73;promptAI.Height=32;
            promptAI.Padding=new Thickness(12,4,12,4);
            promptAI.Margin=new Thickness(4,5,4,3);
            promptAI.Foreground=Ink("#18324F");promptAI.BorderBrush=Ink("#B9CCE3");
            Add(icons,promptAI,Dock.Left);
            mention=Btn("@",insertMention);
            mention.ToolTip=MeetingText("请 AI 结合本窗口讨论回复");
        }
        var send=EnterprisePrimary(MeetingText("发送"),()=>{});
        ComposerTooltip(send,MeetingText("发送"));
        send.Click+=async (s,e)=>{
            send.IsEnabled=false;
            try{await sendMessage();}
            catch(EnterpriseClient.RateLimitedException){ShowAccountNotice("操作频繁，请稍后再试。");}
            catch(EnterpriseClient.ChatBalanceException){ShowAccountNotice("余额不足，已暂停 AI 回复。请充值后重试。");}
            catch(Exception){ShowAccountNotice("发送未确认，请核对聊天记录。");}
            finally{send.IsEnabled=true;}
        };
        var mic=Btn(VoiceCaption(),()=>{});
        ComposerTooltip(mic,MeetingText("语音录入"));
        Func<string> phoneCaption=()=>MeetingText("会议通话");
#if UNIFIED
        if(!groupChat)phoneCaption=PrivateVoiceCaption;
#endif
        var phone=Btn(phoneCaption(),()=>{});
        ComposerTooltip(phone,phoneCaption());
        foreach(var action in new[]{screen,mention,send,mic,phone}){
            if(action==null)continue;
            action.Padding=new Thickness(12,4,12,4);
            action.Template=EnterpriseButtonFace;action.MinHeight=32;action.Height=32;action.MinWidth=0;
            if(action!=send){
                action.Foreground=Ink("#18324F");action.BorderBrush=Ink("#B9CCE3");
                action.Margin=new Thickness(4,5,4,3);
            }
        }
        phone.IsEnabled=!external&&(groupChat||(selected!=null&&selected.own));
        bool dictating=false;
        var stopDictation=BindDictation(entry,mic,send,()=>dictating=false,null,()=>dictating=true);
        phone.Click+=async(s,e)=>{
            if(localSection!=null)return;
            try{
                stopDictation();
                if(groupChat)await StartMeeting(target,entry);
#if UNIFIED
                else if(!external&&selected!=null&&selected.own)
                    ChoosePrivateEnterpriseVoice(null,()=>entry.IsLoaded&&activeChat==target&&routeCurrent());
#else
                else ShowAccountNotice("请在合并版私聊中发起 AI 通话。");
#endif
            }catch(Exception){ShowAccountNotice("请求未确认，请检查连接后刷新核对。");}
        };
        var refreshChat=enterprisePageLocaleRefresh;
        enterprisePageLocaleRefresh=()=>{
            refreshChat();
            optimization.Content=MeetingText("智能优化");
            screen.Content="▣ "+MeetingText("看屏协助");send.Content=MeetingText("发送");
            phone.Content=phoneCaption();
            if(!Equals(mic.Content,"■"))mic.Content=VoiceCaption();
            ComposerTooltip(attach,MeetingText("上传附件"));
            ComposerTooltip(screen,MeetingText("看屏协助"));
            ComposerTooltip(send,MeetingText("发送"));
            ComposerTooltip(mic,MeetingText("语音录入"));
            ComposerTooltip(phone,phoneCaption());
            if(mention!=null)mention.ToolTip=MeetingText("请 AI 结合本窗口讨论回复");
        };
        activeComposer=entry;
        if(meeting!=null&&meeting.chat==target)meetingEntry=entry;
        Add(icons,send,Dock.Right);
        Add(icons,phone,Dock.Right);
        Add(icons,mic,Dock.Right);
        if(mention!=null)Add(icons,mention,Dock.Right);

        Add(composer,icons,Dock.Bottom);
        var field=new Grid();
        field.Children.Add(entry);
        var placeholder=new TextBlock{VerticalAlignment=VerticalAlignment.Top,Foreground=Ink("#687A90"),
            Margin=new Thickness(12),IsHitTestVisible=false};
        Action updatePlaceholder=()=>placeholder.Visibility=entry.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        entry.TextChanged+=(s,e)=>updatePlaceholder();
        updatePlaceholder();
        field.Children.Add(placeholder);
        entry.Background=Brushes.Transparent;
        var resize=new System.Windows.Controls.Primitives.Thumb{Width=12,Height=12,HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,2,2),Cursor=System.Windows.Input.Cursors.SizeNS};
        resize.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'><Grid Background='Transparent'><Path Stroke='#767676' StrokeThickness='0.9' Data='M3.5,10.5 L10.5,3.5 M7.5,10.5 L10.5,7.5'/></Grid></ControlTemplate>");
        resize.DragDelta+=(s,a)=>entry.Height=Math.Max(entry.MinHeight,Math.Min(entry.MaxHeight,entry.ActualHeight+a.VerticalChange));
        field.Children.Add(resize);
        var fieldBox=new Border{Child=field,Background=Brushes.White,BorderBrush=Ink("#BECFE1"),CornerRadius=new CornerRadius(6)};
        composer.Children.Add(fieldBox);
        var prompt=EnterpriseLabel("");prompt.Foreground=Ink("#18324F");
        var inputArea=new DockPanel();
        Add(inputArea,prompt,Dock.Top);
#if UNIFIED
        if(managementDirect!=null){
            Add(inputArea,managementDirect.FileList,Dock.Top);
            entry.Unloaded+=(s,e)=>managementDirect.ClearFiles();
        }
#endif
        inputArea.Children.Add(composer);
        var frame=new Border{Child=inputArea,BorderBrush=Ink("#B9CEE8"),Background=Brushes.White};
        Add(content,frame,Dock.Bottom);
        layoutOptimization=active=>{
            bar.Visibility=active?Visibility.Collapsed:Visibility.Visible;
            bool optimizing=active;
            System.Windows.Input.KeyboardNavigation.SetTabNavigation(composer,optimizing
                ? System.Windows.Input.KeyboardNavigationMode.Local
                : System.Windows.Input.KeyboardNavigationMode.Continue);
            if(optimizing){entry.TabIndex=0;send.TabIndex=1;}
            else{entry.ClearValue(Control.TabIndexProperty);send.ClearValue(Control.TabIndexProperty);}
            bool formMode=active||standardSection;
            prompt.Visibility=formMode?Visibility.Visible:Visibility.Collapsed;
            BindDesktopCopy(prompt,TextBlock.TextProperty,()=>{
                if(optimizing||!standardSection)return EnterpriseAccountText("针对当前页面，你想保留、调整或新增哪些功能？");
                if(enterpriseLanguageIndex==0)return managementPrompts[slot];
                return String.Format(InvitationText("你希望怎样优化「{0}」？可以先说说现在的流程、遇到的问题，或者想新增的功能。"),
                    ManagementSectionTitle(rooms.sections,section));
            });
            active=formMode;
            foreach(UIElement action in icons.Children)
                if(action!=send)action.Visibility=active?Visibility.Collapsed:Visibility.Visible;
#if UNIFIED
            if(managementDirect!=null&&optimizing){
                if(managementDirect.DirectRequest!=null)managementDirect.DirectRequest.Cancel();
                managementDirect.ClearFiles();
            }
            if(directOptimization||managementDirect!=null){
                attach.Visibility=Visibility.Visible;
                ComposerTooltip(attach,"选择本次直连附件");
            }
#endif
            DockPanel.SetDock(send,active?Dock.Left:Dock.Right);
            icons.Margin=active?new Thickness(0,20,0,0):new Thickness(0);
            entry.MinHeight=active?66:84;
            entry.VerticalContentAlignment=VerticalAlignment.Top;
            entry.Padding=active?new Thickness(optimizing?6:7,9,9,9):new Thickness(8,11,10,8);
            frame.HorizontalAlignment=active?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
            frame.Width=active?480:Double.NaN;
            frame.Margin=new Thickness(0);
            frame.Padding=active?new Thickness(0):new Thickness(10,8,6,18);
            placeholder.Margin=active?new Thickness(optimizing?9:8,9,0,0):new Thickness(10,11,10,9);
            placeholder.Foreground=Ink(optimizing?"#757575":"#687A90");
            prompt.Margin=optimizing?new Thickness(0,6,0,5):new Thickness(0,10,0,4);
            send.Padding=new Thickness(13,4,13,4);
            send.Margin=active?new Thickness(0,4,0,4):new Thickness(4,5,4,3);
            frame.BorderThickness=new Thickness(active?0:1);
            frame.CornerRadius=new CornerRadius(16);
            fieldBox.BorderThickness=new Thickness(active?1:0);
            BindDesktopCopy(placeholder,TextBlock.TextProperty,()=>EnterpriseAccountText(active?"输入你的需求":"输入消息"));
            DockPanel.SetDock(frame,active?Dock.Top:Dock.Bottom);
        };
        layoutOptimization(false);
        foreach(var message in messages){
            stack.Children.Add(EnterpriseLabel(message.name,BodySize,true));
            stack.Children.Add(EnterpriseLabel(message.content,BodySize));
        }
        var history=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        history.Loaded+=(s,e)=>history.ScrollToEnd();
        content.Children.Add(history);
#if UNIFIED
        if(optimizationTab>=0){
            enterpriseOptimizationViews[target]=new OptimizationState{Tab=optimizationTab};
            ShowOptimizationWorkspace(content,optimization,entry,target,null,opened=>{
                if(opened)layoutOptimization(true);
                else OpenUnifiedConversations();
            });
        }else
#endif
        if(!external&&enterpriseOptimizationViews.ContainsKey(target))ShowOptimizationWorkspace(content,optimization,entry,target,null,layoutOptimization);
#if UNIFIED
        if(directOptimization||managementDirect!=null)return;
#endif
        if(account.localContent)BindFileRelay(history,target,()=>activeChat==target,enterprise.Transfer);
        if(groupChat){
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
            history.Unloaded+=(s,e)=>timer.Stop();
            timer.Tick+=async(s,e)=>{
                timer.Stop();
                try{
                    if(!send.IsEnabled||!history.IsLoaded)return;
                    var delta=await enterprise.Send(new{action="chat_open",chat=target,after=cursor});
                    if(!history.IsLoaded||activeChat!=target||delta.chat!=target)return;
                    foreach(var item in delta.messages){
                        if(item.seq<=cursor)continue;
                        await LocalMessage(target,item);
                        stack.Children.Add(EnterpriseLabel(item.name,BodySize,true));
                        stack.Children.Add(EnterpriseLabel(item.content,BodySize));
                        cursor=item.seq;
                    }
                    if(delta.pendingSeq>0 && delta.aiAvailable && !String.IsNullOrEmpty(delta.pendingRequest) &&
                       (delta.pendingService=="chat"||delta.pendingService=="optimization")){
                        var resumed=await enterprise.Send(new{action="chat_run",chat=target,request_id=delta.pendingRequest,seq=delta.pendingSeq,service=delta.pendingService});
                        if(resumed.streamAvailable && !resumed.merged && history.IsLoaded && resumed.reference!=null){
                            var reply=EnterpriseLabel("",BodySize);
                            stack.Children.Add(reply);
                            await ReadEnterpriseReply(target,resumed.reference,reply);
                        }
                    }
                }catch(EnterpriseClient.ChatBalanceException){if(history.IsLoaded)ShowAccountNotice("余额不足，已暂停 AI 回复。请充值后重试。");}
                catch(Exception){if(history.IsLoaded)ShowLocalizedNotice(()=>InvitationText("讨论同步中断，请检查连接。"));}
                finally{if(history.IsLoaded&&activeChat==target)timer.Start();}
            };
            timer.Start();
        }
    }
    // StackPanel scrolls by item but normally paints part of the next item at the bottom.
    // Keep that row in the keyboard and scroll order, outside the visible viewport.
    sealed class QuoteRows:StackPanel {
        protected override Size ArrangeOverride(Size size){
            var arranged=base.ArrangeOverride(size);
            for(int i=0;i<Children.Count;i++){
                var child=(FrameworkElement)Children[i];
                var slot=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(child);
                if(slot.Top>0&&slot.Top<size.Height&&slot.Bottom>size.Height){
                    slot.Y=size.Height;
                    child.Arrange(slot);
                    break;
                }
            }
            return arranged;
        }
    }
    static readonly string[] OptimizationViews={"智能优化","新增系统","新增工具","系统报价"};
    static readonly string[] OptimizationPrompts={
        "描述你现在用的功能、遇到的问题和希望达到的效果。",
        "描述新系统要解决的问题、使用人员和主要业务流程。",
        "描述要新增的功能、使用人员和需要接入的业务流程。",
        "系统报价"
    };
    sealed class OptimizationState {
        public int Tab;
#if UNIFIED
        public readonly List<string> DirectFiles=new List<string>();
        public readonly Dictionary<string,string> DirectVersions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string,int> DirectIds=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        public readonly WrapPanel FileList=new WrapPanel();
        public System.Threading.CancellationTokenSource DirectRequest;
        public void ClearFiles(){DirectFiles.Clear();DirectVersions.Clear();DirectIds.Clear();FileList.Children.Clear();}
#endif
    }
    sealed class OptimizationPanel : Border {}

    internal void ShowOptimizationWorkspace(DockPanel content,Button optimization,TextBox entry,string target,
            Func<Task<EnterpriseClient.Item[]>> loadOffers=null,Action<bool> layout=null){
        var existing=content.Children.OfType<OptimizationPanel>().FirstOrDefault();
        if(existing!=null){entry.Focus();return;}
        if(layout!=null)layout(true);
        OptimizationState state;
        if(!enterpriseOptimizationViews.TryGetValue(target,out state))
            enterpriseOptimizationViews[target]=state=new OptimizationState();
        Action loadDraft=()=>{
            string value;
            enterpriseOptimizationDrafts.TryGetValue(Tuple.Create(target,state.Tab),out value);
            entry.Text=value??"";
        };
        loadDraft();
        var panel=new OptimizationPanel{Margin=new Thickness(0,12,0,8),Background=Brushes.White,Focusable=true};
        System.Windows.Input.KeyboardNavigation.SetIsTabStop(panel,false);
        var form=new StackPanel();
        var toolbar=new DockPanel{LastChildFill=true};
        var choices=new WrapPanel();
        var previousLocaleRefresh=enterprisePageLocaleRefresh;
        Action refreshWorkspace=null;
        Action closeWorkspace=()=>{
#if UNIFIED
            if(state.DirectRequest!=null)state.DirectRequest.Cancel();
            state.ClearFiles();
#endif
            enterpriseOptimizationViews.Remove(target);
            string conversationDraft;
            enterpriseDrafts.TryGetValue(target,out conversationDraft);
            entry.Text=conversationDraft??"";
            content.Children.Remove(panel);
            if(layout!=null)layout(false);
            if(enterprisePageLocaleRefresh==refreshWorkspace)enterprisePageLocaleRefresh=previousLocaleRefresh;
            optimization.Focus();
        };
        var close=Btn("×",closeWorkspace);
        panel.PreviewKeyDown+=(sender,args)=>{
            if(args.Key==System.Windows.Input.Key.Escape){args.Handled=true;closeWorkspace();}
        };
        close.Visibility=Visibility.Collapsed;
        System.Windows.Input.KeyEventHandler escape=null;
        escape=(sender,args)=>{
            if(args.Key==System.Windows.Input.Key.Escape){args.Handled=true;closeWorkspace();}
        };
        content.PreviewKeyDown+=escape;
        panel.Unloaded+=(sender,args)=>content.PreviewKeyDown-=escape;
        Add(toolbar,close,Dock.Right);
        toolbar.Children.Add(choices);
        form.Children.Add(toolbar);
        var hint=EnterpriseLabel("",BodySize);
        hint.Margin=new Thickness(0,14,0,0);hint.Foreground=Ink("#18324F");
        hint.TextWrapping=TextWrapping.Wrap;
        form.Children.Add(hint);
#if UNIFIED
        form.Children.Add(state.FileList);
        panel.Unloaded+=(s,e)=>{
            if(state.DirectRequest!=null)state.DirectRequest.Cancel();
            state.ClearFiles();
            form.Children.Remove(state.FileList);
        };
#endif
        var offersContent=new QuoteRows();
        form.Children.Add(new ScrollViewer{Content=offersContent,MaxHeight=140,CanContentScroll=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        panel.Child=form;
        EnterpriseClient.Item[] offers=null;
        bool loading=false,failed=false,canBuy=false;
        var quoteMember=account;
        Func<bool> canBuyQuote=()=>canBuy&&quoteMember!=null&&account!=null&&account.role=="admin"&&
            account.org==quoteMember.org&&account.id==quoteMember.id&&account.grantRevision==quoteMember.grantRevision;
        Action render=null;
        Func<Task> getOffers=async ()=>{
            if(offers!=null||loading)return;
            loading=true;failed=false;render();
            try{
                if(loadOffers==null){
                    var catalog=await enterprise.Send(new{action="services"});
                    offers=catalog.applicationsAvailable==false?null:catalog.applications;
                    canBuy=ServicePurchaseAllowed(catalog);
                }else offers=await loadOffers();
                if(offers==null)failed=true;
            }catch(Exception){failed=true;}
            finally{
                loading=false;
                if(content.Children.Contains(panel))render();
            }
        };
        render=()=>{
            int current=state.Tab;
            hint.Text=MeetingText(OptimizationPrompts[current]);
            hint.FontSize=current==3?PageSize:BodySize;
            hint.FontWeight=current==3?FontWeights.Bold:FontWeights.Normal;
            hint.Margin=current==3?new Thickness(0,12,0,2):new Thickness(0,14,0,0);
            System.Windows.Automation.AutomationProperties.SetName(close,MeetingText("关闭功能优化"));
            foreach(Button tab in choices.Children){
                int index=(int)tab.Tag;
                tab.Content=MeetingText(OptimizationViews[index]);
                tab.Background=index==current?Ink("#185AB8"):Brushes.White;
                tab.BorderBrush=index==current?tab.Background:Ink("#C9DBEF");
                tab.Foreground=index==current?Brushes.White:Ink("#24425F");
            }
            offersContent.Children.Clear();
            if(current<3)return;
            if(loading){offersContent.Children.Add(EnterpriseLabel(MeetingText("加载报价中…"),BodySize));return;}
            if(failed){
#if UNIFIED
                var issue=EnterpriseLabel(WalletCopy("暂未取得有效报价，请重新核对。"),BodySize);
                issue.TextWrapping=TextWrapping.Wrap;
                offersContent.Children.Add(issue);
#endif
                offersContent.Children.Add(CommandButton(EnterpriseAccountText("刷新"),getOffers));
                return;
            }
            if(offers==null||offers.Length==0){
                var empty=EnterpriseLabel(MeetingText("暂无报价"),BodySize);
                empty.Margin=new Thickness(0,14,0,0);empty.Foreground=Ink("#18324F");
                offersContent.Children.Add(empty);
                return;
            }
            foreach(var offer in offers){
                string label=offer.name??offer.subject;
                if(offer.price>0){
                    var amount=Yuan(offer.price);
#if UNIFIED
                    amount+=" ≈ "+ReferenceUsdt(offer.price/100m)+" USDT";
#endif
                    label+=" · "+String.Format(EnterpriseAccountText("{0} / 30 天"),amount);
                }
                else
                    label+=" · "+EnterpriseAccountText(offer.mode=="buyout"?"已买断":"价格待配置");
                var caption=EnterpriseLabel(label,BodySize);
                if(canBuyQuote()&&!offer.active&&offer.price>0&&
                    offer.mode!="buyout"&&!String.IsNullOrWhiteSpace(offer.subject)){
                    // Let the ScrollViewer advance by complete offers, including their action.
                    var group=new StackPanel();
                    var buy=EnterprisePrimary(MeetingText("购买维护"),()=>{
                        if(canBuyQuote()&&panel.IsLoaded&&state.Tab==3&&content.Children.Contains(panel))
                            ServiceDialog("maintenance",offer.price,offer.subject);
                    });
                    System.Windows.Automation.AutomationProperties.SetName(buy,MeetingText("购买维护")+" "+label);
                    group.Children.Add(caption);
                    group.Children.Add(buy);
                    offersContent.Children.Add(group);
                }else offersContent.Children.Add(caption);
            }
        };
        for(int index=0;index<OptimizationViews.Length;index++){
            int selected=index;
            var tab=Btn("",async ()=>{
                if(state.Tab!=selected){
#if UNIFIED
                    if(state.DirectRequest!=null)state.DirectRequest.Cancel();
                    state.ClearFiles();
#endif
                    state.Tab=selected;
                    loadDraft();
                }
                render();
                if(selected>=3)await getOffers();
            });
            tab.Tag=index;
            tab.Template=EnterpriseButtonFace;tab.MinHeight=34;tab.MinWidth=0;tab.Padding=new Thickness(12,0,12,0);tab.Margin=new Thickness(0,0,8,0);
            choices.Children.Add(tab);
        }
        refreshWorkspace=()=>{
            if(previousLocaleRefresh!=null)previousLocaleRefresh();
            render();
        };
        enterprisePageLocaleRefresh=refreshWorkspace;
        DockPanel.SetDock(panel,Dock.Top);
        content.Children.Insert(Math.Min(1,content.Children.Count),panel);
        render();
        panel.Loaded+=async(s,e)=>{if(state.Tab>=3)await getOffers();};
        panel.Focus();
    }
    async Task ReadEnterpriseReply(string chat,string reference,TextBlock preview){
        try{
            var terminal=await enterprise.ReadReply(chat,reference,delta=>{
                if(activeChat!=chat||!preview.IsLoaded)return false;
                preview.Text+=delta;
                return true;
            });
            if(terminal!=null&&activeChat==chat&&preview.IsLoaded){
                await Conversations(chat);
                if(terminal!="completed")ShowProgressNotice(terminal);
            }
        }catch(Exception){
            if(activeChat==chat&&preview.IsLoaded)
                ShowLocalizedNotice(()=>InvitationText("实时回复中断，可刷新查看已保存结果。"));
        }
    }
    async Task ShowEnterpriseProgress(string chat){
        var result=await enterprise.Send(new{action="chat_progress",chat});
        if(result.chat!=chat)throw new InvalidDataException();
        var body=AccountPage("本对话任务进度");
        var labels=new List<Action>();
        var introduction=EnterpriseLabel("",BodySize);
        body.Children.Add(introduction);
        labels.Add(()=>introduction.Text=InvitationText("查看这条对话发起的任务进度，以及需要你确认的操作。"));
        foreach(var approval in result.approvals??new EnterpriseClient.Item[0]){
            string action=ApprovalKind(approval.kind);
            if(action==null)continue;
            var caption=EnterpriseLabel("",SectionSize,true);
            body.Children.Add(caption);
            labels.Add(()=>caption.Text=InvitationText("待确认")+" · "+InvitationText(action));
            body.Children.Add(EnterpriseLabel(approval.summary,BodySize));
            var buttons=new WrapPanel();
            foreach(string value in new[]{"approve","deny"}){
                string decision=value;
                var button=CommandButton("",async()=>{
                    await enterprise.Send(new{action="chat_approval_decide",chat,approval.reference,approval.action_id,decision});
                    await ShowEnterpriseProgress(chat);
                    ShowLocalizedNotice(()=>InvitationText(decision=="approve"?"已记录确认。":"已记录拒绝。"));
                });
                labels.Add(()=>{
                    var label=decision=="approve"?InvitationText("确认"):MeetingText("拒绝");
                    button.Content=label;
                    System.Windows.Automation.AutomationProperties.SetName(button,label+" · "+InvitationText(action));
                });
                buttons.Children.Add(button);
            }
            body.Children.Add(buttons);
        }
        foreach(var item in result.progress){
            var progress=EnterpriseLabel("",BodySize);
            body.Children.Add(progress);
            labels.Add(()=>progress.Text=ProgressState(item.state)+" · "+item.summary+" · "+ServiceDate(item.updated));
        }
        if(result.progress.Length==0){
            var empty=EnterpriseLabel("",BodySize);
            body.Children.Add(empty);
            labels.Add(()=>empty.Text=InvitationText("这条对话暂无任务进度。"));
        }
        LocalizeAccountPage(body,labels,()=>InvitationText("本对话任务进度"));
    }
    static string ApprovalKind(string kind){
        switch(kind){
            case "payment":return "支付";
            case "publish":return "发布";
            case "submit":return "正式提交";
            case "delete":return "删除";
            default:return null;
        }
    }
    void ShowProgressNotice(string state){
        ShowLocalizedNotice(()=>ProgressState(state));
    }
    string ProgressState(string state){
        switch(state){
            case "running":return InvitationText("执行中");
            case "queued":
            case "waiting":return InvitationText("等待处理");
            case "completed":return InvitationText("已完成");
            case "failed":return InvitationText("失败");
            case "cancelled":return InvitationText("已取消");
            default:return CashierText("状态待核");
        }
    }
    async Task EditChatLabel(string action,string key,string value){
        var title=EnterpriseChatLabel(action,value);
        if(title==null)return;
        await enterprise.Send(new{action,chat=key,project=key,title});
        await Conversations(activeChat);
    }
    string EnterpriseChatLabel(string action,string value){
        var form=new StackPanel{Margin=new Thickness(20)};
        var popup=new Window{FontFamily=NativeTypeface,Owner=this,FontSize=BodySize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Language=Language,FlowDirection=Language.IetfLanguageTag=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight,
            Title=InvitationText(action=="chat_rename"?"聊天名称":"项目名称"),Content=form,Width=380,SizeToContent=SizeToContent.Height};
        var field=new TextBox{Text=value,MaxLength=100,MaxWidth=300,HorizontalAlignment=HorizontalAlignment.Left,Width=300,Padding=new Thickness(8)};
        System.Windows.Automation.AutomationProperties.SetName(field,popup.Title);
        form.Children.Add(field);
        var ok=EnterprisePrimary(SettingText("保存"),()=>{if(field.Text.Trim()!="")popup.DialogResult=true;});
        ok.IsDefault=true;form.Children.Add(ok);
        popup.Loaded+=(s,e)=>{field.Focus();field.SelectAll();};
        return popup.ShowDialog()==true?field.Text.Trim():null;
    }
    async Task MoveConversation(EnterpriseClient.Item room,EnterpriseClient.Item[] projects){
        var form=new StackPanel{Margin=new Thickness(20)};
        var popup=new Window{FontFamily=NativeTypeface,Owner=this,FontSize=BodySize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Language=Language,FlowDirection=Language.IetfLanguageTag=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight,
            Title=InvitationText("归入项目"),Content=form,Width=390,SizeToContent=SizeToContent.Height};
        var choices=new ComboBox{MinHeight=38,Width=300,HorizontalAlignment=HorizontalAlignment.Left};
        System.Windows.Automation.AutomationProperties.SetName(choices,popup.Title);
        choices.Items.Add(InvitationText("不归入项目"));
        foreach(var project in projects)choices.Items.Add(project.title);
        choices.Items.Add(EnterpriseNavigationText("新建项目"));
        var name=new TextBox{Padding=new Thickness(8),MaxLength=100,Width=300,HorizontalAlignment=HorizontalAlignment.Left};
        System.Windows.Automation.AutomationProperties.SetName(name,InvitationText("项目名称"));
        choices.SelectionChanged+=(s,e)=>name.Visibility=choices.SelectedIndex==projects.Length+1?Visibility.Visible:Visibility.Collapsed;
        choices.SelectedIndex=projects.Length==0?1:Array.FindIndex(projects,p=>p.id==room.project)+1;
        form.Children.Add(choices);form.Children.Add(name);
        form.Children.Add(EnterpriseLabel(InvitationText("归入项目只调整个人分类，聊天成员和历史权限保持原设置。"),BodySize));
        form.Children.Add(EnterprisePrimary(SettingText("保存"),()=>{if(choices.SelectedIndex<=projects.Length||name.Text.Trim()!="")popup.DialogResult=true;}));
        if(popup.ShowDialog()!=true)return;
        int index=choices.SelectedIndex;
        string destination=null;
        if(index>projects.Length)destination=(await enterprise.Send(new{action="project_new",title=name.Text.Trim()})).id;
        else if(index>0)destination=projects[index-1].id;
        await enterprise.Send(new{action="chat_move",chat=room.id,project=destination});
        await Conversations(room.id);
    }
    static readonly string[][] enterpriseInvitationRows=Read("enterprise.invitation.locales").Replace("\r","")
        .Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>line.Split('|')).ToArray();
    string InvitationText(string text){return EnterpriseLocaleText(enterpriseInvitationRows,text);}
    async Task InviteMember(string target){
        var host=enterpriseLayout.Children.OfType<Grid>().LastOrDefault();
        await InviteInConversation(target,enterprise,account,host,()=>activeChat==target,()=>Conversations(target),ShowLocalizedNotice);
    }
    async Task InviteInConversation(string target,EnterpriseClient client,EnterpriseClient.Item actor,Grid host,
            Func<bool> isCurrent,Func<Task> refresh,Action<Func<string>> notice,Func<Task<string>> createOnConfirm=null){
        if(host==null||!isCurrent())return;
        var people=await client.Send(new{action="directory"});
        if(!isCurrent())return;
        var joined=new HashSet<string>(StringComparer.Ordinal);
        if(target!=null){
            var conversation=await client.Send(new{action="chat_open",chat=target,after=0});
            if(conversation.chat!=target||conversation.memberIds==null)throw new UnauthorizedAccessException();
            joined.UnionWith(conversation.memberIds);
        }else if(createOnConfirm==null)throw new InvalidOperationException();
        var selections=new Dictionary<CheckBox,EnterpriseClient.Item>();
        var all=new CheckBox{Content=InvitationText("允许查看此窗口的全部共享历史"),Margin=new Thickness(4,14,4,14)};
        if(!isCurrent()||host.Children.OfType<Border>().Any(x=>Equals(x.Tag,"invite")))return;
        var form=new StackPanel{Margin=new Thickness(18),
            FlowDirection=Language.IetfLanguageTag=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight};
        var panel=new Border{Child=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            Tag="invite",Width=345,HorizontalAlignment=HorizontalAlignment.Right,Background=Brushes.White,
            BorderBrush=Ink("#C7D9ED"),BorderThickness=new Thickness(1,0,0,0)};
        var shadow=new Border{Width=345,HorizontalAlignment=HorizontalAlignment.Right,IsHitTestVisible=false,
            Background=Brushes.White,Effect=new System.Windows.Media.Effects.DropShadowEffect{
                BlurRadius=24,Direction=180,ShadowDepth=8,Opacity=.125,Color=Color.FromRgb(24,50,79)}};
        var done=new TaskCompletionSource<bool>();
        var bar=new DockPanel();
        var closeInvite=Btn("×",()=>done.TrySetResult(false));
        closeInvite.ToolTip=CashierText("关闭");
        System.Windows.Automation.AutomationProperties.SetName(closeInvite,CashierText("关闭"));
        closeInvite.BorderThickness=new Thickness(0);closeInvite.Padding=new Thickness(0);
        closeInvite.Height=closeInvite.MinHeight=30;closeInvite.Width=closeInvite.MinWidth=32;
        closeInvite.Margin=new Thickness(0);closeInvite.FontSize=18;closeInvite.Foreground=Ink("#18324F");
        Add(bar,closeInvite,Dock.Right);
        var inviteLabel=EnterpriseLabel(InvitationText("邀请成员"),SectionSize,true);
        inviteLabel.Margin=new Thickness(0);bar.Children.Add(inviteLabel);
        form.Children.Add(bar);
        var tabs=new WrapPanel{Margin=new Thickness(0,1,0,0)};
        var staffTab=Btn(InvitationText("本企业成员"),()=>{});
        var externalTab=Btn(enterpriseLanguageIndex==0?"外部专家":InvitationText("外部成员注册邮箱"),()=>{});
        foreach(var tab in new[]{staffTab,externalTab}){
            tab.Height=tab.MinHeight=32;tab.Margin=new Thickness(0,0,8,0);tab.Padding=new Thickness(12,3,12,3);
        }
        tabs.Children.Add(staffTab);tabs.Children.Add(externalTab);form.Children.Add(tabs);
        var listHint=EnterpriseLabel(enterpriseLanguageIndex==0?"仅列出未加入这条对话的成员。":InvitationText("本企业成员"));
        listHint.Foreground=Ink("#18324F");listHint.Margin=new Thickness(0,14,0,16);
        form.Children.Add(listHint);
        var mode=new CheckBox{Content=InvitationText("管理已加入成员"),Margin=new Thickness(4,5,4,5),
            Visibility=joined.Any(id=>id!=actor.id)?Visibility.Visible:Visibility.Collapsed};
        form.Children.Add(mode);
        var roster=new StackPanel();
        var rosterFrame=new ScrollViewer{Content=roster,MaxHeight=236,Margin=new Thickness(0,10,0,9),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        rosterFrame.ScrollChanged+=(s,e)=>{
            // The approved list has a separate bottom edge. Keep the total space
            // below a fully visible list unchanged when that edge is included.
            double bottom=selections.Count>0&&rosterFrame.ScrollableHeight==0?8:9;
            if(rosterFrame.Margin.Bottom!=bottom)rosterFrame.Margin=new Thickness(0,10,0,bottom);
        };
        form.Children.Add(rosterFrame);
        // Resolve against the whole directory so moving a member between tabs keeps the same label.
        var directory=people.members??new EnterpriseClient.Item[0];
        var inviteNames=directory.Select(p=>new EnterpriseClient.Item{id=p.id,name=p.fullname??p.name}).ToArray();
        Action showRoster=()=>{
            selections.Clear();roster.Children.Clear();
            for(int index=0;index<directory.Length;index++){
                var person=directory[index];
                if(person.id==actor.id||joined.Contains(person.id)!=(mode.IsChecked==true))continue;
                var row=new DockPanel{SnapsToDevicePixels=false};
                string displayName=MeetingSpeakerName(inviteNames[index],inviteNames);
                string label=String.Join(" · ",new[]{person.nickname,displayName,person.maskedEmail}
                    .Where(value=>!String.IsNullOrWhiteSpace(value)));
                var select=InviteSelection(label);
                selections.Add(select,person);
                row.Children.Add(select);
                var card=new StackPanel{Margin=new Thickness(8,8,8,2)};
                card.Children.Add(EnterpriseLabel(SettingText("昵称")+" "+(String.IsNullOrWhiteSpace(person.nickname)?"—":person.nickname),BodySize,true));
                card.Children.Add(EnterpriseLabel(SettingText("姓名")+" "+displayName));
                var emailLabel=EnterpriseLabel(String.IsNullOrWhiteSpace(person.maskedEmail)?"—":person.maskedEmail,12);
                emailLabel.Foreground=Ink("#506783");card.Children.Add(emailLabel);
                foreach(TextBlock text in card.Children)text.Margin=new Thickness(4,1,4,1);
                select.Content=card;
                var frame=new Border{Child=row,BorderBrush=Ink("#DCE6F2"),
                    BorderThickness=new Thickness(1,1,1,0),MinHeight=70,SnapsToDevicePixels=true};
                if(roster.Children.Count>0){
                    var layers=new Grid();
                    frame.Child=null;
                    frame.BorderThickness=new Thickness(1,0,1,0);
                    row.Margin=new Thickness(0,1,0,0);
                    layers.Children.Add(row);
                    layers.Children.Add(new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,
                        Background=Ink("#E5EDF6"),IsHitTestVisible=false});
                    frame.Child=layers;
                }
                roster.Children.Add(frame);
            }
            if(roster.Children.Count!=0){
                var firstRow=(Border)roster.Children[0];
                var lastRow=(Border)roster.Children[roster.Children.Count-1];
                firstRow.CornerRadius=new CornerRadius(8,8,0,0);
                lastRow.CornerRadius=firstRow==lastRow?new CornerRadius(8):new CornerRadius(0,0,8,8);
                lastRow.BorderThickness=firstRow==lastRow?new Thickness(1):new Thickness(1,0,1,1);
                lastRow.MinHeight+=1;
                lastRow.Padding=new Thickness(0,0,0,1);
            }
            if(selections.Count==0)roster.Children.Add(EnterpriseLabel(
                InvitationText(mode.IsChecked==true?"暂无已加入员工。":"暂无可邀请员工。"),BodySize));
        };
        showRoster();
        var externalTitle=EnterpriseLabel(InvitationText("外部成员注册邮箱"),BodySize,true);
        form.Children.Add(externalTitle);
        var emailRows=new StackPanel();
        var emails=new List<TextBox>();
        var removeEmailButtons=new List<Button>();
        Action addEmail=null;
        addEmail=()=>{
            all.IsChecked=false;
            var row=new DockPanel();
            var email=new TextBox{MinHeight=34,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,3,0,3)};
            emails.Add(email);
            System.Windows.Automation.AutomationProperties.SetName(email,InvitationText("注册邮箱"));
            Button remove=null;
            remove=Btn("−",()=>{
                if(emails.Count==1)return;
                all.IsChecked=false;
                email.Clear();
                emails.Remove(email);emailRows.Children.Remove(row);
                removeEmailButtons.Remove(remove);
                foreach(var button in removeEmailButtons)button.IsEnabled=emails.Count>1;
            });
            removeEmailButtons.Add(remove);
            foreach(var button in removeEmailButtons)button.IsEnabled=emails.Count>1;
            var add=Btn("+",()=>{addEmail();emails.Last().Focus();});
            System.Windows.Automation.AutomationProperties.SetName(remove,InvitationText("移除邮箱输入框"));
            System.Windows.Automation.AutomationProperties.SetName(add,InvitationText("添加邮箱输入框"));
            Add(row,remove,Dock.Right);
            Add(row,add,Dock.Right);
            row.Children.Add(email);
            emailRows.Children.Add(row);
        };
        addEmail();
        var emailPanel=new DockPanel();
        emailPanel.Children.Add(new ScrollViewer{Content=emailRows,MaxHeight=133,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        form.Children.Add(emailPanel);
        all.Visibility=Visibility.Collapsed;
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
        form.Children.Add(actions);
        var note=EnterpriseLabel(InvitationText("默认可查看邀请生效后发送的消息，即使稍后才打开。外部成员只获邀访问这条对话。"),BodySize);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,-2,0,13);note.Foreground=Ink("#475E78");
        var visibilityNote=note.Text;
        form.Children.Add(note);
        // Keep the join action anchored when the optional history permission appears.
        form.Children.Add(all);
        bool outsideTab=false;
        string[] externalRecipients=new string[0];
        Func<bool> hasSelection=()=>outsideTab?emails.Any(email=>!String.IsNullOrWhiteSpace(email.Text)):
            selections.Keys.Any(check=>check.IsChecked==true);
        var invalidEmailNote=InvitationText("请选择员工或填写注册邮箱。");
        var confirm=EnterprisePrimary(InvitationText("邀请"),()=>{
            if(!hasSelection()){
                note.Text=invalidEmailNote;return;
            }
            if(outsideTab){
                var addresses=emails.Select(email=>email.Text.Trim()).Where(address=>address.Length>0).ToArray();
                if(addresses.Any(address=>!System.Text.RegularExpressions.Regex.IsMatch(address,
                    @"\A[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*\z"))){
                    note.Text=enterpriseLanguageIndex==0?"请填写每一行有效的注册邮箱。":invalidEmailNote;
                    return;
                }
                if(addresses.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=addresses.Length){
                    note.Text=enterpriseLanguageIndex==0?"有重复邮箱，请去掉重复项。":invalidEmailNote;
                    return;
                }
                externalRecipients=addresses;
            }
            done.TrySetResult(true);
        });
        var normal=enterpriseLanguageIndex==0?"加入对话":InvitationText("邀请");
        Action updateSelection=()=>{
            confirm.IsEnabled=hasSelection();
            all.IsEnabled=target!=null&&(outsideTab||mode.IsChecked!=true);
            bool visible=confirm.IsEnabled&&all.IsEnabled;
            if(!visible)all.IsChecked=false;
            all.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        };
        Action<bool> switchTab=outside=>{
            if(outsideTab!=outside)all.IsChecked=false;
            outsideTab=outside;
            staffTab.Background=outside?Brushes.White:Ink("#145CC7");staffTab.Foreground=outside?Ink("#145CC7"):Brushes.White;
            externalTab.Background=outside?Ink("#145CC7"):Brushes.White;externalTab.Foreground=outside?Brushes.White:Ink("#145CC7");
            staffTab.BorderBrush=outside?Ink("#B9CCE3"):staffTab.Background;
            externalTab.BorderBrush=outside?externalTab.Background:Ink("#B9CCE3");
            note.Text=outside||enterpriseLanguageIndex!=0?visibilityNote:"默认可查看邀请生效后发送的消息。";
            listHint.Visibility=rosterFrame.Visibility=outside?Visibility.Collapsed:Visibility.Visible;
            externalTitle.Visibility=emailPanel.Visibility=outside?Visibility.Visible:Visibility.Collapsed;
            confirm.Template=!outside&&mode.IsChecked!=true?InviteMemberFace:EnterpriseButtonFace;
            confirm.Content=outside&&enterpriseLanguageIndex==0?"发送邀请":
                !outside&&mode.IsChecked==true?InvitationText("移除成员"):normal;
            updateSelection();
        };
        staffTab.Click+=(s,e)=>switchTab(false);externalTab.Click+=(s,e)=>switchTab(true);
        RoutedEventHandler updateMemberSelection=(s,e)=>{
            var check=e.OriginalSource as CheckBox;
            if(check!=null&&selections.ContainsKey(check)){
                all.IsChecked=false;
                updateSelection();
            }
        };
        form.AddHandler(CheckBox.CheckedEvent,updateMemberSelection);
        form.AddHandler(CheckBox.UncheckedEvent,updateMemberSelection);
        form.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((s,e)=>{
            var email=e.OriginalSource as TextBox;
            if(email!=null&&emails.Contains(email)){
                all.IsChecked=false;
                if(outsideTab)note.Text=visibilityNote;
                updateSelection();
            }
        }));
        switchTab(false);confirm.Content=normal;updateSelection();
        mode.Checked+= (s,e)=>{all.IsChecked=false;showRoster();switchTab(outsideTab);};
        mode.Unchecked+=(s,e)=>{all.IsChecked=false;showRoster();switchTab(outsideTab);};
        actions.Margin=new Thickness(-4,0,0,0);
        actions.Children.Add(confirm);
        var historyHeading=EnterpriseLabel(enterpriseLanguageIndex==0?"邀请历史":InvitationText("邀请成员"),SectionSize,true);
        historyHeading.Margin=new Thickness(0,4,0,0);form.Children.Add(historyHeading);
        List<Tuple<string,object>> events;
        if(target!=null&&enterpriseInvitationNotices.TryGetValue(target,out events)){
            foreach(var item in events)form.Children.Add(EnterpriseLabel(String.Format(InvitationText(item.Item1),item.Item2)));
        }else if(enterpriseLanguageIndex==0){
            var noEvents=EnterpriseLabel("暂无邀请记录");noEvents.Margin=new Thickness(0,0,0,0);
            noEvents.Foreground=Ink("#18324F");form.Children.Add(noEvents);
        }
        panel.Unloaded+=(s,e)=>done.TrySetResult(false);
        panel.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)done.TrySetResult(false);};
        var conversationSurface=host.Children.OfType<DockPanel>().FirstOrDefault();
        var priorHeight=conversationSurface==null?Double.NaN:conversationSurface.Height;
        var priorAlignment=conversationSurface==null?VerticalAlignment.Stretch:conversationSurface.VerticalAlignment;
        Action fitConversation=()=>{
            if(conversationSurface!=null)conversationSurface.Height=Math.Max(0,Math.Min(480,host.ActualHeight-
                conversationSurface.Margin.Top-conversationSurface.Margin.Bottom));
        };
        SizeChangedEventHandler fitOnResize=(s,a)=>fitConversation();
        if(conversationSurface!=null){
            conversationSurface.VerticalAlignment=VerticalAlignment.Top;
            fitConversation();host.SizeChanged+=fitOnResize;
        }
        host.Children.Add(shadow);host.Children.Add(panel);
        closeInvite.Focus();
        bool confirmed=await done.Task;
        host.Children.Remove(panel);host.Children.Remove(shadow);
        if(conversationSurface!=null){
            host.SizeChanged-=fitOnResize;
            conversationSurface.Height=priorHeight;conversationSurface.VerticalAlignment=priorAlignment;
        }
        if(!confirmed||!isCurrent()||!host.IsLoaded)return;
        bool revoke=!outsideTab&&mode.IsChecked==true;
        if(target==null){
            // For a new chat, opening or dismissing the picker only reads the directory.
            if(revoke||!hasSelection()||(outsideTab&&externalRecipients.Length==0))return;
            if(!outsideTab&&selections.Any(p=>p.Key.IsChecked==true&&String.IsNullOrWhiteSpace(p.Value.id)))
                throw new InvalidDataException();
            target=await createOnConfirm();
            if(String.IsNullOrEmpty(target)||!isCurrent()||!host.IsLoaded)return;
        }
        var action=revoke?"chat_revoke":"chat_invite";
        string history=all.IsChecked==true?"all":"new";
        var applied=new List<string>();
        int failures=0,externalInvitations=0;
        foreach(var selection in selections.Where(item=>!outsideTab&&item.Key.IsChecked==true)){
            try{
                if(!isCurrent())return;
                var result=await client.Send(new{action,chat=target,member=selection.Value.id,history});
                if(result.changed)applied.Add(String.IsNullOrWhiteSpace(selection.Value.nickname)?
                    selection.Value.fullname??selection.Value.name:selection.Value.nickname);
            }catch(Exception){failures++;}
        }
        foreach(var email in externalRecipients){
            try{
                if(!isCurrent())return;
                var result=await client.Send(new{action,chat=target,email,history});
                if(result.unavailable)failures++;
                else if(result.changed)externalInvitations++;
            }catch(Exception){failures++;}
        }
        var updates=new List<Tuple<string,object>>();
        if(applied.Count>0)updates.Add(Tuple.Create(revoke?"{0} 已移出对话。":"{0} 已加入对话。",
            (object)String.Join(", ",applied)));
        if(externalInvitations>0)updates.Add(Tuple.Create(revoke?"{0} 个外部成员已移除。":
            "已邀请 {0} 个外部成员。",(object)externalInvitations));
        if(!isCurrent())return;
        if(updates.Count>0)enterpriseInvitationNotices[target]=updates;
        await refresh();
        if(failures>0)notice(()=>String.Format(
            InvitationText("{0} 项未完成，请核对注册邮箱或成员状态。"),failures));
        else if(updates.Count==0)notice(()=>InvitationText("成员权限未改变。"));
    }
    static CheckBox InviteSelection(string label){
        // The member profile and the circle form one native check box, just like
        // the single label in the approved view. A click cannot toggle twice.
        var selection=new CheckBox{HorizontalAlignment=HorizontalAlignment.Stretch,
            VerticalAlignment=VerticalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand};
        var line=new FrameworkElementFactory(typeof(DockPanel),"MemberRow");
        line.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var slot=new FrameworkElementFactory(typeof(Border));
        slot.SetValue(DockPanel.DockProperty,Dock.Right);
        slot.SetValue(FrameworkElement.WidthProperty,26.0);
        slot.SetValue(FrameworkElement.HeightProperty,26.0);
        slot.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,8,0));
        slot.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        line.AppendChild(slot);
        System.Windows.Automation.AutomationProperties.SetName(selection,label);
        var ring=new FrameworkElementFactory(typeof(Border),"MemberRing");
        ring.SetValue(Border.WidthProperty,18.0);
        ring.SetValue(Border.HeightProperty,18.0);
        ring.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
        ring.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        ring.SetValue(Border.BorderBrushProperty,Ink("#7C9BBD"));
        ring.SetValue(Border.BackgroundProperty,Brushes.White);
        var tick=new FrameworkElementFactory(typeof(TextBlock),"MemberTick");
        tick.SetValue(TextBlock.TextProperty,"\u2713");
        tick.SetValue(TextBlock.FontFamilyProperty,new System.Windows.Media.FontFamily("Segoe UI Symbol"));
        tick.SetValue(TextBlock.FontSizeProperty,12.0);
        tick.SetValue(TextBlock.ForegroundProperty,Brushes.White);
        tick.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        tick.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        tick.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
        ring.AppendChild(tick);
        slot.AppendChild(ring);
        var profile=new FrameworkElementFactory(typeof(ContentPresenter));
        profile.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(ContentControl.ContentProperty));
        line.AppendChild(profile);
        var shape=new ControlTemplate(typeof(CheckBox)){VisualTree=line};
        var checkedState=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
        checkedState.Setters.Add(new Setter(Border.BackgroundProperty,Ink("#125BC5"),"MemberRing"));
        checkedState.Setters.Add(new Setter(Border.BorderBrushProperty,Ink("#125BC5"),"MemberRing"));
        checkedState.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible,"MemberTick"));
        shape.Triggers.Add(checkedState);
        var outline=new FrameworkElementFactory(typeof(Border));
        outline.SetValue(FrameworkElement.WidthProperty,26.0);
        outline.SetValue(FrameworkElement.HeightProperty,26.0);
        outline.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right);
        outline.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        outline.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,8,0));
        outline.SetValue(Border.BorderThicknessProperty,new Thickness(2));
        outline.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
        outline.SetValue(Border.BorderBrushProperty,Ink("#125BC5"));
        outline.SetValue(UIElement.IsHitTestVisibleProperty,false);
        var focus=new Style(typeof(Control));
        focus.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(Control)){VisualTree=outline}));
        selection.FocusVisualStyle=focus;
        selection.Template=shape;
        return selection;
    }
}
