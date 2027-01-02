using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

partial class Workspace {
 readonly ComboBox languages=new ComboBox{Width=126,Height=34,Margin=new Thickness(12,0,16,0),VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,3,8,3),FlowDirection=FlowDirection.LeftToRight};
 readonly string[][] localeRows=Read("languages").Replace("\r","").Split('\n')
  .Where(line=>!String.IsNullOrWhiteSpace(line)).Select(line=>line.Split('|')).ToArray();
 string[] words;
 string[][] products;
 TextBlock projectCaption;
 string currentView,shopSearch="";
 Grid languageLayer;
 static readonly DependencyProperty LanguageOverlayOpenProperty=DependencyProperty.RegisterAttached(
  "LanguageOverlayOpen",typeof(bool),typeof(Workspace),new PropertyMetadata(false));
 ListBox languageList;
 void CloseLanguages(){
  var layer=languageLayer;
  languageList=null;languageLayer=null;
  languages.SetValue(LanguageOverlayOpenProperty,false);
  if(layer!=null)layers.Children.Remove(layer);
  languages.IsDropDownOpen=false;
 }
 void PlaceLanguages(){
  if(languageList==null)return;
  var point=languages.TranslatePoint(new Point(0,languages.ActualHeight),layers);
#if UNIFIED
  // The picker stays LTR. Its local left edge becomes the other edge in RTL.
  var end=languages.TranslatePoint(new Point(languages.ActualWidth,languages.ActualHeight),layers);
  point.X=Math.Min(Math.Min(point.X,end.X),layers.ActualWidth-languages.ActualWidth);
#endif
  var head=(FrameworkElement)languages.Parent;
  double bottom=head.TranslatePoint(new Point(0,head.ActualHeight),layers).Y+1;
  languageList.Margin=new Thickness(Math.Max(0,point.X),Math.Max(0,bottom),0,0);
  languageList.Width=languages.ActualWidth;
 }
 void ToggleLanguages(){
  if(!languages.IsDropDownOpen){CloseLanguages();return;}
  ShowLanguageChoices();
 }
 void ShowLanguageChoices(){
  if(languageLayer!=null)return;
  languageLayer=new Grid{Background=System.Windows.Media.Brushes.Transparent};
  var list=languageList=new ListBox{Name="LanguageChoices",ItemsSource=languages.Items,
   SelectedIndex=languages.SelectedIndex,MaxHeight=267,VerticalAlignment=VerticalAlignment.Top,
   HorizontalAlignment=HorizontalAlignment.Left,FlowDirection=FlowDirection.LeftToRight,FontSize=13,
   Background=System.Windows.Media.Brushes.White,BorderBrush=Ink("#838383"),BorderThickness=new Thickness(1)};
#if UNIFIED
  // PlaceLanguages already anchors the list below the header.
  const string scrollMargin="0";
#else
  const string scrollMargin="0,-13,0,0";
#endif
  list.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ListBox'>
 <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1,0,1,1'>
  <Grid ClipToBounds='True'>
   <ScrollViewer Margin='"+scrollMargin+@"' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False'>
    <ScrollViewer.Resources>
     <Style TargetType='ScrollBar'>
      <Setter Property='Width' Value='17'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
       <Grid Background='#f1f1f1'>
        <Grid.RowDefinitions><RowDefinition Height='17'/><RowDefinition/><RowDefinition Height='17'/></Grid.RowDefinitions>
        <RepeatButton Command='ScrollBar.LineUpCommand' BorderThickness='0' Background='Transparent' Foreground='#707070' Content='⌃'/>
        <Track Name='PART_Track' Grid.Row='1' IsDirectionReversed='True'>
         <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
         <Track.Thumb><Thumb>
          <Thumb.Template><ControlTemplate TargetType='Thumb'>
           <Border Background='Transparent'><Border Margin='0,1,0,11' Background='#cfcfcf'/></Border>
          </ControlTemplate></Thumb.Template>
         </Thumb></Track.Thumb>
         <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track>
        <RepeatButton Grid.Row='2' Command='ScrollBar.LineDownCommand' BorderThickness='0' Background='Transparent' Foreground='#707070' Content='⌄'/>
       </Grid>
      </ControlTemplate></Setter.Value></Setter>
     </Style>
    </ScrollViewer.Resources>
    <ItemsPresenter/>
   </ScrollViewer>
  </Grid>
 </Border>
</ControlTemplate>");
  list.ItemContainerStyle=(Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ListBoxItem'>
 <Setter Property='Height' Value='19.8'/><Setter Property='Padding' Value='4,2,2,0'/><Setter Property='Foreground' Value='Black'/>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
  <Border Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center'/></Border>
 </ControlTemplate></Setter.Value></Setter>
 <Setter Property='Background' Value='White'/>
 <Style.Triggers>
  <Trigger Property='IsSelected' Value='True'><Setter Property='Background' Value='#f1f1f1'/></Trigger>
  <Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#dbecfc'/></Trigger>
 </Style.Triggers>
</Style>");
  ScrollViewer.SetCanContentScroll(list,false);
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  var shadow=new Border{Background=System.Windows.Media.Brushes.White,IsHitTestVisible=false,
    HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
    Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=4,ShadowDepth=3,Direction=310,Opacity=.5}};
  shadow.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=list});
  shadow.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=list});
  shadow.SetBinding(MarginProperty,new System.Windows.Data.Binding("Margin"){Source=list});
  languageLayer.Children.Add(shadow);languageLayer.Children.Add(list);layers.Children.Add(languageLayer);
  languages.SetValue(LanguageOverlayOpenProperty,true);
  PlaceLanguages();list.ScrollIntoView(list.SelectedItem);
  languageLayer.PreviewMouseLeftButtonDown+=(s,e)=>{if(!list.IsMouseOver){CloseLanguages();e.Handled=true;}};
  Action choose=()=>{
   int i=list.SelectedIndex;CloseLanguages();if(i>=0)languages.SelectedIndex=i;languages.Focus();
  };
  list.PreviewMouseLeftButtonUp+=(s,e)=>{
   if(ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem){choose();e.Handled=true;}
  };
  list.PreviewKeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.Escape){CloseLanguages();languages.Focus();e.Handled=true;}
   if(e.Key==System.Windows.Input.Key.Enter||e.Key==System.Windows.Input.Key.Space){choose();e.Handled=true;}
  };
  list.IsKeyboardFocusWithinChanged+=(s,e)=>{
   if(languageList==list&&!list.IsKeyboardFocusWithin)CloseLanguages();
  };
  list.Loaded+=(s,e)=>{if(languageList==list)list.Focus();};
 }
