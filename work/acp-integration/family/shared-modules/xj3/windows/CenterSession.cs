using System;
using System.Collections.Generic;
using System.Net;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Workspace {
 sealed partial class CenterSession {
  const string Origin="https://xuanjunai.xin";
  public readonly string LocalScope=Guid.NewGuid().ToString("N");
  public sealed class Metric {public long? previous{get;set;}public string delta{get;set;}public string label{get;set;}public long value{get;set;}}
  public sealed class Series {public string metric{get;set;}public Metric[] points{get;set;}}
  public sealed class Operating {public Series trend{get;set;}public Series composition{get;set;}public string comparison{get;set;}public string[] insights{get;set;}public long expires{get;set;}public long asOf{get;set;}public string period{get;set;}public Metric[] metrics{get;set;}}
  public sealed class Row {public string saasWorkspace{get;set;}public Operating operations{get;set;}public int accepted{get;set;}public int requirements{get;set;}public string draft_scope{get;set;}public string id{get;set;}public string title{get;set;}public string role{get;set;}public long revision{get;set;}}
  public sealed class SettingUse {public string project{get;set;}public string revision{get;set;}public int required{get;set;}public int configured{get;set;}}
  public sealed class Choice {public string id{get;set;}public string label{get;set;}public override string ToString(){return label;}}
  public sealed class BackupRow {public string name{get;set;}public string completed{get;set;}public string result{get;set;}}
  public sealed class Setting {public BackupRow[] history{get;set;}public string stamp{get;set;}public Choice[] choices{get;set;}public string selected{get;set;}public bool overridden{get;set;}public string capability{get;set;}public string group{get;set;}public SettingUse[] uses{get;set;}}
  public sealed class ProductEntry {
#if UNIFIED
   public string project{get;set;} public long revision{get;set;}
#endif
   public string id{get;set;} public string key{get;set;} public string title{get;set;}
   public string kind{get;set;} public string role{get;set;} public long expires{get;set;}
  }
  public class DispatchEntry {public string title{get;set;}public string state{get;set;}}
  public sealed class UsageSummary {public long calls{get;set;}public long input_tokens{get;set;}public long output_tokens{get;set;}}
  public sealed class DispatchJob:DispatchEntry {public UsageSummary usage{get;set;}public string zone{get;set;}public string side{get;set;}public string counterparty{get;set;}public DispatchEntry[] blocks{get;set;}}
  public sealed class DispatchAgent {public string name{get;set;}public string state{get;set;}public long? observed{get;set;}}
  public sealed class DispatchData {public bool isExample{get;set;}public bool issuedOnly{get;set;}public DispatchJob[] tasks{get;set;}public DispatchAgent[] agents{get;set;}public long asOf{get;set;}public long expires{get;set;}}
  public sealed class ProjectList {public DispatchData dispatch{get;set;}public ProductEntry[] purchases{get;set;}public ProductEntry[] custom{get;set;}public ProductEntry[] trials{get;set;}public Setting[] settings{get;set;}public int schemaVersion{get;set;}public string user_id{get;set;}public Dictionary<string,string> sources{get;set;}public Row[] projects{get;set;}}
  public Setting[] Settings{get;private set;}
  public ProjectList Applications{get;private set;}
  public sealed class ProjectSnapshot {
   public readonly ProjectList View;
   public readonly Feature[] Grants;
   public readonly Setting[] Settings;
   public readonly bool Ready;
   public ProjectSnapshot(ProjectList view,Feature[] grants,Setting[] settings,bool ready){
    View=view;Grants=grants;Settings=settings;Ready=ready;
   }
  }
  public ProjectSnapshot ReadProjects(){
   var account=Id;
   if(String.IsNullOrEmpty(account))throw new Expired();
   ProjectList view;
   try{view=Call<ProjectList>("workspace");}
   catch(Expired){Check();return new ProjectSnapshot(null,new Feature[0],null,false);}
   if(view==null||view.user_id!=account||view.schemaVersion!=1)throw new InvalidDataException();
   if(view.sources==null||view.projects==null)throw new InvalidDataException();
   if(!SourceReady(view,"projects")){
    if(view.projects.Length!=0)throw new InvalidDataException();
    return new ProjectSnapshot(view,new Feature[0],null,false);
   }
   var rows=new List<Feature>();
   foreach(var p in view.projects){
    if(!System.Text.RegularExpressions.Regex.IsMatch(p.draft_scope??"",@"\A[a-f0-9]{64}\z")||p.revision<=0||String.IsNullOrWhiteSpace(p.role)||String.IsNullOrWhiteSpace(p.id)||String.IsNullOrWhiteSpace(p.title))throw new InvalidDataException();
    rows.Add(new Feature(p.id,p.draft_scope,"notes",p.title,"项目资料","项目笔记"));
   }
   // An unavailable or inconsistent settings projection cannot grant configuration access.
   // Keep the separately verified project list and its original authority.
   view.settings=VerifiedProjectSettings(view);
   return new ProjectSnapshot(view,rows.ToArray(),view.settings,true);
  }
  static Setting[] VerifiedProjectSettings(ProjectList view){
   if(!SourceReady(view,"settings")||view.settings==null)return null;
   var keys=new HashSet<string>();
   foreach(var item in view.settings){
    if(item==null||!keys.Add(item.capability)||!KnownSetting(item)||item.uses==null||item.uses.Length==0)return null;
    var seen=new HashSet<string>();
    foreach(var u in item.uses){
     if(u==null||!seen.Add(u.project)||u.required<1||u.configured<0||u.configured>u.required||
        !Array.Exists(view.projects,x=>x.id==u.project&&x.revision.ToString(System.Globalization.CultureInfo.InvariantCulture)==u.revision))return null;
    }
    if(item.choices!=null&&Array.Exists(item.choices,c=>c==null||String.IsNullOrWhiteSpace(c.id)||String.IsNullOrWhiteSpace(c.label)))return null;
   }
   return view.settings;
  }
  public void ApplyProjectSnapshot(ProjectSnapshot value){
   Applications=value.View;Settings=value.Settings;
  }
  readonly CookieContainer jar=new CookieContainer();
  public string Id{get;private set;}
  public string Label{get;private set;}
  public long TrialEnd{get;private set;}
  public sealed class Expired:Exception{}
  public sealed class WalletRejected:Exception{}
  public sealed class WalletChanged:Exception{}
  public sealed class CredentialsRejected:Exception{}
  public sealed class Throttled:Exception{}
  public sealed class AccountServiceUnavailable:Exception{}
  public sealed class LoginIssue {public string code{get;set;}}
  public sealed class Person {public object[] projects{get;set;}public string user_id{get;set;}public string account_masked{get;set;}public string account_status{get;set;}public bool geo_only{get;set;}public long? collab_registered_at{get;set;}}
  public sealed class Coupon {public string currency{get;set;}public bool usable{get;set;}public long remainingFen{get;set;}public long remainingUses{get;set;}public long expires{get;set;}}
  public sealed class GiftLot {public long expires{get;set;} public long remaining{get;set;}}
  public sealed class Gift {public string key{get;set;} public long remaining{get;set;} public GiftLot[] lots{get;set;}}
  public sealed class PackLot {public long? expires{get;set;}public long availableFen{get;set;}public string scope{get;set;}}
  public sealed class PackOfferTerms {public int? faceFen{get;set;}public string scope{get;set;}public int? availablePacks{get;set;}public int? unitFen{get;set;}public int? ecvPerPack{get;set;}public int? maxPacks{get;set;}}
  public sealed class Packs {public PackOfferTerms offer{get;set;}public int? remainingPacks{get;set;}public string currency{get;set;}public long? availableFen{get;set;}public PackLot[] lots{get;set;}}
  public sealed class InviteTickets {public InviteTickets(){count=-1;}public int count{get;set;}public int faceFen{get;set;}public long? nextExpiry{get;set;}}
  public sealed class StoredFunds {public string currency{get;set;}public long? availableBalance{get;set;}}
  public sealed class WalletVoucher {
   public string kind{get;set;}public long faceFen{get;set;}public long issuedAt{get;set;}
   public long expires{get;set;}public long? spentFen{get;set;}public string state{get;set;}
  }
  public sealed class Benefits {
   public WalletVoucher[] walletVouchers{get;set;}
   public WalletVoucher newcomerVoucher{get;set;}
   public bool? walletVouchersComplete{get;set;}
   public bool? invitationCouponsAvailable{get;set;}
   public Statement statement{get;set;}public StoredFunds storedWallet{get;set;}public InviteTickets invitationCoupons{get;set;}public bool verifiedOwner;public Packs servicePacks{get;set;}public Gift[] serviceGifts{get;set;}public string rule{get;set;}public bool empty{get;set;}public long? registrationECV{get;set;}public long? referralECV{get;set;}public Coupon coupon{get;set;}
  }
  // Read-only statement metadata. These fields never participate in pricing or authorization.
  public sealed class Statement {
   public string nextCursor{get;set;}
   public long? withdrawableFen{get;set;}
   public decimal? withdrawableUsdt{get;set;}
   public long? couponReceivedFen{get;set;}public long? couponSpentFen{get;set;}public long? couponExpiredFen{get;set;}
   public decimal? cnyPerUsdt{get;set;}public long? quoteExpires{get;set;}
   public Entry[] entries{get;set;}public decimal? storedUsdt{get;set;}public decimal? earningsUsdt{get;set;}public long? earningsFen{get;set;}
  }
  public sealed class Entry {
   public string displayNo{get;set;}
   internal string VisibleReference(){
    return displayNo!=null&&System.Text.RegularExpressions.Regex.IsMatch(displayNo,@"\A[A-Z]{1,2}[0-9]+\z")?displayNo:reference;
   }
   public long at{get;set;}public string kind{get;set;}public string title{get;set;}public string reference{get;set;}public string amount{get;set;}public string status{get;set;}
  }
  public sealed class StatementPage {
   public string user_id{get;set;} public string nextCursor{get;set;}
   public Entry[] entries{get;set;}
  }
  internal sealed class StatementPageUnsupported:Exception{}
  public StatementPage StatementFirst(){
   return ReadStatementPage(new{op="statement_page"});
  }
  public StatementPage StatementAfter(string cursor){
   if(String.IsNullOrWhiteSpace(cursor)||cursor.Length>256)throw new InvalidDataException();
   return ReadStatementPage(new{op="statement_page",cursor});
  }
  StatementPage ReadStatementPage(object request){
   var owner=Id;
   if(String.IsNullOrEmpty(owner)||String.IsNullOrEmpty(marketProof))throw new Expired();
   var page=Call<StatementPage>("wallet_order",request);
   if(Id!=owner||page==null||page.user_id!=owner||page.entries==null||page.entries.Length>100||
      page.nextCursor!=null&&(page.entries.Length==0||page.nextCursor.Length>256||String.IsNullOrWhiteSpace(page.nextCursor)))
    throw new InvalidDataException();
   return page;
  }
  public sealed class Reply:Base {public Benefits benefits{get;set;}public string user_id{get;set;}}
  public class Base {public string rule{get;set;}public bool empty{get;set;}public long? registrationECV{get;set;}public long? referralECV{get;set;}public Coupon coupon{get;set;}}
  sealed class LoginProof {public string csrf{get;set;}public string user_id{get;set;}public long? expire{get;set;}}
  string marketProof;
  public FeedbackReply Feedback(object data){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   return Call<FeedbackReply>("feedback",data);
  }
  public ReferralState Referrals(object data){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   return Call<ReferralState>("referral",data);
  }
  public void SaveChoice(Setting row,string choice){
   var uid=Id;
   if(String.IsNullOrEmpty(uid)||String.IsNullOrEmpty(marketProof))throw new Expired();
   var change=new Dictionary<string,object>{{"capability",row.capability},{"stamp",row.stamp},{"choice",choice}};
   if(row.capability=="backup")change["confirmed"]=true;
   var saved=Call<ProjectList>("workspace",change);
   if(saved==null||saved.user_id!=uid||Id!=uid)throw new Expired();
   if(saved.settings==null||!Array.Exists(saved.settings,x=>x.capability==row.capability&&
      (choice==null?!x.overridden:x.selected==choice)))throw new InvalidDataException();
  }
  public T PublicMarket<T>(object data){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   return Call<T>("market",data);
  }
  public PersonalizationQuote QuotePersonalization(object changes){
   var owner=Id;
   if(String.IsNullOrEmpty(owner))throw new Expired();
   if(String.IsNullOrEmpty(marketProof))throw new InvalidOperationException("QUOTE_UNAVAILABLE");
   try{return Call<PersonalizationQuote>("personalization_quote",new{changes});}
   catch(Expired){
    // A rejected quote alone does not establish that the login expired.
    var person=Call<Person>("me");
    if(person==null||String.IsNullOrWhiteSpace(person.user_id))throw new InvalidDataException();
    if(Id!=owner||person.user_id!=owner)throw new Expired();
    throw new InvalidOperationException("QUOTE_UNAVAILABLE");
   }
  }
  public sealed class PersonalizationQuote{
   public string currency{get;set;}
   public string usdtQuote{get;set;}
   public string usdtUnitQuote{get;set;}
   public int totalFen{get;set;}
   public PersonalizationCharge[] lines{get;set;}
  }
  public sealed class PersonalizationCharge{
   public string color{get;set;}
   public string kind{get;set;}
   public string target{get;set;}
   public int amountFen{get;set;}
   public string iconMime{get;set;} public string iconSha256{get;set;}
  }
  public sealed class AppearanceRecord {
   public string reference{get;set;} public string color{get;set;}
   public string iconMime{get;set;} public string iconSha256{get;set;}
  }
  public sealed class AppearanceAsset {
   public string kind{get;set;} public string activeReference{get;set;} public string color{get;set;}
   public string iconMime{get;set;} public string iconSha256{get;set;} public string iconBase64{get;set;}
   public AppearanceRecord[] history{get;set;}
  }
  public sealed class PurchasedColor {public string reference{get;set;} public string color{get;set;}}
  public sealed class NavigationReceipt {
#if UNIFIED
   public string offer{get;set;} public string title{get;set;} public long tokens{get;set;}
#endif
   public string color{get;set;} public string activeReference{get;set;}
   public PurchasedColor[] history{get;set;}
   public AppearanceAsset[] assets{get;set;}
   public string user_id{get;set;} public long? settingsVersion{get;set;}
   public string[] hiddenTargets{get;set;} public string currency{get;set;}
   public string reference{get;set;} public string version{get;set;} public string state{get;set;}
   public long? occurred{get;set;} public PersonalizationCharge[] lines{get;set;}
   public long? dueFen{get;set;} public long? storedFen{get;set;}
  }
  public NavigationReceipt NavigationOrder(object request,bool appearance=false){
   var owner=Id;
   if(String.IsNullOrEmpty(owner)||String.IsNullOrEmpty(marketProof))throw new Expired();
   var result=Call<NavigationReceipt>("wallet_order",request,appearance?524288:262144);
   if(owner!=Id)throw new Expired();
   if(result==null||result.user_id!=owner||!result.settingsVersion.HasValue||
      result.settingsVersion<0||(appearance?result.history==null:result.hiddenTargets==null))throw new InvalidDataException();
   return result;
  }
  public sealed class StyleHistoryPage {
   public string user_id{get;set;} public string nextCursor{get;set;}
   public NavigationReceipt[] items{get;set;}
  }
  public StyleHistoryPage ReadStylePage(string cursor,int limit){
   var owner=Id;
   if(String.IsNullOrEmpty(owner)||String.IsNullOrEmpty(marketProof))throw new Expired();
   var page=Call<StyleHistoryPage>("wallet_order",new{op="appearance_history",cursor,limit});
   if(Id!=owner)throw new Expired();
   if(page==null||page.user_id!=owner||page.items==null||page.items.Length>limit)
    throw new InvalidDataException();
   return page;
  }
  public T ReceivedDiscussions<T>(object data){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   return Call<T>("received_discussions",data);
  }
  public T Collaboration<T>(object data,int limit=12*1024*1024){
   if(String.IsNullOrEmpty(Id))throw new Expired();
   return Call<T>("collaboration",data,limit);
  }
#if UNIFIED
  public T UploadWorkFile<T>(object data){
   if(String.IsNullOrEmpty(Id))throw new Expired();
   return Call<T>("share-file",data,12*1024*1024);
  }
  public static Uri CollaborationCheckoutUri(string path){
   if(path==null||!System.Text.RegularExpressions.Regex.IsMatch(path,@"\A/customer/center/checkout/[A-Za-z0-9_-]{16,128}\z"))return null;
   return new Uri(Origin+path,UriKind.Absolute);
  }
#endif
  public ChatFile TransferFile(object body){return Call<ChatFile>("chat-files",body);}
  public WalletQuote WalletOrder(object data){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   return Call<WalletQuote>("wallet_order",data);
  }
  public sealed class PackRecord {
   public WalletQuote quote{get;set;} public string state{get;set;}
  }
  public sealed class PackPage {
   public string user_id{get;set;} public int? offset{get;set;}
   public bool? more{get;set;} public PackRecord[] orders{get;set;}
  }
  public PackPage ReadPackPage(int offset){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   return Call<PackPage>("wallet_order",new{op="pack_history",offset});
  }
  public sealed class PackReceipt {
   public string reference{get;set;} public string version{get;set;} public string state{get;set;}
   public int units{get;set;} public long? dueFen{get;set;} public long? faceFen{get;set;}
   public long? storedFen{get;set;}
  }
  public PackReceipt PackOrder(WalletQuote q,string op){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof)||q.user_id!=Id)throw new Expired();
   if(op!="pack_preview"&&op!="pack_read"&&op!="pack_pay")throw new InvalidDataException();
   object body=op=="pack_pay"?(object)new{op,q.reference,q.version,expectedFen=q.dueFen,termsAccepted=true}:
    new{op,q.reference,q.version};
   var result=Call<PackReceipt>("wallet_order",body);
   if(Id!=q.user_id)throw new Expired();
   if(result==null||result.reference!=q.reference||result.version!=q.version||
      result.units!=q.items[0].units||result.dueFen!=q.dueFen||result.faceFen!=10000L*result.units||
#if UNIFIED
      (!result.storedFen.HasValue&&result.state!="QUOTED")||
#else
      !result.storedFen.HasValue||
#endif
      result.storedFen<0||result.storedFen>9007199254740991L||
      (result.state!="QUOTED"&&result.state!="PAID"&&result.state!="REFUNDED")||
      (op=="pack_pay"&&result.state!="PAID"))throw new InvalidDataException();
   return result;
  }
  sealed class BundleGrant {
   public string user_id{get;set;} public string project{get;set;} public string key{get;set;}
   public long revision{get;set;} public long expires{get;set;} public string[] components{get;set;}
  }
  public bool VerifyPaidProject(Row row,string key){
   var uid=Id;
   if(String.IsNullOrEmpty(uid)||String.IsNullOrEmpty(marketProof))throw new Expired();
   if(row==null||String.IsNullOrWhiteSpace(row.id)||String.IsNullOrWhiteSpace(key))return false;
   var grant=Call<BundleGrant>("workspace",new{op="bundle_access",key,project=row.id,revision=row.revision});
   return Id==uid&&grant!=null&&grant.user_id==uid&&grant.project==row.id&&grant.revision==row.revision&&
          grant.key==key&&grant.expires>Now()&&grant.components!=null&&Array.IndexOf(grant.components,key)>=0;
  }
  public T WalletSaas<T>(string workspace,string operation,object parameters){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   if(String.IsNullOrWhiteSpace(workspace))throw new InvalidDataException();
   return Call<T>("wallet_order",new{op="saas",workspace,operation,@params=parameters});
  }
