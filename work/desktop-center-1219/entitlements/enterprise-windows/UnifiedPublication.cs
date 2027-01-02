using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

partial class Workspace {
    sealed class PublicationModel {
        public string id {get;set;}
        public string name {get;set;}
        public string revision {get;set;}
        public string quotaType {get;set;}
        public bool stale {get;set;}
        public long? remaining {get;set;}
        public long? reserved {get;set;}

        internal long? Stock {
            get {
                if(stale || quotaType!="tokens" || String.IsNullOrWhiteSpace(revision) ||
                   !remaining.HasValue || !reserved.HasValue || remaining<0 || reserved<0) return null;
                return Math.Max(0L,remaining.Value-reserved.Value);
            }
        }
    }

    sealed class PostingAccount {
        public string id {get;set;}
        public string label {get;set;}
        public PublicationModel[] models {get;set;}
    }

    sealed class PostingProvider {
        public string id {get;set;}
        public string name {get;set;}
        public PublicationModel[] models {get;set;}
        public PostingAccount[] accounts {get;set;}
    }

    sealed class PublicationOptions {
        public PostingProvider[] providers {get;set;}
        public long? balanceFen {get;set;}
    }

    sealed class PublicationReceipt {
        public string reason {get;set;}
        public string listing {get;set;}
    }

    sealed class PriceDraft {
        internal bool selected;
        internal string rate="", quantity="";
    }

    sealed class PublicationDraft {
        internal string title="", detail="", rate="", budget="", search="", currency="CNY";
        internal string provider, account, model;
        internal bool automatic=true;
        internal readonly Dictionary<string,PriceDraft> lines=new Dictionary<string,PriceDraft>();
    }

    readonly PublicationDraft[] publicationDrafts=new PublicationDraft[2];

    void UnifiedPublication(bool supplier,DockPanel bar,Button selected) {
        int seq=++marketGeneration;
        panel.Children.Clear();
        scroll.ScrollToTop();
        if(bar!=null) {
            SelectCollaborationTab(bar,selected);
            panel.Children.Add(bar);
        } else panel.Children.Add(Btn("返回任务协作",()=>ShowView("任务协作")));
        panel.Children.Add(Text(supplier?"发布 Token · 报价草稿":"发布任务 · 报价草稿",20,true));
        if(session==null) {
            panel.Children.Add(Primary("登录",()=>ShowLogin()));
            return;
        }
        int page=supplier?1:0;
        if(publicationDrafts[page]==null)publicationDrafts[page]=new PublicationDraft();
        new PublicationForm(this,seq,supplier,publicationDrafts[page]).Load();
    }

    sealed class PublicationForm {
        readonly Workspace host;
        readonly int seq;
        readonly bool supply;
        readonly PublicationDraft draft;
        readonly StackPanel form=new StackPanel();
        readonly TextBlock status=Text(""),estimate=Text("");
        readonly Button review,submit;
        PostingProvider[] providers=new PostingProvider[0];
        string directoryNotice="";
        bool readyToPublish;
        PostingProvider provider;
        PostingAccount account;
        long? balance;
        static readonly CultureInfo culture=CultureInfo.InvariantCulture;

