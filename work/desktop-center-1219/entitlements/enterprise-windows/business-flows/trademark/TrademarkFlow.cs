using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using Microsoft.Win32;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Json = System.Collections.Generic.Dictionary<string, object>;

namespace Xuanjun.BusinessFlows
{
    public static class TrademarkFlow
    {
        internal static void ConnectReader(FrameworkElement element,Func<byte[],System.Threading.Tasks.Task<string>> read){
            var screen=element as View;if(screen!=null)screen.readName=read;
        }
        internal static void ConnectText(FrameworkElement element,Func<string,System.Threading.Tasks.Task<string>> provider){
            var screen=element as View;
            if(screen!=null&&provider!=null)screen.ConnectText(provider);
        }
        public static FrameworkElement Create(Func<string,string> request)
        {
            return CreateWithDraft(request, null);
        }
        public static FrameworkElement CreateWithDraft(Func<string,string> request, Dictionary<string,string> draft)
        {
            var view = new View(request);
            view.RestoreDraft(draft);
            view.Start();
            return view;
        }
        internal static string PreparedFields(FrameworkElement element,string order,string title,string preparation)
        {
            var view=element as View;
            return view==null||!view.IsLoaded?null:view.PreparedFields(order,title,preparation);
        }
        internal static string AssistantFacts(FrameworkElement view){var f=view as View;return f==null?"":f.AssistantFacts();}
        public static bool HasPendingInput(FrameworkElement element)
        {
            var view=element as View;
            return view!=null && view.HasPendingInput();
        }
        public static void Dispose(FrameworkElement view)
        {
            var v = view as View;
            if (v == null) return;
            if (v.Dispatcher.CheckAccess()) v.Close();
            else v.Dispatcher.Invoke(new Action(v.Close));
        }

