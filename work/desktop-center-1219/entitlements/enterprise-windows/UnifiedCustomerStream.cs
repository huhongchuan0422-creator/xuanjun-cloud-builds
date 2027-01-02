using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

partial class Workspace {
    sealed class CustomerStreamPreview {
        readonly string protocol,selected;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        readonly StringBuilder line=new StringBuilder();
        readonly List<string> data=new List<string>();
        bool followingCr,stopped,verified;

        internal CustomerStreamPreview(string protocol,string selected){
            this.protocol=protocol;this.selected=selected;
        }

        internal string Push(string chunk){
            var output=new StringBuilder();
            foreach(char ch in chunk){
                if(followingCr){
                    followingCr=false;
                    if(ch=='\n')continue;
                }
                if(ch!='\r'&&ch!='\n'){line.Append(ch);continue;}
                followingCr=ch=='\r';
                string current=line.ToString();
                line.Clear();
                if(current.StartsWith("data:",StringComparison.Ordinal)){
                    var value=current.Substring(5);
                    data.Add(value.StartsWith(" ",StringComparison.Ordinal)?value.Substring(1):value);
                }else if(current.Length==0&&data.Count!=0){
                    output.Append(PreviewEvent(String.Join("\n",data)));
                    data.Clear();
                }
            }
            return output.ToString();
        }

        string PreviewEvent(string value){
            if(stopped||value=="[DONE]"){stopped=true;return null;}
            try{
                var item=json.Deserialize<Dictionary<string,object>>(value);
                var kind=CustomerEventField(item,"type") as string;
                if(kind=="error"||CustomerEventField(item,"error")!=null){stopped=true;return null;}
                var info=protocol==CustomerResponses?CustomerEventField(item,"response") as Dictionary<string,object>:item;
                var model=CustomerEventField(info,"model") as string;
                if(model!=null){
                    if(model!=selected){stopped=true;return null;}
                    verified=true;
                }
                if(!verified)return null;
                if(protocol==CustomerResponses){
                    return kind=="response.output_text.delta"?CustomerEventField(item,"delta") as string:null;
                }
                var choices=CustomerEventField(item,"choices") as System.Collections.IList;
                if(choices==null||choices.Count!=1)return null;
                var choice=choices[0] as Dictionary<string,object>;
                if(!Object.Equals(CustomerEventField(choice,"index"),0))return null;
                var delta=CustomerEventField(choice,"delta") as Dictionary<string,object>;
                var role=CustomerEventField(delta,"role") as string;
                if(role!=null&&role!="assistant"){stopped=true;return null;}
                return CustomerEventField(delta,"content") as string;
            }catch(ArgumentException){stopped=true;return null;}
             catch(InvalidOperationException){stopped=true;return null;}
        }
    }

    static IEnumerable<string> CustomerEventData(string raw){
        using(var reader=new StringReader(raw)){
            var lines=new List<string>();
            string line;
            while((line=reader.ReadLine())!=null){
                if(line.Length==0){
                    if(lines.Count!=0)yield return String.Join("\n",lines);
                    lines.Clear();
                }else if(line.StartsWith("data:",StringComparison.Ordinal)){
                    var value=line.Substring(5);
                    lines.Add(value.StartsWith(" ",StringComparison.Ordinal)?value.Substring(1):value);
                }
            }
        }
    }

    static object CustomerEventField(Dictionary<string,object> item,string name){
        object value;
        return item!=null&&item.TryGetValue(name,out value)?value:null;
    }

    static string CustomerStreamText(CustomerModelResponse response,string selected,string protocol,out string status,bool showUsage=true){
        if(!response.IsEventStream||(int)response.Status<200||(int)response.Status>=300)
            return CustomerTextAnswer(response,selected,protocol,out status,showUsage);
        var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        try{
            object output;
            if(protocol==CustomerResponses){
                output=CustomerResponseTerminal(json,response.Body);
            }else{
                output=CustomerChatTerminal(json,response.Body);
            }
            if(output!=null)
                return CustomerTextAnswer(new CustomerModelResponse(response.Status,json.Serialize(output)),selected,protocol,out status,showUsage);
        }catch(ArgumentException){}
         catch(InvalidOperationException){}
        status="未确认数据流完整结束。原始回包、草稿及附件保留。"+(showUsage?"本次 Token 用量待核。":"");
        return null;
    }

    static object CustomerResponseTerminal(JavaScriptSerializer json,string raw){
        object final=null;
        bool ended=false;
        foreach(var data in CustomerEventData(raw)){
            if(data=="[DONE]")break;
            if(ended)return null;
            var item=json.Deserialize<Dictionary<string,object>>(data);
            var kind=CustomerEventField(item,"type") as string;
            if(kind=="error")return null;
            if(kind=="response.completed"||kind=="response.failed"||kind=="response.incomplete"){
                final=CustomerEventField(item,"response");
                ended=true;
            }
        }
        return final;
    }

    static object CustomerChatTerminal(JavaScriptSerializer json,string raw){
        string model=null,role=null,finish=null;
        object usage=null;
        var text=new StringBuilder();
        bool tool=false,other=false,ended=false;
        foreach(var data in CustomerEventData(raw)){
            if(data=="[DONE]"){ended=true;break;}
            var item=json.Deserialize<Dictionary<string,object>>(data);
            if(CustomerEventField(item,"error")!=null)return null;
            var actual=CustomerEventField(item,"model") as string;
            if(actual!=null){
                if(model!=null&&model!=actual)return null;
                model=actual;
            }
            var currentUsage=CustomerEventField(item,"usage");
            if(currentUsage!=null)usage=currentUsage;
            var choices=CustomerEventField(item,"choices") as System.Collections.IList;
            if(choices==null||choices.Count==0)continue;
            if(choices.Count!=1||finish!=null)return null;
            var choice=choices[0] as Dictionary<string,object>;
            if(!Object.Equals(CustomerEventField(choice,"index"),0))return null;
            var delta=CustomerEventField(choice,"delta") as Dictionary<string,object>;
            var author=CustomerEventField(delta,"role") as string;
            if(author!=null){
                if(role!=null&&role!=author)return null;
                role=author;
            }
            var content=CustomerEventField(delta,"content");
            if(content is string)text.Append((string)content);
            else if(content!=null)other=true;
            var tools=CustomerEventField(delta,"tool_calls") as System.Collections.IList;
            if((tools!=null&&tools.Count!=0)||CustomerEventField(delta,"function_call")!=null)tool=true;
            if(CustomerEventField(delta,"audio")!=null||CustomerEventField(delta,"refusal")!=null)other=true;
            finish=CustomerEventField(choice,"finish_reason") as string;
        }
        if(!ended||finish==null||other&&!tool)return null;
        return new{model,usage,choices=new[]{new{finish_reason=tool?"tool_calls":finish,
            message=new{role,content=text.ToString()}}}};
    }
}
