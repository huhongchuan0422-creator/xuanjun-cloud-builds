using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Web.Script.Serialization;
using MeetingAudio;
using Map=System.Collections.Generic.Dictionary<string,object>;
class Probe {
    const string Room="r", Thread="ephemeral-1", Peer="p";
    static JavaScriptSerializer json=new JavaScriptSerializer();
    static int hits;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine("CHECK "+name);hits++;
    }
    static string Msg(string name,object args){
        return json.Serialize(new{method="thread/realtime/"+name,@params=args});
    }
    static string Return(int id){return json.Serialize(new{id=id,result=new{}});}
    static string Begin(){return Msg("started",new{threadId=Thread,realtimeSessionId="s",version="v2"});}
    static string Delta(byte[] audio,string tid=Thread,int sr=24000,int channels=1,int? count=null){
        return Msg("outputAudio/delta",new{threadId=tid,audio=new{
            data=Convert.ToBase64String(audio),sampleRate=sr,numChannels=channels,
            samplesPerChannel=count??audio.Length/2}});
    }
    class Pair:IDisposable {
        public bool allow=true;
        public List<string> Sent=new List<string>();
        public List<byte> Audio=new List<byte>();
        public PeerTurn t;
        public int flush;
        public Action deliver;
        public Pair(){
            t=new PeerTurn(Room,Peer,8,Thread,()=>allow,Sent.Add,b=>{Audio.AddRange(b);if(deliver!=null)deliver();},()=>{flush++;Audio.Clear();});
        }
        public bool Line(string msg){return t.OnLine(Room,8,msg);}
        public bool Feed(){return t.Feed(Room,Peer,8,0,new byte[320]);}
        public void Ready(){if(!t.Start(true)||!Line(Return(1))||!Line(Begin()))throw new Exception("START");}
        public void Dispose(){t.Dispose();}
    }
    static void Main(){
        Console.WriteLine("ISOLATED wire fixtures only, no credentials, microphone, model or real room");
        using(var a=new Pair())Check(!a.t.Start(false)&&a.Sent.Count==0,"no_capability");
        using(var a=new Pair()){a.allow=false;Check(!a.t.Start(true)&&a.Sent.Count==0,"no_consent");}
        using(var a=new Pair()){
            a.t.Start(true);
            Check(a.Sent[0].Contains("thread/realtime/start")&&!a.Sent[0].Contains("model")&&
                  a.Sent[0].Contains("includeStartupContext")&&a.Sent[0].Contains("outputModality"),"audio_only");
            Check(!a.Feed()&&a.Line(Begin())&&!a.Feed(),"wait_for_ack");
            Check(!a.Line(Return(99))&&a.Line(Return(1))&&!a.Line(Return(1)),"matched_ack");
            Check(!a.Line(Delta(new byte[960]))&&a.Audio.Count==0,"no_unprompted_audio");
            Check(!a.t.Feed("x",Peer,8,0,new byte[320])&&!a.t.Feed(Room,"q",8,0,new byte[320])
                  &&!a.t.Feed(Room,Peer,7,0,new byte[320]),"input_binding");
            Check(a.Feed()&&!a.Feed()&&a.flush==1,"duplicate_stops");
        }
        using(var a=new Pair())
        using(var rx=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
        using(var tx=new UdpClient(new IPEndPoint(IPAddress.Loopback,0))){
            a.Ready();
            rx.Client.ReceiveTimeout=3000;tx.Client.ReceiveTimeout=3000;
            var src=new IPEndPoint(IPAddress.Loopback,0);
            byte[] input=Enumerable.Repeat((byte)11,320).ToArray();
            tx.Send(input,input.Length,(IPEndPoint)rx.Client.LocalEndPoint);
            var data=rx.Receive(ref src);
            Check(a.t.Feed(Room,Peer,8,0,data)&&src.Equals(tx.Client.LocalEndPoint),"isolated_second_peer");
            var request=json.Deserialize<Map>(a.Sent[1]);var p=(Map)request["params"];var audio=(Map)p["audio"];
            var bytes=Convert.FromBase64String((string)audio["data"]);
            Check((string)request["method"]=="thread/realtime/appendAudio"&&(int)audio["sampleRate"]==24000&&
                  (int)audio["numChannels"]==1&&(int)audio["samplesPerChannel"]==480&&bytes.Length==960&&
                  (string)p["threadId"]==Thread&&a.Line(Return(2)),"append_audio");
            Check(!a.t.OnLine("x",8,Delta(bytes))&&!a.t.OnLine(Room,7,Delta(bytes))&&
                  !a.Line(Delta(bytes,"x"))&&a.Audio.Count==0,"output_binding");
            Check(a.Line(Delta(bytes.Take(2).ToArray()))&&a.Audio.Count==0&&a.Line(Delta(bytes.Skip(2).ToArray()))&&
                  a.Audio.SequenceEqual(input),"delta_carry_synthetic_echo");
            rx.Send(a.Audio.ToArray(),a.Audio.Count,src);
            var relay=new IPEndPoint(IPAddress.Loopback,0);
            Check(tx.Receive(ref relay).SequenceEqual(input)&&relay.Equals(rx.Client.LocalEndPoint),"peer_received_synthetic_pcm");
            a.allow=false;
            Check(!a.Line(Delta(bytes))&&a.Audio.Count==0&&a.Sent.Last().Contains("thread/realtime/stop"),"revoke_flush");
            a.allow=true; a.t.Cancel();
            Check(!a.Line(Delta(bytes))&&a.Sent.Count==3&&a.flush==1,"late_does_not_revive");
        }
        using(var a=new Pair()){
            a.Ready();a.Feed();int frames=0;a.deliver=()=>{frames++;a.allow=false;};
            Check(!a.Line(Delta(new byte[1920]))&&frames==1&&a.flush==1,"revoke_between_frames");
        }
        using(var a=new Pair()){
            a.Ready();a.Feed();a.Line(Msg("closed",new{threadId=Thread}));
            Check(!a.Line(Delta(new byte[960]))&&a.flush==1&&a.Sent.Count==2,"remote_closed");
        }
        using(var a=new Pair()){
            a.Ready();
            Check(!a.Line(Msg("error",new{threadId=Thread,message="fixture"}))&&!a.Feed()&&a.flush==1,"remote_error");
        }
        using(var a=new Pair()){
            a.t.Start(true);
            Check(!a.Line(json.Serialize(new{id=1,error=new{code=-32601}}))&&!a.Feed()&&a.flush==1,"unsupported_no_fallback");
        }
        using(var a=new Pair()){
            a.Ready();
            bool ok=true;for(int i=0;i<32;i++)ok&=a.t.Feed(Room,Peer,8,i,new byte[320]);
            Check(ok&&!a.t.Feed(Room,Peer,8,32,new byte[320])&&a.flush==1,"bounded_unacked");
        }
        foreach(var s in new[]{Delta(new byte[3]),Delta(new byte[960],Thread,8000),
            Delta(new byte[960],Thread,24000,2),Delta(new byte[960],Thread,24000,1,999),"{",new string(' ',200001)}){
            using(var a=new Pair()){a.Ready();a.Feed();Check(!a.Line(s)&&a.Audio.Count==0&&a.flush==1,"invalid_audio_or_wire");}
        }
        Console.WriteLine("TOTAL "+hits);
        Console.WriteLine("UNVERIFIED authorization real_room actual_reply remote_audibility");
    }
}