        internal PublicationForm(Workspace owner,int generation,bool supplier,PublicationDraft saved) {
            host=owner;seq=generation;supply=supplier;draft=saved;
            review=Btn("核对报价",()=>{string message;Prepare(out message);ShowStatus(message);});
            submit=host.Primary("确认发布",Publish);
            var body=new StackPanel();
            var viewport=new ScrollViewer { Content=body,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
            Action fit=()=>{
                double top=viewport.TranslatePoint(new Point(),host.panel).Y;
                viewport.MaxHeight=Math.Max(0,Math.Floor(host.scroll.ViewportHeight-top)-2);
            };
            ScrollChangedEventHandler resize=(s,e)=>{if(e.OriginalSource==host.scroll&&e.ViewportHeightChange!=0)fit();};
            viewport.Loaded+=(s,e)=>{host.scroll.ScrollChanged+=resize;fit();};
            viewport.Unloaded+=(s,e)=>host.scroll.ScrollChanged-=resize;
            host.panel.Children.Add(viewport);
            body.Children.Add(form);
            body.Children.Add(review);
            body.Children.Add(status);
            body.Children.Add(submit);
            body.Children.Add(new Expander { Header="交接与分段对账",Margin=new Thickness(4,12,4,0),
                Content=Text("暂停后核对本段用量。换人时只转交已验收且选中的成果，新段重新报价。对话、执行和绘图按实际模型及约定单价分列。") });
        }

        void ShowStatus(string message) {
            status.Text=message;
            status.UpdateLayout();
            status.BringIntoView();
        }

        void Busy(bool busy) {
            form.IsEnabled=!busy;
            review.IsEnabled=!busy&&providers.Length>0;
            submit.IsEnabled=!busy&&readyToPublish;
        }

        internal async void Load() {
            Busy(true);
            status.Text="正在读取授权模型与额度…";
            var options=await host.MarketCall<PublicationOptions>(new{op="publish_options"},status,seq);
            if(seq!=host.marketGeneration)return;
            bool received=options!=null&&options.providers!=null;
            providers=received?options.providers:new PostingProvider[0];
            directoryNotice=!received?"未取得已授权模型目录，请刷新后重试。":
                providers.Length==0?"当前没有可用的授权模型，请刷新后重试。":"";
            balance=options==null?null:options.balanceFen;
            Render();
            if(providers.Length>0)status.Text="公开后全平台已验证客户可见，请勿填写密钥。草稿仅保留在本次会话。";
            Busy(false);
        }

        TextBox Field(Panel parent,string label,string initial,Action<string> update,int length=100) {
            var input=new TextBox { Text=initial,Padding=new Thickness(10,6,10,6),Margin=new Thickness(4),MaxLength=length };
            AutomationProperties.SetName(input,label);
            input.TextChanged+=(s,e)=>{update(input.Text);Changed();};
            parent.Children.Add(input);
            return input;
        }

        TextBox Labeled(string label,string initial,Action<string> update,int length=100) {
            form.Children.Add(Text(label,14,true));
            return Field(form,label,initial,update,length);
        }

        static void Choice(WrapPanel list,string name,bool selected,Action choose) {
            var button=Btn(name,choose);
            if(selected){button.Background=Ink("#0759c7");button.Foreground=Brushes.White;}
            list.Children.Add(button);
        }

        bool Visible(PostingProvider item) {
            return item.name.IndexOf(draft.search.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
        }

        void Render() {
            form.Children.Clear();
            provider=providers.FirstOrDefault(p=>p.id==draft.provider);
            account=provider==null||provider.accounts==null?null:provider.accounts.FirstOrDefault(a=>a.id==draft.account);
            if(!supply) {
                Labeled("任务名称",draft.title,v=>draft.title=v,1000);
                var detail=Labeled("交付与验收要求",draft.detail,v=>draft.detail=v,1000);
                detail.AcceptsReturn=true;detail.TextWrapping=TextWrapping.Wrap;
                detail.MinLines=2;detail.MaxLines=5;detail.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            }
            var heading=new DockPanel();
            Add(heading,Btn(supply?"刷新余量":"刷新目录",Load),Dock.Right);
            heading.Children.Add(Text("模型厂商",14,true));
            form.Children.Add(heading);
            var buttons=new WrapPanel();
            var filter=Field(form,"搜索厂商",draft.search,v=>{
                draft.search=v;
                for(int i=0;i<providers.Length;i++)buttons.Children[i].Visibility=Visible(providers[i])?Visibility.Visible:Visibility.Collapsed;
            });
            filter.ToolTip="搜索厂商";
            foreach(var p in providers) {
                Choice(buttons,p.name,p==provider,()=>{
                    if(p==provider)return;
                    draft.provider=p.id;draft.account=draft.model=null;draft.rate="";
                    draft.lines.Clear();draft.automatic=true;Render();
                });
                if(!Visible(p))buttons.Children[buttons.Children.Count-1].Visibility=Visibility.Collapsed;
            }
            form.Children.Add(buttons);
            if(supply)SupplyRows();
            else TaskFields();
            form.Children.Add(Text("币种 · 每百万 Token",13));
            var currency=new ComboBox { ItemsSource=new[]{"CNY","USDT"},SelectedItem=draft.currency,
                Margin=new Thickness(4),Padding=new Thickness(8) };
            AutomationProperties.SetName(currency,"币种");
            currency.SelectionChanged+=(s,e)=>{
                if(currency.SelectedItem!=null&&draft.currency!=(string)currency.SelectedItem) {
                    draft.currency=(string)currency.SelectedItem;
                    Render();
                }
            };
            form.Children.Add(currency);
            if(supply) {
                form.Children.Add(Text("成交后从供应方收入中扣取 5% 平台手续费，需求方不另付。未使用的预留金额不收手续费。",13));
                form.Children.Add(estimate);
            }
            Changed();
        }

        void TaskFields() {
            if(provider!=null) {
                form.Children.Add(Text("任务模型",14,true));
                var choices=new WrapPanel();
                foreach(var m in provider.models??new PublicationModel[0]) {
                    Choice(choices,m.name,m.id==draft.model,()=>{
                        if(m.id==draft.model)return;
                        draft.model=m.id;draft.rate="";Render();
                    });
                }
                form.Children.Add(choices);
            }
            Labeled("单价（"+draft.currency+" / 每百万 Token）",draft.rate,v=>draft.rate=v);
            Labeled("预算上限（"+draft.currency+"）",draft.budget,v=>draft.budget=v);
            form.Children.Add(Text("钱包可用 "+(draft.currency=="CNY"&&balance.HasValue?Money(balance.Value):"未取得")));
        }

        void SupplyRows() {
            if(provider==null)return;
            var accounts=provider.accounts??new PostingAccount[0];
            if(accounts.Length==0){form.Children.Add(Text("没有可用的已绑定账号。"));return;}
            form.Children.Add(Text("已绑定账号",14,true));
            var choices=new WrapPanel();
            foreach(var a in accounts) {
                Choice(choices,a.label,a==account,()=>{
                    if(a==account)return;
                    draft.account=a.id;draft.lines.Clear();draft.automatic=true;Render();
                });
            }
            form.Children.Add(choices);
            if(account==null)return;
            var auto=new CheckBox {Content="自动获取可上架余量",IsChecked=draft.automatic,Margin=new Thickness(4,8,4,4)};
            RoutedEventHandler toggleAuto=(s,e)=>{draft.automatic=auto.IsChecked==true;Render();};
            auto.Checked+=toggleAuto;auto.Unchecked+=toggleAuto;
            form.Children.Add(auto);
            form.Children.Add(Text("勾选至少三个模型 · 单位为百万 Token",13));
            foreach(var m in account.models??new PublicationModel[0]) {
                PriceDraft line;
                if(!draft.lines.TryGetValue(m.id,out line))draft.lines[m.id]=line=new PriceDraft();
                var stock=m.Stock;
                if(!stock.HasValue||stock.Value==0)line.selected=false;
                var row=new WrapPanel();
                var check=new CheckBox { Content=m.name,IsChecked=line.selected,IsEnabled=stock>0,Margin=new Thickness(4,10,8,4) };
                RoutedEventHandler toggle=(s,e)=>{line.selected=check.IsChecked==true;Changed();};
                check.Checked+=toggle;check.Unchecked+=toggle;
                row.Children.Add(check);
                row.Children.Add(Text(stock.HasValue?"剩余 "+Millions(m.remaining.Value)+" · 已预留 "+Millions(m.reserved.Value)+" · 可上架 "+Millions(stock.Value):"余量待核实，暂不可上架。",13));
                form.Children.Add(row);
                if(!(stock>0))continue;
                var prices=new WrapPanel();
                if(!draft.automatic) {
                    prices.Children.Add(Text("上架量"));
                    Field(prices,m.name+" 上架量",line.quantity,v=>line.quantity=v).Width=128;
                }
                prices.Children.Add(Text("单价（"+draft.currency+" / 每百万 Token）"));
                Field(prices,m.name+" 单价",line.rate,v=>line.rate=v).Width=128;
                form.Children.Add(prices);
            }
        }

        static string Millions(long count){return (count/1000000m).ToString("0.######",culture);}
        string Money(decimal fen){return draft.currency+" "+(fen/100m).ToString("F2",culture);}

        static long Units(string input,int digits) {
            var text=input;
            if(text.Any(ch=>ch!='.'&&(ch<'0'||ch>'9')))return 0;
            var point=text.IndexOf('.');
            if(point==0||point==text.Length-1||(point>=0&&text.Length-point-1>digits))return 0;
            decimal n;
            if(!Decimal.TryParse(text,NumberStyles.AllowDecimalPoint,culture,out n)||n<=0)return 0;
            if(digits==2)return n<=10000000000m?(long)(n*100m):0;
            return n<=long.MaxValue/1000000m?(long)(n*1000000m):0;
        }

        void Changed() {
            status.Text=directoryNotice;
            string ignored;
            readyToPublish=Prepare(out ignored)!=null;
            submit.IsEnabled=form.IsEnabled&&readyToPublish;
        }

        Dictionary<string,object> Prepare(out string message) {
            estimate.Text="";estimate.Visibility=Visibility.Collapsed;
            if(providers.Length==0){message=directoryNotice;return null;}
            message="请选择已登记的模型厂商。";
            if(provider==null||!Visible(provider))return null;
            var payload=new Dictionary<string,object> {
                {"op",supply?"publish_supply":"publish_task"},{"providerId",provider.id},{"currency",draft.currency}
            };
            var summary=new StringBuilder(provider.name);
            if(supply) {
                message="请选择已绑定的账号。";
                if(account==null)return null;
                summary.Append(" · ").AppendLine(account.label);
                var lines=new List<object>();
                var ids=new HashSet<string>(StringComparer.Ordinal);
                decimal totalFen=0;
                foreach(var m in account.models??new PublicationModel[0]) {
                    PriceDraft line;
                    if(!draft.lines.TryGetValue(m.id,out line)||!line.selected)continue;
                    message="所选模型重复，请刷新后重新选择。";
                    if(!ids.Add(m.id))return null;
                    long max=m.Stock??0;
                    long count=draft.automatic?max:Units(line.quantity,6);
                    message=m.name+" 的上架量须大于零且小于可上架量，最多六位小数。";
                    if(count<=0||(!draft.automatic&&count>=max))return null;
                    long rate=Units(line.rate,2);
                    message=m.name+" 的单价须大于零，最多两位小数。";
                    if(rate==0)return null;
                    lines.Add(new {modelId=m.id,quantity=count,rateFen=rate,revision=m.revision});
                    totalFen+=Decimal.Round((count/1000000m)*rate,0,MidpointRounding.AwayFromZero);
                    summary.Append(m.name).Append(" · ").Append(Millions(count)).Append(" 百万 Token · ").Append(Money(rate)).AppendLine(" / 百万 Token");
                }
                message="请至少选择三个可用模型并分别标价。";
                if(lines.Count<3)return null;
                payload["accountId"]=account.id;payload["automatic"]=draft.automatic;payload["lines"]=lines;
                if(draft.currency=="CNY") {
                    decimal fee=Decimal.Round(totalFen*0.05m,0,MidpointRounding.AwayFromZero);
                    estimate.Text=String.Format(culture,"按全额成交估算\n平台手续费（5%） ¥{0:F2}\n供应方实收 ¥{1:F2}",fee/100m,(totalFen-fee)/100m);
                    estimate.Visibility=Visibility.Visible;
                }
            } else {
                var model=(provider.models??new PublicationModel[0]).FirstOrDefault(x=>x.id==draft.model);
                message="请选择该厂商的任务模型。";
                if(model==null)return null;
                message="请填写任务名称和交付与验收要求。";
                if(String.IsNullOrWhiteSpace(draft.title)||String.IsNullOrWhiteSpace(draft.detail))return null;
                long rate=Units(draft.rate,2),budget=Units(draft.budget,2);
                message="单价和预算上限须大于零，最多两位小数。";
                if(rate==0||budget==0)return null;
                payload["modelId"]=model.id;payload["title"]=draft.title.Trim();payload["detail"]=draft.detail.Trim();
                payload["rateFen"]=rate;payload["budgetFen"]=budget;
                summary.Append(" · ").AppendLine(model.name).AppendLine(draft.title.Trim()).AppendLine(draft.detail.Trim())
                    .Append(Money(rate)).Append(" / 百万 Token · 预留 ").Append(Money(budget));
            }
            message=summary.ToString();
            if(draft.currency!="CNY")message+="\n当前未接入此币种，草稿已保留。";
            else if(!supply&&!balance.HasValue)message+="\n未取得可用余额，暂不能预留预算。";
            else if(!supply&&balance.Value<Units(draft.budget,2))message+="\n余额不足，请调整预算。";
            else return payload;
            return null;
        }

        async void Publish() {
            string summary;
            var data=Prepare(out summary);
            ShowStatus(summary);
            if(data==null||host.marketGeneration!=seq)return;
            if(supply)summary+=estimate.Text;
            if(MessageBox.Show(summary,"确认公开给全平台已验证客户",MessageBoxButton.YesNo,
                MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(host.marketGeneration!=seq)return;
            var key=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(data);
            data["request"]=host.RequestFor(key);
            Busy(true);
            var result=await host.MarketCall<PublicationReceipt>(data,status,seq);
            if(seq!=host.marketGeneration)return;
            Busy(false);
            if(result==null){ShowStatus(status.Text);return;}
            if(String.IsNullOrEmpty(result.listing)||!String.IsNullOrEmpty(result.reason)) {
                switch(result.reason) {
                    case "SUPPLY_UNAVAILABLE":status.Text="账号或可用模型已变化，请刷新后重新选择。";break;
                    case "QUOTE_CHANGED":status.Text="额度版本已变化，请刷新后重新核对。";break;
                    case "INSUFFICIENT_QUOTA":status.Text="可上架余量不足，请刷新后调整。";break;
                    case "BUDGET_UNAVAILABLE":status.Text="未能预留预算，请核对余额后重试。";break;
                    default:status.Text="未取得发布回执，请先核对发布记录。";break;
                }
                ShowStatus(status.Text);
                return;
            }
            host.marketRequests.Remove(key);
            host.publicationDrafts[supply?1:0]=null;
            host.showMyCollaboration=false;
            host.findTasks=!supply;
            host.ShowView("任务协作");
        }
    }
}
