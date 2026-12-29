// Disposable WPF control check. Only synthetic display data and no services.
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Web.Script.Serialization;
using System.Windows.Automation;
using System.Linq;
using System.Collections.Generic;
using System.IO;

partial class Workspace {
    sealed class RailContext {
        public ScrollViewer scroll;
        public Button footer, current, last, expand;
        public TextBlock history;
        public List<Button> management=new List<Button>();
        public List<Button> services=new List<Button>();
    }
    readonly List<object> railFrames=new List<object>();
    static readonly string[] RailSections={"综合管理","财务管理","采购管理","销售管理"};
    static readonly string[] RailLabels={"专利申请","软著申请","商标申请","GEO 优化","企业版维护","知识产权查询"};
    static readonly string[] RailPrices={"¥699 ≈ 103.56 USDT","¥199 ≈ 29.48 USDT","¥99 ≈ 14.67 USDT",
        "¥999 ≈ 148.00 USDT","¥99 ≈ 14.67 USDT"};
    RailContext MountRail(int selected,int rows,double previousOffset){
        var result=new RailContext();
        var enterprise=new {SessionRevision=1};
        int railSession=enterprise.SessionRevision;
        bool guest=false;
        enterpriseLayout.Children.Clear();navigationItems.Clear();enterpriseNavigationLabels.Clear();
        var left=enterpriseNavigationRoot=new StackPanel{Background=Ink("#F1F6FC"),Margin=new Thickness(2,9,2,0)};
        var sidebar=new DockPanel{Width=246,Background=Ink("#F1F6FC")};
        Add(sidebar,new Border{Width=1,Background=Ink("#DCE6F2")},Dock.Right);
        var footer=enterpriseFooter=new StackPanel{Margin=new Thickness(2,0,2,11)};
        Add(sidebar,footer,Dock.Bottom);
        var navigationScroll=new ScrollViewer{Content=left,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
        sidebar.Children.Add(navigationScroll);
        enterpriseSidebar=sidebar;
        Add(enterpriseLayout,sidebar,Dock.Left);
        var chatPane=new Grid();
        var content=new DockPanel();
        enterprisePageSurface=content;
        chatPane.Children.Add(content);
        enterpriseLayout.Children.Add(chatPane);
        FitEnterpriseWorkspace();
        var first=EnterprisePrimary("新建聊天",()=>HighlightNavigation("新建聊天"));
        left.Children.Add(first);
        left.Children.Add(Btn("我的应用",()=>HighlightNavigation("我的应用")));
        var services=new StackPanel{Tag="企业服务"};
        var expand=Btn(EnterpriseNavigationText("企业服务"),()=>{});
        expand.Tag="企业服务";
        expand.Click+=(sender,args)=>{
            bool open=services.Visibility!=Visibility.Visible;
            services.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            expand.Content=EnterpriseNavigationText("企业服务");
            expand.Background=Brushes.Transparent;
        };
        left.Children.Add(expand);
        left.Children.Add(services);
        result.expand=expand;
        for(int i=0;i<RailLabels.Length;i++){
            string label=RailLabels[i];
            var link=Quiet(Btn(label,()=>HighlightNavigation(label)));
            if(i<RailPrices.Length){
                long price=i+1;
                    // Allow for the rail's nested button insets while keeping the unit column aligned.
                    var line=new DockPanel{Width=Math.Max(0,sidebar.Width-50)};
                    sidebar.SizeChanged+=(s,e)=>{if(e.WidthChanged)line.Width=Math.Max(0,sidebar.Width-50);};
                    var fee=EnterpriseLabel(RailPrices[i],12);
                    fee.Tag=price;
                    fee.Margin=new Thickness(0,2,0,0);fee.Foreground=Ink("#48627D");
                    Add(line,fee,Dock.Bottom);
                    var unit=EnterpriseLabel("",12);unit.Tag="service-unit";unit.Foreground=Ink("#526A84");
                    unit.Margin=new Thickness(0,2,0,2);
                    Add(line,unit,Dock.Right);
                    line.Children.Add(new TextBlock{Text=label,Tag=label,TextTrimming=TextTrimming.CharacterEllipsis});
                    link.Content=line;
                    link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    unit.Text=i>2?"每30天":"每件";
            }
            link.Tag=label;services.Children.Add(link);result.services.Add(link);
        }
        // Same normal and selected Grid slots as ManagementNavigation. No live
        // command callbacks or context menus in this UI-only build.
        var toggle=Quiet(Btn("企业管理",()=>{}));toggle.Tag="企业管理";
        navigationItems.Add(toggle);toggle.Margin=new Thickness(6,4,6,0);
        var toggleRow=new Grid();toggleRow.Children.Add(toggle);left.Children.Add(toggleRow);
        var list=new StackPanel();left.Children.Add(list);
        toggle.Click+=(s,e)=>list.Visibility=list.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        for(int i=0;i<RailSections.Length;i++){
            var line=new Grid();bool isCurrent=selected==i;
            var open=Quiet(Btn(RailSections[i],()=>{}),isCurrent);
            open.Tag="conversation:"+i;navigationItems.Add(open);
            open.Padding=new Thickness(isCurrent?22:24,5,32,5);
            var label=new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=145,Text=RailSections[i]};
            open.Content=label;line.Children.Add(open);list.Children.Add(line);
            AutomationProperties.SetName(open,label.Text);
            var more=new Button{Width=30,Height=28,Margin=new Thickness(0,0,8,0),Opacity=0,HorizontalAlignment=HorizontalAlignment.Right};
            line.Children.Add(more);result.management.Add(open);
        }
        result.footer=Btn("设置管理",()=>HighlightNavigation("设置管理"));
        footer.Children.Add(result.footer);
        foreach(var group in new[]{left,services,footer}){
            foreach(UIElement child in group.Children){
                var button=child as Button;
                if(button==null)continue;
                if(button.Tag==null)button.Tag=button.Content as string;
                navigationItems.Add(Quiet(button));
                if(group==left&&button!=expand)button.Margin=new Thickness(6,0,6,4);
                if(group==services){
                    button.Padding=new Thickness(24,6,10,6);
                    if(button.Content is DockPanel){
                        button.MinHeight=54.5;
                        button.Margin=new Thickness(6,0,6,0);
                    }
                }
            }
        }
        var projectsHeader=new DockPanel{Margin=new Thickness(12,4,6,0),Height=35.5};
        var newProject=Quiet(Btn("新建项目",()=>{}));
        newProject.Tag="新建项目";navigationItems.Add(newProject);
        Add(projectsHeader,newProject,Dock.Right);
        newProject.Opacity=0;
        projectsHeader.MouseEnter+=(s,e)=>newProject.Opacity=1;
        projectsHeader.MouseLeave+=(s,e)=>newProject.Opacity=newProject.IsKeyboardFocused?1:0;
        newProject.IsKeyboardFocusWithinChanged+=(s,e)=>newProject.Opacity=projectsHeader.IsMouseOver||newProject.IsKeyboardFocused?1:0;
        var projectLabel=EnterpriseLabel("项目",BodySize);
        projectLabel.Tag="项目";enterpriseNavigationLabels.Add(projectLabel);
        projectLabel.VerticalAlignment=VerticalAlignment.Center;
        projectsHeader.Children.Add(projectLabel);
        if(!guest)left.Children.Add(projectsHeader);
        for(int i=1;i<=rows;i++)left.Children.Add(Quiet(Btn("项目 "+i,()=>{})));
        var historyLabel=EnterpriseLabel("聊天历史",BodySize);
        historyLabel.Tag="聊天历史";enterpriseNavigationLabels.Add(historyLabel);
        historyLabel.Foreground=projectLabel.Foreground=Ink("#24425F");historyLabel.Margin=new Thickness(16,12,0,8);historyLabel.LineHeight=19.5;
        left.Children.Add(historyLabel);
        // A two-line maintenance rate can push the heading below the viewport.
        // Reclaim only existing gaps; keep every button and long-list scrolling intact.
        var topLinks=left.Children.OfType<Button>().Where(b=>b!=expand).Take(2).ToArray();
        Action fitHistory=()=>{
            if(guest||!historyLabel.IsLoaded||navigationScroll.ViewportHeight<=0)return;
            double baseline=historyLabel.TranslatePoint(new Point(),left).Y+historyLabel.ActualHeight+
                9+(12-historyLabel.Margin.Top)+(4-projectsHeader.Margin.Top)+
                topLinks.Sum(b=>4-b.Margin.Bottom);
            double shortage=Math.Ceiling(baseline+2-navigationScroll.ViewportHeight);
            double trim=shortage>0&&shortage<=25+4*topLinks.Length?shortage:0;
            historyLabel.Margin=new Thickness(16,12-Math.Min(12,trim),0,8);
            projectsHeader.Margin=new Thickness(12,4-Math.Min(4,Math.Max(0,trim-12)),6,0);
            left.Margin=new Thickness(2,9-Math.Min(9,Math.Max(0,trim-16)),2,0);
            foreach(var link in topLinks)
                link.Margin=new Thickness(6,0,6,4-Math.Max(0,trim-25)/topLinks.Length);
        };
        historyLabel.Loaded+=(s,e)=>fitHistory();
        if(previousOffset>0){
            RoutedEventHandler restoreRail=null;
            restoreRail=(s,e)=>{
                historyLabel.Loaded-=restoreRail;
                if(enterprise.SessionRevision!=railSession||enterpriseSidebar!=sidebar)return;
                navigationScroll.ScrollToVerticalOffset(previousOffset);
            };
            historyLabel.Loaded+=restoreRail;
        }
        navigationScroll.ScrollChanged+=(s,e)=>{
            if(e.ViewportHeightChange!=0||e.ExtentHeightChange!=0)fitHistory();
        };
        for(int i=1;i<=rows;i++){
            result.last=Quiet(Btn("对话 "+i,()=>{}));
            left.Children.Add(result.last);
        }
        result.history=historyLabel;result.scroll=navigationScroll;
        result.current=selected<0?first:result.management[selected];
        if(selected<0)HighlightNavigation("新建聊天");
        DrawIdle(this);DrawIdle(this);
        return result;
    }
    static string NavColor(Brush brush){return ((SolidColorBrush)brush).Color.ToString();}
    static double RailTop(FrameworkElement ui,FrameworkElement root){return ui.TranslatePoint(new Point(),root).Y;}
    static void RailState(Button item,bool selected,string key){
        var plate=item.Template.FindName("Plate",item) as Border;
        Need(plate!=null&&plate.CornerRadius.TopLeft==7&&plate.CornerRadius.BottomRight==7,key+" radius");
        Need(NavColor(plate.Background)==(selected?"#FFDCEAFB":"#00FFFFFF"),key+" fill");
        Need(NavColor(item.Foreground)==(selected?"#FF0754B6":"#FF24425F"),key+" foreground");
        Need(item.FontWeight==(selected?FontWeights.Bold:FontWeights.Normal),key+" weight");
        Need(plate.BorderThickness.Left==(selected?2:0)&&NavColor(plate.BorderBrush)=="#FF1A66CD",key+" inset");
        if(item.Content is TextBlock){
            var title=(TextBlock)item.Content;
            Need(title.FontWeight==item.FontWeight&&NavColor(title.Foreground)==NavColor(item.Foreground),key+" visible text");
            Need(AutomationProperties.GetName(item)==title.Text,key+" accessible name");
        }
    }
    // Constrain only this throwaway window, then read the actual WPF root and
    // HWND client rectangle. A requested canvas size is not a measurement.
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetClientRect")]
    static extern bool ReadRailRectangle(IntPtr hwnd,out RailPixels box);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct RailPixels {public int left,top,right,bottom;}
    int railExpectedWidth,railExpectedHeight;
    void SetRailSize(int width,int height){
        railExpectedWidth=width;railExpectedHeight=height;
        MinWidth=width;MinHeight=height;Width=width;Height=height;
        DrawIdle(this);
    }
    int[] RailRectangle(){
        var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        RailPixels box;
        Need(ReadRailRectangle(hwnd,out box),"no client bounds");
        var visual=(FrameworkElement)Content;
        var source=PresentationSource.FromVisual(this);
        var toDevice=source.CompositionTarget.TransformToDevice;
        var wanted=toDevice.Transform(new Vector(railExpectedWidth,railExpectedHeight));
        var actual=new[]{box.right-box.left,box.bottom-box.top};
        Console.WriteLine("RAIL_VIEWPORT "+railExpectedWidth+"x"+railExpectedHeight+
            " root="+visual.ActualWidth+"x"+visual.ActualHeight+" hwnd="+actual[0]+"x"+actual[1]);
        Need(Math.Abs(actual[0]-wanted.X)<1&&Math.Abs(actual[1]-wanted.Y)<1,"client dimensions");
        Need(Math.Abs(visual.ActualWidth-railExpectedWidth)<.6&&Math.Abs(visual.ActualHeight-railExpectedHeight)<.6,
            "root dimensions");
        return actual;
    }
    void RailFrame(RailContext rail,string name){
        DrawIdle(this);
        var scroll=rail.scroll;
        var footer=rail.footer;
        var viewportBottom=RailTop(scroll,enterpriseSidebar)+scroll.ViewportHeight;
        double historyEnd=RailTop(rail.history,enterpriseSidebar)+rail.history.ActualHeight;
        double footerY=RailTop(footer,enterpriseSidebar);
        Need(Live(footer,enterpriseSidebar)&&viewportBottom<=footerY+.5,name+" footer hit");
        Need(footerY+footer.ActualHeight<=enterpriseSidebar.ActualHeight,name+" footer bounds");
        Need(Math.Abs(enterpriseSidebar.ActualWidth-(Width>900?246:enterpriseLayout.ActualWidth*.27))<1,name+" width");
        if(name=="wide"||name=="returned"||name=="compact"){
            Need(historyEnd<=viewportBottom+.5,name+" history clipping "+historyEnd+" vs "+viewportBottom);
            Need(Live(rail.current,enterpriseSidebar),name+" current hit");
            Need(rail.management.All(b=>Live(b,enterpriseSidebar)),name+" management hit");
        }
        var data=new {name,clientPixels=RailRectangle(),outerWidth=ActualWidth,outerHeight=ActualHeight,railWidth=enterpriseSidebar.ActualWidth,
            railHeight=enterpriseSidebar.ActualHeight,offset=scroll.VerticalOffset,
            scrollEnd=scroll.ScrollableHeight,viewportBottom,footerY,historyEnd,topGap=enterpriseNavigationRoot.Margin.Top,
            selected=navigationItems.Where(b=>b.BorderThickness.Left==2).Select(b=>b.Tag.ToString()).ToArray()};
        Console.WriteLine("RAIL_STATE "+new JavaScriptSerializer().Serialize(data));
        railFrames.Add(data);WriteFrame(enterpriseSidebar,"rail-"+name);
    }
    void CheckRailViews(){
        var root=new DockPanel{Background=Brushes.White};
        FontFamily=NativeTypeface;FontSize=BodySize;
        SetRailSize(1140,806);enterpriseTop.Visibility=Visibility.Visible;
        enterpriseLayout.Margin=new Thickness(1,0,1,1);
        Add(root,enterpriseTop,Dock.Top);
        var headerRule=new Border{Height=1,Background=Ink("#DBE6F3")};
        headerRule.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=enterpriseTop});
        Add(root,headerRule,Dock.Top);
        enterpriseLayout.SizeChanged+=(sender,args)=>{if(args.WidthChanged)FitEnterpriseWorkspace();};
        root.Children.Add(enterpriseLayout);Content=root;
        DrawIdle(this);
        var rail=MountRail(-1,0,0);RailState(rail.current,true,"first");
        RailFrame(rail,"wide");
        for(int idx=0;idx<4;idx++){
            rail=MountRail(idx,0,0);
            for(int n=0;n<4;n++)RailState(rail.management[n],n==idx,"management "+idx+"/"+n);
            Need(Live(rail.current,enterpriseSidebar),"selected row visible");
            Need(navigationItems.Count(b=>b.BorderThickness.Left==2)==1,"single current item");
            var label=(TextBlock)rail.current.Content;
            double x=label.TranslatePoint(new Point(),enterpriseSidebar).X;
            RailFrame(rail,"section-"+idx);
            rail.footer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));DrawIdle(this);
            RailState(rail.footer,true,"settings");RailState(rail.current,false,"management returned");
            Need(Math.Abs(label.TranslatePoint(new Point(),enterpriseSidebar).X-x)<.1,"row moved when selection cleared");
        }
        RailFrame(rail,"settings");
        foreach(var item in rail.services){
            Need(Live(item,enterpriseSidebar),"service hit");
            item.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));DrawIdle(this);
            RailState(item,true,"service");RailState(rail.footer,false,"clear settings");
            Need(rail.expand.FontWeight==FontWeights.Bold&&NavColor(rail.expand.Foreground)=="#FF0754B6","parent style");
            var details=item.Content as DockPanel;
            if(details!=null){
                var cells=details.Children.OfType<TextBlock>().ToArray();
                Need(cells.Single(v=>v.Tag is long).FontWeight==FontWeights.Bold,"fee emphasis");
                Need(cells.Where(v=>!(v.Tag is long)).All(v=>v.FontWeight==FontWeights.Normal),"service label");
            }
            if(item==rail.services[0])RailFrame(rail,"service");
        }
        rail=MountRail(-1,0,0);SetRailSize(1140,767);DrawIdle(this);RailFrame(rail,"compact");
        SetRailSize(806,525);DrawIdle(this);
        rail=MountRail(-1,0,0);
        RailFrame(rail,"short");
        rail.scroll.ScrollToEnd();DrawIdle(this);
        RailFrame(rail,"short-end");
        var lastService=rail.services.Last();
        Need(Live(lastService,enterpriseSidebar)&&RailTop(lastService,enterpriseSidebar)>=0&&
            RailTop(lastService,enterpriseSidebar)+lastService.ActualHeight<=RailTop(rail.footer,enterpriseSidebar),
            "last service full bounds");
        Need(RailTop(rail.history,enterpriseSidebar)+rail.history.ActualHeight<=RailTop(rail.footer,enterpriseSidebar),"history overlap");
        rail=MountRail(-1,20,0);
        rail.scroll.ScrollToEnd();DrawIdle(this);
        Need(Live(rail.last,enterpriseSidebar),"last conversation");
        RailFrame(rail,"long-end");double offset=rail.scroll.VerticalOffset;
        Need(offset>0,"list too short");
        rail=MountRail(-1,20,offset);DrawIdle(this);
        Need(Math.Abs(rail.scroll.VerticalOffset-offset)<1&&Live(rail.last,enterpriseSidebar),"restore last row");
        RailFrame(rail,"long-reopen");
        SetRailSize(1140,806);DrawIdle(this);
        rail=MountRail(-1,0,0);RailFrame(rail,"returned");
        Need(enterpriseNavigationRoot.Margin.Top==9,"expanded margins");
        File.WriteAllText(Path.Combine(output,"rail-states.json"),new JavaScriptSerializer().Serialize(railFrames));
    }
}
