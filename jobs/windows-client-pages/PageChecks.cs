using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Workspace {
    static int checkedCount;
    static void Need(bool value,string reason){
        if(!value)throw new InvalidOperationException(reason);
        checkedCount++;
    }
    [STAThread] static int Main(){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 12;
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        var window=new Workspace();
        window.ShowInTaskbar=false;
        window.WindowStyle=WindowStyle.None;window.ResizeMode=ResizeMode.NoResize;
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
            Need(window.OwnedWindows.Count==0,"unshown constructor probe still attached");
            window.CheckWalletViews();
            window.CheckRailViews();
            window.CheckPersonViews();
            window.CheckLoginFields();
            window.RecoveryFields();
            window.HelpView(1140,761);
            window.HelpView(806,525);
            Console.WriteLine("ENTERPRISE_METHODS "+checkedCount);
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
            Console.WriteLine("GENERAL_METHODS "+checkedCount);
#endif
            return 0;
        }finally{window.Close();app.Shutdown();}
    }
}
