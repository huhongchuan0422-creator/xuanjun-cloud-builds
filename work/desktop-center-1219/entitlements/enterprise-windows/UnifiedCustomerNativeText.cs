using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using NativeFields=System.Collections.Generic.Dictionary<string,object>;

partial class Workspace {
    // Only the current turn may carry explicitly selected files. Prior turns stay text-only.
    static byte[] CustomerNativeTextPayload(CustomerModelSettings settings,string input,IReadOnlyList<string> history,bool stream,
                                            IReadOnlyList<string> files=null,Action<string,string> observed=null,
                                            object textTool=null){
        bool attached=files!=null&&files.Count!=0;
        if(settings==null||!attached&&String.IsNullOrWhiteSpace(input)||history!=null&&
           (history.Count%2!=0||history.Any(t=>t==null)))throw new InvalidDataException("请核对本轮文字和对话记录。");
        bool endpointStream=ValidateCustomerDestination(settings);
        long? limit=settings.MaxOutputTokens;
        if(limit<=0)throw new InvalidDataException("请按所选模型填写有效的最大输出 Token 数。");
        var prior=history??new string[0];
        var payload=new NativeFields();
        if(settings.Protocol==CustomerMessages){
            if(!limit.HasValue)throw new InvalidDataException("Messages 要求明确填写 max_tokens。");
            object current=attached?(object)CustomerNativeParts(true,input,files,observed):input;
            var messages=prior.Select((s,i)=>new{role=i%2==0?"user":"assistant",content=(object)s})
                .Concat(new[]{new{role="user",content=current}}).ToArray();
            payload["model"]=settings.Model;payload["messages"]=messages;
            payload["max_tokens"]=limit.Value;payload["stream"]=stream;
        }else if(settings.Protocol==CustomerGenerateContent){
            if(endpointStream!=stream)throw new InvalidDataException("Gemini 流模式须与已保存的完整请求地址一致。");
            var current=attached?CustomerNativeParts(false,input,files,observed):new object[]{new{text=input}};
            var contents=prior.Select((s,i)=>new{role=i%2==0?"user":"model",parts=new object[]{new{text=s}}})
                .Concat(new[]{new{role="user",parts=current}}).ToArray();
            payload["contents"]=contents;
            if(limit.HasValue)payload["generationConfig"]=new{maxOutputTokens=limit.Value};
        }else throw new InvalidDataException("请选择已配置的原生协议。");
        if(textTool!=null)payload["tools"]=new[]{textTool};
        return Encoding.UTF8.GetBytes(new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(payload));
    }

