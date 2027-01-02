using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Globalization;
using System.Reflection;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Web.Script.Serialization;
using System.Linq;

partial class Workspace:Window{
 static Stream Resource(string n){return Assembly.GetExecutingAssembly().GetManifestResourceStream(n);}
 static string Read(string n){using(var r=new StreamReader(Resource(n)))return r.ReadToEnd();}
 static Brush Ink(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 readonly Dictionary<string,string> labels=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(Read("labels"));
 readonly Dictionary<string,Button> links=new Dictionary<string,Button>();
 readonly StackPanel panel=new StackPanel();
 Border navigationRail;
 Border workspaceHeader;
 FrameworkElement landingOrbit;
 readonly ScrollViewer scroll=new ScrollViewer();
 readonly BitmapImage logo=new BitmapImage();
 readonly StackPanel activeAreas=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(32,0,0,0)};
 readonly string[][] allProducts=Read("products").Replace("\r","").Split('\n').Select(s=>s.Split('\t')).ToArray();
 readonly HashSet<string> picked=new HashSet<string>();
 readonly TextBox draft=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=108,Padding=new Thickness(12)};
 static readonly FontFamily NativeTypeface=new FontFamily("Microsoft YaHei UI");
 const int NativeBody=13, NativeSection=15, NativeDialog=17, NativePage=19;
 static TextBlock Text(string value,int size=NativeBody,bool bold=false){
 size=size>=24?NativePage:size>=20?NativeDialog:size>=16?NativeSection:NativeBody;
 return SizedText(value,size,bold);
 }
#if UNIFIED
 TextBlock SettingsVersionLabel(){
  var version=typeof(Workspace).Assembly.GetName().Version.ToString(3);
  var label=Translate("当前版本");
  var line=Text(label+"   ");
  line.Name="SettingsCurrentVersion";
  line.Inlines.Add(new System.Windows.Documents.Run(version){FlowDirection=FlowDirection.LeftToRight});
  line.Margin=new Thickness(6,8,6,12);
  System.Windows.Automation.AutomationProperties.SetName(line,label+" "+version);
  return line;
 }
#endif
 static TextBlock SizedText(string value,int size,bool bold){
 return new TextBlock{Text=value,FontFamily=NativeTypeface,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,4,4,4),Foreground=Ink(bold?"#10243f":"#50647d")};}
 static readonly ControlTemplate FlatLoginButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border BorderThickness='1' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' BorderBrush='{TemplateBinding BorderBrush}'>
  <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsMouseOver' Value='True'><Setter Property='BorderBrush' Value='#1463cd'/></Trigger>
  <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.8'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.55'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
 static readonly ControlTemplate WhiteChoice=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
 <Grid>
  <ToggleButton Focusable='False' Tag='{TemplateBinding Tag}' HorizontalContentAlignment='Stretch' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
   <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
    <Border x:Name='ChoiceBorder' Background='White' BorderBrush='#bcd3f5' BorderThickness='1' CornerRadius='6' Padding='8,0'>
     <ContentPresenter VerticalAlignment='Center'/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='Tag' Value='BackupTarget'>
      <Setter TargetName='ChoiceBorder' Property='BorderBrush' Value='#767676'/>
      <Setter TargetName='ChoiceBorder' Property='CornerRadius' Value='1'/>
      <Setter TargetName='ChoiceBorder' Property='Padding' Value='8,0,3,0'/>
     </Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate></ToggleButton.Template>
   <DockPanel>
    <Path x:Name='ChoiceChevron' DockPanel.Dock='Right' Stroke='#18324f' StrokeThickness='1.3' VerticalAlignment='Center' Data='M0 0 L4 4 L8 0'/>
    <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' VerticalAlignment='Center'
                      x:Name='ChoiceValue'/>
   </DockPanel>
  </ToggleButton>
  <Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'>
   <Border Background='White' BorderBrush='#bcd3f5' BorderThickness='1' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
    <ScrollViewer VerticalScrollBarVisibility='Auto' CanContentScroll='True'><ItemsPresenter/></ScrollViewer>
   </Border>
  </Popup>
 </Grid>
 <ControlTemplate.Triggers>
  <Trigger Property='Tag' Value='BackupTarget'>
   <Setter TargetName='ChoiceChevron' Property='Stroke' Value='#000000'/>
   <Setter TargetName='ChoiceChevron' Property='StrokeThickness' Value='2'/>
   <Setter TargetName='ChoiceValue' Property='RenderTransform' Value='{DynamicResource BackupChoiceTransform}'/>
  </Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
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
 static readonly ControlTemplate ChatToolButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(SoftButtonMarkup.Replace("Value='0.6'","Value='0.87'"));
 static readonly ControlTemplate PillButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(SoftButtonMarkup.Replace("CornerRadius='6'","CornerRadius='18'"));
 static readonly ControlTemplate OperationsCardButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(SoftButtonMarkup.Replace("CornerRadius='6'","CornerRadius='13'"));
 static readonly ControlTemplate RoundedInput=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
 <Border x:Name='Frame' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='7' Background='{TemplateBinding Background}'>
  <ScrollViewer x:Name='PART_ContentHost' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#0759c7'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Frame' Property='Opacity' Value='.65'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
 static readonly ControlTemplate CurrencyOption=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='RadioButton'>
 <DockPanel Background='Transparent'>
  <Grid Width='13' Height='13' Margin='0,0,8,0'>
   <Ellipse x:Name='Ring' Fill='White' Stroke='#888888'/>
   <Ellipse x:Name='Dot' Width='7' Height='7' Fill='#0075ff' Visibility='Hidden'/>
  </Grid>
  <ContentPresenter VerticalAlignment='Center'/>
 </DockPanel>
 <ControlTemplate.Triggers>
  <Trigger Property='IsChecked' Value='True'><Setter TargetName='Ring' Property='Stroke' Value='#0075ff'/><Setter TargetName='Dot' Property='Visibility' Value='Visible'/></Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Ring' Property='StrokeThickness' Value='2'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
 static void WalletAmountStyle(TextBlock amount){
  amount.Margin=new Thickness(4,0,4,2);amount.FontSize=21.67;amount.FontWeight=FontWeights.Bold;
  amount.Foreground=Ink("#123c74");amount.RenderTransform=new TranslateTransform(0,-1);
 }
 static TextBlock WalletBadge(string glyph){
  return new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe UI Symbol, Segoe UI Emoji"),
   FontSize=17,Foreground=Ink("#155bbc"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 }
 Border MoneyTile(Panel target,string title,string detail,string glyph){
  var card=Card(WalletCopy(title),detail,target);card.CornerRadius=new CornerRadius(11);card.Padding=new Thickness(54,10,10,8);
  var stack=(StackPanel)card.Child;
  var h=(TextBlock)stack.Children[0];stack.Children.RemoveAt(0);
  h.VerticalAlignment=VerticalAlignment.Center;h.FontSize=14;h.Margin=new Thickness(4,2,4,6);
  var row=new DockPanel{Margin=new Thickness(-40,0,0,0)};
  var icon=WalletBadge(title=="收入余额"?"¥":glyph);
  if(title=="服务包权益及余额"||title=="收入余额")card.Padding=new Thickness(55,10,10,8);
  string tint=title=="抵扣券"||title=="企业抵扣券"?"#fff1de":title=="服务包权益及余额"?"#edeaff":title=="收入余额"?"#e5f6ec":"#e2f4ff";
  Add(row,new Border{Width=32,Height=32,CornerRadius=new CornerRadius(8),Background=Ink(tint),Child=icon,Margin=new Thickness(0,0,8,-9),VerticalAlignment=VerticalAlignment.Top},Dock.Left);
  row.Children.Add(h);stack.Children.Insert(0,row);return card;
 }
 // The wallet host owns the authorized snapshot and removes its view when that scope ends.
 internal Border AppendUnifiedEnterpriseCoupon(Panel coupons,string company,decimal? remaining){
  if(!ShowUnifiedWalletEcv||String.IsNullOrWhiteSpace(company)||!remaining.HasValue||remaining.Value<0)return null;
  string amount=remaining.Value.ToString("N2",CultureInfo.InvariantCulture);
  var card=MoneyTile(coupons,"企业抵扣券",WalletCopy("{0} · 人民币 {1} · 长期有效",company,amount),"🎁");
  ((TextBlock)((StackPanel)card.Child).Children[1]).TextWrapping=TextWrapping.Wrap;
  return card;
 }
 static Button Btn(string label,Action act){
 var b=new Button{Template=SoftButton,MinHeight=34,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Content=label,Background=Brushes.White,BorderBrush=Ink("#c5d5e9"),Foreground=Ink("#0759c7"),Padding=new Thickness(14,5,14,5),Margin=new Thickness(4),Cursor=Cursors.Hand};
 b.Click+=(s,e)=>act();return b;}
 static void Add(DockPanel p,UIElement e,Dock side){DockPanel.SetDock(e,side);p.Children.Add(e);}
 Button Primary(string label,Action act){
  var b=Btn(label,act);b.Background=Ink("#0759c7");b.Foreground=Brushes.White;
  b.HorizontalAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(14,5,14,5);return b;
 }
 Button Link(string label){Button b=Btn(label,()=>ShowView(label));links.Add(label,b);return b;}
 Border Card(string title,string body,Panel parent=null){
 var inner=new StackPanel();inner.Children.Add(Text(title,17,true));inner.Children.Add(Text(body,14));
 var card=new Border{Background=Brushes.White,BorderBrush=Ink("#d9e3ef"),BorderThickness=new Thickness(1),Padding=new Thickness(14,10,14,10),Margin=new Thickness(5,6,5,6),CornerRadius=new CornerRadius(16),Child=inner};
 (parent??panel).Children.Add(card);return card;}
 void AddAccountSettingsCard(Panel target,string accountName,Func<string,Button> createAction,bool passwordOnly=false,bool editNickname=false){
  var card=Card(SettingsCopy(labels["account"]),accountName,target);
  card.Margin=new Thickness(5,10,5,4.5);
  var accountBody=(StackPanel)card.Child;
  card.Child=null;card.MinHeight=92;card.BorderThickness=new Thickness(0);
  accountBody.VerticalAlignment=VerticalAlignment.Center;accountBody.Margin=new Thickness(0,0,0,8);
  ((TextBlock)accountBody.Children[0]).Margin=new Thickness(4,4,4,6);
  var row=new DockPanel();
  var actions=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
#if UNIFIED
  var passwords=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
#endif
  if(editNickname)row.SizeChanged+=(s,e)=>actions.MaxWidth=Math.Max(0,row.ActualWidth-132);
  foreach(var title in passwordOnly?new[]{"修改密码"}:editNickname?new[]{"账号昵称","修改密码","忘记密码","退出登录"}:new[]{"修改密码","忘记密码","退出登录"}){
   var button=createAction(title);
#if UNIFIED
   button.Content=SettingsCopy(title);
   if(title=="账号昵称"){
    var owner=session;
    Action display=()=>{
     if(owner!=session||account!=null)return;
     var nickname=owner.VerifiedNickname;
     button.Content=WalletCopy(nickname==null?"账号昵称":nickname.Length==0?"设置昵称":"修改昵称");
     ((TextBlock)accountBody.Children[1]).Text=String.IsNullOrEmpty(nickname)?accountName:nickname;
    };
    button.Loaded+=async(s,e)=>{
     display();
     try{await Task.Run(()=>owner.ReadNickname());}
     catch(Exception){return;}
     if(button.IsLoaded)display();
    };
    button.IsEnabledChanged+=(s,e)=>{if(button.IsEnabled)display();};
    display();
   }
#endif
   button.Padding=new Thickness(12,4,12,4);
#if UNIFIED
   button.Margin=title=="退出登录"?new Thickness(16,6,4,6):new Thickness(6);
   if(title=="退出登录")button.Foreground=Ink("#9b3434");
   if(!passwordOnly&&(title=="修改密码"||title=="忘记密码")){
    if(passwords.Children.Count==0)actions.Children.Add(passwords);
    passwords.Children.Add(button);
    continue;
   }
#endif
   actions.Children.Add(button);
  }
  Add(row,actions,Dock.Right);
  row.Children.Add(accountBody);
  card.Child=row;
 }
 static FrameworkElement Balanced(string text){
  return new TextBlock{Text=text,FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=NativeBody,
   FontWeight=FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,
   VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
 }
 Button Nav(string key,string caption,string shape){
  var b=Link(key);
  b.HorizontalContentAlignment=HorizontalAlignment.Left;b.HorizontalAlignment=HorizontalAlignment.Stretch;b.Height=34.4;b.Padding=new Thickness(9,0,0,0);b.Margin=new Thickness(0);
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  row.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(shape),Stroke=Ink("#0759c7"),StrokeThickness=1.55,Width=16,Height=16,Margin=new Thickness(0,0,9,0),VerticalAlignment=VerticalAlignment.Center,StrokeLineJoin=PenLineJoin.Round});
  row.Children.Add(Balanced(caption));b.Content=row;b.ToolTip=key;
  System.Windows.Automation.AutomationProperties.SetName(b,key);
  return b;
 }
 static void Accent(Border card,string tone){
  card.BorderBrush=Ink(tone);card.BorderThickness=new Thickness(3,0,0,0);
 }
 static void SectionHeading(TextBlock title){
  title.Margin=new Thickness(6,16,4,8);title.Foreground=Ink("#10243f");
 }
 void FieldStyle(Type field){
  var style=new Style(field);
  style.Setters.Add(new Setter(Control.ForegroundProperty,Ink("#10243f")));
  style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.White));
  style.Setters.Add(new Setter(Control.BorderBrushProperty,Ink("#657f9f")));
  style.Setters.Add(new Setter(Control.MinHeightProperty,40d));
  style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty,VerticalAlignment.Center));
  var trigger=new Trigger{Property=IsKeyboardFocusWithinProperty,Value=true};
  trigger.Setters.Add(new Setter(Control.BorderBrushProperty,Ink("#005acc")));
  style.Triggers.Add(trigger);Resources[field]=style;
 }
 Border legalFooter;
 StackPanel bottomMenu;
 Button loginTools;
 bool useStandaloneLogin;
 internal bool ShowUnifiedWalletEcv {get;set;}
 internal static Workspace CreateWithGeneralLogin(){
  var workspace=new Workspace();
  workspace.useStandaloneLogin=true;
  workspace.ShowLogin();
  return workspace;
 }
 void ShowLogin(){
  if(session!=null)return;
  Content=layers;currentView="登录";panel.Children.Clear();SetFrameSelection(null,null);
#if UNIFIED
  // Returning from settings or the compact workbench bypasses RenderViewCore.
  // Reset their transforms before centering the login card in the viewport.
  landingOrbit=null;
  ScaleSettingsPage();
  scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
#endif
  legalFooter.Visibility=Visibility.Visible;loginTools.Visibility=Visibility.Visible;
  bottomMenu.Background=System.Windows.Media.Brushes.Transparent;bottomMenu.Margin=new Thickness(14,4,8,0);
  foreach(Button b in bottomMenu.Children){
   ((StackPanel)b.Content).Children[0].Visibility=Visibility.Visible;
   ((TextBlock)((StackPanel)b.Content).Children[1]).FontSize=12.8;
   b.Height=b.MinHeight=b==bottomMenu.Children[0]?33:35;b.Foreground=Ink("#263c56");
  }
  accountButton.BorderThickness=new Thickness(1);accountButton.Padding=new Thickness(13,4,13,4);
  accountButton.Template=FlatLoginButton;
  languages.Margin=new Thickness(20,0,15,0);
  foreach(string key in new[]{labels["wallet"],labels["benefits"]})links[key].Margin=new Thickness(8,0,8,0);
  projectCaption.FontSize=12.5;
  projectCaption.Margin=new Thickness(13,20,0,20);
  projectTree.Children.Clear();var note=Text("登录后按授权显示");note.FontSize=12.5;note.Margin=new Thickness(8,3,4,5);projectTree.Children.Add(note);
#if UNIFIED
  scroll.Padding=new Thickness(24,24,27,24);
#else
  scroll.Padding=new Thickness(24,51,27,12);
#endif
  scroll.ScrollToTop();
  var loginPanel=new StackPanel();
#if UNIFIED
  var loginArea=new Grid();
  loginArea.SetBinding(FrameworkElement.MinHeightProperty,
   new System.Windows.Data.Binding("ViewportHeight"){Source=scroll,Mode=System.Windows.Data.BindingMode.OneWay});
  loginPanel.VerticalAlignment=VerticalAlignment.Center;
  loginArea.Children.Add(loginPanel);panel.Children.Add(loginArea);
#else
  panel.Children.Add(loginPanel);
#endif
  AccountSettings(loginPanel);
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool DestroyIcon(IntPtr icon);
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct OuterBox {public int Left,Top,Right,Bottom;}
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct ScreenBounds {public int Size;public OuterBox Screen,Work;public int Flags;}
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetMonitorInfoW")]
 static extern bool ReadScreenBounds(IntPtr monitor,ref ScreenBounds bounds);
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowRect")]
 static extern bool ReadOuterBox(IntPtr hwnd,out OuterBox box);
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowPos")]
 static extern bool PositionOuterBox(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 void FitDesktopFrame(double width,double height,double minWidth,double minHeight){
  var area=SystemParameters.WorkArea;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  Width=Math.Min(width,Math.Max(1,area.Width-24));
  Height=Math.Min(height,Math.Max(1,area.Height-32));
  MinWidth=Math.Min(minWidth,Width);MinHeight=Math.Min(minHeight,Height);
  bool queued=false;
  Action fit=()=>{
   queued=false;
   if(WindowState!=WindowState.Normal||!IsVisible)return;
   var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
   var source=System.Windows.Interop.HwndSource.FromHwnd(hwnd);
   if(source==null||source.CompositionTarget==null)return;
   var scale=source.CompositionTarget.TransformToDevice;
   var bounds=new ScreenBounds{Size=System.Runtime.InteropServices.Marshal.SizeOf(typeof(ScreenBounds))};
   OuterBox box;
   if(!ReadScreenBounds(MonitorFromWindow(hwnd,2),ref bounds)||!ReadOuterBox(hwnd,out box))return;
   var work=bounds.Work;
   int dx=(int)Math.Ceiling(12*scale.M11),dy=(int)Math.Ceiling(16*scale.M22);
   int maxW=work.Right-work.Left-2*dx,maxH=work.Bottom-work.Top-2*dy;
   if(maxW<=0||maxH<=0)return;
   MinWidth=Math.Min(minWidth,Math.Floor(maxW/scale.M11));
   MinHeight=Math.Min(minHeight,Math.Floor(maxH/scale.M22));
   int w=Math.Min(box.Right-box.Left,maxW),h=Math.Min(box.Bottom-box.Top,maxH);
   int x=Math.Max(work.Left+dx,Math.Min(box.Left,work.Right-dx-w));
   int y=Math.Max(work.Top+dy,Math.Min(box.Top,work.Bottom-dy-h));
   if(x!=box.Left||y!=box.Top||x+w!=box.Right||y+h!=box.Bottom)
    PositionOuterBox(hwnd,IntPtr.Zero,x,y,w,h,0x14);
  };
  Action schedule=()=>{
   if(queued)return;
   queued=true;Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,fit);
  };
  Loaded+=(s,e)=>schedule();
  StateChanged+=(s,e)=>{if(WindowState==WindowState.Normal)schedule();};
  SourceInitialized+=(s,e)=>{
   var source=(System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this);
   if(source!=null)source.AddHook(delegate(IntPtr h,int message,IntPtr wp,IntPtr lp,ref bool handled){
    if(message==0x02E0||message==0x007E||message==0x001A)schedule();
    return IntPtr.Zero;
   });
  };
 }
 void UsePlainCaption(){
  // Let WPF use the executable icons at both sizes, including later branding changes.
  Title=String.Empty;
  System.Windows.Automation.AutomationProperties.SetName(this,"玄钧AI新");
 }
 // Keep native Expander toggling and keyboard/automation behavior, without disclosure triangles.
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
#if UNIFIED
 sealed class UnifiedHeader : DockPanel {
  internal FrameworkElement Promotion,Feedback;

  protected override Size MeasureOverride(Size available){
   if(Promotion!=null){
    var limit=Double.PositiveInfinity;
    if(Feedback!=null&&Feedback.Visibility==Visibility.Visible&&available.Width<970){
     // In a narrow header, reserve enough room to keep both feedback glyphs and the button reachable.
     limit=available.Width-Promotion.Margin.Left-Promotion.Margin.Right-Feedback.Margin.Left-Feedback.Margin.Right-18;
     foreach(UIElement child in Children){
      if(child==Promotion||child==Feedback)continue;
      child.Measure(new Size(Double.PositiveInfinity,available.Height));
      limit-=child.DesiredSize.Width;
     }
     limit=Math.Max(0,limit);
    }
    if(Promotion.MaxWidth!=limit)Promotion.MaxWidth=limit;
   }
   return base.MeasureOverride(available);
  }
 }
#endif
 Button rewardEntry;
 Button RewardEntry(){
  var button=Btn("",OpenFeedback);
  button.Name="FindReward";button.Height=44;button.HorizontalAlignment=HorizontalAlignment.Stretch;
  button.MaxWidth=442;button.Margin=new Thickness(0,0,18,0);button.Padding=new Thickness(8,0,10,0);
  button.Background=Ink("#f1f7ff");button.BorderBrush=Ink("#bdd8ff");
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  var title=SizedText("找问题，领奖励",14,true);title.Foreground=Ink("#104b9d");row.Children.Add(title);
  var detail=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  detail.Children.Add(SizedText("2 点生态权益值 + 50 元抵扣券",13,false));
  detail.Children.Add(SizedText(FeedbackCouponTerms,12,false));
  row.Children.Add(detail);
  var action=SizedText("去反馈",13,true);action.HorizontalAlignment=HorizontalAlignment.Center;action.VerticalAlignment=VerticalAlignment.Center;action.Foreground=Brushes.White;
  var frame=new DockPanel();
  Add(frame,new Border{Background=Ink("#155bbc"),CornerRadius=new CornerRadius(10),Width=53,Height=26,VerticalAlignment=VerticalAlignment.Center,Child=action},Dock.Right);
  frame.Children.Add(new Viewbox{StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,8,0),Child=row});
  button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  var compactText=new StackPanel();
  var compactTitle=SizedText("找问题，领奖励",12,true);compactTitle.Foreground=Ink("#104b9d");
  var compactAction=SizedText("去反馈",12,true);
  compactText.Children.Add(SizedText("2 点生态权益值 · 50 元券",11,false));
  compactText.Children.Add(SizedText("最多抵 50% · 上限 ¥50",11,false));
  compactText.Children.Add(SizedText("30 天有效 · 限用 1 次",11,false));
  foreach(TextBlock label in new[]{compactTitle,compactAction}.Concat(compactText.Children.OfType<TextBlock>())){
   label.Margin=new Thickness(0);
   label.LineHeight=13.4;
   label.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
  }
  compactAction.TextWrapping=TextWrapping.NoWrap;
  compactAction.Foreground=Brushes.White;compactAction.HorizontalAlignment=HorizontalAlignment.Center;compactAction.VerticalAlignment=VerticalAlignment.Center;
  var compactHeader=new DockPanel();
  Add(compactHeader,new Border{Background=Ink("#155bbc"),CornerRadius=new CornerRadius(5),Width=43,Height=compactTitle.LineHeight,
   VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,0,0),Child=compactAction},Dock.Right);
  compactHeader.Children.Add(compactTitle);compactText.Children.Insert(0,compactHeader);
  var compact=new Viewbox{Child=compactText,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center};
