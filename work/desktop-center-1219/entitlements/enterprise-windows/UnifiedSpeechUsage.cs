using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;

partial class Workspace {
    static readonly string[] TopicUsageKinds={"对话","语音转写","工具续发","任务执行","看屏"};
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<ChatThread,SpeechUsageBook> topicUsageBooks=
        new System.Runtime.CompilerServices.ConditionalWeakTable<ChatThread,SpeechUsageBook>();
    // Only the numeric receipt and correlation metadata are persisted.
    sealed class StoredSpeechReceipt {
        public string Kind {get;set;}
        public string Model {get;set;}
        public string Host {get;set;}
        public string Protocol {get;set;}
        public string Profile {get;set;}
        public bool Free {get;set;}
        public Guid Id {get;set;}
        public long UtcTicks {get;set;}
        public string Reference {get;set;}
        public long[] Units {get;set;}
        public long? TotalOnly {get;set;}
    }
    sealed class SpeechUsageLine {
        internal DateTime Started=DateTime.UtcNow;
        internal Guid Id=Guid.NewGuid();
        internal string Reference,Kind,Model,Host,Protocol,Profile;
        internal bool Settled,Free,Conflicted;
        internal Tuple<long,long,long,long> Units;
        internal long? TotalOnly;
        internal decimal? Total {
            get {
                if(Units==null)return TotalOnly;
                return (decimal)Units.Item1+Units.Item2+Units.Item3+Units.Item4;
            }
        }
        internal string Display(Func<string,string> tr){
            var detail=Units!=null?String.Format(tr("输入 {0}"),Units.Item1)+" · "+String.Format(tr("输出 {0}"),Units.Item2)+
                (Units.Item3==0?"":" · "+String.Format(tr("思考 {0}"),Units.Item3))+
                (Units.Item4==0?"":" · "+String.Format(tr("工具提示 {0}"),Units.Item4))+
                " · "+String.Format(tr("合计 {0} Token"),Total):
                TotalOnly.HasValue?String.Format(tr("合计 {0} Token（未分输入和输出）"),TotalOnly):
                tr(Settled?"用量待核":"等待回执");
            return Started.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+" · "+tr(Kind)+" · "+detail+
                "\n"+String.Format(tr("本机编号 {0}"),Id.ToString("N"))+
                (String.IsNullOrEmpty(Reference)?"":"\n"+String.Format(tr("核对号 {0}"),Reference));
        }
    }
    sealed class SpeechUsageBook {
        internal string Owner,Org,Grant,Room,Revision,Project,Employee;
        internal Guid Thread;
        internal int Version;
        internal int Known;
        internal decimal Sum;
        internal byte[] Scope;
        internal string Folder;
        internal bool ReadFailed,WriteFailed;
        internal readonly List<SpeechUsageLine> Rows=new List<SpeechUsageLine>();
        readonly HashSet<Guid> localIds=new HashSet<Guid>();
        readonly Dictionary<Tuple<string,string,string,string,string>,SpeechUsageLine> receipts=
            new Dictionary<Tuple<string,string,string,string,string>,SpeechUsageLine>();
        internal bool Add(SpeechUsageLine line){
            if(!localIds.Add(line.Id))return false;
            Rows.Add(line);
            if(line.Settled)IndexReceipt(line);
            return true;
        }
        // Keep each original encrypted record on disk. Coalesce only within this
        // account/topic and the exact provider binding, never on prompt equality.
        internal void IndexReceipt(SpeechUsageLine line){
            if(!String.IsNullOrWhiteSpace(line.Reference)){
                var key=Tuple.Create(line.Profile,line.Host,line.Protocol,line.Model,line.Reference);
                SpeechUsageLine prior;
                if(receipts.TryGetValue(key,out prior)){
                    if(prior==line)return;
                    Rows.Remove(line);
                    if(prior.Conflicted)return;
                    if(prior.Total.HasValue&&line.Total.HasValue&&
                       (prior.Total!=line.Total||prior.Units!=null&&line.Units!=null&&!prior.Units.Equals(line.Units))){
                        Sum-=prior.Total.Value;Known--;
                        prior.Conflicted=true;prior.Units=null;prior.TotalOnly=null;
                        return;
                    }
                    if(!line.Total.HasValue||prior.Units!=null)return;
                    if(!prior.Total.HasValue){Known++;Sum+=line.Total.Value;}
                    prior.Units=line.Units;prior.TotalOnly=line.TotalOnly;
                    return;
                }
                receipts.Add(key,line);
            }
            if(line.Total.HasValue){Known++;Sum+=line.Total.Value;}
        }
        internal readonly HashSet<string> LegacyScopes=new HashSet<string>();
        internal string Summary(Func<string,string> tr){
            if(Rows.Count==0&&ReadFailed)return tr("本话题 · 未能读取本机用量");
            var missing=Rows.Count-Known;
            return String.Format(tr("本话题用量 {0} 笔"),Rows.Count)+
                (Known==0?"":" · "+String.Format(tr(missing==0&&!ReadFailed?"合计 {0} Token":"已知小计 {0} Token"),Sum))+
                (missing==0?"":" · "+String.Format(tr("{0} 笔待核"),missing))+
                (ReadFailed?" · "+tr("本机记录读取不完整"):"")+(WriteFailed?" · "+tr("部分用量未保存"):"");
        }
        internal bool Matches(string owner,ChatThread thread){
            var state=thread.Unified;
            return Owner==owner&&Thread==thread.Id&&Org==state.Org&&Grant==state.Revision&&
                Room==state.Room&&Revision==state.RoomRevision&&Project==state.Project&&
                Employee==(state.Employee==null?null:state.Employee.Id);
        }
        internal byte[] StorageScope(CustomerChatSelection legacy=null){
            // Server rooms survive recreation of the local chat object. Private chats
            // use the same persisted thread id as saved drafts, never a display title.
            var values=new List<string>{legacy==null?"Xuanjun/topic-usage/v2":"Xuanjun/speech-usage/v1",
                Owner,Org,Grant,Room,Revision,String.IsNullOrEmpty(Room)?Thread.ToString("N"):null,Project,Employee};
            // The old credential discriminator is process scoped. Never use it for new persistent paths.
            if(legacy!=null)values.AddRange(new[]{legacy.Protocol,legacy.Endpoint,legacy.Model,legacy.Credential});
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(values));
            try{using(var hash=SHA256.Create())return hash.ComputeHash(bytes);}
            finally{Array.Clear(bytes,0,bytes.Length);}
        }
        internal static string StorageFolder(byte[] scope){
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "XuanjunU1","SpeechUsage",BitConverter.ToString(scope));
        }
        internal void Save(SpeechUsageLine line){
            if(Folder==null){WriteFailed=true;return;}
            try{
                Directory.CreateDirectory(Folder);
                string path=Path.Combine(Folder,line.Id.ToString("N")+".bin");
                string staging=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                var parts=line.Units;
                var receipt=new StoredSpeechReceipt{Id=line.Id,UtcTicks=line.Started.Ticks,
                    Kind=line.Kind,Model=line.Model,Host=line.Host,Protocol=line.Protocol,Profile=line.Profile,Free=line.Free,
                    Reference=line.Reference,TotalOnly=line.TotalOnly,
                    Units=parts==null?null:new[]{parts.Item1,parts.Item2,parts.Item3,parts.Item4}};
                var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(receipt));
                try{
                    var cipher=ProtectedData.Protect(bytes,Scope,DataProtectionScope.CurrentUser);
                    using(var stream=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        stream.Write(cipher,0,cipher.Length);
                        stream.Flush(true);
                    }
                    if(File.Exists(path))File.Replace(staging,path,null);
                    else File.Move(staging,path);
                }finally{
                    Array.Clear(bytes,0,bytes.Length);
                    if(File.Exists(staging))File.Delete(staging);
                }
            }catch(Exception){WriteFailed=true;}
        }
        internal List<SpeechUsageLine> Read(byte[] scope,SpeechUsageLine legacy,out bool incomplete){
            incomplete=false;
            var loaded=new List<SpeechUsageLine>();
            try{
                foreach(var path in Directory.EnumerateFiles(StorageFolder(scope),"*.bin")){
                    try{
                        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),scope,DataProtectionScope.CurrentUser);
                        StoredSpeechReceipt record;
                        try{record=new JavaScriptSerializer().Deserialize<StoredSpeechReceipt>(Encoding.UTF8.GetString(bytes));}
                        finally{Array.Clear(bytes,0,bytes.Length);}
                        if(record==null||record.Id==Guid.Empty||record.Id.ToString("N")!=Path.GetFileNameWithoutExtension(path)||
                            record.TotalOnly<0||record.Units!=null&&(record.Units.Length!=4||
                                record.TotalOnly.HasValue||record.Units.Any(v=>v<0))){
                            incomplete=true;continue;
                        }
                        if(legacy!=null&&record.Kind==null){
                            record.Kind="语音转写";record.Model=legacy.Model;record.Host=legacy.Host;
                            record.Protocol=legacy.Protocol;record.Profile=legacy.Profile;record.Free=legacy.Free;
                        }
                        if(!TopicUsageKinds.Contains(record.Kind)||String.IsNullOrEmpty(record.Model)||
                            String.IsNullOrEmpty(record.Host)||String.IsNullOrEmpty(record.Protocol)||String.IsNullOrEmpty(record.Profile)){
                            incomplete=true;continue;
                        }
                        var u=record.Units;
                        // A dispatch without a durable response remains unknown. Never resend.
                        loaded.Add(new SpeechUsageLine{Id=record.Id,Started=new DateTime(record.UtcTicks,DateTimeKind.Utc),
                            Kind=record.Kind,Model=record.Model,Host=record.Host,Protocol=record.Protocol,
                            Profile=record.Profile,Free=record.Free,
                            Reference=record.Reference,Settled=true,TotalOnly=record.TotalOnly,
                            Units=u==null?null:Tuple.Create(u[0],u[1],u[2],u[3])});
                    }catch(Exception){incomplete=true;}
                }
            }catch(DirectoryNotFoundException){}catch(Exception){incomplete=true;}
            return loaded;
        }
    }
    async void RestoreSpeechUsage(SpeechUsageBook book,byte[] scope,SpeechUsageLine legacy=null){
        bool incomplete=false;
        try{
            var rows=await Task.Run(()=>book.Read(scope,legacy,out incomplete));
            foreach(var row in rows.OrderBy(value=>value.Started).ThenBy(value=>value.Id)){
                if(!book.Add(row))continue;
                if(legacy!=null)book.Save(row);
            }
            book.Rows.Sort((a,b)=>a.Started.CompareTo(b.Started));
        }catch(Exception){incomplete=true;}
        book.ReadFailed|=incomplete;
        book.Version++;
        if(VisibleSpeechUsage()==book)RefreshSpeechUsage();
    }
    SpeechUsageBook SpeechBook(ChatThread thread){
        var selected=thread.Unified.CustomerModel;
        SpeechUsageBook book;
        if(!topicUsageBooks.TryGetValue(thread,out book)||!book.Matches(session.Id,thread)){
            book=new SpeechUsageBook{Owner=session.Id,Org=thread.Unified.Org,Grant=thread.Unified.Revision,
                Room=thread.Unified.Room,Revision=thread.Unified.RoomRevision,Thread=thread.Id,
                Project=thread.Unified.Project,Employee=thread.Unified.Employee==null?null:thread.Unified.Employee.Id};
            topicUsageBooks.Remove(thread);
            topicUsageBooks.Add(thread,book);
            try{
                book.Scope=book.StorageScope();
                book.Folder=SpeechUsageBook.StorageFolder(book.Scope);
                RestoreSpeechUsage(book,book.Scope);
            }catch(Exception){book.ReadFailed=true;}
        }
        if(selected!=null&&selected.SpeechUsage!=book){
            selected.SpeechUsage=book;
            try{
                var legacy=book.StorageScope(selected);
                if(book.LegacyScopes.Add(BitConverter.ToString(legacy))&&Directory.Exists(SpeechUsageBook.StorageFolder(legacy))){
                    var profile=CurrentMediaCustomerModel(session,thread);
                    if(profile!=null)RestoreSpeechUsage(book,legacy,NewTopicLine(profile,"语音转写"));
                }
            }catch(Exception){book.ReadFailed=true;}
        }
        return book;
    }
    Action<CustomerModelResponse> BeginSpeechUsage(ChatThread thread,CustomerModelSettings settings){
        return BeginTopicUsage(thread,settings,"语音转写");
    }
    static SpeechUsageLine NewTopicLine(CustomerModelSettings settings,string kind){
        return new SpeechUsageLine{Kind=kind,Model=settings.Model,Host=CustomerModelEndpoint(settings.Endpoint).Authority,
            Protocol=settings.Protocol,Profile=CustomerDraftBinding(settings),Free=IsFreeEndpoint(settings.Endpoint)};
    }
    bool CanReadTopicUsage(ChatThread thread){
        if(session==null||String.IsNullOrEmpty(session.Id)||thread==null||thread.Id==Guid.Empty||
            !UnifiedChatAllowed(thread))return false;
        if(IsUnifiedEnterprise(thread)&&(account==null||!account.localContent||!HasUnifiedMember(account)||
            account.org!=thread.Unified.Org||account.grantRevision!=thread.Unified.Revision||
            unifiedChatIdentity!=account.org))return false;
        var selected=thread.Unified.CustomerModel;
        return selected==null||selected.DraftOwner==null||selected.DraftOwner==session.Id;
    }
    Action<CustomerModelResponse> BeginTopicUsage(ChatThread thread,CustomerModelSettings settings,string kind){
        // The task panel has already checked the child profile against its owner's store.
        // Other calls must match the exact selection rather than a similarly named model.
        if(!TopicUsageKinds.Contains(kind)||settings==null||String.IsNullOrEmpty(settings.Model)||
            !CanReadTopicUsage(thread))return ignored=>{};
        SpeechUsageLine line;
        try{
            var selected=thread.Unified.CustomerModel;
            if(kind!="任务执行"&&(selected==null||settings.Model!=selected.Model||
                settings.Protocol!=selected.Protocol||settings.Endpoint!=selected.Endpoint||
                CustomerChatProfileKey(settings)!=selected.Credential))return ignored=>{};
            line=NewTopicLine(settings,kind);
        }catch(Exception){return ignored=>{};}
        var book=SpeechBook(thread);
        var meter=new CustomerToolMeter(settings.Protocol);
        meter.Begin();
        book.Add(line);
        book.Save(line);
        book.Version++;
        RefreshSpeechUsage();
        // Completion may arrive after a switch. Settle only the original line.
        return response=>{
            if(line.Settled)return;
            line.Settled=true;
            if(response!=null){
                line.Reference=response.ProviderRequestId;
                try{
                    meter.Record(response);
                    line.Units=meter.Latest;
                    line.TotalOnly=meter.LatestTotalOnly;
                }catch(Exception){line.Units=null;line.TotalOnly=null;}
            }
            book.Save(line);
            book.IndexReceipt(line);
            book.Version++;
            if(VisibleSpeechUsage()==book)RefreshSpeechUsage();
        };
    }
    TextBlock speechUsageHint;
    SpeechUsageBook VisibleSpeechUsage(){
        var thread=chatThread;
        if(currentView!=labels["assistant"]||!CanReadTopicUsage(thread))return null;
        var book=SpeechBook(thread);
        return book.Rows.Count!=0||book.ReadFailed?book:null;
    }
    void AttachSpeechUsage(ChatThread thread,StackPanel bottom){
        var hint=Text("",13);
        hint.Margin=new Thickness(2,0,2,6);
        hint.Loaded+=(s,e)=>{if(chatThread==thread){speechUsageHint=hint;RefreshSpeechUsage();}};
        hint.Unloaded+=(s,e)=>{if(speechUsageHint==hint)speechUsageHint=null;};
        speechUsageHint=hint;
        bottom.Children.Add(hint);
        RefreshSpeechUsage();
    }
    void RefreshSpeechUsage(){
        var hint=speechUsageHint;
        if(hint==null)return;
        var book=VisibleSpeechUsage();
        hint.Inlines.Clear();
        hint.Visibility=book==null?Visibility.Collapsed:Visibility.Visible;
        if(book==null)return;
        var link=new Hyperlink(new Run(book.Summary(EnterpriseAccountText)+" · "+EnterpriseAccountText("明细")));
        link.Click+=(s,e)=>{if(VisibleSpeechUsage()==book)ShowSpeechUsage(book);};
        hint.Inlines.Add(link);
    }
    string TopicSubtotal(IEnumerable<SpeechUsageLine> source){
        var rows=source.ToArray();
        int known=rows.Count(line=>line.Total.HasValue);
        return String.Format(EnterpriseAccountText("{0} 笔"),rows.Length)+
            (known==0?"":" · "+String.Format(EnterpriseAccountText(known==rows.Length?"合计 {0} Token":"已知小计 {0} Token"),
                rows.Sum(line=>line.Total??0m)))+
            (known==rows.Length?"":" · "+String.Format(EnterpriseAccountText("{0} 笔待核"),rows.Length-known));
    }
    IEnumerable<string> TopicDetails(SpeechUsageBook book){
        foreach(var kind in TopicUsageKinds){
            var rows=book.Rows.Where(line=>line.Kind==kind).ToArray();
            if(rows.Length>0)yield return EnterpriseAccountText(kind)+" · "+TopicSubtotal(rows);
        }
        var groups=book.Rows.GroupBy(line=>line.Profile);
        int index=0;
        foreach(var group in groups){
            var first=group.First();
            yield return String.Format(EnterpriseAccountText("连接 {0}"),++index)+" · "+first.Model+" · "+first.Host+
                (first.Free?" · "+EnterpriseAccountText("免费算力"):"")+"\n"+TopicSubtotal(group);
            foreach(var row in group.Reverse())yield return row.Display(EnterpriseAccountText);
        }
    }
    void ShowSpeechUsage(SpeechUsageBook book){
        var panel=new DockPanel{Margin=new Thickness(16)};
        var dialog=new Window{Owner=this,Title=EnterpriseAccountText("本话题用量明细"),Width=Math.Min(550,SystemParameters.WorkArea.Width),
            Height=Math.Min(430,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=panel,ShowInTaskbar=false};
        Add(panel,Text(UnifiedOwner(book.Org)+" · "+EnterpriseAccountText("本话题"),14,true),Dock.Top);
        var summary=Text("",13);
        Add(panel,summary,Dock.Top);
        Add(panel,Text(EnterpriseAccountText("本机记录的接口用量，实际结算以账单为准。"),12),Dock.Bottom);
        var list=new ListBox();
        panel.Children.Add(list);
        var watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        int version=-1;
        Action refresh=()=>{
            if(VisibleSpeechUsage()!=book){if(dialog.IsVisible)dialog.Close();return;}
            if(version==book.Version)return;
            version=book.Version;
            summary.Text=book.Summary(EnterpriseAccountText);
            list.ItemsSource=TopicDetails(book).ToList();
        };
        watch.Tick+=(s,e)=>refresh();
        refresh();watch.Start();
        try{dialog.ShowDialog();}finally{watch.Stop();list.ItemsSource=null;}
    }
}