#if UNIFIED
  internal sealed class CreateCompanyRequest {
   public string action { get { return "enterprise_create_self"; } }
   public string company,request_id;
  }
  internal sealed class CompanyNameUnavailable : Exception {
   internal readonly string RequestId;
   internal CompanyNameUnavailable(string request){RequestId=request;}
  }
#endif
  T Call<T>(string op,object body=null,int maxJsonLength=262144,
            System.Threading.CancellationToken stopWaiting=default(System.Threading.CancellationToken),bool nativeSession=false){
   bool workRoute=op=="collaboration"||op=="share-file";
  bool supplierSend=op=="market_execution"&&stopWaiting.CanBeCanceled;
#if UNIFIED
  if(op=="market_execution")maxJsonLength=int.MaxValue;
#endif
   var json=new JavaScriptSerializer{MaxJsonLength=maxJsonLength};
   var r=(HttpWebRequest)WebRequest.Create(Origin+(workRoute?"/customer/workspace/api/":"/customer/center/api/")+op);
   r.AllowAutoRedirect=false;r.Timeout=10000;r.ReadWriteTimeout=10000;r.KeepAlive=false;
#if UNIFIED
   if(nativeSession&&(op=="login"||op=="session_resume"))r.Headers["X-XJ-Client-Session"]="native-v1";
   if(op=="session_resume")r.Headers["X-CSRF-Token"]=marketProof;
   if(op=="enterprise_identity"||op=="change_password"||op=="nickname")r.Headers["X-CSRF-Token"]=marketProof;
   if(op=="personal_pro"||op=="market_execution"){
    r.Headers["X-CSRF-Token"]=marketProof;
    r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);
    if(op=="market_execution"){
     r.Timeout=r.ReadWriteTimeout=supplierSend?System.Threading.Timeout.Infinite:180000;
     if(supplierSend)r.AllowWriteStreamBuffering=false;
    }
   }
