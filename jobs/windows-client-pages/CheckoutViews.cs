// UI-only extraction. The identity, quote transport and purchase handlers are deliberately absent.
// EnterpriseSettings.cs 89024bb99d540bdaca1261381cd9b60c6d7078ea5044c438b95aee880d8a6874
// The line anchors below refer to that source. The inputs are synthetic, identical across replays.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;
using System.Web.Script.Serialization;
partial class Workspace {
    const int enterpriseLanguageIndex=0;
    FrameworkElement enterprisePageSurface;
    static string CashierText(string text){return text;}
    static string SettingText(string text){return text;}
    static string WalletText(string text){return text;}
    static string MeetingText(string text){return text;}
    static string EnterpriseNavigationText(string text){return text=="系统维护"?"企业版维护":text;}
    sealed class EnterpriseClient {
        internal sealed class PlanSnapshot { public int seats=2; }
        internal sealed class Item {
            public long baseFee=9900,seatFee=2000,seatUnitFee=1000,unitPrice=11900;
            public int billableSeats=2,seats=2,remainingDays=15;
            public long amount=500,price,couponDeduction,netFee;
            public string usdtQuote;
            public long periodEnd=new DateTimeOffset(2027,1,11,0,0,0,TimeSpan.FromHours(8)).ToUnixTimeSeconds();
            public readonly Dictionary<string,long> standardCycleRates=new Dictionary<string,long>{{"seat_add",1000}};
            public readonly Dictionary<string,string> standardCycleUsdt=new Dictionary<string,string>{{"seat_add","1.48"}};
            public Item[] periodSpans;
        }
    }
    // 63-65, 86-92, 1145-1147, 1976-1996
    static string ServiceDate(long stamp){
        return new DateTime(1970,1,1).AddSeconds(stamp).AddHours(8).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
    }
    static string DisplayEstimate(Dictionary<string,string> quotes,string service){
        string value;
        if(quotes==null||!quotes.TryGetValue(service,out value)||
           !System.Text.RegularExpressions.Regex.IsMatch(value??"",@"\A[0-9]{1,12}\.[0-9]{2}\z")||
           value=="0.00")return "";
        return " ≈ "+value+" USDT";
    }
    string WalletBenefitName(string benefit){
        return CashierText(benefit=="coupon"?"企业抵扣券":benefit=="service_pack"?"服务包":"不使用优惠");
    }
    static string BusinessName(string code){
        switch(code){
            case "chat":return "聊天服务";
            case "optimization":return "功能优化";
            case "patent":return "专利申请";
            case "copyright":return "软著申请";
            case "trademark":return "商标申请";
            case "geo":return "GEO 优化";
            case "seat_add":return "员工席位";
            case "seat_increase":return "增购席位";
            case "custom":return "企业工作台定制";
            case "enterprise_plan":return "企业版维护";
            case "maintenance":return "系统维护";
            default:return code;
        }
    }
    string LocalizedBusinessName(string name){
        if(name=="聊天服务")return WalletText(name);
        if(name=="功能优化")return MeetingText(name);
        return EnterpriseNavigationText(name)??name;
    }