#if UNIFIED
  var narrowFeedback=new Viewbox{StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center,
   Child=new TextBlock{Text="反\n馈",TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.NoWrap}};
#endif
  button.Content=frame;
  button.ToolTip="50 元奖励抵扣券 · "+FeedbackCouponTerms;
  button.SizeChanged+=(s,e)=>{
   bool wide=button.ActualWidth>=398;
   object face=wide?(object)frame:compact;
#if UNIFIED
   if(button.ActualWidth<145){
    button.Padding=new Thickness(1,0,1,0);
    face=button.ActualWidth>=56?(object)"去反馈":narrowFeedback;
   }else button.Padding=new Thickness(8,0,10,0);
#endif
   if(!ReferenceEquals(button.Content,face))button.Content=face;
  };
  System.Windows.Automation.AutomationProperties.SetName(button,"找问题，领奖励，去反馈");
  return button;
 }
 Workspace(){
  UsePlainCaption();
  DisclosureStyle();
 FieldStyle(typeof(TextBox));FieldStyle(typeof(PasswordBox));FieldStyle(typeof(DatePicker));
 UseLayoutRounding=true;SnapsToDevicePixels=true;FitDesktopFrame(Math.Min(1300,SystemParameters.WorkArea.Width*.94),Math.Min(880,SystemParameters.WorkArea.Height*.94),850,600);
 FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=NativeBody;Background=Ink("#f3f7fc");
 logo.BeginInit();logo.CacheOption=BitmapCacheOption.OnLoad;using(var stream=Resource("logo")){logo.StreamSource=stream;logo.EndInit();}
 var root=new DockPanel{Background=Brushes.White};Content=layers;
 layers.Children.Add(new Border{BorderBrush=Ink("#c8d7e9"),BorderThickness=new Thickness(1),Child=root});
#if UNIFIED
 var head=new UnifiedHeader{Background=Brushes.White,Height=58};
#else
 var head=new DockPanel{Background=Brushes.White,Height=58};
#endif
 var mark=new Image{Source=logo,Width=118,Height=38,Stretch=Stretch.Uniform,
  VerticalAlignment=VerticalAlignment.Center,RenderTransform=new TranslateTransform(.2,0)};
 RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
 var chatEntry=Link(labels["assistant"]);
 chatEntry.Content=mark;chatEntry.Height=54;chatEntry.VerticalAlignment=VerticalAlignment.Center;
 chatEntry.ToolTip="与玄钧AI新对话";chatEntry.Padding=new Thickness(0);
 System.Windows.Automation.AutomationProperties.SetName(chatEntry,"与玄钧AI新对话");
 chatEntry.Margin=new Thickness(0);chatEntry.BorderThickness=new Thickness(0);
 Add(head,chatEntry,Dock.Left);
 languages.Width=138;languages.Margin=new Thickness(10,0,0,0);
 Add(head,languages,Dock.Right);InitAccount(head);
 foreach(var name in new[]{labels["benefits"],labels["wallet"]}){
  var b=Link(name);b.Padding=new Thickness(6,3,6,3);b.Margin=new Thickness(2,0,2,0);
  b.MaxWidth=100;Add(head,b,Dock.Right);
 }
 var headerPromotion=PackOffer();
 Add(head,headerPromotion,Dock.Right);
 head.Children.Add(rewardEntry=RewardEntry());
#if UNIFIED
 head.Promotion=headerPromotion;
 head.Feedback=rewardEntry;
#endif
 head.SizeChanged+=(s,e)=>rewardEntry.Margin=new Thickness(head.ActualWidth>=1170?71:0,0,19,0);
 workspaceHeader=new Border{Child=head,Background=Brushes.White,BorderBrush=Ink("#d9e3ef"),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(12,0,14,0)};
 Add(root,workspaceHeader,Dock.Top);
#if UNIFIED
 var loginFooterBackground=Ink("#f3f7fd");
#else
 var loginFooterBackground=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
 loginFooterBackground.GradientStops.Add(new GradientStop(Color.FromRgb(243,247,253),10d/46));
 loginFooterBackground.GradientStops.Add(new GradientStop(Colors.White,10d/46));
#endif
 legalFooter=new Border{Child=LegalLinks(),Padding=new Thickness(0,0,0,3.5),Height=46,Background=loginFooterBackground,Visibility=Visibility.Collapsed};
 Add(root,legalFooter,Dock.Bottom);
 var left=new DockPanel{Background=Ink("#f1f6fc"),Width=202};
#if !UNIFIED
 left.VerticalAlignment=VerticalAlignment.Top;
 left.MaxHeight=672;
#endif
 var foot=bottomMenu=new StackPanel{Margin=new Thickness(8,4,8,6),Background=Brushes.Transparent};
 foot.Children.Add(Nav(PersonalizationPage,PersonalizationPage,"M2,4 H18 M2,10 H18 M2,16 H18 M6,2 V6 M14,8 V12 M8,14 V18"));
 foot.Children.Add(Nav(labels["eco"],"共建共享","M3,10 L15,4 M3,10 L15,16 M3,7 A3,3 0 1 0 3.01,7 M15,1 A3,3 0 1 0 15.01,1 M15,13 A3,3 0 1 0 15.01,13"));
 foot.Children.Add(Nav(labels["settings"],"设置","M1,5 H6 M10,5 H19 M1,15 H11 M15,15 H19 M8,3 A2,2 0 1 0 8.01,3 M13,13 A2,2 0 1 0 13.01,13"));Add(left,foot,Dock.Bottom);
 var list=new StackPanel{Margin=new Thickness(8,10,8,0)};
 list.Children.Add(Nav("工作台","工作台","M2,2 H8 V8 H2 Z M12,2 H18 V8 H12 Z M2,12 H8 V18 H2 Z M12,12 H18 V18 H12 Z"));
 list.Children.Add(Nav("任务调度中心","调度中心","M10,1 A9,9 0 1 0 10.01,1 M1,10 H19 M10,1 Q2,10 10,19 Q18,10 10,1"));
 list.Children.Add(Nav("任务协作","任务协作","M2,5 H17 L13,1 M18,15 H3 L7,19"));
 list.Children.Add(Nav("经营助手","经营助手","M2,2 V18 H19 M5,13 L10,8 L13,11 L18,4 M13,4 H18 V9"));
 list.Children.Add(Nav("功能超市","功能超市","M3,6 H17 L18,18 H2 Z M7,7 V5 A3,3 0 1 1 13,5 V7"));
 list.Children.Add(Nav("我的应用","我的应用","M2,2 H9 V9 H2 Z M12,2 H18 V9 H12 Z M2,12 H9 V18 H2 Z M12,15 H19 M15.5,12 V19"));

 list.Children.Add(activeAreas);
 loginTools=Nav("桌面工具","桌面工具","M2,3 H18 V14 H2 Z M10,14 V18 M5,18 H15");
 links.Remove("桌面工具");loginTools.Visibility=Visibility.Collapsed;
 loginTools.BorderThickness=new Thickness(0);loginTools.Background=Brushes.Transparent;loginTools.Foreground=Ink("#263c56");list.Children.Add(loginTools);
 foreach(Button action in foot.Children){
  var row=(StackPanel)action.Content;row.Children[0].Visibility=Visibility.Collapsed;
  action.MinHeight=action.Height=28;
 }
 var section=projectCaption=Text("我的项目",14,true);section.Margin=new Thickness(0,12,0,2);list.Children.Add(section);
 Add(left,list,Dock.Top);
 projectTree.Margin=new Thickness(9,0,7,6);
 chatList.Margin=new Thickness(8,0,8,4);
 var sidebarContent=new StackPanel();sidebarContent.Children.Add(projectTree);sidebarContent.Children.Add(chatList);
 left.Children.Add(new ScrollViewer{Content=sidebarContent,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 var rail=navigationRail=new Border{Child=left,BorderBrush=Ink("#d9e3ef"),BorderThickness=new Thickness(0,0,1,0),
#if UNIFIED
  Background=left.Background
#else
  Background=Brushes.White
#endif
 };
#if !UNIFIED
 rail.SizeChanged+=(s,e)=>left.Height=Math.Min(672,rail.ActualHeight);
#endif
 Add(root,rail,Dock.Left);scroll.Content=panel;scroll.Padding=new Thickness(26,18,26,20);scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
 SizeChanged+=(sender,args)=>ScaleSettingsPage();
 var viewport=new Border{Child=scroll};root.Children.Add(viewport);
 scroll.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=viewport});
 InitializeLanguages();ShowView("工作台");
 }
 const string PersonalizationPage="个性化服务";
 const string PersonalizationFee="¥9.90 / 次";
 // Display only. Settlement still requires a quote tied to the actual order.
 internal static string ReferenceUsdt(decimal yuan){
  return Decimal.Round(yuan/6.75m,2,MidpointRounding.AwayFromZero).ToString("0.00",CultureInfo.InvariantCulture);
 }
 static readonly string[] OptionalPersonalNavigation={
  "工作台","任务调度中心","任务协作","经营助手","功能超市","我的应用"
 };
 static readonly string[] NavigationKeys={"workbench","dispatch","collaboration","business","market","applications"};
 static readonly string[] PaletteKeys={"original","light-gray","light-green","light-purple"};
 static readonly string[] PaletteNames={"默认浅蓝","浅灰","浅绿","浅紫"};
 static readonly string[] PaletteColors={"#f1f6fc","#f5f6f8","#eef8ef","#f4effa"};
 CenterSession.NavigationReceipt desktopAppearance;
 Action refreshColorHistory;
 Brush defaultSurface;
 static string DesktopPalettePath(){
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XuanjunAI","desktop-palette");
 }
 static string ReadDesktopPalette(){
  try{
   var file=DesktopPalettePath();
   var value=File.Exists(file)?File.ReadAllText(file):"original";
   return PaletteKeys.Contains(value)?value:"original";
  }catch(IOException){return "original";}
  catch(UnauthorizedAccessException){return "original";}
 }
 string currentDesktopPalette=ReadDesktopPalette();
 void UseDesktopPalette(string color){
  if(!PaletteKeys.Contains(color))throw new InvalidDataException();
  var file=DesktopPalettePath();
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  var temporary=file+"."+Guid.NewGuid().ToString("N");
  try{
   File.WriteAllText(temporary,color);
   if(File.Exists(file))File.Replace(temporary,file,null);
   else File.Move(temporary,file);
  }finally{if(File.Exists(temporary))File.Delete(temporary);}
  currentDesktopPalette=color;
  SetDesktopSurface();
  if(refreshColorHistory!=null)refreshColorHistory();
 }
 void SetDesktopSurface(){
  scroll.Background=currentDesktopPalette=="original"?defaultSurface:Ink(PaletteColors[Array.IndexOf(PaletteKeys,currentDesktopPalette)]);
 }
 void SetSurface(string original){
  defaultSurface=Ink(original);
  SetDesktopSurface();
 }
 void ApplyAppearance(CenterSession owner,CenterSession.NavigationReceipt value){
  if(owner!=session||owner.Id!=value.user_id||value.settingsVersion<personalNavigationVersion)return;
  if(value.history==null||value.history.Any(x=>x==null||!ValidWalletKey(x.reference)||Array.IndexOf(PaletteKeys,x.color)<1)||
     value.history.Select(x=>x.reference).Distinct().Count()!=value.history.Length||
     (value.color=="original"?value.activeReference!=null:!value.history.Any(x=>x.reference==value.activeReference&&x.color==value.color)))
   throw new InvalidDataException();
  personalNavigationVersion=value.settingsVersion.Value;
  desktopAppearance=value;
  SetDesktopSurface();
  if(refreshColorHistory!=null)refreshColorHistory();
 }
 void RestoreDesktopPalette(string reference,TextBlock output){
  try{
   var choice=reference==null||desktopAppearance==null?null:desktopAppearance.history.FirstOrDefault(item=>item.reference==reference);
   var palette=reference==null?"original":choice==null?null:choice.color;
   if(palette==null)throw new InvalidDataException();
   UseDesktopPalette(palette);
   output.Text=reference==null?"本机已恢复原版":"本机已恢复已购配色";
  }catch(IOException){output.Text="未能保存本机配色，请重试。";}
  catch(UnauthorizedAccessException){output.Text="未能保存本机配色，请重试。";}
  output.Visibility=Visibility.Visible;
 }
 static readonly string[] StyleKinds={"app-color","app-icon","desktop-icon","desktop-color"};
 const int IconBytesLimit=128*1024;
 sealed class StyleChoice {
  public string kind,target,mime,encoded;
  public BitmapSource preview;
 }
 sealed class StyleCheckout {
  public readonly string requestId=Guid.NewGuid().ToString("N");
  public StyleChoice choice;
  public CenterSession.NavigationReceipt receipt;
 }
 readonly Dictionary<string,StyleCheckout> styleOrders=new Dictionary<string,StyleCheckout>();
 CenterSession.NavigationReceipt styleState;
 Action refreshStylePanels;
 ImageSource originalWindowIcon;
 bool originalWindowIconSaved;
 static bool ColorStyle(string kind){return kind=="app-color"||kind=="desktop-color";}
 static string StyleTitle(string kind){
  if(kind=="app-color")return "更换 App 版面颜色";
  if(kind=="desktop-color")return "更换电脑版颜色";
  if(kind=="hide-navigation")return "隐藏左侧导航";
  return kind=="app-icon"?"更换 App 图标":"更换电脑版图标";
 }
 static bool ValidIconFields(string kind,string mime,string hash){
  return (mime=="image/png"||kind=="desktop-icon"&&mime=="image/x-icon")&&
   System.Text.RegularExpressions.Regex.IsMatch(hash??"",@"\A[a-f0-9]{64}\z");
 }
 static string IconDigest(byte[] data){
  using(var sha=System.Security.Cryptography.SHA256.Create())
   return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
 }
 static void CheckStylePngHeader(byte[] data,int start,int length){
  if(length<29||!data.Skip(start).Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||
     !data.Skip(start+8).Take(8).SequenceEqual(new byte[]{0,0,0,13,73,72,68,82})||
     data[start+16]!=0||data[start+17]!=0||data[start+20]!=0||data[start+21]!=0||
     ((data[start+18]<<8)|data[start+19])<1||((data[start+18]<<8)|data[start+19])>256||
     ((data[start+22]<<8)|data[start+23])<1||((data[start+22]<<8)|data[start+23])>256||
     data[start+28]!=0)throw new InvalidDataException();
 }
 static BitmapSource DecodeStyleIcon(byte[] data,string mime){
  if(data.Length<24||data.Length>IconBytesLimit)throw new InvalidDataException();
  if(mime=="image/png")CheckStylePngHeader(data,0,data.Length);
  else{
   if(mime!="image/x-icon"||data[0]!=0||data[1]!=0||data[2]!=1||data[3]!=0)throw new InvalidDataException();
   int count=BitConverter.ToUInt16(data,4),tableEnd=6+16*count;
   if(count<1||count>32||tableEnd>data.Length)throw new InvalidDataException();
   for(int i=0;i<count;i++){
    int entry=6+16*i,length=BitConverter.ToInt32(data,entry+8),start=BitConverter.ToInt32(data,entry+12);
    if(start<tableEnd||length<24||start>data.Length-length)throw new InvalidDataException();
    if(data[start]==137){CheckStylePngHeader(data,start,length);continue;}
    int header=BitConverter.ToInt32(data,start),width=BitConverter.ToInt32(data,start+4),height=BitConverter.ToInt32(data,start+8);
    if(header<40||header>length||width<1||width>256||height<2||height>512||height%2!=0||
       BitConverter.ToInt32(data,start+16)!=0)throw new InvalidDataException();
   }
  }
  using(var stream=new MemoryStream(data,false)){
   var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
   if((mime=="image/png"&&!(decoder is PngBitmapDecoder))||
      (mime=="image/x-icon"&&!(decoder is IconBitmapDecoder))||
      decoder.Frames.Count==0||decoder.Frames.Count>32||
      decoder.Frames.Any(f=>f.PixelWidth<1||f.PixelHeight<1||f.PixelWidth>256||f.PixelHeight>256))
    throw new InvalidDataException();
   var frame=decoder.Frames.OrderByDescending(f=>f.PixelWidth*f.PixelHeight).First();
   frame.Freeze();return frame;
  }
 }
 static StyleChoice PickStyleIcon(string filename,string kind){
  using(var stream=new FileStream(filename,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(stream.Length<24||stream.Length>IconBytesLimit)throw new InvalidDataException();
   using(var reader=new BinaryReader(stream)){
    var data=reader.ReadBytes((int)stream.Length);
    if(data.Length<24)throw new InvalidDataException();
    var hash=IconDigest(data);
    var mime=data[0]==137?"image/png":"image/x-icon";
    if(!ValidIconFields(kind,mime,hash))throw new InvalidDataException();
    return new StyleChoice{kind=kind,target=hash,mime=mime,encoded=Convert.ToBase64String(data),preview=DecodeStyleIcon(data,mime)};
   }
  }
 }
 static BitmapSource ReadStyleImage(CenterSession.AppearanceAsset asset){
  if(String.IsNullOrEmpty(asset.iconBase64)||asset.iconBase64.Length>4*((IconBytesLimit+2)/3))
   throw new InvalidDataException();
  var bytes=Convert.FromBase64String(asset.iconBase64);
  if(IconDigest(bytes)!=asset.iconSha256)throw new InvalidDataException();
  return DecodeStyleIcon(bytes,asset.iconMime);
 }
 static bool MatchesStyle(StyleChoice choice,CenterSession.AppearanceRecord saved){
  return ColorStyle(choice.kind)?saved.color==choice.target:
   saved.iconSha256==choice.target&&saved.iconMime==choice.mime;
 }
 static CenterSession.AppearanceAsset StyleAsset(CenterSession.NavigationReceipt state,string kind){
  return state==null||state.assets==null?null:state.assets.SingleOrDefault(x=>x.kind==kind);
 }
 bool ApplyStyleAssets(CenterSession owner,CenterSession.NavigationReceipt state){
  if(owner!=session||state.user_id!=owner.Id||state.settingsVersion<personalNavigationVersion||state.assets==null)
   return false;
  if(state.assets.Any(x=>x==null||!StyleKinds.Contains(x.kind))||
     state.assets.Select(x=>x.kind).Distinct().Count()!=state.assets.Length)throw new InvalidDataException();
  BitmapSource windowImage=null;
  foreach(var asset in state.assets){
   bool color=ColorStyle(asset.kind);
   if(asset.history==null||asset.history.Any(x=>x==null||!ValidWalletKey(x.reference)||
      (color?Array.IndexOf(PaletteKeys,x.color)<1:!ValidIconFields(asset.kind,x.iconMime,x.iconSha256)))||
      asset.history.Select(x=>x.reference).Distinct().Count()!=asset.history.Length)
    throw new InvalidDataException();
   if(asset.activeReference==null){
    if(color?asset.color!="original"&&asset.color!=null:
       asset.iconSha256!=null||asset.iconMime!=null||asset.iconBase64!=null)throw new InvalidDataException();
    continue;
   }
   var active=asset.history.SingleOrDefault(x=>x.reference==asset.activeReference);
   if(active==null||(color?active.color!=asset.color:
      active.iconSha256!=asset.iconSha256||active.iconMime!=asset.iconMime))throw new InvalidDataException();
   if(!color){
    var image=ReadStyleImage(asset);
    if(asset.kind=="desktop-icon")windowImage=image;
   }
  }
  if(!originalWindowIconSaved){originalWindowIcon=Icon;originalWindowIconSaved=true;}
  Icon=windowImage??originalWindowIcon;
  styleState=state;personalNavigationVersion=state.settingsVersion.Value;
  if(refreshStylePanels!=null)refreshStylePanels();
  return true;
 }
 static void VerifyStyleOrder(CenterSession.NavigationReceipt value,StyleChoice choice,CenterSession.NavigationReceipt previous){
  if(!ValidWalletKey(value.reference)||!ValidWalletKey(value.version)||value.currency!="CNY"||
     (!value.storedFen.HasValue&&value.state!="QUOTED")||value.storedFen<0||value.storedFen>9007199254740991L||value.dueFen!=990||
     value.lines==null||value.lines.Length!=1||value.lines[0]==null||
     !new[]{"QUOTED","PAID","REFUNDED"}.Contains(value.state)||
     previous!=null&&(previous.reference!=value.reference||previous.version!=value.version||
      previous.state=="PAID"&&value.state=="QUOTED"||previous.state=="REFUNDED"&&value.state!="REFUNDED"))
   throw new InvalidDataException();
  var line=value.lines[0];
  if(line.kind!=choice.kind||line.amountFen!=990||
     (ColorStyle(choice.kind)?line.color!=choice.target:line.iconSha256!=choice.target||line.iconMime!=choice.mime))
   throw new InvalidDataException();
  if(value.state=="PAID"){
   var asset=StyleAsset(value,choice.kind);
   if(asset==null||asset.history==null||!asset.history.Any(x=>x!=null&&x.reference==value.reference&&MatchesStyle(choice,x)))
    throw new InvalidDataException();
  }
 }
 async Task RestoreStyle(string kind,string reference,TextBlock output){
  var owner=session;
  if(owner==null){output.Text="请登录后恢复样式。";output.Visibility=Visibility.Visible;return;}
  try{
   var state=await Task.Run(()=>owner.NavigationOrder(new{op="appearance_state"},true));
   if(owner!=session||!output.IsLoaded)return;
   if(!ApplyStyleAssets(owner,state))throw new InvalidDataException();
   var current=StyleAsset(state,kind);
   if(current==null||reference!=null&&!current.history.Any(x=>x.reference==reference))throw new InvalidDataException();
   var latest=await Task.Run(()=>owner.NavigationOrder(new{op="appearance_restore",kind,state.settingsVersion,reference},true));
   if(owner!=session||!output.IsLoaded)return;
   var asset=StyleAsset(latest,kind);
   if(asset==null||asset.activeReference!=reference||!ApplyStyleAssets(owner,latest))throw new InvalidDataException();
   output.Text=reference==null?"已恢复原版":kind=="desktop-icon"?"当前窗口已恢复已购图标":"已恢复账号样式，App 端尚未确认应用。";
  }catch(CenterSession.Expired){if(session==owner)ForgetAccount();return;}
  catch{if(owner==session&&output.IsLoaded)output.Text="未能确认样式已恢复，请刷新后重试。";}
  if(owner==session&&output.IsLoaded)output.Visibility=Visibility.Visible;
 }
 async Task OpenStyleCheckout(CenterSession owner,StyleChoice choice,TextBlock output){
  var state=await Task.Run(()=>owner.NavigationOrder(new{op="appearance_state"},true));
  if(owner!=session||!output.IsLoaded)return;
  if(!ApplyStyleAssets(owner,state))throw new InvalidDataException();
  var asset=StyleAsset(state,choice.kind);
  if(asset==null)throw new InvalidDataException();
  if(asset.history.Any(x=>MatchesStyle(choice,x))){
   output.Text="已购样式可免费恢复。";return;
  }
  string key=choice.kind+":"+choice.target;
  StyleCheckout order;
  if(!styleOrders.TryGetValue(key,out order)){
   order=new StyleCheckout{choice=choice};styleOrders.Add(key,order);
  }
  CenterSession.NavigationReceipt receipt;
  if(order.receipt==null){
   var request=new Dictionary<string,object>{{"op","appearance_prepare"},{"kind",choice.kind},
    {"request_id",order.requestId},{"settingsVersion",state.settingsVersion}};
   if(ColorStyle(choice.kind))request["color"]=choice.target;
   else{request["iconMime"]=choice.mime;request["iconSha256"]=choice.target;request["iconBase64"]=choice.encoded;}
   receipt=await Task.Run(()=>owner.NavigationOrder(request,true));
  }else{
   var original=order.receipt;
   receipt=await Task.Run(()=>owner.NavigationOrder(new{op="appearance_read",original.reference,original.version},true));
  }
  if(owner!=session||!output.IsLoaded)return;
  VerifyStyleOrder(receipt,choice,order.receipt);
  order.receipt=receipt;
  ShowNavigationOrder(owner,receipt,new string[0],order);
 }
 static string CheckStyleHistoryRow(CenterSession.NavigationReceipt row,string uid){
  if(row==null||row.user_id!=uid||!ValidWalletKey(row.reference)||!ValidWalletKey(row.version)||
     row.currency!="CNY"||(row.state!="PAID"&&row.state!="REFUNDED")||
     !row.occurred.HasValue||row.occurred<=0||row.occurred>=253402300800L||
     row.lines==null||row.lines.Length<1||row.lines.Length>NavigationKeys.Length||
     row.dueFen!=990L*row.lines.Length||row.lines.Any(x=>x==null||x.amountFen!=990))
   throw new InvalidDataException();
  var first=row.lines[0];
  var kind=first.kind;
  if(kind=="hide-navigation"){
   if(row.lines.Any(x=>x.kind!=kind||!NavigationKeys.Contains(x.target))||
      row.lines.Select(x=>x.target).Distinct().Count()!=row.lines.Length)throw new InvalidDataException();
  }else if(!StyleKinds.Contains(kind)||row.lines.Length!=1||
      (ColorStyle(kind)?Array.IndexOf(PaletteKeys,first.color)<1:!ValidIconFields(kind,first.iconMime,first.iconSha256)))
   throw new InvalidDataException();
  return kind;
 }
 void AddRecoveredStyleOrder(StackPanel target,CenterSession owner,Func<bool> current,HashSet<string> seen,
                             CenterSession.NavigationReceipt original,StyleCheckout style=null){
  if(original==null||original.user_id!=owner.Id||!ValidWalletKey(original.reference)||!seen.Add(original.reference))return;
  var first=original.lines[0];
  var kind=first.kind;
  var names=kind=="hide-navigation"?original.lines.Select(x=>x.target).ToArray():
   kind=="desktop-color"?new[]{first.color}:new string[0];
  bool appearance=kind!="hide-navigation";
  if(appearance&&kind!="desktop-color"&&style==null){
   style=new StyleCheckout{receipt=original,choice=new StyleChoice{kind=kind,
    target=ColorStyle(kind)?first.color:first.iconSha256,mime=first.iconMime}};
  }
  var reference=original.reference;
  var notice=Text("");notice.Visibility=Visibility.Collapsed;
  Button link=null;
  link=Btn("核对订单 · "+StyleTitle(kind)+" · "+reference.Substring(Math.Max(0,reference.Length-6)),async()=>{
   if(session!=owner||!current()||closeAccountDialog!=null)return;
   link.IsEnabled=false;notice.Visibility=Visibility.Collapsed;
   try{
    var latest=await Task.Run(()=>owner.NavigationOrder(new{op=appearance?"appearance_read":"navigation_read",
     reference,original.version},appearance));
    if(session!=owner||!current()||closeAccountDialog!=null)return;
    if(style!=null){
     VerifyStyleOrder(latest,style.choice,original);
     if(latest.state!="QUOTED"&&!ApplyStyleAssets(owner,latest))throw new InvalidDataException();
     style.receipt=latest;
    }else{
     VerifyNavigationOrder(latest,names,original);
     if(appearance){ApplyAppearance(owner,latest);ApplyStyleAssets(owner,latest);}
     else ApplyPersonalNavigation(owner,latest);
     navigationOrders[reference]=latest;
    }
    original=latest;
    ShowNavigationOrder(owner,latest,names,style);
   }catch(CenterSession.Expired){if(session==owner&&current())ForgetAccount();}
   catch{
    if(session==owner&&current()){notice.Text="暂未取得原单，请稍后重试。";notice.Visibility=Visibility.Visible;}
   }finally{if(session==owner&&current())link.IsEnabled=true;}
  });
  link.Name=appearance?"ReadOriginalAppearance":"ReadOriginalNavigation";
  link.Tag=reference;
  target.Children.Add(link);target.Children.Add(notice);
 }
 async Task RecoverStyleOrders(StackPanel target,CenterSession owner,Func<bool> current){
  if(owner==null||session!=owner||!current())return;
  var seen=new HashSet<string>(target.Children.OfType<Button>()
   .Where(x=>x.Name=="ReadOriginalAppearance"||x.Name=="ReadOriginalNavigation").Select(x=>x.Tag as string));
  foreach(var order in styleOrders.Values.ToArray())
   if(order.receipt!=null)AddRecoveredStyleOrder(target,owner,current,seen,order.receipt,order);
  foreach(var order in navigationOrders.Values.ToArray())AddRecoveredStyleOrder(target,owner,current,seen,order);
  const int limit=25;
  var cursors=new HashSet<string>();
  string cursor=null;
  try{
   while(session==owner&&current()){
    var page=await Task.Run(()=>owner.ReadStylePage(cursor,limit));
    if(session!=owner||!current())return;
    if(page.nextCursor!=null&&(page.nextCursor.Length==0||page.nextCursor.Length>512||
       page.nextCursor.Any(Char.IsControl)||page.items.Length==0||!cursors.Add(page.nextCursor)))
     throw new InvalidDataException();
    foreach(var row in page.items)CheckStyleHistoryRow(row,owner.Id);
    foreach(var row in page.items)AddRecoveredStyleOrder(target,owner,current,seen,row);
    if(page.nextCursor==null)return;
    cursor=page.nextCursor;
   }
  }catch(CenterSession.Expired){if(session==owner&&current())ForgetAccount();}
  catch{if(session==owner&&current())target.Children.Add(Text("暂未取得个性化订单，请稍后重试。"));}
 }
 long personalNavigationVersion=-1;
 Action syncNavigationPreview;
 readonly Dictionary<string,CenterSession.NavigationReceipt> navigationOrders=new Dictionary<string,CenterSession.NavigationReceipt>();
 void ClearPersonalNavigation(){
  if(session!=null)navigationPreviews.Remove(session);
  syncNavigationPreview=null;
  navigationOrders.Clear();personalNavigationVersion=-1;
  desktopAppearance=null;refreshColorHistory=null;SetDesktopSurface();
  styleState=null;styleOrders.Clear();refreshStylePanels=null;
  if(originalWindowIconSaved)Icon=originalWindowIcon;
  foreach(var key in OptionalPersonalNavigation)if(links.ContainsKey(key))links[key].Visibility=Visibility.Visible;
 }
 void ApplyPersonalNavigation(CenterSession owner,CenterSession.NavigationReceipt data){
  if(owner!=session||data.user_id!=owner.Id||data.settingsVersion<personalNavigationVersion)return;
  if(data.hiddenTargets.Distinct().Count()!=data.hiddenTargets.Length||
     data.hiddenTargets.Any(x=>!NavigationKeys.Contains(x)))throw new InvalidDataException();
  personalNavigationVersion=data.settingsVersion.Value;
  var preview=navigationPreviews.GetValue(owner,key=>new NavigationPreview());
  bool previewChanged=!preview.Hidden.SetEquals(data.hiddenTargets);
  preview.Hidden.Clear();
  preview.Hidden.UnionWith(data.hiddenTargets);
  preview.Selected.ExceptWith(preview.Hidden);
  for(int i=0;i<NavigationKeys.Length;i++){
   Button button;
   if(links.TryGetValue(OptionalPersonalNavigation[i],out button))
    button.Visibility=data.hiddenTargets.Contains(NavigationKeys[i])?Visibility.Collapsed:Visibility.Visible;
  }
  if(previewChanged&&syncNavigationPreview!=null)syncNavigationPreview();
 }
 async Task RefreshPersonalNavigation(CenterSession owner){
  try{
   var state=await Task.Run(()=>owner.NavigationOrder(new{op="navigation_state"}));
   ApplyPersonalNavigation(owner,state);
  }catch(CenterSession.Expired){if(session==owner)ForgetAccount();}
  catch(Exception){/* Keep the last verified state during a temporary outage. */}
  if(owner!=session)return;
  try{
   var colors=await Task.Run(()=>owner.NavigationOrder(new{op="appearance_state"},true));
   ApplyAppearance(owner,colors);
   ApplyStyleAssets(owner,colors);
  }catch(CenterSession.Expired){if(session==owner)ForgetAccount();}
  catch(Exception){/* Older hosts have no palette ledger. */}
 }
 void ShowNavigationOrder(CenterSession owner,CenterSession.NavigationReceipt order,string[] targets,StyleCheckout style=null,
    string serviceTitle=null,Func<bool,Task<CenterSession.NavigationReceipt>> settle=null,Action returnToService=null){
  if(owner!=session||closeAccountDialog!=null)return;
  bool appearance=settle==null&&(style!=null||order.lines[0].kind=="desktop-color");
  Func<string,string> orderText=key=>key;
#if UNIFIED
  if(words[0]!="zh-cn")orderText=key=>{
   switch(key){
    case "订单钱包":return CashierText("钱包收银台");
    case "订单编号":return WalletCopy("订单号");
    case "查看订单与流水":return WalletCopy("订单与流水");
    case "使用服务包优惠":case "本单优惠":case "储值支付":case "外部渠道待付":
    case "订单状态":case "入账状态":case "确认储值支付":case "查询付款结果":
    case "返回超能力 Pro":case "外部收款渠道未接通。":case "未使用":case "付款方":
    case "订单优惠（任选一种）":case "使用抵扣券　最多抵扣订单合格金额的 50%":return EnterpriseAccountText(key);
    default:return WalletCopy(key);
   }
  };
#endif
  var shade=new Border{Background=Ink("#40000000")};
  var content=new StackPanel();
  var scrollOrder=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var layout=new DockPanel();
  var frame=new Border{Background=Brushes.White,Padding=new Thickness(20),CornerRadius=new CornerRadius(12),
   Width=Math.Min(460,ActualWidth*.94),MaxHeight=ActualHeight*.88,VerticalAlignment=VerticalAlignment.Center,Child=layout};
  shade.Child=frame;
  var top=new DockPanel();
  var close=Btn("×",DismissAccountDialog);close.Name="CloseNavigationOrder";
  DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);top.Children.Add(Text(orderText("订单钱包"),20,true));Add(layout,top,Dock.Top);
  string heading=settle!=null?serviceTitle:style!=null?StyleTitle(style.choice.kind):
   appearance?"更换电脑版颜色 · "+PaletteNames[Array.IndexOf(PaletteKeys,targets[0])]:
   "隐藏左侧导航 · "+String.Join("、",targets.Select(x=>Translate(OptionalPersonalNavigation[Array.IndexOf(NavigationKeys,x)])));
  if(style!=null&&ColorStyle(style.choice.kind))heading+=" · "+PaletteNames[Array.IndexOf(PaletteKeys,style.choice.target)];
  content.Children.Add(Text(heading));
  if(style!=null&&!ColorStyle(style.choice.kind)&&style.choice.preview!=null)
   content.Children.Add(new Image{Source=style.choice.preview,Width=56,Height=56,HorizontalAlignment=HorizontalAlignment.Left});
  content.Children.Add(Text(orderText("付款方")+" · "+owner.Label+"　"+orderText("人民币")));
  var options=new StackPanel();
  foreach(var label in new[]{"不使用优惠","使用抵扣券　最多抵扣订单合格金额的 50%","使用服务包优惠"}){
   bool none=options.Children.Count==0;
   options.Children.Add(new RadioButton{Content=Text(orderText(label)),GroupName="NavigationBenefit",IsChecked=none,IsEnabled=none,MinHeight=32,VerticalContentAlignment=VerticalAlignment.Center});
  }
  content.Children.Add(new GroupBox{Header=orderText("订单优惠（任选一种）"),Content=options,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,10,0,10),BorderBrush=Ink("#cadef6")});
  var use=new CheckBox{Name="UseNavigationStored",MinHeight=32,VerticalContentAlignment=VerticalAlignment.Center};
  content.Children.Add(use);
  Func<string,TextBlock> row=caption=>{
   var line=new DockPanel{Margin=new Thickness(0,3,0,3)};
   var value=Text("");value.TextAlignment=TextAlignment.Right;
   line.Children.Add(Text(orderText(caption)));line.Children.Add(value);content.Children.Add(line);return value;
  };
  row("订单金额").Text=WalletYuan(order.dueFen);
  row("本单优惠").Text=orderText("未使用");
  var stored=row("储值支付");var external=row("外部渠道待付");
  var status=Text("");content.Children.Add(status);
  row("订单编号").Text=order.reference;
  var payment=row("订单状态");var ledger=row("入账状态");
  var actions=new WrapPanel();Add(layout,actions,Dock.Bottom);layout.Children.Add(scrollOrder);
  var confirm=Primary(orderText("确认储值支付"),()=>{});confirm.Name="ConfirmNavigationPayment";
  var query=Btn(orderText("查询付款结果"),()=>{});query.Name="QueryNavigationOrder";
  var bills=Btn(orderText(returnToService==null?"查看订单与流水":"返回超能力 Pro"),()=>{
   DismissAccountDialog();
   if(returnToService!=null){returnToService();return;}
   ShowView(labels["wallet"]);ShowWalletPage(WalletPage.Orders);
  });
  if(settle!=null){confirm.Name="ProPay";bills.Name="ProReturn";}
  actions.Children.Add(confirm);actions.Children.Add(query);actions.Children.Add(bills);
  bool busy=false,uncertain=false,changed=false;
  string paletteNotice=null;
  var localPalette=appearance&&style==null&&settle==null;
  Func<bool> current=()=>session==owner&&layers.Children.Contains(shade);
  Action applyPalette=()=>{
   try{
    UseDesktopPalette(targets[0]);
    paletteNotice="已在本机应用配色。";
   }catch(IOException){paletteNotice="已支付，本机配色未能保存。可重试应用。";}
   catch(UnauthorizedAccessException){paletteNotice="已支付，本机配色未能保存。可重试应用。";}
  };
  var applyLocal=Btn("应用到本机",()=>{});
  if(localPalette)actions.Children.Add(applyLocal);
  Action draw=()=>{
   bool paid=order.state=="PAID",pending=order.state=="QUOTED";
   bool enough=order.storedFen.HasValue&&order.storedFen>=order.dueFen;
   use.Content=order.storedFen.HasValue?(words[0]=="zh-cn"?"使用储值余额　可用 "+WalletYuan(order.storedFen):
    orderText("储值支付")+" · "+String.Format(orderText("可用 {0}"),WalletYuan(order.storedFen))):orderText("暂未取得储值余额");
   use.IsEnabled=pending&&!busy&&!uncertain&&!changed&&enough;
   bool funded=paid||(pending&&use.IsChecked==true&&enough);
   stored.Text=WalletYuan(funded?order.dueFen:0);external.Text=WalletYuan(funded||!pending?0:order.dueFen);
   payment.Text=orderText(uncertain?"待核实":pending?"待支付":paid?"已支付":"已退款");
   ledger.Text=orderText(paid?"已入账":pending?"待入账":"已退回");
   string applied=settle!=null&&paid?"额度已到账，请返回超能力 Pro 选择模型。":"";
   if(localPalette&&paid){
    applied=paletteNotice??(currentDesktopPalette==targets[0]?"该配色已在本机使用。":"已支付，可应用到本机。");
   }
   if(style!=null&&paid){
    var asset=StyleAsset(styleState,style.choice.kind);
    if(asset==null||asset.activeReference!=order.reference)applied="已支付，当前应用状态待核实。";
    else if(style.choice.kind=="desktop-icon")applied="当前窗口图标已更新。";
    else applied="账号样式已保存，App 端尚未确认应用。";
   }
   status.Text=busy?"正在核对原单…":uncertain?"付款结果待核实，请查询原单。":
    !pending?applied:changed?"报价或可用余额已变化，请返回重新核对。":
    !order.storedFen.HasValue?"请查询原单核对余额。":!enough?"储值余额不足。":!funded?"外部收款渠道未接通。":"";
   if(status.Text.Length>0){
    if(words[0]!="zh-cn"&&status.Text=="请查询原单核对余额。")status.Text=orderText("查询原单");
    else if(words[0]!="zh-cn"&&status.Text=="正在核对原单…")status.Text=orderText("核对订单")+"…";
    else status.Text=orderText(status.Text);
   }
   confirm.Visibility=pending&&funded&&!uncertain&&!changed?Visibility.Visible:Visibility.Collapsed;
   confirm.IsEnabled=!busy&&pending&&funded&&!uncertain&&!changed;query.IsEnabled=!busy;
   if(localPalette){
    applyLocal.Visibility=paid&&currentDesktopPalette!=targets[0]?Visibility.Visible:Visibility.Collapsed;
    applyLocal.IsEnabled=!busy&&!uncertain&&paid;
   }
  };
  applyLocal.Click+=(s,e)=>{
   if(!localPalette||!current()||busy||uncertain||order.state!="PAID")return;
   applyPalette();draw();
  };
  Func<bool,Task> work=async pay=>{
   if(!current()||busy||pay&&(!confirm.IsEnabled||use.IsChecked!=true))return;
   busy=true;draw();
   try{
    if(settle!=null){
     if(pay)balance=null;
     var checkedOrder=await settle(pay);
     if(current()){order=checkedOrder;uncertain=false;}
     return;
    }
    if(pay){
     balance=null;
     var response=await Task.Run(()=>owner.NavigationOrder(new{op=appearance?"appearance_pay":"navigation_pay",order.reference,order.version,expectedFen=order.dueFen},appearance));
     if(!current())return;
     if(style!=null)VerifyStyleOrder(response,style.choice,order);else VerifyNavigationOrder(response,targets,order);
     if(response.state!="PAID")throw new InvalidDataException();
    }
    var latest=await Task.Run(()=>owner.NavigationOrder(new{op=appearance?"appearance_read":"navigation_read",order.reference,order.version},appearance));
    if(!current())return;
    if(style!=null)VerifyStyleOrder(latest,style.choice,order);else VerifyNavigationOrder(latest,targets,order);
    if(pay&&latest.state=="QUOTED")throw new InvalidDataException();
    if(style!=null){
     if(pay||latest.state!="QUOTED"){
      if(!ApplyStyleAssets(owner,latest))throw new InvalidDataException();
     }
     style.receipt=latest;
    }else{
     if(appearance){
      ApplyAppearance(owner,latest);
      if(pay&&latest.state=="PAID")applyPalette();
     }else ApplyPersonalNavigation(owner,latest);
     navigationOrders[latest.reference]=latest;
    }
    order=latest;uncertain=false;
   }catch(CenterSession.Expired){if(current())ForgetAccount();}
   catch(CenterSession.WalletChanged){changed=true;uncertain=false;use.IsChecked=false;}
   catch{uncertain=true;}
   finally{busy=false;if(current())draw();}
  };
  use.Checked+=(s,e)=>draw();use.Unchecked+=(s,e)=>draw();
  confirm.Click+=async(s,e)=>await work(true);query.Click+=async(s,e)=>await work(false);
  closeAccountDialog=()=>{layers.Children.Remove(shade);layers.Children[0].IsEnabled=true;closeAccountDialog=null;};
  shade.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;DismissAccountDialog();}};
  layers.Children[0].IsEnabled=false;layers.Children.Add(shade);draw();close.Focus();
 }
 static void VerifyNavigationOrder(CenterSession.NavigationReceipt r,string[] targets,CenterSession.NavigationReceipt prior){
  if(!ValidWalletKey(r.reference)||!ValidWalletKey(r.version)||r.currency!="CNY"||(!r.storedFen.HasValue&&r.state!="QUOTED")||
     r.storedFen<0||r.storedFen>9007199254740991L||r.dueFen!=990L*targets.Length||r.lines==null||r.lines.Length!=targets.Length||
     (r.state!="PAID"&&r.state!="QUOTED"&&r.state!="REFUNDED")||
     (prior!=null&&(prior.reference!=r.reference||prior.version!=r.version||
       prior.state=="REFUNDED"&&r.state!="REFUNDED"||prior.state=="PAID"&&r.state=="QUOTED")))throw new InvalidDataException();
  if(targets.Length==1&&Array.IndexOf(PaletteKeys,targets[0])>0){
   var color=r.lines[0];
   if(color==null||color.kind!="desktop-color"||color.color!=targets[0]||color.amountFen!=990||
      r.history==null||r.state=="PAID"&&!r.history.Any(x=>x.reference==r.reference&&x.color==color.color))
    throw new InvalidDataException();
   return;
  }
  var expected=new HashSet<string>(targets,StringComparer.Ordinal);
  for(int i=0;i<targets.Length;i++){
   var line=r.lines[i];
   if(line==null||line.kind!="hide-navigation"||!expected.Remove(line.target)||line.amountFen!=990||
      !NavigationKeys.Contains(line.target)||r.state=="PAID"&&!r.hiddenTargets.Contains(line.target))throw new InvalidDataException();
  }
 }
 [System.Runtime.InteropServices.DllImport("shell32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern uint ExtractIconEx(string path,int index,out IntPtr large,IntPtr small,uint count);
 BitmapSource InstalledIcon(){
  IntPtr handle;
  if(ExtractIconEx(Assembly.GetExecutingAssembly().Location,0,out handle,IntPtr.Zero,1)!=1||handle==IntPtr.Zero)return TransparentMark();
  try{
   var icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
   icon.Freeze();return icon;
  }finally{DestroyIcon(handle);}
 }
 Border AppearanceSample(bool mobile){
  var layout=new DockPanel();
  Func<string,bool,TextBlock> text=(caption,bold)=>{
   var item=SizedText(SettingsCopy(caption=="SaaS超市"?"功能超市":caption),11,bold);item.Margin=new Thickness(7,5,7,5);item.Foreground=Ink("#10243f");return item;
  };
  var top=new DockPanel{Height=30,Background=Brushes.White};
  Add(top,text("钱包",false),Dock.Right);top.Children.Add(text("玄钧AI新",true));Add(layout,top,Dock.Top);
  if(mobile){
   var foot=new DockPanel{Height=30,Background=Brushes.White};
   Add(foot,text("项目",false),Dock.Left);Add(foot,text("设置",false),Dock.Right);
   var share=text("共建共享",false);share.TextAlignment=TextAlignment.Center;foot.Children.Add(share);Add(layout,foot,Dock.Bottom);
  }else{
   var rail=new StackPanel{Width=171,Background=Ink("#f6f9fd")};
   foreach(string name in new[]{"工作台","任务协作","SaaS超市","我的应用","设置"})rail.Children.Add(text(name,name=="工作台"));
   Add(layout,new Border{Child=rail,BorderBrush=Ink("#d5e4fa"),BorderThickness=new Thickness(0,0,1,0)},Dock.Left);
  }
  var main=new StackPanel{Margin=new Thickness(8,5,8,0)};
  var title=text(mobile?"我的项目":"工作台",true);title.Margin=new Thickness(0,5,0,9);main.Children.Add(title);
  var project=new StackPanel();project.Children.Add(text("我的项目",true));project.Children.Add(text("项目任务",false));
  main.Children.Add(new Border{Child=project,Background=Brushes.White,CornerRadius=new CornerRadius(5),MinHeight=52});
  var states=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(-3,8,-3,0)};
  foreach(string caption in new[]{"处理中","已交付"})states.Children.Add(new Border{Child=text(caption,false),Height=32,
    Background=Brushes.White,Margin=new Thickness(3,0,3,0),CornerRadius=new CornerRadius(5)});
  main.Children.Add(states);layout.Children.Add(main);
  var sample=new Border{Child=layout,MaxWidth=mobile?205:720,Height=mobile?365:450,HorizontalAlignment=HorizontalAlignment.Stretch,
   BorderBrush=Ink("#d5e4fa"),BorderThickness=new Thickness(1),Background=Ink("#f1f6fc"),CornerRadius=new CornerRadius(8)};
  System.Windows.Automation.AutomationProperties.SetName(sample,SettingsCopy((mobile?"App":"电脑版")+"完整配色预览"));
  return sample;
 }
 void AppearanceRecord(StackPanel body,string label,Button restore){
  var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
  var name=Text(label);name.VerticalAlignment=VerticalAlignment.Center;
  restore.Margin=new Thickness(10,4,4,4);
  row.Children.Add(name);row.Children.Add(restore);body.Children.Add(row);
 }
 void AppearanceHistory(StackPanel body,Action reset){
  body.Children.Add(new Border{Background=Ink("#dbe8ff"),Height=1,Margin=new Thickness(4,8,4,3)});
  body.Children.Add(Text(SettingsCopy("更换记录"),14,true));
  var restore=Btn(SettingsCopy("恢复原版（免费）"),reset);restore.Padding=new Thickness(11,5,11,5);
  AppearanceRecord(body,SettingsCopy("原版"),restore);
 }
 sealed class NavigationPreview{
  public readonly HashSet<string> Selected=new HashSet<string>();
  public readonly HashSet<string> Hidden=new HashSet<string>();
  public int Tab;
  public bool Foreign;
 }
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,NavigationPreview> navigationPreviews=
  new System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,NavigationPreview>();
 void ShowPersonalization(){
  var previewState=session==null?new NavigationPreview():navigationPreviews.GetValue(session,key=>new NavigationPreview());
  ComboBox desktopPicker=null;
  bool iconConfirmed=false;
  var iconChoices=new Dictionary<string,StyleChoice>();
  Action refreshIconPurchase=null;
  var tabs=new WrapPanel{Margin=new Thickness(0,4,0,0)};
  panel.Children.Add(tabs);
  var choices=new StackPanel();
  panel.Children.Add(choices);
  var selections=new Dictionary<string,CheckBox>();var buyButtons=new List<Button>();var purchases=new Dictionary<Button,CheckBox>();
  bool foreign=false;
  var currencyRows=new List<RadioButton[]>();
  Action refreshUsdt=()=>{};
  Action<bool> chooseCurrency=value=>{
   if(foreign==value)return;
   previewState.Foreign=foreign=value;
   foreach(var pair in currencyRows)pair[value?1:0].IsChecked=true;
   refreshUsdt();
  };
  int navigationCount=0;
  bool confirmingNavigation=false,applyingNavigationBaseline=false;
  Action updateNavigation=null;
  TextBlock unitPrice=null;
  Action<StackPanel,bool> methods=(box,perItem)=>{

   var row=new WrapPanel{Margin=new Thickness(4,2,4,1)};
   var yuan=new RadioButton{Content=SettingsCopy(perItem?"人民币 ¥9.90 / 项":"人民币 ¥9.90 / 次"),IsChecked=true,Margin=new Thickness(4)};
   var usdt=new RadioButton{Content=ReferenceUsdt(9.90m)+" USDT / "+SettingsCopy(perItem?"每项":"每次"),Margin=new Thickness(4)};
   yuan.Template=usdt.Template=CurrencyOption;currencyRows.Add(new[]{yuan,usdt});
   yuan.Foreground=usdt.Foreground=Ink("#18324f");
   usdt.Margin=new Thickness(perItem?10:12,4,4,4);
   yuan.Checked+=(s,e)=>chooseCurrency(false);usdt.Checked+=(s,e)=>chooseCurrency(true);
   yuan.VerticalAlignment=usdt.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(yuan);row.Children.Add(usdt);
   var buy=Primary(SettingsCopy("购买"),()=>{});
   buy.Background=Ink("#155bbc");
   buy.Margin=perItem?new Thickness(7,5,4,1):new Thickness(6,4,4,5);
   buy.MinHeight=perItem?34.4:28.5;
   buy.Padding=new Thickness(perItem?12:10,3,perItem?12:10,3);
   buy.ToolTip=SettingsCopy("核对报价");buyButtons.Add(buy);row.Children.Add(buy);
   if(perItem){
    buy.Name="NavigationPurchase";
    buy.RenderTransform=new ScaleTransform(1,1.025);
    updateNavigation=()=>{
     buy.IsEnabled=navigationCount>0;
     // The shared button template already applies 60% opacity while disabled.
     buy.Opacity=buy.IsEnabled?1:.55/.6;
     buy.Cursor=buy.IsEnabled?Cursors.Hand:Cursors.Arrow;
     buy.ToolTip=buy.IsEnabled?SettingsCopy("核对报价"):SettingsCopy("请选择要隐藏的项目后核价。");
    };
    updateNavigation();
   }
   var prompt=Text(SettingsCopy("付款币种（二选一）"));prompt.Margin=new Thickness(4,10,4,0);box.Children.Add(prompt);
   if(perItem){
    var paymentGroup=new GroupBox{Content=row,Focusable=false,
     Template=new ControlTemplate(typeof(GroupBox)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}};
    System.Windows.Automation.AutomationProperties.SetLabeledBy(paymentGroup,prompt);
    System.Windows.Automation.AutomationProperties.SetName(paymentGroup,prompt.Text);
    box.Children.Add(paymentGroup);
   }else box.Children.Add(row);
  };
  Action<TextBlock,string> showRestoredPreview=(output,message)=>{
   bool changed=output.Text!=message||output.Visibility!=Visibility.Visible;
   System.Windows.Automation.AutomationProperties.SetLiveSetting(output,System.Windows.Automation.AutomationLiveSetting.Polite);
   output.Text=message;output.Visibility=Visibility.Visible;
   if(changed&&System.Windows.Automation.Peers.AutomationPeer.ListenerExists(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged)){
    var peer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(output);
    if(peer!=null)peer.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
   }
  };
  var original=InstalledIcon();
  {
   var iconFrame=Card(SettingsCopy("更换电脑版图标"),PersonalizationFee,choices);
   iconFrame.Margin=new Thickness(5,3,5,6);
   iconFrame.Padding=new Thickness(12,13,12,16);
   iconFrame.CornerRadius=new CornerRadius(10);
   var iconCard=(StackPanel)iconFrame.Child;
   iconCard.Children.RemoveAt(1);
   var image=new Image{Width=48,Height=48,HorizontalAlignment=HorizontalAlignment.Left,
    Stretch=Stretch.Uniform,Source=original,Margin=new Thickness(2,4,4,4)};
   var iconComparison=new WrapPanel();
   var originalFigure=new StackPanel();
   originalFigure.Children.Add(image);
   var defaultLabel=Text(SettingsCopy("原图标"));defaultLabel.Margin=new Thickness(4,0,4,4);originalFigure.Children.Add(defaultLabel);
   iconComparison.Children.Add(originalFigure);
   var previewFigure=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(16,0,0,0)};
   var previewImage=new Image{Width=48,Height=48,HorizontalAlignment=HorizontalAlignment.Left,
    Stretch=Stretch.Uniform,Margin=image.Margin};
   previewFigure.Children.Add(previewImage);
   var previewLabel=Text(SettingsCopy("新图标预览"));previewLabel.Margin=defaultLabel.Margin;previewFigure.Children.Add(previewLabel);
   iconComparison.Children.Add(previewFigure);
   iconCard.Children.Add(iconComparison);

   var status=Text(SettingsCopy("请先点击“选择本地图标”。"));
   var iconConfirm=Btn(SettingsCopy("确认图标预览"),()=>{
    iconConfirmed=true;
    refreshIconPurchase();
    showRestoredPreview(status,SettingsCopy("已确认电脑版图标，可以核价购买。"));
   });
   iconConfirm.IsEnabled=false;
   Action clearIconPreview=()=>{
    iconConfirmed=false;iconConfirm.IsEnabled=false;
    refreshIconPurchase();
    previewImage.Source=null;previewFigure.Visibility=Visibility.Collapsed;
   };
   string iconKind="desktop-icon";
   var uploadIcon=Btn(SettingsCopy("选择本地图标"),()=>{
    var owner=session;
    var picker=new Microsoft.Win32.OpenFileDialog{Filter="图标和图片|*.ico;*.png"};
    if(picker.ShowDialog(this)!=true||session!=owner)return;
    iconChoices.Remove(iconKind);
    clearIconPreview();
    status.Visibility=Visibility.Visible;
    try{
     var selected=PickStyleIcon(picker.FileName,iconKind);
     iconChoices[iconKind]=selected;
     previewImage.Source=selected.preview;previewFigure.Visibility=Visibility.Visible;
     status.Text=SettingsCopy("已选择本地图标，请确认预览。");iconConfirm.IsEnabled=true;
     refreshIconPurchase();
    }catch(InvalidDataException){status.Text="请选择 128 KB 以内、不超过 256 × 256 的有效图标。";}
    catch(FileFormatException){status.Text="无法读取图标，请选择有效的图像文件。";}
    catch(IOException){status.Text="请选择 128 KB 以内、不超过 256 × 256 的有效图标。";}
    catch(NotSupportedException){status.Text="无法读取图标，请选择有效的图像文件。";}
    catch(ArgumentException){status.Text="无法读取图标，请选择有效的图像文件。";}
   });
   uploadIcon.Name="UploadDesktopIcon";
   uploadIcon.Padding=new Thickness(9.65,6,10.35,4);uploadIcon.Margin=new Thickness(2,5,4,3);
   var iconActions=new Grid{HorizontalAlignment=HorizontalAlignment.Left};
   iconActions.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   iconActions.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   Grid.SetRow(iconConfirm,1);
   foreach(var action in new[]{uploadIcon,iconConfirm}){
    action.HorizontalAlignment=HorizontalAlignment.Stretch;
    action.MinWidth=112;
    action.Margin=uploadIcon.Margin;
    action.Padding=uploadIcon.Padding;
    iconActions.Children.Add(action);
   }
   iconCard.Children.Add(iconActions);iconCard.Children.Add(status);
   methods(iconCard,false);
   var iconBuy=buyButtons.Last();
   iconBuy.Name="DesktopIconPurchase";
   refreshIconPurchase=()=>{
    bool selected=iconChoices.ContainsKey(iconKind);
    // A quote does not require a file. A purchase requires the approved preview.
    bool enabled=foreign||(selected&&iconConfirmed);
    iconBuy.IsEnabled=enabled;
    iconBuy.Background=Ink(enabled?"#155bbc":"#dce5f2");
    iconBuy.Foreground=Ink(enabled?"#ffffff":"#40546e");
    iconBuy.Cursor=enabled?Cursors.Hand:Cursors.Arrow;
    iconBuy.ToolTip=SettingsCopy(enabled?"核对报价":selected?"请先确认图标预览。":"请先点击“选择本地图标”。");
    ToolTipService.SetShowOnDisabled(iconBuy,true);
   };
   refreshIconPurchase();
   var iconSelected=new CheckBox{Content=SettingsCopy("计入图标报价"),Margin=new Thickness(4)};
   AppearanceHistory(iconCard,async()=>{
    iconSelected.IsChecked=false;iconChoices.Remove(iconKind);clearIconPreview();
    var active=StyleAsset(styleState,iconKind);
    if(active!=null&&active.activeReference!=null){await RestoreStyle(iconKind,null,status);return;}
    image.Source=original;showRestoredPreview(status,SettingsCopy("已恢复原图标预览"));
   });
   var iconHistory=new StackPanel();iconCard.Children.Add(iconHistory);
   string previousIcon=null;
   refreshStylePanels+=()=>{
    var asset=StyleAsset(styleState,iconKind);
    if(asset==null)return;
    if(previousIcon!=asset.activeReference){
     previousIcon=asset.activeReference;
     iconChoices.Remove(iconKind);
     clearIconPreview();
     image.Source=previousIcon==null?original:ReadStyleImage(asset);status.Text=SettingsCopy("请先点击“选择本地图标”。");
    }
    iconHistory.Children.Clear();
    int entryNumber=0;
    foreach(var saved in asset.history){
     bool active=saved.reference==asset.activeReference;
     var label=SettingsCopy("已购电脑版图标")+" "+(++entryNumber)+(active?" · "+SettingsCopy("当前图标"):"");
     var recover=Btn(SettingsCopy("免费恢复"),async()=>await RestoreStyle(iconKind,saved.reference,status));
     recover.Name="RestorePurchasedDesktopIcon";recover.IsEnabled=!active;
     System.Windows.Automation.AutomationProperties.SetName(recover,SettingsCopy("免费恢复")+" · "+label);
     AppearanceRecord(iconHistory,label,recover);
    }
   };
   selections.Add(iconKind,iconSelected);purchases[buyButtons.Last()]=iconSelected;
   var colorCard=(StackPanel)Card(SettingsCopy("更换电脑版颜色"),PersonalizationFee,choices).Child;
   colorCard.Children.RemoveAt(1);methods(colorCard,false);

   var sample=AppearanceSample(false);
   var restored=Text(SettingsCopy("已恢复原版预览"));restored.Margin=new Thickness(4,1,4,4);restored.Visibility=Visibility.Collapsed;
   var colors=new ComboBox{Name="DesktopPalette",MinWidth=76,Height=20,FontSize=12,VerticalContentAlignment=VerticalAlignment.Center,
    ItemsSource=PaletteNames.Select(SettingsCopy).ToArray(),Template=WhiteChoice};
   string[] palette=PaletteColors;
   desktopPicker=colors;
   colors.SelectionChanged+=(sender,args)=>{restored.Visibility=Visibility.Collapsed;if(colors.SelectedIndex>=0)sample.Background=Ink(palette[colors.SelectedIndex]);};
   colors.SelectedIndex=Array.IndexOf(PaletteKeys,currentDesktopPalette);
   var pickerRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-3,-6,0,0)};pickerRow.Children.Add(Text(SettingsCopy("版面颜色")));pickerRow.Children.Add(colors);colorCard.Children.Add(pickerRow);
   var holder=new Grid{Margin=new Thickness(1,3,4,2),HorizontalAlignment=HorizontalAlignment.Left};
   holder.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=colorCard});
   holder.MaxWidth=720;holder.Children.Add(sample);colorCard.Children.Add(holder);
   var colorSelected=new CheckBox{Content=SettingsCopy("计入配色报价"),Margin=new Thickness(4)};
   AppearanceHistory(colorCard,()=>{
    colorSelected.IsChecked=false;
    RestoreDesktopPalette(null,restored);
   });
   colorCard.Children.Add(restored);
   {
    var history=new StackPanel();colorCard.Children.Add(history);
    string prior=null;
    refreshColorHistory=()=>{
     if(prior!=currentDesktopPalette){
      colors.SelectedIndex=Array.IndexOf(PaletteKeys,currentDesktopPalette);prior=currentDesktopPalette;
     }
     history.Children.Clear();
     if(desktopAppearance==null)return;
     foreach(var saved in desktopAppearance.history){
      var recover=Btn(SettingsCopy("免费恢复"),()=>RestoreDesktopPalette(saved.reference,restored));
      recover.Name="RestorePurchasedDesktopPalette";recover.IsEnabled=saved.color!=currentDesktopPalette;
      var paletteName=SettingsCopy(PaletteNames[Array.IndexOf(PaletteKeys,saved.color)]);
      System.Windows.Automation.AutomationProperties.SetName(recover,SettingsCopy("免费恢复")+" · "+paletteName);
      AppearanceRecord(history,paletteName,recover);
     }
    };
    refreshColorHistory();
   }
   selections.Add("desktop-color",colorSelected);purchases[buyButtons.Last()]=colorSelected;
  }
  if(refreshStylePanels!=null)refreshStylePanels();
  var navigation=new Grid{Margin=new Thickness(0,-3,0,0)};
  foreach(var width in new[]{46,53})navigation.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,GridUnitType.Star)});
  choices.Children.Add(navigation);
  var hide=(StackPanel)Card(SettingsCopy("隐藏左侧导航"),SettingsCopy("人民币 ¥9.90 / 项"),navigation).Child;
  var options=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
  var preview=(StackPanel)Card(SettingsCopy("隐藏效果预览"),"玄钧AI新",navigation).Child;
  var first=(Border)navigation.Children[0];var second=(Border)navigation.Children[1];Grid.SetColumn(second,1);
  first.VerticalAlignment=second.VerticalAlignment=VerticalAlignment.Top;
  first.CornerRadius=second.CornerRadius=new CornerRadius(10);first.Padding=second.Padding=new Thickness(13,14,13,14);
  first.Margin=new Thickness(4,6,6,6);second.Margin=new Thickness(7,6,5,4);
  second.Padding=new Thickness(12,14,13,13);
  first.BorderBrush=second.BorderBrush=Ink("#dbe8f7");
  foreach(var box in new[]{hide,preview}){
   var title=(TextBlock)box.Children[0];
   title.FontSize=16.4;title.Foreground=Ink("#18324f");title.Margin=new Thickness(4,3,4,3);
  }
  unitPrice=(TextBlock)hide.Children[1];unitPrice.Margin=new Thickness(4,18,4,12);
  unitPrice.Foreground=Ink("#49617f");
  var example=(TextBlock)preview.Children[1];preview.Children.RemoveAt(1);
  example.Margin=new Thickness(12,9,8,7);example.FontWeight=FontWeights.Bold;
  example.Foreground=Ink("#18324f");
  var layoutPreview=new DockPanel{Background=Ink("#f1f6fc")};
  layoutPreview.SizeChanged+=(sender,args)=>{
   layoutPreview.Clip=new RectangleGeometry(new Rect(args.NewSize),7,7);
  };
  var previewHeader=new WrapPanel();
  var previewMark=new Image{Source=logo,Width=92,Height=25,Stretch=Stretch.Uniform,Margin=new Thickness(10,5,6,5)};
  System.Windows.Automation.AutomationProperties.SetName(previewMark,example.Text);
  previewHeader.Children.Add(previewMark);
  foreach(var name in new[]{labels["wallet"],labels["benefits"],session==null?"登录":labels["account"]}){
   var item=Text(Translate(name));item.Margin=new Thickness(6,9,6,7);previewHeader.Children.Add(item);
  }
  Add(layoutPreview,new Border{Background=Brushes.White,Child=previewHeader,MinHeight=36,BorderBrush=Ink("#d4e4fb"),BorderThickness=new Thickness(0,0,0,1)},Dock.Top);
  var previewMenu=new StackPanel{Margin=new Thickness(10,5,8,3)};
  var workspace=new Grid{Name="NavigationPreviewBody",MinHeight=245};workspace.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(42,GridUnitType.Star)});
  workspace.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(58,GridUnitType.Star)});
  var previewBottom=new StackPanel{Margin=new Thickness(10,0,8,3)};
  var previewRail=new DockPanel();
  Add(previewRail,previewBottom,Dock.Bottom);
  previewRail.Children.Add(previewMenu);
  previewMenu.Children.Add(Text(Translate(labels["assistant"])));
  workspace.Children.Add(new Border{Child=previewRail,BorderBrush=Ink("#d4e4fb"),BorderThickness=new Thickness(0,0,1,0)});
  var workspaceName=Text(SettingsCopy("工作区"));workspaceName.Foreground=Ink("#49617f");workspaceName.Margin=new Thickness(10);Grid.SetColumn(workspaceName,1);workspace.Children.Add(workspaceName);
  layoutPreview.Children.Add(workspace);
  preview.Children.Add(new Border{BorderBrush=Ink("#dbe8f7"),BorderThickness=new Thickness(1),Child=layoutPreview,CornerRadius=new CornerRadius(8),Margin=new Thickness(3,12,3,3)});
  var quote=Text(WalletCopy("已选 {0} 项",0));quote.Foreground=Ink("#49617f");quote.Margin=new Thickness(4,10,4,4);
  var optionFrame=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
  <Border CornerRadius='6' Padding='7,6' BorderBrush='#dbe8f7' BorderThickness='1' Background='White' MinHeight='47'>
  <DockPanel>
   <Border x:Name='Box' Width='16' Height='16' BorderBrush='#777' BorderThickness='1' CornerRadius='2' Margin='0,0,7,0'>
    <Path x:Name='Check' Data='M2,7 L6,11 13,3' Stroke='White' StrokeThickness='2' Visibility='Hidden'/>
   </Border>
   <ContentPresenter VerticalAlignment='Center'/>
  </DockPanel>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsChecked' Value='True'><Setter TargetName='Box' Property='Background' Value='#155bbc'/><Setter TargetName='Box' Property='BorderBrush' Value='#155bbc'/><Setter TargetName='Check' Property='Visibility' Value='Visible'/></Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#0759c7'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
  var targets=NavigationKeys;
  var previewLabels=new Dictionary<string,TextBlock>();
  Action refreshNavigationCount=()=>{
   // Move hidden rows below visible ones so the preview keeps its full height and fixed footer.
   foreach(var target in targets.OrderBy(key=>previewLabels[key].Visibility==Visibility.Hidden)){
    var label=previewLabels[target];
    previewMenu.Children.Remove(label);
    previewMenu.Children.Add(label);
   }
   navigationCount=options.Children.OfType<CheckBox>().Count(item=>item.IsChecked==true);
   quote.Text=WalletCopy("已选 {0} 项",navigationCount);
   if(navigationCount>0){
    decimal total=navigationCount*9.90m;
    quote.Text+=" · "+WalletCopy("合计")+" ¥"+total.ToString("0.00",CultureInfo.InvariantCulture)+" ≈ "+ReferenceUsdt(total)+" USDT";
   }
   updateNavigation();refreshUsdt();
  };
  for(int i=0;i<OptionalPersonalNavigation.Length;i++){
   string key=OptionalPersonalNavigation[i];
   var option=new CheckBox{Content=Translate(key),Tag=targets[i],Template=optionFrame,Foreground=Ink("#18324f"),Margin=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center};
   var previewLabel=Text(Translate(key));previewMenu.Children.Add(previewLabel);previewLabels.Add(targets[i],previewLabel);
   RoutedEventHandler total=(sender,args)=>{
    if(applyingNavigationBaseline)return;
    if(option.IsChecked==true)previewState.Selected.Add((string)option.Tag);
    else previewState.Selected.Remove((string)option.Tag);
    previewLabel.Visibility=option.IsChecked==true?Visibility.Hidden:Visibility.Visible;
    refreshNavigationCount();
   };
   option.Checked+=total;option.Unchecked+=total;
   options.Children.Add(option);
  }
  options.Margin=new Thickness(-1,1,1,-1);
  hide.Children.Add(options);hide.Children.Add(quote);methods(hide,true);
  syncNavigationPreview=()=>{
   if(!panel.Children.Contains(choices))return;
   applyingNavigationBaseline=true;
   try{
    foreach(var option in options.Children.OfType<CheckBox>()){
     var key=(string)option.Tag;
     bool hidden=previewState.Hidden.Contains(key);
     option.IsChecked=!hidden&&previewState.Selected.Contains(key);
     option.IsEnabled=!hidden&&!confirmingNavigation;
     option.ToolTip=hidden?"已隐藏":null;
     previewLabels[key].Visibility=hidden||option.IsChecked==true?Visibility.Hidden:Visibility.Visible;
    }
   }finally{applyingNavigationBaseline=false;}
   refreshNavigationCount();
  };
  syncNavigationPreview();
  foreach(string name in new[]{PersonalizationPage,labels["eco"],labels["settings"]})previewBottom.Children.Add(Text(Translate(name)));
  foreach(var item in previewMenu.Children.OfType<TextBlock>().Concat(previewBottom.Children.OfType<TextBlock>())){item.Margin=new Thickness(4,6.5,4,6.5);item.Foreground=Ink("#18324f");}
  var titles=new[]{SettingsCopy("更换电脑版图标"),SettingsCopy("更换电脑版颜色"),SettingsCopy("隐藏左侧导航")};
  var customEntry=Btn(SettingsCopy("其他功能定制"),()=>ShowView(labels["assistant"]));
  customEntry.Margin=new Thickness(4,8,4,4);customEntry.Padding=new Thickness(12,5,12,5);
  customEntry.Foreground=Ink("#155bbc");customEntry.BorderBrush=Ink("#cadef6");
  Action<int> select=index=>{
   previewState.Tab=index;
   customEntry.Visibility=index==2?Visibility.Visible:Visibility.Collapsed;
   for(int j=0;j<titles.Length;j++){
    var button=(Button)tabs.Children[j];
    button.Background=j==index?Ink("#155bbc"):Brushes.White;button.Foreground=j==index?Brushes.White:Ink("#155bbc");
    choices.Children[j].Visibility=j==index?Visibility.Visible:Visibility.Collapsed;
   }
   refreshUsdt();
  };
  for(int i=0;i<titles.Length;i++){
   int index=i;var b=Btn(titles[i],()=>select(index));b.MinHeight=36;b.Padding=new Thickness(10,5,10,5);tabs.Children.Add(b);
  }
  select(Math.Max(0,Math.Min(previewState.Tab,titles.Length-1)));
  chooseCurrency(previewState.Foreign);

  var pricing=Text("");
  var messageStyle=new Style(typeof(TextBlock));
  var blank=new Trigger{Property=TextBlock.TextProperty,Value=""};blank.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));
  messageStyle.Triggers.Add(blank);pricing.Style=messageStyle;
  var confirm=Btn(SettingsCopy("核对报价"),()=>{});
  panel.Children.Add(pricing);
  var retryUsdt=Btn(SettingsCopy("重新核价"),()=>refreshUsdt());
  panel.Children.Add(retryUsdt);
  int quoteVersion=0;
  refreshUsdt=async()=>{
   int version=++quoteVersion;
   int tab=previewState.Tab;

   var unit=ReferenceUsdt(9.90m);
   foreach(var pair in currencyRows)pair[1].ToolTip="1 USDT = ¥6.75";
   unitPrice.Text=SettingsCopy("人民币 ¥9.90 / 项")+"    ≈ "+unit+" USDT / "+SettingsCopy("每项");
   foreach(var button in buyButtons)button.Content=foreign?SettingsCopy("查看报价"):SettingsCopy("购买");
   refreshIconPurchase();
   retryUsdt.Visibility=foreign?Visibility.Visible:Visibility.Collapsed;
   pricing.Text="";
   if(!foreign)return;
   int count=tab==2?navigationCount:1;
   var reference=SettingsCopy("参考价")+" "+ReferenceUsdt(9.90m*count)+" USDT · 1 USDT = ¥6.75。";
   pricing.Text=reference;
   var source=session;
   if(source==null){pricing.Text="请登录后核对 USDT 报价。";return;}
   var changes=tab==2?options.Children.OfType<CheckBox>().Where(item=>item.IsChecked==true)
    .Select(item=>new Dictionary<string,string>{{"kind","hide-navigation"},{"target",(string)item.Tag}}).ToArray():
    new[]{new Dictionary<string,string>{{"kind",tab==0?"desktop-icon":"desktop-color"}}};
   if(changes.Length==0){pricing.Text=SettingsCopy("请选择要隐藏的项目后核价。");return;}
   pricing.Text=reference+SettingsCopy("正在核对收银报价…");
   try{
    var result=await Task.Run(()=>source.QuotePersonalization(changes));
    if(version!=quoteVersion||session!=source||!panel.Children.Contains(pricing))return;
    VerifyPersonalizationQuote(result,changes);
    pricing.Text=reference+(ValidPersonalizationUsdt(result.usdtQuote)?
     WalletCopy("收银参考金额 {0} USDT，支付以订单锁价为准。",result.usdtQuote):SettingsCopy("尚未取得收银报价。"));
   }catch(CenterSession.Expired){
    if(version==quoteVersion&&session==source&&panel.Children.Contains(pricing))ForgetAccount();
   }catch(Exception){
    if(version==quoteVersion&&session==source&&panel.Children.Contains(pricing))
     pricing.Text=reference+SettingsCopy("暂未取得有效收银报价，请重新核价。");
   }
  };
  refreshUsdt();
  foreach(var buy in buyButtons)buy.Click+=(o,e)=>{
   if(!buy.IsEnabled||!confirm.IsEnabled)return;
   if(foreign){refreshUsdt();return;}
   CheckBox selected;purchases.TryGetValue(buy,out selected);
   foreach(var option in selections.Values)option.IsChecked=option==selected;
   confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  };
  RoutedEventHandler invalidate=(sender,args)=>{if(!foreign)pricing.Text="";};
  foreach(var field in selections.Values.Concat(options.Children.OfType<CheckBox>())){
   field.Checked+=invalidate;field.Unchecked+=invalidate;
  }
  confirm.Click+=async(sender,args)=>{
   var source=session;
   var changes=new List<Dictionary<string,string>>();
   foreach(var entry in selections.Where(item=>item.Value.IsChecked==true))
    changes.Add(new Dictionary<string,string>{{"kind",entry.Key}});
   if(changes.Count==0)foreach(var entry in options.Children.OfType<CheckBox>().Where(item=>item.IsChecked==true))
    changes.Add(new Dictionary<string,string>{{"kind","hide-navigation"},{"target",(string)entry.Tag}});
   if(changes.Count==0){pricing.Text=SettingsCopy("请选择要更换或隐藏的项目。");return;}
   StyleChoice selectedStyle=null;
   if(changes.Count==1&&changes[0]["kind"]=="desktop-icon"){
    if(!iconChoices.TryGetValue("desktop-icon",out selectedStyle)){
     pricing.Text=SettingsCopy("请先点击“选择本地图标”。");return;
    }
    if(!iconConfirmed){pricing.Text=SettingsCopy("请先确认图标预览。");return;}
   }
   if(source==null){pricing.Text=SettingsCopy("请登录后核对报价。");return;}
   int selectedColor=desktopPicker.SelectedIndex;
   int currentTab=previewState.Tab;
   var all=selections.Values.Concat(options.Children.OfType<CheckBox>()).ToArray();
   confirmingNavigation=true;
   foreach(var field in all)field.IsEnabled=false;
   foreach(var pair in currencyRows)foreach(var currency in pair)currency.IsEnabled=false;
   confirm.IsEnabled=false;
   try{
    var result=await Task.Run(()=>source.QuotePersonalization(changes));
    if(session!=source||!panel.Children.Contains(pricing))return;
    if(previewState.Tab!=currentTab)return;
    VerifyPersonalizationQuote(result,changes);
    if(!foreign&&selectedStyle!=null){
     StyleChoice currentIcon;
     if(!iconConfirmed||!iconChoices.TryGetValue("desktop-icon",out currentIcon)||currentIcon!=selectedStyle){
      pricing.Text="图标选择已变化，请重新确认预览。";return;
     }
     await OpenStyleCheckout(source,selectedStyle,pricing);
     return;
    }
    if(!foreign&&changes.Count==1&&changes[0]["kind"]=="desktop-color"){
     if(selectedColor<=0){pricing.Text=SettingsCopy("恢复原版免费。");return;}
     var color=PaletteKeys[selectedColor];
     var paletteState=await Task.Run(()=>source.NavigationOrder(new{op="appearance_state"},true));
     if(session!=source||!panel.Children.Contains(pricing)||previewState.Tab!=currentTab||
        desktopPicker.SelectedIndex!=selectedColor)return;
     if(paletteState.color==color||paletteState.history.Any(x=>x.color==color)){
      ApplyAppearance(source,paletteState);UseDesktopPalette(color);pricing.Text="已在本机应用已购配色。";return;
     }
     var id=Guid.NewGuid().ToString("N");
     var prepared=await Task.Run(()=>source.NavigationOrder(new{op="appearance_prepare",request_id=id,paletteState.settingsVersion,color},true));
     if(session!=source||!panel.Children.Contains(pricing)||previewState.Tab!=currentTab||
        desktopPicker.SelectedIndex!=selectedColor)return;
     VerifyNavigationOrder(prepared,new[]{color},null);
     navigationOrders[prepared.reference]=prepared;
     ShowNavigationOrder(source,prepared,new[]{color});return;
    }
    if(!foreign&&changes.All(x=>x["kind"]=="hide-navigation")){
     var names=changes.Select(x=>x["target"]).ToArray();
     var state=await Task.Run(()=>source.NavigationOrder(new{op="navigation_state"}));
     if(session!=source||!panel.Children.Contains(pricing)||previewState.Tab!=currentTab)return;
     ApplyPersonalNavigation(source,state);
     if(names.Any(state.hiddenTargets.Contains)){pricing.Text="所选导航项已隐藏，请重新选择。";return;}
     var request=Guid.NewGuid().ToString("N");
     var prepared=await Task.Run(()=>source.NavigationOrder(new{op="navigation_prepare",request_id=request,state.settingsVersion,changes}));
     if(session!=source||!panel.Children.Contains(pricing)||previewState.Tab!=currentTab)return;
     VerifyNavigationOrder(prepared,names,null);
     navigationOrders[prepared.reference]=prepared;
     ShowNavigationOrder(source,prepared,names);return;
    }
   }catch(CenterSession.Expired){if(session==source)ForgetAccount();
   }catch(Exception){
    if(session==source&&panel.Children.Contains(pricing)&&previewState.Tab==currentTab)
     pricing.Text="未取得后台报价，请重试。";
   }finally{
    confirmingNavigation=false;
    foreach(var field in all)field.IsEnabled=!previewState.Hidden.Contains(field.Tag as string);
    foreach(var pair in currencyRows)foreach(var currency in pair)currency.IsEnabled=true;
    confirm.IsEnabled=true;
   }
  };
  panel.Children.Add(customEntry);
 }

 static bool ValidPersonalizationUsdt(string amount){
  decimal value;
  return !String.IsNullOrEmpty(amount)&&System.Text.RegularExpressions.Regex.IsMatch(amount,@"\A[0-9]{1,9}\.[0-9]{2}\z")&&
   Decimal.TryParse(amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value)&&value>0;
 }
 static void VerifyPersonalizationQuote(CenterSession.PersonalizationQuote result,IList<Dictionary<string,string>> changes){
  if(result==null||result.currency!="CNY"||result.lines==null||result.lines.Length!=changes.Count||
    result.lines.Any(line=>line==null||line.amountFen!=990)||result.totalFen!=result.lines.Sum(line=>line.amountFen))
   throw new InvalidDataException();
  for(int i=0;i<changes.Count;i++){
   string target;
   changes[i].TryGetValue("target",out target);
   if(result.lines[i].kind!=changes[i]["kind"]||result.lines[i].target!=target)throw new InvalidDataException();
  }
 }

 void ScaleSettingsPage(){
  bool settingsPage=currentView==labels["settings"];
  double clientWidth=layers.ActualWidth>0?layers.ActualWidth:Math.Max(MinWidth,ActualWidth);
  double chromeScale=session!=null&&settingsPage?Math.Min(1,clientWidth/1260):1;
  double factor=session!=null&&settingsPage?Math.Min(1,Math.Max(MinWidth,ActualWidth)/1260):1;
  var scale=factor==1?Transform.Identity:new ScaleTransform(factor,factor);
  panel.LayoutTransform=scale;
  workspaceHeader.LayoutTransform=chromeScale==1?Transform.Identity:new ScaleTransform(chromeScale,chromeScale);
  if(navigationRail!=null){
   double railScale=IsCompactLandingOrbit()?layers.ActualWidth*.16/203:chromeScale;
   if(Math.Abs(navigationRail.LayoutTransform.Value.M11-railScale)>.001)
    navigationRail.LayoutTransform=railScale==1?Transform.Identity:new ScaleTransform(railScale,railScale);
  }
  if(settingsPage){
   double railWidth=((DockPanel)navigationRail.Child).Width+navigationRail.BorderThickness.Right;
   double pageTop=23*chromeScale-11*(1-chromeScale);
   double linksTop=17.4+7.8*(1-chromeScale);
   scroll.Padding=new Thickness(23*factor-14*(1-factor)+railWidth*(factor-chromeScale),pageTop,22*factor-5*(1-factor),20);
   panel.Resources["SettingsLegalMargin"]=new Thickness(.8,(linksTop-pageTop)/factor,1.2,-5*(1-chromeScale));
   panel.Resources["BackupTargetWidth"]=154d/factor;
   panel.Resources["BackupTargetHeight"]=19d/factor;
   panel.Resources["BackupTargetFontSize"]=13d/factor;
   // Keep the selected value inset independent of the surrounding settings scale.
   panel.Resources["BackupTargetMargin"]=new Thickness(1/factor,0,-.8,0);
   panel.Resources["BackupChoiceTransform"]=new MatrixTransform(1.027,0,0,1,8/factor-12,0);
   // Keep the legal links at their original reading size inside the scaled settings panel.
   var linksTransform=new TransformGroup();
   linksTransform.Children.Add(new ScaleTransform(1/factor,1/factor));
   linksTransform.Children.Add(new TranslateTransform(0,10-14*(1-factor)));
   panel.Resources["SettingsLegalTransform"]=linksTransform;
  }
 }