#endif
   r.CookieContainer=jar;r.UserAgent="XuanjunDesktop/1.0";r.Accept="application/json";
   r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
   if(op=="feedback"){r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);r.Headers["X-CSRF-Token"]=marketProof;}
   if(op=="chat-files"||op=="received_discussions"||op=="personalization_quote"||op=="geo/snapshot"||op=="geo/command"||op=="geo/command-status")
    r.Headers["X-CSRF-Token"]=marketProof;
   if((op=="workspace"||op=="chat-files")&&body!=null)r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);
   if(op=="market"||op=="referral"||op=="workspace")r.Headers["X-CSRF-Token"]=marketProof;
   if(workRoute||op=="market"||op=="referral")r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);
   if(op=="received_discussions"){r.Headers["Origin"]=Origin;r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);}
   if(op=="workspace"){r.Headers["Origin"]=Origin;r.Headers["X-XJ-Workspace"]="windows-v1";}
   if(op=="benefits")r.Headers["X-XJ-Benefits-View"]="workspace-v1";
    if(op=="wallet_order"){
     r.Headers["X-CSRF-Token"]=marketProof;
     r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);
    }
  using(stopWaiting.Register(r.Abort))
  try{
    if(body!=null){
     r.Method="POST";r.ContentType="application/json";r.Headers["Origin"]=Origin;
     var payload=json.Serialize(body);
     if(op=="referral"&&payload=="{\"op\":\"read\"}")r.Headers["X-XJ-Referral-View"]="statement-v1";
     var bytes=Encoding.UTF8.GetBytes(payload);
    try{
     r.ContentLength=bytes.Length;
     // Keep the existing connection/upload deadline, never a deadline on the supplier's generation.
     if(supplierSend){
      stopWaiting.ThrowIfCancellationRequested();
      using(var connect=new System.Threading.CancellationTokenSource(180000))
      using(connect.Token.Register(r.Abort))
      using(var s=r.GetRequestStream())s.Write(bytes,0,bytes.Length);
     }else using(var s=r.GetRequestStream())s.Write(bytes,0,bytes.Length);
    }
     finally{Array.Clear(bytes,0,bytes.Length);}
    }
    using(var res=(HttpWebResponse)r.GetResponse()){
     if(res.StatusCode!=HttpStatusCode.OK||!res.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
     using(var stream=new StreamReader(res.GetResponseStream(),Encoding.UTF8)){
     if(workRoute||op=="market_execution"){
       var chunk=new char[8192];
       var content=new StringBuilder();
       int count;
       while((count=stream.Read(chunk,0,chunk.Length))>0){
      stopWaiting.ThrowIfCancellationRequested();
        if(count>maxJsonLength-content.Length)throw new InvalidDataException();
        content.Append(chunk,0,count);
       }
       return json.Deserialize<T>(content.ToString());
      }
      var buf=new char[maxJsonLength+1];var length=stream.ReadBlock(buf,0,buf.Length);
      if(length==buf.Length)throw new InvalidDataException();
      return json.Deserialize<T>(new string(buf,0,length));
     }
    }
   }catch(WebException ex){
    using(var resp=ex.Response as HttpWebResponse){
     bool statementPage=op=="wallet_order"&&typeof(T)==typeof(StatementPage);
     if(resp!=null&&statementPage&&((int)resp.StatusCode==400||(int)resp.StatusCode==404||(int)resp.StatusCode==409))
      throw new StatementPageUnsupported();
     if(resp!=null&&resp.StatusCode==HttpStatusCode.ServiceUnavailable&&(op=="personal_pro"||op=="benefits"||statementPage))
      throw new AccountServiceUnavailable();
#if UNIFIED
     if(resp!=null&&(op=="enterprise_identity"||op=="change_password"||op=="market"||op=="personal_pro"||op=="market_execution")&&(int)resp.StatusCode==403){
      resp.Close();Check();
      if(op=="change_password")throw new CredentialsRejected();
      throw new UnauthorizedAccessException();
     }
     if(resp!=null&&op=="enterprise_identity"&&(int)resp.StatusCode==409){
      var creation=body as CreateCompanyRequest;
      if(creation!=null&&!String.IsNullOrEmpty(creation.request_id)){
       using(var reader=new StreamReader(resp.GetResponseStream(),Encoding.UTF8)){
        var buffer=new char[maxJsonLength+1];
        int n=reader.ReadBlock(buffer,0,buffer.Length);
        if(n<=maxJsonLength){
         var reply=json.DeserializeObject(new string(buffer,0,n)) as System.Collections.Generic.IDictionary<string,object>;
         object code,state,id;
         if(reply!=null&&reply.TryGetValue("code",out code)&&Equals(code,"COMPANY_EXISTS")&&
            reply.TryGetValue("state",out state)&&Equals(state,"not_created")&&
            reply.TryGetValue("request_id",out id)&&Equals(id,creation.request_id))
          throw new CompanyNameUnavailable(creation.request_id);
        }
       }
      }
      throw new UnauthorizedAccessException();
     }
     if(resp!=null&&op=="nickname"){
      if((int)resp.StatusCode==409)throw new NicknameChanged();
      if((int)resp.StatusCode==400)throw new ArgumentException();
      if((int)resp.StatusCode==429)throw new Throttled();
     }
#endif
     if(resp!=null&&op=="workspace"&&body!=null&&(int)resp.StatusCode==403)throw new InvalidOperationException("SETTINGS_CHANGED");
     if(resp!=null&&op=="share-file"&&((int)resp.StatusCode==400||(int)resp.StatusCode==413))throw new InvalidDataException();
     if(resp!=null&&workRoute&&((int)resp.StatusCode==403||(int)resp.StatusCode==404))
      throw new InvalidOperationException("WORKSPACE_ACCESS");
     if(resp!=null&&(op=="register"||op=="verify"||op=="reset"||op=="request_reset")){
      if((int)resp.StatusCode==429)throw new Throttled();
      if((int)resp.StatusCode==400||(int)resp.StatusCode==403)throw new Expired();
     }
     if(resp!=null&&op=="login"){
      if((int)resp.StatusCode==429)throw new Throttled();
      if((int)resp.StatusCode==403&&resp.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase)){
       using(var input=new StreamReader(resp.GetResponseStream(),Encoding.UTF8)){
        var data=new char[2049];int n=input.ReadBlock(data,0,data.Length);
        if(n<data.Length&&json.Deserialize<LoginIssue>(new string(data,0,n)).code=="INVALID_CREDENTIALS")
         throw new CredentialsRejected();
       }
      }
     }
     if(resp!=null&&op=="wallet_order"&&typeof(T)==typeof(NavigationReceipt)&&(int)resp.StatusCode==409)
      throw new WalletChanged();
     if(resp!=null&&(op=="wallet_order"||op=="received_discussions")&&(int)resp.StatusCode==403){
      // The wallet also uses 403 for order-level refusals. Verify the original session independently.
      var uid=Id;
      if(String.IsNullOrEmpty(uid))throw new Expired();
      resp.Close();
      var me=Call<Person>("me");
 if(me==null||String.IsNullOrWhiteSpace(me.user_id))throw new InvalidDataException();
 if(me.user_id!=uid||Id!=uid)throw new Expired();
 if(op=="received_discussions")throw new InvalidOperationException("DISCUSSION_ACCESS");
      throw new WalletRejected();
     }
     if(resp!=null&&((int)resp.StatusCode==401||(int)resp.StatusCode==403)){
#if UNIFIED
      // A business route may be disabled independently of the current account.
      // Never renew or repeat the rejected action as part of the identity check.
      if(!String.IsNullOrEmpty(Id)&&op!="me"&&op!="session_resume"&&op!="login"&&op!="logout"){
       resp.Close();
       Check();
 if(op=="personalization_quote")throw new InvalidOperationException("QUOTE_UNAVAILABLE");
       throw new UnauthorizedAccessException();
      }
#endif
      throw new Expired();
     }
#if UNIFIED
     if(resp!=null&&op=="received_discussions"&&body!=null){
      var textFields=body as IDictionary<string,string>;
      var fields=body as IDictionary<string,object>;
      object action=null;
      if(fields!=null)fields.TryGetValue("action",out action);
      else if(textFields!=null){
       string name;
       if(textFields.TryGetValue("action",out name))action=name;
      }else{
       var property=body.GetType().GetProperty("action");
       if(property!=null)action=property.GetValue(body,null);
      }
      if(Object.Equals(action,"call_poll")){
       int status=(int)resp.StatusCode;
       if(status==408||status==502||status==503||status==504)
        throw new WebException("Meeting poll temporarily unavailable.",ex,WebExceptionStatus.ConnectFailure,null);
       throw new IOException("Meeting poll rejected.",ex);
      }
     }
#endif
    }
    throw;
   }
  }
  public void SendCode(bool reset,string email){
   Call<object>(reset?"request_reset":"register",new{email});
  }
  public void Complete(bool reset,string email,string token,string password,string nickname){
   if(reset)Call<object>("reset",new{token,password});
   else if(nickname=="")Call<object>("verify",new{email,token,password});
   else Call<object>("verify",new{email,token,password,nickname});
  }
