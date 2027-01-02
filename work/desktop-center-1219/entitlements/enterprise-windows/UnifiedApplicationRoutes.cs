// U1 uses the original enterprise GEO workspace from geo-v7-workspace/enterprise-integration.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
    void OpenUnifiedGeo(StackPanel page,EnterpriseClient.Item grant,EnterpriseClient.Item[] grants,int revision,Action show){
        if(revision!=enterprise.SessionRevision||account==null||page.Visibility==Visibility.Visible)return;
        show();
        if(GeoGrantMatches(grants,grant.reference,grant.subject,grant.project,grant.geoEpoch,DateTimeOffset.UtcNow.ToUnixTimeSeconds())){
            new GeoFlow(this,grant,revision).Open(page,grants);
            return;
        }
        var info=new StackPanel();
        info.Children.Add(EnterpriseLabel("已购品牌　"+grant.subject,SectionSize,true));
        info.Children.Add(EnterpriseLabel("订单　"+WalletDisplayNumber(grant)));
        info.Children.Add(EnterpriseLabel("还未取得此品牌的项目授权，请刷新核对。"));
        info.Children.Add(CommandButton("刷新授权",()=>EnterpriseServices("geo")));
        page.Children.Insert(page.Children.Count-1,info);
    }

    static bool GeoIdentityPart(string value) {
        return !String.IsNullOrWhiteSpace(value) && value == value.Trim()
            && !value.Any(Char.IsControl);
    }

    static bool GeoGrantMatches(EnterpriseClient.Item[] items, string reference,
                                string subject, string project, long epoch, long now) {
        if (items == null || epoch <= 0 || !GeoIdentityPart(reference) ||
            !GeoIdentityPart(subject) || !GeoIdentityPart(project)) return false;
        EnterpriseClient.Item found = null;
        foreach (var item in items) {
            if (item == null || item.reference != reference) continue;
            if (found != null) return false;
            found = item;
        }
        return found != null && found.service == "geo" && found.state == "active"
            && found.subject == subject && found.project == project && found.geoEpoch == epoch
            && (!found.starts.HasValue || found.starts.Value <= now)
            && found.expires.HasValue && found.expires.Value > now;
    }

    sealed class GeoFlow {
        readonly Workspace host;
        readonly EnterpriseClient.Item owner, grant;
        readonly FrameworkElement surface;
        readonly int session;
        readonly string reference, subject, project;
        readonly long epoch;
        readonly StackPanel group = new StackPanel();
        readonly TextBox website = new TextBox { HorizontalAlignment = HorizontalAlignment.Stretch,
            MaxLength = 256, Padding = new Thickness(8), Margin = new Thickness(0,4,0,8),
            HorizontalContentAlignment = HorizontalAlignment.Left, IsUndoEnabled = false };
        readonly TextBlock notice = EnterpriseLabel("");
        readonly TextBlock result = EnterpriseLabel("");
        readonly WrapPanel actions = new WrapPanel();
        readonly System.Windows.Threading.DispatcherTimer expiry = new System.Windows.Threading.DispatcherTimer();
        Button start, check, export, refresh, history, newer;
        readonly TextBlock websiteLabel = EnterpriseLabel("官网网址");
        readonly Stack<long> recent = new Stack<long>();
        long previous, viewing;
        long? revision;
        bool busy, closed, ready, pending;
        static long Now() { return (DateTime.UtcNow.Ticks - 621355968000000000L) / TimeSpan.TicksPerSecond; }

        public GeoFlow(Workspace host, EnterpriseClient.Item grant, int session) {
            this.host = host; this.grant = grant; this.session = session; owner = host.account;
            surface = host.enterprisePageSurface;
            reference = grant.reference; subject = grant.subject; project = grant.project; epoch = grant.geoEpoch;
        }

        bool Current() {
            return !closed && owner != null && owner == host.account && host.enterprise.SessionRevision == session
                && host.enterprisePageSurface == surface
                && grant.reference == reference && grant.subject == subject && grant.project == project
                && grant.geoEpoch == epoch && grant.state == "active" && grant.expires > Now();
        }

        public async void Open(StackPanel line, EnterpriseClient.Item[] items) {
            if (!Current() || !line.IsLoaded || line.Children.Count == 0 ||
                !GeoGrantMatches(items, reference, subject, project, epoch, Now())) return;
            // The existing return button remains the final child.
            line.Children.Insert(line.Children.Count - 1, group);
            group.Unloaded += delegate { Close(); };
            group.Children.Add(EnterpriseLabel("已购品牌　" + subject, BodySize, true));
            group.Children.Add(websiteLabel);
            System.Windows.Automation.AutomationProperties.SetName(website,"官网网址");
            group.Children.Add(website);
            group.Children.Add(actions);
            start = host.EnterprisePrimary("开始AI优化", () => Run("optimize"));
            actions.Children.Add(start);
            refresh=Btn("查看结果", () => Run("read"));
            actions.Children.Add(refresh);
            export = Btn("确认导出", () => Run("export"));
            check = Btn("复查官网", () => Run("recheck"));
            actions.Children.Add(export);
            actions.Children.Add(check);
            history = Btn("历史记录", () => Run("history"));
            newer = Btn("较新记录", () => Run("history",true));
            history.Visibility=newer.Visibility=Visibility.Collapsed;
            actions.Children.Add(history);
            actions.Children.Add(newer);
            export.Visibility=check.Visibility=Visibility.Collapsed;
            notice.Margin=new Thickness(0,8,0,4);
            result.Margin=new Thickness(0,6,0,6);
            result.LineHeight=22;
            website.TextChanged+=delegate {
                if(busy||closed)return;
                history.Visibility=Visibility.Collapsed;
                if(!ready)return;
                result.Text=""; ready=false;
                check.Visibility=export.Visibility=Visibility.Collapsed;
                check.IsEnabled=export.IsEnabled=false;
                start.Content="开始AI优化";
                notice.Text="网址已修改，重新优化后即可查看新结果。";
            };
            notice.TextWrapping = result.TextWrapping = TextWrapping.Wrap;
            group.Children.Add(notice);
            group.Children.Add(result);
            expiry.Interval = TimeSpan.FromSeconds(1);
            expiry.Tick += delegate { if (!Current()) Close(); };
            expiry.Start();
            await Perform("read");
        }

        void Close() {
            if (closed) return;
            closed = true;
            expiry.Stop();
            recent.Clear();
            previous=viewing=0;
            revision = null;
            website.Clear();
            result.Text = "";
            group.Children.Clear();
            notice.Text = "项目权限或账号已变更，请返回服务重新核对。";
            group.Children.Add(notice);
        }

        internal static Dictionary<string,object> Request(string op, string reference, string subject,
                string project, long epoch, long? revision, string url, long selected=0) {
            if (!(op=="read" || op=="optimize" || op=="export" || op=="recheck" || op=="history") ||
                (op=="history" ? !(selected>0 && selected<revision) : selected!=0) ||
                !GeoIdentityPart(reference) || !GeoIdentityPart(subject) || !GeoIdentityPart(project) ||
                epoch<=0 || (op!="read" && !(revision>=0))) throw new InvalidDataException();
            var body = new Dictionary<string,object> {
                {"action","geo_business"},{"operation",op},{"reference",reference},
                {"subject",subject},{"project",project},{"geoEpoch",epoch}
            };
            if (op!="read") body.Add("geoRevision",revision.Value);
            if (op=="optimize") body.Add("geoWebsite",url);
            if (op=="history") body.Add("geoHistoryRevision",selected);
            return body;
        }

        internal static bool Matches(EnterpriseClient.Item response, string reference, string subject,
                string project, long epoch, long? previous, long selected=0) {
            return response != null && response.reference==reference && response.subject==subject &&
                response.project==project && epoch>0 && response.geoEpoch==epoch &&
                response.geoRevision >= (previous ?? 0L) && response.geoHistoryRevision==selected &&
                (selected==0 || (selected>0 && selected<previous && response.geoRevision==previous &&
                 response.geoState=="ready" && response.geoPrevious>=0 && response.geoPrevious<selected &&
                 !String.IsNullOrWhiteSpace(response.geoDraft) && !String.IsNullOrWhiteSpace(response.geoWebsite) &&
                 GeoTime(response.geoReadAt,true)!="")) &&
                (response.geoState=="empty" || response.geoState=="pending" ||
                 response.geoState=="needs_source" || response.geoState=="ready") &&
                (String.IsNullOrEmpty(response.geoCheck) || response.geoCheck=="matched" ||
                 response.geoCheck=="not_found");
        }

        static string GeoTime(string raw,bool year=false) {
            DateTimeOffset parsed;
            if(!DateTimeOffset.TryParse(raw,System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal,out parsed))return "";
            return parsed.ToOffset(TimeSpan.FromHours(8)).ToString(year?"yyyy年MM月dd日 HH:mm":"MM月dd日 HH:mm")+"（北京时间）";
        }

        void Section(string heading,string value) {
            if(result.Inlines.Count>0) result.Inlines.Add(new System.Windows.Documents.Run("\n\n"));
            result.Inlines.Add(new System.Windows.Documents.Run(heading+"\n"){
                FontWeight=FontWeights.Bold,Foreground=System.Windows.Media.Brushes.MidnightBlue});
            result.Inlines.Add(new System.Windows.Documents.Run(value));
        }

        void HistoryControls(long older) {
            bool past=viewing>0;
            previous=older;
            websiteLabel.Visibility=website.Visibility=start.Visibility=past?Visibility.Collapsed:Visibility.Visible;
            history.Content=past?"更早记录":"历史记录";
            history.Visibility=older>0 && older<(past?viewing:revision.GetValueOrDefault()) ?
                Visibility.Visible:Visibility.Collapsed;
            newer.Visibility=recent.Count>0?Visibility.Visible:Visibility.Collapsed;
            refresh.Content=past?"返回当前":"查看结果";
        }

        void RenderHistory(EnterpriseClient.Item response,bool forward) {
            if(forward)recent.Pop();
            else if(viewing>0)recent.Push(viewing);
            viewing=response.geoHistoryRevision;
            ready=false;
            HistoryControls(response.geoPrevious);
            export.Visibility=check.Visibility=Visibility.Collapsed;
            refresh.Visibility=Visibility.Visible;
            notice.Text="历史记录（只读）　"+GeoTime(response.geoReadAt,true);
            result.Inlines.Clear();
            Section("当时官网网址",response.geoWebsite);
            RenderText(response,true);
        }

        void Render(EnterpriseClient.Item response) {
            viewing=0;
            recent.Clear();
            revision = response.geoRevision;
            HistoryControls(response.geoPrevious);
            ready = response.geoState=="ready";
            pending = response.geoState=="pending";
            if (!String.IsNullOrWhiteSpace(response.geoWebsite)) website.Text = response.geoWebsite;
            notice.Text = ready ? "优化稿已生成，AI 已按官网原文整理回答。" :
                pending ? "待处理，进度已保留。稍后可继续优化。" :
                response.geoState=="needs_source" ? "请核对官网网址和公开内容，再开始优化。" :
                "请输入本品牌的官网网址。";
            export.Visibility=check.Visibility=ready?Visibility.Visible:Visibility.Collapsed;
            refresh.Visibility=(ready||pending)?Visibility.Visible:Visibility.Collapsed;
            result.Inlines.Clear();
            if(!ready)return;
            RenderText(response,false);
        }

        void RenderText(EnterpriseClient.Item response,bool past) {
            string draft=response.geoDraft??"",suffix="\n官网："+response.geoWebsite;
            if(draft.EndsWith(suffix,StringComparison.Ordinal))draft=draft.Substring(0,draft.Length-suffix.Length);
            Section("问题",response.geoQuestion);
            Section("优化文案",draft);
            if(past)
                Section("当时官网复查",String.IsNullOrEmpty(response.geoCheck)?"尚未复查":
                    (response.geoCheck=="matched"?"当时已找到":"当时未找到")+"　"+GeoTime(response.geoCheckedAt,true));
            else if(!String.IsNullOrEmpty(response.geoCheck))
                Section("官网复查", (response.geoCheck=="matched"?"官网已有这段介绍，无需重复发布。":"官网尚未找到这段介绍。")+
                    "  "+GeoTime(response.geoCheckedAt));
            Section("原文来源",response.geoFacts);
        }

        async void Run(string op,bool forward=false) { await Perform(op,forward); }
        async Task Perform(string op,bool forward=false) {
            if (busy || closed || (viewing>0 && op!="read" && op!="history")) return;
            if (forward && recent.Count==0) return;
            long selected=op=="history"?(forward?recent.Peek():previous):0;
            if (!Current()) { Close(); return; }
            busy = true;
            actions.IsEnabled = false;
            website.IsReadOnly = true;
            try {
                string url = website.Text.Trim();
                if (op=="optimize") {
                    Uri uri;
                    if (!url.StartsWith("https://",StringComparison.Ordinal) || url.Any(c=>c<=32) ||
                        !Uri.TryCreate(url,UriKind.Absolute,out uri) || uri.Scheme!=Uri.UriSchemeHttps ||
                        String.IsNullOrEmpty(uri.Host) || !String.IsNullOrEmpty(uri.UserInfo)) {
                        notice.Text = "请填写以 https:// 开头的官网网址。"; return;
                    }
                }
                string destination = null;
                if (op=="export") {
                    if (!ready || !host.ConfirmEnterpriseAction("确认导出","将当前品牌的优化文案和原文来源保存到本机。","确认导出")) return;
                    var file = new Microsoft.Win32.SaveFileDialog { FileName="GEO.txt", Filter="文本文件|*.txt", OverwritePrompt=true };
                    if (file.ShowDialog(host)!=true) return;
                    destination = file.FileName;
                }
                if (!Current()) { Close(); return; }
                notice.Text = op=="optimize" ? "正在提交优化请求…" : "正在核对项目和结果…";
                var response = await host.enterprise.Send(Request(op,reference,subject,project,epoch,revision,url,selected));
                if (!Current() || !Matches(response,reference,subject,project,epoch,revision,selected)) {
                    Close(); return;
                }
                if (op=="history") { RenderHistory(response,forward); return; }
                if (op=="export" && (response.geoState!="ready" || response.geoRevision!=revision ||
                    String.IsNullOrWhiteSpace(response.geoExport))) { Close(); return; }
                Render(response);
                if (destination!=null && Current()) {
                    try {
                        File.WriteAllText(destination,response.geoExport,new System.Text.UTF8Encoding(true));
                        notice.Text = "已导出优化文案及原文来源。";
                    } catch (Exception) { notice.Text="文件未能保存，请核对保存位置。"; }
                    finally { response.geoExport=null; }
                }
            } catch (UnauthorizedAccessException) {
                bool active=Current();
                Close();
                if(active)host.HandleUnifiedDenial();
            }
            catch (OperationCanceledException) { Close(); }
            catch (Exception) {
                if (!Current()) { Close(); return; }
                result.Text = "";
                ready = false;
                viewing=0;
                recent.Clear();
                HistoryControls(0);
                refresh.Visibility=Visibility.Visible;
                check.Visibility=export.Visibility=Visibility.Collapsed;
                revision = null;
                notice.Text = "请求结果待核。请点击查看结果，确认进度后再操作。";
            } finally {
                busy = false;
                if (!closed) {
                    actions.IsEnabled = true;
                    website.IsReadOnly = pending || viewing>0;
                    start.Content = pending ? "继续AI优化" : ready ? "重新优化" : "开始AI优化";
                    start.IsEnabled = revision.HasValue && viewing==0;
                    export.IsEnabled = check.IsEnabled = ready;
                }
            }
        }
    }
}

