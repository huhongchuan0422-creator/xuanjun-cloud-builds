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
            DesktopSkydive.Show(this,authorized,enterpriseLanguageIndex==1);
        }finally{showingAssist=false;}
    }


}
