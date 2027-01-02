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
            DesktopSkydive.Show(this,authorized,enterpriseLanguageIndex==1,()=>{
                if(authorized())ShowBackupScreen(chat);
            });
        }finally{showingAssist=false;}
    }

    void ShowBackupScreen(string chat){
        StopEnterpriseScreen();
        var page=AccountPage("看屏协助");
        var targets=new AssistFocus();
        var status=EnterpriseLabel("等待授权。",BodySize);status.TextWrapping=TextWrapping.Wrap;
        int revision=enterprise.SessionRevision;
        var sessionAccount=account;
        var preview=enterprisePreview=new Image{Visibility=Visibility.Collapsed,MaxHeight=320,
            Stretch=System.Windows.Media.Stretch.Uniform,IsHitTestVisible=false};
        bool granted=false,operate=false;
        var actions=new WrapPanel();
        var view=Btn("仅授权看屏",()=>{});
        var control=EnterprisePrimary("授权看屏并控制电脑",()=>{});
        targets.Downgrade=()=>{
            operate=false;control.Content="授权看屏并控制电脑";
            status.Text="已暂停";
        };
        targets.ShowGrant=()=>status.Text=screenConsent.ControlGranted?"已允许操作，执行前需确认":"仅看屏";
        var stop=Btn("停止并撤销",()=>{});
        actions.Children.Add(view);actions.Children.Add(control);actions.Children.Add(stop);
        page.Children.Add(actions);page.Children.Add(status);
        var timer=screenNoticeTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        Func<bool> current=()=>timer==screenNoticeTimer&&page.IsLoaded&&activeChat==chat&&
            revision==enterprise.SessionRevision&&sessionAccount!=null&&sessionAccount.localContent&&ReferenceEquals(sessionAccount,account);
        Action<EnterpriseScreenTarget> bind=next=>{
            ReleaseEnterpriseFrame();screenConsent.Stop();targets.SelectedItem=next;
            if(next!=null&&granted){
                screenConsent.Select(chat,next.Window,next.Process,next.Started);
                screenConsent.GrantView();
                if(operate)screenConsent.GrantControl();
            }
            if(targets.Changed!=null)targets.Changed();
        };
        Action<bool> grant=act=>{
            if(!current())return;
            granted=true;operate=act;targets.Paused=false;
            control.Content=act?"撤销控制，仅看屏":"授权看屏并控制电脑";
            status.Text="等待前台应用。";
            bind(targets.SelectedItem);
        };
        view.Click+=(s,e)=>grant(false);
        control.Click+=(s,e)=>grant(!operate);
        stop.Click+=(s,e)=>{
            granted=operate=targets.Paused=false;bind(null);
            status.Text="已停止并撤销。";control.Content="授权看屏并控制电脑";
        };
        endScreenCommands=BindScreenCommands(page,chat,targets,stop,actions,current);
        page.Children.Add(preview);
        page.Unloaded+=(s,e)=>{if(timer==screenNoticeTimer)StopEnterpriseScreen();};
        bool reading=false;
        var nextPreview=DateTime.MinValue;
        int ownId=Process.GetCurrentProcess().Id;
        timer.Tick+=async(sender,args)=>{
            if(!current()){if(timer==screenNoticeTimer)StopEnterpriseScreen();return;}
            if(!granted||targets.Paused)return;
            var front=GetForegroundWindow();
            int pid;
            if(front==IntPtr.Zero||GetWindowThreadProcessId(front,out pid)==0){
                if(targets.SelectedItem!=null)bind(null);
                return;
            }
            var selected=targets.SelectedItem;
            if(pid==ownId){
                if(selected!=null&&!FreefallWindowBridge.Matches(selected.Window,selected.Process,selected.Started)){
                    bind(null);status.Text="应用已关闭，切到其他应用即可继续。";
                }
                return;
            }
            if(selected==null||front!=selected.Window||pid!=selected.Process||selected.Started!=ProcessStart(pid)){
                if(selected!=null)bind(null);
                long stamp=ProcessStart(pid);
                if(stamp==0||!FreefallWindowBridge.Active(front,pid,stamp)){
                    status.Text="当前画面不可读取，请切回普通应用。";return;
                }
                var caption=new StringBuilder(256);GetWindowText(front,caption,caption.Capacity);
                selected=new EnterpriseScreenTarget{Window=front,Process=pid,Started=stamp,Title=caption.ToString()};
                bind(selected);
                nextPreview=DateTime.MinValue;
            }
            if(reading||!screenConsent.ViewGranted||DateTime.UtcNow<nextPreview)return;
            if(enterpriseViewer==null)enterpriseViewer=new FreefallWindowBridge(System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(typeof(Workspace).Assembly.Location),
#if UNIFIED
                "local-ai",
#endif
                "freefall","freefall-view.exe"));
            var viewer=enterpriseViewer;
            if(screenPreviewLifetime==null)screenPreviewLifetime=new System.Threading.CancellationTokenSource();
            var token=screenPreviewLifetime.Token;
            reading=true;
            try{
                var safe=await System.Threading.Tasks.Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(front,pid,token));
                if(token.IsCancellationRequested||!current()||targets.SelectedItem!=selected)return;
                var frame=safe?await viewer.CaptureAsync(front,pid,selected.Started):null;
                if(token.IsCancellationRequested||!current()||viewer!=enterpriseViewer||targets.SelectedItem!=selected||!screenConsent.ViewGranted)return;
                var desktop=frame==null?null:await EnterpriseWindowCapture.LocalDesktopAsync(front,pid,selected.Started,token);
                if(token.IsCancellationRequested||!current()||viewer!=enterpriseViewer||targets.SelectedItem!=selected||!screenConsent.ViewGranted)return;
                if(!FreefallWindowBridge.Active(front,pid,selected.Started))return;
                nextPreview=DateTime.UtcNow.AddSeconds(1);
                preview.Source=desktop??frame;preview.Visibility=frame==null?Visibility.Collapsed:Visibility.Visible;
                status.Text=frame==null?"暂未取得画面，切到普通应用后重试。":
                    (screenConsent.ControlGranted?"已允许操作，执行前需确认 · ":"仅看屏 · ")+(desktop==null?"仅当前窗口 · ":"全屏 · ")+selected.Title;
            }catch(Exception){if(current()&&viewer==enterpriseViewer){
                ReleaseEnterpriseFrame();status.Text="无法读取当前应用。";
            }}finally{reading=false;}
        };
        timer.Start();
    }

    static long ProcessStart(int pid){
        try{
            using(var process=Process.GetProcessById(pid))return process.StartTime.ToUniversalTime().Ticks;
        }catch(ArgumentException){}
        catch(InvalidOperationException){}
        catch(System.ComponentModel.Win32Exception){}
        return 0;
    }
}