#if UNIFIED
  public sealed class NicknameChanged:Exception{}
  public sealed class NicknameProfile {public string user_id{get;set;}public string nickname{get;set;}}
  public string VerifiedNickname{get;private set;}
  public string ReadNickname(){
   var uid=Id;
   if(String.IsNullOrEmpty(uid)||String.IsNullOrEmpty(marketProof))throw new Expired();
   var profile=Call<NicknameProfile>("me");
   if(profile==null||profile.user_id!=uid||Id!=uid)throw new Expired();
   return VerifiedNickname=profile.nickname??"";
  }
  public string SaveNickname(string previous,string nickname){
   var uid=Id;
   if(String.IsNullOrEmpty(uid)||String.IsNullOrEmpty(marketProof))throw new Expired();
   var saved=Call<NicknameProfile>("nickname",new{previous,nickname});
   if(Id!=uid)throw new Expired();
   if(saved==null||saved.nickname==null)throw new InvalidDataException();
   return saved.nickname;
  }
#endif
  void Check(){
   var p=Call<Person>("me");
 if(p==null||String.IsNullOrWhiteSpace(p.user_id))throw new InvalidDataException();
 if(Id!=null&&Id!=p.user_id)throw new Expired();

   Id=p.user_id;Label=String.IsNullOrWhiteSpace(p.account_masked)?"我的账号":p.account_masked;
   TrialEnd=p.collab_registered_at.HasValue&&p.collab_registered_at>0&&p.collab_registered_at<253401000000L?p.collab_registered_at.Value+604800:0;
  }
  public void Login(string email,string password,bool nativeSession=false){
   if(Id!=null)throw new InvalidOperationException();
   var proof=Call<LoginProof>("login",new {email,password},nativeSession:nativeSession);
   Check();
   if(proof==null||proof.user_id!=Id||String.IsNullOrEmpty(proof.csrf))throw new Expired();
   marketProof=proof.csrf;
#if UNIFIED
   if(nativeSession)RememberedLogin=SessionLease(proof);
#endif
  }
#if UNIFIED
  internal CenterSessionStore.Entry RememberedLogin{get;private set;}
  CenterSessionStore.Entry SessionLease(LoginProof proof){
   if(!proof.expire.HasValue||proof.expire.Value<=0||proof.expire.Value>253402300799L)return null;
   var expiry=DateTimeOffset.FromUnixTimeSeconds(proof.expire.Value).UtcDateTime;
   return CenterSessionStore.FromVerifiedLogin(Id,proof.csrf,
    jar.GetCookies(CenterSessionStore.Origin)[CenterSessionStore.CookieName],DateTime.UtcNow,expiry);
  }
  internal void Resume(CenterSessionStore.Entry saved){
   if(saved==null||Id!=null)throw new InvalidOperationException();
   jar.Add(CenterSessionStore.Origin,saved.Cookie());
   Id=saved.Account;marketProof=saved.Csrf;
   RenewRememberedLogin(saved);
   Check();
  }
  internal void RenewRememberedLogin(CenterSessionStore.Entry saved){
   if(saved==null||!String.Equals(Id,saved.Account,StringComparison.Ordinal))throw new Expired();
   var proof=Call<LoginProof>("session_resume",new {},nativeSession:true);
   if(proof==null||String.IsNullOrEmpty(proof.user_id)||String.IsNullOrEmpty(proof.csrf))throw new InvalidDataException();
   if(!String.Equals(proof.user_id,saved.Account,StringComparison.Ordinal))throw new Expired();
   var renewed=SessionLease(proof);
   if(renewed==null)throw new InvalidDataException();
   if(!String.Equals(renewed.Token,saved.Token,StringComparison.Ordinal))throw new Expired();
   marketProof=proof.csrf;
   RememberedLogin=renewed;
  }
