// Native presentation checks only. All identities and UI state are local to the hosted runner.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Automation;

partial class Workspace {
    const int BodySize=13;
    sealed class Participant {
        public string id, name, selfId="A", chat="isolated";
        public bool consent=true,aiConsent=true;
    }
    readonly Participant a=new Participant{id="A",name="测试甲"}, b=new Participant{id="B",name="测试乙"}, c=new Participant{id="C",name="测试丙"};
    sealed class Fixture {public int SessionRevision=1;}
    Fixture enterprise=new Fixture();
    string activeChat="isolated",speechUnavailableLocale,meetingAiPhase=null;
    bool hearing, muted,meetingAiAvailable=true,localTranscriptionAllowed=true,localMeetingAiAllowed=true;
    bool nativeAskBusy,consentRequestPending;
    object transcriptPreview=null;
    Participant meeting;
    Participant[] meetingMembers;
    Dictionary<string,string> nativePeerStates=new Dictionary<string,string>();
    HashSet<string> remoteMeetingAiSpeakers=new HashSet<string>();
    DateTime meetingAiConsentUntil;
    long listeningRevision=1;
    DispatcherTimer askExpiry;
    Button nativeAsk;
    TextBlock nativePeople=new TextBlock{TextWrapping=TextWrapping.Wrap}, nativeAiStatus=new TextBlock{TextWrapping=TextWrapping.Wrap};
    TaskCompletionSource<bool> pending;
    int attempts;
    int checks;
    static Brush Ink(string code){return (Brush)new BrushConverter().ConvertFromString(code);}
    static Button Btn(string title,Action handler){
        var b=new Button{Content=title,Background=Brushes.White,Foreground=Ink("#18324F"),BorderBrush=Ink("#B9CCE3")};
        b.Click+=(s,e)=>handler();return b;
    }
    static string MeetingText(string s){return s;}
    void ShowLocalizedNotice(Func<string> label){throw new Exception(label());}
    bool CanAskMeetingAi(Participant room,long revision,int sessionRevision){
        return room==meeting&&activeChat==room.chat&&hearing&&!muted&&localMeetingAiAllowed&&
            meetingAiAvailable&&DateTime.UtcNow<meetingAiConsentUntil&&revision==listeningRevision&&sessionRevision==1;
    }
    Task AskFromNativeMeeting(Participant room){
        attempts++;
        pending=new TaskCompletionSource<bool>();return pending.Task;
    }
    void Check(bool ok,string name){
        if(!ok)throw new Exception("Check failed: "+name);
        ++checks;Console.WriteLine("PASS "+name);
    }
    static void Wait(int milliseconds){
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};
        timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};
        timer.Start();Dispatcher.PushFrame(frame);
    }
    void Shot(string name){
        UpdateLayout();var content=(FrameworkElement)Content;
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),(int)Math.Ceiling(content.ActualHeight),96,96,PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create(Path.Combine(Environment.GetEnvironmentVariable("XJ_OUT"),name+".png")))encoder.Save(file);
    }
    void Expect(string state,bool allowed,string text){
        RenderMeetingPeople();RenderMeetingAiStatus();UpdateLayout();
        Check(nativeAsk.IsEnabled==allowed&&nativeAiStatus.Text.Contains(text)&&
            AutomationProperties.GetName(nativeAiStatus)==nativeAiStatus.Text,state);
        if(!allowed){
            int old=attempts;nativeAsk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(attempts==old,state+" no action");
        }
        Shot(state);
    }
    void MeetingChecks(){
        Width=550;Height=430;
        meeting=a;CreateQuestionButton(a);
        var layout=new DockPanel{Margin=new Thickness(18)};
        var top=new StackPanel();
        top.Children.Add(nativePeople);top.Children.Add(nativeAiStatus);
        DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        DockPanel.SetDock(nativeAsk,Dock.Bottom);layout.Children.Add(nativeAsk);
        layout.Children.Add(new TextBox{IsReadOnly=true});
        Content=layout;Show();Wait(160);
        Check(!nativeAsk.IsEnabled,"unjoined");
        meetingMembers=new[]{a};
        Expect("waiting",false,"等待其他成员接听");
        meetingMembers=new[]{a,b,c};
        b.aiConsent=false;hearing=true;meetingAiConsentUntil=DateTime.UtcNow.AddMinutes(1);
        Expect("missing-consent",false,"测试乙");
        b.aiConsent=true;hearing=false;
        Expect("starting",false,"等待本机转写就绪");
        speechUnavailableLocale=Language.IetfLanguageTag;
        Expect("unavailable",false,"语音识别不可用");
        speechUnavailableLocale=null;hearing=true;
        nativePeerStates[b.id]="connected";nativePeerStates[c.id]="connecting";
        RenderMeetingPeople();
        Check(nativePeople.Text.Contains("测试乙 · 通话中")&&nativePeople.Text.Contains("测试丙 · 连接中"),"peer states");
        nativePeerStates[c.id]="connected";
        Expect("ready",true,"选中本轮文字");
        nativeAsk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(nativeAskBusy&&attempts==1&&!nativeAsk.IsEnabled,"one question pending");
        RenderMeetingAiStatus();
        nativeAsk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(attempts==1&&!nativeAsk.IsEnabled,"poll cannot reenable busy action");
        localMeetingAiAllowed=false;
        pending.SetResult(true);Wait(30);
        Check(!nativeAskBusy&&!nativeAsk.IsEnabled,"withdraw during question");
        Expect("withdrawn",false,"等待 AI 同意");
        localMeetingAiAllowed=true;consentRequestPending=true;
        Expect("rechecking",false,"核对同意状态");
        consentRequestPending=false;muted=true;
        Expect("muted",false,"静音");
        muted=false;remoteMeetingAiSpeakers.Add(b.id);
        Expect("speaking",false,"正在播报");
        remoteMeetingAiSpeakers.Clear();
        foreach(var phase in new[]{"disconnected","failed","closed"}){
            nativePeerStates[b.id]=phase;
            Expect(phase,false,"连接中断");
            Check(nativePeople.Text.Contains(phase=="failed"?"连接失败":"已断开"),"peer "+phase);
        }
        nativePeerStates[b.id]="connected";
        activeChat="different";Expect("other-chat",false,"回到发起通话");
        activeChat=meeting.chat;
        meetingAiConsentUntil=DateTime.UtcNow.AddMilliseconds(300);
        RenderMeetingAiStatus();Check(nativeAsk.IsEnabled,"fresh consent");
        Wait(600);Check(!nativeAsk.IsEnabled&&nativeAiStatus.Text.Contains("核对"),"expiry without new poll");
        meetingAiAvailable=false;
        Expect("draft-only",true,"带入聊天草稿");hearing=false;
        Expect("draft-without-transcript",false,"带入聊天草稿");
        meeting=null;RenderMeetingAiStatus();Check(!askExpiry.IsEnabled,"timer stopped");
    }
    void ButtonChecks(){
        foreach(int width in new[]{550,320,176}){
            var panel=new StackPanel{Width=width,HorizontalAlignment=HorizontalAlignment.Left};
            var row=new WrapPanel();var legend=new TextBlock();var note=new TextBlock();
            var radios=new[]{new RadioButton(),new RadioButton(),new RadioButton()};
            var back=Btn("取消",()=>{});var retry=Btn("重新核价",()=>{});
            var next=Btn("开通并付款",()=>{});next.Background=Ink("#125BC5");next.MinWidth=86;
            row.Children.Add(back);row.Children.Add(retry);row.Children.Add(next);
            StyleInlineServiceActions(row,back,retry,next,legend,note,radios);
            panel.Children.Add(row);Content=panel;Width=width+60;
            foreach(bool showRetry in new[]{false,true}){
                retry.Visibility=showRetry?Visibility.Visible:Visibility.Collapsed;
                UpdateLayout();
                Check(legend.FontSize==13&&note.FontSize==13&&radios.All(r=>r.FontSize==13),"inline labels");
                var buttons=row.Children.OfType<Button>().Where(t=>t.IsVisible).ToArray();
                Check(buttons.Length==(showRetry?3:2)&&buttons.All(t=>t.ActualHeight==32&&t.FontSize==13&&t.FontWeight==FontWeights.Normal),"inline 32 DIP controls");
                Point prior=new Point();double w=0;
                foreach(var btn in buttons){
                    var pos=btn.TranslatePoint(new Point(),row);
                    Check(pos.X>=0&&pos.X+btn.ActualWidth<=row.ActualWidth+.1,"contained");
                    Check(w==0?pos.X==0:pos.Y>prior.Y?pos.X==0&&pos.Y>=prior.Y+40:Math.Abs(pos.X-prior.X-w-8)<.1,"origin and gap");
                    prior=pos;w=btn.ActualWidth;
                }
                Shot("buttons-"+width+"-"+showRetry);
            }
        }
    }
 const string SoftButtonMarkup=@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
