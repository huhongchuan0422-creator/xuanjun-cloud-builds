using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// Wallet pages and view invalidation adapted from shared-modules/xj3/windows/Wallet.cs.
// Keep this host's money tiles, session and language helpers.
partial class Workspace {
 enum WalletPage { Gift, Pack, Stored, Earnings, Recharge, StoredWithdraw, EarningsWithdraw, Orders }
 int walletViewEpoch;
 Action clearWalletRecords;
 Action dismissCouponSource;
 Action refreshStatement;
 sealed class StatementDates { public DateTime? Start,End; }
 readonly System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,StatementDates> statementDates=
  new System.Runtime.CompilerServices.ConditionalWeakTable<CenterSession,StatementDates>();
 void InvalidateWalletRecords(){
  walletViewEpoch++;
  if(clearWalletRecords!=null)clearWalletRecords();
 }
 void ClearWalletRecords(){InvalidateWalletRecords();clearWalletRecords=null;refreshStatement=null;}
#if UNIFIED
 const string PersonalOrderPayer="通用版 · 个人订单 · 付款方为本人";
#endif

 // Keep the rounded stroke inside the clickable bounds at fractional desktop scaling.
 static readonly ControlTemplate WalletActionFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
  SoftButtonMarkup.Replace("<Grid>","<Grid Background='Transparent' SnapsToDevicePixels='False'>")
   .Replace("<Border x:Name=","<Border Margin='1' x:Name="));
 Button WalletLink(string title,string name,Action click){
  var link=Btn(Translate(title),click);link.Name=name;
  if(name=="WalletRecharge"||name=="WalletStoredWithdraw"||name=="WalletEarningsWithdraw"){
   link.BorderThickness=new Thickness(1);
   link.Template=WalletActionFace;
  }
  if(name=="WalletRecharge"){
   var notice=WalletRechargeNotice();
   link.ToolTip=notice;
   System.Windows.Automation.AutomationProperties.SetHelpText(link,notice);
  }
  return link;
 }
 string WalletRechargeNotice(){
  return WalletCopy(session==null?"登录后查看本人余额与流水":"充值服务暂不可用。");
 }
 string WalletIncomeText(CenterSession.Statement report){
  var amounts=new List<string>();
  if(report!=null){
   if(report.earningsFen>=0&&report.earningsFen<=9007199254740991L)
    amounts.Add(WalletCopy("人民币")+" "+WalletIncomeYuan(report.earningsFen));
   var usdt=report.earningsUsdt;
   if(usdt>=0&&decimal.Round(usdt.Value,6)==usdt.Value)
    amounts.Add("USDT "+usdt.Value.ToString("0.00####",CultureInfo.InvariantCulture));
  }
  return amounts.Count==0?WalletCopy("暂未取得本人明细"):String.Join("  ",amounts);
 }
 string WithdrawableText(CenterSession.Statement report){
  var amounts=new List<string>();
  if(report!=null){
   var cny=report.withdrawableFen;
   var usdt=report.withdrawableUsdt;
   if(cny>=0&&cny<=9007199254740991L&&cny<=report.earningsFen&&report.earningsFen<=9007199254740991L)
    amounts.Add(WalletCopy("人民币")+" "+WalletIncomeYuan(cny));
   if(usdt>=0&&usdt<=report.earningsUsdt&&decimal.Round(usdt.Value,6)==usdt.Value)
    amounts.Add("USDT "+usdt.Value.ToString("0.00####",CultureInfo.InvariantCulture));
  }
  return WalletCopy("可提现：{0}",amounts.Count==0?"—":String.Join(" · ",amounts));
 }
 void WalletLinks(Border gift,Border packages,Border stored,Border earnings){
  var stack=(StackPanel)gift.Child;var title=stack.Children[0];stack.Children.RemoveAt(0);
  var detail=WalletLink("抵扣券","WalletGiftDetail",()=>ShowWalletPage(WalletPage.Gift));
  detail.Content=title;detail.MinHeight=25;detail.BorderThickness=new Thickness(0);detail.ToolTip=WalletCopy("明细");detail.Padding=detail.Margin=new Thickness(0);stack.Children.Insert(0,detail);
  var packActions=new WrapPanel();
  packActions.Children.Add(Btn(WalletCopy("选购服务包"),()=>ShowView("玄钧AI新服务包")));
  packActions.Children.Add(WalletLink("明细","WalletPackDetail",()=>ShowWalletPage(WalletPage.Pack)));
  ((StackPanel)packages.Child).Children.Add(packActions);
  stored.MinHeight=earnings.MinHeight=131;
  ((StackPanel)stored.Child).Children.Add(new WrapPanel{Children={
   WalletLink("充值","WalletRecharge",()=>ShowWalletPage(WalletPage.Recharge)),
   WalletLink("提现","WalletStoredWithdraw",()=>ShowWalletPage(WalletPage.StoredWithdraw)),
   WalletLink("明细","WalletStoredDetail",()=>ShowWalletPage(WalletPage.Stored))}});
  var earningsBody=(StackPanel)earnings.Child;
  var withdrawable=Text(WithdrawableText(null));
  withdrawable.Margin=new Thickness(4,0,4,2);
  earningsBody.Children.Add(withdrawable);
  earningsBody.Children.Add(new WrapPanel{Children={
   WalletLink("提现","WalletEarningsWithdraw",()=>ShowWalletPage(WalletPage.EarningsWithdraw)),
   WalletLink("明细","WalletEarningsDetail",()=>ShowWalletPage(WalletPage.Earnings))}});
  foreach(var tile in new[]{stored,earnings,packages}){
   foreach(var area in ((StackPanel)tile.Child).Children.OfType<WrapPanel>())
    foreach(var item in area.Children.OfType<Button>()){
     item.MinHeight=31;
     item.Padding=item.Template==WalletActionFace?new Thickness(8,3,8,3):new Thickness(9,4,9,4);
     item.Margin=new Thickness(4,2,2,2);
    }
  }
  ShowPersonalWalletStatement(gift,earnings,withdrawable);
 }
 void ShowPersonalWalletStatement(Border gift=null,Border earnings=null,TextBlock withdrawable=null){
  var recordCard=Card(WalletCopy("订单与流水"),"");recordCard.Padding=new Thickness(11,6,10,9);recordCard.CornerRadius=new CornerRadius(8);
  recordCard.Margin=new Thickness(5,7,5,6);
  var records=(StackPanel)recordCard.Child;records.Children.Clear();
  var openOrders=WalletLink("订单与流水","WalletOrders",()=>ShowWalletPage(WalletPage.Orders));
  openOrders.FontSize=14;openOrders.RenderTransform=new System.Windows.Media.TranslateTransform(-3,0);
  openOrders.Foreground=Ink("#10243f");openOrders.Padding=new Thickness(0);openOrders.FontWeight=FontWeights.Bold;openOrders.MinHeight=23;
  openOrders.BorderThickness=new Thickness(0);openOrders.ToolTip=WalletCopy("订单账单");records.Children.Add(openOrders);
  var filters=new WrapPanel{UseLayoutRounding=true,SnapsToDevicePixels=true};
  var start=new DatePicker{Name="WalletStatementFrom",FontSize=14};
  var end=new DatePicker{Name="WalletStatementTo",FontSize=14};
  var results=new StackPanel();var owner=session;
  var ownerId=owner==null?null:owner.Id;
  Button query=null;
  Func<bool> isCurrent=()=>owner!=null&&session==owner&&owner.Id==ownerId&&currentView==labels["wallet"]&&results.IsLoaded&&panel.Children.Contains(recordCard);
  bool readingStatement=false,resumeStatement=false;
  Action<bool> readStatement=null;
  string statementNotice=null;
  CenterSession.StatementPage firstStatementPage=null;
  // Preserve only date filters on a page switch, never the account's statement rows.
  var dates=owner==null?new StatementDates():statementDates.GetValue(owner,key=>new StatementDates());
  start.SelectedDate=dates.Start;end.SelectedDate=dates.End;
  start.SelectedDateChanged+=(s,e)=>{if(owner==session)dates.Start=start.SelectedDate;};
  end.SelectedDateChanged+=(s,e)=>{if(owner==session)dates.End=end.SelectedDate;};
  var income=earnings==null?null:(TextBlock)((StackPanel)earnings.Child).Children[1];
  // Reserve four amounts, the exchange note and the first ticket row.
  var totals=new StackPanel{MinHeight=130};
  var tickets=new WrapPanel{Margin=new Thickness(0,2,0,0),MinHeight=66};
  if(gift!=null){
   var giftBody=(StackPanel)gift.Child;
   giftBody.Children.Insert(2,totals);giftBody.Children.Insert(3,tickets);
   // Preserve only layout while the account snapshot is cleared. At a new
   // width the tickets must be free to reflow, including back to one row.
   gift.SizeChanged+=(sender,e)=>{
    if(e.WidthChanged)gift.MinHeight=0;
   };
  }
  int statementVersion=0;
  ScrollChangedEventHandler onLedgerScroll=null;
  Action clear=()=>{
   ++statementVersion;
   if(gift!=null&&gift.IsLoaded){
    gift.MinHeight=gift.ActualHeight;
    if(walletEcvText!=null)walletEcvText.MinHeight=walletEcvText.ActualHeight;
   }
   if(dismissCouponSource!=null)dismissCouponSource();
   if(onLedgerScroll!=null){scroll.ScrollChanged-=onLedgerScroll;onLedgerScroll=null;}
   results.Children.Clear();tickets.Children.Clear();totals.Children.Clear();
   if(income!=null)income.Text="";
   if(withdrawable!=null)withdrawable.Text=WithdrawableText(null);
  };
  clearWalletRecords=()=>{
   resumeStatement=true;
   readingStatement=false;
   query.IsEnabled=true;
   firstStatementPage=null;statementNotice=null;clear();
  };
  refreshStatement=()=>{
   clear();
   if(owner==null||session!=owner||owner.Id!=ownerId||currentView!=labels["wallet"])return;
   var verified=balance!=null&&balance.verifiedOwner?balance:null;
   var report=verified==null?null:verified.statement;
   if(withdrawable!=null)withdrawable.Text=WithdrawableText(report);
   if(gift!=null)RenderWalletVouchers(verified,totals,tickets);
   if(income!=null){
    WalletAmountStyle(income);
    income.Text=WalletIncomeText(report);
   }
   if(report!=null){
    if(storedText!=null&&report.storedUsdt>=0&&decimal.Round(report.storedUsdt.Value,6)==report.storedUsdt.Value){
     var yuan=StoredText();
     storedText.Text=(yuan.StartsWith("¥")?WalletCopy("人民币")+" "+yuan+"  ":"")+"USDT "+report.storedUsdt.Value.ToString("0.00####",CultureInfo.InvariantCulture);
    }
   }
   if(start.SelectedDate>end.SelectedDate){results.Children.Add(Text(WalletCopy("结束日期早于开始日期")));return;}
   // Activated already reads the account. Resume the separate first page only
   // when that verified foreground snapshot did not include statement rows.
   if(resumeStatement&&IsActive&&isCurrent()&&verified!=null){
    resumeStatement=false;
    if(report==null||report.entries==null){readStatement(true);return;}
   }
   if(statementNotice!=null){results.Children.Add(Text(WalletCopy(statementNotice)));return;}
   var firstEntries=firstStatementPage!=null?firstStatementPage.entries:report!=null?report.entries:null;
   if(firstEntries==null){results.Children.Add(Text(WalletCopy("暂未取得本人流水")));return;}
   Action<bool,string[]> line=(heading,values)=>{
    var table=new Grid();
    int col=0;
    foreach(int weight in new[]{213,70,173,121,331,92})table.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
    foreach(string value in values){
     var cell=Text(heading?WalletCopy(value):value,13,heading);if(!heading)cell.Foreground=Ink("#18324f");cell.Margin=new Thickness(8,4,4,4);
     Grid.SetColumn(cell,col++);table.Children.Add(cell);
    }
    results.Children.Add(new Border{Child=table,BorderBrush=Ink("#dbe9fb"),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(0,2,0,2)});
   };
   line(true,new[]{"发生时间","类型","项目","关联单号","金额","状态"});
   var first=start.SelectedDate;var last=end.SelectedDate;
   var cursor=firstStatementPage!=null?firstStatementPage.nextCursor:report!=null?report.nextCursor:null;
   var generation=statementVersion;
   bool reading=false;
   var visited=new HashSet<string>();
   Action<CenterSession.Entry[]> append=entries=>{
    foreach(var entry in entries.Where(x=>x!=null&&x.at>0&&x.at<=253402271999L).OrderByDescending(x=>x.at)){
     var date=DateTimeOffset.FromUnixTimeSeconds(entry.at).UtcDateTime.AddHours(8);
     if(date.Date<first||date.Date>last)continue;
     line(false,new[]{date.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture),WalletCopy(entry.kind),entry.kind=="流水"&&entry.title=="储值余额变动"?WalletCopy(entry.title):entry.title,entry.VisibleReference(),entry.amount,WalletCopy(entry.status)});
    }
    if(cursor==null&&results.Children.Count==1)results.Children.Add(Text(WalletCopy("暂无符合条件的流水。")));
   };
   append(firstEntries);
   if(cursor==null)return;
   Func<bool> active=()=>generation==statementVersion&&session==owner&&balance==verified&&
    currentView==labels["wallet"]&&results.IsLoaded;
   Action loadMore=async()=>{
    if(reading||!active())return;
    reading=true;
    try{
     while(active()&&cursor!=null&&(results.Children.Count==1||scroll.ScrollableHeight-scroll.VerticalOffset<100)){
      if(!visited.Add(cursor))throw new InvalidDataException();
      var page=await Task.Run(()=>owner.StatementAfter(cursor));
      if(!active())return;
      cursor=page.nextCursor;
      append(page.entries);
      results.UpdateLayout();
     }
    }catch(CenterSession.Expired){if(active())ForgetAccount();}
    catch{
     if(active()){
      cursor=null;
      results.Children.Add(Text(WalletCopy("后续流水未加载，请重新查询。")));
     }
    }finally{reading=false;}
   };
   onLedgerScroll=(s,e)=>loadMore();
   scroll.ScrollChanged+=onLedgerScroll;
   Dispatcher.BeginInvoke(loadMore,System.Windows.Threading.DispatcherPriority.Loaded);
  };
  var calendarButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Grid Background='Transparent'>
  <Path Stroke='#18324f' StrokeThickness='1' HorizontalAlignment='Center' VerticalAlignment='Center'
        Data='M 0.5,2.5 H 10.5 V 11.5 H 0.5 Z M 0.5,4.5 H 10.5 M 2.5,0.5 V 3 M 8.5,0.5 V 3'/>
 </Grid>
