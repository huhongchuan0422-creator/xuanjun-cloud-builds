using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

partial class Workspace {
    Task<string> RequestMeetingAiReply(string chat,string selectedText,CancellationToken cancellation){
        var call=meeting;
        if(call==null||call.chat!=chat||String.IsNullOrWhiteSpace(selectedText))
            throw new InvalidOperationException("会议已结束或没有选文。");
        long revision=listeningRevision;
        int session=enterprise.SessionRevision;
        return RequestIsolatedAssistantReply(selectedText,()=>CanAskMeetingAi(call,revision,session),cancellation);
    }

    // A fresh private conversation keeps room history, unrelated drafts and previous selections out of this turn.
    async Task<string> RequestIsolatedAssistantReply(string prompt,Func<bool> inScope,CancellationToken cancellation){
        var owner=account;
        var revision=enterprise.SessionRevision;
        if(owner==null||!owner.localContent||String.IsNullOrWhiteSpace(prompt)||Encoding.UTF8.GetByteCount(prompt)>7000)
            throw new InvalidOperationException("请确认助手可用并缩短本次内容。");
        Func<bool> current=()=>!cancellation.IsCancellationRequested&&revision==enterprise.SessionRevision&&
            ReferenceEquals(owner,account)&&inScope();
        if(!current())throw new OperationCanceledException();
        var room=await enterprise.Send(new{action="chat_new",request_id=Guid.NewGuid().ToString("N")});
        if(!current())throw new OperationCanceledException();
        if(room==null||room.groupChat||room.external||String.IsNullOrWhiteSpace(room.chat))
            throw new InvalidDataException();
        // Do not share the selection until the server confirms a private AI-enabled room.
        var scope=await enterprise.Send(new{action="chat_open",chat=room.chat,after=0});
        if(!current())throw new OperationCanceledException();
        if(scope==null||scope.chat!=room.chat||scope.external||scope.groupChat||!scope.aiAvailable||
            scope.memberIds==null||scope.memberIds.Length!=1||scope.memberIds[0]!=owner.id)
            throw new UnauthorizedAccessException();
        string requestId=Guid.NewGuid().ToString("N");
        var saved=await enterprise.Send(new{action="chat_share",chat=room.chat,request_id=requestId,content=prompt});
        if(!current())throw new OperationCanceledException();
        if(saved==null||saved.groupChat||saved.external||saved.seq<1||
            (!String.IsNullOrEmpty(saved.chat)&&saved.chat!=room.chat))throw new InvalidDataException();

        var turn=await enterprise.Send(new{action="chat_run",chat=room.chat,request_id=requestId,seq=saved.seq,service="chat"});
        if(turn==null||turn.chat!=room.chat||String.IsNullOrEmpty(turn.reference))throw new InvalidDataException();
        bool completed=false;
        try{
            if(!current())throw new OperationCanceledException();
            if(!turn.streamAvailable)throw new InvalidOperationException("当前助手无法读取实时回复。");
            var reply=new StringBuilder();
            var terminal=await enterprise.ReadReply(room.chat,turn.reference,delta=>{
                if(!current()||reply.Length+delta.Length>4096)return false;
                reply.Append(delta);
                return true;
            },cancellation);
            if(!current())throw new OperationCanceledException();
            completed=terminal=="completed";
            if(!completed||String.IsNullOrWhiteSpace(reply.ToString()))throw new InvalidDataException();
            return reply.ToString().Trim();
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