<Grid><Border x:Name='Face' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}' CornerRadius='6'>
<ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' RecognizesAccessKey='True'/></Border>
<Border x:Name='Hover' IsHitTestVisible='False' CornerRadius='6'/></Grid>
<ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Hover' Property='Background' Value='#110759C7'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='Hover' Property='Background' Value='#24064391'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Hover' Property='BorderBrush' Value='#005ACC'/><Setter TargetName='Hover' Property='BorderThickness' Value='2'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter TargetName='Face' Property='Opacity' Value='0.6'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate>";
 static readonly ControlTemplate SoftButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(SoftButtonMarkup);
 // Keep a separate rounded face underneath each inactive footer link. The rail
 // itself stays transparent, including the small gaps around all four corners.
 static readonly ControlTemplate FooterLinkFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
  SoftButtonMarkup.Replace("Background='{TemplateBinding Background}'","Background='White'").Replace("CornerRadius='6'","CornerRadius='5'"));
 static void PaintNavigationLink(Button button,bool current,bool topShortcut,bool footer,bool login){
  bool side=button.Content is StackPanel;
  button.Foreground=Ink(current||!side?"#0759c7":"#263C56");
  button.FontWeight=FontWeights.Normal;
  button.Background=current&&!topShortcut?Ink("#dceafb"):System.Windows.Media.Brushes.Transparent;
  if(side&&button.Height==28)button.Foreground=Ink("#0759c7");
  button.BorderBrush=Ink("#1765e6");
  bool stripe=current&&side&&!footer;
  button.BorderThickness=new Thickness(stripe?2:0,0,0,0);
  if(side)button.Padding=new Thickness(stripe?7:9,0,0,0);
  if(!footer)return;
  button.Template=login||current?SoftButton:FooterLinkFace;
  var label=((StackPanel)button.Content).Children.OfType<TextBlock>().FirstOrDefault();
  if(label!=null)label.FontWeight=current&&!login?FontWeights.Bold:FontWeights.Normal;
 }
    static string MatchingCycleDisplay(long unit,long catalogUnit,string equivalent){
        return unit>0&&unit==catalogUnit?equivalent??"":"";
    }

    void NavigationChecks(){
        foreach(int dpi in new[]{96,120,144}){
            var rail=new StackPanel{Width=192, Background=Ink("#f1f6fc")};
            foreach(string name in new[]{"个性化服务","共建共享","设置"}){
                var title=new TextBlock{Text=name};
                var content=new StackPanel();content.Children.Add(title);
                var button=new Button{Content=content,Height=32,Width=192};
                rail.Children.Add(button);
                PaintNavigationLink(button,false,false,true,false);
            }
            rail.Measure(new Size(192,96));rail.Arrange(new Rect(0,0,192,96));rail.UpdateLayout();
            int width=192*dpi/96,height=96*dpi/96;
            var shot=new RenderTargetBitmap(width,height,dpi,dpi,PixelFormats.Pbgra32);
            shot.Render(rail);
            byte[] pixels=new byte[4*width*height];shot.CopyPixels(pixels,4*width,0);
            for(int i=0;i<3;i++){
                int corner=i*height/3*width*4;
                int center=corner+((height/6)*width+width-14)*4;
                Check(pixels[corner+2]<250 && pixels[center+2]==255 && pixels[center+1]==255,"individual white rounded faces "+dpi);
                var b=(Button)rail.Children[i];
                var title=(TextBlock)((StackPanel)b.Content).Children[0];
                PaintNavigationLink(b,true,false,true,false);
                Check(b.Template==SoftButton&&title.FontWeight==FontWeights.Bold&&b.BorderThickness.Left==0,"active footer");
                PaintNavigationLink(b,false,false,true,false);
                Check(b.Template==FooterLinkFace&&title.FontWeight==FontWeights.Normal,"returned footer");
                PaintNavigationLink(b,false,false,true,true);
                Check(b.Template==SoftButton && b.Background==Brushes.Transparent,"account untouched");
            }
        }
        var top=new Button{Content="我的权益"};
        PaintNavigationLink(top,true,true,false,false);
        Check(top.Background==Brushes.Transparent&&top.BorderThickness.Left==0,"unfilled header");
        var side=new Button{Content=new StackPanel()};
        PaintNavigationLink(side,true,false,false,false);
        Check(side.BorderThickness.Left==2&&side.Padding.Left==7,"selected rail remains");
        PaintNavigationLink(side,false,false,false,false);
        Check(side.Background==Brushes.Transparent&&side.Padding.Left==9,"ordinary link returned");
        Check(MatchingCycleDisplay(12,12,"U")=="U"&&MatchingCycleDisplay(12,11,"U")==""&&MatchingCycleDisplay(0,0,"U")==""&&MatchingCycleDisplay(12,12,null)=="","only show matching supplied equivalents");
        Console.WriteLine("PASS general footer 96/120/144, top shortcut, rail, matching display");
    }
 static void StyleCurrentNewChat(Button link,ComboBox selector){
  var style=new Style(typeof(Button));
  style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));
  style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
  var selected=new DataTrigger{
   Binding=new System.Windows.Data.Binding("IsDropDownOpen"){Source=selector},
   Value=false
  };
  selected.Setters.Add(new Setter(Control.BackgroundProperty,Ink("#dceafb")));
  selected.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(2,0,0,0)));
  selected.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.Bold));
  style.Triggers.Add(selected);
  link.ClearValue(Control.BackgroundProperty);
  link.ClearValue(Control.BorderThicknessProperty);
  link.BorderBrush=Ink("#1765e6");
  link.Style=style;
 }

    void LayerChecks(){
        var language=new ComboBox{Width=126,Height=34};
        language.Items.Add("简体中文");language.Items.Add("English");language.SelectedIndex=0;
        var link=new Button{Content="新建聊天",Height=28,Width=185,Template=SoftButton,Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
        var links=new StackPanel{Background=Ink("#f1f6fc"),Width=192};links.Children.Add(link);links.Children.Add(language);
        StyleCurrentNewChat(link,language);
        Content=links;Width=380;Height=260;Wait(100);
        for(int i=0;i<5;i++){
            bool open=i%2!=0;
            language.IsDropDownOpen=open;Wait(100);
            Check(language.IsDropDownOpen==open&&language.SelectedIndex==0,"language selector "+i);
            Check(link.BorderThickness.Left==(open?0:2)&&link.FontWeight==(open?FontWeights.Normal:FontWeights.Bold),"empty chat stripe "+i);
            Check(((SolidColorBrush)link.Background).Color.A==(open?0:255)&&link.ActualHeight==28&&link.ActualWidth==185,"chat geometry "+i);
            Shot("language-state-"+i);
        }
        foreach(int w in new[]{1058,650}){
            var panel=new StackPanel();
            var scroll=new ScrollViewer{Content=panel,Width=w,Height=745,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
  scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
  scroll.Padding=new Thickness(24,18,7,0);
            panel.Children.Add(new Border{Height=46});
 var items=new WrapPanel{Margin=new Thickness(-2.5,0,.5,20)};panel.Children.Add(items);
 items.SizeChanged+=(o,e)=>{
  bool paired=items.ActualWidth>=767;
  double width=items.ActualWidth/(paired?2:1);
  if(width>0&&width!=items.ItemWidth)items.ItemWidth=width;
 };

            for(int j=0;j<14;j++){
                var card=new Border{Background=Brushes.White,BorderBrush=Ink("#dceafb"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Height=j<2?322:j<4?250:213,Margin=new Thickness(6)};
                card.Child=new TextBlock{Text="Item "+(j+1),Margin=new Thickness(24,47,20,0),FontSize=16,FontWeight=FontWeights.Bold};
                items.Children.Add(card);
            }
            Width=w+40;Height=836;Content=scroll;Wait(120);UpdateLayout();
            Check(scroll.ViewportHeight==727&&scroll.VerticalOffset==0&&scroll.ScrollableHeight>0,"viewport excludes only top padding "+w);
            Check(Math.Abs(items.ItemWidth-items.ActualWidth/(w>700?2:1))<.1,"original column count "+w);
            var title=(TextBlock)((Border)items.Children[4]).Child;
            var start=title.TranslatePoint(new Point(),scroll);
            if(w>700)Check(start.Y+title.DesiredSize.Height-title.Margin.Top<=745,"third title visible");
            Shot("catalogue-top-"+w);
            scroll.ScrollToEnd();Wait(110);
            var last=(Border)items.Children[13];
            double bottom=last.TranslatePoint(new Point(0,last.ActualHeight),scroll).Y;
            Check(scroll.VerticalOffset>0&&Math.Abs(bottom-(scroll.ActualHeight-26))<=1,"end keeps trailing gap "+w);
            Shot("catalogue-end-"+w);
            scroll.ScrollToTop();Wait(110);
            Check(scroll.VerticalOffset==0&&title.TranslatePoint(new Point(),scroll)==start,"scroll restored "+w);
            Shot("catalogue-return-"+w);
        }
        Console.WriteLine("PASS general open, close and reopen language selection and return to catalogue");
    }
    enum WalletEntry { Purchase, DirectPage }
    static bool UseCheckoutPage(WalletEntry entry,bool brand,bool ownsPage,string service,bool planPurchase){
        return entry==WalletEntry.DirectPage&&!brand&&ownsPage&&
            (service=="patent"||service=="copyright"||service=="trademark"||service=="geo"||planPurchase||service=="seat_add");
    }
    Window CreateWalletWindow(DockPanel ownerPanel,StackPanel sheet,string title){
        return new Window{Owner=this,FontFamily=NativeTypeface,FontSize=BodySize,Language=Language,
            FlowDirection=Language.IetfLanguageTag=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=500,
            MaxHeight=Math.Min(640,Math.Min(SystemParameters.WorkArea.Height,ownerPanel.ActualHeight*.88)),SizeToContent=SizeToContent.Height,
            AllowsTransparency=true,Background=Brushes.Transparent,Title=title,
            Content=new Border{BorderBrush=Ink("#CCDBED"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16),
                Background=Brushes.White,Child=new ScrollViewer{Content=sheet,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}};
    }
    static void ShowWalletOverPage(DockPanel ownerPanel,Window dialog){
        var shade=new Border{Background=Ink("#66162E4E")};
        shade.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=ownerPanel});
        shade.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=ownerPanel});
        var overlay=new Canvas{Height=0,ClipToBounds=false,Children={shade}};
        DockPanel.SetDock(overlay,Dock.Top);
        Panel.SetZIndex(overlay,1000);ownerPanel.Children.Insert(0,overlay);
        try{dialog.ShowDialog();}
        finally{ownerPanel.Children.Remove(overlay);}
    }

    void ModalChecks(){
        // Presentation-only host. No product order, service request, customer or payment.
        foreach(int width in new[]{1140,806}){
            int height=width==1140?806:525;
            Width=width+46;Height=height+48;
            var owner=new DockPanel{Width=width,Height=height,Background=Brushes.White};
            var original=new StackPanel();
            original.Children.Add(new Border{Height=1460});
            var page=new ScrollViewer{Content=original};
            owner.Children.Add(page);Content=owner;Wait(100);
            page.ScrollToVerticalOffset(91);Wait(50);
            foreach(var service in new[]{"patent","copyright","trademark","geo","maintenance","seat_add"}){
                bool plan=service=="maintenance";
                Check(!UseCheckoutPage(WalletEntry.Purchase,false,true,service,plan),"purchase opens overlay "+service);
                Check(UseCheckoutPage(WalletEntry.DirectPage,false,true,service,plan),"addressable page "+service);
                Check(!UseCheckoutPage(WalletEntry.DirectPage,true,true,service,plan)&&!UseCheckoutPage(WalletEntry.DirectPage,false,false,service,plan),"no overlay bypass");
                foreach(var back in new[]{"×","取消"}){
                    var sheet=new StackPanel{Margin=new Thickness(24)};
                    var dialog=CreateWalletWindow(owner,sheet,"钱包收银台");
                    var close=Btn("×",()=>dialog.Close());
                    var cancel=Btn("取消",()=>dialog.Close());
                    var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
                    var spacer=new Border{Height=plan?433:service=="seat_add"?456:370};
                    close.HorizontalAlignment=HorizontalAlignment.Right;
                    sheet.Children.Add(close);sheet.Children.Add(spacer);sheet.Children.Add(actions);
                    actions.Children.Add(cancel);actions.Children.Add(Btn("确认付款",()=>{throw new Exception("unexpected action");}));
                    var scroll=(ScrollViewer)((Border)dialog.Content).Child;
                    Exception error=null;bool opened=false;
                    dialog.ContentRendered+=(sender,eventArgs)=>{
                       try{
                         opened=true;
                         Check(dialog.Owner==this&&Math.Abs(dialog.ActualWidth-500)<1&&dialog.ActualHeight<=owner.ActualHeight*.88+1,"size and owner");
                         var screen=owner.Children[0] as Canvas;
                         var shade=(Border)screen.Children[0];
                         Check(Panel.GetZIndex(screen)>0&&shade.ActualWidth==owner.ActualWidth&&shade.ActualHeight==owner.ActualHeight,"shade covers host");
                         Check(ReferenceEquals(page.Content,original)&&page.VerticalOffset==91,"original unchanged");
                         var target=back=="×"?close:cancel;
                         if(target==cancel){scroll.ScrollToEnd();dialog.UpdateLayout();}
                         var hitAt=target.TranslatePoint(new Point(target.ActualWidth/2,target.ActualHeight/2),scroll);
                         Check(hitAt.Y>0&&hitAt.Y<scroll.ActualHeight&&hitAt.X>0&&hitAt.X<scroll.ActualWidth,"reachable close action");
                         target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                       }catch(Exception ex){error=ex;dialog.Close();}
                    };
                    var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
                    timeout.Tick+=(sender,eventArgs)=>{timeout.Stop();if(dialog.IsVisible)dialog.Close();};
                    timeout.Start();ShowWalletOverPage(owner,dialog);timeout.Stop();
                    if(error!=null)throw error;
                    Check(opened&&owner.Children.Count==1&&page.VerticalOffset==91&&page.Content==original,"restored "+service+" "+width+" "+(back=="×"?"close":"cancel"));
                }
            }
        }
        Console.WriteLine("PASS six WPF presentations, shade, two sizes, cancel and close, direct route unchanged");
    }
    // Only the visual number selector, with two local strings and no data access.
    static class EnterpriseClient { public sealed class Item { public string displayNo,reference,faceCurrency,faceUsdtQuote; public long minimumFirstTopupFen; public bool firstTopupQualified; } }
    static string WalletDisplayNumber(EnterpriseClient.Item entry){
        if(entry==null||String.IsNullOrWhiteSpace(entry.reference))return "—";
        return System.Text.RegularExpressions.Regex.IsMatch(entry.displayNo??"", @"\A[A-Z]{1,2}[0-9]+\z")
            ?entry.displayNo:entry.reference;
    }

    void DisplayNumberChecks(){
        var rows=new StackPanel{Width=175,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Background=Brushes.White};
        var seen=new HashSet<string>();
        foreach(string id in new[]{"F1042","FW1042","W1042","XY007"}){
            var raw="ui-source-"+seen.Count;
            var entry=new EnterpriseClient.Item{reference=raw,displayNo=id};
            var label=WalletDisplayNumber(entry);
            var button=new Button{Content=label,Height=32,Width=104,Template=SoftButton,Foreground=Ink("#18324f"),Background=Brushes.White,BorderThickness=new Thickness(0)};
            rows.Children.Add(button);button.Measure(new Size(104,32));
            Check(label==id&&seen.Add(label)&&entry.reference==raw,"prefix, leading zero and original key");
            var text=new TextBlock{Text=label,FontFamily=NativeTypeface,FontSize=13};
            text.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            Check(text.DesiredSize.Width<=88,"short number fits");
        }
        foreach(string id in new[]{"","F","xyz123","ABC123","F1 2","F1042\n","  F1042","F１２","XXX",null}){
            var original=new EnterpriseClient.Item{reference="source-full-112233",displayNo=id};
            Check(WalletDisplayNumber(original)==original.reference,"legacy visible code unchanged");
        }
        foreach(string empty in new[]{"","  ",null})
            Check(WalletDisplayNumber(new EnterpriseClient.Item{reference=empty,displayNo="F1042"})=="—","no fabricated identifier");
        Content=rows;Wait(130);UpdateLayout();
        var frame=new RenderTargetBitmap((int)rows.ActualWidth,(int)rows.ActualHeight,96,96,PixelFormats.Pbgra32);
        frame.Render(rows);
        var pixels=new byte[frame.PixelWidth*4*frame.PixelHeight];frame.CopyPixels(pixels,frame.PixelWidth*4,0);
        Check(rows.ActualHeight==128,"four native number rows");
        var signatures=new HashSet<string>();
        for(int i=0;i<4;i++){
            var ink=new List<int>();
            for(int y=2;y<30;y++)for(int x=38;x<137;x++){
                var offset=((i*32+y)*frame.PixelWidth+x)*4;
                if(pixels[offset+3]>235&&pixels[offset+2]<170)ink.Add(175*y+x);
            }
            Check(ink.Count>=24&&signatures.Add(string.Join(",",ink)),"visible and distinct native glyphs "+i);
            Console.WriteLine("NUMBER_INK "+i+" "+ink.Count);
        }
        Shot("label-distinction");
        Console.WriteLine("PASS native label prefixes, fallback and no generated code");
    }
    [STAThread] static int Main(){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 9;
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        var ui=new Workspace{FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13};
        try{
            ui.MeetingChecks();ui.ButtonChecks();ui.GiftChecks();ui.DisclosureChecks();ui.NavigationChecks();ui.LayerChecks();ui.ModalChecks();ui.DisplayNumberChecks();
            Console.WriteLine("WPF_CHECKS "+ui.checks);return 0;
        }finally{ui.Close();app.Shutdown();}
    }
}