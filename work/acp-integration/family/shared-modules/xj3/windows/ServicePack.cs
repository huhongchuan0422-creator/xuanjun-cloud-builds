using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Workspace {
 Action packEstimate;
 TextBlock packBonus;
 Button packPromotion;
 CenterSession.PackOfferTerms OfferTerms(){
  var pack=session!=null&&balance!=null&&balance.verifiedOwner?balance.servicePacks:null;
  if(pack==null||pack.currency!="CNY"||!pack.remainingPacks.HasValue||pack.remainingPacks<0||pack.remainingPacks>100)return null;
  var t=pack.offer;
  return t!=null&&t.scope=="platform"&&t.unitFen==2000&&t.ecvPerPack==1&&t.faceFen==10000&&t.maxPacks==100&&
   t.availablePacks.HasValue&&t.availablePacks>=0&&t.availablePacks<=pack.remainingPacks?t:null;
 }
 void RefreshPromotion(){
  if(packPromotion!=null){
   var pack=balance!=null&&balance.verifiedOwner?balance.servicePacks:null;
   if(session==null||pack==null&&balance!=null)packPromotion.Visibility=Visibility.Visible;
   else if(pack!=null&&pack.remainingPacks.HasValue)
    packPromotion.Visibility=pack.remainingPacks.Value==0?Visibility.Collapsed:Visibility.Visible;
  }
  var t=OfferTerms();
  if(packBonus!=null)packBonus.Text=t!=null&&t.availablePacks>0?"每份赠 1 点 ECV":"查看服务包权益";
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
  RefreshPromotion();info.Children.Add(caption);info.Children.Add(packBonus);row.Children.Add(info);
  var arrow=Text("›",22,true);arrow.Foreground=Brushes.White;arrow.Margin=new Thickness(12,0,0,0);arrow.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(arrow);
  var orange=new LinearGradientBrush(Color.FromRgb(255,144,35),Color.FromRgb(216,37,21),20);
  b.Content=new Border{CornerRadius=new CornerRadius(14),Background=orange,Child=row,Padding=new Thickness(8,5,9,5),MinWidth=188.2,MinHeight=50};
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
  var heading=(TextBlock)panel.Children[0];heading.Text="玄钧AI新服务包";
  heading.Margin=new Thickness(4,4,0,4);heading.VerticalAlignment=VerticalAlignment.Center;
  var line=new StackPanel{Orientation=Orientation.Horizontal};
  var cny=Btn("人民币",()=>{});var usdt=Btn("USDT",()=>{});
  bool foreign=false;
  foreach(var currency in new[]{cny,usdt}){
   currency.Width=78;currency.MinHeight=31;currency.Margin=new Thickness(2);
   currency.FontWeight=FontWeights.Bold;line.Children.Add(currency);
  }
  var titleRow=new Grid{MinHeight=37};
  panel.Children.RemoveAt(0);
  titleRow.Children.Add(heading);
  var pricingGroup=new GroupBox{Content=line,Focusable=false,
   Template=new ControlTemplate(typeof(GroupBox)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}};
  AutomationProperties.SetName(pricingGroup,"服务包计价");
  titleRow.Children.Add(new Border{Child=pricingGroup,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
   Margin=new Thickness(215,0,0,0),CornerRadius=new CornerRadius(10),Background=Ink("#e5eef9"),
   BorderBrush=Ink("#b8cde9"),BorderThickness=new Thickness(1)});
  panel.Children.Add(titleRow);
  var main=new StackPanel();
  var banner=new StackPanel();
  var reward=Text("",15);
  var headline=Text("",24,true);
  foreach(var label in new[]{Text("平台自营服务专用 · 长期有效 · 可分次使用",14),headline,reward}){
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
  inner.Children.Add(Text("选择份数",16,true));
  var choices=new WrapPanel();inner.Children.Add(choices);
  var units=new TextBox{Template=RoundedInput,Name="PackUnits",Width=72,Text=quantity,Height=33,MinHeight=33,Background=Brushes.White,BorderBrush=Ink("#b3c8ea"),Padding=new Thickness(6,3,6,3),Margin=new Thickness(4,3,6,9),VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center};
  System.Windows.Automation.AutomationProperties.SetName(units,"购买份数");
  Action selectUnits=()=>{
   heading.Visibility=Visibility.Hidden;
   mast.CornerRadius=new CornerRadius(16);
   scroll.Background=Brushes.White;
  };
  units.GotKeyboardFocus+=(s,e)=>selectUnits();
  foreach(int n in new[]{1,10}){
   var b=Btn(n+" 份",()=>{selectUnits();units.Text=n.ToString();});
   b.Width=n==1?44:51;
   b.Margin=n==1?new Thickness(1,2,3,6):new Thickness(4,2,4,6);
   b.Padding=new Thickness(7,4,7,4);b.Tag=n.ToString();choices.Children.Add(b);
  }
  choices.Children.Add(units);var suffix=Text("份");suffix.VerticalAlignment=VerticalAlignment.Center;choices.Children.Add(suffix);
  var due=Text("",14,true);due.Name="PackDue";due.Foreground=Ink("#1355b9");
  AutomationProperties.SetLiveSetting(due,AutomationLiveSetting.Polite);
  inner.Children.Add(new Border{Child=due,Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,4,4,9),Background=Ink("#eef5ff"),CornerRadius=new CornerRadius(5)});
  var purchase=Primary("购买服务包",()=>{});purchase.Padding=new Thickness(10.25,4,10.25,4);purchase.MinHeight=34.4;purchase.Margin=new Thickness(0,10.5,4,4);purchase.Name="PurchaseServicePack";purchase.ToolTip="前往钱包核对报价";
  purchase.Click+=async(s,e)=>{
   int n;var terms=OfferTerms();
   if(foreign||!purchase.IsEnabled||terms==null||!int.TryParse(units.Text,out n)||units.Text!=n.ToString()||n<1||n>terms.availablePacks)return;
   await PrepareWalletOrder(new[]{new WalletItem{key="service-pack",units=n}});
  };
  packEstimate=()=>{
   cny.Background=usdt.Foreground=foreign?Brushes.White:Ink("#143971");
   usdt.Background=cny.Foreground=foreign?Ink("#143971"):Brushes.White;
   AutomationProperties.SetItemStatus(cny,foreign?"":"已选择");
   AutomationProperties.SetItemStatus(usdt,foreign?"已选择":"");
   headline.Text=foreign?"每份 USDT 报价待核 · 到账 ¥100 服务余额":"每份 ¥20 · 到账 ¥100 服务余额";
   quantity=units.Text;
   int n;
   var terms=OfferTerms();
   int? left=terms==null?null:terms.availablePacks;
   reward.Text=left==0?"当前暂无可购份额":"每份合格实付赠 1 点生态权益值（ECV）";
   if(left.HasValue)packText.Text=PackText()+" · 还可购买 "+left+" 份";
   packText.Visibility=left>0?Visibility.Collapsed:Visibility.Visible;
   units.ToolTip=packText.Text;
   foreach(var child in choices.Children){
    var button=child as Button;
    if(button!=null)button.IsEnabled=!left.HasValue||int.Parse((string)button.Tag)<=left;
    if(button!=null)button.Background=Brushes.White;
   }
   bool ok=int.TryParse(quantity,out n)&&n>0&&n<=100&&quantity==n.ToString()&&(!left.HasValue||n<=left);
   purchase.IsEnabled=ok&&terms!=null&&!foreign;
   purchase.ToolTip=terms==null?"请登录并刷新额度，取得本人份额后再核价":"前往钱包核对报价";
   var summary=left==0?(balance.servicePacks.remainingPacks==0?"已达累计购买上限":"活动可购份额暂时不足"):
    !ok?"请输入 1 至 "+(left??100)+" 之间的整数":
    foreign?"未取得 USDT 报价，暂不能购买。":
    terms==null?"已选 "+n+" 份 · 预计应付 ¥"+(20*n)+" · 预计获得 ¥"+(100*n)+" 服务余额（试算）":
    "实付 ¥"+(terms.unitFen.GetValueOrDefault()*n/100m).ToString("0.##")+" · 到账 ¥"+(100*n)+" 服务余额";
   if(due.Text!=summary){
    due.Text=summary;
    if(AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)){
     var peer=UIElementAutomationPeer.CreatePeerForElement(due);
     if(peer!=null)peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
   }
  };
  cny.Click+=(s,e)=>{foreign=false;if(packEstimate!=null)packEstimate();};
  usdt.Click+=(s,e)=>{foreign=true;if(packEstimate!=null)packEstimate();};
  units.TextChanged+=(s,e)=>{if(packEstimate!=null)packEstimate();};packEstimate();
  var limits=Text("每人累计限购 100 份。服务余额不可提现，不抵第三方费用或任务协作保证金。",14);
  limits.ToolTip="每人累计实付上限 ¥2,000，不能与抵扣券同用。赠点受活动总量限制，用余额消费不重复赠点。";
  inner.Children.Add(limits);
  var buttons=new WrapPanel();
  buttons.Children.Add(purchase);
  if(session!=null){
   var menu=new ContextMenu();var refresh=new MenuItem{Header="刷新额度"};
   refresh.Click+=async(o,e)=>await RefreshAccount();menu.Items.Add(refresh);
   main.ContextMenu=menu;
  }
  inner.Children.Add(buttons);
 }
}
