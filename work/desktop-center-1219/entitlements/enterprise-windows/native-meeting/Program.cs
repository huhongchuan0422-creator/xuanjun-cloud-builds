using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using SIPSorcery.Media;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;
using SIPSorceryMedia.Windows;

var peers = new ConcurrentDictionary<string, MeetingPeer>();
var encoder = new AudioEncoder();
var aiEncoder = new AudioEncoder();
var format = new AudioFormat(SDPWellKnownMediaFormatsEnum.PCMU);
var microphone = new WindowsAudioEndPoint(new AudioEncoder());
microphone.RestrictFormats(value => value.Codec == AudioCodecsEnum.PCMU);
microphone.SetAudioSourceFormat(format);
var mediaStarted = false;
var iceServers = new List<RTCIceServer>();
var muted = true;
var listen = false;
var aiPermitted = false;
var aiSpeaking = false;
string? aiSpeech = null;
var aiWaitingFor = new HashSet<string>(StringComparer.Ordinal);
WindowsAudioEndPoint? aiPlayback = null;
const int maxAiBytes=45*16000;
var aiBuffer = new MemoryStream();
string? aiBufferId = null;
bool aiAudienceReady = false;
CancellationTokenSource? aiPlaybackStop = null;
Task? aiPlaybackTask = null;
long aiLeaseUntil = 0;
string self = "";
var outputLock = new object();
var audioSendLock = new object();

void Write(object value)
{
    lock (outputLock) Console.WriteLine(JsonSerializer.Serialize(value));
}

void Frame(string source, byte[] encoded)
{
    if (!Volatile.Read(ref listen) || Volatile.Read(ref aiSpeaking) || peers.Values.Any(peer=>peer.IsAiAudio)) return;
    try
    {
        var samples = encoder.DecodeAudio(encoded, format);
        var bytes = new byte[samples.Length * sizeof(short)];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        Write(new { kind = "pcm", source, pcm = Convert.ToBase64String(bytes) });
    }
    catch (Exception)
    {
        Volatile.Write(ref listen, false);
        Write(new { kind = "error", code = "PCM" });
    }
}

microphone.OnAudioSourceEncodedSample += (duration, sample) =>
{
    lock (audioSendLock)
    {
        if (Volatile.Read(ref muted) || Volatile.Read(ref aiSpeaking)) return;
        SendRoomAudio(duration, sample);
    }
    Frame(self, sample);
};
microphone.OnAudioSourceError += _ => Write(new { kind = "error", code = "MICROPHONE" });

void SendRoomAudio(uint duration, byte[] sample)
{
    foreach (var peer in peers.Values)
        if (peer.Connection.connectionState == RTCPeerConnectionState.connected)
            peer.Connection.SendAudio(duration, sample);
}

async Task StopAiAudio()
{
    Volatile.Write(ref aiSpeaking, false);
    Interlocked.Exchange(ref aiLeaseUntil,0);
    var speech = aiSpeech;
    aiSpeech = null;
    aiAudienceReady=false;
    aiWaitingFor.Clear();
    aiBufferId=null;
    aiBuffer.SetLength(0);
    var running=aiPlaybackTask;
    var cancellation=aiPlaybackStop;
    aiPlaybackTask=null;
    aiPlaybackStop=null;
    if(cancellation!=null)cancellation.Cancel();
    if(running!=null)await running;
    cancellation?.Dispose();
    if (speech != null)
        foreach (var peer in peers.Values) SendAiSignal(peer.Id, "end", speech);
    var playback = aiPlayback;
    aiPlayback = null;
    if (playback != null) await playback.CloseAudioSink();
}

bool RenewAiLease(JsonElement command)
{
    if(command.GetProperty("speech").GetString()!=aiSpeech)return false;
    long left=command.GetProperty("until").GetInt64()-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    if(left<=0||left>2000)return false;
    Interlocked.Exchange(ref aiLeaseUntil,Environment.TickCount64+left);
    return true;
}