// The metadata route does not issue the app grant generation. Only a live member
// object can locate this login's files. Never scan old files or fetch the shared inbox.
partial class Workspace {
    sealed class ApplicationWorkspace {
        internal string product,project,feature;
        internal long revision;

        internal static ApplicationWorkspace Parse(Dictionary<string,object> route){
            object product,project,feature,revision;
            if(route==null||route.Count!=4||!route.TryGetValue("product",out product)||
               !route.TryGetValue("project",out project)||!route.TryGetValue("feature",out feature)||
               !route.TryGetValue("revision",out revision)||!(revision is int||revision is long))
                throw new InvalidDataException();
            var scope=new ApplicationWorkspace{product=product as string,project=project as string,
                feature=feature as string,revision=Convert.ToInt64(revision)};
            if(!System.Text.RegularExpressions.Regex.IsMatch(scope.product??"",@"\A[a-z0-9-]{1,80}\z")||
               !System.Text.RegularExpressions.Regex.IsMatch(scope.project??"",@"\A[A-Za-z0-9_-]{1,100}\z")||
               !System.Text.RegularExpressions.Regex.IsMatch(scope.feature??"",@"\A[A-Za-z0-9_-]{1,100}\z")||
               scope.revision<=0||scope.revision>=9007199254740992L)throw new InvalidDataException();
            return scope;
        }
        internal bool SameScope(ApplicationWorkspace other){
            return other!=null&&project==other.project&&feature==other.feature&&product==other.product&&revision==other.revision;
        }
    }

