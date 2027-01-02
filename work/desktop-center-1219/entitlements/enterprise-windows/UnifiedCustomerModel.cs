using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Xml;
using System.Xml.Linq;

partial class Workspace {
    sealed class CustomerModelSettings {
        public string Endpoint { get; set; }
        public string Model { get; set; }
        public string Key { get; set; }
        public string Protocol { get; set; }
        public string Auth { get; set; }
        public string AnthropicVersion { get; set; }
        public string AnthropicWorkspace { get; set; }
        public long? MaxOutputTokens { get; set; }
    }

    sealed class CustomerModelResponse {
        internal readonly HttpStatusCode Status;
        internal readonly string Body;
        internal readonly bool IsEventStream;
        internal readonly string ProviderRequestId;
        internal CustomerModelResponse(HttpStatusCode status,string body,bool isEventStream=false,string providerRequestId=null){
            Status=status;Body=body;IsEventStream=isEventStream;ProviderRequestId=providerRequestId;
        }
    }

    static string ClawRequestId(Uri endpoint,string trace){
        if((!String.Equals(endpoint.Host,"claw.xuanjunai.xin",StringComparison.OrdinalIgnoreCase)&&
           !IsFreeEndpoint(endpoint.AbsoluteUri))||
           String.IsNullOrEmpty(trace))return null;
        var parts=trace.Split(new[]{'-'},3);
        return parts.Length==3&&parts[0].Length!=0&&parts[1].Length!=0&&
            System.Text.RegularExpressions.Regex.IsMatch(parts[2],@"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,127}\z")?parts[2]:null;
    }

    static Uri CustomerModelEndpoint(string value){
        Uri endpoint;
        if(!Uri.TryCreate(value,UriKind.Absolute,out endpoint)||endpoint.Scheme!=Uri.UriSchemeHttps||
           String.IsNullOrEmpty(endpoint.Host)||endpoint.UserInfo.Length!=0||endpoint.Fragment.Length!=0)
            throw new InvalidDataException();
        return endpoint;
    }

    static byte[] CustomerModelScope(string owner){
        return Encoding.UTF8.GetBytes("Xuanjun/customer-model/v1/"+owner);
    }

