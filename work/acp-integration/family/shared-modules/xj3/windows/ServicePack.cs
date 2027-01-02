using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Workspace {
 Action packEstimate;
 TextBlock packBonus,packCaption;
 Button packPromotion;
 CenterSession.PackOfferTerms OfferTerms(){
#if UNIFIED
  if(account!=null)return null;
#endif
  var pack=session!=null&&balance!=null&&balance.verifiedOwner?balance.servicePacks:null;
  if(pack==null||pack.currency!="CNY"||!pack.remainingPacks.HasValue||pack.remainingPacks<0||pack.remainingPacks>100)return null;
  var t=pack.offer;
  return t!=null&&t.scope=="platform"&&t.unitFen==2000&&t.ecvPerPack==1&&t.faceFen==10000&&t.maxPacks==100&&
   t.availablePacks.HasValue&&t.availablePacks>=0&&t.availablePacks<=pack.remainingPacks?t:null;
 }
 void RefreshPromotion(){
  if(packCaption!=null){
   packCaption.Text=WalletCopy("平台服务包");
   packPromotion.ToolTip=WalletCopy("查看服务包权益");
   AutomationProperties.SetName(packPromotion,packCaption.Text);
  }
#if UNIFIED
  if(account!=null){
   if(packPromotion!=null)packPromotion.Visibility=Visibility.Visible;
   if(packBonus!=null)packBonus.Text=WalletCopy("查看服务包权益");
   return;
  }
#endif
  if(packPromotion!=null){
   var pack=balance!=null&&balance.verifiedOwner?balance.servicePacks:null;
   if(session==null||pack==null&&balance!=null)packPromotion.Visibility=Visibility.Visible;
   else if(pack!=null&&pack.remainingPacks.HasValue)
    packPromotion.Visibility=pack.remainingPacks.Value==0?Visibility.Collapsed:Visibility.Visible;
  }
  var t=OfferTerms();
  if(packBonus!=null)packBonus.Text=WalletCopy(t!=null&&t.availablePacks>0?"每份赠 1 点 ECV":"查看服务包权益");
 }
 string quantity="1";
 static Brush OfferBlue(){
  return new LinearGradientBrush(Color.FromRgb(18,56,166),Color.FromRgb(36,109,244),new Point(0,0),new Point(1,0)){
   MappingMode=BrushMappingMode.Absolute
  };
 }
 Button PackOffer(){
  var b=Btn("",()=>ShowView("玄钧AI新服务包"));
  packPromotion=b;
  b.Name="UniversalPack";b.VerticalAlignment=VerticalAlignment.Center;b.Margin=new Thickness(2,3,9,4);
  b.Padding=new Thickness(0);b.BorderThickness=new Thickness(0);
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  var art=new DrawingGroup();
  foreach(var part in new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<string[][]>(Read("packart")))
   art.Children.Add(new GeometryDrawing(Ink(part[0]),null,Geometry.Parse(part[1])));
  var scale=new ScaleTransform();
  var icon=new Image{Source=new DrawingImage(art),Width=38,Height=38,Margin=new Thickness(3,0,9,0),RenderTransformOrigin=new Point(.5,.5),RenderTransform=scale};
  row.Children.Add(icon);
  var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  var caption=SizedText("平台服务包",15,true);caption.Foreground=Brushes.White;caption.Margin=new Thickness(0);
  packBonus=Text("",13,true);packBonus.Margin=new Thickness(0,2,0,0);packBonus.Foreground=Brushes.White;
  packCaption=caption;
  foreach(var label in new[]{caption,packBonus}){
   label.MaxWidth=108;label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
  }
  RefreshPromotion();info.Children.Add(caption);info.Children.Add(packBonus);row.Children.Add(info);
  var arrow=Text("›",22,true);arrow.Foreground=Brushes.White;arrow.Margin=new Thickness(12,0,0,0);arrow.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(arrow);
  var orange=new LinearGradientBrush(Color.FromRgb(255,144,35),Color.FromRgb(216,37,21),20);
  var offer=new Border{CornerRadius=new CornerRadius(14),Background=orange,Child=row,Padding=new Thickness(8,5,9,5),MinWidth=188.2,MinHeight=50};
#if UNIFIED
  b.Content=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=offer};
#else
  b.Content=offer;
#endif
  b.ToolTip="查看平台服务包权益";
  System.Windows.Automation.AutomationProperties.SetName(b,"平台服务包");
  EventHandler animate=(s,e)=>{
   var pulse=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(4),RepeatBehavior=RepeatBehavior.Forever};
   pulse.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.Zero)));
   pulse.KeyFrames.Add(new SplineDoubleKeyFrame(1.028,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(.6)),new KeySpline(.4,0,.6,1)));
   pulse.KeyFrames.Add(new SplineDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.3)),new KeySpline(.4,0,.6,1)));
   bool play=icon.IsVisible&&IsActive&&SystemParameters.ClientAreaAnimation;
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,play?pulse:null);
   scale.BeginAnimation(ScaleTransform.ScaleYProperty,play?pulse:null);
  };
  icon.Loaded+=(s,e)=>{Activated+=animate;Deactivated+=animate;animate(s,e);};
  icon.Unloaded+=(s,e)=>{Activated-=animate;Deactivated-=animate;scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);};
  return b;
 }
 void ServicePack(){
  var heading=(TextBlock)panel.Children[0];
  heading.MaxWidth=205;heading.HorizontalAlignment=HorizontalAlignment.Left;heading.TextWrapping=TextWrapping.Wrap;
  heading.Margin=new Thickness(4,4,0,4);heading.VerticalAlignment=VerticalAlignment.Center;
  var line=new StackPanel{Orientation=Orientation.Horizontal};
  var cny=Btn("",()=>{});var usdt=Btn("USDT",()=>{});
  bool foreign=false;
  foreach(var currency in new[]{cny,usdt}){
   currency.Width=78;currency.MinHeight=31;currency.Margin=new Thickness(2);
   currency.FontWeight=FontWeights.Bold;line.Children.Add(currency);
  }
  var titleRow=new Grid{MinHeight=37};
  titleRow.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  titleRow.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  panel.Children.RemoveAt(0);
  titleRow.Children.Add(heading);
  var pricingGroup=new GroupBox{Content=line,Focusable=false,
   Template=new ControlTemplate(typeof(GroupBox)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}};
  const double pricingOffset=215;
  var pricingBorder=new Border{Child=pricingGroup,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
   Margin=new Thickness(pricingOffset,0,0,0),CornerRadius=new CornerRadius(10),Background=Ink("#e5eef9"),
   BorderBrush=Ink("#b8cde9"),BorderThickness=new Thickness(1)};
  titleRow.Children.Add(pricingBorder);
  double pricingWidth=cny.Width+cny.Margin.Left+cny.Margin.Right+usdt.Width+usdt.Margin.Left+usdt.Margin.Right+
   pricingBorder.BorderThickness.Left+pricingBorder.BorderThickness.Right;
  titleRow.SizeChanged+=(s,e)=>{
   int row=e.NewSize.Width<pricingOffset+pricingWidth?1:0;
   if(Grid.GetRow(pricingBorder)==row)return;
   Grid.SetRow(pricingBorder,row);
   pricingBorder.Margin=row==0?new Thickness(pricingOffset,0,0,0):new Thickness(4,0,0,4);
  };
  panel.Children.Add(titleRow);
  var main=new StackPanel();
  var banner=new StackPanel();
  var reward=Text("",15);
  var headline=Text("",24,true);
  var scope=Text("",14);
  foreach(var label in new[]{scope,headline,reward}){
   label.Foreground=Brushes.White;banner.Children.Add(label);
  }
  var mast=new Border{CornerRadius=new CornerRadius(16,16,0,0),Background=OfferBlue(),Child=banner,Margin=new Thickness(-.8,1,0,0),Padding=new Thickness(23.8,17,23,18)};
  // A 100 degree CSS gradient spans the entire banner, including its changing aspect ratio.
  mast.SizeChanged+=(sender,args)=>{
   double slope=Math.Tan(10*Math.PI/180);
   double span=(mast.ActualWidth+slope*mast.ActualHeight)/(1+slope*slope);
   ((LinearGradientBrush)mast.Background).EndPoint=new Point(span,span*slope);
  };
  main.Children.Add(mast);
  var inner=new StackPanel{Margin=new Thickness(23,15,23,18)};
  main.Children.Add(inner);
  panel.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(16),Child=main,MinHeight=416});
  packText=Text(PackText());inner.Children.Add(packText);
  var choose=Text("",16,true);inner.Children.Add(choose);
  var choices=new WrapPanel();inner.Children.Add(choices);
  var units=new TextBox{Template=RoundedInput,Name="PackUnits",Width=72,Text=quantity,Height=33,MinHeight=33,Background=Brushes.White,BorderBrush=Ink("#b3c8ea"),Padding=new Thickness(6,3,6,3),Margin=new Thickness(4,3,6,9),VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center};
  foreach(int n in new[]{1,10}){
   var b=Btn("",()=>{units.Text=n.ToString();});
   b.Width=n==1?44:51;
   b.Margin=n==1?new Thickness(1,2,3,6):new Thickness(4,2,4,6);
   b.Padding=new Thickness(7,4,7,4);b.Tag=n.ToString();choices.Children.Add(b);
  }
  choices.Children.Add(units);var suffix=Text("");suffix.VerticalAlignment=VerticalAlignment.Center;choices.Children.Add(suffix);
  var due=Text("",14,true);due.Name="PackDue";due.Foreground=Ink("#1355b9");
  AutomationProperties.SetLiveSetting(due,AutomationLiveSetting.Polite);
  inner.Children.Add(new Border{Child=due,Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,4,4,9),Background=Ink("#eef5ff"),CornerRadius=new CornerRadius(5)});
  var owner=session;
  bool refreshing=false;
  Action render=null;
  var purchase=Primary("",()=>{});purchase.Padding=new Thickness(10.25,4,10.25,4);purchase.MinHeight=34.4;purchase.Margin=new Thickness(0,10.5,4,4);purchase.Name="PurchaseServicePack";
  purchase.Click+=async(s,e)=>{
   if(!purchase.IsLoaded||session!=owner)return;
#if UNIFIED
   if(currentView!="玄钧AI新服务包"||account!=null)return;
#endif
   int n;var terms=OfferTerms();
   if(foreign||refreshing||!purchase.IsEnabled||terms==null||!int.TryParse(units.Text,out n)||units.Text!=n.ToString()||n<1||n>terms.availablePacks)return;
   await PrepareWalletOrder(new[]{new WalletItem{key="service-pack",units=n}});
  };
  var limits=Text("",14);
  var refresh=Btn("",()=>{});
  refresh.Margin=new Thickness(4,10.5,4,4);
  refresh.Click+=async(s,e)=>{
   if(refreshing||owner==null||session!=owner||!refresh.IsLoaded||packEstimate!=render)return;
   refreshing=true;
   if(packEstimate!=null)packEstimate();
   try{await RefreshAccount();}
   finally{
    refreshing=false;
    if(session==owner&&refresh.IsLoaded&&packEstimate==render)render();
   }
  };
  render=()=>{
   heading.Text=WalletCopy("玄钧AI新服务包");
   cny.Content=WalletCopy("人民币");
   AutomationProperties.SetName(pricingGroup,WalletCopy("服务包计价"));
   scope.Text=WalletCopy("平台自营服务专用 · 长期有效 · 可分次使用");
   choose.Text=WalletCopy("选择份数");
   AutomationProperties.SetName(units,WalletCopy("购买份数"));
   suffix.Text=WalletCopy("份");
   purchase.Content=WalletCopy("购买服务包");
   refresh.IsEnabled=!refreshing&&owner!=null&&session==owner;
   limits.Text=WalletCopy("每人累计限购 100 份。服务余额不可提现，不抵第三方费用或任务协作保证金。");
   limits.ToolTip=words[0]=="zh-cn"?"每人累计实付上限 ¥2,000，不能与抵扣券同用。赠点受活动总量限制，用余额消费不重复赠点。":limits.Text;
   cny.Background=usdt.Foreground=foreign?Brushes.White:Ink("#143971");
   usdt.Background=cny.Foreground=foreign?Ink("#143971"):Brushes.White;
   AutomationProperties.SetItemStatus(cny,foreign?"":WalletCopy("已选择"));
   AutomationProperties.SetItemStatus(usdt,foreign?WalletCopy("已选择"):"");
   quantity=units.Text;
   int n;
   bool signedIn=owner!=null&&session==owner;
   bool verified=signedIn&&balance!=null&&balance.verifiedOwner;
   var terms=verified&&!refreshing?OfferTerms():null;
   bool priced=terms!=null;
   refresh.Content=WalletCopy(refreshing?"正在刷新":signedIn&&(foreign||!priced)?"核对报价":"刷新额度");
   headline.Text=priced?WalletCopy("每份 ¥20 · 到账 ¥100 服务余额"):"";
   if(foreign&&priced){
    var unit=terms.unitFen.Value/100m;
    headline.Text+="\n"+SettingsCopy("参考价")+" "+ReferenceUsdt(unit)+" USDT / "+suffix.Text;
   }
   headline.Visibility=headline.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
   int? left=terms==null?null:terms.availablePacks;
   reward.Visibility=left>0?Visibility.Visible:Visibility.Collapsed;
   reward.Text=left>0?WalletCopy("每份合格实付赠 1 点生态权益值（ECV）"):"";
   var description=verified&&!refreshing?PackText():"";
   if(description==WalletCopy("暂未取得本人服务包账本"))description="";
   int separator=description.IndexOf(" · ",StringComparison.Ordinal);
   if(separator>0&&description.StartsWith(WalletCopy("通用服务余额")+" ",StringComparison.Ordinal)){
    int expiry=description.IndexOf(Environment.NewLine,StringComparison.Ordinal);
    description=description.Substring(0,separator)+(expiry<0?"":description.Substring(expiry));
   }
   packText.Text=description;
   packText.Visibility=description.Length==0?Visibility.Collapsed:Visibility.Visible;
   units.ToolTip=left.HasValue?WalletCopy(" · 还可购买 {0} 份",left).TrimStart(' ','·'):null;
   foreach(var child in choices.Children){
    var button=child as Button;
    if(button!=null)button.IsEnabled=!left.HasValue||int.Parse((string)button.Tag)<=left;
    if(button!=null){
     button.Background=Brushes.White;
     button.Content=button.Tag+(words[0].StartsWith("zh-")?" "+suffix.Text:"");
     AutomationProperties.SetName(button,button.Tag+" "+suffix.Text);
    }
   }
   bool ok=int.TryParse(quantity,out n)&&n>0&&n<=100&&quantity==n.ToString()&&(!left.HasValue||n<=left);
   purchase.IsEnabled=ok&&priced&&!foreign;
   var summary=refreshing?WalletCopy("正在刷新"):
    !signedIn?WalletCopy("请登录并刷新额度，取得本人份额后再核价"):
    !verified?WalletCopy("未取得本人权益，请刷新重试。"):
    !priced?WalletCopy("暂未取得有效报价，请重新核对。"):
    left==0?WalletCopy(balance.servicePacks.remainingPacks==0?"已达累计购买上限":"活动可购份额暂时不足"):
    !ok?WalletCopy("请输入 1 至 {0} 之间的整数",left??100):
    foreign?WalletCopy("未取得 USDT 报价，暂不能购买。"):
    WalletCopy("实付 ¥{0} · 到账 ¥{1} 服务余额",(terms.unitFen.GetValueOrDefault()*n/100m).ToString("0.##"),(terms.faceFen.GetValueOrDefault()*n/100m).ToString("0.##"));
   if(foreign&&!refreshing&&ok&&priced){
    // Convert the entire order once. A display equivalent never becomes a settlement quote.
    var total=terms.unitFen.Value*n/100m;
    summary=SettingsCopy("参考价")+" ¥"+total.ToString("0.##")+" ≈ "+ReferenceUsdt(total)+" USDT · "+summary;
   }
   var hint=purchase.IsEnabled?WalletCopy("前往钱包核对报价"):summary;
   purchase.ToolTip=hint;
   ToolTipService.SetShowOnDisabled(purchase,true);
   AutomationProperties.SetHelpText(purchase,hint);
   if(due.Text!=summary){
    due.Text=summary;
    if(AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)){
     var peer=UIElementAutomationPeer.CreatePeerForElement(due);
     if(peer!=null)peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
   }
  };
  packEstimate=render;
  cny.Click+=(s,e)=>{foreign=false;if(packEstimate==render)render();};
  usdt.Click+=(s,e)=>{foreign=true;if(packEstimate==render)render();};
  units.TextChanged+=(s,e)=>{if(packEstimate==render)render();};render();
  inner.Children.Add(limits);
  var buttons=new WrapPanel();
  buttons.Children.Add(purchase);
  if(owner!=null)buttons.Children.Add(refresh);
  inner.Children.Add(buttons);
 }
}
