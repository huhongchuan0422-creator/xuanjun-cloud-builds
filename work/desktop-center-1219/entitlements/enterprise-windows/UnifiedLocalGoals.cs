using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GoalFields=System.Collections.Generic.Dictionary<string,object>;

partial class Workspace {
    // Fold only the command letters. The rest may be a path or a verbatim multiline draft.
    static string GoalVerb(string input,out string args){
        args="";
        var match=Regex.Match(input,@"^\s*[/／]([^\s]*)(?:(?:\r\n|\s)([\s\S]*))?\z");
        if(!match.Success)return null;
        string token=match.Groups[1].Value;
        if(token.IndexOfAny(new[]{'.','/','\\','?'})>=0)return null;
        string rest=match.Groups[2].Value;
        if(token.Length==0&&rest.Length!=0)return null;
        token=Regex.Replace(token,"[Ａ-Ｚａ-ｚ]",m=>((char)(m.Value[0]-0xfee0)).ToString()).ToLowerInvariant();
        var reference=Regex.Match(token,@"^(g|goal|swarm)(#[0-9]+)$");
        if(reference.Success){
            args=reference.Groups[2].Value+input.Substring(match.Groups[1].Index+match.Groups[1].Length);
            return reference.Groups[1].Value;
        }
        args=rest;
        return token;
    }

    bool HandleGoalShortcut(string original){
        string args;
        string verb=GoalVerb(original,out args);
        if(verb==null)return false;
        if(verb!=""&&verb!="g"&&verb!="goal"&&verb!="swarm"){
            chatHint.Text="未识别此操作。可用 /goal、/g 和 /swarm。草稿已保留，未发送。";
            return true;
        }
        if(!CustomerChatActive(session,chatThread)||String.IsNullOrEmpty(session.Id)){
            chatHint.Text="请在通用版个人对话中使用本机任务。草稿已保留，未发送。";
            return true;
        }
        if(!thinking&&!chatThread.Unified.Busy&&closeAccountDialog==null)
            new GoalPanel(this).Open(verb,args);
        return true;
    }

    sealed class LocalGoal {
        public int Number;
        public string Title,Width,Stage,OriginThread;
        public string[] Steps;
        public List<string> History=new List<string>();
        public List<GoalChild> Children=new List<GoalChild>();
    }

    sealed class GoalChild {
        public string Body,Request,Target,Receipt,ProviderRequest,Actual,Answer,Status;
        public DateTime? DispatchStartedUtc;
        public long[] Usage;
        public long? ReportedTotal;
        internal bool HasUsage {get{return Usage!=null||ReportedTotal.HasValue;}}
        public decimal Total(){return Usage==null?(ReportedTotal??0):Usage.Sum(x=>(decimal)x);}
    }

    sealed class GoalPanel {
        readonly Workspace app;
        readonly CenterSession owner;
        readonly ChatThread thread;
        readonly string user,path;
        readonly byte[] scope;
        readonly Border shade=new Border{Background=Ink("#40000000"),Name="LocalGoals"};
        readonly StackPanel content=new StackPanel();
        readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        readonly TextBlock note=Text("");
        readonly WrapPanel buttons=new WrapPanel();
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        List<LocalGoal> jobs;
        FileStream lease;
        CancellationTokenSource running;
        LocalGoal runningJob;
        string unsentReason;
        bool stopped,failed;

