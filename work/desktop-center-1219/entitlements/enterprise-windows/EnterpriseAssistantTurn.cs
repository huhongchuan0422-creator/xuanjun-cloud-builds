using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

partial class Workspace {
#if UNIFIED
    static bool SameMeetingCustomerModel(CustomerModelSettings selected,CustomerModelSettings current){
        return selected!=null&&current!=null&&selected.Endpoint==current.Endpoint&&selected.Model==current.Model&&
            selected.Protocol==current.Protocol&&CustomerChatProfileKey(selected)==CustomerChatProfileKey(current);
    }

    CustomerModelSettings CurrentMediaCustomerModel(CenterSession owner,ChatThread thread){
        if(owner==null||owner!=session||thread==null||thread!=chatThread||!UnifiedChatAllowed(thread))return null;
        if(IsUnifiedEnterprise(thread)){
            if(account==null||!account.localContent||!HasUnifiedMember(account)||
               account.org!=thread.Unified.Org||unifiedChatIdentity!=account.org||
               account.grantRevision!=thread.Unified.Revision)return null;
        }else if(account!=null||unifiedChatIdentity!="")return null;
        var bound=thread.Unified.CustomerModel;
        if(bound==null)return null;
        try{
            var settings=IsUnifiedEnterprise(thread)?ReadBoundEnterpriseProfile(owner.Id,bound):
                ReadSelectedProfile(owner.Id,bound);
            if(settings==null||settings.Protocol!=bound.Protocol||settings.Endpoint!=bound.Endpoint||
               settings.Model!=bound.Model||CustomerChatProfileKey(settings)!=bound.Credential)return null;
            ValidateCustomerDestination(settings);
            return settings;
        }catch(Exception){return null;}
    }

    async Task<string> SendScopedMediaCustomerText(CustomerModelSettings settings,string text,bool stream,
            Func<bool> inScope,CancellationToken cancellation,Action onDispatch=null,string usageKind="看屏"){
        if(!inScope())throw new OperationCanceledException();
        var origin=chatThread;
        bool native=CustomerRawOnly(settings.Protocol);
        if(settings.Protocol==CustomerGenerateContent)stream=ValidateCustomerDestination(settings);
        var payload=await Task.Run(()=>native?CustomerNativeTextPayload(settings,text,null,stream):
            CustomerModelPayload(settings.Model,text,false,protocol:settings.Protocol,stream:stream),cancellation);
        try{
            if(!inScope())throw new OperationCanceledException();
            if(onDispatch!=null)onDispatch();
            var response=await SendTopicModel(origin,usageKind,settings,payload,cancellation);
            if(!inScope())throw new OperationCanceledException();
            string status;
            return native?CustomerNativeTextAnswer(response,settings,out status):
                response.IsEventStream?CustomerStreamText(response,settings.Model,settings.Protocol,out status):
                CustomerTextAnswer(response,settings.Model,settings.Protocol,out status);
        }finally{Array.Clear(payload,0,payload.Length);}
    }

    async Task<string> RequestPersonalScreenCustomerReply(CenterSession owner,ChatThread thread,
            CustomerModelSettings selected,string question,Func<bool> viewValid,CancellationToken cancellation){
        var bound=thread==null?null:thread.Unified.CustomerModel;
        Func<bool> inScope=()=>!cancellation.IsCancellationRequested&&owner!=null&&session==owner&&
            thread!=null&&chatThread==thread&&account==null&&unifiedChatIdentity==""&&!IsUnifiedEnterprise(thread)&&
            UnifiedChatAllowed(thread)&&bound!=null&&thread.Unified.CustomerModel==bound&&viewValid()&&
            SameMeetingCustomerModel(selected,CurrentMediaCustomerModel(owner,thread));
        if(!inScope())throw new OperationCanceledException();
        if(String.IsNullOrWhiteSpace(question))throw new InvalidOperationException("请输入问题。");
        return await SendScopedMediaCustomerText(selected,question,bound.UseStream,inScope,cancellation)??
            "未取得所选模型的完整文字回复，请核对本次用量。";
    }

