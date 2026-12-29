using System.Security.Cryptography;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
internal sealed class FreefallWindowBridge : IDisposable {
    internal static readonly string FreefallViewSha256=DesktopToolPins.Freefall;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    readonly string exe;
    readonly object gate=new object();
    System.Diagnostics.Process running;
    bool disposed,busy;
    public FreefallWindowBridge(string exePath){exe=Path.GetFullPath(exePath);}
    public static bool Matches(IntPtr hwnd,int pid,long processStartTicks){
        int current;
        if(hwnd==IntPtr.Zero||pid<=0||GetWindowThreadProcessId(hwnd,out current)==0||current!=pid)return false;
        try{using(var p=System.Diagnostics.Process.GetProcessById(pid))
            return !p.HasExited&&p.StartTime.ToUniversalTime().Ticks==processStartTicks;
        }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        return false;
    }
    public static bool Active(IntPtr hwnd,int pid,long ticks){
        return hwnd!=IntPtr.Zero&&hwnd==GetForegroundWindow()&&IsWindowVisible(hwnd)&&!IsIconic(hwnd)&&Matches(hwnd,pid,ticks);
    }
    static void Stop(System.Diagnostics.Process p){
        try{if(p!=null&&!p.HasExited)p.Kill();}
        catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint affinity);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmIsCompositionEnabled(out bool enabled);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int what,out int value,int size);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref DIB info,uint mode,out IntPtr pixels,IntPtr section,uint offset);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool GdiFlush();
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct Bounds{public int Left,Top,Right,Bottom;}
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct DIB{public int Size,Width,Height;public ushort Planes,Bits;public int Compression,Length,X,Y,Used,Important;}
    bool Printable(IntPtr hwnd,int pid,long ticks){
        bool enabled;int cloaked;uint affinity;
        lock(gate)if(disposed)return false;
        return Active(hwnd,pid,ticks)&&!IsHungAppWindow(hwnd)&&DwmIsCompositionEnabled(out enabled)==0&&enabled&&
            DwmGetWindowAttribute(hwnd,14,out cloaked,4)==0&&cloaked==0&&
            GetWindowDisplayAffinity(hwnd,out affinity)&&affinity==0;
    }
    // Only a bound Freefall WGC CreateForWindow RPC failure can reach this path.
    // No desktop DC: the target itself paints to a private memory bitmap.
    System.Windows.Media.Imaging.BitmapSource RenderBoundWindow(IntPtr hwnd,int pid,long ticks){
        Bounds r;
        if(!Printable(hwnd,pid,ticks)||!GetWindowRect(hwnd,out r))return null;
        int w=r.Right-r.Left,h=r.Bottom-r.Top;
        if(w<=0||h<=0||w>8192||h>8192||(long)w*h>16777216)return null;
        var info=new DIB{Size=40,Width=w,Height=-h,Planes=1,Bits=32};
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero),bitmap=IntPtr.Zero,previous=IntPtr.Zero,pixels;
        if(dc==IntPtr.Zero)return null;
        try{
            bitmap=CreateDIBSection(dc,ref info,0,out pixels,IntPtr.Zero,0);
            if(bitmap==IntPtr.Zero||pixels==IntPtr.Zero)return null;
            previous=SelectObject(dc,bitmap);
            if(previous==IntPtr.Zero||!Printable(hwnd,pid,ticks)||!PrintWindow(hwnd,dc,2)||!GdiFlush()||!Printable(hwnd,pid,ticks))return null;
            var frame=System.Windows.Media.Imaging.BitmapSource.Create(w,h,96,96,System.Windows.Media.PixelFormats.Bgr32,null,pixels,w*h*4,w*4);
            frame.Freeze();return Printable(hwnd,pid,ticks)?frame:null;
        }finally{
            if(previous!=IntPtr.Zero)SelectObject(dc,previous);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }
    public void Dispose(){lock(gate){disposed=true;Stop(running);}}
    public async Task<System.Windows.Media.Imaging.BitmapSource> CaptureAsync(IntPtr hwnd,int pid,long processStartTicks){
        if(FreefallViewSha256==null)return null;
        lock(gate){if(disposed||busy)return null;busy=true;}
        try{
            return await Task.Run<System.Windows.Media.Imaging.BitmapSource>(()=>{
                if(!Printable(hwnd,pid,processStartTicks))return null;
                using(var file=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var sha=SHA256.Create())
                using(var helper=new System.Diagnostics.Process()){
                    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=FreefallViewSha256)return null;
                    long time=new DateTime(processStartTicks,DateTimeKind.Utc).ToFileTimeUtc();
                    helper.StartInfo=new System.Diagnostics.ProcessStartInfo(exe,string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0} {1} {2}",hwnd.ToInt64(),pid,time)){
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                        WorkingDirectory=Path.GetDirectoryName(exe)
                    };
                    lock(gate){if(disposed||!Active(hwnd,pid,processStartTicks)||!helper.Start())return null;running=helper;}
                    try{
                        var diagnostics=helper.StandardError.ReadToEndAsync();
                        using(var deadline=new System.Threading.Timer(_=>{lock(gate){if(running==helper)Stop(helper);}},null,15000,Timeout.Infinite))
                        using(var bytes=new MemoryStream()){
                            var buffer=new byte[32768];int count;
                            while((count=helper.StandardOutput.BaseStream.Read(buffer,0,buffer.Length))>0){
                                if(bytes.Length+count>16*1024*1024)return null;
                                bytes.Write(buffer,0,count);
                            }
                            if(!helper.WaitForExit(1000)||!Active(hwnd,pid,processStartTicks))return null;
                            if(helper.ExitCode==2&&bytes.Length==0&&diagnostics.Wait(500)){
                                var reason=diagnostics.Result.Trim();
                                if(reason.StartsWith("capture: window item:",StringComparison.Ordinal)&&reason.EndsWith("(0x800706BE)",StringComparison.Ordinal))
                                    return RenderBoundWindow(hwnd,pid,processStartTicks);
                            }
                            if(helper.ExitCode!=0||bytes.Length<4)return null;
                            bytes.Position=0;
                            var decoder=new System.Windows.Media.Imaging.JpegBitmapDecoder(bytes,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                            var frame=decoder.Frames[0];frame.Freeze();
                            return Printable(hwnd,pid,processStartTicks)?frame:null;
                        }
                    }finally{lock(gate){Stop(helper);running=null;}}
                }
            }).ConfigureAwait(false);
        }catch(IOException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        catch(UnauthorizedAccessException){}catch(NotSupportedException){}catch(FormatException){}catch(ArgumentException){}
        finally{lock(gate)busy=false;}
        return null;
    }
}

