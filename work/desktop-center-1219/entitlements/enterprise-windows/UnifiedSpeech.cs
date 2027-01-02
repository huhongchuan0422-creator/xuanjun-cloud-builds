using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

partial class Workspace {
    sealed class PaidSpeechConsent {
        internal ChatThread Thread;
        internal CustomerChatSelection Selection;
    }

    PaidSpeech StartPaidSpeech(Func<bool> current, Action<string> onText,
        Action<string> onError, PaidSpeechConsent consent=null) {
        var owner=session;
        var thread=chatThread;
        var model=CurrentMediaCustomerModel(owner,thread);
        if(model==null){
            MessageBox.Show(this,EnterpriseAccountText("请先在本对话选择可用的语音模型。未开启麦克风。"),EnterpriseAccountText("语音转文字"));
            return null;
        }
        if(model.Protocol!=CustomerChatCompletions&&model.Protocol!=CustomerResponses&&model.Protocol!=CustomerGenerateContent){
            MessageBox.Show(this,EnterpriseAccountText("当前连接未提供可用的音频输入。未切换模型，未录音。"),EnterpriseAccountText("语音转文字"));
            return null;
        }
        var selection=thread.Unified.CustomerModel;
        Func<bool> valid=()=>owner==session&&thread==chatThread&&thread.Unified.CustomerModel==selection&&
            current()&&UnifiedChatAllowed(thread);
        if(!valid())return null;
        if(consent==null||consent.Thread!=thread||consent.Selection!=selection){
            var billing=EnterpriseAccountText(IsFreeEndpoint(model.Endpoint)?"免费算力，不扣 Pro 额度。":"用量归入当前对话，按所选模型及账户计费。");
            if(MessageBox.Show(this,String.Format(EnterpriseAccountText("将麦克风语音分段发送给 {0}（{1}）转写。"),
                model.Model,CustomerModelEndpoint(model.Endpoint).Authority)+"\n"+billing,
                EnterpriseAccountText("语音转文字"),MessageBoxButton.OKCancel,MessageBoxImage.Question,
                MessageBoxResult.Cancel)!=MessageBoxResult.OK)return null;
        }
        if(!valid()||!SameMeetingCustomerModel(model,CurrentMediaCustomerModel(owner,thread)))return null;
        var run=new PaidSpeech(this,thread,model,valid,onText,onError);
        try{run.Start();}
        catch(Exception){run.Dispose();onError(EnterpriseAccountText("无法启动麦克风。"));return null;}
        if(consent!=null){consent.Thread=thread;consent.Selection=selection;}
        return run;
    }

    sealed class PaidSpeech:IDisposable {
        readonly Workspace host;
        readonly ChatThread thread;
        readonly CustomerModelSettings model;
        readonly Func<bool> valid;
        readonly Action<string> text,error;
        readonly CancellationTokenSource cancellation=new CancellationTokenSource();
        readonly Queue<byte[]> pending=new Queue<byte[]>();
        readonly PaidMicrophone mic;
        readonly DispatcherTimer watch;
        bool closed,busy,finishing,drained;
        Action completed;
        internal PaidSpeech(Workspace host,ChatThread thread,CustomerModelSettings model,
            Func<bool> valid,Action<string> text,Action<string> error){
            this.host=host;this.thread=thread;this.model=model;this.valid=valid;
            this.text=text;this.error=error;
            mic=new PaidMicrophone(wave=>host.Dispatcher.BeginInvoke(new Action(()=>{
                if(closed){Array.Clear(wave,0,wave.Length);return;}
                pending.Enqueue(wave);Pump();
            })),()=>host.Dispatcher.BeginInvoke(new Action(()=>Fail(host.EnterpriseAccountText("麦克风不可用，已停止听写。")))));
            watch=new DispatcherTimer(DispatcherPriority.Normal,host.Dispatcher);
            watch.Interval=TimeSpan.FromMilliseconds(200);
            watch.Tick+=(s,e)=>{if(!valid())Dispose();};
        }
        internal void Start(){mic.Start();watch.Start();}
        internal void Finish(Action done=null){
            if(closed||finishing)return;
            finishing=true;completed=done;
            mic.Finish();
            // Finish joins the producer. Its final audio callbacks precede this marker.
            host.Dispatcher.BeginInvoke(new Action(()=>{drained=true;Pump();}));
        }
        void Fail(string message){
            if(closed)return;
            bool notify=valid();Dispose();
            if(notify)error(message);
        }
        bool Bound(){
            return !closed&&valid()&&SameMeetingCustomerModel(model,
                host.CurrentMediaCustomerModel(host.session,thread));
        }
        async void Pump(){
            if(busy||closed)return;
            busy=true;
            try{
                while(!closed&&pending.Count>0){
                    if(!Bound()){Dispose();return;}
                    var wave=pending.Dequeue();
                    byte[] payload=null;
                    try{
                        payload=await Task.Run(()=>SpeechPayload(model,wave),cancellation.Token);
                        if(!Bound()){Dispose();return;}
                        var settle=host.BeginSpeechUsage(thread,model);
                        CustomerModelResponse reply=null;
                        try{reply=await SendCustomerModel(model,payload,cancellation.Token);}
                        finally{settle(reply);}
                        if(!Bound()){Dispose();return;}
                        string detail;
                        var answer=CustomerRawOnly(model.Protocol)?
                            CustomerNativeTextAnswer(reply,model,out detail,false):
                            reply.IsEventStream?CustomerStreamText(reply,model.Model,model.Protocol,out detail,false):
                            CustomerTextAnswer(reply,model.Model,model.Protocol,out detail,false);
                        if(answer==null){Fail(host.EnterpriseAccountText("当前模型未返回完整转写。请核对本次用量。"));return;}
                        if(!String.IsNullOrWhiteSpace(answer))text(answer);
                    }finally{
                        Array.Clear(wave,0,wave.Length);
                        if(payload!=null)Array.Clear(payload,0,payload.Length);
                    }
                }
                if(!closed&&drained){
                    var done=completed;bool notify=valid();Dispose();
                    if(notify&&done!=null)done();
                }
            }catch(NotSupportedException){Fail(host.EnterpriseAccountText("当前模型连接不支持音频输入。"));}
            catch(Exception){Fail(host.EnterpriseAccountText("语音转写中断。请核对本次用量，未自动重发。"));}
            finally{busy=false;}
        }
        public void Dispose(){
            if(closed)return;
            closed=true;watch.Stop();cancellation.Cancel();mic.Dispose();
            while(pending.Count>0){var wave=pending.Dequeue();Array.Clear(wave,0,wave.Length);}
            cancellation.Dispose();
        }
    }
}
