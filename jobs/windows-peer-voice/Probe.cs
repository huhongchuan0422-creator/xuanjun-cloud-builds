using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using MeetingAudio;

class Probe {
    class Synthetic : IOfflineSpeech {
        public string Recognize(byte[] b,CancellationToken token) {
            if(b.Length!=320 || b[1]!=16) throw new Exception("INPUT_MISMATCH");
            return b.Length.ToString();
        }
        public byte[] Synthesize(string s,CancellationToken token) {
            if(s!="640") throw new Exception("CALLBACK");
            var bytes=new byte[640];
            bytes[2]=11;
            return bytes;
        }
    }
    static void Require(bool ok,string name) {
        if(!ok) throw new Exception(name);
        Console.WriteLine("CHECK "+name);
    }
    static void Main() {
        bool grant=true;
        byte[] pcm=new byte[320];pcm[1]=16;
        Func<PeerTurn> make=()=>new PeerTurn("a","p",8,()=>grant);
        Console.WriteLine("TEST synthetic input, callback and two loopback peers; no product AI");
        using(var rx=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
        using(var tx=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
        using(var t=make()){
            rx.Client.ReceiveTimeout=3000;tx.Client.ReceiveTimeout=3000;
            var remote=new IPEndPoint(IPAddress.Loopback,0);
            tx.Send(pcm,pcm.Length,(IPEndPoint)rx.Client.LocalEndPoint);
            byte[] data=rx.Receive(ref remote);
            Require(remote.Equals(tx.Client.LocalEndPoint),"SOURCE");
            Require(!t.Feed("other","p",8,0,data),"CROSS_ROOM");
            Require(!t.Feed("a","q",8,0,data),"CROSS_SPEAKER");
            Require(!t.Feed("a","p",7,0,data),"OLD_EPOCH");
            Require(t.Feed("a","p",8,0,data),"FRAME");
            int asks=0;
            t.RunAsync(new Synthetic(),(w,k)=>{asks++;return Task.FromResult((2*int.Parse(w)).ToString());},
                (b,i,n,k)=>rx.Send(b.Skip(i).Take(n).ToArray(),n,remote)).GetAwaiter().GetResult();
            var peer=new IPEndPoint(IPAddress.Loopback,0);
            var first=tx.Receive(ref peer);
            var last=tx.Receive(ref peer);
            Require(peer.Equals(rx.Client.LocalEndPoint)&&first.Length==320&&first[2]==11&&last.Length==320&&asks==1,"TWO_PEER_PCM_LOOP");
            Require(!t.Feed("a","p",8,1,data),"CLOSED");
        }
        using(var t=make()){
            grant=false;
            Require(!t.Feed("a","p",8,0,pcm),"NO_CONSENT");
            grant=true;
            Require(!t.Feed("a","p",8,0,pcm),"NO_REVIVAL");
        }
        using(var t=make())Require(!t.Feed("a","p",8,0,new byte[3]),"ODD");
        using(var t=make())Require(!t.Feed("a","p",8,0,new byte[8194]),"LARGE");
        using(var t=make())Require(!t.Feed("a","p",8,1,pcm),"GAP");
        using(var t=make())Require(t.Feed("a","p",8,0,pcm)&&!t.Feed("a","p",8,0,pcm),"REPLAY");
        using(var t=make()){
            for(int i=0;i<1500;i++)if(!t.Feed("a","p",8,i,pcm))throw new Exception("LIMIT");
            Require(!t.Feed("a","p",8,1500,pcm),"THIRTY_SECONDS");
        }
        foreach(var stop in new[]{0,1,2}){
            int frames=0;
            bool cancelled=false;
            using(var t=make()){
                t.Feed("a","p",8,0,pcm);
                try {
                    t.RunAsync(new Synthetic(),(w,k)=>{if(stop==0)grant=false;if(stop==1)t.Dispose();return Task.FromResult("640");},
                        (b,i,n,k)=>{frames++;if(stop==2)t.Dispose();}).GetAwaiter().GetResult();
                }catch(OperationCanceledException){cancelled=true;}
                grant=true;
                Require(cancelled&&frames==(stop==2?1:0),"REVOKE_"+stop);
            }
        }
        try {
            var recog=SpeechRecognitionEngine.InstalledRecognizers().Select(r=>r.Culture.Name).Distinct().ToArray();
            Console.WriteLine("SYSTEM recognizers "+String.Join(",",recog));
            using(var tts=new SpeechSynthesizer()){
                var voices=tts.GetInstalledVoices().Where(v=>v.Enabled).Select(v=>v.VoiceInfo.Culture.Name).Distinct().ToArray();
                Console.WriteLine("SYSTEM voices "+String.Join(",",voices));
                foreach(var name in voices.Intersect(recog)){
                    var v=new MeetingAudio.InstalledVoice(name);
                    byte[] signal=v.Synthesize(name.StartsWith("zh")?"音频格式核验":"Audio format verification",CancellationToken.None);
                    try{
                        Console.WriteLine("SYSTEM synthesized "+name+" "+signal.Length);
                        string words=v.Recognize(signal,CancellationToken.None);
                        Console.WriteLine("SYSTEM dictation_nonempty "+name+" "+!String.IsNullOrWhiteSpace(words));
                    }finally{Array.Clear(signal,0,signal.Length);}
                }
            }
        } catch(Exception e){Console.WriteLine("SYSTEM unavailable "+e.GetType().Name);}
        Console.WriteLine("UNVERIFIED actual-room dialect live-model remote-audibility");
    }
}