        internal GoalPanel(Workspace app){
            this.app=app;owner=app.session;thread=app.chatThread;user=owner.Id;
            scope=Encoding.UTF8.GetBytes("Xuanjun/customer-goals/v1/"+user);
            using(var hash=SHA256.Create())path=Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "XuanjunU1","Goals",BitConverter.ToString(hash.ComputeHash(scope))+".bin");
        }
        bool Current(){
            return lease!=null&&owner.Id==user&&app.chatThread==thread&&app.CustomerChatActive(owner,thread)&&
                app.currentView==app.labels["assistant"]&&app.layers.Children.Contains(shade);
        }
        internal void Open(string verb,string args){
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // One owner and one local writer, including across running Windows instances.
                lease=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
                if(File.Exists(path)){
                    var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),scope,DataProtectionScope.CurrentUser);
                    try{jobs=json.Deserialize<List<LocalGoal>>(Encoding.UTF8.GetString(bytes));}
                    finally{Array.Clear(bytes,0,bytes.Length);}
                }else jobs=new List<LocalGoal>();
                if(jobs==null)throw new InvalidDataException();
            }catch(Exception){
                if(lease!=null)lease.Dispose();
                app.chatHint.Text="无法打开本机任务。请检查是否已在其他窗口打开。未发送，草稿已保留。";
                return;
            }
            var box=new DockPanel();
            var header=new DockPanel();
            var close=Btn("关闭",app.DismissAccountDialog);close.Name="GoalsClose";
            Add(header,close,Dock.Right);header.Children.Add(Text("本人本机任务 · 目标与蜂群",20,true));
            Add(box,header,Dock.Top);
            Add(box,buttons,Dock.Bottom);note.Name="GoalsNote";Add(box,note,Dock.Bottom);
            scroll.Content=content;box.Children.Add(scroll);
            shade.Child=new Border{Child=box,Background=Ink("#ffffff"),CornerRadius=new CornerRadius(14),
                MaxWidth=670,MaxHeight=Math.Max(200,app.ActualHeight-45),Margin=new Thickness(16),
                VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(18,14,18,16)};
            app.closeAccountDialog=()=>{
                stopped=true;
                if(running!=null){
                    if(runningJob.Stage=="正在执行"&&Current()){
                        Log(runningJob,"已暂停");Save();
                    }
                    running.Cancel();
                }
                lease.Dispose();lease=null;
                app.layers.Children.Remove(shade);app.layers.Children[0].IsEnabled=true;app.closeAccountDialog=null;
                if(owner==app.session&&thread==app.chatThread&&app.draft.IsVisible)app.draft.Focus();
            };
            KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
            shade.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;app.DismissAccountDialog();}};
            app.layers.Children[0].IsEnabled=false;app.layers.Children.Add(shade);
            close.Focus();
            if(verb==""){Home();return;}
            bool swarm=verb=="swarm";
            var parent=Regex.Match(args,@"^#([0-9]+)(?:\r\n|\s|\z)");
            LocalGoal job=null;
            if(swarm&&parent.Success){
                int id;
                if(Int32.TryParse(parent.Groups[1].Value,out id))job=jobs.FirstOrDefault(x=>x.Number==id);
                if(job==null){Home();note.Text="未找到本人的这项任务。请核对编号，草稿已保留。";return;}
                args=args.Substring(parent.Length);
            }
            string width="";
            var n=Regex.Match(args,@"^([0-9]+)路(?:\r\n|\s|\z)");
            if(swarm&&n.Success){width=n.Groups[1].Value;args=args.Substring(n.Length);}
            if(job!=null)Detail(job,args,width);
            else if(swarm&&jobs.Count!=0)Home(args,width);
            else Create(swarm,args,width);
        }

        bool Save(){
            if(failed||!Current())return false;
            try{
                var bytes=Encoding.UTF8.GetBytes(json.Serialize(jobs));
                string temp=path+"."+Guid.NewGuid().ToString("N");
                try{
                    var data=ProtectedData.Protect(bytes,scope,DataProtectionScope.CurrentUser);
                    using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        file.Write(data,0,data.Length);file.Flush(true);
                    }
                    if(File.Exists(path))File.Replace(temp,path,null);
                    else File.Move(temp,path);
                }finally{Array.Clear(bytes,0,bytes.Length);if(File.Exists(temp))File.Delete(temp);}
                return true;
            }catch(Exception){
                failed=stopped=true;buttons.IsEnabled=false;
                note.Text="本机任务记录未能保存。已停止新派发，请核对已发请求。";
                return false;
            }
        }
        void Reset(){
            content.Children.Clear();buttons.Children.Clear();note.Text="";scroll.ScrollToTop();
        }
        void ActionButton(string title,string name,Action action,bool primary=false,Panel target=null){
            Button b=null;
            Action click=()=>{if(b.IsLoaded&&b.IsEnabled&&Current()&&!failed)action();};
            b=primary?app.Primary(title,click):Btn(title,click);
            b.Name=name;
            (target??buttons).Children.Add(b);
        }
        TextBox Field(string label,string name,string value,bool multi=false,Panel target=null){
            var panel=target??content;
            panel.Children.Add(Text(label));
            var field=new TextBox{Name=name,Text=value,AcceptsReturn=multi,TextWrapping=TextWrapping.Wrap,
                Padding=new Thickness(6),Margin=new Thickness(4),MinHeight=multi?68:32,MaxHeight=155,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            System.Windows.Automation.AutomationProperties.SetName(field,label);
            panel.Children.Add(field);
            return field;
        }
        static string[] Lines(string text){return Regex.Split(text,@"\r\n|\r|\n");}
        static void Log(LocalGoal job,string stage){
            job.Stage=stage;job.History.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+stage);
        }
        void Home(string args=null,string width=""){
            Reset();
            content.Children.Add(Text("/goal 或 /g 新建目标，换行填写步骤。/swarm 2路 后每行一项，可用 /swarm #任务号 续办。"));
            content.Children.Add(Text("任务及记录仅保存在此电脑的当前账号下。确认前不会调用模型。"));
            var conversationCalls=jobs.Where(job=>job.OriginThread==thread.Id.ToString("N"))
                .SelectMany(job=>job.Children).Where(child=>child.Request!=null).ToArray();
            if(conversationCalls.Length>0)
                content.Children.Add(Text("当前对话任务执行"+UsageSummary(conversationCalls),15,true));
            if(args!=null)content.Children.Add(Text("选择已有任务或新建父任务。待加入的子任务仍需确认。",15,true));
            foreach(var job in jobs.AsEnumerable().Reverse()){
                if(args!=null&&(job.Stage=="已完成"||job.Stage=="已取消"))continue;
                var entry=new StackPanel();content.Children.Add(entry);
                entry.Children.Add(Text("#"+job.Number+" · "+job.Stage+" · "+job.Title,14,true));
                ActionButton("打开任务","GoalOpen"+job.Number,()=>Detail(job,args??"",width),false,entry);
            }
            if(args==null)ActionButton("新建目标","GoalNew",()=>Create(false,"",""));
            ActionButton("新建蜂群任务","GoalSwarm",()=>Create(true,args??"",width),true);
        }
        void Create(bool swarm,string args,string width){
            Reset();
            var lines=Lines(args);
            var title=Field("目标","GoalTitle",lines[0]);
            var steps=Field(swarm?"子任务草稿，每行一项":"步骤，每行一项","GoalSteps",
                swarm||lines.Length==1?args:String.Join(Environment.NewLine,lines.Skip(1)),true);
            var lanes=Field("并发数，留空按所选项数执行","GoalWidth",width);
            content.Children.Add(Text("只在本机创建，领取后逐项确认发送内容。聊天记录、附件和目标名称不会自动发送。"));
            if(swarm&&width==""&&Regex.IsMatch(args,@"^[0-9]+(?:\s|\z)"))
                note.Text="开头的数字已作为正文保留。指定并发数可写「2路」。";
            ActionButton("返回任务","GoalHome",()=>Home());
            ActionButton("确认创建","GoalCreate",()=>{
                var plan=Lines(steps.Text);
                int bad=Array.FindIndex(plan,String.IsNullOrWhiteSpace);
                int count;
                if(String.IsNullOrWhiteSpace(title.Text)){note.Text="请填写目标。";return;}
                if(bad>=0){note.Text="第 "+(bad+1)+" 行步骤为空，请补写或自行移除空行。";return;}
                if(lanes.Text!=""&&(!Int32.TryParse(lanes.Text,out count)||count<1)){
                    note.Text="并发数须为正整数。";return;
                }
                var job=new LocalGoal{Number=jobs.Count+1,Title=title.Text,Steps=plan,Width=lanes.Text,
                    OriginThread=thread.Id.ToString("N")};
                foreach(var line in plan)job.Children.Add(new GoalChild{Body=line});
                Log(job,"待领取");jobs.Add(job);
                if(Save())Detail(job);
            },true);
        }

        sealed class Pick {
            internal GoalChild Item;
            internal TextBox Body;
            internal ComboBox Choice;
            internal CheckBox Stream;
            internal CustomerModelSettings Settings;
            internal string Text;
            internal bool Streaming;
        }
        static string Target(CustomerModelSettings settings){
            return settings.Protocol+" · "+settings.Model+" · "+CustomerModelEndpoint(settings.Endpoint).GetLeftPart(UriPartial.Path);
        }
        CustomerModelSettings FreeGoalProfile(CustomerChatSelection selected){
            if(selected==null||!IsFreeEndpoint(selected.Endpoint)||selected.CatalogSource==null||
               !selected.CatalogSource.StartsWith(FreeBinding,StringComparison.Ordinal))return null;
            var saved=ReadSelectedProfile(user,selected);
            return saved!=null&&IsFreeProfile(saved)&&saved.Endpoint==selected.Endpoint&&
                saved.Protocol==selected.Protocol&&saved.Model==selected.Model&&
                CustomerChatProfileKey(saved)==selected.Credential?saved:null;
        }
        List<CustomerModelSettings> Profiles(CustomerChatSelection selected){
            var profiles=new List<CustomerModelSettings>();
            if(selected!=null&&IsFreeEndpoint(selected.Endpoint)){
                try{
                    var free=FreeGoalProfile(selected);
                    if(free!=null)profiles.Add(free);
                }catch(Exception ex){if(!CustomerDraftStorageError(ex)&&!(ex is InvalidDataException))throw;}
                return profiles;
            }
            // A catalogue choice may differ from the connection's saved default.
            if(selected!=null&&selected.CatalogSource!=null){
                try{
                    var active=ReadSelectedProfile(user,selected);
                    if(active!=null&&!IsFreeEndpoint(active.Endpoint)&&active.Model==selected.Model&&
                       active.Protocol==selected.Protocol&&active.Endpoint==selected.Endpoint&&
                       CustomerChatProfileKey(active)==selected.Credential)profiles.Add(active);
                }catch(Exception ex){if(!CustomerDraftStorageError(ex)&&!(ex is InvalidDataException))throw;}
            }
            foreach(var slot in new[]{null,CustomerMessages,CustomerGenerateContent}){
                try{
                    var value=ReadCustomerProfile(user,slot);
                    if(value!=null&&!IsFreeEndpoint(value.Endpoint)&&(slot!=CustomerMessages||value.MaxOutputTokens.HasValue)&&
                       !profiles.Any(p=>CustomerDraftBinding(p)==CustomerDraftBinding(value)))profiles.Add(value);
                }catch(Exception ex){if(!CustomerDraftStorageError(ex)&&!(ex is InvalidDataException))throw;}
            }
            return profiles;
        }
        static string Summary(LocalGoal job){
            var sent=job.Children.Where(x=>x.Request!=null).ToArray();
            int done=sent.Count(x=>x.Answer!=null);
            return "完成 "+done+"/"+job.Children.Count+" · 未派发 "+(job.Children.Count-sent.Length)+UsageSummary(sent);
        }
        static string UsageSummary(GoalChild[] sent){
            int known=sent.Count(x=>x.HasUsage);
            string total=known==0?"":(known==sent.Length?" · 合计 ":" · 已知小计 ")+sent.Sum(x=>x.Total())+" Token";
            return total+(known==sent.Length?"":" · "+(sent.Length-known)+" 项用量待核");
        }
        void ShowChild(GoalChild item,Panel parent){
            var u=item.Usage;
            string meter=u==null?(item.ReportedTotal.HasValue?"合计 "+item.ReportedTotal+" Token":"用量待核"):
                "Token 输入 "+u[0]+"，输出 "+u[1]+
                (u[2]==0?"":"，思考 "+u[2])+(u[3]==0?"":"，工具提示 "+u[3])+"，合计 "+item.Total();
            parent.Children.Add(Text(item.Body+"\n"+item.Target+"\n原请求 "+item.Request+
                (item.Receipt==null?"":"\n厂商回执 "+item.Receipt)+
                (item.ProviderRequest==null?"":"\n用量核对请求号 "+item.ProviderRequest)+
                (item.Actual==null?"":" · 实际型号 "+item.Actual)+"\n"+item.Status+" "+meter));
            if(item.Answer!=null)parent.Children.Add(Text(item.Answer,14,true));
        }
        void Detail(LocalGoal job,string args="",string width=""){
            Reset();
            content.Children.Add(Text("#"+job.Number+" · "+job.Title,16,true));
            content.Children.Add(Text(String.IsNullOrEmpty(job.OriginThread)?"发起对话未记录":
                job.OriginThread==thread.Id.ToString("N")?"从当前对话发起":"从本账号的其他对话发起"));
            content.Children.Add(Text("原计划\n"+String.Join("\n",job.Steps)));
            content.Children.Add(Text(String.Join("  ·  ",job.History)));
            content.Children.Add(Text(Summary(job),15,true));
            bool editable=job.Stage=="正在执行";
            ActionButton("任务列表","GoalHome",()=>Home());
            if(job.Stage=="待领取"||job.Stage=="已暂停"){
                ActionButton(job.Stage=="待领取"?"本人领取":"继续未发项","GoalClaim",()=>{
                    Log(job,"正在执行");if(Save())Detail(job,args,width);
                },true);
            }
            if(editable)ActionButton("暂停","GoalPause",()=>{Log(job,"已暂停");if(Save())Detail(job);});
            if(job.Stage!="已取消"&&job.Stage!="已完成"){
                ActionButton("取消任务","GoalCancel",()=>{Log(job,"已取消");if(Save())Detail(job);});
                if(editable&&job.Children.All(x=>x.Answer!=null))
                    ActionButton("确认完成","GoalFinish",()=>{Log(job,"已完成");if(Save())Detail(job);},true);
            }
            if(!editable){
                if(args!="")note.Text=job.Stage=="已取消"||job.Stage=="已完成"?
                    "任务已结束，不能追加。请用 /swarm 新建父任务。原稿已保留。":"领取或继续后才能追加子任务。原稿已保留。";
                foreach(var child in job.Children){
                    if(child.Request!=null)ShowChild(child,content);
                    else content.Children.Add(Text("未派发 · "+child.Body));
                }
                return;
            }
            var conversationModel=thread.Unified.CustomerModel;
            var profiles=Profiles(conversationModel);
            int inherited=conversationModel==null||job.OriginThread!=thread.Id.ToString("N")?0:
                profiles.FindIndex(profile=>profile.Protocol==conversationModel.Protocol&&profile.Model==conversationModel.Model&&
                    profile.Endpoint==conversationModel.Endpoint&&CustomerChatProfileKey(profile)==conversationModel.Credential)+1;
            content.Children.Add(Text("只发送选中连接的子任务正文。未选项不派发，不附带聊天、文件和其他子任务。"));
            if(conversationModel!=null&&IsFreeEndpoint(conversationModel.Endpoint))
                content.Children.Add(Text("仅使用当前对话选定的免费专区模型。核对后才会派发。"));
            else if(inherited>0)content.Children.Add(Text("已带入当前对话的模型。可更改模型或选择不发送，核对后才会派发。"));
            if(profiles.Count==0)content.Children.Add(Text("当前 AI 服务暂不可用。未派发任务。"));
            var lanes=Field("并发数，留空按所选项数执行","GoalWidth",width==""?job.Width:width);
            var picks=new List<Pick>();
            var rows=new StackPanel();content.Children.Add(rows);
            int index=0;
            Action<GoalChild> row=item=>{
                int i=++index;
                if(item.Request!=null){rows.Children.Add(Text("子任务 "+i,14,true));ShowChild(item,rows);return;}
                var pick=new Pick{Item=item,Body=Field("子任务 "+i+" · 发送正文","GoalBody"+i,item.Body,true,rows)};
                var labels=new[]{"不发送此项"}.Concat(profiles.Select(Target)).ToArray();
                var select=new ComboBox{Template=WhiteChoice,Name="GoalModel"+i,ItemsSource=labels,
                    Margin=new Thickness(4),MinHeight=32};
                System.Windows.Automation.AutomationProperties.SetName(select,"子任务 "+i+" 的模型");
                var stream=new CheckBox{Name="GoalStream"+i,Content="流式接收",Margin=new Thickness(6),IsEnabled=false};
                select.SelectionChanged+=(s,e)=>{
                    var selected=select.SelectedIndex>0?profiles[select.SelectedIndex-1]:null;
                    stream.IsEnabled=selected!=null&&selected.Protocol!=CustomerGenerateContent;
                    stream.IsChecked=selected!=null&&(stream.IsEnabled&&select.SelectedIndex==inherited?
                        conversationModel.UseStream:ValidateCustomerDestination(selected));
                    select.ToolTip=select.SelectedItem;
                };
                select.SelectedIndex=inherited;
                pick.Choice=select;pick.Stream=stream;
                rows.Children.Add(select);rows.Children.Add(stream);picks.Add(pick);
            };
            foreach(var item in job.Children)row(item);
            if(args!="")foreach(var text in Lines(args))row(new GoalChild{Body=text});
            ActionButton("追加子任务","GoalAdd",()=>{row(new GoalChild{Body=""});picks.Last().Body.Focus();},false,content);
            ActionButton("保存草稿","GoalSave",()=>{
                if(!Prepare(job,picks,profiles,lanes.Text,false))return;
                if(Save())note.Text="已保存在本人本机任务中，未发送。";
            });
            ActionButton("核对派发","GoalReview",()=>{
                if(!Prepare(job,picks,profiles,lanes.Text,true))return;
                if(!Save())return;
                var selected=picks.Where(x=>x.Settings!=null).ToArray();
                Review(job,selected,lanes.Text==""?selected.Length:Int32.Parse(lanes.Text));
            },true);
        }
        bool Prepare(LocalGoal job,List<Pick> picks,List<CustomerModelSettings> profiles,string width,bool sending){
            int count=0,limit;
            foreach(var pick in picks){
                if(String.IsNullOrWhiteSpace(pick.Body.Text)){note.Text="子任务正文不能为空。";pick.Body.Focus();return false;}
                int idx=pick.Choice.SelectedIndex;
                pick.Text=pick.Body.Text;pick.Settings=idx>0?profiles[idx-1]:null;pick.Streaming=pick.Stream.IsChecked==true;
                if(idx>0){
                    string ignored;
                    if(GoalVerb(pick.Text,out ignored)!=null){
                        note.Text="子任务开头是快捷命令。请单独填写需要模型处理的正文，未发送。";return false;
                    }
                    count++;
                }
            }
            if(sending&&count==0){note.Text="请为要发送的任务选择模型。";return false;}
            if(width!=""&&(!Int32.TryParse(width,out limit)||limit<1||sending&&limit>count)){
                note.Text="并发数须为正整数，执行时不能多于本批选中项数。";return false;
            }
            job.Width=width;
            foreach(var pick in picks){
                pick.Item.Body=pick.Text;
                if(!job.Children.Contains(pick.Item))job.Children.Add(pick.Item);
            }
            return true;
        }
        void Review(LocalGoal job,Pick[] batch,int limit){
            Reset();
            content.Children.Add(Text("任务 #"+job.Number+" · "+batch.Length+" 项 · 并发 "+limit,16,true));
            foreach(var pick in batch){
                content.Children.Add(Text("子任务 "+(job.Children.IndexOf(pick.Item)+1)+" · "+Target(pick.Settings),14,true));
                content.Children.Add(Text(pick.Text));
            }
            note.Text="只向以上接口发送所列文字。每项可能产生独立费用。关闭后停止新派发，已发请求无法撤回。";
            ActionButton("返回修改","GoalBack",()=>Detail(job));
            ActionButton("确认发送所选项","GoalRun",async()=>await Run(job,batch,limit),true);
        }

        async Task Run(LocalGoal job,Pick[] batch,int limit){
            if(running!=null||job.Stage!="正在执行"||batch.Any(x=>x.Item.Request!=null))return;
            Reset();
            stopped=false;
            unsentReason=null;
            runningJob=job;
            running=new CancellationTokenSource();
            var progress=Text("",15,true);content.Children.Add(progress);
            note.Text="暂停只停止未发项。取消会停止等待，不能撤回已发请求。关闭后不会后台续跑。";
            ActionButton("暂停派发","GoalPause",()=>{
                if(stopped)return;
                stopped=true;Log(job,"已暂停");Save();
                note.Text="已暂停派发，正在等待已发请求的回执。";
            });
            ActionButton("取消任务","GoalCancel",()=>{
                if(job.Stage=="已取消")return;
                stopped=true;Log(job,"已取消");Save();running.Cancel();
            });
            var pending=new Queue<Pick>(batch);
            int active=0;
            Action refresh=()=>{progress.Text="任务 #"+job.Number+" · 正在请求 "+active+" · "+Summary(job);};
            Func<Task> worker=async()=>{
                while(!stopped&&Current()&&pending.Count>0){
                    var pick=pending.Dequeue();
                    var card=new StackPanel();content.Children.Add(card);
                    var label="子任务 "+(job.Children.IndexOf(pick.Item)+1);
                    card.Children.Add(Text(label+" · 正在核对本机连接"));
                    active++;refresh();
                    await Dispatch(job,pick,running.Token);
                    active--;
                    if(!Current())return;
                    card.Children.Clear();card.Children.Add(Text(label,14,true));
                    if(pick.Item.Request==null)card.Children.Add(Text("未发送。请检查连接或原配置。"));
                    else ShowChild(pick.Item,card);
                    refresh();
                }
            };
            try{await Task.WhenAll(Enumerable.Range(0,limit).Select(_=>worker()).ToArray());}
            finally{running.Dispose();running=null;runningJob=null;}
            if(!Current()||failed)return;
            if(job.Stage=="正在执行"&&job.Children.Any(x=>x.Request==null))Log(job,"已暂停");
            if(!Save())return;
            Detail(job);
            note.Text=unsentReason??(stopped?"已停止派发。已发项不会重派，未确认的结果与用量请按原请求核对。":
                "本批处理结束。请核对每项回执，已发项不会重复派发。");
        }

        async Task Dispatch(LocalGoal job,Pick pick,CancellationToken cancel){
            var item=pick.Item;
            byte[] data=null;
            string providerRequest=null;
            try{
                var selected=pick.Settings;
                var bound=thread.Unified.CustomerModel;
                CustomerModelSettings settings;
                if(IsFreeEndpoint(selected.Endpoint)||bound!=null&&IsFreeEndpoint(bound.Endpoint))
                    settings=FreeGoalProfile(bound);
                else if(bound!=null&&bound.CatalogSource!=null&&selected.Model==bound.Model&&
                        selected.Protocol==bound.Protocol&&selected.Endpoint==bound.Endpoint)
                    settings=CustomerChatProfileKey(selected)==bound.Credential?ReadSelectedProfile(user,bound):null;
                else settings=ReadCustomerProfile(user,selected.Protocol);
                if(!Current()||stopped||item.Request!=null||pick.Text!=item.Body){stopped=true;return;}
                if(settings==null||CustomerDraftBinding(settings)!=CustomerDraftBinding(selected)){
                    stopped=true;unsentReason="本人连接已变化，已暂停后续派发。请继续未发项并重新选择接口。";return;
                }
                string api=settings.Protocol;
                data=CustomerRawOnly(api)?CustomerNativeTextPayload(settings,pick.Text,null,pick.Streaming):
                    CustomerModelPayload(settings.Model,pick.Text,false,protocol:api,stream:pick.Streaming);
                // Record uncertainty before the first possible write. Never replay this slot after a restart.
                item.Target=Target(settings);
                item.Request=Guid.NewGuid().ToString("N");
                item.DispatchStartedUtc=DateTime.UtcNow;
                item.Status="发送结果待核，未重派。";
                if(!Save())return;
                var origin=job.OriginThread==thread.Id.ToString("N")?thread:
                    app.chatThreads.FirstOrDefault(t=>t.Id.ToString("N")==job.OriginThread);
                Action<string> receiveId=id=>providerRequest=id;
                var response=origin==null?
                    await SendCustomerModel(settings,data,cancel,connectionGroup:item.Request,receiveRequestId:receiveId):
                    await app.SendTopicModel(origin,"任务执行",settings,data,cancel,connectionGroup:item.Request,
                        receiveRequestId:receiveId);
                if(!Current())return;
                item.ProviderRequest=response.ProviderRequestId;
                if(cancel.IsCancellationRequested){Save();return;}
                if((int)response.Status<200||(int)response.Status>=300){
                    item.Status=(int)response.Status==429?"接口限流，未重试。":"接口返回 HTTP "+(int)response.Status+"，未重试。";
                }else Decode(item,response,settings);
            }catch(Exception){
                if(item.Request==null){
                    stopped=true;unsentReason="无法读取本人连接或构造本项请求，已暂停后续派发。请核对设置。";
                }
                else item.Status="未取得可核对的完整回执。原请求待核，未重派。";
            }finally{
                if(data!=null)Array.Clear(data,0,data.Length);
            }
            if(Current()&&item.Request!=null){
                if(item.ProviderRequest==null)item.ProviderRequest=providerRequest;
                Save();
            }
        }

        void Decode(GoalChild item,CustomerModelResponse response,CustomerModelSettings settings){
            string api=settings.Protocol,detail;
            string answer=CustomerRawOnly(api)?CustomerNativeTextAnswer(response,settings,out detail,false):
                response.IsEventStream?CustomerStreamText(response,settings.Model,api,out detail,false):
                CustomerTextAnswer(response,settings.Model,api,out detail,false);
            string receipt=null,actual=null;
            foreach(var frame in response.IsEventStream?CustomerEventData(response.Body):new[]{response.Body}){
                if(frame=="[DONE]")break;
                var doc=json.Deserialize<GoalFields>(frame);
                if(response.IsEventStream&&api==CustomerResponses)doc=CustomerEventField(doc,"response") as GoalFields;
                if(response.IsEventStream&&api==CustomerMessages)doc=CustomerEventField(doc,"message") as GoalFields;
                var model=CustomerEventField(doc,api==CustomerGenerateContent?"modelVersion":"model") as string;
                var id=CustomerEventField(doc,api==CustomerGenerateContent?"responseId":"id") as string;
                if((model!=null&&actual!=null&&model!=actual)||(id!=null&&receipt!=null&&id!=receipt))
                    throw new InvalidDataException();
                actual=model??actual;receipt=id??receipt;
            }
            item.Actual=actual;
            item.Status=detail;
            if(String.IsNullOrWhiteSpace(receipt)||receipt.Equals("unknown",StringComparison.OrdinalIgnoreCase))
                receipt=null;
            if((receipt==null&&item.ProviderRequest==null)||
               String.IsNullOrWhiteSpace(actual)||actual.Equals("unknown",StringComparison.OrdinalIgnoreCase)){
                item.Status+=" 型号或回执号缺失，结果待核。";return;
            }
            item.Receipt=receipt;
            var duplicate=jobs.SelectMany(x=>x.Children).Where(x=>x.Target==item.Target&&
                ((receipt!=null&&x.Receipt==receipt)||
                 (item.ProviderRequest!=null&&x.ProviderRequest==item.ProviderRequest))).ToArray();
            if(duplicate.Length>1){
                foreach(var copy in duplicate){
                    copy.Usage=null;copy.ReportedTotal=null;copy.Answer=null;
                    copy.Status="厂商回执重复，结果和用量待核。";
                }
                return;
            }
            if(actual!=settings.Model)return;
            item.Answer=answer;
            var meter=new CustomerToolMeter(api);
            meter.Begin();meter.Record(response);
            var units=meter.Latest;
            if(units!=null)item.Usage=new[]{units.Item1,units.Item2,units.Item3,units.Item4};
            item.ReportedTotal=meter.LatestTotalOnly;
        }
    }
}