#endif
  public Benefits Read(){
   if(String.IsNullOrEmpty(Id))throw new Expired();
   Check();var r=Call<Reply>("benefits");Check();
 if(r==null)throw new InvalidDataException();
 if(r.user_id!=null&&r.user_id!=Id)throw new Expired();
   var v=r.user_id==null?new Benefits{rule=r.rule,empty=r.empty,coupon=r.coupon,registrationECV=r.registrationECV,referralECV=r.referralECV}:r.benefits;
   if(v==null)throw new InvalidDataException();
   // FULL reads stored funds, statement entries and service gifts independently of WEB-23.
   if(v.rule==null&&r.user_id==Id){
    var history=v.statement;
    return new Benefits{verifiedOwner=true,storedWallet=v.storedWallet,serviceGifts=v.serviceGifts,servicePacks=v.servicePacks,
     statement=history==null?null:new Statement{entries=history.entries,nextCursor=history.nextCursor,
      cnyPerUsdt=history.cnyPerUsdt,quoteExpires=history.quoteExpires}};
   }
   if(v.rule!="WEB-23")throw new InvalidDataException();
   v.verifiedOwner=r.user_id==Id;return v;
  }
  public void Logout(){Applications=null;Settings=null;marketProof=null;Id=null;Label=null;TrialEnd=0;Call<object>("logout",new {});}
 }
 CenterSession session;
 CenterSession.Benefits balance;
 Button accountButton;
 int accountGeneration;
 int? accountRead;
 // Losing focus invalidates account snapshots, not the pending login.
 int loginGeneration;
 readonly DispatcherTimer refreshAccount=new DispatcherTimer{Interval=TimeSpan.FromSeconds(60)};
 readonly DispatcherTimer expireBenefit=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 long nextExpiry;
 static long Now(){return (long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;}
 static string Beijing(long t){return new DateTime(1970,1,1).AddSeconds(t).AddHours(8).ToString("yyyy/MM/dd HH:mm")+" 北京时间";}
 string WalletDate(long t){return WalletCopy("{0} 北京时间",new DateTime(1970,1,1).AddSeconds(t).AddHours(8).ToString("yyyy/MM/dd HH:mm"));}
 string BenefitText(){
  if(session==null)return WalletCopy("登录后查看新人会员、新人券和生态权益值");
  var lines=new List<string>();long now=Now();nextExpiry=0;
  if(session.TrialEnd>now&&session.TrialEnd<=now+604800){
   lines.Add(WalletCopy("7 天免费会员 · {0} 到期",WalletDate(session.TrialEnd)));nextExpiry=session.TrialEnd;
  }
  if(balance==null)lines.Add(WalletCopy("未取得本人权益，请刷新重试。"));
  else if(!balance.verifiedOwner)lines.Add(WalletCopy("暂无已核实的权益明细"));
  else if(balance.rule==null)lines.Add(WalletCopy("未取得本人权益，请刷新重试。"));
  else{
   var invites=balance.invitationCouponsAvailable==false?null:balance.invitationCoupons;
   if(invites!=null&&invites.faceFen==10000&&invites.count>0&&invites.count<=50&&invites.nextExpiry>now&&invites.nextExpiry<253401000000L){
    lines.Add(WalletCopy("邀请抵扣券 ¥100 × {0} 张 · 最早到期 {1}",invites.count,WalletDate(invites.nextExpiry.Value)));
    lines.Add(WalletCopy("每单限一张，最高抵自营服务费的 50%。用后余款失效，不与新人券或服务包同用。"));
    if(nextExpiry==0||invites.nextExpiry.Value<nextExpiry)nextExpiry=invites.nextExpiry.Value;
   }
   var c=balance.coupon;
   if(c!=null&&c.currency=="CNY"&&c.expires>0&&c.expires<253401000000L&&c.remainingFen>=0&&c.remainingFen<=100000&&c.remainingUses>=0&&c.remainingUses<=5){
    if(c.usable&&c.remainingFen>0&&c.remainingUses>0&&c.expires>now){
     lines.Add(WalletCopy("新人抵扣券 ¥{0} · 剩余抵扣次数 {1} 次",(c.remainingFen/100m).ToString("F2"),c.remainingUses));
     lines.Add(WalletCopy("90 天内最多抵扣 5 笔订单 · {0} 到期",WalletDate(c.expires)));
     if(nextExpiry==0||c.expires<nextExpiry)nextExpiry=c.expires;
    }else lines.Add(WalletCopy("新人券 · 当前不可用"));
   }
   if(balance.registrationECV>=0)lines.Add(WalletCopy("注册权益值 {0} ECV",balance.registrationECV));
   if(balance.referralECV>=0)lines.Add(WalletCopy("推荐权益值 {0} ECV",balance.referralECV));
   if(balance.empty)lines.Add(WalletCopy("暂无新人券或积分记录"));
   else if(lines.Count==0)lines.Add(WalletCopy("暂无已核实的权益明细"));
  }
  if(balance!=null&&balance.verifiedOwner&&balance.serviceGifts!=null){
   foreach(var gift in balance.serviceGifts){
    if(gift==null||gift.lots==null||(gift.key!="geo"&&gift.key!="patent-research"))continue;
    foreach(var lot in gift.lots){
     if(lot==null||lot.remaining<=0||lot.expires<=now||lot.expires>=253401000000L)continue;
     lines.Add(WalletCopy(gift.key=="geo"?"GEO 系统 · {0} 个品牌首月免费 · {1} 前使用":"专利系统 · 免费 {0} 件 · {1} 前使用",lot.remaining,WalletDate(lot.expires)));
     if(nextExpiry==0||lot.expires<nextExpiry)nextExpiry=lot.expires;
    }
   }
  }
  return lines.Count==0?WalletCopy("暂无发放记录"):String.Join(Environment.NewLine,lines);
 }
 TextBlock packText,storedText;
 string StoredText(){
  if(session==null)return WalletCopy("登录后查看本人账本");
  var stored=balance!=null&&balance.verifiedOwner?balance.storedWallet:null;
  if(stored==null||stored.currency!="CNY"||!stored.availableBalance.HasValue||
     stored.availableBalance<0||stored.availableBalance>9007199254740991L)return WalletCopy("暂未取得本人账本");
  return "¥"+(stored.availableBalance.Value/100m).ToString("N2",System.Globalization.CultureInfo.InvariantCulture);
 }
 string PackText(){
  if(session==null)return WalletCopy("登录后查看本人服务包");
  string unknown=WalletCopy("暂未取得本人服务包账本");
  var pack=balance==null||!balance.verifiedOwner?null:balance.servicePacks;
  if(pack==null||pack.currency!="CNY"||pack.lots==null||!pack.availableFen.HasValue||
    pack.availableFen<0||pack.availableFen>2000000)return unknown;
  long total=0,active=0,now=Now(),next=0;
  var lines=new List<string>();
  foreach(var lot in pack.lots){
   if(lot==null||lot.availableFen<=0||lot.availableFen>2000000||String.IsNullOrWhiteSpace(lot.scope)||
      lot.scope.Length>180||lot.expires<=0||lot.expires>=253401000000)return unknown;
   total+=lot.availableFen;
   if(lot.expires<=now)continue;
   active+=lot.availableFen;
   if(lot.expires.HasValue)lines.Add(WalletCopy("其中 ¥{0} 于 {1} 到期",(lot.availableFen/100m).ToString("F2"),WalletDate(lot.expires.Value)));
   if(lot.expires.HasValue&&(next==0||next>lot.expires.Value))next=lot.expires.Value;
  }
  if(total!=pack.availableFen)return unknown;
  if(next!=0&&(nextExpiry==0||next<nextExpiry))nextExpiry=next;
  lines.Insert(0,WalletCopy("通用服务余额 ¥{0} · 平台自营服务专用 · 长期有效 · 可分次使用",(active/100m).ToString("F2")));
  return String.Join(Environment.NewLine,lines);
 }
 void RenderPackBalance(){
  if(packText==null)return;
  packText.RenderTransform=System.Windows.Media.Transform.Identity;
  string description=PackText();packText.ToolTip=null;
  var label=WalletCopy("通用服务余额")+" ";
  int separator=description.IndexOf(" · ",StringComparison.Ordinal);
  if(currentView!=labels["wallet"]||!description.StartsWith(label,StringComparison.Ordinal)||separator<=label.Length){
   packText.Text=description;return;
  }
  packText.Inlines.Clear();
  packText.RenderTransform=new System.Windows.Media.TranslateTransform(0,-4);
  packText.Inlines.Add(new System.Windows.Documents.Run(description.Substring(label.Length,separator-label.Length)){
   FontSize=21.67,FontWeight=FontWeights.Bold,Foreground=Ink("#123c74")});
  packText.Inlines.Add("  "+label);
  packText.Inlines.Add(new System.Windows.Documents.LineBreak());
  packText.Inlines.Add(WalletCopy("仅用于适用的平台自营服务"));
  int extra=description.IndexOf(Environment.NewLine,StringComparison.Ordinal);
  if(extra>=0)packText.Inlines.Add(description.Substring(extra));
  packText.ToolTip=WalletCopy("平台自营服务专用 · 长期有效 · 可分次使用");
 }
 void RefreshWalletText(){
  RefreshPromotion();
  if(summaryText!=null)summaryText.Text=BenefitText();
  if(walletEcvText!=null)walletEcvText.Text=WalletEcvText();
  if(storedText!=null)storedText.Text=StoredText();
  RenderPackBalance();
  if(packEstimate!=null)packEstimate();
  if(refreshStatement!=null)refreshStatement();
 }
 TextBlock summaryText,walletEcvText;
 string WalletEcvText(){
  if(session==null||balance==null)return WalletCopy("未取得本人权益，请刷新重试。");
  if(!balance.verifiedOwner)return WalletCopy("暂无已核实的权益明细");
  if(balance.rule==null)return WalletCopy("未取得本人权益，请刷新重试。");
  if(!balance.registrationECV.HasValue||!balance.referralECV.HasValue){
   if(balance.registrationECV>=0)return WalletCopy("注册权益值 {0} ECV",balance.registrationECV);
   if(balance.referralECV>=0)return WalletCopy("推荐权益值 {0} ECV",balance.referralECV);
   if(balance.empty)return WalletCopy("暂无发放记录");
   return WalletCopy("暂无已核实的权益明细");
  }
  var registration=balance.registrationECV.Value;
  var referral=balance.referralECV.Value;
  if(registration<0||referral<0||registration>long.MaxValue-referral)return WalletCopy("暂无已核实的权益明细");
  return (registration+referral).ToString(System.Globalization.CultureInfo.InvariantCulture)+" ECV";
 }
 static void BenefitCardStyle(Border card){
  card.CornerRadius=new CornerRadius(12);card.BorderThickness=new Thickness(0);
  card.Padding=new Thickness(14,16,14,15);card.Margin=new Thickness(5,6,5,4);
  var title=(TextBlock)((StackPanel)card.Child).Children[0];
  title.FontSize=14.5;title.Margin=new Thickness(4,4,4,8);
 }
 static readonly DataTemplate BenefitRefreshLabel=(DataTemplate)System.Windows.Markup.XamlReader.Parse(@"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
 <TextBlock Text='{Binding}' TextWrapping='Wrap' TextAlignment='Center'/>
</DataTemplate>");
 void BenefitRefreshStyle(Button refresh){
  refresh.Name="BenefitRefresh";
  refresh.Template=FlatLoginButton;
  refresh.ContentTemplate=BenefitRefreshLabel;
  refresh.Width=double.NaN;
  refresh.MinHeight=38;
  refresh.Padding=new Thickness(14,5,14,5);
  refresh.HorizontalAlignment=HorizontalAlignment.Left;
 }
 void Summary(){
  var box=Card(WalletCopy("我的权益"),BenefitText());
  summaryText=(TextBlock)((StackPanel)box.Child).Children[1];
  if(session!=null){
   bool benefitPage=currentView==labels["benefits"];
   Button refresh=null;
   refresh=Btn(WalletCopy("刷新权益"),async()=>{
    if(!benefitPage){await RefreshAccount();return;}
    if(!refresh.IsEnabled)return;
    refresh.IsEnabled=false;
    System.Windows.Automation.AutomationProperties.SetItemStatus(refresh,WalletCopy("正在刷新"));
    try{await RefreshAccount();}
    finally{
     refresh.ClearValue(System.Windows.Automation.AutomationProperties.ItemStatusProperty);
     refresh.IsEnabled=true;
    }
   });
   if(currentView==labels["wallet"]){
    box.Padding=new Thickness(13,7,12,3);box.CornerRadius=new CornerRadius(11);refresh.MinHeight=31;refresh.Padding=new Thickness(9,4,9,4);
    CardAction(box,refresh);
    var currency=WalletBadge("🏅");
    var badge=new Border{Child=currency,Width=33,Height=33,CornerRadius=new CornerRadius(8),Margin=new Thickness(1,-2,6,2),Background=Ink("#edf4fe")};
    var walletHeading=(DockPanel)box.Child;
    var caption=((StackPanel)summaryText.Parent).Children[0] as TextBlock;
    if(caption!=null){caption.FontSize=14;caption.RenderTransform=new System.Windows.Media.TranslateTransform(2,0);}
    DockPanel.SetDock(badge,Dock.Left);walletHeading.Children.Insert(1,badge);
   }
   else{
    if(benefitPage){
     BenefitCardStyle(box);BenefitRefreshStyle(refresh);
     var owner=session;
     var totals=new StackPanel();
     var tickets=new WrapPanel();
     var body=(StackPanel)box.Child;
     body.Children.Add(totals);body.Children.Add(tickets);
     clearWalletRecords=()=>{
      if(dismissCouponSource!=null)dismissCouponSource();
      totals.Children.Clear();tickets.Children.Clear();
     };
     refreshStatement=()=>{
      clearWalletRecords();
      if(session==owner&&currentView==labels["benefits"]&&balance!=null&&balance.verifiedOwner)
       RenderWalletVouchers(balance,totals,tickets);
     };
     refreshStatement();
    }
    ((StackPanel)box.Child).Children.Add(refresh);
   }
  }
  else ((StackPanel)box.Child).Children.Add(Primary("登录",()=>ShowView(labels["settings"])));
 }
 internal bool ConfirmSettingsSignOut { get; set; }

#if UNIFIED
 static readonly ControlTemplate UnifiedAccountMenu=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'>
 <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
  <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/>
 </Border>
</ControlTemplate>");
 static readonly ControlTemplate UnifiedAccountMenuItem=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'>
 <Border x:Name='Face' Background='Transparent' CornerRadius='6' Padding='{TemplateBinding Padding}'>
  <ContentPresenter ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsHighlighted' Value='True'>
   <Setter TargetName='Face' Property='Background' Value='#e7f0ff'/>
  </Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
 static readonly ControlTemplate UnifiedAccountMenuSeparator=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Separator'>
 <Border Background='{TemplateBinding Background}' Height='1'/>
</ControlTemplate>");
#endif

 void InitAccount(DockPanel head){
  var menu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  var settingsOption=new MenuItem{Header="设置"};
  var logoutOption=new MenuItem{Header="退出登录"};
  settingsOption.Click+=(s,e)=>ShowView(labels["settings"]);
  logoutOption.Click+=async(s,e)=>{
   if(ConfirmSettingsSignOut)AccountDialog("退出登录",fromAccountMenu:true);
   else await SignOut();
  };
  var toolsOption=new MenuItem{Header=DesktopDateToolLabel()};toolsOption.Click+=(s,e)=>ShowView("桌面工具");
  menu.Items.Add(toolsOption);menu.Items.Add(settingsOption);
#if UNIFIED
  var urgent=new MenuItem{Name="UrgentHelp",Header="紧急求助"};
  menu.Opened+=(s,e)=>{
   enterpriseLanguageIndex=Math.Max(0,languages.SelectedIndex);
   urgent.Header=EnterpriseAccountText("紧急求助");
   accountButton.Background=Ink("#e7f0ff");
  };
  menu.Closed+=(s,e)=>accountButton.Background=Ink("#ffffff");
  urgent.Click+=(s,e)=>ShowAccountHelp();
  menu.Items.Add(urgent);
  menu.Template=UnifiedAccountMenu;
  menu.Background=Ink("#ffffff");
  menu.BorderBrush=Ink("#d5e4f4");
  menu.BorderThickness=new Thickness(1);
  menu.Padding=new Thickness(5);
  menu.UseLayoutRounding=true;
  menu.SnapsToDevicePixels=true;
  menu.MinWidth=154;
  menu.Items.Add(new Separator{Template=UnifiedAccountMenuSeparator,
   Margin=new Thickness(8,4,8,4),Background=Ink("#d5e4f4")});
  foreach(var option in new[]{toolsOption,settingsOption,urgent,logoutOption}){
   option.Template=UnifiedAccountMenuItem;
   option.FocusVisualStyle=null;
   option.HorizontalAlignment=HorizontalAlignment.Stretch;
   option.Padding=new Thickness(10,7,10,7);
   option.Foreground=Ink("#17365a");
  }
  logoutOption.Foreground=Ink("#9b3434");
#endif
  menu.Items.Add(logoutOption);
  accountButton=Btn("登录",()=>{
   if(session==null){ShowView("工作台");return;}
   menu.IsOpen=true;
  });
  menu.PlacementTarget=accountButton;
  accountButton.MaxWidth=106;accountButton.Padding=new Thickness(6,3,6,3);accountButton.BorderThickness=new Thickness(0);
  accountButton.VerticalAlignment=VerticalAlignment.Center;Add(head,accountButton,Dock.Right);
#if UNIFIED
  var caption=new FrameworkElementFactory(typeof(TextBlock));
  caption.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());
  caption.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
  caption.SetValue(TextBlock.TextWrappingProperty,TextWrapping.NoWrap);
  accountButton.ContentTemplate=new DataTemplate{VisualTree=caption};
  accountButton.SetBinding(ToolTipProperty,new System.Windows.Data.Binding("Content"){Source=accountButton});
  AddUnifiedIdentityButton(head);
#endif
  refreshAccount.Tick+=async(s,e)=>{if(IsActive)await RefreshAccount(true);};
  expireBenefit.Tick+=(s,e)=>{
   var now=Now();
   if(welcome!=null&&now>=welcomeEnd)DismissWelcome();
   if(nextExpiry!=0&&now>=nextExpiry){
    nextExpiry=0;
    RefreshWalletText();
   }
   if(appExpiry>0&&now>=appExpiry)DrawApplications();
   if(workExpiry>0&&now>=workExpiry)DrawWork();
   if(dispatchExpiry>0&&now>=dispatchExpiry)DrawTasks();
  };
  Deactivated+=(s,e)=>{
   DismissWelcome();SaveNote();accountGeneration++;balance=null;RefreshPromotion();
  // Keep layout on focus changes, but do not allow actions until the same session refreshes.
   if(workHome!=null&&!(currentView=="工作台"&&landingOrbit!=null&&workHome.Children.Count==1&&workHome.Children[0]==landingOrbit)){
#if UNIFIED
   if(session!=null&&currentView=="工作台"&&session.Applications!=null)workHome.IsEnabled=false;
   else
#endif
    if(session!=null&&currentView=="工作台")DrawWorkPending("切回此窗口后刷新项目。",false);
    else workHome.Children.Clear();
   }
   SuspendPersonalTasks();if(packEstimate!=null)packEstimate();if(applicationsPanel!=null)applicationsPanel.Children.Clear();
   if(connections!=null){
    connections.Children.Clear();
#if UNIFIED
    if(session!=null&&currentView==labels["settings"])
     connections.Children.Add(Text(ProjectOverviewText("切回此窗口后刷新项目。"),14));
#endif
   }
   if(summaryText!=null)summaryText.Text="";if(storedText!=null)storedText.Text="";if(packText!=null)packText.Text="";
   if(walletEcvText!=null)walletEcvText.Text="";
  };
  Deactivated+=(s,e)=>InvalidateWalletRecords();
#if UNIFIED
  Loaded+=async(s,e)=>await TryFirstCenterResume();
  ContentRendered+=async(s,e)=>await TryFirstCenterResume();
  PreviewMouseDown+=async(s,e)=>await RenewCenterSessionAfterInput();
  PreviewKeyDown+=async(s,e)=>{if(!e.IsRepeat)await RenewCenterSessionAfterInput();};
#endif
  Activated+=async(s,e)=>{
   if(session==null){
#if UNIFIED
    await TryFirstCenterResume();
#endif
    return;
   }
  if(currentView=="工作台"&&workHome!=null&&workHome.IsEnabled&&
      !(landingOrbit!=null&&workHome.Children.Count==1&&workHome.Children[0]==landingOrbit))
    DrawWorkPending("正在读取项目…");
#if UNIFIED
   if(currentView==labels["settings"]&&connections!=null&&accountRead!=accountGeneration){
    connections.Children.Clear();
    connections.Children.Add(Text(ProjectOverviewText("正在读取项目…"),14));
   }
#endif
   await RefreshAccount(true);
  };
  Closing+=(s,e)=>{if(!SaveNote()&&MessageBox.Show("项目笔记未能保存。仍然退出？","保存失败",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;};
  Closed+=(s,e)=>{loginGeneration++;accountGeneration++;refreshAccount.Stop();expireBenefit.Stop();};
  refreshAccount.Start();expireBenefit.Start();
 }
 async Task RefreshAccount(bool ifIdle=false){
  var source=session;
  if(source==null||(ifIdle&&accountRead==accountGeneration))return;
  DismissWelcome();int seq=++accountGeneration;
  accountRead=seq;
  BeginPersonalTaskRead(seq);
  try{
   // The workspace read verifies its account independently and need not wait for billing or navigation.
   await Task.WhenAll(RefreshProjectCards(source,seq),RefreshAccountDetails(source,seq));
  }finally{
   if(accountRead==seq)accountRead=null;
  }
 }
 async Task RefreshAccountDetails(CenterSession source,int seq){
  try{
   var value=await Task.Run(()=>source.Read());
   if(seq!=accountGeneration||session!=source)return;
   balance=value;
  }catch(CenterSession.Expired){if(seq==accountGeneration&&session==source)ForgetAccount();return;}
  catch{if(seq!=accountGeneration||session!=source)return;balance=null;}
  RefreshWalletText();
#if UNIFIED
  await RefreshUnifiedIdentities(source);
  if(seq!=accountGeneration||session!=source)return;
#endif
  await RefreshPersonalNavigation(source);
 }
 async Task RefreshProjectCards(CenterSession source,int seq){
  CenterSession.ProjectSnapshot snapshot;string hint;
  try{
   snapshot=await Task.Run(()=>source.ReadProjects());
   hint=snapshot.Ready?(snapshot.Grants.Length==0?"当前没有已授权项目":"选择项目以继续工作。"):
    snapshot.View==null?"项目读取失败，请重试":"暂时无法读取项目清单";
  }
  catch(CenterSession.Expired){if(seq==accountGeneration&&session==source)ForgetAccount();return;}
  catch{snapshot=new CenterSession.ProjectSnapshot(null,new Feature[0],null,false);hint="项目读取失败，请重试";}
  finally{EndPersonalTaskRead(seq);}
  if(seq!=accountGeneration||session!=source)return;
  var changed=projectHint!=hint;projectHint=hint;
  source.ApplyProjectSnapshot(snapshot);
 if(workHome!=null)workHome.IsEnabled=true;
  var grants=snapshot.Grants;
  ApplyProjects(source,grants);
#if UNIFIED
  DrawUnifiedProjectPage();
#endif
  DrawTasks();
  DrawWork();
  DrawApplications();
  if(currentView==labels["settings"])DrawConnections(source.Settings,grants);
  if(grants.Length==0)ShowProjectHint();
  if(changed&&active==null&&currentView=="我的应用")ShowView(currentView);
 }
 void ApplyProjects(CenterSession source,Feature[] grants){
  if(session!=source||source==null)return;
  var scope=source.LocalScope;
  if(grants.Length==0&&identity==null)return;
  if(identity!=null&&identity.Item3==scope&&featureButtons.Count==grants.Length&&
    System.Linq.Enumerable.All(grants,f=>System.Linq.Enumerable.Any(featureButtons.Keys,g=>g.Key.Equals(f.Key)&&g.Title==f.Title)))return;
  var allowed=new HashSet<Feature>(grants);
  // The user can open account settings before the first project response.
  bool keepSettings=active==null&&currentView==labels["settings"];
  try{
   SetProjects("center",source.Id,scope,grants,f=>session==source&&allowed.Contains(f));
   if(keepSettings&&session==source&&currentView!=labels["settings"])ShowView(labels["settings"]);
  }
  catch(InvalidDataException){ClearAccount();}
 }
 void ForgetAccount(bool showLogin=true){
#if UNIFIED
  if(showLogin&&useStandaloneLogin&&session!=null){
   centerResumeAttempted=true;
   var stored=StoredCenterSession();
   var previous=stored.Read(DateTime.UtcNow);
   var lease=session.RememberedLogin;
   if(previous!=null&&previous.Account==session.Id&&(lease==null||previous.Token==lease.Token))
    stored.Forget();
  }
#endif
  CloseLanguages();DismissAccountDialog();
 if(workHome!=null)workHome.IsEnabled=true;
  ClearWalletRecords();ordersByCart.Clear();picked.Clear();
  ClearPersonalNavigation();
  DismissWelcome();
  ResetMarket();
  CloseNote();
  ++loginGeneration;++accountGeneration;session=null;balance=null;RefreshPromotion();nextExpiry=0;
#if UNIFIED
  ClearUnifiedIdentity();
#endif
  feedbackPane=null;accountButton.Content="登录";quantity="1";shopSearch="";projectHint="正在读取项目…";ClearAccount();ShowProjectHint();
  if(showLogin&&useStandaloneLogin)ShowLogin();
 }
 async Task SignOut(){
  var previous=session;if(previous==null)return;
  ForgetAccount();
  try{await Task.Run(()=>previous.Logout());}catch{MessageBox.Show("本机已退出，服务器会话注销未确认。");}
 }
 System.Windows.Media.Imaging.BitmapSource clearMark;
 System.Windows.Media.Imaging.BitmapSource TransparentMark(){
  if(clearMark!=null)return clearMark;
  var logoSource=new System.Windows.Media.Imaging.FormatConvertedBitmap(logo,System.Windows.Media.PixelFormats.Bgra32,null,0);
  int pitch=logoSource.PixelWidth*4;
  var pixels=new byte[pitch*logoSource.PixelHeight];
  logoSource.CopyPixels(pixels,pitch,0);
  for(int i=0;i<pixels.Length;i+=4){
   int white=Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]));
   if(white>=248){pixels[i+3]=0;continue;}
   if(white<35)continue;
   int alpha=255-white;
   for(int j=0;j<3;j++)pixels[i+j]=(byte)((pixels[i+j]-white)*255/alpha);
   pixels[i+3]=(byte)(pixels[i+3]*alpha/255);
  }
  var loginMark=System.Windows.Media.Imaging.BitmapSource.Create(logoSource.PixelWidth,logoSource.PixelHeight,96,96,
    System.Windows.Media.PixelFormats.Bgra32,null,pixels,pitch);
  loginMark.Freeze();
  return clearMark=loginMark;
 }
 void AccountSettings(Panel target=null){
  if(session!=null){
#if UNIFIED
   AddAccountSettingsCard(panel,session.Label,caption=>Btn(caption,()=>AccountDialog(caption)),editNickname:account==null);
#else
   AddAccountSettingsCard(panel,session.Label,caption=>Btn(caption,()=>AccountDialog(caption)));
#endif
   return;
  }
  var stack=new StackPanel();
  var card=LoginCard(stack);
  (target??panel).Children.Add(card);
  LoginFields(target,stack,card);
 }
 Border LoginCard(StackPanel stack){
  stack.MaxWidth=308;stack.VerticalAlignment=VerticalAlignment.Center;stack.Margin=new Thickness(30,23,30,24);
  var loginMark=TransparentMark();
  Func<double,Image> mark=width=>{
   var img=new Image{Source=loginMark,Width=width,Height=width*.5,HorizontalAlignment=HorizontalAlignment.Left};
   System.Windows.Media.RenderOptions.SetBitmapScalingMode(img,System.Windows.Media.BitmapScalingMode.HighQuality);
   System.Windows.Automation.AutomationProperties.SetName(img,"玄钧AI新");return img;
  };
  var hero=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(26,22,26,14)};
  var heroLogo=mark(161.6);heroLogo.Margin=new Thickness(-6,-13,0,-2);
  hero.Children.Add(heroLogo);
  const string motto="连接你的未来";
  var slogan=new Grid{Width=149,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(2,2,0,7)};
  System.Windows.Automation.AutomationProperties.SetName(slogan,motto);
  for(int index=0;index<motto.Length;index++){
   slogan.ColumnDefinitions.Add(new ColumnDefinition{Width=index==motto.Length-1?GridLength.Auto:new GridLength(1,GridUnitType.Star)});
   var letterMark=SizedText(motto[index].ToString(),17,true);
   letterMark.Margin=new Thickness(0);Grid.SetColumn(letterMark,index);slogan.Children.Add(letterMark);
  }
  hero.Children.Add(slogan);
  var letter=new System.Windows.Media.Imaging.BitmapImage();
  letter.BeginInit();letter.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
  using(var stream=Resource("loginletter")){letter.StreamSource=stream;letter.EndInit();}
  hero.Children.Add(new Image{Source=letter,MaxWidth=349,MaxHeight=239.5,Margin=new Thickness(0,-1.5,0,-1)});
  var sky=new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Colors.White,
   System.Windows.Media.Color.FromRgb(199,224,255),90);
  sky.GradientStops.Add(new System.Windows.Media.GradientStop(System.Windows.Media.Colors.White,.18));
  var art=new Border{Background=sky,
   CornerRadius=new CornerRadius(18,0,0,18),Child=hero};
  var layout=new Grid();
  var left=new ColumnDefinition();
  layout.ColumnDefinitions.Add(left);layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(56,GridUnitType.Star)});
  layout.Children.Add(art);Grid.SetColumn(stack,1);layout.Children.Add(stack);
  layout.SizeChanged+=(s,e)=>{
   bool wide=layout.ActualWidth>=540;
   left.Width=wide?new GridLength(44,GridUnitType.Star):new GridLength(0);
   art.Visibility=wide?Visibility.Visible:Visibility.Collapsed;
  };
  var card=new Border{Background=Ink("#ffffff"),BorderBrush=Ink("#dce9ff"),BorderThickness=new Thickness(1),
   CornerRadius=new CornerRadius(18),MaxWidth=1060,Child=layout,Margin=new Thickness(4,10,4,8)};
  return card;
 }
 void LoginFields(Panel target,StackPanel stack,Border card){
  var heading=new StackPanel{Orientation=Orientation.Horizontal};
  var title=Text("登录",26,true);title.Margin=new Thickness(9,6,4,4);title.VerticalAlignment=VerticalAlignment.Center;
  heading.Children.Add(title);stack.Children.Add(heading);
  var email=new TextBox{MaxWidth=300,Padding=new Thickness(10,6,10,6),Background=Ink("#f7faff"),BorderBrush=Ink("#657f9f")};var password=new PasswordBox{MaxWidth=300,Padding=new Thickness(10,6,10,6),Background=Ink("#f7faff"),BorderBrush=Ink("#657f9f")};
  var mailBox=new Grid{MaxWidth=300};
  mailBox.Children.Add(email);
  email.ToolTip="邮箱";
  stack.Children.Add(Text("邮箱"));stack.Children.Add(mailBox);stack.Children.Add(Text("密码"));
#if UNIFIED
  bool standalone=useStandaloneLogin&&target!=null;
  var savedAddress=standalone?NativeLoginChoice.Read():null;
  var savePassword=new CheckBox{Name="SavePassword",Content=Translate("保存密码"),IsChecked=savedAddress!=null,
   VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(4,4,10,4)};
  var autoLogin=new CheckBox{Name="AutoLogin",Content=Translate("自动登录"),IsChecked=standalone&&NativeLoginChoice.Auto,
   VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(4)};
  var choices=new WrapPanel{MaxWidth=300};
  var mask=Text("••••••••",14);
  mask.Margin=new Thickness(13,0,0,0);mask.VerticalAlignment=VerticalAlignment.Center;
  mask.IsHitTestVisible=false;mask.Visibility=savedAddress==null?Visibility.Collapsed:Visibility.Visible;
  if(standalone){
   var field=new Grid{MaxWidth=300};
   field.Children.Add(password);field.Children.Add(mask);stack.Children.Add(field);
   choices.Children.Add(savePassword);choices.Children.Add(autoLogin);stack.Children.Add(choices);
   if(savedAddress!=null)email.Text=savedAddress;
  }else stack.Children.Add(password);
#else
  stack.Children.Add(password);
#endif
  var note=Text("");var login=Primary("登录",()=>{});stack.Children.Add(note);
  var actions=new WrapPanel{Margin=new Thickness(0,8,0,0),HorizontalAlignment=HorizontalAlignment.Center};login.HorizontalAlignment=HorizontalAlignment.Center;
  login.Width=290;stack.SizeChanged+=(s,e)=>login.Width=Math.Min(290,Math.Max(90,stack.ActualWidth-8));login.Background=Ink("#2056df");
  email.MinHeight=password.MinHeight=35;email.Background=password.Background=System.Windows.Media.Brushes.White;
  email.BorderBrush=password.BorderBrush=Ink("#aab1bd");
  actions.Children.Add(login);
  bool justRegistered=false;
  Action<bool> open=reset=>{
#if UNIFIED
   if(standalone){
    mask.Visibility=Visibility.Collapsed;
   }
#endif
   password.Clear();login.IsDefault=false;card.Visibility=Visibility.Collapsed;
   Access(reset,email.Text.Trim(),(address,secret,message)=>{
    card.Visibility=Visibility.Visible;login.IsDefault=true;email.Text=address;note.Text=message;
    if(secret!=null){justRegistered=true;password.Password=secret;login.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    else{
#if UNIFIED
     if(standalone&&savedAddress!=null&&savePassword.IsChecked==true&&
        String.Equals(savedAddress,address,StringComparison.OrdinalIgnoreCase))
      mask.Visibility=Visibility.Visible;
#endif
     password.Focus();
    }
   },target,false,resetAddress=>{
#if UNIFIED
    if(standalone&&savedAddress!=null&&String.Equals(savedAddress,resetAddress,StringComparison.OrdinalIgnoreCase))
     savePassword.IsChecked=false;
#endif
   });
  };
  var join=Btn("注册账号",()=>open(false));join.Name="Join";
  var forgot=Btn("忘记密码",()=>open(true));forgot.Name="Forgot";
  email.Margin=new Thickness(1.8,4,0,0);password.MaxWidth=299;password.Margin=new Thickness(1.8,1,0,-1);
  actions.Margin=new Thickness(1,2,0,-1);login.MinHeight=login.Height=34;
  foreach(var button in new[]{login,join,forgot}){
   button.Template=FlatLoginButton;button.Padding=new Thickness(12,5,12,5);
   button.BorderBrush=button==login?Ink("#a2b6e9"):Ink("#dce8ff");
  }
  join.Height=forgot.Height=38;join.MaxWidth=forgot.MaxWidth=79;join.Margin=forgot.Margin=new Thickness(4,4,4,3);
  var linksRow=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,MaxWidth=174,
   RenderTransform=new System.Windows.Media.TranslateTransform(0,1)};
  linksRow.Children.Add(join);linksRow.Children.Add(forgot);
  stack.Children.Add(actions);
#if UNIFIED
  if(target!=null){
   var help=Btn("紧急求助",()=>{
    if(!login.IsEnabled||!card.IsVisible)return;
    password.Clear();login.IsDefault=false;card.Visibility=Visibility.Collapsed;
    ShowUnifiedLoginHelp(target,()=>{
     card.Visibility=Visibility.Visible;login.IsDefault=true;password.Focus();
    });
   });
   help.Name="LoginHelp";help.Template=FlatLoginButton;help.BorderBrush=System.Windows.Media.Brushes.Transparent;
   help.Padding=join.Padding;help.Margin=join.Margin;help.MaxWidth=join.MaxWidth;help.Height=join.Height;
   linksRow.MaxWidth=261;
   help.SetBinding(IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=login});
   linksRow.Children.Add(help);
  }
