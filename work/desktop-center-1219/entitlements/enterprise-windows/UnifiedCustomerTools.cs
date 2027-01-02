using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ToolObject = System.Collections.Generic.Dictionary<string,object>;

partial class Workspace {
    interface ICustomerToolReview {
        IReadOnlyList<CustomerToolCall> Calls {get;}
        bool Complete {get;}
        bool Matches(CustomerModelSettings settings);
    }
    sealed class CustomerToolCall {
        internal readonly int Index;
        internal readonly string Id,Name,Arguments;
        internal readonly bool Complete;
        internal CustomerToolCall(int index,string id,string name,string arguments,bool complete){
            Index=index;Id=id;Name=name;Arguments=arguments;Complete=complete;
        }
    }

    sealed class CustomerToolResult {
        internal readonly CustomerToolCall Call;
        internal readonly string Output;
        internal readonly bool Authorized;
        internal CustomerToolResult(CustomerToolCall call,string output,bool authorized){
            Call=call;Output=output;Authorized=authorized;
        }
    }

    // A single native assistant turn. This class has no transport or tool runner.
    sealed class CustomerToolTurn : ICustomerToolReview {
        readonly string endpoint,protocol,model,credential;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        readonly SortedDictionary<int,Fragment> parts=new SortedDictionary<int,Fragment>();
        readonly List<object> assistant=new List<object>();
        ToolObject request;
        int consumed;
        internal readonly string Raw;
        internal IReadOnlyList<CustomerToolCall> Calls {get;private set;}
        internal bool Complete {get;private set;}
        IReadOnlyList<CustomerToolCall> ICustomerToolReview.Calls{get{return Calls;}}
        bool ICustomerToolReview.Complete{get{return Complete;}}
        bool ICustomerToolReview.Matches(CustomerModelSettings settings){return Matches(settings);}

        sealed class Fragment {
            internal string Id,Name,Item;
            internal readonly StringBuilder Arguments=new StringBuilder();
            internal bool Final;
            internal void Bind(string id,string name,string item){
                Require((Id==null||id==null||Id==id)&&(Name==null||name==null||Name==name)&&
                        (Item==null||item==null||Item==item));
                Id=Id??id;Name=Name??name;Item=Item??item;
            }
            internal void Finish(string args){
                Require(args!=null&&(Arguments.Length==0&&!Final||Arguments.ToString()==args));
                if(Arguments.Length==0)Arguments.Append(args);
                Final=true;
            }
        }
        Fragment Part(int index){
            Require(index>=0);
            Fragment part;
            if(!parts.TryGetValue(index,out part))parts.Add(index,part=new Fragment());
            return part;
        }
        static void Require(bool ok){if(!ok)throw new InvalidDataException();}
        static object Field(object value,string key){return CustomerEventField(value as ToolObject,key);}
        static string TextOf(object value,string key){return Field(value,key) as string;}
        static int IndexOf(object value,string key){
            var number=Field(value,key);
            return number is int?(int)number:-1;
        }
        bool Responses {get{return protocol==CustomerResponses;}}
        string Sequence {get{return Responses?"input":"messages";}}

        CustomerToolTurn(CustomerModelSettings settings,string raw){
            endpoint=settings.Endpoint;protocol=settings.Protocol;model=settings.Model;
            credential=CustomerCredential(settings.Key);Raw=raw;
        }

        internal static CustomerToolTurn Read(CustomerModelSettings settings,byte[] originalRequest,CustomerModelResponse response){
            var turn=new CustomerToolTurn(settings,response.Body);
            try{
                Require(turn.Responses||turn.protocol==CustomerChatCompletions);
                if(response.IsEventStream)turn.Stream();
                else turn.ReadBody(turn.json.Deserialize<ToolObject>(turn.Raw));
                Require((int)response.Status>=200&&(int)response.Status<300&&turn.parts.Count>0);
                turn.BindRequest(originalRequest);
                turn.Complete=true;
            }catch(InvalidDataException){}
             catch(ArgumentException){}
             catch(InvalidOperationException){}
            turn.Calls=Array.AsReadOnly(turn.parts.Select(p=>new CustomerToolCall(p.Key,p.Value.Id,
                p.Value.Name,p.Value.Arguments.ToString(),turn.Complete)).ToArray());
            turn.parts.Clear();
            return turn;
        }

