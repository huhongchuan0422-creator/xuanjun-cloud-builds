// Enterprise WPF adapter for the owned software registration workflow v0.4.3.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Xuanjun.BusinessFlows {
public static class CopyrightFlow {
    public static FrameworkElement Create(Func<string,string> request) {
        if (request == null) throw new ArgumentNullException("request");
        return new Form(request);
    }
    public static FrameworkElement CreateWithDraft(Func<string,string> request, Dictionary<string,string> draft) {
        return new Form(request, draft);
    }
    internal static string PreparedFields(FrameworkElement view,string order,string title,string preparation){
        var form=view as Form;
        return form==null||!form.IsLoaded?null:form.PreparedFields(order,title,preparation);
    }
    public static bool CheckPreparedFiles(FrameworkElement view,string id){
        var form=view as Form;
        return form!=null&&form.CheckPreparedFiles(id);
    }
    internal static string AssistantFacts(FrameworkElement view){var f=view as Form;return f==null?"":f.AssistantFacts();}
    public static bool HasPendingInput(FrameworkElement view){
        var form=view as Form;
        return form!=null&&form.HasPendingInput();
    }
    public static void Dispose(FrameworkElement view) {
        var form=view as Form;
        if(form==null)return;
        if(form.Dispatcher.CheckAccess()) form.ClearSession();
        else form.Dispatcher.Invoke(new Action(form.ClearSession));
    }
    internal static bool ValidEvidenceId(string value) {
        if(String.IsNullOrWhiteSpace(value)||value.Trim()!=value||Count(value)==0)return false;
        int n=0;
        for(int i=0;i<value.Length;i++){
            if(++n>100)return false;
            if(value[i]==' ')continue;
            var kind=CharUnicodeInfo.GetUnicodeCategory(value,i);
            if(Char.IsSurrogatePair(value,i))i++;
            if(kind==UnicodeCategory.Format||kind==UnicodeCategory.Control||kind==UnicodeCategory.Surrogate||
                kind==UnicodeCategory.PrivateUse||kind==UnicodeCategory.OtherNotAssigned||
                kind==UnicodeCategory.SpaceSeparator||kind==UnicodeCategory.LineSeparator||kind==UnicodeCategory.ParagraphSeparator)return false;
        }
        return true;
    }
    internal static int Count(string s) {
        int count=0;
        for(int i=0;i<s.Length;i++){
            var kind=CharUnicodeInfo.GetUnicodeCategory(s,i);
            if(char.IsWhiteSpace(s[i])||kind==UnicodeCategory.Format||kind==UnicodeCategory.Control||
               kind==UnicodeCategory.NonSpacingMark||kind==UnicodeCategory.SpacingCombiningMark||
               kind==UnicodeCategory.EnclosingMark||kind==UnicodeCategory.Surrogate){
                if(Char.IsSurrogatePair(s,i))i++;
                continue;
            }
            if(char.IsSurrogatePair(s,i))i++;
            count++;
        }
        return count;
    }
    internal static string Fingerprint(byte[] data) {
        if(data==null||data.Length<9||data.Length>15*1024*1024||
            !Regex.IsMatch(Encoding.ASCII.GetString(data,0,9),@"^%PDF-(1\.[0-7]|2\.0)[\r\n]"))
            throw new InvalidDataException();
        int start=Math.Max(0,data.Length-4096);
        string tail=Encoding.ASCII.GetString(data,start,data.Length-start);
        var end=Regex.Match(tail,@"startxref[ \t\r\n]+([0-9]{1,20})[ \t\r\n]+%%EOF[ \t\r\n]*\z");
        long offset;
        if(!end.Success||!Int64.TryParse(end.Groups[1].Value,out offset)||offset<9||offset>=start+end.Index)
            throw new InvalidDataException();
        using(var hash=SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(data)).Replace("-","").ToLowerInvariant();
    }
    internal static string CheckPair(string first,string second,bool confirmed,string a,string b) {
        if(first==null||second==null||!ValidEvidenceId(first.Trim())||first.Any(Char.IsControl)||first.Trim()!=second.Trim())return "两份材料流水号须一致且非空。";
        if(!confirmed)return "签章关联 · 请核对原件和签章成品，勾选两处确认后再关联。";
        if(String.IsNullOrEmpty(a)||String.IsNullOrEmpty(b))return "请提供原件与签章成品 PDF。";
        if(a==b)return "两份材料字节完全相同，请核实是否遗漏签章。";
        return "";
    }
    // Only rotate when a recognizable form has its column headings out of order.
    internal static int FormDirection(string source){
        string[] labels={"申请人类别","申请人全称","企业统一社会信用代码","软件全称","软件版本号","开发完成日期","发表状态","权利来源","情况补充"};
        var order=new List<int>();
        foreach(string row in source.Split('\n')){
            string name=Regex.Replace(row,@"\s+","").TrimEnd(':','：','|','丨');
            int i=Array.IndexOf(labels,name);
            if(i>=0&&!order.Contains(i))order.Add(i);
        }
        if(order.Count<4)return 0;
        return order.SequenceEqual(order.OrderBy(i=>i))?1:-1;
    }
    internal static byte[] RotateForm(byte[] bytes,int angle){
        using(var stream=new MemoryStream(bytes,false))
        using(var output=new MemoryStream()){
            var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
            var frame=decoder.Frames[0];
            if((long)frame.PixelWidth*frame.PixelHeight>20000000)throw new InvalidDataException();
            var image=new TransformedBitmap(frame,new RotateTransform(angle));
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(output);
            if(output.Length>8388608)throw new InvalidDataException();
            return output.ToArray();
        }
    }
    internal static async Task<string> ReadForm(byte[] image,Func<bool> current){
        foreach(int angle in new[]{0,90,270,180}){
            if(!current())return "";
            byte[] attempt=angle==0?(byte[])image.Clone():await Task.Run(()=>RotateForm(image,angle));
            if(!current()){Array.Clear(attempt,0,attempt.Length);return "";}
            string result=await global::BusinessOcr.Recognize(attempt);
            if(!current())return "";
            int direction=FormDirection(result);
            if(direction==1||(angle==0&&direction==0))return result;
        }
        return "";
    }
    internal static Dictionary<string,string> Parse(string source) {
        var values=new Dictionary<string,string>();
        var conflicts=new HashSet<string>();
        string[][] labels={new[]{"applicant","申请人全称","企业名称","公司名称"},new[]{"code","企业统一社会信用代码","统一社会信用代码"},
            new[]{"product","软件全称"},new[]{"version","软件版本号","版本号"},new[]{"complete","开发完成日期"},new[]{"ownership","权利来源"}};
        var rows=Regex.Split(source,@"\r\n|[\r\n\f\v\u0085\u2028\u2029]");
        var headings=labels.SelectMany(group=>group.Skip(1)).ToArray();
        var stops=headings.Concat(new[]{"申请人类别","发表状态","情况补充","内部资料核对","签章","身份证号","联系电话","联系人","地址"}).ToArray();
        var pairs=new Dictionary<int,string>();
        for(int i=0;i+1<rows.Length;i++){
            string heading=Regex.Replace(rows[i],@"\s+","").TrimEnd(':','：','|','丨');
            if(!headings.Contains(heading))continue;
            string next=Regex.Replace(rows[i+1],@"\s+","");
            if(next==""||stops.Any(h=>next.StartsWith(h,StringComparison.Ordinal))||
               next.IndexOfAny(new[]{'：',':','□'})>=0)continue;
            pairs[i]=heading;
        }
        if(pairs.Values.Distinct().Count()>=2)foreach(var pair in pairs){
            rows[pair.Key]=pair.Value+"："+rows[pair.Key+1];
            rows[pair.Key+1]="";
        }
        foreach(var raw in rows){
            string line=Regex.Replace(raw,@"\s+","");
            foreach(var keys in labels) foreach(var key in keys.Skip(1)){
                if(!line.StartsWith(key,StringComparison.Ordinal))continue;
                var value=line.Substring(key.Length).TrimStart(':','：','|','丨',' ');
                if(keys[0]=="product"||keys[0]=="applicant"||keys[0]=="version"){
                    int at=0,matched=0;
                    while(at<raw.Length && matched<key.Length)if(!Char.IsWhiteSpace(raw[at++]))matched++;
                    value=Regex.Replace(raw.Substring(at),@"^[\s:：|丨]+","").TrimEnd();
                }
                if(value.Length==0||conflicts.Contains(keys[0]))continue;
                string prior;
                if(values.TryGetValue(keys[0],out prior)&&prior!=value){
                    values.Remove(keys[0]);
                    conflicts.Add(keys[0]);
                }else values[keys[0]]=value;
            }
        }
        if(values.ContainsKey("ownership")&&!Regex.IsMatch(values["ownership"],@"\A(?:独立开发|合作开发|委托开发|合作|委托|合作[或／/]委托|受让|受让取得|获许可改进|受让[或／/]获许可改进)\z"))
            values.Remove("ownership");
        if(values.ContainsKey("code"))values["code"]=values["code"].ToUpperInvariant();
        if(values.ContainsKey("complete")){
            var m=Regex.Match(values["complete"],@"\A(20[0-9]{2})[年./-]([0-9]{1,2})[月./-]([0-9]{1,2})日?\z");
            values["complete"]=m.Success?m.Groups[1].Value+"-"+m.Groups[2].Value.PadLeft(2,'0')+"-"+m.Groups[3].Value.PadLeft(2,'0'):"";
        }
        return values;
    }

