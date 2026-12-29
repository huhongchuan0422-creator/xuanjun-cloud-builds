// PCM adapter for one explicitly addressed turn. No microphone, persistent recording or network access.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Speech.Synthesis;

namespace MeetingAudio {
    public interface IOfflineSpeech {
        string Recognize(byte[] pcm, CancellationToken stop);
        byte[] Synthesize(string answer, CancellationToken stop);
    }

    // Select exact installed OS capabilities. A generic locale is not a dialect qualification.
    public sealed class InstalledVoice : IOfflineSpeech {
        readonly string recognizerId, voiceName;
        public InstalledVoice(string locale) {
            if (String.IsNullOrWhiteSpace(locale)) throw new ArgumentException("locale");
            var model = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(
                x=>String.Equals(x.Culture.Name,locale,StringComparison.OrdinalIgnoreCase));
            if (model==null) throw new NotSupportedException("NO_EXACT_RECOGNIZER");
            recognizerId=model.Id;
            using (var s=new SpeechSynthesizer()) {
                var v=s.GetInstalledVoices().FirstOrDefault(x=>x.Enabled &&
                    String.Equals(x.VoiceInfo.Culture.Name,locale,StringComparison.OrdinalIgnoreCase));
                if(v==null) throw new NotSupportedException("NO_EXACT_VOICE");
                voiceName=v.VoiceInfo.Name;
            }
        }
        static SpeechAudioFormatInfo Format() {
            return new SpeechAudioFormatInfo(8000,AudioBitsPerSample.Sixteen,AudioChannel.Mono);
        }
        public string Recognize(byte[] pcm,CancellationToken stop) {
            stop.ThrowIfCancellationRequested();
            using(var engine=new SpeechRecognitionEngine(recognizerId))
            using(var input=new MemoryStream(pcm,false)) {
                engine.LoadGrammar(new DictationGrammar());
                engine.SetInputToAudioStream(input,Format());
                var result=engine.Recognize(TimeSpan.FromSeconds(5));
                stop.ThrowIfCancellationRequested();
                return result==null ? null : result.Text;
            }
        }
        public byte[] Synthesize(string answer,CancellationToken stop) {
            if(String.IsNullOrWhiteSpace(answer) || answer.Length>500) throw new ArgumentException("answer");
            stop.ThrowIfCancellationRequested();
            using(var output=new MemoryStream())
            using(var voice=new SpeechSynthesizer()) {
                voice.SelectVoice(voiceName);
                voice.SetOutputToAudioStream(output,Format());
                try {
                    voice.Speak(answer);
                    stop.ThrowIfCancellationRequested();
                    return output.ToArray();
                } finally {
                    Array.Clear(output.GetBuffer(),0,(int)output.Length);
                }
            }
        }
    }

    public sealed class PeerTurn : IDisposable {
        readonly string room, sender;
        readonly long epoch;
        readonly Func<bool> stillAllowed;
        readonly CancellationTokenSource revoked=new CancellationTokenSource();
        readonly object gate=new object();
        const int Limit=16000*30;
        readonly MemoryStream input=new MemoryStream();
        long index;
        bool used;
        volatile bool closed;
        // stillAllowed must recheck the current room, named request, membership, both consents
        // for every participant, original grant, and a monotone session/consent generation.
        public PeerTurn(string roomId,string member,long generation,Func<bool> stillAllowed) {
            if(String.IsNullOrWhiteSpace(roomId)||String.IsNullOrWhiteSpace(member)||generation<1||stillAllowed==null)
                throw new ArgumentException("scope");
            room=roomId; sender=member; epoch=generation; this.stillAllowed=stillAllowed;
        }
        void Check() {
            revoked.Token.ThrowIfCancellationRequested();
            if(closed || !stillAllowed()) throw new OperationCanceledException("CONSENT_OR_SCOPE_CHANGED");
        }
        void Clear() {
            Array.Clear(input.GetBuffer(),0,(int)input.Length);
            input.SetLength(0);
        }
        // One monotone frame index after decoding and jitter reordering, never a raw RTP sequence.
        public bool Feed(string roomId,string source,long generation,long frame,byte[] pcm) {
            lock(gate) {
                if(closed||used||roomId!=room||source!=sender||generation!=epoch) return false;
                if(!stillAllowed() || frame!=index || pcm==null || pcm.Length<2 || pcm.Length>8192 ||
                   (pcm.Length&1)!=0 || input.Length+pcm.Length>Limit) {
                    closed=true; Clear(); return false;
                }
                input.Write(pcm,0,pcm.Length); index++;
                return true;
            }
        }
        // The host's ask callback must send the recognized words through its authorized
        // room service. The output callback must revalidate on the transport boundary.
        public async Task RunAsync(IOfflineSpeech speech, Func<string,CancellationToken,Task<string>> ask,
                                   Action<byte[],int,int,CancellationToken> send) {
            byte[] utterance=null,answer=null;
            lock(gate) {
                if(used||closed||input.Length==0) throw new InvalidOperationException("NO_FRESH_TURN");
                used=true; utterance=input.ToArray(); Clear();
            }
            try {
                Check();
                var token=revoked.Token;
                var words=await Task.Run(()=>speech.Recognize(utterance,token),token);
                Check();
                if(String.IsNullOrWhiteSpace(words)) throw new InvalidDataException("NOT_RECOGNIZED");
                var text=await ask(words,token);
                Check();
                if(String.IsNullOrWhiteSpace(text)) throw new InvalidDataException("NO_REPLY");
                answer=await Task.Run(()=>speech.Synthesize(text,token),token);
                Check();
                if(answer==null||answer.Length<2||answer.Length%2!=0||answer.Length>16000*120)
                    throw new InvalidDataException("BAD_AUDIO");
                for(int i=0;i<answer.Length;i+=320) {
                    lock(gate) {
                        Check();
                        send(answer,i,Math.Min(320,answer.Length-i),token);
                    }
                }
            } finally {
                Array.Clear(utterance,0,utterance.Length);
                if(answer!=null) Array.Clear(answer,0,answer.Length);
                Dispose();
            }
        }
        public void Dispose() {
            lock(gate) {
                if(closed) return;
                closed=true; Clear();
            }
            revoked.Cancel();
        }
    }
}
