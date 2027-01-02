using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

partial class Workspace {
    // One explicit recording session. Callbacks run on the capture thread:
    // enqueue the result, never block on the UI thread or a network call.
    internal sealed class PaidMicrophone : IDisposable {
        const int Rate=16000, FrameBytes=Rate*2/50; // 20 ms, PCM16 mono
        const int Recording=1, Finishing=2, Discard=3;
        const uint CallbackEvent=0x50000, Done=1;
        readonly Action<byte[]> onWave;
        readonly Action onError;
        readonly object gate=new object();
        readonly AutoResetEvent wake=new AutoResetEvent(false);
        Thread worker;
        volatile int state;
        bool closed;

        internal PaidMicrophone(Action<byte[]> onWave,Action onError) {
            if(onWave==null)throw new ArgumentNullException("onWave");
            if(onError==null)throw new ArgumentNullException("onError");
            this.onWave=onWave;
            this.onError=onError;
        }

        internal void Start() {
            lock(gate) {
                if(closed)throw new ObjectDisposedException("PaidMicrophone");
                if(worker!=null)throw new InvalidOperationException();
                state=Recording;
                worker=new Thread(Capture){IsBackground=true,Name="PaidMicrophone"};
                try { worker.Start(); }
                catch { closed=true;wake.Dispose();throw; }
            }
        }
        internal void Finish(){Stop(Finishing);}
        public void Dispose(){Stop(Discard);}
        void Stop(int mode) {
            Thread thread;
            lock(gate) {
                if(closed)return;
                thread=worker;
                if(thread==null){closed=true;wake.Dispose();audio.Dispose();return;}
                if(state!=Discard)state=mode;
                wake.Set();
            }
            if(Thread.CurrentThread!=thread)thread.Join();
        }

        [StructLayout(LayoutKind.Sequential,Pack=2)]
        struct Format {
            internal ushort tag,channels;
            internal uint rate,bytesPerSecond;
            internal ushort alignment,bits,extra;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Header {
            internal IntPtr data;
            internal uint length,recorded;
            internal IntPtr user;
            internal uint flags,loops;
            internal IntPtr next,reserved;
        }
        static readonly uint HeaderSize=(uint)Marshal.SizeOf(typeof(Header));
        [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr handle,uint device,ref Format format,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr handle);
        static void Check(uint result){if(result!=0)throw new IOException();}

        void Capture() {
            var buffers=new IntPtr[32];
            var frame=new byte[FrameBytes];
            IntPtr device=IntPtr.Zero;
            int prepared=0,index=0;
            bool failed=false,reset=false;
            try {
                if(state!=Recording)return;
                var format=new Format{tag=1,channels=1,rate=Rate,bytesPerSecond=Rate*2,alignment=2,bits=16};
                IntPtr handle;
                Check(waveInOpen(out handle,uint.MaxValue,ref format,wake.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,CallbackEvent));
                device=handle;
                for(int i=0;i<buffers.Length;i++) {
                    if(state!=Recording)return;
                    var p=buffers[i]=Marshal.AllocHGlobal((int)HeaderSize+FrameBytes);
                    Marshal.StructureToPtr(new Header{data=IntPtr.Add(p,(int)HeaderSize),length=FrameBytes},p,false);
                    Check(waveInPrepareHeader(device,p,HeaderSize));
                    prepared++;
                    Check(waveInAddBuffer(device,p,HeaderSize));
                }
                if(state!=Recording)return;
                Check(waveInStart(device));
                while(state==Recording) {
                    if(!wake.WaitOne(3000)&&state==Recording)throw new IOException();
                    while(state==Recording&&Read(buffers[index],frame)) {
                        // Even when Finish arrives inside Read, return this already
                        // consumed buffer to the driver before draining the queue.
                        Check(waveInAddBuffer(device,buffers[index],HeaderSize));
                        index=(index+1)%buffers.Length;
                    }
                }
                // Reset returns the partially filled buffer as well as queued buffers.
                Check(waveInReset(device));
                reset=true;
                for(int i=0;i<buffers.Length&&state==Finishing;i++)
                    Read(buffers[(index+i)%buffers.Length],frame);
            } catch {failed=true;}
            finally {
                if(device!=IntPtr.Zero&&!reset&&waveInReset(device)!=0)failed=true;
                for(int i=0;i<buffers.Length;i++) {
                    var p=buffers[i];
                    if(p==IntPtr.Zero)continue;
                    // Do not free memory still owned by a failing audio driver.
                    if(i<prepared&&waveInUnprepareHeader(device,p,HeaderSize)!=0){failed=true;continue;}
                    Array.Clear(frame,0,frame.Length);
                    Marshal.Copy(frame,0,IntPtr.Add(p,(int)HeaderSize),FrameBytes);
                    Marshal.FreeHGlobal(p);
                }
                if(device!=IntPtr.Zero&&waveInClose(device)!=0)failed=true;
                Array.Clear(frame,0,frame.Length);
                try { if(!failed&&state==Finishing)Emit(); }
                catch {failed=true;}
                ClearAudio();
                audio.Dispose();
                try { if(failed&&state!=Discard)onError(); }
                catch { /* Never propagate a consumer exception from a background thread. */ }
                lock(gate){closed=true;wake.Dispose();}
            }
        }

