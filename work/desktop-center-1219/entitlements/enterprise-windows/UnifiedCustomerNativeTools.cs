using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ToolFields=System.Collections.Generic.Dictionary<string,object>;

partial class Workspace {
    static object CustomerNativeReadTextDefinition(string protocol){
        const string description="用户自行选择本机 TXT 或 MD，预览确认后返回文本。不接受任何参数。";
        if(protocol==CustomerMessages)return new{name=CustomerReadTextTool,description,
            input_schema=new{type="object",properties=new ToolFields(),additionalProperties=false}};
        // A parameterless Gemini declaration omits parameters.
        if(protocol==CustomerGenerateContent)return new{functionDeclarations=new[]{new{name=CustomerReadTextTool,description}}};
        throw new ArgumentException("未知请求协议。");
    }

    sealed class CustomerNativeToolTurn : ICustomerToolReview {
        readonly string endpoint,model,protocol,profile;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        readonly List<ToolFields> blocks=new List<ToolFields>();
        readonly List<CustomerToolCall> pending=new List<CustomerToolCall>();
        ToolFields packet;
        int consumed;
        bool Claude {get{return protocol==CustomerMessages;}}
        string Sequence {get{return Claude?"messages":"contents";}}
        internal readonly string Raw;
        public bool Complete {get;private set;}
        public IReadOnlyList<CustomerToolCall> Calls {get;private set;}

        CustomerNativeToolTurn(CustomerModelSettings settings,string raw){
            endpoint=settings.Endpoint;model=settings.Model;protocol=settings.Protocol;
            profile=CustomerChatProfileKey(settings);Raw=raw;
        }
        static object Get(object obj,string name){return CustomerEventField(obj as ToolFields,name);}
        static string TextOf(object obj,string name){return Get(obj,name) as string;}
        static void Require(bool value){if(!value)throw new InvalidDataException();}

        internal static CustomerNativeToolTurn Read(CustomerModelSettings settings,byte[] originalRequest,CustomerModelResponse response){
            var turn=new CustomerNativeToolTurn(settings,response.Body);
            try{
                Require(turn.Claude||turn.protocol==CustomerGenerateContent);
                bool stream=response.IsEventStream;
                if(turn.Claude)turn.ParseMessages(stream);
                else turn.ParseGenerateContent(stream);
                if(turn.pending.Count>0){
                    Require((int)response.Status>=200&&(int)response.Status<300&&
                        NativeCustomerPacket(settings,originalRequest)==stream);
                    turn.BindRequest(originalRequest);
                    turn.Complete=true;
                }
            }catch(InvalidDataException){}
             catch(ArgumentException){}
             catch(InvalidOperationException){}
             catch(System.Xml.XmlException){}
             catch(FormatException){}
            turn.Calls=Array.AsReadOnly(turn.pending.Select(c=>new CustomerToolCall(c.Index,c.Id,
                c.Name,c.Arguments,turn.Complete)).ToArray());
            turn.pending.Clear();
            return turn;
        }

        void BindRequest(byte[] original){
            var source=json.Deserialize<ToolFields>(new UTF8Encoding(false,true).GetString(original));
            var tools=Get(source,"tools") as IList;
            var history=Get(source,Sequence) as IList;
            Require(tools!=null&&history!=null&&history.Count>0);
            var declared=Claude?tools.Cast<object>():tools.Cast<object>().SelectMany(t=>
                ((Get(t,"functionDeclarations") as IList)??new object[0]).Cast<object>());
            Require(declared.Count(t=>TextOf(t,"name")==CustomerReadTextTool)==1);
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var entry in history){
                var parts=Get(entry,Claude?"content":"parts") as IList;
                if(parts==null)continue;
                foreach(var part in parts){
                    var prior=Claude?TextOf(part,"id")??TextOf(part,"tool_use_id"):
                        TextOf(Get(part,"functionCall"),"id")??TextOf(Get(part,"functionResponse"),"id");
                    if(prior!=null)ids.Add(prior);
                }
            }
            foreach(var call in pending){
                Require(call.Name==CustomerReadTextTool&&call.Arguments=="{}");
                if(Claude||call.Id!=null)Require(!String.IsNullOrWhiteSpace(call.Id)&&ids.Add(call.Id));
            }
            packet=source;
        }