#endif
  stack.Children.Add(linksRow);
  email.Name="LoginEmail";password.Name="LoginPassword";login.Name="LoginSubmit";
  login.IsDefault=true;
  System.Windows.Automation.AutomationProperties.SetName(email,"邮箱");
  System.Windows.Automation.AutomationProperties.SetName(password,"密码");
  var normal=password.BorderBrush;
#if UNIFIED
  centerResumeNote=note;
#endif
  Action clear=()=>{loginGeneration++;password.BorderBrush=normal;note.Text="";note.Foreground=Ink("#49617f");};
  email.TextChanged+=(s,e)=>clear();password.PasswordChanged+=(s,e)=>clear();
#if UNIFIED
  if(standalone){
   bool switching=false;
   password.PasswordChanged+=(s,e)=>mask.Visibility=Visibility.Collapsed;
   email.TextChanged+=(s,e)=>{
    mask.Visibility=Visibility.Collapsed;
    password.Clear();
    if(savedAddress!=null&&!String.Equals(email.Text.Trim(),savedAddress,StringComparison.OrdinalIgnoreCase)){
     // Changing accounts is not permission to remember another user's password.
     switching=true;savePassword.IsChecked=false;switching=false;
     savedAddress=null;
    }
   };
   savePassword.Unchecked+=(s,e)=>{
    mask.Visibility=Visibility.Collapsed;
    if(switching||savedAddress==null)return;
    if(NativeLoginChoice.Read(savedAddress,null,true)!=null)note.Text="无法删除已保存的密码，请检查 Windows 凭据管理器。";
    else savedAddress=null;
   };
   autoLogin.Click+=(s,e)=>{
    clear();
    if(!NativeLoginChoice.SetAuto(autoLogin.IsChecked==true))note.Text="无法保存自动登录设置。";
   };
  }
