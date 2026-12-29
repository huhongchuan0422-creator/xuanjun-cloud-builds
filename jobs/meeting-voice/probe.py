"""RTP input qualification using a real public utterance. No customer or microphone data."""
import asyncio, fractions, hashlib, json, os, re, sys, time, unicodedata
from pathlib import Path
import av, numpy as np
root=Path(__file__).resolve().parent
out=Path(os.environ['XJ_OUT'])
signal=root/'received.raw'
def store(name, row):
    (out/(name+'.json')).write_text(json.dumps(row,sort_keys=True,ensure_ascii=False,indent=2),encoding='utf-8')
    print('QA_'+name.upper(),json.dumps(row,ensure_ascii=False),flush=True)
def digest(data):return hashlib.sha256(data).hexdigest()
def decode():
    res=av.AudioResampler(format='s16',layout='mono',rate=8000)
    with av.open(str(root/'input.opus')) as content:
        assert content.streams.audio[0].codec_context.name in ('opus','libopus')
        parts=[v.to_ndarray().reshape(-1) for frame in content.decode(audio=0) for v in res.resample(frame)]
        parts.extend(v.to_ndarray().reshape(-1) for v in res.resample(None))
    voice=np.concatenate(parts)
    assert 3.6<len(voice)/8000<4.2
    return np.pad(voice,(3200,5600+(-len(voice))%160))
async def wire():
    import logging, aioice.ice, traceback
    class Summary(logging.Handler):
        def emit(self,record):
            if record.exc_info:
                print('MEDIA_ERROR',record.name,record.exc_info[0].__name__,[(Path(f.filename).name,f.name,f.lineno) for f in traceback.extract_tb(record.exc_info[-1])[-4:]],flush=True)
            elif 'Traceback' in str(record.getMessage()):
                print('MEDIA_ERROR',record.name,str(record.getMessage()).strip().splitlines()[-1][:150],flush=True)
    logging.getLogger().addHandler(Summary())
    aioice.ice.get_host_addresses=lambda *a,**k:['127.0.0.1']
    from aiortc import RTCPeerConnection,RTCConfiguration,RTCRtpSender,MediaStreamTrack
    voice=decode()
    class Speech(MediaStreamTrack):
        kind='audio'
        def __init__(self):
            super().__init__()
            self.i=0
            self.start=None
        async def recv(self):
            if self.start is None:self.start=time.monotonic()
            p=self.i*160
            await asyncio.sleep(max(0,self.start+p/8000-time.monotonic()))
            data=voice[p:p+160] if p<len(voice) else np.zeros(160,dtype=np.int16)
            frame=av.AudioFrame.from_ndarray(data.reshape(1,-1),format='s16',layout='mono')
            frame.sample_rate=8000
            frame.time_base=fractions.Fraction(1,8000)
            frame.pts=p
            self.i+=1
            return frame
    sender,listener=[RTCPeerConnection(RTCConfiguration(iceServers=[])) for _ in range(2)]
    tracks=[]
    listener.on('track',lambda tr: tracks.append(tr))
    try:
        source=Speech()
        tx=sender.addTransceiver(source,direction='sendonly')
        tx.setCodecPreferences([c for c in RTCRtpSender.getCapabilities('audio').codecs if c.mimeType.lower()=='audio/pcmu'])
        await sender.setLocalDescription(await sender.createOffer())
        await listener.setRemoteDescription(sender.localDescription)
        await listener.setLocalDescription(await listener.createAnswer())
        await sender.setRemoteDescription(listener.localDescription)
        assert len(tracks)==1 and 'PCMU/8000' in listener.localDescription.sdp
        samples=[]
        for _ in range(len(voice)//160):
            try:
                f=await asyncio.wait_for(tracks[0].recv(),6)
            except asyncio.TimeoutError:
                print('NO_MEDIA',len(samples),source.i,sender.connectionState,listener.connectionState,
                    sender.iceConnectionState,listener.iceConnectionState,tx.currentDirection,flush=True)
                for pc in (sender,listener):
                    print('VOICE_COUNTS',[(v.type,getattr(v,'packetsSent',0),getattr(v,'packetsReceived',0)) for v in (await pc.getStats()).values()],flush=True)
                raise
            assert f.sample_rate==8000 and f.layout.name=='mono' and f.format.name=='s16'
            samples.append(f.to_ndarray().reshape(-1))
        pcm=np.concatenate(samples)
        assert len(pcm)==len(voice)
        corr=float(np.corrcoef(pcm,voice)[0,1])
        stats=(await listener.getStats()).values()
        rx=sum(s.packetsReceived for s in stats if s.type=='inbound-rtp')
        loss=sum(s.packetsLost for s in stats if s.type=='inbound-rtp')
        assert corr>.97 and rx>=len(samples) and loss==0
        signal.write_bytes(pcm.astype('<i2').tobytes())
        store('wire',dict(scope='isolated WebRTC peers, no product login',codec='PCMU',sampleRate=8000,
              packets=rx,lost=loss,frames=len(samples),correlation=round(corr,5),input=digest((root/'input.opus').read_bytes()),
              received=digest(signal.read_bytes()),source='David S. Hwang, CC BY-SA 4.0, see NOTICE.md'))
    finally:
        await sender.close()
        await listener.close()
def recognize():
    os.environ.update(HF_HUB_DISABLE_XET='1',HF_HUB_DISABLE_TELEMETRY='1',HF_HUB_DOWNLOAD_TIMEOUT='180')
    from huggingface_hub import snapshot_download
    model='Qwen/Qwen3-ASR-0.6B'
    rev='5eb144179a02acc5e5ba31e748d22b0cf3e303b0'
    path=snapshot_download(model,revision=rev,allow_patterns=['*.json','*.txt','*.safetensors'],max_workers=2)
    os.environ.update(HF_HUB_OFFLINE='1',TRANSFORMERS_OFFLINE='1')
    import torch
    from qwen_asr import Qwen3ASRModel
    from scipy.signal import resample_poly
    torch.set_num_threads(min(4,os.cpu_count() or 2))
    net=Qwen3ASRModel.from_pretrained(path,device_map='cpu',dtype=torch.float32,max_inference_batch_size=1,max_new_tokens=64)
    audio=np.frombuffer(signal.read_bytes(),dtype='<i2').astype('float32')/32768
    speech=resample_poly(audio,2,1)
    t=time.monotonic()
    result=net.transcribe(audio=(speech,16000),language='Chinese')[0].text
    elapsed=round(time.monotonic()-t,3)
    actual=''.join(c for c in unicodedata.normalize('NFKC',result) if c.isalnum())
    expected='维基百科自由的百科全书'
    exact=actual==expected
    store('asr',dict(scope='one public phrase only',model=model,revision=rev,transcript=result,
       seconds=elapsed,match=exact,reference=expected,received=digest(signal.read_bytes()),source='David S. Hwang, CC BY-SA 4.0, see NOTICE.md'))
    if not exact:raise RuntimeError('word-level mismatch')
if __name__=='__main__':
    if sys.argv[1]=='wire':asyncio.run(asyncio.wait_for(wire(),32))
    else:recognize()