        internal static BitmapSource DecodeArtwork(byte[] data)
        {
            if(data==null || data.Length<8 || data.Length>15*1024*1024)
                throw new InvalidDataException();
            using(var stream=new MemoryStream(data,false))
            {
                BitmapDecoder decoder;
                if(data[0]==0xff && data[1]==0xd8)
                    decoder=new JpegBitmapDecoder(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                else if(data[0]==137 && data[1]==80 && data[2]==78 && data[3]==71)
                    decoder=new PngBitmapDecoder(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                else throw new InvalidDataException();
                var frame=decoder.Frames[0];
                if(frame.PixelWidth<1 || frame.PixelHeight<1 || (long)frame.PixelWidth*frame.PixelHeight>24000000)
                    throw new InvalidDataException();
                var preview=new WriteableBitmap(frame);
                preview.Freeze();
                return preview;
            }
        }

        internal sealed class Group
        {
            internal string Code = "", Entries = "";
        }
        internal static bool ValidCoverage(object value)
        {
            var items=value as System.Collections.IList;
            return items!=null && items.Cast<object>().All(item=>SearchLine(item as string));
        }
        static bool SearchLine(string text)
        {
            return HasVisibleText(text) && !text.Any(c=>Char.IsControl(c) || c=='\u2028' || c=='\u2029' ||
                (c>='\u202a' && c<='\u202e') || (c>='\u2066' && c<='\u2069'));
        }
        internal static bool HasVisibleText(string value)
        {
            if(value==null)return false;
            for(int i=0;i<value.Length;i++){
                var kind=CharUnicodeInfo.GetUnicodeCategory(value,i);
                if(Char.IsSurrogatePair(value,i))i++;
                if(kind==UnicodeCategory.Format || kind==UnicodeCategory.Control ||
                   kind==UnicodeCategory.NonSpacingMark || kind==UnicodeCategory.EnclosingMark ||
                   kind==UnicodeCategory.SpacingCombiningMark || kind==UnicodeCategory.Surrogate ||
                   kind==UnicodeCategory.SpaceSeparator || kind==UnicodeCategory.LineSeparator ||
                   kind==UnicodeCategory.ParagraphSeparator)continue;
                return true;
            }
            return false;
        }
        internal static int Category(string input)
        {
            int n;
            var text = (input ?? "").Trim();
            return text.Length <= 2 && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n)
                && n >= 1 && n <= 45 ? n : 0;
        }
        internal static string[] Items(string input)
        {
            return (input ?? "").Split(new[]{'、','，',',','；',';','\r','\n'})
                .Select(x=>x.Trim()).Where(HasVisibleText).Distinct(StringComparer.Ordinal).ToArray();
        }
        internal sealed class Estimate
        {
            internal readonly SortedDictionary<int,HashSet<string>> Classes = new SortedDictionary<int,HashSet<string>>();
            internal bool Valid;
            internal bool Standard { get { return Valid && Classes.Count == 1 && Classes.First().Value.Count <= 10; } }
            internal static long Fee(int count){
                return count<=0?0:27000L+2700L*Math.Max(0,count-10);
            }
            internal static string Breakdown(int count){
                int extra=Math.Max(0,count-10);
                string prefix="电子版网上申请（接受电子发文）\n";
                if(count==0)return prefix+"本类未选项目 · ¥270 含 10 项，超出每项 ¥27";
                return prefix+"本类已选 "+count+" 项 · 预计官费 "+Amount(Fee(count))+"\n"+
                    (extra>0?"基础费 ¥270 + 超出 "+extra+" 项 × ¥27 = "+Amount(Fee(count)):
                     count==10?"已选满基础 10 项，再选 1 项加收 ¥27":"基础费含 10 项，还可选 "+(10-count)+" 项，超出每项 ¥27");
            }
            internal long OfficialFen { get { return Valid ? Classes.Values.Sum(v=>Fee(v.Count)) : 0; } }
            internal Estimate(IEnumerable<Group> groups)
            {
                foreach (var g in groups)
                {
                    int code = Category(g.Code);
                    var entries = Items(g.Entries);
                    if (code == 0 || entries.Length == 0) return;
                    if (!Classes.ContainsKey(code)) Classes.Add(code,new HashSet<string>(StringComparer.Ordinal));
                    Classes[code].UnionWith(entries);
                }
                Valid = Classes.Count > 0;
            }
        }
        static object Get(Json row,string key)
        {
            object val;
            return row!=null && row.TryGetValue(key,out val) ? val : null;
        }
        static string Str(Json row,string key) { return (Get(row,key) as string ?? "").Trim(); }
        static bool Yes(Json row,string key) { return true.Equals(Get(row,key)); }
        static long Number(Json row,string key)
        {
            var o=Get(row,key);
            return o is int || o is long ? Convert.ToInt64(o) : -1;
        }
        static string Amount(long fen) { return "¥"+(fen/100m).ToString("0.##",CultureInfo.InvariantCulture); }
        internal static bool ValidAmount(Json price)
        {
            long total=Number(price,"priceFen"), off=Number(price,"deductionFen"), net=Number(price,"netFen");
            long count=Number(price,"discountCount");
            return total>0 && off>=0 && off<=total && net==total-off && count==(off>0 ? 1 : 0)
                && Str(price,"currency")=="CNY" && Number(price,"units")==1;
        }
        static bool EvidenceNumber(string text)
        {
            if(!SearchLine(text))return false;
            int length=0;
            for(int i=0;i<text.Length;i++){
                if(++length>100)return false;
                if(text[i]==' ')continue;
                var kind=CharUnicodeInfo.GetUnicodeCategory(text,i);
                if(Char.IsSurrogatePair(text,i))i++;
                if(kind==UnicodeCategory.Format||kind==UnicodeCategory.Surrogate||
                   kind==UnicodeCategory.PrivateUse||kind==UnicodeCategory.OtherNotAssigned||
                   kind==UnicodeCategory.SpaceSeparator)return false;
            }
            return true;
        }
        internal static string Evidence(Json node)
        {
            DateTimeOffset date;
            string time=Str(node,"updatedAt");
            string proof=Str(node,"evidenceRef");
            if (!Yes(node,"verified") || !EvidenceNumber(proof) ||
                !Equals(Get(node,"evidenceRef"),proof) || proof==Str(node,"reference") ||
                (node.ContainsKey("service") && Get(node,"service") as string!="trademark") ||
                !DateTimeOffset.TryParseExact(time,new[]{"yyyy-MM-dd'T'HH:mm:ssK","yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"},
                    CultureInfo.InvariantCulture,DateTimeStyles.None,out date) ||
                !(time.EndsWith("Z",StringComparison.Ordinal) || time.LastIndexOf('+')>10 || time.LastIndexOf('-')>10) ||
                date>DateTimeOffset.UtcNow)
                return "未核实";
            string label;
            switch(Str(node,"state"))
            {
                case "confirmed": label="已核实"; break;
                case "pending": label="办理中"; break;
                case "rejected": label="未通过"; break;
                case "revoked": label="已撤销"; break;
                default: return "未核实";
            }
            return label+"　"+Str(node,"evidenceRef")+"　"+time;
        }
        sealed class View : ScrollViewer
        {
            static readonly string[] Steps={"主体资料","标样与名称","类别与项目","材料及费用","官方办理","回执状态"};
            static readonly string[] Nodes={"submission","payment","acceptance","registration"};
            static readonly string[] Labels={"提交","缴费","受理","注册"};
            static readonly Brush Ink=ColorBrush("#18324F"), Blue=ColorBrush("#0754B6"),
                Line=ColorBrush("#C8D7E9"), Hint=ColorBrush("#475E78"), Light=ColorBrush("#F3F7FF");
            static Brush ColorBrush(string color)
            {
                var brush=(SolidColorBrush)new BrushConverter().ConvertFromString(color);
                brush.Freeze(); return brush;
            }
            readonly StackPanel panel=new StackPanel();
            readonly JavaScriptSerializer json=new JavaScriptSerializer();
            readonly List<Group> groups=new List<Group>{new Group()};
            Func<string,string> send;
            string scope="", note="", applicant="", type="", contact="", address="", mark="", riskName="", riskCode="", riskItems="";
            string preparedId="", receipt="", walletRef="", prepared="", pendingTitle="", pending="", feedback="", result="";
            int page=-1;
            bool imageVerified,needsRevision,imageResult,closed,busy,linked,fromRisk,confirm,canImage,eligible,canSearch,pay,officialHelp,checkedRisk;
            long remaining=-1;
            Json profile, evidence;
            public View(Func<string,string> request)
            {
                send=request;
                FontFamily=new FontFamily("Microsoft YaHei UI"); FontSize=13;
                Background=Brushes.White; Foreground=Ink;
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto; HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
                panel.Margin=new Thickness(28,20,28,20); Content=panel;
                Unloaded+=OnUnload;
            }
            void OnUnload(object sender,RoutedEventArgs e) { Close(); }
            internal string PreparedFields(string order,string title,string preparation)
            {
                if(closed||String.IsNullOrEmpty(preparation)||preparedId!=preparation||walletRef!=order||
                    prepared!=title||mark.Trim()!=title||Call("scope",null,null)==null||!fromRisk||!Complete()||remaining<=0)return null;
                return json.Serialize(new {
                    service="trademark",reference=order,title,applicant=applicant.Trim(),applicantType=type.Trim(),
                    contact=contact.Trim(),address=address.Trim(),agent=false,
                    categories=new Estimate(groups).Classes.Select(pair=>new {
                        category=pair.Key,items=pair.Value.OrderBy(x=>x,StringComparer.Ordinal).ToArray()
                    }).ToArray()
                });
            }
            internal string AssistantFacts(){
            if(closed)return "";
            return "商标 · 主体资料"+(new[]{applicant,type,contact,address}.All(HasVisibleText)?"已填":"待补")+"，文字检索"+(needsRevision?"需优化或重查":eligible?"可继续核对":"未取得可用评分")+
                "，图样"+(artwork==null?"未选":"已选")+"，类别项目"+(new Estimate(groups).Valid?"已填":"待核")+"，名称"+(prepared==""?"未回填":"已回填");
        }
        internal bool HasPendingInput()
            {
                return !closed && (busy || artworkBytes!=null || linked ||
                    new[]{applicant,type,contact,address,receipt}.Any(x=>!String.IsNullOrWhiteSpace(x)));
            }
            internal void Close()
            {
                version++;online=null;if(selector!=null)selector.Close();
                if (closed) return;
                closed=true; Unloaded-=OnUnload; send=null;
                scope=note=applicant=type=contact=address=mark=riskName=riskCode=riskItems="";
                receipt=walletRef=prepared=pendingTitle=pending=feedback=result="";
                ClearArtwork();
                profile=evidence=null; groups.Clear();
                ClearPage(); IsEnabled=false;
            }
            void Revoke()
            {
                Close(); IsEnabled=true;
                Text("当前授权已失效，已清除本页资料。请从工作区重新进入。",15);
            }
            Dictionary<string,string> draft;
            internal void RestoreDraft(Dictionary<string,string> saved)
            {
                draft=saved;
                if(saved==null)return;
                if(saved.ContainsKey("agent")){saved.Clear();return;}
                Func<string,string> read=key=>saved.ContainsKey(key)?saved[key]:"";
                mark=read("mark");
                riskName=read("riskName");
                riskCode=read("riskCode");
                riskItems=read("riskItems");
                if(!saved.ContainsKey("category0"))return;
                groups.Clear();
                for(int i=0;saved.ContainsKey("category"+i);i++)
                    groups.Add(new Group{Code=read("category"+i),Entries=read("items"+i)});
            }
            void InvalidatePreparation()
            {
                if(preparedId=="")return;
                string id=preparedId;
                preparedId=prepared=feedback="";
                Call("invalidate",new Json{{"reference",walletRef}},id);
            }
            void SaveDraft()
            {
                if(closed || draft==null)return;
                draft.Clear();
                draft["mark"]=mark;
                draft["riskName"]=riskName;
                if(riskIndex>0){groups[riskIndex].Code=riskCode;groups[riskIndex].Entries=riskItems;}
                draft["riskCode"]=riskIndex>0?groups[0].Code:riskCode;
                draft["riskItems"]=riskIndex>0?groups[0].Entries:riskItems;
                for(int i=0;i<groups.Count;i++){
                    draft["category"+i]=groups[i].Code;
                    draft["items"+i]=groups[i].Entries;
                }
            }
            internal void Start()
            {
                Call("scope",null,null);
                if (!closed) Draw();
            }
            Json Call(string action,Json fields,string id)
            {
                if (closed || busy || (action!="scope" && scope=="")) return null;
                busy=true;
                try
                {
                    var data=fields??new Json();
                    data["service"]="trademark"; data["action"]=action;
                    data["requestId"]=id??Guid.NewGuid().ToString("N");
                    if (scope!="") data["scope"]=scope;
                    string raw=send==null ? null : send(json.Serialize(data));
                    if (closed) return null;
                    if (String.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException();
                    var row=json.Deserialize<Json>(raw);
                    string state=Str(row,"state"), next=Str(row,"scope");
                    if ((action=="scope" && !Yes(row,"ok")) || state=="revoked" || state=="denied" || state=="unauthorized" || state=="expired" ||
                        (scope!="" && next!="" && next!=scope)) { Revoke(); return null; }
                    if (Str(row,"requestId")!=(string)data["requestId"] || next=="" ||
                        (Str(row,"service")!="" && Str(row,"service")!="trademark"))
                        throw new InvalidOperationException();
                    if (!Yes(row,"ok"))
                    {
                        
                        note="本次请求未完成，请核对授权与原记录。"; return null;
                    }
                    if (action=="scope")
                    {
                        string original=Str(row,"reference");
                        if(original=="" || (walletRef!="" && original!=walletRef)) { Revoke();return null; }
                        scope=next; walletRef=original; remaining=Number(row,"remaining"); profile=Get(row,"profile") as Json;
                        if((online==null&&canSearch&&!Yes(row,"riskAvailable"))||
                            (canImage&&artwork!=null&&!Yes(row,"imageAvailable"))){
                            checkedRisk=confirm=eligible=imageVerified=fromRisk=false;
                            earlierResults=result="";
                            version++;
                        }
                        canImage=Yes(row,"imageAvailable");
                        canSearch=online!=null||Yes(row,"riskAvailable");
                    }
                    if(action=="risk" && (Str(row,"service")!="trademark" ||
                        (row.ContainsKey("reference") && Str(row,"reference")!=walletRef)))return null;
                    if(action!="scope" && action!="risk" && Str(row,"reference")!=walletRef)
                    {
                        note="返回的订单与当前订单不一致，未确认结果。";return null;
                    }
                    return row;
                }
                catch(Exception)
                {
                    if(!closed) note="服务暂不可用或返回信息不匹配，未确认结果。请在原会话重试。";
                    return null;
                }
                finally { busy=false; }
            }
            TextBlock Text(string value,int size=13,Brush color=null)
            {
                var t=new TextBlock{Text=value,FontSize=size,Foreground=color??Ink,TextWrapping=TextWrapping.Wrap,
                    FontWeight=size>=15 ? FontWeights.Bold : FontWeights.Normal,LineHeight=size*1.65,
                    Margin=new Thickness(0,3,0,size==19 ? 14 : 5)};
                panel.Children.Add(t); return t;
            }
            WrapPanel Bar()
            {
                var row=new WrapPanel{Margin=new Thickness(0,6,0,6)};
                panel.Children.Add(row); return row;
            }
            Button ButtonOn(Panel target,string title,Action action,bool primary=false)
            {
                var b=new Button{Content=title,FontSize=13,Foreground=primary?Brushes.White:Blue,
                    Background=primary?Blue:Light,BorderBrush=primary?Blue:Line,BorderThickness=new Thickness(1),
                    Padding=new Thickness(11,5,11,5),MinHeight=34,Margin=new Thickness(0,0,8,6),
                    MaxWidth=title.Length<=4?120:title.Length<=10?160:220,HorizontalAlignment=HorizontalAlignment.Left};
                AutomationProperties.SetName(b,title);
                b.Click+=(sender,args)=>{
                    if(closed || busy || !b.IsEnabled || !Object.ReferenceEquals(target.Parent,panel)) return;
                    note="";
                    bool hadSearch=canSearch;
                    if(scope!="" && Call("scope",null,null)==null)
                    {
                        if(!closed) Draw();
                        return;
                    }
                    if(page<0 && hadSearch && !canSearch){Draw();return;}
                    action();
                };
                target.Children.Add(b);return b;
            }
            TextBox Field(string key,string caption,string value,Action<string> update,bool many=false,double max=300)
            {
                Text(caption);
                var box=new TextBox{Name=key,Text=value,MaxWidth=many?560:max,MinHeight=many?80:34,
                    HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Left,
                    VerticalContentAlignment=many?VerticalAlignment.Top:VerticalAlignment.Center,
                    Padding=new Thickness(8,4,8,4),Margin=new Thickness(0,0,0,8),BorderBrush=Line,
                    AcceptsReturn=many,TextWrapping=many?TextWrapping.Wrap:TextWrapping.NoWrap};
                var holder=new Grid{HorizontalAlignment=HorizontalAlignment.Stretch};
                box.HorizontalAlignment=HorizontalAlignment.Left;
                holder.SizeChanged+=(s,e)=>box.Width=Math.Min(box.MaxWidth,Math.Max(0,e.NewSize.Width));
                box.Width=box.MaxWidth;
                box.TextChanged+=(s,e)=>{if(!closed && holder.Parent==panel){update(box.Text);
                    if(key!="Receipt" && !key.StartsWith("Risk",StringComparison.Ordinal))InvalidatePreparation();
                    SaveDraft();}};
                AutomationProperties.SetName(box,caption);
                visibleFields.Add(box);holder.Children.Add(box);panel.Children.Add(holder);return box;
            }
            void Go(int next)
            {
                if(next==-1&&!fromRisk){eligible=checkedRisk=imageVerified=false;result="";}
                reviewContacts=false;page=next; note=""; confirm=false; Draw(); ScrollToTop();
            }
            readonly List<TextBox> visibleFields=new List<TextBox>();
            void ClearPage()
            {
                // Detach first so clearing the controls cannot overwrite the draft.
                panel.Children.Clear();
                foreach(var field in visibleFields)
                {
                    field.IsUndoEnabled=false;
                    field.Clear();
                }
                visibleFields.Clear();
            }
            void Draw(){DrawWithNotice(false);}
            void DrawWithNotice(bool reveal)
            {
                if(closed)return;
                ClearPage();
                if(scope=="")
                {
                    Text("商标服务",19);Text(note==""?"尚未连接当前工作区。":note);
                    ButtonOn(Bar(),"重新连接",Start,true);return;
                }
                if(page<0) Risk();
                else
                {
                    Text("商标注册",19);
                    if(fromRisk&&result!="")Text(result+"\n已带入名称及商品项目，请核对主体、标样与费用。",13,Hint);
                    var steps=Bar();
                    for(int i=0;i<Steps.Length;i++)
                    {
                        int index=i;
                        ButtonOn(steps,(i+1).ToString("00")+" "+Steps[i],()=>Go(index),page==i);
                    }
                    switch(page)
                    {
                        case 0: Applicant();break;
                        case 1: Mark();break;
                        case 2: Classes();break;
                        case 3: Review();break;
                        case 4: Official();break;
                        case 5: Receipt();break;
                    }
                    var nav=Bar();
                    if(page>0)ButtonOn(nav,"上一步",()=>Go(page-1));
                    if(page<5&&!(page==3&&(!Complete()||reviewContacts||!fromRisk||prepared=="")))ButtonOn(nav,new[]{"下一步","下一步","复核材料与费用","查看官方办理步骤","查看回执状态"}[page],Next,page<3);
                    ButtonOn(nav,"返回预查",()=>Go(-1));
                }
                if(note!=""){
                    var notice=Text(note,13,Blue);
                    if(reveal)notice.Loaded+=(s,e)=>{
                        if(!closed&&notice.IsVisible&&panel.Children.Contains(notice))notice.BringIntoView();
                    };
                }
            }
            void Next()
            {
                if(page==0 && new[]{applicant,type,contact,address}.Any(x=>!HasVisibleText(x)))note="申请人 · 请填写"+(!HasVisibleText(applicant)?"主体名称":!HasVisibleText(type)?"主体类型":!HasVisibleText(contact)?"联系人":"通信地址")+"，再点“下一步”。";
                else if(page==0&&eligible&&fromRisk&&artwork==null&&Complete()){Go(3);return;}
                else if(page==1 && !ValidTitle())note="请填写有效商标文字，名称最多 160 个字符，不含控制字符。";
                else if(page==2 && !new Estimate(groups).Valid)note="商品与服务 · 每组填写 01–45 类别及至少一个项目，再复核材料。";
                else {Go(page+1);return;}
                DrawWithNotice(true);
            }
            bool ValidTitle(){return HasVisibleText(mark) && mark.Trim().Length<=160 && !mark.Any(Char.IsControl);}
            const string ClassLabels="化学原料|颜料与涂料|化妆品与清洁用品|燃料与润滑油|医药与卫生用品|金属材料|机械设备|手工具与刀具|科学仪器与计算机软件|医疗器械|灯具与空调|运输工具|军火与烟火|珠宝与钟表|乐器|办公用品与印刷品|橡胶与绝缘材料|皮革与箱包|非金属建筑材料|家具|厨房与家居用具|绳网与篷布|纱线|纺织品与床品|服装鞋帽|纽扣与拉链|地毯与地垫|玩具与体育用品|肉类与加工食品|咖啡、茶与糕点|生鲜农产品|啤酒与无酒精饮料|含酒精饮料（啤酒除外）|烟草与烟具|广告与商业管理|金融与保险|建筑与维修|电信服务|运输与仓储|材料加工|教育与娱乐|科技研发与软件设计|餐饮与住宿|医疗与美容|法律与安全服务";
            const string ClassHints="肥料|油漆|洗发液|润滑油|药品|金属门|洗衣机|剪刀|计算机软件|医疗器械|灯|汽车|烟花|首饰|钢琴|印刷品|橡胶|手提包|水泥|家具|杯|帐篷|纱|织物|服装|纽扣|地毯|玩具|牛奶|茶|新鲜水果|啤酒|葡萄酒|香烟|广告|保险|建筑|通信|运输|加工|教育|软件设计|餐厅|医疗|法律服务";
            static readonly string[] NiceNames=ClassLabels.Split('|');
            static readonly string[] NiceHints=ClassHints.Split('|');
            static readonly string[] KnownGoods={"0109 肥料", "0109 农业肥料", "0109 混合肥料", "0109 化学肥料", "0109 植物肥料", "0205 油漆", "0205 油漆粘合剂", "0205 涂料（油漆）", "0205 涂料(油漆)", "0202 黑色(颜料或油漆)", "0205 屋顶毡用涂料（油漆）", "0301 洗发液", "0401 润滑油", "0401 汽车润滑油", "0401 传动带用润滑油", "0401 机动车发动机润滑油", "0401 武器用润滑油脂（武器）", "0501 药品", "0504 医药品", "0501 生化药品", "0501 放射性药品", "0504 药品和兽药", "0501 皮肤病用药品", "0603 金属门", "0603 金属门板", "0608 金属门闩", "0608 金属门环", "0603 金属门框架", "0603 金属门装置", "0724 洗衣机", "0724 家用洗衣机", "0724 投币启动的洗衣机", "0724 装有烘干滚筒的洗衣机", "0810 剪刀", "0810 大剪刀", "0806 理发剪刀", "0810 厨房用剪刀", "0810 树枝修剪刀", "0810 切边大剪刀", "0901 计算机软件（已录制）", "0901 已录制的或可下载的计算机软件平台", "0901 计算机程序（可下载软件）", "0901 已录制的计算机程序（程序）", "0901 计算机外围设备", "0901 可下载的计算机应用软件", "0908 与计算机连接使用的游戏装置", "0908 专与计算机配套使用的视听显示设备", "0913 可调节的计算机显示器支撑臂", "0913 专与计算机配套使用的视听显示设备", "0907 运载工具用导航仪器（随载计算机）", "0901 电子出版物（可下载）", "0901 可下载的手机应用软件", "0901 可下载的电子乐谱", "1001 医疗器械", "1001 医疗器械箱", "1001 医疗器械和仪器", "1002 医疗器械和仪器", "1003 医疗器械和仪器", "1001 肺活量计（医疗器械）", "1101 灯", "1101 夜灯", "1101 电灯", "1101 顶灯", "1103 油灯", "1103 汽灯", "1202 汽车", "1202 公共汽车", "1202 厢式汽车", "1202 汽车底盘", "1202 汽车车轮", "1208 汽车轮胎", "1303 烟花", "1303 烟花爆竹引线", "1402 首饰盒", "1402 首饰包", "1403 玉雕首饰", "1403 珠宝首饰", "1402 首饰专用袋", "1405 宠物用首饰", "1501 钢琴", "1502 钢琴键", "1502 钢琴弦", "1501 自动钢琴", "1502 钢琴键盘", "1502 乐谱纸卷（钢琴）", "1605 印刷品", "1606 印刷品", "1607 印刷品", "1605 散页印刷品", "1607 美术印刷品", "1607 雕刻印刷品", "1701 橡胶水", "1703 橡胶绳", "1703 硬橡胶", "1701 合成橡胶", "1701 再生橡胶", "1702 橡胶制窗挡", "1802 手提包", "1802 女士手提包", "1802 男士手提包", "1802 手提包式公文包", "1802 用于装化妆用品的手提包(空的)", "1904 水泥", "1905 水泥板", "1905 水泥管", "1905 水泥柱", "1905 水泥架", "1904 石棉水泥", "2001 家具", "2012 家具门", "2001 办公家具", "2001 金属家具", "2001 细木工家具", "2012 木制家具隔板", "2101 杯", "2105 茶杯", "2102 玻璃杯", "2105 饮水杯", "2105 保温杯", "2105 咖啡杯", "2202 帐篷", "2202 非野营用帐篷", "2202 纺织品制帐篷", "2202 登山或野营用帐篷", "2301 纱", "2302 麻纱线", "2301 棉线和棉纱", "2302 棉线和棉纱", "2302 细线和细纱", "2301 绣花用纱和线", "2401 织物", "2401 机织物", "2401 纺织织物", "2401 平针织物", "2402 热黏合织物", "2401 纺织纤维织物", "2501 服装", "2502 服装", "2505 服装", "2504 服装", "2503 服装", "2512 服装带", "2603 纽扣", "2603 装饰纽扣", "2603 花式纽扣", "2701 地毯", "2701 小地毯", "2703 地毯底衬", "2703 方块地毯背衬", "2703 小块地毯用底衬", "2703 运载工具用地毯", "2802 玩具", "2802 玩具气球", "2802 智能玩具", "2802 积木（玩具）", "2801 滑梯（玩具）", "2801 游乐场骑乘玩具", "2907 牛奶", "2907 牛奶制品", "2907 蛋白质牛奶", "2907 含水果的牛奶饮品", "2907 牛奶饮料（以牛奶为主）", "3001 咖啡", "3001 咖啡饮料", "3001 研磨的咖啡豆", "3002 茶", "3002 冰茶", "3002 茶饮料", "3006 糕点", "3006 小蛋糕（糕点）", "3006 糕点用糖霜（糖衣）", "3006 糕点用糖霜", "3006 水果糕点", "3001 烘培糕点用可可", "3009 面条为主的预制食物", "3009 面条", "3009 意大利面条", "3105 新鲜水果", "3105 新鲜水果制果篮", "3201 啤酒", "3201 大麦啤酒", "3201 无酒精啤酒", "3201 以啤酒为主的鸡尾酒", "3202 不含酒精的啤酒味饮料", "3201 黑啤酒（烘制麦芽啤酒）", "3301 葡萄酒", "3301 红葡萄酒", "3301 桃红葡萄酒", "3301 酸酒（低等葡萄酒）", "3301 以葡萄酒为主的饮料", "3401 香烟", "3402 香烟盒", "3402 香烟嘴", "3402 香烟烟嘴", "3402 香烟烟管", "3407 电子香烟", "3501 广告", "3501 户外广告", "3501 广告策划", "3501 广告宣传", "3502 组织商业或广告展览", "3502 组织商业或广告交易会", "3601 保险", "3601 保险咨询", "3601 保险信息", "3601 保险经纪", "3601 保险代理", "3702 建筑", "3701 建筑信息", "3701 建筑咨询", "3702 建筑物施工", "3704 清洁建筑物", "3702 建筑设备出租", "3802 光纤通信", "3802 电报通信", "3802 无线电通信", "3802 移动电话通信", "3802 计算机终端通信", "3901 运输", "3904 运输", "3912 运输", "3905 运输", "3901 运输经纪", "3901 物流运输", "4008 油料加工", "4008 食品加工", "4008 茶叶加工", "4008 面粉加工", "4015 药材加工", "4015 燃料加工", "4101 教育", "4101 体育教育", "4101 宗教教育", "4101 学校（教育）", "4102 组织教育或娱乐竞赛", "4102 组织文化或教育展览", "4220 手机软件设计", "4220 计算机软件设计", "4220 软件设计和开发", "4220 图像处理软件设计", "4220 为他人提供计算机软件设计", "4301 餐厅", "4301 中餐厅", "4301 自助餐厅", "4301 自动餐厅", "4301 外卖餐厅服务", "4401 医疗按摩", "4401 医疗保健", "4401 医疗护理", "4401 医疗辅助", "4401 医疗诊所服务", "4506 法律服务", "4506 域名注册（法律服务）", "4506 计算机软件许可（法律服务）", "4506 为他人进行合同谈判的法律服务", "4506 与合同谈判相关的法律服务（替他人）"};
            Window selector;
            void SelectionFields(string codeKey,string itemsKey,string codeValue,string itemValue,Action<string> onCode,Action<string> onItems){
                int current=Category(codeValue);
                var categoryBox=Field(codeKey,"申请类别"+(current==0?"":" · "+NiceNames[current-1]),codeValue,onCode,false,300);
                var goodsBox=Field(itemsKey,"商品或服务项目（可多选）\n同一类别选 1–10 项，电子版官费共 270 元。",itemValue,onItems,true);
                Action<bool> open=chooseClass=>{
                    if(closed||selector!=null||Call("scope",null,null)==null)return;
                    int number=Category(categoryBox.Text);
                    if(number==0)chooseClass=true;
                    var content=new DockPanel{Margin=new Thickness(16)};
                    var dialog=new Window{Title=chooseClass?"选择申请类别":"第 "+number.ToString("00")+" 类 · 选择商品或服务",Owner=Window.GetWindow(this),
                        Width=460,Height=540,MaxHeight=SystemParameters.WorkArea.Height,MaxWidth=SystemParameters.WorkArea.Width,
                        WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=content,Background=Brushes.White};
                    selector=dialog;
                    var box=new StackPanel();DockPanel.SetDock(box,Dock.Top);content.Children.Add(box);
                    var message=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,10)};
                    message.Text=chooseClass?"选择类别后可添加对应项目。切换类别将清除原类别的项目。":"仅添加勾选项目。候选来自标搜网历史核定名称，提交前请核对现行目录。";
                    box.Children.Add(message);
                    box.Children.Add(new TextBlock{Text=chooseClass?"搜索类别、编号或常用商品":"搜索商品或服务（关键词不会写入申请）",Foreground=Ink});
                    var filter=new TextBox{MinHeight=34,Padding=new Thickness(6),Text=chooseClass?"":NiceHints[number-1],MaxLength=48};
                    AutomationProperties.SetName(filter,chooseClass?"筛选类别":"检索商品关键词");box.Children.Add(filter);
                    var actions=new WrapPanel();box.Children.Add(actions);
                    var bottom=new WrapPanel();DockPanel.SetDock(bottom,Dock.Bottom);content.Children.Add(bottom);
                    var rows=new StackPanel();content.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
                    Action<string,Action,bool,Panel> add=(label,run,primary,parent)=>{
                        var b=new Button{Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap},HorizontalContentAlignment=HorizontalAlignment.Left,
                            MinHeight=36,Padding=new Thickness(10,5,10,5),Background=primary?Blue:Brushes.White,Foreground=primary?Brushes.White:Blue,
                            Margin=new Thickness(0,4,5,0),BorderThickness=new Thickness(1),BorderBrush=Blue};
                        b.Click+=(sender,args)=>{if(!closed&&selector==dialog)run();};parent.Children.Add(b);
                    };
                    bool changed=false;
                    var selected=Items(goodsBox.Text).ToList();
                    if(chooseClass){
                        Action list=()=>{
                            rows.Children.Clear();
                            for(int n=1;n<=45;n++){
                                int index=n;
                                string id=n.ToString("00"),title="第 "+id+" 类 · "+NiceNames[n-1];
                                if(!title.Contains(filter.Text.Trim())&&!NiceHints[n-1].Contains(filter.Text.Trim())&&!KnownGoods.Any(v=>v.StartsWith(id)&&v.Substring(5).Contains(filter.Text.Trim())))continue;
                                add(title,()=>{
                                    if(Call("scope",null,null)==null||closed)return;
                                    if(index!=number){goodsBox.Text="";categoryBox.Text=id;changed=true;}
                                    dialog.Close();
                                },index==number,rows);
                            }
                        };
                        filter.TextChanged+=(sender,args)=>list();list();
                    }else{
                        var counter=new TextBlock{Tag="selectionFees",TextWrapping=TextWrapping.Wrap,Foreground=Blue,Margin=new Thickness(0,6,0,6),LineHeight=21};
                        box.Children.Add(counter);
                        Action refreshFees=()=>{
                            var names=new HashSet<string>(selected,StringComparer.Ordinal);
                            int currentIndex=itemsKey=="RiskItems"?riskIndex:Int32.Parse(itemsKey.Substring(5),CultureInfo.InvariantCulture);
                            for(int i=0;i<groups.Count;i++)if(i!=currentIndex&&Category(groups[i].Code)==number)names.UnionWith(Items(groups[i].Entries));
                            counter.Text=Estimate.Breakdown(names.Count);
                        };
                        refreshFees();
                        var shown=new HashSet<string>();
                        Action<string,string> option=(group,name)=>{
                            if(!shown.Add(name))return;
                            var check=new CheckBox{Content=new TextBlock{Text=(group==""?"已选":group)+"  "+name,TextWrapping=TextWrapping.Wrap},
                                IsChecked=selected.Contains(name),MinHeight=36,Margin=new Thickness(0,6,0,0)};
                            check.Checked+=(sender,args)=>{if(!selected.Contains(name))selected.Add(name);refreshFees();};
                            check.Unchecked+=(sender,args)=>{selected.Remove(name);refreshFees();};
                            rows.Children.Add(check);
                        };
                        Action reset=()=>{rows.Children.Clear();shown.Clear();foreach(string name in selected)option("",name);};
                        reset();
                        foreach(string row in KnownGoods)if(row.StartsWith(number.ToString("00")))option(row.Substring(0,4),row.Substring(5));
                        if(online==null){
                            message.Text="当前只能选择已缓存项目。连接服务后可检索更多项目。";
                            filter.Text="";
                            filter.TextChanged+=(sender,args)=>{
                                reset();foreach(string row in KnownGoods)if(row.StartsWith(number.ToString("00"))&&row.Substring(5).Contains(filter.Text.Trim()))option(row.Substring(0,4),row.Substring(5));
                            };
                        }
                        else{
                            bool pending=false;
                            add("查询候选项目",async ()=>{
                                string term=filter.Text.Trim();
                                if(pending||term=="")return;
                                pending=true;message.Text="正在查询第 "+number.ToString("00")+" 类…";
                                try{
                                    string id=Guid.NewGuid().ToString("N");
                                    string raw=await online(json.Serialize(new{action="goods",consent=true,service="trademark",scope,requestId=id,category=number,keyword=term}));
                                    if(closed||selector!=dialog||Call("scope",null,null)==null)return;
                                    if(term!=filter.Text.Trim()){message.Text="关键词已变更，请重新查询。";return;}
                                    if(raw==null||raw.Length>8192)throw new InvalidDataException();
                                    Json r=json.Deserialize<Json>(raw);
                                    if(Str(r,"scope")!=scope||Str(r,"requestId")!=id||Str(r,"reference")!=walletRef||Str(r,"keyword")!=term||
                                        Str(r,"service")!="trademark"||Number(r,"category")!=number)throw new InvalidDataException();
                                    if(Str(r,"state")!="goods"){message.Text=Str(r,"state")=="quota_exhausted"?"免费查重额度今日已用完，请明天再来":"未取得候选，请稍后重试。";return;}
                                    reset();int count=0;
                                    foreach(var item in (System.Collections.IEnumerable)Get(r,"options")){
                                        var v=item as Json;string name=Str(v,"name"),group=Str(v,"group");
                                        if(group.Length!=4||!group.StartsWith(number.ToString("00"))||!group.All(Char.IsDigit)||!SearchLine(name))continue;
                                        option(group,name);count++;
                                    }
                                    message.Text=count==0?"未找到候选，请更换关键词。":"标搜网 · "+count+" 个候选，勾选后确认。请核对当期目录。";
                                }catch(Exception){message.Text="候选服务不可用，已选项目保留。";}finally{pending=false;}
                            },true,actions);
                        }
                        add("确认选择",()=>{
                            if(Call("scope",null,null)==null||closed)return;
                            goodsBox.Text=String.Join("\n",selected);changed=true;dialog.Close();
                        },true,bottom);
                    }
                    add("取消",()=>dialog.Close(),false,bottom);
                    try{dialog.ShowDialog();}finally{selector=null;}
                    if(!closed&&changed)Draw();
                };
                foreach(var f in new[]{categoryBox,goodsBox}){
                    bool isClass=f==categoryBox;f.IsReadOnly=true;f.IsReadOnlyCaretVisible=false;
                    f.Cursor=System.Windows.Input.Cursors.Hand;
                    f.PreviewMouseLeftButtonDown+=(sender,args)=>{args.Handled=true;open(isClass);};
                    f.PreviewKeyDown+=(sender,args)=>{if(args.Key==System.Windows.Input.Key.Enter||args.Key==System.Windows.Input.Key.Space){args.Handled=true;open(isClass);}};
                }
                var commands=Bar();ButtonOn(commands,current==0?"选择类别":"更换类别",()=>open(true),false);
                ButtonOn(commands,"选择商品或服务",()=>open(false),false).IsEnabled=current>0;
            }
            int riskIndex;
            string earlierResults="";
            void AcceptCategory(int target){
                InvalidatePreparation();
                if(closed||riskIndex>=groups.Count)return;
                mark=riskName.Trim();
                groups[riskIndex]=new Group{Code=Category(riskCode).ToString("00"),Entries=String.Join("\n",Items(riskItems))};
                if(riskIndex>0&&earlierResults=="")riskIndex=0;
                else{
                    result=earlierResults+result;
                    if(++riskIndex==groups.Count){
                        riskIndex=0;earlierResults="";fromRisk=true;
                        riskCode=groups[0].Code;riskItems=groups[0].Entries;
                        SaveDraft();Go(target);return;
                    }
                    earlierResults=result+"\n";
                }
                riskCode=groups[riskIndex].Code;riskItems=groups[riskIndex].Entries;
                result="";eligible=checkedRisk=imageVerified=fromRisk=false;
                SaveDraft();Draw();ScrollToTop();
            }
            void Risk()
            {
                if(groups.Count>1)Text("逐类查重 · 第 "+(riskIndex+1)+" / "+groups.Count+" 组"+(earlierResults==""?"":"\n已核对\n"+earlierResults));
                bool selected=artwork!=null;
                Text(canImage?(canSearch?"文字与图形查重":"图形查重 · 文字未接通"):(canSearch?"文字查重 · 图形未接通":"填写检查 · 尚未查重"),13,Blue);
                Text(selected&&canImage?"商标图形初筛":canSearch?"商标注册风险预查":"商标信息填写检查",19);
                Text(canSearch?"文字可按名称和类别检索。结果仅供核对。":canImage?"当前只能查图形，填写的文字不会送检。":"未接入可用的授权商标数据，只能检查填写内容，不能判断近似风险。",13,Hint);
                Text(canImage?(selected?"已选择图样，按类别检索。":"可选择图样进行图形查重。"):"图形库未连接，图样仅供本机预览。",13,Hint);
                var output=new TextBlock{TextWrapping=TextWrapping.Wrap,LineHeight=22};
                var next=new WrapPanel();
                Action reset=()=>{version++;InvalidatePreparation();fromRisk=eligible=false;result="";checkedRisk=confirm=false;output.Text="";next.Children.Clear();};
                Field("RiskMark","文字名称",riskName,x=>{riskName=x;earlierResults="";reset();});
                ButtonOn(Bar(),"从图片识别名称",ImportName,false);
                SelectionFields("RiskCategory","RiskItems",riskCode,riskItems,x=>{riskCode=x;reset();},x=>{riskItems=x;reset();});
                Text("电子版网上申请（接受电子发文） · 每类 ¥270 含 10 项，超出每项 ¥27。",13,Hint);
                Text("商标图样",13,Hint);
                ArtworkTools();
                if(artwork!=null&&canImage){
                    Text(canSearch?"如填写名称，会先查文字。图形检索只发送 64 × 64 灰度缩略图和类别。":"仅发送 64 × 64 灰度缩略图和类别，不检索文字。",13,Hint);
                    ButtonOn(Bar(),"同意发送缩略图并查重",ImageSearch,true);
                }else if(artwork!=null)Text("未连接图形库，未发送图样。可到中国商标网的“商标近似查询”选择“以图搜图”核对。",13,Hint);
                var bar=Bar();
                if((artwork==null||!canImage)&&canSearch)Text("点“开始免费预查”即同意发送商标名称及类别进行检索，不发送图样。",13,Hint);
                if(artwork==null||!canImage)ButtonOn(bar,canSearch?"开始免费预查":"检查填写内容",()=>{if(Call("scope",null,null)!=null)Search();},!eligible);
                output.Text=result;panel.Children.Add(output);panel.Children.Add(next);
                if(!checkedRisk)return;
                if(needsRevision){output.Text+="\n请调整名称或检索范围，重新预查后再继续。";return;}
                if(imageResult){
                    output.Text+="\n请核对图形候选。图形相似度不能替代注册率。";
                    if(!canSearch&&HasVisibleText(riskName)){output.Text+="\n本次只查了图形，文字未查重。请在文字服务恢复后重新核对。";return;}
                    if(imageVerified)ButtonOn(next,"核对图形候选并继续",()=>{
                        if(!checkedRisk||Call("scope",null,null)==null||!checkedRisk||!imageVerified||artwork==null)return;
                        if(Items(riskItems).Length==0){note="请填写商品或服务项目后再检查。";Draw();return;}
                        AcceptCategory(0);
                    },true);
                    return;
                }
                if(!eligible||artwork!=null){output.Text+="\n尚未完成查重。保留本次填写，恢复数据后重新检查。";return;}
                ButtonOn(next,riskIndex+1<groups.Count?"继续核对下一类":"继续填写主体",()=>{
                    if(!checkedRisk||!eligible||Call("scope",null,null)==null||!checkedRisk||artwork!=null)return;
                    AcceptCategory(Complete()?3:0);
                },true);
            }
            void ImageSearch(){ImageSearch(null);}
            void ImageSearch(string prior){
                if(artwork==null||Call("scope",null,null)==null||!canImage)return;
                string textReport=prior??"";
                if(prior==null&&canSearch&&HasVisibleText(riskName)){
                    if(online!=null){Search(true);return;}
                    Search();
                    if(closed||!eligible||artwork==null)return;
                    textReport=result+"\n";
                }
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen()){
                    dc.DrawRectangle(Brushes.White,null,new Rect(0,0,64,64));
                    double scale=64.0/Math.Max(artwork.PixelWidth,artwork.PixelHeight);
                    double width=scale*artwork.PixelWidth,height=scale*artwork.PixelHeight;
                    dc.DrawImage(artwork,new Rect((64-width)/2,(64-height)/2,width,height));
                }
                var thumb=new RenderTargetBitmap(64,64,96,96,PixelFormats.Pbgra32);
                thumb.Render(visual);
                var gray=new byte[4096];
                new FormatConvertedBitmap(thumb,PixelFormats.Gray8,null,0).CopyPixels(gray,64,0);
                try{SearchWithImage(Convert.ToBase64String(gray));if(!closed&&textReport!=""){result=textReport+result;Draw();}}finally{Array.Clear(gray,0,gray.Length);}
            }
            Func<string,System.Threading.Tasks.Task<string>> online;
            bool looking;
            long version;
            internal void ConnectText(Func<string,System.Threading.Tasks.Task<string>> provider){
                if(closed||canSearch)return;
                online=provider;canSearch=true;Draw();
            }
            async void Search(bool thenImage=false){
                if(online==null){SearchWithImage(null);return;}
                if(looking||closed)return;
                string name=riskName.Trim(),id=Guid.NewGuid().ToString("N");
                int category=Category(riskCode);var items=Items(riskItems);
                if(!HasVisibleText(name)||name.Any(Char.IsControl)||category==0||items.Length==0){SearchWithImage(null);return;}
                if(name.Length>160){note="商标名称最长 160 个字符。";Draw();return;}
                long stamp=++version;
                looking=true;checkedRisk=eligible=fromRisk=false;result="正在查询文字商标，请稍候…";Draw();
                Json accepted=null;
                try{
                    var payload=json.Serialize(new{scope,service="trademark",action="risk",requestId=id,name,category,items,consent=true});
                    if(payload.Length>8192)throw new ArgumentException();
                    var reply=await online(payload);
                    if(closed||stamp!=version||page!=-1||Call("scope",null,null)==null)return;
                    if(!String.IsNullOrEmpty(reply)&&reply.Length<=8192){
                        var row=json.Deserialize<Json>(reply);
                        if(Yes(row,"ok")&&Str(row,"state")=="candidates"&&Str(row,"scope")==scope&&Str(row,"reference")==walletRef&&
                            Str(row,"service")=="trademark"&&Str(row,"mode")=="text"&&Str(row,"requestId")==id&&
                            Str(row,"name")==name&&Number(row,"category")==category&&json.Serialize(Get(row,"items"))==json.Serialize(items)&&SearchLine(Str(row,"assessment")))accepted=row;
                    }
                }catch(Exception){accepted=null;}
                finally{
                    looking=false;
                    if(!closed&&stamp==version&&page==-1){
                        if(accepted==null){result="未取得查重结果，已保留填写内容。请重试。";Draw();}
                        else {SearchWithImage(null,accepted);if(thenImage&&eligible&&artwork!=null&&canImage)ImageSearch(result+"\n");}
                    }
                }
            }
            void SearchWithImage(string gray,Json resolved=null)
            {
                imageVerified=needsRevision=eligible=false;
                checkedRisk=confirm=false;result="";
                int code=Category(riskCode);var items=Items(riskItems);
                imageResult=gray!=null;fromRisk=false;
                if(imageResult&&!canImage)return;
                if(imageResult)items=new[]{"全类初筛"};
                if((!imageResult&&(!HasVisibleText(riskName)||riskName.Any(Char.IsControl))) || code==0 || items.Length==0)
                {
                    note=code==0?"申请类别填写有误，请输入 01–45。":"请填写商标、01–45 类别和至少一个商品或服务项目。"; Draw();
                    if(code==0)foreach(var field in visibleFields)if(field.Name=="RiskCategory"){field.Focus();field.SelectAll();field.BringIntoView();break;}
                    return;
                }
                string name=imageResult?"图形初筛":riskName.Trim();
                var row=resolved!=null?resolved:gray!=null&&canImage?Call("risk",new Json{{"name",name},{"category",code},{"items",items},{"gray64",gray},{"consent",true}},null):canSearch ? Call("risk",new Json{{"consent",true},{"name",name},{"category",code},{"items",items}},null):null;
                if(closed)return;
                result=(row==null?"填写检查结果 · 尚未查重\n":"预查结果\n")+name+" · 第"+code.ToString("00")+"类 · "+String.Join("、",items);
                checkedRisk=true;
                if(row!=null&&Str(row,"name")==name&&Number(row,"category")==code&&Str(row,"mode")== (gray==null?"text":"image")&&SearchLine(Str(row,"assessment"))){
                    result+="\n"+Str(row,"assessment");
                    imageVerified=gray!=null&&Yes(row,"imageReviewed");
                    needsRevision=gray==null&&Str(row,"decision")!="continue";
                    eligible=gray==null&&Str(row,"decision")=="continue"&&Yes(row,"complete");
                    Draw();return;
                }
                if(gray!=null){result+="\n图形检索未取得可核结果，请检查服务后重试。";Draw();return;}
                int shown=0;
                DateTime snapshotDate;
                if(row!=null && ValidCoverage(Get(row,"uncovered")) && SearchLine(Str(row,"source")) &&
                    DateTime.TryParseExact(Str(row,"asOf"),"yyyy-MM-dd",CultureInfo.InvariantCulture,
                        DateTimeStyles.None,out snapshotDate) && snapshotDate<=DateTime.UtcNow.AddHours(8).Date &&
                    Number(row,"category")==code && Str(row,"name")==name)
                {
                    result+="\n数据来源："+Str(row,"source")+"　截至 "+Str(row,"asOf");
                    var uncovered=Get(row,"uncovered") as System.Collections.IEnumerable;
                    var missing=new HashSet<string>(uncovered==null?Enumerable.Empty<string>():uncovered.OfType<string>().Intersect(items));
                    var entries=Get(row,"matches") as System.Collections.IEnumerable;
                    if(entries!=null)foreach(var entry in entries)
                    {
                        var hit=entry as Json;
                        if(Number(hit,"category")!=code || !SearchLine(Str(hit,"group")) ||
                            !items.Contains(Str(hit,"queryItem")) || missing.Contains(Str(hit,"queryItem")) ||
                            !SearchLine(Str(hit,"item")) || !SearchLine(Str(hit,"mark")) || !SearchLine(Str(hit,"reason")))continue;
                        if(hit.ContainsKey("queryItems")){
                            var related=Get(hit,"queryItems") as System.Collections.IList;
                            if(related==null || related.Count==0 || !Equals(related[0],Str(hit,"queryItem")) ||
                               related.Cast<object>().Any(x=>!(x is string)||!items.Contains((string)x)||missing.Contains((string)x)))continue;
                        }
                        result+="\n"+Str(hit,"mark")+" · 类似群 "+Str(hit,"group")+" · "+Str(hit,"item")+"\n近似理由："+Str(hit,"reason");
                        shown++;
                    }
                    long omitted=Number(row,"omitted");
                    if(omitted>0)result+="\n另有 "+omitted+" 条候选未展示，请缩小检索范围。";
                    if(missing.Count>0)result+="\n未覆盖："+String.Join("、",items.Where(missing.Contains));
                }
                if(shown==0) result+="\n未能判断。缺少可核候选或数据覆盖，不能推断没有风险。";
                else result+="\n仅限以上类别和类似群。读音、字形、含义及未覆盖范围仍需人工核对。";
                Draw();
            }
            void Applicant()
            {
                Text("申请人／主体资料",15);
                Text("仅在当前工作区会话中保留。离开模块或撤权时清除。",13,Hint);
                if(linked)
                {
                    Text(applicant+" · "+type);Text(Yes(profile,"proofReady")?"主体证明已由工作区核对":"主体证明待核实");
                    ButtonOn(Bar(),"换用其他主体",()=>{InvalidatePreparation();linked=false;applicant=type=contact=address="";Draw();});
                }
                else
                {
                    if(Str(profile,"applicant")!="" && Str(profile,"type")!="")
                        ButtonOn(Bar(),"复用已有主体资料",()=>{
                            InvalidatePreparation();linked=true;applicant=Str(profile,"applicant");type=Str(profile,"type");
                            contact=Str(profile,"contact");address=Str(profile,"address");Draw();
                        });
                    Field("Applicant","主体名称",applicant,x=>applicant=x);
                    Field("ApplicantType","主体类型",type,x=>type=x);
                }
                Field("Contact","联系人",contact,x=>contact=x);
                Field("Address","通信地址",address,x=>address=x);
                Text("AI 辅助申请人办理");
            }
            byte[] artworkBytes;
            BitmapSource artwork;
            void ClearArtwork()
            {
                version++;
                earlierResults="";fromRisk=eligible=imageVerified=checkedRisk=confirm=false;result="";
                if(artworkBytes!=null)Array.Clear(artworkBytes,0,artworkBytes.Length);
                artworkBytes=null;
                artwork=null;
            }
            internal Func<byte[],System.Threading.Tasks.Task<string>> readName;
            bool readingName;
            void ImportName(){ReadNameImage(false);}
            async void ReadNameImage(bool reuse){
                if(NameImportUnavailable()||readingName)return;
                if(readName==null){note="本机识别尚未连接，请手动填写名称。";Draw();return;}
                var picker=new OpenFileDialog{Filter="商标名称图片|*.png;*.jpg;*.jpeg",Multiselect=false};
                if(!reuse&&(picker.ShowDialog()!=true||NameImportUnavailable()))return;
                if(reuse&&artworkBytes==null)return;
                int currentPage=page;long stamp=version;
                string original=page<0?riskName:mark;
                Func<bool> current=()=>!closed&&page==currentPage&&version==stamp&&original==(page<0?riskName:mark);
                byte[] bytes=null;
                try{
                    readingName=true;
                    if(reuse)bytes=(byte[])artworkBytes.Clone();
                    else using(var stream=File.OpenRead(picker.FileName)){
                        if(stream.Length<8||stream.Length>8*1024*1024)throw new InvalidDataException();
                        using(var input=new BinaryReader(stream))bytes=input.ReadBytes((int)stream.Length);
                    }
                    if(bytes.Length>8388608){note="名称识别支持 8 MB 以内图片，请缩小后重试。";return;}
                    DecodeArtwork(bytes);
                    note="正在本机识别商标名称…";Draw();
                    var raw=await readName(bytes);
                    if(!current()||NameImportUnavailable())return;
                    var options=(raw??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>System.Text.RegularExpressions.Regex.Replace(x.Trim(),@"^(商标名称|商标文字)\s*[：:]\s*",""))
                        .Where(x=>x.Length<=160&&SearchLine(x)).Distinct().Take(24).ToArray();
                    if(options.Length==0)throw new InvalidDataException();
                    var rows=new StackPanel{Margin=new Thickness(12)};
                    var dialog=new Window{Title="选择识别出的商标名称",Width=420,Height=340,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                        Owner=Window.GetWindow(this),Content=new ScrollViewer{Content=rows}};
                    selector=dialog;note="";
                    foreach(string option in options){
                        string name=option;
                        var button=new Button{Content=new TextBlock{Text=name,TextWrapping=TextWrapping.Wrap},MinHeight=38,
                            Foreground=Blue,Background=Brushes.White,Margin=new Thickness(0,4,0,4)};
                        button.Click+=(sender,args)=>{
                            if(!current()||NameImportUnavailable())return;
                            var field=visibleFields.FirstOrDefault(x=>x.Name==(page<0?"RiskMark":"Mark"));
                            if(field!=null)field.Text=name;
                            note="已识别名称，请核对文字。原图未作为标样上传。";dialog.Close();
                        };
                        rows.Children.Add(button);
                    }
                    try{dialog.ShowDialog();}finally{selector=null;}
                }catch(Exception){if(current())note="未识别到清晰名称，请重选图片或手动填写。";}
                finally{
                    readingName=false;if(bytes!=null)Array.Clear(bytes,0,bytes.Length);
                    if(!closed&&page==currentPage)Draw();
                }
            }
            bool NameImportUnavailable(){return closed||Call("scope",null,null)==null;}
            void PickArtwork()
            {
                var picker=new OpenFileDialog{Filter="商标图样|*.png;*.jpg;*.jpeg",Multiselect=false};
                if(picker.ShowDialog()!=true || closed || Call("scope",null,null)==null)return;
                byte[] selected=null;
                try
                {
                    using(var stream=File.OpenRead(picker.FileName))
                    {
                        if(stream.Length<8 || stream.Length>15*1024*1024)throw new InvalidDataException();
                        selected=new byte[(int)stream.Length];
                        int position=0;
                        while(position<selected.Length)
                        {
                            int read=stream.Read(selected,position,selected.Length-position);
                            if(read==0)throw new EndOfStreamException();
                            position+=read;
                        }
                    }
                    var decoded=DecodeArtwork(selected);
                    InvalidatePreparation();
                    if(closed)return;
                    ClearArtwork();
                    artworkBytes=selected;
                    selected=null;
                    artwork=decoded;
                }
                catch(Exception)
                {
                    note="无法读取图样，请选择不超过 15 MB、2400 万像素的 PNG 或 JPEG。";
                }
                finally
                {
                    if(selected!=null)Array.Clear(selected,0,selected.Length);
                }
                Draw();
            }
            void ArtworkLink(TextBlock row,string title,Action action)
            {
                var link=new Hyperlink(new Run(title)){Foreground=Blue};
                AutomationProperties.SetName(link,title);
                link.Click+=(sender,args)=>{
                    if(closed || busy || row.Parent!=panel || Call("scope",null,null)==null)return;
                    note="";
                    action();
                };
                row.Inlines.Add(link);
                row.Inlines.Add(new Run("  "));
            }
            void Mark()
            {
                Text("标样与名称",15);
                if(fromRisk) Text("已带入预查时确认的内容。修改后需重新核对。",13,Hint);
                var preview=new TextBlock{FontSize=19,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};
                Action<string> show=x=>preview.Text=String.IsNullOrWhiteSpace(x)?"尚未填写":x;
                Field("Mark","商标文字",mark,x=>{mark=x;riskName=x;fromRisk=false;show(x);});
                ButtonOn(Bar(),"从图片识别名称",ImportName,false);
                Text("文字标样预览");show(mark);panel.Children.Add(preview);
                ArtworkTools();
            }
            void ArtworkTools(){
                var tools=Text("",13,Hint);
                ArtworkLink(tools,artwork==null?"选择图样":"更换图样",PickArtwork);
                if(artwork==null)tools.Inlines.Add(new Run("正式标样请在官方渠道核对。"));
                else
                {
                    ArtworkLink(tools,"从当前图样识别名称",()=>ReadNameImage(true));
                    ArtworkLink(tools,"预览图样",()=>{
                        var image=new Image{Source=artwork,Stretch=Stretch.Uniform};
                        var dialog=new Window{Owner=Window.GetWindow(this),Width=460,Height=380,
                            WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=image,
                            Title="本地图样 · "+artwork.PixelWidth+" × "+artwork.PixelHeight+" 像素 · 原图未上传"};
                        RoutedEventHandler release=(sender,args)=>dialog.Close();
                        Unloaded+=release;
                        try{dialog.ShowDialog();}finally{Unloaded-=release;image.Source=null;}
                    });
                    ArtworkLink(tools,"移除图样",()=>{InvalidatePreparation();ClearArtwork();Draw();});
                    tools.Inlines.Add(new Run("原图仅保留在本机"));
                }
            }
            void Classes()
            {
                Text("类别与商品／服务项目",15);
                Text("每类填写相应项目。同一类别会合并，并按完整名称去重计数。",13,Hint);
                int i=0;
                foreach(var g in groups)
                {
                    SelectionFields("Category"+i,"Items"+i,g.Code,g.Entries,x=>{g.Code=x;if(groups[0]==g)riskCode=x;fromRisk=false;},x=>{g.Entries=x;if(groups[0]==g)riskItems=x;fromRisk=false;});
                    if(groups.Count>1) ButtonOn(Bar(),"删除该类别行",()=>{groups.Remove(g);riskCode=groups[0].Code;riskItems=groups[0].Entries;InvalidatePreparation();SaveDraft();fromRisk=false;Draw();});
                    i++;
                }
                ButtonOn(Bar(),"添加类别",()=>{groups.Add(new Group());InvalidatePreparation();SaveDraft();fromRisk=false;Draw();});
            }
            bool Complete()
            {
                return ValidTitle() && new[]{applicant,type,contact,address,mark}.All(HasVisibleText)
                    && new Estimate(groups).Valid;
            }
            bool reviewContacts;
            void Review()
            {
                Text("材料及费用复核",15);

                Text("材料清单",15);
                Text("主体："+(!HasVisibleText(applicant)?"待补":applicant)+" · "+(!HasVisibleText(type)?"类型待补":type));
                Text("联系人／地址："+(!HasVisibleText(contact)?"待补":"已填")+"／"+(!HasVisibleText(address)?"待补":"已填"));
                ButtonOn(Bar(),reviewContacts?"收起联系资料":"查看或修改联系资料",()=>{reviewContacts=!reviewContacts;Draw();});
                if(reviewContacts){
                    Field("ReviewContact","联系人",contact,x=>contact=x);
                    Field("ReviewAddress","通信地址",address,x=>address=x);
                    ButtonOn(Bar(),"保存并返回复核",()=>{
                        if(!HasVisibleText(contact)||!HasVisibleText(address)){note="请补全联系人和通信地址。";Draw();return;}
                        reviewContacts=false;Draw();
                    });
                }
                Text("文字标样："+(!HasVisibleText(mark)?"待补":mark));
                Text("AI 辅助申请人办理");
                Text(linked && Yes(profile,"proofReady")?"主体证明已由工作区核对":"主体证明待按官方要求准备。");
                var f=new Estimate(groups);
                if(artwork!=null){
                    panel.Children.Add(new Image{Source=artwork,Stretch=Stretch.Uniform,Height=108});
                    if(imageResult&&checkedRisk&&f.Valid&&f.Classes.ContainsKey(Category(riskCode)))Text(result,13,Hint);
                    else Text("当前图样与申请类别尚无可核对的图形结果，请返回预查。",13,Hint);
                    ButtonOn(Bar(),"返回标样核对或更换",()=>Go(1));
                }
                if(f.Valid)foreach(var pair in f.Classes)
                    Text("第"+pair.Key.ToString("00")+"类 · "+pair.Value.Count+" 项　"+String.Join("、",pair.Value)+"\n"+Estimate.Breakdown(pair.Value.Count));
                Text("费用测算",15);
                if(!f.Valid)Text("类别或项目不完整，未能核算。");
                else
                {
                    Text("电子版网上申请（接受电子发文） · 预计官费合计 "+Amount(f.OfficialFen),15,Blue);
                    Text("每类 ¥270 含 10 个商品或服务项目，超出每项加收 ¥27。");
                    Text("仅供材料复核，官费以官方通知为准。平台权益沿用工作区订单，以上估算不加入钱包。",13,Hint);
                }
                Text(remaining>=0?"工作区可用权益 "+remaining+" 件":"工作区权益待核实");
                if(!Complete()) Text("材料复核 · 点“上一步”核对类别及项目，再逐步返回核对申请人和商标信息。");
                if (remaining==0) Text("当前没有可用次数，请从原服务入口增购。");
                var row=Bar();
                Text("仅将商标名称填入工作区原订单，不扣次、不向官方提交。请回原订单核对资料后再确认提交。",13,Hint);
                if(reviewContacts)Text("保存后继续核对。",13,Hint);
                else if(!fromRisk)ButtonOn(row,"重新查重",()=>Go(-1),true);
                else ButtonOn(row,"回填商标名称",Prepare,true).IsEnabled=Complete() && remaining>0 && prepared!=mark.Trim();
                if(walletRef!="")
                {
                    ButtonOn(row,"查看原单钱包",Wallet);
                    ButtonOn(row,"查看回执状态",()=>Lookup(false));
                }
                if(prepared==mark.Trim() && feedback!="")Text(feedback,13,Blue);
            }
            void Prepare()
            {
                if(!fromRisk || !Complete() || remaining<=0)return;
                string title=mark.Trim();
                if(title==prepared)return;
                if(pending=="" || pendingTitle!=title){pendingTitle=title;pending=Guid.NewGuid().ToString("N");}
                var reply=Call("prepare",new Json{{"title",title}},pending);
                if(closed)return;
                if(reply!=null)
                {
                    if (Str(reply,"state")!="prepared") { note="尚未确认工作区已接收名称。";Draw();return; }
                    preparedId=pending;prepared=title;pending=pendingTitle="";
                    feedback="已将“"+prepared+"”回填至原订单。完整材料仍留在本页。请回原订单核对提交内容。未向官方申报。";
                }
                Draw();
            }
            void Wallet()
            {
                if(walletRef=="")return;
                var row=Call("wallet",new Json{{"reference",walletRef}},null);
                if(closed)return;
                if(row!=null)
                {
                    var price=Get(row,"price") as Json;
                    if(row.ContainsKey("price") && !ValidAmount(price))note="原单金额或优惠不一致，未采信报价。请在钱包核对原单。";
                    else if(price!=null)note="工作区单件权益原价 "+Amount(Number(price,"priceFen"))+"，单项抵扣 "+Amount(Number(price,"deductionFen"))+"，应付 "+Amount(Number(price,"netFen"))+"。";
                    else note=Str(row,"state")=="opening"?"正在打开原单钱包。":"钱包状态待核实。";
                }
                Draw();
            }
            void Official()
            {
                Text("电子版网上申请（接受电子发文）",15);
                var row=Bar();
                ButtonOn(row,"提交指引",()=>{pay=false;Draw();},false);
                ButtonOn(row,"缴费指引",()=>{pay=true;Draw();},false);
                Text(pay?"缴纳官费":"提交申请",15);
                Text(pay?"按同一申请的官方缴费通知逐项核对金额、期限和状态。缴费不能证明已经受理。":
                    "AI 辅助申请人办理，由申请人本人核对并提交。请留存真实申请编号和文件。");
                if(!Complete()||!fromRisk||prepared==""||prepared!=mark.Trim()){
                    Text("当前仅供查看说明。请先完成查重、补齐主体并在材料页核对原单。",13,Hint);
                    if(!fromRisk)ButtonOn(Bar(),"返回查重",()=>Go(-1),true);
                    else if(!new[]{applicant,type,contact,address}.All(HasVisibleText))ButtonOn(Bar(),"补齐主体资料",()=>Go(0),true);
                    else ButtonOn(Bar(),"返回材料复核",()=>Go(3),true);
                    return;
                }
                Text("未连接官方账号。打开官方窗口时不会传递草稿、凭据或签名。",13,Hint);
                ButtonOn(Bar(),pay?"打开官方缴费窗口":"打开官方提交窗口",OpenOfficial,true);
                ButtonOn(Bar(),"退出指引",()=>{officialHelp=true;Draw();});
                if(officialHelp)Text("请在官方窗口内退出账号并关闭该窗口。工作区无法代为退出。");
            }
            void OpenOfficial()
            {
                if(Call("scope",null,null)==null||!Complete()||!fromRisk||prepared!=mark.Trim())return;
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://sbj.cnipa.gov.cn/sbj/wssq/"){UseShellExecute=true});
                }
                catch(Exception){note="未能打开官方窗口，请检查系统浏览器。";Draw();}
            }
            void Lookup(bool official)
            {
                evidence=null;
                string number=receipt.Trim();
                if(official && (number==walletRef || number.Any(Char.IsControl))){
                    note="请使用官方申请编号，不能使用原订单号。";Draw();return;
                }
                if(official && number==""){note="请填写申请编号。";Draw();return;}
                var fields=new Json{{"reference",walletRef}};
                if(official)fields["applicationNumber"]=number;
                var reply=Call("receipt",fields,null);
                if(closed)return;
                if(official && reply!=null && Get(reply,"service") as string=="trademark" &&
                    Get(reply,"applicationNumber") as string==number &&
                    receipt.Trim()==number && Str(reply,"state")=="verified")
                    evidence=Get(reply,"evidence") as Json;
                if(!official && Str(reply,"state")=="querying")note="已请求查询原单中已提交申请的进度。";
                if(evidence==null && note=="")note="没有匹配的官方回执，办理结果待核实。";
                Draw();
            }
            void Receipt()
            {
                Text("查同一申请的官方回执",15);
                Text("请从商标网上服务系统的申请记录或官方受理通知书查找申请号。不要填写支付订单号。收到补正通知请按期限补交，办结后回原案查看交付文件。",13,Hint);
                var status=new TextBlock{LineHeight=24,TextWrapping=TextWrapping.Wrap};
                Action refresh=()=>{
                    var lines=new List<string>();
                    for(int i=0;i<Nodes.Length;i++)
                    {
                        var node=Get(evidence,Nodes[i]) as Json;
                        lines.Add(Labels[i]+" · "+(Get(node,"reference") as string==walletRef &&
                            Get(node,"applicationNumber") as string==receipt.Trim()?Evidence(node):"未核实"));
                    }
                    var correction=Get(evidence,"correction") as Json;
                    if(Get(correction,"reference") as string==walletRef &&
                        Get(correction,"applicationNumber") as string==receipt.Trim()){
                        string detail=Evidence(correction);
                        if(detail!="未核实")lines.Add("补正通知 · "+detail);
                    }
                    status.Text=String.Join("\n",lines);
                };
                Field("Receipt","申请编号",receipt,x=>{receipt=x;evidence=null;refresh();},false,360);
                var row=Bar();
                ButtonOn(row,"查看回执",()=>Lookup(true),true);
                ButtonOn(row,"前往官方窗口核对",OpenOfficial);
                refresh();panel.Children.Add(status);
            }
        }
    }
}
