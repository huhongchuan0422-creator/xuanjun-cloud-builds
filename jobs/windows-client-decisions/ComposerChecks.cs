// Only the UI binding and handler below come from EnterpriseClient.cs.
// A test owner raises the activation event. No desktop focus is requested.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;

sealed class OfflineComposer {
    // A new empty conversation can be hidden from the active history list. Refresh
    // a disabled composer in place on return, without recreating or sending the draft.
    static void BindWaitingComposer(Window owner,TextBox entry,Button send,
        Func<bool> current,Func<Task<bool>> readAvailability,Action granted){
        bool pending=false,closed=false;
        long foreground=0;
        Func<bool> eligible=()=>!closed&&entry.IsLoaded&&entry.IsVisible&&
            send.IsLoaded&&!send.IsEnabled&&current();
        EventHandler activated=null;
        EventHandler deactivated=(s,e)=>{foreground++;};
        System.Windows.Input.KeyboardFocusChangedEventHandler focused=null;
        RoutedEventHandler unloaded=null;
        Action detach=()=>{
            if(closed)return;
            closed=true;
            owner.Activated-=activated;
            owner.Deactivated-=deactivated;
            entry.GotKeyboardFocus-=focused;
            entry.Unloaded-=unloaded;
        };
        Func<Task> recheck=async ()=>{
            if(pending||!eligible())return;
            pending=true;
            try{
                while(eligible()){
                    long start=foreground;
                    bool allowed;
                    try{allowed=await readAvailability();}
                    catch(Exception){allowed=false;}
                    if(!eligible())return;
                    // A user leaving and returning while a lookup is pending needs
                    // one new result for the latest visit. Never reuse the old one.
                    if(start!=foreground)continue;
                    if(allowed){detach();granted();}
                    return;
                }
            }finally{pending=false;}
        };
        activated=async(s,e)=>{await recheck();};
        focused=async(s,e)=>{await recheck();};
        unloaded=(s,e)=>detach();
        entry.Unloaded+=unloaded;
        owner.Activated+=activated;
        owner.Deactivated+=deactivated;
        entry.GotKeyboardFocus+=focused;
    }