        void AddBlock(ToolFields block){
            Require(block!=null);
            int index=blocks.Count;
            blocks.Add(block);
            if(Claude){
                string type=TextOf(block,"type");
                if(type=="text"||type=="thinking"||type=="redacted_thinking")return;
                Require(type=="tool_use"&&Get(block,"toolset_name")==null);
            }else{
                if(!block.ContainsKey("functionCall")){
                    Require(block.ContainsKey("text")||block.ContainsKey("thoughtSignature"));return;
                }
                block=Get(block,"functionCall") as ToolFields;
                Require(block!=null);
            }
            string field=Claude?"input":"args";
            var args=Get(block,field) as ToolFields;
            bool emptyGemini=!Claude&&!block.ContainsKey(field);
            pending.Add(new CustomerToolCall(index,TextOf(block,"id"),TextOf(block,"name"),
                emptyGemini?"{}":json.Serialize(args),false));
            Require((args!=null||emptyGemini)&&(!block.ContainsKey("id")||block["id"] is string));
            // The only local tool has no arguments. Never treat streamed arguments as an empty object.
            if(!Claude)Require(Get(block,"partialArgs")==null&&
                (!block.ContainsKey("willContinue")||Object.Equals(block["willContinue"],false)));
        }

        void ParseMessages(bool stream){
            if(!stream){
                var doc=json.Deserialize<ToolFields>(Raw);
                Require(TextOf(doc,"role")=="assistant"&&TextOf(doc,"model")==model&&Get(doc,"error")==null);
                var list=Get(doc,"content") as IList;
                Require(list!=null);
                foreach(var item in list)AddBlock(item as ToolFields);
                if(pending.Count!=0)Require(TextOf(doc,"stop_reason")=="tool_use");
                return;
            }
            bool started=false,stopped=false,ended=false;
            ToolFields open=null;
            var args=new StringBuilder();
            foreach(string data in CustomerEventData(Raw)){
                var frame=json.Deserialize<ToolFields>(data);
                string kind=TextOf(frame,"type");
                if(kind=="ping")continue;
                Require(!ended&&Get(frame,"error")==null);
                if(kind=="message_start"){
                    var msg=Get(frame,"message");
                    Require(!started&&TextOf(msg,"role")=="assistant"&&TextOf(msg,"model")==model);
                    started=true;continue;
                }
                Require(started);
                if(kind=="message_delta"){
                    Require(open==null&&!stopped);
                    var reason=Get(Get(frame,"delta"),"stop_reason");
                    if(reason!=null){Require(Object.Equals(reason,"tool_use"));stopped=true;}
                    continue;
                }
                if(kind=="message_stop"){Require(stopped);ended=true;continue;}
                Require(!stopped&&Object.Equals(Get(frame,"index"),blocks.Count));
                if(kind=="content_block_start"){
                    Require(open==null);
                    open=Get(frame,"content_block") as ToolFields;
                    Require(open!=null);args.Clear();continue;
                }
                Require(open!=null);
                var type=TextOf(open,"type");
                if(kind=="content_block_delta"){
                    var delta=Get(frame,"delta");
                    var deltaType=TextOf(delta,"type");
                    if(type=="tool_use"&&deltaType=="input_json_delta"){
                        string fragment=TextOf(delta,"partial_json");
                        Require(fragment!=null);args.Append(fragment);
                    }else{
                        string key=type=="thinking"&&deltaType=="signature_delta"?"signature":
                            type=="thinking"&&deltaType=="thinking_delta"?"thinking":
                            type=="text"&&deltaType=="text_delta"?"text":null;
                        Require(key!=null&&TextOf(delta,key)!=null);
                        open[key]=(TextOf(open,key)??"")+TextOf(delta,key);
                    }
                }else{
                    Require(kind=="content_block_stop"&&!Object.Equals(Get(frame,"incomplete"),true));
                    if(args.Length!=0){
                        var original=Get(open,"input") as ToolFields;
                        Require(original!=null&&original.Count==0);
                        open["input"]=json.Deserialize<ToolFields>(args.ToString());
                    }
                    AddBlock(open);open=null;
                }
            }
            if(open!=null&&TextOf(open,"type")=="tool_use")
                pending.Add(new CustomerToolCall(blocks.Count,TextOf(open,"id"),TextOf(open,"name"),args.ToString(),false));
            Require(ended);
        }

