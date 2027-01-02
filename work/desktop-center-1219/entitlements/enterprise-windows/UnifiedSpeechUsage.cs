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
    // Only the numeric receipt and correlation metadata are persisted.
    sealed class StoredSpeechReceipt {
        public Guid Id {get;set;}
        public long UtcTicks {get;set;}
        public string Reference {get;set;}
        public long[] Units {get;set;}
        public long? TotalOnly {get;set;}
    }
    sealed class SpeechUsageLine {
        internal DateTime Started=DateTime.UtcNow;
        internal Guid Id=Guid.NewGuid();
        internal string Reference;
        internal bool Settled;
        internal Tuple<long,long,long,long> Units;
        internal long? TotalOnly;
        internal decimal? Total {
            get {
                if(Units==null)return TotalOnly;
                return (decimal)Units.Item1+Units.Item2+Units.Item3+Units.Item4;
            }
        }
        public override string ToString(){
            var detail=Units!=null?"输入 "+Units.Item1+"，输出 "+Units.Item2+
                (Units.Item3==0?"":"，思考 "+Units.Item3)+(Units.Item4==0?"":"，工具提示 "+Units.Item4)+
                "，合计 "+Total+" Token":TotalOnly.HasValue?"合计 "+TotalOnly+" Token（未分输入和输出）":
                Settled?"用量待核":"等待回执";
            return Started.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+" · 语音转写 · "+detail+
                "\n本机编号 "+Id.ToString("N")+(String.IsNullOrEmpty(Reference)?"":"\n核对号 "+Reference);
        }
    }
    sealed class SpeechUsageBook {
        internal string Owner,Org,Grant,Room,Revision,Model,Host;
        internal Guid Thread;
        internal bool Free;
        internal int Version;
        internal int Known;
        internal decimal Sum;
        internal byte[] Scope;
        internal string Folder;
        internal bool ReadFailed,WriteFailed;
        internal readonly List<SpeechUsageLine> Rows=new List<SpeechUsageLine>();
        internal string Summary(){
            if(Rows.Count==0&&ReadFailed)return "语音转写 · 未能读取本机用量";
            var missing=Rows.Count-Known;
            return "语音转写 "+Rows.Count+" 笔"+
                (Known==0?"":(missing==0&&!ReadFailed?" · 合计 ":" · 已知小计 ")+Sum+" Token")+
                (missing==0?"":" · "+missing+" 笔待核")+
                (ReadFailed?" · 本机记录读取不完整":"")+(WriteFailed?" · 部分用量未保存":"");
        }
        internal bool Matches(string owner,ChatThread thread){
            var state=thread.Unified;
            return Owner==owner&&Thread==thread.Id&&Org==state.Org&&Grant==state.Revision&&
                Room==state.Room&&Revision==state.RoomRevision;
        }
        internal void Bind(CustomerChatSelection selection,ChatThread thread){
            // Server rooms survive recreation of the local chat object. Private chats
            // use the same persisted thread id as saved drafts, never a display title.
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new object[]{
                "Xuanjun/speech-usage/v1",Owner,Org,Grant,Room,Revision,
                String.IsNullOrEmpty(Room)?Thread.ToString("N"):null,thread.Unified.Project,
                thread.Unified.Employee==null?null:thread.Unified.Employee.Id,
                selection.Protocol,selection.Endpoint,selection.Model,selection.Credential}));
            try{using(var hash=SHA256.Create())Scope=hash.ComputeHash(bytes);}
            finally{Array.Clear(bytes,0,bytes.Length);}
            Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "XuanjunU1","SpeechUsage",BitConverter.ToString(Scope));
        }
        internal void Save(SpeechUsageLine line){
            if(Folder==null){WriteFailed=true;return;}
            try{
                Directory.CreateDirectory(Folder);
                string path=Path.Combine(Folder,line.Id.ToString("N")+".bin");
                string staging=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                var parts=line.Units;
                var receipt=new StoredSpeechReceipt{Id=line.Id,UtcTicks=line.Started.Ticks,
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
        internal List<SpeechUsageLine> Read(out bool incomplete){
            incomplete=false;
            var loaded=new List<SpeechUsageLine>();
            try{
                foreach(var path in Directory.EnumerateFiles(Folder,"*.bin")){
                    try{
                        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),Scope,DataProtectionScope.CurrentUser);
                        StoredSpeechReceipt record;
                        try{record=new JavaScriptSerializer().Deserialize<StoredSpeechReceipt>(Encoding.UTF8.GetString(bytes));}
                        finally{Array.Clear(bytes,0,bytes.Length);}
                        if(record==null||record.Id==Guid.Empty||record.Id.ToString("N")!=Path.GetFileNameWithoutExtension(path)||
                            record.TotalOnly<0||record.Units!=null&&(record.Units.Length!=4||
                                record.TotalOnly.HasValue||record.Units.Any(v=>v<0))){
                            incomplete=true;continue;
                        }
                        var u=record.Units;
                        // A dispatch without a durable response remains unknown. Never resend.
                        loaded.Add(new SpeechUsageLine{Id=record.Id,Started=new DateTime(record.UtcTicks,DateTimeKind.Utc),
                            Reference=record.Reference,Settled=true,TotalOnly=record.TotalOnly,
                            Units=u==null?null:Tuple.Create(u[0],u[1],u[2],u[3])});
                    }catch(Exception){incomplete=true;}
                }
            }catch(DirectoryNotFoundException){}catch(Exception){incomplete=true;}
            return loaded;
        }
    }
    async void RestoreSpeechUsage(SpeechUsageBook book){
        bool incomplete=false;
        try{
            var rows=await Task.Run(()=>book.Read(out incomplete));
            var seen=new HashSet<Guid>(book.Rows.Select(row=>row.Id));
            foreach(var row in rows){
                if(!seen.Add(row.Id))continue;
                book.Rows.Add(row);
                if(row.Total.HasValue){book.Known++;book.Sum+=row.Total.Value;}
            }
            book.Rows.Sort((a,b)=>a.Started.CompareTo(b.Started));
        }catch(Exception){incomplete=true;}
        book.ReadFailed=incomplete;
        book.Version++;
        if(VisibleSpeechUsage()==book)RefreshSpeechUsage();
    }
    SpeechUsageBook SpeechBook(ChatThread thread){
        var selected=thread.Unified.CustomerModel;
        var book=selected.SpeechUsage;
        if(book==null||!book.Matches(session.Id,thread)){
            book=new SpeechUsageBook{Owner=session.Id,Org=thread.Unified.Org,Grant=thread.Unified.Revision,
                Room=thread.Unified.Room,Revision=thread.Unified.RoomRevision,Thread=thread.Id,
                Model=selected.Model,Free=IsFreeEndpoint(selected.Endpoint)};
            selected.SpeechUsage=book;
            try{
                book.Host=CustomerModelEndpoint(selected.Endpoint).Authority;
                book.Bind(selected,thread);
                RestoreSpeechUsage(book);
            }catch(Exception){book.ReadFailed=true;}
        }
        return book;
    }
    Action<CustomerModelResponse> BeginSpeechUsage(ChatThread thread,CustomerModelSettings settings){
        var book=SpeechBook(thread);
        var line=new SpeechUsageLine();
        var meter=new CustomerToolMeter(settings.Protocol);
        meter.Begin();
        book.Rows.Add(line);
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
                }catch(FormatException){}catch(OverflowException){}
            }
            if(line.Total.HasValue){book.Known++;book.Sum+=line.Total.Value;}
            book.Save(line);
            book.Version++;
            if(VisibleSpeechUsage()==book)RefreshSpeechUsage();
        };
    }
    TextBlock speechUsageHint;
    SpeechUsageBook VisibleSpeechUsage(){
        var thread=chatThread;
        if(session==null||thread==null||currentView!=labels["assistant"]||!UnifiedChatAllowed(thread))return null;
        if(IsUnifiedEnterprise(thread)&&(account==null||!account.localContent||!HasUnifiedMember(account)||
            account.org!=thread.Unified.Org||account.grantRevision!=thread.Unified.Revision||
            unifiedChatIdentity!=account.org))return null;
        var selected=thread.Unified.CustomerModel;
        if(selected==null||String.IsNullOrEmpty(session.Id)||thread.Id==Guid.Empty||
            selected.DraftOwner!=null&&selected.DraftOwner!=session.Id)return null;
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
        var link=new Hyperlink(new Run(book.Summary()+" · 明细"));
        link.Click+=(s,e)=>{if(VisibleSpeechUsage()==book)ShowSpeechUsage(book);};
        hint.Inlines.Add(link);
    }
    void ShowSpeechUsage(SpeechUsageBook book){
        var panel=new DockPanel{Margin=new Thickness(16)};
        var dialog=new Window{Owner=this,Title="本对话语音转写用量",Width=Math.Min(550,SystemParameters.WorkArea.Width),
            Height=Math.Min(430,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=panel,ShowInTaskbar=false};
        Add(panel,Text(UnifiedOwner(book.Org)+" · "+book.Model+" · "+book.Host+
            (book.Free?" · 免费算力":""),14,true),Dock.Top);
        var summary=Text("",13);
        Add(panel,summary,Dock.Top);
        Add(panel,Text("本机记录的接口用量，实际结算以账单为准。",12),Dock.Bottom);
        var list=new ListBox();
        panel.Children.Add(list);
        var watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        int version=-1;
        Action refresh=()=>{
            if(VisibleSpeechUsage()!=book){if(dialog.IsVisible)dialog.Close();return;}
            if(version==book.Version)return;
            version=book.Version;
            summary.Text=book.Summary();
            list.ItemsSource=book.Rows.AsEnumerable().Reverse().Select(x=>x.ToString()).ToList();
        };
        watch.Tick+=(s,e)=>refresh();
        refresh();watch.Start();
        try{dialog.ShowDialog();}finally{watch.Stop();list.ItemsSource=null;}
    }
}
