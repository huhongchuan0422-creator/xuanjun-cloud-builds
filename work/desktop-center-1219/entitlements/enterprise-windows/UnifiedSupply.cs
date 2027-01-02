using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
    sealed class PendingSupplyModel {
        public string model;
        public int count;
        public long? reserved;
    }
    sealed class SupplyState {
        public string user_id,source,listing,revision,order,orderVersion,currency,progress,settlement,acceptance;
        public long? quantity,budgetFen;
        public int pendingRequests;
        public PendingSupplyModel[] pendingModels;
        public string latestRequest;
        public long? latestInput,latestOutput;
        public bool available,latestReleased;
        public SupplyModel[] models;
    }
    sealed class SupplyReply {
        public string user_id,source,request_id,model,order,orderVersion,revision,answer;
        public long? inputTokens,outputTokens,cacheTokens;
        public bool Matches(SupplyState state){
            return user_id==state.user_id&&source==state.source&&order==state.order&&
                orderVersion==state.orderVersion&&revision==state.revision&&state.models.Any(m=>m.id==model);
        }
    }
    readonly Dictionary<string,SupplyReply> supplyResults=new Dictionary<string,SupplyReply>();
    const string SupplyUnconfirmed="未能确认执行结果，请更新协作记录核对原单。";
    static string SupplyRequestKey(SupplyState state,string model,string text){
        var parts=new[]{state.user_id,state.source,state.order,state.orderVersion,state.listing,state.revision,model,text};
        var data=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(parts);
        using(var stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(data)))
            return "supply:"+FileTransfer.Hash(stream);
    }

    sealed partial class CenterSession {
        public SupplyState SupplyOrder(string source){
            var state=Call<SupplyState>("market_execution",new{op="state",source});
            if(state==null||Id==null||state.user_id!=Id||state.source!=source)throw new InvalidDataException();
            if(state.available&&(state.currency!="CNY"||String.IsNullOrWhiteSpace(state.order)||
               String.IsNullOrWhiteSpace(state.orderVersion)||String.IsNullOrWhiteSpace(state.revision)||
               (state.quantity>0)==(state.budgetFen>0)||state.models==null||state.models.Length==0||
               state.models.Any(m=>m==null||String.IsNullOrWhiteSpace(m.id)||String.IsNullOrWhiteSpace(m.name)||
                                   m.rateFen<=0||m.available<0)))throw new InvalidDataException();
            return state;
        }
        public SupplyReply AskSupplier(SupplyState state,SupplyModel model,string text,string key,
                                      System.Threading.CancellationToken stopWaiting){
            var reply=Call<SupplyReply>("market_execution",new{op="send",state.source,state.revision,state.order,
                state.orderVersion,model=model.id,request_id=key,text},stopWaiting:stopWaiting);
            if(Id!=state.user_id||reply==null||!reply.Matches(state)||reply.model!=model.id||
               reply.request_id!=key||String.IsNullOrWhiteSpace(reply.answer)||!reply.inputTokens.HasValue||
               !reply.outputTokens.HasValue||reply.inputTokens<0||reply.outputTokens<0||
               reply.cacheTokens<0||reply.inputTokens>long.MaxValue-reply.outputTokens||
               reply.inputTokens+reply.outputTokens<=0||reply.inputTokens+reply.outputTokens>model.available)
                throw new InvalidDataException();
            return reply;
        }
    }

    void AddSupplyExecution(Room room,int seq,TextBox input,Button chat,TextBlock status){
        // Accept the entire draft while the original order is loading. Manual send has its own limit.
        status.Text="正在核对供应方 AI 原单，仍可与对方沟通。";
        input.MaxLength=0;
        input.AcceptsReturn=true;
        input.MaxHeight=165;
        var owner=session;
        var terms=new StackPanel();
        panel.Children.Insert(panel.Children.IndexOf(input),terms);
        var actions=new WrapPanel{Margin=new Thickness(0,0,0,6)};
        actions.Children.Add(chat);panel.Children.Add(actions);
        var result=Text("");result.Name="SupplyResult";result.Visibility=Visibility.Collapsed;
        panel.Children.Add(result);
        Func<bool> current=()=>session==owner&&marketGeneration==seq&&input.IsLoaded;
        Action<SupplyReply> show=reply=>{
            result.Text=reply.answer+Environment.NewLine+"本次用量 · "+
                TurnTokenDetail(reply.inputTokens.Value,reply.outputTokens.Value)+
                (reply.cacheTokens.HasValue?" · 缓存 "+reply.cacheTokens.Value+" Token（不另加）":"")+
                Environment.NewLine+"订单型号 "+reply.model+" · 请求号 "+reply.request_id;
            result.Visibility=Visibility.Visible;
        };
        bool loadingOrder=false;
        input.Loaded+=async(s,e)=>{
            if(!current()||loadingOrder||terms.Children.Count!=0)return;
            loadingOrder=true;
            SupplyState state;
            try{
                state=await Task.Run(()=>owner.SupplyOrder(room.source));
            }catch(CenterSession.Expired){if(current())ForgetAccount();return;}
            catch{
                if(current())status.Text="供应方 AI 暂未接通，仍可与对方沟通。";
                return;
            }finally{loadingOrder=false;}
            if(!current())return;
            if(!state.available){
                supplyResults.Remove(room.source);
                status.Text="未取得可执行的原单，仅可与对方沟通。";
                return;
            }
            string bound=state.quantity>0?ProQuantity(state.quantity.Value):"预算 "+WalletYuan(state.budgetFen);
            status.Text="原单 "+state.order+" · "+bound;
            var summary=String.Join(" · ",new[]{state.progress,state.settlement,state.acceptance}.Where(x=>!String.IsNullOrWhiteSpace(x)));
            if(summary!="")terms.Children.Add(Text(summary));
            SupplyReply last;
            bool cached=supplyResults.TryGetValue(room.source,out last)&&last.Matches(state);
            bool latest=cached&&last.answer!=null&&last.request_id==state.latestRequest;
            bool metered=!String.IsNullOrEmpty(state.latestRequest)&&state.latestInput>=0&&state.latestOutput>=0&&
                state.latestInput<=long.MaxValue-state.latestOutput&&state.latestInput+state.latestOutput>0;
            bool otherRequest=cached&&last.answer==null&&last.request_id!=state.latestRequest;
            if(state.latestReleased&&!otherRequest)
                status.Text+="\n最近一笔未执行，预留额度已恢复。可核对后重试。";
            if(state.pendingRequests>0){
                status.Text+="\n"+(latest||state.latestReleased&&!otherRequest?
                    "另有 "+state.pendingRequests+" 笔执行待核对。":
                    state.pendingRequests+" 笔未能确认执行结果，请更新协作记录核对原单。");
                var details=new List<string>();
                foreach(var row in state.pendingModels??new PendingSupplyModel[0]){
                    var offer=state.models.FirstOrDefault(m=>m.id==row.model);
                    if(offer==null||row.count<=0)continue;
                    details.Add(offer.name+" · 待核 "+row.count+" 笔"+(row.reserved>0?" · 预留 "+row.reserved+" Token":""));
                }
                if(details.Count>0){
                    status.ToolTip=String.Join(Environment.NewLine,details);
                    System.Windows.Automation.AutomationProperties.SetHelpText(status,(string)status.ToolTip);
                }
            }else if(otherRequest||!state.latestReleased&&!metered&&cached&&last.answer==null)status.Text+="\n"+SupplyUnconfirmed;
            if(latest||(cached&&last.answer!=null&&state.pendingRequests==0&&state.latestRequest==null))show(last);
            else if(metered&&!otherRequest)
                terms.Children.Add(Text("最近一笔用量已核对，未取回回复正文。"+TurnTokenDetail(state.latestInput.Value,state.latestOutput.Value)+
                    Environment.NewLine+"请求号 "+state.latestRequest,13));
            SupplyModel selected=null;
            var run=Btn("使用供应方 AI",()=>{});run.Name="SupplySend";run.IsEnabled=false;
            actions.Children.Add(run);
            foreach(var offer in state.models){
                var row=new RadioButton{Name="SupplyModelChoice",GroupName="SupplyModelChoice",Tag=offer.id,
                    IsEnabled=offer.available>0,VerticalContentAlignment=VerticalAlignment.Center,
                    Content=Text(offer.name+" · "+WalletYuan(offer.rateFen)+" / 百万 · 余 "+ProQuantity(offer.available))};
                row.Checked+=(a,b)=>{selected=offer;run.IsEnabled=!String.IsNullOrWhiteSpace(input.Text);};
                terms.Children.Add(row);
                if(state.models.Length==1&&row.IsEnabled)row.IsChecked=true;
            }
            const string scopeLabel="发送仅用于沟通。供应方 AI 仅接收本次文字，不附带历史或附件。所列为订单型号，上游实际型号未核。";
            var scopeNote=Text(scopeLabel,13);
            scopeNote.Name="SupplyScopeNote";
            scopeNote.ToolTip="当前不传聊天历史或附件，未接入工具调用、推理设置和流式回复。";
            System.Windows.Automation.AutomationProperties.SetHelpText(scopeNote,(string)scopeNote.ToolTip);
            terms.Children.Add(scopeNote);
            input.TextChanged+=(a,b)=>{
                if(selected!=null&&!input.IsReadOnly){
                    scopeNote.Text=scopeLabel;
                    run.IsEnabled=!String.IsNullOrWhiteSpace(input.Text);
                }
            };
            System.Threading.CancellationTokenSource waiting=null;
            input.Unloaded+=(a,b)=>{if(waiting!=null)waiting.Cancel();};
            run.Click+=async(a,b)=>{
                if(waiting!=null){
                    run.IsEnabled=false;
                    waiting.Cancel();
                    return;
                }
                if(!current()||selected==null||!chat.IsEnabled||input.IsReadOnly)return;
                string text=input.Text;
                if(String.IsNullOrWhiteSpace(text)){input.Focus();return;}
                var model=selected;
                var key=SupplyRequestKey(state,model.id,text);
                string request=RequestFor(key);
                // Replace the previous receipt before dispatch, including when the room is reopened in flight.
                var attempt=new SupplyReply{user_id=state.user_id,source=state.source,order=state.order,
                    orderVersion=state.orderVersion,revision=state.revision,model=model.id,request_id=request};
                supplyResults[room.source]=attempt;
                result.Text="";result.Visibility=Visibility.Collapsed;
                input.IsReadOnly=true;terms.IsEnabled=chat.IsEnabled=false;
                waiting=new System.Threading.CancellationTokenSource();
                var token=waiting.Token;
                run.Content="停止等待";
                scopeNote.Text=scopeLabel;
                status.Text="正在核对原单与授权…";
                try{
                    var reply=await Task.Run(()=>owner.AskSupplier(state,model,text,request,token));
                    token.ThrowIfCancellationRequested();
                    SupplyReply activeReply;
                    if(session!=owner||!supplyResults.TryGetValue(room.source,out activeReply)||
                       activeReply.request_id!=request||!activeReply.Matches(state)||activeReply.model!=model.id)return;
                    marketRequests.Remove(key);supplyResults[room.source]=reply;
                    if(!current())return;
                    input.Clear();show(reply);
                    status.Text="已收到回复，请更新协作记录核对剩余额度。"+
                        (state.pendingRequests>0?"\n另有 "+state.pendingRequests+" 笔执行待核对。":"");
                    run.IsEnabled=false;
                }catch(CenterSession.Expired){if(current()&&!token.IsCancellationRequested)ForgetAccount();}
                catch{
                    if(current()){
                        status.Text=(token.IsCancellationRequested?
                            "已停止等待，执行状态待核。供应方可能仍在执行，请更新协作记录，草稿已保留。":SupplyUnconfirmed+"草稿已保留。")+
                            Environment.NewLine+"订单型号 "+model.id+" · 请求号 "+request;
                        scopeNote.Text=status.Text;
                        run.IsEnabled=false;result.Visibility=Visibility.Collapsed;
                        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
                            if(!current()||waiting!=null||scopeNote.Text==scopeLabel)return;
                            var top=actions.TranslatePoint(new Point(0,0),scroll).Y;
                            if(top>=0&&top<scroll.ActualHeight-scroll.Padding.Bottom)actions.BringIntoView();
                        }));
                    }
                }finally{
                    waiting.Dispose();waiting=null;
                    if(current()){
                        run.Content="使用供应方 AI";
                        input.IsReadOnly=false;terms.IsEnabled=chat.IsEnabled=true;
                    }
                }
            };
        };
    }
}