    static object[] CustomerNativeParts(bool messages,string input,IReadOnlyList<string> files,Action<string,string> observed){
        var parts=new List<object>();
        if(!String.IsNullOrEmpty(input))parts.Add(messages?(object)new{type="text",text=input}:new{text=input});
        foreach(var path in files){
            string ext=(Path.GetExtension(path)??"").ToLowerInvariant();
            string mime=CustomerFileMime(ext);
            switch(ext){
                case ".txt": case ".md": case ".csv": case ".json": case ".html": case ".xml":
                case ".py": case ".js": case ".ts": case ".cs": case ".java": case ".cpp":
                case ".c": case ".css": case ".yaml": case ".yml": mime="text/plain"; break;
                case ".heic": case ".heif": mime="image/"+ext.Substring(1); break;
                case ".m4a": case ".aiff": case ".aac": case ".ogg": case ".flac": case ".l16":
                case ".opus": case ".alaw": case ".mulaw": mime="audio/"+ext.Substring(1); break;
                case ".mov": case ".mpeg": case ".avi": case ".mpg": case ".wmv": case ".3gpp":
                    mime="video/"+ext.Substring(1); break;
                case ".flv": mime="video/x-flv"; break;
            }
            bool image=mime=="image/jpeg"||mime=="image/png"||mime=="image/webp"||
                (messages?mime=="image/gif":mime=="image/heic"||mime=="image/heif");
            bool media=!messages&&(mime.StartsWith("audio/",StringComparison.Ordinal)||mime.StartsWith("video/",StringComparison.Ordinal));
            if(!image&&!media&&mime!="application/pdf"&&mime!="text/plain")
                throw new InvalidDataException((messages?"Messages":"Gemini")+" 未接入此附件格式。请重新选择，整条消息未发送。");
            var bytes=ReadCustomerAttachment(path);
            try{
                if(bytes.Length==0)throw new InvalidDataException("所选附件为空，请重新选择。整条消息未发送。");
                if(observed!=null)using(var hash=SHA256.Create())
                    observed(path,Convert.ToBase64String(hash.ComputeHash(bytes)));
                if(mime=="text/plain"){
                    string text;
                    try{text=new UTF8Encoding(false,true).GetString(bytes);}
                    catch(DecoderFallbackException){throw new InvalidDataException("文字附件需要 UTF-8 编码。整条消息未发送。");}
                    if(messages)parts.Add(new{type="document",source=new{type="text",media_type=mime,data=text}});
                    else parts.Add(new{text});
                }else{
                    string data=Convert.ToBase64String(bytes);
                    if(messages)parts.Add(new{type=image?"image":"document",source=new{type="base64",media_type=mime,data}});
                    else parts.Add(new{inlineData=new{mimeType=mime,data}});
                }
            }finally{Array.Clear(bytes,0,bytes.Length);}
        }
        return parts.ToArray();
    }

    static string CustomerNativeTextAnswer(CustomerModelResponse response,CustomerModelSettings settings,out string status,bool showUsage=true){
        if(response==null||(int)response.Status<200||(int)response.Status>=300){
            status=(response==null?"未取得客户接口回包":"客户接口返回 HTTP "+(int)response.Status)+"。草稿已保留。";
            return null;
        }
        var parser=new CustomerNativeTextStream(settings);
        if(response.IsEventStream)parser.Feed(response.Body);
        else parser.ReadDocument(response.Body);
        return parser.Finish(out status,showUsage);
    }

    sealed class CustomerNativeTextStream {
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        readonly StringBuilder answer=new StringBuilder(),line=new StringBuilder();
        readonly List<string> data=new List<string>();
        readonly NativeFields counts=new NativeFields();
        readonly string requested;
        readonly bool messages;
        bool cr,started,ended,stopped,usageFinal;
        string actual,responseId,block,error;
        int nextBlock;

        internal CustomerNativeTextStream(CustomerModelSettings settings){
            if(settings==null||String.IsNullOrWhiteSpace(settings.Model)||
               (settings.Protocol!=CustomerMessages&&settings.Protocol!=CustomerGenerateContent))throw new InvalidDataException();
            requested=settings.Model;
            messages=settings.Protocol==CustomerMessages;
        }