    sealed class Form : DockPanel {
        const string Template=@"<!doctype html><html lang=""zh-Hans""><head><meta charset=""utf-8""><title>软著办理信息确认表</title><style>@page{size:A4;margin:15mm}body{max-width:180mm;margin:15mm auto;color:#172744;font:14px/1.7 system-ui,sans-serif}h1{font-size:24px;margin:5px 0}table{border-collapse:collapse;width:100%;margin:16px 0}th,td{border:1px solid #57667e;padding:8px;text-align:left;height:25px}th{width:34%;background:#eef4ff}.sign{height:80px;border:1px solid #57667e;padding:10px}.note{color:#455778;font-size:12px}@media print{body{margin:0}button{display:none}}</style></head><body><div class=""note"">玄钧 AI · 仅供客户资料确认，不是官方表格或代理授权书</div><h1>软著办理信息确认表</h1><p>请确认已填写内容，补填空白项。无需在本表贴身份证、上传源码或填写验证码。</p><table><tr><th>申请人类别</th><td>□ 企业／组织　□ 个人</td></tr><tr><th>申请人全称</th><td></td></tr><tr><th>企业统一社会信用代码</th><td></td></tr><tr><th>软件全称</th><td></td></tr><tr><th>软件版本号</th><td></td></tr><tr><th>开发完成日期</th><td>　　　年　　　月　　　日</td></tr><tr><th>发表状态</th><td>□ 未发表　□ 已发表（首次日期、地点：　　　　）</td></tr><tr><th>权利来源</th><td>□ 独立开发　□ 合作／委托　□ 受让／获许可改进</td></tr><tr><th>情况补充</th><td></td></tr></table><p>本人／本单位确认以上资料真实，供本次软著资料核对使用。正式申报以中国版权保护中心要求为准。</p><div class=""sign"">内部资料核对（选填）：　　　　　　　　　　　　日期：　　　　年　　　月　　　日</div><p class=""note"">填完后请用清晰、完整、无遮挡的照片或扫描件返回。官方确认签章页应在官网填报后另行下载处理。</p></body></html>";
        Func<string,string> request;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=65536};
        readonly Dictionary<string,TextBox> input=new Dictionary<string,TextBox>();
        readonly Dictionary<string,CheckBox> checks=new Dictionary<string,CheckBox>();
        readonly Dictionary<string,RadioButton> options=new Dictionary<string,RadioButton>();
        readonly StackPanel[] pages=new StackPanel[5];
        readonly Button[] steps=new Button[5];
        readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        readonly TextBlock[] caseSummary={Label(""),Label(""),Label("")};
        readonly TextBlock message=Label(""),bound=Label(""),count=Label(""),order=Label(""),original=Label(""),signed=Label("");
        static readonly Brush Blue=new SolidColorBrush(Color.FromRgb(31,98,218));
        static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(23,39,68));
        bool paired,receiptAvailable;
        string originalPath,signedPath;
        string recognizedDigest;
        DateTimeOffset recognizedAt;
        string scope="",scopeReference="",reference="",requestId="",firstHash="",secondHash="";
        readonly string groupId=Guid.NewGuid().ToString("N");
        int allowed,epoch;
        bool locked,prepared,closed;
        Button prepare,wallet,receipt;
        static TextBlock Label(string value) {
            return new TextBlock{Text=value,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,6)};
        }
        static WrapPanel Row(Panel p){var row=new WrapPanel();p.Children.Add(row);return row;}
        static void Mark(Control c,string key,string text){
            c.Tag=key;AutomationProperties.SetAutomationId(c,key);AutomationProperties.SetName(c,text);
        }
        Button Add(Panel p,string key,string text,Action act,bool primary=false) {
            var b=new Button{Content=text,Padding=new Thickness(12,5,12,5),MinHeight=32,MaxWidth=160,
                Background=primary?Blue:Brushes.White,Foreground=primary?Brushes.White:Ink,
                BorderBrush=Blue,Margin=new Thickness(0,4,8,4),HorizontalAlignment=HorizontalAlignment.Left};
            Mark(b,key,text);b.Click+=(s,e)=>{
                if(locked||closed||!Authorized())return;
                try{message.Text="";act();}catch{if(!closed)message.Text="操作未完成，请核对材料后重试。";}
            };p.Children.Add(b);return b;
        }
        TextBox Field(Panel p,string key,string title,int width=300,bool multi=false) {
            p.Children.Add(Label(title));
            var box=new TextBox{MaxWidth=width,MinHeight=multi?110:31,Padding=new Thickness(6,4,6,4),
                TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,AcceptsReturn=multi,
                HorizontalAlignment=HorizontalAlignment.Stretch,IsUndoEnabled=false};
            if(multi){box.Height=132;box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;}
            var wrap=new Grid{MaxWidth=width,HorizontalAlignment=HorizontalAlignment.Left,Width=width};
            wrap.Children.Add(box);p.Children.Add(wrap);
            p.SizeChanged+=(o,e)=>wrap.Width=Math.Min(width,Math.Max(0,p.ActualWidth));
            Mark(box,key,title);input[key]=box;
            box.TextChanged+=(o,e)=>{
                if(closed)return;
                if(key=="flow"||key=="signedFlow"){
                    Invalidate(3);
                    if(!closed)checks[key=="flow"?"originalConfirm":"signedConfirm"].IsChecked=false;
                    return;
                }
                if(multi)count.Text="本地参考计数 "+Count(box.Text)+" 字，官网计数为准。";
                Invalidate(multi?2:1);
            };
            return box;
        }
        void Radio(Panel p,string group,string key,string text){
            var c=new RadioButton{GroupName=group+groupId,Content=text,Margin=new Thickness(0,5,14,5)};
            Mark(c,key,text);options[key]=c;p.Children.Add(c);
            c.Checked+=(o,e)=>{if(!closed)Invalidate(group=="ai"?2:1);};
        }
        void Check(Panel p,string key,string text,int stage){
            var c=new CheckBox{Content=Label(text),VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,0,4)};
            Mark(c,key,text);checks[key]=c;p.Children.Add(c);
            RoutedEventHandler changed=(o,e)=>{if(closed)return;Invalidate(stage,false);};
            c.Checked+=changed;c.Unchecked+=changed;
        }
        bool Yes(string key){return checks.ContainsKey(key)?checks[key].IsChecked==true:options[key].IsChecked==true;}
        string Value(string key){return input[key].Text.Trim();}
        readonly bool keepsTextDraft;
        bool restoredSoftware;
        internal Form(Func<string,string> handler, Dictionary<string,string> draft=null) {
            keepsTextDraft=draft!=null;
            request=handler;Background=Brushes.White;TextElementSet();
            var header=new StackPanel{Margin=new Thickness(12,6,12,0)};
            var title=Label("软著申请");title.FontSize=19;title.FontWeight=FontWeights.Bold;header.Children.Add(title);
            var line=Row(header);var captions=new[]{"一页表","核对信息","材料预检","签章关联","原单预览"};
            for(int i=0;i<5;i++){int j=i;pages[i]=new StackPanel();steps[i]=Add(line,"step"+i,(i+1)+"  "+captions[i],()=>Show(j));}
            message.Tag="notice";message.Foreground=Ink;header.Children.Add(message);SetDock(header,Dock.Top);Children.Add(header);
            var content=new StackPanel{Margin=new Thickness(12,0,12,12)};
            foreach(var p in pages)content.Children.Add(p);
            scroll.Content=content;Children.Add(scroll);
            Build();
            if(!Authorized())return;
            if(draft!=null){
                foreach(string key in new[]{"product","version","complete","existingText"}){
                    var field=input[key];
                    string saved;
                    if(draft.TryGetValue(key,out saved)){
                        field.Text=saved;
                        if(!String.IsNullOrWhiteSpace(saved))restoredSoftware=true;
                    }
                    field.TextChanged+=(sender,args)=>{
                        if(!closed)draft[key]=field.Text;
                    };
                }
            }
            if(restoredSoftware)options["company"].IsChecked=false;
            Show(0);
        }
        void TextElementSet(){
            System.Windows.Documents.TextElement.SetFontFamily(this,new FontFamily("Microsoft YaHei UI"));
            System.Windows.Documents.TextElement.SetFontSize(this,13);
            System.Windows.Documents.TextElement.SetForeground(this,Ink);
        }
        void AdvancePreparation(){
            if(closed||prepared)return;
            if(!Review()){Show(1);Review();return;}
            if(!Precheck()){Show(2);Precheck();return;}
            Show(3);
            if(!paired)Bind();
            if(!paired){message.Text="资料预检已通过。请核对签章页和流水号。";return;}
            Prepare();
        }
        void PortalAddress(Panel page,string key){
            Add(page,key,"复制版权中心官网地址",()=>{
                System.Windows.Clipboard.SetText("https://www.ccopyright.com.cn/");
                message.Text="已复制官网地址。请在可访问官网的浏览器中本人登录，核对后返回本页继续。";
            });
        }
        void Build(){
            var p=pages[0];
            p.Children.Add(Label("拍摄或扫描填好的信息确认表，识别仅在本机进行。也可直接手工填写。"));
            var row=Row(p);Add(row,"download","下载一页表",Download);
            Add(row,"ocr","导入并识别",Recognize,true);Add(row,"manual","手工填写",()=>{epoch++;Show(1);});
            p.Children.Add(Label("导入或填写后按步骤自动检查。缺项会暂停，提交前由本人核对。"));
            p.Children.Add(Label(keepsTextDraft
                ?"同会话可恢复软件信息。离页清除申请人和文件，撤权清除草稿。"
                :"仅供资料核对，无需上传证件或源码。离开本业务或撤权后清除本次资料。"));
            p=pages[1];row=Row(p);Radio(row,"type","company","企业／组织");Radio(row,"type","person","个人");
            options["company"].IsChecked=true;
            Field(p,"applicant","申请人全称");Field(p,"code","企业统一社会信用代码（仅核格式，个人免填）");
            Field(p,"product","软件全称");Field(p,"version","软件版本号");Field(p,"complete","开发完成日期（yyyy-MM-dd）",148);
            p.Children.Add(Label("权利来源"));row=Row(p);Radio(row,"rights","independent","独立开发");Radio(row,"rights","collab","合作或委托");Radio(row,"rights","assign","受让或获许可改进");
            Check(p,"reviewed","已对照原件逐项确认",1);
            row=Row(p);
            Add(row,"reviewNext","核对并继续",()=>{if(Review())Show(2);},true);
            Add(row,"exportReview","下载内部核对记录",ExportReview);
            p=pages[2];p.Children.Add(caseSummary[0]);p.Children.Add(Label("本步核对表单与材料。请本人使用已实名账号登录中国版权保护中心官网（www.ccopyright.com.cn），进入软件著作权登记，逐项比对 R11 表单，确认同版本材料齐全。下一步只关联签章文件，无需重复核表。\n开发、文档和登记材料的 AI 使用情况"));
            PortalAddress(p,"portalCheckAddress");
            row=Row(p);Radio(row,"ai","used","有相关使用");Radio(row,"ai","none","经办人已核对，未使用");
            Field(p,"existingText","现有功能说明（参考 500–1300 字，不计空白）",560,true);p.Children.Add(count);
            Check(p,"fieldCheck","已逐项核对当次官网表单",2);
            Check(p,"materialCheck","已核对同版本源码、人工文档和权属材料",2);
            Add(p,"precheck","材料预检",()=>{if(Precheck())Show(3);},true);
            p=pages[3];p.Children.Add(caseSummary[1]);
            p.Children.Add(Label("表单预检已通过。请从官网取得正式签章页并签章。分别选择原件和签章成品，核对流水号后关联。"));
            p.Children.Add(Label("关联两份签章文件后进入原单预览。只回填软件名称，文件留在本机，不扣次、不申报。"));
            Field(p,"flow","官方签章页流水号",360);Add(p,"original","选择原件 PDF",()=>PickPdf(false));p.Children.Add(original);
            Check(p,"originalConfirm","已核对官方原件与本案一致",3);
            Field(p,"signedFlow","签章成品流水号",360);Add(p,"signed","选择签章成品 PDF",()=>PickPdf(true));p.Children.Add(signed);
            Check(p,"signedConfirm","已核对签章成品与本案一致",3);
            Add(p,"bind","检查两份文件",Bind,false);bound.Tag="binding";p.Children.Add(bound);
            prepare=Add(p,"prepare","核对并预览原单",AdvancePreparation,true);
            p=pages[4];p.Children.Add(caseSummary[2]);p.Children.Add(Label("原单预览 · 提交后可查询业务回执。需补正时按通知回原案补交，办结后从原案查看交付文件。官方受理以中国版权保护中心记录为准。"));
            order.Tag="hostReceipt";p.Children.Add(order);row=Row(p);
            Add(row,"orderReview","核对原单回填内容",()=>{
                if(closed)return;
                order.Text="本次回填清单 · "+(prepared?"仅软件全称："+Value("product"):"尚未回填")+
                    "\n申请人、版本、说明和文件未随名称发送。未提交，未扣次。"+
                    (paired?"\n本机已关联原件与签章成品，流水号："+Value("flow"):"\n尚缺签章关联，请返回“签章关联”。");
                scroll.ScrollToTop();
            });
            Add(row,"returnOrder","返回原订单核对",()=>{
                if(!prepared){message.Text="尚未回填，请先核对材料。";return;}
                var response=Call("review_order");
                if(!closed&&(response==null||Text(response,"state")!="focused"))
                    message.Text="当前入口无法定位原单，请从企业服务打开本次订单。";
            });
            Add(row,"editReview","修改申请信息",()=>Show(1));
            Add(row,"editDescription","核对功能说明与材料",()=>Show(2));
            receipt=Add(row,"receipt","查询业务回执",()=>OrderAction("receipt"));
            wallet=Add(row,"wallet","查看原单钱包",()=>OrderAction("wallet"));
            p.Children.Add(Label("原单预览不代表已申报。请本人在中国版权保护中心（www.ccopyright.com.cn）核对后提交，并保存流水号。"));
            PortalAddress(p,"portalReviewAddress");
            Add(p,"back","返回签章关联",()=>Show(3));
        }

        void RefreshSummary(int step){
            foreach(var summary in caseSummary)summary.Text="";
            if(step>=2)caseSummary[step-2].Text="本案 · "+Value("product")+"　"+Value("version")+"\n申请人："+Value("applicant")+"　开发完成："+Value("complete")+
                "\n权利来源："+(Yes("independent")?"独立开发":Yes("collab")?"合作或委托":"受让或获许可改进")+
                "\n功能说明："+Count(Value("existingText"))+" 字　签章材料："+(paired?"已关联":"未关联")+"\n修改请点上方“核对信息”。";
        }
        void Show(int step){
            RefreshSummary(step);
            allowed=Math.Max(step,allowed);
            for(int i=0;i<pages.Length;i++){
                pages[i].Visibility=i==step?Visibility.Visible:Visibility.Collapsed;
                steps[i].IsEnabled=i<=allowed;steps[i].Background=i==step?Blue:Brushes.White;
                steps[i].Foreground=i==step?Brushes.White:Ink;
            }
            if(step==1&&restoredSoftware&&!Yes("company")&&!Yes("person"))
                message.Text="已恢复软件信息。请重选主体和权利来源，重填申请人信息，重新核对文件并确认。";
            Sync();scroll.ScrollToTop();
        }
        void Sync(){
            prepare.IsEnabled=!prepared;wallet.IsEnabled=reference.Length>0;
            receipt.IsEnabled=reference.Length>0||requestId.Length>0;
            if(!receipt.IsEnabled)order.Text="还没有业务回执。已提交的申请可回原订单查询进度。";
        }
        void Invalidate(int stage,bool changed=true) {
            if(!checks.ContainsKey("signedConfirm"))return;
            paired=false; for(int k=2;k<pages.Length;k++)if(pages[k].Visibility==Visibility.Visible)RefreshSummary(k);
            if(prepared){
                prepared=false;
                Call("invalidate");
                if(closed)return;
            }
            if(stage==3){
                bound.Text=reference=requestId=order.Text="";
                Sync();
                return;
            }
            epoch++;allowed=Math.Min(allowed,stage);
            for(int i=allowed+1;i<steps.Length;i++)steps[i].IsEnabled=false;
            if(stage==1&&changed)checks["reviewed"].IsChecked=false;
            if(stage==1||changed){checks["materialCheck"].IsChecked=false;checks["fieldCheck"].IsChecked=false;}
            input["flow"].Clear();input["signedFlow"].Clear();
            checks["originalConfirm"].IsChecked=false;checks["signedConfirm"].IsChecked=false;
            originalPath=signedPath=null;
            firstHash=secondHash=bound.Text=original.Text=signed.Text=reference=requestId=order.Text="";
            prepared=false;Sync();
        }
        bool Review(){
            if(!Yes("company")&&!Yes("person")){message.Text="请选择企业／组织或个人。";return false;}
            DateTime date;
            if(new[]{"applicant","product","version","complete"}.Any(k=>Count(Value(k))==0)||!(Yes("independent")||Yes("collab")||Yes("assign")))
                message.Text="核对信息 · 请补齐"+(Count(Value("applicant"))==0?"申请人全称":Count(Value("product"))==0?"软件全称":Count(Value("version"))==0?"软件版本号":Count(Value("complete"))==0?"开发完成日期":"权利来源")+"，再点“核对并继续”。";
            else if(Value("product").Length>160||Value("product").Any(Char.IsControl))message.Text="软件全称请控制在 160 个字符以内，不含控制字符。";
            else if(Yes("company")&&!Regex.IsMatch(Value("code"),@"^[0-9ABCDEFGHJKLMNPQRTUWXY]{18}$"))
                message.Text="请核对企业统一社会信用代码。";
            else if(!DateTime.TryParseExact(Value("complete"),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))
                message.Text="请核对开发完成日期。";
            else if(date>DateTime.UtcNow.AddHours(8).Date)message.Text="开发完成日期不能晚于今天（北京时间）。";
            else if(!Yes("reviewed"))message.Text="请先对照原件核对字段并确认。";
            else return true;
            return false;
        }
        bool Precheck(){
            if(!Review())return false;
            int n=Count(Value("existingText"));
            if(Yes("used"))message.Text="有 AI 相关使用，请先向登记机构确认。";
            else if(!Yes("none"))message.Text="请核实 AI 使用情况。";
            else if(n<500||n>1300)message.Text="材料预检 · 功能说明当前 "+n+" 字，请调整至 500–1300 字后再预检。";
            else if(!Yes("fieldCheck")||!Yes("materialCheck"))message.Text="材料预检 · 请核对并勾选"+(!Yes("fieldCheck")?"当次官网表单":"同版本源码、文档和权属材料")+"。";
            else return true;
            return false;
        }
        static string Text(Dictionary<string,object> r,string key){
            object v;return r.TryGetValue(key,out v)&&v is string?((string)v).Trim():"";
        }
        Dictionary<string,object> Call(string action){
            if(closed||locked||request==null)return null;
            locked=true;
            try {
                var body=new Dictionary<string,object>{{"action",action},{"service","copyright"}};
                if(action!="scope")body.Add("scope",scope);
                if(action=="prepare"){body.Add("reference",scopeReference);body.Add("title",Value("product"));body.Add("requestId",requestId);}
                if(action=="receipt"&&paired&&receiptAvailable)body.Add("flowSerial",Value("flow"));
                if(action=="review_order"||action=="receipt"||action=="wallet"||action=="invalidate"){body.Add("reference",reference);body.Add("requestId",requestId);}
                var reply=json.Deserialize<Dictionary<string,object>>(request(json.Serialize(body)));
                if(closed||reply==null)return null;
                if(!reply.ContainsKey("ok")||!Equals(reply["ok"],true)){
                    if(Text(reply,"state")=="revoked"||Text(reply,"state")=="denied"||Text(reply,"scope")!=scope)ClearSession();
                    return null;
                }
                if(Text(reply,"service")!="copyright"||Text(reply,"scope")==""||(scope!=""&&scope!=Text(reply,"scope"))){ClearSession();return null;}
                return reply;
            }catch{return null;}finally{locked=false;}
        }
        bool Authorized(){
            var r=Call("scope");if(r==null){ClearSession();return false;}
            string currentReference=Text(r,"reference");
            if(currentReference==""||currentReference.Any(Char.IsControl)||
                (scope!=""&&scopeReference!=currentReference)){
                ClearSession();return false;
            }
            receiptAvailable=r.ContainsKey("copyrightReceiptAvailable")&&Equals(r["copyrightReceiptAvailable"],true);
            scope=Text(r,"scope");scopeReference=currentReference;return true;
        }
        void Prepare(){
            if(!Precheck()||prepared)return;
            if(!paired||!VerifyFiles())return;
            if(requestId=="")requestId=Guid.NewGuid().ToString("N");
            var r=Call("prepare");
            if(closed)return;
            if(r==null||Text(r,"state")!="prepared"||Text(r,"requestId")!=requestId||
                Text(r,"reference")!=scopeReference){
                message.Text="未完成回填，请核对原单后重试。";return;
            }
            prepared=true;requestId=Text(r,"requestId");reference=Text(r,"reference");
            message.Text="仅名称已回填，尚未提交。请核对原单回填内容。";
            Show(4);
        }
        string VerifiedReceipt(Dictionary<string,object> reply){
            object raw;
            if(!paired||!receiptAvailable||!ValidEvidenceId(Value("flow"))||Text(reply,"state")!="verified"||Text(reply,"flowSerial")!=Value("flow")||
                !reply.TryGetValue("evidence",out raw))return "";
            var proof=raw as Dictionary<string,object>;
            if(proof==null||!proof.ContainsKey("verified")||!Equals(proof["verified"],true)||
                (proof.ContainsKey("service")&&!Equals(proof["service"],"copyright"))||
                (proof.ContainsKey("reference")&&!Equals(proof["reference"],reference))||
                (proof.ContainsKey("flowSerial")&&!Equals(proof["flowSerial"],Value("flow")))||
                !proof.ContainsKey("originalSha256")||!Equals(proof["originalSha256"],firstHash)||
                !proof.ContainsKey("signedSha256")||!Equals(proof["signedSha256"],secondHash))return "";
            string number=Text(proof,"evidenceRef"),time=Text(proof,"updatedAt");
            DateTimeOffset stamp;
            if(!ValidEvidenceId(number)||!Equals(proof["evidenceRef"],number)||number==reference||
                !DateTimeOffset.TryParseExact(time,new[]{"yyyy-MM-dd'T'HH:mm:ssK","yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"},
                    CultureInfo.InvariantCulture,DateTimeStyles.None,out stamp)||
                !(time.EndsWith("Z",StringComparison.Ordinal)||time.LastIndexOf('+')>10||time.LastIndexOf('-')>10)||
                stamp>DateTimeOffset.UtcNow)return "";
            string label;
            switch(Text(proof,"state")){
                case "received":label="已收件";break;
                case "accepted":label="已受理";break;
                case "needs_material":label="需补正";break;
                case "rejected":label="未通过";break;
                case "completed":label="办理完成";break;
                case "revoked":label="已撤销";break;
                default:return "";
            }
            return label+" · 回执 "+number+" · "+time;
        }
        void OrderAction(string action){
            if(!prepared||reference==""||requestId=="")return;
            if(action=="receipt"&&paired&&receiptAvailable&&!VerifyFiles()){
                if(!closed)Show(3);
                return;
            }
            var r=Call(action);
            if(closed)return;
            if(r==null||Text(r,"reference")!=reference||Text(r,"requestId")!=requestId){
                order.Text="未取得相符的原单回执，请核对后重试。";return;
            }
            reference=Text(r,"reference");
            string verified=action=="receipt"?VerifiedReceipt(r):"";
            if(verified!=""){order.Text=verified;return;}
            string displayNo=Text(r,"displayNo");
            order.Text="原订单 "+(String.IsNullOrWhiteSpace(displayNo)?reference:displayNo)+"　"+
                (action=="wallet"?"已请求打开原单钱包。":Text(r,"state")=="querying"?
                    "已请求查询原单中已提交申请的进度。":"暂未取得可核实的回执，办理进度待核实。请在原订单查询。");
            Sync();
        }
        internal string ReviewRecord(){
            if(closed||!Authorized()||!Review())return null;
            bool company=Yes("company");
            var fields=new {
                applicant=Value("applicant"),code=company?Value("code"):"",
                product=Value("product"),version=Value("version"),complete=Value("complete"),
                ownership=Yes("independent")?"independent":Yes("collab")?"collab":"assign"
            };
            var source=recognizedDigest==null?null:new {
                sha256=recognizedDigest,engine="XuanjunOcr",
                recognizedAt=recognizedAt.UtcDateTime.ToString("o",CultureInfo.InvariantCulture)
            };
            return json.Serialize(new {
                schema="xj-internal-review-0.4",status="内部核对记录，非官方申请材料；未提交",
                applicantType=company?"company":"person",fields,source,manuallyConfirmed=true,
                confirmedAt=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture),
                stampAuthentication="未验证",
                remaining=new[]{"主体证明及适用权属附件","发表、分类和技术环境等官网字段","同版本源程序和文档","官网要求及正式签章页"}
            });
        }
        void ExportReview(){
            if(!Review())return;
            int revision=epoch;
            var dialog=new SaveFileDialog{Filter="内部核对记录|*.json",FileName="软著内部核对记录-非官方.json"};
            if(dialog.ShowDialog()!=true||closed||revision!=epoch)return;
            string record=ReviewRecord();
            if(record==null)return;
            string destination=dialog.FileName;
            string temporary=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(temporary,record,new UTF8Encoding(false));
                if(File.Exists(destination))File.Replace(temporary,destination,null);
                else File.Move(temporary,destination);
                message.Text="已保存内部核对记录，尚未提交。";
            }finally{
                if(File.Exists(temporary))File.Delete(temporary);
            }
        }
        void Download(){
            var dlg=new SaveFileDialog{Filter="信息确认表|*.html",FileName="软著办理信息确认表.html"};
            if(dlg.ShowDialog()==true&&Authorized())File.WriteAllText(dlg.FileName,Template,new UTF8Encoding(true));
        }
        static byte[] ReadLocal(string path){
            using(var stream=File.OpenRead(path)){
                if(stream.Length<1||stream.Length>15*1024*1024)throw new InvalidDataException();
                using(var reader=new BinaryReader(stream))return reader.ReadBytes((int)stream.Length);
            }
        }
        int activeRecognition;
        async void Recognize(){
            int mine=++epoch;
            activeRecognition=mine;
            try{
                var dlg=new OpenFileDialog{Filter="信息确认表图片|*.png;*.jpg;*.jpeg;*.bmp"};
                if(dlg.ShowDialog()!=true||mine!=epoch||!Authorized())return;
                message.Text="本机识别中，可切换为手工填写。";
                byte[] image=ReadLocal(dlg.FileName);
                try{
                    string digest;
                    using(var sha=SHA256.Create())
                        digest=BitConverter.ToString(sha.ComputeHash(image)).Replace("-","").ToLowerInvariant();
                    if(AlreadyRecognized(digest))return;
                    string result=await ReadForm(image,()=>!closed&&epoch==mine&&Authorized());
                    if(closed||epoch!=mine||!Authorized())return;
                    ApplyRecognition(Parse(result),digest);
                }finally{Array.Clear(image,0,image.Length);}
            }catch{
                if(closed||epoch!=mine||!Authorized())return;
                Show(1);message.Text="本机未能识别，已保留原填写内容。";
            }finally{if(activeRecognition==mine)activeRecognition=0;}
        }
        bool AlreadyRecognized(string digest){
            if(recognizedDigest==null||recognizedDigest!=digest)return false;
            Show(1);
            message.Text="已识别同一张表，保留现有核对内容。识别时间 "+
                recognizedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            return true;
        }
        internal void ApplyRecognition(Dictionary<string,string> fields,string digest){
            if(closed||AlreadyRecognized(digest))return;
            if(!fields.Values.Any(value=>value!=null&&Count(value)>0)){
                Show(1);message.Text="未识别到字段，已保留原填写内容。";return;
            }
            Invalidate(1);
            if(closed)return;
            foreach(var key in new[]{"applicant","code","product","version","complete","existingText"})input[key].Clear();
            foreach(var key in new[]{"independent","collab","assign","none","used"})options[key].IsChecked=false;
            foreach(var kv in fields)if(input.ContainsKey(kv.Key))input[kv.Key].Text=kv.Value;
            string v;
            if(fields.TryGetValue("ownership",out v)){
                var selected=new[]{"独立开发","合作|委托","受让|许可"}.Select((a,i)=>Regex.IsMatch(v,a)?i:-1).Where(i=>i>=0).ToArray();
                if(selected.Length==1)options[new[]{"independent","collab","assign"}[selected[0]]].IsChecked=true;
            }
            recognizedDigest=digest;
            recognizedAt=DateTimeOffset.UtcNow;
            Show(1);message.Text="请对照原件核对识别结果并补齐空白。";
        }
        void PickPdf(bool isSigned){
            var dlg=new OpenFileDialog{Filter="PDF 文件|*.pdf"};
            if(dlg.ShowDialog()!=true||!Authorized())return;
            Invalidate(3);
            if(closed)return;
            checks[isSigned?"signedConfirm":"originalConfirm"].IsChecked=false;
            if(isSigned){signedPath=null;secondHash="";signed.Text="";}
            else{originalPath=null;firstHash="";original.Text="";}
            byte[] bytes=null;
            try{
                bytes=ReadLocal(dlg.FileName);string digest=Fingerprint(bytes);
                if(isSigned){signedPath=dlg.FileName;secondHash=digest;signed.Text="已选签章成品 "+Path.GetFileName(dlg.FileName);}
                else{originalPath=dlg.FileName;firstHash=digest;original.Text="已选原件 "+Path.GetFileName(dlg.FileName);}
            }catch{message.Text="请提供完整且不超过 15 MB 的 PDF。";}
            finally{if(bytes!=null)Array.Clear(bytes,0,bytes.Length);}
        }
        bool MatchesSelection(string path,string expected){
            if(String.IsNullOrEmpty(path))return false;
            byte[] data=null;
            try{
                data=ReadLocal(path);
                return Fingerprint(data)==expected;
            }catch(IOException){return false;}
            catch(InvalidDataException){return false;}
            catch(UnauthorizedAccessException){return false;}
            finally{if(data!=null)Array.Clear(data,0,data.Length);}
        }
        void Bind(){
            if(!Precheck())return;
            string error=CheckPair(Value("flow"),Value("signedFlow"),Yes("originalConfirm")&&Yes("signedConfirm"),firstHash,secondHash);
            if(error!=""){bound.Text=error;return;}
            if(!VerifyFiles())return;
            paired=true; for(int k=2;k<pages.Length;k++)if(pages[k].Visibility==Visibility.Visible)RefreshSummary(k);
            bound.Text="已在本机关联，流水号由本人录入，签章真实性未验证。未上传官网。\n原件 SHA-256 "+firstHash+"\n成品 SHA-256 "+secondHash;
        }
        bool VerifyFiles(){
            bool firstValid=MatchesSelection(originalPath,firstHash);
            bool secondValid=MatchesSelection(signedPath,secondHash);
            if(!firstValid||!secondValid){
                Invalidate(3);
                if(closed)return false;
                if(!firstValid){
                    firstHash=original.Text="";
                    originalPath=null;
                    checks["originalConfirm"].IsChecked=false;
                }
                if(!secondValid){
                    secondHash=signed.Text="";
                    signedPath=null;
                    checks["signedConfirm"].IsChecked=false;
                }
                bound.Text="文件已变化或无法读取，请重新选择并核对相应材料。";
                return false;
            }
            return true;
        }
        internal string PreparedFields(string order,string title,string preparation){
            if(closed||!prepared||String.IsNullOrEmpty(preparation)||preparation!=requestId||
                reference!=order||Value("product")!=title||!Authorized()||!Precheck()||
                !CheckPreparedFiles(preparation))return null;
            return new JavaScriptSerializer().Serialize(new {
                service="copyright",reference=order,title,
                applicant=Value("applicant"),applicantType=Yes("company")?"company":"person",
                code=Yes("company")?Value("code"):"",version=Value("version"),complete=Value("complete"),
                ownership=Yes("independent")?"independent":Yes("collab")?"collab":"assign",
                description=Value("existingText"),aiUsage="none"
            });
        }
        internal bool CheckPreparedFiles(string id){
            if(closed||!prepared||requestId!=id)return false;
            if(paired&&VerifyFiles())return true;
            if(!closed)Show(3);
            return false;
        }
        internal string AssistantFacts(){
            if(closed)return "";
            return "软著 · 主体资料"+(Value("applicant")==""?"未填":"已填")+"，软件名称"+(Value("product")==""?"未填":"已填")+
                "，版本"+(Value("version")==""?"未填":"已填")+"，完成日期"+(Value("complete")==""?"未填":"已填")+
                "，原件核对"+(Yes("reviewed")?"已确认":"待核")+"，功能说明"+Count(Value("existingText"))+"字，签章"+(paired?"已关联":"待关联")+"，名称"+(prepared?"已回填":"未回填");
        }
        internal bool HasPendingInput(){
            return !closed&&(locked||(activeRecognition!=0&&activeRecognition==epoch)||originalPath!=null||signedPath!=null||
                options.Any(option=>option.Key!="company"&&option.Value.IsChecked==true)||
                checks.Values.Any(box=>box.IsChecked==true)||
                input.Values.Any(field=>!String.IsNullOrWhiteSpace(field.Text)));
        }
        internal void ClearSession(){
            if(closed)return;closed=true;epoch++;request=null;scope=scopeReference=reference=requestId=firstHash=secondHash="";
            paired=receiptAvailable=false;
            originalPath=signedPath=recognizedDigest=null;
            recognizedAt=default(DateTimeOffset);
            foreach(var c in input.Values)c.Clear();
            foreach(var c in checks.Values)c.IsChecked=false;
            foreach(var c in options.Values)c.IsChecked=false;
            foreach(var summary in caseSummary)summary.Text="";
            bound.Text=original.Text=signed.Text=order.Text=message.Text=count.Text="";
            Children.Clear();Children.Add(Label("会话已结束，请从当前账号重新进入软著申请。"));
        }
    }
}
}