</ControlTemplate>");
  var filterButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border Name='Frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
         BorderThickness='1' CornerRadius='5' SnapsToDevicePixels='True'>
  <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Frame' Property='Background' Value='#f1f6fc'/></Trigger>
  <Trigger Property='IsPressed' Value='True'><Setter TargetName='Frame' Property='Background' Value='#e6effb'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Frame' Property='Background' Value='#f1f6fc'/></Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#0759c7'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
  // Use a single placeholder. The OS theme's watermark can extend outside the localized hint.
  var dateInputTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='DatePickerTextBox'>
 <Border Background='White' Padding='3,0,0,0'>
  <ScrollViewer x:Name='PART_ContentHost' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
 </Border>
</ControlTemplate>");
  var filterOutline=Ink("#c8d7e9");var filterText=Ink("#18324f");
  // Match the date field's type size and button height without stretching the popup.
  var days=new Style(typeof(System.Windows.Controls.Primitives.CalendarDayButton));
  days.Setters.Add(new Setter(Control.FontSizeProperty,start.FontSize));
  days.Setters.Add(new Setter(FrameworkElement.MinHeightProperty,24d));
  days.Setters.Add(new Setter(FrameworkElement.MinWidthProperty,24d));
  var calendarStyle=new Style(typeof(System.Windows.Controls.Calendar));
  calendarStyle.Setters.Add(new Setter(System.Windows.Controls.Calendar.CalendarDayButtonStyleProperty,days));
  foreach(var entry in new[]{start,end}){
   entry.CalendarStyle=calendarStyle;
   bool first=entry==start;
   var label=Text(first?WalletCopy("开始日期"):WalletCopy("结束日期"));label.Foreground=filterText;
   label.VerticalAlignment=VerticalAlignment.Center;label.Margin=first?new Thickness(0,4,3,4):new Thickness(5,4,4,4);
   var field=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   field.Children.Add(label);
   var region=new Grid{Width=first?124:123,Height=31,VerticalAlignment=VerticalAlignment.Center,
    Background=System.Windows.Media.Brushes.White,SnapsToDevicePixels=true};
   entry.Margin=new Thickness(1);entry.BorderThickness=new Thickness(0);entry.Foreground=filterText;
   System.Windows.Automation.AutomationProperties.SetName(entry,label.Text);
   region.Children.Add(entry);
   Action applyCalendar=()=>{
    if(entry.Template==null)return;
    var drop=entry.Template.FindName("PART_Button",entry) as Button;
    if(drop!=null){
     drop.Template=calendarButton;
     drop.Width=22;drop.Height=24;drop.MinWidth=0;drop.MinHeight=0;
     drop.VerticalAlignment=VerticalAlignment.Center;
     drop.Margin=new Thickness(0,0,3,0);
     System.Windows.Automation.AutomationProperties.SetName(drop,label.Text);
    }
    var input=entry.Template.FindName("PART_TextBox",entry) as System.Windows.Controls.Primitives.DatePickerTextBox;
    if(input!=null){
     input.Template=dateInputTemplate;input.VerticalContentAlignment=VerticalAlignment.Center;
     input.FontSize=entry.FontSize;
     input.BorderThickness=new Thickness(0);input.Foreground=filterText;
    }
   };
   entry.ApplyTemplate();applyCalendar();entry.Loaded+=(s,e)=>applyCalendar();
   // UI Automation invokes a calendar day without sending the mouse-up
   // that normally dismisses the native DatePicker popup.
   UIElement calendarBody=null;
   RoutedEventHandler dayChosen=(s,e)=>{
    var day=e.OriginalSource as System.Windows.Controls.Primitives.CalendarDayButton;
    if(day!=null&&day.IsEnabled&&day.DataContext is DateTime&&entry.SelectedDate==(DateTime)day.DataContext)
     entry.IsDropDownOpen=false;
   };
   entry.CalendarOpened+=(s,e)=>{
    (first?end:start).IsDropDownOpen=false;
    var popup=entry.Template.FindName("PART_Popup",entry) as System.Windows.Controls.Primitives.Popup;
    calendarBody=popup==null?null:popup.Child;
    if(calendarBody!=null)calendarBody.AddHandler(Button.ClickEvent,dayChosen,true);
   };
   entry.CalendarClosed+=(s,e)=>{
    if(calendarBody!=null)calendarBody.RemoveHandler(Button.ClickEvent,dayChosen);
    calendarBody=null;
   };
   var format=WalletCopy("年 /月/日");
   var hintLabel=SizedText(format,format.Length>8?11:13,false);
   hintLabel.TextWrapping=TextWrapping.NoWrap;hintLabel.Margin=new Thickness(0);
   hintLabel.Foreground=filterText;hintLabel.Background=System.Windows.Media.Brushes.White;
   var hint=new Viewbox{Child=hintLabel,Stretch=System.Windows.Media.Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
    IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,
    Margin=new Thickness(12,0,28,0)};
   if(entry.SelectedDate.HasValue)hint.Visibility=Visibility.Collapsed;
   entry.SelectedDateChanged+=(s,e)=>hint.Visibility=entry.SelectedDate.HasValue?Visibility.Collapsed:Visibility.Visible;
   entry.IsKeyboardFocusWithinChanged+=(s,e)=>hint.Visibility=entry.IsKeyboardFocusWithin||entry.SelectedDate.HasValue?Visibility.Collapsed:Visibility.Visible;
   region.Children.Add(hint);
   // Keep the frame above the native DatePicker chrome without intercepting its mouse input.
   var outline=new Border{BorderBrush=filterOutline,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),
    SnapsToDevicePixels=true,IsHitTestVisible=false};
   Action updateOutline=()=>outline.BorderBrush=entry.IsKeyboardFocusWithin||entry.IsDropDownOpen?Ink("#0759c7"):filterOutline;
   entry.IsKeyboardFocusWithinChanged+=(s,e)=>updateOutline();
   entry.CalendarOpened+=(s,e)=>updateOutline();
   entry.CalendarClosed+=(s,e)=>updateOutline();
   region.Children.Add(outline);
   field.Children.Add(region);
   filters.Children.Add(field);
  }
  readStatement=async reuseSnapshot=>{
   if(!isCurrent()||readingStatement)return;
   if(start.SelectedDate>end.SelectedDate){refreshStatement();return;}
   resumeStatement=false;
   readingStatement=true;
   query.IsEnabled=false;
   // Deactivation invalidates in-flight reads, not future clicks on the same page.
   int readGeneration=accountGeneration,readEpoch=walletViewEpoch;
   Func<bool> currentRead=()=>isCurrent()&&readEpoch==walletViewEpoch&&readGeneration==accountGeneration;
   firstStatementPage=null;
   statementNotice="正在读取流水…";
   refreshStatement();
   try{
    // Some deployments expose the first page only in the authenticated
    // benefits snapshot and require a cursor on every statement_page request.
    var latest=reuseSnapshot?balance:await Task.Run(()=>owner.Read());
    if(!currentRead())return;
    if(latest==null||!latest.verifiedOwner){
     statementNotice="暂未取得本人流水，请重新查询。";
     return;
    }
    balance=latest;
    if(latest.statement!=null&&latest.statement.entries!=null){
     statementNotice=null;
     return;
    }
    // Only a verified snapshot without a page may need the separate reader.
    try{
     var page=await Task.Run(()=>owner.StatementFirst());
     if(!currentRead())return;
     firstStatementPage=page;
     statementNotice=null;
     return;
    }catch(CenterSession.StatementPageUnsupported){
     if(currentRead())statementNotice="暂未取得本人流水，请重新查询。";
    }catch(CenterSession.WalletRejected){
     // The authenticated snapshot omitted the statement and the separate
     // reader refused this request. No other resource may stand in for it.
     if(currentRead())statementNotice="暂未取得本人流水，请重新查询。";
    }
   }catch(CenterSession.Expired){
    if(currentRead())ForgetAccount();
   }catch(CenterSession.AccountServiceUnavailable){
    if(currentRead())statementNotice="流水服务暂不可用，请稍后重新查询。";
   }catch{
    if(currentRead())statementNotice="暂时无法读取流水，请重新查询。";
   }finally{
    if(isCurrent()&&readEpoch==walletViewEpoch){
     readingStatement=false;
     query.IsEnabled=true;
     if(readGeneration!=accountGeneration)statementNotice=null;
     RefreshWalletText();
    }
   }
  };
  query=Btn(WalletCopy("查询"),()=>readStatement(false));query.Name="WalletStatementQuery";
  var reset=Btn(WalletCopy("清除"),()=>{start.IsDropDownOpen=end.IsDropDownOpen=false;start.SelectedDate=null;end.SelectedDate=null;if(refreshStatement!=null)refreshStatement();});
  reset.Name="WalletStatementClear";
  query.MinWidth=42;reset.MinWidth=41;query.Margin=new Thickness(8,4,4,4);
  foreach(var command in new[]{query,reset}){
   command.Template=filterButton;command.FontFamily=NativeTypeface;command.FontSize=NativeBody;
   command.Padding=new Thickness(7,0,7,0);
   command.MinHeight=29;command.Height=Double.NaN;command.VerticalAlignment=VerticalAlignment.Center;
   command.Foreground=filterText;command.BorderBrush=filterOutline;
   filters.Children.Add(command);
  }
  results.Margin=new Thickness(0,6,0,0);records.Children.Add(filters);records.Children.Add(results);
  if(gift!=null){refreshStatement();return;}
  if(results.IsLoaded){readStatement(false);return;}
  RoutedEventHandler onReady=null;
  onReady=(s,e)=>{results.Loaded-=onReady;readStatement(false);};
  results.Loaded+=onReady;
 }
 void RenderWalletVouchers(CenterSession.Benefits verified,StackPanel totals,WrapPanel tickets){
   var report=verified==null?null:verified.statement;
   var invites=verified==null||verified.invitationCouponsAvailable==false?null:verified.invitationCoupons;
   var coupon=verified==null?null:verified.coupon;
   var now=Now();
   bool incomplete=verified!=null&&verified.walletVouchersComplete==false;
   bool activeNew=coupon!=null&&coupon.currency=="CNY"&&coupon.usable&&coupon.expires>now&&coupon.expires<253401000000L&&coupon.remainingFen>0&&coupon.remainingFen<=100000&&coupon.remainingUses>0&&coupon.remainingUses<=5;
   bool activeInvites=invites!=null&&invites.nextExpiry>now&&invites.nextExpiry<253401000000L&&invites.faceFen==10000&&invites.count>0&&invites.count<=50;
   if(activeNew&&(nextExpiry==0||coupon.expires<nextExpiry))nextExpiry=coupon.expires;
   if(activeInvites&&(nextExpiry==0||invites.nextExpiry.Value<nextExpiry))nextExpiry=invites.nextExpiry.Value;
   // The authenticated summary reports the newcomer residual and the number of
   // unused, single-use invitation tickets independently of the optional history.
   // An omitted coupon is indistinguishable from a null coupon in this legacy
   // DTO. Never interpret an unreported source as a zero balance.
   bool firstKnown=activeNew||coupon!=null&&coupon.currency=="CNY"&&!coupon.usable&&
    coupon.expires>0&&coupon.expires<253401000000L&&(coupon.expires<=now||coupon.remainingUses==0||coupon.remainingFen==0);
   bool invitesKnown=activeInvites||invites!=null&&invites.faceFen==10000&&invites.count==0&&!invites.nextExpiry.HasValue;
   long? available=null;
   if(activeNew||activeInvites)
    available=(activeNew?coupon.remainingFen:0L)+(activeInvites?invites.faceFen*(long)invites.count:0L);
   else if(!incomplete&&verified!=null&&verified.empty&&coupon==null&&invitesKnown)
    available=0;
   bool lowerBound=available>0&&(incomplete||!firstKnown||!invitesKnown);
   var vouchers=verified==null||incomplete?null:verified.walletVouchers;
   Func<CenterSession.WalletVoucher,bool> validRow=v=>v!=null&&v.issuedAt>0&&v.issuedAt<=now&&v.expires>v.issuedAt&&v.expires<253401000000L&&
    (v.kind=="newcomer"||v.kind=="invitation")&&v.faceFen>0&&v.faceFen<=100000&&
    (v.state=="used"||v.state=="expired"||v.state=="available"&&v.expires>now)&&
    (v.spentFen>=0&&v.spentFen<=v.faceFen||v.state=="used"&&!v.spentFen.HasValue)&&
    (v.state!="available"||v.spentFen<v.faceFen);
   bool hasVoucherRows=vouchers!=null&&vouchers.All(validRow);
   // A single verified newcomer record is not an exhaustive invitation ledger.
   var single=incomplete&&verified.verifiedOwner&&verified.rule=="WEB-23"&&firstKnown?verified.newcomerVoucher:null;
   if(single!=null){
    var expected=activeNew?"available":coupon.remainingFen==0||coupon.remainingUses==0?"used":"expired";
    if(!validRow(single)||single.kind!="newcomer"||single.faceFen!=100000||!single.spentFen.HasValue||
       single.expires-single.issuedAt!=90L*86400||coupon.expires!=single.expires||single.state!=expected||
       coupon.remainingFen!=single.faceFen-single.spentFen.Value)single=null;
   }
   if(hasVoucherRows){
    var remaining=vouchers.Where(v=>v.state=="available").Sum(v=>v.faceFen-v.spentFen.Value);
    if(available.HasValue&&(remaining<available.Value||!lowerBound&&remaining!=available.Value))hasVoucherRows=false;
    else{available=remaining;lowerBound=false;}
   }
   if(hasVoucherRows){
    foreach(var group in vouchers.GroupBy(v=>new{v.kind,v.faceFen}).OrderByDescending(g=>g.Key.faceFen)){
     var items=group.ToArray();
     var expiry=items.Where(v=>v.state=="available").Select(v=>v.expires).DefaultIfEmpty(0).Min();
     if(expiry>0&&(nextExpiry==0||expiry<nextExpiry))nextExpiry=expiry;
     tickets.Children.Add(Ticket(group.Key.faceFen,items.Count(v=>v.state=="available"),group.Key.kind=="invitation",expiry,items));
    }
    if(vouchers.Length==0)tickets.Children.Add(Text(WalletCopy("暂无发放记录")));
   }else{
    // WEB-23 always issues one ¥1,000 newcomer voucher. remainingFen is
    // the residual after redemptions, never its face value.
    if(single!=null){
     var usable=single.state=="available";
     tickets.Children.Add(Ticket(single.faceFen,usable?1:0,false,usable?single.expires:0,new[]{single}));
    }else if(activeNew&&verified.rule=="WEB-23")tickets.Children.Add(Ticket(100000,1,false,coupon.expires));
    if(activeInvites)tickets.Children.Add(Ticket(invites.faceFen,invites.count,true,invites.nextExpiry.Value));
   }
   bool tracked=!incomplete&&report!=null&&report.couponReceivedFen>=0&&report.couponReceivedFen<=9007199254740991L&&report.couponSpentFen>=0&&report.couponExpiredFen>=0&&
    report.couponSpentFen<=report.couponReceivedFen&&report.couponExpiredFen<=report.couponReceivedFen-report.couponSpentFen&&
    (!available.HasValue||report.couponReceivedFen-report.couponSpentFen-report.couponExpiredFen==available||
     lowerBound&&report.couponReceivedFen-report.couponSpentFen-report.couponExpiredFen>=available);
   long? received=null,spent=null,expired=null;
   bool receivedMinimum=false,spentMinimum=false,expiredMinimum=false;
   if(tracked){
    received=report.couponReceivedFen.Value;spent=report.couponSpentFen.Value;expired=report.couponExpiredFen.Value;
    available=received-spent-expired;lowerBound=false;
   }else if(hasVoucherRows){
    received=vouchers.Sum(v=>v.faceFen);
    var known=vouchers.Where(v=>v.spentFen.HasValue).ToArray();
    spent=known.Sum(v=>v.spentFen.Value);
    expired=known.Where(v=>v.state!="available").Sum(v=>v.faceFen-v.spentFen.Value);
    if(known.Length!=vouchers.Length){
     spentMinimum=expiredMinimum=true;
     if(spent==0)spent=null;
     if(expired==0)expired=null;
    }
   }else if(verified!=null&&verified.rule=="WEB-23"&&(activeNew||activeInvites||single!=null)){
    // Active tickets only prove a minimum issuance. Face value is never
    // used as the remaining balance or as the amount already redeemed.
    received=(activeNew||single!=null?100000L:0L)+(activeInvites?invites.faceFen*(long)invites.count:0L);
    receivedMinimum=true;
    if(single!=null){
     if(single.spentFen>0){spent=single.spentFen;spentMinimum=true;}
     if(single.state!="available"&&single.spentFen<single.faceFen){
      expired=single.faceFen-single.spentFen.Value;expiredMinimum=true;
     }
    }else if(activeNew&&coupon.remainingFen<100000){
     spent=100000L-coupon.remainingFen;
     spentMinimum=true;
    }
   }
   if(currentView==labels["wallet"]&&summaryText!=null)summaryText.Visibility=tracked||hasVoucherRows||activeNew||activeInvites||single!=null?
    Visibility.Collapsed:Visibility.Visible;
   {
    Action<string,long?> amount=(caption,fen)=>{
     var row=new WrapPanel{Margin=new Thickness(4,1,0,1)};
     var amountLabel=Text(WalletCopy(caption));
     amountLabel.Foreground=Ink(caption=="可用券额"?"#536c89":"#18324f");
     amountLabel.MinWidth=56;
     amountLabel.VerticalAlignment=VerticalAlignment.Center;
     amountLabel.Margin=new Thickness(0,0,6,0);
     row.Children.Add(amountLabel);
     bool minimum=caption=="可用券额"?lowerBound:caption=="累计获赠"?receivedMinimum:
      caption=="已消费"?spentMinimum:expiredMinimum;
     var value=SizedText(fen.HasValue?(minimum?"≥ ¥":"¥")+(fen.Value/100m).ToString("N2"):"—",caption=="可用券额"?18:13,caption=="可用券额");
     value.Foreground=Ink("#123c74");
     value.Margin=new Thickness(0,1,6,1);
     value.VerticalAlignment=VerticalAlignment.Center;
     row.Children.Add(value);
     if(fen.HasValue){
      // The CNY label carries the lower bound. Use the same approximate conversion as the voucher.
      var conversion="≈ "+ReferenceUsdt(fen.Value/100m);
      var equivalent=Text(conversion+" USDT",12);
      equivalent.Margin=new Thickness(0);equivalent.VerticalAlignment=VerticalAlignment.Center;
      equivalent.Foreground=Ink("#536c89");
      row.Children.Add(equivalent);
     }
     totals.Children.Add(row);
    };
    amount("可用券额",available);amount("累计获赠",received);
    amount("已消费",spent);amount("已失效",expired);
    if(incomplete)totals.Children.Add(Text(WalletCopy("邀请券")+" · "+WalletCopy("暂未取得逐券来源明细。"),12));
    if(available.HasValue)totals.Children.Add(Text(WalletCopy("同一券额按 1 USDT = ¥{0} 折算，不重复累计。","6.75"),12));
   }
 }
 Button Ticket(long fen,int count,bool invited,long expiry,CenterSession.WalletVoucher[] items=null){
  var body=new StackPanel();var row=new WrapPanel();
  var value=SizedText("¥"+(fen/100m).ToString(fen%100==0?"N0":"N2",CultureInfo.InvariantCulture),16,true);value.Foreground=Ink("#7b4213");row.Children.Add(value);
  value.Margin=new Thickness(0,0,5,0);
  var equivalent=SizedText("≈ "+ReferenceUsdt(fen/100m)+" USDT",11,false);
  equivalent.VerticalAlignment=VerticalAlignment.Center;equivalent.Margin=new Thickness(0);
  equivalent.Foreground=Ink("#8b4507");row.Children.Add(equivalent);
  var strip=new DockPanel();
  var badge=SizedText(items!=null?items.Length.ToString():invited?"—":count.ToString(),10,true);badge.TextWrapping=TextWrapping.NoWrap;
  badge.Foreground=System.Windows.Media.Brushes.White;badge.Margin=new Thickness(0);badge.TextAlignment=TextAlignment.Center;
  badge.VerticalAlignment=VerticalAlignment.Center;
  Add(strip,new Border{Child=badge,MinWidth=18,MinHeight=18,Padding=new Thickness(4,1,4,1),CornerRadius=new CornerRadius(9),VerticalAlignment=VerticalAlignment.Top,
   Background=Ink("#a85816"),Margin=new Thickness(5,0,0,0)},Dock.Right);
  strip.Children.Add(row);body.Children.Add(strip);
  var perforation=new Grid{Height=1,Margin=new Thickness(0,4,0,4)};
  perforation.Children.Add(new System.Windows.Shapes.Line{X2=1,Height=1,Stretch=System.Windows.Media.Stretch.Fill,
   Stroke=Ink("#deb679"),StrokeDashArray=new System.Windows.Media.DoubleCollection{3,2},Margin=new Thickness(2,0,2,0)});
  var notches=new Canvas{IsHitTestVisible=false};
  var leftNotch=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Fill=System.Windows.Media.Brushes.White};
  var rightNotch=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Fill=System.Windows.Media.Brushes.White};
  Canvas.SetLeft(leftNotch,-11);Canvas.SetRight(rightNotch,-11);
  Canvas.SetTop(leftNotch,-3.5);Canvas.SetTop(rightNotch,-3.5);
  notches.Children.Add(leftNotch);notches.Children.Add(rightNotch);perforation.Children.Add(notches);
  body.Children.Add(perforation);
  string spent=items==null?"—":items.Count(v=>v.state=="used").ToString();
  string expired=items==null?"—":items.Count(v=>v.state=="expired").ToString();
  var stats=new WrapPanel();
  foreach(var part in new[]{WalletCopy("可用 {0}",count),WalletCopy("已用 {0}",spent),WalletCopy("已过期 {0}",expired)}){
   var label=SizedText(part,11,false);label.Margin=new Thickness(0);label.TextWrapping=TextWrapping.Wrap;
   if(stats.Children.Count<2)label.Margin=new Thickness(0,0,5,0);
   stats.Children.Add(label);
  }
  body.Children.Add(stats);
  var ticket=new Border{Child=body,Margin=new Thickness(4),Padding=new Thickness(8,5,8,5),CornerRadius=new CornerRadius(7),
   Background=new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Color.FromRgb(255,248,233),System.Windows.Media.Color.FromRgb(255,237,204),45),BorderThickness=new Thickness(1),BorderBrush=Ink("#e6c38a")};
  var owner=session;var snapshot=balance;
  var link=new Button{Content=ticket,MaxWidth=200,Margin=new Thickness(0),Padding=new Thickness(0),BorderThickness=new Thickness(0),
   HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,
   Cursor=System.Windows.Input.Cursors.Hand,Name=invited?"InviteCouponSource":"NewCouponSource"};
  link.Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
  System.Windows.Automation.AutomationProperties.SetName(link,WalletCopy(invited?"查看邀请券来源":"查看新人券来源"));
  link.Click+=(s,e)=>{
   if(!link.IsLoaded||owner==null||owner!=session||snapshot==null||snapshot!=balance||!snapshot.verifiedOwner||
      (currentView!=labels["wallet"]&&currentView!=labels["benefits"])||(expiry!=0&&expiry<=Now()))return;
   var content=new StackPanel();
   if(layers.Children.Count==0||!layers.Children[0].IsEnabled||closeAccountDialog!=null)return;
   var shade=new Border{Name="CouponSourceLayer",Background=Ink("#5c152a45")};
   System.Windows.Input.KeyboardNavigation.SetTabNavigation(shade,System.Windows.Input.KeyboardNavigationMode.Cycle);
   var head=new DockPanel();var close=Btn("×",DismissAccountDialog);
   System.Windows.Automation.AutomationProperties.SetName(close,WalletCopy("关闭"));Add(head,close,Dock.Right);
   head.Children.Add(Text(WalletCopy(invited?"邀请券来源":"新人券来源"),17,true));content.Children.Add(head);
   content.Children.Add(Text(WalletCopy("可用 {0} 张",count)));
   var amount="¥"+(fen/100m).ToString("N2")+" ≈ "+ReferenceUsdt(fen/100m)+" USDT";
   content.Children.Add(Text(WalletCopy("每张券额 {0}",amount),14,true));
   var newcomer=snapshot.coupon;
   if(!invited&&count>0&&newcomer!=null&&newcomer.currency=="CNY"&&newcomer.usable&&
      newcomer.expires>Now()&&newcomer.remainingFen>0&&newcomer.remainingFen<=100000&&
      newcomer.remainingUses>0&&newcomer.remainingUses<=5&&
      (items==null||items.Count(item=>item.state=="available"&&item.expires==newcomer.expires&&
       item.faceFen-item.spentFen==newcomer.remainingFen)==1)){
    if(items==null)content.Children.Add(Text(WalletCopy("剩余券额 {0}","¥"+(newcomer.remainingFen/100m).ToString("N2")+
       " ≈ "+ReferenceUsdt(newcomer.remainingFen/100m)+" USDT")));
    content.Children.Add(Text(WalletCopy("新人抵扣券 ¥{0} · 剩余抵扣次数 {1} 次",
     (newcomer.remainingFen/100m).ToString("F2"),newcomer.remainingUses)));
   }
   if(items!=null){
    foreach(var item in items.OrderByDescending(v=>v.issuedAt)){
     var source=WalletCopy(invited?"邀请券来源":"新人券来源");
     var state=item.state=="used"?WalletCopy("已用 {0}",1):item.state=="expired"?WalletCopy("已过期 {0}",1):WalletCopy("可用 {0} 张",1);
     content.Children.Add(Text(source+" · "+WalletCopy("获赠时间")+" "+WalletDate(item.issuedAt)+" · "+state));
     if(item.spentFen.HasValue){
      var breakdown=WalletCopy("已消费")+" ¥"+(item.spentFen.Value/100m).ToString("N2");
      if(item.state=="available")breakdown+=" · "+WalletCopy("剩余券额 {0}","¥"+((fen-item.spentFen.Value)/100m).ToString("N2"));
      else breakdown+=" · "+WalletCopy("已失效")+" ¥"+((fen-item.spentFen.Value)/100m).ToString("N2");
      content.Children.Add(Text(breakdown));
     }
    }
   }else{
   var headers=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Background=Ink("#f2f7fd")};
   foreach(var field in new[]{"券编号","来源","贡献好友","获赠时间","状态"})headers.Children.Add(Text(WalletCopy(field)));
   content.Children.Add(headers);content.Children.Add(Text(WalletCopy("暂未取得逐券来源明细。")));
   }
   shade.Child=new Border{Width=Math.Min(680,ActualWidth*.92),MaxHeight=ActualHeight*.86,VerticalAlignment=VerticalAlignment.Center,
    Background=Ink("#ffffff"),BorderBrush=Ink("#c8d7e9"),BorderThickness=new Thickness(1),
    Padding=new Thickness(24,20,24,20),CornerRadius=new CornerRadius(12),Child=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
   bool restoreFocus=true;
   RoutedEventHandler dismiss=(a,b)=>{if(dismissCouponSource!=null)dismissCouponSource();};
   dismissCouponSource=()=>{restoreFocus=false;DismissAccountDialog();};
   closeAccountDialog=()=>{
    dismissCouponSource=null;link.Unloaded-=dismiss;
    layers.Children.Remove(shade);layers.Children[0].IsEnabled=true;
    closeAccountDialog=null;
    if(restoreFocus&&link.IsLoaded&&session==owner&&balance==snapshot)link.Focus();
   };
   shade.PreviewKeyDown+=(a,b)=>{if(b.Key==System.Windows.Input.Key.Escape){b.Handled=true;DismissAccountDialog();}};
   link.Unloaded+=dismiss;
   layers.Children[0].IsEnabled=false;layers.Children.Add(shade);close.Focus();
  };
  return link;
 }
 void ShowWalletPage(WalletPage page){
#if UNIFIED
  if(this.account!=null)return;
#endif
  if(currentView!=labels["wallet"])return;
  ClearWalletRecords();summaryText=null;storedText=null;packText=null;
  panel.Children.Clear();scroll.ScrollToTop();
  var back=WalletLink("返回钱包","WalletBack",()=>ShowView(labels["wallet"]));
#if UNIFIED
  back.Tag=Tuple.Create(page,loginGeneration);
#endif
  panel.Children.Add(back);
  var unknown=session==null?WalletCopy("登录后查看本人余额与流水"):WalletCopy("暂未取得本人明细");
  switch(page){
   case WalletPage.Gift:
    panel.Children.Add(Text(WalletCopy("赠送余额"),23,true));Summary();break;
   case WalletPage.Pack:
    packText=(TextBlock)((StackPanel)Card(WalletCopy("服务包权益及余额"),PackText()).Child).Children[1];
    panel.Children.Add(Primary(WalletCopy("选购服务包"),()=>ShowView("玄钧AI新服务包")));break;
   case WalletPage.Stored:
    storedText=(TextBlock)((StackPanel)Card(WalletCopy("储值余额"),StoredText()).Child).Children[1];
    if(session!=null)ShowPersonalWalletStatement();
    break;
   case WalletPage.Earnings:{
    var detail=(TextBlock)((StackPanel)Card(WalletCopy("收入余额"),unknown).Child).Children[1];
    if(session!=null){
     var owner=session;
     refreshStatement=()=>{
      if(session==owner&&currentView==labels["wallet"])
       detail.Text=WalletIncomeText(balance!=null&&balance.verifiedOwner?balance.statement:null);
     };
     refreshStatement();
    }
    WalletReferralDetails(detail);break;
   }
   case WalletPage.Recharge:
   case WalletPage.StoredWithdraw:
   case WalletPage.EarningsWithdraw:{
    bool recharge=page==WalletPage.Recharge;
    bool earnings=page==WalletPage.EarningsWithdraw;
    var heading=WalletCopy(recharge?"充值":earnings?"收入余额提现":"储值余额提现");
    var notice=recharge?WalletRechargeNotice():session==null?unknown:WalletCopy("提现服务暂不可用。");
    var body=(StackPanel)Card(heading,notice).Child;
    if(session!=null){
     if(earnings){
      var available=Text(WithdrawableText(null));
      body.Children.Add(available);
      ShowPersonalWalletStatement(null,null,available);
     }else{
      body.Children.Add(Text(WalletCopy("储值余额")));
      storedText=Text(StoredText());
      body.Children.Add(storedText);
      ShowPersonalWalletStatement();
     }
    }
    break;
   }
   case WalletPage.Orders:
    panel.Children.Add(Text(WalletCopy("订单账单"),23,true));
    if(session==null){Card(WalletCopy("订单与流水"),unknown);return;}
    ShowWalletOrderHistory(session);
    break;
  }
 }
 sealed partial class CenterSession {
  internal void VerifyOrderViewer(string expected){
   if(String.IsNullOrEmpty(expected)||Id!=expected)throw new Expired();
   var viewer=Call<Person>("me");
   if(viewer==null||String.IsNullOrEmpty(viewer.user_id))throw new InvalidDataException();
   if(Id!=expected||viewer.user_id!=expected)throw new Expired();
  }
 }
 void ShowWalletOrderHistory(CenterSession owner){
  var id=owner.Id;
  var status=Text(WalletCopy("重新核对"));
  var pending=new StackPanel();
  panel.Children.Add(status);panel.Children.Add(pending);
  bool suspended=true;
  Func<bool> attached=()=>session==owner&&owner.Id==id&&currentView==labels["wallet"]&&
   pending.IsLoaded&&panel.Children.Contains(pending);
  clearWalletRecords=()=>{
   suspended=true;
   pending.Children.Clear();
   status.Text=WalletCopy("重新核对");
   status.Visibility=Visibility.Visible;
  };
  Func<Task> resume=async()=>{
   if(!suspended||!IsActive||!attached())return;
   suspended=false;
   int epoch=walletViewEpoch;
   Func<bool> current=()=>epoch==walletViewEpoch&&IsActive&&attached();
   status.Text=WalletCopy("正在核对本人订单…");
   status.Visibility=Visibility.Visible;
   try{
    await Task.Run(()=>owner.VerifyOrderViewer(id));
    if(!current())return;
    foreach(var draft in ordersByCart.Values){
     var item=draft;
     var number=item.checkout!=null?item.checkout.orderId:item.pack!=null?item.quote.reference:null;
     var suffix=String.IsNullOrEmpty(number)?"":" · "+number.Substring(Math.Max(0,number.Length-6));
     pending.Children.Add(Btn(WalletCopy("核对订单 · {0}",WalletTitle(item.items)+suffix),async()=>{
      if(current())await OpenWalletDraft(item);
     }));
    }
    await RecoverCartOrders(pending,owner,epoch);
   }catch(CenterSession.Expired){if(current())ForgetAccount();return;}
   catch{if(current())pending.Children.Clear();}
   if(!current())return;
   if(pending.Children.Count==0){
    status.Text=WalletCopy("暂未取得有效的本人订单，请重新核对。未发起付款。");
    pending.Children.Add(Btn(WalletCopy("重新核对"),()=>{if(current())ShowWalletPage(WalletPage.Orders);}));
   }else status.Visibility=Visibility.Collapsed;
  };
  EventHandler activate=async(s,e)=>await resume();
  pending.Loaded+=async(s,e)=>{Activated-=activate;Activated+=activate;await resume();};
  pending.Unloaded+=(s,e)=>Activated-=activate;
 }
 sealed class CartRecord {
  public WalletQuote quote{get;set;}
  public CartReceipt cart{get;set;}
  public string order_id{get;set;} public string state{get;set;}
 }
 sealed class CartHistory {
  public string user_id{get;set;} public string workspace{get;set;} public string project{get;set;}
  public int? offset{get;set;} public bool? more{get;set;} public CartRecord[] orders{get;set;}
 }
 static WalletDraft RecoveredCart(CartRecord record,CenterSession.Row project,string buyer){
  var q=record==null?null:record.quote;
  var r=record==null?null:record.cart;
  if(q==null||r==null||!ValidWalletKey(q.request_id)||q.items==null||q.items.Length<1||q.items.Length>3||
     q.items.Any(x=>x==null||!new[]{"geo","chapter-editor","video-studio"}.Contains(x.key))||
     q.items.Select(x=>x.key).Distinct().Count()!=q.items.Length||
     !(q.benefit=="service_pack"||q.benefit=="none"&&q.items.Length>1)||
     r.items==null||r.items.Length!=q.items.Length||r.state=="QUOTED"||
     r.items.Any(x=>x==null||!MonthlyId(x.order_id,"so")||!x.amount_fen.HasValue||
      x.amount_fen<=0||x.amount_fen>9007199254740991L)||
     r.items.Select(x=>x.order_id).Distinct().Count()!=r.items.Length)
   throw new InvalidDataException();
  var draft=new WalletDraft(q.request_id){items=q.items};
  if(!CheckWalletQuote(draft,q,buyer,q.benefit))throw new InvalidDataException();
  var checkout=new MonthlyCheckout{project=project,orderId=q.reference,cartHash=r.cart_sha256,
   attempted=true,previewed=true,cartSettling=true,closed=r.state=="REFUNDED",
   amounts=r.items.Select(x=>x.amount_fen.Value).ToArray(),
   children=r.items.Select(x=>new MonthlyCheckout{project=project,orderId=x.order_id}).ToArray()};
  if(checkout.amounts.Sum()!=q.grossFen)throw new InvalidDataException();
  CheckCart(q,checkout,r);
  draft.checkout=checkout;draft.quote=q;
  return draft;
 }
 static WalletDraft RecoveredSingle(CartRecord record,CenterSession.Row project,string buyer){
  var q=record==null?null:record.quote;
  if(q==null||!ValidWalletKey(q.request_id)||!MonthlyId(record.order_id,"so")||
     record.state!="DEBIT_RECORDED"&&record.state!="REFUNDED"||
     q.items==null||q.items.Length!=1||q.items[0]==null||
     !new[]{"geo","chapter-editor","video-studio"}.Contains(q.items[0].key))throw new InvalidDataException();
  var draft=new WalletDraft(q.request_id){items=q.items,quote=q};
  if(!CheckWalletQuote(draft,q,buyer,"none"))throw new InvalidDataException();
  draft.checkout=new MonthlyCheckout{project=project,orderId=record.order_id,attempted=true,
   previewed=true,readOnly=true,refundConfirmed=record.state=="REFUNDED"};
  return draft;
 }
 async Task RecoverCartOrders(StackPanel target,CenterSession owner,int epoch){
  Func<bool> current=()=>session==owner&&walletViewEpoch==epoch&&currentView==labels["wallet"]&&target.IsLoaded;
  if(!current())return;
  var projects=SourceReady(owner.Applications,"projects")?owner.Applications.projects:null;
  var seen=new HashSet<string>(ordersByCart.Values.Where(x=>x.quote!=null).Select(x=>x.quote.reference));
  bool missing=projects==null;
  foreach(var p in projects??new CenterSession.Row[0]){
   if(p==null||String.IsNullOrWhiteSpace(p.saasWorkspace))continue;
   Func<bool> allowed=()=>current()&&owner.Applications!=null&&owner.Applications.projects!=null&&
    owner.Applications.projects.Any(x=>x.id==p.id&&x.saasWorkspace==p.saasWorkspace&&x.revision==p.revision&&x.draft_scope==p.draft_scope);
   foreach(bool single in new[]{false,true}){
   int offset=0;
   try{
    while(allowed()){
     var page=await Task.Run(()=>owner.WalletSaas<CartHistory>(p.saasWorkspace,single?"stored_history":"cart_history",new{offset}));
     if(!allowed()){
      if(current())target.Children.Clear();
      return;
     }
     if(page==null||page.user_id!=owner.Id||page.workspace!=p.saasWorkspace||page.project!=p.id||
        page.offset!=offset||!page.more.HasValue||page.orders==null||page.orders.Length>20||
        page.more.Value&&page.orders.Length!=20)throw new InvalidDataException();
     foreach(var record in page.orders){
      var draft=single?RecoveredSingle(record,p,owner.Id):RecoveredCart(record,p,owner.Id);
      var id=draft.checkout.orderId;
      if(!seen.Add(draft.quote.reference))continue;
      var link=Btn(WalletCopy("核对订单 · {0}",WalletTitle(draft.items))+" · "+id.Substring(Math.Max(0,id.Length-6)),async()=>{
       if(!allowed())return;
       await ReviewWalletOrder(owner,draft,draft.quote.benefit);
      });
      link.Name=single?"ReadOriginalSingle":"ReadOriginalCart";
      target.Children.Add(link);
     }
     if(!page.more.Value)break;
     offset=checked(offset+page.orders.Length);
    }
   }catch(CenterSession.Expired){if(current())ForgetAccount();return;}
   catch{missing=true;}
   }
  }
  if(!current())return;
  try{
   int offset=0;
   while(current()){
    var page=await Task.Run(()=>owner.ReadPackPage(offset));
    if(!current())return;
    if(page==null||page.user_id!=owner.Id||page.offset!=offset||!page.more.HasValue||
       page.orders==null||page.orders.Length>20||page.more.Value&&page.orders.Length!=20)
     throw new InvalidDataException();
    foreach(var row in page.orders){
     var q=row==null?null:row.quote;
     if(q==null||!ValidWalletKey(q.request_id)||q.items==null||q.items.Length!=1||q.items[0]==null||
        q.items[0].key!="service-pack"||row.state!="PAID"&&row.state!="REFUNDED")throw new InvalidDataException();
     var draft=new WalletDraft(q.request_id){items=q.items,quote=q,
      pack=new PackCheckout{previewed=true,attempted=true,settled=row.state}};
     if(!CheckWalletQuote(draft,q,owner.Id,"none"))throw new InvalidDataException();
     if(!seen.Add(q.reference))continue;
     var link=Btn(WalletCopy("核对订单 · {0}",WalletTitle(q.items))+" · "+q.reference.Substring(Math.Max(0,q.reference.Length-6)),async()=>{
      if(current())await ReviewWalletOrder(owner,draft,"none");
     });
     link.Name="ReadOriginalPack";
     target.Children.Add(link);
    }
    if(!page.more.Value)break;
    offset=checked(offset+page.orders.Length);
   }
  }catch(CenterSession.Expired){if(current())ForgetAccount();return;}
  catch{missing=true;}
  if(!current())return;
  try{await RecoverStyleOrders(target,owner,current);}
  catch(CenterSession.Expired){if(current())ForgetAccount();return;}
  catch{missing=true;}
  if(!current())return;
  // A style-history failure is reported inline. Keep its message and offer the same read-only retry.
  if(missing||target.Children.OfType<TextBlock>().Any()){
   if(target.Children.Count==0)target.Children.Add(Text(WalletCopy("暂未取得有效的本人订单，请重新核对。未发起付款。")));
   target.Children.Add(Btn(WalletCopy("重新核对"),()=>{if(current())ShowWalletPage(WalletPage.Orders);}));
  }
  else if(target.Children.Count==0)target.Children.Add(Text(WalletCopy("暂无可核对的服务订单。")));
 }
 void WalletReferralDetails(TextBlock income){
  var owner=session;if(owner==null)return;
  var card=(StackPanel)Card(WalletCopy("返佣明细"),"").Child;
  var records=new StackPanel();card.Children.Add(records);
  clearWalletRecords=()=>{income.Text="";records.Children.Clear();};
  Button refresh=null;
  Func<Task> read=async()=>{
   int epoch=walletViewEpoch;
   Func<bool> current=()=>epoch==walletViewEpoch&&session==owner&&records.IsLoaded;
   refresh.IsEnabled=false;records.Children.Clear();records.Children.Add(Text(WalletCopy("正在读取返佣记录…")));
   try{
    var result=await Task.Run(()=>owner.Referrals(new{op="read"}));
    if(!current())return;
    if(result==null||result.commissions==null)throw new InvalidDataException();
    records.Children.Clear();
    foreach(var row in result.commissions){
     if(row==null||row.at<=0||row.at>=253401000000L||String.IsNullOrWhiteSpace(row.title)||
        !row.creditedFen.HasValue||row.creditedFen.Value==0)continue;
     var amount=(row.creditedFen.Value/100m).ToString("+0.00;-0.00",CultureInfo.InvariantCulture);
     records.Children.Add(Text(WalletDate(row.at)+" · "+row.title+" · CNY "+amount));
    }
    if(records.Children.Count==0)records.Children.Add(Text(WalletCopy("暂无返佣记录")));
   }catch(CenterSession.Expired){if(current())ForgetAccount();}
   catch{if(current()){records.Children.Clear();records.Children.Add(Text(WalletCopy("暂未取得本人返佣记录。")));}}
   finally{refresh.IsEnabled=true;}
  };
  refresh=WalletLink("刷新记录","WalletRefreshEarnings",async()=>await read());
  records.Loaded+=async(s,e)=>await read();card.Children.Add(refresh);
 }

 public sealed class WalletItem {public string key{get;set;} public int units{get;set;}}
 public sealed class WalletQuote {
  public string user_id{get;set;} public string request_id{get;set;} public string reference{get;set;}
  public string version{get;set;} public WalletItem[] items{get;set;} public string currency{get;set;}
  public string state{get;set;} public long? grossFen{get;set;} public long? eligibleFen{get;set;}
  public long? discountFen{get;set;} public long? dueFen{get;set;} public string benefit{get;set;}
  public string[] availableBenefits{get;set;}
 }
 sealed class WalletDraft {
  public readonly string request_id;
  public WalletDraft(){request_id=Guid.NewGuid().ToString("N");}
  public WalletDraft(string originalRequest){request_id=originalRequest;}
  public WalletItem[] items;
  public WalletQuote quote;
  public MonthlyCheckout checkout;
  public PackCheckout pack;
 }
 sealed class PackCheckout {
  public bool busy,previewed,attempted;
  public string settled;
 }
 async Task ReviewPackOrder(StackPanel host,CenterSession owner,WalletDraft draft,Func<bool> current,bool pay){
  var q=draft.quote;
  var order=draft.pack;
  if(!current()||order.busy||q.user_id!=owner.Id||q.items.Length!=1||q.items[0].key!="service-pack"||
     q.benefit!="none"||q.eligibleFen!=0||q.discountFen!=0||q.dueFen!=q.items[0].units*2000L)return;
  if(pay&&(!order.previewed||order.settled!=null))return;
  order.busy=true;
  host.Children.Clear();
  host.Children.Add(Text(WalletCopy("正在核对原单…")));
  try{
   if(pay){
    order.attempted=true;
    balance=null;
    await Task.Run(()=>owner.PackOrder(q,"pack_pay"));
    if(!current())return;
   }
   var receipt=await Task.Run(()=>owner.PackOrder(q,order.previewed?"pack_read":"pack_preview"));
   if(!current())return;
   if((pay&&receipt.state=="QUOTED")||(order.settled!=null&&receipt.state=="QUOTED")||
      (order.settled=="REFUNDED"&&receipt.state!="REFUNDED"))throw new InvalidDataException();
   order.previewed=true;
   host.Children.Clear();
   host.Children.Add(Text(WalletCopy("服务包面额 {0} · {1} 份",WalletYuan(receipt.faceFen),receipt.units)));
   if(receipt.state=="QUOTED"){
#if UNIFIED
    if(!receipt.storedFen.HasValue){
     host.Children.Add(Text(WalletCopy("储值余额未取得 · 应付 {0}",WalletYuan(q.dueFen))));
     return;
    }
#endif
    host.Children.Add(Text(WalletCopy("储值余额 {0} · 应付 {1}",WalletYuan(receipt.storedFen),WalletYuan(q.dueFen))));
    if(receipt.storedFen>=q.dueFen){
     host.Children.Add(Text(WalletCopy("确认支付即同意服务包规则：限平台自营服务，不可提现，不抵第三方费用或任务协作保证金。"),14));
     string caption=WalletCopy("确认储值支付 {0}",WalletYuan(q.dueFen));
     Button confirm=null;
     confirm=Btn(caption,async()=>{
      if(host.Children.Contains(confirm))await ReviewPackOrder(host,owner,draft,current,true);
     });
     confirm.Name="ConfirmPackPayment";host.Children.Add(confirm);
    }else host.Children.Add(Text(WalletCopy("储值余额不足，请补足余额后查询原单。")));
   }else{
    order.settled=receipt.state;
    host.Children.Add(Text(receipt.state=="PAID"?WalletCopy("已支付，服务包已到账"):WalletCopy("已退款"),16,true));
    await RefreshSettlementBalance(owner,host,current);
   }
  }catch(CenterSession.Expired){if(current())ForgetAccount();}
  catch{
   if(current()){
    host.Children.Clear();
    host.Children.Add(Text(order.attempted?WalletCopy("付款结果待核实，请查询原单。"):WalletCopy("暂未取得服务包预览，请重新核对原单。")));
   }
  }finally{
   order.busy=false;
   if(current()){
    var query=Btn(order.previewed?WalletCopy("查询原单"):WalletCopy("重新核对"),async()=>await ReviewPackOrder(host,owner,draft,current,false));
    query.Name="QueryPackOrder";host.Children.Add(query);
   }
  }
 }
 sealed class MonthlyCheckout {
  public CenterSession.Row project;
  public string quoteId,orderId;
  public bool busy,previewed,attempted,closed;
  public MonthlyCheckout[] children;
  public long[] amounts;
  public string cartHash;
  public bool cartSettling,readOnly,refundConfirmed;
 }
 sealed class CartLine {
  public string key{get;set;} public string order_id{get;set;}
  public long? amount_fen{get;set;} public string state{get;set;}
  public long? pack_fen{get;set;} public long? cash_fen{get;set;}
 }
 sealed class CartReceipt {
  public string wallet_reference{get;set;} public string wallet_version{get;set;}
  public string cart_sha256{get;set;} public long? amount_fen{get;set;}
  public long? available_fen{get;set;} public string currency{get;set;}
  public string benefit{get;set;} public long? pack_fen{get;set;} public long? cash_fen{get;set;}
  public string state{get;set;} public CartLine[] items{get;set;}
 }
 sealed class MonthlyOffer {public string offer_id{get;set;} public int version{get;set;}}
 sealed class MonthlyOfferList {public MonthlyOffer currentOffer{get;set;}}
 sealed class MonthlyReceipt {
  public string quote_id{get;set;} public string order_id{get;set;}
  public long? amount_fen{get;set;} public string checkoutPath{get;set;}
  public string orderSuffix{get;set;} public string state{get;set;}
  public long? amount{get;set;} public long? storedFen{get;set;}
  public int termDays{get;set;} public MonthlyPayment payment{get;set;}
 }
 sealed class MonthlyPayment {
  public string order_id{get;set;} public string wallet_reference{get;set;}
  public string wallet_version{get;set;} public string quote_sha256{get;set;}
  public long? amount_fen{get;set;} public bool use_stored_balance{get;set;}
 }
 static bool MonthlyId(string id,string prefix){
  return System.Text.RegularExpressions.Regex.IsMatch(id??"",@"\A"+prefix+@"_[0-9a-f]{32}\z");
 }
 static bool HasMonthlyCheckout(string key){
  return key=="geo"||key=="chapter-editor"||key=="video-studio";
 }
 static bool CanCheckoutMonthlyOffer(Offer offer){
  return offer!=null&&HasMonthlyCheckout(offer.key)&&offer.listed&&offer.checkoutEnabled&&
   offer.billingMode=="monthly"&&offer.paymentMode=="order_or_wallet"&&
   !String.IsNullOrWhiteSpace(offer.provider)&&offer.sku=="xj_"+offer.key.Replace('-','_')+"_monthly"&&
   offer.checkoutPath=="/customer/checkout/start/"+offer.key+"/";
 }
 static void PrepareMonthlyLine(CenterSession owner,string key,long amount,MonthlyCheckout checkout){
  string ws=checkout.project.saasWorkspace;
  var offer=ReadCatalog().items.Single(x=>x.key==key);
  string price;
  if(!CanCheckoutMonthlyOffer(offer)||offer.prices==null||
     !offer.prices.TryGetValue("CNY",out price)||price!=(amount/100m).ToString("F2",CultureInfo.InvariantCulture))
   throw new InvalidDataException();
  if(checkout.quoteId==null){
   var current=owner.WalletSaas<MonthlyOfferList>(ws,"offers",new{module_id=key}).currentOffer;
   if(current==null||current.offer_id!=offer.sku||current.version<1)throw new InvalidDataException();
   string id=owner.WalletSaas<MonthlyReceipt>(ws,"quote",current).quote_id;
   if(!MonthlyId(id,"sq"))throw new InvalidDataException();
   checkout.quoteId=id;
  }
  if(checkout.orderId==null){
   string id=owner.WalletSaas<MonthlyReceipt>(ws,"order_prepare",new{quote_id=checkout.quoteId,currency="CNY"}).order_id;
   if(!MonthlyId(id,"so"))throw new InvalidDataException();
   checkout.orderId=id;
  }
 }
 static void BindMonthlyOrder(CenterSession owner,WalletQuote q,MonthlyCheckout checkout){
  PrepareMonthlyLine(owner,q.items[0].key,q.dueFen.Value,checkout);
  var preview=owner.WalletSaas<MonthlyReceipt>(checkout.project.saasWorkspace,"stored_preview",new{order_id=checkout.orderId,wallet_reference=q.reference,wallet_version=q.version});
  if(preview.amount_fen!=q.dueFen||preview.checkoutPath!="/customer/checkout/"+checkout.orderId+"/")throw new InvalidDataException();
  checkout.previewed=true;
 }
 void MonthlyActions(StackPanel stack,WrapPanel options,CenterSession owner,WalletDraft draft,Func<bool> current){
  var q=draft.quote;
  bool packCart=q.benefit=="service_pack";
  if(q.items.Length<1||q.benefit!="none"&&!packCart||q.items.Select(x=>x.key).Distinct().Count()!=q.items.Length||
     q.items.Any(x=>x.units!=1||!HasMonthlyCheckout(x.key))){
   stack.Children.Add(Text(WalletCopy("该报价暂不支持储值结算。"),14));return;
  }
  var rows=owner.Applications==null?null:owner.Applications.projects;
  var projects=(rows??new CenterSession.Row[0]).Where(x=>!String.IsNullOrWhiteSpace(x.saasWorkspace)).ToArray();
  if(projects.Length==0){stack.Children.Add(Text(WalletCopy("未取得可结算的授权项目。"),14));return;}
  var actions=new StackPanel();stack.Children.Add(actions);
  foreach(var project in projects){
   var target=project;
   if(draft.checkout!=null&&draft.checkout.project.saasWorkspace!=target.saasWorkspace)continue;
   actions.Children.Add(Btn(WalletCopy(packCart?"核对服务包抵扣 · {0}":"核对储值支付 · {0}",target.title),async()=>{
    if(!current()||draft.checkout!=null)return;
    options.IsEnabled=false;
    draft.checkout=new MonthlyCheckout{project=target};
    await ReadMonthlyOrder(actions,owner,draft,current,null);
   }));
  }
  if(actions.Children.Count==0)actions.Children.Add(Text(WalletCopy("订单所属项目授权已变化，请重新核对。")));
 }
 static CartReceipt ReadCart(CenterSession owner,WalletQuote q,MonthlyCheckout order,bool pay){
  var ws=order.project.saasWorkspace;
  if(order.children==null){
   var catalog=ReadCatalog();
   var amounts=q.items.Select(item=>{
    string price;decimal cny;
    var offer=catalog.items.Single(x=>x.key==item.key);
    if(offer.prices==null||!offer.prices.TryGetValue("CNY",out price)||
       !decimal.TryParse(price,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out cny)||
       cny<=0||cny*100!=decimal.Truncate(cny*100))throw new InvalidDataException();
    return checked((long)(cny*100));
   }).ToArray();
   if(amounts.Sum()!=q.grossFen)throw new InvalidDataException();
   order.amounts=amounts;
   order.children=q.items.Select(x=>new MonthlyCheckout{project=order.project}).ToArray();
  }
  if(!order.previewed){
   if(pay)throw new InvalidDataException();
   for(int i=0;i<q.items.Length;i++)PrepareMonthlyLine(owner,q.items[i].key,order.amounts[i],order.children[i]);
   var ids=order.children.Select(x=>x.orderId).ToArray();
   if(ids.Distinct().Count()!=ids.Length)throw new InvalidDataException();
   var preview=owner.WalletSaas<CartReceipt>(ws,"cart_preview",new{wallet_reference=q.reference,wallet_version=q.version,order_ids=ids});
   CheckCart(q,order,preview);
   order.cartHash=preview.cart_sha256;order.previewed=true;order.orderId=q.reference;
   return preview;
  }
  if(pay){
   object request;
   if(q.benefit=="service_pack")
    request=new{wallet_reference=q.reference,wallet_version=q.version,cart_sha256=order.cartHash,
     amount_fen=q.grossFen,use_stored_balance=true,benefit=q.benefit,
     expected_pack_fen=q.discountFen,expected_cash_fen=q.dueFen};
   else
    request=new{wallet_reference=q.reference,wallet_version=q.version,cart_sha256=order.cartHash,
     amount_fen=q.grossFen,use_stored_balance=true};
   var debit=owner.WalletSaas<CartReceipt>(ws,"cart_pay",request);
   CheckCart(q,order,debit);
   if(debit.state=="QUOTED")throw new InvalidDataException();
  }
  var receipt=owner.WalletSaas<CartReceipt>(ws,"cart_read",new{wallet_reference=q.reference,wallet_version=q.version});
  CheckCart(q,order,receipt);
  return receipt;
 }
 static void CheckCart(WalletQuote q,MonthlyCheckout order,CartReceipt r){
  if(r==null||r.wallet_reference!=q.reference||r.wallet_version!=q.version||r.currency!="CNY"||
     r.amount_fen!=q.grossFen||!r.available_fen.HasValue||r.available_fen<0||r.available_fen>9007199254740991L||
     !System.Text.RegularExpressions.Regex.IsMatch(r.cart_sha256??"",@"\A[a-f0-9]{64}\z")||
     order.cartHash!=null&&order.cartHash!=r.cart_sha256||r.items==null||r.items.Length!=q.items.Length||
     !new[]{"QUOTED","PAID","VERIFYING","REFUNDED"}.Contains(r.state)||
     order.cartSettling&&r.state=="QUOTED"||order.closed&&r.state!="REFUNDED")throw new InvalidDataException();
  bool funding=r.benefit!=null||r.pack_fen.HasValue||r.cash_fen.HasValue||
   r.items.Any(x=>x!=null&&(x.pack_fen.HasValue||x.cash_fen.HasValue));
  if(funding?(r.benefit!=q.benefit||r.pack_fen!=q.discountFen||r.cash_fen!=q.dueFen):q.benefit!="none")
   throw new InvalidDataException();
  long packTotal=0,cashTotal=0;
  for(int i=0;i<r.items.Length;i++){
   var line=r.items[i];
   if(line==null||line.key!=q.items[i].key||line.order_id!=order.children[i].orderId||
      line.amount_fen!=order.amounts[i]||
      (r.state=="VERIFYING"?line.state!="PAID"&&line.state!="VERIFYING":line.state!=r.state))
    throw new InvalidDataException();
   if(!funding)continue;
   if(!line.pack_fen.HasValue||!line.cash_fen.HasValue||line.pack_fen<0||line.cash_fen<0||
      line.pack_fen>line.amount_fen||line.cash_fen!=line.amount_fen-line.pack_fen)
    throw new InvalidDataException();
   packTotal+=line.pack_fen.Value;cashTotal+=line.cash_fen.Value;
  }
  if(funding&&(packTotal!=q.discountFen||cashTotal!=q.dueFen))throw new InvalidDataException();
  if(r.state!="QUOTED")order.cartSettling=true;
 }
 async Task ReadMonthlyOrder(StackPanel actions,CenterSession owner,WalletDraft draft,Func<bool> current,MonthlyPayment payment,bool confirmCart=false){
  var order=draft.checkout;var q=draft.quote;
  if(!current()||order.busy)return;
  bool refused=false;
  order.busy=true;actions.Children.Clear();
  actions.Children.Add(Text(WalletCopy("正在核对原单…")));
  try{
  try{
   string ws=order.project.saasWorkspace;
   if(!owner.Applications.projects.Any(x=>x.saasWorkspace==ws&&x.id==order.project.id&&x.revision==order.project.revision&&x.draft_scope==order.project.draft_scope))
    throw new InvalidDataException();
   if(q.items.Length>1||q.benefit=="service_pack"){
    if(confirmCart){order.attempted=true;balance=null;}
    var cart=await Task.Run(()=>ReadCart(owner,q,order,confirmCart));
    if(!current())return;
    actions.Children.Clear();
    actions.Children.Add(Text(WalletCopy("订单号 {0}",q.reference)+" · "+order.project.title+" · "+WalletCopy("30 天")));
    for(int i=0;i<q.items.Length;i++)
     actions.Children.Add(Text(WalletTitle(new[]{q.items[i]})+" · "+WalletYuan(cart.items[i].amount_fen)));
    bool packCart=q.benefit=="service_pack";
    if(packCart)
     actions.Children.Add(Text(WalletCopy("服务包抵扣 {0} · 储值应付 {1}",WalletYuan(cart.pack_fen),WalletYuan(cart.cash_fen))));
    if(cart.state=="QUOTED"){
     actions.Children.Add(Text(WalletCopy("储值余额 {0} · 应付 {1}",WalletYuan(cart.available_fen),WalletYuan(q.dueFen))));
     if(cart.available_fen>=q.dueFen){
      string label=packCart?(q.dueFen==0?WalletCopy("确认使用服务包余额"):WalletCopy("确认服务包抵扣并支付 {0}",WalletYuan(q.dueFen))):
       WalletCopy("确认储值支付 {0}",WalletYuan(q.dueFen));
      var confirm=Btn(label,async()=>await ReadMonthlyOrder(actions,owner,draft,current,null,true));
      confirm.Name="ConfirmCartPayment";actions.Children.Add(confirm);
     }else actions.Children.Add(Text(WalletCopy("储值余额不足。")));
    }else{
     order.attempted=true;order.closed=cart.state=="REFUNDED";
     string status=order.closed?WalletCopy("已退款"):WalletCopy("正在核销，请查询原单");
     if(cart.state=="PAID"){
      bool granted=false;
      try{granted=await Task.Run(()=>q.items.All(x=>owner.VerifyPaidProject(order.project,x.key)));}
      catch(CenterSession.Expired){throw;}catch(Exception){granted=false;}
      if(!current())return;
      status=granted?WalletCopy("已支付，权益已开通"):WalletCopy("已支付，项目权益待核实");
     }
     actions.Children.Add(Text(status,16,true));
     await RefreshSettlementBalance(owner,actions,current);
     if(packCart&&current())actions.Children.Add(Text(PackText()));
    }
    return;
   }
   if(order.readOnly&&(payment!=null||!order.previewed))throw new InvalidDataException();
   if(payment!=null){
    order.attempted=true;
    // A lost response may still mean a debit. Never reuse the pre-payment balance.
    balance=null;
    await Task.Run(()=>owner.WalletSaas<object>(ws,"stored_pay",payment));
   }else if(!order.previewed)await Task.Run(()=>BindMonthlyOrder(owner,q,order));
#if UNIFIED
   if(!current())return;
#endif
   var result=await Task.Run(()=>owner.WalletSaas<MonthlyReceipt>(ws,"checkout_read",new{order_id=order.orderId}));
   if(!current())return;
   if(order.readOnly&&(result.state=="QUOTED"||order.refundConfirmed&&result.state!="REFUNDED")||
      result.orderSuffix!=order.orderId.Substring(order.orderId.Length-6)||result.amount!=q.dueFen||result.termDays!=30)
    throw new InvalidDataException();
   actions.Children.Clear();
   actions.Children.Add(Text(WalletTitle(q.items)+" · "+order.project.title+" · "+WalletCopy("30 天")));
   actions.Children.Add(Text(WalletCopy("订单号 {0}",order.orderId)+" · "+WalletYuan(q.dueFen)));
   if(result.state=="QUOTED"){
    var p=result.payment;
    if(p==null||p.order_id!=order.orderId||p.wallet_reference!=q.reference||p.wallet_version!=q.version||
       p.amount_fen!=q.dueFen||!p.use_stored_balance||!result.storedFen.HasValue||result.storedFen<0||
       !System.Text.RegularExpressions.Regex.IsMatch(p.quote_sha256??"",@"\A[a-f0-9]{64}\z"))throw new InvalidDataException();
    actions.Children.Add(Text(WalletCopy("储值余额 {0} · 应付 {1}",WalletYuan(result.storedFen),WalletYuan(q.dueFen))));
    if(result.storedFen>=q.dueFen)
     actions.Children.Add(Btn(WalletCopy("确认储值支付 {0}",WalletYuan(q.dueFen)),async()=>await ReadMonthlyOrder(actions,owner,draft,current,p)));
    else actions.Children.Add(Text(WalletCopy("储值余额不足。")));
   }else{
    string label;
    switch(result.state){
     case "PAID":
      // A settlement receipt alone cannot establish current access to the original project.
      bool active=false;
      try{active=await Task.Run(()=>owner.VerifyPaidProject(order.project,q.items[0].key));}
      catch(CenterSession.Expired){throw;}
      catch(Exception){active=false;}
      if(!current())return;
      label=active?WalletCopy("已支付，权益已开通"):WalletCopy("已支付，项目权益待核实");
      break;
     case "VERIFYING":label=WalletCopy("正在核销，请查询原单");break;
     case "REFUNDED":label=WalletCopy("已退款");break;
     case "REVOKED":label=WalletCopy("权益已撤回");break;
     case "ENDED":label=WalletCopy("权益已到期");break;
     case "SCHEDULED":label=WalletCopy("已支付，待生效");break;
     case "EXPIRED":label=WalletCopy("订单已过期");break;
     case "CANCELED":label=WalletCopy("订单已取消");break;
     default:throw new InvalidDataException();
    }
    order.refundConfirmed=result.state=="REFUNDED";
    order.closed=order.refundConfirmed||result.state=="REVOKED"||result.state=="ENDED"||
                 result.state=="EXPIRED"||result.state=="CANCELED";
    actions.Children.Add(Text(label,16,true));
    if(result.state=="PAID"||result.state=="SCHEDULED"||result.state=="REFUNDED"){
     order.attempted=true;
     await RefreshSettlementBalance(owner,actions,current);
    }
   }
  }catch(CenterSession.WalletRejected){refused=true;}
  catch(CenterSession.Expired){if(current())ForgetAccount();}
  catch{
   if(current()){
    actions.Children.Clear();
    actions.Children.Add(Text(WalletCopy(order.attempted?"付款结果待核实，请查询原单。":"暂未取得有效报价，请重新核对。")));
   }
  }
   if(refused&&current()){
    actions.Children.Clear();
    if(!String.IsNullOrEmpty(order.orderId))actions.Children.Add(Text(WalletCopy("订单号 {0}",order.orderId)+" · "+WalletYuan(q.dueFen)));
    await RefreshSettlementBalance(owner,actions,current);
    if(!current())return;
    var funds=balance!=null&&balance.verifiedOwner?balance.storedWallet:null;
    bool insufficient=funds!=null&&funds.currency=="CNY"&&funds.availableBalance>=0&&funds.availableBalance<q.dueFen;
    actions.Children.Add(Text(WalletCopy(insufficient?"储值余额不足，请补足余额后查询原单。":"本次操作未获批准，请查询原单。")));
   }
  }finally{
   order.busy=false;
   if(current()){
    actions.Children.Add(Btn(WalletCopy(order.previewed?"查询原单":"重新核对"),async()=>await ReadMonthlyOrder(actions,owner,draft,current,null)));
    if(!order.attempted)actions.Children.Add(Btn(WalletCopy("返回选择"),async()=>{
     if(!current()||order.busy||draft.checkout!=order)return;
     draft.checkout=null;
     await ReviewWalletOrder(owner,draft,q.benefit);
    }));
   }
  }
 }
 async Task RefreshSettlementBalance(CenterSession owner,StackPanel actions,Func<bool> current){
  int generation=accountGeneration;
  balance=null;
  CenterSession.Benefits latest=null;
  try{
   latest=await Task.Run(()=>owner.Read());
  }catch(CenterSession.Expired){
#if UNIFIED
   if(!current())return;
#endif
   if(owner==session&&generation==accountGeneration)ForgetAccount();
   return;
  }catch{
   // An unavailable balance must not replace the server-confirmed order state.
  }
  if(owner!=session||generation!=accountGeneration)return;
#if UNIFIED
  if(!current())return;
#endif
  if(latest!=null&&latest.verifiedOwner)balance=latest;
  if(current())actions.Children.Add(Text(WalletCopy("储值余额 · {0}",StoredText())));
  else if(storedText!=null)storedText.Text=StoredText();
 }
 readonly Dictionary<string,WalletDraft> ordersByCart=new Dictionary<string,WalletDraft>();
 static readonly Dictionary<string,string> benefitLabels=new Dictionary<string,string>{
  {"none","不使用优惠"},{"newcomer","新人券"},{"invitation","邀请券"},{"service_pack","服务包余额"}};
 static bool ValidWalletKey(string key){
  return key!=null&&System.Text.RegularExpressions.Regex.IsMatch(key,@"\A[A-Za-z0-9_][A-Za-z0-9_.:-]{0,127}\z");
 }
 static bool CheckWalletQuote(WalletDraft draft,WalletQuote q,string owner,string choice){
  var old=draft.quote;
  if(q==null||String.IsNullOrEmpty(owner)||q.user_id!=owner||q.request_id!=draft.request_id||
     !ValidWalletKey(q.reference)||!ValidWalletKey(q.version)||q.state!="pending"||q.currency!="CNY"||
     q.items==null||q.items.Length!=draft.items.Length||q.items.Length==0||
     !q.grossFen.HasValue||q.grossFen<=0||q.grossFen>9007199254740991L||
     !q.eligibleFen.HasValue||q.eligibleFen<0||q.eligibleFen>q.grossFen||
     !q.discountFen.HasValue||q.discountFen<0||q.discountFen>q.eligibleFen||
     q.dueFen!=q.grossFen-q.discountFen||q.benefit!=choice||
     (choice=="none")!=(q.discountFen==0)||q.availableBenefits==null||
     q.availableBenefits.Any(x=>x==null||!benefitLabels.ContainsKey(x))||
     q.availableBenefits.Distinct().Count()!=q.availableBenefits.Length||
     !q.availableBenefits.Contains("none")||!q.availableBenefits.Contains(choice)||
     q.eligibleFen==0&&q.availableBenefits.Length!=1||
     choice=="invitation"&&(q.discountFen>10000||q.discountFen>q.eligibleFen/2)||
     choice=="newcomer"&&(q.discountFen>100000||q.discountFen>q.eligibleFen/2)||
     old!=null&&(old.reference!=q.reference||old.grossFen!=q.grossFen||old.eligibleFen!=q.eligibleFen))return false;
  for(int i=0;i<q.items.Length;i++){
   var line=q.items[i];
   if(line==null||!ValidWalletKey(line.key)||line.key!=draft.items[i].key||line.units!=draft.items[i].units)return false;
   if(line.key=="service-pack"){
    if(q.items.Length!=1||line.units<1||line.units>100||q.eligibleFen!=0||q.grossFen!=2000L*line.units)return false;
   }else if(line.units!=1)return false;
  }
  return true;
 }
 string WalletTitle(WalletItem[] items){
  return String.Join("、",items.Select(x=>x.key=="service-pack"?WalletCopy("服务包 × {0}",x.units):
   products.Where(p=>p[0]==x.key).Select(p=>p[1]).FirstOrDefault()??x.key));
 }
 static string WalletIncomeYuan(long? amount){return "¥"+(amount.Value/100m).ToString("N2",CultureInfo.InvariantCulture);}
 static string WalletYuan(long? amount){return "¥"+(amount.Value/100m).ToString("F2",CultureInfo.InvariantCulture);}
 async Task PrepareWalletOrder(WalletItem[] items){
#if UNIFIED
  if(account!=null)return;
#endif
  var owner=session;if(owner==null||items==null||items.Length==0)return;
  var key=String.Join(",",items.Select(x=>x.key+"="+x.units));
  WalletDraft draft;
  // Only a verified terminal receipt frees the cart. A timeout must resume the same order.
  if(ordersByCart.TryGetValue(key,out draft)&&((draft.checkout!=null&&draft.checkout.closed&&!draft.checkout.busy)||
     (draft.pack!=null&&draft.pack.settled!=null&&!draft.pack.busy))){
   ordersByCart.Add("receipt:"+draft.request_id,draft);
   ordersByCart.Remove(key);
   draft=null;
  }
  if(draft==null){
   draft=new WalletDraft{items=items};ordersByCart.Add(key,draft);
  }
  await OpenWalletDraft(draft);
 }
 async Task OpenWalletDraft(WalletDraft draft){
#if UNIFIED
  if(account!=null)return;
#endif
  var owner=session;if(owner==null||!ordersByCart.ContainsValue(draft))return;
  ShowView(labels["wallet"]);
  if(session!=owner||currentView!=labels["wallet"])return;
  ShowWalletPage(WalletPage.Orders);
  await ReviewWalletOrder(owner,draft,draft.quote==null?"none":draft.quote.benefit);
 }
 async Task ReviewWalletOrder(CenterSession owner,WalletDraft draft,string choice){
#if UNIFIED
  if(account!=null)return;
#endif
  if(owner!=session||currentView!=labels["wallet"])return;
  ClearWalletRecords();int epoch=walletViewEpoch;
  Func<bool> current=()=>
#if UNIFIED
   account==null&&
#endif
   session==owner&&epoch==walletViewEpoch&&currentView==labels["wallet"];
  while(panel.Children.Count>2)panel.Children.RemoveAt(2);
  var view=new StackPanel();panel.Children.Add(view);
  var refresh=WalletLink("重新核对","RetryWalletOrder",async()=>{
   if(owner==session&&currentView==labels["wallet"]&&panel.Children.Contains(view))
    await ReviewWalletOrder(owner,draft,choice);
  });
  clearWalletRecords=()=>{view.Children.Clear();view.Children.Add(refresh);};
  view.Children.Add(Text(WalletCopy("正在核对本人订单…")));
  var old=draft.quote;
  if(draft.checkout!=null){
   view.Children.Clear();
   if(draft.checkout.busy){view.Children.Add(refresh);return;}
   await ReadMonthlyOrder(view,owner,draft,current,null);
   return;
  }
  object request=old==null?(object)new{op="prepare",draft.request_id,draft.items}:
   new{op="review",old.reference,old.version,benefit=choice};
  try{
   // A completed pack may exhaust the campaign quota. Its original receipt remains readable.
   var q=draft.pack!=null?old:await Task.Run(()=>owner.WalletOrder(request));
   if(!current())return;
   if(!CheckWalletQuote(draft,q,owner.Id,choice))throw new InvalidDataException();
   draft.quote=q;
   view.Children.Clear();
   var description=WalletTitle(q.items);
   bool servicePack=q.items[0].key=="service-pack";
#if UNIFIED
   if(!servicePack)description+="　"+WalletCopy(PersonalOrderPayer);
#endif
   var card=Card(WalletCopy("当前报价 · {0}",q.reference),description,view);
   card.Name="CurrentWalletOrder";card.BorderBrush=Ink("#0759c7");card.BorderThickness=new Thickness(2);
   var stack=(StackPanel)card.Child;
#if UNIFIED
   if(servicePack)stack.Children.Add(Text(WalletCopy("付款方")+" · "+owner.Label));
#endif
   stack.Children.Add(Text(WalletCopy("订单金额 {0} · 可抵扣服务费 {1}",WalletYuan(q.grossFen),WalletYuan(q.eligibleFen))));
   var options=new WrapPanel();stack.Children.Add(options);
   foreach(var option in q.availableBenefits){
    string code=option;
    var radio=new RadioButton{Content=WalletCopy(benefitLabels[code]),Name="Benefit_"+code,GroupName="OrderBenefit",
     IsChecked=code==choice,Margin=new Thickness(6,8,12,8)};
    radio.Checked+=async(s,e)=>{if(current()&&code!=choice)await ReviewWalletOrder(owner,draft,code);};
    options.Children.Add(radio);
   }
   stack.Children.Add(Text(WalletCopy("优惠 {0} · 优惠后 {1}",WalletYuan(q.discountFen),WalletYuan(q.dueFen)),18,true));
   stack.Children.Add(Text(WalletCopy("每单仅限一种优惠。"),14));
   if(servicePack){
    if(draft.pack==null)draft.pack=new PackCheckout();
    if(draft.pack.busy){stack.Children.Add(refresh);return;}
    var details=new StackPanel();stack.Children.Add(details);
    await ReviewPackOrder(details,owner,draft,current,false);
   }else MonthlyActions(stack,options,owner,draft,current);
  }catch(CenterSession.Expired){if(current())ForgetAccount();}
  catch{
   if(!current())return;
   view.Children.Clear();view.Children.Add(Text(WalletCopy("暂未取得有效的本人订单，请重新核对。未发起付款。")));
   view.Children.Add(refresh);
   if(draft.items.All(item=>item.key!="service-pack")&&picked.SetEquals(draft.items.Select(item=>item.key))){
    var cart=Btn(words[16],()=>{
     if(current())RenderViewCore("功能超市",()=>Task.Run(()=>ReadCatalog()),null,false,true);
    });
    cart.Name="ReturnToSaasCart";
    view.Children.Add(cart);
   }
  }
 }
}