        static object Get(NativeFields fields,string name){
            object value;
            return fields!=null&&fields.TryGetValue(name,out value)?value:null;
        }
        static void Require(bool ok){
            if(!ok)throw new InvalidDataException();
        }
        void Bind(NativeFields doc,string name,string id){
            var model=Get(doc,name);
            if(model!=null){
                actual=model as string;
                Require(!String.IsNullOrWhiteSpace(actual));
                if(actual!=requested){error="回报型号 "+actual+" 与请求型号 "+requested+" 不同。";return;}
            }
            var current=Get(doc,id);
            if(current==null)return;
            Require(current is string&&(responseId==null||responseId==(string)current));
            responseId=(string)current;
        }
        void Usage(NativeFields doc,bool final){
            var item=Get(doc,messages?"usage":"usageMetadata") as NativeFields;
            if(item==null)return;
            // Both providers report cumulative counts. The start event is not final usage.
            foreach(var field in item)counts[field.Key]=field.Value;
            if(final&&item.ContainsKey(messages?"output_tokens":"candidatesTokenCount"))usageFinal=true;
        }
        static long Tokens(NativeFields counts,string key,bool optional=false){
            if(optional&&!counts.ContainsKey(key))return 0;
            object value=Get(counts,key);
            long n=value is int?(int)value:value is long?(long)value:-1;
            Require(n>=0);
            return n;
        }
        internal static Tuple<long,long,long,long> TokenTotals(NativeFields counts,bool messages){
            try{
                Require(counts!=null);
                checked{
                    long input=Tokens(counts,messages?"input_tokens":"promptTokenCount");
                    long output=Tokens(counts,messages?"output_tokens":"candidatesTokenCount");
                    if(messages)input+=Tokens(counts,"cache_creation_input_tokens",true)+Tokens(counts,"cache_read_input_tokens",true);
                    long thinking=messages?0:Tokens(counts,"thoughtsTokenCount",true);
                    long tool=messages?0:Tokens(counts,"toolUsePromptTokenCount",true);
                    long total=input+output+thinking+tool;
                    string reported=messages?"total_tokens":"totalTokenCount";
                    if(counts.ContainsKey(reported))Require(Tokens(counts,reported)==total);
                    return Tuple.Create(input,output,thinking,tool);
                }
            }catch(InvalidDataException){}catch(OverflowException){}
            return null;
        }
        string Meter(){
            var n=usageFinal?TokenTotals(counts,messages):null;
            if(n==null)return "本次 Token 用量待核。";
            return "输入 "+n.Item1+"，输出 "+n.Item2+(n.Item3==0?"":"，思考 "+n.Item3)+
                (n.Item4==0?"":"，工具提示 "+n.Item4)+"，合计 "+(n.Item1+n.Item2+n.Item3+n.Item4)+" Token。";
        }
        void Append(object value){
            Require(value is string);
            answer.Append((string)value);
        }
        void StartBlock(NativeFields part){
            block=Get(part,"type") as string;
            if(block=="text")Append(Get(part,"text"));
            else if(block!="thinking"&&block!="redacted_thinking")
                error="回包含工具或非文字内容，未执行。";
        }
        void Stop(object reason){
            if(!Object.Equals(reason,messages?"end_turn":"STOP")){
                error=Object.Equals(reason,"max_tokens")||Object.Equals(reason,"MAX_TOKENS")?
                    "厂商返回截断结果。":"厂商未确认本轮文字完整结束。";
                return;
            }
            stopped=true;
        }
        void Claude(NativeFields doc,bool streaming){
            string kind=Get(doc,"type") as string;
            if(streaming&&kind=="ping")return;
            Require(!ended);
            if(!streaming||kind=="message_start"){
                Require(!started);
                var message=streaming?Get(doc,"message") as NativeFields:doc;
                Require(Object.Equals(Get(message,"role"),"assistant"));
                Bind(message,"model","id");
                if(error!=null)return;
                started=true;
                Usage(message,!streaming);
                var parts=Get(message,"content") as IList;
                if(streaming){Require(parts==null||parts.Count==0);return;}
                Require(parts!=null);
                foreach(object part in parts){
                    StartBlock(part as NativeFields);
                    if(error!=null)return;
                }
                block=null;
                Stop(Get(message,"stop_reason"));ended=stopped;
                return;
            }
            Require(started);
            if(kind=="message_delta"){
                Require(block==null);
                Usage(doc,true);
                object reason=Get(Get(doc,"delta") as NativeFields,"stop_reason");
                if(reason!=null)Stop(reason);
                return;
            }
            if(kind=="message_stop"){Require(stopped&&block==null);ended=true;return;}
            Require(!stopped&&Object.Equals(Get(doc,"index"),nextBlock));
            if(kind=="content_block_start"){
                Require(block==null);
                StartBlock(Get(doc,"content_block") as NativeFields);
            }else if(kind=="content_block_delta"){
                var delta=Get(doc,"delta") as NativeFields;
                var type=Get(delta,"type") as string;
                if(block=="text"&&type=="text_delta")Append(Get(delta,"text"));
                else Require((block=="thinking"&&(type=="thinking_delta"||type=="signature_delta"))||
                             (block=="text"&&type=="citations_delta"));
            }else{
                Require(kind=="content_block_stop"&&block!=null&&!Object.Equals(Get(doc,"incomplete"),true));
                block=null;nextBlock++;
            }
        }