    static string CustomerModelPath(byte[] scope){
        using(var hash=SHA256.Create()){
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "XuanjunU1","CustomerModels",BitConverter.ToString(hash.ComputeHash(scope))+".bin");
        }
    }

    static CustomerModelSettings ReadCustomerModel(string owner){
        return ReadCustomerProfile(owner,null);
    }
    const string FreeApi="https://xuanjunai.xin/free/v1/";
    const string FreeChat=FreeApi+"chat/completions";
    const string FreeResponses=FreeApi+"responses";
    static bool IsFreeEndpoint(string endpoint){
        return endpoint==FreeChat||endpoint==FreeResponses;
    }
    static bool IsFreeProfile(CustomerModelSettings settings){
        return settings!=null&&((settings.Endpoint==FreeChat&&settings.Protocol==CustomerChatCompletions)||
            (settings.Endpoint==FreeResponses&&settings.Protocol==CustomerResponses))&&
            !String.IsNullOrWhiteSpace(settings.Key)&&!settings.Key.Any(Char.IsControl);
    }
    const string FreeBinding="free-v1:";
    static byte[] FreeScope(string owner){
        if(String.IsNullOrWhiteSpace(owner))throw new InvalidDataException();
        return Encoding.UTF8.GetBytes("Xuanjun/free-model/v1/"+owner);
    }
    static CustomerModelSettings ReadCustomerProfile(string owner,string protocol,bool free=false){
        var scope=free?FreeScope(owner):CustomerProtocolScope(owner,protocol);
        var path=CustomerModelPath(scope);
        if(!File.Exists(path))return null;
        var data=ProtectedData.Unprotect(File.ReadAllBytes(path),scope,DataProtectionScope.CurrentUser);
        try{
            var settings=new JavaScriptSerializer().Deserialize<CustomerModelSettings>(Encoding.UTF8.GetString(data));
            if(settings==null||String.IsNullOrWhiteSpace(settings.Model))throw new InvalidDataException();
            if(String.IsNullOrEmpty(settings.Protocol))settings.Protocol=CustomerChatCompletions;
            if(free&&!IsFreeProfile(settings))throw new InvalidDataException();
            if(CustomerRawOnly(protocol)?settings.Protocol!=protocol:CustomerRawOnly(settings.Protocol))
                throw new InvalidDataException();
            ValidateCustomerDestination(settings);
            return settings;
        }finally{Array.Clear(data,0,data.Length);}
    }

    static void SaveCustomerModel(string owner,CustomerModelSettings settings,bool free=false){
        ValidateCustomerDestination(settings);
        if(free&&(!IsFreeProfile(settings)||String.IsNullOrWhiteSpace(settings.Model)))
            throw new InvalidDataException();
        var scope=free?FreeScope(owner):CustomerProtocolScope(owner,settings.Protocol);
        var path=CustomerModelPath(scope);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(settings));
        var temporary=path+"."+Guid.NewGuid().ToString("N");
        try{
            var encrypted=ProtectedData.Protect(data,scope,DataProtectionScope.CurrentUser);
            using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                file.Write(encrypted,0,encrypted.Length);
                file.Flush(true);
            }
            if(File.Exists(path))File.Replace(temporary,path,null);
            else File.Move(temporary,path);
        }finally{
            Array.Clear(data,0,data.Length);
            if(File.Exists(temporary))File.Delete(temporary);
        }
    }

    static byte[] CustomerModelPayload(string model,string text,bool raw,IReadOnlyList<string> history=null,
                                       string protocol=CustomerChatCompletions,IReadOnlyList<string> files=null,
                                       Action<string,string> observed=null,bool stream=false,bool allowTextTool=false){
        if(protocol!=CustomerChatCompletions&&protocol!=CustomerResponses)throw new InvalidDataException();
        if(!raw){
            var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
            var messages=(history??new string[0]).Select((content,index)=>
                new{role=index%2==0?"user":"assistant",content=(object)content});
            object latest=files!=null&&files.Count!=0?(object)CustomerMediaContent(protocol,text,files,observed):text;
            var turns=messages.Concat(new[]{new{role="user",content=latest}}).ToArray();
            if(protocol==CustomerChatCompletions&&stream){
                var stream_options=new{include_usage=true};
                object streamed=allowTextTool?
                    (object)new{model,messages=turns,stream,stream_options,tools=new[]{CustomerReadTextDefinition(protocol)}}:
                    new{model,messages=turns,stream,stream_options};
                return Encoding.UTF8.GetBytes(json.Serialize(streamed));
            }
            if(allowTextTool){
                var tools=new[]{CustomerReadTextDefinition(protocol)};
                object withTool=protocol==CustomerResponses?(object)new{model,input=turns,stream,store=false,tools}:
                    new{model,messages=turns,stream,tools};
                return Encoding.UTF8.GetBytes(json.Serialize(withTool));
            }
            object payload=protocol==CustomerResponses?(object)new{model,input=turns,stream,store=false}:
                new{model,messages=turns,stream};
            return Encoding.UTF8.GetBytes(json.Serialize(payload));
        }
        var data=new UTF8Encoding(false,true).GetBytes(text);
        using(var reader=JsonReaderWriterFactory.CreateJsonReader(data,XmlDictionaryReaderQuotas.Max)){
            var root=XElement.Load(reader);
            var keys=root.Elements().Where(item=>
                String.Equals(item.Name.LocalName,"model",StringComparison.OrdinalIgnoreCase)).ToArray();
            if((string)root.Attribute("type")!="object"||keys.Length!=1||keys[0].Name.LocalName!="model"||
               (string)keys[0].Attribute("type")!="string"||keys[0].Value!=model)
                throw new InvalidDataException();
        }
        return data;
    }

    async Task<CustomerModelResponse> SendTopicModel(ChatThread origin,string kind,
            CustomerModelSettings settings,byte[] data,CancellationToken cancellation,
            Action<string> receive=null,string connectionGroup=null,Action<string> receiveRequestId=null){
        cancellation.ThrowIfCancellationRequested();
        var finish=BeginTopicUsage(origin,settings,kind);
        CustomerModelResponse response=null;
        try{
            response=await SendCustomerModel(settings,data,cancellation,receive,connectionGroup,receiveRequestId);
            return response;
        }finally{finish(response);}
    }

    static async Task<CustomerModelResponse> SendCustomerModel(CustomerModelSettings settings,byte[] data,
                                                               CancellationToken cancellation,Action<string> receive=null,string connectionGroup=null,
                                                               Action<string> receiveRequestId=null){
        var endpoint=CustomerModelEndpoint(settings.Endpoint);
        var request=(HttpWebRequest)WebRequest.Create(endpoint);
        request.Method="POST";
        request.AllowAutoRedirect=false;
        request.AllowWriteStreamBuffering=false;
        request.KeepAlive=false;
        request.UseDefaultCredentials=false;
        request.Proxy=null;
        request.CachePolicy=new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
        request.ContentType="application/json; charset=utf-8";
        CustomerModelHeaders(request,settings,data);
        request.ContentLength=data.Length;
        if(connectionGroup!=null)request.ConnectionGroupName=connectionGroup;
        try{
        using(cancellation.Register(request.Abort)){
            cancellation.ThrowIfCancellationRequested();
            using(var output=await request.GetRequestStreamAsync().ConfigureAwait(false))
                await output.WriteAsync(data,0,data.Length,cancellation).ConfigureAwait(false);
            HttpWebResponse response;
            try{response=(HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false);}
            catch(WebException error){
                response=error.Response as HttpWebResponse;
                if(response==null)throw;
            }
            using(response)
            {
            string providerRequestId=ClawRequestId(endpoint,response.Headers["X-Cpa-Trace-Id"]);
            if(providerRequestId!=null&&receiveRequestId!=null)receiveRequestId(providerRequestId);
            using(var input=response.GetResponseStream())
            using(var reader=new StreamReader(input,new UTF8Encoding(false,true))){
                string body;
                bool isStream=(response.ContentType??"").Split(';')[0].Trim().Equals(
                    "text/event-stream",StringComparison.OrdinalIgnoreCase);
                if(receive!=null&&isStream){
                    var original=new StringBuilder();
                    var buffer=new char[4096];
                    int count;
                    while((count=await reader.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))!=0){
                        cancellation.ThrowIfCancellationRequested();
                        var part=new string(buffer,0,count);
                        original.Append(part);
                        receive(part);
                    }
                    body=original.ToString();
                }else body=await reader.ReadToEndAsync().ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                return new CustomerModelResponse(response.StatusCode,body,isStream,providerRequestId);
            }
            }
        }
        }finally{
            if(connectionGroup!=null)request.ServicePoint.CloseConnectionGroup(connectionGroup);
        }
    }

}