        void BindRequest(byte[] bytes){
            CustomerModelEndpoint(endpoint);
            var packet=json.Deserialize<ToolObject>(new UTF8Encoding(false,true).GetString(bytes));
            var declared=Field(packet,"tools") as IList;
            var input=Field(packet,Sequence);
            var sequence=input as IList;
            if(Responses&&input is string){
                // The first request is already sent verbatim. Use its equivalent user item for continuation.
                sequence=new object[]{new ToolObject{{"role","user"},{"content",(string)input}}};
                packet[Sequence]=sequence;
            }
            Require(TextOf(packet,"model")==model&&sequence!=null&&declared!=null);
            var choice=Field(packet,"tool_choice");
            Require(!String.Equals(choice as string,"none",StringComparison.Ordinal));
            var chosen=TextOf(Responses?choice:Field(choice,"function"),"name");
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var entry in sequence){
                string id=TextOf(entry,Responses?"call_id":"tool_call_id");
                if(id!=null)ids.Add(id);
                var previous=Field(entry,"tool_calls") as IList;
                if(previous!=null)foreach(var call in previous)ids.Add(TextOf(call,"id"));
            }
            foreach(var part in parts.Values){
                Require(chosen==null||chosen==part.Name);
                Require(part.Final&&!String.IsNullOrWhiteSpace(part.Id)&&ids.Add(part.Id)&&
                    !String.IsNullOrWhiteSpace(part.Name)&&json.DeserializeObject(part.Arguments.ToString()) is ToolObject);
                Require(declared.Cast<object>().Count(tool=>TextOf(tool,"type")=="function"&&
                    TextOf(Responses?tool:Field(tool,"function"),"name")==part.Name)==1);
            }
            request=packet;
        }

        void ReadBody(ToolObject body){
            Require(body!=null&&Field(body,"error")==null);
            if(Responses){
                var output=Field(body,"output") as IList;
                Require(output!=null);
                int count=0;
                for(int i=0;i<output.Count;i++){
                    var item=output[i];
                    string kind=TextOf(item,"type");
                    if(kind=="function_call"){
                        ResponseItem(i,item,true);count++;
                    }else Require(kind=="message"||kind=="reasoning");
                    assistant.Add(item);
                }
                Require(count==parts.Count&&TextOf(body,"status")=="completed"&&Field(body,"incomplete_details")==null);
            }else{
                var choices=Field(body,"choices") as IList;
                Require(choices!=null&&choices.Count==1);
                var msg=Field(choices[0],"message");
                var calls=Field(msg,"tool_calls") as IList;
                Require(calls!=null);
                for(int i=0;i<calls.Count;i++){
                    var fn=Field(calls[i],"function");
                    var part=Part(i);
                    part.Bind(TextOf(calls[i],"id"),TextOf(fn,"name"),null);
                    part.Finish(TextOf(fn,"arguments"));
                    Require(TextOf(calls[i],"type")=="function");
                }
                Require(TextOf(msg,"role")=="assistant"&&Field(msg,"refusal")==null&&
                    TextOf(choices[0],"finish_reason")=="tool_calls");
                assistant.Add(msg);
            }
            Require(TextOf(body,"model")==model);
        }

        void ResponseItem(int index,object item,bool done){
            var part=Part(index);
            part.Bind(TextOf(item,"call_id"),TextOf(item,"name"),TextOf(item,"id"));
            var args=TextOf(item,"arguments");
            if(done){
                part.Finish(args);
                Require(TextOf(item,"call_id")==part.Id&&TextOf(item,"name")==part.Name&&
                    (Field(item,"status")==null||TextOf(item,"status")=="completed"));
            }else if(!String.IsNullOrEmpty(args))part.Arguments.Append(args);
        }

