using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xuanjun.BusinessFlows;

// A view capability only. Never pass the enterprise bearer, organization or profile to a module.
partial class Workspace {
    internal static async System.Threading.Tasks.Task<byte[]> ReadDelivery(
        string service,string reference,string caseId,string receipt,Func<bool> active,
        Func<Dictionary<string,object>,System.Threading.Tasks.Task<Dictionary<string,object>>> send) {
        if ((service!="copyright" && service!="trademark") ||
            new[]{reference,caseId}.Any(x=>String.IsNullOrWhiteSpace(x)||x.Any(Char.IsControl)) ||
            reference.Length>180 || caseId.Length>100 || !ValidReceiptNumber(receipt) ||
            receipt==reference || receipt==caseId)
            throw new ArgumentException();
        var scope=new Dictionary<string,object>{{"service",service},{"reference",reference},
            {"caseId",caseId},{"receipt",receipt}};
        byte[] data=null;
        bool verified=false;
        try {
            for(int offset=0; ; ) {
                if(!active())throw new OperationCanceledException();
                var body=new Dictionary<string,object>(scope);
                body.Add("action",data==null?"ip_delivery_open":"ip_delivery_chunk");
                if(data!=null)body.Add("offset",offset);
                var row=await send(body);
                if(!active())throw new OperationCanceledException();
                if(row==null||scope.Any(p=>!row.ContainsKey(p.Key)||!Equals(row[p.Key],p.Value)))
                    throw new FormatException();
                if(data==null){
                    int size=(int)row["size"];
                    string hash=(string)row["sha256"];
                    if(size<5||size>15*1024*1024||hash==null||hash.Length!=64||
                       String.IsNullOrWhiteSpace(row["binding"] as string))throw new FormatException();
                    foreach(var k in new[]{"size","sha256","binding"})scope.Add(k,row[k]);
                    data=new byte[size];
                    continue;
                }
                int count=Math.Min(40960,data.Length-offset);
                string encoded=(string)row["data"];
                if(!Equals(row["offset"],offset)||encoded.Length!=4*((count+2)/3))throw new FormatException();
                byte[] part=Convert.FromBase64String(encoded);
                try{
                    if(part.Length!=count)throw new FormatException();
                    Buffer.BlockCopy(part,0,data,offset,count);
                } finally {Array.Clear(part,0,part.Length);}
                offset+=count;
                if(offset==data.Length)break;
            }
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                if(System.Text.Encoding.ASCII.GetString(data,0,5)!="%PDF-"||
                   BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant()!=(string)scope["sha256"])
                    throw new FormatException();
            }
            if(!active())throw new OperationCanceledException();
            verified=true;
            return data;
        } finally {if(!verified&&data!=null)Array.Clear(data,0,data.Length);}
    }
    static bool ValidReceiptNumber(string value) {
        if(String.IsNullOrWhiteSpace(value)||value.Length>100||value.Trim()!=value)return false;
        for(int i=0;i<value.Length;i++) {
            if(value[i]==' ')continue;
            switch(System.Globalization.CharUnicodeInfo.GetUnicodeCategory(value,i)) {
                case System.Globalization.UnicodeCategory.Control:
                case System.Globalization.UnicodeCategory.Format:
                case System.Globalization.UnicodeCategory.PrivateUse:
                case System.Globalization.UnicodeCategory.Surrogate:
                case System.Globalization.UnicodeCategory.SpaceSeparator:
                case System.Globalization.UnicodeCategory.LineSeparator:
                case System.Globalization.UnicodeCategory.ParagraphSeparator:return false;
            }
            if(Char.IsSurrogatePair(value,i))i++;
        }
        return true;
    }
    // The material channel is independent from submit_case and never consumes another unit.
    internal static async System.Threading.Tasks.Task<Dictionary<string,object>> TransferCaseMaterial(
        string service, string reference, string caseId, string kind, string correctionReceipt,
        byte[] content, Func<bool> active,
        Func<Dictionary<string,object>,System.Threading.Tasks.Task<Dictionary<string,object>>> send) {
        if(kind=="fields")throw new ArgumentException();
        return await TransferBoundMaterial(service,reference,caseId,kind,correctionReceipt,content,active,send);
    }
    // Prepared field schema only: strings, booleans, category integers, arrays and objects.
    static string FieldJson(object value) {
        var map=value as Dictionary<string,object>;
        if(map!=null)return "{"+String.Join(",",map.Keys.OrderBy(k=>k,StringComparer.Ordinal)
            .Select(k=>FieldJson(k)+":"+FieldJson(map[k])))+"}";
        var array=value as object[];
        if(array!=null)return "["+String.Join(",",array.Select(FieldJson))+"]";
        if(value is bool)return (bool)value?"true":"false";
        if(value is int)return ((int)value).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var text=value as string;
        if(text==null||text.Any(c=>c<32&&c!='\n'&&c!='\r'&&c!='\t'))throw new ArgumentException();
        return "\""+text.Replace("\\","\\\\").Replace("\"","\\\"").Replace("\n","\\n")
            .Replace("\r","\\r").Replace("\t","\\t")+"\"";
    }
    internal static async System.Threading.Tasks.Task<Dictionary<string,object>> TransferPreparedFields(
        EnterpriseClient.Item cases,bool available,string service,string reference,string caseId,string title,
        string fields,Func<bool> active,Func<Dictionary<string,object>,System.Threading.Tasks.Task<Dictionary<string,object>>> send) {
        if(!available||!active()||!HasSubmittedCase(cases,service,reference,caseId,title))throw new ArgumentException();
        var bytes=PreparedBytes(service,reference,caseId,title,fields);
        try {
            for(int attempt=0;;attempt++){
                try{return await TransferBoundMaterial(service,reference,caseId,"fields",null,bytes,active,send);}
                catch(System.Net.WebException lost){
                    if(attempt!=0||lost.Response!=null||!active())throw;
                    switch(lost.Status){
                        case System.Net.WebExceptionStatus.Timeout:
                        case System.Net.WebExceptionStatus.ConnectionClosed:
                        case System.Net.WebExceptionStatus.ReceiveFailure:
                        case System.Net.WebExceptionStatus.SendFailure:break;
                        default:throw;
                    }
                    // Reopen by the same id. The server determines the offset or returns its receipt.
                }
            }
        }finally{Array.Clear(bytes,0,bytes.Length);}
    }
    static bool ValidApplicationText(string value,bool multiline=false){
        if(String.IsNullOrEmpty(value)||(!multiline&&value.Trim()!=value))return false;
        bool visible=false;
        for(int i=0;i<value.Length;i++){
            if(Char.IsWhiteSpace(value[i])){
                if(!multiline&&Char.GetUnicodeCategory(value[i])!=System.Globalization.UnicodeCategory.SpaceSeparator)return false;
                continue;
            }
            var kind=System.Globalization.CharUnicodeInfo.GetUnicodeCategory(value,i);
            if(Char.IsSurrogatePair(value,i))i++;
            switch(kind){
                case System.Globalization.UnicodeCategory.Control:
                case System.Globalization.UnicodeCategory.Format:
                case System.Globalization.UnicodeCategory.Surrogate:
                case System.Globalization.UnicodeCategory.PrivateUse:
                case System.Globalization.UnicodeCategory.OtherNotAssigned:return false;
                case System.Globalization.UnicodeCategory.NonSpacingMark:
                case System.Globalization.UnicodeCategory.SpacingCombiningMark:
                case System.Globalization.UnicodeCategory.EnclosingMark:break;
                default:visible=true;break;
            }
        }
        return visible;
    }
    static byte[] PreparedBytes(string service,string reference,string caseId,string title,string fields){
        var serializer=new JavaScriptSerializer();
        var form=serializer.DeserializeObject(fields) as Dictionary<string,object>;
        string[] keys=(service=="copyright"?"code version complete ownership description aiUsage":
            "contact address agent categories").Split(' ');
        var allowed=new HashSet<string>(keys.Concat(new[]{"service","reference","title","applicant","applicantType"}));
        if(form==null||!allowed.SetEquals(form.Keys)||!Equals(form["service"],service)||
            !Equals(form["reference"],reference)||!Equals(form["title"],title))throw new ArgumentException();
        if(service=="trademark"){
            var rows=form["categories"] as object[];
            if(rows==null||rows.Length==0)throw new ArgumentException();
            var classes=new HashSet<int>();
            foreach(var row in rows){
                var entry=row as Dictionary<string,object>;
                if(entry==null||entry.Count!=2||!entry.ContainsKey("category")||!entry.ContainsKey("items")||
                   !(entry["category"] is int)||!(entry["items"] is object[])||
                   !((object[])entry["items"]).All(x=>ValidApplicationText(x as string)))throw new ArgumentException();
                int category=(int)entry["category"];
                var selected=(object[])entry["items"];
                if(category<1||category>45||!classes.Add(category)||selected.Length==0||
                   selected.Cast<string>().Distinct(StringComparer.Ordinal).Count()!=selected.Length)
                    throw new ArgumentException();
            }
            if(!Equals(form["agent"],false))throw new ArgumentException();
        }
        if(form.Any(x=>x.Key!="categories"&&x.Key!="agent"&&!(x.Value is string)))throw new ArgumentException();
        foreach(string key in service=="copyright"?new[]{"title","applicant","version","description"}:new[]{"title","applicant","applicantType","contact","address"})
            if(!ValidApplicationText((string)form[key],key=="description"))throw new ArgumentException();
        form.Add("caseId",caseId);
        if(service=="copyright")form["description"]=((string)form["description"]).Replace("\r\n","\n").Replace('\r','\n');
        return new System.Text.UTF8Encoding(false,true).GetBytes(FieldJson(form));
    }
    string RegistrationDigest(TextBox title,string id,string service,string reference,string request,string name){
        MaterialDraft entry;
        string current;
        if(!CurrentMaterialSession(null)||!materialPreparations.TryGetValue(title,out current)||current!=id||
           title.Text!=name||!materialDrafts.TryGetValue(Tuple.Create(service,reference),out entry)||entry.Editor==null)return null;
        var editor=entry.Editor.Target as FrameworkElement;
        string fields=service=="copyright"?CopyrightFlow.PreparedFields(editor,reference,name,id):
            TrademarkFlow.PreparedFields(editor,reference,name,id);
        if(fields==null)return null;
        byte[] bytes;
        try{bytes=PreparedBytes(service,reference,request,name,fields);}
        catch(ArgumentException){return null;}
        try{
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }finally{Array.Clear(bytes,0,bytes.Length);}
    }
    static async System.Threading.Tasks.Task<Dictionary<string,object>> TransferBoundMaterial(
        string service,string reference,string caseId,string kind,string correctionReceipt,byte[] content,Func<bool> active,
        Func<Dictionary<string,object>,System.Threading.Tasks.Task<Dictionary<string,object>>> send) {
        const int block = 40 * 1024;
        bool allowed = kind=="fields" ? service=="copyright"||service=="trademark" :
            service == "copyright" ? kind == "original" || kind == "signed" :
            service == "trademark" && kind == "artwork";
        if (!allowed || String.IsNullOrWhiteSpace(reference) || String.IsNullOrWhiteSpace(caseId) ||
            reference.Length > 180 || caseId.Length > 100 || reference.Any(Char.IsControl) || caseId.Any(Char.IsControl) ||
            content == null || content.Length == 0 || content.Length > 15 * 1024 * 1024 ||
            (correctionReceipt != null && (!ValidReceiptNumber(correctionReceipt) ||
                correctionReceipt == reference || correctionReceipt == caseId))) throw new ArgumentException();
        string digest, requestId;
        using (var sha = System.Security.Cryptography.SHA256.Create()) {
            digest = BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "").ToLowerInvariant();
            string key = String.Join("\n","xj-material-v1",service,reference,caseId,kind,correctionReceipt??"",digest);
            requestId = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key)))
                .Replace("-", "").ToLowerInvariant();
        }
        var metadata = new Dictionary<string,object> {
            {"service",service},{"reference",reference},{"caseId",caseId},{"kind",kind},
            {"size",content.Length},{"sha256",digest},{"requestId",requestId}
        };
        if (correctionReceipt != null) metadata.Add("correctionReceipt",correctionReceipt);
        string action = "ip_material_open";
        int offset = 0;
        while (true) {
            if (!active()) throw new OperationCanceledException();
            var body = new Dictionary<string,object>(metadata) { {"action",action} };
            int count = Math.Min(block,content.Length-offset);
            if (action == "ip_material_chunk") {
                body.Add("offset",offset);
                body.Add("data",Convert.ToBase64String(content,offset,count).Replace('+','-').Replace('/','_'));
            }
            var reply = await send(body);
            if (!active()) throw new OperationCanceledException();
            if (reply == null || metadata.Any(pair => !reply.ContainsKey(pair.Key) || !Equals(reply[pair.Key],pair.Value)) ||
                reply.ContainsKey("correctionReceipt") != (correctionReceipt != null) ||
                !reply.ContainsKey("received") || !(reply["received"] is int) || !reply.ContainsKey("state"))
                throw new System.IO.InvalidDataException("MATERIAL_REPLY_MISMATCH");
            int received = (int)reply["received"];
            string state = reply["state"] as string;
            if (received < 0 || received > content.Length || (received != content.Length && received%block != 0))
                throw new System.IO.InvalidDataException("INVALID_MATERIAL_OFFSET");
            if (state == "received") {
                object proof;
                if (received != content.Length || !reply.TryGetValue("receipt",out proof) ||
                    !ValidReceiptNumber(proof as string) ||
                    Equals(proof,reference) || Equals(proof,caseId) || Equals(proof,requestId) ||
                    Equals(proof,correctionReceipt)) throw new System.IO.InvalidDataException("INVALID_MATERIAL_RECEIPT");
                return reply;
            }
            if (state == "pending") {
                if (received != content.Length) throw new System.IO.InvalidDataException("INVALID_PENDING_OFFSET");
                if (action == "ip_material_finish") return reply;
                action = "ip_material_finish";
                continue;
            }
            if (state != "uploading" || (action == "ip_material_chunk" && received != offset+count))
                throw new System.IO.InvalidDataException("INVALID_MATERIAL_PROGRESS");
            if (action == "ip_material_finish") return reply;
            offset = received;
            action = offset == content.Length ? "ip_material_finish" : "ip_material_chunk";
        }
    }

    internal static long CheckedBusinessDue(Dictionary<string,object> row,long price,long net,long coupon,int units){
        long due=net==0?price:net;
        if(price<=0 || due<=0 || due>price || coupon!=price-due || units<0)
            throw new System.IO.InvalidDataException("INVALID_LOCKED_ORDER");
        var terms=new Dictionary<string,long>{
            {"price",price},{"netFee",due},{"couponDeduction",coupon},{"discountCount",coupon>0?1:0},
            {"packUsedFen",0},{"servicePackDeduction",0},{"invitationDeduction",0},{"units",units==0?1:units}
        };
        object value;
        foreach(var term in terms){
            if(row.TryGetValue(term.Key,out value) &&
               (!(value is int || value is long)||Convert.ToInt64(value)!=term.Value))
                throw new System.IO.InvalidDataException("PAYMENT_TERMS_CHANGED");
        }
        if(row.TryGetValue("benefit",out value)&&!Equals(value,coupon>0?"coupon":"none"))
            throw new System.IO.InvalidDataException("PAYMENT_BENEFIT_CHANGED");
        if(row.TryGetValue("discounts",out value)){
            var list=value as System.Collections.IList;
            if(list==null||list.Count!=(coupon>0?1:0))throw new System.IO.InvalidDataException("PAYMENT_DISCOUNTS_CHANGED");
        }
        return due;
    }

    internal static bool ValidBusinessPayment(Dictionary<string,object> row,string service,string reference){
        object value;
        if(row==null || String.IsNullOrWhiteSpace(reference) ||
           !row.TryGetValue("reference",out value)||!Equals(value,reference) ||
           (row.TryGetValue("service",out value)&&!Equals(value,service)) ||
           (row.TryGetValue("currency",out value)&&!Equals(value,"CNY")) ||
           (row.TryGetValue("state",out value)&&!(value is string)))return false;
        foreach(string field in new[]{"paid","refunded","price","netFee","couponDeduction","storedPaid","storedRefunded"}){
            if(!row.TryGetValue(field,out value)){
                if(field=="paid"||field=="refunded")return false;
                continue;
            }
            if(!(value is int || value is long)||Convert.ToInt64(value)<0)return false;
        }
        return Convert.ToInt64(row["refunded"])<=Convert.ToInt64(row["paid"]);
    }

    internal static bool BusinessPaymentStateMatches(string service,bool specified,string state){
        // Minimal status replies omit state. An explicit contradictory state overrides amount equality.
        return (service!="copyright" && service!="trademark") || !specified || state=="paid";
    }

    internal static bool IsRegistrationTransition(EnterpriseClient.Item original,EnterpriseClient.Item latest){
        if(original==null||original.remaining<=0||
            (original.service!="copyright"&&original.service!="trademark"))return false;
        var row=SingleMaterialOrder(latest,original.reference);
        return row!=null&&row.service==original.service&&row.paid_at==original.paid_at&&
            row.project==original.project&&row.projectId==original.projectId&&row.grantRevision==original.grantRevision&&
            row.units==original.units&&row.remaining==original.remaining-1&&row.submitted>0&&
            row.submitted<=253402271999L&&(row.remaining==0?row.state=="submitted":row.state=="available");
    }
    internal static bool PlatformAcknowledged(EnterpriseClient.Item order,EnterpriseClient.Item reply){
        return order!=null&&reply!=null&&(order.service=="copyright"||order.service=="trademark")&&
            !String.IsNullOrWhiteSpace(order.reference)&&order.reference==reply.reference&&
            (reply.service==null||reply.service==order.service)&&reply.submitted>0&&reply.submitted<=253402271999L;
    }
    internal static bool HasSubmittedCase(EnterpriseClient.Item list,string service,string reference,string request,string title,
        Func<EnterpriseClient.Item,bool> requireBinding=null){
        if(list==null||list.items==null||list.service!=service||list.reference!=reference||
           String.IsNullOrWhiteSpace(request)||String.IsNullOrWhiteSpace(title))return false;
        var ids=new HashSet<string>(StringComparer.Ordinal);
        bool found=false;
        foreach(var item in list.items){
            if(item==null||String.IsNullOrWhiteSpace(item.caseId)||!ids.Add(item.caseId)||
               !(item.submitted>0)||item.submitted>253402271999L)return false;
            if(item.caseId==request&&item.title==title)found=requireBinding==null||requireBinding(item);
        }
        return found;
    }
    // Each paid unit is one submission slot. The original service rejects a changed title on replay.
    internal static string BusinessCaseRequestId(string service, string reference, int remaining) {
        if ((service != "copyright" && service != "trademark") || String.IsNullOrWhiteSpace(reference) ||
            reference.Any(Char.IsControl) || remaining < 1) throw new ArgumentException();
        string payload = "xj-case-v1\n" + service + "\n" +
            remaining.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + reference;
        using (var digest = System.Security.Cryptography.SHA256.Create()) {
            var bytes = digest.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload));
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }
    }

    static EnterpriseClient.Item SingleMaterialOrder(EnterpriseClient.Item data, string reference) {
        if (data == null || data.items == null) return null;
        var matches = data.items.Where(row => row != null && row.reference == reference).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    // services identifies the order. An official application number is not part of this feed.
    static string[] MaterialLookupCells(EnterpriseClient.Item services, EnterpriseClient.Item order,
                                        EnterpriseClient.Item receipt) {
        if (order == null || (order.service != "copyright" && order.service != "trademark") ||
            String.IsNullOrWhiteSpace(order.reference) || order.reference.Any(Char.IsControl) ||
            SingleMaterialOrder(services, order.reference) != order || !order.submitted.HasValue ||
            order.submitted.Value <= 0 || order.submitted.Value > 253402271999L) return null;
        bool refunded = order.state == "refunded";
        if (!refunded && order.state != "submitted" && order.state != "available") return null;
        bool confirmed = !refunded && services.caseStatusAvailable && MatchesBusinessReceipt(order, receipt);
        string state = refunded ? "已退款" : confirmed ? CaseStatus(receipt.state) : "平台已收件，办理方回执待核";
        string number = confirmed ? "办理方回执 " + receipt.receipt : "—";
        return new[] {
            "原单 " + WalletDisplayNumber(order), number, order.title ?? order.subject ?? "—",
            ServiceDate(order.submitted.Value), state, confirmed ? ServiceDate(receipt.updated) : "—",
            order.service == "copyright" ? "中国版权保护中心" : "国家知识产权局"
        };
    }

    // Only for the authenticated case_status response of a submitted enterprise order.
    internal static bool MatchesMaterialOnly(EnterpriseClient.Item order,EnterpriseClient.Item entry,EnterpriseClient.Item reply){
        return order!=null&&entry!=null&&reply!=null&&reply.state=="material_only"&&
            (order.service=="copyright"||order.service=="trademark")&&order.service==reply.service&&
            (order.state=="submitted"||order.state=="available")&&order.submitted>0&&
            !String.IsNullOrWhiteSpace(order.reference)&&order.reference==reply.reference&&
            !String.IsNullOrWhiteSpace(entry.caseId)&&entry.caseId==reply.caseId&&
            entry.submitted>=order.submitted&&entry.submitted==reply.submitted&&
            reply.updated>=entry.submitted&&reply.updated<=253402271999L&&
            reply.receipt==null&&String.IsNullOrWhiteSpace(reply.officialSummary)&&!String.IsNullOrWhiteSpace(reply.summary);
    }
    internal static bool MatchesBusinessReceipt(EnterpriseClient.Item order, EnterpriseClient.Item result) {
        if (order == null || result == null || !order.submitted.HasValue || order.submitted.Value <= 0 ||
            (order.state != "submitted" && order.state != "available") ||
            (order.service != "copyright" && order.service != "trademark") ||
            String.IsNullOrWhiteSpace(order.reference) || order.reference != result.reference ||
            order.service != result.service || result.updated < order.submitted.Value ||
            result.updated > 253402271999L || !ValidReceiptNumber(result.receipt)) return false;
        if (result.receipt==order.reference || result.receipt==result.caseId) return false;
        if (result.caseId==null) {
            if (order.units>0 && (order.remaining<0 || order.remaining>=order.units ||
                order.units-order.remaining>1)) return false;
        } else if (String.IsNullOrWhiteSpace(result.caseId) || result.caseId.Any(Char.IsControl) ||
                   !result.submitted.HasValue || result.submitted.Value<order.submitted.Value ||
                   result.updated<result.submitted.Value) return false;
        switch (result.state) {
            case "received":
            case "processing":
            case "needs_material":
            case "completed":
            case "rejected":
                return true;
            default:
                return false;
        }
    }

    // Only editable business text survives navigation in the same signed-in workspace.
    sealed class MaterialDraft {
        readonly int remaining,units;
        readonly long? submitted;
        readonly string project,projectId,grantRevision;
        readonly long? paidAt;
        internal MaterialDraft(EnterpriseClient.Item item) {
            remaining=item.remaining;
            units=item.units;
            submitted=item.submitted;
            project=item.project;
            projectId=item.projectId;
            grantRevision=item.grantRevision;
            paidAt=item.paid_at;
        }
        internal bool Matches(EnterpriseClient.Item item) {
            // Older service lists omit units, which deserializes as zero.
            return SameOrder(item) && item.state=="available" && remaining==item.remaining &&
                remaining>0 && (units==0 || remaining<=units) &&
                (!paidAt.HasValue || (paidAt.Value>0 && paidAt.Value<=253402271999L));
        }
        internal bool SameOrder(EnterpriseClient.Item item) {
            if (item==null || units!=item.units || submitted!=item.submitted || project!=item.project ||
                paidAt!=item.paid_at || projectId!=item.projectId || grantRevision!=item.grantRevision) return false;
            // Legacy order-only grants can omit both project fields.
            if (projectId==null && grantRevision==null) return true;
            return !String.IsNullOrWhiteSpace(projectId) && !String.IsNullOrWhiteSpace(grantRevision);
        }
        internal WeakReference Editor;
        internal bool Pending(){
            if(Fields.Values.Any(value=>!String.IsNullOrWhiteSpace(value)))return true;
            var view=Editor==null?null:Editor.Target as FrameworkElement;
            return view!=null&&view.IsLoaded&&(CopyrightFlow.HasPendingInput(view)||TrademarkFlow.HasPendingInput(view));
        }
        internal readonly Dictionary<string,string> Fields = new Dictionary<string,string>();
    }
    readonly Dictionary<Tuple<string,string>,MaterialDraft> materialDrafts =
        new Dictionary<Tuple<string,string>,MaterialDraft>();
    int materialRevision = -1;
    string materialOwner,materialTenant;
    object materialSession = new object();

    bool CurrentMaterialSession(object session) {
        string owner = account != null && account.role == "admin" ? account.id : null;
        string tenant = account==null ? null : account.org;
        if (materialRevision != enterprise.SessionRevision || materialOwner != owner || materialTenant != tenant) {
            foreach (var draft in materialDrafts.Values) draft.Fields.Clear();
            materialDrafts.Clear();
            materialRevision = enterprise.SessionRevision;
            materialOwner = owner;
            materialTenant = tenant;
            materialSession = new object();
        }
        return !String.IsNullOrWhiteSpace(owner) && !String.IsNullOrWhiteSpace(tenant) &&
            (session == null || session == materialSession);
    }

    // Called by the host on the UI thread before applying an update.
    bool HasPendingMaterialDrafts() {
        if (!CurrentMaterialSession(null)) return false;
        return materialDrafts.Values.Any(entry => entry.Pending());
    }

    void ForgetMaterialDraft(Tuple<string,string> key) {
        MaterialDraft old;
        if (!materialDrafts.TryGetValue(key, out old)) return;
        old.Fields.Clear();
        materialDrafts.Remove(key);
    }

    void ReconcileMaterialDrafts(EnterpriseClient.Item services) {
        if (!CurrentMaterialSession(null) || services == null || services.items == null) return;
        foreach (var key in materialDrafts.Keys.ToArray()) {
            var order = SingleMaterialOrder(services, key.Item2);
            if (order == null || order.service != key.Item1 || !materialDrafts[key].Matches(order))
                ForgetMaterialDraft(key);
        }
    }

    // Capture before the confirmation dialog. Recheck after services returns, even for an unchanged title.
    readonly Dictionary<TextBox,Func<EnterpriseClient.Item,bool>> materialChecks =
        new Dictionary<TextBox,Func<EnterpriseClient.Item,bool>>();

    readonly Dictionary<TextBox,string> materialPreparations=new Dictionary<TextBox,string>();
    string ConfirmedPreparation(TextBox title,Func<EnterpriseClient.Item,bool> captured,EnterpriseClient.Item latest){
        Func<EnterpriseClient.Item,bool> current;
        string id;
        if(captured==null||!materialChecks.TryGetValue(title,out current)||!Object.ReferenceEquals(captured,current)||
           !captured(latest)||!materialChecks.TryGetValue(title,out current)||!Object.ReferenceEquals(captured,current)||
           !materialPreparations.TryGetValue(title,out id))return null;
        return id;
    }
    Func<EnterpriseClient.Item,bool> CaptureMaterialCheck(TextBox title) {
        Func<EnterpriseClient.Item,bool> check;
        if (materialChecks.TryGetValue(title, out check)) return check;
        return ignored => false;
    }

    // Use the still-mounted editor only after the submitted case is independently matched.
    async System.Threading.Tasks.Task<string> SendConfirmedFields(TextBox title,string id,
        string service,string reference,string request,string name,EnterpriseClient.Item cases,
        bool enabled,Func<bool> active,Func<Dictionary<string,object>,System.Threading.Tasks.Task<Dictionary<string,object>>> send){
        MaterialDraft entry;
        if(!enabled||String.IsNullOrEmpty(id)||!active()||!HasSubmittedCase(cases,service,reference,request,name)||
           !materialDrafts.TryGetValue(Tuple.Create(service,reference),out entry)||entry.Editor==null)return null;
        var editor=entry.Editor.Target as FrameworkElement;
        var session=materialSession;
        Func<bool> current=()=>{
            string actual;
            return active()&&CurrentMaterialSession(session)&&editor!=null&&editor.IsLoaded&&title.IsLoaded&&
                title.Text==name&&materialPreparations.TryGetValue(title,out actual)&&actual==id;
        };
        if(!current())return null;
        var fields=service=="copyright"?CopyrightFlow.PreparedFields(editor,reference,name,id):
            TrademarkFlow.PreparedFields(editor,reference,name,id);
        if(fields==null||!current())return null;
        var reply=await TransferPreparedFields(cases,true,service,reference,request,name,fields,current,send);
        return current()&&Equals(reply["state"],"received")?(string)reply["receipt"]:null;
    }

#if UNIFIED
    async System.Threading.Tasks.Task ReviewMaterialFacts(string service,string reference,MaterialDraft order,
        string facts,Func<bool> visible,TextBlock advice,System.Threading.CancellationToken token){
        var owner=session;
        var member=account;
        Func<bool> current=()=>!token.IsCancellationRequested&&visible()&&owner!=null&&owner==session&&
            UnifiedBusinessActive()&&SameMember(member,account)&&HasUnifiedMember(member)&&member.localContent;
        byte[] data=null;
        bool sent=false;
        try{
            if(!current()){advice.Text="请核对企业身份和授权，未发送。";return;}
            EnterpriseModelChoice caseChoice;
            var settings=ChooseCustomerEnterpriseProfile(owner.Id,out caseChoice);
            if(!current())return;
            if(settings==null){advice.Text="当前 AI 服务暂不可用。内容未发送。";return;}
            var target=settings.Model+" · "+CustomerModelEndpoint(settings.Endpoint).Authority;
            if(!ConfirmEnterpriseAction("确认核对本案准备进度",UnifiedOwner(member.org)+"\n"+target+
                "\n仅向所选模型发送下列状态和核对问题。"+EnterpriseModelPayer(settings)+"不提交申请，不扣办理次数。\n"+facts,"发送核对")){
                if(current())advice.Text="已取消，未发送。";
                return;
            }
            if(!current())return;
            Func<System.Threading.Tasks.Task<bool>> authorized=async ()=>{
                var me=await enterprise.Send(new{action="me"});
                if(!current()||!SameMember(member,me)||!me.localContent)return false;
                var services=await enterprise.Send(new{action="services"});
                if(!current())return false;
                var grant=SingleMaterialOrder(services,reference);
                if(grant==null||grant.service!=service||!order.Matches(grant))return false;
                var saved=caseChoice.Read(owner.Id);
                return saved!=null&&saved.Endpoint==settings.Endpoint&&saved.Protocol==settings.Protocol&&
                    saved.Model==settings.Model&&CustomerChatProfileKey(saved)==CustomerChatProfileKey(settings);
            };
            advice.Text="正在核对原单权限…";
            if(!await authorized()){
                if(current())advice.Text="订单授权或客户连接已变化，未发送。";
                return;
            }
            string prompt="只依据下列填写状态，按已完成、缺项、下一步三项简短说明。已填不代表核验通过。不要推测注册率、费用或受理结果，不索取身份信息。"+facts;
            bool native=CustomerRawOnly(settings.Protocol);
            data=native?CustomerNativeTextPayload(settings,prompt,null,ValidateCustomerDestination(settings)):
                CustomerModelPayload(settings.Model,prompt,false,protocol:settings.Protocol);
            advice.Text="正在核对准备进度…";
            sent=true;
            var response=await SendCustomerModel(settings,data,token);
            if(!current())return;
            if(!await authorized()){
                if(current())advice.Text="订单授权或客户连接已变化，不展示结果。用量请向原客户接口核对。";
                return;
            }
            string status;
            var reply=native?CustomerNativeTextAnswer(response,settings,out status):
                response.IsEventStream?CustomerStreamText(response,settings.Model,settings.Protocol,out status):
                CustomerTextAnswer(response,settings.Model,settings.Protocol,out status);
            advice.Text=target+"\n"+status+(reply==null?"":"\n本次核对快照 · "+facts+"\nAI 建议（修改后请重新核对）\n"+reply);
        }catch(Exception){
            if(current())advice.Text=sent?"未确认完整建议，请向原客户接口核对用量。已填资料保留。":"未发送，请核对原单授权与客户连接。";
        }finally{if(data!=null)Array.Clear(data,0,data.Length);}
    }
#endif

    // The host resolves an already-authorized local snapshot for this order and view.
    void AttachEnterpriseBusinessFlow(StackPanel line, EnterpriseClient.Item item, TextBox title, Panel entry = null,
        Func<string,string,Func<string,string>> resolveSearch = null,
        Func<string,string> readTrademarkReceipt = null, Func<string,string> readCopyrightReceipt = null,
        Func<EnterpriseClient.Item,bool> localListAvailable = null,
        Func<string,string,Func<string,string>> resolveImageSearch = null) {
        if (!CurrentMaterialSession(null)) return;
        var session = materialSession;
        if (item != null && (item.state != "available" || item.remaining < 1))
            ForgetMaterialDraft(Tuple.Create(item.service, item.reference));
        if (item == null || item.state != "available" || item.remaining < 1 ||
            String.IsNullOrWhiteSpace(item.reference) ||
            (item.service != "trademark" && item.service != "copyright")) return;
        string service = item.service, reference = item.reference;
        var displayedGrant = new MaterialDraft(item);
        var draftKey = Tuple.Create(service, reference);
        var slot = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        FrameworkElement view = null;
        var assistantPanel=new StackPanel();
        string mountedScope = null;
        bool disposed = false, opening = false;
        Func<bool> active = () => {
            if (disposed || !line.IsLoaded || !title.IsLoaded ||
                !line.Children.Contains(title) || !line.Children.Contains(slot)) return false;
            if (CurrentMaterialSession(session)) return true;
            disposed = true;
            title.Clear();
            return false;
        };
        Action close = () => {
            materialChecks.Remove(title);materialPreparations.Remove(title);
            assistantPanel.Children.Clear();
            mountedScope = null;
            var previous = view;
            view = null;
            slot.Content = null;
            if (previous != null) {
                if (service == "trademark") TrademarkFlow.Dispose(previous);
                else CopyrightFlow.Dispose(previous);
            }
        };
        Button open = null;
        open = CommandButton(service == "trademark" ? "整理商标申请材料" : "整理软著申请材料", async () => {
            if (!active() || opening || view != null) return;
            opening = true;
            try {
                var data = await enterprise.Send(new { action = "services" });
                if (!active()) return;
                if (data == null || data.items == null) {
                    ShowLocalizedNotice(() => "暂未取得服务清单，请稍后重试。");
                    return;
                }
                ReconcileMaterialDrafts(data);
                var match = SingleMaterialOrder(data, reference);
                if (match == null || match.service != service || match.state != "available" || match.remaining < 1) {
                    ForgetMaterialDraft(draftKey);
                    title.Clear();
                    ShowLocalizedNotice(() => "当前订单已无可用申请次数，请刷新后重试。");
                    return;
                }
                if (!displayedGrant.Matches(match)) {
                    title.Clear();
                    ShowLocalizedNotice(() => "订单授权或申请记录已变化，请刷新后重新核对。");
                    return;
                }
                var scope = Guid.NewGuid().ToString("N");
                mountedScope = scope;
                var json = new JavaScriptSerializer { MaxJsonLength = 8192, RecursionLimit = 6 };
                var prepared = new Dictionary<string,string>(StringComparer.Ordinal);
                string currentPreparation = null;
                bool mounting = true, navigating = false, querying = false;
                Func<bool> stillHere = () => mountedScope == scope && active() && !navigating && view != null && slot.Content == view;
                Action queryProgress = async () => {
                    try {
                        if (!stillHere()) return;
                        bool perCase=match.units-match.remaining>1||!data.caseStatusAvailable||
                            (!data.ipCasesAvailable&&localListAvailable!=null&&localListAvailable(data));
                        var result = perCase?null:await enterprise.Send(new { action = "case_status", reference });
                        if (!stillHere()) return;
                        var current = await enterprise.Send(new { action = "services" });
                        if (!stillHere()) return;
                        if (current == null || current.items == null) {
                            ShowLocalizedNotice(() => "暂未取得服务清单，请稍后重试。");
                            return;
                        }
                        var order = SingleMaterialOrder(current, reference);
                        if (!displayedGrant.Matches(order) || order.service != service) {
                            ForgetMaterialDraft(draftKey);
                            title.Clear();
                            close();
                            open.Visibility = Visibility.Visible;
                            ShowLocalizedNotice(() => "原订单状态已变化，请刷新后查看。");
                            return;
                        }
                        if(perCase&&(current.ipCasesAvailable||(localListAvailable!=null&&localListAvailable(current)))){
                            await ShowMaterialCases(current,order,line);
                            return;
                        }
                        if (!current.caseStatusAvailable || !MatchesBusinessReceipt(order, result)) {
                            ShowLocalizedNotice(() => "未取得相符的办理方回执，进度待核实。");
                            return;
                        }
                        string progress = "原订单 " + WalletDisplayNumber(order) + " · 已提交申请的办理进度\n" +
                            CaseStatus(result.state) + "\n办理方回执 " + result.receipt +
                            "\n" + ServiceDate(result.updated) + "（北京时间）";
                        ShowLocalizedNotice(() => progress);
                    } catch (Exception) {
                        if (stillHere()) ShowLocalizedNotice(() => "暂未取得办理方回执，请稍后重试。");
                    } finally { querying = false; }
                };
                Func<Func<string,string>> imageProvider = () => {
                    if(service!="trademark" || resolveImageSearch==null)return null;
                    try{return resolveImageSearch(reference,scope);}catch(Exception){return null;}
                };
                Func<Func<string,string>> searchProvider = () => {
                    if (service != "trademark" || resolveSearch == null) return null;
                    try { return resolveSearch(reference, scope); }
                    catch (Exception) { return null; }
                };
                Func<string,string> request = raw => {
                    const string denied = "{\"ok\":false,\"message\":\"当前操作不可用，请返回原订单。\"}";
                    if (!line.Dispatcher.CheckAccess() || mountedScope != scope || !active() || navigating ||
                        (!mounting && (view == null || slot.Content != view)) ||
                        String.IsNullOrEmpty(raw) || raw.Length > 8192) return denied;
                    Dictionary<string,object> args;
                    try { args = json.Deserialize<Dictionary<string,object>>(raw); }
                    catch (ArgumentException) { return denied; }
                    catch (InvalidOperationException) { return denied; }
                    if (args == null) return denied;
                    Func<string,string> get = key => args.ContainsKey(key) ? args[key] as string : null;
                    string action = get("action") ?? "", id = get("requestId") ?? "";
                    if (action.StartsWith(service + ".", StringComparison.Ordinal))
                        action = action.Substring(service.Length + 1);
                    if ((args.ContainsKey("service") && get("service") != service) ||
                        (args.ContainsKey("reference") && get("reference") != reference) ||
                        (action != "scope" && get("scope") != scope) ||
                        (action == "scope" && args.ContainsKey("scope") && !String.IsNullOrEmpty(get("scope")) && get("scope") != scope) ||
                        id.Length > 128 || id.Any(Char.IsControl)) return denied;
                    string state = "available", message = "当前订单可用。";
                    if (action == "risk") {
                        if (mounting || service != "trademark" || String.IsNullOrWhiteSpace(id) ||
                            String.IsNullOrWhiteSpace(get("name")) || !args.ContainsKey("category") ||
                            !(args["category"] is int) || !args.ContainsKey("items")) return denied;
                        int category = (int)args["category"];
                        var items = args["items"] as System.Collections.IList;
                        if (category < 1 || category > 45 || items == null || items.Count == 0 ||
                            items.Cast<object>().Any(value => String.IsNullOrWhiteSpace(value as string))) return denied;
                        bool visual=args.ContainsKey("gray64");
                        if(visual && (get("gray64")==null || get("gray64").Length!=5464 || !args.ContainsKey("consent") || !Equals(args["consent"],true)))return denied;
                        var provider = visual?imageProvider():searchProvider();
                        string unavailable = json.Serialize(new { ok=false, state="unavailable", scope, service, requestId=id });
                        if (provider == null) return unavailable;
                        try {
                            string response = visual ? provider(json.Serialize(new {
                                service, action, scope, requestId=id, name=get("name"), category, items, gray64=get("gray64"),consent=true
                            })) : provider(json.Serialize(new {
                                service, action, scope, requestId=id, name=get("name"), category, items,consent=args.ContainsKey("consent")&&Equals(args["consent"],true)
                            }));
                            if (!stillHere() || (visual?imageProvider():searchProvider()) == null) return unavailable;
                            var result = json.Deserialize<Dictionary<string,object>>(response);
                            if (result == null || !new[]{"scope","service","requestId","category","name","ok","state"}.All(result.ContainsKey) ||
                                !Equals(result["scope"],scope) || !Equals(result["service"],service) ||
                                !Equals(result["requestId"],id) || !Equals(result["category"],category) ||
                                !Equals(result["name"],get("name")) || !Equals(result["ok"],true) ||
                                !Equals(result["state"],"candidates") ||
                                (result.ContainsKey("reference") && !Equals(result["reference"],reference))) return unavailable;
                            object echoed;
                            if(!result.TryGetValue("items",out echoed))return unavailable;
                            var returned=echoed as System.Collections.IList;
                            if(returned==null || !items.Cast<object>().SequenceEqual(returned.Cast<object>()))return unavailable;
                            return response;
                        } catch (Exception) { return unavailable; }
                    }
                    if (action == "prepare") {
                        string name = (get("title") ?? "").Trim();
                        if (mounting || name.Length == 0 || name.Length > 160 || name.Any(Char.IsControl) ||
                            String.IsNullOrWhiteSpace(id)) return denied;
                        string prior;
                        if (prepared.TryGetValue(id, out prior)) {
                            if (prior != name || id != currentPreparation) return denied;
                        } else {
                            if (prepared.Count >= 128) return denied;
                            prepared.Add(id, name);
                            currentPreparation = id;
                            materialPreparations[title]=id;
                            materialChecks[title] = latest => {
                                if (!stillHere() || id != currentPreparation || title.Text != name) return false;
                                var current = SingleMaterialOrder(latest, reference);
                                return displayedGrant.Matches(current) && current.service == service &&
                                    (service!="copyright" || CopyrightFlow.CheckPreparedFiles(view,id));
                            };
                            title.Text = name;
                        }
                        state = "prepared";
                        message = "已填入申请名称，尚未提交或扣次。";
                    } else if (action == "review_order") {
                        string expected;
                        if(mounting || !stillHere() || get("reference")!=reference || id=="" ||
                           id!=currentPreparation || !prepared.TryGetValue(id,out expected))return denied;
                        state="unavailable";
                        if(title.Text==expected){title.BringIntoView();state="focused";}
                    } else if (action == "invalidate") {
                        if (mounting || get("reference") != reference || id == "" || id != currentPreparation)
                            return denied;
                        currentPreparation = null;
                        materialChecks.Remove(title);materialPreparations.Remove(title);
                        title.Clear();
                        state = "invalidated";
                        message = "材料已变更，请重新核对。";
                    } else if (action == "wallet") {
                        if (mounting || get("reference") != reference) return denied;
                        navigating = true;
                        line.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(async () => {
                            if (!active() || view == null) return;
                            try {
                                var today = BeijingToday();
                                await EnterpriseBillsForOrder(today.AddDays(-365), today, reference);
                            } catch (Exception) {
                                navigating = false;
                                if (active()) ShowLocalizedNotice(() => "未能打开原订单，请稍后重试。");
                            }
                        }));
                        state = "opening";
                        message = "正在打开同一订单的钱包记录。";
                    } else if (action == "receipt") {
                        if (get("reference") != reference) return denied;
                        state = "unknown";
                        message = "本次尚未取得官方回执。请在原订单查询办理进度。";
                        if (args.ContainsKey("flowSerial") &&
                            (service != "copyright" || currentPreparation == null || id != currentPreparation ||
                             args.ContainsKey("applicationNumber"))) return denied;
                        string identifier = service == "trademark" ? "applicationNumber" : "flowSerial";
                        var reader = service == "trademark" ? readTrademarkReceipt : readCopyrightReceipt;
                        if (!mounting && reader != null && args.ContainsKey(identifier)) {
                            string number = get(identifier);
                            if (String.IsNullOrWhiteSpace(number) || number.Trim() != number || number == reference ||
                                number.Any(Char.IsControl) || String.IsNullOrWhiteSpace(id)) return denied;
                            try {
                                var query = new Dictionary<string,string> {
                                    {"action",action},{"service",service},{"reference",reference},
                                    {"scope",scope},{"requestId",id},{identifier,number}
                                };
                                string response = reader(json.Serialize(query));
                                if (!stillHere() || (service == "copyright" && currentPreparation != id)) return denied;
                                var reply = json.Deserialize<Dictionary<string,object>>(response);
                                if (reply != null && new[]{"service","reference","scope","requestId",identifier,
                                    "ok","state","evidence"}.All(reply.ContainsKey) &&
                                    Equals(reply["service"],service) && Equals(reply["reference"],reference) &&
                                    Equals(reply["scope"],scope) && Equals(reply["requestId"],id) &&
                                    Equals(reply[identifier],number) && Equals(reply["ok"],true) &&
                                    Equals(reply["state"],"verified") && reply["evidence"] is Dictionary<string,object>)
                                    return response;
                            } catch (Exception) {
                                // Missing or unreadable evidence leaves this request unverified.
                            }
                        }
                        if (!mounting && !args.ContainsKey("applicationNumber") && !args.ContainsKey("flowSerial") &&
                            (data.caseStatusAvailable||data.ipCasesAvailable||(localListAvailable!=null&&localListAvailable(data))) && match.submitted>0) {
                            state = "querying";
                            message = "正在查询原订单中已提交申请的办理进度。";
                            if (!querying) {
                                querying = true;
                                line.Dispatcher.BeginInvoke(DispatcherPriority.Normal, queryProgress);
                            }
                        }
                    } else if (action != "scope") return denied;
                    return json.Serialize(new { ok = true, scope, requestId = id, state, reference, service, displayNo = WalletDisplayNumber(match),
                        remaining = match.remaining, message, copyrightReceiptAvailable = service == "copyright" && readCopyrightReceipt != null, imageAvailable = action == "scope" && imageProvider()!=null, riskAvailable = action == "scope" && searchProvider() != null });
                };
                try {
                    MaterialDraft saved;
                    // A consumed unit ends this application even if the order still has credit.
                    var next = new MaterialDraft(match);
                    if (materialDrafts.TryGetValue(draftKey, out saved)) {
                        foreach (var field in saved.Fields) next.Fields.Add(field.Key, field.Value);
                        saved.Fields.Clear();
                    }
                    materialDrafts[draftKey] = next;
                    var draft = next.Fields;
                    view = service == "trademark" ? TrademarkFlow.CreateWithDraft(request, draft)
                                                  : CopyrightFlow.CreateWithDraft(request, draft);
                    next.Editor=new WeakReference(view);
                } finally { mounting = false; }
                if (!active()) { close(); return; }
                slot.Content = view;
                if(service=="trademark")TrademarkFlow.ConnectReader(view,global::BusinessOcr.Recognize);
                if(service=="trademark" && data.trademarkTextAvailable && searchProvider()==null){
                    TrademarkFlow.ConnectText(view,async query=>{
                        if(!stillHere())return null;
                        var reply=await enterprise.SendMaterial(new Dictionary<string,object>{
                            {"action","ip_trademark_lookup"},{"reference",reference},{"query",query}});
                        object lookup;
                        if(!stillHere()||reply==null||!reply.TryGetValue("lookup",out lookup))return null;
                        var latest=await enterprise.Send(new{action="services"});
                        if(!stillHere()||latest==null||!latest.trademarkTextAvailable)return null;
                        var grant=SingleMaterialOrder(latest,reference);
                        if(grant==null||grant.service!=service||grant.state!="available"||grant.remaining<1||!displayedGrant.Matches(grant))return null;
                        return lookup as string;
                    });
                }
                Func<string> facts=()=>service=="copyright"?CopyrightFlow.AssistantFacts(view):TrademarkFlow.AssistantFacts(view);
#if UNIFIED
                var advice=EnterpriseLabel("使用自选客户模型核对填写状态与材料字数，不发送原件，不提交申请。");
                Button ask=null;
                ask=Btn("AI 核对本案准备进度",async ()=>{
                    if(!stillHere()||!ask.IsEnabled)return;
                    string snapshot=facts();
                    if(String.IsNullOrWhiteSpace(snapshot))return;
                    ask.IsEnabled=false;
                    using(var stop=new System.Threading.CancellationTokenSource()){
                        RoutedEventHandler cancel=(sender,args)=>stop.Cancel();
                        ask.Unloaded+=cancel;
                        try{
                            await ReviewMaterialFacts(service,reference,displayedGrant,snapshot,
                                ()=>stillHere()&&snapshot==facts(),advice,stop.Token);
                        }finally{
                            ask.Unloaded-=cancel;
                            if(stillHere()){
                                ask.IsEnabled=true;
                                if(snapshot!=facts())advice.Text="资料已变化，请重新核对。";
                            }
                        }
                    }
                });
                ask.Template=EnterpriseButtonFace;ask.MinHeight=32;
                ask.Padding=new Thickness(12,0,12,0);
#else
                var advice=new TextBlock{TextWrapping=TextWrapping.Wrap,Text="仅向原 AI 助手发送填写状态与材料字数，在新对话中生成核对建议。不会提交申请。"};
                Button ask=null;
                ask=CommandButton("AI 核对本案准备进度",async ()=>{
                    if(!stillHere()||!ask.IsEnabled)return;
                    var snapshot=facts();
                    if(String.IsNullOrWhiteSpace(snapshot))return;
                    Func<bool> current=()=>stillHere()&&snapshot==facts();
                    ask.IsEnabled=false;
                    advice.Text=snapshot+"\n正在核对原单权限…";
                    try{
                        var grants=await enterprise.Send(new{action="services"});
                        if(!current())return;
                        var grant=SingleMaterialOrder(grants,reference);
                        if(grant==null||!displayedGrant.Matches(grant)||grant.service!=service||grant.remaining<=0||grant.state!="available"||!account.localContent){
                            advice.Text="原单或助手当前不可用，请刷新授权。";return;
                        }
                        string requestId=Guid.NewGuid().ToString("N");
                        var room=await enterprise.Send(new{action="chat_new",request_id=Guid.NewGuid().ToString("N")});
                        if(!current())return;
                        if(room==null||room.groupChat||String.IsNullOrEmpty(room.chat))throw new InvalidOperationException();
                        string prompt="只依据下列填写状态，按已完成、缺项、下一步三项简短说明。已填不代表核验通过。不要推测注册率、费用或受理结果，不索取身份信息。"+snapshot;
                        var saved=await enterprise.Send(new{action="chat_share",chat=room.chat,request_id=requestId,content=prompt});
                        if(!current())return;
                        if(saved==null||saved.groupChat)throw new InvalidOperationException();
                        saved.content=prompt;
                        await LocalMessage(room.chat,saved);
                        if(!current())return;
                        var start=await enterprise.Send(new{action="chat_run",chat=room.chat,request_id=requestId,seq=saved.seq,service="chat"});
                        if(!current())return;
                        if(start==null||!start.streamAvailable||start.chat!=room.chat||String.IsNullOrEmpty(start.reference))throw new InvalidOperationException();
                        string reply="";
                        advice.Text=snapshot+"\nAI 正在核对…";
                        var terminal=await enterprise.ReadReply(room.chat,start.reference,delta=>{
                            if(!current()||reply.Length+(delta??"").Length>4096)return false;
                            reply+=delta;advice.Text=snapshot+"\nAI 建议（生成中）\n"+reply;return true;
                        });
                        if(!current())return;
                        if(terminal!="completed"||String.IsNullOrWhiteSpace(reply))throw new InvalidOperationException();
                        advice.Text="本次核对快照 · "+snapshot+"\nAI 建议（修改后请重新核对）\n"+reply;
                    }catch(Exception){if(stillHere())advice.Text="未取得完整建议，请查看原助手对话。已填资料保留。";}
                    finally{if(stillHere()){ask.IsEnabled=true;if(!current())advice.Text="资料已变化，请重新核对。";}}
                });
#endif
                assistantPanel.Children.Add(advice);assistantPanel.Children.Add(ask);
                open.Visibility = Visibility.Collapsed;
            } finally { opening = false; }
        });
        (entry ?? line).Children.Add(open);
        line.Children.Add(slot);
        line.Children.Add(assistantPanel);
        line.Unloaded += delegate {
            disposed = true;
            title.Clear();
            close();
        };
    }
}