    static readonly List<object> captures=new List<object>();
    static readonly JavaScriptSerializer serializer=new JavaScriptSerializer();
    static readonly string output=Environment.GetEnvironmentVariable("XJ_OUT");
    static double[] Box(FrameworkElement item,FrameworkElement host){
        var pt=item.TranslatePoint(new Point(),host);
        return new[]{pt.X,pt.Y,item.ActualWidth,item.ActualHeight};
    }
    static DependencyObject HitVisual(DependencyObject result){
        // Text hit testing may yield an inline Run. Only accept it via the real containing visual.
        while(result is ContentElement){
            var content=(ContentElement)result;
            var parent=ContentOperations.GetParent(content);
            if(parent==null&&content is FrameworkContentElement)parent=((FrameworkContentElement)content).Parent;
            if(parent==null||ReferenceEquals(parent,result))return null;
            result=parent;
        }
        return result is Visual?result:null;
    }
    static bool Live(FrameworkElement item,FrameworkElement host){
        var p=item.TranslatePoint(new Point(item.ActualWidth/2,item.ActualHeight/2),host);
        var target=HitVisual(host.InputHitTest(p) as DependencyObject);
        return item.IsVisible&&p.X>=0&&p.Y>=0&&p.X<host.ActualWidth&&p.Y<host.ActualHeight&&
            target!=null&&(item==target||item.IsAncestorOf(target));
    }
    static void WriteFrame(FrameworkElement visual,string name){
        var frame=new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth),(int)Math.Ceiling(visual.ActualHeight),96,96,PixelFormats.Pbgra32);
        frame.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(frame));
        using(var file=File.Create(Path.Combine(output,name+".png")))encoder.Save(file);
    }
    static void DrawIdle(FrameworkElement item){
        item.UpdateLayout();
        item.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
        item.UpdateLayout();
    }
    static readonly string[] Services={"patent","copyright","trademark","geo","maintenance","seat_add"};
    static readonly long[] Rates={69900,19900,9900,99900,9900,1000};
    static readonly string[] Display={"103.56","29.48","14.67","148.00","14.67","1.48"};
    static readonly int[] Heights={492,492,492,492,554,580};
    void CheckWalletViews(){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||String.IsNullOrEmpty(output))throw new InvalidOperationException();
        var owner=new DockPanel();
        var host=new ScrollViewer();
        var surface=new StackPanel();
        Content=owner;owner.Children.Add(host);host.Content=surface;
        enterprisePageSurface=surface;
        foreach(int width in new[]{1140,806}){
            Width=width;Height=width==1140?806:525;
            DrawIdle(this);
            for(int index=0;index<Services.Length;index++){
                int idx=index;
                string code=Services[idx];
                var link=Btn(code,()=>CheckOne(idx,width));
                surface.Children.Add(link);
                DrawIdle(this);
                Need(Live(link,owner),"unable to reach isolated control");
                link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                DrawIdle(this);
                Need(ReferenceEquals(host.Content,surface),"host page was replaced");
                Need(owner.Children.Count==1&&ReferenceEquals(owner.Children[0],host),"overlay was not removed");
                Need(OwnedWindows.Count==0,"owned dialog remained after close");
                surface.Children.Remove(link);
            }
        }
        File.WriteAllText(Path.Combine(output,"purchase-frames.json"),serializer.Serialize(captures));
    }
    void CheckOne(int index,int width){
        string service=Services[index];
        long price=Rates[index];
        bool planPurchase=service=="maintenance";
        var entry=WalletEntry.Purchase;
        string application=service=="geo"?"品牌甲":null;
        string estimate=" ≈ "+Display[index]+" USDT";
        var plan=new EnterpriseClient.PlanSnapshot();
        Dictionary<string,string> styles=null;
        // 1231-1423. View creation and styling, unchanged.
        bool brand=styles!=null;
        string styleKind=brand?service.Substring(6):null;
        string styleTitle=brand?SettingText("个性化服务"):null;
        bool seats=service=="seat_add";
        var ownerPanel=(DockPanel)Content;
        var sheet=new StackPanel{Margin=new Thickness(24)};
        var servicePage=enterprisePageSurface;
        var workspace=servicePage==null?null:servicePage.Parent as ScrollViewer;
        bool inlineCheckout=UseCheckoutPage(entry,brand,workspace!=null&&ReferenceEquals(workspace.Content,servicePage),service,planPurchase);
        var dialog=CreateWalletWindow(ownerPanel,inlineCheckout?null:sheet,CashierText("钱包收银台"));
        bool placing=false;
        Action closeCheckout=()=>{if(!placing)dialog.Close();};
        var header=new DockPanel();
        var close=Btn("×",()=>closeCheckout());close.ToolTip=CashierText("关闭");Add(header,close,Dock.Right);
        if(inlineCheckout)close.Visibility=Visibility.Collapsed;
        close.Foreground=Ink("#193752");
        close.Margin=new Thickness(0,0,0,2);close.Height=35;close.MinWidth=37;close.Width=37;
        var checkoutTitle=EnterpriseLabel(CashierText("钱包收银台"),inlineCheckout?PageSize:brand?24:25,true);
        if(!brand){
            close.Foreground=Ink("#18324F");
            close.Padding=new Thickness(0);
            close.HorizontalContentAlignment=HorizontalAlignment.Center;
        }
        var checkoutInk=Ink(inlineCheckout?"#18324F":"#193752");
        checkoutTitle.Foreground=checkoutInk;
        checkoutTitle.Margin=new Thickness(0);checkoutTitle.VerticalAlignment=VerticalAlignment.Center;
        header.Children.Add(checkoutTitle);sheet.Children.Add(header);
        var summary=new StackPanel();sheet.Children.Add(new Border{Background=Ink("#F8FBFF"),Child=summary,
            Padding=new Thickness(12,10,12,brand?10:8),Margin=new Thickness(0,inlineCheckout?14:13,0,10),CornerRadius=new CornerRadius(10),
            BorderThickness=new Thickness(1),BorderBrush=Ink("#DBE6F3")});
        var productName=EnterpriseLabel(brand?styleTitle:seats?CashierText("增购席位"):LocalizedBusinessName(BusinessName(service)),inlineCheckout?SectionSize:17,true);
        productName.Margin=new Thickness(4,4,4,14);
        productName.Foreground=checkoutInk;
        summary.Children.Add(productName);
        var period=EnterpriseLabel("",inlineCheckout?BodySize:15);
        if(!brand)period.Foreground=checkoutInk;
        string seatInfo=plan!=null&&plan.seats>0?CashierText("已购席位")+" "+plan.seats:"";
        if(!inlineCheckout&&(seats||planPurchase)){
            period.Margin=new Thickness(4,20,4,17);
            period.LineHeight=25;period.TextWrapping=TextWrapping.Wrap;
            if(seats)period.MinHeight=50;
            summary.Children.Add(period);
        }
        bool maintenance=service=="maintenance";
        TextBlock priceCaption=null,totalCaption=null;
        Func<string,bool,TextBlock> summaryRow=(title,strong)=>{
            var row=new DockPanel{Margin=new Thickness(0,strong&&!inlineCheckout?4:0,0,0)};
            bool emphasize=strong&&!(inlineCheckout&&seats);
            var value=EnterpriseLabel("",emphasize?17:inlineCheckout?BodySize:brand?14:15,emphasize);
            value.Foreground=emphasize?Ink("#164E9C"):checkoutInk;
            if(strong&&!inlineCheckout)value.MinHeight=24;
            value.TextAlignment=TextAlignment.Right;
            var caption=EnterpriseLabel(CashierText(title));
            if(!brand&&!inlineCheckout)caption.FontSize=15;
            if(inlineCheckout){
                caption.MaxWidth=210;
                caption.Margin=new Thickness(4,4,12,4);
                value.VerticalAlignment=VerticalAlignment.Center;
            }
            if(strong&&!brand)caption.VerticalAlignment=VerticalAlignment.Center;
            caption.Foreground=checkoutInk;
            if(!strong)priceCaption=caption;else totalCaption=caption;
            Add(row,caption,Dock.Left);
            row.Children.Add(value);summary.Children.Add(row);
            return value;
        };
        var styleCount=brand?EnterpriseLabel(""):null;
        if(brand)summary.Children.Add(styleCount);
        Func<long,string> facePrice=fen=>fen%100==0?"¥"+(fen/100).ToString("N0",CultureInfo.InvariantCulture):Yuan(fen);
        TextBlock ownedSeats=null,daysLeft=null,endsOn=null;
        TextBlock ownedLabel=null,daysLabel=null,endsLabel=null;
        if(inlineCheckout&&seats){
            ownedSeats=summaryRow("已购席位",false);ownedLabel=priceCaption;
            daysLeft=summaryRow("剩余天数",false);daysLabel=priceCaption;
            endsOn=summaryRow("新增席位统一到期日",false);endsLabel=priceCaption;
        }
        Func<string> displayUnit=()=>{
            if(brand)return facePrice(price*styles.Count);
            if(planPurchase)return "—";
            var priced=facePrice(price)+estimate;
            if(inlineCheckout&&enterpriseLanguageIndex==0)
                return priced+(seats?" / 席 / 30 天":maintenance||service=="geo"?" / 期":" / 件");
            return priced+" · "+CashierText(seats?"每席":maintenance||service=="geo"?"每期":"每件");
        };
        var unitPrice=summaryRow(seats?"整期单价":"单价",false);
        unitPrice.Text=displayUnit();
        string originalUnitPrice=unitPrice.Text;
        TextBlock planSeats=null,planSeatsLabel=null;
        if(inlineCheckout&&planPurchase){
            var baseLabel=priceCaption;
            planSeats=summaryRow("员工席位",false);
            planSeatsLabel=priceCaption;
            ((FrameworkElement)planSeatsLabel.Parent).MinHeight=40;
            planSeatsLabel.VerticalAlignment=VerticalAlignment.Center;
            priceCaption=baseLabel;
        }
        var units=new TextBox{Width=90,Text="1",Height=33,MaxLength=6,VerticalContentAlignment=VerticalAlignment.Center,
            TextAlignment=TextAlignment.Right,Padding=new Thickness(6,0,6,0),BorderBrush=Ink("#BECFE1"),
            Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'>
 <Border Name='frame' CornerRadius='6' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'>
  <ScrollViewer Name='PART_ContentHost' Focusable='False'/>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#0759C7'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter TargetName='frame' Property='Opacity' Value='0.6'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>")};
        var quantity=new DockPanel{Margin=new Thickness(0,4,4,0)};Add(quantity,units,Dock.Right);
        var quantityLabel=EnterpriseLabel(CashierText("数量"));quantity.Children.Add(quantityLabel);
        quantityLabel.VerticalAlignment=VerticalAlignment.Center;
        if(!brand)units.FontSize=quantityLabel.FontSize=inlineCheckout?BodySize:15;
        if(inlineCheckout){
            units.MinHeight=units.Height=30;
            units.Margin=new Thickness(0);
            quantity.Margin=new Thickness(0,3,4,seats?4:5);
        }
        quantityLabel.Foreground=checkoutInk;
        if(brand)units.Text=styles.Count.ToString(CultureInfo.InvariantCulture);
        else summary.Children.Add(quantity);
        System.Windows.Automation.AutomationProperties.SetName(units,CashierText("数量"));
        var subject=new TextBox{Text=styleTitle??application??(service=="geo"?"":BusinessName(service)),MaxLength=160};
        var brandLabel=EnterpriseLabel(CashierText("品牌编号"));
        bool geoRenewal=service=="geo"&&!String.IsNullOrWhiteSpace(application);
        if(geoRenewal)productName.TextWrapping=TextWrapping.Wrap;
        if(service=="geo"&&!geoRenewal){
            summary.Children.Add(brandLabel);summary.Children.Add(subject);
            System.Windows.Automation.AutomationProperties.SetName(subject,CashierText("品牌编号"));
        }
        TextBlock subtotal=null,discount=null,subtotalCaption=null,discountCaption=null;
        if(inlineCheckout&&!seats){
            var savedPriceCaption=priceCaption;
            subtotal=summaryRow("小计",false);subtotalCaption=priceCaption;
            discount=summaryRow("可用抵扣",false);discountCaption=priceCaption;
            priceCaption=savedPriceCaption;
        }
        var total=summaryRow("订单金额",true);
        var net=EnterpriseLabel("",BodySize,true);net.TextAlignment=TextAlignment.Right;net.Visibility=Visibility.Collapsed;summary.Children.Add(net);
        var choices=new StackPanel{Margin=new Thickness(20,22,15,7)};
        var none=new RadioButton{Content=WalletBenefitName("none"),GroupName="EnterpriseOrderBenefit",IsChecked=true};
        var coupon=new RadioButton{Content=WalletBenefitName("coupon"),GroupName=none.GroupName,IsEnabled=false};
        var pack=new RadioButton{Content=WalletBenefitName("service_pack"),GroupName=none.GroupName,IsEnabled=false,
            ToolTip=CashierText("此订单暂不可使用服务包。")};
        ToolTipService.SetShowOnDisabled(pack,true);
        System.Windows.Automation.AutomationProperties.SetHelpText(pack,CashierText("此订单暂不可使用服务包。"));
        var radioFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='RadioButton'>
 <DockPanel Background='Transparent'>
  <Grid Width='13' Height='13' Margin='0,0,7,0'>
   <Ellipse Name='ring' Stroke='#767676' Fill='White'/>
   <Ellipse Name='dot' Width='7' Height='7' Fill='#005CC8' Visibility='Hidden'/>
  </Grid>
  <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True'/>
 </DockPanel>
 <ControlTemplate.Triggers>
  <Trigger Property='IsChecked' Value='True'>
   <Setter TargetName='ring' Property='Stroke' Value='#005CC8'/>
   <Setter TargetName='dot' Property='Visibility' Value='Visible'/>
  </Trigger>
  <Trigger Property='IsEnabled' Value='False'>
   <Setter TargetName='ring' Property='Stroke' Value='#C5CDD6'/>
   <Setter TargetName='ring' Property='Fill' Value='#F2F4F7'/>
  </Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
        foreach(var option in new[]{none,coupon,pack}){
            option.Template=radioFace;option.MinHeight=28;option.Foreground=Ink("#193752");option.FontSize=brand?14:15;
            choices.Children.Add(option);
        }
        var optionsBox=new Grid{Margin=new Thickness(0,brand?5:4,0,0)};
        optionsBox.Children.Add(new Border{Margin=new Thickness(0,8,0,0),CornerRadius=new CornerRadius(8),
            BorderThickness=new Thickness(1),BorderBrush=Ink("#DAE5F3")});
        var legend=EnterpriseLabel(CashierText("优惠方式"),brand?14:15);
        legend.Foreground=Ink("#193752");
        legend.Margin=new Thickness(15,0,0,0);legend.Padding=new Thickness(2,0,2,0);
        legend.Background=Brushes.White;legend.VerticalAlignment=VerticalAlignment.Top;
        legend.HorizontalAlignment=HorizontalAlignment.Left;
        optionsBox.Children.Add(legend);
        System.Windows.Automation.AutomationProperties.SetLabeledBy(choices,legend);
        optionsBox.Children.Add(choices);sheet.Children.Add(optionsBox);
        var note=EnterpriseLabel("",brand?14:15);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,brand?17:16,0,5);sheet.Children.Add(note);
        note.Foreground=Ink("#193752");
        var actions=new WrapPanel{HorizontalAlignment=inlineCheckout?HorizontalAlignment.Left:HorizontalAlignment.Right,
            Margin=new Thickness(0,brand?10:seats||planPurchase?11.5:10.5,0,brand?12:planPurchase?10:11)};
        var cancel=Btn(CashierText("取消"),()=>closeCheckout());cancel.IsCancel=!inlineCheckout;
        if(!brand)cancel.Padding=new Thickness(12,5,12,5);
        cancel.Foreground=Ink(brand?"#193752":"#18324F");
        actions.Children.Add(cancel);sheet.Children.Add(actions);
        Func<string> selectedBenefit=()=>coupon.IsChecked==true?"coupon":"none";
        Func<int> readCount=()=>{
            int value;
            return int.TryParse(units.Text,out value)&&value>0&&(!seats||value<=100000)&&price<=long.MaxValue/value?value:0;
        };

        // Local sample only, no account loading or quote/order API.
        var quote=new EnterpriseClient.Item();
        quote.periodSpans=new[]{quote};
        quote.price=planPurchase?11900:price;
        quote.netFee=seats?500:quote.price;
        quote.usdtQuote=seats?"0.74":planPurchase?"17.63":Display[index];
        // 1427-1440, 1444-1539. Render only.
        Button confirm=null,retry=null;
        string messageKey="";
        Action<string> setNote=key=>{
            messageKey=key;
            note.Text=CashierText(key);
            if(inlineCheckout&&!seats&&(key=="每笔订单可选一种优惠。"||key=="已选择企业抵扣券，实际抵扣以钱包核价为准。"))
                note.Text+=" "+CashierText("如有另计费用，以对应项目的正式报价单为准。");
        };
        // Keep the actions stationary once the wallet offers a discount, including during rechecks.
        bool reserveNet=false;
        Action hideNet=()=>{
            net.Text=CashierText("待付金额");
            net.Visibility=reserveNet?Visibility.Hidden:Visibility.Collapsed;
        };
        int lastSeatDays=0;
        long lastSeatEnd=0;
        Action showSeatPeriod=()=>{
            if(inlineCheckout&&seats){
                bool zh=enterpriseLanguageIndex==0;
                ownedLabel.Text=CashierText("已购席位");
                daysLabel.Text=CashierText("剩余天数");
                endsLabel.Text=CashierText("新增席位统一到期日");
                ownedSeats.Text=plan==null?"—":plan.seats+(zh?" 席":"");
                daysLeft.FlowDirection=FlowDirection.LeftToRight;
                daysLeft.Text=lastSeatDays>0?lastSeatDays+" / 30"+(zh?" 天":""):"—";
                endsOn.Text="—";
                if(lastSeatEnd>0){
                    var ending=DateTimeOffset.FromUnixTimeSeconds(lastSeatEnd).ToOffset(TimeSpan.FromHours(8));
                    endsOn.Text=zh?ending.ToString(ending.TimeOfDay==TimeSpan.Zero?
                        "yyyy年M月d日":"yyyy年M月d日 HH:mm",CultureInfo.InvariantCulture):ServiceDate(lastSeatEnd);
                }
                return;
            }
            if(lastSeatDays==0){period.Text=seatInfo;return;}
            string days=(seatInfo.Length>0?seatInfo+" · ":"")+CashierText("剩余天数")+"　";
            string ratio=lastSeatDays+" / 30",expiry=" · "+CashierText("新增席位统一到期日")+"　";
            string date=ServiceDate(lastSeatEnd);
            if(enterpriseLanguageIndex==0){
                var end=DateTimeOffset.FromUnixTimeSeconds(lastSeatEnd).ToOffset(TimeSpan.FromHours(8));
                var format=end.TimeOfDay==TimeSpan.Zero?"yyyy 年 M 月 d 日":"yyyy 年 M 月 d 日 HH:mm";
                period.Text=(seatInfo.Length>0?"已购 "+plan.seats+" 席。":"")+"本次按剩余 "+lastSeatDays+
                    " / 30 天计费，新增席位统一于 "+end.ToString(format,CultureInfo.InvariantCulture)+"到期。";
            }else if(dialog.FlowDirection==FlowDirection.RightToLeft){
                period.Inlines.Clear();
                period.Inlines.Add(days);
                period.Inlines.Add(new System.Windows.Documents.Run(ratio){FlowDirection=FlowDirection.LeftToRight});
                period.Inlines.Add(expiry);
                period.Inlines.Add(new System.Windows.Documents.Run(date){FlowDirection=FlowDirection.LeftToRight});
            }else period.Text=days+ratio+expiry+date;
        };
        Action<EnterpriseClient.Item> showPlanBreakdown=read=>{
            bool zh=enterpriseLanguageIndex==0;
            productName.Text=LocalizedBusinessName(BusinessName(service));
            priceCaption.Text=CashierText("基础费");
            planSeatsLabel.Text=CashierText("员工席位");
            unitPrice.Text=planSeats.Text="—";
            if(read==null)return;
            var span=read.periodSpans[0];
            bool uniform=read.periodSpans.All(x=>x.baseFee==span.baseFee&&x.billableSeats==span.billableSeats);
            if(!uniform){
                unitPrice.Text=facePrice(read.baseFee);
                planSeats.Text=facePrice(read.seatFee);
                return;
            }
            var perPeriod=zh?" / 期":" · "+CashierText("每期");
            if(zh&&span.baseFee>0){
                productName.Text+="基础费 · 付费周期";
                priceCaption.Text=CashierText("单价");
            }
            // Each unit only uses its own matching catalog display. Rounded unit
            // equivalents cannot be multiplied to derive an order or seat subtotal.
            unitPrice.Text=facePrice(span.baseFee)+MatchingCycleDisplay(span.baseFee,price,estimate)+perPeriod;
            planSeatsLabel.Text+=zh?"（"+span.billableSeats+" 席，老板不计）":" · "+span.billableSeats;
            long standardSeatRate=0;
            if(read.standardCycleRates!=null)read.standardCycleRates.TryGetValue("seat_add",out standardSeatRate);
            planSeats.Text=facePrice(read.seatUnitFee)+MatchingCycleDisplay(read.seatUnitFee,standardSeatRate,DisplayEstimate(read.standardCycleUsdt,"seat_add"))+
                (zh?" / 席":" · "+CashierText("每席"))+perPeriod+
                (zh?"，合计 ":" · ")+facePrice(span.seatFee)+perPeriod;
        };
        Action<EnterpriseClient.Item,int> renderQuote=(read,count)=>{
            if(planSeats!=null)showPlanBreakdown(read);
            else if(planPurchase){
                var prices=read.periodSpans.Select(x=>x.unitPrice).Distinct().ToArray();
                unitPrice.Text=prices.Length==1?facePrice(prices[0])+" · "+CashierText("每期"):CashierText("按期计费");
                period.Text=CashierText("基础费")+" "+facePrice(read.baseFee)+" · "+
                    (seatInfo.Length>0?seatInfo:CashierText("员工席位"))+"　"+facePrice(read.seatFee);
                if(enterpriseLanguageIndex==0&&count==1&&read.seats>0&&read.baseFee>0&&read.periodSpans[0].billableSeats==read.seats){
                    period.Text="含基础费 "+(read.baseFee/100m).ToString("#,0.##",CultureInfo.InvariantCulture)+" 元及 "+read.seats+
                        " 个员工席位 "+(read.seatFee/100m).ToString("#,0.##",CultureInfo.InvariantCulture)+" 元。";
                }
            }
            total.Text=facePrice(seats?read.amount:read.price)+(read.couponDeduction==0&&!String.IsNullOrEmpty(read.usdtQuote)?" ≈ "+read.usdtQuote+" USDT":"");
            if(count==1&&planPurchase&&!inlineCheckout)unitPrice.Text=total.Text+" · "+CashierText("每期");
            if(subtotal!=null){
                subtotal.Text=total.Text;
                discount.Text=selectedBenefit()=="none"?WalletBenefitName("none"):Yuan(read.couponDeduction);
                total.Text=facePrice(read.netFee)+(String.IsNullOrEmpty(read.usdtQuote)?"":" ≈ "+read.usdtQuote+" USDT");
            }
            if(seats){
                lastSeatDays=read.remainingDays;
                lastSeatEnd=read.periodEnd;
                showSeatPeriod();
            }
            if(subtotal!=null||read.couponDeduction==0&&read.netFee==(seats?read.amount:read.price))hideNet();
            else{
                reserveNet=true;
                net.Text=CashierText("待付金额")+"　"+Yuan(read.netFee)+(String.IsNullOrEmpty(read.usdtQuote)?"":"　≈ "+read.usdtQuote+" USDT");
                net.Visibility=Visibility.Visible;
            }
        };

        retry=Btn("重新核价",()=>{throw new InvalidOperationException("No requests");});
        retry.Visibility=Visibility.Collapsed;actions.Children.Add(retry);
        confirm=EnterprisePrimary("确认付款",()=>{throw new InvalidOperationException("No transaction");});
        // 1621-1625, 1630-1665. Original control sizing and Simplified Chinese bindings.
        confirm.IsEnabled=false;confirm.FontWeight=FontWeights.Bold;confirm.MinWidth=86;
        if(!brand)cancel.Height=retry.Height=confirm.Height=35;
        if(!brand)cancel.FontSize=confirm.FontSize=close.FontSize=15;
        confirm.Margin=new Thickness(4,4,0,4);actions.Children.Add(confirm);
        if(inlineCheckout)StyleInlineServiceActions(actions,cancel,retry,confirm,legend,note,none,coupon,pack);
        Action localize=()=>{
            dialog.Language=sheet.Language=Language;
            dialog.FlowDirection=sheet.FlowDirection=Language.IetfLanguageTag=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
            checkoutTitle.Text=dialog.Title=CashierText(inlineCheckout?(seats?"增购席位":"开通并付款"):"钱包收银台");
            close.ToolTip=CashierText("关闭");
            System.Windows.Automation.AutomationProperties.SetName(close,CashierText("关闭"));
            productName.Text=brand?SettingText("个性化服务"):seats?CashierText(inlineCheckout?"当前维护周期":"增购席位"):LocalizedBusinessName(BusinessName(service));
            if(geoRenewal)productName.Text+=" · "+application;
            if(brand)styleCount.Text=String.Format(CashierText("已选择 {0} 项品牌样式更换。"),styles.Count);
            quantityLabel.Text=CashierText(!inlineCheckout?"数量":seats?"新增席位数":maintenance||service=="geo"?"购买期数":"购买件数");
            System.Windows.Automation.AutomationProperties.SetName(units,quantityLabel.Text);
            if(service=="geo"){
                brandLabel.Text=CashierText("品牌编号");
                System.Windows.Automation.AutomationProperties.SetName(subject,brandLabel.Text);
            }
            none.Content=WalletBenefitName("none");coupon.Content=WalletBenefitName("coupon");pack.Content=WalletBenefitName("service_pack");
            pack.ToolTip=CashierText("此订单暂不可使用服务包。");
            System.Windows.Automation.AutomationProperties.SetHelpText(pack,(string)pack.ToolTip);
            legend.Text=CashierText("优惠方式");
            cancel.Content=CashierText(inlineCheckout&&seats?"返回企业版维护":"取消");
            retry.Content=CashierText("重新核价");confirm.Content=CashierText(inlineCheckout?"开通并付款":"确认付款");
            totalCaption.Text=CashierText(!inlineCheckout?"订单金额":seats?"本次应付":"合计应付");
            if(subtotal!=null){
                subtotalCaption.Text=CashierText("小计");
                discountCaption.Text=CashierText("可用抵扣");
                if(quote==null&&selectedBenefit()=="none")discount.Text=WalletBenefitName("none");
            }
            int count=readCount();
            seatInfo=plan!=null&&plan.seats>0?CashierText("已购席位")+" "+plan.seats:"";
            priceCaption.Text=CashierText(seats?"整期单价":"单价");
            originalUnitPrice=displayUnit();
            unitPrice.Text=originalUnitPrice;
            if(seats)showSeatPeriod();else period.Text=seatInfo;
            if(quote!=null)renderQuote(quote,count);
            else if(planSeats!=null)showPlanBreakdown(null);
            if(messageKey.Length>0)setNote(messageKey);
        };

        if(inlineCheckout)throw new InvalidOperationException("Purchase was redirected");
        Exception error=null;
        var guard=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
        guard.Tick+=(s,e)=>{guard.Stop();error=new TimeoutException(service);dialog.Close();};
        dialog.Loaded+=(s,e)=>{
            localize();
            setNote("每笔订单可选一种优惠。");
            confirm.IsEnabled=true;
        };
        dialog.ContentRendered+=(s,e)=>{
            try{
                var root=(Border)dialog.Content;
                var scroll=(ScrollViewer)root.Child;
                var id=service+"-"+width;
                DrawIdle(dialog);
                Need(dialog.Owner==this&&ownerPanel.Children.Count==2&&ownerPanel.Children[0] is Canvas,"missing owner or shade");
                Need(dialog.ActualWidth==500&&Live(close,root),"dialog or dismiss geometry");
                Need(none.IsChecked==true&&pack.IsChecked!=true&&coupon.IsChecked!=true,"benefit choice");
                WriteFrame(root,id+"-open");
                var start=Box(close,root);
                scroll.ScrollToBottom();DrawIdle(dialog);
                Need(Live(cancel,root)&&Live(confirm,root),"buttons not reachable at scroll end");
                WriteFrame(root,id+"-bottom");
                var normal=Box(confirm,root);
                double initialHeight=root.ActualHeight;
                var dimensions=new[]{root.ActualWidth,root.ActualHeight};
                // The authorized coupon variant reserves a single line on every price refresh.
                reserveNet=true;coupon.IsEnabled=true;hideNet();DrawIdle(dialog);
                scroll.ScrollToBottom();DrawIdle(dialog);
                var reserved=Box(confirm,root);double reservedHeight=root.ActualHeight;
                coupon.IsChecked=true;
                quote.netFee=new long[]{64900,14900,4900,94900,6900,250}[index];
                quote.couponDeduction=new long[]{5000,5000,5000,5000,5000,250}[index];
                quote.usdtQuote="";
                renderQuote(quote,1);
                setNote("已选择企业抵扣券，实际抵扣以钱包核价为准。");DrawIdle(dialog);
                scroll.ScrollToBottom();DrawIdle(dialog);
                var selected=Box(confirm,root);
                Need(Math.Abs(selected[1]-reserved[1])<.01&&Math.Abs(root.ActualHeight-reservedHeight)<.01,"coupon position changed");
                Need(coupon.IsChecked==true&&none.IsChecked==false&&pack.IsChecked!=true,"double selection");
                WriteFrame(root,id+"-coupon");
                var details=new {name=id,mode="owned",size=dimensions,referenceHeight=Heights[index],delta=initialHeight-Heights[index],
                    title=productName.Text,price=unitPrice.Text,total=total.Text,close=start,confirm=normal,
                    reserved=reserved,coupon=selected,checkoutHeight=reservedHeight,scrollRange=scroll.ScrollableHeight,
                    closeAction=width==1140?"cancel":"close"};
                captures.Add(details);
                Console.WriteLine("PURCHASE_VIEW "+serializer.Serialize(details));
                var dismiss=width==1140?cancel:close;
                dismiss.BringIntoView();DrawIdle(dialog);
                Need(Live(dismiss,root),"dismiss target");
                dismiss.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }catch(Exception ex){error=ex;if(dialog.IsVisible)dialog.Close();}
        };
        guard.Start();
        try{ShowWalletOverPage(ownerPanel,dialog);}
        finally{guard.Stop();}
        if(error!=null)throw error;
    }
}