#if UNIFIED
 internal Func<string,bool> UnifiedViewRequest;
#endif
 void ShowView(string n){RenderView(n,()=>Task.Run(()=>ReadCatalog()),null);}
 void RenderView(string n,Func<Task<Catalog>> readCatalog,Func<Task<MarketResponse>> browse){
  RenderViewCore(n,readCatalog,browse,false);
 }
 void RenderViewCore(string n,Func<Task<Catalog>> readCatalog,Func<Task<MarketResponse>> browse,bool showMyTasks,bool showCart=false){
  if(!SaveNote())return;
#if UNIFIED
  if(session!=null&&UnifiedViewRequest!=null&&UnifiedViewRequest(n))return;
#endif
  refreshColorHistory=null;refreshStylePanels=null;
  if(useStandaloneLogin&&session==null){ShowLogin();return;}
  if(Content!=layers)Content=layers;
 legalFooter.Visibility=Visibility.Collapsed;loginTools.Visibility=Visibility.Collapsed;
 projectCaption.FontSize=13;
 languages.Margin=new Thickness(7,0,15,0);
 double headerGap=words[0]=="zh-hant"?14.5:2;
 foreach(string key in new[]{labels["wallet"],labels["benefits"]})links[key].Margin=new Thickness(headerGap,0,headerGap,0);
 projectCaption.Margin=new Thickness(0,12,0,2);accountButton.Template=SoftButton;
 accountButton.BorderThickness=new Thickness(0);accountButton.Padding=new Thickness(6,3,6,3);
 bottomMenu.Background=Brushes.Transparent;bottomMenu.Margin=new Thickness(8,4,8,6);
 foreach(Button b in bottomMenu.Children){
  ((StackPanel)b.Content).Children[0].Visibility=Visibility.Collapsed;
  ((TextBlock)((StackPanel)b.Content).Children[1]).FontSize=NativeBody;
  b.Height=b.MinHeight=28;
 }
  if(session!=null)accountButton.Content=string.IsNullOrWhiteSpace(session.Label)?"账号":session.Label;
  marketGeneration++;
  ClearWalletRecords();
 feedbackPane=null;
 currentView=n;personalTasks=null;dispatchExpiry=0;workHome=null;landingOrbit=null;workExpiry=0;packEstimate=null;summaryText=null;walletEcvText=null;storedText=null;packText=null;connections=null;applicationsPanel=null;appExpiry=0;syncNavigationPreview=null;
 LeaveFeature();
 SetFrameSelection(n,null);
 panel.Children.Clear();scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.ScrollToTop();var heading=Text(Translate(n=="玄钧AI新服务包"?"服务包":n),27,true);heading.Margin=new Thickness(6,4,0,14);
 ScaleSettingsPage();
 panel.Children.Add(heading);
 if(n=="任务调度中心"||n==labels["eco"]||n==PersonalizationPage||n=="功能超市"||n=="任务协作")heading.Visibility=Visibility.Collapsed;
 if(n=="经营助手"){
  heading.Visibility=Visibility.Collapsed;
  // The previous page may have left the scroll host at its own insets.
  scroll.Padding=new Thickness(26,18,26,20);
 }
 if(n=="桌面工具"){heading.Margin=new Thickness(3,4,0,7);scroll.Padding=new Thickness(23,18,26,20);}
 if(n==labels["benefits"]){heading.Margin=new Thickness(4,4,0,4);scroll.Padding=new Thickness(22,18,24,20);}
 if(n=="任务调度中心")scroll.Padding=new Thickness(20,4,7,4);
 if(n==PersonalizationPage)scroll.Padding=new Thickness(24,18,24,0);
 if(n=="功能超市"){
  scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
  scroll.Padding=new Thickness(24,18,7,0);
 }
 if(n==labels["wallet"]){
  scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
  scroll.Padding=new Thickness(21,15,23,0);
 }
 if(n=="玄钧AI新服务包")scroll.Padding=new Thickness(23,14,26,20);
 if(session!=null&&(n=="工作台"||n==labels["wallet"]||n==labels["settings"]||n=="我的应用"&&SourceReady(session.Applications,"projects")&&featureButtons.Count==0))heading.Visibility=Visibility.Collapsed;
 if(n=="工作台"){
 if(session==null)AccountSettings();
 else WorkHome();
 }else if(n=="玄钧AI新服务包"){ServicePack();
 }else if(n==labels["wallet"]){
 Summary();
 var unknown=WalletCopy(session==null?"登录后查看本人账本":"暂未取得本人账本");
 var currencyHint=SizedText(WalletCopy("按实际持有币种列示"),12,false);
 currencyHint.Margin=new Thickness(5,2,0,0);panel.Children.Add(currencyHint);
 var funds=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};panel.Children.Add(funds);
 var gift=MoneyTile(funds,"抵扣券",unknown,"🎁");
 if(session!=null){
  var info=(StackPanel)gift.Child;
  var card=(Panel)summaryText.Parent;int at=card.Children.IndexOf(summaryText);
  card.Children.Remove(summaryText);
  var hint=Text(ShowUnifiedWalletEcv?WalletEcvText():WalletCopy("查看账户权益"));
  hint.Margin=new Thickness(1,-2,4,10);hint.FontSize=12.7;card.Children.Insert(at,hint);
  if(ShowUnifiedWalletEcv)walletEcvText=hint;
  info.Children.RemoveAt(1);info.Children.Add(summaryText);
 }
 var packages=MoneyTile(funds,"服务包权益及余额",PackText(),"🎟");
 packText=(TextBlock)((StackPanel)packages.Child).Children[1];RenderPackBalance();
 var balances=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};panel.Children.Add(balances);
 var stored=MoneyTile(balances,"储值余额",StoredText(),"💳");
 storedText=(TextBlock)((StackPanel)stored.Child).Children[1];
 WalletAmountStyle(storedText);
 var earnings=MoneyTile(balances,"收入余额",unknown,"🪙");
 WalletLinks(gift,packages,stored,earnings);
 }else if(n==labels["eco"]){
 ShowReferralPage();
 }else if(n==labels["benefits"]){
 var couponTerms=Card(WalletCopy("新人抵扣券"),WalletCopy("有效期 90 天。到期、成功抵扣 5 笔或金额用完，任一条件先到即失效。"));
 BenefitCardStyle(couponTerms);
 couponTerms.MaxWidth=440;couponTerms.HorizontalAlignment=HorizontalAlignment.Left;
 Summary();
 }else if(n==PersonalizationPage){ShowPersonalization();
 }else if(n==labels["settings"]){
#if UNIFIED
 AccountSettings();
#else
 var legal=LegalLinks();legal.RenderTransformOrigin=new Point(.5,.5);
 legal.SetResourceReference(MarginProperty,"SettingsLegalMargin");
 legal.SetResourceReference(RenderTransformProperty,"SettingsLegalTransform");
 panel.Children.Add(legal);AccountSettings();
#endif
 if(session!=null){
  connections=new StackPanel();panel.Children.Add(connections);
  DrawConnections(session.Settings,featureButtons.Keys.ToArray());
  FeedbackPanel();
 }
#if UNIFIED
 var legal=LegalLinks();
 legal.RenderTransformOrigin=new Point(.5,.5);
 legal.Margin=new Thickness(5,16,5,8);
 legal.SetResourceReference(RenderTransformProperty,"SettingsLegalTransform");
 panel.Children.Add(legal);
 panel.Children.Add(SettingsVersionLabel());
#endif
 }else if(n=="功能超市"){Shop(readCatalog,showCart);}
 else if(n=="任务协作"){Collaboration(browse);}
 else if(n=="我的应用"){
 if(session!=null&&HasOperations()){
  heading.Text=Translate("工作台");heading.FontSize=18;heading.Margin=new Thickness(4,5,0,7);panel.Children.Add(Text("运营数据",16,true));WorkHome();
 }else{
 ProjectOverview();
 if(session==null)AccountSettings();else ApplicationList();
 if(session==null||featureButtons.Count>0)panel.Children.Add(Btn(DesktopDateToolLabel(),()=>ShowView("桌面工具")));
 if(session==null||featureButtons.Count>0||picked.Count>0)panel.Children.Add(Primary("查看选配清单",()=>ShowView("功能超市")));
 }
 }
