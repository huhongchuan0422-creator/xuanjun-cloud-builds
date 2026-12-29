// Isolated protocol adapter for a single dedicated local thread. No credentials,
// server launch, microphone, provider selection, speech fallback or commercial login.
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace MeetingAudio {
 public sealed class PeerTurn : IDisposable {
    readonly object gate=new object();
    readonly string room,speaker,thread;
    readonly long epoch;
    readonly Func<bool> valid;
    readonly Action<string> push;
    readonly Action<byte[]> play;
    readonly Action flush;
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=200000,RecursionLimit=12};
    readonly HashSet<int> waiting=new HashSet<int>();
    const string Root="thread/realtime/";
    int state,nextId,tailCount,sum,outputSamples;
    long expected;
    bool ack,started;

    // Caller owns a capability-checked, exclusive thread on an authorized local
    // connection. No transport or identity is discovered from room messages.
    // Callbacks are synchronous. They must not retain PCM and must clear queued
    // playback on flush. valid must recheck the same room, member, named turn,
    // generation, consent for every member, and current account authorization.
    public PeerTurn(string roomId,string source,long generation,string isolatedThread,
                    Func<bool> stillAllowed,Action<string> request,Action<byte[]> writePcm,Action clear){
        if(String.IsNullOrWhiteSpace(roomId)||String.IsNullOrWhiteSpace(source)||
           String.IsNullOrWhiteSpace(isolatedThread)||generation<1||stillAllowed==null||
           request==null||writePcm==null||clear==null)throw new ArgumentException("scope");
        room=roomId; speaker=source; epoch=generation; thread=isolatedThread;
        valid=stillAllowed; push=request; play=writePcm; flush=clear;
    }
    bool Allowed(){
        if(state==3)return false;
        try { if(valid())return true; }catch { }
        Stop(true);return false;
    }
    void Stop(bool tell){
        if(state==3)return;
        int before=state;
        state=3;sum=0;tailCount=0; waiting.Clear();
        try{flush();}
        finally{
            if(tell&&before>0)push(json.Serialize(new{id=++nextId,method=Root+"stop",@params=new{threadId=thread}}));
        }
    }
    public void Dispose(){lock(gate){Stop(true);}}
    // Always call on revocation, authorization change, timeout, or exit.
    public void Cancel(){Dispose();}
    bool Request(string name,object args){
        if(waiting.Count>=32){Stop(true);return false;}
        int id=++nextId;waiting.Add(id);
        try{push(json.Serialize(new{id=id,method=Root+name,@params=args}));return state!=3;}
        catch{Stop(true);throw;}
    }
    public bool Start(bool supportedAndAuthorized){
        lock(gate){
            if(state!=0)return false;
            if(!supportedAndAuthorized||!Allowed()){Stop(false);return false;}
            state=1;
            return Request("start",new{threadId=thread,outputModality="audio",
                includeStartupContext=false,transport=new{type="websocket"}});
        }
    }
    static void Write(byte[] dest,int offset,int v){dest[offset]=(byte)v;dest[offset+1]=(byte)(v>>8);}
    static int Read(byte[] b,int i){return (short)(b[i]|b[i+1]<<8);}
    // Decoded mono 8 kHz signed little-endian PCM, one 20 ms frame at a time.
    public bool Feed(string roomId,string source,long generation,long index,byte[] pcm){
        lock(gate){
            if(state!=2||!Allowed()||roomId!=room||source!=speaker||generation!=epoch)return false;
            if(index!=expected||expected>=1500||pcm==null||pcm.Length!=320){Stop(true);return false;}
            byte[] samples=new byte[960];
            try{
                for(int i=0;i<320;i+=2){
                    int a=Read(pcm,i),b=i==318?a:Read(pcm,i+2);
                    Write(samples,i*3,a); Write(samples,i*3+2,(2*a+b)/3); Write(samples,i*3+4,(a+2*b)/3);
                }
                if(!Allowed())return false;
                expected++;
                return Request("appendAudio",new{threadId=thread,audio=new{
                    data=Convert.ToBase64String(samples),sampleRate=24000,numChannels=1,samplesPerChannel=480}});
            }finally{Array.Clear(samples,0,samples.Length);}
        }
    }
    static string Str(Map obj,string key){
        object v;return obj!=null&&obj.TryGetValue(key,out v)?v as string:null;
    }
    static int Int(Map obj,string key){
        object v;return obj!=null&&obj.TryGetValue(key,out v)&&v is int?(int)v:-1;
    }
    bool Delta(Map a){
        string data=Str(a,"data");
        if(String.IsNullOrEmpty(data)||data.Length>128000||Int(a,"sampleRate")!=24000||
           Int(a,"numChannels")!=1)throw new InvalidDataException();
        byte[] raw=Convert.FromBase64String(data);
        try{
            if(raw.Length==0||raw.Length%2!=0||outputSamples+raw.Length/2>24000*120||
               (a.ContainsKey("samplesPerChannel")&&a["samplesPerChannel"]!=null&&
                Int(a,"samplesPerChannel")!=raw.Length/2))throw new InvalidDataException();
            outputSamples+=raw.Length/2;
            byte[] frame=new byte[320];int n=0;
            try{
                for(int i=0;i<raw.Length;i+=2){
                    sum+=Read(raw,i);
                    if(++tailCount!=3)continue;
                    Write(frame,n,sum/3);n+=2;tailCount=0;sum=0;
                    if(n==frame.Length){
                        if(!Allowed())return false;
                        play(frame);n=0;
                    }
                }
                if(n>0){
                    byte[] chunk=new byte[n];
                    try{
                        Buffer.BlockCopy(frame,0,chunk,0,n);
                        if(!Allowed())return false;
                        play(chunk);
                    }finally{Array.Clear(chunk,0,n);}
                }
            }finally{Array.Clear(frame,0,frame.Length);}
            return state!=3;
        }finally{Array.Clear(raw,0,raw.Length);}
    }
    // Pass only this connection's ordered JSON-RPC response/notification lines.
    public bool OnLine(string roomId,long generation,string line){
        lock(gate){
            if(state==0||!Allowed()||roomId!=room||generation!=epoch)return false;
            try{
                if(line==null||line.Length>200000)throw new InvalidDataException();
                Map m=json.Deserialize<Map>(line);
                if(m.ContainsKey("id")){
                    int id=Int(m,"id");
                    if(m.ContainsKey("method")||!waiting.Remove(id))return false;
                    if(m.ContainsKey("error")||!m.ContainsKey("result"))throw new InvalidDataException();
                    if(id==1)ack=true;
                    if(ack&&started)state=2;
                    return true;
                }
                object value;
                var p=m.TryGetValue("params",out value)?value as Map:null;
                if(Str(p,"threadId")!=thread)return false;
                switch(Str(m,"method")){
                case Root+"started":
                    if(started||state!=1)throw new InvalidDataException();
                    started=true;if(ack)state=2;return true;
                case Root+"outputAudio/delta":
                    if(state!=2||expected==0)return false;
                    return Delta(p["audio"] as Map);
                case Root+"closed": Stop(false);return true;
                case Root+"error": Stop(true);return false;
                default:return false;
                }
            }catch{Stop(true);return false;}
        }
    }
 }
}
