using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Threading;

sealed class EnterpriseScreenConsent {
    string chat;
    IntPtr target;
    int process;
    long started;
    bool view;
    bool control;

    public bool ViewGranted { get { return view; } }
    public bool ControlGranted { get { return control; } }

    public void Select(string chatId,IntPtr window,int processId,long processStart){
        Stop();
        chat=chatId;
        target=window;
        process=processId;
        started=processStart;
    }
    public void GrantView(){view=target!=IntPtr.Zero;control=false;}
    public void GrantControl(){control=view;}
    public bool Allows(string chatId,IntPtr foreground,int processId,long processStart,bool act){
        return view&&(!act||control)&&chat==chatId&&target==foreground&&process==processId&&
            started>0&&started==processStart;
    }
    public void Stop(){chat=null;target=IntPtr.Zero;process=0;started=0;view=false;control=false;}
}

partial class Workspace {
    sealed class EnterpriseScreenTarget {
        public IntPtr Window;
        public int Process;
        public long Started;
        public string Title;
        public override string ToString(){return Title;}
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int process);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetWindowText(IntPtr window,StringBuilder caption,int capacity);
    sealed class AssistFocus {
        public EnterpriseScreenTarget SelectedItem;
        public bool Paused;
        public Action Downgrade;
        public Action ShowGrant;
        public Action Changed;
    }
    readonly EnterpriseScreenConsent screenConsent=new EnterpriseScreenConsent();
    DispatcherTimer screenNoticeTimer;

    FreefallWindowBridge enterpriseViewer;
    System.Threading.CancellationTokenSource screenPreviewLifetime;
    Image enterprisePreview;
    Action endScreenCommands;
    void ReleaseEnterpriseFrame(){
        var lifetime=screenPreviewLifetime;
        screenPreviewLifetime=null;
        if(lifetime!=null){lifetime.Cancel();lifetime.Dispose();}
        var old=enterpriseViewer;
        enterpriseViewer=null;
        if(old!=null)old.Dispose();
        if(enterprisePreview!=null){
            enterprisePreview.Source=null;
            enterprisePreview.Visibility=Visibility.Collapsed;
        }
    }
    void StopEnterpriseScreen(){
        if(endScreenCommands!=null){endScreenCommands();endScreenCommands=null;}
        ++assistGeneration;
        ReleaseEnterpriseFrame();
        enterprisePreview=null;
        screenConsent.Stop();
        if(screenNoticeTimer!=null){
            screenNoticeTimer.Stop();
            screenNoticeTimer=null;
        }
    }


    int assistGeneration;
    bool showingAssist;
    void ShowEnterpriseScreen(string chat){
        if(chat!=activeChat||showingAssist||!IsVisible)return;
        StopEnterpriseScreen();
        var owner=account;
        var revision=enterprise.SessionRevision;
        int sequence=assistGeneration;
        Func<bool> authorized=()=>IsVisible&&activeChat==chat&&sequence==assistGeneration&&
            owner!=null&&owner.localContent&&ReferenceEquals(owner,account)&&revision==enterprise.SessionRevision;
        showingAssist=true;
        try{
            DesktopSkydive.Show(this,authorized,enterpriseLanguageIndex==1);
        }finally{showingAssist=false;}
    }


}