#endif
  login.Click+=async(s,e)=>{
   if(!login.IsEnabled)return;
   bool greet=justRegistered;justRegistered=false;
   var address=email.Text.Trim();var secret=password.Password;
#if UNIFIED
   bool fromSaved=standalone&&savePassword.IsChecked==true&&secret.Length==0&&mask.Visibility==Visibility.Visible&&
    String.Equals(savedAddress,address,StringComparison.OrdinalIgnoreCase);
   if(fromSaved)secret=NativeLoginChoice.Read(address);
   if(fromSaved&&String.IsNullOrEmpty(secret)){
    mask.Visibility=Visibility.Collapsed;note.Text="无法读取已保存的密码，请重新输入。";password.Focus();return;
   }
#endif
   if(!address.Contains("@")||String.IsNullOrEmpty(secret)){note.Text="请填写邮箱和密码。";return;}
#if UNIFIED
   choices.IsEnabled=false;
#endif
   password.Clear();actions.IsEnabled=false;linksRow.IsEnabled=false;login.IsEnabled=false;note.Text="正在验证账号…";
   var candidate=new CenterSession();int seq=++loginGeneration;
   try{
#if UNIFIED
    bool remember=standalone&&autoLogin.IsChecked==true;
    await Task.Run(()=>candidate.Login(address,secret,useStandaloneLogin));
    var edition=LastEdition(candidate.Id);
    var restored=await RestoreEdition(candidate,edition);
#else
    await Task.Run(()=>candidate.Login(address,secret));
#endif
    if(seq!=loginGeneration||!login.IsLoaded||session!=null){
     try{await Task.Run(()=>candidate.Logout());}catch{System.Diagnostics.Trace.WriteLine("Stale login logout not confirmed");}
     return;
    }
#if UNIFIED
    bool saveFailed=false,choiceFailed=false;
    if(standalone){
     if(savePassword.IsChecked==true&&!fromSaved)
      saveFailed=!NativeLoginChoice.Save(address,candidate.Id,secret);
     choiceFailed=!NativeLoginChoice.SetAuto(remember);
    }
    secret=null;
    OpenVerifiedUnifiedAccount(candidate,edition,restored,remember);
    if(saveFailed||choiceFailed)MessageBox.Show(this,saveFailed?"已登录，但未能保存密码。":"已登录，但未能保存自动登录设置。");
#else
    ForgetAccount(false);session=candidate;ShowProjectHint();DrawChatList();
    ShowView("工作台");
#endif
    await RefreshAccount();
    if(greet&&session==candidate&&IsActive)Welcome(candidate);
   }catch(CenterSession.CredentialsRejected){
#if UNIFIED
    if(fromSaved)savePassword.IsChecked=false;
#endif
    note.Text="邮箱或密码错误，请重试。";password.BorderBrush=Ink("#c52e27");password.Focus();
   }catch(CenterSession.Throttled){note.Text="登录尝试过于频繁，请稍后再试。";}
   catch(CenterSession.Expired){note.Text="登录请求未通过验证，请重新登录。";}
   catch{note.Text="无法确认登录结果，请检查网络。";}
   finally{
#if UNIFIED
    choices.IsEnabled=true;
    if(fromSaved&&login.IsLoaded&&session==null&&savePassword.IsChecked==true&&
       String.Equals(savedAddress,email.Text.Trim(),StringComparison.OrdinalIgnoreCase)&&password.SecurePassword.Length==0)
     mask.Visibility=Visibility.Visible;
#endif
    secret=null;actions.IsEnabled=true;linksRow.IsEnabled=true;login.IsEnabled=true;if(login.IsLoaded)note.Foreground=Ink("#b82222");
   }
  };
 }
}