#if UNIFIED
 else if(n==GeoTrialView){DrawGeoTrial();}
#endif
 else if(n=="桌面工具"){Dates();}
 else if(n=="任务调度中心"){DispatchTabs(showMyTasks);}
 else if(n=="经营助手"){
 var actions=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(0,4,19,0)};
 panel.Children.Add(actions);
 Action<string,string,Action> addAction=(title,status,click)=>{
  var body=new StackPanel();
  var captionText=SizedText(Translate(title),NativeSection,true);
  body.Children.Add(captionText);
  if(!String.IsNullOrEmpty(status))body.Children.Add(Text(Translate(status)));
  var entry=Btn("",click);entry.Template=OperationsCardButton;
  entry.Content=body;entry.HorizontalAlignment=HorizontalAlignment.Stretch;
  entry.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  entry.Padding=new Thickness(15,14,15,14);entry.MinHeight=90;
  entry.Margin=new Thickness(0,actions.Children.Count==0?0:10,0,0);
  entry.BorderThickness=new Thickness(0);
  System.Windows.Automation.AutomationProperties.SetName(entry,captionText.Text);
  if(!String.IsNullOrEmpty(status))System.Windows.Automation.AutomationProperties.SetHelpText(entry,Translate(status));
  actions.Children.Add(entry);
 };
 var workspace=session==null?null:session.Applications;
 var dispatch=workspace==null?null:workspace.dispatch;
 addAction("客户跟进",CustomerFollowupStatus(workspace),ShowCustomerFollowup);
 addAction("订单任务",session==null?"请先登录":dispatch==null||dispatch.isExample||dispatch.expires<=Now()||
  dispatch.tasks==null||dispatch.agents==null?"暂未取得调度记录":null,OpenMyDispatchTasks);
 }
 else if(n==labels["assistant"]){panel.Children.Clear();ChatView();}
 }
 void OpenMyDispatchTasks(){
  RenderViewCore("任务调度中心",()=>Task.Run(()=>ReadCatalog()),null,true);
 }
 string CustomerFollowupStatus(CenterSession.ProjectList workspace){
  if(session==null)return "请先登录";
#if UNIFIED
  if(account!=null){
   var org=account.org;
   if(!HasUnifiedMember(account)||!UnifiedGrant(org,account.grantRevision))
    return EnterpriseAccountText("当前企业或项目授权已变更。");
   if(unifiedRoomErrors.Contains(org)||unifiedProjectDenied.Contains(org))
    return EnterpriseAccountText("项目读取失败，请重试");
   EnterpriseClient.Item[] projects;
   if(!unifiedProjects.TryGetValue(org,out projects))return EnterpriseAccountText("正在读取项目…");
   return projects.Length==0?EnterpriseAccountText("当前没有项目"):WalletCopy("项目")+" · "+projects.Length;
  }
#endif
  if(!SourceReady(workspace,"projects")||workspace.projects==null)return ProjectOverviewText(projectHint);
  if(workspace.projects.Length==0)return "暂无获授权的客户跟进项目";
  if(featureButtons.Keys.Any(f=>f.Id=="customer-consulting-followup"&&authorized!=null&&authorized(f)))return null;
  return "项目已读取，暂未取得客户跟进功能。";
 }
 void ShowCustomerFollowup(){
  var owner=session;
  var epoch=generation;
  Func<Feature,bool> allowed=feature=>owner!=null&&session==owner&&generation==epoch&&
#if UNIFIED
   account==null&&
#endif
   currentView=="经营助手"&&featureButtons.ContainsKey(feature)&&authorized!=null&&authorized(feature);
  var entries=featureButtons.Keys.Where(feature=>feature.Id=="customer-consulting-followup"&&allowed(feature)).ToArray();
  Action<Feature> enter=feature=>{
   if(!allowed(feature))return;
   OpenFeature(feature);
   if(active==feature)panel.Children.Insert(0,Btn(Translate("返回经营助手"),()=>ShowView("经营助手")));
  };
  if(entries.Length==1){enter(entries[0]);return;}
  panel.Children.Clear();scroll.ScrollToTop();
  panel.Children.Add(Btn(Translate("返回经营助手"),()=>ShowView("经营助手")));
  var title=Text(Translate("客户跟进"),21,true);
  title.Margin=new Thickness(4,8,4,6);panel.Children.Add(title);
  if(entries.Length==0){
   var workspace=owner==null?null:owner.Applications;
   var status=Text(Translate(CustomerFollowupStatus(workspace)));
   panel.Children.Add(status);
#if UNIFIED
   // Personal feature grants never authorize an enterprise project.
   if(account!=null){
    var member=account;
    var org=member.org;
    var revision=member.grantRevision;
    Func<bool> current=()=>session==owner&&currentView=="经营助手"&&panel.Children.Contains(status)&&
     SameMember(account,member)&&HasUnifiedMember(member)&&UnifiedGrant(org,revision);
    Action<string> render=changed=>{
     if(changed!=org||!panel.Children.Contains(status))return;
     status.Text=current()?Translate(CustomerFollowupStatus(null)):EnterpriseAccountText("当前企业或项目授权已变更。");
    };
    status.Loaded+=(s,e)=>{
     if(!current())return;
     refreshEnterpriseProjectSettings=render;
     render(org);
     if(!unifiedProjects.ContainsKey(org)&&!unifiedRoomErrors.Contains(org)&&!unifiedProjectDenied.Contains(org))
      RefreshUnifiedCompanyRooms(org);
    };
    status.Unloaded+=(s,e)=>{if(refreshEnterpriseProjectSettings==render)refreshEnterpriseProjectSettings=null;};
    panel.Children.Add(Btn(Translate("刷新客户跟进项目"),()=>{
     if(!current())return;
     status.Text=EnterpriseAccountText("正在读取项目…");
     RefreshUnifiedCompanyRooms(org);
    }));
    panel.Children.Add(Btn(WalletCopy("我的应用"),async()=>{
     if(current())await OpenUnifiedBusiness("我的应用",EnterpriseMyApplications);
    }));
    return;
   }
#endif
   // The entitlement catalogue and a runnable feature are different grants.
   // Keep the paid project on its existing verification path, never open a notes
   // editor as a substitute for a missing customer-followup function.
#if UNIFIED
   if(owner!=null&&SourceReady(workspace,"purchases")&&workspace.purchases!=null&&
      workspace.purchases.Any(x=>x!=null&&x.key=="customer-consulting-followup"&&
       (x.kind=="system"||x.kind=="module")&&x.expires>Now()&&x.expires<253401000000L)){
    panel.Children.Add(Btn(Translate("我的应用"),()=>{
     if(session==owner&&account==null&&currentView=="经营助手"&&panel.Children.Contains(status))
      ShowView("我的应用");
    }));
   }
#endif
   if(owner!=null){
    Button retry=null;
    retry=Btn(Translate("刷新客户跟进项目"),async()=>{
     if(session!=owner||generation!=epoch||currentView!="经营助手"||!panel.Children.Contains(retry))return;
     retry.IsEnabled=false;
     try{await RefreshAccount();}
     finally{
      if(session==owner&&currentView=="经营助手"&&panel.Children.Contains(retry))ShowCustomerFollowup();
     }
    });
    panel.Children.Add(retry);
   }
   return;
  }
  foreach(var feature in entries)panel.Children.Add(Btn(feature.Title,()=>enter(feature)));
 }
 static void CardAction(Border card,Button button){
  var body=card.Child;card.Child=null;
  var row=new DockPanel();Add(row,button,Dock.Right);row.Children.Add(body);card.Child=row;
 }
 sealed class Catalog {public int revision{get;set;} public Offer[] items{get;set;}}
 sealed class Offer {public string key{get;set;} public bool listed{get;set;} public Dictionary<string,string> prices{get;set;} public string billingMode{get;set;}
  public bool checkoutEnabled{get;set;} public string checkoutPath{get;set;} public string paymentMode{get;set;}
  public string sku{get;set;} public string provider{get;set;}
 }
 static Catalog ReadCatalog(){
 var req=(HttpWebRequest)WebRequest.Create("https://xuanjunai.xin/api/public/saas/catalog/v1");
 req.UserAgent="XuanjunDesktop/1.0";req.KeepAlive=false;req.AllowAutoRedirect=false;req.Timeout=10000;req.ReadWriteTimeout=10000;
 using(var res=(HttpWebResponse)req.GetResponse()){
 if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>500000)throw new InvalidDataException();
 using(var reader=new StreamReader(res.GetResponseStream())){
 var buffer=new char[500001];int length=reader.ReadBlock(buffer,0,buffer.Length);
 if(length>=buffer.Length)throw new InvalidDataException();
 var doc=new JavaScriptSerializer().Deserialize<Catalog>(new string(buffer,0,length));
 if(doc.items==null||doc.revision<0||doc.items.Any(i=>String.IsNullOrEmpty(i.key))||doc.items.Select(i=>i.key).Distinct().Count()!=doc.items.Length)throw new InvalidDataException();
 return doc;
 }}}
 string Price(Offer o,string unit){
 if(o.prices==null)return words[18];
 Func<string,string> money=code=>{
  string amount;
  if(!o.prices.TryGetValue(code,out amount)||amount==null)return words[18];
  if(!System.Text.RegularExpressions.Regex.IsMatch(amount,code=="CNY"?@"\A[0-9]{1,12}(?:\.[0-9]{1,2})?\z":@"\A[0-9]{1,12}(?:\.[0-9]{1,6})?\z"))throw new InvalidDataException();
  return amount;
 };
 return "CNY "+money("CNY")+" · USDT "+money("USDT")+" / "+unit;
 }
 int revision=-1;