// Bind the operation to the selected window's UI Automation element. Never inject
// global mouse or keyboard input, even if the foreground changes during dispatch.
internal static class VisionWindowActions {
    [StructLayout(LayoutKind.Sequential)]
    struct NativePoint { public int X,Y; }
    [StructLayout(LayoutKind.Sequential)]
    struct ClientRect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct GuiThreadInfo {
        public int Size,Flags;
        public IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;
        public ClientRect CaretBounds;
    }
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiThreadInfo info);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window,ref NativePoint point);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out ClientRect bounds);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPhysicalPoint(NativePoint point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flag);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);

    internal static IntPtr FocusedControl(IntPtr window){
        int pid;
        uint thread=GetWindowThreadProcessId(window,out pid);
        var info=new GuiThreadInfo{Size=Marshal.SizeOf(typeof(GuiThreadInfo))};
        if(thread==0||!GetGUIThreadInfo(thread,ref info)||info.Focus==IntPtr.Zero||
           GetAncestor(info.Focus,2)!=window)return IntPtr.Zero;
        return info.Focus;
    }

    static InvalidOperationException Changed(){
        return new InvalidOperationException("窗口、焦点或控件已变化，请重新查看画面。");
    }

    static Point HitPoint(VisionWindowCapture.Target target,int x,int y){
        ClientRect bounds;
        var point=new NativePoint{X=x,Y=y};
        if(!VisionWindowCapture.IsCurrent(target)||
           !EnterpriseWindowCapture.Active(target.Window,target.Process,target.Started)||
           !IsWindowEnabled(target.Window)||!GetClientRect(target.Window,out bounds)||
           bounds.Right!=target.Width||bounds.Bottom!=target.Height||
           x<0||y<0||x>=bounds.Right||y>=bounds.Bottom||
           !ClientToScreen(target.Window,ref point))throw Changed();
        var hit=WindowFromPhysicalPoint(point);
        int pid;
        if(hit==IntPtr.Zero||GetAncestor(hit,2)!=target.Window||!IsWindowEnabled(hit)||
           GetWindowThreadProcessId(hit,out pid)==0||pid!=target.Process)throw Changed();
        return new Point(point.X,point.Y);
    }

    static Action ActionFor(AutomationElement element,string type,string text,CancellationToken cancellation){
        object pattern;
        if(type=="click"){
            if(element.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))
                return ((InvokePattern)pattern).Invoke;
            if(element.TryGetCurrentPattern(TogglePattern.Pattern,out pattern))
                return ((TogglePattern)pattern).Toggle;
            if(element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern))
                return ((SelectionItemPattern)pattern).Select;
            if(element.Current.ControlType==ControlType.Edit&&element.Current.IsKeyboardFocusable)
                return element.SetFocus;
        }else if(type=="scroll_up"||type=="scroll_down"){
            if(element.TryGetCurrentPattern(ScrollPattern.Pattern,out pattern)){
                var scroll=(ScrollPattern)pattern;
                if(scroll.Current.VerticallyScrollable)
                    return ()=>scroll.Scroll(ScrollAmount.NoAmount,type=="scroll_up"?
                        ScrollAmount.LargeDecrement:ScrollAmount.LargeIncrement);
            }
        }else if(type=="type"&&element.Current.ControlType==ControlType.Edit&&
            element.Current.HasKeyboardFocus&&element.TryGetCurrentPattern(ValuePattern.Pattern,out pattern)){
            var input=(ValuePattern)pattern;
            if(input.Current.IsReadOnly||String.IsNullOrEmpty(text)||text.Any(Char.IsControl))throw Changed();
            string previous=input.Current.Value;
            string updated=text;
            TextPatternRange originalSelection=null;
            TextPattern document=null;
            if(!String.IsNullOrEmpty(previous)){
                // Preserve unselected text. Unsupported selection providers must
                // never fall back to overwriting an existing document.
                if(!element.TryGetCurrentPattern(TextPattern.Pattern,out pattern))throw Changed();
                document=(TextPattern)pattern;
                var selection=document.GetSelection();
                if(selection.Length!=1)throw Changed();
                originalSelection=selection[0];
                var prefix=document.DocumentRange;
                var suffix=document.DocumentRange;
                prefix.MoveEndpointByRange(TextPatternRangeEndpoint.End,selection[0],TextPatternRangeEndpoint.Start);
                suffix.MoveEndpointByRange(TextPatternRangeEndpoint.Start,selection[0],TextPatternRangeEndpoint.End);
                string left=prefix.GetText(-1),right=suffix.GetText(-1);
                if(left+selection[0].GetText(-1)+right!=previous)throw Changed();
                updated=left+text+right;
            }
            return ()=>{
                if(!element.Current.HasKeyboardFocus||input.Current.Value!=previous)throw Changed();
                if(document!=null){
                    var current=document.GetSelection();
                    if(current.Length!=1||!current[0].Compare(originalSelection))throw Changed();
                }
                cancellation.ThrowIfCancellationRequested();
                input.SetValue(updated);
            };
        }
        return null;
    }

    internal static void Execute(VisionWindowCapture.Target target,string type,int x,int y,string text){
        Execute(target,type,x,y,text,CancellationToken.None);
    }

    internal static void Execute(VisionWindowCapture.Target target,string type,int x,int y,string text,
                                 CancellationToken cancellation){
        cancellation.ThrowIfCancellationRequested();
        if(target==null)throw Changed();
        var previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
        if(previous==IntPtr.Zero)throw Changed();
        try{
            var point=HitPoint(target,x,y);
            var focus=FocusedControl(target.Window);
            if(focus!=target.CapturedFocus||(type=="type"&&focus==IntPtr.Zero))throw Changed();
            var root=AutomationElement.FromHandle(target.Window);
            var hit=AutomationElement.FromPoint(point);
            Action action=null;
            for(var item=hit;item!=null;item=TreeWalker.RawViewWalker.GetParent(item)){
                cancellation.ThrowIfCancellationRequested();
                var info=item.Current;
                if(info.ProcessId!=target.Process||info.IsPassword||info.IsOffscreen||!info.IsEnabled)
                    throw Changed();
                if(action==null&&info.BoundingRectangle.Contains(point))action=ActionFor(item,type,text,cancellation);
                if(!Automation.Compare(root,item))continue;
                if(action==null)throw new InvalidOperationException("此控件不支持所选操作。");
                if(!Automation.Compare(hit,AutomationElement.FromPoint(point))||
                   !point.Equals(HitPoint(target,x,y))||focus!=FocusedControl(target.Window))throw Changed();
                cancellation.ThrowIfCancellationRequested();
                action();
                return;
            }
            throw Changed();
        }finally{SetThreadDpiAwarenessContext(previous);}
    }
}
