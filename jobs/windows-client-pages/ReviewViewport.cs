// This helper is compiled into the disposable UI reader only, never the installed app.
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

internal static class ReviewViewport {
    sealed class Baseline {
        internal double minWidth,minHeight;
        internal int width,height;
        internal bool minimumAdjusted;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {internal int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Bounds bounds);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
    static readonly ConditionalWeakTable<Window,Baseline> values=new ConditionalWeakTable<Window,Baseline>();
    static void Settle(Window window){
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
        window.UpdateLayout();
    }
    static bool Fits(FrameworkElement root,Baseline record){
        return Math.Abs(root.ActualWidth-record.width)<.51 && Math.Abs(root.ActualHeight-record.height)<.51;
    }
    internal static void Set(Window window,int width,int height){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||
           Environment.GetEnvironmentVariable("XJ_CLOUD_ONLY")!="1"||window.ShowInTaskbar||window.ShowActivated)
            throw new InvalidOperationException("Disposable reader only");
        Settle(window);
        var root=(FrameworkElement)window.Content;
        var record=values.GetValue(window,key=>new Baseline{minWidth=key.MinWidth,minHeight=key.MinHeight});
        record.width=width;record.height=height;record.minimumAdjusted=false;
        window.MinWidth=record.minWidth;window.MinHeight=record.minHeight;
        Settle(window);
        for(int attempt=0;attempt<3&&!Fits(root,record);attempt++){
            double outerWidth=window.ActualWidth+width-root.ActualWidth;
            double outerHeight=window.ActualHeight+height-root.ActualHeight;
            if(outerWidth<record.minWidth-.5||outerHeight<record.minHeight-.5||
               outerWidth>window.MaxWidth+.5||outerHeight>window.MaxHeight+.5)break;
            if(attempt>0){
                // A hosted work area may clamp a window before WPF has the requested
                // client dimensions. Never shrink the product minimum or resize a bitmap.
                window.MinWidth=Math.Max(record.minWidth,outerWidth);
                window.MinHeight=Math.Max(record.minHeight,outerHeight);
                record.minimumAdjusted=true;
            }
            window.Width=outerWidth;window.Height=outerHeight;
            Settle(window);
        }
        Check(window,"resize");
    }
    internal static void Check(Window window,string key){
        Baseline record;
        if(!values.TryGetValue(window,out record))throw new InvalidOperationException("Missing requested size");
        var root=(FrameworkElement)window.Content;
        var hwnd=new WindowInteropHelper(window).Handle;
        Bounds client,outer;
        if(hwnd==IntPtr.Zero||!GetClientRect(hwnd,out client)||!GetWindowRect(hwnd,out outer))
            throw new InvalidOperationException("Missing client area");
        var scale=PresentationSource.FromVisual(root).CompositionTarget.TransformToDevice;
        var pixels=scale.Transform(new Vector(root.ActualWidth,root.ActualHeight));
        int cw=client.right-client.left,ch=client.bottom-client.top;
        var work=SystemParameters.WorkArea;
        bool fitsWorkArea=work.Contains(new Rect(outer.left/scale.M11,outer.top/scale.M22,
                (outer.right-outer.left)/scale.M11,(outer.bottom-outer.top)/scale.M22));
        bool matches=Fits(root,record)&&Math.Abs(cw-pixels.X)<=1&&Math.Abs(ch-pixels.Y)<=1;
        var row=new {key,requested=new[]{record.width,record.height},rootDip=new[]{root.ActualWidth,root.ActualHeight},
            hwndPixels=new[]{cw,ch},scale=new[]{scale.M11,scale.M22},matches,record.minimumAdjusted,
            workAreaDip=new[]{work.Width,work.Height},fitsWorkArea};
        File.AppendAllText("review-viewports.jsonl",new JavaScriptSerializer().Serialize(row)+Environment.NewLine);
        if(!matches)throw new InvalidOperationException("Client bound mismatch "+key+" "+root.ActualWidth+"x"+root.ActualHeight);
    }
}