#if UNIFIED
 static readonly DesktopLocaleCatalog walletLocales=new DesktopLocaleCatalog(Read("wallet.locales"));
#endif
 string WalletCopy(string key,params object[] values){
  string text=key;
#if UNIFIED
  string localized;
  if(words!=null&&walletLocales.TryResolve(words[0],key,out localized))text=localized;
#endif
  return values.Length==0?text:String.Format(System.Globalization.CultureInfo.InvariantCulture,text,values);
 }
 string SettingsCopy(string key){
#if UNIFIED
  if(words==null)return key;
  int index=Math.Max(0,languages.SelectedIndex);
  if(Array.IndexOf(enterpriseAccountRows[0],key)>0)return EnterpriseLocaleText(enterpriseAccountRows,key,index);
  if(Array.IndexOf(enterpriseNavigationRows[0],key)>0)return EnterpriseLocaleText(enterpriseNavigationRows,key,index);
  if(Array.IndexOf(enterpriseSettingsRows[0],key)>0)return EnterpriseLocaleText(enterpriseSettingsRows,key,index);
  if(Array.IndexOf(enterpriseCashierRows[0],key)>0)return EnterpriseLocaleText(enterpriseCashierRows,key,index);
  return Translate(key);
#else
  return key;
#endif
 }
 string Translate(string key){
#if UNIFIED
 string translation;
 if(words!=null&&walletLocales.TryResolve(words[0],key,out translation))return translation;
#endif
 if(key=="功能超市"&&words[0]=="zh-cn")return "SaaS超市";
 if(key=="功能超市"&&words[0]=="zh-hant")return "SaaS超市";
 if(key=="任务调度中心")return words[3];
 if(key=="设置")return words[11];
 int index=Array.IndexOf(localeRows[0],key);
 return index>=2?words[index]:key;
 }
 void InitializeLanguages(){
  languages.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBox'>
 <ToggleButton Focusable='False' HorizontalContentAlignment='Stretch' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
  <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
   <Border BorderBrush='#adb2b8' BorderThickness='1' Padding='2,0'>
    <Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#f5f5f5' Offset='0'/><GradientStop Color='#e5e5e5' Offset='1'/></LinearGradientBrush></Border.Background>
    <ContentPresenter VerticalAlignment='Center'/>
   </Border>
  </ControlTemplate></ToggleButton.Template>
  <DockPanel Margin='5,0'>
   <Path DockPanel.Dock='Right' VerticalAlignment='Center' Data='M0 0 L3 3 L6 0' Stroke='#565656'/>
   <TextBlock VerticalAlignment='Center' Text='{TemplateBinding SelectionBoxItem}' TextTrimming='CharacterEllipsis'/>
  </DockPanel>
 </ToggleButton>
</ControlTemplate>");
  System.ComponentModel.DependencyPropertyDescriptor.FromProperty(ComboBox.IsDropDownOpenProperty,typeof(ComboBox))
   .AddValueChanged(languages,(s,e)=>ToggleLanguages());
  // The choices live in a sibling layer. Opening the native ComboBox popup
  // here captures input away from that layer when focus moves to the list.
  Action toggleOverlay=()=>{
   if(languageLayer!=null){CloseLanguages();return;}
   if(languages.IsKeyboardFocusWithin)System.Windows.Input.Keyboard.ClearFocus();
   ShowLanguageChoices();
  };
  languages.PreviewMouseLeftButtonDown+=(s,e)=>{
   e.Handled=true;
   toggleOverlay();
  };
  languages.PreviewKeyDown+=(s,e)=>{
   var key=e.Key==System.Windows.Input.Key.System?e.SystemKey:e.Key;
   var modifiers=System.Windows.Input.Keyboard.Modifiers;
   if((key==System.Windows.Input.Key.F4&&modifiers==System.Windows.Input.ModifierKeys.None)||
      (key==System.Windows.Input.Key.Down&&modifiers==System.Windows.Input.ModifierKeys.Alt)){
    e.Handled=true;
    toggleOverlay();
   }
  };
  SizeChanged+=(s,e)=>PlaceLanguages();
  Deactivated+=(s,e)=>CloseLanguages();
  foreach(var row in localeRows)languages.Items.Add(row[1]);
  languages.ToolTip="语言 / Language";
  System.Windows.Automation.AutomationProperties.SetName(languages,"语言 / Language");
  languages.SelectionChanged+=(s,e)=>{
   words=localeRows[languages.SelectedIndex];
   products=allProducts.Where(x=>x[0]==words[0]).Select(x=>x.Skip(1).ToArray()).ToArray();
   FlowDirection=words[0]=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
   RefreshNoteLanguage();
   projectCaption.Text=words[9];
   foreach(var pair in links){
    var b=pair.Value;
    if(b.Content is Image){((Image)b.Content).FlowDirection=FlowDirection.LeftToRight;continue;}
    string label=Translate(pair.Key);if(pair.Key==labels["assistant"]&&words[0].StartsWith("zh-"))label="对话";
    var row=b.Content as StackPanel;
    if(row!=null){
     row.Children.RemoveAt(1);
     if(words[0].StartsWith("zh-"))row.Children.Add(Balanced(label));
     else row.Children.Add(new TextBlock{Text=label,MaxWidth=136,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=NativeBody,VerticalAlignment=VerticalAlignment.Center});
    }else b.Content=label;
    b.ToolTip=label;
    System.Windows.Automation.AutomationProperties.SetName(b,label);
   }
#if UNIFIED
   TranslateUnifiedShortcuts();
   RefreshPromotion();
   if(active==null&&currentView=="项目"&&unifiedProjectsPage!=null&&panel.Children.Contains(unifiedProjectsPage)){
    enterpriseLanguageIndex=Math.Max(0,languages.SelectedIndex);
    DrawUnifiedProjectPage();
    return;
   }
   if(active==null&&currentView=="玄钧AI新服务包"&&account==null&&packEstimate!=null){packEstimate();return;}
   if(active==null&&currentView==labels["wallet"]&&UnifiedBusinessActive()&&enterprisePageLocaleRefresh!=null){
    enterpriseLanguageIndex=Math.Max(0,languages.SelectedIndex);
    ApplyEnterpriseLanguage();
    return;
   }
   if(active==null&&currentView==labels["wallet"]&&session!=null&&account==null&&panel.Children.Count>0){
    var back=panel.Children[0] as Button;
    var route=back==null?null:back.Tag as Tuple<WalletPage,int>;
    if(route!=null&&route.Item2==loginGeneration){ShowWalletPage(route.Item1);return;}
   }
   if(session==null&&visibleAccessCard!=null&&visibleAccessCard.IsVisible)return;
#endif
   if(currentView!=null&&active==null)ShowView(currentView);
  };
  languages.SelectedIndex=0;
 }
 void TestLanguages(string folder){
  ShowView("任务协作");requestDraft[0]="验收";picked.Add("geo");
  for(int i=0;i<localeRows.Length;i++){
   languages.SelectedIndex=i;UpdateLayout();
   if(products.Length!=29||products.Select(x=>x[0]).Distinct().Count()!=29||!picked.Contains("geo")||requestDraft[0]!="验收"||
     ((TextBlock)panel.Children[0]).Text!=words[4])throw new Exception("language drift");
  }
  languages.SelectedIndex=0;
  File.WriteAllText(Path.Combine(folder,"languages.log"),"21 languages, 609 localized products, collaboration draft and cart retained");
 }
}
