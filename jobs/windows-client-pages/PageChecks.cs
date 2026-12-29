using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Workspace {
    
// Public component regression. No installer, connection, account or customer data.
static readonly System.Collections.Generic.List<string> observations =
    new System.Collections.Generic.List<string>();
static string ImageOf(FrameworkElement node,string tag) {
    node.UpdateLayout();
    int tw=(int)Math.Ceiling(node.ActualWidth), th=(int)Math.Ceiling(node.ActualHeight);
    Need(tw>0 && th>0 && tw<2000 && th<1600,"invalid view");
    var frame = new System.Windows.Media.Imaging.RenderTargetBitmap(tw,th,96,96,PixelFormats.Pbgra32);
    frame.Render(node);
    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(frame));
    string file = System.IO.Path.Combine(Environment.GetEnvironmentVariable("XJ_OUT"),tag+".png");
    using(var w=System.IO.File.Create(file))png.Save(w);
    using(var h=System.Security.Cryptography.SHA256.Create())
        return BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(file))).Replace("-","");
}
static void Settle(Window owner){
    owner.UpdateLayout();
    owner.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{}));
    owner.UpdateLayout();
}
#if ENTERPRISE
static void VerifyModal(Workspace host, DockPanel area, int width, int height) {
    host.Width=width; host.Height=height;
    area.Children.Clear();
    var background=new ScrollViewer{Content=new Border{Height=1800}};
    area.Children.Add(background);
    Settle(host);background.ScrollToVerticalOffset(107);Settle(host);
    double prior=background.VerticalOffset;
    Need(prior>0,"nonzero owner");
    var form=new StackPanel{Margin=new Thickness(16)};
    var end=new WrapPanel();
    var cancel=new Button{Content="取消",IsCancel=true};
    var retry=new Button{Content="重试",Visibility=Visibility.Collapsed};
    var confirm=new Button{Content="确认",IsEnabled=false};
    var legend=new TextBlock{Text="UI layout check"};
    var note=new TextBlock();
    StyleInlineServiceActions(end,cancel,retry,confirm,legend,note);
    foreach(var x in new[]{cancel,retry,confirm})end.Children.Add(x);
    form.Children.Add(legend);
    form.Children.Add(new Border{Height=750});
    form.Children.Add(end);
    var dlg=host.CreateWalletWindow(area,form,"UI");
    var calls=0;bool visited=false; Exception failure=null;
    cancel.Click+=(s,e)=>{calls++;dlg.Close();};
    var watchdog=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
    watchdog.Tick+=(s,e)=>{watchdog.Stop();if(dlg.IsVisible)dlg.Close();};
    dlg.ContentRendered+=(s,e)=>{
        try{
            if(visited)return;
            visited=true;
            dlg.UpdateLayout();
            var border=(Border)dlg.Content;
            var pane=(ScrollViewer)border.Child;
            Need(dlg.Owner==host && dlg.IsVisible && dlg.ActualWidth==500 && host.OwnedWindows.Count==1,"owned dialog");
            Need(area.Children.Count==2 && area.Children[0] is Canvas,"modal shade");
            Need(pane.ScrollableHeight>0 && pane.VerticalOffset==0,"scroll range");
            pane.ScrollToEnd();Settle(dlg);
            Need(Math.Abs(pane.VerticalOffset-pane.ScrollableHeight)<.01,"full scroll");
            var pt=cancel.TranslatePoint(new Point(0,0),border);
            var finish=confirm.TranslatePoint(new Point(confirm.ActualWidth,confirm.ActualHeight),border);
            Need(pt.Y>=0 && pt.X>=0 && finish.X<=border.ActualWidth && finish.Y<=border.ActualHeight,"clipped action");
            var mid=cancel.TranslatePoint(new Point(cancel.ActualWidth/2,cancel.ActualHeight/2),border);
            var hit=border.InputHitTest(mid) as DependencyObject;
            Need(hit!=null && (cancel==hit || cancel.IsAncestorOf(hit)) && !confirm.IsEnabled,"cancel visible");
            ImageOf(border,"enterprise-public-modal-"+width);
            observations.Add("modal "+width+" width="+dlg.ActualWidth+" end="+pane.VerticalOffset+" owner="+prior);
            var peer=new System.Windows.Automation.Peers.ButtonAutomationPeer(cancel);
            ((System.Windows.Automation.Provider.IInvokeProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)).Invoke();
        }catch(Exception ex){failure=ex;if(dlg.IsVisible)dlg.Close();}
    };
    watchdog.Start();
    try{ ShowWalletOverPage(area,dlg); }finally{watchdog.Stop();}
    if(failure!=null)throw failure;
    Settle(host);
    Need(visited && calls==1 && !dlg.IsVisible && host.OwnedWindows.Count==0,"close once");
    Need(area.Children.Count==1 && area.Children[0]==background && background.VerticalOffset==prior,"owner position");
}
#else
static void VerifyLink(Workspace host, DockPanel area,int width,int height) {
    host.Width=width;host.Height=height;area.Children.Clear();
    var left=new StackPanel{Width=225};
    var text=new TextBlock{Text="设置"};
    var panel=new StackPanel();panel.Children.Add(text);
    var link=new Button{Height=34,Content=panel};
    var menu=new ComboBox{Height=34};menu.Items.Add("简体中文");menu.SelectedIndex=0;
    var chat=new Button{Height=34,Content="新建聊天"};
    StyleCurrentNewChat(chat,menu);
    var input=new TextBox{Text="abc"}; StyleChatInput(input);
    left.Children.Add(chat);left.Children.Add(menu);left.Children.Add(link);left.Children.Add(input);
    DockPanel.SetDock(left,Dock.Left);area.Children.Add(left);
    area.Children.Add(new Border());
    PaintNavigationLink(link,false,false,true,false);
    Settle(host);
    string name="general-public-link-"+width+"-";
    var initial=ImageOf(left,name+"initial");
    PaintNavigationLink(link,true,false,true,false);Settle(host);
    Need(text.FontWeight==FontWeights.Bold && link.Template==SoftButton,"active link");
    var active=ImageOf(left,name+"selected");
    Need(active!=initial,"no selection change");
    foreach(bool open in new[]{true,false}){
        menu.IsDropDownOpen=open;Settle(host);
        Need(menu.IsDropDownOpen==open && chat.BorderThickness.Left==(open?0:2),"menu state");
    }
    PaintNavigationLink(link,false,false,true,false);Settle(host);
    Need(text.FontWeight==FontWeights.Normal && link.Template==FooterLinkFace,"inactive link");
    Need(input.Text=="abc" && input.ActualHeight>=48,"draft");
    var restored=ImageOf(left,name+"returned");
    observations.Add("footer "+width+" selectedChanged="+(active!=initial)+" restoredPixels="+(initial==restored)+" textPreserved="+(input.Text=="abc"));
    Need(link.ActualWidth==225 && link.ActualHeight==34,"footer bounds");
}
#endif

    static int checkedCount;
    static void Need(bool value,string reason){
        if(!value)throw new InvalidOperationException(reason);
        checkedCount++;
    }
    [STAThread] static int Main(){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 12;
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        var window=new Workspace();
        window.ShowInTaskbar=false;
        window.Width=1140;window.Height=806;
        var area=new DockPanel();
        window.Content=area;
        window.Show();window.UpdateLayout();
        try{
#if ENTERPRISE
            foreach(string service in new[]{"patent","copyright","trademark","geo","maintenance","seat_add"}){
                bool isPlan=service=="maintenance";
                Need(!UseCheckoutPage(WalletEntry.Purchase,false,true,service,isPlan),"purchase routed inline");
                Need(UseCheckoutPage(WalletEntry.DirectPage,false,true,service,isPlan),"direct route missing");
                Need(!UseCheckoutPage(WalletEntry.DirectPage,false,false,service,isPlan),"stale host");
                Need(!UseCheckoutPage(WalletEntry.DirectPage,true,true,service,isPlan),"brand routed inline");
            }
            Need(PeerStateLabel("disconnected")=="已断开","disconnect");
            Need(PeerStateLabel("failed")=="连接失败","failure");
            Need(PeerStateLabel("connected")=="通话中","connected");
            Need(MatchingCycleDisplay(100,101,"number")=="","stale quote");
            Need(MatchingCycleDisplay(100,100,"number")=="number","matching quote");
            var button=window.EnterprisePrimary("返回",()=>{});
            area.Children.Add(button);
            window.UpdateLayout();
            Need(button.ActualHeight==32&&button.IsVisible,"primary");
            var field=window.LoginField(new TextBox());
            Need(field.Width==300&&field.CornerRadius.TopLeft==6,"login field");
            var sheet=new StackPanel();sheet.Children.Add(EnterpriseLabel("费用"));
            var dialog=window.CreateWalletWindow(area,sheet,"");
            Need(dialog.Owner==window&&dialog.Width==500&&dialog.Content is Border,"owner and width");
            dialog.Close();
            VerifyModal(window,area,1140,806);
            VerifyModal(window,area,806,585);
            Console.WriteLine("ENTERPRISE_METHODS "+String.Join(" | ",observations)+" "+checkedCount);
#else
            var label=new TextBlock{Text="设置"};
            var panel=new StackPanel();panel.Children.Add(label);
            var link=new Button{Content=panel,Height=34};
            PaintNavigationLink(link,false,false,true,false);
            Need(link.Template==FooterLinkFace,"footer radius");
            PaintNavigationLink(link,true,false,true,false);
            Need(link.Template==SoftButton&&label.FontWeight==FontWeights.Bold,"active footer");
            var menu=new ComboBox();menu.Items.Add("简体中文");
            area.Children.Add(menu);area.Children.Add(link);
            var input=new TextBox();StyleChatInput(input);
            Need(input.MinHeight==48&&input.Template!=null,"input");
            var current=new Button();area.Children.Add(current);StyleCurrentNewChat(current,menu);
            window.UpdateLayout();
            foreach(bool expanded in new[]{false,true,false}){
                menu.IsDropDownOpen=expanded;
                window.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                window.UpdateLayout();
                Need(menu.IsDropDownOpen==expanded&&current.BorderThickness.Left==(expanded?0:2),"language selection");
            }
            VerifyLink(window,area,1260,835);
            VerifyLink(window,area,852,602);
            Console.WriteLine("GENERAL_METHODS "+String.Join(" | ",observations)+" "+checkedCount);
#endif
            return 0;
        }finally{window.Close();app.Shutdown();}
    }
}
