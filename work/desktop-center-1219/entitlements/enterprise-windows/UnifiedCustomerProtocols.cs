using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

partial class Workspace {
    const string CustomerMessages="messages";
    const string CustomerGenerateContent="generateContent";
    static readonly string[] CustomerProtocols={CustomerChatCompletions,CustomerResponses,CustomerMessages,CustomerGenerateContent};
    static readonly string[] CustomerAuthHeaders={"Authorization","x-api-key","x-goog-api-key","api-key"};

    static bool CustomerRawOnly(string protocol){
        return protocol==CustomerMessages||protocol==CustomerGenerateContent;
    }
    // These profiles cannot displace the connection used by the chat, meeting and tool composers.
    static byte[] CustomerProtocolScope(string owner,string protocol){
        return CustomerRawOnly(protocol)?
            Encoding.UTF8.GetBytes("Xuanjun/customer-model-raw/v1/"+protocol+"/"+owner):CustomerModelScope(owner);
    }

    // The configured endpoint belongs to the customer. Never infer a host, rebuild a path,
    // add a model to it or move a key into its query.
    static bool ValidateCustomerDestination(CustomerModelSettings settings){
        string protocol=settings.Protocol,address=settings.Endpoint;
        var url=CustomerModelEndpoint(address);
        if(!CustomerRawOnly(protocol)){
            if(protocol!=CustomerChatCompletions&&protocol!=CustomerResponses)throw new InvalidDataException();
            return false;
        }
        if(!CustomerAuthHeaders.Contains(settings.Auth)||String.IsNullOrWhiteSpace(settings.Key)||
           settings.Key.Any(Char.IsControl)||String.IsNullOrWhiteSpace(settings.Model)||
           !address.StartsWith("https://",StringComparison.OrdinalIgnoreCase)||address.Any(c=>c<=32||c>126)||
           address.Contains("#")||address.Contains("\\")||Regex.IsMatch(address,"%(?![0-9a-fA-F]{2})")||url.Port==0)
            throw new InvalidDataException();
        int start=address.IndexOfAny(new[]{'/','?'},8);
        if(start<0||address[start]!='/'||address.Substring(start)!=url.PathAndQuery)throw new InvalidDataException();
        string alt=null;
        foreach(string pair in url.Query.TrimStart('?').Split('&')){
            var kv=pair.Split(new[]{'='},2);
            string name=Uri.UnescapeDataString(kv[0]);
            if(Regex.IsMatch(Regex.Replace(name.ToLowerInvariant(),"[^a-z0-9]",""),
                "(key|token|secret|password|passwd|credential|signature|authorization|session|auth|sig|pwd|cookie|bearer|hmac|jwt|sas|code)$"))
                throw new InvalidDataException();
            if(name!="alt")continue;
            if(alt!=null)throw new InvalidDataException();
            alt=kv.Length==2?Uri.UnescapeDataString(kv[1]):"";
        }
        if(protocol==CustomerMessages){
            DateTime date;
            if(!DateTime.TryParseExact(settings.AnthropicVersion,"yyyy-MM-dd",CultureInfo.InvariantCulture,
                DateTimeStyles.None,out date)||(!String.IsNullOrEmpty(settings.AnthropicWorkspace)&&
                !Regex.IsMatch(settings.AnthropicWorkspace,@"\A[A-Za-z0-9_.-]+\z")))throw new InvalidDataException();
            return false;
        }
        var route=Regex.Match(url.AbsolutePath,@"/models/([A-Za-z0-9][A-Za-z0-9_.-]*):(generateContent|streamGenerateContent)\z");
        bool stream=route.Groups[2].Value=="streamGenerateContent";
        if(!route.Success||route.Groups[1].Value!=settings.Model||
           (stream?alt!="sse":alt!=null&&alt!="json"))throw new InvalidDataException();
        return stream;
    }

    static bool NativeCustomerPacket(CustomerModelSettings settings,byte[] data){
        bool stream=ValidateCustomerDestination(settings);
        using(var reader=JsonReaderWriterFactory.CreateJsonReader(data,XmlDictionaryReaderQuotas.Max)){
            var root=XElement.Load(reader);
            if((string)root.Attribute("type")!="object")throw new InvalidDataException();
            var fields=root.Elements().Where(e=>e.Name.NamespaceName=="").ToArray();
            if(fields.Select(x=>x.Name.LocalName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=fields.Length)
                throw new InvalidDataException();
            if(settings.Protocol==CustomerGenerateContent){
                if(fields.Any(x=>String.Equals(x.Name.LocalName,"model",StringComparison.OrdinalIgnoreCase)||
                    String.Equals(x.Name.LocalName,"stream",StringComparison.OrdinalIgnoreCase))||
                    root.Element("contents")==null)throw new InvalidDataException();
                return stream;
            }
            var model=root.Element("model");
            var limit=root.Element("max_tokens");
            var flag=root.Element("stream");
            if(settings.Protocol!=CustomerMessages||model==null||(string)model.Attribute("type")!="string"||
               model.Value!=settings.Model||limit==null||(string)limit.Attribute("type")!="number"||
               !Regex.IsMatch(limit.Value,@"\A[1-9][0-9]*\z")||root.Element("messages")==null||
               (flag!=null&&(string)flag.Attribute("type")!="boolean"))throw new InvalidDataException();
            return flag!=null&&flag.Value=="true";
        }
    }

    static void CustomerModelHeaders(HttpWebRequest request,CustomerModelSettings settings,byte[] data){
        if(!CustomerRawOnly(settings.Protocol)){
            ValidateCustomerDestination(settings);
            if(!String.IsNullOrEmpty(settings.Key))request.Headers["Authorization"]="Bearer "+settings.Key;
            return;
        }
        request.Accept=NativeCustomerPacket(settings,data)?"text/event-stream":"application/json";
        request.Headers[settings.Auth]=(settings.Auth=="Authorization"?"Bearer ":"")+settings.Key;
        if(settings.Protocol==CustomerMessages){
            request.Headers["anthropic-version"]=settings.AnthropicVersion;
            if(!String.IsNullOrEmpty(settings.AnthropicWorkspace))request.Headers["anthropic-workspace-id"]=settings.AnthropicWorkspace;
        }
    }
}
