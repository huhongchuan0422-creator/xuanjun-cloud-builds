using System.Threading.Channels;

internal sealed class MeetingVideoDecoder : IDisposable
{
    public const int Width = 320, Height = 240, Fps = 30, InputBytes = Width*Height*3/2;
    private readonly Channel<(uint timestamp, byte[] data)> pending = Channel.CreateBounded<(uint, byte[])>(
        new BoundedChannelOptions(3) { SingleReader=true, FullMode=BoundedChannelFullMode.Wait });
    private readonly Action<byte[]> publish;
    private readonly Action<Exception>? receiveFailure;
    private Task? worker;
    private readonly object sync = new();
    private int reset, stopped;

    public MeetingVideoDecoder(Action<byte[]> publish, Action<Exception>? receiveFailure=null)
    {
        this.publish=publish;this.receiveFailure=receiveFailure;
    }

    public void Receive(uint timestamp, byte[] encoded)
    {
        if (encoded.Length is < 4 or > 256000 || Volatile.Read(ref stopped)!=0) return;
        lock (sync)
        {
            if (stopped!=0) return;
            worker ??= Task.Factory.StartNew(Decode, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            if (!pending.Writer.TryWrite((timestamp,encoded))) Interlocked.Exchange(ref reset,1);
        }
    }

    public void Reset()
    {
        Interlocked.Exchange(ref reset,1);
    }

    private void Decode()
    {
        MfH264Codec? decoder=null;
        uint previous=0;
        long timestamp=0, lastOutput=0;
        try
        {
            while (pending.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult() && Volatile.Read(ref stopped)==0)
            {
                if (!pending.Reader.TryRead(out var frame)) continue;
                if (Interlocked.Exchange(ref reset,0)!=0)
                {
                    decoder?.Dispose();
                    decoder=null;
                }
                try
                {
                    if (decoder==null)
                    {
                        if (!IncludesIdr(frame.data)) continue;
                        decoder=new MfH264Codec(true,Width,Height,Fps);
                        timestamp=0;
                    }
                    else
                    {
                        uint advance=unchecked(frame.timestamp-previous);
                        if (advance==0 || advance>900000) continue;
                        timestamp+=(long)advance*1000/9;
                    }
                    previous=frame.timestamp;
                    foreach (var image in decoder.Push(frame.data,timestamp))
                    {
                        long now=Environment.TickCount64;
                        if (now-lastOutput<125 || Volatile.Read(ref stopped)!=0) continue;
                        lastOutput=now;
                        publish(image.data);
                    }
                }
                catch (Exception error)
                {
                    receiveFailure?.Invoke(error);
                    decoder?.Dispose();
                    decoder=null;
                }
            }
        }
        finally { decoder?.Dispose(); }
    }

    internal static bool IncludesIdr(byte[] data)
    {
        for (int i=2;i+1<data.Length;i++)
            if (data[i]==1 && data[i-1]==0 && data[i-2]==0 && (data[i+1]&31)==5)
                return true;
        return false;
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (stopped!=0) return;
            Volatile.Write(ref stopped,1);
            pending.Writer.TryComplete();
        }
    }
}

internal sealed class MeetingVideoEncoder : IAsyncDisposable
{
    private readonly Channel<(byte[] data,long time)> queue=Channel.CreateBounded<(byte[],long)>(
        new BoundedChannelOptions(1){SingleReader=true,FullMode=BoundedChannelFullMode.DropOldest});
    private readonly Action<byte[],uint> send;
    private readonly Action<Exception> failure;
    private readonly Task worker;
    private int stopped;

    public MeetingVideoEncoder(Action<byte[],uint> send,Action<Exception> failure)
    {
        this.send=send;this.failure=failure;
        worker=Task.Factory.StartNew(Encode,CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    }
    public void Post(byte[] nv12,long time)
    {
        if (Volatile.Read(ref stopped)==0 && nv12.Length==MeetingVideoDecoder.InputBytes)
            queue.Writer.TryWrite((nv12,time));
    }
    private void Encode()
    {
        MfH264Codec? codec=null;
        long lastTime=-1, lastKeyTime=-1;
        try
        {
            while(queue.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult()&&Volatile.Read(ref stopped)==0)
            {
                if(!queue.Reader.TryRead(out var frame)||frame.time<=lastTime)continue;
                // Recreate periodically so a late or recovering peer receives SPS, PPS and an IDR.
                if(codec==null||frame.time-lastKeyTime>=20_000_000)
                {
                    codec?.Dispose();
                    codec=new MfH264Codec(false,MeetingVideoDecoder.Width,MeetingVideoDecoder.Height,MeetingVideoDecoder.Fps);
                    lastKeyTime=frame.time;
                }
                uint duration=lastTime<0?3000u:(uint)Math.Clamp((frame.time-lastTime)*9/1000,1,90000);
                lastTime=frame.time;
                foreach(var accessUnit in codec.Push(frame.data,frame.time))
                    if(Volatile.Read(ref stopped)==0)send(accessUnit.data,duration);
            }
        }
        catch(Exception error){ if(Volatile.Read(ref stopped)==0)failure(error); }
        finally{codec?.Dispose();}
    }
    public async ValueTask DisposeAsync()
    {
        Volatile.Write(ref stopped,1);
        queue.Writer.TryComplete();
        await worker.ConfigureAwait(false);
    }
}

internal static class MeetingVideoPixels
{
    public static byte[] ToBgr24(byte[] nv12)
    {
        const int width=MeetingVideoDecoder.Width,height=MeetingVideoDecoder.Height;
        if(nv12.Length!=MeetingVideoDecoder.InputBytes)throw new ArgumentException("Unexpected NV12 surface.",nameof(nv12));
        var bgr=new byte[width*height*3];
        for(int row=0;row<height;row++)
        for(int col=0;col<width;col++)
        {
            int pixel=row*width+col, uv=width*height+(row/2)*width+(col&~1);
            int y=Math.Max(0,nv12[pixel]-16), u=nv12[uv]-128, v=nv12[uv+1]-128;
            bgr[3*pixel]=(byte)Math.Clamp((298*y+516*u+128)>>8,0,255);
            bgr[3*pixel+1]=(byte)Math.Clamp((298*y-100*u-208*v+128)>>8,0,255);
            bgr[3*pixel+2]=(byte)Math.Clamp((298*y+409*v+128)>>8,0,255);
        }
        return bgr;
    }
}