        void Gemini(NativeFields doc){
            Bind(doc,"modelVersion","responseId");
            if(error!=null)return;
            Usage(doc,true);
            if(Get(Get(doc,"promptFeedback") as NativeFields,"blockReason")!=null){
                error="厂商未接受本次输入。";return;
            }
            var list=Get(doc,"candidates") as IList;
            if(list==null||list.Count==0){
                Require(Get(doc,"usageMetadata")!=null);
                return;
            }
            Require(!ended&&list.Count==1);
            var candidate=list[0] as NativeFields;
            Require(candidate!=null&&(Get(candidate,"index")==null||Object.Equals(Get(candidate,"index"),0)));
            var content=Get(candidate,"content") as NativeFields;
            if(content!=null){
                Require(Get(content,"role")==null||Object.Equals(Get(content,"role"),"model"));
                var parts=Get(content,"parts") as IList;
                Require(parts!=null);
                foreach(object value in parts){
                    var part=value as NativeFields;
                    if(part==null||!(Get(part,"text") is string)||
                       part.Keys.Any(k=>k!="text"&&k!="thought"&&k!="thoughtSignature")){
                        error="回包含工具或非文字内容，未执行。";return;
                    }
                    if(!Object.Equals(Get(part,"thought"),true))Append(Get(part,"text"));
                }
            }
            object finish=Get(candidate,"finishReason");
            if(finish!=null){Stop(finish);ended=stopped;}
        }

        void Parse(string text,bool streaming){
            if(error!=null)return;
            try{
                var doc=json.Deserialize<NativeFields>(text);
                Require(doc!=null&&Get(doc,"error")==null&&!Object.Equals(Get(doc,"type"),"error"));
                if(messages)Claude(doc,streaming);else Gemini(doc);
            }catch(ArgumentException){error="厂商回包格式无效。";}
             catch(InvalidOperationException){error="未能解析厂商回包。";}
             catch(InvalidDataException){error="厂商回包内容或事件顺序不完整。";}
        }
        internal void ReadDocument(string text){Parse(text,false);}
        internal string Feed(string chunk){
            int offset=answer.Length;
            if(chunk==null||error!=null)return "";
            foreach(char c in chunk){
                if(cr){cr=false;if(c=='\n')continue;}
                if(c!='\r'&&c!='\n'){line.Append(c);continue;}
                cr=c=='\r';
                string field=line.ToString();line.Clear();
                if(field.StartsWith("data:",StringComparison.Ordinal))
                    data.Add(field.Substring(field.StartsWith("data: ",StringComparison.Ordinal)?6:5));
                else if(field.Length==0&&data.Count!=0){
                    Parse(String.Join("\n",data),true);
                    data.Clear();
                    if(error!=null)return "";
                }
            }
            return answer.ToString(offset,answer.Length-offset);
        }
        internal string Finish(out string status,bool showUsage=true){
            string usage=showUsage?Meter():"";
            string text=answer.ToString();
            if(error!=null||!ended||!stopped||line.Length!=0||data.Count!=0||String.IsNullOrWhiteSpace(text)){
                status=(error??"未取得完整文字或流结束回执。")+"草稿已保留。"+usage;
                return null;
            }
            status=(actual==null?"请求型号 "+requested+"，厂商未报告实际型号。":"实际型号 "+actual+"。")+usage;
            return text;
        }
    }
}
