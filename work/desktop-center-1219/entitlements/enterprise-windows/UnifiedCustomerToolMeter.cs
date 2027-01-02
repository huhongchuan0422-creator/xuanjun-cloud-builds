using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

partial class Workspace {
    sealed class CustomerToolMeter {
        readonly string protocol;
        readonly List<Tuple<long,long,long,long>> rounds=new List<Tuple<long,long,long,long>>();
        readonly Dictionary<int,long> totalOnly=new Dictionary<int,long>();
        internal CustomerToolMeter(string protocol){this.protocol=protocol;}
        internal void Begin(){rounds.Add(null);}
        internal Tuple<long,long,long,long> Latest {get{return rounds.LastOrDefault();}}
        internal long? LatestTotalOnly {
            get{long value;return totalOnly.TryGetValue(rounds.Count-1,out value)?(long?)value:null;}
        }

        internal void Record(CustomerModelResponse response){
            if(rounds.Count==0||response==null||(int)response.Status<200||(int)response.Status>=300)return;
            var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
            Dictionary<string,object> usage=null;
            try{
                if(CustomerRawOnly(protocol)){
                    rounds[rounds.Count-1]=NativeRound(json,response);
                    return;
                }
                if(response.IsEventStream){
                    foreach(var data in CustomerEventData(response.Body)){
                        if(data=="[DONE]")break;
                        var item=json.Deserialize<Dictionary<string,object>>(data);
                        var native=protocol==CustomerResponses?
                            CustomerEventField(item,"response") as Dictionary<string,object>:item;
                        var reported=CustomerEventField(native,"usage");
                        if(reported!=null)usage=reported as Dictionary<string,object>;
                    }
                }else{
                    var native=json.Deserialize<Dictionary<string,object>>(response.Body);
                    usage=CustomerEventField(native,"usage") as Dictionary<string,object>;
                }
            }catch(ArgumentException){return;}
             catch(InvalidOperationException){return;}
            var input=CustomerUsageCount(usage,protocol==CustomerResponses?"input_tokens":"prompt_tokens");
            var output=CustomerUsageCount(usage,protocol==CustomerResponses?"output_tokens":"completion_tokens");
            var total=CustomerUsageCount(usage,"total_tokens");
            if(!input.HasValue||!output.HasValue){
                if(CustomerHasOnlyTotal(usage,protocol,total))
                    totalOnly[rounds.Count-1]=total.Value;
                return;
            }
            if(input.Value>Int64.MaxValue-output.Value||
               usage.ContainsKey("total_tokens")&&total!=input.Value+output.Value)return;
            rounds[rounds.Count-1]=Tuple.Create(input.Value,output.Value,0L,0L);
        }

        Tuple<long,long,long,long> NativeRound(JavaScriptSerializer json,CustomerModelResponse response){
            bool claude=protocol==CustomerMessages;
            if(!response.IsEventStream){
                var body=json.Deserialize<Dictionary<string,object>>(response.Body);
                return CustomerNativeTextStream.TokenTotals(
                    CustomerEventField(body,claude?"usage":"usageMetadata") as Dictionary<string,object>,claude);
            }
            bool started=false,stopped=false,ended=false,reported=false;
            var counts=new Dictionary<string,object>();
            foreach(var raw in CustomerEventData(response.Body)){
                var item=json.Deserialize<Dictionary<string,object>>(raw);
                if(item==null||CustomerEventField(item,"error")!=null)return null;
                if(claude){
                    var kind=CustomerEventField(item,"type") as string;
                    if(kind=="ping")continue;
                    if(ended||kind=="error")return null;
                    if(kind=="message_start"){
                        if(started)return null;
                        started=true;
                        item=CustomerEventField(item,"message") as Dictionary<string,object>;
                    }else if(kind=="message_delta"){
                        var delta=CustomerEventField(item,"delta") as Dictionary<string,object>;
                        if(CustomerEventField(delta,"stop_reason")!=null)stopped=true;
                    }else if(kind=="message_stop"){ended=started&&stopped;continue;}
                    else continue;
                    var usage=CustomerEventField(item,"usage") as Dictionary<string,object>;
                    if(usage==null)continue;
                    foreach(var field in usage)counts[field.Key]=field.Value;
                    if(kind=="message_delta"&&usage.ContainsKey("output_tokens"))reported=true;
                }else{
                    var candidates=CustomerEventField(item,"candidates") as System.Collections.IList;
                    if(candidates!=null&&candidates.Count>0){
                        if(ended||candidates.Count!=1)return null;
                        var candidate=candidates[0] as Dictionary<string,object>;
                        ended=CustomerEventField(candidate,"finishReason")!=null;
                    }
                    var usage=CustomerEventField(item,"usageMetadata") as Dictionary<string,object>;
                    if(ended&&usage!=null){counts=usage;reported=true;}
                }
            }
            return ended&&reported?CustomerNativeTextStream.TokenTotals(counts,claude):null;
        }

        static string Detail(decimal input,decimal output,decimal thinking,decimal tools){
            return "输入 "+input+"，输出 "+output+(thinking==0?"":"，思考 "+thinking)+
                (tools==0?"":"，工具提示 "+tools);
        }

        internal string Summary(){
            if(rounds.Count==0)return "";
            var known=rounds.Where(value=>value!=null).ToArray();
            var pending=rounds.Count-known.Length-totalOnly.Count;
            var detail=rounds.Select((value,index)=>(index==0?"对话请求":"任务执行续调 "+index)+" "+
                (value!=null?Detail(value.Item1,value.Item2,value.Item3,value.Item4):
                    totalOnly.ContainsKey(index)?"合计 "+totalOnly[index]+"（未分输入和输出）":"待核"));
            decimal input=known.Sum(value=>(decimal)value.Item1);
            decimal output=known.Sum(value=>(decimal)value.Item2);
            decimal thinking=known.Sum(value=>(decimal)value.Item3);
            decimal tools=known.Sum(value=>(decimal)value.Item4);
            decimal sum=input+output+thinking+tools+totalOnly.Values.Sum(value=>(decimal)value);
            string total=known.Length+totalOnly.Count==0?"":(pending==0?"。总计 ":"。已知小计 ")+
                (totalOnly.Count==0?Detail(input,output,thinking,tools)+"，合计 ":"")+sum;
            return " 客户接口报告 Token："+String.Join("；",detail)+total+
                (pending==0?"。":"。总用量待核。");
        }
    }
}
