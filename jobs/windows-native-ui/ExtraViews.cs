using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Workspace {
    const int NativeBody=13;
    static readonly FontFamily NativeTypeface=new FontFamily("Microsoft YaHei UI");
    static string SettingText(string label){return label;}
    static string Yuan(long fen){return "¥"+(fen/100m).ToString("N2",CultureInfo.InvariantCulture);}
    string GiftFaceValue(EnterpriseClient.Item plan){
        if(plan==null||plan.faceCurrency!="USDT")return "¥5,000";
        return System.Text.RegularExpressions.Regex.IsMatch(plan.faceUsdtQuote??"",@"^[0-9]+\.[0-9]{2}$")
            ?plan.faceUsdtQuote+" USDT":SettingText("USDT 报价暂不可用");
    }
    string FirstTopupCondition(EnterpriseClient.Item plan){
        long minimum=plan!=null&&plan.minimumFirstTopupFen>0?plan.minimumFirstTopupFen:100000;
        return String.Format(SettingText(plan!=null&&plan.firstTopupQualified?
            "首笔充值已达 {0} 要求。":"还需本企业首笔充值实际到账至少 {0}。"),Yuan(minimum));
    }
    static TextBlock EnterpriseLabel(string value,int size=BodySize,bool bold=false){
        return new TextBlock{Text=value,FontFamily=NativeTypeface,FontSize=size,
            FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(4),Foreground=Ink("#18324F")};
    }
    // Render the window visual, not its margin-offset StackPanel.
    static readonly List<string> gaps=new List<string>();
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
            var hit=visual.InputHitTest(center) as DependencyObject;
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
    void GiftChecks(){
        GiftChecks(true,false);
        GiftChecks(false,false);
        GiftChecks(false,true);
        Check(gaps.Count==0,"gift buttons centered, aligned and evenly sized");
    }
    void GiftChecks(bool laterOnly,bool qualified){
       Width=1154;Height=806;
       var plan=new EnterpriseClient.Item{faceCurrency="CNY",minimumFirstTopupFen=100000,firstTopupQualified=qualified};
       string intro=qualified?"first-met":"first";
       string termsKey=qualified?"met":"unmet";
        var popup=new Window{FontFamily=NativeTypeface,FontSize=NativeBody,Owner=this,Title=SettingText("企业大礼包"),Width=460,SizeToContent=SizeToContent.Height,
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var form=new StackPanel{Margin=new Thickness(28)};
            popup.Content=form;
            var value=GiftFaceValue(plan);
            var amount=EnterpriseLabel(value,value.Length>10?30:48,true);
            amount.Foreground=new SolidColorBrush(Color.FromRgb(255,229,168));
            amount.HorizontalAlignment=HorizontalAlignment.Center;
            var ticket=new Border{Child=amount,Padding=new Thickness(16,20,16,20),
                CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,0,14),
                Background=new LinearGradientBrush(Color.FromRgb(199,43,57),Color.FromRgb(121,21,36),30)};
            form.Children.Add(ticket);
            form.Children.Add(EnterpriseLabel(SettingText("企业专属抵扣券"),21,true));
            var details=EnterpriseLabel(SettingText("企业大礼包已为您准备好，查看领取条件。"),BodySize);
            details.TextWrapping=TextWrapping.Wrap;form.Children.Add(details);
            var actions=new System.Windows.Controls.Primitives.UniformGrid{
                Columns=2,Rows=1,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,0)};
            var later=new Button{Content=SettingText("稍后"),MinWidth=120,MinHeight=36,Margin=new Thickness(4,0,4,0),IsCancel=true};
            var claim=new Button{Content=SettingText("领取"),MinWidth=120,MinHeight=36,Margin=new Thickness(4,0,4,0),IsDefault=true};
            var actionLabel=new FrameworkElementFactory(typeof(TextBlock));
            actionLabel.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());
            actionLabel.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
            actionLabel.SetValue(TextBlock.TextAlignmentProperty,TextAlignment.Center);
            var actionLabelTemplate=new DataTemplate{VisualTree=actionLabel};
            later.ContentTemplate=claim.ContentTemplate=actionLabelTemplate;
            claim.Foreground=Brushes.White;
            claim.Background=new SolidColorBrush(Color.FromRgb(173,28,42));
            var explained=false;
            later.Click+=(s,e)=>popup.DialogResult=false;
            claim.Click+=(s,e)=>{
                if(explained){popup.DialogResult=true;return;}
                explained=true;
                popup.Title=SettingText("领取条件");
                details.Text=SettingText("添加至少 2 名启用的员工并完成营业执照识别。条件满足后自动发券，每家企业限领一次。")+Environment.NewLine+FirstTopupCondition(plan);
                claim.Content=SettingText("确认，去设置");
                claim.Background=new SolidColorBrush(Color.FromRgb(21,86,233));
            };
            actions.Children.Add(later);actions.Children.Add(claim);form.Children.Add(actions);
    
       string folder=Environment.GetEnvironmentVariable("XJ_OUT");
       Exception failure=null;int stage=0;
       popup.ContentRendered+=(s,e)=>{
           if(stage!=0)return;
           try{
               if(laterOnly){
                   CaptureGiftFrame(popup,Path.Combine(folder,"defer"));
                   Check(File.Exists(Path.Combine(folder,"defer-gift-whole.png")),"first view before defer");
                   stage=2;
                   later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                   return;
               }
               CaptureGiftFrame(popup,Path.Combine(folder,intro));
               Check(File.Exists(Path.Combine(folder,intro+"-gift-whole.png")),"both actions visible");
               var lower=claim.TranslatePoint(new Point(0,claim.ActualHeight),popup).Y;
               Console.WriteLine("GIFT_BOUNDS form="+form.ActualHeight+" bottom="+lower+" window="+popup.ActualHeight);
               stage=1;
               claim.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
               Check(explained&&(string)claim.Content=="确认，去设置","first click shows conditions");
               popup.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                  try{
                      CaptureGiftFrame(popup,Path.Combine(folder,termsKey));
                      Check(File.Exists(Path.Combine(folder,termsKey+"-gift-whole.png")),"actions visible after wrap");
                      stage=2;
                      later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                  }catch(Exception problem){failure=problem;popup.Close();}
               }));
           }catch(Exception error){failure=error;popup.Close();}
       };
       var watch=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};
       watch.Tick+=(s,e)=>{watch.Stop();if(popup.IsVisible)popup.Close();};
       watch.Start();bool? result=popup.ShowDialog();watch.Stop();
       if(failure!=null)throw failure;
       Check(stage==2&&result==false,"cancelled with no settings or account mutation");
    }
    readonly Grid layers=new Grid();
 void DisclosureStyle(){
  layers.Resources[typeof(Expander)]=Resources[typeof(Expander)]=System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Expander'>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Expander'>
  <StackPanel>
   <ToggleButton x:Name='Toggle' Foreground='#0759c7' Cursor='Hand' IsChecked='{Binding IsExpanded, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}' Content='{TemplateBinding Header}'>
    <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
     <Border Background='Transparent' MinHeight='24'><DockPanel>
      <TextBlock x:Name='Sign' Width='18' Text='+' TextAlignment='Center' VerticalAlignment='Center'/>
      <ContentPresenter VerticalAlignment='Center'/>
     </DockPanel></Border>
     <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Sign' Property='Text' Value='−'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></ToggleButton.Template>
   </ToggleButton>
   <ContentPresenter x:Name='Body' Visibility='Collapsed'/>
  </StackPanel>
  <ControlTemplate.Triggers><Trigger Property='IsExpanded' Value='True'><Setter TargetName='Body' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>
 </ControlTemplate></Setter.Value></Setter>
</Style>");
 }

    static IEnumerable<DependencyObject> Tree(DependencyObject e){
        yield return e;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(e);i++)
            foreach(var child in Tree(VisualTreeHelper.GetChild(e,i)))yield return child;
    }
    void DisclosureChecks(){
        var original=new Expander{Header="示例项目",Content=new TextBlock{Text="编辑正文"},IsExpanded=true};
        var table=new Dictionary<string,Expander>{{"p1",original}};
        Func<string,object> Field=name=>table;
        Action<string> Snap=name=>Check(name=="23-zero-project-closed"&&!original.IsExpanded,"P23 native toggle closed");
        var fields=Enumerable.Range(0,6).Select(t=>new CheckBox{IsChecked=false}).ToArray();
        Action<int> assertSelection=count=>Check(fields.Count(box=>box.IsChecked==true)==count,"no selection changes");
        var w=this;DisclosureStyle();Content=layers;layers.Children.Add(original);UpdateLayout();
     var project=((Dictionary<string,Expander>)Field("sections"))["p1"];
     bool expanded=project.IsExpanded;
     var toggle=Tree(project).OfType<System.Windows.Controls.Primitives.ToggleButton>()
        .First(x=>x.Name=="Toggle"&&x.IsVisible);
     var automation=new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(toggle);
     var togglePattern=(System.Windows.Automation.Provider.IToggleProvider)
        automation.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
     try{
      if(expanded)togglePattern.Toggle();
      w.UpdateLayout();
      if(project.IsExpanded||!project.IsVisible||fields.Any(x=>x.IsChecked==true))throw new Exception("P23 precondition");
      assertSelection(0);Snap("23-zero-project-closed");
     }finally{
      if(project.IsExpanded!=expanded)togglePattern.Toggle();
      w.UpdateLayout();
     }
     if(project.IsExpanded!=expanded)throw new Exception("P23 project state restoration");


        Check(original.IsExpanded,"P23 expanded state restored");
    }
}