        bool Read(IntPtr p,byte[] frame) {
            var h=(Header)Marshal.PtrToStructure(p,typeof(Header));
            if((h.flags&Done)==0)return false;
            if(h.recorded>FrameBytes||(h.recorded&1)!=0)throw new IOException();
            if(h.recorded==0)return true;
            int size=(int)h.recorded;
            Marshal.Copy(h.data,frame,0,size);
            Process(frame,size);
            return true;
        }

        readonly MemoryStream audio=new MemoryStream();
        readonly byte[] lead=new byte[FrameBytes*15];
        int offset,filled,quiet;
        double noise=32;
        void Process(byte[] frame,int size) {
            double energy=0;
            for(int i=0;i<size;i+=2) {
                int sample=unchecked((short)(frame[i]|frame[i+1]<<8));
                energy+=(double)sample*sample;
            }
            double rms=Math.Sqrt(energy/(size/2));
            bool voice=rms>Math.Max(90,noise*(audio.Length==0?3:2));
            if(audio.Length==0) {
                if(!voice) {
                    noise=noise*.95+rms*.05;
                    Buffer.BlockCopy(frame,0,lead,offset,size);
                    offset=(offset+size)%lead.Length;
                    filled=Math.Min(lead.Length,filled+size);
                    return;
                }
                // Retain soft initial consonants in a short circular pre-roll.
                if(filled==lead.Length)audio.Write(lead,offset,lead.Length-offset);
                audio.Write(lead,0,offset);
                offset=filled=0;
            }
            audio.Write(frame,0,size);
            quiet=voice?0:quiet+size;
            if(quiet>=Rate*2*9/10)Emit();
        }
        void ClearAudio() {
            Array.Clear(lead,0,lead.Length);
            Array.Clear(audio.GetBuffer(),0,(int)audio.Length);
            audio.SetLength(0);
            offset=filled=quiet=0;
        }
        void Emit() {
            if(audio.Length==0||state==Discard)return;
            int size=checked((int)audio.Length);
            var wave=new byte[checked(44+size)];
            using(var writer=new BinaryWriter(new MemoryStream(wave))) {
                writer.Write(0x46464952);writer.Write(36+size);writer.Write(0x45564157);
                writer.Write(0x20746d66);writer.Write(16);writer.Write((short)1);writer.Write((short)1);
                writer.Write(Rate);writer.Write(Rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write(0x61746164);writer.Write(size);writer.Write(audio.GetBuffer(),0,size);
            }
            ClearAudio();
            if(state!=Discard)onWave(wave);
            else Array.Clear(wave,0,wave.Length);
        }
    }
}