    sealed class ApplicationDraft {
        internal readonly ApplicationWorkspace Scope;
        readonly string path;
        readonly byte[] entropy;
        byte[] suspended;
        internal int Selected;
        internal Action Capture;
        internal ApplicationDraft(string owner,EnterpriseClient.Item member,string subject,ApplicationWorkspace grant){
            Scope=grant;
            var slot=Guid.NewGuid().ToString("N");
            entropy=System.Text.Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer()
                .Serialize(new object[]{"Xuanjun/application-drafts/v1",owner,member.org,member.id,member.grantRevision,
                    subject,grant.product,grant.project,grant.feature,grant.revision,slot}));
            path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "XuanjunU1","ApplicationDrafts",slot+".bin");
        }
        byte[] Seal(string[] values){
            var bytes=System.Text.Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(values));
            try{return ProtectedData.Protect(bytes,entropy,DataProtectionScope.CurrentUser);}
            finally{Array.Clear(bytes,0,bytes.Length);}
        }
        string[] Unseal(byte[] encrypted){
            if(encrypted==null)return new string[3];
            var bytes=ProtectedData.Unprotect(encrypted,entropy,DataProtectionScope.CurrentUser);
            try{
                var data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<string[]>(System.Text.Encoding.UTF8.GetString(bytes));
                if(data==null||data.Length!=3)throw new InvalidDataException();
                return data;
            }finally{Array.Clear(bytes,0,bytes.Length);}
        }
        internal string[] Read(){return File.Exists(path)?Unseal(File.ReadAllBytes(path)):new string[3];}
        internal string[] Resume(){return Unseal(suspended);}
        internal void Suspend(string[] drafts,int selected){
            suspended=Seal(drafts);
            Selected=selected;
        }
        internal void Save(string[] saved){
            var bytes=Seal(saved);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    file.Write(bytes,0,bytes.Length);file.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<EnterpriseClient.Item,Dictionary<string,ApplicationDraft>>
        applicationDrafts=new System.Runtime.CompilerServices.ConditionalWeakTable<EnterpriseClient.Item,Dictionary<string,ApplicationDraft>>();

    async Task OpenUnifiedApplication(EnterpriseClient.Item app){
        var current=BeginEnterpriseNavigation();
        var owner=session;
        var member=account;
        var client=enterprise;
        var revision=client.SessionRevision;
        if(!UnifiedBusinessActive()||!SameMember(client.UnifiedMember,member)||!HasUnifiedMember(member)||
           !app.active||String.IsNullOrWhiteSpace(app.subject))return;
        var identity=client.UnifiedMember;
        string subject=app.subject;
        var local=applicationDrafts.GetOrCreateValue(identity);
        Func<bool> bound=()=>session==owner&&enterprise==client&&client.SessionRevision==revision&&
            client.UnifiedMember==identity&&SameMember(identity,account)&&HasUnifiedMember(identity)&&UnifiedBusinessActive();
        Func<Task<ApplicationWorkspace>> readScope=async()=>{
            if(!bound())throw new OperationCanceledException();
            var route=await client.SendWorkforce<Dictionary<string,object>>(new{action="service_application_mount",subject});
            if(!bound())throw new OperationCanceledException();
            return ApplicationWorkspace.Parse(route);
        };
        ApplicationWorkspace grant=null;
        try{grant=await readScope();}
        catch(OperationCanceledException){return;}
        catch(UnauthorizedAccessException){}
        catch(Exception error){
            if(current()&&bound()){
                var connectionError=error as System.Net.WebException;
                if(connectionError==null||connectionError.Status==System.Net.WebExceptionStatus.ProtocolError)
                    local.Remove(subject);
                ShowAccountNotice("未能核对应用授权，本机文件已保留。请重新进入。");
            }
            return;
        }
        if(!current()||!bound())return;
        if(grant==null){
            local.Remove(subject);
            await EnterpriseMyApplications();
            return;
        }
        ApplicationDraft draft;
        if(!local.TryGetValue(subject,out draft)||!grant.SameScope(draft.Scope))
            local[subject]=draft=new ApplicationDraft(owner.Id,identity,subject,grant);
        string[] saved,drafts;
        try{
            // WPF can defer Unloaded until after the replacement page has been built.
            if(draft.Capture!=null)draft.Capture();
            saved=draft.Read();
            drafts=draft.Resume();
        }catch(Exception error){
            if(!CustomerDraftStorageError(error))throw;
            ShowAccountNotice("当前无法读取本机草稿，原文件已保留。请稍后重试。");
            return;
        }
        var name=app.name??subject;
        var page=AccountPage("我的应用");
        var title=(DockPanel)page.Children[0];
        title.Children.Clear();
        Action capture=null;
        Add(title,CommandButton(EnterpriseAccountText("返回我的应用"),async()=>{
            if(draft.Capture!=capture||!bound())return;
            try{capture();}
            catch(System.Security.Cryptography.CryptographicException){
                ShowAccountNotice("暂时无法保留本机草稿，请保留原稿后重试。");
                return;
            }
            await EnterpriseMyApplications();
        }),Dock.Right);
        var heading=EnterpriseLabel(name,PageSize,true);
        heading.TextWrapping=TextWrapping.Wrap;title.Children.Add(heading);
        Func<bool> visible=()=>draft.Capture==capture&&ReferenceEquals(page,enterprisePageSurface)&&ReferenceEquals(account,member)&&
            bound()&&page.IsLoaded;
        var project=EnterpriseLabel(member.company+" · 项目 "+grant.project,SectionSize,true);
        project.TextWrapping=TextWrapping.Wrap;
        page.Children.Add(project);

        var labels=new[]{"开发","维护","沟通"};
        var captions=new[]{"保存开发草稿","保存维护草稿","保存沟通草稿"};
        var tabs=new WrapPanel{Margin=new Thickness(0,10,0,8)};
        page.Children.Add(tabs);
        var editor=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxLength=2000,MinHeight=96,
            MaxHeight=180,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(10),
            IsUndoEnabled=false,Margin=new Thickness(0,0,0,8)};
        page.Children.Add(editor);
        var actions=new WrapPanel();
        page.Children.Add(actions);
        var notice=EnterpriseLabel("");
        notice.TextWrapping=TextWrapping.Wrap;page.Children.Add(notice);
        int selected=0;
        bool busy=false,closed=false;
        int checkVersion=0;
        var nextCheck=DateTime.UtcNow.AddSeconds(4);
        const string boundary="仅在本机加密保存，本次登录且授权有效时可重开。不会提交需求或发送消息。";
        Action showState=()=>{
            notice.Text=(editor.Text==saved[selected]?"本机已保存。":
                editor.Text.Length>0?"当前修改尚未保存。":"")+boundary;
        };
        TextChangedEventHandler remember=(s,e)=>{
            if(closed)return;
            drafts[selected]=editor.Text;
            showState();
        };
        editor.TextChanged+=remember;
        capture=()=>draft.Suspend(drafts,selected);
        draft.Capture=capture;
        Action clear=()=>{
            if(draft.Capture==capture)draft.Capture=null;
            closed=true;editor.TextChanged-=remember;
            editor.Clear();
            Array.Clear(drafts,0,drafts.Length);Array.Clear(saved,0,saved.Length);
        };
        Action<bool> closeScope=retainDraft=>{
            if(draft.Capture!=capture)return;
            if(retainDraft){
                try{capture();}
                catch(System.Security.Cryptography.CryptographicException){retainDraft=false;}
            }
            ApplicationDraft cached;
            if(!retainDraft&&local.TryGetValue(subject,out cached)&&cached==draft)local.Remove(subject);
            clear();
            page.Children.Clear();
            page.Children.Add(EnterpriseLabel("无法继续确认本次应用授权。原本机文件已保留，请返回我的应用。"));
            page.Children.Add(CommandButton(EnterpriseAccountText("返回我的应用"),EnterpriseMyApplications));
        };
        Func<bool,bool,Task> request=async (write,monitor)=>{
            if(closed||!visible()||busy)return;
            if(write&&String.IsNullOrWhiteSpace(editor.Text)){notice.Text="请先填写内容。";editor.Focus();return;}
            int check=++checkVersion;
            if(monitor)nextCheck=DateTime.MaxValue;
            else{busy=true;actions.IsEnabled=tabs.IsEnabled=false;editor.IsReadOnly=true;}
            try{
                var result=await readScope();
                if(check!=checkVersion||closed||!visible())return;
                if(!grant.SameScope(result)){closeScope(false);return;}
                if(monitor)return;
                try{
                    var latest=draft.Read();
                    if(write){
                        latest[selected]=editor.Text;
                        draft.Save(latest);
                    }
                    saved=latest;
                    showState();
                }catch(Exception error){
                    if(!CustomerDraftStorageError(error))throw;
                    notice.Text="本机文件读写失败，未外发。请保留原稿后重试。";
                }
            }catch(System.Net.WebException error){
                if(check==checkVersion&&!closed&&page==enterprisePageSurface&&page.IsLoaded)
                    closeScope(bound()&&error.Status!=System.Net.WebExceptionStatus.ProtocolError);
            }catch(Exception){
                if(check==checkVersion&&!closed&&page==enterprisePageSurface&&page.IsLoaded)closeScope(false);
            }finally{
                if(check==checkVersion)nextCheck=DateTime.UtcNow.AddSeconds(4);
                if(!monitor&&!closed){busy=false;actions.IsEnabled=tabs.IsEnabled=true;editor.IsReadOnly=false;}
            }
        };
        var submit=CommandButton("",()=>request(true,false),true);
        actions.Children.Add(submit);
        actions.Children.Add(CommandButton(EnterpriseAccountText("刷新"),()=>request(false,false)));
        Action<int> select=i=>{
            selected=i;editor.Text=drafts[i]??saved[i]??"";
            submit.Content=captions[i];
            System.Windows.Automation.AutomationProperties.SetName(editor,captions[i]);
            for(int j=0;j<tabs.Children.Count;j++){
                var tab=(Button)tabs.Children[j];
                tab.Background=Ink(i==j?"#DDEBFF":"#FFFFFF");
                tab.FontWeight=i==j?FontWeights.Bold:FontWeights.Normal;
            }
            showState();
        };
        for(int i=0;i<labels.Length;i++){
            int choice=i;
            var tab=Btn(labels[i],()=>select(choice));
            tab.Template=EnterpriseButtonFace;tab.Margin=new Thickness(0,0,8,0);
            tabs.Children.Add(tab);
        }
        select(draft.Selected);
        EventHandler recheck=async(s,e)=>{
            if(DateTime.UtcNow>=nextCheck)await request(false,true);
        };
        expireBenefit.Tick+=recheck;
        Activated+=recheck;
        page.Unloaded+=(s,e)=>{
            expireBenefit.Tick-=recheck;Activated-=recheck;
            if(closed)return;
            try{if(draft.Capture==capture)capture();}
            catch(System.Security.Cryptography.CryptographicException){local.Remove(subject);}
            finally{clear();}
        };
    }
}
