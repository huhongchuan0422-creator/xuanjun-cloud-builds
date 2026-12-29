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

 static Brush Ink(string s){return (Brush)new BrushConverter().ConvertFromString(s);}

 readonly StackPanel panel=new StackPanel();

 static readonly FontFamily NativeTypeface=new FontFamily("Microsoft YaHei UI");
 const int NativeBody=13, NativeSection=15, NativeDialog=17, NativePage=19;
 static TextBlock Text(string value,int size=NativeBody,bool bold=false){
 size=size>=24?NativePage:size>=20?NativeDialog:size>=16?NativeSection:NativeBody;
 return SizedText(value,size,bold);
 }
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
  var card=Card(title,detail,target);card.CornerRadius=new CornerRadius(11);card.Padding=new Thickness(54,10,10,8);
  var stack=(StackPanel)card.Child;
  var h=(TextBlock)stack.Children[0];stack.Children.RemoveAt(0);
  h.VerticalAlignment=VerticalAlignment.Center;h.FontSize=14;h.Margin=new Thickness(4,2,4,6);
  var row=new DockPanel{Margin=new Thickness(-40,0,0,0)};
  var icon=WalletBadge(glyph);
  if(title=="服务包权益及余额"||title=="收入余额")card.Padding=new Thickness(55,10,10,8);
  string tint=title=="抵扣券"?"#fff1de":title=="服务包权益及余额"?"#edeaff":title=="收入余额"?"#e5f6ec":"#e2f4ff";
  Add(row,new Border{Width=32,Height=32,CornerRadius=new CornerRadius(8),Background=Ink(tint),Child=icon,Margin=new Thickness(0,0,8,-9),VerticalAlignment=VerticalAlignment.Top},Dock.Left);
  row.Children.Add(h);stack.Children.Insert(0,row);return card;
 }
 static Button Btn(string label,Action act){
 var b=new Button{Template=SoftButton,MinHeight=34,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Content=label,Background=Brushes.White,BorderBrush=Ink("#c5d5e9"),Foreground=Ink("#0759c7"),Padding=new Thickness(14,5,14,5),Margin=new Thickness(4),Cursor=Cursors.Hand};
 b.Click+=(s,e)=>act();return b;}
 static void Add(DockPanel p,UIElement e,Dock side){DockPanel.SetDock(e,side);p.Children.Add(e);}
 Button Primary(string label,Action act){
  var b=Btn(label,act);b.Background=Ink("#0759c7");b.Foreground=Brushes.White;
  b.HorizontalAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(14,5,14,5);return b;
 }

 Border Card(string title,string body,Panel parent=null){
 var inner=new StackPanel();inner.Children.Add(Text(title,17,true));inner.Children.Add(Text(body,14));
 var card=new Border{Background=Brushes.White,BorderBrush=Ink("#d9e3ef"),BorderThickness=new Thickness(1),Padding=new Thickness(14,10,14,10),Margin=new Thickness(5,6,5,6),CornerRadius=new CornerRadius(16),Child=inner};
 (parent??panel).Children.Add(card);return card;}
 static FrameworkElement Balanced(string text){
  return new TextBlock{Text=text,FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=NativeBody,
   FontWeight=FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,
   VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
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

}