#if UNIFIED
 static readonly DesktopLocaleCatalog saasLocales=new DesktopLocaleCatalog(Read("saas.locales"));
#endif
 string SaasCopy(string key){
#if UNIFIED
  string localized;
  if(words!=null&&saasLocales.TryResolve(words[0],key,out localized))return localized;
#endif
  return Translate(key);
 }
 string[] ServiceUsageNotes(string[] row){
#if !UNIFIED
  if(words[0]=="nl"&&row[0]=="patent-research")return new[]{
   "Resultaat · Conceptaanvraag ter beoordeling",
   "Voorwaarden · Desktopwerkruimte, openbare documenten en technische kenmerken die de gebruiker aanlevert",
   "Alleen aangewezen accounts komen in aanmerking. Aantal en geldigheidsduur staan bij uw voordelen. Gebruik wordt per aanvraag berekend. Voor overige aanvragen gelden afzonderlijk te bevestigen kosten."
  };
  if(words[0]=="nl"&&row[0]=="geo")return new[]{
   "Resultaat · Plan voor merkoptimalisatie en controlelijst voor hertests",
   "Voorwaarden · Het websiteproject moet aan uw account zijn gekoppeld. Projecttoegang en voldoende gebruikstegoed zijn vereist. Productinformatie en de demo zijn openbaar. Toegang tot de werkruimte en zoekfuncties wordt per project gecontroleerd. Indexering, rangschikking en citaten zijn niet gegarandeerd.",
   "Alleen aangewezen accounts komen in aanmerking. Aantal en geldigheidsduur staan bij uw voordelen. Voor gekoppelde merken is alleen de eerste maand inbegrepen. Vanaf de tweede maand geldt het gewone maandtarief. Voor andere merken geldt dit tarief vanaf de eerste maand."
  };
#endif
  string[] notes;
  switch(row[0]){
   case "patent-research":notes=new[]{"交付成果 · 待审申请稿","接入条件 · 桌面工作区、用户提供的公开文献和技术特征","仅指定账号可获赠。数量和有效期见本人权益。 按件使用，未覆盖的申请另行确认费用。"};break;
   case "geo":notes=new[]{"交付成果 · 品牌优化稿与复测清单","接入条件 · 官网项目归属、项目授权和调用额度 公开介绍和演示可查看。工作台及实际搜索按项目核验，不保证收录、排名或引用。","仅指定账号可获赠。数量和有效期见本人权益。 绑定品牌仅首月获赠。次月按正常月价续订，未覆盖品牌从首月计费。"};break;
   case "customer-consulting-followup":notes=new[]{"交付成果 · 咨询摘要与跟进任务","接入条件 · 模型和消息渠道按调用计费"};break;
   case "approval-task-routing":notes=new[]{"交付成果 · 审批与分派记录","接入条件 · 外部通知按调用计费"};break;
   case "periodic-report-alerts":notes=new[]{"交付成果 · 异常报表","接入条件 · 外部通知和 AI 摘要另计"};break;
   case "content-planning-review":notes=new[]{"交付成果 · 内容排期表","接入条件 · 排期需人审，发布权限另核"};break;
   case "meeting":notes=new[]{"交付成果 · 分段逐字稿","接入条件 · 已授权的录音、支持时间戳的转写服务 语言、音质和转写效果须以实际录音验证。第三方调用条件另核。"};break;
   case "document-dates":notes=new[]{"交付成果 · 字段与日期校验结果","接入条件 · 授权图片样本、日期字段和有效期规则 两项可组合询价。字段映射与识别准确度需用样本验证，不能代替审批。"};break;
   default:return new[]{row[3]};
  }
#if UNIFIED
  return notes.Select(SaasCopy).ToArray();
#else
  return notes;
#endif
 }
 void ShowServiceUsage(Button origin,string title,string offerText,string[] notes,Button choice){
  if(closeAccountDialog!=null||layers.Children.Count==0||!layers.Children[0].IsEnabled)return;
  var body=new StackPanel();
  var shade=new Border{Name="ServiceUsageOverlay",Background=Ink("#19000000")};
  var frame=new Border{Background=Brushes.White,BorderBrush=Ink("#cadef6"),BorderThickness=new Thickness(1),
   Padding=new Thickness(20),CornerRadius=new CornerRadius(12),VerticalAlignment=VerticalAlignment.Center,
   Child=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
  shade.Child=frame;
  shade.SizeChanged+=(s,e)=>{frame.Width=Math.Min(540,shade.ActualWidth*.85);frame.MaxHeight=shade.ActualHeight*.75;};
  var heading=new DockPanel();
  var cross=Btn("×",DismissAccountDialog);
  cross.Name="DismissServiceUsage";
  cross.ToolTip=words[0]=="nl"?"Sluiten":SaasCopy("关闭");
  System.Windows.Automation.AutomationProperties.SetName(cross,(string)cross.ToolTip);
  Add(heading,cross,Dock.Right);
  var caption=SizedText(title+" · "+SaasCopy("使用与费用"),16,true);
  caption.TextWrapping=TextWrapping.Wrap;
  heading.Children.Add(caption);
  body.Children.Add(heading);
  var offerLine=SizedText(offerText,14,true);
  offerLine.Name="ServiceUsagePrice";
  body.Children.Add(offerLine);
  foreach(var note in notes){
   var line=SizedText(note,14,false);line.TextWrapping=TextWrapping.Wrap;
   body.Children.Add(line);
  }
  if(choice!=null)body.Children.Add(choice);
  var dismiss=Btn((string)cross.ToolTip,DismissAccountDialog);
  dismiss.Name="CloseServiceUsage";dismiss.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(dismiss);
  var previous=layers.Children[0];
  var previousOffset=scroll.VerticalOffset;
  // The detail overlay can open before a child receives keyboard focus.
  KeyEventHandler dismissUsage=(s,e)=>{
   if(e.Key!=Key.Escape||!shade.IsVisible)return;
   e.Handled=true;
   DismissAccountDialog();
  };
  closeAccountDialog=()=>{
   PreviewKeyDown-=dismissUsage;
   if(choice!=null)body.Children.Remove(choice);
   layers.Children.Remove(shade);previous.IsEnabled=true;closeAccountDialog=null;
   if(origin.IsVisible&&origin.IsEnabled){
    origin.Focus();
    scroll.ScrollToVerticalOffset(previousOffset);
   }
  };
  KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
  PreviewKeyDown+=dismissUsage;
  shade.Loaded+=(s,e)=>{if(IsActive&&shade.IsVisible&&!shade.IsKeyboardFocusWithin)cross.Focus();};
  shade.MouseLeftButtonDown+=(s,e)=>{
   if(!ReferenceEquals(e.OriginalSource,shade))return;
   e.Handled=true;
   DismissAccountDialog();
  };
  previous.IsEnabled=false;layers.Children.Add(shade);
 }
 void Shop(Func<Task<Catalog>> readCatalog,bool showCart){
 var offers=new Dictionary<string,string>();var productRows=products;
 var quoteable=new Dictionary<string,decimal>(StringComparer.Ordinal);
 var checkoutOffers=new HashSet<string>(StringComparer.Ordinal);
 var state=Text(SaasCopy("正在核对官网目录…"));
 panel.Children.Add(state);
 var tools=new WrapPanel{Margin=new Thickness(0,-2,0,3)};panel.Children.Add(tools);
 var contents=new StackPanel{Visibility=showCart?Visibility.Visible:Visibility.Collapsed};panel.Children.Add(contents);
 contents.Name="SaasCartContents";
 var selectors=new Dictionary<string,Action>(StringComparer.Ordinal);
 var cart=Btn("",()=>{contents.Visibility=contents.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;});
 cart.Name="SaasCart";
 tools.Children.Add(cart);
 var buy=Primary(SaasCopy("核对报价"),()=>{});buy.Name="PurchaseCart";tools.Children.Add(buy);
 bool pricing=false;
 Action total=null;
 buy.Click+=async(s,e)=>{
  if(pricing||!panel.Children.Contains(state)||!buy.IsEnabled||picked.Count==0||!picked.All(quoteable.ContainsKey))return;
  pricing=true;
  buy.IsEnabled=false;
  try{await PrepareWalletOrder(picked.OrderBy(k=>k,StringComparer.Ordinal).Select(k=>new WalletItem{key=k,units=1}).ToArray());}
  finally{pricing=false;if(panel.Children.Contains(state))total();}
 };
 total=()=>{
  cart.Content=words[16]+" · "+picked.Count;
  cart.Visibility=Visibility.Visible;
  buy.Visibility=picked.Count>0?Visibility.Visible:Visibility.Collapsed;
  contents.Children.Clear();
  bool hasSubtotal=picked.Count>0&&picked.All(quoteable.ContainsKey);
  if(picked.Count==0)contents.Children.Add(Text(SaasCopy("尚未选配")));
  foreach(var row in productRows.Where(x=>picked.Contains(x[0]))){
   var line=new WrapPanel();
   line.Children.Add(Text(row[1]+" × 1 · "+(offers.ContainsKey(row[0])?offers[row[0]]:words[18])));
   if(quoteable.ContainsKey(row[0])&&!checkoutOffers.Contains(row[0]))
    line.Children.Add(Text(WalletCopy("该报价暂不支持储值结算。")));
   var remove=Btn(SaasCopy("移除"),()=>{
    if(pricing)return;
    picked.Remove(row[0]);
    Action refreshChoice;
    if(selectors.TryGetValue(row[0],out refreshChoice))refreshChoice();
    total();
   });
   System.Windows.Automation.AutomationProperties.SetName(remove,SaasCopy("移除")+" "+row[1]);
   line.Children.Add(remove);
   contents.Children.Add(line);
  }
  if(hasSubtotal){
   var subtotal=Text(words[16]+" · ≈ CNY "+picked.Sum(key=>quoteable[key]).ToString("F2",CultureInfo.InvariantCulture));
   subtotal.Name="SaasCartSubtotal";contents.Children.Add(subtotal);
  }
  buy.IsEnabled=!pricing&&session!=null&&hasSubtotal;
#if UNIFIED
  if(account!=null){buy.IsEnabled=false;buy.ToolTip=WalletCopy("通用版 · 个人订单 · 付款方为本人");return;}
#endif
  buy.ToolTip=session==null?SaasCopy("请先登录"):picked.Count==0?SaasCopy("请先选择商品"):!buy.IsEnabled?SaasCopy("所选商品中有暂未定价的项目"):SaasCopy("前往钱包核对报价");
 };total();
 var search=new TextBox{Template=RoundedInput,BorderBrush=Ink("#bfd4f5"),Width=288,Padding=new Thickness(8),Margin=new Thickness(1,4,4,4),ToolTip=words[14],MinHeight=34};
 var searchBox=new Grid();searchBox.Children.Add(search);
 var placeholder=Text(words[14]);placeholder.IsHitTestVisible=false;placeholder.Margin=new Thickness(9,0,4,0);
 placeholder.VerticalAlignment=VerticalAlignment.Center;searchBox.Children.Add(placeholder);
 search.TextChanged+=(o,e)=>placeholder.Visibility=search.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
 var categories=new ComboBox{Template=WhiteChoice,MinWidth=108,Height=34,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(1,4,4,4)};
 categories.Items.Add(SaasCopy("全部分类"));
 foreach(var type in productRows.Select(x=>x[2]).Distinct())categories.Items.Add(type);
 categories.SelectedIndex=0;
 System.Windows.Automation.AutomationProperties.SetName(categories,SaasCopy("分类"));
 categories.Loaded+=(s,e)=>{
  var label=new TextBlock{
   FontFamily=categories.FontFamily,FontSize=categories.FontSize,FontStyle=categories.FontStyle,
   FontWeight=categories.FontWeight,FontStretch=categories.FontStretch,Language=categories.Language,
   FlowDirection=categories.FlowDirection
  };
  double widest=0;
  foreach(string name in categories.Items){
   label.Text=name;
   label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   widest=Math.Max(widest,label.DesiredSize.Width);
  }
  // Leave room for the selector's border, horizontal padding and chevron.
  categories.Width=Math.Max(categories.MinWidth,Math.Ceiling(widest)+30);
 };
 tools.Children.Insert(0,searchBox);tools.Children.Insert(0,Text(SaasCopy("搜索")));tools.Children.Insert(0,categories);tools.Children.Insert(0,Text(SaasCopy("分类")));
 foreach(var caption in tools.Children.OfType<TextBlock>())caption.VerticalAlignment=VerticalAlignment.Center;
 // Keep the trailing space at the end of the catalogue, not over each viewport.
 var items=new WrapPanel{Margin=new Thickness(-2.5,0,.5,20)};panel.Children.Add(items);
 items.SizeChanged+=(o,e)=>{
  bool paired=items.ActualWidth>=767;
  double width=items.ActualWidth/(paired?2:1);
  if(width>0&&width!=items.ItemWidth)items.ItemWidth=width;
 };
 Action draw=()=>{items.Children.Clear();selectors.Clear();foreach(var r in productRows){
 if(categories.SelectedIndex>0&&r[2]!=(string)categories.SelectedItem)continue;
 if((r[1]+r[2]+r[3]).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
 if(!offers.ContainsKey(r[0]))continue;
 var card=Card(r[1],r[3],items);card.Padding=new Thickness(18,20,18,r[0]=="geo"?20:15);
 card.Margin=new Thickness(6);
 card.VerticalAlignment=VerticalAlignment.Top;var detail=(StackPanel)card.Child;
 ((TextBlock)detail.Children[0]).FontSize=16;((TextBlock)detail.Children[0]).Margin=new Thickness(5,2,4,14);
 var pitch=(TextBlock)((StackPanel)card.Child).Children[1];pitch.Foreground=Ink("#18324f");pitch.FontSize=15;pitch.LineHeight=24;pitch.Margin=new Thickness(4,6,4,10);var price=Text(offers[r[0]],14);price.Foreground=Ink(offers[r[0]]==words[18]?"#50647d":"#0759c7");
 ((StackPanel)card.Child).Children.Insert(0,SizedText(r[2],12,false));
 ((StackPanel)card.Child).Children.Add(price);
 var id=r[0];
#if UNIFIED
 if(!quoteable.ContainsKey(id))price.Text+=" · "+SaasCopy("暂不可购买");
#endif
 Func<bool,Button> makeChoice=onCard=>{
  Button choice=null;
  Action render=()=>{
   bool active=picked.Contains(id);
   string label=active?(words[0]=="zh"?"已选配":words[0]=="zh-hant"?"已選配":SaasCopy("移除")):words[15];
   choice.Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
   choice.Background=Ink(active?"#edf5ff":"#0759c7");
   choice.Foreground=active?Ink("#0759c7"):Brushes.White;
   choice.IsEnabled=active||quoteable.ContainsKey(id);
   choice.ToolTip=active?SaasCopy("移除"):words[15];
   System.Windows.Automation.AutomationProperties.SetName(choice,label+" "+r[1]);
   System.Windows.Automation.AutomationProperties.SetItemStatus(choice,label);
  };
  choice=Primary(words[15],()=>{
   if(pricing||!(picked.Contains(id)||quoteable.ContainsKey(id)))return;
   if(!picked.Remove(id))picked.Add(id);
   render();
   Action refreshChoice;
   if(!onCard&&selectors.TryGetValue(id,out refreshChoice))refreshChoice();
   total();
  });
  choice.HorizontalAlignment=HorizontalAlignment.Right;
  if(onCard)selectors.Add(id,render);
  render();
  return choice;
 };
 detail.Children.Add(new Border{Background=Ink("#e5edf8"),Height=1,Margin=new Thickness(4,10,4,12)});
 var notes=ServiceUsageNotes(r);
 if(notes.Length>1)foreach(var note in notes.Take(2))detail.Children.Add(Text(note));
 if(quoteable.ContainsKey(id)&&!checkoutOffers.Contains(id)){
  var settlementNote=WalletCopy("该报价暂不支持储值结算。");
  detail.Children.Add(Text(settlementNote));
  notes=notes.Concat(new[]{settlementNote}).ToArray();
 }
 var actions=new Grid();detail.Children.Add(actions);
 actions.ColumnDefinitions.Add(new ColumnDefinition());
 actions.ColumnDefinitions.Add(new ColumnDefinition());
 Button usage=null;
 usage=Btn(SaasCopy("使用与费用"),()=>ShowServiceUsage(usage,r[1],price.Text,notes,picked.Contains(id)||quoteable.ContainsKey(id)?makeChoice(false):null));
 usage.Padding=new Thickness(9,4,9,4);usage.Name="UsageTerms";
 actions.Children.Add(usage);
 if(picked.Contains(id)||quoteable.ContainsKey(id)){
  var selector=makeChoice(true);Grid.SetColumn(selector,1);actions.Children.Add(selector);
 }else Grid.SetColumnSpan(usage,2);
 }
 if(offers.Count>0&&items.Children.Count==0)items.Children.Add(Text(SaasCopy("没有匹配的系统或模块。")));
 };
 search.TextChanged+=(s,e)=>draw();
 categories.SelectionChanged+=(s,e)=>draw();
 search.Text=shopSearch;search.TextChanged+=(sender,args)=>shopSearch=search.Text;
 var reload=Btn(words[17],()=>{});reload.HorizontalAlignment=HorizontalAlignment.Left;
 reload.Click+=async(s,e)=>{
 if(pricing||!reload.IsEnabled)return;
 state.Visibility=Visibility.Visible;reload.IsEnabled=false;offers.Clear();quoteable.Clear();checkoutOffers.Clear();total();draw();state.Text=SaasCopy("正在核对官网目录…");
 try{
 var snapshot=await readCatalog();
 if(!panel.Children.Contains(state))return;
 if(snapshot.revision<revision)throw new InvalidDataException();
 foreach(var r in productRows){
 var entry=snapshot.items.SingleOrDefault(i=>i.key==r[0]&&i.listed);
 if(entry!=null){
  offers.Add(entry.key,Price(entry,r[4]));
  string cny;decimal amount;
  if(entry.prices!=null&&
     entry.prices.TryGetValue("CNY",out cny)&&Decimal.TryParse(cny,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount)&&amount>0&&
     ValidWalletKey(entry.key)&&entry.key!="service-pack"){
   quoteable.Add(entry.key,amount);
   if(CanCheckoutMonthlyOffer(entry))checkoutOffers.Add(entry.key);
  }
 }
 }
 revision=snapshot.revision;picked.RemoveWhere(k=>!offers.ContainsKey(k));
 state.Text=Translate("功能超市")+" · "+offers.Count+"   /   v"+revision;
 reload.ToolTip=state.Text;state.Visibility=Visibility.Collapsed;
 total();draw();
 }catch(Exception problem){System.Diagnostics.Trace.WriteLine(problem.GetType().Name);offers.Clear();quoteable.Clear();checkoutOffers.Clear();state.Text=SaasCopy("未能核对官网价格，请联网后重试。");if(Environment.GetCommandLineArgs().Contains("--test"))File.WriteAllText("qa/failure.txt",problem.GetType().Name+" "+problem.GetBaseException().Message);total();draw();}
 finally{reload.IsEnabled=true;}
 };
 tools.Children.Insert(4,reload);reload.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 readonly string[] requestDraft=new string[2];
 readonly string[] offerDraft=new string[2];
 bool findTasks;
 internal bool ShowCollaborationTab { get; set; }
 bool showMyCollaboration;

 void Collaboration(Func<Task<MarketResponse>> browse){
  if(session!=null&&privateMarket){
   var scope=new WrapPanel();
   scope.Children.Add(Text(privateMarket?"私有工作区":"全平台公开报价",16,true));
   scope.Children.Add(Btn(privateMarket?"返回公开报价":"工作区协作",()=>{
    bool target=!privateMarket;
    ResetMarket();privateMarket=target;ShowView("任务协作");
   }));
   panel.Children.Add(scope);
  }
  var bar=new DockPanel{Margin=new Thickness(0,3,0,6)};
  var tokens=Btn("找 Token",()=>{showMyCollaboration=false;findTasks=false;ShowView("任务协作");});
  var tasks=Btn("找任务",()=>{showMyCollaboration=false;findTasks=true;ShowView("任务协作");});
  if(session!=null&&!privateMarket){
   var options=new ContextMenu();var option=new MenuItem{Header="工作区协作"};
   option.Click+=(s,e)=>{ResetMarket();privateMarket=true;ShowView("任务协作");};options.Items.Add(option);
   tokens.ContextMenu=tasks.ContextMenu=options;tokens.ToolTip=tasks.ToolTip="右键进入工作区协作";
  }
  var selected=findTasks?tasks:tokens;tokens.MinHeight=tasks.MinHeight=37;
  tokens.Width=79;tasks.Width=65;
  tokens.Margin=tasks.Margin=new Thickness(4,4,2,4);
  tokens.Padding=tasks.Padding=new Thickness(8,5,8,5);
  Add(bar,tokens,Dock.Left);Add(bar,tasks,Dock.Left);
  Button postTask=null,postToken=null;
  postTask=Btn("＋ 发布任务",()=>Role(false,bar,postTask));
  postToken=Btn("＋ 发布 Token",()=>Role(true,bar,postToken));
  postTask.MinHeight=postToken.MinHeight=37;
  postTask.MinWidth=96;
  postToken.MinWidth=109.6;
  postTask.Padding=new Thickness(12,5,12,5);
  postToken.Padding=new Thickness(11.5,5,11.5,5);
  postTask.Margin=new Thickness(3,4,10,4);
  postToken.Margin=new Thickness(4,4,2.4,4);
  var postingDock=ShowCollaborationTab?Dock.Left:Dock.Right;
  Add(bar,postTask,postingDock);
  Add(bar,postToken,postingDock);
  Button inbox=null;
  if(ShowCollaborationTab){
   inbox=Btn("我的协作",()=>{showMyCollaboration=true;ShowView("任务协作");});
   inbox.MinHeight=37;inbox.Margin=tokens.Margin;
   Add(bar,inbox,Dock.Left);
   if(showMyCollaboration)selected=inbox;
  }
  SelectCollaborationTab(bar,selected);
  bar.LastChildFill=false;panel.Children.Add(bar);
  if(ShowCollaborationTab&&showMyCollaboration){
   if(session==null){
    var sign=Card("登录后查看协作","");
    ((StackPanel)sign.Child).Children.Add(Primary("登录",()=>ShowView(labels["settings"])));
   }else RenderCollaborationHistory(inbox);
   return;
  }
  var search=new TextBox{Template=RoundedInput,Width=352,Height=36,MinHeight=36,HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,5,10,5),Margin=new Thickness(4,5.5,4,3.5),BorderBrush=Ink("#bfd4f5"),BorderThickness=new Thickness(1)};
  var queryLabel=Text(findTasks?"按任务名称搜索":"按厂商或模型型号搜索");
  queryLabel.Foreground=Ink("#18324f");queryLabel.FontSize=13.3;
  System.Windows.Automation.AutomationProperties.SetLabeledBy(search,queryLabel);
  System.Windows.Automation.AutomationProperties.SetName(search,queryLabel.Text);
  queryLabel.MouseLeftButtonDown+=(s,e)=>{if(search.IsEnabled)search.Focus();};
  queryLabel.Margin=new Thickness(4,4,4,2.5);panel.Children.Add(queryLabel);
  var searchRow=new WrapPanel();
  searchRow.Children.Add(search);
  panel.Children.Add(searchRow);
  var grid=new Grid{Margin=new Thickness(4,10.5,4,0),Background=Brushes.White};
  grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1)});
  var cols=findTasks?new[]{"任务名称","预算","发布者","操作"}:new[]{"厂商","模型型号","报价","报价方","操作"};
  for(int i=0;i<cols.Length;i++){
   grid.ColumnDefinitions.Add(MarketColumn(i,findTasks));
   var h=Text(cols[i],14,true);h.FontSize=12.7;h.Foreground=Ink("#18324f");
   h.Margin=new Thickness(13.5,12,4,13);Grid.SetColumn(h,i);grid.Children.Add(h);
  }
  var headerRule=new Border{Background=Ink(MarketRowRuleColor),IsHitTestVisible=false,SnapsToDevicePixels=false};
  Grid.SetRow(headerRule,1);
  Grid.SetColumnSpan(headerRule,cols.Length);
  grid.Children.Add(headerRule);
  panel.Children.Add(grid);
  if(session==null){
   search.IsEnabled=false;
   var sign=Card("登录后查看报价","已验证客户可查看全平台公开报价。成交前双方都需要有效会员资格。");
   ((StackPanel)sign.Child).Children.Add(Primary("登录",()=>ShowView(labels["settings"])));
  }else MarketList(search,searchRow,browse);
 }
 static void SelectCollaborationTab(DockPanel bar,Button selected){
  foreach(var tab in bar.Children.OfType<Button>()){
   tab.Background=tab==selected?Ink("#0759c7"):Brushes.White;
   tab.Foreground=tab==selected?Brushes.White:Ink("#0759c7");
  }
 }
 void Role(bool supplier,DockPanel bar=null,Button selected=null){
#if UNIFIED
  if(ShowCollaborationTab&&!privateMarket){UnifiedPublication(supplier,bar,selected);return;}
#endif
  marketGeneration++;
  panel.Children.Clear();scroll.ScrollToTop();
  if(ShowCollaborationTab&&bar!=null){
   SelectCollaborationTab(bar,selected);
   panel.Children.Add(bar);
  }else panel.Children.Add(Btn("返回任务协作",()=>ShowView("任务协作")));
  panel.Children.Add(Text(supplier?"发布 Token · 报价草稿":"发布任务 · 报价草稿",20,true));
  var values=supplier?offerDraft:requestDraft;
  var fields=new[]{"模型","报价"};
  Action refreshFeeEstimate=null;
  for(int i=0;i<fields.Length;i++){
   int k=i;panel.Children.Add(Text(fields[k],14,true));
   var t=new TextBox{Text=values[k]??"",Padding=new Thickness(10),Margin=new Thickness(4),MaxLength=100};
   t.TextChanged+=(o,e)=>{values[k]=t.Text;if(refreshFeeEstimate!=null)refreshFeeEstimate();};panel.Children.Add(t);
  }
  var currency=new ComboBox{ItemsSource=new[]{"CNY","USDT"},SelectedIndex=0,Margin=new Thickness(4),Padding=new Thickness(8)};
  panel.Children.Add(Text(supplier?"币种 · 每百万 Token":"币种 · 每项任务",13));panel.Children.Add(currency);
  if(ShowCollaborationTab&&supplier){
   var feeNotice=Text("成交后从供应方收入中扣取 5% 平台手续费，需求方不另付。未使用的预留金额不收手续费。",13);
   feeNotice.TextWrapping=TextWrapping.Wrap;
   panel.Children.Add(feeNotice);
   var estimate=Text("",13);
   panel.Children.Add(estimate);
   refreshFeeEstimate=()=>{
    estimate.Text=String.IsNullOrWhiteSpace(values[0])?"":SupplierQuoteFeeEstimate((string)currency.SelectedItem,values[1]);
    estimate.Visibility=estimate.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
   };
   currency.SelectionChanged+=(o,e)=>refreshFeeEstimate();
   refreshFeeEstimate();
  }
  var step=Text(privateMarket?"仅工作区可见。":"公开后全平台已验证客户可见，请勿填写密钥。草稿仅保留在本次会话，未对外发布。",14);
  panel.Children.Add(Btn("核对报价",()=>{
   int first=Array.FindIndex(values,String.IsNullOrWhiteSpace);
#if UNIFIED
   if(session==null){ShowLogin();return;}
   decimal amount;
   if(first<0&&(!decimal.TryParse(values[1].Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount)
      ||amount<=0||amount>10000000000m||decimal.Round(amount,2)!=amount)){
    step.Text="请输入大于 0 的报价，最多保留两位小数。";return;
   }
#endif
   step.Text=first>=0?"请填写"+fields[first]:values[0].Trim()+"  ·  "+values[1].Trim()+"  （草稿）";
  }));
  panel.Children.Add(step);
  if(session!=null)PublishButton(supplier,values,currency,step);
  var policy=new Expander{Header="交接与分段对账",Margin=new Thickness(4,12,4,0)};
  policy.Content=Text("暂停后核对本段用量。换人时只转交已验收且选中的成果，新段重新报价。对话、执行和绘图按实际模型及约定单价分列。");
  panel.Children.Add(policy);
 }
 static string SupplierQuoteFeeEstimate(string currency,string quote){
  decimal price;
  if(currency!="CNY"||!Decimal.TryParse(quote,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out price)||
     price<=0||price>10000000000m||Decimal.Round(price,2)!=price)return "";
  decimal fee=Decimal.Round(price*0.05m,2,MidpointRounding.AwayFromZero);
  return String.Format(CultureInfo.InvariantCulture,
   "按每百万 Token 全额成交估算\n平台手续费（5%） ¥{0:F2}\n供应方实收 ¥{1:F2}",fee,price-fee);
 }
 string DesktopDateToolLabel(){
#if UNIFIED
  return Translate("日期范围检查");
#else
  if(words!=null&&words[0]=="zh-hant")return "日期範圍檢查";
  return words==null||words[0]=="zh-cn"?"日期范围检查":"Date range check";
#endif
 }
 void Dates(){
  var datesTitle=Text(DesktopDateToolLabel(),19,true);datesTitle.Margin=new Thickness(4,4,4,7);panel.Children.Add(datesTitle);
  var from=new DatePicker{SelectedDate=DateTime.Today};var until=new DatePicker{SelectedDate=DateTime.Today};
  foreach(var field in new[]{from,until}){
   field.MinHeight=24;field.BorderBrush=Ink("#8993a1");field.BorderThickness=new Thickness(1);
   field.Width=220;field.HorizontalAlignment=HorizontalAlignment.Left;field.Margin=new Thickness(3,0,3,2);field.Padding=new Thickness(1);
   if(words!=null)field.Language=System.Windows.Markup.XmlLanguage.GetLanguage(words[0]=="zh-hant"?"zh-TW":words[0]);
  }
  Action<TextBlock,DatePicker> addDate=(label,field)=>{
   Action<FrameworkElement> nameField=input=>{
    System.Windows.Automation.AutomationProperties.SetName(input,label.Text);
    System.Windows.Automation.AutomationProperties.SetLabeledBy(input,label);
   };
   nameField(field);
   field.Loaded+=(s,e)=>{
    var input=field.Template.FindName("PART_TextBox",field) as TextBox;
    if(input!=null)nameField(input);
   };
   panel.Children.Add(label);panel.Children.Add(field);
  };
  var firstLabel=Text(WalletCopy("开始日期"));firstLabel.Margin=new Thickness(4,4,4,6);addDate(firstLabel,from);
  addDate(Text(WalletCopy("结束日期")),until);
  var result=Text("",15,true);result.Foreground=Ink("#0759c7");
  from.SelectedDateChanged+=(s,e)=>result.Text="";
  until.SelectedDateChanged+=(s,e)=>result.Text="";
  var evaluate=Btn("检查日期",()=>result.Text=(!from.SelectedDate.HasValue||!until.SelectedDate.HasValue)?"请选完整日期":from.SelectedDate>until.SelectedDate?WalletCopy("结束日期早于开始日期"):"日期顺序正确");
  evaluate.Template=FlatLoginButton;evaluate.Margin=new Thickness(3,3,3,2);evaluate.MinHeight=38;evaluate.Background=Ink("#c3e7fc");evaluate.BorderBrush=Ink("#4295cd");evaluate.HorizontalAlignment=HorizontalAlignment.Left;evaluate.MinWidth=96;panel.Children.Add(evaluate);
  panel.Children.Add(result);
 }
 const string MarketRowRuleColor="#e1ebf8";
 static readonly int[] MarketWeights={36,45,53,32,34};
 static readonly int[] TaskMarketWeights={338,184,211,266};
 static ColumnDefinition MarketColumn(int col,bool tasks){
  return new ColumnDefinition{Width=new GridLength((tasks?TaskMarketWeights:MarketWeights)[col],GridUnitType.Star)};
 }
 static readonly Lazy<Geometry> EarthBorders=new Lazy<Geometry>(()=>{
  var borders=Geometry.Parse(Read("coast"));borders.Freeze();return borders;
 });
 void Globe(bool landing=false,Button refreshOverview=null){
 var map=new BitmapImage();map.BeginInit();map.CacheOption=BitmapCacheOption.OnLoad;
 using(var image=Resource("earth")){map.StreamSource=image;map.EndInit();}
 map.Freeze();
 var view=new Viewport3D{Height=410,Camera=new OrthographicCamera(new Point3D(0,0,3.3),new Vector3D(0,0,-1),new Vector3D(0,1,0),3.3)};
 var mesh=new MeshGeometry3D();
 for(int j=0;j<=72;j++)for(int i=0;i<=144;i++){
 double a=i*Math.PI/72-Math.PI,b=Math.PI/2-j*Math.PI/72;
 var v=new Vector3D(Math.Sin(a)*Math.Cos(b),Math.Sin(b),Math.Cos(a)*Math.Cos(b));
 mesh.Positions.Add((Point3D)v);mesh.Normals.Add(v);mesh.TextureCoordinates.Add(new Point(i/144.0,j/72.0));
 int q=j*145+i;if(j<72&&i<144)foreach(int t in new[]{q,q+145,q+1,q+1,q+145,q+146})mesh.TriangleIndices.Add(t);
 }
 var rot=new AxisAngleRotation3D(new Vector3D(0,1,0),landing?.13:-82);
 var orientation=new Transform3DGroup();orientation.Children.Add(new RotateTransform3D(rot));
 var tilt=new AxisAngleRotation3D(new Vector3D(1,0,0),landing?51.51:45);orientation.Children.Add(new RotateTransform3D(tilt));
 // Original coastline and World Atlas paths share the 1800 x 900 equirectangular projection.
 var atlas=EarthBorders.Value;
 var terrain=new DrawingGroup();
 using(var layer=terrain.Open()){
  layer.DrawImage(map,new Rect(0,0,1800,900));
  layer.DrawGeometry(null,new Pen(Ink("#abb6e4fc"),1.25){LineJoin=PenLineJoin.Round},atlas);
 }
 terrain.Freeze();
 var surface=new DrawingBrush(terrain){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,1800,900),Stretch=Stretch.Fill};
 RenderOptions.SetCachingHint(surface,CachingHint.Cache);surface.Freeze();
 var globe=new GeometryModel3D(mesh,new DiffuseMaterial(surface)){Transform=orientation};
 var group=new Model3DGroup();group.Children.Add(new AmbientLight(Color.FromRgb(152,162,189)));group.Children.Add(new DirectionalLight(Colors.White,new Vector3D(1,-1,-2)));group.Children.Add(globe);
 view.Children.Add(new ModelVisual3D{Content=group});
 var field=new Border{Background=Ink("#071935"),CornerRadius=new CornerRadius(14),Child=view,Cursor=Cursors.Hand};
 double x0=0;field.MouseLeftButtonDown+=(s,e)=>{x0=e.GetPosition(field).X;field.CaptureMouse();};
 field.MouseMove+=(s,e)=>{if(field.IsMouseCaptured){double x=e.GetPosition(field).X;rot.Angle+=(x-x0)*.5;x0=x;}};
 field.MouseLeftButtonUp+=(s,e)=>field.ReleaseMouseCapture();
 OrbitDashboard(field,view,landing,rot,tilt,refreshOverview);
 }
 async Task Test(string folder){
 Directory.CreateDirectory(folder);
 var views=new Dictionary<string,Button>(links);
 views.Add("桌面工具",null);
 foreach(var pair in views){
 var target=pair.Value;
 if(pair.Key=="桌面工具"){
  ShowView("我的应用");UpdateLayout();
  target=panel.Children.OfType<Button>().Single(x=>Object.Equals(x.Content,DesktopDateToolLabel()));
 }
 if(!target.IsVisible)throw new Exception("hidden "+pair.Key);
 target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
 if(!panel.IsVisible||panel.ActualWidth<300||(pair.Key==labels["assistant"]?history==null||submit==null:((TextBlock)panel.Children[0]).Text!=Translate(pair.Key)))throw new Exception(pair.Key);
 if(pair.Key=="任务协作"){
 Action<string> press=caption=>panel.Children.OfType<DockPanel>().Single().Children.OfType<Button>().Single(b=>(string)b.Content==caption).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 Action<string[]> checkColumns=expected=>{var names=panel.Children.OfType<Grid>().Single().Children.OfType<TextBlock>().Select(t=>t.Text);
 if(!names.SequenceEqual(expected))throw new Exception("listing columns");};
 checkColumns(new[]{"厂商","模型型号","报价","报价方","操作"});press("＋ 发布 Token");
 if(panel.Children.OfType<TextBox>().Count()!=2)throw new Exception("offer fields");
 panel.Children.OfType<TextBox>().First().Text="测试接单";
 panel.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 press("找任务");checkColumns(new[]{"任务名称","预算","发布者","操作"});press("＋ 发布任务");
 var inputs=panel.Children.OfType<TextBox>().ToArray();
 if(inputs.Any(t=>t.Text!=""))throw new Exception("roles mixed");
 if(inputs.Length!=2)throw new Exception("collaboration fields");
 var check=panel.Children.OfType<Button>().Last();
 check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(!panel.Children.OfType<TextBlock>().Any(t=>t.Text=="请填写模型"))throw new Exception("required");
 foreach(var field in inputs)field.Text="测试";
 check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 if(!panel.Children.OfType<TextBlock>().Any(t=>t.Text.Contains("测试  ·  测试")))throw new Exception("terms");
 foreach(var field in inputs)field.Clear();
 ShowView(pair.Key);UpdateLayout();
 var capture=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
 capture.Render(this);var image=new PngBitmapEncoder();image.Frames.Add(BitmapFrame.Create(capture));
 using(var file=File.Create(Path.Combine(folder,"找任务.png")))image.Save(file);
 press("找 Token");UpdateLayout();
 }
 if(pair.Key=="桌面工具"){
  var dates=panel.Children.OfType<DatePicker>().ToArray();
  if(dates.Length!=2)throw new Exception("dates");
  dates[0].SelectedDate=DateTime.Today.AddDays(1);
  var evaluate=panel.Children.OfType<Button>().Single(x=>(string)x.Content=="检查日期");
  evaluate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(!panel.Children.OfType<TextBlock>().Any(x=>x.Text=="结束日期早于开始日期"))throw new Exception("range");
  dates[0].SelectedDate=DateTime.Today;evaluate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 if(pair.Key=="我的应用"&&panel.Children.OfType<Border>().Count()!=2)throw new Exception("apps");
 if(pair.Key=="功能超市"){
 for(int i=0;i<150&&((TextBlock)panel.Children[1]).Text.StartsWith("正在");i++)await Task.Delay(100);
 File.WriteAllText(Path.Combine(folder,"catalog.txt"),((TextBlock)panel.Children[1]).Text);
 UpdateLayout();
 }
 var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
 bmp.Render(this);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
 using(var file=File.Create(Path.Combine(folder,pair.Key+".png")))png.Save(file);
 }
 ShowView(labels["wallet"]);links["工作台"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
 if(currentView!="工作台")throw new Exception("workbench navigation");
 foreach(var label in new[]{"经营助手","桌面工具","共建共享","设置","功能超市","任务协作","钱包","工作台"}){
  if(!links.ContainsKey(label))continue;
  ShowView(label);UpdateLayout();
  if(scroll.ViewportWidth<=0||panel.ActualWidth<300)throw new Exception("view width "+label);
 }
 TestLanguages(folder);await TestProjects(folder);
 File.WriteAllText(Path.Combine(folder,"result.txt"),views.Count+" views, "+products.Length+" products");
 }
 static string StartupErrorCode(Exception error){
  return error.GetType().Name+" 0x"+error.HResult.ToString("X8");
 }
 [STAThread]static int Main(string[] args){
 try{
 if(args.Length==1 && args[0]=="--test-acp"){AcpSession.Probe().GetAwaiter().GetResult();return 0;}
 ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;var app=new Application();
 bool test=args.Length==1&&(args[0]=="--test"||args[0]=="--test-chat");
 var w=test?new Workspace():CreateWithGeneralLogin();
 if(args.Length==1&&args[0]=="--test-chat"){
 w.ShowInTaskbar=false;w.Left=-5000;w.Top=-5000;
 w.ContentRendered+=async(s,e)=>{try{await w.ChatTest();}catch(Exception ex){File.WriteAllText("chat-error.txt",StartupErrorCode(ex));Environment.ExitCode=1;}w.Close();};
 }
 if(args.Length==1&&args[0]=="--test"){
 w.ShowInTaskbar=false;w.Left=-5000;w.Top=-5000;
 w.ContentRendered+=async(s,e)=>{try{await w.Test("qa");}catch(Exception ex){File.WriteAllText("error.txt",StartupErrorCode(ex));Environment.ExitCode=1;}w.Close();};
 }
 app.Run(w);return Environment.ExitCode;
 }catch(Exception ex){File.WriteAllText("error.txt",StartupErrorCode(ex));return 1;}
 }
}
