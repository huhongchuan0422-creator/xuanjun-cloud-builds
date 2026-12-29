using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// View-only runner for the original installed WPF assembly on a disposable VM.
// It never invokes a payment, document submission, message, microphone or screen tool.
sealed class InspectInstalled : IWebRequestCreate {
    readonly int port;
    InspectInstalled(int local){port=local;}
    public WebRequest Create(Uri address){
        if(address.Scheme!="https"||address.Host!="desktop.example.invalid"||
           !new[]{"/customer/center/api/enterprise","/customer/center/api/enterprise_reset_request",
                  "/customer/center/api/enterprise_reset_verify","/customer/center/api/enterprise_reset_complete"}.Contains(address.PathAndQuery))
            throw new WebException("Offline view only");
        var local=new Uri("http://127.0.0.1:"+port+address.AbsolutePath);
        var req=(HttpWebRequest)WebRequest.CreateDefault(local);
        req.Proxy=null;req.AllowAutoRedirect=false;return req;
    }
    static Window app;
    static string prefix;
    static string stage="init";
    static IEnumerable<DependencyObject> All(DependencyObject current){
        yield return current;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(current);i++)
            foreach(var nested in All(VisualTreeHelper.GetChild(current,i)))yield return nested;
    }
    static T Visible<T>(DependencyObject parent,Func<T,bool> test) where T:FrameworkElement{
        return All(parent).OfType<T>().FirstOrDefault(x=>x.IsVisible&&test(x));
    }
    static Button ButtonAt(DependencyObject parent,string title){
        return Visible<Button>(parent,b=>Equals(b.Content,title)||Equals(b.Tag,title)||AutomationProperties.GetName(b)==title||
            b.Content is DockPanel&&All((DockPanel)b.Content).OfType<TextBlock>().Any(t=>t.IsVisible&&t.Text==title));
    }
    static async Task Ready(Func<bool> condition){
        for(int tries=0;tries<100;tries++){
            app.UpdateLayout();
            if(condition())return;
            await Task.Delay(55);
        }
        throw new TimeoutException(stage);
    }
    static DependencyObject HitVisual(DependencyObject result){
        // Text hit testing may yield an inline Run. Only accept it via the real containing visual.
        while(result is ContentElement){
            var content=(ContentElement)result;
            var parent=ContentOperations.GetParent(content);
            if(parent==null&&content is FrameworkContentElement)parent=((FrameworkContentElement)content).Parent;
            if(parent==null||ReferenceEquals(parent,result))return null;
            result=parent;
        }
        return result is Visual?result:null;
    }
    static async Task Click(Button button){
        if(button==null||!button.IsEnabled||!button.IsVisible)throw new InvalidOperationException("Not actionable");
        button.BringIntoView();await Task.Delay(140);
        var owner=Window.GetWindow(button);
        owner.UpdateLayout();
        var center=button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),owner);
        var hit=HitVisual(owner.InputHitTest(center) as DependencyObject);
        if(hit==null||hit!=button&&!button.IsAncestorOf(hit))throw new InvalidOperationException("Hit test");
        // A modal button must run on its own dispatcher turn.
        app.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(()=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
        await Task.Delay(240);
    }
    static Window Modal(){return app.OwnedWindows.Cast<Window>().FirstOrDefault(w=>w.IsVisible);}
    static void Capture(Window window,string key){
        window.UpdateLayout();
        if(window==app)ReviewViewport.Check(app,prefix+key);
        var root=(FrameworkElement)window.Content;
        var visual=window==app?root:PresentationSource.FromVisual(window).RootVisual as FrameworkElement;
        int width=(int)Math.Ceiling(visual.ActualWidth),height=(int)Math.Ceiling(visual.ActualHeight);
        if(width<100||height<100)throw new InvalidOperationException("Invalid viewport");
        var frame=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        frame.Render(visual);
        var image=new PngBitmapEncoder();image.Frames.Add(BitmapFrame.Create(frame));
        using(var stream=File.Create(prefix+key+".png"))image.Save(stream);
        Console.WriteLine("CASE "+prefix+key+" "+width+" "+height);
    }
    static void Resize(int width,int height){ReviewViewport.Set(app,width,height);}
    static async Task Management(string key,string name,bool canSpeak){
        stage=key;
        var nav=ButtonAt(app,name);
        if(nav==null){
            await Click(ButtonAt(app,"企业管理"));
            await Ready(()=>ButtonAt(app,name)!=null);
            nav=ButtonAt(app,name);
        }
        await Click(nav);
        await Ready(()=>ButtonAt(app,"发送")!=null&&ButtonAt(app,name)!=null&&ButtonAt(app,name).BorderThickness.Left>0);
        var text=Visible<TextBox>(app,t=>t.AcceptsReturn&&t.IsEnabled);
        var send=ButtonAt(app,"发送");
        if(text==null||text.Text.Length!=0)throw new InvalidOperationException("Missing blank composer");
        bool wasEnabled=send.IsEnabled;
        foreach(var state in new[]{"empty","entered","cleared"}){
            text.Text=state=="entered"?"仅本次页面排版对照":"";
            await Task.Delay(140);
            Capture(app,key+"-"+state);
            if(wasEnabled!=send.IsEnabled||send.IsEnabled!=canSpeak)throw new InvalidOperationException("Send appearance changed");
        }
    }
    static readonly List<string> gaps=new List<string>();
    static async Task Attempt(string name,Func<Task> step){
        stage=name;
        try{await step();}
        catch(Exception ex){
            Console.WriteLine("UI_ERROR "+name+" "+ex.GetType().Name);
            gaps.Add(name);
            // Never continue under an unexpected modal or to an unintended view.
            if(Modal()!=null||!app.IsVisible)throw;
        }
    }
    static bool Word(string text){
        return Visible<TextBlock>(app,v=>v.Text!=null&&v.Text.Contains(text))!=null;
    }
    static async Task Settings(bool verified){
        await Click(ButtonAt(app,"设置管理"));
        await Ready(()=>ButtonAt(app,"管理员")!=null&&ButtonAt(app,"账号安全")!=null);
        var routes=new[]{ "管理员","企业资料","企业认证","员工权限","账号安全","AI 昵称","个性化服务","找问题，领奖励","紧急求助" };
        var tags=new[]{"profile","enterprise-info",verified?"cert-verified":"cert","staff","password","ai-name","brand","reward","help"};
        for(int i=0;i<routes.Length;i++){
            var title=routes[i];var key=tags[i];
            await Attempt(key,async()=>{
                var tab=ButtonAt(app,title);
                if(tab==null)throw new InvalidOperationException("Missing settings tab");
                if(tab.FontWeight!=FontWeights.Bold)await Click(tab);
                await Ready(()=>ButtonAt(app,title)!=null&&ButtonAt(app,title).FontWeight==FontWeights.Bold);
                if(key=="profile")await Ready(()=>Visible<TextBox>(app,t=>AutomationProperties.GetName(t)=="姓名")!=null);
                if(key=="staff")await Ready(()=>Word("示例员工"));
                if(key=="brand")await Ready(()=>Word("已购样式"));
                if(key=="cert")await Ready(()=>Word("注册地"));
                if(key=="cert-verified")await Ready(()=>Word("识别和查重已完成"));
                if(key=="reward")await Ready(()=>ButtonAt(app,"找问题，领奖励，去反馈")!=null);
                if(key=="ai-name")await Ready(()=>ButtonAt(app,"确认预览并查看报价")!=null);
                await Task.Delay(360);
                Capture(app,key);
                if(key=="profile"){
                    var name=Visible<TextBox>(app,t=>AutomationProperties.GetName(t)=="姓名");
                    if(name.Text!=(verified?"示例姓名":""))throw new InvalidOperationException("Profile value drift");
                }
                if(key=="ai-name"){
                    var box=Visible<TextBox>(app,t=>t.MaxLength==40&&t.IsEnabled);
                    if(box==null)throw new InvalidOperationException("No nickname field");
                    var initial=box.Text;
                    box.Text=new string('名',40);await Task.Delay(180);Capture(app,"ai-name-long");
                    box.Text=initial;await Task.Delay(180);Capture(app,"ai-name-restored");
                }
            });
        }
        await Click(ButtonAt(app,"管理员"));
        await Ready(()=>Visible<TextBox>(app,t=>AutomationProperties.GetName(t)=="姓名")!=null);
        Capture(app,"settings-return");
    }
    static CheckBox SampleMember(){
        return All(app).OfType<CheckBox>().Where(c=>c.IsVisible&&c.IsEnabled&&
            All(c).OfType<TextBlock>().Any(t=>t.IsVisible&&(t.Text=="姓名 林示例"||t.Text=="林示例"))).SingleOrDefault();
    }
    static async Task MemberState(bool selected,string frame){
        await Ready(()=>{
            var row=SampleMember();
            var join=ButtonAt(app,"加入对话");
            return row!=null&&row.IsChecked==selected&&join!=null&&join.IsEnabled==selected;
        });
        await Task.Delay(350);
        var current=SampleMember();
        var action=ButtonAt(app,"加入对话");
        if(current==null||current.IsChecked!=selected||action==null||action.IsEnabled!=selected)
            throw new InvalidOperationException("Unstable member selection");
        Capture(app,frame);
    }
    static void ToggleSample(){
        var box=SampleMember();
        if(box==null)throw new InvalidOperationException("Member not visible");
        var peer=new System.Windows.Automation.Peers.CheckBoxAutomationPeer(box);
        var toggle=(System.Windows.Automation.Provider.IToggleProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
        toggle.Toggle();
    }
    static async Task InvitationStates(){
        if(SampleMember()==null||SampleMember().IsChecked!=false||ButtonAt(app,"加入对话").IsEnabled)
            throw new InvalidOperationException("Expected no initial selection");
        ToggleSample();
        await MemberState(true,"invite-selected");
        ToggleSample();
        await MemberState(false,"invite-cleared");
        ToggleSample();
        await Ready(()=>ButtonAt(app,"加入对话").IsEnabled);
        await Click(ButtonAt(app,"外部专家"));
        await Ready(()=>SampleMember()==null&&ButtonAt(app,"+")!=null);
        Capture(app,"invite-external");
        await Click(ButtonAt(app,"本企业成员"));
        await MemberState(false,"invite-back");
    }
    static async Task ChatStates(){
        await Click(ButtonAt(app,"邀请成员"));
        await Ready(()=>ButtonAt(app,"本企业成员")!=null&&Word("林示例"));
        Capture(app,"invite");
        await Attempt("invite-selection",InvitationStates);
        await Click(ButtonAt(app,"×"));
        await Ready(()=>ButtonAt(app,"本企业成员")==null);
        Capture(app,"invite-returned");
        await Click(ButtonAt(app,"智能优化"));
        await Ready(()=>Visible<Button>(app,b=>Equals(b.Tag,3)&&Equals(b.Content,"系统报价"))!=null);
        var keys=new[]{"optimization","optimization-system","optimization-feature","saas-quote"};
        for(int i=0;i<keys.Length;i++){
            int index=i;
            var tab=Visible<Button>(app,b=>Equals(b.Tag,index));
            if(i>0)await Click(tab);
            await Ready(()=>tab.Foreground is SolidColorBrush&&((SolidColorBrush)tab.Foreground).Color==Colors.White);
            await Task.Delay(250);Capture(app,keys[i]);
        }
    }
    static async Task Ledger(string key,bool order){
        var stored=Visible<StackPanel>(app,p=>p.Children.OfType<TextBlock>().Any(t=>t.Text=="储值余额"));
        var button=order?ButtonAt(app,"FW1042"):(stored==null?null:ButtonAt(stored,"查看明细"));
        if(button==null)throw new InvalidOperationException("Missing wallet link");
        button.BringIntoView();await Task.Delay(240);Capture(app,key+"-before");
        await Click(button);
        await Ready(()=>Modal()!=null);
        var view=Modal();
        if(view.Owner!=app||view.Title!=(order?"订单明细":"储值余额明细"))throw new InvalidOperationException("Unexpected ledger");
        view.UpdateLayout();
        Capture(view,key);
        var cells=All(view).OfType<TextBlock>().Where(t=>t.IsVisible&&!String.IsNullOrEmpty(t.Text)).ToList();
        bool valid=!cells.Any(t=>t.Text.Contains("fixture-paid-")||t.Text.Contains("internal-fixture-"));
        if(order){
            var lines=cells.Where(t=>t.Text.Contains("FW1042")&&t.Text.Contains("CNY")).ToList();
            valid=valid&&lines.Count==2&&lines.All(t=>t.ActualHeight>0&&t.ActualHeight<=Math.Ceiling(t.LineHeight))&&
                lines.Any(t=>t.Text.Contains("支出")&&t.Text.Contains("−80.00")&&t.Text.Contains("120.00"))&&
                lines.Any(t=>t.Text.Contains("退款")&&t.Text.Contains("＋30.00")&&t.Text.Contains("150.00"));
        }else{
            var rows=All(view).OfType<Grid>().Select(g=>g.Children.OfType<TextBlock>().Where(t=>t.IsVisible).Select(t=>t.Text).ToArray())
                .Where(r=>r.Contains("FW1042")&&r.Contains("人民币")).ToList();
            valid=valid&&rows.Count==2&&rows.Any(r=>r.Contains("支出")&&r.Contains("−80.00")&&r.Contains("120.00"))
                &&rows.Any(r=>r.Contains("退款")&&r.Contains("+30.00")&&r.Contains("150.00"));
        }
        await Click(ButtonAt(view,"关闭"));
        await Ready(()=>Modal()==null&&button.IsLoaded&&ButtonAt(app,"FW1042")!=null);
        await Task.Delay(240);Capture(app,key+"-return");
        if(!valid)throw new InvalidOperationException("Linked refund, debit or line layout changed");
    }
    static async Task Bills(bool custom){
        await Click(ButtonAt(app,"钱包"));
        await Ready(()=>Word("订单与流水")&&ButtonAt(app,"FW1042")!=null);
        Capture(app,"wallet");
        if(prefix=="review-issued-"){
            await Click(ButtonAt(app,"获取与抵扣规则"));
            await Ready(()=>Word("企业专属抵扣券")&&ButtonAt(app,"×")!=null);
            Capture(app,"gift-page");
            return;
        }
        if(!custom)return;
        foreach(int width in new[]{1140,806}){
            Resize(width,width==1140?806:525);
            await Task.Delay(240);
            var id="ledger-"+width+"-";
            await Attempt(id+"stored",()=>Ledger(id+"stored",false));
            await Attempt(id+"order",()=>Ledger(id+"order",true));
        }
        Resize(1140,806);await Task.Delay(240);
        var quoteButtons=All(app).OfType<Button>().Where(b=>b.IsVisible&&Equals(b.Content,"查看报价和交付范围")).ToArray();
        if(quoteButtons.Length!=2)throw new InvalidOperationException("No separate quote examples");
        if(Word("internal-fixture-")){Console.WriteLine("UI_ERROR pending-internal-number");gaps.Add("pending-number");}
        foreach(int width in new[]{1140,806}){
            int pos=width==1140?0:1;
            Resize(width,width==1140?806:525);
            if(pos==1){
                await Click(ButtonAt(app,"钱包"));
                await Ready(()=>Visible<Button>(app,b=>Equals(b.Content,"查看报价和交付范围"))!=null&&Word("订单与流水"));
                quoteButtons=All(app).OfType<Button>().Where(b=>b.IsVisible&&Equals(b.Content,"查看报价和交付范围")).ToArray();
            }
            await Click(quoteButtons[pos]);
            await Ready(()=>ButtonAt(app,"返回应用")!=null&&ButtonAt(app,"确认并付款")!=null);
            string name="custom-"+width;
            Capture(app,name+"-before");
            var button=ButtonAt(app,"查看报价和交付范围");
            await Click(button);
            await Ready(()=>Word("核对交付内容后可返回原页面"));
            Capture(app,name+"-open");
            var confirm=ButtonAt(app,"确认并付款");
            confirm.BringIntoView();await Task.Delay(180);
            Capture(app,name+"-bottom");
            await Click(button);
            await Ready(()=>!Word("核对交付内容后可返回原页面"));
            Capture(app,name+"-return");
        }
        Resize(1140,806);
    }
    static async Task BusinessEntry(string name,string entry,string key){
        await Click(ButtonAt(app,name));
        await Ready(()=>ButtonAt(app,entry)!=null);
        await Click(ButtonAt(app,entry));
        await Ready(()=>ButtonAt(app,"返回服务")!=null);
        Capture(app,key);
        var cue=Visible<Button>(app,b=>b.Content is TextBlock&&((TextBlock)b.Content).Text.StartsWith("点击"));
        if(cue!=null){
            cue.BringIntoView();cue.Focus();await Task.Delay(150);Capture(app,key+"-focus");
            await Click(cue);await Task.Delay(450);Capture(app,key+"-next");
        }
        var back=ButtonAt(app,"返回服务");
        if(back!=null){
            await Click(back);await Ready(()=>ButtonAt(app,entry)!=null);
            Capture(app,key+"-returned");
        }
    }
    static async Task Service(string key,string name,string action){
        stage=key;
        await Click(ButtonAt(app,name));
        await Ready(()=>ButtonAt(app,action)!=null);
        var link=ButtonAt(app,action);
        link.BringIntoView();await Task.Delay(160);
        Capture(app,key+"-before");
        await Click(link);
        await Ready(()=>Modal()!=null||ButtonAt(app,"开通并付款")!=null);
        var dialog=Modal();
        var view=dialog??app;
        File.AppendAllText("presentation.tsv",prefix+key+"\t"+(dialog==null?"inline":"owned")+"\n");
        Capture(view,key+"-open");
        await Task.Delay(700);
        var cancel=ButtonAt(view,"取消")??ButtonAt(view,"返回企业版维护");
        var pay=ButtonAt(view,"确认付款")??ButtonAt(view,"开通并付款");
        if(cancel==null||pay==null)throw new InvalidOperationException("Missing checkout controls");
        var options=All(view).OfType<RadioButton>().Where(x=>x.IsVisible).ToList();
        if(options.Count!=3||options.Count(x=>x.IsChecked==true)!=1)throw new InvalidOperationException("No unique selection");
        Capture(view,key+"-settled");
        if(dialog!=null)Capture(app,key+"-behind");
        Console.WriteLine("CASE "+prefix+key+" presentation="+(dialog==null?"inline":"owned")+" submitEnabled="+pay.IsEnabled);
        cancel.BringIntoView();await Task.Delay(140);
        Capture(view,key+"-bottom");
        await Click(cancel);
        await Ready(()=>Modal()==null&&ButtonAt(app,action)!=null);
        if(!Object.ReferenceEquals(ButtonAt(app,action),link))throw new InvalidOperationException("Not original service");
        Capture(app,key+"-return");
    }
    // The read-only fixture does not provide accounts or a mail service. It only
    // advances the displayed step for a reserved, non-routable example address.
    static async Task AccountViews(){
        Resize(1140,761);await Task.Delay(200);Capture(app,"account-login");
        await Click(ButtonAt(app,"忘记密码"));
        await Ready(()=>ButtonAt(app,"继续，获取验证码")!=null);
        Capture(app,"reset");
        Visible<TextBox>(app,t=>t.MaxLength==254).Text="ui-account@example.invalid";
        await Click(ButtonAt(app,"继续，获取验证码"));
        await Ready(()=>ButtonAt(app,"验证并继续")!=null);
        Capture(app,"reset-code");
        await Click(ButtonAt(app,"返回修改邮箱"));
        await Ready(()=>ButtonAt(app,"继续，获取验证码")!=null);
        Capture(app,"reset-return");
        await Click(ButtonAt(app,"继续，获取验证码"));
        await Ready(()=>ButtonAt(app,"验证并继续")!=null);
        Visible<TextBox>(app,t=>t.MaxLength==6).Text="000000";
        await Click(ButtonAt(app,"验证并继续"));
        await Ready(()=>ButtonAt(app,"确认重设")!=null);
        Capture(app,"reset-new");
        var fields=All(app).OfType<PasswordBox>().Where(t=>t.IsVisible).ToArray();
        if(fields.Length!=2)throw new InvalidOperationException("Missing reset fields");
        fields[0].Password=fields[1].Password=Guid.NewGuid().ToString("N");
        await Click(ButtonAt(app,"确认重设"));
        await Ready(()=>Word("密码重设完成")&&ButtonAt(app,"返回登录")!=null);
        Capture(app,"reset-done");
        await Click(ButtonAt(app,"返回登录"));
        await Ready(()=>ButtonAt(app,"登录")!=null);
        Capture(app,"reset-returned");
    }
    static async Task Run(string path,bool available){
        var assembly=Assembly.LoadFrom(path);
        var client=Activator.CreateInstance(assembly.GetType("EnterpriseClient",true),true);
        app=(Window)Activator.CreateInstance(assembly.GetType("Workspace",true),new object[]{client});
        app.ShowInTaskbar=false;app.ShowActivated=false;app.Show();
        stage="start-login";await Ready(()=>ButtonAt(app,"登录")!=null);
        if(prefix=="review-account-"){await AccountViews();return;}
        Resize(1140,806);
        Capture(app,"login");
        Visible<TextBox>(app,v=>v.IsEnabled).Text="example@example.invalid";
        Visible<PasswordBox>(app,v=>v.IsEnabled).Password=Guid.NewGuid().ToString("N");
        await Click(ButtonAt(app,"登录"));
        if(prefix=="review-issued-"){
            stage="issued-rules";
            await Ready(()=>Modal()==null&&ButtonAt(app,"新建聊天")!=null&&ButtonAt(app,"钱包")!=null);
            await Bills(false);
            return;
        }
        stage="gift";await Ready(()=>Modal()!=null);
        var gift=Modal();
        CaptureGiftFrame(gift,prefix+"gift");
        if(prefix=="review-later-"){
            await Click(ButtonAt(gift,"稍后"));
            await Ready(()=>Modal()==null&&ButtonAt(app,"新建聊天")!=null);
            Capture(app,"gift-later-return");
            return;
        }
        if(!await InspectGiftTerms(gift,prefix+"gift"))throw new InvalidOperationException("Unexpected gift contents");
        await Ready(()=>Modal()==null&&ButtonAt(app,"新建聊天")!=null);
        Capture(app,"gift-return");
        await Attempt("rules-from-header",async()=>{
            var title="企业抵扣券 ¥5,000 ≈ 740.74 USDT";
            await Ready(()=>ButtonAt(app,title)!=null);
            await Click(ButtonAt(app,title));
            await Ready(()=>Word("如何抵扣")&&ButtonAt(app,"×")!=null);
            string last=available?"首笔充值已达 ¥1,000.00 要求。":"企业钱包首笔储值实际到账满人民币 1,000 元。";
            Capture(app,"gift-header");
            var terms=Visible<TextBlock>(app,t=>t.Text!=null&&t.Text.Contains("不含管理员")&&
                t.Text.Contains("至少两名已绑定并启用的员工")&&t.Text.Contains("通过企业认证")&&t.Text.Contains(last));
            if(terms==null){gaps.Add("rules-copy");Console.WriteLine("UI_ERROR rules-copy IncompleteGiftRules");}
            var end=ButtonAt(app,"查看发放记录");
            if(end!=null)end.BringIntoView();
            await Task.Delay(200);Capture(app,"gift-header-end");
            await Click(ButtonAt(app,"×"));
            await Ready(()=>ButtonAt(app,"新建聊天")!=null&&ButtonAt(app,title)!=null&& !Word("如何抵扣"));
            Capture(app,"gift-header-return");
        });
        foreach(var key in new[]{"综合管理","财务管理","采购管理","销售管理"})
            await Attempt(key,()=>Management("management-"+Array.IndexOf(new[]{"综合管理","财务管理","采购管理","销售管理"},key),key,available));
        stage="chat";
        await Click(ButtonAt(app,"新建聊天"));
        await Ready(()=>ButtonAt(app,"@AI")!=null&&ButtonAt(app,"邀请成员")!=null);
        Resize(1140,767);await Task.Delay(200);Capture(app,"chat");
        Resize(1140,806);await Task.Delay(200);
        await Attempt("chat-states",ChatStates);
        await Attempt("settings",()=>Settings(available));
        await Attempt("wallet",()=>Bills(available));
        Resize(1140,806);
        await Attempt("lookup",async()=>{
            await Click(ButtonAt(app,"知识产权查询"));
            await Ready(()=>ButtonAt(app,"打开官方查询")!=null||Word("知识产权查询")&&ButtonAt(app,"返回聊天")!=null);
            await Task.Delay(400);Capture(app,"lookup");
        });
        if(!available){
            await Attempt("patent-purchase",async()=>{
                await Click(ButtonAt(app,"专利申请"));
                await Ready(()=>ButtonAt(app,"购买次数")!=null);
                Capture(app,"patent-purchase");
            });
            return;
        }
        await Attempt("patent-submit",()=>BusinessEntry("专利申请","进入专利申请系统","patent-submit"));
        await Attempt("copyright-flow",()=>BusinessEntry("软著申请","进入软著申请","copyright-flow"));
        await Attempt("trademark-flow",()=>BusinessEntry("商标申请","进入商标申请","trademark-flow"));
        await Attempt("geo-flow",()=>BusinessEntry("GEO 优化","进入GEO 优化","geo-flow"));
        foreach(int width in new[]{1140,806}){
            Resize(width,width==1140?806:525);await Task.Delay(250);
            string key=width+"-";
            await Attempt(key+"maintenance",()=>Service(key+"maintenance","企业版维护","购买维护"));
            await Attempt(key+"seats",()=>Service(key+"seats","企业版维护","增购席位"));
            await Attempt(key+"geo",()=>Service(key+"geo","GEO 优化","续购 GEO 优化"));
            await Attempt(key+"patent",()=>Service(key+"patent","专利申请","继续购买次数"));
            await Attempt(key+"copyright",()=>Service(key+"copyright","软著申请","继续购买次数"));
            await Attempt(key+"trademark",()=>Service(key+"trademark","商标申请","继续购买次数"));
            stage=key+"rail";
            var railButton=ButtonAt(app,"知识产权查询");
            var footer=ButtonAt(app,"设置管理");
            if(railButton==null||footer==null)throw new InvalidOperationException("Missing sidebar targets");
            railButton.BringIntoView();await Task.Delay(200);
            Capture(app,key+"rail-lookup");
            var rail=All(app).OfType<ScrollViewer>().First(x=>x.IsAncestorOf(railButton));
            var old=rail.VerticalOffset;rail.ScrollToEnd();await Task.Delay(200);
            Capture(app,key+"rail-end");
            rail.ScrollToVerticalOffset(old);await Task.Delay(200);
            Capture(app,key+"rail-return");
        }
    }
    [STAThread] public static int Main(string[] args){
        int port;
        if(args.Length!=3||Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||
           !int.TryParse(args[1],out port)||port<1024||port>65535)return 9;
        var sink=new InspectInstalled(port);
        if(!WebRequest.RegisterPrefix("https://desktop.example.invalid/",sink)||!WebRequest.RegisterPrefix("https://",sink)||
           !WebRequest.RegisterPrefix("http://",sink))return 8;
        prefix="review-"+args[2]+"-";
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        var instance=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        instance.Startup+=async(sender,eventArgs)=>{
            try{await Run(args[0],args[2]=="on");instance.Shutdown(gaps.Count==0?0:4);}
            catch(Exception problem){Console.WriteLine("UI_ERROR "+stage+" "+problem.GetType().Name);instance.Shutdown(1);}
        };
        return instance.Run();
    }
    // Render the window visual, not its margin-offset StackPanel.
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct GiftRect { public int Left,Top,Right,Bottom; }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct GiftPoint { public int X,Y; }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr h,out GiftRect bounds);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h,out GiftRect bounds);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ClientToScreen(IntPtr h,ref GiftPoint p);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr h,IntPtr destination,uint flags);
    static bool SaveOwnedGift(IntPtr h,string key,int width,int height){
        if(width<120||width>2048||height<100||height>2048)throw new InvalidOperationException("Gift bounds");
        using(var image=new System.Drawing.Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format24bppRgb)){
            using(var graph=System.Drawing.Graphics.FromImage(image)){
                var dc=graph.GetHdc();
                try{if(!PrintWindow(h,dc,2))return false;}
                finally{graph.ReleaseHdc(dc);}
            }
            // An empty or all-black print is not a usable non-client capture.
            int paper=0,ticket=0;
            for(int y=0;y<height;y+=4)for(int x=0;x<width;x+=4){
                var color=image.GetPixel(x,y);
                if(color.R>230&&color.G>230&&color.B>230)paper++;
                if(color.R>105&&color.G<100&&color.B<110)ticket++;
            }
            if(paper<50||ticket<50)return false;
            image.Save(key+"-gift-window.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        return true;
    }
    static object MeasureGiftCopy(StackPanel root,FrameworkElement visual,Button[] actions,string name,double clientWidth,double clientHeight){
        var body=root.Children.OfType<TextBlock>().Last();
        var text=body.Text??"";
        var win=Window.GetWindow(root);
        var key=Path.GetFileName(name);
        bool terms=win.Title=="领取条件";
        bool expectedMet=key=="met"||key=="review-on-gift-terms";
        string threshold=expectedMet?"首笔充值已达 ¥1,000.00 要求。":"还需本企业首笔充值实际到账至少 ¥1,000.00。";
        bool employee=text.Contains("至少 2 名启用的员工");
        bool license=text.Contains("营业执照识别");
        bool topup=text.EndsWith(threshold,StringComparison.Ordinal);
        bool eligibleCopy=terms?employee&&license&&topup&&text.Contains("每家企业限领一次")&&
            text.Contains(Environment.NewLine+threshold)&&Equals(actions[1].Content,"确认，去设置"):
            win.Title=="企业大礼包"&&text.Contains("查看领取条件")&&Equals(actions[1].Content,"领取");
        var at=body.TranslatePoint(new Point(0,0),visual);
        var end=body.ContentEnd.GetCharacterRect(System.Windows.Documents.LogicalDirection.Backward);
        double lineBottom=end.IsEmpty?-1:at.Y+end.Bottom;
        double buttonTop=actions.Min(button=>button.TranslatePoint(new Point(0,0),visual).Y);
        var sizeProbe=new TextBlock{Text=text,FontFamily=body.FontFamily,FontSize=body.FontSize,
            FontWeight=body.FontWeight,FontStyle=body.FontStyle,TextWrapping=body.TextWrapping,
            TextTrimming=TextTrimming.None,LineHeight=body.LineHeight,LineStackingStrategy=body.LineStackingStrategy,
            Padding=body.Padding,Language=body.Language};
        sizeProbe.Measure(new Size(body.ActualWidth,Double.PositiveInfinity));
        bool fits=body.IsVisible&&!end.IsEmpty&&end.Height>0&&lineBottom>at.Y&&lineBottom<=buttonTop&&
            at.X>=0&&at.X+body.ActualWidth<=clientWidth+.1&&at.Y>=0&&
            sizeProbe.DesiredSize.Height<=body.ActualHeight+.1&&at.Y+body.ActualHeight<=Math.Min(buttonTop,clientHeight)+.1;
        if(!eligibleCopy||!fits||!Equals(actions[0].Content,"稍后")){
            gaps.Add(key+"-copy");
            Console.WriteLine("UI_ERROR "+key+" GiftCopyMismatch");
        }
        return new {terms=terms,state=terms?(expectedMet?"met":"unmet"):"before",staff=employee,
            verification=license,topup=topup,contentMatches=eligibleCopy,complete= fits,
            textHeight=body.ActualHeight,requiredHeight=sizeProbe.DesiredSize.Height,
            lastLineBottom=lineBottom,buttonTop=buttonTop,clearance=buttonTop-lineBottom};
    }
    static void CaptureGiftFrame(Window window,string name){
        window.UpdateLayout();
        var root=window.Content as StackPanel;
        if(root==null)return;
        var area=root.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().SingleOrDefault();
        if(area==null||area.Columns!=2)return;
        var controls=area.Children.OfType<Button>().ToArray();
        if(controls.Length!=2||!controls[0].IsCancel||!controls[1].IsDefault)return;
        var visual=PresentationSource.FromVisual(window).RootVisual as FrameworkElement;
        if(visual==null||!visual.IsVisible)throw new InvalidOperationException("Missing modal visual");
        var size=visual.RenderSize;
        foreach(var action in controls){
            var corner=action.TranslatePoint(new Point(0,0),visual);
            var center=action.TranslatePoint(new Point(action.ActualWidth/2,action.ActualHeight/2),visual);
            var hit=HitVisual(visual.InputHitTest(center) as DependencyObject);
            if(!action.IsVisible||!action.IsEnabled||action.ActualWidth<120||action.ActualHeight<36||
               corner.X<0||corner.Y<0||corner.X+action.ActualWidth>size.Width+.1||
               corner.Y+action.ActualHeight>size.Height+.1||hit==null||
               (hit!=action&&!action.IsAncestorOf(hit)))throw new InvalidOperationException("Incomplete gift action");
            Console.WriteLine("BUTTON {0} x={1:F1} y={2:F1} w={3:F1} h={4:F1} frame={5:F1}x{6:F1} panel={7:F1}x{8:F1}",
                action.IsCancel?"later":"proceed",corner.X,corner.Y,action.ActualWidth,action.ActualHeight,
                size.Width,size.Height,root.ActualWidth,root.ActualHeight);
        }
        var a=controls[0];var b=controls[1];
        var left=a.TranslatePoint(new Point(0,0),visual);
        var right=b.TranslatePoint(new Point(0,0),visual);
        if(window.Owner==null||!window.IsVisible)throw new InvalidOperationException("Owned dialog required");
        var h=new System.Windows.Interop.WindowInteropHelper(window).Handle;
        GiftRect frameBounds,client;
        var origin=new GiftPoint();
        if(h==IntPtr.Zero||!GetClientRect(h,out client)||!GetWindowRect(h,out frameBounds)||!ClientToScreen(h,ref origin))
            throw new InvalidOperationException("Cannot locate gift edges");
        var sourceDpi=PresentationSource.FromVisual(window).CompositionTarget.TransformToDevice;
        double sx=sourceDpi.M11,sy=sourceDpi.M22;
        double clientWidth=(client.Right-client.Left)/sx,clientHeight=(client.Bottom-client.Top)/sy;
        double insetLeft=left.X,insetRight=clientWidth-right.X-b.ActualWidth;
        double groupCenter=(left.X+right.X+b.ActualWidth)/2,midpoint=clientWidth/2;
        // WPF button coordinates have the client origin, not the outer border origin.
        var firstScreen=a.PointToScreen(new Point(0,0));
        var endScreen=b.PointToScreen(new Point(b.ActualWidth,b.ActualHeight));
        double outerLeft=(firstScreen.X-frameBounds.Left)/sx,outerRight=(frameBounds.Right-endScreen.X)/sx;
        int pxWidth=frameBounds.Right-frameBounds.Left,pxHeight=frameBounds.Bottom-frameBounds.Top;
        bool printed=SaveOwnedGift(h,name,pxWidth,pxHeight);
        var geometry=new {group=Path.GetFileName(name),copy=MeasureGiftCopy(root,visual,controls,name,clientWidth,clientHeight),width=clientWidth,height=clientHeight,center=groupCenter,midpoint=midpoint,
            outerWidthPx=pxWidth,outerHeightPx=pxHeight,clientLeftPx=origin.X-frameBounds.Left,
            clientTopPx=origin.Y-frameBounds.Top,outerLeft=outerLeft,outerRight=outerRight,wholeWindow=printed,
            insetLeft=insetLeft,insetRight=insetRight,gap=right.X-left.X-a.ActualWidth,
            scaleX=sourceDpi.M11,scaleY=sourceDpi.M22,
            buttons=controls.Select(x=>{
                var at=x.TranslatePoint(new Point(x.ActualWidth/2,x.ActualHeight/2),visual);
                return new {centerX=at.X,centerY=at.Y,width=x.ActualWidth,height=x.ActualHeight};
            }).ToArray()};
        File.AppendAllText("gift-geometry.jsonl",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(geometry)+"\n");
        Console.WriteLine("GIFT_GROUP "+new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(geometry));
        if(Math.Abs(insetLeft-insetRight)>1||Math.Abs(groupCenter-midpoint)>.5||Math.Abs(outerLeft-outerRight)>1||
           left.Y+a.ActualHeight>clientHeight||right.Y+b.ActualHeight>clientHeight||
           Math.Abs(a.ActualWidth-b.ActualWidth)>1||Math.Abs(a.ActualHeight-b.ActualHeight)>1||
           Math.Abs(left.Y-right.Y)>1||geometry.gap<0){
            gaps.Add(name+"-geometry");
            Console.WriteLine("UI_ERROR "+name+" GiftGeometryMismatch");
        }
        Console.WriteLine("GIFT title={0} actualScale={1:F2}x{2:F2}",window.Title,sourceDpi.M11,sourceDpi.M22);
        // Extra raster sizes never count as a system scaling or monitor change.
        foreach(int dpi in new[]{96,120,144}){
            var factor=dpi/96d;
            var frame=new RenderTargetBitmap((int)Math.Ceiling(clientWidth*factor),(int)Math.Ceiling(clientHeight*factor),dpi,dpi,PixelFormats.Pbgra32);
            frame.Render(visual);
            var image=new PngBitmapEncoder();image.Frames.Add(BitmapFrame.Create(frame));
            var suffix=dpi==96?"":"-raster-"+dpi;
            using(var stream=File.Create(name+"-gift-whole"+suffix+".png"))image.Save(stream);
        }
    }
    static async Task<bool> InspectGiftTerms(Window window,string name){
        var root=window.Content as StackPanel;
        if(root==null)return false;
        var area=root.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().SingleOrDefault();
        if(area==null||area.Columns!=2)return false;
        var pair=area.Children.OfType<Button>().ToArray();
        if(pair.Length!=2||!pair[0].IsCancel||!pair[1].IsDefault||
           !Equals(pair[0].Content,"稍后")||!Equals(pair[1].Content,"领取"))return false;
        // Only the first click in the isolated .195 host opens terms. Never invoke the second action.
        await Click(pair[1]);
        await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
        if(!window.IsVisible||!Equals(window.Content,root)||window.Title!="领取条件"||!Equals(pair[1].Content,"确认，去设置"))
            throw new InvalidOperationException("Unexpected gift transition");
        CaptureGiftFrame(window,name+"-terms");
        await Click(pair[0]);
        if(window.IsVisible)throw new InvalidOperationException("Gift did not dismiss");
        return true;
    }

}