    async Task<string> RequestCustomerMeetingAiReply(CenterSession owner, EnterpriseClient.Item room,
            ChatThread thread,CustomerChatSelection bound,CustomerModelSettings selected, string reviewed, long revision, int sessionRevision,
            int generation, CancellationToken cancellation, Action onDispatch){
        if(owner==null||thread==null||bound==null||selected==null||String.IsNullOrWhiteSpace(reviewed))
            throw new InvalidOperationException("缺少已确认的会议选文或客户连接。");
        Func<bool> inScope=()=>!cancellation.IsCancellationRequested&&session==owner&&mediaGeneration==generation&&
            (thread.Unified.Room??thread.SharedRoom)==room.chat&&thread.Unified.CustomerModel==bound&&
            CanAskMeetingAi(room,revision,sessionRevision)&&SameMeetingCustomerModel(selected,CurrentMediaCustomerModel(owner,thread));
        var answer=await SendScopedMediaCustomerText(selected,reviewed,bound.UseStream,inScope,cancellation,onDispatch,"对话");
        if(String.IsNullOrWhiteSpace(answer))throw new InvalidDataException();
        return answer;
    }
#else
    Task<string> RequestMeetingAiReply(string chat,string selectedText,CancellationToken cancellation,Action onDispatch){
        var call=meeting;
        if(call==null||call.chat!=chat||String.IsNullOrWhiteSpace(selectedText))
            throw new InvalidOperationException("会议已结束或没有选文。");
        long revision=listeningRevision;
        int session=enterprise.SessionRevision;
        return RequestIsolatedAssistantReply(selectedText,()=>CanAskMeetingAi(call,revision,session),cancellation,call,onDispatch);
    }
#endif

    // A fresh private conversation keeps room history, unrelated drafts and previous selections out of this turn.
    async Task<string> RequestIsolatedAssistantReply(string prompt,Func<bool> inScope,CancellationToken cancellation,EnterpriseClient.Item call=null,Action onDispatch=null){
        var owner=account;
        var revision=enterprise.SessionRevision;
        if(owner==null||!owner.localContent||String.IsNullOrWhiteSpace(prompt)||Encoding.UTF8.GetByteCount(prompt)>7000)
            throw new InvalidOperationException("请确认助手可用并缩短本次内容。");
        Func<bool> current=()=>!cancellation.IsCancellationRequested&&revision==enterprise.SessionRevision&&
            ReferenceEquals(owner,account)&&inScope();
        if(!current())throw new OperationCanceledException();
        string requestId=Guid.NewGuid().ToString("N");
        var room=call==null
            ?await enterprise.Send(new{action="chat_new",request_id=Guid.NewGuid().ToString("N")})
            :await enterprise.Send(new{action="call_ai_open",call.chat,call.call,request_id=requestId});
        if(!current())throw new OperationCanceledException();
        if(room==null||room.groupChat||room.external||String.IsNullOrWhiteSpace(room.chat))
            throw new InvalidDataException();
        // Do not share the selection until the server confirms a private AI-enabled room.
        var scope=await enterprise.Send(new{action="chat_open",chat=room.chat,after=0});
        if(!current())throw new OperationCanceledException();
        if(scope==null||scope.chat!=room.chat||scope.external||scope.groupChat||!scope.aiAvailable||
            scope.memberIds==null||scope.memberIds.Length!=1||scope.memberIds[0]!=owner.id)
            throw new UnauthorizedAccessException();
        var saved=await enterprise.Send(new{action="chat_share",chat=room.chat,request_id=requestId,content=prompt});
        if(!current())throw new OperationCanceledException();
        if(saved==null||saved.groupChat||saved.external||saved.seq<1||
            (!String.IsNullOrEmpty(saved.chat)&&saved.chat!=room.chat))throw new InvalidDataException();

        if(onDispatch!=null)onDispatch();
        var turn=call==null
            ?await enterprise.Send(new{action="chat_run",chat=room.chat,request_id=requestId,seq=saved.seq,service="chat"})
            :await enterprise.RunMeetingAi(room.chat,requestId,saved.seq);
        if(turn==null||turn.chat!=room.chat||String.IsNullOrEmpty(turn.reference))throw new InvalidDataException();
        bool completed=false;
        try{
            if(!current())throw new OperationCanceledException();
            if(!turn.streamAvailable)throw new InvalidOperationException("当前助手无法读取实时回复。");
            var reply=new StringBuilder();
            var terminal=await enterprise.ReadReply(room.chat,turn.reference,delta=>{
                if(!current())return false;
                reply.Append(delta);
                return true;
            },cancellation);
            if(!current())throw new OperationCanceledException();
            completed=terminal=="completed";
            var content=reply.ToString();
            if(!completed||String.IsNullOrWhiteSpace(content)||Encoding.UTF8.GetByteCount(content)>7000)
                throw new InvalidDataException();
            return content.Trim();
        }finally{
            if(!completed&&turn.cancelAvailable&&revision==enterprise.SessionRevision&&ReferenceEquals(owner,account))
                CancelAssistantReply(room.chat,turn.reference);
        }
    }

    async void CancelAssistantReply(string chat,string reference){
        try{await enterprise.Send(new{action="chat_cancel",chat,reference});}
        catch(Exception){ /* The local operation has already been invalidated. Never replay a turn. */ }
    }
}