        void Stream(){
            bool ended=false,done=false,matched=false;
            var message=new ToolObject();
            var content=new StringBuilder();
            StringBuilder reasoning=null;
            foreach(var data in CustomerEventData(Raw)){
                Require(!done);
                if(data=="[DONE]"){done=true;continue;}
                var frame=json.Deserialize<ToolObject>(data);
                Require(frame!=null&&Field(frame,"error")==null);
                var source=Responses?Field(frame,"response"):frame;
                if(Field(source,"model")!=null){Require(TextOf(source,"model")==model);matched=true;}
                if(Responses){
                    var type=TextOf(frame,"type");
                    Require(!ended&&type!="error"&&type!="response.failed"&&type!="response.incomplete");
                    if(type=="response.completed"){
                        ReadBody(source as ToolObject);ended=true;
                    }else if(type=="response.output_item.added"||type=="response.output_item.done"){
                        var item=Field(frame,"item");
                        if(TextOf(item,"type")=="function_call")
                            ResponseItem(IndexOf(frame,"output_index"),item,type=="response.output_item.done");
                    }else if(type=="response.function_call_arguments.delta"||type=="response.function_call_arguments.done"){
                        var part=Part(IndexOf(frame,"output_index"));
                        part.Bind(TextOf(frame,"call_id"),TextOf(frame,"name"),TextOf(frame,"item_id"));
                        if(type=="response.function_call_arguments.done")part.Finish(TextOf(frame,"arguments"));
                        else{
                            Require(!part.Final&&TextOf(frame,"delta")!=null);
                            part.Arguments.Append(TextOf(frame,"delta"));
                        }
                    }
                    continue;
                }
                var choices=Field(frame,"choices") as IList;
                Require(choices!=null);
                if(choices.Count==0)continue;
                Require(!ended&&choices.Count==1&&IndexOf(choices[0],"index")==0);
                var delta=Field(choices[0],"delta") as ToolObject;
                Require(delta!=null&&Field(delta,"refusal")==null&&Field(delta,"function_call")==null);
                if(Field(delta,"role")!=null){
                    Require(TextOf(delta,"role")=="assistant");message["role"]="assistant";
                }
                if(Field(delta,"content")!=null){
                    Require(TextOf(delta,"content")!=null);content.Append(TextOf(delta,"content"));
                }
                if(Field(delta,"reasoning_content")!=null){
                    Require(TextOf(delta,"reasoning_content")!=null);
                    if(reasoning==null)reasoning=new StringBuilder();
                    reasoning.Append(TextOf(delta,"reasoning_content"));
                }
                var calls=Field(delta,"tool_calls") as IList;
                if(calls!=null)foreach(var call in calls){
                    var part=Part(IndexOf(call,"index"));
                    var fn=Field(call,"function");
                    part.Bind(TextOf(call,"id"),TextOf(fn,"name"),null);
                    Require(Field(call,"type")==null||TextOf(call,"type")=="function");
                    part.Arguments.Append(TextOf(fn,"arguments"));
                }
                if(Field(choices[0],"finish_reason")!=null){
                    Require(TextOf(choices[0],"finish_reason")=="tool_calls");
                    ended=true;
                }
            }
            Require(ended&&matched);
            if(Responses)return;
            Require(done&&message.ContainsKey("role")&&parts.Keys.SequenceEqual(Enumerable.Range(0,parts.Count)));
            message["content"]=content.Length==0?null:content.ToString();
            if(reasoning!=null)message["reasoning_content"]=reasoning.ToString();
            message["tool_calls"]=parts.Values.Select(p=>new{id=p.Id,type="function",
                function=new{name=p.Name,arguments=p.Arguments.ToString()}}).ToArray();
            foreach(var part in parts.Values)part.Final=true;
            assistant.Add(message);
        }

        internal bool Matches(CustomerModelSettings settings){
            return Complete&&Volatile.Read(ref consumed)==0&&settings!=null&&settings.Endpoint==endpoint&&
                settings.Protocol==protocol&&settings.Model==model&&CustomerCredential(settings.Key)==credential;
        }

        internal byte[] Continue(CustomerModelSettings settings,IReadOnlyList<CustomerToolResult> results,
                                Func<bool> current,CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(!Matches(settings)||current==null||!current()||results==null||results.Count!=Calls.Count)
                throw new UnauthorizedAccessException();
            var responses=new Dictionary<CustomerToolCall,string>();
            foreach(var result in results){
                if(result==null||!result.Authorized||result.Output==null||!Calls.Contains(result.Call)||
                   responses.ContainsKey(result.Call))throw new UnauthorizedAccessException();
                responses.Add(result.Call,result.Output);
            }
            var packet=new ToolObject(request);
            var entries=((IList)packet[Sequence]).Cast<object>().Concat(assistant).ToList();
            foreach(var call in Calls){
                var output=responses[call];
                entries.Add(Responses?(object)new{type="function_call_output",call_id=call.Id,output}:
                    new{role="tool",tool_call_id=call.Id,content=output});
            }
            packet[Sequence]=entries;
            byte[] data=Encoding.UTF8.GetBytes(json.Serialize(packet));
            try{
                token.ThrowIfCancellationRequested();
                if(!current()||!Matches(settings)||token.IsCancellationRequested||
                   Interlocked.Exchange(ref consumed,1)!=0)
                    throw new OperationCanceledException();
                return data;
            }catch{
                Array.Clear(data,0,data.Length);
                throw;
            }
        }
    }
}