void PlayAiClip(string speech,byte[] pcm,WindowsAudioEndPoint playback,CancellationToken token)
{
    var samples=new short[160];
    var localEndpoint=new IPEndPoint(IPAddress.Loopback,0);
    var period=Stopwatch.Frequency/50;
    long next=Stopwatch.GetTimestamp();
    uint timestamp=0;
    ushort sequence=0;
    bool finished=false;
    try
    {
        using var priority=new MeetingAudioThread();
        using var clock=new MeetingPlaybackClock(token);
        for(int offset=0;offset<pcm.Length;offset+=320)
        {
            if(!clock.WaitUntil(next))return;
            lock(audioSendLock)
            {
                if(token.IsCancellationRequested||!Volatile.Read(ref listen)||!Volatile.Read(ref aiPermitted)||Volatile.Read(ref muted))return;
                if(Environment.TickCount64>=Interlocked.Read(ref aiLeaseUntil))
                { Write(new { kind="ai_error", speech, code="AI_LEASE_EXPIRED" });return; }
                if(peers.Values.Any(peer=>peer.Connection.connectionState!=RTCPeerConnectionState.connected))
                { Write(new { kind="ai_error", speech, code="AI_PEER_UNAVAILABLE" });return; }
                Array.Clear(samples,0,samples.Length);
                Buffer.BlockCopy(pcm,offset,samples,0,Math.Min(320,pcm.Length-offset));
                var voice=aiEncoder.EncodeAudio(samples,format);
                SendRoomAudio(160,voice);
                playback.GotAudioRtp(localEndpoint,1,sequence,timestamp,0,sequence==0,voice);
                next=Stopwatch.GetTimestamp()+period;
            }
            if(sequence==0)Write(new { kind="ai_playing", speech, mmcss=priority.IsHighPriority });
            sequence++;
            timestamp+=160;
        }
        if(!token.IsCancellationRequested){finished=true;Write(new { kind="ai_finished", speech });}
    }
    catch(Exception){if(!token.IsCancellationRequested)Write(new { kind="ai_error", speech, code="AI_LOCAL_SINK" });}
    finally{if(!finished)Volatile.Write(ref aiSpeaking,false);}
}

void SendAiSignal(string target, string operation, string speech)
{
    Write(new { kind = "signal", target, signal = new { meetingAi = operation, speech } });
}

static bool ValidSpeech(string? speech) => Guid.TryParseExact(speech, "N", out _);

async Task ReceiveAiSignal(MeetingPeer peer, JsonElement signal)
{
    if (!signal.TryGetProperty("speech", out var value) || value.ValueKind != JsonValueKind.String) return;
    var speech = value.GetString();
    if (!ValidSpeech(speech)) return;
    switch (signal.GetProperty("meetingAi").GetString())
    {
        case "begin":
            if (!Volatile.Read(ref listen) || !Volatile.Read(ref aiPermitted) || peer.Connection.connectionState != RTCPeerConnectionState.connected)
            {
                SendAiSignal(peer.Id, "reject", speech!);
                return;
            }
            if ((aiSpeech!=null && (Volatile.Read(ref aiSpeaking)||StringComparer.Ordinal.Compare(self,peer.Id)<0)) ||
                peers.Values.Any(item=>item.Id!=peer.Id&&item.IsAiAudio))
            {
                SendAiSignal(peer.Id, "reject", speech!);
                return;
            }
            if (aiSpeech!=null)
            {
                var abandoned=aiSpeech;
                await StopAiAudio();
                Write(new { kind = "ai_error", speech = abandoned, code = "AI_BUSY" });
            }
            peer.BeginAi(speech!);
            SendAiSignal(peer.Id, "ack", speech!);
            break;
        case "end":
            if (peer.EndAi(speech!)) Write(new { kind = "ai_peer", source = peer.Id, enabled = false });
            break;
        case "ack":
            if (aiSpeech == speech && Volatile.Read(ref listen) && Volatile.Read(ref aiPermitted) &&
                aiWaitingFor.Remove(peer.Id) && aiWaitingFor.Count == 0)
            {
                aiAudienceReady=true;
                Write(new { kind = "ai_started", speech });
            }
            break;
        case "reject":
            if (aiSpeech == speech)
            {
                await StopAiAudio();
                Write(new { kind = "ai_error", speech, code = "AI_PEER_REJECTED" });
            }
            break;
    }
}