        void ParseGenerateContent(bool stream){
            bool stopped=false;
            string responseId=null;
            foreach(var raw in stream?CustomerEventData(Raw):new[]{Raw}){
                var doc=json.Deserialize<ToolFields>(raw);
                Require(doc!=null&&Get(doc,"error")==null&&Get(Get(doc,"promptFeedback"),"blockReason")==null);
                if(Get(doc,"modelVersion")!=null)Require(TextOf(doc,"modelVersion")==model);
                var id=TextOf(doc,"responseId");
                if(id!=null){Require(responseId==null||responseId==id);responseId=id;}
                var candidates=Get(doc,"candidates") as IList;
                if(candidates==null||candidates.Count==0){Require(Get(doc,"usageMetadata")!=null);continue;}
                Require(!stopped&&candidates.Count==1);
                var candidate=candidates[0];
                Require(Get(candidate,"index")==null||Object.Equals(Get(candidate,"index"),0));
                var content=Get(candidate,"content");
                if(content!=null){
                    Require(Get(content,"role")==null||TextOf(content,"role")=="model");
                    var parts=Get(content,"parts") as IList;
                    Require(parts!=null);
                    // Keep signed parts intact, including a signature on a text-only part.
                    foreach(var part in parts)AddBlock(part as ToolFields);
                }
                if(Get(candidate,"finishReason")!=null){
                    Require(TextOf(candidate,"finishReason")=="STOP");stopped=true;
                }
            }
            Require(stopped);
        }

        public bool Matches(CustomerModelSettings settings){
            return Complete&&Volatile.Read(ref consumed)==0&&settings!=null&&settings.Protocol==protocol&&
                settings.Endpoint==endpoint&&settings.Model==model&&CustomerChatProfileKey(settings)==profile;
        }

        internal byte[] Continue(CustomerModelSettings settings,IReadOnlyList<CustomerToolResult> results,
                                Func<bool> current,CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(!Matches(settings)||current==null||!current()||results==null||results.Count!=Calls.Count)
                throw new UnauthorizedAccessException();
            var output=new Dictionary<CustomerToolCall,string>();
            foreach(var result in results){
                if(result==null||!result.Authorized||result.Output==null||!Calls.Contains(result.Call)||
                   output.ContainsKey(result.Call))throw new UnauthorizedAccessException();
                output.Add(result.Call,result.Output);
            }
            var replies=new List<object>();
            foreach(var call in Calls){
                if(Claude)replies.Add(new{type="tool_result",tool_use_id=call.Id,content=output[call]});
                else{
                    var result=new ToolFields{{"name",call.Name},{"response",new{output=output[call]}}};
                    if(call.Id!=null)result["id"]=call.Id;
                    replies.Add(new{functionResponse=result});
                }
            }
            var next=new ToolFields(packet);
            var history=((IList)packet[Sequence]).Cast<object>().ToList();
            history.Add(Claude?(object)new{role="assistant",content=blocks}:new{role="model",parts=blocks});
            history.Add(Claude?(object)new{role="user",content=replies}:new{role="user",parts=replies});
            next[Sequence]=history;
            byte[] bytes=Encoding.UTF8.GetBytes(json.Serialize(next));
            if(token.IsCancellationRequested||!current()||!Matches(settings)||Interlocked.Exchange(ref consumed,1)!=0){
                Array.Clear(bytes,0,bytes.Length);
                throw new OperationCanceledException();
            }
            return bytes;
        }
    }
}