    sealed class Owner : Window {
        internal void Returned(){OnActivated(EventArgs.Empty);}
        internal void Away(){OnDeactivated(EventArgs.Empty);}
    }
    sealed class State {
        public string chat="scope-a";
        public bool aiAvailable,external,groupChat;
        public bool localContent=true;
        public long seq=12;
    }
    sealed class Reader {
        internal TaskCompletionSource<State> pending;
        internal int reads;
        internal Task<State> Send(object query) {
            var p=query.GetType();
            Need(p.GetProperties().Length==3&&
                "chat_open".Equals(p.GetProperty("action").GetValue(query,null))&&
                "scope-a".Equals(p.GetProperty("chat").GetValue(query,null))&&
                (long)p.GetProperty("after").GetValue(query,null)==12L,"Only metadata after the last known message");
            ++reads;
            pending=new TaskCompletionSource<State>();
            return pending.Task;
        }
    }
    readonly Reader enterprise=new Reader();
    readonly List<State> messages=new List<State>{new State()};
    readonly Dictionary<string,int> enterpriseOptimizationViews=new Dictionary<string,int>();
    readonly TextBox entry=new TextBox{Text="unsent draft",CaretIndex=3};
    readonly Button send=new Button{Content="Send"};
    readonly Button mic=new Button();
    readonly State account=new State();
    readonly Owner owner;
    readonly string target="scope-a";
    string activeChat="scope-a";
    bool IsActive=true,active=true,aiAvailable=false;
    Action startInput,stopInput;
    bool routeCurrent(){return active;}
    Action BindDictation(TextBox input,Button toggle,Button action,Action stopped,Func<string,bool> command,Action started){
        // Provide busy/idle notifications only. No audio or recognition.
        startInput=started;stopInput=stopped;return stopped;
    }
    OfflineComposer(Owner window,bool guest=false,bool external=false,bool groupChat=false,object section=null,bool available=false,bool local=true){
        owner=window;
        var layout=new StackPanel();layout.Children.Add(entry);layout.Children.Add(send);
        owner.Content=layout;owner.UpdateLayout();Pump();
        account.localContent=local;
        aiAvailable=available;
        send.IsEnabled=aiAvailable||groupChat;
        bool dictating=false;
        var stopDictation=BindDictation(entry,mic,send,()=>dictating=false,null,()=>dictating=true);
        if(!aiAvailable&&!groupChat&&!guest&&!external&&section==null&&account.localContent){
            var lastSeen=messages.Count==0?0L:messages[messages.Count-1].seq;
            BindWaitingComposer(owner,entry,send,
                ()=>IsActive&&!aiAvailable&&!dictating&&routeCurrent()&&activeChat==target&&
                    account!=null&&account.localContent&&!enterpriseOptimizationViews.ContainsKey(target),
                async ()=>{
                    var latest=await enterprise.Send(new{action="chat_open",chat=target,after=lastSeen});
                    return latest!=null&&latest.chat==target&&!latest.external&&!latest.groupChat&&latest.aiAvailable;
                },
                ()=>{aiAvailable=true;send.IsEnabled=true;});
        }
    }
    static int count;
    static void Need(bool result,string msg){if(!result)throw new Exception(msg);count++;}
    static void Pump(){Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));}
    void CheckDraft(){Need(entry.Text=="unsent draft"&&entry.CaretIndex==3,"Input or selection changed");}
    void FocusInput(){
        entry.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice,0,null,entry){
            RoutedEvent=Keyboard.GotKeyboardFocusEvent});
    }
    void Return(){owner.Returned();Pump();}
    void Answer(State value){enterprise.pending.SetResult(value);Pump();}
    [STAThread] static int Main(){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 21;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var w=new Owner{Width=400,Height=150,ShowInTaskbar=false,ShowActivated=false};
        w.Show();
        try{
            var c=new OfflineComposer(w);
            Need(!c.send.IsEnabled&&c.enterprise.reads==0,"unexpected request at mount");
            c.Return();c.FocusInput();c.Return();
            Need(c.enterprise.reads==1&&!c.send.IsEnabled,"busy reentry");
            c.Answer(new State());
            Need(!c.send.IsEnabled,"disabled grant");
            c.FocusInput();c.Answer(new State{aiAvailable=true,chat="scope-b"});
            Need(!c.send.IsEnabled,"cross-room response");
            c.FocusInput();c.Answer(new State{aiAvailable=true,groupChat=true});
            Need(!c.send.IsEnabled,"group transition");
            c.Return();c.Answer(new State{aiAvailable=true,external=true});
            Need(!c.send.IsEnabled,"guest transition");
            c.Return();c.enterprise.pending.SetException(new InvalidOperationException("offline"));Pump();
            Need(!c.send.IsEnabled,"offline");
            c.startInput();c.Return();Need(c.enterprise.reads==5,"input busy");c.stopInput();
            c.Return();c.Answer(new State{aiAvailable=true});c.CheckDraft();
            Need(c.send.IsEnabled&&c.aiAvailable,"confirmed available");
            c.Return();c.FocusInput();Need(c.enterprise.reads==6,"successful handoff should unbind");
            c=new OfflineComposer(w);
            c.Return();
            w.Away();c.Return();w.Away();c.Return();
            Need(c.enterprise.reads==1,"no concurrent rechecks on repeated window switches");
            c.Answer(new State{aiAvailable=true});
            Need(!c.send.IsEnabled&&c.enterprise.reads==2,"old foreground result must not enable");
            c.Answer(new State());
            Need(!c.send.IsEnabled&&c.enterprise.reads==2,"latest rejected result wins");
            c.FocusInput();c.enterprise.pending.SetException(new TimeoutException());Pump();
            Need(!c.send.IsEnabled&&c.enterprise.reads==3,"timeout must not enable or loop");
            c.Return();
            w.Away();c.IsActive=false;c.Answer(new State{aiAvailable=true});
            Need(!c.send.IsEnabled&&c.enterprise.reads==4,"no reads in background");
            c.IsActive=true;c.Return();c.Answer(new State{aiAvailable=true});
            Need(c.send.IsEnabled&&c.enterprise.reads==5,"subsequent activation");
            c.CheckDraft();
            foreach(var invalidate in new Action<OfflineComposer>[]{
                x=>x.active=false,x=>x.activeChat="scope-b",x=>x.IsActive=false,
                x=>x.startInput(),x=>x.account.localContent=false,
                x=>x.enterpriseOptimizationViews.Add("scope-a",1),x=>{w.Content=null;Pump();}}){
                c=new OfflineComposer(w);c.Return();invalidate(c);
                c.Answer(new State{aiAvailable=true});
                Need(!c.send.IsEnabled&&!c.aiAvailable,"stale completion");c.CheckDraft();
            }
            foreach(var factory in new Func<OfflineComposer>[]{
                ()=>new OfflineComposer(w,guest:true),()=>new OfflineComposer(w,external:true),
                ()=>new OfflineComposer(w,groupChat:true),()=>new OfflineComposer(w,section:new object()),
                ()=>new OfflineComposer(w,available:true),()=>new OfflineComposer(w,local:false)}){
                c=factory();bool before=c.send.IsEnabled;c.Return();c.FocusInput();
                Need(before==c.send.IsEnabled&&c.enterprise.reads==0,"unrelated route");
            }
            Console.WriteLine("COMPOSER_CHECKS "+count);
            return 0;
        }finally{w.Close();app.Shutdown();}
    }
}