async Task AddPeer(string id)
{
    var peer = new MeetingPeer(id, format, iceServers, Write, Frame,
        () => Volatile.Read(ref listen) && Volatile.Read(ref aiPermitted));
    if (!peers.TryAdd(id, peer))
    {
        await peer.Close();
        return;
    }
    if (StringComparer.Ordinal.Compare(self, id) < 0)
        await peer.SendDescription(peer.Connection.createOffer(null));
}

try
{
    while (await Console.In.ReadLineAsync() is { } line)
    {
        if (line.Length > 131072) throw new InvalidDataException();
        using var input = JsonDocument.Parse(line);
        var command = input.RootElement;
        switch (command.GetProperty("kind").GetString())
        {
            case "start":
                if (mediaStarted) throw new InvalidOperationException();
                self = command.GetProperty("self").GetString() ?? throw new InvalidDataException();
                if (self.Length is < 1 or > 160) throw new InvalidDataException();
                if (command.TryGetProperty("iceServers", out var configuration) && configuration.ValueKind != JsonValueKind.Null)
                {
                    if (configuration.ValueKind != JsonValueKind.Array || configuration.GetArrayLength() > 6)
                        throw new InvalidDataException();
                    foreach (var server in configuration.EnumerateArray())
                    {
                        var urls = server.GetProperty("urls").GetString() ?? throw new InvalidDataException();
                        if (urls.Length > 300 || !(urls.StartsWith("stun:", StringComparison.Ordinal) ||
                            urls.StartsWith("turn:", StringComparison.Ordinal) || urls.StartsWith("turns:", StringComparison.Ordinal)))
                            throw new InvalidDataException();
                        iceServers.Add(new RTCIceServer
                        {
                            urls = urls,
                            username = server.TryGetProperty("username", out var username) ? username.GetString() : null,
                            credential = server.TryGetProperty("credential", out var credential) ? credential.GetString() : null,
                        });
                    }
                }
                await microphone.StartAudio();
                mediaStarted = true;
                Volatile.Write(ref muted, false);
                Write(new { kind = "ready" });
                break;
            case "peers":
                if (!mediaStarted) throw new InvalidOperationException();
                var ids = command.GetProperty("ids").EnumerateArray()
                    .Select(item => item.GetString() ?? "").Where(id => id != self && id.Length is > 0 and <= 160)
                    .ToHashSet(StringComparer.Ordinal);
                if (ids.Count > 24) throw new InvalidDataException();
                foreach (var item in peers.ToArray())
                    if (!ids.Contains(item.Key) && peers.TryRemove(item.Key, out var removed))
                    {
                        if (aiSpeech != null) await StopAiAudio();
                        await removed.Close();
                    }
                foreach (var id in ids)
                    if (!peers.ContainsKey(id)) await AddPeer(id);
                break;
            case "signal":
                if (peers.TryGetValue(command.GetProperty("source").GetString() ?? "", out var target))
                {
                    var signal = command.GetProperty("signal");
                    if (signal.TryGetProperty("meetingAi", out var marker) && marker.ValueKind == JsonValueKind.String)
                        await ReceiveAiSignal(target, signal);
                    else await target.Receive(signal);
                }
                break;
            case "mute":
                Volatile.Write(ref muted, command.GetProperty("enabled").GetBoolean());
                if (Volatile.Read(ref muted)) await StopAiAudio();
                break;
            case "listen":
                Volatile.Write(ref listen, command.GetProperty("enabled").GetBoolean());
                if (!Volatile.Read(ref listen))
                {
                    Volatile.Write(ref aiPermitted,false);
                    await StopAiAudio();
                    foreach (var peer in peers.Values)
                        if (peer.RemoteSpeech is string remote) SendAiSignal(peer.Id, "reject", remote);
                }
                break;
            case "ai_permission":
                Volatile.Write(ref aiPermitted,Volatile.Read(ref listen)&&command.GetProperty("enabled").GetBoolean());
                if (!Volatile.Read(ref aiPermitted))
                {
                    await StopAiAudio();
                    foreach (var peer in peers.Values)
                        if (peer.RemoteSpeech is string remote) SendAiSignal(peer.Id, "reject", remote);
                }
                break;
            case "ai_speech":
                var requestSpeech = command.GetProperty("speech").GetString();
                if (!ValidSpeech(requestSpeech)) throw new InvalidDataException();
                if (!command.GetProperty("enabled").GetBoolean())
                {
                    if (aiSpeech == requestSpeech||aiBufferId==requestSpeech) await StopAiAudio();
                    break;
                }
                if (!mediaStarted || !Volatile.Read(ref listen) || !Volatile.Read(ref aiPermitted) || Volatile.Read(ref muted) || aiSpeech != null) break;
                if(aiBufferId!=requestSpeech||aiBuffer.Length==0)
                { Write(new{kind="ai_error",speech=requestSpeech,code="AI_MISSING_AUDIO"});break; }
                var audience = peers.Values.ToArray();
                if (audience.Length==0 || audience.Any(peer => peer.Connection.connectionState != RTCPeerConnectionState.connected || peer.IsAiAudio))
                { Write(new { kind = "ai_error", speech = requestSpeech, code = "AI_PEER_UNAVAILABLE" }); break; }
                try
                {
                    aiPlayback = new WindowsAudioEndPoint(new AudioEncoder());
                    aiPlayback.RestrictFormats(value => value.Codec == AudioCodecsEnum.PCMU);
                    aiPlayback.SetAudioSinkFormat(format);
                    await aiPlayback.StartAudioSink();
                    aiSpeech=requestSpeech;
                    foreach (var peer in audience) aiWaitingFor.Add(peer.Id);
                    foreach (var peer in audience) SendAiSignal(peer.Id, "begin", requestSpeech!);
                }
                catch (Exception)
                {
                    await StopAiAudio();
                    Write(new { kind = "ai_error", speech = requestSpeech, code = "AI_LOCAL_SINK" });
                }
                break;
            case "ai_buffer":
                if (!Volatile.Read(ref aiPermitted)||!Volatile.Read(ref listen)||aiSpeech!=null)break;
                var bufferSpeech=command.GetProperty("speech").GetString();
                var offset=command.GetProperty("offset").GetInt32();
                var pcm=command.GetProperty("pcm").GetBytesFromBase64();
                if(!ValidSpeech(bufferSpeech)||pcm.Length is <2 or >48000||pcm.Length%2!=0||offset<0)
                    throw new InvalidDataException();
                if(aiBufferId==null&&offset==0)aiBufferId=bufferSpeech;
                if(aiBufferId!=bufferSpeech||offset!=aiBuffer.Length||aiBuffer.Length+pcm.Length>maxAiBytes)
                { Write(new{kind="ai_error",speech=bufferSpeech,code="AI_INVALID_AUDIO"});break; }
                aiBuffer.Write(pcm,0,pcm.Length);
                break;
            case "ai_play":
                if(!aiAudienceReady||aiPlayback==null||aiPlaybackTask!=null||
                   !Volatile.Read(ref listen)||!Volatile.Read(ref aiPermitted)||!RenewAiLease(command))break;
                var playback=aiPlayback;
                var playbackSpeech=aiSpeech!;
                var clip=aiBuffer.ToArray();
                var cancellation=new CancellationTokenSource();
                aiPlaybackStop=cancellation;
                Volatile.Write(ref aiSpeaking,true);
                aiPlaybackTask=Task.Factory.StartNew(()=>PlayAiClip(playbackSpeech,clip,playback,cancellation.Token),
                    CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
                break;
            case "ai_lease":
                if(aiPlaybackTask!=null&&Volatile.Read(ref aiPermitted)&&Volatile.Read(ref listen))RenewAiLease(command);
                break;
            case "leave":
                return 0;
            default:
                throw new InvalidDataException();
        }
    }
    return 0;
}
catch (Exception)
{
    Write(new { kind = "error", code = mediaStarted ? "MEDIA" : "START" });
    return 1;
}
finally
{
    Volatile.Write(ref listen, false);
    Volatile.Write(ref muted, true);
    await StopAiAudio();
    await microphone.CloseAudio();
    foreach (var peer in peers.Values) await peer.Close();
}

sealed class MeetingAudioThread : IDisposable
{
    const int HighPriority=1;
    [DllImport("avrt.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr AvSetMmThreadCharacteristics(string task,out uint index);
    [DllImport("avrt.dll",SetLastError=true)] static extern bool AvSetMmThreadPriority(IntPtr handle,int priority);
    [DllImport("avrt.dll",SetLastError=true)] static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);
    readonly IntPtr handle;
    public bool IsHighPriority {get;}

    public MeetingAudioThread()
    {
        try
        {
            handle=AvSetMmThreadCharacteristics("Pro Audio",out _);
            IsHighPriority=handle!=IntPtr.Zero&&AvSetMmThreadPriority(handle,HighPriority);
        }
        catch(DllNotFoundException){}
        catch(EntryPointNotFoundException){}
    }

    public void Dispose()
    {
        if(handle==IntPtr.Zero)return;
        try{AvRevertMmThreadCharacteristics(handle);}
        catch(EntryPointNotFoundException){}
    }
}

sealed class MeetingPlaybackClock : IDisposable
{
    const uint HighResolutionTimer=0x2;
    const uint TimerModifyAndSynchronize=0x100002;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes,string? name,uint flags,uint access);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetWaitableTimerEx(SafeWaitHandle timer,ref long due,int period,IntPtr callback,
        IntPtr argument,IntPtr wakeContext,uint acceptableDelay);
    sealed class TimerWaitHandle : WaitHandle
    {
        public TimerWaitHandle(SafeWaitHandle handle){SafeWaitHandle=handle;}
    }
    readonly CancellationToken token;
    readonly WaitHandle timer;
    readonly WaitHandle[] signals;

    public MeetingPlaybackClock(CancellationToken token)
    {
        this.token=token;
        var handle=CreateWaitableTimerEx(IntPtr.Zero,null,HighResolutionTimer,TimerModifyAndSynchronize);
        if(handle.IsInvalid){handle.Dispose();throw new IOException("High-resolution meeting audio timer unavailable.");}
        timer=new TimerWaitHandle(handle);
        signals=new WaitHandle[]{token.WaitHandle,timer};
    }

    public bool WaitUntil(long deadline)
    {
        while(!token.IsCancellationRequested)
        {
            long remaining=deadline-Stopwatch.GetTimestamp();
            if(remaining<=0)return true;
            long due=-Math.Max(1L,(long)Math.Ceiling(remaining*10000000.0/Stopwatch.Frequency));
            if(!SetWaitableTimerEx(timer.SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,0))
                throw new IOException("Unable to schedule meeting audio.");
            if(WaitHandle.WaitAny(signals)==0)return false;
        }
        return false;
    }

    public void Dispose()=>timer.Dispose();
}

sealed class MeetingPeer
{
    private readonly string id;
    private readonly Action<object> write;
    private readonly WindowsAudioEndPoint playback = new(new AudioEncoder());
    private readonly List<RTCIceCandidateInit> pending = new();
    private string? remoteSpeech;
    private long suppressUntil;
    private int announcingAi;
    public string Id => id;
    public string? RemoteSpeech => remoteSpeech;
    public bool IsAiAudio => Environment.TickCount64 < Interlocked.Read(ref suppressUntil);
    public RTCPeerConnection Connection { get; }

    public MeetingPeer(string id, AudioFormat format, List<RTCIceServer> iceServers,
        Action<object> write, Action<string,byte[]> frame, Func<bool> allowAiPlayback)
    {
        this.id = id;
        this.write = write;
        Connection = new RTCPeerConnection(new RTCConfiguration { iceServers = iceServers });
        playback.RestrictFormats(value => value.Codec == AudioCodecsEnum.PCMU);
        playback.SetAudioSinkFormat(format);
        Connection.addTrack(new MediaStreamTrack(format, MediaStreamStatusEnum.SendRecv));
        Connection.onicecandidate += candidate =>
        {
            using var json = JsonDocument.Parse(candidate.toJSON());
            write(new { kind = "signal", target = id, signal = new { candidate = json.RootElement.Clone() } });
        };
        Connection.onconnectionstatechange += async state =>
        {
            try
            {
                if (state == RTCPeerConnectionState.connected) await playback.StartAudioSink();
                write(new { kind = "state", source = id, state = state.ToString() });
            }
            catch (Exception) { write(new { kind = "error", code = "PLAYBACK" }); }
        };
        Connection.OnRtpPacketReceived += (endpoint, media, packet) =>
        {
            if (media != SDPMediaTypesEnum.audio || packet.Header.PayloadType != 0) return;
            bool aiAudio=IsAiAudio;
            if (aiAudio&&!allowAiPlayback()) return;
            playback.GotAudioRtp(endpoint, packet.Header.SyncSource, packet.Header.SequenceNumber,
                packet.Header.Timestamp, packet.Header.PayloadType, packet.Header.MarkerBit == 1, packet.Payload);
            if (!aiAudio) frame(id, packet.Payload);
            else if (RemoteSpeech!=null&&Interlocked.CompareExchange(ref announcingAi,1,0)==0)
                write(new { kind="ai_peer",source=id,enabled=true });
        };
    }

    public void BeginAi(string speech)
    {
        Volatile.Write(ref remoteSpeech,speech);
        Interlocked.Exchange(ref announcingAi,0);
        Interlocked.Exchange(ref suppressUntil,Environment.TickCount64+50000);
    }

    public bool EndAi(string speech)
    {
        if (remoteSpeech!=speech)return false;
        Volatile.Write(ref remoteSpeech,null);
        Interlocked.Exchange(ref suppressUntil,Environment.TickCount64+650);
        return true;
    }

    public async Task Receive(JsonElement value)
    {
        if (value.TryGetProperty("candidate", out var ice) && ice.ValueKind != JsonValueKind.Null)
        {
            var candidate = JsonSerializer.Deserialize<RTCIceCandidateInit>(ice,
                new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException();
            if (Connection.remoteDescription != null) Connection.addIceCandidate(candidate);
            else if (pending.Count < 128) pending.Add(candidate);
            return;
        }
        if (!value.TryGetProperty("description", out var remote)) return;
        var type = remote.GetProperty("type").GetString();
        var description = new RTCSessionDescriptionInit
        {
            type = type == "offer" ? RTCSdpType.offer : type == "answer" ? RTCSdpType.answer : throw new InvalidDataException(),
            sdp = remote.GetProperty("sdp").GetString() ?? throw new InvalidDataException()
        };
        if (Connection.setRemoteDescription(description) != SetDescriptionResultEnum.OK)
            throw new InvalidDataException();
        foreach (var candidate in pending) Connection.addIceCandidate(candidate);
        pending.Clear();
        if (description.type == RTCSdpType.offer) await SendDescription(Connection.createAnswer(null));
    }

    public async Task SendDescription(RTCSessionDescriptionInit description)
    {
        await Connection.setLocalDescription(description);
        write(new { kind = "signal", target = id,
                    signal = new { description = new { type = description.type.ToString(), sdp = description.sdp } } });
    }

    public async Task Close()
    {
        Connection.Dispose();
        await playback.CloseAudioSink();
    }
}
