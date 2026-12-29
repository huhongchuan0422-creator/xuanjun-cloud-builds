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
 sealed class CenterSession {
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
  public bool ProjectsReady{get;private set;}
  public Feature[] ReadProjects(){
   if(String.IsNullOrEmpty(Id))throw new Expired();
   Settings=null;Applications=null;ProjectsReady=false;
   ProjectList view;
   try{view=Call<ProjectList>("workspace");}
   catch(Expired){Check();return new Feature[0];}
   if(view==null||view.user_id!=Id||view.schemaVersion!=1)throw new InvalidDataException();
   if(view.sources==null||view.projects==null)throw new InvalidDataException();
   ProjectsReady=view.sources["projects"]=="ready";
   if(!ProjectsReady){
    if(view.projects.Length!=0)throw new InvalidDataException();
    Applications=view;
    return new Feature[0];
   }
   var rows=new List<Feature>();
   foreach(var p in view.projects){
    if(!System.Text.RegularExpressions.Regex.IsMatch(p.draft_scope??"",@"\A[a-f0-9]{64}\z")||p.revision<=0||String.IsNullOrWhiteSpace(p.role)||String.IsNullOrWhiteSpace(p.id)||String.IsNullOrWhiteSpace(p.title))throw new InvalidDataException();
    rows.Add(new Feature(p.id,p.draft_scope,"notes",p.title,"项目资料","项目笔记"));
   }
   string state;
   if(view.sources.TryGetValue("settings",out state)&&state=="ready"&&view.settings!=null){
    var keys=new HashSet<string>();
    foreach(var item in view.settings){
     if(item==null||!keys.Add(item.capability)||!KnownSetting(item)||item.uses==null||item.uses.Length==0)throw new InvalidDataException();
     var seen=new HashSet<string>();
     foreach(var u in item.uses){
      if(u==null||!seen.Add(u.project)||u.required<1||u.configured<0||u.configured>u.required||
         !Array.Exists(view.projects,x=>x.id==u.project&&x.revision.ToString(System.Globalization.CultureInfo.InvariantCulture)==u.revision))throw new InvalidDataException();
     }
    }
    Settings=view.settings;
   }
   Applications=view;return rows.ToArray();
  }
  readonly CookieContainer jar=new CookieContainer();
  public string Id{get;private set;}
  public string Label{get;private set;}
  public long TrialEnd{get;private set;}
  public sealed class Expired:Exception{}
  public sealed class WalletRejected:Exception{}
  public sealed class CredentialsRejected:Exception{}
  public sealed class Throttled:Exception{}
  public sealed class LoginIssue {public string code{get;set;}}
  public sealed class Person {public object[] projects{get;set;}public string user_id{get;set;}public string account_masked{get;set;}public string account_status{get;set;}public bool geo_only{get;set;}public long? collab_registered_at{get;set;}}
  public sealed class Coupon {public string currency{get;set;}public bool usable{get;set;}public long remainingFen{get;set;}public long remainingUses{get;set;}public long expires{get;set;}}
  public sealed class GiftLot {public long expires{get;set;} public long remaining{get;set;}}
  public sealed class Gift {public string key{get;set;} public long remaining{get;set;} public GiftLot[] lots{get;set;}}
  public sealed class PackLot {public long? expires{get;set;}public long availableFen{get;set;}public string scope{get;set;}}
  public sealed class PackOfferTerms {public int? faceFen{get;set;}public string scope{get;set;}public int? availablePacks{get;set;}public int? unitFen{get;set;}public int? ecvPerPack{get;set;}public int? maxPacks{get;set;}}
  public sealed class Packs {public PackOfferTerms offer{get;set;}public int? remainingPacks{get;set;}public string currency{get;set;}public long? availableFen{get;set;}public PackLot[] lots{get;set;}}
  public sealed class InviteTickets {public int count{get;set;}public int faceFen{get;set;}public long? nextExpiry{get;set;}}
  public sealed class StoredFunds {public string currency{get;set;}public long? availableBalance{get;set;}}
  public sealed class Benefits {public Statement statement{get;set;}public StoredFunds storedWallet{get;set;}public InviteTickets invitationCoupons{get;set;}public bool verifiedOwner;public Packs servicePacks{get;set;}public Gift[] serviceGifts{get;set;}public string rule{get;set;}public bool empty{get;set;}public long? registrationECV{get;set;}public long? referralECV{get;set;}public Coupon coupon{get;set;}}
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
  public StatementPage StatementAfter(string cursor){
   var owner=Id;
   if(String.IsNullOrEmpty(owner)||String.IsNullOrEmpty(marketProof))throw new Expired();
   if(String.IsNullOrWhiteSpace(cursor)||cursor.Length>256)throw new InvalidDataException();
   var page=Call<StatementPage>("wallet_order",new{op="statement_page",cursor});
   if(Id!=owner||page==null||page.user_id!=owner||page.entries==null||page.entries.Length>100||
      page.nextCursor!=null&&(page.entries.Length==0||page.nextCursor.Length>256||String.IsNullOrWhiteSpace(page.nextCursor)))
    throw new InvalidDataException();
   return page;
  }
  public sealed class Reply:Base {public Benefits benefits{get;set;}public string user_id{get;set;}}
  public class Base {public string rule{get;set;}public bool empty{get;set;}public long? registrationECV{get;set;}public long? referralECV{get;set;}public Coupon coupon{get;set;}}
  sealed class LoginProof {public string csrf{get;set;}public string user_id{get;set;}}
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
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   return Call<PersonalizationQuote>("personalization_quote",new{changes});
  }
  public sealed class PersonalizationQuote{
   public string currency{get;set;}
   public string usdtQuote{get;set;}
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
  public T Collaboration<T>(object data){
   if(String.IsNullOrEmpty(Id))throw new Expired();
   return Call<T>("collaboration",data);
  }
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
      !result.storedFen.HasValue||result.storedFen<0||result.storedFen>9007199254740991L||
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
          grant.key==key&&grant.expires>0&&grant.components!=null&&Array.IndexOf(grant.components,key)>=0;
  }
  public T WalletSaas<T>(string workspace,string operation,object parameters){
   if(String.IsNullOrEmpty(Id)||String.IsNullOrEmpty(marketProof))throw new Expired();
   if(String.IsNullOrWhiteSpace(workspace))throw new InvalidDataException();
   return Call<T>("wallet_order",new{op="saas",workspace,operation,@params=parameters});
  }
  T Call<T>(string op,object body=null,int maxJsonLength=262144){
   var json=new JavaScriptSerializer{MaxJsonLength=maxJsonLength};
   var r=(HttpWebRequest)WebRequest.Create(Origin+(op=="collaboration"?"/customer/workspace/api/":"/customer/center/api/")+op);
   r.AllowAutoRedirect=false;r.Timeout=10000;r.ReadWriteTimeout=10000;r.KeepAlive=false;
   r.CookieContainer=jar;r.UserAgent="XuanjunDesktop/1.0";r.Accept="application/json";
   r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
   if(op=="feedback"){r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);r.Headers["X-CSRF-Token"]=marketProof;}
   if(op=="chat-files"||op=="received_discussions"||op=="personalization_quote")r.Headers["X-CSRF-Token"]=marketProof;
   if((op=="workspace"||op=="chat-files")&&body!=null)r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);
   if(op=="market"||op=="referral"||op=="workspace")r.Headers["X-CSRF-Token"]=marketProof;
   if(op=="collaboration"||op=="market"||op=="referral")r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);
   if(op=="received_discussions"){r.Headers["Origin"]=Origin;r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);}
   if(op=="workspace"){r.Headers["Origin"]=Origin;r.Headers["X-XJ-Workspace"]="windows-v1";}
   if(op=="benefits")r.Headers["X-XJ-Benefits-View"]="workspace-v1";
    if(op=="wallet_order"){
     r.Headers["X-CSRF-Token"]=marketProof;
     r.Headers["X-Desktop-Account"]=Uri.EscapeDataString(Id);
    }
   try{
    if(body!=null){
     r.Method="POST";r.ContentType="application/json";r.Headers["Origin"]=Origin;
     var bytes=Encoding.UTF8.GetBytes(json.Serialize(body));
     try{r.ContentLength=bytes.Length;using(var s=r.GetRequestStream())s.Write(bytes,0,bytes.Length);}
     finally{Array.Clear(bytes,0,bytes.Length);}
    }
    using(var res=(HttpWebResponse)r.GetResponse()){
     if(res.StatusCode!=HttpStatusCode.OK||!res.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
     using(var stream=new StreamReader(res.GetResponseStream(),Encoding.UTF8)){
      var buf=new char[maxJsonLength+1];var length=stream.ReadBlock(buf,0,buf.Length);
      if(length==buf.Length)throw new InvalidDataException();
      return json.Deserialize<T>(new string(buf,0,length));
     }
    }
   }catch(WebException ex){
    using(var resp=ex.Response as HttpWebResponse){
     if(resp!=null&&op=="workspace"&&body!=null&&(int)resp.StatusCode==403)throw new InvalidOperationException("SETTINGS_CHANGED");
     if(resp!=null&&op=="collaboration"&&((int)resp.StatusCode==403||(int)resp.StatusCode==404))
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
     if(resp!=null&&(op=="wallet_order"||op=="received_discussions")&&(int)resp.StatusCode==403){
      // The wallet also uses 403 for order-level refusals. Verify the original session independently.
      var uid=Id;
      if(String.IsNullOrEmpty(uid))throw new Expired();
      resp.Close();
      var me=Call<Person>("me");
      if(me==null||me.user_id!=uid||Id!=uid)throw new Expired();if(op=="received_discussions")throw new InvalidOperationException("DISCUSSION_ACCESS");
      throw new WalletRejected();
     }
     if(resp!=null&&((int)resp.StatusCode==401||(int)resp.StatusCode==403))throw new Expired();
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
  void Check(){
   var p=Call<Person>("me");
   if(p==null||String.IsNullOrWhiteSpace(p.user_id)||(Id!=null&&Id!=p.user_id))throw new Expired();

   Id=p.user_id;Label=String.IsNullOrWhiteSpace(p.account_masked)?"我的账号":p.account_masked;
   TrialEnd=p.collab_registered_at.HasValue&&p.collab_registered_at>0&&p.collab_registered_at<253401000000L?p.collab_registered_at.Value+604800:0;
  }
  public void Login(string email,string password){
   if(Id!=null)throw new InvalidOperationException();
   var proof=Call<LoginProof>("login",new {email,password});
   Check();
   if(proof==null||proof.user_id!=Id||String.IsNullOrEmpty(proof.csrf))throw new Expired();
   marketProof=proof.csrf;
  }
  public Benefits Read(){
   if(String.IsNullOrEmpty(Id))throw new Expired();
   Check();var r=Call<Reply>("benefits");Check();
   if(r==null||r.user_id!=null&&r.user_id!=Id)throw new Expired();
   var v=r.user_id==null?new Benefits{rule=r.rule,empty=r.empty,coupon=r.coupon,registrationECV=r.registrationECV,referralECV=r.referralECV}:r.benefits;
   if(v==null||v.rule!="WEB-23")throw new InvalidDataException();
   v.verifiedOwner=r.user_id==Id;return v;
  }
  public void Logout(){Applications=null;Settings=null;marketProof=null;Id=null;Label=null;TrialEnd=0;Call<object>("logout",new {});}
 }
 CenterSession session;
 CenterSession.Benefits balance;
 Button accountButton;
 int accountGeneration;
 // Losing focus invalidates account snapshots, not the pending login.
 int loginGeneration;
 readonly DispatcherTimer refreshAccount=new DispatcherTimer{Interval=TimeSpan.FromSeconds(60)};
 readonly DispatcherTimer expireBenefit=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 long nextExpiry;
 static long Now(){return (long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;}
 static string Beijing(long t){return new DateTime(1970,1,1).AddSeconds(t).AddHours(8).ToString("yyyy/MM/dd HH:mm")+" 北京时间";}
 string BenefitText(){
  if(session==null)return "登录后查看新人会员、新人券和生态权益值";
  var lines=new List<string>();long now=Now();nextExpiry=0;
  if(session.TrialEnd>now&&session.TrialEnd<=now+604800){
   lines.Add("7 天免费会员 · "+Beijing(session.TrialEnd)+" 到期");nextExpiry=session.TrialEnd;
  }
  if(balance==null)lines.Add("未取得本人权益，请刷新重试。");
  else if(balance.empty){if(balance.serviceGifts==null)lines.Add("暂无新人券或积分记录");}
  else{
   var invites=balance.verifiedOwner?balance.invitationCoupons:null;
   if(invites!=null&&invites.faceFen==10000&&invites.count>0&&invites.count<=50&&invites.nextExpiry>now&&invites.nextExpiry<253401000000L){
    lines.Add("邀请抵扣券 ¥100 × "+invites.count+" 张 · 最早到期 "+Beijing(invites.nextExpiry.Value));
    lines.Add("每单限一张，最高抵自营服务费的 50%。用后余款失效，不与新人券或服务包同用。");
    if(nextExpiry==0||invites.nextExpiry.Value<nextExpiry)nextExpiry=invites.nextExpiry.Value;
   }
   var c=balance.coupon;
   if(c!=null&&c.currency=="CNY"&&c.expires>0&&c.expires<253401000000L&&c.remainingFen>=0&&c.remainingFen<=100000&&c.remainingUses>=0&&c.remainingUses<=5){
    if(c.usable&&c.remainingFen>0&&c.remainingUses>0&&c.expires>now){
     lines.Add("新人抵扣券 ¥"+(c.remainingFen/100m).ToString("F2")+" · 剩余抵扣次数 "+c.remainingUses+" 次");
     lines.Add("90 天内最多抵扣 5 笔订单 · "+Beijing(c.expires)+" 到期");
     if(nextExpiry==0||c.expires<nextExpiry)nextExpiry=c.expires;
    }else lines.Add("新人券 · 当前不可用");
   }
   if(balance.registrationECV>=0)lines.Add("注册权益值 "+balance.registrationECV+" ECV");
   if(balance.referralECV>=0)lines.Add("推荐权益值 "+balance.referralECV+" ECV");
   if(lines.Count==0)lines.Add("暂无已核实的权益明细");
  }
  if(balance!=null&&balance.serviceGifts!=null){
   foreach(var gift in balance.serviceGifts){
    if(gift==null||gift.lots==null||(gift.key!="geo"&&gift.key!="patent-research"))continue;
    foreach(var lot in gift.lots){
     if(lot==null||lot.remaining<=0||lot.expires<=now||lot.expires>=253401000000L)continue;
     lines.Add((gift.key=="geo"?"GEO 系统 · "+lot.remaining+" 个品牌首月免费":"专利系统 · 免费 "+lot.remaining+" 件")+" · "+Beijing(lot.expires)+" 前使用");
     if(nextExpiry==0||lot.expires<nextExpiry)nextExpiry=lot.expires;
    }
   }
  }
  return lines.Count==0?"暂无发放记录":String.Join(Environment.NewLine,lines);
 }
 TextBlock packText,storedText;
 string StoredText(){
  if(session==null)return "登录后查看本人账本";
  var stored=balance!=null&&balance.verifiedOwner?balance.storedWallet:null;
  if(stored==null||stored.currency!="CNY"||!stored.availableBalance.HasValue||
     stored.availableBalance<0||stored.availableBalance>9007199254740991L)return "暂未取得本人账本";
  return "¥"+(stored.availableBalance.Value/100m).ToString("N2",System.Globalization.CultureInfo.InvariantCulture);
 }
 string PackText(){
  if(session==null)return "登录后查看本人服务包";
  const string unknown="暂未取得本人服务包账本";
  var pack=balance==null?null:balance.servicePacks;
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
   if(lot.expires.HasValue)lines.Add("其中 ¥"+(lot.availableFen/100m).ToString("F2")+" 于 "+Beijing(lot.expires.Value)+" 到期");
   if(lot.expires.HasValue&&(next==0||next>lot.expires.Value))next=lot.expires.Value;
  }
  if(total!=pack.availableFen)return unknown;
  if(next!=0&&(nextExpiry==0||next<nextExpiry))nextExpiry=next;
  lines.Insert(0,"通用服务余额 ¥"+(active/100m).ToString("F2")+" · 平台自营服务专用 · 长期有效 · 可分次使用");
  return String.Join(Environment.NewLine,lines);
 }
 void RenderPackBalance(){
  if(packText==null)return;
  packText.RenderTransform=System.Windows.Media.Transform.Identity;
  string description=PackText();packText.ToolTip=null;
  const string label="通用服务余额 ";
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
  packText.Inlines.Add("仅用于适用的平台自营服务");
  int extra=description.IndexOf(Environment.NewLine,StringComparison.Ordinal);
  if(extra>=0)packText.Inlines.Add(description.Substring(extra));
  packText.ToolTip="平台自营服务专用 · 长期有效 · 可分次使用";
 }
 void RefreshWalletText(){
  RefreshPromotion();
  if(summaryText!=null)summaryText.Text=BenefitText();
  if(storedText!=null)storedText.Text=StoredText();
  RenderPackBalance();
  if(packEstimate!=null)packEstimate();
  if(refreshStatement!=null)refreshStatement();
 }
 TextBlock summaryText;
 static void BenefitCardStyle(Border card){
  card.CornerRadius=new CornerRadius(12);card.BorderThickness=new Thickness(0);
  card.Padding=new Thickness(14,16,14,15);card.Margin=new Thickness(5,6,5,4);
  var title=(TextBlock)((StackPanel)card.Child).Children[0];
  title.FontSize=14.5;title.Margin=new Thickness(4,4,4,8);
 }
 void Summary(){
  var box=Card("我的权益",BenefitText());
  summaryText=(TextBlock)((StackPanel)box.Child).Children[1];
  if(session!=null){
   bool benefitPage=currentView==labels["benefits"];
   Button refresh=null;
   refresh=Btn("刷新权益",async()=>{
    if(!benefitPage){await RefreshAccount();return;}
    if(!refresh.IsEnabled)return;
    refresh.IsEnabled=false;
    System.Windows.Automation.AutomationProperties.SetItemStatus(refresh,"正在刷新");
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
    if(currentView==labels["benefits"]){BenefitCardStyle(box);refresh.Template=FlatLoginButton;refresh.MinHeight=38;refresh.HorizontalAlignment=HorizontalAlignment.Stretch;}
    ((StackPanel)box.Child).Children.Add(refresh);
   }
  }
  else ((StackPanel)box.Child).Children.Add(Primary("登录",()=>ShowView(labels["settings"])));
 }
 void InitAccount(DockPanel head){
  var menu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  var settingsOption=new MenuItem{Header="设置"};
  var logoutOption=new MenuItem{Header="退出登录"};
  settingsOption.Click+=(s,e)=>ShowView(labels["settings"]);
  logoutOption.Click+=async(s,e)=>await SignOut();
  var toolsOption=new MenuItem{Header="桌面工具"};toolsOption.Click+=(s,e)=>ShowView("桌面工具");
  menu.Items.Add(toolsOption);menu.Items.Add(settingsOption);menu.Items.Add(logoutOption);
  accountButton=Btn("登录",()=>{
   if(session==null){ShowView("工作台");return;}
   menu.IsOpen=true;
  });
  menu.PlacementTarget=accountButton;
  accountButton.MaxWidth=106;accountButton.Padding=new Thickness(6,3,6,3);accountButton.BorderThickness=new Thickness(0);
  accountButton.VerticalAlignment=VerticalAlignment.Center;Add(head,accountButton,Dock.Right);
  refreshAccount.Tick+=async(s,e)=>{if(IsActive)await RefreshAccount();};
  expireBenefit.Tick+=(s,e)=>{if(welcome!=null&&Now()>=welcomeEnd)DismissWelcome();if(nextExpiry!=0&&Now()>=nextExpiry)RefreshWalletText();if(appExpiry>0&&Now()>=appExpiry)DrawApplications();if(workExpiry>0&&Now()>=workExpiry)DrawWork();if(dispatchExpiry>0&&Now()>=dispatchExpiry)DrawTasks();};
  Deactivated+=(s,e)=>{
   DismissWelcome();SaveNote();accountGeneration++;balance=null;RefreshPromotion();
   // The empty dashboard contains only public overview data. All account-backed cards still clear on blur.
   if(workHome!=null&&!(currentView=="工作台"&&landingOrbit!=null&&workHome.Children.Count==1&&workHome.Children[0]==landingOrbit))
    workHome.Children.Clear();
   if(personalTasks!=null)personalTasks.Children.Clear();if(packEstimate!=null)packEstimate();if(applicationsPanel!=null)applicationsPanel.Children.Clear();if(connections!=null)connections.Children.Clear();if(summaryText!=null)summaryText.Text="";if(storedText!=null)storedText.Text="";if(packText!=null)packText.Text="";
  };
  Deactivated+=(s,e)=>InvalidateWalletRecords();
  Activated+=async(s,e)=>{
   if(session==null)return;
   // Private cards were removed on blur. Do not expose stale data while the account refresh runs.
   if(currentView=="工作台"&&workHome!=null&&workHome.Children.Count==0)
    workHome.Children.Add(Text("正在读取项目…"));
   await RefreshAccount();
  };
  Closing+=(s,e)=>{if(!SaveNote()&&MessageBox.Show("项目笔记未能保存。仍然退出？","保存失败",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;};
  Closed+=(s,e)=>{loginGeneration++;accountGeneration++;refreshAccount.Stop();expireBenefit.Stop();};
  refreshAccount.Start();expireBenefit.Start();
 }
 async Task RefreshAccount(){
  var source=session;if(source==null)return;DismissWelcome();int seq=++accountGeneration;
  try{
   var value=await Task.Run(()=>source.Read());
   if(seq!=accountGeneration||session!=source)return;
   balance=value;
  }catch(CenterSession.Expired){if(seq==accountGeneration)ForgetAccount();return;}
  catch{if(seq!=accountGeneration)return;balance=null;}
  RefreshWalletText();
  Feature[] grants;string hint;
  try{grants=await Task.Run(()=>source.ReadProjects());hint=source.ProjectsReady?"当前没有已授权项目":"暂时无法读取项目清单";}
  catch(CenterSession.Expired){if(seq==accountGeneration)ForgetAccount();return;}
  catch{grants=new Feature[0];hint="项目读取失败，请重试";}
  if(seq!=accountGeneration||session!=source)return;
  var changed=projectHint!=hint;projectHint=hint;
  ApplyProjects(source,grants);
  await RefreshPersonalNavigation(source);
  if(seq!=accountGeneration||session!=source)return;
  DrawTasks();
  DrawWork();
  DrawApplications();
  if(currentView==labels["settings"])DrawConnections(source.Settings,grants);
  if(grants.Length==0)ShowProjectHint();
  if(changed&&active==null&&(currentView=="工作台"||currentView=="我的应用"))ShowView(currentView);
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
  CloseLanguages();DismissAccountDialog();
  ClearWalletRecords();ordersByCart.Clear();picked.Clear();
  ClearPersonalNavigation();
  DismissWelcome();
  ResetMarket();
  CloseNote();
  ++loginGeneration;++accountGeneration;session=null;balance=null;RefreshPromotion();nextExpiry=0;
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
   var c=Card(labels["account"],session.Label);c.Margin=new Thickness(5,10,5,4.5);
   var content=c.Child;c.Child=null;c.MinHeight=92;
   c.BorderThickness=new Thickness(0);
   var accountBody=(StackPanel)content;accountBody.VerticalAlignment=VerticalAlignment.Center;accountBody.Margin=new Thickness(0,0,0,8);
   ((TextBlock)accountBody.Children[0]).Margin=new Thickness(4,4,4,6);
   var row=new DockPanel();var actionsRow=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
   foreach(var titleText in new[]{"修改密码","忘记密码","退出登录"}){
    var action=Btn(titleText,()=>AccountDialog(titleText));action.Padding=new Thickness(12,4,12,4);
    actionsRow.Children.Add(action);
   }
   Add(row,actionsRow,Dock.Right);row.Children.Add(content);c.Child=row;
   return;
  }
  var stack=new StackPanel{MaxWidth=308,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(30,23,30,24)};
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
  (target??panel).Children.Add(card);
  var heading=new StackPanel{Orientation=Orientation.Horizontal};
  var title=Text("登录",26,true);title.Margin=new Thickness(9,6,4,4);title.VerticalAlignment=VerticalAlignment.Center;
  heading.Children.Add(title);stack.Children.Add(heading);
  var email=new TextBox{MaxWidth=300,Padding=new Thickness(10,6,10,6),Background=Ink("#f7faff"),BorderBrush=Ink("#657f9f")};var password=new PasswordBox{MaxWidth=300,Padding=new Thickness(10,6,10,6),Background=Ink("#f7faff"),BorderBrush=Ink("#657f9f")};
  var mailBox=new Grid{MaxWidth=300};
  mailBox.Children.Add(email);
  email.ToolTip="邮箱";
  stack.Children.Add(Text("邮箱"));stack.Children.Add(mailBox);stack.Children.Add(Text("密码"));stack.Children.Add(password);
  var note=Text("");var login=Primary("登录",()=>{});stack.Children.Add(note);
  var actions=new WrapPanel{Margin=new Thickness(0,8,0,0),HorizontalAlignment=HorizontalAlignment.Center};login.HorizontalAlignment=HorizontalAlignment.Center;
  login.Width=290;stack.SizeChanged+=(s,e)=>login.Width=Math.Min(290,Math.Max(90,stack.ActualWidth-8));login.Background=Ink("#2056df");
  email.MinHeight=password.MinHeight=35;email.Background=password.Background=System.Windows.Media.Brushes.White;
  email.BorderBrush=password.BorderBrush=Ink("#aab1bd");
  actions.Children.Add(login);
  bool justRegistered=false;
  Action<bool> open=reset=>{
   password.Clear();card.Visibility=Visibility.Collapsed;
   Access(reset,email.Text.Trim(),(address,secret,message)=>{
    card.Visibility=Visibility.Visible;email.Text=address;note.Text=message;
    if(secret!=null){justRegistered=true;password.Password=secret;login.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    else password.Focus();
   },target);
  };
  var join=Btn("注册账号",()=>open(false));join.Name="Join";
  var forgot=Btn("忘记密码",()=>open(true));forgot.Name="Forgot";
  email.Margin=new Thickness(1.8,4,0,0);password.MaxWidth=299;password.Margin=new Thickness(1.8,1,0,-1);
  actions.Margin=new Thickness(1,2,0,-1);login.MinHeight=login.Height=34;
  foreach(var button in new[]{login,join,forgot}){
   button.Template=FlatLoginButton;button.Padding=new Thickness(12,5,12,5);
   button.BorderBrush=button==login?Ink("#a2b6e9"):Ink("#dce8ff");
  }
  join.Height=forgot.Height=38;join.Width=forgot.Width=79;join.Margin=forgot.Margin=new Thickness(4,4,4,3);
  var linksRow=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,RenderTransform=new System.Windows.Media.TranslateTransform(0,1)};
  linksRow.Children.Add(join);linksRow.Children.Add(forgot);
  stack.Children.Add(actions);stack.Children.Add(linksRow);
  email.Name="LoginEmail";password.Name="LoginPassword";login.Name="LoginSubmit";
  login.IsDefault=true;
  System.Windows.Automation.AutomationProperties.SetName(email,"邮箱");
  System.Windows.Automation.AutomationProperties.SetName(password,"密码");
  var normal=password.BorderBrush;
  Action clear=()=>{loginGeneration++;password.BorderBrush=normal;note.Text="";note.Foreground=Ink("#49617f");};
  email.TextChanged+=(s,e)=>clear();password.PasswordChanged+=(s,e)=>clear();
  login.Click+=async(s,e)=>{
   if(!login.IsEnabled)return;
   bool greet=justRegistered;justRegistered=false;
   var address=email.Text.Trim();var secret=password.Password;
   if(!address.Contains("@")||secret.Length==0){note.Text="请填写邮箱和密码。";return;}
   password.Clear();actions.IsEnabled=false;linksRow.IsEnabled=false;login.IsEnabled=false;note.Text="正在验证账号…";
   var candidate=new CenterSession();int seq=++loginGeneration;
   try{
    await Task.Run(()=>candidate.Login(address,secret));
    if(seq!=loginGeneration||!login.IsLoaded||session!=null){
     try{await Task.Run(()=>candidate.Logout());}catch{System.Diagnostics.Trace.WriteLine("Stale login logout not confirmed");}
     return;
    }
    ForgetAccount(false);session=candidate;ShowProjectHint();DrawChatList();
    ShowView("工作台");await RefreshAccount();
    if(greet&&session==candidate&&IsActive)Welcome(candidate);
   }catch(CenterSession.CredentialsRejected){
    note.Text="邮箱或密码错误，请重试。";password.BorderBrush=Ink("#c52e27");password.Focus();
   }catch(CenterSession.Throttled){note.Text="登录尝试过于频繁，请稍后再试。";}
   catch(CenterSession.Expired){note.Text="登录请求未通过验证，请重新登录。";}
   catch{note.Text="无法确认登录结果，请检查网络。";}
   finally{secret=null;actions.IsEnabled=true;linksRow.IsEnabled=true;login.IsEnabled=true;if(login.IsLoaded)note.Foreground=Ink("#b82222");}
  };
 }
}
