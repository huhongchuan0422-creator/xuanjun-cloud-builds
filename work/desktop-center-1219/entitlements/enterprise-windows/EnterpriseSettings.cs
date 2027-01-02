using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Globalization;
using System.IO;

partial class Workspace {
    // Synchronous resolvers may read an authorized local snapshot only. No network on the UI thread.
    Func<string,string,Func<string,string>> trademarkTextSnapshot, trademarkImageSnapshot;
    object trademarkSnapshotBinding;
    internal void BindTrademarkSnapshots(Func<string,string,Func<string,string>> text,
                                         Func<string,string,Func<string,string>> image){
        Dispatcher.VerifyAccess();
        var owner=account;
        var revision=enterprise.SessionRevision;
        var binding=trademarkSnapshotBinding=new object();
        Func<bool> current=()=>owner!=null&&account==owner&&account.role=="admin"&&
            revision==enterprise.SessionRevision&&binding==trademarkSnapshotBinding;
        Func<Func<string,string,Func<string,string>>,bool,Func<string,string,Func<string,string>>> guard=(resolve,visual)=>{
            if(resolve==null||!current())return null;
            return (reference,scope)=>{
                if(!current()||String.IsNullOrWhiteSpace(reference)||String.IsNullOrWhiteSpace(scope))return null;
                var read=resolve(reference,scope);
                if(read==null||!current())return null;
                return raw=>{
                    if(!current()||String.IsNullOrEmpty(raw)||raw.Length>8192)return null;
                    var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=8192,RecursionLimit=12};
                    var q=json.Deserialize<Dictionary<string,object>>(raw);
                    if(q==null||!Equals(q["scope"],scope)||!Equals(q["service"],"trademark")||
                        !Equals(q["action"],"risk")||!Equals(q["consent"],true)||q.ContainsKey("gray64")!=visual)return null;
                    var result=read(raw);
                    if(!current()||String.IsNullOrEmpty(result)||result.Length>8192)return null;
                    var response=json.Deserialize<Dictionary<string,object>>(result);
                    if(response==null||!Equals(response["reference"],reference)||!Equals(response["mode"],visual?"image":"text"))return null;
                    foreach(var field in new[]{"scope","service","requestId","name","category"})
                        if(!Equals(response[field],q[field]))return null;
                    if(!Equals(json.Serialize(q["items"]),json.Serialize(response["items"])))return null;
                    return result;
                };
            };
        };
        trademarkTextSnapshot=guard(text,false);
        trademarkImageSnapshot=guard(image,true);
    }
    async Task<EnterpriseClient.Item> ReadServicePayment(EnterpriseClient.Item locked,string reference){
        string service=locked.service;
        if(service!="copyright"&&service!="trademark")
            return await enterprise.Send(new{action="service_payment_status",reference});
        var raw=await enterprise.SendMaterial(new Dictionary<string,object>{
            {"action","service_payment_status"},{"reference",reference}});
        if(!ValidBusinessPayment(raw,service,reference))throw new InvalidDataException("PAYMENT_RECEIPT_MISMATCH");
        if(locked.reference!=reference)throw new InvalidDataException("PAYMENT_REFERENCE_MISMATCH");
        CheckedBusinessDue(raw,locked.price,locked.netFee,locked.couponDeduction,locked.units);
        return new System.Web.Script.Serialization.JavaScriptSerializer().ConvertToType<EnterpriseClient.Item>(raw);
    }
    static DateTime BeijingToday(){return DateTime.UtcNow.AddHours(8).Date;}
    static string Yuan(long fen){return "¥"+(fen/100m).ToString("N2",CultureInfo.InvariantCulture);}
    string StyleUsdtReference(int count){return EnterprisePriceReference(990L*count);}
    string EnterprisePriceReference(long fen,string supplied=null){
        if(!String.IsNullOrWhiteSpace(supplied))return supplied;
#if UNIFIED
        // Convert the line total once. A display fallback never becomes an order quote.
        return fen!=0?" · "+WalletCopy("参考价")+" \u2066≈ "+ReferenceUsdt(fen/100m)+" USDT\u2069":"";
#else
        return "";
#endif
    }
    static string Day(DateTime value){return value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    static string ServiceDate(long stamp){
        return new DateTime(1970,1,1).AddSeconds(stamp).AddHours(8).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
    }
    string EnterpriseGeoTerm(EnterpriseClient.Item item){
        if(!item.expires.HasValue)return "—";
        if(item.starts.HasValue&&item.starts.Value>0&&item.starts.Value<item.expires.Value){
            var start=new DateTime(1970,1,1).AddSeconds(item.starts.Value).AddHours(8);
            var end=new DateTime(1970,1,1).AddSeconds(item.expires.Value).AddHours(8);
            return enterpriseLanguageIndex==0?"服务有效期　"+start.ToString("yyyy年M月d日")+" 至 "+end.ToString("yyyy年M月d日"):
                Day(start)+" – "+Day(end);
        }
        return String.Format(CashierText("到期时间 · {0}（北京时间）"),ServiceDate(item.expires.Value));
    }
    static string UnitEstimate(EnterpriseClient.Item catalog,string service){
        return DisplayEstimate(catalog.unitUsdtQuotes,service);
    }
    static bool HasServiceRightsSnapshot(EnterpriseClient.Item data){
        return data!=null&&data.rightsAvailable!=false&&data.items!=null;
    }
    static bool ServicePurchaseAllowed(EnterpriseClient.Item data){
        // Legacy writable catalogs predate availability flags and list prices.
        return data.readOnly!=true&&(data.canPurchase==true||
            (data.canPurchase==null&&data.readOnly==null&&data.pricesAvailable==null&&data.listPrices==null&&
             data.rightsAvailable==null&&data.applicationsAvailable==null&&data.planAvailable==null));
    }
    string ServiceListPrice(EnterpriseClient.Item data,string key){
        long fen;
        if(data==null||data.listPrices==null||!data.listPrices.TryGetValue(key,out fen)||fen<=0)return "";
        return CashierText("原价")+" "+Yuan(fen)+DisplayEstimate(data.listUsdtReferences,key);
    }
    static string CycleRateText(EnterpriseClient.Item catalog,string service,bool dual){
        long amount;
        if(catalog==null||catalog.standardCycleRates==null||
           !catalog.standardCycleRates.TryGetValue(service,out amount)||amount<=0)return "—";
        string number=(amount/100m).ToString("0.##",CultureInfo.InvariantCulture);
        return dual?"¥"+number+DisplayEstimate(catalog.standardCycleUsdt,service):number;
    }
    static string DisplayEstimate(Dictionary<string,string> quotes,string service){
        string value;
        if(quotes==null||!quotes.TryGetValue(service,out value)||
           !System.Text.RegularExpressions.Regex.IsMatch(value??"",@"\A[0-9]{1,12}\.[0-9]{2}\z")||
           value=="0.00")return "";
        return " ≈ "+value+" USDT";
    }
    static StackPanel ServicePath(Grid grid,int column){
        var panel=new StackPanel();
        var card=new Border{Child=panel,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),
            Background=Ink("#F8FBFF"),BorderBrush=Ink("#DBE6F3"),Padding=new Thickness(12),
            Margin=new Thickness(column==0?0:6,0,column==0?6:0,0)};
        Grid.SetColumn(card,column);
        grid.Children.Add(card);
        return panel;
    }
    Task EnterpriseLookup(EnterpriseClient.Item services,Dictionary<string,EnterpriseClient.Item> receipts){
            var page=AccountPage("知识产权查询");
            ((DockPanel)page.Children[0]).Children.OfType<TextBlock>().Single().Margin=new Thickness(0,0,0,8);
            var hint=EnterpriseLabel("",BodySize);hint.Foreground=Ink("#526B85");
            hint.Margin=new Thickness(0,2,0,4);
            var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(-6,0,-6,0)};
            page.Children.Add(cards);
            var lookupLabels=new List<Action>{()=>hint.Text=enterpriseLanguageIndex==0?"办理状态与更新时间取该企业的实际业务记录。":SettingText("登录办理机构官网，查询申请受理结果和进度。")};
            OfficialLookup(cards,lookupLabels,"专利查询","国家知识产权局 · 专利业务办理系统","https://cponline.cnipa.gov.cn/");
            OfficialLookup(cards,lookupLabels,"软著查询","中国版权保护中心","https://www.ccopyright.com.cn/");
            OfficialLookup(cards,lookupLabels,"商标查询","国家知识产权局 · 商标网上查询","https://wcjs.sbj.cnipa.gov.cn/");
            var table=new StackPanel{Margin=new Thickness(0,8,0,0)};
            Action<string[],bool,string> append=(cells,isHead,serviceKey)=>{
                var line=new Grid{Background=isHead?Ink("#EDF4FD"):Brushes.White};
                foreach(var size in new[]{137,137,91,112,91,125,143})line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(size,GridUnitType.Star)});
                // Keep the full agency link (中国版权保护中心) visible and aligned with the header.
                var headingLengths=new[]{4,4,2,4,4,6,8};
                for(int i=0;i<headingLengths.Length;i++)
                    line.ColumnDefinitions[i].MinWidth=headingLengths[i]*BodySize+12;
                line.MinHeight=36;
                foreach(var value in cells){
                    var cell=EnterpriseLabel(value,BodySize,isHead);cell.Foreground=Ink("#18324F");
                    cell.VerticalAlignment=VerticalAlignment.Center;
                    cell.Margin=new Thickness(8,2,2,2);
                    Grid.SetColumn(cell,line.Children.Count);
                    if(!isHead&&line.Children.Count==6){
                        string agency=value;
                        bool mark=serviceKey=="trademark";
                        var official=Btn(agency,()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                            agency=="中国版权保护中心"?"https://www.ccopyright.com.cn/":mark?"https://wcjs.sbj.cnipa.gov.cn/":"https://cponline.cnipa.gov.cn/"){UseShellExecute=true}));
                        official.BorderThickness=new Thickness(0);official.Padding=new Thickness(0);official.MinHeight=24;
                        official.Margin=new Thickness(8,0,0,0);Grid.SetColumn(official,6);line.Children.Add(official);
                    }else line.Children.Add(cell);
                }
                table.Children.Add(new Border{Child=line,BorderBrush=Ink("#E1E9F3"),BorderThickness=new Thickness(0,0,0,1),SnapsToDevicePixels=true});
            };
            append(new[]{"申请编号","受理编号","项目","申请时间","办理状态","状态更新时间","官方查询"},true,"");
            if(!HasServiceRightsSnapshot(services))lookupLabels.Add(()=>hint.Text=CashierText("暂未取得企业服务记录，请稍后重试。"));
            foreach(var entry in HasServiceRightsSnapshot(services)?services.items:new EnterpriseClient.Item[0]){
                if(entry==null)continue;
                if(entry.service=="copyright"||entry.service=="trademark"){
                    EnterpriseClient.Item receipt=null;
                    if(!String.IsNullOrWhiteSpace(entry.reference))receipts.TryGetValue(entry.reference,out receipt);
                    var cells=MaterialLookupCells(services,entry,receipt);
                    if(cells!=null)append(cells,false,entry.service);
                    continue;
                }
                if(!entry.submitted.HasValue||String.IsNullOrWhiteSpace(entry.receipt)||entry.service!="patent")continue;
                append(new[]{entry.reference,entry.receipt,entry.title??entry.subject,
                    new DateTime(1970,1,1).AddSeconds(entry.submitted.Value).AddHours(8).ToString("M 月 d 日"),CashierText(CaseStatus(entry.state)),
                    entry.updated>0?new DateTime(1970,1,1).AddSeconds(entry.updated).AddHours(8).ToString("M 月 d 日"):"—",entry.service=="copyright"?"中国版权保护中心":"国家知识产权局"},false,entry.service);
            }
            page.Children.Add(table);
            page.Children.Add(hint);
            LocalizeAccountPage(page,lookupLabels,()=>EnterpriseNavigationText("知识产权查询"));
            return Task.CompletedTask;
    }
    async Task ShowMaterialCases(EnterpriseClient.Item catalog, EnterpriseClient.Item order, StackPanel line){
        var owner=account;
        int revision=enterprise.SessionRevision;
        Func<bool> live=()=>line.IsLoaded && account==owner && owner!=null && owner.role=="admin" &&
            revision==enterprise.SessionRevision;
        if(!live())return;
        var cases=await enterprise.Send(new{action="ip_cases",service=order.service,reference=order.reference});
        if(!live())return;
        if(cases==null || cases.reference!=order.reference || cases.service!=order.service || cases.items==null ||
            cases.items.Any(x=>x==null || String.IsNullOrWhiteSpace(x.caseId) || x.caseId.Any(Char.IsControl) ||
                String.IsNullOrWhiteSpace(x.title) || !(x.submitted>0) || x.submitted>253402271999L) ||
            cases.items.Select(x=>x.caseId).Distinct().Count()!=cases.items.Length)
            throw new InvalidDataException("INVALID_APPLICATION_LIST");
        var panel=new StackPanel{Margin=new Thickness(20)};
        var dialog=new Window{Owner=this,Title=CashierText("办理进度"),Width=460,MaxHeight=600,
            SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            FontFamily=NativeTypeface,FontSize=BodySize,Content=new ScrollViewer{Content=panel,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        panel.Children.Add(EnterpriseLabel("原订单 "+WalletDisplayNumber(order),BodySize));
        var detail=EnterpriseLabel("",BodySize);
        var actions=new WrapPanel();
        var caseStatus=new StackPanel();
        var caseScroll=(ScrollViewer)dialog.Content;
        var rowCaption=new FrameworkElementFactory(typeof(TextBlock));
        rowCaption.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());
        rowCaption.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        var rowTemplate=new DataTemplate{VisualTree=rowCaption};
        bool working=false;
        int selection=0;
        Func<bool> current=()=>live() && dialog.IsVisible;
        Action<int> showStatus=stamp=>dialog.Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
                if(!current()||selection!=stamp||!caseStatus.IsLoaded)return;
                caseStatus.UpdateLayout();
                caseStatus.BringIntoView(new Rect(0,0,caseStatus.ActualWidth,
                    Math.Min(caseStatus.ActualHeight,caseScroll.ViewportHeight)));
            }));
        var duplicateLines=new HashSet<string>(cases.items
            .GroupBy(x=>x.title+" · "+ServiceDate(x.submitted.Value))
            .Where(g=>g.Count()>1).Select(g=>g.Key));
        int caseIndex=0;
        Action resetSelected=null;
        foreach(var entry in cases.items){
            var item=entry;
            var rowText=item.title+" · "+ServiceDate(item.submitted.Value);
            var caseLabel="本单第 "+(++caseIndex)+" 件";
            bool distinguish=duplicateLines.Contains(rowText);
            var detailTitle=distinguish?caseLabel+" · "+item.title:item.title;
            Button caseButton=null;
            caseButton=Btn(distinguish?caseLabel+" · "+rowText:rowText,async()=>{
                if(working||!current())return;
                if(resetSelected!=null)resetSelected();
                var fill=caseButton.Background;
                var ink=caseButton.Foreground;
                resetSelected=()=>{caseButton.Background=fill;caseButton.Foreground=ink;};
                caseButton.Background=Ink("#E5EFFF");
                caseButton.Foreground=Ink("#1249B0");
                working=true;
                int version=++selection;
                actions.Children.Clear();
                if(!catalog.ipCasesAvailable){
                    working=false;
                    detail.Text=detailTitle+"\n平台已登记 · "+ServiceDate(item.submitted.Value)+"（北京时间）\n办理方暂不可用，案件回执待核实。";
                    showStatus(version);
                    return;
                }
                detail.Text="正在核对办理进度…";
                try{
                    var result=await enterprise.Send(new{action="ip_case_status",service=order.service,
                        reference=order.reference,caseId=item.caseId});
                    if(!current())return;
                    if(MatchesMaterialOnly(order,item,result)){
                        detail.Text=detailTitle+"\n办理方案件回执待核实。\n材料签收记录\n"+result.summary;
                        return;
                    }
                    if(!MatchesBusinessReceipt(order,result)||result.caseId!=item.caseId||
                       result.submitted!=item.submitted||result.updated<item.submitted.Value){
                        detail.Text="未取得相符的逐件回执。";return;
                    }
                    string notice=result.state=="needs_material"?result.receipt:null;
                    detail.Text=detailTitle+"\n"+CaseStatus(result.state)+" · 办理方回执 "+result.receipt+
                        "\n"+ServiceDate(result.updated)+"（北京时间）";
                    if(!String.IsNullOrWhiteSpace(result.officialSummary))
                        detail.Text+="\n官方回执\n"+result.officialSummary;
                    if(!String.IsNullOrWhiteSpace(result.summary))
                        detail.Text+="\n材料签收记录\n"+result.summary;
                    if(result.state=="completed" && catalog.ipDeliveryAvailable!=false){
                        actions.Children.Add(Btn("保存办结文件",async()=>{
                            Func<bool> deliveryCurrent=()=>current()&&selection==version;
                            if(working||!deliveryCurrent())return;
                            working=true;
                            byte[] document=null;
                            string staging=null;
                            try{
                                var save=new Microsoft.Win32.SaveFileDialog{Filter="PDF|*.pdf",FileName="办结文件.pdf",DefaultExt=".pdf"};
                                if(save.ShowDialog(dialog)!=true||!deliveryCurrent())return;
                                if(File.Exists(save.FileName)||!String.Equals(Path.GetExtension(save.FileName),".pdf",StringComparison.OrdinalIgnoreCase)){
                                    detail.Text="请选择新的 PDF 文件名，已有文件保持不变。";return;
                                }
                                detail.Text="正在核对办结文件…";
                                document=await ReadDelivery(order.service,order.reference,item.caseId,result.receipt,deliveryCurrent,enterprise.SendMaterial);
                                Xuanjun.BusinessFlows.CopyrightFlow.Fingerprint(document);
                                if(!deliveryCurrent())return;
                                string tempName=Path.Combine(Path.GetDirectoryName(save.FileName),Path.GetRandomFileName());
                                using(var output=new FileStream(tempName,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                                    staging=tempName;
                                    output.Write(document,0,document.Length);
                                    output.Flush(true);
                                    output.Position=0;
                                    using(var hash=System.Security.Cryptography.SHA256.Create()){
                                        if(output.Length!=document.Length||
                                            !System.Linq.Enumerable.SequenceEqual(hash.ComputeHash(output),hash.ComputeHash(document)))
                                            throw new InvalidDataException();
                                    }
                                }
                                if(!deliveryCurrent())return;
                                File.Move(staging,save.FileName);
                                staging=null;
                                detail.Text="已核对并保存办结文件。";
                            }catch(Exception){if(deliveryCurrent())detail.Text="未能核实或保存办结文件，请重新查看办理进度。";}
                            finally{
                                if(document!=null)Array.Clear(document,0,document.Length);
                                if(staging!=null)try{File.Delete(staging);}catch(Exception){if(deliveryCurrent())detail.Text="临时文件清理失败，请检查保存目录。";}
                                working=false;
                            }
                        }));
                        return;
                    }
                    if(notice==null ? (!catalog.ipMaterialsAvailable ||
                        (result.state!="received"&&result.state!="processing")) : !catalog.ipCorrectionsAvailable)return;
                    Action<string,string> add=(kind,label)=>{
                        actions.Children.Add(Btn(label,async()=>{
                            Func<bool> valid=()=>current()&&selection==version;
                            if(working||!valid())return;
                            working=true;
                            byte[] bytes=null;
                            try{
                                var picker=new Microsoft.Win32.OpenFileDialog{Multiselect=false,
                                    Filter=kind=="artwork"?"PNG / JPEG|*.png;*.jpg;*.jpeg":"PDF|*.pdf"};
                                if(picker.ShowDialog(dialog)!=true||!valid())return;
                                using(var file=File.OpenRead(picker.FileName)){
                                    if(file.Length<1||file.Length>15*1024*1024)throw new InvalidDataException();
                                    using(var reader=new BinaryReader(file))bytes=reader.ReadBytes((int)file.Length);
                                }
                                if(kind=="artwork")Xuanjun.BusinessFlows.TrademarkFlow.DecodeArtwork(bytes);
                                else Xuanjun.BusinessFlows.CopyrightFlow.Fingerprint(bytes);
                                if(!ConfirmEnterpriseAction(label,item.title+" · "+item.caseId+"\n原订单 "+WalletDisplayNumber(order)+
                                    (notice==null?"":"\n补正通知 "+notice)+"\n"+Path.GetFileName(picker.FileName)+
                                    "\n仅交给本案办理方，不扣次。","确认递交",dialog)||!valid())return;
                                detail.Text="正在传输材料…";
                                var response=await TransferCaseMaterial(order.service,order.reference,item.caseId,
                                    kind,notice,bytes,valid,enterprise.SendMaterial);
                                if(!valid())return;
                                detail.Text=Equals(response["state"],"received")?
                                    item.title+" · 办理方已收件，回执 "+response["receipt"]:
                                    "签收待核实，请重新打开本案办理进度查询。";
                            }catch(Exception){
                                if(valid())detail.Text="材料签收未确认，请先重新查询本案办理进度。";
                            }finally{
                                if(bytes!=null)Array.Clear(bytes,0,bytes.Length);
                                working=false;
                            }
                        }));
                    };
                    string prefix=notice==null?"递交":"补正";
                    if(order.service=="trademark")add("artwork",prefix+"商标图样");
                    else{add("original",prefix+"签章页原件");add("signed",prefix+"签章成品");}
                }catch(Exception){if(current())detail.Text="暂未取得相符的办理方回执。";}
                finally{working=false;showStatus(version);}
            });
            caseButton.ContentTemplate=rowTemplate;
            caseButton.HorizontalContentAlignment=HorizontalAlignment.Left;
            caseButton.Height=Double.NaN;
            caseButton.MaxWidth=384;
            caseButton.ToolTip=caseButton.Content;
            panel.Children.Add(caseButton);
        }
        if(cases.items.Length==0)detail.Text=order.submitted>0
            ?"平台已登记，暂未查到清单。请稍后查原单，勿重复提交。"
            :"暂无已提交申请。";
        caseStatus.Children.Add(detail);
        caseStatus.Children.Add(actions);
        caseStatus.Children.Add(Btn(CashierText("关闭"),()=>dialog.Close()));
        panel.Children.Add(caseStatus);
        RoutedEventHandler release=(sender,args)=>dialog.Close();
        line.Unloaded+=release;
        try{dialog.ShowDialog();}finally{line.Unloaded-=release;}
    }
    async Task EnterpriseServices(string selected){
        var routeCurrent=BeginEnterpriseNavigation();
        int revision=enterprise.SessionRevision;
        if(selected=="query"){
            var owner=account;
            EnterpriseClient.Item records=null;
            var receipts=new Dictionary<string,EnterpriseClient.Item>(StringComparer.Ordinal);
            try{
                records=await enterprise.Send(new{action="services"});
                if(account!=owner||!routeCurrent())return;
                if(HasServiceRightsSnapshot(records)&&records.caseStatusAvailable){
                    foreach(var order in records.items){
                        if(!routeCurrent())return;
                        if(MaterialLookupCells(records,order,null)==null||order.state=="refunded")continue;
                        try{
                            var receipt=await enterprise.Send(new{action="case_status",reference=order.reference});
                            if(account!=owner||!routeCurrent())return;
                            if(MatchesBusinessReceipt(order,receipt))receipts.Add(order.reference,receipt);
                        }catch(System.Net.WebException){/* Keep the submitted order visible without a receipt. */}
                    }
                    if(!routeCurrent())return;
                    if(receipts.Count>0){
                        // A refund or a different submission can land while the receipt is in flight.
                        var previous=records;
                        records=await enterprise.Send(new{action="services"});
                        foreach(var key in receipts.Keys.ToArray()){
                            var current=SingleMaterialOrder(records,key);
                            var original=SingleMaterialOrder(previous,key);
                            if(current==null||original==null||current.service!=original.service||
                               !new MaterialDraft(original).SameOrder(current))receipts.Remove(key);
                        }
                    }
                }
            }catch(UnauthorizedAccessException){throw;}
            catch(System.Net.WebException){receipts.Clear();}
            if(account!=owner||!routeCurrent())return;
            if(HasServiceRightsSnapshot(records))ReconcileMaterialDrafts(records);
            await EnterpriseLookup(records,receipts);
            return;
        }
        var data=await enterprise.Send(new{action="services"});
        if(!routeCurrent())return;
        RenderEnterpriseServices(selected,data,revision);
    }
    void RenderEnterpriseServices(string selected,EnterpriseClient.Item data,int revision){
        if(data==null)data=new EnterpriseClient.Item{readOnly=true,pricesAvailable=false};
        bool rightsKnown=HasServiceRightsSnapshot(data);
        if(rightsKnown)ReconcileMaterialDrafts(data);
        long price=0;
        var items=rightsKnown?data.items:new EnterpriseClient.Item[0];
        bool published=data.pricesAvailable!=false&&data.prices!=null&&data.prices.TryGetValue(selected,out price)&&price>0;
        bool purchaseAllowed=ServicePurchaseAllowed(data);
        bool priced=published&&purchaseAllowed;
        var body=AccountPage(BusinessName(selected));
        var labels=new List<Action>();
        Func<string> serviceCaption=()=>EnterpriseNavigationText(BusinessName(selected))??BusinessName(selected);
        string purchaseLabel=selected=="geo"?"订阅品牌服务":"购买次数";
        var actions=new DockPanel{LastChildFill=false,Margin=new Thickness(0,8,0,12)};
        StackPanel owned=null;
        Grid serviceCards=null;
        Action<StackPanel> enterService=selectedLine=>{
            if(serviceCards==null)return;
            serviceCards.Visibility=Visibility.Collapsed;
            selectedLine.ClearValue(HeightProperty);selectedLine.IsHitTestVisible=true;selectedLine.Visibility=Visibility.Visible;
            selectedLine.BringIntoView();
        };
        var reload=CommandButton("",()=>EnterpriseServices(selected));
        actions.Children.Add(reload);
        labels.Add(()=>reload.Content=EnterpriseAccountText("刷新"));
        if(selected=="maintenance"){
            Action<Func<string>> addText=translate=>{
                var label=EnterpriseLabel("",BodySize,false);
                label.TextWrapping=TextWrapping.Wrap;
                body.Children.Add(label);
                labels.Add(()=>label.Text=translate());
            };
            var intro=EnterpriseLabel("");
            labels.Add(()=>intro.Text=enterpriseLanguageIndex==0?"企业版使用费按服务周期计收。":EnterpriseAccountText("企业版系统维护"));
            body.Children.Add(intro);
            ((DockPanel)body.Children[0]).Children.OfType<TextBlock>().First().Margin=new Thickness(0,0,0,8);
            intro.Margin=new Thickness(0,8,0,0);intro.Foreground=Ink("#18324F");
            var prices=new Grid{Margin=new Thickness(0,16,0,12),MinHeight=75};
            prices.ColumnDefinitions.Add(new ColumnDefinition());prices.ColumnDefinitions.Add(new ColumnDefinition());
            var baseCard=ServicePath(prices,0);var seatsCard=ServicePath(prices,1);
            var fee=EnterpriseLabel("",SectionSize,true);var seatsPrice=EnterpriseLabel("",SectionSize,true);
            var baseName=EnterpriseLabel("基础费");var seatName=EnterpriseLabel("员工席位");
            baseName.Foreground=seatName.Foreground=Ink("#18324F");
            baseName.Margin=seatName.Margin=new Thickness(4,4,4,3);
            fee.Margin=seatsPrice.Margin=new Thickness(4,2,4,3);
            baseCard.Children.Add(baseName);seatsCard.Children.Add(seatName);
            baseCard.Children.Add(fee);seatsCard.Children.Add(seatsPrice);body.Children.Add(prices);
            labels.Add(()=>{
                baseName.Visibility=seatName.Visibility=enterpriseLanguageIndex==0?Visibility.Visible:Visibility.Collapsed;
                fee.Text=enterpriseLanguageIndex==0?CycleRateText(data,"maintenance",true)+" / 30 天":
                    String.Format(EnterpriseAccountText("基础费 ¥{0} / 30 天，首次登录后的前三个周期免基础费。"),CycleRateText(data,"maintenance",false));
                seatsPrice.Text=enterpriseLanguageIndex==0?CycleRateText(data,"seat_add",true)+" / 席 / 30 天":
                    String.Format(EnterpriseAccountText("员工席位 ¥{0} / 席 / 30 天，自首个周期计收，按已购员工席位计算，老板不计。"),CycleRateText(data,"seat_add",false));
            });
            var terms=EnterpriseLabel("");
            labels.Add(()=>terms.Text=enterpriseLanguageIndex==0?
                "首次登录后的前三个周期免基础费。员工席位从首周期计收，按已购席位计算，老板不计。符合条件的费用可按规则抵扣。":
                EnterpriseAccountText("维护范围为本企业使用的整套企业版。符合条件的费用可按现有抵扣规则在收银台抵扣。"));
            terms.Margin=new Thickness(0,4,0,3);terms.Foreground=Ink("#18324F");
            body.Children.Add(terms);
            actions.Margin=new Thickness(-4,actions.Margin.Top+1,0,actions.Margin.Bottom);
            body.Children.Add(actions);
            bool planVisible=account.role=="admin";
            long baseRate=0,seatRate=0;
            bool planKnown=data.planAvailable!=false&&(data.planAvailable==null||data.enterprisePlan!=null);
            bool hasBase=purchaseAllowed&&planKnown&&data.standardCycleRates!=null&&data.standardCycleRates.TryGetValue("maintenance",out baseRate)&&baseRate>0;
            bool hasSeat=purchaseAllowed&&planKnown&&data.standardCycleRates!=null&&data.standardCycleRates.TryGetValue("seat_add",out seatRate)&&seatRate>0;
            if(!planKnown)addText(()=>CashierText("暂未取得企业服务计划。"));
            if(!purchaseAllowed)addText(()=>CashierText("仅供查看，暂未开放购买。"));
            Action<Button,bool> requireRate=(button,available)=>{
                button.IsEnabled=available;
                if(available)return;
                button.Opacity=.58;
                ToolTipService.SetShowOnDisabled(button,true);
                labels.Add(()=>button.ToolTip=!purchaseAllowed?CashierText("仅供查看，暂未开放购买。"):
                    !planKnown?CashierText("暂未取得企业服务计划。"):InvitationText("服务价格暂不可用，点击服务可重试。"));
            };
            if(planVisible){
                var buyMaintenance=EnterprisePrimary("",()=>{
                    if(hasBase&&hasSeat)PresentServiceWallet(WalletEntry.Purchase,selected,baseRate,null,
                        DisplayEstimate(data.standardCycleUsdt,selected),data.enterprisePlan,true);
                });
                requireRate(buyMaintenance,hasBase&&hasSeat);
                labels.Add(()=>buyMaintenance.Content=MeetingText("购买维护"));
                actions.Children.Insert(0,buyMaintenance);
            }
            if(account.canReadBills){
                var bills=CommandButton("",()=>EnterpriseBills(BeijingToday(),BeijingToday()));
                bills.BorderBrush=Ink("#B9CCE3");bills.Foreground=Ink("#18324F");
                labels.Add(()=>bills.Content=enterpriseLanguageIndex==0?"查看钱包与账单":WalletText("钱包与账单"));
                actions.Children.Add(bills);
            }
            if(account.role=="admin"){
                var addSeats=Btn("",()=>{
                    if(hasSeat)PresentServiceWallet(WalletEntry.Purchase,"seat_add",seatRate,null,
                        DisplayEstimate(data.standardCycleUsdt,"seat_add"),data.enterprisePlan);
                });
                requireRate(addSeats,hasSeat);
                addSeats.Padding=new Thickness(12,3,12,3);addSeats.MinHeight=addSeats.Height=32;
                addSeats.BorderBrush=Ink("#B9CCE3");addSeats.Foreground=Ink("#18324F");
                labels.Add(()=>addSeats.Content=enterpriseLanguageIndex==0?"增购席位":MeetingText("查看增购报价"));
                actions.Children.Insert(planVisible?1:0,addSeats);
                if(hasBase&&hasSeat&&data.applicationsAvailable!=false&&data.applications!=null)actions.Children.Remove(reload);
            }
            var offers=data.applicationsAvailable==false?new EnterpriseClient.Item[0]:data.applications??new EnterpriseClient.Item[0];
            foreach(var offer in offers){
                string state=offer.mode=="buyout"?"已买断":offer.active?"服务中":offer.price>0?"未开通":"价格待配置";
                var offerLabel=EnterpriseLabel("",SectionSize,true);
                body.Children.Add(offerLabel);
                labels.Add(()=>{
                    string amount=offer.price>0?" · "+String.Format(EnterpriseAccountText("{0} / 30 天"),Yuan(offer.price)):"";
                    offerLabel.Text=(offer.name??offer.subject)+amount+" · "+EnterpriseAccountText(state);
                });
                if(purchaseAllowed&&!offer.active&&offer.price>0){
                    var activate=EnterprisePrimary("",()=>ServiceDialog(selected,offer.price,offer.subject));
                    body.Children.Add(activate);
                    labels.Add(()=>activate.Content=EnterpriseAccountText("开通"));
                }
                if(offer.mode=="buyout"||offer.mode=="maintenance"){
                    var access=CommandButton("",()=>EnterpriseApplicationAccess(offer));
                    body.Children.Add(access);
                    labels.Add(()=>access.Content=EnterpriseAccountText("应用成员权限"));
                }
            }
            if(data.applicationsAvailable==false||data.applications==null)addText(()=>CashierText("暂未取得企业应用列表。"));
            else if(offers.Length==0&&!priced)addText(()=>EnterpriseAccountText("暂无已配置的维护服务。"));
        }else{
            body.Children[0].Visibility=body.Children[1].Visibility=Visibility.Collapsed;
            var paths=serviceCards=new Grid{Margin=new Thickness(0,0,0,14)};
            paths.ColumnDefinitions.Add(new ColumnDefinition());
            paths.ColumnDefinitions.Add(new ColumnDefinition());
            body.Children.Add(paths);
            owned=ServicePath(paths,0);
            var purchase=ServicePath(paths,1);
            ((Border)owned.Parent).Margin=new Thickness(0,0,7,0);
            ((Border)purchase.Parent).Margin=new Thickness(7,0,0,0);
            var leftTitle=EnterpriseLabel("",SectionSize,true);
            var rightTitle=EnterpriseLabel("",SectionSize,true);
            owned.Children.Add(leftTitle);
            purchase.Children.Add(rightTitle);
            bool geo=selected=="geo";
            Func<string> catalogPrice=()=>{
                string original=ServiceListPrice(data,selected);
                string unit=CashierText(geo?"每品牌 30 天 · {0}":"每件 · {0}");
                return String.IsNullOrEmpty(original)?"":String.Format(unit,original)+"\n";
            };
            Func<string> publishedPrice=()=>String.Format(CashierText(geo?"每品牌 30 天 · {0}":"每件 · {0}"),
                CashierText("已发布价")+" "+Yuan(price)+UnitEstimate(data,selected));
            Func<string> unavailablePrice=()=>{
                string text=catalogPrice();
                if(published)text+=publishedPrice()+"\n";
                if(text.Length>0&&(selected=="patent"||selected=="trademark"))text+=CashierText("官费另计")+"\n";
                return text+(data.pricesAvailable==false||data.prices==null?CashierText("暂未取得已发布价，请刷新。"):
                    published?CashierText("仅供查看，暂未开放购买。"):CashierText("暂无可购买的报价。"));
            };
            var rights=items.Where(x=>x.service==selected&&!String.IsNullOrWhiteSpace(x.reference)&&
                (geo ? x.state=="active"&&x.expires.HasValue : x.state=="available"&&x.remaining>0)).ToArray();
            var summary=EnterpriseLabel("",BodySize);
            summary.Margin=geo?new Thickness(4,8,4,10):new Thickness(4,10,4,42);
            summary.Foreground=Ink("#18324F");
            owned.Children.Add(summary);
            long count=rights.Sum(x=>(long)x.remaining);
            labels.Add(()=>{
                leftTitle.Text=CashierText(geo?"已购服务":"使用已有权益");
                rightTitle.Text=CashierText(geo?"续购服务":"增购申请次数");
                if(!purchaseAllowed)rightTitle.Text=EnterpriseAccountText("服务费");
                if(!rightsKnown){summary.Text=CashierText("暂未取得企业服务权益。");return;}
                summary.Text=geo?String.Join("\n",rights.Select(r=>(rights.Length>1?r.subject+" · ":"")+EnterpriseGeoTerm(r))):
                    String.Format(CashierText("{0} 件"),count);
                if(geo&&rights.Length==0)summary.Text="—";
                if(enterpriseLanguageIndex==0&&!geo){
                    if(selected=="patent"){
                        summary.Text="可用申请次数 ";
                        summary.Inlines.Add(new System.Windows.Documents.Bold(new System.Windows.Documents.Run(count+" 件")));
                    }else{
                        summary.Text="可用申请权益："+count+" 件";
                        rightTitle.Text="增购次数";
                    }
                }
            });
            if(priced){
                var estimate=UnitEstimate(data,selected);
                var buy=Btn("",()=>ServiceDialogWithEstimate(selected,price,
                    geo?SingleGeoRenewalBrand(rights):null,estimate));
                buy.Template=EnterpriseButtonFace;
                buy.BorderBrush=Ink("#B9CCE3");buy.Foreground=Ink("#18324F");
                buy.Height=buy.MinHeight=32;
                buy.Padding=new Thickness(12,3,12,3);
                buy.Margin=new Thickness(4,geo?4:8,4,4);
                if(geo){buy.Background=buy.BorderBrush=Ink("#145CC7");buy.Foreground=Brushes.White;}
                var priceLine=EnterpriseLabel("",BodySize);
                priceLine.Margin=new Thickness(4,8,4,10);priceLine.Foreground=Ink("#18324F");
                priceLine.TextWrapping=TextWrapping.Wrap;
                purchase.Children.Add(priceLine);
                var explanation=EnterpriseLabel("");explanation.Margin=new Thickness(4,6,4,8);
                explanation.Foreground=Ink("#18324F");
                purchase.Children.Add(explanation);
                purchase.Children.Add(buy);
                labels.Add(()=>{
                    buy.Content=CashierText(purchaseLabel);
                    priceLine.Text=catalogPrice()+publishedPrice();
                    explanation.Text="";
                    if(enterpriseLanguageIndex==0){
                        explanation.Text=geo?"":selected=="patent"?"可提前增购，付款后计入可用次数，留待后续申请。":
                            "可以提前增购，付款后按实际回执计入可用权益。";
                        if(rights.Length!=0)buy.Content=geo?"续购 GEO 优化":"继续购买次数";
                    }
                    if(selected=="patent"||selected=="trademark")priceLine.Text+=" · "+CashierText("官费另计");
                    explanation.Visibility=String.IsNullOrEmpty(explanation.Text)?Visibility.Collapsed:Visibility.Visible;
                });
            }else{
                var empty=EnterpriseLabel("",BodySize);
                purchase.Children.Add(empty);
                empty.TextWrapping=TextWrapping.Wrap;
                labels.Add(()=>empty.Text=unavailablePrice());
            }
            if(rightsKnown&&rights.Length==0&&selected=="patent"){
                paths.Children.Clear();
                paths.Margin=new Thickness(0,14,0,10);
                var fees=ServicePath(paths,0);
                var emptyCard=ServicePath(paths,1);
                var serviceFee=EnterpriseLabel("");
                fees.Children.Add(serviceFee);
                labels.Add(()=>serviceFee.Text=EnterpriseAccountText("服务费"));
                var patentPrice=EnterpriseLabel("",SectionSize,true);
                Action updatePatentPrice=()=>{
                    if(!priced){patentPrice.Text=unavailablePrice();return;}
                    string quote=publishedPrice();
                    string governmentFee=CashierText("官费另计");
                    string text=quote+" · "+governmentFee;
                    string displayed=text;
                    if(enterpriseLanguageIndex==0&&patentPrice.ActualWidth>0){
                        var unwrapped=new TextBlock{Text=text,FontFamily=patentPrice.FontFamily,FontSize=patentPrice.FontSize,
                            FontWeight=patentPrice.FontWeight,FontStretch=patentPrice.FontStretch,FontStyle=patentPrice.FontStyle};
                        unwrapped.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                        // Keep the fee qualifier together only when the price needs to wrap.
                        if(unwrapped.DesiredSize.Width>patentPrice.ActualWidth)
                            displayed=quote+" ·\u2060 \u2060官\u2060费\u2060另\u2060计";
                    }
                    displayed=catalogPrice()+displayed;
                    text=catalogPrice()+text;
                    if(patentPrice.Text!=displayed)patentPrice.Text=displayed;
                    System.Windows.Automation.AutomationProperties.SetName(patentPrice,text);
                };
                labels.Add(updatePatentPrice);
                patentPrice.SizeChanged+=(sender,args)=>{if(args.WidthChanged)updatePatentPrice();};
                fees.Children.Add(patentPrice);
                var benefitsTitle=EnterpriseLabel("");
                var benefitsEmpty=EnterpriseLabel("",SectionSize,true);
                emptyCard.Children.Add(benefitsTitle);
                emptyCard.Children.Add(benefitsEmpty);
                labels.Add(()=>{
                    benefitsTitle.Text=CashierText("可用权益");
                    benefitsEmpty.Text=CashierText("暂无可用");
                });
                foreach(var card in new[]{fees,emptyCard}){
                    var caption=(TextBlock)card.Children[0];caption.Foreground=Ink("#18324F");
                    caption.Margin=new Thickness(4,4,4,1);
                }
                if(priced){
                    var buyMore=EnterprisePrimary("",()=>ServiceDialogWithEstimate(selected,price,null,UnitEstimate(data,selected)));
                    labels.Add(()=>buyMore.Content=CashierText("购买次数"));
                    buyMore.Template=EnterpriseButtonFace;buyMore.Margin=new Thickness(0,4,0,0);body.Children.Add(buyMore);
                }else body.Children.Add(actions);
            }
        }
        if(selected!="maintenance"&&actions.Parent==null&&(!rightsKnown||!priced))body.Children.Add(actions);
        foreach(var row in items){
            if(row.service!=selected)continue;
            var item=row;
            var line=new StackPanel{Margin=new Thickness(0,12,0,6)};
            var itemTitle=EnterpriseLabel("",SectionSize,true);
            var reference=EnterpriseLabel("");
            bool available=item.state=="available"&&item.remaining>0&& !String.IsNullOrWhiteSpace(item.reference);
            var entryPage=new StackPanel{Visibility=Visibility.Collapsed};
            Button materialStart=null;
            Action showEntry=()=>enterService(entryPage);
            bool currentGeo=selected=="geo"&&item.state=="active"&&item.expires.HasValue&&!String.IsNullOrWhiteSpace(item.reference);
            if(owned!=null&&(available||currentGeo)){
                if(item.service=="copyright"||item.service=="trademark"){
                    line.Height=0;line.ClipToBounds=true;line.IsHitTestVisible=false;line.Margin=new Thickness(0);
                }else line.Visibility=Visibility.Collapsed;
                var flowTitle=EnterpriseLabel("",PageSize,true);flowTitle.Margin=new Thickness(0,0,0,4);
                labels.Add(()=>flowTitle.Text=serviceCaption()+(enterpriseLanguageIndex==0?"业务流程":""));
                entryPage.Children.Add(flowTitle);
                var intro=EnterpriseLabel("");
                intro.Margin=new Thickness(0,12,0,16);
                intro.Foreground=Ink("#18324F");
                labels.Add(()=>intro.Text=enterpriseLanguageIndex!=0?serviceCaption()+(currentGeo?" "+EnterpriseGeoTerm(item):""):
                    selected=="patent"?"点击填写专利申请名称。":
                    selected=="copyright"?"点击继续填写软著申请资料。":
                    selected=="trademark"?"点击继续填写商标申请资料。":
#if UNIFIED
                    "按当前企业品牌授权进入现有 GEO 优化业务。"+EnterpriseGeoTerm(item).Replace("有效期　","有效期为 ")+"。");
#else
                    "GEO 优化工作区尚未连接。"+EnterpriseGeoTerm(item).Replace("有效期　","有效期为 ")+"。");
#endif
                if(currentGeo){
                    entryPage.Children.Add(intro);
                }else{
                    var launch=Btn("",()=>{
                        entryPage.Visibility=Visibility.Collapsed;
                        enterService(line);
                        if(materialStart!=null)materialStart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    });
                    launch.Content=intro;launch.Padding=new Thickness(0);launch.Margin=new Thickness(0);
                    launch.Background=Brushes.Transparent;launch.BorderThickness=new Thickness(0);
                    intro.Foreground=Ink("#18324F");launch.ToolTip=serviceCaption();
                    labels.Add(()=>System.Windows.Automation.AutomationProperties.SetName(launch,serviceCaption()));
                    entryPage.Children.Add(launch);
                }
                var leave=CommandButton("",()=>EnterpriseServices(selected));
                labels.Add(()=>leave.Content=CashierText("返回服务"));
                leave.BorderBrush=Ink("#B9CCE3");leave.Foreground=Ink("#18324F");
                leave.Template=EnterpriseButtonFace;leave.Margin=new Thickness(0);entryPage.Children.Add(leave);
                body.Children.Add(entryPage);
                if(currentGeo){
#if UNIFIED
                    var geoOpen=EnterprisePrimary("",()=>OpenUnifiedGeo(entryPage,item,items,revision,showEntry));
                    bool manyBrands=items.Count(x=>x.service=="geo"&&x.state=="active")>1;
                    labels.Add(()=>geoOpen.Content=(enterpriseLanguageIndex==0?"进入GEO 优化":serviceCaption())+
                        (manyBrands?" · "+item.subject:""));
#else
                    var geoOpen=EnterprisePrimary("",showEntry);
                    labels.Add(()=>geoOpen.Content=enterpriseLanguageIndex==0?"进入GEO 优化":serviceCaption());
#endif
                    owned.Children.Add(geoOpen);
                }
            }
            line.Children.Add(itemTitle);
            line.Children.Add(reference);
            labels.Add(()=>{
                var key=BusinessName(item.service);
                string orderCaption=String.IsNullOrWhiteSpace(item.title)?item.subject:item.title;
                itemTitle.Text=(EnterpriseNavigationText(key)??key)+
                    (String.IsNullOrWhiteSpace(orderCaption)?"":" · "+orderCaption);
                reference.Text=String.Format(CashierText("订单 {0}"),WalletDisplayNumber(item));
            });
            Action<Func<string>> detail=translate=>{
                var label=EnterpriseLabel("",BodySize);
                line.Children.Add(label);
                labels.Add(()=>label.Text=translate());
            };
            bool perCase=(data.ipCasesAvailable||Object.Equals(data.ipCaseListAvailable,true)) && (item.service=="copyright"||item.service=="trademark") &&
                item.submitted>0 && (item.state=="submitted"||item.state=="available");
            if(perCase){
                var casesButton=CommandButton("",()=>ShowMaterialCases(data,item,line));
                labels.Add(()=>casesButton.Content=CashierText("查询办理进度"));
                line.Children.Add(casesButton);
            }
            if(item.state=="refunded")detail(()=>CashierText("已退款，使用权限已收回。"));
            else if(item.submitted.HasValue && item.state!="available"){
                detail(()=>String.Format(CashierText("平台已收件 · {0}（北京时间） · 办理方回执待核"),
                    ServiceDate(item.submitted.Value)));
                if(!perCase&&data.caseStatusAvailable){
                    var progress=CommandButton("",async()=>{
                        var requestOwner=account;
                        int requestRevision=enterprise.SessionRevision;
                        var receipt=await enterprise.Send(new{action="case_status",reference=item.reference});
                        if(account!=requestOwner||requestRevision!=enterprise.SessionRevision)return;
                        if(receipt==null||receipt.reference!=item.reference||
                           ((item.service=="copyright"||item.service=="trademark")&&!MatchesBusinessReceipt(item,receipt)))
                            throw new InvalidDataException();
                        string receiptNumber=String.Format(CashierText("回执 {0}"),receipt.receipt);
                        string updated=String.Format(CashierText("{0}（北京时间）"),ServiceDate(receipt.updated));
                        ConfirmEnterpriseAction(CashierText("办理进度"),
                            String.Join("\n",CashierText(CaseStatus(receipt.state)),receiptNumber,updated),null);
                    });
                    labels.Add(()=>progress.Content=CashierText("查询办理进度"));
                    line.Children.Add(progress);
                }
            }
            else if(item.expires.HasValue)
                detail(()=>(item.state=="active"?EnterpriseAccountText("服务中"):CashierText("已到期"))+
                    " · "+String.Format(CashierText("到期时间 · {0}（北京时间）"),ServiceDate(item.expires.Value)));
            else if(item.state=="available"&&item.remaining>0&&!String.IsNullOrWhiteSpace(item.reference)){
                detail(()=>String.Format(CashierText("剩余 {0} 次 · 本次提交使用 1 次"),item.remaining));
                var title=new TextBox{MaxLength=160,HorizontalAlignment=HorizontalAlignment.Left,Width=300,Padding=new Thickness(8),Margin=new Thickness(4,0,4,8)};
                var nameLabel=EnterpriseLabel("",BodySize);
                line.Children.Add(nameLabel);
                line.Children.Add(title);
                bool hasMaterials=item.service=="copyright"||item.service=="trademark";
                if(item.service=="patent"&&owned!=null){
                    var open=EnterprisePrimary("",showEntry);
                    labels.Add(()=>open.Content=(enterpriseLanguageIndex==0?"进入专利申请系统":EnterpriseNavigationText("专利申请"))+
                        (items.Count(x=>x.service==selected&&x.state=="available"&&x.remaining>0)>1?" · "+WalletDisplayNumber(item):""));
                    owned.Children.Add(open);
                }
                if(hasMaterials&&owned!=null&&items.Count(x=>x.service==selected&&x.state=="available"&&x.remaining>0)>1)
                    owned.Children.Add(EnterpriseLabel(WalletDisplayNumber(item),BodySize));
                AttachEnterpriseBusinessFlow(line,item,title,owned,
                    resolveSearch:trademarkTextSnapshot,
                    resolveImageSearch:trademarkImageSnapshot,
                    localListAvailable:catalog=>Object.Equals(catalog.ipCaseListAvailable,true));
                bool orderInvalidated=false;
                Func<EnterpriseClient.Item,bool> verifyOrder=latest=>{
                    if(revision!=enterprise.SessionRevision||!line.IsLoaded)return false;
                    if(!HasServiceRightsSnapshot(latest))return false;
                    var found=SingleMaterialOrder(latest,item.reference);
                    if(found!=null&&found.service==item.service&&new MaterialDraft(item).Matches(found))return true;
                    ForgetMaterialDraft(Tuple.Create(item.service,item.reference));
                    orderInvalidated=true;
                    title.Clear();
                    line.IsEnabled=false;
                    return false;
                };
                bool submitting=false;
                bool awaitingReceipt=false,platformReceived=false;
                string fieldPreparation=null,fieldDigest=null;
                if(hasMaterials&&owned!=null&&owned.Children.Count>0){
                    var openMaterials=owned.Children[owned.Children.Count-1] as Button;
                    if(openMaterials!=null){
                        materialStart=openMaterials;
                        owned.Children.Remove(openMaterials);
                        line.Children.Insert(0,openMaterials);
                        var showButton=EnterprisePrimary("",showEntry);
                        showButton.Template=EnterpriseButtonFace;
                        labels.Add(()=>showButton.Content=enterpriseLanguageIndex==0?
                            (item.service=="trademark"?"进入商标申请":"进入软著申请"):serviceCaption());
                        owned.Children.Add(showButton);
                        var visibility=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(VisibilityProperty,typeof(Button));
                        var watch=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
                        watch.Tick+=async(sender,args)=>{
                            watch.Stop();
                            if(!line.IsLoaded||revision!=enterprise.SessionRevision)return;
                            try{
                                if(!submitting&&IsActive&&line.IsVisible&&openMaterials.Visibility==Visibility.Collapsed){
                                    var latest=await enterprise.Send(new{action="services"});
                                    if(!submitting&&HasServiceRightsSnapshot(latest)&&line.IsLoaded&&
                                       revision==enterprise.SessionRevision&&
                                       !(awaitingReceipt&&fieldPreparation!=null&&IsRegistrationTransition(item,latest))&&
                                       !verifyOrder(latest))
                                        await EnterpriseServices(selected);
                                }
                            }catch(Exception){/* A failed read cannot establish revocation. Submission rechecks the order. */}
                            finally{
                                if(line.IsLoaded&&!orderInvalidated&&revision==enterprise.SessionRevision&&
                                   openMaterials.Visibility==Visibility.Collapsed)watch.Start();
                            }
                        };
                        EventHandler onMounted=(sender,args)=>{
                            if(openMaterials.Visibility==Visibility.Collapsed&&line.IsLoaded){enterService(line);watch.Start();}
                            else watch.Stop();
                        };
                        visibility.AddValueChanged(openMaterials,onMounted);
                        line.Unloaded+=(sender,args)=>{watch.Stop();visibility.RemoveValueChanged(openMaterials,onMounted);};
                    }
                }
                labels.Add(()=>{
                    nameLabel.Text=CashierText("申请名称");
                    System.Windows.Automation.AutomationProperties.SetName(title,nameLabel.Text);
                });
                string request=hasMaterials?BusinessCaseRequestId(item.service,item.reference,item.remaining):Guid.NewGuid().ToString("N");
                string submittedTitle=null;
                bool offerFields=hasMaterials&&data.ipFieldsAvailable&&data.ipCasesAvailable;
                Button submit=null;
                Func<Task> readOriginal=async()=>{
                    awaitingReceipt=true;
                    submit.Content=CashierText("核对原单");
                    ShowLocalizedNotice(()=>CashierText("提交结果待核实，请勿重复提交。"));
                    EnterpriseClient.Item latest;
                    try{latest=await enterprise.Send(new{action="services"});}
                    catch(UnauthorizedAccessException){throw;}
                    catch(OperationCanceledException){throw;}
                    catch(Exception){return;}
                    if(revision!=enterprise.SessionRevision||!line.IsLoaded||!HasServiceRightsSnapshot(latest))return;
                    var found=SingleMaterialOrder(latest,item.reference);
                    if(found==null||found.service!=item.service||found.paid_at!=item.paid_at||
                       found.projectId!=item.projectId||found.grantRevision!=item.grantRevision||
                       found.units!=item.units){
                        verifyOrder(latest);
                        RenderEnterpriseServices(selected,latest,revision);
                        ShowLocalizedNotice(()=>CashierText("原单授权已变化，请核对最新服务记录。"));
                        return;
                    }
                    if(new MaterialDraft(item).Matches(found)){
                        if(platformReceived){
                            ShowLocalizedNotice(()=>CashierText("平台已登记，原单更新中，请稍后核对原单。"));
                            return;
                        }
                        awaitingReceipt=false;
                        submit.Content=CashierText("提交这一件申请");
                        ShowLocalizedNotice(()=>CashierText("原单暂未显示新增收件，申请材料已保留。"));
                        return;
                    }
                    string fieldReceipt=null;
                    EnterpriseClient.Item matchedCases=null;
                    bool matched=false;
                    if(found.state!="refunded"&&found.submitted>0&&found.remaining==item.remaining-1){
                        try{
                            var proof=await enterprise.Send(new{action="ip_cases",service=item.service,reference=item.reference});
                            matched=HasSubmittedCase(proof,item.service,item.reference,request,submittedTitle);
                            if(matched)matchedCases=proof;
                        }catch(UnauthorizedAccessException){throw;}
                        catch(OperationCanceledException){throw;}
                        catch(Exception){matched=false;}
                        if(revision!=enterprise.SessionRevision||!line.IsLoaded)return;
                    }
                    if(matched&&fieldPreparation!=null&&IsRegistrationTransition(item,latest)&&
                       latest.ipFieldsAvailable&&latest.ipCasesAvailable&&
                       HasSubmittedCase(matchedCases,item.service,item.reference,request,submittedTitle,r=>Object.Equals(r.fieldBound,true))&&
                       (found.state=="available"||found.state=="submitted")){
                        Func<bool> stillAuthorized=()=>line.IsLoaded&&revision==enterprise.SessionRevision&&
                            account!=null&&account.role=="admin"&&!orderInvalidated;
                        try{
                            fieldReceipt=await SendConfirmedFields(title,fieldPreparation,item.service,item.reference,
                                request,submittedTitle,matchedCases,true,stillAuthorized,fieldBody=>{
                                    if(String.IsNullOrEmpty(fieldDigest)||!Object.Equals(fieldBody["sha256"],fieldDigest))
                                        throw new System.IO.InvalidDataException("CASE_FIELDS_CONFLICT");
                                    return enterprise.SendMaterial(fieldBody);
                                });
                        }catch(UnauthorizedAccessException){throw;}
                        catch(System.Net.WebException failure){
                            if(stillAuthorized()&&failure.Response==null&&
                               (failure.Status==System.Net.WebExceptionStatus.Timeout||
                                failure.Status==System.Net.WebExceptionStatus.ConnectionClosed||
                                failure.Status==System.Net.WebExceptionStatus.ReceiveFailure||
                                failure.Status==System.Net.WebExceptionStatus.SendFailure)){
                                platformReceived=true;
                                ShowLocalizedNotice(()=>"平台已登记，资料传输中断。请留在本页点“核对原单”续办。");
                                return;
                            }
                            fieldReceipt=null;
                        }
                        catch(Exception){fieldReceipt=null;}
                        if(!stillAuthorized())return;
                    }
                    verifyOrder(latest);
                    RenderEnterpriseServices(selected,latest,revision);
                    if(matched&&fieldPreparation!=null){
                        ShowLocalizedNotice(()=>fieldReceipt==null?
                            "平台已登记，申请资料签收待核实。请查看原案记录，勿重复提交。":
                            "平台已登记，申请资料已签收。材料回执 "+fieldReceipt+"。办理进度请查看原案。");
                        return;
                    }
                    ShowLocalizedNotice(()=>CashierText(found.state=="refunded"?"已退款，使用权限已收回。":
                        matched?"原单已收件，剩余次数已更新。":
                        "原单状态已变化，请核对最新服务记录。"));
                };
                submit=CommandButton("",async()=>{
                    if(submitting||revision!=enterprise.SessionRevision||!line.IsLoaded||orderInvalidated)return;
                    submitting=true;
                    try{
                    if(awaitingReceipt){await readOriginal();return;}
                    if(hasMaterials&&!offerFields){
                        ShowLocalizedNotice(()=>"资料接收服务暂不可用，请刷新后重试。");return;
                    }
                    string name=title.Text.Trim();
                    if(name.Length==0){ShowLocalizedNotice(()=>CashierText("请填写申请名称。"));return;}
                    fieldPreparation=null;
                    fieldDigest=null;
                    var check=hasMaterials?CaptureMaterialCheck(title):null;
                    if(!ConfirmEnterpriseAction(CashierText("确认提交"),
                        String.Format(CashierText("确认向平台提交「{0}」？本次扣除 1 次申请额度。"),name)+
                            (hasMaterials?String.Format("\n本单剩余 {0} 次，登记成功后剩余 {1} 次。平台登记不代表官方受理。",item.remaining,item.remaining-1):"")+
                            (offerFields?(item.service=="copyright"?
                                "\n登记后将向本企业办理方发送申请人、企业代码（如适用）、软件信息、权属和功能说明。":
                                "\nAI 辅助申请人办理。请本人核对并向官方提交。\n平台登记后将向本企业配置的资料接收服务发送申请人、联系方式、地址、商标名称、类别和商品项目。"):""),
                        CashierText("提交这一件申请")))return;
                    if(revision!=enterprise.SessionRevision||!line.IsLoaded)return;
                    if(hasMaterials){
                        var latest=await enterprise.Send(new{action="services"});
                        if(revision!=enterprise.SessionRevision||!line.IsLoaded)return;
                        if(!verifyOrder(latest)){
                            if(orderInvalidated)await EnterpriseServices(selected);
                            else ShowLocalizedNotice(()=>CashierText("暂未取得服务清单，请稍后重试。"));
                            return;
                        }
                        if(offerFields){
                            if(!latest.ipFieldsAvailable||!latest.ipCasesAvailable){
                                ShowLocalizedNotice(()=>"资料接收服务暂不可用，请刷新后重试。");return;
                            }
                            fieldPreparation=ConfirmedPreparation(title,check,latest);
                            if(fieldPreparation!=null)fieldDigest=RegistrationDigest(title,fieldPreparation,item.service,item.reference,request,name);
                            if(fieldDigest==null){ShowLocalizedNotice(()=>"请重新核对申请材料。");return;}
                        }else if(check==null||!check(latest))return;
                    }
                    submittedTitle=name;
                    EnterpriseClient.Item submitted=null;
                    UnauthorizedAccessException denied=null;
                    try{
                        if(hasMaterials&&String.IsNullOrEmpty(fieldDigest)){
                            ShowLocalizedNotice(()=>"请重新核对申请材料。");return;
                        }
                        object submission=fieldDigest!=null
                            ? (object)new{action="submit_case",reference=item.reference,request_id=request,title=name,expectedRemaining=item.remaining,fieldDigest}
                            : hasMaterials
                            ? (object)new{action="submit_case",reference=item.reference,request_id=request,title=name,expectedRemaining=item.remaining}
                            : new{action="submit_case",reference=item.reference,request_id=request,title=name};
                        submitted=await enterprise.Send(submission);
                        if(hasMaterials)platformReceived=PlatformAcknowledged(item,submitted);
                    }
                    catch(UnauthorizedAccessException error){
                        if(!hasMaterials||revision!=enterprise.SessionRevision)throw;
                        denied=error;
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception){
                        if(!hasMaterials||revision!=enterprise.SessionRevision||!line.IsLoaded)throw;
                        // The write may have committed. Reconcile below without replaying it.
                    }
                    if(denied!=null){
                        var latest=await enterprise.Send(new{action="services"});
                        if(revision!=enterprise.SessionRevision||!line.IsLoaded)return;
                        if(verifyOrder(latest)||!orderInvalidated)throw denied;
                        await EnterpriseServices(selected);return;
                    }
                    if(revision!=enterprise.SessionRevision||!line.IsLoaded)return;
                    if(hasMaterials){
                        await readOriginal();return;
                    }
                    if(submitted==null||submitted.reference!=item.reference||!(submitted.submitted>0))
                        throw new InvalidDataException("CASE_RECEIPT_MISMATCH");
                    await Conversations(activeChat);
                    }finally{submitting=false;}
                },true);
                labels.Add(()=>submit.Content=CashierText(awaitingReceipt?"核对原单":"提交这一件申请"));
                line.Children.Add(submit);
                if(hasMaterials){
                    title.IsReadOnly=true;
                    nameLabel.Visibility=title.Visibility=submit.Visibility=Visibility.Collapsed;
                    title.TextChanged+=(sender,args)=>{
                        nameLabel.Visibility=title.Visibility=submit.Visibility=
                            String.IsNullOrWhiteSpace(title.Text)?Visibility.Collapsed:Visibility.Visible;
                    };
                }
            }
            if(owned!=null&&(available||currentGeo)){
                var back=CommandButton("",()=>EnterpriseServices(selected));
                labels.Add(()=>back.Content=CashierText("返回服务"));
                line.Children.Add(back);
            }
            body.Children.Add(line);
        }
        LocalizeAccountPage(body,labels,serviceCaption);
    }
    void OfficialLookup(Panel page,List<Action> labels,string name,string agency,string url){
        var row=new StackPanel();
        var open=CommandButton("",()=>{
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});
            return Task.FromResult(0);
        });
        open.ToolTip=url;
        open.VerticalAlignment=VerticalAlignment.Center;
        open.BorderThickness=new Thickness(0);open.Background=Brushes.Transparent;open.Padding=new Thickness(0);
        var info=new StackPanel();
        var title=EnterpriseLabel("",SectionSize,true);title.Margin=new Thickness(4,6,4,2);info.Children.Add(title);
        var organization=EnterpriseLabel("",BodySize);organization.Margin=new Thickness(4,10,4,2);
        organization.Foreground=Ink("#18324F");info.Children.Add(organization);
        labels.Add(()=>{
            title.Text=enterpriseLanguageIndex==0?name.Replace("查询",""):SettingText(name);
            organization.Text=SettingText(agency);
            open.Content=enterpriseLanguageIndex==0?"打开官方查询":SettingText("前往官网 ↗");
            System.Windows.Automation.AutomationProperties.SetName(open,
                open.Content+" · "+title.Text+" · "+organization.Text);
        });
        row.Children.Add(info);
        row.Children.Add(open);
        page.Children.Add(new Border{Child=row,Margin=new Thickness(6),Padding=new Thickness(12,10,12,4),MinHeight=112,
            Background=Ink("#F8FBFF"),BorderThickness=new Thickness(1),BorderBrush=Ink("#DBE6F3"),CornerRadius=new CornerRadius(10)});
    }
    static string CaseStatus(string state){
        switch(state){
            case "received":return "办理方已收件";
            case "accepted":return "已受理";
            case "processing":return "办理中";
            case "needs_material":return "需补充材料";
            case "completed":return "办理完成";
            case "rejected":return "未通过";
            default:return "状态待核";
        }
    }
    void LocalizeAccountPage(StackPanel body, List<Action> labels, Func<string> title){
        var header=(DockPanel)body.Children[0];
        var back=(Button)header.Children[0];
        var caption=(TextBlock)header.Children[1];
        enterprisePageLocaleRefresh=()=>{
            back.Content=WalletText("返回聊天");
            caption.Text=title();
            foreach(var refresh in labels)refresh();
        };
        enterprisePageLocaleRefresh();
    }
    async Task EnterpriseMyApplications(){
        var routeCurrent=BeginEnterpriseNavigation();
        var data=await enterprise.Send(new{action="my_applications"});
        if(!routeCurrent())return;
        var body=AccountPage("我的应用");
        var labels=new List<Action>();
        var applications=data.applications??new EnterpriseClient.Item[0];
        foreach(var app in applications){
            var row=new DockPanel{Margin=new Thickness(0,6,0,6)};
            if(account.role=="admin"&&!String.IsNullOrWhiteSpace(app.subject)){
                var access=CommandButton("",()=>EnterpriseApplicationAccess(app));
                Add(row,access,Dock.Right);
                labels.Add(()=>access.Content=EnterpriseAccountText("应用成员权限"));
            }
#if UNIFIED
            if(app.active&&!String.IsNullOrWhiteSpace(app.subject)){
                var launch=CommandButton("进入系统",()=>OpenUnifiedApplication(app),true);
                Add(row,launch,Dock.Right);
            }else if(account.role=="admin"&&app.mode=="maintenance"){
                var renew=CommandButton("查看维护报价",()=>OpenUnifiedBusiness(BusinessName("maintenance"),()=>EnterpriseServices("maintenance")));
                Add(row,renew,Dock.Right);
            }
#endif
            var title=EnterpriseLabel("",SectionSize,true);
#if UNIFIED
            title.TextWrapping=TextWrapping.Wrap;
#endif
            row.Children.Add(title);
            string state=app.mode=="buyout"?"已买断":app.active?"服务中":"待开通或续费";
            labels.Add(()=>title.Text=(app.name??app.subject)+" · "+EnterpriseAccountText(state));
            body.Children.Add(row);
        }
        if(applications.Length==0){
            var empty=EnterpriseLabel("",BodySize);
            body.Children.Add(empty);
            labels.Add(()=>empty.Text=EnterpriseAccountText("暂无已授权应用。"));
        }
        var reload=CommandButton("",EnterpriseMyApplications);
        body.Children.Add(reload);
        labels.Add(()=>reload.Content=EnterpriseAccountText("刷新"));
        LocalizeAccountPage(body,labels,()=>EnterpriseNavigationText("我的应用"));
    }
    async Task EnterpriseApplicationAccess(EnterpriseClient.Item application){
        var routeCurrent=BeginEnterpriseNavigation();
        var data=await enterprise.Send(new{action="application_staff",subject=application.subject});
        if(!routeCurrent())return;
        var body=AccountPage("应用成员权限");
#if UNIFIED
        HighlightNavigation("我的应用");
#endif
        var labels=new List<Action>();
        body.Children.Add(EnterpriseLabel(application.name??application.subject,SectionSize,true));
        var back=CommandButton("",EnterpriseMyApplications);
        body.Children.Add(back);
        labels.Add(()=>back.Content=EnterpriseAccountText("返回我的应用"));
        foreach(var member in data.members){
            var row=new DockPanel{Margin=new Thickness(0,6,0,6)};
            var access=CommandButton("",async()=>{
                await enterprise.Send(new{action="application_access",subject=application.subject,
                    member=member.id,allowed=!member.allowed});
                await EnterpriseApplicationAccess(application);
            });
            Add(row,access,Dock.Right);
            var title=EnterpriseLabel("");
            row.Children.Add(title);
            labels.Add(()=>{
                access.Content=EnterpriseAccountText(member.allowed?"收回权限":"授权");
                title.Text=member.name+" · "+EnterpriseAccountText(member.allowed?"已授权":"未授权");
            });
            body.Children.Add(row);
        }
        if(data.members.Length==0){
            var empty=EnterpriseLabel("",BodySize);
            body.Children.Add(empty);
            labels.Add(()=>empty.Text=EnterpriseAccountText("暂无已启用员工。"));
        }
        LocalizeAccountPage(body,labels,()=>EnterpriseAccountText("应用成员权限"));
    }
    Action refreshEnterpriseServiceDialog;
    static string SingleGeoRenewalBrand(EnterpriseClient.Item[] rights){
        if(rights==null||rights.Length==0)return null;
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string subject=null;
        foreach(var item in rights){
            if(item==null||item.service!="geo"||item.state!="active"||
               String.IsNullOrWhiteSpace(item.reference)||!item.expires.HasValue||item.expires.Value<=now||
               item.starts>now||String.IsNullOrWhiteSpace(item.subject)||item.subject.Length>160||
               item.subject.Trim()!=item.subject||item.subject.Any(Char.IsControl)||
               (subject!=null&&subject!=item.subject))return null;
            subject=item.subject;
        }
        return subject;
    }
    void ServiceDialog(string service,long price,string application=null){
        ServiceDialogWithEstimate(service,price,application,"");
    }
    void ServiceDialogWithEstimate(string service,long price,string application,string estimate){
        if(price>0)PresentServiceWallet(WalletEntry.Purchase,service,price,application,estimate);
    }
    static bool SelectedServiceQuoteMatches(EnterpriseClient.Item quote,string service,string subject,
                                            int units,long price,string benefit){
        return quote!=null&&quote.service==service&&quote.subject==subject&&quote.units==units&&
               quote.currency=="CNY"&&quote.price==price&&SelectedBenefitAmountsMatch(quote,price,benefit);
    }
    static bool ServiceCheckoutAvailable(EnterpriseClient.Item quote){
        return quote!=null&&quote.checkoutAvailable&&quote.readOnly!=true&&quote.canPurchase!=false;
    }
    static bool SelectedBenefitAmountsMatch(EnterpriseClient.Item quote,long price,string benefit){
        return quote!=null&&price>0&&quote.benefit==benefit&&
               (quote.availableBenefits??new string[0]).Contains(benefit)&&
               quote.netFee>0&&quote.netFee<=price&&quote.couponDeduction==price-quote.netFee&&
               (benefit=="coupon"?quote.couponDeduction>0:benefit=="none"&&quote.couponDeduction==0);
    }
    static bool SelectedSeatQuoteMatches(EnterpriseClient.Item quote,int seats,string benefit){
        if(quote==null||quote.currency!="CNY"||quote.seats!=seats||quote.remainingDays<1||
           quote.remainingDays>30||quote.periodEnd<=0||quote.periodEnd>253402271999||
           !SelectedBenefitAmountsMatch(quote,quote.amount,benefit))return false;
        return quote.due==quote.netFee&&quote.deduction==quote.couponDeduction;
    }
    static bool PlanEstimateMatches(EnterpriseClient.Item q,int count,string benefit,EnterpriseClient.PlanSnapshot plan){
        if(q==null||q.service!="enterprise_plan"||q.currency!="CNY"||q.unit!="period"||
           q.periodDays!=30||q.units!=count||count<1||
           (q.checkoutAvailable?(count!=1||q.state!="quoted"||!String.IsNullOrEmpty(q.periodState)||
            !System.Text.RegularExpressions.Regex.IsMatch(q.quoteVersion??"",@"\A[a-f0-9]{64}\z")):q.state!="estimated")||
           q.seats<0||q.seatUnitFee<=0||q.periodStart<=0||q.periodEnd>253402300799L||
           (plan!=null&&plan.seats!=q.seats)||q.periodSpans==null||q.periodSpans.Length<1||
           q.periodSpans.Length>3||!SelectedBenefitAmountsMatch(q,q.price,benefit))return false;
        try{checked{
            long cursor=q.periodStart,bases=0,fees=0,periods=0;
            foreach(var span in q.periodSpans){
                if(span==null||span.units<1||span.periodStart!=cursor||span.baseFee<0||
                   span.billableSeats<0||span.proratedPaidSeats<0||
                   span.billableSeats+span.proratedPaidSeats!=q.seats||
                   span.seatFee!=q.seatUnitFee*span.billableSeats||
                   span.unitPrice!=span.baseFee+span.seatFee||span.price!=span.units*span.unitPrice)return false;
                cursor+=2592000L*span.units;
                if(span.periodEnd!=cursor)return false;
                periods+=span.units;bases+=span.units*span.baseFee;fees+=span.units*span.seatFee;
            }
            return periods==count&&cursor==q.periodEnd&&bases==q.baseFee&&fees==q.seatFee&&bases+fees==q.price;
        }}catch(OverflowException){return false;}
    }
    string WalletBenefitName(string benefit){
        return CashierText(benefit=="coupon"?"企业抵扣券":benefit=="service_pack"?"服务包":"不使用优惠");
    }
    static bool StyleQuoteMatches(EnterpriseClient.Item read,string service,Dictionary<string,string> styles,string benefit){
        return read!=null&&read.service==service&&read.currency=="CNY"&&read.price==990*styles.Count&&
            SelectedBenefitAmountsMatch(read,read.price,benefit)&&(styles.Count==1||benefit=="none")&&
            read.items!=null&&read.items.Length==styles.Count&&styles.Keys.All(k=>read.items.Count(x=>x!=null&&x.kind==k&&x.price==990)==1);
    }
    async Task<EnterpriseClient.Item> LockStyleOrder(EnterpriseClient.Item quote,string kind,
        Dictionary<string,string> styles,Dictionary<string,string> requests){
        string key=kind+":"+quote.benefit+":"+quote.netFee+":"+String.Join(":",styles.OrderBy(x=>x.Key).Select(x=>x.Value)),request;
        if(!requests.TryGetValue(key,out request))requests[key]=request=Guid.NewGuid().ToString("N");
        var payload=new Dictionary<string,object>{{"action","brand_order"},{"kind",kind},{"request_id",request},
            {"benefit",quote.benefit},{"expectedAmount",quote.netFee}};
        if(kind=="bundle")payload["items"]=styles.Select(x=>new{kind=x.Key,value=x.Value}).ToArray();
        else payload["value"]=styles[kind];
        var order=await enterprise.Send(payload);
        if(order==null||String.IsNullOrWhiteSpace(order.reference)||String.IsNullOrWhiteSpace(order.subject)||
           order.service!=quote.service||order.price!=quote.price||order.netFee!=quote.netFee||
           !SelectedBenefitAmountsMatch(order,quote.price,quote.benefit))
            throw new InvalidDataException("WALLET_BRAND_ORDER_MISMATCH");
        return order;
    }
    // The workspace uses the same button face and type scale as the service page.
    // The detached dialog and the personalization flow retain their own layout.
    static void StyleInlineServiceActions(WrapPanel row,Button cancel,Button retry,Button confirm,
                                          TextBlock legend,TextBlock note,params RadioButton[] options){
        row.Margin=new Thickness(0,12,0,4);
        foreach(var button in new[]{cancel,retry,confirm}){
            bool primary=button==confirm;
            button.Template=EnterpriseButtonFace;
            button.FontSize=BodySize;
            button.FontWeight=FontWeights.Normal;
            button.MinHeight=button.Height=32;
            button.Margin=new Thickness(0,0,primary?0:8,8);
            button.Padding=new Thickness(primary?13:12,4,primary?13:12,4);
            button.BorderThickness=new Thickness(primary?0:1);
            button.BorderBrush=Ink(primary?"#125BC5":"#B9CCE3");
            button.Foreground=primary?Brushes.White:Ink("#18324F");
            button.HorizontalContentAlignment=HorizontalAlignment.Center;
        }
        legend.FontSize=note.FontSize=BodySize;
        legend.Foreground=Ink("#18324F");
        note.Foreground=Ink("#526B85");
        note.Margin=new Thickness(0,12,0,0);
        foreach(var option in options){
            option.FontSize=BodySize;
            option.Foreground=Ink("#18324F");
        }
    }

    static string MatchingCycleDisplay(long unit,long catalogUnit,string equivalent){
        return unit>0&&unit==catalogUnit?equivalent??"":"";
    }
    // A purchase opens the owner's dialog over the current service. Only a
    // directly addressed checkout may replace the workspace content.
    enum WalletEntry { Purchase, DirectPage }
    static bool UseCheckoutPage(WalletEntry entry,bool brand,bool ownsPage,string service,bool planPurchase){
        return entry==WalletEntry.DirectPage&&!brand&&ownsPage&&
            (service=="patent"||service=="copyright"||service=="trademark"||service=="geo"||planPurchase||service=="seat_add");
    }
    Window CreateWalletWindow(Panel ownerPanel,StackPanel sheet,string title){
        return new Window{Owner=this,FontFamily=NativeTypeface,FontSize=BodySize,Language=Language,
            FlowDirection=Language.IetfLanguageTag=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=500,
            MaxHeight=Math.Min(640,Math.Min(SystemParameters.WorkArea.Height,ownerPanel.ActualHeight*.88)),SizeToContent=SizeToContent.Height,
            AllowsTransparency=true,Background=Brushes.Transparent,Title=title,
            Content=new Border{BorderBrush=Ink("#CCDBED"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16),
                Background=Brushes.White,Child=new ScrollViewer{Content=sheet,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}};
    }
    static void ShowWalletOverPage(Panel ownerPanel,Window dialog){
        var shade=new Border{Background=Ink("#66162E4E")};
        shade.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=ownerPanel});
        shade.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=ownerPanel});
        var overlay=new Canvas{Height=0,ClipToBounds=false,Children={shade}};
        DockPanel.SetDock(overlay,Dock.Top);
        Panel.SetZIndex(overlay,1000);ownerPanel.Children.Insert(0,overlay);
        try{dialog.ShowDialog();}
        finally{ownerPanel.Children.Remove(overlay);}
    }
    void ShowServiceWallet(string service,long price,string application,string estimate,EnterpriseClient.PlanSnapshot plan=null,bool planPurchase=false,
                           Dictionary<string,string> styles=null,Dictionary<string,string> styleRequests=null){
        PresentServiceWallet(WalletEntry.DirectPage,service,price,application,estimate,plan,planPurchase,styles,styleRequests);
    }
    void PresentServiceWallet(WalletEntry entry,string service,long price,string application,string estimate,EnterpriseClient.PlanSnapshot plan=null,bool planPurchase=false,
                           Dictionary<string,string> styles=null,Dictionary<string,string> styleRequests=null){
        bool brand=styles!=null;
        string styleKind=brand?service.Substring(6):null;
        string styleTitle=brand?SettingText("个性化服务"):null;
        bool seats=service=="seat_add";
        var ownerPanel=(Panel)Content;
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
#if UNIFIED
        var payer=EnterpriseLabel("付款企业 · "+UnifiedOwner(account.org),BodySize);
        payer.VerticalAlignment=VerticalAlignment.Center;payer.TextWrapping=TextWrapping.Wrap;
        payer.MaxWidth=220;Add(header,payer,Dock.Right);
#endif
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
            value.TextWrapping=TextWrapping.Wrap;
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
        Func<long,string,string> displayPrice=(fen,supplied)=>facePrice(fen)+EnterprisePriceReference(fen,supplied);
        TextBlock ownedSeats=null,daysLeft=null,endsOn=null;
        TextBlock ownedLabel=null,daysLabel=null,endsLabel=null;
        if(inlineCheckout&&seats){
            ownedSeats=summaryRow("已购席位",false);ownedLabel=priceCaption;
            daysLeft=summaryRow("剩余天数",false);daysLabel=priceCaption;
            endsOn=summaryRow("新增席位统一到期日",false);endsLabel=priceCaption;
        }
        Func<string> displayUnit=()=>{
            if(brand)return displayPrice(price*styles.Count,null);
            if(planPurchase)return "—";
            var priced=displayPrice(price,estimate);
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
        var units=new TextBox{Width=90,Text="1",Height=33,VerticalContentAlignment=VerticalAlignment.Center,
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
        net.TextWrapping=TextWrapping.Wrap;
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
        int revision=enterprise.SessionRevision,version=0;
        bool active=true;
        EnterpriseClient.Item quote=null;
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
        Func<bool> current=()=>active&&revision==enterprise.SessionRevision;
        // A locale change reuses the accepted quote and never requests another one.
        // Only retain period metadata for presentation. A new quantity always invalidates the payable quote.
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
                unitPrice.Text=displayPrice(read.baseFee,null);
                planSeats.Text=displayPrice(read.seatFee,null);
                return;
            }
            var perPeriod=zh?" / 期":" · "+CashierText("每期");
            if(zh&&span.baseFee>0){
                productName.Text+="基础费 · 付费周期";
                priceCaption.Text=CashierText("单价");
            }
            // Each unit only uses its own matching catalog display. Rounded unit
            // equivalents cannot be multiplied to derive an order or seat subtotal.
            unitPrice.Text=displayPrice(span.baseFee,MatchingCycleDisplay(span.baseFee,price,estimate))+perPeriod;
            planSeatsLabel.Text+=zh?"（"+span.billableSeats+" 席，老板不计）":" · "+span.billableSeats;
            long standardSeatRate=0;
            if(read.standardCycleRates!=null)read.standardCycleRates.TryGetValue("seat_add",out standardSeatRate);
            planSeats.Text=displayPrice(read.seatUnitFee,MatchingCycleDisplay(read.seatUnitFee,standardSeatRate,DisplayEstimate(read.standardCycleUsdt,"seat_add")))+
                (zh?" / 席":" · "+CashierText("每席"))+perPeriod+
                (zh?"，合计 ":" · ")+displayPrice(span.seatFee,null)+perPeriod;
        };
        Action<EnterpriseClient.Item,int> renderQuote=(read,count)=>{
            if(planSeats!=null)showPlanBreakdown(read);
            else if(planPurchase){
                var prices=read.periodSpans.Select(x=>x.unitPrice).Distinct().ToArray();
                unitPrice.Text=prices.Length==1?displayPrice(prices[0],null)+" · "+CashierText("每期"):CashierText("按期计费");
                period.Text=CashierText("基础费")+" "+displayPrice(read.baseFee,null)+" · "+
                    (seatInfo.Length>0?seatInfo:CashierText("员工席位"))+"　"+displayPrice(read.seatFee,null);
                if(enterpriseLanguageIndex==0&&count==1&&read.seats>0&&read.baseFee>0&&read.periodSpans[0].billableSeats==read.seats){
                    period.Text="含基础费 "+(read.baseFee/100m).ToString("#,0.##",CultureInfo.InvariantCulture)+" 元"+
                        EnterprisePriceReference(read.baseFee)+" 及 "+read.seats+" 个员工席位 "+
                        (read.seatFee/100m).ToString("#,0.##",CultureInfo.InvariantCulture)+" 元"+EnterprisePriceReference(read.seatFee)+"。";
                }
            }
            var quoted=String.IsNullOrWhiteSpace(read.usdtQuote)?null:" ≈ "+read.usdtQuote+" USDT";
            total.Text=displayPrice(seats?read.amount:read.price,read.couponDeduction==0?quoted:null);
            if(count==1&&planPurchase&&!inlineCheckout)unitPrice.Text=total.Text+" · "+CashierText("每期");
            if(subtotal!=null){
                subtotal.Text=total.Text;
                discount.Text=selectedBenefit()=="none"?WalletBenefitName("none"):Yuan(read.couponDeduction)+EnterprisePriceReference(read.couponDeduction);
                total.Text=displayPrice(read.netFee,quoted);
            }
            if(seats){
                lastSeatDays=read.remainingDays;
                lastSeatEnd=read.periodEnd;
                showSeatPeriod();
            }
            if(subtotal!=null||read.couponDeduction==0&&read.netFee==(seats?read.amount:read.price))hideNet();
            else{
                reserveNet=true;
                net.Text=CashierText("待付金额")+"　"+Yuan(read.netFee)+EnterprisePriceReference(read.netFee,quoted);
                net.Visibility=Visibility.Visible;
            }
        };
        Action refresh=async()=>{
            int stamp=++version,count=readCount();
            quote=null;confirm.IsEnabled=false;retry.Visibility=Visibility.Collapsed;
            total.Text=count>0&&!seats&&!maintenance?displayPrice(checked(count*price),count==1?estimate:null):"—";
            if(subtotal!=null){
                subtotal.Text=total.Text;
                discount.Text=selectedBenefit()=="none"?WalletBenefitName("none"):"—";
                total.Text="—";
            }
            if(planSeats!=null)showPlanBreakdown(null);
            else if(planPurchase)unitPrice.Text="—";
            hideNet();
            if(seats)showSeatPeriod();else period.Text=seatInfo;
            string subjectText=subject.Text.Trim(),benefit=selectedBenefit();
            if(count<1||subjectText.Length==0){
                var input=units.Text.Trim();
                bool tooLarge=count<1&&input.All(c=>c>='0'&&c<='9')&&input.Any(c=>c!='0');
                setNote(subjectText.Length==0?"请填写品牌编号。":
                    tooLarge?"数量超出可用范围，请减少数量。":"请输入正整数。");
                return;
            }
            setNote("正在核价…");
            try{
                await Task.Delay(180);
                if(!current()||stamp!=version)return;
                object payload=brand?(object)new{action="brand_quote",kind=styleKind,benefit}:planPurchase?(object)new{action="enterprise_plan_quote",units=count,benefit}
                    :seats?(object)new{action="seat_increase_quote",seats=count,benefit}
                    :new{action="service_quote",service,subject=subjectText,units=count,benefit};
                var read=await enterprise.Send(payload);
                if(!current()||stamp!=version)return;
                if(!(brand?StyleQuoteMatches(read,service,styles,benefit):planPurchase?PlanEstimateMatches(read,count,benefit,plan):seats?SelectedSeatQuoteMatches(read,count,benefit):
                    SelectedServiceQuoteMatches(read,service,subjectText,count,count*price,benefit))){
                    coupon.IsEnabled=false;
                    setNote("未取得可信的优惠报价，暂不能确认。");
                    retry.Visibility=Visibility.Visible;return;
                }
                quote=read;coupon.IsEnabled=read.availableBenefits.Contains("coupon");
                reserveNet|=coupon.IsEnabled;
                renderQuote(read,count);
#if UNIFIED
                confirm.IsEnabled=brand||ServiceCheckoutAvailable(read);
#else
                confirm.IsEnabled=(!planPurchase&&!seats)||read.checkoutAvailable;
#endif
                setNote(!confirm.IsEnabled?"收银暂不可用，请稍后重新核价。":
                    benefit=="coupon"?"已选择企业抵扣券，实际抵扣以钱包核价为准。":"每笔订单可选一种优惠。");
                if(!confirm.IsEnabled)retry.Visibility=Visibility.Visible;
            }catch(Exception){
                if(!current()||stamp!=version)return;
                if(benefit=="none")coupon.IsEnabled=false;
                setNote("未取得可信的优惠报价，暂不能确认。");
                retry.Visibility=Visibility.Visible;
            }
        };
        retry=Btn(CashierText("重新核价"),()=>refresh());retry.Visibility=Visibility.Collapsed;actions.Children.Add(retry);
        confirm=EnterprisePrimary(CashierText("确认付款"),async()=>{
            int count=readCount();
            string benefit=selectedBenefit(),subjectText=subject.Text.Trim();
            var locked=quote;
#if UNIFIED
            if(!brand&&!ServiceCheckoutAvailable(locked))return;
#endif
            if(placing||!current()||count==0||!(brand?StyleQuoteMatches(locked,service,styles,benefit):planPurchase?PlanEstimateMatches(locked,count,benefit,plan)&&locked.checkoutAvailable:
                seats?SelectedSeatQuoteMatches(locked,count,benefit)&&locked.checkoutAvailable:
                SelectedServiceQuoteMatches(locked,service,subjectText,count,count*price,benefit)))return;
            placing=true;confirm.IsEnabled=false;
            units.IsEnabled=subject.IsEnabled=none.IsEnabled=coupon.IsEnabled=cancel.IsEnabled=close.IsEnabled=retry.IsEnabled=false;
            try{
                var order=brand?await LockStyleOrder(locked,styleKind,styles,styleRequests):planPurchase?await LockPlanOrder(locked):seats?await LockSeatOrder(locked,benefit):await LockServiceOrder(service,subjectText,count,locked,benefit);
                if(!current())return;
                placing=false;closeCheckout();
                await ServiceCheckout(order,locked);
            }catch(Exception){
                if(current()){
                    quote=null;
                    setNote("订单尚未确认，请重新核价或在钱包查询原单。");
                    retry.Visibility=Visibility.Visible;
                }else if(!active&&revision==enterprise.SessionRevision){
                    ShowAccountNotice(CashierText("订单尚未确认，请在钱包查询原单。"));
                }
            }finally{
                placing=false;
                if(current()){
                    units.IsEnabled=subject.IsEnabled=none.IsEnabled=cancel.IsEnabled=close.IsEnabled=retry.IsEnabled=true;
                    coupon.IsEnabled=(locked.availableBenefits??new string[0]).Contains("coupon");
                }
            }
        });
        confirm.IsEnabled=false;confirm.FontWeight=FontWeights.Bold;confirm.MinWidth=86;
        if(!brand)cancel.Height=retry.Height=confirm.Height=35;
        if(!brand)cancel.FontSize=confirm.FontSize=close.FontSize=15;
        confirm.Margin=new Thickness(4,4,0,4);actions.Children.Add(confirm);
        if(inlineCheckout)StyleInlineServiceActions(actions,cancel,retry,confirm,legend,note,none,coupon,pack);
        units.TextChanged+=(sender,args)=>refresh();subject.TextChanged+=(sender,args)=>refresh();
        none.Checked+=(sender,args)=>refresh();coupon.Checked+=(sender,args)=>refresh();
        Action localize=()=>{
            if(!current())return;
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
        if(inlineCheckout){
            var previousOffset=workspace.VerticalOffset;
            var previousFocus=System.Windows.Input.Keyboard.FocusedElement;
            // Keep the summary and the options aligned at the approved width even
            // while labels and the quote change. Allow the column to shrink on narrow screens.
            var inlinePage=new Grid{MaxWidth=840};
            inlinePage.ColumnDefinitions.Add(new ColumnDefinition{MaxWidth=550});
            sheet.Margin=new Thickness(0);
            sheet.HorizontalAlignment=HorizontalAlignment.Stretch;
            inlinePage.Children.Add(sheet);
            RoutedEventHandler unload=null;
            Action detach=()=>{
                active=false;
                workspace.Unloaded-=unload;
                if(refreshEnterpriseServiceDialog==localize)refreshEnterpriseServiceDialog=null;
            };
            unload=(sender,args)=>detach();
            closeCheckout=()=>{
                if(placing||!active)return;
                detach();
                if(!ReferenceEquals(workspace.Content,inlinePage))return;
                workspace.Content=servicePage;
                enterprisePageSurface=servicePage;
                FitEnterpriseWorkspace();
                workspace.ScrollToVerticalOffset(previousOffset);
                if(previousFocus!=null)System.Windows.Input.Keyboard.Focus(previousFocus);
            };
            workspace.Unloaded+=unload;
            workspace.Content=inlinePage;
            enterprisePageSurface=inlinePage;
            FitEnterpriseWorkspace();
            workspace.ScrollToTop();
            refreshEnterpriseServiceDialog=localize;
            localize();
            refresh();
            return;
        }
        dialog.Loaded+=(sender,args)=>{refreshEnterpriseServiceDialog=localize;localize();refresh();};
        dialog.Closing+=(sender,args)=>{if(placing)args.Cancel=true;};
        dialog.Closed+=(sender,args)=>active=false;
        try{ShowWalletOverPage(ownerPanel,dialog);}
        finally{
            if(refreshEnterpriseServiceDialog==localize)refreshEnterpriseServiceDialog=null;
        }
    }
    async Task<EnterpriseClient.Item> LockPlanOrder(EnterpriseClient.Item quote){
        string key="enterprise_plan:"+quote.quoteVersion,request;
        if(!enterpriseOrderRequests.TryGetValue(key,out request)){
            request=Guid.NewGuid().ToString("N");enterpriseOrderRequests.Add(key,request);
        }
        var order=await enterprise.Send(new{action="enterprise_plan_order",units=1,quote.periodStart,
            quote.periodEnd,quote.price,expectedNetFee=quote.netFee,quote.benefit,quote.quoteVersion,request_id=request});
        if(order==null||order.service!="enterprise_plan"||order.currency!="CNY"||order.unit!="period"||
           order.units!=1||order.periodStart!=quote.periodStart||order.periodEnd!=quote.periodEnd||
           order.quoteVersion!=quote.quoteVersion||order.price!=quote.price||order.benefit!=quote.benefit||
           order.netFee!=quote.netFee||order.couponDeduction!=quote.couponDeduction||
           String.IsNullOrWhiteSpace(order.reference)||order.periodState!="pending"||order.state!="unpaid"||order.periodCovered)
            throw new InvalidDataException("PLAN_ORDER_MISMATCH");
        enterpriseOrderRequests.Remove(key);
        return order;
    }
    async Task<EnterpriseClient.Item> LockServiceOrder(string service,string subject,int units,EnterpriseClient.Item quote,string benefit){
        string key=service+"\n"+subject+"\n"+units, request;
        if(!enterpriseOrderRequests.TryGetValue(key,out request)){
            request=Guid.NewGuid().ToString("N");
            enterpriseOrderRequests.Add(key,request);
        }
        var order=await enterprise.Send(new{action="service_order",service,subject,units,price=quote.price,
            request_id=request,benefit,expectedNetFee=quote.netFee});
        if(order.service!=service||order.subject!=subject||order.price!=quote.price||order.units!=units||
            String.IsNullOrWhiteSpace(order.reference))throw new InvalidDataException("ORDER_SCOPE_MISMATCH");
        if(!SelectedServiceQuoteMatches(order,service,subject,units,quote.price,benefit)||
           order.netFee!=quote.netFee||order.couponDeduction!=quote.couponDeduction)
            throw new InvalidDataException("ORDER_BENEFIT_MISMATCH");
        enterpriseOrderRequests.Remove(key);
        return order;
    }
    async Task<EnterpriseClient.Item> LockSeatOrder(EnterpriseClient.Item quote,string benefit){
        string key=String.Format(CultureInfo.InvariantCulture,"seat:{0}:{1}:{2}:{3}",
            quote.seats,quote.periodEnd,quote.amount,quote.due);
        string request;
        if(!enterpriseOrderRequests.TryGetValue(key,out request))
            enterpriseOrderRequests[key]=request=Guid.NewGuid().ToString("N");
        var order=await enterprise.Send(new{action="seat_increase_order",seats=quote.seats,
            periodEnd=quote.periodEnd,price=quote.amount,due=quote.due,request_id=request,benefit});
        if(order.service!="seat_add"||order.price!=quote.amount||order.netFee!=quote.due||
           order.couponDeduction!=quote.couponDeduction||!SelectedBenefitAmountsMatch(order,quote.amount,benefit)||
           String.IsNullOrWhiteSpace(order.reference))throw new InvalidDataException("ORDER_BENEFIT_MISMATCH");
        enterpriseOrderRequests.Remove(key);
        order.units=quote.seats;quote.price=quote.amount;
        return order;
    }
    static readonly string[][] enterpriseCashierRows=Read("enterprise.cashier.locales").Replace("\r","")
        .Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(row=>row.Split('|')).ToArray();
    string CashierText(string key){return EnterpriseLocaleText(enterpriseCashierRows,key);}
    static bool NativeWechatCode(string value){
        return value!=null&&System.Text.RegularExpressions.Regex.IsMatch(value,@"\Aweixin://wxpay/bizpayurl\?[!-~]{1,512}\z")&&
            value.IndexOfAny(new[]{'<','>','\\','#'})<0;
    }
    Button NativeServiceCheckout(Panel body, string reference, long amount, Func<bool> active,
                                 Action<Action> translate, out StackPanel payment,Func<Button> queryButton){
        var details=new StackPanel();
        payment=details;
        body.Children.Add(details);
        var note=EnterpriseLabel("",BodySize);
        string status=null;
        translate(()=>note.Text=status==null?"":WalletText(status));
#if UNIFIED
        EventHandler returned=null;
        Action detach=()=>{if(returned!=null){Activated-=returned;returned=null;}};
        details.Unloaded+=(sender,args)=>detach();
#endif
        var pay=CommandButton("",async()=>{
            if(!active()||amount<=0||String.IsNullOrWhiteSpace(reference))return;
#if UNIFIED
            detach();
#endif
            details.Children.Clear();
            var checkout=await enterprise.Send(new{action="service_checkout",reference});
            if(!active())return;
            bool matches=checkout!=null&&checkout.reference==reference&&checkout.amount==amount;
#if UNIFIED
            var destination=matches&&checkout.codeUrl==null?CenterSession.CollaborationCheckoutUri(checkout.path):null;
            if(destination!=null){
                var verify=queryButton();
                if(verify!=null&&verify.IsLoaded){
                    returned=(sender,args)=>{
                        detach();
                        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
                            if(active()&&verify.IsLoaded&&verify.IsEnabled)
                                verify.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        }));
                    };
                    Activated+=returned;
                }
                try{
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(destination.AbsoluteUri){UseShellExecute=true});
                }catch{detach();throw;}
                return;
            }
#endif
            if(!matches||!NativeWechatCode(checkout.codeUrl)){
                status="未取得二维码，请先查询原单。";
                note.Text=WalletText(status);
                details.Children.Add(note);
                return;
            }
            using(var stream=new MemoryStream(InviteQr(checkout.codeUrl))){
                var bitmap=new System.Windows.Media.Imaging.BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmap.StreamSource=stream;
                bitmap.EndInit();
                bitmap.Freeze();
                details.Children.Add(new Image{Source=bitmap,Width=192,Height=192,HorizontalAlignment=HorizontalAlignment.Left});
            }
            status="请用微信扫一扫，核对收款方和金额后付款。";
            note.Text=WalletText(status);
            details.Children.Add(note);
        },true,active);
        translate(()=>pay.Content=CashierText("去付款"));
        return pay;
    }
    async Task ServiceCheckout(EnterpriseClient.Item order,EnterpriseClient.Item quote){
        var today=BeijingToday();
        await EnterpriseBillsForOrder(today,today,order.reference,order,quote);
    }
    static bool CanPayFromWallet(EnterpriseClient.Item ledger,EnterpriseClient.Item pending){
        if(!pending.storedPaymentAvailable||pending.price<=0||pending.paid!=0||pending.refunded!=0||
           String.IsNullOrWhiteSpace(pending.reference)||pending.couponDeduction<0||
           pending.couponDeduction>=pending.price||ledger.wallet==null||!ledger.wallet.availableBalance.HasValue)
            return false;
        long due=pending.netFee>0?pending.netFee:pending.price;
        return due==pending.price-pending.couponDeduction&&ledger.wallet.availableBalance.Value>=due&&
               (pending.service!="seat_add"||pending.seatOrderState=="pending")&&
               (pending.service!="enterprise_plan"||(pending.periodState=="pending"&&!pending.periodCovered&&
                pending.periodStart>0&&pending.periodEnd-pending.periodStart==2592000L&&!String.IsNullOrEmpty(pending.quoteVersion)));
    }
    static bool StoredPaymentMatches(EnterpriseClient.Item receipt,EnterpriseClient.Item pending){
        long due=pending.netFee>0?pending.netFee:pending.price;
        return receipt!=null&&receipt.reference==pending.reference&&receipt.currency=="CNY"&&
               (!receipt.ServiceSpecified||(!String.IsNullOrWhiteSpace(receipt.service)&&
                   String.Equals(receipt.service,pending.service,StringComparison.Ordinal)))&&
               (pending.benefit==null||receipt.benefit==pending.benefit)&&
               receipt.state=="paid"&&receipt.amount==0&&receipt.netFee==due&&receipt.paid==due&&
               receipt.storedPaid==due&&receipt.refunded==0&&receipt.storedRefunded==0&&
               receipt.couponDeduction==pending.couponDeduction&&
               (pending.service!="seat_add"||receipt.seatOrderState=="active")&&
               (pending.service!="enterprise_plan"||(receipt.service==pending.service&&receipt.periodState=="active"&&
                receipt.periodCovered&&receipt.periodStart==pending.periodStart&&receipt.periodEnd==pending.periodEnd&&
                receipt.quoteVersion==pending.quoteVersion));
    }
    Button RequeryStoredPayment(StackPanel body,EnterpriseClient.Item order,int revision){
        return CommandButton(CashierText("查询原单"),async()=>{
            if(revision!=enterprise.SessionRevision||!body.IsLoaded)return;
            var day=BeijingToday();
            await EnterpriseBillsForOrder(day,day,order.reference,order,order,storedRecheck:true);
        });
    }
    void ShowUncertainPayment(StackPanel body,EnterpriseClient.Item order,int revision){
        if(!body.IsLoaded||revision!=enterprise.SessionRevision)return;
        // A transport failure can follow a committed debit. Discard the stale balance and pay action.
        while(body.Children.Count>1)body.Children.RemoveAt(body.Children.Count-1);
        body.Children.Add(EnterpriseLabel(WalletDisplayNumber(order),BodySize,true));
        body.Children.Add(EnterpriseLabel(CashierText("付款结果待核实，请查询原单。")));
        body.Children.Add(RequeryStoredPayment(body,order,revision));
    }
    Button PayFromWallet(StackPanel body,EnterpriseClient.Item pending,int revision,Action<Action> translate){
        long amount=pending.netFee>0?pending.netFee:pending.price;
        Func<bool> active=()=>body.IsLoaded&&revision==enterprise.SessionRevision;
        var pay=CommandButton("",async()=>{
            if(!active())return;
            EnterpriseClient.Item result=null;
            bool conflict=false;
            try{
                result=await enterprise.PayStoredOrder(pending.reference,amount);
            }catch(EnterpriseClient.OrderConflictException){
                conflict=true;
            }catch(UnauthorizedAccessException){throw;}
            catch(OperationCanceledException){throw;}
            catch(Exception){ShowUncertainPayment(body,pending,revision);return;}
            if(!active())return;
            if(conflict){
                ShowUncertainPayment(body,pending,revision);
                var today=BeijingToday();
                await EnterpriseBillsForOrder(today,today,pending.reference,pending,pending,storedRecheck:true);
                return;
            }
            if(!StoredPaymentMatches(result,pending)){
                ShowUncertainPayment(body,pending,revision);
                return;
            }
            await FinishWalletPayment(pending.service,active);
        },true);
        translate(()=>pay.Content=CashierText("余额支付")+"  "+Yuan(amount));
        return pay;
    }
    Button CancelPendingPlan(StackPanel body,EnterpriseClient.Item order,int revision,Action<Action> translate){
        var cancel=CommandButton("",async()=>{
            if(!body.IsLoaded||revision!=enterprise.SessionRevision||order.service!="enterprise_plan"||
               order.periodState!="pending"||order.paid!=0||order.refunded!=0)return;
            var result=await enterprise.Send(new{action="enterprise_plan_cancel",reference=order.reference});
            if(!body.IsLoaded||revision!=enterprise.SessionRevision)return;
            if(result==null||result.periodState!="cancelled"||result.periodCovered||
               result.quoteVersion!=order.quoteVersion||result.periodStart!=order.periodStart||
               result.periodEnd!=order.periodEnd)throw new InvalidDataException("PLAN_CANCEL_MISMATCH");
            await EnterpriseServices("maintenance");
        });
        translate(()=>cancel.Content=CashierText("取消"));
        return cancel;
    }
    void WalletPaymentActions(StackPanel body, EnterpriseClient.Item payments, EnterpriseClient.Item order,
                              EnterpriseClient.Item quote, int session, Action<Action> track,bool storedRecheck=false){
        bool seats=order.service=="seat_add";
        string returnService=seats||order.service=="enterprise_plan"?"maintenance":order.service;
        bool personal=IsBrandService(order.service);
        string serviceName=personal?order.subject:BusinessName(returnService);
        Func<bool> active=()=>body.IsLoaded&&session==enterprise.SessionRevision;
        var name=EnterpriseLabel("",SectionSize,true);
        track(()=>name.Text=EnterpriseNavigationText(serviceName)??serviceName);
        body.Children.Add(name);
        Action<string,string> add=(key,value)=>{
            var field=EnterpriseLabel("");
            track(()=>field.Text=CashierText(key)+"　"+value);
            body.Children.Add(field);
        };
        var referenceLabel=EnterpriseLabel(WalletDisplayNumber(order),BodySize,true);
        body.Children.Add(referenceLabel);
#if UNIFIED
        add("付款企业",UnifiedOwner(account.org));
#endif
        add("购买数量",order.units.ToString(CultureInfo.InvariantCulture));
        add("原订单金额",Yuan(quote.price));
        if(quote.benefit!=null)add("优惠方式",WalletBenefitName(quote.benefit));
        if(quote.couponDeduction>0)add("预计抵扣",Yuan(quote.couponDeduction));
        add("待付金额",Yuan((quote.netFee>0?quote.netFee:quote.price)-order.paid));
        if(!String.IsNullOrWhiteSpace(quote.usdtQuote))add("USDT 报价",quote.usdtQuote);
        var buttons=new WrapPanel();
        body.Children.Add(buttons);
        StackPanel payment=null;
        if(storedRecheck){
            long due=(quote.netFee>0?quote.netFee:quote.price)-order.paid;
            long? available=payments.wallet==null?null:payments.wallet.availableBalance;
            if(available>=0&&available<due){
                var shortage=EnterpriseLabel("",BodySize,true);
                track(()=>shortage.Text=CashierText("储值余额不足")+" · "+CashierText("还差")+" "+Yuan(due-available.Value));
                body.Children.Insert(body.Children.IndexOf(buttons),shortage);
            }else if(!CanPayFromWallet(payments,order)){
                body.Children.Insert(body.Children.IndexOf(buttons),EnterpriseLabel(CashierText("订单状态已变化，请核对原单。")));
            }
            var refresh=CommandButton("",async()=>{
                if(!active())return;
                var day=BeijingToday();
                await EnterpriseBillsForOrder(day,day,order.reference,order,quote,storedRecheck:true);
            });
            track(()=>refresh.Content=CashierText("刷新余额"));
            buttons.Children.Add(refresh);
        }
        Button query=null;
        if(CanPayFromWallet(payments,order)){
            buttons.Children.Add(PayFromWallet(body,order,session,track));
        }else if(!storedRecheck&&payments.checkoutAvailable&&order.service!="enterprise_plan"){
            buttons.Children.Add(NativeServiceCheckout(body,order.reference,(quote.netFee>0?quote.netFee:quote.price)-order.paid,
                active,track,out payment,()=>query));
        }else if(!storedRecheck){
            var pending=EnterpriseLabel("",BodySize);
            body.Children.Add(pending);
            track(()=>pending.Text=SettingText("收银暂不可用，订单已保留。"));
        }
        if(payments.paymentStatusAvailable){
            query=CommandButton("",async()=>{
                var receipt=await ReadServicePayment(order,order.reference);
                if(!active())return;
                if(receipt.reference!=order.reference||(receipt.ServiceSpecified&&receipt.service!=order.service)||
                   (order.benefit!=null&&receipt.benefit!=order.benefit))
                    throw new InvalidDataException("PAYMENT_REFERENCE_MISMATCH");
                if(payment!=null&&(receipt.paid>0||receipt.refunded>0))payment.Children.Clear();
                long due=receipt.netFee>0?receipt.netFee:((order.service=="trademark"||order.service=="copyright")&&order.netFee>0?order.netFee:quote.price);
                if(due==(quote.netFee>0?quote.netFee:quote.price)&&receipt.paid==due&&receipt.refunded==0&&
                    (!seats||receipt.seatOrderState=="active")&&
                    BusinessPaymentStateMatches(order.service,receipt.StateSpecified,receipt.state)&&
                    (order.service!="enterprise_plan"||StoredPaymentMatches(receipt,order))){await FinishWalletPayment(order.service,active);return;}
                if(receipt.paid!=order.paid||receipt.refunded!=order.refunded){
                    var today=BeijingToday();
                    await EnterpriseBills(today,today);
                    return;
                }
                ShowLocalizedNotice(()=>CashierText("尚未确认足额付款。"));
            },false,active);
            track(()=>query.Content=CashierText("查询到账"));
            buttons.Children.Add(query);
        }
        if(seats){
            var cancel=CommandButton("",async()=>{
                var receipt=await enterprise.Send(new{action="seat_increase_cancel",reference=order.reference});
                if(!active())return;
                if(receipt.state!="cancelled")throw new InvalidDataException();
                string key=String.Format(CultureInfo.InvariantCulture,"seat:{0}:{1}:{2}:{3}",
                    quote.seats,quote.periodEnd,quote.amount,quote.due);
                enterpriseOrderRequests.Remove(key);
                await EnterpriseServices(returnService);
            });
            track(()=>cancel.Content=CashierText("取消"));
            buttons.Children.Add(cancel);
        }
        if(order.service=="enterprise_plan"&&order.periodState=="pending")
            buttons.Children.Add(CancelPendingPlan(body,order,session,track));
        var returnToService=CommandButton("",()=>personal?EnterpriseSettings():EnterpriseServices(returnService));
        track(()=>returnToService.Content=personal?SettingText("返回设置"):CashierText("返回服务"));
        buttons.Children.Add(returnToService);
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
        if(name=="会议 AI")return MeetingText(name);
        if(name=="功能优化")return MeetingText(name);
        return EnterpriseNavigationText(name)??name;
    }
    StackPanel AccountPage(string caption){
        return OpenAccountPage(caption,true);
    }

    StackPanel OpenAccountPage(string caption,bool standardHeading,Brush pageBackground=null,StackPanel page=null){
        ++enterpriseNavigationGeneration;
        enterprisePageLocaleRefresh=null;
        for(int i=enterpriseLayout.Children.Count-1;i>=0;i--)
            if(enterpriseLayout.Children[i]!=enterpriseSidebar)enterpriseLayout.Children.RemoveAt(i);
        SelectNavigation(caption);
        var body=page??new StackPanel{MaxWidth=840,Margin=new Thickness(28,20,28,20)};
        enterprisePageSurface=body;
        FitEnterpriseWorkspace();
        var viewport=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        if(pageBackground!=null)viewport.Background=pageBackground;
        enterpriseLayout.Children.Add(viewport);
        if(!standardHeading)return body;
        var heading=new DockPanel();
        Add(heading,CommandButton("返回聊天",()=>Conversations(activeChat)),Dock.Right);
        heading.Children.Add(EnterpriseLabel(caption,PageSize,true));
        body.Children.Add(heading);
        body.Children.Add(new Border{Height=1,Background=Ink("#DAE4F0"),Margin=new Thickness(4,10,4,14)});
        if(caption=="知识产权查询"||caption=="系统维护"||caption=="钱包与账单"){
            heading.Children[0].Visibility=Visibility.Collapsed;
            body.Children[1].Visibility=Visibility.Collapsed;
        }
        return body;
    }
    internal sealed class EnterpriseReferralContent {
        internal readonly string Organization,Member;
        internal readonly int SessionRevision;
        internal Func<FrameworkElement> Invite,Details;
        internal Func<string> RewardStatus;
        internal Action<TextBlock> OpenFeedback;

        internal EnterpriseReferralContent(string organization,string member,int sessionRevision){
            Organization=organization;
            Member=member;
            SessionRevision=sessionRevision;
        }
    }

    bool IsUnifiedAccountHost(){
        return ReferenceEquals(Content,enterpriseShell)||(UseUnifiedSettingsLayout&&account!=null&&ReferenceEquals(Content,layers));
    }
    internal bool ShowUnifiedEnterpriseReferral(EnterpriseReferralContent source){
        var owner=account;
        if(source==null||owner==null||!IsUnifiedAccountHost()||
            String.IsNullOrWhiteSpace(source.Organization)||String.IsNullOrWhiteSpace(source.Member))return false;
        Func<bool> current=()=>ReferenceEquals(account,owner)&&IsUnifiedAccountHost()&&
            owner.org==source.Organization&&owner.id==source.Member&&enterprise.SessionRevision==source.SessionRevision;
        if(!current())return false;
        Func<int,bool> available=tab=>tab<3||
            (tab==3&&source.Invite!=null)||(tab==4&&source.Details!=null)||(tab==5&&source.OpenFeedback!=null);
        Action<int> show=null;
        show=tab=>{
            if(!current()||!available(tab))return;
            var body=OpenAccountPage("共建共享",false,Ink("#F1F6FC"));
            body.Children.Add(ReferralTabs(tab,true,show,available));
            if(tab==3||tab==4){
                var content=tab==3?source.Invite():source.Details();
                if(content!=null&&current())body.Children.Add(content);
            }else{
                string status=tab==5&&source.RewardStatus!=null?source.RewardStatus():null;
                if(!current())return;
                var card=AddReferralCard(body,tab,status,progress=>{
                    if(current()&&source.OpenFeedback!=null)source.OpenFeedback(progress);
                });
                card.ClearValue(WidthProperty);
                card.HorizontalAlignment=HorizontalAlignment.Stretch;
            }
        };
        show(0);
        return true;
    }

    sealed class DigitalEmployeePage : StackPanel {
        internal const int HorizontalInset=24;

        internal DigitalEmployeePage(){
            MaxWidth=844;
            Margin=new Thickness(HorizontalInset,20,HorizontalInset,20);
        }
    }

    internal sealed class DigitalEmployeeSummary {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Role { get; set; }
        public string Duties { get; set; }
        public bool Enabled { get; set; }
        public bool CanChat { get; set; }
    }

    internal sealed class DigitalEmployeeDirectory {
        public IReadOnlyList<DigitalEmployeeSummary> Employees { get; set; }
        public IReadOnlyList<DigitalEmployeeRoom> Rooms { get; set; }
        public IReadOnlyList<DigitalEmployeeInvitation> Invitations { get; set; }
        public IReadOnlyList<DigitalEmployeeLimit> Limits { get; set; }
        public bool CanManageEmployees { get; set; }
    }

    internal sealed class DigitalEmployeeRoom {
        public string Id { get; set; }
        public string Title { get; set; }
        public bool Allowed { get; set; }
    }

    internal sealed class DigitalEmployeeInvitation {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Scope { get; set; }
    }

    internal sealed class DigitalEmployeeLimit {
        public string Name { get; set; }
        public string Scope { get; set; }
        public long? Used { get; set; }
        public long? Limit { get; set; }
    }

    internal sealed class DigitalEmployeeActions {
        public Func<string,Func<Task>,Task> OpenRoom { get; set; }
        public Func<string,bool,Task<DigitalEmployeeDirectory>> RespondToInvitation { get; set; }
        public Func<Task> OpenKnowledge { get; set; }
        public Func<string,Task> OpenEdit { get; set; }
        public Func<string,bool,Task> SetEnabled { get; set; }
        public Func<string,Task> TransferAndDelete { get; set; }
        public Action<DigitalEmployeeTab,bool,ScrollViewer> OnShown { get; set; }
    }

    internal enum DigitalEmployeeTab { Directory, Rooms, Limits }

    internal void ShowDigitalEmployees(DigitalEmployeeDirectory directory,
        Func<Task<DigitalEmployeeDirectory>> reload=null,Func<string,Task> openChat=null,
        Func<Task> openCreate=null,bool manage=false,DigitalEmployeeActions actions=null){
        RenderDigitalEmployees(directory,reload,openChat,openCreate,actions,DigitalEmployeeTab.Directory,manage);
    }

    void RenderDigitalEmployees(DigitalEmployeeDirectory directory,
        Func<Task<DigitalEmployeeDirectory>> reload,Func<string,Task> openChat,Func<Task> openCreate,
        DigitalEmployeeActions actions,DigitalEmployeeTab tab,bool manage){
        bool canManage=directory!=null&&directory.CanManageEmployees;
        manage=manage&&canManage;
        var body=OpenAccountPage(manage?"数字员工管理":"数字员工",false,Brushes.White,new DigitalEmployeePage());
        var isCurrent=BeginEnterpriseNavigation();
        Action<DigitalEmployeeDirectory,DigitalEmployeeTab,bool> render=(data,target,administration)=>
            RenderDigitalEmployees(data,reload,openChat,openCreate,actions,target,administration);
        Func<Task> refresh=null;
        if(reload!=null)refresh=async()=>{
            var refreshed=await reload();
            if(isCurrent())render(refreshed,tab,manage);
        };
        var viewport=AddDigitalEmployeeTabs(tab,target=>{
            render(directory,target,false);
            return Task.CompletedTask;
        });
        if(actions!=null&&actions.OnShown!=null){
            if(manage)HighlightNavigation("数字员工");
            actions.OnShown(tab,manage,viewport);
        }
        if(tab==DigitalEmployeeTab.Rooms){
            var linkedAccount=account;
            int linkedSession=enterprise.SessionRevision;
            Func<bool> sameSession=()=>ReferenceEquals(account,linkedAccount)&&enterprise.SessionRevision==linkedSession;
            RenderDigitalEmployeeRooms(body,directory,actions,refresh,render,isCurrent,sameSession);
            return;
        }
        if(tab==DigitalEmployeeTab.Limits){
            RenderDigitalEmployeeLimits(body,directory,refresh);
            return;
        }
        body.Children.Add(DigitalEmployeeTitle(manage?"数字员工管理":"数字员工"));
        var toolbar=new WrapPanel();
        if(manage){
            if(actions!=null&&actions.OpenKnowledge!=null)
                toolbar.Children.Add(DigitalEmployeeButton("企业知识库",actions.OpenKnowledge));
            if(openCreate!=null)toolbar.Children.Add(DigitalEmployeeButton("创建数字员工",openCreate,true));
            toolbar.Children.Add(DigitalEmployeeButton("返回数字员工",()=>{
                render(directory,tab,false);
                return Task.CompletedTask;
            }));
        } else {
            var subtitle=EnterpriseLabel("选择岗位，单独对话或邀请加入讨论。");
            subtitle.FontSize=13;
            subtitle.LineHeight=Math.Ceiling(subtitle.FontSize*1.65);
            subtitle.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            subtitle.Margin=new Thickness(0);
            subtitle.Foreground=Ink("#526B87");
            body.Children.Add(subtitle);
            if(canManage)toolbar.Children.Add(DigitalEmployeeButton("数字员工管理",()=>{
                render(directory,tab,true);
                return Task.CompletedTask;
            }));
        }
        if(toolbar.Children.Count>0)body.Children.Add(toolbar);

        if(directory==null||directory.Employees==null){
            string name=manage?"管理名单":"企业数字员工名单";
            DigitalEmployeeUnavailable(body,name,refresh,directory);
            return;
        }

        var visible=directory.Employees.Where(employee=>manage||employee.Enabled&&employee.CanChat).ToList();
        if(visible.Count==0){
            body.Children.Add(DigitalEmployeeNote(manage?"尚未创建数字员工。":"暂无可对话的数字员工。"));
            return;
        }

        foreach(var employee in visible){
            var row=new DockPanel();
            bool canChat=openChat!=null&&employee.Enabled&&employee.CanChat&&!string.IsNullOrEmpty(employee.Id);
            if(!manage&&canChat)Add(row,DigitalEmployeeButton("单独对话",()=>openChat(employee.Id),true),Dock.Right);
            var details=new StackPanel();
            var heading=EnterpriseLabel(employee.Name+" · "+employee.Role,BodySize,true);
            if(actions!=null&&actions.OnShown!=null)heading.TextWrapping=TextWrapping.Wrap;
            details.Children.Add(heading);
            if(manage){
                details.Children.Add(EnterpriseLabel(employee.Enabled?"已启用":"已停用"));
                if(!string.IsNullOrWhiteSpace(employee.Duties)){
                    var duties=EnterpriseLabel(employee.Duties);
                    if(actions!=null&&actions.OpenEdit!=null)duties.TextWrapping=TextWrapping.Wrap;
                    details.Children.Add(duties);
                }
                if(actions!=null&&actions.OpenEdit!=null&&!String.IsNullOrEmpty(employee.Id)){
                    details.VerticalAlignment=VerticalAlignment.Center;
                    var options=new WrapPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
                    if(canChat)options.Children.Add(DigitalEmployeeButton("单独对话",()=>openChat(employee.Id)));
                    options.Children.Add(DigitalEmployeeButton("编辑与知识库",()=>actions.OpenEdit(employee.Id)));
                    if(actions.SetEnabled!=null)
                        options.Children.Add(DigitalEmployeeButton(employee.Enabled?"停用":"恢复",()=>actions.SetEnabled(employee.Id,!employee.Enabled)));
                    if(actions.TransferAndDelete!=null)
                        options.Children.Add(DigitalEmployeeButton("删除",()=>actions.TransferAndDelete(employee.Id)));
                    Add(row,options,Dock.Right);
                    options.Margin=new Thickness(12,0,0,0);
                    row.SizeChanged+=(sender,change)=>{
                        if(!change.WidthChanged)return;
                        double actionsWidth=options.Children.OfType<Button>().Sum(b=>b.DesiredSize.Width);
                        bool inline=change.NewSize.Width>=actionsWidth+12+10*BodySize;
                        DockPanel.SetDock(options,inline?Dock.Right:Dock.Bottom);
                        options.Margin=inline?new Thickness(12,0,0,0):new Thickness(0,6,0,0);
                    };
                }
            }
            row.Children.Add(details);
            var card=DigitalEmployeeNote("");
            card.Child=row;
            body.Children.Add(card);
        }
    }

    ScrollViewer AddDigitalEmployeeTabs(DigitalEmployeeTab current,Func<DigitalEmployeeTab,Task> select){
        int index=enterpriseLayout.Children.Count-1;
        var viewport=(ScrollViewer)enterpriseLayout.Children[index];
        enterpriseLayout.Children.RemoveAt(index);
        var surface=new DockPanel{Background=Brushes.White};
        var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(24,0,24,0),VerticalAlignment=VerticalAlignment.Center};
        var titles=new[]{"数字员工","我的对话","用量与权限"};
        for(int i=0;i<titles.Length;i++){
            var target=(DigitalEmployeeTab)i;
            var button=DigitalEmployeeButton(titles[i],()=>select(target));
            button.BorderThickness=new Thickness(0);
            button.Background=target==current?Ink("#DDEBFC"):Brushes.Transparent;
            button.FontWeight=target==current?FontWeights.SemiBold:FontWeights.Normal;
            button.Foreground=target==current?Ink("#145CC7"):Ink("#18324F");
            System.Windows.Automation.AutomationProperties.SetItemStatus(button,target==current?"已选中":"");
            tabs.Children.Add(button);
        }
        var scroll=new ScrollViewer{Content=tabs,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        // The native workspace starts one pixel below the HTML device frame.
        Add(surface,new Border{Height=63,Child=scroll,BorderBrush=Ink("#DBE6F5"),BorderThickness=new Thickness(0,0,0,1)},Dock.Top);
        surface.Children.Add(viewport);
        enterpriseLayout.Children.Add(surface);
        return viewport;
    }

    void RenderDigitalEmployeeRooms(StackPanel body,DigitalEmployeeDirectory directory,DigitalEmployeeActions actions,
        Func<Task> refresh,Action<DigitalEmployeeDirectory,DigitalEmployeeTab,bool> render,Func<bool> isCurrent,Func<bool> sameSession){
        body.Children.Add(DigitalEmployeeTitle("我的对话"));
        if(directory==null||directory.Rooms==null)DigitalEmployeeUnavailable(body,"数字员工对话",refresh,directory);
        else {
            var visible=directory.Rooms.Where(room=>room.Allowed).ToList();
            if(visible.Count==0)body.Children.Add(DigitalEmployeeNote("暂无可访问的对话。"));
            foreach(var room in visible){
                var text=EnterpriseLabel(room.Title);
                var row=new DockPanel();
                if(actions!=null&&actions.OpenRoom!=null&&!string.IsNullOrEmpty(room.Id))
                    Add(row,DigitalEmployeeButton("打开",()=>actions.OpenRoom(room.Id,()=>{
                        if(sameSession())render(directory,DigitalEmployeeTab.Rooms,false);
                        return Task.CompletedTask;
                    })),Dock.Right);
                row.Children.Add(text);
                body.Children.Add(new Border{Child=row,Padding=new Thickness(15,12,15,12),Margin=new Thickness(0,14,0,0),Background=Ink("#EFF5FB")});
            }
        }
        if(directory==null||directory.Invitations==null)return;
        foreach(var invitation in directory.Invitations){
            var row=new StackPanel{Margin=new Thickness(0,14,0,0)};
            row.Children.Add(EnterpriseLabel(invitation.Title+" · "+invitation.Scope));
            if(actions!=null&&actions.RespondToInvitation!=null&&!string.IsNullOrEmpty(invitation.Id)){
                var choices=new WrapPanel();
                Func<bool,Task> respond=async accepted=>{
                    var updated=await actions.RespondToInvitation(invitation.Id,accepted);
                    if(isCurrent()&&updated!=null)render(updated,DigitalEmployeeTab.Rooms,false);
                };
                choices.Children.Add(DigitalEmployeeButton("接受",()=>respond(true)));
                choices.Children.Add(DigitalEmployeeButton("拒绝",()=>respond(false)));
                row.Children.Add(choices);
            }
            body.Children.Add(row);
        }
    }

    void RenderDigitalEmployeeLimits(StackPanel body,DigitalEmployeeDirectory directory,Func<Task> refresh){
        body.Children.Add(DigitalEmployeeTitle("用量与权限"));
        if(directory==null||directory.Limits==null||directory.Limits.Count==0){
            DigitalEmployeeUnavailable(body,"授权范围和用量",refresh,directory);
            return;
        }
        foreach(var limit in directory.Limits){
            string counts=DigitalEmployeeMillions(limit.Used)+" / "+DigitalEmployeeMillions(limit.Limit)+" 百万 Token";
            body.Children.Add(DigitalEmployeeNote(limit.Name+"　"+counts+"\n"+limit.Scope));
        }
    }

    static string DigitalEmployeeMillions(long? count){
        return count.HasValue&&count.Value>=0&&count.Value<=9007199254740991L
            ?(count.Value/1000000m).ToString("0.######",CultureInfo.InvariantCulture):"未取得";
    }

    void DigitalEmployeeUnavailable(StackPanel body,string name,Func<Task> refresh,DigitalEmployeeDirectory directory){
#if UNIFIED
        var reason=directory==deniedWorkforceRead?"当前账号无权查看此页。":
            directory==throttledWorkforceRead?"操作频繁，请稍后再试。":
            name=="授权范围和用量"&&directory!=null&&directory.Limits!=null&&directory.Limits.Count==0?
                "暂无用量与权限记录。":"暂时无法读取此页数据，请重试。";
        var note=DigitalEmployeeNote(EnterpriseAccountText(reason));
#else
        var note=DigitalEmployeeNote("尚未取得"+name+"。请在已登录的客户端中查看。");
#endif
        note.MinHeight=47;
        body.Children.Add(note);
        if(refresh!=null)body.Children.Add(DigitalEmployeeButton(EnterpriseAccountText("重新读取"),refresh));
    }

    Button DigitalEmployeeButton(string title,Func<Task> run,bool primary=false){
        var button=CommandButton(title,run,primary);
        button.Height=41;
        button.Margin=new Thickness(0,0,4,0);
        return button;
    }

    Border DigitalEmployeeNote(string text){
        var label=EnterpriseLabel(text);
        label.TextWrapping=TextWrapping.Wrap;
        label.LineHeight=Math.Round(14*1.65);
        label.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
        label.Margin=new Thickness(0);
        label.Foreground=Ink("#345A86");
        return new Border{Child=label,Padding=new Thickness(15,12,15,12),CornerRadius=new CornerRadius(9),
            Margin=new Thickness(0,14,0,14),Background=Ink("#F2F7FE")};
    }

    TextBlock DigitalEmployeeTitle(string text){
        var title=EnterpriseLabel(text,23,true);
        title.LineHeight=Math.Round(title.FontSize*1.65);
        title.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
        title.Margin=new Thickness(0,0,0,4);
        title.Foreground=Ink("#142B49");
        return title;
    }

    string brandAccount;
    string BrandPath(string login){
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            var key=hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(login.Trim().ToLowerInvariant()));
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "EnterpriseWorkspace","branding",BitConverter.ToString(key)+".json");
        }
    }
    void RememberBrand(string login){
        if(String.IsNullOrWhiteSpace(login))return;
        brandAccount=login;
        try{
            var path=BrandPath(login);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            File.WriteAllText(path,json.Serialize(new{account.company,account.logo,account.background}));
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    Action LoginBrand(Image logo,TextBlock edition,TextBox login){
        var defaultLogo=logo.Source;
        string company=null;
        Action refreshEdition=()=>edition.Text=(String.IsNullOrWhiteSpace(company)?"":company+" · ")+EnterpriseAccountText("企业版");
        login.TextChanged+=(sender,args)=>{
            enterpriseLayout.Background=LoginBackground();
            loginFooter(loginFillEnabled);
            company=null;refreshEdition();logo.Source=defaultLogo;logo.Width=148;
            var path=BrandPath(login.Text);
            if(!File.Exists(path))return;
            try{
                var json=new System.Web.Script.Serialization.JavaScriptSerializer();
                var saved=json.Deserialize<EnterpriseClient.Item>(File.ReadAllText(path));
                company=saved.company;refreshEdition();
                if(!String.IsNullOrEmpty(saved.logo)){
                    logo.Source=BrandBitmap(Convert.FromBase64String(saved.logo),96);
                    logo.Width=48;
                }
                if(!String.IsNullOrEmpty(saved.background)){
                    var image=BrandBitmap(Convert.FromBase64String(saved.background),1440);
                    enterpriseLayout.Background=new ImageBrush(image){Stretch=Stretch.UniformToFill};
                    loginFooter(loginFillEnabled);
                }
            }catch(Exception){
                company=null;refreshEdition();logo.Source=defaultLogo;logo.Width=148;
            }
        };
        return refreshEdition;
    }
    static System.Windows.Media.Imaging.BitmapImage BrandBitmap(byte[] bytes,int size){
        using(var stream=new MemoryStream(bytes)){
            var bitmap=new System.Windows.Media.Imaging.BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth=size;
            bitmap.StreamSource=stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
    bool PreviewEnterpriseBrand(string company,string logo,string background){
        var dialog=new Window{FontFamily=NativeTypeface,FontSize=NativeBody,Owner=this,Title=SettingText("企业资料预览"),Width=600,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
        var body=new StackPanel{Margin=new Thickness(22)};
        dialog.Content=body;
        Func<DockPanel> brand=()=>{
            var bar=new DockPanel{Margin=new Thickness(12)};
            if(!String.IsNullOrWhiteSpace(logo))
                Add(bar,new Image{Source=BrandBitmap(Convert.FromBase64String(logo),96),Width=38,Height=38,
                    Margin=new Thickness(0,0,10,0)},Dock.Left);
            bar.Children.Add(EnterpriseLabel(company+" · "+EnterpriseAccountText("企业版"),SectionSize,true));
            return bar;
        };
        body.Children.Add(EnterpriseLabel(SettingText("登录前"),SectionSize,true));
        var login=new StackPanel();
        login.Children.Add(brand());
        var caption=EnterpriseLabel(EnterpriseAccountText("登录"),PageSize,true);caption.Margin=new Thickness(12);
        login.Children.Add(caption);
        var loginPreview=new Border{Child=login,Background=Ink("#eef5ff"),Margin=new Thickness(0,4,0,12)};
        if(!String.IsNullOrWhiteSpace(background))
            loginPreview.Background=new ImageBrush(BrandBitmap(Convert.FromBase64String(background),600)){Stretch=Stretch.UniformToFill};
        body.Children.Add(loginPreview);
        body.Children.Add(EnterpriseLabel(SettingText("登录后 · 工作区顶栏"),SectionSize,true));
        body.Children.Add(new Border{Child=brand(),Background=Ink("#eef5ff"),Margin=new Thickness(0,4,0,12)});
        var actions=new WrapPanel();
        var cancel=Btn(SettingText("返回修改"),()=>dialog.DialogResult=false);cancel.IsCancel=true;actions.Children.Add(cancel);
        var confirm=String.Format(SettingText("确认预览并下单 · {0} / 次"),Yuan(990));
        actions.Children.Add(EnterprisePrimary(confirm,()=>dialog.DialogResult=true));
        body.Children.Add(actions);
        return dialog.ShowDialog()==true;
    }
    void CompanyProfileSettings(StackPanel body,Action<Action> translate){
        var owner=account.id;
#if UNIFIED
        var member=account;
        int revision=enterprise.SessionRevision;
        Func<bool> current=()=>!UseUnifiedSettingsLayout||
            (enterprisePageSurface==body&&UnifiedBusinessActive()&&enterprise.SessionRevision==revision&&
             SameMember(account,member)&&HasUnifiedMember(member)&&member.role=="admin");
#endif
        var name=new TextBox{Text=account.company,Width=300,HorizontalAlignment=HorizontalAlignment.Left,
            MaxLength=100,Padding=new Thickness(8),Margin=new Thickness(4)};
        var row=new StackPanel{HorizontalAlignment=HorizontalAlignment.Left};
        var nameLabel=EnterpriseLabel("",BodySize);row.Children.Add(nameLabel);
        nameLabel.Margin=new Thickness(0,0,0,1);nameLabel.Foreground=Ink("#18324F");
        row.Children.Add(ProfileField(name,"请输入企业名称"));
        var note=EnterpriseLabel("");note.Margin=new Thickness(0,1,0,14);note.Foreground=Ink("#526B85");
        row.Children.Add(note);
        var save=CommandButton("",async()=>{
#if UNIFIED
            if(!current())return;
#endif
            string company=name.Text.Trim();
            if(company.Length==0){ShowLocalizedNotice(()=>SettingText("请填写公司名称。"));return;}
            var saved=await enterprise.Send(new{action="company_profile",company});
            if(!saved.saved||String.IsNullOrEmpty(saved.company))throw new InvalidDataException();
#if UNIFIED
            if(!current())return;
#endif
            var profile=await enterprise.Send(new{action="me"});
            if(account==null||account.id!=owner||profile.id!=owner)return;
#if UNIFIED
            if(UseUnifiedSettingsLayout){
                if(!current())return;
                if(profile.company!=saved.company)throw new InvalidDataException();
                ApplyUnifiedCompanyName(profile);
                name.Text=profile.company;
                RememberBrand(brandAccount);
                ShowLocalizedNotice(()=>SettingText("企业资料已保存。"));
                return;
            }
#endif
            account=profile;
            RememberBrand(brandAccount);
            await Conversations(activeChat);
            await EnterpriseSettings();
            ShowLocalizedNotice(()=>SettingText("企业资料已保存。"));
        },true);
        save.Template=EnterpriseButtonFace;save.Margin=new Thickness(0,14,0,0);
        row.Children.Add(save);
        translate(()=>{
            nameLabel.Text=enterpriseLanguageIndex==0?"企业名称":SettingText("公司名称");
            note.Text=enterpriseLanguageIndex==0?"保存后更新左上角的企业名称。企业名称属于基础服务，不收费。":"";
            note.Visibility=enterpriseLanguageIndex==0?Visibility.Visible:Visibility.Collapsed;
            save.Content=enterpriseLanguageIndex==0?"保存企业名称":SettingText("保存");
            System.Windows.Automation.AutomationProperties.SetName(name,nameLabel.Text);
        });
        body.Children.Add(row);
    }
    FrameworkElement AssistantIdentity(string nickname){
        if(!String.IsNullOrWhiteSpace(nickname)&&nickname!=DefaultAssistantName)
            return EnterpriseLabel(nickname,BodySize,true);
        using(var stream=typeof(Workspace).Assembly.GetManifestResourceStream("enterprise.login.brand")){
            var image=new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.StreamSource=stream;
            image.EndInit();
            var mark=new Image{Source=image,Height=43,MaxWidth=130,Stretch=Stretch.Uniform,Margin=new Thickness(8,0,0,0)};
            RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
            System.Windows.Automation.AutomationProperties.SetName(mark,DefaultAssistantName);
            return mark;
        }
    }
    void AddNicknameRate(StackPanel body,Action<Action> translate){
        var rate=EnterpriseLabel("");
        rate.Foreground=Ink("#526B85");
        rate.Margin=new Thickness(0,rate.Margin.Top,rate.Margin.Right,rate.Margin.Bottom);
        rate.TextWrapping=TextWrapping.Wrap;
        body.Children.Add(rate);
        translate(()=>{
#if UNIFIED
            rate.Text=WalletCopy("人民币 ¥9.90 / 次")+StyleUsdtReference(1)+
                (enterpriseLanguageIndex==0?"。付款确认后生效。":"");
#else
            rate.Text=enterpriseLanguageIndex==0?"人民币 ¥9.90 / 次。付款确认后生效。":Yuan(990);
#endif
        });
    }
    async Task NicknameSettings(StackPanel body,Action<Action> translate){
        var chat=activeChat;
#if UNIFIED
        var thread=unifiedSettingsThread;
        var member=account;
        int revision=enterprise.SessionRevision;
        if(UseUnifiedSettingsLayout)chat=thread==null?null:thread.Unified.Room;
        Func<bool> current=()=>!UseUnifiedSettingsLayout||
            (enterprisePageSurface==body&&currentSettingsSection=="nickname"&&
             UnifiedBusinessActive()&&enterprise.SessionRevision==revision&&SameMember(account,member)&&
             SameMember(member,enterprise.UnifiedMember)&&HasUnifiedMember(member)&&member.role=="admin"&&
             thread==unifiedSettingsThread&&thread==chatThread&&UnifiedChatAllowed(thread)&&
             thread.Unified.Org==member.org&&thread.Unified.Revision==member.grantRevision&&
             thread.Unified.Room==chat&&thread.Unified.Owner);
        if(!String.IsNullOrEmpty(chat)&&!current())throw new UnauthorizedAccessException();
#endif
        if(String.IsNullOrEmpty(chat)){
            AddNicknameRate(body,translate);
            var empty=EnterpriseLabel("",BodySize);
            translate(()=>empty.Text=SettingText("请先打开要修改 AI 昵称的对话。"));
            body.Children.Add(empty);
            return;
        }
        var conversation=await enterprise.Send(new{action="chat_open",chat,after=0});
        if(conversation.chat!=chat||conversation.external)throw new InvalidDataException();
#if UNIFIED
        if(!current())return;
        if(UseUnifiedSettingsLayout&&(conversation.memberIds==null||!conversation.memberIds.Contains(member.id)||
           (thread.Unified.RoomRevision!=null&&thread.Unified.RoomRevision!=conversation.roomRevision)))
            throw new UnauthorizedAccessException();
#endif
        var title=new StackPanel{Orientation=Orientation.Horizontal};
        var defaultName=EnterpriseLabel("");
        defaultName.VerticalAlignment=VerticalAlignment.Center;defaultName.Margin=new Thickness(0);
        defaultName.Foreground=Ink("#18324F");
        translate(()=>defaultName.Text=enterpriseLanguageIndex==0?"默认名称：":SettingText("AI 昵称"));
        title.Children.Add(defaultName);
        var defaultMark=AssistantIdentity(null);
        defaultMark.Margin=new Thickness(0);
        title.Children.Add(defaultMark);
        body.Children.Add(title);
        var name=new TextBox{Text=conversation.aiNickname??"",MaxLength=40,Width=300,
            Padding=new Thickness(8),Margin=new Thickness(4),HorizontalAlignment=HorizontalAlignment.Left};
        var nicknameLabel=EnterpriseLabel("");nicknameLabel.Margin=new Thickness(0,12,0,1);nicknameLabel.Foreground=Ink("#18324F");
        body.Children.Add(nicknameLabel);
        translate(()=>{
            nicknameLabel.Text=enterpriseLanguageIndex==0?"自定义昵称":SettingText("AI 昵称");
            System.Windows.Automation.AutomationProperties.SetName(name,SettingText("AI 昵称"));
        });
        body.Children.Add(ProfileField(name,"输入这个对话的 AI 昵称"));
        var previewTitle=EnterpriseLabel("",SectionSize,true);
        var previewArea=new StackPanel();
        previewArea.Children.Add(previewTitle);
        body.Children.Add(new Border{Child=previewArea,Padding=new Thickness(12),Width=480,MinHeight=167,HorizontalAlignment=HorizontalAlignment.Left,
            BorderBrush=Ink("#CFDEF0"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,1,0,0)});
        translate(()=>previewTitle.Text=enterpriseLanguageIndex==0?"修改效果预览":SettingText("昵称预览"));
        var preview=new StackPanel{Margin=new Thickness(0,1,0,0)};
        previewArea.Children.Add(preview);
        Action refresh=()=>{
            string value=String.IsNullOrWhiteSpace(name.Text)?DefaultAssistantName:name.Text.Trim();
            preview.Children.Clear();
            foreach(var context in new[]{EnterpriseAccountText("本对话 AI"),enterpriseLanguageIndex==0?"群聊里的点名":"@"}){
                var sample=new DockPanel{MinHeight=43,Margin=new Thickness(0,5,0,5)};
                var sampleName=EnterpriseLabel(context);sampleName.Foreground=Ink("#526B85");sampleName.VerticalAlignment=VerticalAlignment.Center;
                bool groupSample=context=="群聊里的点名";
                sampleName.Width=groupSample?109:104;Add(sample,sampleName,Dock.Left);
                if(groupSample){
                    var at=EnterpriseLabel("@",BodySize,true);at.Margin=new Thickness(2,0,0,0);
                    at.VerticalAlignment=VerticalAlignment.Center;Add(sample,at,Dock.Left);
                }
                var identity=AssistantIdentity(value);
                identity.VerticalAlignment=VerticalAlignment.Center;
                identity.HorizontalAlignment=HorizontalAlignment.Left;
                if(identity is TextBlock)((TextBlock)identity).TextWrapping=TextWrapping.Wrap;
                if(identity is Image)identity.Margin=new Thickness(groupSample?3:6,0,0,0);
                sample.Children.Add(identity);
                preview.Children.Add(sample);
            }
        };
        name.TextChanged+=(s,e)=>refresh();
        translate(refresh);
        string previous=null,request=null;
        var checkout=CommandButton("",async()=>{
#if UNIFIED
            if(!current())return;
#endif
            string value=name.Text.Trim();
            if(value.Length==0||value.Contains("@")){ShowLocalizedNotice(()=>SettingText("请输入有效昵称。"));return;}
            if(value!=previous){previous=value;request=Guid.NewGuid().ToString("N");}
            var order=await enterprise.Send(new{action="brand_order",kind="nickname",value,chat,request_id=request});
#if UNIFIED
            if(!current())return;
#endif
            await ShowBrandPayment(order,"nickname");
        },true);
        AddNicknameRate(body,translate);
        translate(()=>{
            checkout.Content=enterpriseLanguageIndex==0?"确认预览并查看报价":String.Format(SettingText("确认预览并下单 · {0} / 次"),Yuan(990));
        });
        checkout.Template=InviteMemberFace;
        checkout.IsEnabled=!String.IsNullOrWhiteSpace(name.Text);
        name.TextChanged+=(sender,args)=>checkout.IsEnabled=!String.IsNullOrWhiteSpace(name.Text);
        checkout.Margin=new Thickness(0,10,0,12);
        body.Children.Add(checkout);
    }
    static readonly ControlTemplate EnterpriseFileFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='#B9CCE3' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='6'>
  <DockPanel VerticalAlignment='Center'>
   <Border DockPanel.Dock='Left' SnapsToDevicePixels='True' CornerRadius='2' BorderThickness='1' BorderBrush='#767676' Background='#EFEFEF' Padding='7,0' Height='23'>
    <TextBlock Text='选择文件' VerticalAlignment='Center' Foreground='#101922'/>
   </Border>
   <TextBlock Text='{TemplateBinding Tag}' Foreground='#18324F' Margin='4,0,0,0' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
  </DockPanel>
 </Border>
</ControlTemplate>");
    async Task BrandSettings(StackPanel body,Action<Action> translate){
        var slogan=new TextBox{Text=account.slogan??"",Width=300,MaxLength=100,Padding=new Thickness(7),
            Margin=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center};
        var welcome=new WrapPanel();
        var sloganLabel=EnterpriseLabel("",BodySize);
        var sloganHelp=EnterpriseLabel("",BodySize);
        translate(()=>{
            sloganLabel.Text=SettingText("登录页宣传语");
            System.Windows.Automation.AutomationProperties.SetName(slogan,sloganLabel.Text);
            sloganHelp.Text=SettingText("留空时显示企业名称＋携手AI一起共享未来。");
        });
        welcome.Children.Add(sloganLabel);
        welcome.Children.Add(slogan);
        welcome.Children.Add(sloganHelp);
        foreach(FrameworkElement part in welcome.Children)part.VerticalAlignment=VerticalAlignment.Center;
        var brandCards=new Grid{Margin=new Thickness(0,12,0,12),MinHeight=122};
        brandCards.ColumnDefinitions.Add(new ColumnDefinition());brandCards.ColumnDefinitions.Add(new ColumnDefinition());
        var brandIntro=EnterpriseLabel("");brandIntro.Margin=new Thickness(0,2,0,6);brandIntro.Foreground=Ink("#18324F");
        translate(()=>brandIntro.Text=enterpriseLanguageIndex==0?"按项更换，使用企业自己提供的图片。":SettingText("个性化服务"));
        body.Children.Add(brandIntro);
        body.Children.Add(brandCards);
        var logoCard=ServicePath(brandCards,0);var backgroundCard=ServicePath(brandCards,1);
        var row=new WrapPanel();
        var changes=new System.Collections.Generic.Dictionary<string,string>();
        var previewPanel=new StackPanel();
        previewPanel.Children.Add(EnterpriseLabel("修改效果预览",SectionSize,true));
        var previews=new Grid{Margin=new Thickness(4,10,4,11)};
        previews.ColumnDefinitions.Add(new ColumnDefinition());previews.ColumnDefinitions.Add(new ColumnDefinition());
        var loginTile=ServicePath(previews,0);var topTile=ServicePath(previews,1);
        var loginPreview=Btn("登录页预览",()=>{});
        loginPreview.Template=EnterpriseButtonFace;loginPreview.BorderThickness=new Thickness(0);
        loginPreview.Padding=new Thickness(0);loginPreview.MinHeight=loginPreview.Height=17;
        loginPreview.Foreground=Ink("#18324F");loginPreview.Background=Brushes.Transparent;
        loginTile.Children.Add(loginPreview);
        topTile.Children.Add(EnterpriseLabel("工作区顶栏预览"));
        var logoPreview=new Image{MaxWidth=90,MaxHeight=46,HorizontalAlignment=HorizontalAlignment.Left};
        var backgroundPreview=new Image{MaxHeight=78,HorizontalAlignment=HorizontalAlignment.Left};
        loginTile.Children.Add(backgroundPreview);topTile.Children.Add(logoPreview);
        previewPanel.Children.Add(previews);
        var selection=EnterpriseLabel("当前未选更换项。");selection.Margin=new Thickness(4,4,4,12);
        selection.Foreground=Ink("#18324F");previewPanel.Children.Add(selection);
        selection.TextWrapping=TextWrapping.Wrap;
        Action refreshSelection=()=>{
            if(changes.Count==0)return;
#if UNIFIED
            var selectedCount=WalletCopy("已选 {0} 项",changes.Count);
#else
            var selectedCount=String.Format(CashierText("已选择 {0} 项品牌样式更换。"),changes.Count);
#endif
            selection.Text=selectedCount+" · "+Yuan(990*changes.Count)+StyleUsdtReference(changes.Count);
        };
        translate(refreshSelection);
        var confirmBrand=EnterprisePrimary("确认更换",()=>{});
        // The approved empty-selection state keeps the primary fill while the action remains disabled.
        confirmBrand.IsEnabled=false;
        confirmBrand.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border CornerRadius='6' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
  <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
 </Border>
</ControlTemplate>");
        previewPanel.Children.Add(confirmBrand);
        var previewFrame=new Border{Child=previewPanel,Padding=new Thickness(12),MinHeight=209,BorderBrush=Ink("#C9DEFF"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,1,0,14)};
        body.Children.Add(previewFrame);
        foreach(string key in new[]{"logo","background"}){
            bool logo=key=="logo";
            var choose=Btn("",()=>{});
            var fileRow=new DockPanel{Margin=new Thickness(4,2,4,3)};
            var fileLabel=EnterpriseLabel(logo?"上传企业 Logo":"上传登录背景图");
            fileLabel.Margin=new Thickness(0);fileLabel.VerticalAlignment=VerticalAlignment.Center;fileLabel.Foreground=Ink("#18324F");
            Add(fileRow,fileLabel,Dock.Left);fileRow.Children.Add(choose);
            fileRow.SizeChanged+=(sender,args)=>{
                // Let the label occupy its own line only when the picker would truncate its empty state.
                DockPanel.SetDock(fileLabel,args.NewSize.Width<fileLabel.DesiredSize.Width+171?Dock.Top:Dock.Left);
            };
            string chosenName=null;
            Action refreshUpload=()=>{
                string text=SettingText(changes.ContainsKey(key)?
                    (logo?"已选择 Logo":"已选择背景图"):(logo?"上传 Logo":"上传登录背景图"));
                choose.Content=text;
                bool local=enterpriseLanguageIndex==0;
                fileLabel.Visibility=local?Visibility.Visible:Visibility.Collapsed;
                choose.Template=local?EnterpriseFileFace:EnterpriseButtonFace;
                choose.HorizontalAlignment=HorizontalAlignment.Stretch;
                choose.Padding=choose.Margin=new Thickness(0);
                choose.BorderThickness=new Thickness(local?0:1);choose.Background=local?Brushes.Transparent:Brushes.White;
                choose.MinHeight=choose.Height=local?23:32;
                choose.Tag=chosenName??"未选择任何文件";
                System.Windows.Automation.AutomationProperties.SetName(choose,text);
            };
            translate(refreshUpload);
            choose.Click+=(sender,args)=>{
                var picker=new Microsoft.Win32.OpenFileDialog{Filter=SettingText("图片")+"|*.png;*.jpg;*.jpeg"};
                if(picker.ShowDialog(this)!=true)return;
                try{
                    if(new FileInfo(picker.FileName).Length>8388608)throw new InvalidDataException();
                    var bitmap=BrandBitmap(File.ReadAllBytes(picker.FileName),logo?96:1440);
                    if(bitmap.PixelHeight>(logo?96:1800))throw new InvalidDataException();
                    System.Windows.Media.Imaging.BitmapEncoder encoder;
                    if(logo)encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                    else encoder=new System.Windows.Media.Imaging.JpegBitmapEncoder{QualityLevel=80};
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using(var output=new MemoryStream()){
                        encoder.Save(output);
                        var value=Convert.ToBase64String(output.ToArray());
                        if(value.Length>(logo?60000:950000))throw new InvalidDataException();
                        changes[key]=value;chosenName=System.IO.Path.GetFileName(picker.FileName);
                        confirmBrand.Template=EnterpriseButtonFace;confirmBrand.IsEnabled=true;
                        if(logo)logoPreview.Source=bitmap;else backgroundPreview.Source=bitmap;
                        refreshSelection();
                    }
                    refreshUpload();
                }catch(Exception){ShowLocalizedNotice(()=>SettingText("请选择 8 MB 以内的有效图片，Logo 建议使用正方形。"));}
            };
            (logo?logoCard:backgroundCard).Children.Add(fileRow);
        }
        var requests=new Dictionary<string,string>();
        var brandLogo=EnterpriseLabel("",SectionSize,true);
        translate(()=>brandLogo.Text=(enterpriseLanguageIndex==0?"更换 Logo\n¥9.90 / 次":String.Format(SettingText("更换 Logo · {0} / 次"),Yuan(990)))+StyleUsdtReference(1));
        logoCard.Children.Insert(0,brandLogo);
        var brandBackdrop=EnterpriseLabel("",SectionSize,true);
        foreach(var caption in new[]{brandLogo,brandBackdrop}){
            caption.TextWrapping=TextWrapping.Wrap;
            caption.LineHeight=31;caption.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            caption.Margin=new Thickness(4,-5,4,9);
        }
        translate(()=>brandBackdrop.Text=(enterpriseLanguageIndex==0?"更换登录背景\n¥9.90 / 次":String.Format(SettingText("更换登录背景 · {0} / 次"),Yuan(990)))+StyleUsdtReference(1));
        backgroundCard.Children.Insert(0,brandBackdrop);
        confirmBrand.Click+=(sender,args)=>{
            if(changes.Count==0||account==null||account.role!="admin")return;
            var kind=changes.Count==2?"bundle":changes.Keys.First();
            PresentServiceWallet(WalletEntry.Purchase,"brand_"+kind,990,null,"",styles:new Dictionary<string,string>(changes),styleRequests:requests);
        };
        var saveSlogan=CommandButton("",async()=>{
            await enterprise.Send(new{action="update_brand",company=account.company,slogan=slogan.Text.Trim()});
            account=await enterprise.Send(new{action="me"});
            RememberBrand(brandAccount);
            await Conversations(activeChat);
            await EnterpriseSettings();
            ShowLocalizedNotice(()=>SettingText("企业资料已保存。"));
        },true);
        translate(()=>saveSlogan.Content=SettingText("保存宣传语"));
        row.Children.Add(saveSlogan);
        translate(()=>loginPreview.ToolTip=SettingText("登录页宣传语"));
        welcome.Visibility=row.Visibility=Visibility.Collapsed;
        previewPanel.Children.Add(welcome);previewPanel.Children.Add(row);
        loginPreview.Click+=(s,a)=>{
            bool open=welcome.Visibility!=Visibility.Visible;
            welcome.Visibility=row.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            if(open)slogan.Focus();
        };
        var historyBody=new StackPanel();
        var historyFrame=new Border{Child=historyBody,Padding=new Thickness(16),BorderThickness=new Thickness(1),
            BorderBrush=Ink("#C9DEFF"),CornerRadius=new CornerRadius(10)};
        body.Children.Add(historyFrame);
        var purchasedHeading=EnterpriseLabel("",SectionSize,true);
        purchasedHeading.Margin=new Thickness(0,0,0,10);historyBody.Children.Add(purchasedHeading);
        translate(()=>purchasedHeading.Text=enterpriseLanguageIndex==0?"已购样式 · 免费回退":SettingText("已购样式"));
        var member=account;
        var revision=enterprise.SessionRevision;
        Func<bool> historyCurrent=()=>enterprisePageSurface==body&&currentSettingsSection=="brand"&&
            enterprise.SessionRevision==revision&&member!=null&&member==account&&member.role=="admin";
        EnterpriseClient.Item history=null;
#if UNIFIED
        var owner=session;
        bool historyDenied=false;
        try{
            history=await enterprise.Send(new{action="brand_history"});
        }catch(UnauthorizedAccessException){
            historyDenied=true;
        }
        if(historyDenied){
            // Recheck membership just like the general enterprise denial handler.
            await RefreshUnifiedIdentities(owner);
            if(owner!=null&&owner==session&&historyCurrent()&&HasUnifiedMember(member)){
                Func<string> reason=()=>SettingText("已购样式")+" · "+EnterpriseAccountText("暂时无法读取此页数据，请重试。");
                var denied=EnterpriseLabel("");
                translate(()=>denied.Text=reason());
                historyBody.Children.Add(denied);
                ShowLocalizedNotice(reason);
            }
            return;
        }
#else
        history=await enterprise.Send(new{action="brand_history"});
#endif
        if(!historyCurrent())return;
        if(history==null||history.items==null){
            var missing=EnterpriseLabel("");
            translate(()=>missing.Text=SettingText("已购样式")+" · "+EnterpriseAccountText("暂时无法读取此页数据，请重试。"));
            historyBody.Children.Add(missing);
            return;
        }
        Action<bool,FrameworkElement[]> addStyleRow=(header,cells)=>{
            var tableRow=new Grid{MinHeight=header?36:52,Background=header?Ink("#EDF4FD"):Brushes.White};
            foreach(var part in new[]{46,20,34})tableRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(part,GridUnitType.Star)});
            for(int n=0;n<cells.Length;n++){
                var cell=cells[n];Grid.SetColumn(cell,n);cell.Margin=new Thickness(8,0,8,0);
                cell.VerticalAlignment=VerticalAlignment.Center;
                if(cell is TextBlock)((TextBlock)cell).Foreground=Ink("#18324F");
                tableRow.Children.Add(cell);
            }
            historyBody.Children.Add(new Border{Child=tableRow,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ink("#E1E9F3"),SnapsToDevicePixels=true});
        };
        addStyleRow(true,new FrameworkElement[]{EnterpriseLabel("样式",BodySize,true),EnterpriseLabel("状态",BodySize,true),EnterpriseLabel("操作",BodySize,true)});
        foreach(var item in history.items){
            var restore=CommandButton("",async()=>{
                if(!historyCurrent())return;
                var result=await enterprise.Send(new{action="brand_restore",reference=item.reference});
                if(!historyCurrent())return;
                if(!result.saved||result.reference!=item.reference)throw new InvalidDataException();
                var updated=await enterprise.Send(new{action="me"});
                if(!historyCurrent())return;
                account=updated;
                RememberBrand(brandAccount);
                await Conversations(activeChat);
                await EnterpriseSettings();
                ShowLocalizedNotice(()=>SettingText("已恢复购买过的样式。"));
            });
            translate(()=>restore.Content=String.Format(SettingText("{0} · {1} · 免费恢复"),
                item.kind=="logo"?"Logo":SettingText("登录背景"),ServiceDate(item.occurred)));
            var record=EnterpriseLabel((item.kind=="logo"?"企业 Logo":"登录背景")+" · "+ServiceDate(item.occurred));
            translate(()=>{if(enterpriseLanguageIndex==0)restore.Content="免费恢复";});
            restore.Height=restore.MinHeight=32;restore.Foreground=Ink("#18324F");restore.BorderBrush=Ink("#B9CCE3");
            addStyleRow(false,new FrameworkElement[]{record,EnterpriseLabel("已购买"),restore});
        }
    }
    static bool IsBrandService(string service){
        return service=="brand_bundle"||service=="brand_logo"||service=="brand_background"||service=="brand_nickname";
    }
    async Task ShowBrandPayment(EnterpriseClient.Item order,string kind){
        if(account==null||account.role!="admin"||order==null||!IsBrandService(order.service)||
           order.service!="brand_"+kind||String.IsNullOrWhiteSpace(order.reference)||
           String.IsNullOrWhiteSpace(order.subject)||order.price!=990)
            throw new InvalidDataException("ORDER_NOT_CONFIRMED");
        await ServiceCheckout(order,null);
    }
    async Task FinishWalletPayment(string service,Func<bool> active){
        if(!active())return;
        if(!IsBrandService(service)){
            await EnterpriseServices(service=="seat_add"||service=="enterprise_plan"?"maintenance":service);
            return;
        }
        var owner=account.id;
        var profile=await enterprise.Send(new{action="me"});
        if(!active()||profile.id!=owner||profile.role!="admin")return;
        account=profile;
        RememberBrand(brandAccount);
        if(service!="brand_nickname")currentSettingsSection="brand";
        await Conversations(activeChat);
        await EnterpriseSettings();
        ShowLocalizedNotice(()=>SettingText("付款已确认，个性化设置已更新。"));
    }
    bool managementExpanded=true;
    readonly Dictionary<Control,string> managementLocaleControls=new Dictionary<Control,string>();
    void TrackManagementLocale(Control control,string key){
        managementLocaleControls.Add(control,key);
        RefreshManagementControl(control,key);
        control.Unloaded+=(s,e)=>managementLocaleControls.Remove(control);
    }
    void RefreshManagementControl(Control control,string key){
        string label=InvitationText(key);
        System.Windows.Automation.AutomationProperties.SetName(control,label);
        if(control is Button)control.ToolTip=label;
    }
    static readonly string[] defaultManagementSections={"综合管理","财务管理","采购管理","销售管理"};
    static readonly string[] managementPrompts={
        "你们主要做生产、销售还是贸易？眼下最想理顺哪项管理工作？",
        "你现在怎么核对收支和回款？哪一块最需要帮忙？",
        "你们从提出采购需求到验收付款是怎么走的？哪一步最容易卡住？",
        "你们从跟进客户到签单回款是怎么走的？哪一步最需要帮忙？"
    };
    string ManagementSectionTitle(EnterpriseClient.Item[] sections,EnterpriseClient.Item section){
        if(section==null)return null;
        // The sections endpoint returns the seeded slots first in insertion order.
        // Localize only an unchanged name in its original slot, never a custom title.
        int slot=Array.IndexOf(sections,section);
        return slot>=0&&slot<defaultManagementSections.Length&&section.title==defaultManagementSections[slot]?
            EnterpriseNavigationText(defaultManagementSections[slot]):section.title;
    }
    EnterpriseClient.Item ManagementNavigation(StackPanel left,EnterpriseClient.Item[] sections,string target){
        sections=sections??new EnterpriseClient.Item[0];
        if(sections.Length==0&&account.role!="admin")return null;
        var selected=Array.Find(sections,x=>target!=null&&x.chat==target);
        managementExpanded=managementExpanded||selected!=null;
        var list=new StackPanel{Margin=new Thickness(0)};
        var toggle=Btn("企业管理",()=>{});
        toggle.Tag="企业管理";
        Action expand=()=>{
            list.Visibility=managementExpanded?Visibility.Visible:Visibility.Collapsed;
            toggle.Content=EnterpriseNavigationText("企业管理");
        };
        toggle.Click+=(s,e)=>{managementExpanded=!managementExpanded;expand();};
        expand();
        left.Children.Add(toggle);
        left.Children.Add(list);
        foreach(var item in sections){
            var section=item;
            var line=new Grid();
            var open=Quiet(CommandButton(section.title,async()=>{
                if(section.localOnly){
#if UNIFIED
                    await OpenLocalManagement(section);
#endif
                    return;
                }
                var room=await enterprise.Send(new{action="section_open",section=section.id});
                if(room.localOnly||String.IsNullOrEmpty(room.chat))throw new UnauthorizedAccessException();
                await Conversations(room.chat);
            }),selected==section);
            open.Tag=section.localOnly?"local-section:"+section.id:"conversation:"+section.chat;
            navigationItems.Add(open);
            open.Padding=new Thickness(selected==section?22:24,5,32,5);
            var label=BindDesktopCopy(new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=145},
                TextBlock.TextProperty,()=>ManagementSectionTitle(sections,section));
            open.Content=label;
            BindDesktopCopy(open,ToolTipProperty,()=>ManagementSectionTitle(sections,section));
            BindDesktopCopy(open,System.Windows.Automation.AutomationProperties.NameProperty,()=>ManagementSectionTitle(sections,section));
            line.Children.Add(open);
            list.Children.Add(line);
            if(account.role!="admin"||section.localOnly)continue;
            var more=ComposerIcon("\uE712","");
            TrackManagementLocale(more,"板块操作");
            more.Width=30;more.Height=28;
            more.HorizontalAlignment=HorizontalAlignment.Right;
            more.Margin=new Thickness(0,0,8,0);
            more.Opacity=0;
            line.MouseEnter+=(s,e)=>more.Opacity=1;
            line.MouseLeave+=(s,e)=>more.Opacity=line.IsKeyboardFocusWithin?1:0;
            line.IsKeyboardFocusWithinChanged+=(s,e)=>more.Opacity=line.IsKeyboardFocusWithin||line.IsMouseOver?1:0;
            var menu=new ContextMenu();
            var rename=new MenuItem{Header=InvitationText("重命名")};
            menu.Opened+=(s,e)=>rename.Header=InvitationText("重命名");
            rename.Click+=(s,e)=>EditSection(line,section);
            menu.Items.Add(rename);
            open.ContextMenu=menu;
            more.Click+=(s,e)=>{menu.PlacementTarget=more;menu.IsOpen=true;};
            open.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.F2)EditSection(line,section);};
            line.Children.Add(more);
        }
        if(account.role=="admin"&&!sections.Any(x=>x.localOnly)){
            var line=new Grid();
            var add=ComposerIcon("\uE710","");
            TrackManagementLocale(add,"添加板块");
            add.HorizontalAlignment=HorizontalAlignment.Right;
            add.Width=28;add.Height=28;add.Margin=new Thickness(0);
            add.Opacity=0;
            line.MouseEnter+=(s,e)=>add.Opacity=1;
            line.MouseLeave+=(s,e)=>add.Opacity=add.IsKeyboardFocusWithin?1:0;
            add.IsKeyboardFocusWithinChanged+=(s,e)=>add.Opacity=add.IsKeyboardFocusWithin||line.IsMouseOver?1:0;
            add.Click+=(s,e)=>{
                var edit=new Grid();list.Children.Add(edit);EditSection(edit,null);
            };
            var position=left.Children.IndexOf(toggle);
            left.Children.Remove(toggle);
            line.Children.Add(toggle);line.Children.Add(add);
            left.Children.Insert(position,line);
            navigationItems.Add(Quiet(toggle));toggle.Margin=new Thickness(6,4,6,0);
        }
        return selected;
    }
    void EditSection(Grid line,EnterpriseClient.Item section){
        if(section!=null&&section.localOnly)return;
        if(line.Children.Count>0&&line.Children[line.Children.Count-1] is TextBox)return;
        var input=new TextBox{Text=section==null?"":section.title,MaxLength=24,Margin=new Thickness(6,1,6,1),
            Padding=new Thickness(8,5,8,5),MaxWidth=210,Background=System.Windows.Media.Brushes.White};
        TrackManagementLocale(input,section==null?"新增板块名称":"重命名板块");
        bool saving=false;
        input.LostKeyboardFocus+=(s,e)=>{if(!saving)line.Children.Remove(input);};
        input.KeyDown+=async(s,e)=>{
            if(e.Key==System.Windows.Input.Key.Escape){line.Children.Remove(input);e.Handled=true;return;}
            if(e.Key!=System.Windows.Input.Key.Enter||saving)return;
            e.Handled=true;
            string title=input.Text.Trim();
            if(title.Length==0){ShowLocalizedNotice(()=>InvitationText("请输入板块名称。"));return;}
            if(section!=null&&title==section.title){line.Children.Remove(input);return;}
            saving=true;input.IsReadOnly=true;
            try{
                if(section==null)await enterprise.Send(new{action="section_add",title});
                else await enterprise.Send(new{action="section_rename",section=section.id,title});
                await Conversations(activeChat);
            }catch(Exception){
                saving=false;input.IsReadOnly=false;
                ShowLocalizedNotice(()=>InvitationText("保存失败，请检查名称是否重复或权限是否有效。"));
            }
        };
        line.Children.Add(input);
        input.Dispatcher.BeginInvoke(new Action(()=>{input.Focus();input.SelectAll();}));
    }
    Task ForgotPassword(string login){
        var form=new StackPanel();
        var card=new Border{MaxWidth=366,Margin=new Thickness(16),Padding=new Thickness(27),
            CornerRadius=new CornerRadius(15),Background=Brushes.White,BorderBrush=Ink("#d7e2f0"),
            BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center,Child=form};
        var notice=EnterpriseLabel("",BodySize);
        string email=(login??"").Trim(),ticket=null,noticeKey="";
        var translations=new List<Action>();
        Action<string> showNotice=key=>{
            noticeKey=key;
            notice.Text=EnterpriseAccountText(key);
        };
        Action<Action> translate=update=>{translations.Add(update);update();};
        Action<string,Control> fieldLabel=(key,input)=>{
            var label=EnterpriseLabel("",BodySize);label.Margin=new Thickness(0);label.Foreground=Ink("#18324F");
            form.Children.Add(label);
            input.Padding=new Thickness(9,4,9,4);input.VerticalContentAlignment=VerticalAlignment.Center;
            var box=LoginField(input);
            if(key=="邮箱"||key=="六位验证码"){
                var emailField=(TextBox)input;
                var tip=EnterpriseLabel("");
                tip.IsHitTestVisible=false;tip.VerticalAlignment=VerticalAlignment.Center;tip.Margin=new Thickness(input.Padding.Left,0,0,0);
                tip.Foreground=Ink("#758299");
                Action update=()=>tip.Visibility=String.IsNullOrEmpty(emailField.Text)?Visibility.Visible:Visibility.Collapsed;
                emailField.TextChanged+=(s,e)=>update();update();
                translate(()=>tip.Text=enterpriseLanguageIndex==0?(key=="邮箱"?"输入注册邮箱":"输入六位验证码"):EnterpriseAccountText(key));
                box.Child=null;box.Child=new Grid{Children={input,tip}};
            }
            form.Children.Add(box);
            translate(()=>{
                label.Text=enterpriseLanguageIndex!=0?EnterpriseAccountText(key):key=="邮箱"?"注册邮箱":
                    key=="六位验证码"?"邮箱验证码":key.StartsWith("新密码")?"新密码":EnterpriseAccountText(key);
                System.Windows.Automation.AutomationProperties.SetName(input,label.Text);
            });
        };
        Action<string,Func<Task>,bool> addButton=(key,action,primary)=>{
            var button=CommandButton("",action,primary);
            button.Template=EnterpriseButtonFace;button.Padding=new Thickness(primary?13:12,4,primary?13:12,4);
            button.MinHeight=32;button.Height=32;button.MinWidth=0;button.Margin=new Thickness(0,primary?0:12,0,0);
            if(primary&&key=="返回")button.Margin=new Thickness(0,-2,0,0);
            if(!primary){button.BorderBrush=Ink("#B9CCE3");button.Foreground=Ink("#18324F");}
            translate(()=>button.Content=enterpriseLanguageIndex!=0?EnterpriseAccountText(key):
                key=="发送验证码"?"继续，获取验证码":key=="返回"?"返回登录":
                key=="验证邮箱"?"验证并继续":key=="重设密码"?"确认重设":EnterpriseAccountText(key));
            form.Children.Add(button);
        };
        Action start=null,verify=null,complete=null;
        Action<string> layout=heading=>{
            card.Margin=heading=="重设密码"?new Thickness(16,16,16,18):new Thickness(16);
            form.ToolTip=null;form.Children.Clear();
            translations.Clear();
            var badge=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,14)};
            var mark=AssistantIdentity(null);mark.Height=74;mark.Width=148;mark.MaxWidth=148;mark.Margin=new Thickness(0);
            RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
            badge.Children.Add(mark);
            var edition=EnterpriseLabel("",SectionSize,true);
            edition.VerticalAlignment=VerticalAlignment.Center;edition.Margin=new Thickness(12,0,0,0);
            badge.Children.Add(edition);form.Children.Add(badge);
            translate(()=>edition.Text=EnterpriseAccountText("企业版"));
            var bar=new DockPanel();
            var title=EnterpriseLabel("",PageSize,true);title.Margin=new Thickness(0,0,0,16);
            form.Children.Add(bar);
            enterprisePageLocaleRefresh=()=>{
                title.Text=EnterpriseAccountText(heading);
                notice.Text=EnterpriseAccountText(noticeKey);
                foreach(var update in translations)update();
            };
            bar.Children.Add(title);
            enterprisePageLocaleRefresh();
        };
        Action footer=()=>{
            notice.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Text"){Source=notice,Converter=new NoticeVisibility()});
            form.Children.Add(notice);
            addButton("返回",()=>{
                ticket=null;LoginForm(false);return Task.CompletedTask;
            },false);
        };
        start=()=>{
            showNotice("");
            layout("忘记密码");
            var input=new TextBox{Text=email,Padding=new Thickness(10),MaxLength=254};
            fieldLabel("邮箱",input);
            addButton("发送验证码",async()=>{
                email=input.Text.Trim();
                await enterprise.RequestResetCode(email);
                verify();
            },true);
            footer();
        };
        verify=()=>{
            layout("验证邮箱");
            showNotice("");
            if(!String.IsNullOrEmpty(email))form.ToolTip=email;
            var input=new TextBox{Padding=new Thickness(10),MaxLength=6};
            fieldLabel("六位验证码",input);
            addButton("验证邮箱",async()=>{
                try{
                    if(!System.Text.RegularExpressions.Regex.IsMatch(input.Text,@"\A[0-9]{6}\z"))
                        throw new UnauthorizedAccessException();
                    ticket=(await enterprise.VerifyResetCode(email,input.Text)).ticket;
                    input.Clear();
                    complete();
                }catch(UnauthorizedAccessException){
                    showNotice("验证码无效或已过期。");
                }
            },true);
            form.Children.Add(notice);
            addButton(enterpriseLanguageIndex==0?"返回修改邮箱":"返回",()=>{ticket=null;start();return Task.CompletedTask;},false);
        };
        complete=()=>{
            layout("重设密码");
            showNotice("");
            var password=new PasswordBox{MaxLength=128,Padding=new Thickness(10)};
            var confirm=new PasswordBox{MaxLength=128,Padding=new Thickness(10)};
            fieldLabel("新密码 · 至少 12 个字符",password);
            fieldLabel("确认新密码",confirm);
            addButton("重设密码",async()=>{
                if(password.Password.Length<12||password.Password!=confirm.Password){
                    showNotice("请确认两次输入的密码一致。");
                    return;
                }
                try{
                    await enterprise.CompleteReset(ticket,password.Password);
                    ticket=null;
                    layout(enterpriseLanguageIndex==0?"密码重设完成":"密码已更新，请重新登录。");
                    card.Margin=new Thickness(16,15,16,17);
                    addButton("返回",()=>{LoginForm(false);return Task.CompletedTask;},true);
                }catch(UnauthorizedAccessException){
                    ticket=null;start();
                    showNotice("验证码无效或已过期。");
                }finally{password.Clear();confirm.Clear();}
            },true);
            form.Children.Add(notice);
        };
        loginFooter(true);
        enterpriseLayout.Children.Clear();
        enterpriseLayout.Children.Add(new LoginViewport{
            Content=card,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Stretch,
            VerticalContentAlignment=VerticalAlignment.Center,CanContentScroll=false,Padding=new Thickness(0),
            BorderThickness=new Thickness(0),PanningMode=PanningMode.VerticalOnly
        });
        enterprisePageLocaleRefresh=null;
        start();
        return Task.CompletedTask;
    }
    void ShowLoginHelp(){
        loginFooter(true);
        var form=new StackPanel();
        var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,14)};
        var mark=AssistantIdentity(null);
        mark.Height=74;mark.Width=148;mark.MaxWidth=148;mark.Margin=new Thickness(0);
        RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
        brand.Children.Add(mark);
        var edition=EnterpriseLabel(EnterpriseAccountText("企业版"),SectionSize,true);
        edition.VerticalAlignment=VerticalAlignment.Center;edition.Margin=new Thickness(12,0,0,0);
        brand.Children.Add(edition);form.Children.Add(brand);
        var supportHeading=EnterpriseLabel(EnterpriseAccountText("紧急求助"),PageSize,true);
        supportHeading.Margin=new Thickness(0,1,0,10);form.Children.Add(supportHeading);
        var supportIntro=EnterpriseLabel(EnterpriseAccountText("登录受阻或客户端不可用时，可在这里留言。"));
        supportIntro.Foreground=Ink("#294C75");supportIntro.Margin=new Thickness(0,2,0,4);
        form.Children.Add(new Border{Child=supportIntro,Background=Ink("#EDF5FF"),BorderBrush=Ink("#2469C5"),
            BorderThickness=new Thickness(3,0,0,0),CornerRadius=new CornerRadius(4),
            Padding=new Thickness(12,10,12,10),Margin=new Thickness(0,4,0,8)});
        enterpriseLayout.Children.Clear();
        var card=new Border{MaxWidth=366,Padding=new Thickness(27),CornerRadius=new CornerRadius(15),
            Background=Brushes.White,BorderBrush=Ink("#d7e2f0"),BorderThickness=new Thickness(1),
            VerticalAlignment=VerticalAlignment.Center,Child=form,Margin=new Thickness(0,0,0,2)};
        enterpriseLayout.Children.Add(new LoginViewport{Content=card,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalContentAlignment=VerticalAlignment.Center,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,PanningMode=PanningMode.VerticalOnly});
        enterprisePageLocaleRefresh=null;
        AddUrgentHelp(form,true);
    }
    void AddUrgentHelp(StackPanel form,bool outside,Action returnToLogin=null,Func<string,string,Task<string>> signedSubmit=null){
        var type=new ComboBox{Template=EnterpriseLanguageFace,Height=38,Width=300,HorizontalAlignment=HorizontalAlignment.Left,
            Background=Brushes.White,BorderBrush=Ink("#B9CCE3"),
            Items={EnterpriseAccountText("无法登录"),EnterpriseAccountText("客户端不可用"),EnterpriseAccountText("其他紧急问题")},SelectedIndex=0,Margin=new Thickness(0,0,0,8)};
        if(outside){
            var typeLabel=EnterpriseLabel(EnterpriseAccountText("故障类型"));typeLabel.Margin=new Thickness(0,3,0,5);typeLabel.Foreground=Ink("#18324F");
            System.Windows.Automation.AutomationProperties.SetName(type,typeLabel.Text);
            form.Children.Add(typeLabel);form.Children.Add(type);
        }
        var problemLabel=EnterpriseLabel(EnterpriseAccountText("故障说明"));
        problemLabel.Margin=outside?new Thickness(0,4,0,5):new Thickness(0,0,0,5);
        problemLabel.Foreground=Ink("#18324F");form.Children.Add(problemLabel);
        var input=new TextBox{MaxLength=900,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=68,MaxHeight=120,Padding=new Thickness(8)};
        System.Windows.Automation.AutomationProperties.SetName(input,SettingText("填写问题描述"));
        var description=LoginField(input);input.MinHeight=50;input.Height=50;
        description.Child=null;
        var compose=new Grid();compose.Children.Add(input);
        var grip=new System.Windows.Controls.Primitives.Thumb{Width=12,Height=12,Margin=new Thickness(0,0,2,2),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Cursor=System.Windows.Input.Cursors.SizeNS};
        grip.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'><Grid Background='Transparent'><Path Stroke='#767676' StrokeThickness='0.9' Data='M3.5,10.5 L10.5,3.5 M7.5,10.5 L10.5,7.5'/></Grid></ControlTemplate>");
        grip.DragDelta+=(s,e)=>input.Height=Math.Min(120,Math.Max(50,input.ActualHeight+e.VerticalChange));
        compose.Children.Add(grip);description.Child=compose;
        description.Width=description.MaxWidth=outside?310:480;
        description.Margin=new Thickness(0,0,0,outside?8:9);
        form.Children.Add(description);
        var email=new TextBox{MaxLength=254,Padding=new Thickness(8)};
        var callbackLabel=EnterpriseLabel(EnterpriseAccountText("回访邮箱（选填）"));
        callbackLabel.Margin=outside?new Thickness(0,3,0,1):new Thickness(0,2,0,1);
        callbackLabel.Foreground=Ink("#18324F");
        System.Windows.Automation.AutomationProperties.SetName(email,callbackLabel.Text);
        var contact=LoginField(email);
        form.Children.Add(callbackLabel);form.Children.Add(contact);
        if(outside&&signedSubmit!=null){
            foreach(var field in new FrameworkElement[]{type,description,contact}){
                field.Width=Double.NaN;field.MaxWidth=Double.PositiveInfinity;
                field.HorizontalAlignment=HorizontalAlignment.Stretch;
            }
        }else if(returnToLogin!=null){
            foreach(var field in new FrameworkElement[]{type,description,contact}){
                field.Width=Double.NaN;field.MaxWidth=300;field.HorizontalAlignment=HorizontalAlignment.Stretch;
            }
        }
        var status=EnterpriseLabel("",BodySize);
        status.TextWrapping=TextWrapping.Wrap;
        if(returnToLogin!=null)status.FontSize=12;
        status.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Text"){Source=status,Converter=new NoticeVisibility()});
        form.Children.Add(status);
        var submit=EnterprisePrimary(EnterpriseAccountText("提交留言"),()=>{});
        submit.Template=EnterpriseButtonFace;submit.Margin=new Thickness(0,0,0,outside?12:1);form.Children.Add(submit);
        if(outside&&signedSubmit==null){
            var close=Btn(EnterpriseAccountText("返回登录"),returnToLogin??(()=>LoginForm(false)));
            close.Template=EnterpriseButtonFace;close.Margin=new Thickness(0);close.Height=close.MinHeight=32;
            close.Padding=new Thickness(12,3,12,3);close.Foreground=Ink("#18324F");close.BorderBrush=Ink("#B9CCE3");
            form.Children.Add(close);
        }
        var reminder=EnterpriseLabel(EnterpriseAccountText(outside&&signedSubmit==null?"无需登录。请不要填写密码或验证码。":"请不要填写登录密码或验证码。"));
        reminder.Foreground=Ink("#526B85");
        reminder.Margin=outside?new Thickness(0,2,0,14):new Thickness(0,1,0,12);
        form.Children.Add(reminder);
        string previous=null,request=null;
        submit.Click+=async (sender,args)=>{
            string value=input.Text.Trim();
            if(value.Length==0){status.Text=SettingText("填写问题描述");return;}
            var address=email.Text.Trim();
            if(address.Length>0&&!System.Text.RegularExpressions.Regex.IsMatch(address,@"^[^@\s]+@[^@\s]+\.[^@\s]+$")){
                status.Text=EnterpriseAccountText("请输入邮箱地址");return;
            }
            if(outside)value=type.SelectedItem+"\n"+value;
            if(address.Length>0)value+="\n"+EnterpriseAccountText("回访邮箱（选填）")+"　"+address;
            if(value.Length>900){status.Text=EnterpriseAccountText("留言请控制在 900 个字符以内。");return;}
            if(previous!=value){previous=value;request=Guid.NewGuid().ToString("N");}
            if(!submit.IsEnabled)return;
            submit.IsEnabled=type.IsEnabled=false;
            input.IsReadOnly=email.IsReadOnly=true;
            try{
                string receipt=signedSubmit==null?(await enterprise.SendLoginHelp(value,request)).id:
                    await signedSubmit(value,request);
                if(String.IsNullOrWhiteSpace(receipt))throw new InvalidDataException();
                status.Text=String.Format(CashierText("回执 {0}"),receipt);
                if(returnToLogin!=null&&reminder.IsLoaded)reminder.BringIntoView();
            }catch(Exception){
                status.Text=EnterpriseAccountText("未确认送达。请检查网络后再次提交，原留言已保留。");
                input.IsReadOnly=email.IsReadOnly=false;
                submit.IsEnabled=type.IsEnabled=true;
            }
        };
    }
    // Only the text of an explicitly closed form survives settings navigation.
    string rewardDraftText,rewardDraftOrg,rewardDraftMember;
    int rewardDraftRevision=-1;
    async Task RewardPanel(StackPanel body){
        var parent=(Panel)Content;
        int owner=enterprise.SessionRevision;
        var editorAccount=account;
        if(editorAccount==null||editorAccount.role!="admin")return;
        string editorOrg=editorAccount.org,editorMember=editorAccount.id;
        if(rewardDraftRevision!=owner||rewardDraftOrg!=editorOrg||rewardDraftMember!=editorMember){
            rewardDraftText=null;rewardDraftRevision=owner;
            rewardDraftOrg=editorOrg;rewardDraftMember=editorMember;
        }
        var dialogHost=new Canvas{Height=0,ClipToBounds=false};
        Panel.SetZIndex(dialogHost,1000);DockPanel.SetDock(dialogHost,Dock.Top);
        var words=new StackPanel();
        var title=EnterpriseLabel("找问题，领奖励",16,true);
        var value=EnterpriseLabel("2 点生态权益值＋50 元抵扣券",13);
        title.Foreground=Ink("#104B9D");value.Foreground=Ink("#164D89");
        title.LineHeight=24;value.LineHeight=20;
        title.LineStackingStrategy=value.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
        title.Margin=value.Margin=new Thickness(0);
        words.Children.Add(title);words.Children.Add(value);
        var row=new DockPanel();
        var text=EnterpriseLabel("去反馈",13,true);
        text.Foreground=Brushes.White;text.Margin=new Thickness(0);
        text.HorizontalAlignment=HorizontalAlignment.Center;text.VerticalAlignment=VerticalAlignment.Center;
        Add(row,new Border{Child=text,Background=Ink("#155BBC"),CornerRadius=new CornerRadius(10),
            Width=59,Height=33,Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center},Dock.Right);
        row.Children.Add(words);
        var terms=EnterpriseLabel("每单最多抵 50%\n单次上限 ¥50\n有效期 30 天 · 限用 1 次",12);
        terms.Foreground=value.Foreground;
        terms.Margin=new Thickness(0,4,0,0);
        var rewardContent=new StackPanel();
        rewardContent.Children.Add(row);
        rewardContent.Children.Add(terms);
        var card=new Border{Child=rewardContent,Padding=new Thickness(14,11,14,11),CornerRadius=new CornerRadius(14),
            Background=new LinearGradientBrush(Color.FromRgb(226,239,255),Color.FromRgb(245,250,255),25),
            BorderThickness=new Thickness(1),BorderBrush=Ink("#BDD8FF")};
        var open=Btn("去反馈",()=>{});
        open.Content=card;open.Template=EnterpriseButtonFace;open.Padding=open.BorderThickness=new Thickness(0);
        open.Width=160;open.MinHeight=133;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        open.Margin=new Thickness(0,0,0,8);open.HorizontalAlignment=HorizontalAlignment.Left;
        System.Windows.Automation.AutomationProperties.SetName(open,"找问题，领奖励，去反馈");
        System.Windows.Automation.AutomationProperties.SetHelpText(open,terms.Text);
        body.Children.Add(open);
        Action<string,int,bool> addRow=(caption,size,bold)=>{
            var line=EnterpriseLabel(caption,size,bold);
            line.Margin=new Thickness(0,line.Margin.Top,line.Margin.Right,line.Margin.Bottom);
            body.Children.Add(line);
        };
        addRow("处理进度",SectionSize,true);
        var history=new StackPanel();body.Children.Add(history);
        addRow("奖励记录",SectionSize,true);
        // feedback_list only contains support tickets. It cannot attest to an empty reward ledger.
        addRow(EnterpriseAccountText("暂未取得奖励记录。"),BodySize,false);
        string progress="",previous=null,request=null;
        Grid overlay=null;
        bool sending=false;
        Func<bool> current=()=>owner==enterprise.SessionRevision&&ReferenceEquals(account,editorAccount)&&account!=null&&account.role=="admin"&&
            account.org==editorOrg&&account.id==editorMember&&
            enterpriseLayout.Children.OfType<ScrollViewer>().Any(view=>ReferenceEquals(view.Content,body));
        Action<string> renderProgress=line=>{
            var item=EnterpriseLabel(line,BodySize);
            item.Margin=new Thickness(0,item.Margin.Top,item.Margin.Right,item.Margin.Bottom);
            history.Children.Add(item);
        };
        Func<Task<string>> refresh=async()=>{
            if(!current())throw new OperationCanceledException();
            var data=await enterprise.Send(new{action="feedback_list"});
            if(!current())throw new OperationCanceledException();
            if(data.items==null)throw new InvalidDataException();
            var lines=data.items
#if UNIFIED
                .Where(item=>item.message!=null&&!item.message.StartsWith(UrgentPrefix,StringComparison.Ordinal))
#endif
                .Select(item=>item.message+" · "+SettingText(item.status=="resolved"?"已解决":item.status=="working"?"处理中":"待处理")+
                (String.IsNullOrEmpty(item.reply)?"":"\n"+SettingText("客服回复")+"　"+item.reply)).ToArray();
            if(lines.Length==0)lines=new[]{"暂无记录"};
            history.Children.Clear();
            foreach(var line in lines)renderProgress(line);
            return progress=String.Join("\n",lines);
        };
        Action close=()=>{
            if(overlay==null)return;
            var edit=overlay.FindName("RewardDescription") as TextBox;
            if(current()&&edit!=null)rewardDraftText=edit.Text;
            if(edit!=null)edit.Clear();
            dialogHost.Children.Clear();parent.Children.Remove(dialogHost);overlay=null;
            if(current())open.Focus();
        };
        body.Unloaded+=(s,e)=>{close();previous=request=progress=null;};
        open.Click+=(s,e)=>{
            if(!current()||overlay!=null||sending||submitting)return;
            Func<string,Task<string>> submit=async raw=>{
                if(!current()||sending||overlay==null)throw new OperationCanceledException();
                string message=raw.Trim();
                if(message.Length==0||message.Length>4000)throw new InvalidDataException();
                if(previous!=message){previous=message;request=Guid.NewGuid().ToString("N");}
                sending=true;
                try{
                    var reply=await enterprise.Send(new{action="feedback_submit",message,request_id=request});
                    if(!current())throw new OperationCanceledException();
                    if(String.IsNullOrWhiteSpace(reply.id))throw new InvalidDataException();
                    previous=request=null;
                    if(rewardDraftText!=null&&rewardDraftText.Trim()==message)rewardDraftText=null;
                    try{return await refresh();}
                    catch(UnauthorizedAccessException){throw;}
                    catch(Exception){return progress=SettingText("已提交，可在这里查看进度。");}
                }catch(UnauthorizedAccessException){close();LoginForm(false);throw;}
                finally{sending=false;}
            };
            overlay=RewardFeedbackView.Create(close,submit,refresh,progress);
            overlay.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=parent});
            overlay.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=parent});
            System.Windows.Input.KeyboardNavigation.SetTabNavigation(overlay,System.Windows.Input.KeyboardNavigationMode.Cycle);
            dialogHost.Children.Add(overlay);parent.Children.Insert(0,dialogHost);
            var edit=overlay.FindName("RewardDescription") as TextBox;
            if(edit!=null){edit.Text=rewardDraftText??"";edit.CaretIndex=edit.Text.Length;edit.Focus();}
        };
        try{await refresh();}
        catch(UnauthorizedAccessException){throw;}
        catch(Exception){
            if(current()){
                progress="暂未取得处理进度，请稍后刷新。";
                history.Children.Clear();renderProgress(progress);
            }
        }
    }
    Task FeedbackPage(){
        return OpenEnterpriseFeedback(EnterpriseSettings);
    }
    async Task OpenEnterpriseFeedback(Func<Task> backToSettings){
        var body=AccountPage("意见直达");
        var input=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxLength=4000,
            MinHeight=90,MaxHeight=170,MaxWidth=520,HorizontalAlignment=HorizontalAlignment.Stretch,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(10),Margin=new Thickness(4)};
        var help=EnterpriseLabel("",BodySize);
        body.Children.Add(help);
        body.Children.Add(input);
        var actions=new WrapPanel();
        body.Children.Add(actions);
        var items=new StackPanel();
        body.Children.Add(items);
        string request=null,previous=null;
        EnterpriseClient.Item[] history=null;
        Action renderHistory=()=>{
            items.Children.Clear();
            if(history==null)return;
            foreach(var row in history){
                var status=row.status=="resolved"?"已解决":row.status=="working"?"处理中":"待处理";
                items.Children.Add(EnterpriseLabel(SettingText(status)+"　"+ServiceDate(row.created),BodySize,true));
                items.Children.Add(EnterpriseLabel(row.message,BodySize));
                if(!String.IsNullOrEmpty(row.reply))items.Children.Add(EnterpriseLabel(SettingText("客服回复")+"　"+row.reply,BodySize));
            }
            if(history.Length==0)items.Children.Add(EnterpriseLabel(SettingText("暂无反馈记录"),BodySize));
        };
        Func<Task> refresh=async()=>{
            var data=await enterprise.Send(new{action="feedback_list"});
            if(!body.IsLoaded)return;
            history=data.items;
            renderHistory();
        };
        var send=CommandButton("",async()=>{
            var value=input.Text.Trim();
            if(value.Length==0){ShowLocalizedNotice(()=>SettingText("填写问题描述"));return;}
            if(previous!=value){previous=value;request=Guid.NewGuid().ToString("N");}
            await enterprise.Send(new{action="feedback_submit",message=value,request_id=request});
            if(!body.IsLoaded)return;
            if(input.Text.Trim()==value)input.Clear();
            previous=request=null;
            ShowLocalizedNotice(()=>SettingText("已提交，可在这里查看进度。"));
            await refresh();
        },true);
        var reload=CommandButton("",refresh);
        var back=CommandButton("",backToSettings);
        actions.Children.Add(send);
        actions.Children.Add(reload);
        actions.Children.Add(back);
        var labels=new List<Action>{()=>{
            help.Text=SettingText("请描述遇到的问题，不要填写密码或验证码。");
            System.Windows.Automation.AutomationProperties.SetName(input,SettingText("填写问题描述"));
            send.Content=SettingText("提交反馈");reload.Content=SettingText("刷新进度");back.Content=SettingText("返回设置");
            renderHistory();
        }};
        LocalizeAccountPage(body,labels,()=>SettingText("意见直达"));
        await refresh();
    }
    Button enterpriseGiftEntry;
    EnterpriseClient.Item enterpriseGiftPlan;
    string GiftFaceValue(EnterpriseClient.Item plan){
#if UNIFIED
        if(plan==null)return SettingText("面额待核实");
        if(plan.faceCurrency!="USDT")return plan.face>0?"¥"+(plan.face/100m).ToString("#,0.##",System.Globalization.CultureInfo.InvariantCulture):SettingText("面额待核实");
#else
        if(plan==null||plan.faceCurrency!="USDT")return "¥5,000";
#endif
        return System.Text.RegularExpressions.Regex.IsMatch(plan.faceUsdtQuote??"",@"^[0-9]+\.[0-9]{2}$")
            ?plan.faceUsdtQuote+" USDT":SettingText("USDT 报价暂不可用");
    }
    void RefreshGiftEntry(){
        if(enterpriseGiftEntry==null)return;
        string value=GiftFaceValue(enterpriseGiftPlan);
        string title=enterpriseGiftPlan!=null&&enterpriseGiftPlan.faceCurrency=="USDT"&&
            !value.EndsWith(" USDT",StringComparison.Ordinal)?
            SettingText("企业专属抵扣券"):String.Format(SettingText("企业 {0} 抵扣券"),value);
        if(enterpriseLanguageIndex==0&&enterpriseGiftEntry.Parent==enterpriseTop){
            string quote=enterpriseGiftPlan==null?"":enterpriseGiftPlan.faceUsdtQuote;
            if(enterpriseGiftPlan!=null&&enterpriseGiftPlan.faceCurrency!="USDT"){
                title="企业抵扣券 "+value;
                if(System.Text.RegularExpressions.Regex.IsMatch(quote??"",@"\A[0-9]{1,12}\.[0-9]{2}\z")&&quote!="0.00")
                    title+=" ≈ "+quote+" USDT";
            }
            var caption=new StackPanel{Orientation=Orientation.Horizontal};
            caption.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M3 10 H21 V14 H3 Z M5 14 V21 H19 V14 M12 10 V21 M12 10 C8 10 6 8.6 6 6.7 C6 3.6 11 4 12 10 Z M12 10 C16 10 18 8.6 18 6.7 C18 3.6 13 4 12 10 Z"),
                Stroke=Ink("#873D00"),StrokeThickness=1.25,Width=15,Height=14,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center});
            caption.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center});
            enterpriseGiftEntry.Content=new Viewbox{
                Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=caption
            };
        }else enterpriseGiftEntry.Content=title;
        enterpriseGiftEntry.ToolTip=title;
        System.Windows.Automation.AutomationProperties.SetName(enterpriseGiftEntry,title);
    }
    void UpdateGiftEntry(EnterpriseClient.Item plan){
        enterpriseGiftPlan=plan;
        if(enterpriseGiftEntry!=null){
            enterpriseGiftEntry.Visibility=plan!=null&&plan.voucherAvailable!=false&&!plan.issued&&!plan.claimedElsewhere?Visibility.Visible:Visibility.Collapsed;
            RefreshGiftEntry();
        }
    }
    async Task ReadGiftEntry(EnterpriseClient.Item owner,Button entry){
        try{
            var plan=await enterprise.Send(new{action="enterprise_plan"});

            if(account==owner&&enterpriseGiftEntry==entry)UpdateGiftEntry(plan);
        }catch(Exception){
            if(account==owner&&enterpriseGiftEntry==entry)UpdateGiftEntry(null);
        }
    }
    Task OfferWelcomeGift(){return OfferWelcomeGift(false);}
    async Task OfferWelcomeGift(bool openedFromHeader,Func<Task> returnToWallet=null){
        var owner=account;
        var origin=enterprisePageSurface;
        if(owner==null||owner.role!="admin"||String.IsNullOrWhiteSpace(owner.id))return;
        const string path=@"Software\EnterpriseWorkspace\GiftIntro";
        using(var prefs=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path)){
            if(!openedFromHeader&&prefs.GetValue(owner.id)!=null)return;
            EnterpriseClient.Item plan;
            try{plan=await enterprise.Send(new{action="enterprise_plan"});}
            catch(Exception){return;}
            if(account!=owner||returnToWallet!=null&&(origin!=enterprisePageSurface||!origin.IsLoaded))return;
            UpdateGiftEntry(plan);
            if(plan==null||plan.voucherAvailable==false){
                if(openedFromHeader)ShowLocalizedNotice(()=>SettingText("暂未取得企业券记录。"));
                return;
            }
            if(openedFromHeader){
                var page=AccountPage(SettingText("企业专属抵扣券"));
                page.Children[0].Visibility=page.Children[1].Visibility=Visibility.Collapsed;
                var detail=new StackPanel();
                var shell=new Border{Child=detail,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(20),Width=408,
                    BorderBrush=Ink("#D7E6F9"),Margin=new Thickness(0,22,0,0),Padding=new Thickness(24),Background=Brushes.White,
                    Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=20,Opacity=0.07,ShadowDepth=5}};
                page.Children.Add(shell);
                var heading=new DockPanel();
                var dismiss=CommandButton("×",()=>returnToWallet==null?Conversations(activeChat):returnToWallet(),
                    current:()=>page.IsLoaded&&enterprisePageSurface==page&&account==owner);
                dismiss.Template=EnterpriseButtonFace;dismiss.Margin=new Thickness(0,-16,-16,0);dismiss.VerticalAlignment=VerticalAlignment.Top;
                dismiss.Width=32;dismiss.Height=32;dismiss.MinHeight=32;dismiss.Padding=new Thickness(0);
                dismiss.FontSize=18;dismiss.Foreground=Ink("#18324F");dismiss.BorderBrush=Ink("#B9CCE3");
                Add(heading,dismiss,Dock.Right);
                var label=EnterpriseLabel(SettingText("企业专属抵扣券"),PageSize,true);
                label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new Thickness(16,-2,0,14);
                heading.Children.Add(label);detail.Children.Add(heading);
                string face=GiftFaceValue(plan);
                if(plan.faceCurrency!="USDT"&&System.Text.RegularExpressions.Regex.IsMatch(plan.faceUsdtQuote??"",@"\A[0-9]{1,12}\.[0-9]{2}\z")&&plan.faceUsdtQuote!="0.00")
                    face+="\u202f≈\u202f"+plan.faceUsdtQuote+" USDT";
                var banner=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                foreach(var caption in new[]{enterpriseLanguageIndex==0?"企业版大礼包":SettingText("企业大礼包"),face,"同一张券的等值面额"}){
                    var line=EnterpriseLabel(caption,caption==face?25:BodySize,caption==face);
                    line.Margin=new Thickness(0,1,0,1);
                    line.Foreground=Ink(caption==face?"#FFE6A6":"#FFFFFF");line.HorizontalAlignment=HorizontalAlignment.Center;
                    if(caption==face){
                        line.Margin=new Thickness(0,0,0,3);
                        line.RenderTransformOrigin=new Point(.5,.3);
                        line.RenderTransform=new ScaleTransform(.99,1.035);
                    }else if(banner.Children.Count==0)line.Margin=new Thickness(0,0,0,2);
                    banner.Children.Add(line);
                }
                var ticketArea=new Grid{Height=120,Margin=new Thickness(0,0,0,16)};
                // Project the ticket corners onto the approved 145-degree gradient in device-independent pixels.
                double angle=145*Math.PI/180,dx=Math.Sin(angle),dy=-Math.Cos(angle);
                double ticketWidth=shell.Width-shell.Padding.Left-shell.Padding.Right-shell.BorderThickness.Left-shell.BorderThickness.Right;
                double length=ticketWidth*dx+ticketArea.Height*dy;
                var gradient=new LinearGradientBrush(Color.FromRgb(244,59,24),Color.FromRgb(181,8,36),
                    new Point((ticketWidth-length*dx)/2,(ticketArea.Height-length*dy)/2),
                    new Point((ticketWidth+length*dx)/2,(ticketArea.Height+length*dy)/2)){MappingMode=BrushMappingMode.Absolute};
                ticketArea.Children.Add(new Border{Background=gradient,
                    Padding=new Thickness(15),Child=banner,CornerRadius=new CornerRadius(14)});
                foreach(var edge in new[]{HorizontalAlignment.Left,HorizontalAlignment.Right})
                    ticketArea.Children.Add(new System.Windows.Shapes.Ellipse{Width=14,Height=14,Fill=Brushes.White,
                        HorizontalAlignment=edge,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(-7,0,-7,0),IsHitTestVisible=false});
                detail.Children.Add(ticketArea);
                detail.Children.Add(EnterpriseLabel(SettingText("领取条件"),16,true));
                string threshold=enterpriseLanguageIndex==0&&plan.firstTopupAvailable!=false&&plan.firstTopupQualified==false&&plan.minimumFirstTopupFen>0?
                    "企业钱包首笔储值实际到账满人民币 "+(plan.minimumFirstTopupFen/100m).ToString("#,0.##",CultureInfo.InvariantCulture)+" 元。":FirstTopupCondition(plan);
                var terms=EnterpriseLabel("1. 录入至少两名已绑定并启用的员工（不含管理员）。\n2. 通过企业认证。\n3. "+threshold);
                detail.Children.Add(terms);
                detail.Children.Add(EnterpriseLabel("三项均满足后自动发放到企业钱包，同一认证主体限领一次。"));
                detail.Children.Add(new Border{Height=1,Background=Ink("#DBE6F3"),Margin=new Thickness(0,5,0,10)});
                var rulesHeading=EnterpriseLabel("如何抵扣",16,true);
                detail.Children.Add(rulesHeading);
                var rates=EnterpriseLabel("");
                rates.Inlines.Add("平台服务费每笔");
                rates.Inlines.Add(new System.Windows.Documents.Bold(new System.Windows.Documents.Run("最多抵扣 50%（第三方费用除外）")));
                rates.Inlines.Add("。\nToken 流量使用费");
                rates.Inlines.Add(new System.Windows.Documents.Bold(new System.Windows.Documents.Run("最多抵扣 30%")));
                rates.Inlines.Add("。");detail.Children.Add(rates);
                detail.Children.Add(EnterpriseLabel("企业版专用，券额用完为止，无有效期和使用次数上限。每笔以收银台显示的可抵扣金额为准。"));
                foreach(var line in detail.Children.OfType<TextBlock>()){
                    line.LineHeight=25;line.Margin=new Thickness(0,4,0,4);line.Foreground=Ink("#18324F");
                    if(line.FontSize==BodySize)line.FontSize=14;
                }
                terms.LineHeight=26.5;terms.Margin=new Thickness(5,4,0,.5);
                rulesHeading.Margin=new Thickness(0,5,0,3);
                rates.LineHeight=31;rates.Margin=new Thickness(0,5,0,-4);
                if(owner.canReadBills){
                    var redeem=CommandButton("查看发放记录",()=>{
                        var day=BeijingToday();
                        return RenderEnterpriseBills(day,day,null,null,null,false,false,page);
                    },true);
                    redeem.Template=EnterpriseButtonFace;redeem.Background=redeem.BorderBrush=Ink("#CC280E");redeem.Margin=new Thickness(0,9,0,10);
                    detail.Children.Add(redeem);
                }
                return;
            }
            if(plan.issued||plan.claimedElsewhere||plan.verificationAvailable==false||plan.firstTopupAvailable==false)return;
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
            popup.ContentRendered+=(s,e)=>prefs.SetValue(owner.id,1);
            if(popup.ShowDialog()==true&&account==owner)await EnterpriseSettings(true);
        }
    }
    Task EnterpriseSettings(){return EnterpriseSettings(false);}
    string currentSettingsSection="profile";
    static readonly string[][] enterpriseSettingsRows=Read("enterprise.settings.locales").Replace("\r","")
        .Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(row=>row.Split('|')).ToArray();
    string SettingText(string value){return EnterpriseLocaleText(enterpriseSettingsRows,value);}
    void SetCertificationBadge(Button button,string label,bool? verified){
        button.ToolTip=null;
        var labelAndStatus=new StackPanel{Orientation=Orientation.Horizontal};
        labelAndStatus.Children.Add(new TextBlock{Text=label});
        if(verified.HasValue){
            var status=SettingText(verified.Value?"已认证":"未认证");
            var glyph=new TextBlock{Text=verified.Value?"✓":"×",FontWeight=FontWeights.Bold,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                Foreground=Ink(verified.Value?"#14653E":"#8B3A10")};
            labelAndStatus.Children.Add(new Border{Child=glyph,ToolTip=status,CornerRadius=new CornerRadius(4),
                Background=Ink(verified.Value?"#E6F5EC":"#FFF0DC"),Margin=new Thickness(6,0,0,0),
                Width=16,Height=16,VerticalAlignment=VerticalAlignment.Center});
            button.ToolTip=status;
            label+=" · "+status;
        }else labelAndStatus.Children.Add(new Border{Width=22,Height=16,Visibility=Visibility.Hidden});
        button.Content=labelAndStatus;
        System.Windows.Automation.AutomationProperties.SetName(button,label);
    }
    // This optional badge is display-only. It must not block navigation after the page is ready.
    async void RefreshCertificationBadge(Action<EnterpriseClient.Item> apply){
        try{
            var plan=await enterprise.Send(new{action="enterprise_plan"});
            if(plan!=null)apply(plan);
        }catch(Exception){/* Leave the status unmarked if it cannot be verified. */}
    }
    static List<KeyValuePair<string,string>> EnterpriseSettingsSections(bool admin){
        var sections=new List<KeyValuePair<string,string>>{
            new KeyValuePair<string,string>("profile",admin?"管理员":"个人资料"),
        };
        if(admin){
            sections.Add(new KeyValuePair<string,string>("company","企业资料"));
            sections.Add(new KeyValuePair<string,string>("certification","企业认证"));
            sections.Add(new KeyValuePair<string,string>("staff","员工权限"));
        }
        sections.Add(new KeyValuePair<string,string>("security","账号安全"));
        if(admin){
            sections.Add(new KeyValuePair<string,string>("nickname","AI 昵称"));
            sections.Add(new KeyValuePair<string,string>("brand","个性化服务"));
            sections.Add(new KeyValuePair<string,string>("reward","找问题，领奖励"));
            sections.Add(new KeyValuePair<string,string>("help","紧急求助"));
        }
        return sections;
    }

    internal bool UseUnifiedSettingsLayout { get; set; }

    internal sealed class UnifiedEnterpriseSettingsContent {
        internal readonly string Organization,Member;
        internal readonly int SessionRevision;
        internal Func<string,Task> AccountAction;
        internal Func<FrameworkElement> Backup;

        internal UnifiedEnterpriseSettingsContent(string organization,string member,int sessionRevision){
            Organization=organization;Member=member;SessionRevision=sessionRevision;
        }
    }

    internal bool ShowUnifiedEnterpriseSettings(UnifiedEnterpriseSettingsContent source){
        var owner=account;
        if(!UseUnifiedSettingsLayout||source==null||source.AccountAction==null||owner==null||
            String.IsNullOrWhiteSpace(source.Organization)||String.IsNullOrWhiteSpace(source.Member))return false;
        Func<bool> current=()=>IsUnifiedAccountHost()&&ReferenceEquals(account,owner)&&
            owner.org==source.Organization&&owner.id==source.Member&&enterprise.SessionRevision==source.SessionRevision;
        if(!current())return false;
        var body=OpenAccountPage("设置管理",false,Ink("#F1F6FC"));
        body.Children.Add(EnterpriseLegalLinks());
        AddAccountSettingsCard(body,owner.login,title=>CommandButton(title,async()=>{
            if(current())await source.AccountAction(title);
        }),owner.role!="admin");
        if(owner.role!="admin"){
#if UNIFIED
            body.Children.Add(SettingsVersionLabel());
#endif
            return true;
        }
        {
            var row=new WrapPanel();
            foreach(var section in EnterpriseSettingsSections(true).Where(item=>item.Key!="security")){
                var button=CommandButton(SettingText(section.Value),async()=>{
                    if(!current()||account.role!="admin")return;
                    currentSettingsSection=section.Key;
                    await EnterpriseSettings();
                });
                button.Height=30;button.MinHeight=30;button.Padding=new Thickness(12,6,10,6);
                button.Margin=new Thickness(0,0,7,8);
                row.Children.Add(button);
            }
            var sections=Card("","",body);
            sections.Child=row;sections.BorderThickness=new Thickness(0);sections.CornerRadius=new CornerRadius(10);
        }
        var backup=source.Backup==null?null:source.Backup();
        if(!current())return false;
        if(backup!=null)body.Children.Add(backup);
        var feedback=Card("意见直达","",body);
        feedback.Margin=new Thickness(5,8,5,6);feedback.Padding=new Thickness(13,15,14,13);
        feedback.BorderThickness=new Thickness(0);feedback.CornerRadius=new CornerRadius(10);
        var feedbackBody=(StackPanel)feedback.Child;
        feedbackBody.Children.RemoveAt(1);
        feedbackBody.Children.Add(CommandButton("提交反馈与查看进度",async()=>{
            if(!current())return;
            await OpenEnterpriseFeedback(()=>{
                ShowUnifiedEnterpriseSettings(source);
                return Task.CompletedTask;
            });
        }));
#if UNIFIED
        body.Children.Add(SettingsVersionLabel());
#endif
        return true;
    }

    async Task EnterpriseSettings(bool showGift){
        var routeCurrent=BeginEnterpriseNavigation();
        var profile=await enterprise.Send(new{action="me"});
        if(!routeCurrent())return;
        account=profile;
        if(account.role!="admin"){
            currentSettingsSection="security";
            var passwordPage=AccountPage("设置管理");
            if(account.role!="staff")return;
            var change=CommandButton("",()=>{
                LoginForm(true);
                return Task.CompletedTask;
            },true);
            passwordPage.Children.Add(change);
            LocalizeAccountPage(passwordPage,new List<Action>{
                ()=>change.Content=EnterpriseAccountText("修改密码")
            },()=>EnterpriseNavigationText("设置管理"));
            return;
        }
        if(showGift)currentSettingsSection="certification";
        bool admin=account.role=="admin";
        var sections=EnterpriseSettingsSections(admin);
        if(!sections.Any(section=>section.Key==currentSettingsSection))currentSettingsSection="profile";
        var body=AccountPage("设置管理");
        var header=(DockPanel)body.Children[0];
        var heading=header.Children.OfType<TextBlock>().Single();
        var back=header.Children.OfType<Button>().Single();
        header.Visibility=Visibility.Collapsed;
        body.Children[1].Visibility=Visibility.Collapsed;
        // The reference rounds the 37.5 DIP row pitch to 38 pixels. Keep 9 DIP above the rule.
        var categoryBar=new WrapPanel{Margin=new Thickness(0,0,0,1),HorizontalAlignment=HorizontalAlignment.Left};
        var settingsScroll=(ScrollViewer)body.Parent;
        settingsScroll.SizeChanged+=(sender,args)=>{
            // Use the same wrapping width whether or not this particular section scrolls.
            categoryBar.MaxWidth=Math.Max(0,args.NewSize.Width-body.Margin.Left-body.Margin.Right-
                SystemParameters.VerticalScrollBarWidth);
        };
        body.Children.Add(new Border{Child=categoryBar,Margin=new Thickness(0,0,0,17),BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ink("#DBE6F3")});
        var categories=new List<Button>();
        foreach(var section in sections){
            var button=CommandButton(SettingText(section.Value),async()=>{

                if(currentSettingsSection==section.Key)return;
                currentSettingsSection=section.Key;
                await EnterpriseSettings();
            },section.Key==currentSettingsSection);
            button.Tag=section.Value;
            button.Template=EnterpriseButtonFace;button.MinWidth=0;button.MinHeight=30;button.Height=30;button.Padding=new Thickness(12,6,10,6);button.Margin=new Thickness(0,0,7,8);
            button.Foreground=Ink(section.Key==currentSettingsSection?"#0B52B3":"#28435F");
            button.Background=Ink(section.Key==currentSettingsSection?"#DFECFD":"#F3F7FC");
            button.BorderThickness=new Thickness(0);button.FontWeight=section.Key==currentSettingsSection?FontWeights.Bold:FontWeights.Normal;
            categories.Add(button);
            categoryBar.Children.Add(button);
        }
        bool? verified=null;
        var labels=new List<Action>();
        Action<Action> translate=update=>{labels.Add(update);update();};
        Action refreshLabels=()=>{
            back.Content=WalletText("返回聊天");
            foreach(var update in labels)update();
            heading.Text=EnterpriseNavigationText("设置管理");
            foreach(var button in categories){
                string label=Equals(button.Tag,"紧急求助")?EnterpriseAccountText("紧急求助"):
                    Equals(button.Tag,"找问题，领奖励")&&enterpriseLanguageIndex!=0?SettingText("意见直达"):SettingText((string)button.Tag);
                if(Equals(button.Tag,"企业认证")){SetCertificationBadge(button,label,verified);continue;}
                button.Content=label;
                System.Windows.Automation.AutomationProperties.SetName(button,label);
            }
        };
        enterprisePageLocaleRefresh=refreshLabels;
        refreshLabels();
        string owner=account.id;
        var settingsAccount=account;
        int settingsRevision=enterprise.SessionRevision;
        Action<EnterpriseClient.Item> applyPlan=plan=>{
            if(enterprise.SessionRevision!=settingsRevision||!ReferenceEquals(account,settingsAccount)||
                account==null||account.id!=owner||account.role!="admin"||enterprisePageLocaleRefresh!=refreshLabels)return;
            verified=plan==null||plan.verificationAvailable==false?null:plan.verified;
            if(currentSettingsSection=="certification"){
                refreshLabels();
                return;
            }
            foreach(var button in categories)
                if(Equals(button.Tag,"企业认证"))SetCertificationBadge(button,SettingText("企业认证"),verified);
        };
        if(currentSettingsSection=="certification"){
            await EnterpriseLicense(body,applyPlan,translate);
            body.Children.Add(EnterpriseLegalLinks());
            return;
        }
        if(currentSettingsSection=="help"){
#if UNIFIED
            string org=settingsAccount.org;
            Func<bool> current=()=>enterprisePageSurface==body&&body.IsLoaded&&
                enterprise.SessionRevision==settingsRevision&&enterprisePageLocaleRefresh==refreshLabels&&
                currentSettingsSection=="help"&&account!=null&&account.role=="admin"&&
                account.id==owner&&account.org==org&&SameMember(settingsAccount,account)&&HasUnifiedMember(account);
            AddUrgentHelp(body,false,null,async (text,request)=>{
                if(!current())throw new OperationCanceledException();
                var reply=await enterprise.Send(new{action="feedback_submit",message=UrgentPrefix+text,request_id="urgent-"+request});
                if(!current())throw new OperationCanceledException();
                return reply.id;
            });
#else
            AddUrgentHelp(body,false);
#endif
        }
        else if(currentSettingsSection=="reward"){
            await RewardPanel(body);
        }
        else if(currentSettingsSection=="company")CompanyProfileSettings(body,translate);
        else if(currentSettingsSection=="brand")await BrandSettings(body,translate);
        else if(currentSettingsSection=="nickname")await NicknameSettings(body,translate);
        else if(currentSettingsSection=="staff"){
            string org=settingsAccount.org;
            Func<bool> current=()=>enterprisePageSurface==body&&enterprise.SessionRevision==settingsRevision&&
                enterprisePageLocaleRefresh==refreshLabels&&
                currentSettingsSection=="staff"&&account!=null&&account.role=="admin"&&
                account.id==owner&&account.org==org;
            await EnterpriseStaff(body,translate,current);
            if(!current())return;
        }
        else if(currentSettingsSection=="security")SettingsSecurity(body,translate);
        else SettingsProfile(body,translate);
        var notices=EnterpriseLegalLinks();
        if(currentSettingsSection!="staff"&&currentSettingsSection!="reward"&&currentSettingsSection!="help")
            notices.Margin=new Thickness(0,2,0,4);
        body.Children.Add(notices);
        if(admin&&enterprisePageLocaleRefresh==refreshLabels)RefreshCertificationBadge(applyPlan);
    }
    void AddSettingsFocusRing(Border frame,Grid layer,Control box){
        var outline=new Border{Margin=new Thickness(-1),BorderBrush=Ink("#101010"),BorderThickness=new Thickness(2),
            CornerRadius=frame.CornerRadius,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
        box.IsKeyboardFocusWithinChanged+=(s,e)=>outline.Visibility=box.IsKeyboardFocusWithin?Visibility.Visible:Visibility.Collapsed;
        layer.Children.Add(outline);
    }
    FrameworkElement ProfileField(TextBox box,string placeholder,bool profileOutline=false){
        box.Width=Double.NaN;
        box.Margin=new Thickness(0);box.MinHeight=34;box.VerticalContentAlignment=VerticalAlignment.Center;
        var frame=LoginField(box);
        frame.Child=null;
        var tip=EnterpriseLabel("");tip.Foreground=Ink("#757575");tip.VerticalAlignment=VerticalAlignment.Center;tip.IsHitTestVisible=false;
        tip.Margin=new Thickness(10,0,0,0);
        BindDesktopCopy(tip,TextBlock.TextProperty,()=>enterpriseLanguageIndex==0?placeholder:"");
        Action refresh=()=>tip.Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        box.TextChanged+=(s,e)=>refresh();refresh();
        var layer=new Grid{Children={box,tip}};
        if(profileOutline)AddSettingsFocusRing(frame,layer,box);
        frame.Child=layer;
        return frame;
    }
    void SettingsProfile(StackPanel body,Action<Action> translate){
        var profile=new StackPanel{HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,-1,0,0)};
        var name=new TextBox{Text=account.fullname??account.name,Width=300,MaxLength=60,Padding=new Thickness(7),Margin=new Thickness(4,0,4,10)};
        var nick=new TextBox{Text=account.nickname??"",Width=300,MaxLength=40,Padding=new Thickness(7),Margin=new Thickness(4,0,4,10)};
        var nameLabel=EnterpriseLabel("",BodySize);
        var nickLabel=EnterpriseLabel("",BodySize);
        nameLabel.Margin=new Thickness(0,1,0,1);
        nickLabel.Margin=new Thickness(0);nameLabel.Foreground=nickLabel.Foreground=Ink("#18324F");
        profile.Children.Add(nameLabel);profile.Children.Add(ProfileField(name,"请输入姓名",true));
        profile.Children.Add(nickLabel);profile.Children.Add(ProfileField(nick,"可选",true));
        var save=CommandButton("",async()=>{
            if(name.Text.Trim()==""&&nick.Text.Trim()==""){
                ShowLocalizedNotice(()=>SettingText("请至少填写姓名或昵称。"));return;
            }
            await enterprise.Send(new{action="save_profile",fullname=name.Text.Trim(),nickname=nick.Text.Trim()});
            await EnterpriseSettings();
            ShowLocalizedNotice(()=>SettingText("已保存。聊天和语音通话优先显示昵称。"));
        },true);
        save.Template=EnterpriseButtonFace;save.Margin=new Thickness(0,0,0,0);
        profile.Children.Add(save);
        translate(()=>{
            nameLabel.Text=SettingText("姓名");nickLabel.Text=SettingText("昵称");save.Content=SettingText("保存");
            System.Windows.Automation.AutomationProperties.SetName(name,nameLabel.Text);
            System.Windows.Automation.AutomationProperties.SetName(nick,nickLabel.Text);
        });
        foreach(FrameworkElement field in profile.Children)field.VerticalAlignment=VerticalAlignment.Center;
        body.Children.Add(profile);
    }
    void SettingsSecurity(StackPanel body,Action<Action> translate){
        var title=EnterpriseLabel("",SectionSize,true);
        title.Margin=new Thickness(0,0,0,9);
        body.Children.Add(title);
        var fields=new List<PasswordBox>();
        foreach(var key in new[]{"当前密码","新密码 · 至少 12 个字符","确认新密码"}){
            var label=EnterpriseLabel("");
            var field=new PasswordBox{MaxLength=128,Padding=new Thickness(8),VerticalContentAlignment=VerticalAlignment.Center};
            fields.Add(field);
            translate(()=>{
                label.Margin=new Thickness(0,0,0,.65);label.Foreground=Ink("#18324F");
                label.Text=enterpriseLanguageIndex==0&&key.StartsWith("新密码")?"新密码":EnterpriseAccountText(key);
                System.Windows.Automation.AutomationProperties.SetName(field,label.Text);
            });
            var frame=LoginField(field);
            frame.Child=null;
            var layer=new Grid{Children={field}};
            AddSettingsFocusRing(frame,layer,field);
            frame.Child=layer;
            body.Children.Add(label);body.Children.Add(frame);
        }
        var save=CommandButton("",async()=>{
            if(fields[1].Password.Trim().Length<12||fields[2].Password!=fields[1].Password||fields[0].Password==fields[1].Password){
                ShowAccountNotice("请设置与初始密码不同的新密码，两次输入须一致。");return;
            }
            await enterprise.Send(new{action="password",current=fields[0].Password,@new=fields[1].Password});
            foreach(var field in fields)field.Clear();
            LoginForm(false);ShowAccountNotice("密码已更新，请重新登录。");
        },true);
        var help=CommandButton("",async()=>{
            currentSettingsSection="help";
            await EnterpriseSettings();
        });
        save.Template=help.Template=EnterpriseButtonFace;
        save.Margin=new Thickness(0);help.Margin=new Thickness(0,12,0,12);
        help.Foreground=Ink("#18324F");help.BorderBrush=Ink("#B9CCE3");
        body.Children.Add(save);body.Children.Add(help);
        translate(()=>{
            title.Text=EnterpriseAccountText("修改密码");
            save.Content=SettingText("保存");
            help.Content=enterpriseLanguageIndex==0?"需要帮助":EnterpriseAccountText("紧急求助");
        });
    }
#if UNIFIED
    sealed class StaffDirectory {
        public int? seats { get; set; }
        public bool? staffBills { get; set; }
        public EnterpriseClient.Item[] members { get; set; }
    }
#endif
    async Task EnterpriseStaff(StackPanel body,Action<Action> translate,Func<bool> current){
        var page=new StackPanel();
        body.Children.Add(page);
        var status=EnterpriseLabel("",BodySize);
        status.Name="StaffLoadStatus";
        bool failed=false;
        Func<Task> load=null;
        var retry=CommandButton("",()=>load(),false,current);
        retry.Name="RetryStaffDirectory";
        Action show=()=>{
#if UNIFIED
            status.Text=WalletCopy(failed?"暂时无法刷新，请重试。":"正在刷新");
#else
            status.Text=failed?EnterpriseAccountText("请求未确认，请检查连接后刷新核对。"):SettingText("员工权限")+"…";
#endif
            retry.Content=EnterpriseAccountText("重新读取");
            retry.Visibility=failed?Visibility.Visible:Visibility.Collapsed;
        };
        translate(show);
        page.Children.Add(status);
        page.Children.Add(retry);
        load=async()=>{
            if(!current())return;
            failed=false;show();
            EnterpriseClient.Item staff;
            try{
#if UNIFIED
                var result=await enterprise.SendWorkforce<StaffDirectory>(new{action="staff"});
                if(!current())return;
                if(result==null||!result.seats.HasValue||!result.staffBills.HasValue)
                    throw new InvalidDataException();
                staff=new EnterpriseClient.Item{members=result.members,seats=result.seats.Value,
                    staffBills=result.staffBills.Value};
#else
                staff=await enterprise.Send(new{action="staff"});
                if(!current())return;
#endif
                if(staff==null||staff.members==null||staff.seats<0||staff.members.Any(person=>person==null))
                    throw new InvalidDataException();
            }catch(UnauthorizedAccessException){if(current())throw;return;}
            catch(Exception){
                if(current()){failed=true;show();}
                return;
            }
            page.Children.Clear();
            DrawStaffDirectory(page,translate,staff);
        };
        await load();
    }
    void DrawStaffDirectory(StackPanel body,Action<Action> translate,EnterpriseClient.Item staff){
        var controls=new WrapPanel{Margin=new Thickness(0,0,0,8)};
        var seatsLabel=EnterpriseLabel("",BodySize,true);controls.Children.Add(seatsLabel);
        var count=new TextBox{Text=staff.seats.ToString(),Width=64,Padding=new Thickness(8),Margin=new Thickness(4)};
        controls.Children.Add(count);
        var save=CommandButton("",async()=>{
            int seats;
            if(!int.TryParse(count.Text,out seats)||seats<1||seats>100000){
                ShowLocalizedNotice(()=>SettingText("请输入 1 至 100000 的整数。"));return;
            }
            if(seats<Array.FindAll(staff.members,m=>m.enabled==1).Length){
                ShowLocalizedNotice(()=>SettingText("席位数不能少于已启用员工数。"));return;
            }
            await enterprise.Send(new{action="seats",seats});
            await EnterpriseSettings();
            ShowLocalizedNotice(()=>SettingText("席位已保存。"));
        });
        controls.Children.Add(save);
        var access=CommandButton("",async()=>{
            string prompt=SettingText(staff.staffBills?"将统一关闭员工账单查看权限，并替换逐人设置。确认继续？":
                "将统一开放员工账单查看权限，并替换逐人设置。确认继续？");
            if(!ConfirmEnterpriseAction(SettingText("查看账单"),prompt,
                SettingText(staff.staffBills?"全部关闭账单查看":"全部开放账单查看")))return;
            await enterprise.Send(new{action="billing_access",visible=!staff.staffBills});
            await EnterpriseSettings();
        });
        controls.Children.Add(access);
        var add=CommandButton("",AddEmployee,true);
        controls.Children.Insert(0,add);
        translate(()=>{
            seatsLabel.Text=SettingText("员工席位");save.Content=SettingText("保存席位");
            System.Windows.Automation.AutomationProperties.SetName(count,seatsLabel.Text);
            access.Content=SettingText(staff.staffBills?"全部关闭账单查看":"全部开放账单查看");
            add.Content=SettingText("添加员工");
        });
        foreach(FrameworkElement field in controls.Children)field.VerticalAlignment=VerticalAlignment.Center;
        controls.Children.Remove(add);
        var addRow=new WrapPanel{Margin=new Thickness(0,0,0,12)};
        add.Margin=new Thickness(0);
        add.Template=EnterpriseButtonFace;addRow.Children.Add(add);body.Children.Add(addRow);
#if UNIFIED
        var pending=Btn("待处理邀请",()=>DisplayMembershipInvitations(true));
        pending.Margin=new Thickness(8,0,0,0);pending.Template=EnterpriseButtonFace;
        pending.MinHeight=32;addRow.Children.Add(pending);
#endif
        var table=new StackPanel();
        // All seven columns fit the approved narrow Chinese workspace.
        translate(()=>table.MinWidth=enterpriseLanguageIndex==0?550:644);
        var scroll=new ScrollViewer{Content=table,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,0,-4)};
        body.Children.Add(scroll);
        var adminMenu=new ContextMenu();
        adminMenu.Items.Add(controls);
        add.ContextMenu=adminMenu;
        add.ToolTip=SettingText("员工席位")+" · "+SettingText("查看账单");
        var header=StaffGrid(table,true);
        var titles=new[]{"姓名","昵称","登录邮箱","账号状态","企业管理","查看账单","操作"};
        for(int i=0;i<titles.Length;i++){
            string key=titles[i];
            var heading=StaffLabel("",true);
            StaffCell(header,i,heading);
            translate(()=>{heading.Text=key=="企业管理"?EnterpriseNavigationText(key):enterpriseLanguageIndex==0&&key=="登录邮箱"?"邮箱":SettingText(key);heading.ToolTip=heading.Text;});
        }
        if(staff.members.Length==0){
            var empty=EnterpriseLabel("",BodySize);table.Children.Add(empty);
            translate(()=>empty.Text=SettingText("暂无员工"));
        }
        foreach(var person in staff.members){
            var row=StaffGrid(table,false);
            StaffCell(row,0,StaffLabel(person.fullname??person.name,false));
            StaffCell(row,1,StaffLabel(String.IsNullOrWhiteSpace(person.nickname)?"—":person.nickname,false));
            StaffCell(row,2,StaffLabel(person.login,false));
            string state=person.enabled==0?"已停用":person.initial==1?"待激活":"已启用";
            var status=StaffLabel("",false);
            translate(()=>{status.Text=SettingText(state);status.ToolTip=status.Text;});
            status.Foreground=Ink(person.enabled==0?"#69798E":person.initial==1?"#975409":"#18324F");
            StaffCell(row,3,status);
            StaffCell(row,4,PermissionCheck(person,"企业管理","section_grant",person.management==1,translate));
            StaffCell(row,5,PermissionCheck(person,"查看账单","member_bills",person.canReadBills,translate));
            var more=ComposerIcon("\uE712","");more.Margin=new Thickness(0);more.Foreground=Ink("#18324F");more.MinHeight=more.Height=32;
            translate(()=>{
                string name=String.Format(SettingText("管理 {0}"),person.name);more.ToolTip=name;
                System.Windows.Automation.AutomationProperties.SetName(more,name);
            });
            var menu=new ContextMenu();
            more.Click+=(sender,args)=>{menu.PlacementTarget=more;menu.IsOpen=true;};
            StaffCell(row,6,more);
            Action<string,Func<Task>> option=(label,action)=>{
                var entry=new MenuItem();translate(()=>entry.Header=SettingText(label));
                entry.Click+=async(sender,args)=>{
                    try{await action();}
                    catch(Exception){ShowAccountNotice("请求未确认，请检查连接后刷新核对。");}
                };
                menu.Items.Add(entry);
            };
            option(person.enabled==1?"停用账号":"启用账号",async()=>{
                await enterprise.Send(new{action=person.enabled==1?"disable":"enable",member=person.id});
                await EnterpriseSettings();
            });
            if(!person.linked)option("重置初始密码",async()=>{
                var form=new StackPanel{Margin=new Thickness(20)};
                var password=new PasswordBox{MaxLength=128,Padding=new Thickness(8),Width=300,HorizontalAlignment=HorizontalAlignment.Left};
                var modal=new Window{FontFamily=NativeTypeface,Owner=this,FontSize=BodySize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    Title=SettingText("重置初始密码"),Content=form,Width=400,SizeToContent=SizeToContent.Height,
                    Language=Language,FlowDirection=FlowDirection};
                System.Windows.Automation.AutomationProperties.SetName(password,EnterpriseAccountText("初始密码"));
                form.Children.Add(EnterpriseLabel(SettingText("旧登录会失效，员工下次登录须修改密码。"),BodySize));
                form.Children.Add(password);
                var confirm=Btn(SettingText("重置"),()=>{if(password.Password.Length>=12)modal.DialogResult=true;});
                confirm.HorizontalAlignment=HorizontalAlignment.Left;
                confirm.MinWidth=96;
                confirm.IsEnabled=false;
                password.PasswordChanged+=(s,e)=>confirm.IsEnabled=password.Password.Length>=12;
                form.Children.Add(confirm);
                if(modal.ShowDialog()!=true)return;
                string secret=password.Password;
                password.Clear();
                await enterprise.Send(new{action="reset_password",member=person.id,password=secret});
                await EnterpriseSettings();
            });
            option("移除员工",async()=>{
                if(!ConfirmEnterpriseAction(SettingText("移除员工"),
                    String.Format(SettingText("确认移除 {0}（{1}）？该账号将失去访问权限。"),person.name,person.login),
                    SettingText("移除员工")))return;
                await enterprise.Send(new{action="remove",member=person.id});
                await EnterpriseSettings();
            });
        }
    }
    bool ConfirmEnterpriseAction(string title,string message,string action,Window promptOwner=null){
        var form=new StackPanel{Margin=new Thickness(20)};
        var dialog=new Window{FontFamily=NativeTypeface,Owner=promptOwner??this,Title=title,Content=form,Width=420,FontSize=BodySize,
            Language=Language,FlowDirection=FlowDirection,SizeToContent=SizeToContent.Height,
            ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var prompt=EnterpriseLabel(message,BodySize);
        prompt.TextWrapping=TextWrapping.Wrap;
        form.Children.Add(prompt);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        var cancel=Btn(CashierText(action==null?"关闭":"取消"),()=>dialog.DialogResult=false);
        cancel.IsCancel=true;
        cancel.IsDefault=true;
        actions.Children.Add(cancel);
        if(action!=null)actions.Children.Add(EnterprisePrimary(action,()=>dialog.DialogResult=true));
        form.Children.Add(actions);
        return dialog.ShowDialog()==true;
    }
    void SettingsHeading(StackPanel body,string title){
        body.Children.Add(new Border{Height=1,Background=Ink("#DFE8F4"),Margin=new Thickness(4,16,4,10)});
        body.Children.Add(EnterpriseLabel(title,SectionSize,true));
    }
    Grid StaffGrid(StackPanel table,bool header){
        var grid=new Grid{MinHeight=header?36:37,Background=header?Ink("#EDF4FD"):Brushes.White};
        foreach(int width in new[]{112,69,251,112,112,112,68})
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,GridUnitType.Star)});
        table.Children.Add(new Border{Child=grid,BorderBrush=Ink("#E3EAF4"),BorderThickness=new Thickness(0,0,0,1)});
        return grid;
    }
    TextBlock StaffLabel(string label,bool header){
        var text=EnterpriseLabel(label,BodySize,header);
        text.TextWrapping=TextWrapping.NoWrap;
        text.TextTrimming=TextTrimming.CharacterEllipsis;
        text.ToolTip=label;
        text.Margin=header?new Thickness(8,0,6,0):new Thickness(8,1,6,0);text.Foreground=Ink("#18324F");
        return text;
    }
    void StaffCell(Grid row,int column,FrameworkElement element){
        element.VerticalAlignment=VerticalAlignment.Center;
        element.HorizontalAlignment=HorizontalAlignment.Left;
        if(element is CheckBox)element.Margin=new Thickness(2,0,0,0);
        Grid.SetColumn(element,column);
        row.Children.Add(element);
    }
    CheckBox PermissionCheck(EnterpriseClient.Item person,string label,string operation,bool granted,Action<Action> translate){
        var check=new CheckBox{IsChecked=granted,IsEnabled=person.enabled==1,
            Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
            <Border x:Name='Box' Background='Transparent' Padding='6'><ContentPresenter/></Border>
            <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='Background' Value='#EAF3FF'/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate>")};
        Action updateState=()=>{
            check.Content=EnterpriseAccountText(check.IsChecked==true?"已授权":"未授权");
            check.Foreground=Ink("#18324F");
        };
        check.Checked+=(s,e)=>updateState();check.Unchecked+=(s,e)=>updateState();translate(updateState);
        Func<string> caption=()=>person.name+" · "+(label=="企业管理"?EnterpriseNavigationText(label):SettingText(label));
        translate(()=>{
            check.ToolTip=caption();
            System.Windows.Automation.AutomationProperties.SetName(check,(string)check.ToolTip);
        });
        check.Click+=async(sender,args)=>{
            bool next=check.IsChecked==true;
            check.IsEnabled=false;
            try{
                var result=await enterprise.Send(new{action=operation,member=person.id,allowed=next});
                check.IsChecked=result.allowed;
                ShowLocalizedNotice(()=>caption()+" · "+SettingText(result.allowed?"已启用":"已停用"));
            }catch(Exception){
                check.IsChecked=!next;
                ShowAccountNotice("请求未确认，请检查连接后刷新核对。");
            }finally{check.IsEnabled=true;}
        };
        return check;
    }
    async Task AddEmployee(){
#if UNIFIED
        int memberScope=enterprise.SessionRevision;
#endif
        var form=new StackPanel{Margin=new Thickness(24)};
        var modal=new Window{FontFamily=NativeTypeface,Owner=this,FontSize=BodySize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=428,SizeToContent=SizeToContent.Height,Title=SettingText("添加员工"),Content=form};
        var name=new TextBox{MaxLength=100,Padding=new Thickness(8)};
        var login=new TextBox{MaxLength=100,Padding=new Thickness(8)};
        var password=new PasswordBox{MaxLength=128,Padding=new Thickness(8)};
        var repeat=new PasswordBox{MaxLength=128,Padding=new Thickness(8)};
        foreach(Control field in new Control[]{name,login,password,repeat}){
            field.Width=300;
            field.HorizontalAlignment=HorizontalAlignment.Left;
        }
        Action<StackPanel,string,Control> addField=(panel,key,field)=>{
            string label=SettingText(key);
            panel.Children.Add(EnterpriseLabel(label,BodySize));
            panel.Children.Add(field);
            System.Windows.Automation.AutomationProperties.SetName(field,label);
        };
        addField(form,"姓名或昵称",name);
        addField(form,"员工邮箱",login);
        var status=EnterpriseLabel(SettingText("请输入员工的注册邮箱。"),BodySize);form.Children.Add(status);
        var fields=new StackPanel{Visibility=Visibility.Collapsed};
        addField(fields,"初始密码 · 至少 12 个字符",password);
        addField(fields,"确认初始密码",repeat);
        form.Children.Add(fields);
        var error=EnterpriseLabel("",BodySize);form.Children.Add(error);
        string state="";
        int revision=0;
        var confirm=EnterprisePrimary(SettingText("确认添加"),()=>{
            if(name.Text.Trim()==""||login.Text.Trim()==""){error.Text=SettingText("请填写姓名和员工邮箱。");return;}
#if UNIFIED
            if(state=="assigned"){modal.DialogResult=true;return;}
#endif
            if(state!="registered" && state!="new")return;
            if(state=="new" && (password.Password.Trim().Length<12||password.Password!=repeat.Password)){
                error.Text=SettingText("请核对密码长度和两次输入。");return;
            }
            modal.DialogResult=true;
        });
        confirm.IsEnabled=false;
        form.Children.Add(confirm);
        login.TextChanged+=async(s,e)=>{
            int change=++revision;
            var email=login.Text.Trim();
            confirm.IsEnabled=false;
#if UNIFIED
            confirm.Content=SettingText("确认添加");
#endif
            password.Clear();repeat.Clear();fields.Visibility=Visibility.Collapsed;
            state="";error.Text="";
            status.Text=SettingText("请输入完整邮箱。");
            if(!System.Text.RegularExpressions.Regex.IsMatch(email,@"^[^@\s]+@[^@\s]+\.[^@\s]+$"))return;
            await Task.Delay(400);
            if(change!=revision||!modal.IsVisible)return;
            status.Text=SettingText("正在核对邮箱…");
            try{
                var result=await enterprise.Send(new{action="enterprise_email_status",email});
                if(change!=revision||!modal.IsVisible)return;
                state=result.accountState;
#if UNIFIED
                if(state=="assigned"){
                    confirm.Content="邀请加入";confirm.IsEnabled=true;
                    status.Text="对方接受邀请后即可加入本企业。";
                    return;
                }
#endif
                confirm.IsEnabled=state=="registered"||state=="new";
                fields.Visibility=state=="new"?Visibility.Visible:Visibility.Collapsed;
                status.Text=SettingText(state=="registered"?"该邮箱已注册，无需设置密码或更换邮箱，直接点击「确认添加」即可。":
                    state=="new"?"请设置初始密码，员工首次登录时修改。":
                    state=="member"?"已加入本企业，无需重复添加。":
                    state=="pending"?"请先完成邮箱验证。":"该账号已关联企业，请核对现有成员关系。");
            }catch(Exception){if(change==revision)status.Text=SettingText("邮箱核对失败，请检查连接后重试。");}
        };
#if UNIFIED
        if(!ShowMembershipWindow(modal)||memberScope!=enterprise.SessionRevision)return;
        if(state=="assigned"){
            await InviteUnifiedEmployee(login.Text.Trim(),name.Text.Trim());
            return;
        }
#else
        if(modal.ShowDialog()!=true)return;
#endif
        try{
            if(state=="registered")await enterprise.Send(new{action="add",name=name.Text.Trim(),login=login.Text.Trim()});
            else await enterprise.Send(new{action="add",name=name.Text.Trim(),login=login.Text.Trim(),password=password.Password});
        }
        finally{password.Clear();repeat.Clear();}
        await EnterpriseSettings();
    }
    string FirstTopupCondition(EnterpriseClient.Item plan){
        if(plan==null||plan.firstTopupAvailable==false||plan.minimumFirstTopupFen<=0||
           (plan.firstTopupAvailable==true&&!plan.firstTopupQualified.HasValue))return SettingText("暂未取得首笔充值达标情况。");
        return String.Format(SettingText(plan.firstTopupQualified==true?
            "首笔充值已达 {0} 要求。":"还需本企业首笔充值实际到账至少 {0}。"),Yuan(plan.minimumFirstTopupFen));
    }
    string GiftStatus(EnterpriseClient.Item plan){
        if(plan.verificationAvailable==false||!plan.verified.HasValue)return SettingText("暂未取得企业认证状态。");
        if(plan.voucherAvailable==false)return SettingText("暂未取得企业券记录。");
        if(plan.issued&&plan.verified==true)return plan.reportedRemaining>=0?
            String.Format(SettingText("企业已认证 · 企业专属券剩余 {0}，长期有效。"),Yuan(plan.remaining)):
            SettingText("暂未取得可用余额。");
        if(plan.claimedElsewhere)return SettingText("该营业执照已领取过企业专属抵扣券。");
        if(plan.verified==false)return SettingText("待识别营业执照。");
        return plan.firstTopupAvailable!=false&&plan.firstTopupQualified==true?SettingText("企业已认证（执照已识别并查重），录入至少 2 名员工后自动发券。"):SettingText("已认证");
    }
    async Task EnterpriseLicense(StackPanel body,Action<EnterpriseClient.Item> applyPlan,Action<Action> translate){
        var companyLabel=EnterpriseLabel("",BodySize);body.Children.Add(companyLabel);
        var companyInput=new TextBox{Text=account.company,MaxLength=100,Padding=new Thickness(8)};
        var companyField=ProfileField(companyInput,"");
        body.Children.Add(companyField);
        var note=EnterpriseLabel("",BodySize);
        note.TextWrapping=TextWrapping.Wrap;
        body.Children.Add(note);
        var topupCondition=EnterpriseLabel("",BodySize);topupCondition.TextWrapping=TextWrapping.Wrap;
        body.Children.Add(topupCondition);
        var row=new StackPanel{HorizontalAlignment=HorizontalAlignment.Left};
        body.Children.Add(row);
        var country=new TextBox{Text=enterpriseLanguageIndex==0?"中国":"CN",Width=300,MaxLength=2,ToolTip="注册国家或地区二字代码",Padding=new Thickness(6)};
        var countryLabel=EnterpriseLabel("",BodySize);row.Children.Add(countryLabel);
        row.Children.Add(ProfileField(country,"中国"));
        var fileLabel=EnterpriseLabel("",BodySize);row.Children.Add(fileLabel);
        countryLabel.Margin=fileLabel.Margin=new Thickness(0);country.Foreground=Ink("#707070");
        companyLabel.Foreground=countryLabel.Foreground=fileLabel.Foreground=Ink("#18324F");
        string selectedFile=null;
        var fileButton=Btn("",()=>{});
        fileButton.Width=300;fileButton.HorizontalContentAlignment=HorizontalAlignment.Left;
        fileButton.Padding=new Thickness(9,0,9,0);fileButton.Margin=new Thickness(0,4,0,12);
        fileButton.Height=fileButton.MinHeight=43;fileButton.BorderThickness=new Thickness(1);
        fileButton.Click+=(sender,args)=>{
            var picker=new Microsoft.Win32.OpenFileDialog{Title=SettingText("选择营业执照"),Filter="*.png, *.jpg, *.jpeg|*.png;*.jpg;*.jpeg"};
            if(picker.ShowDialog(this)!=true)return;
            selectedFile=picker.FileName;
            fileButton.Content=fileButton.Tag=System.IO.Path.GetFileName(selectedFile);
        };
        row.Children.Add(fileButton);
        var owner=account.id;
        EnterpriseClient.Item lastPlan=null;
        string noteKey=null;
        var recognize=CommandButton("",async()=>{
            if(!String.Equals(account.company,companyInput.Text.Trim(),StringComparison.Ordinal)){
                note.Text="企业名称请先在企业资料中确认。";note.Visibility=Visibility.Visible;return;
            }
            if(String.IsNullOrWhiteSpace(selectedFile)){fileButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;}
            BusinessOcr.Prepare();
            var region=country.Text.Trim()=="中国"?"CN":country.Text.Trim().ToUpperInvariant();
            string number;
            note.Visibility=Visibility.Visible;
            try{number=await BusinessOcr.RecognizeRegistration(selectedFile,region);}
            catch(Exception){noteKey="未能识别，请选择清晰的执照图片重试。";note.Text=SettingText(noteKey);return;}
            if(account==null||account.id!=owner||!body.IsLoaded)return;
            if(number==null){noteKey="未识别到唯一注册号，请截取执照号码所在区域重试。";note.Text=SettingText(noteKey);return;}
            if(!ConfirmEnterpriseAction(SettingText("营业执照"),
                String.Format(SettingText(@"注册地 {0}　注册号 {1}\n确认使用此号码查重？原图留在本机。").Replace(@"\n",Environment.NewLine),region,number),
                CashierText("确认提交")))return;
            if(account==null||account.id!=owner||!body.IsLoaded)return;
            var plan=await enterprise.Send(new{action="license_ocr",country=region,registration=number});
            if(account==null||account.id!=owner||!body.IsLoaded)return;
            lastPlan=plan;noteKey=null;applyPlan(plan);
        },true);
        recognize.Template=EnterpriseButtonFace;recognize.Margin=new Thickness(0,0,0,-3);
        row.Children.Add(recognize);
        translate(()=>{
            bool verificationUnknown=lastPlan!=null&&(lastPlan.verificationAvailable==false||!lastPlan.verified.HasValue);
            bool verified=lastPlan!=null&&!verificationUnknown&&lastPlan.verified==true;
            companyLabel.Text=verified?account.company+" · "+(enterpriseLanguageIndex==0?"营业执照识别和查重已完成":SettingText("已认证")):
                enterpriseLanguageIndex==0?"企业名称":SettingText("公司名称");
            companyLabel.Margin=verified?new Thickness(0,2,0,12):new Thickness(0,0,0,1);
            companyField.Visibility=row.Visibility=verified||verificationUnknown?Visibility.Collapsed:Visibility.Visible;
            fileLabel.Text=SettingText("营业执照");
            fileButton.Template=enterpriseLanguageIndex==0?EnterpriseFileFace:EnterpriseButtonFace;
            if(selectedFile==null){
                fileButton.Tag="未选择任何文件";
                fileButton.Content=enterpriseLanguageIndex==0?"选择文件　未选择任何文件":SettingText("选择营业执照");
            }
            note.Visibility=noteKey!=null||lastPlan!=null&&(verificationUnknown||
                lastPlan.voucherAvailable==false||lastPlan.issued&&!(lastPlan.reportedRemaining>=0))?Visibility.Visible:Visibility.Collapsed;
            topupCondition.Visibility=lastPlan!=null&&(lastPlan.firstTopupAvailable==false||
                lastPlan.firstTopupAvailable==true&&(!lastPlan.firstTopupQualified.HasValue||lastPlan.minimumFirstTopupFen<=0))?
                Visibility.Visible:Visibility.Collapsed;
            country.ToolTip=SettingText("注册国家或地区二字代码");
            topupCondition.Text=FirstTopupCondition(lastPlan);
            countryLabel.Text=SettingText("注册地");
            System.Windows.Automation.AutomationProperties.SetName(country,countryLabel.Text);
            recognize.Content=enterpriseLanguageIndex==0?"识别并核对":SettingText("识别营业执照");
            if(noteKey!=null)note.Text=SettingText(noteKey);
            else if(lastPlan!=null)note.Text=GiftStatus(lastPlan);
            else note.Text=String.Format(SettingText("录入至少 2 名员工并识别营业执照，可领 {0} 企业专属抵扣券。"),Yuan(500000));
        });
        try{
            var plan=await enterprise.Send(new{action="enterprise_plan"});
            UpdateGiftEntry(plan);
            if(account!=null&&account.id==owner){
                lastPlan=plan;
                noteKey=plan==null?"暂未取得企业认证状态。":null;
                applyPlan(plan);
            }
        }catch(Exception){
            if(account!=null&&account.id==owner){noteKey="暂时无法查询领券进度，请稍后重新打开设置。";note.Text=SettingText(noteKey);note.Visibility=Visibility.Visible;}
        }
    }
    Task EnterpriseWalletRecharge(long limit,DateTime start,DateTime end){
        var body=AccountPage("微信扫码充值");
        int session=enterprise.SessionRevision;
        Func<bool> current=()=>body.IsLoaded&&session==enterprise.SessionRevision;
        var expiry=new System.Windows.Threading.DispatcherTimer();
        body.Unloaded+=(sender,args)=>expiry.Stop();
        var amount=new TextBox{Margin=new Thickness(0,8,0,8),MaxLength=12};
        var notice=EnterpriseLabel("",BodySize);
        var checkout=new StackPanel();
        string noticeKey="";
        object[] noticeArguments=new object[0];
        var fixedLabels=new List<Action>();
        var checkoutLabels=new List<Action>();
        Action<List<Action>,Action> track=(list,update)=>{list.Add(update);update();};
        Action<string,object[]> setNotice=(key,arguments)=>{
            noticeKey=key;noticeArguments=arguments;
            notice.Text=String.Format(WalletText(noticeKey),noticeArguments);
        };
        enterprisePageLocaleRefresh=()=>{
            foreach(var update in fixedLabels)update();
            foreach(var update in checkoutLabels)update();
            notice.Text=String.Format(WalletText(noticeKey),noticeArguments);
        };
        var header=(DockPanel)body.Children[0];
        var heading=header.Children.OfType<TextBlock>().Single();
        var back=header.Children.OfType<Button>().Single();
        track(fixedLabels,()=>{heading.Text=WalletText("微信扫码充值");back.Content=WalletText("返回聊天");});
        string request=null;
        long previous=0;
        var amountLabel=EnterpriseLabel("");
        track(fixedLabels,()=>{
            amountLabel.Text=WalletText("充值金额（人民币）");
            System.Windows.Automation.AutomationProperties.SetName(amount,amountLabel.Text);
        });
        body.Children.Add(amountLabel);
        body.Children.Add(amount);
        var submit=CommandButton("",async()=>{
            if(!current())return;
            decimal yuan;
            var culture=CultureInfo.GetCultureInfo(Language.IetfLanguageTag);
            if((!Decimal.TryParse(amount.Text,NumberStyles.AllowDecimalPoint,culture,out yuan)&&
                !Decimal.TryParse(amount.Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out yuan))||
                yuan<=0||yuan>limit/100m||
                Decimal.Truncate(yuan*100m)!=yuan*100m){
                setNotice("请输入有效金额，最高 {0}。",new object[]{Yuan(limit)});
                return;
            }
            long fen=(long)(yuan*100m);
            if(request==null){request=Guid.NewGuid().ToString("N");previous=fen;amount.IsReadOnly=true;}
            if(fen!=previous)return;
            var order=await enterprise.Send(new{action="wallet_topup_create",request_id=request,amount=fen});
            if(!current())return;
            expiry.Stop();
            checkout.Children.Clear();
            checkoutLabels.Clear();
            if(order==null||String.IsNullOrWhiteSpace(order.reference)){
                setNotice("未收到充值订单号，请在本页重试。",new object[0]);
                return;
            }
            var referenceLabel=EnterpriseLabel("");
            var totalLabel=EnterpriseLabel("");
            track(checkoutLabels,()=>referenceLabel.Text=WalletText("商户订单号")+"　"+order.reference);
            track(checkoutLabels,()=>totalLabel.Text=WalletText("应付")+"　"+Yuan(fen));
            checkout.Children.Add(referenceLabel);
            checkout.Children.Add(totalLabel);
            Image qr=null;
            long remaining=order.expires.GetValueOrDefault()-DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(order.checkoutState=="READY"&&order.providerState=="NOTPAY"&&order.amount==fen&&
                remaining>0&&remaining<=7200&&NativeWechatCode(order.codeUrl)){
                using(var stream=new MemoryStream(InviteQr(order.codeUrl))){
                    var image=new System.Windows.Media.Imaging.BitmapImage();
                    image.BeginInit();
                    image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    image.StreamSource=stream;
                    image.EndInit();
                    qr=new Image{Source=image,Width=192,Height=192,HorizontalAlignment=HorizontalAlignment.Left};
                    checkout.Children.Add(qr);
                }
                setNotice("请用微信扫一扫，核对收款方和金额后付款。",new object[0]);
                expiry=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(remaining)};
                expiry.Tick+=(sender,args)=>{
                    expiry.Stop();
                    if(!current()||qr.Visibility!=Visibility.Visible)return;
                    qr.Visibility=Visibility.Collapsed;
                    setNotice("未取得二维码，请先查询原单。",new object[0]);
                };
                expiry.Start();
            }else setNotice("未取得二维码，请先查询原单。",new object[0]);
            var query=CommandButton("",async()=>{
                if(!current())return;
                var result=await enterprise.Send(new{action="wallet_topup_status",reference=order.reference});
                if(!current())return;
                if(result==null||result.reference!=order.reference)throw new InvalidDataException("充值订单不一致。");
                if(qr!=null&&result.providerState!="NOTPAY"){expiry.Stop();qr.Visibility=Visibility.Collapsed;}
                if(result.providerState=="SUCCESS"&&result.wallet!=null&&result.wallet.availableBalance.HasValue){
                    await EnterpriseBills(start,end);
                    if(session!=enterprise.SessionRevision)return;
                    ShowLocalizedNotice(()=>String.Format(WalletText("充值已入账，可用余额 {0}。"),Yuan(result.wallet.availableBalance.Value)));
                }else setNotice(result.providerState=="NOTPAY"&&qr!=null&&qr.Visibility==Visibility.Visible?"待付款":"该笔充值尚未确认到账。",new object[0]);
            },false,current);
            track(checkoutLabels,()=>query.Content=WalletText("查询充值结果"));
            checkout.Children.Add(query);
        },true,current);
        track(fixedLabels,()=>submit.Content=WalletText("生成微信二维码"));
        body.Children.Add(submit);
        body.Children.Add(notice);
        body.Children.Add(checkout);
        var walletBack=CommandButton("",()=>EnterpriseBills(start,end));
        track(fixedLabels,()=>walletBack.Content=WalletText("返回钱包"));
        body.Children.Add(walletBack);
        return Task.CompletedTask;
    }

    static readonly string[][] enterpriseWalletRows=Read("enterprise.wallet.locales").Replace("\r","")
        .Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(row=>row.Split('|')).ToArray();
    Action enterprisePageLocaleRefresh;
    string WalletText(string text){
        if(text=="用量待核对")return MeetingText(text);
        if(enterpriseLanguageIndex!=0){
            switch(text){
                case "事项": text="服务事项";break;
                case "状态": text="付款状态";break;
                case "订单净额": text="扣退款后";break;
                case "时间": text="发生时间";break;
                case "券额变动": case "服务余额变动": case "变动金额": text="本笔变动";break;
                case "剩余券额": case "剩余服务余额": case "变动后余额": text="交易后余额";break;
                case "暂无关联流水": text="暂无关联流水。";break;
                case "暂未取得企业储值余额。": text="暂未取得储值余额";break;
            }
        }
        return EnterpriseLocaleText(enterpriseWalletRows,text);
    }
    static readonly ControlTemplate WalletCalendarButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Grid Background='Transparent'>
  <Path Stroke='#18324f' StrokeThickness='1' HorizontalAlignment='Center' VerticalAlignment='Center'
        Data='M 0.5,2.5 H 10.5 V 11.5 H 0.5 Z M 0.5,4.5 H 10.5 M 2.5,0.5 V 3 M 8.5,0.5 V 3'/>
 </Grid>
</ControlTemplate>");
    Window activeLedgerDialog;
    void ShowLedgerDialog(Window dialog){
        var host=(Panel)Content;
        var shade=new Border{Background=Ink("#66173551")};
        shade.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=host});
        shade.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=host});
        var overlay=new Canvas{Height=0,ClipToBounds=false,Children={shade}};
        DockPanel.SetDock(overlay,Dock.Top);
        Panel.SetZIndex(overlay,1000);
        host.Children.Insert(0,overlay);
        activeLedgerDialog=dialog;
        try{dialog.ShowDialog();}
        finally{activeLedgerDialog=null;host.Children.Remove(overlay);}
    }
    static string WalletDisplayNumber(EnterpriseClient.Item entry){
        if(entry==null||String.IsNullOrWhiteSpace(entry.reference))return "—";
        return System.Text.RegularExpressions.Regex.IsMatch(entry.displayNo??"", @"\A[A-Z]{1,2}[0-9]+\z")
            ?entry.displayNo:entry.reference;
    }
    void ShowAssetLedger(string asset,EnterpriseClient.Item[] movements){
        bool coupon=asset=="企业抵扣券",pack=asset=="服务包余额";
        var names=new[]{"时间","关联单号",coupon?"来源或用途":"事项",
            coupon?"券额变动":pack?"服务余额变动":"变动金额",
            coupon?"剩余券额":pack?"剩余服务余额":"变动后余额","币种"};
        int[] widths=coupon?new[]{84,68,133,78,68,41}:pack?new[]{84,68,81,94,94,51}:new[]{100,80,50,81,96,65};
        bool wideAmounts=movements!=null&&movements.Any(m=>m!=null&&
            (m.delta>=10000000||m.delta<=-10000000||m.balanceAfter>=10000000||m.balanceAfter<=-10000000));
        // Keep large amounts together when the vertical scrollbar takes part of the table width.
        if(wideAmounts)widths=new[]{78,64,75,96,92,49};
        bool bankRows=!coupon&&!pack&&movements!=null&&movements.Any(m=>m!=null&&
            (m.kind=="bank_credit"||m.kind=="bank_reversal"));
        if(bankRows)widths=new[]{74,94,84,88,84,48};
        bool longReference=movements!=null&&movements.Any(m=>WalletDisplayNumber(m).Length>12);
        bool compactReference=!longReference&&!bankRows&&!wideAmounts&&(coupon||pack)&&
            movements!=null&&movements.Any(m=>WalletDisplayNumber(m).Length>=8);
        if(longReference){
            // Use the spare label width first. Keep both monetary columns intact.
            widths=wideAmounts?new[]{74,113,53,97,91,44}:
                bankRows?new[]{74,116,84,72,79,47}:
                coupon?new[]{74,115,99,72,68,44}:new[]{74,106,60,94,94,44};
        }
        if(compactReference&&coupon)widths=new[]{74,93,124,72,65,44};
        if(compactReference&&pack){widths[1]+=8;widths[2]-=8;}
        bool tightCells=longReference||bankRows||(compactReference&&coupon);
        var kinds=coupon?new Dictionary<string,string>{{"issue","企业专属抵扣券发放"},{"redeem","抵扣券核销"},{"refund","抵扣券退回"}}:
            pack?new Dictionary<string,string>{{"purchase","购入服务包"},{"spend","服务包抵扣"},{"refund","服务包退回"},{"reversal","服务包冲正"}}:
            new Dictionary<string,string>{{"debit","支出"},{"refund","退款"},{"wechat","微信充值"},{"owner_credit","补充值"},{"bank_credit","对公到账充值"},{"bank_reversal","对公充值冲正"}};
        var dialog=new Window{Owner=this,Title=enterpriseLanguageIndex==0?asset+"明细":WalletText(asset)+" · "+WalletText("明细"),FontFamily=NativeTypeface,FontSize=BodySize,
            Language=Language,FlowDirection=FlowDirection,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,Width=Math.Min(500,Math.Min(ActualWidth,SystemParameters.WorkArea.Width)*.9),
            MaxHeight=Math.Min(ActualHeight,SystemParameters.WorkArea.Height)*.9,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Brushes.Transparent,AllowsTransparency=true};
        var content=new StackPanel{Margin=new Thickness(13)};
        dialog.Content=new Border{Child=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            BorderBrush=Ink("#C6D7E9"),BorderThickness=new Thickness(1),Background=Brushes.White,CornerRadius=new CornerRadius(10)};
        var heading=EnterpriseLabel(dialog.Title,SectionSize,true);
        heading.Margin=new Thickness(0,0,0,10);content.Children.Add(heading);
        Action<string[],bool> append=(cells,header)=>{
            var grid=new Grid{MinHeight=36,Background=header?Ink("#EDF4FD"):Brushes.White};
            if(coupon){
                grid.SnapsToDevicePixels=false;
                if(header)grid.Background=Brushes.Transparent;
            }
            for(int i=0;i<cells.Length;i++){
                // When the scrollbar takes space, let the wrapping order reference absorb it.
                bool keepWidth=enterpriseLanguageIndex==0&&!coupon&&!pack&&longReference&&i!=1;
                grid.ColumnDefinitions.Add(new ColumnDefinition{
                    Width=new GridLength(widths[i],keepWidth?GridUnitType.Pixel:GridUnitType.Star)});
                var cell=EnterpriseLabel(cells[i],BodySize,header);
                cell.TextWrapping=TextWrapping.Wrap;cell.VerticalAlignment=VerticalAlignment.Center;
                if(!header&&i==2&&longReference&&(pack||coupon)){
                    var original=cells[i];
                    var split=original=="购入服务包"?"购入\n服务包":
                        original=="企业专属抵扣券发放"?"企业专属\n抵扣券发放":null;
                    if(split!=null){
                        cell.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                        double singleLine=cell.DesiredSize.Width-cell.Margin.Left-cell.Margin.Right;
                        System.Windows.Automation.AutomationProperties.SetName(cell,original);
                        cell.SizeChanged+=(sender,args)=>{
                            string text=cell.ActualWidth<singleLine?split:original;
                            if(cell.Text!=text)cell.Text=text;
                        };
                    }
                }
                // Preserve the approved column starts while allowing the last currency glyph to fit.
                double inset=tightCells?3:wideAmounts?4:coupon&&i==5?1:8;
                cell.Margin=new Thickness(inset,4,tightCells?1:wideAmounts?2:coupon||pack?0:8,4);cell.Foreground=Ink("#18324F");
                if(!header&&i==1&&cells[i]!="—"){
                    cell.ToolTip=cells[i];
                    System.Windows.Automation.AutomationProperties.SetName(cell,cells[i]);
                }
                if(!header&&i!=2)cell.FlowDirection=FlowDirection.LeftToRight;
                Grid.SetColumn(cell,i);grid.Children.Add(cell);
            }
            var frame=new Border{Child=grid,BorderThickness=new Thickness(0,0,0,1),
                BorderBrush=Ink("#E1E9F3")};
            if(coupon){
                frame.SnapsToDevicePixels=true;
                if(header)frame.Background=Ink("#EDF4FD");
            }
            content.Children.Add(frame);
        };
        append(names.Select(WalletText).ToArray(),true);
        bool unavailable=movements==null,hasRows=false;
        foreach(var entry in movements??new EnterpriseClient.Item[0]){
            string kind;
            if(entry==null||entry.currency!="CNY"||entry.occurred<=0||entry.occurred>253402271999L||
               !entry.delta.HasValue||entry.delta==0||(entry.kind=="owner_credit"&&(entry.delta<0||String.IsNullOrWhiteSpace(entry.reference)))||
               !kinds.TryGetValue(entry.kind??"",out kind)){
                unavailable=true;continue;
            }
            var date=DateTimeOffset.FromUnixTimeSeconds(entry.occurred).ToOffset(TimeSpan.FromHours(8)).DateTime;
            string change=(entry.delta>0?"+":"−")+Math.Abs(entry.delta.Value/100m).ToString("N2",CultureInfo.InvariantCulture);
            string after=entry.balanceAfter.HasValue?(entry.balanceAfter.Value/100m).ToString("N2",CultureInfo.InvariantCulture):"—";
            hasRows=true;
            append(new[]{enterpriseLanguageIndex==0?date.ToString("M 月 d 日"):Day(date),
                WalletDisplayNumber(entry),WalletText(kind),change,after,WalletText("人民币")},false);
        }
        if(unavailable||!hasRows){
            string message=hasRows?"部分关联流水暂未取得。":unavailable?"暂未取得关联流水。":"暂无关联流水";
            content.Children.Add(EnterpriseLabel(WalletText(message),BodySize));
        }
        var close=WalletDetailButton(WalletText("关闭"),()=>dialog.Close());
        close.Margin=new Thickness(0);close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Left;
        content.Children.Add(close);ShowLedgerDialog(dialog);
    }
    void ShowOrderLedger(string[] values,List<string[]> flows,bool known,string displayNo,EnterpriseClient.MeetingBillUsage meetingUsage){
        var form=new StackPanel{Margin=new Thickness(13)};
        var dialog=new Window{Owner=this,Title=WalletText("订单明细"),FontFamily=NativeTypeface,FontSize=BodySize,
            Language=Language,FlowDirection=FlowDirection,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
            MaxWidth=Math.Min(displayNo.Length>12?500:382,Math.Min(ActualWidth,SystemParameters.WorkArea.Width)*.94),
            MaxHeight=Math.Min(ActualHeight,SystemParameters.WorkArea.Height)*.9,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brushes.Transparent,AllowsTransparency=true};
        dialog.Content=new Border{MaxWidth=dialog.MaxWidth,
            Child=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            BorderBrush=Ink("#C6D7E9"),BorderThickness=new Thickness(1),Background=Brushes.White,CornerRadius=new CornerRadius(10)};
        Func<string,int,bool,Thickness,TextBlock> add=(text,size,bold,margin)=>{
            var label=EnterpriseLabel(text,size,bold);
            label.TextWrapping=TextWrapping.Wrap;label.Margin=margin;label.Foreground=Ink("#18324F");
            if(!bold&&size==BodySize){
                label.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
                label.LineHeight=16;
            }
            form.Children.Add(label);return label;
        };
        add(dialog.Title,17,true,new Thickness(0,1,0,14));
        var names=new[]{"日期","单号","事项","状态","订单净额","币种"};
        for(int i=0;i<names.Length;i++){
            add(WalletText(names[i]),BodySize,false,new Thickness(0));
            var field=add(i==1?displayNo:i==2?LocalizedBusinessName(values[i]):i==3?WalletText(values[i]):values[i],BodySize,false,new Thickness(40,0,0,0));
            if(dialog.FlowDirection==FlowDirection.RightToLeft&&i!=2&&i!=3){
                field.FlowDirection=FlowDirection.LeftToRight;
                field.TextAlignment=TextAlignment.Right;
            }
        }
        if(meetingUsage!=null){
            add(MeetingText("会议 AI 用量"),SectionSize,true,new Thickness(0,12,0,8));
            if(!String.IsNullOrWhiteSpace(meetingUsage.model)){
                var model=add(meetingUsage.model,BodySize,false,new Thickness(40,0,0,0));
                model.FlowDirection=FlowDirection.LeftToRight;
                if(dialog.FlowDirection==FlowDirection.RightToLeft)model.TextAlignment=TextAlignment.Right;
            }
            var input=meetingUsage.inputTokens;
            var output=meetingUsage.outputTokens;
            var total=meetingUsage.totalTokens;
            if(input.HasValue&&output.HasValue&&input>=0&&output>=0&&input<=long.MaxValue-output&&total==input+output){
                var counts=String.Format(CultureInfo.InvariantCulture,"{0} {1} · {2} {3} · {4} Token",
                    EnterpriseAccountText("输入"),input,EnterpriseAccountText("输出"),output,total);
                add(counts,BodySize,false,new Thickness(40,0,0,0));
            }else add(MeetingText("用量待核对"),BodySize,false,new Thickness(40,0,0,0));
        }
        add(WalletText("关联流水"),SectionSize,true,new Thickness(0,12,0,14));
        var rows=flows.Where(x=>x[1]==values[1]).ToArray();
        Action<string[]> movement=fields=>{
            var line=new Grid{Margin=new Thickness(24,0,0,0)};
            var bullet=EnterpriseLabel("•",BodySize,false);
            var text=EnterpriseLabel(String.Join(" · ",fields),BodySize,false);
            if(dialog.FlowDirection==FlowDirection.RightToLeft&&fields.Length>1){
                // Keep dates, references and signed amounts intact within the RTL row.
                text.Inlines.Clear();
                for(int i=0;i<fields.Length;i++){
                    if(i>0)text.Inlines.Add(new System.Windows.Documents.Run(" · "));
                    var part=new System.Windows.Documents.Run(fields[i]);
                    if(i!=2)part.FlowDirection=FlowDirection.LeftToRight;
                    text.Inlines.Add(part);
                }
            }
            bullet.Foreground=text.Foreground=Ink("#18324F");
            bullet.Margin=new Thickness(0);
            text.TextWrapping=TextWrapping.Wrap;text.Margin=new Thickness(16,0,0,0);
            bullet.LineStackingStrategy=text.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            bullet.LineHeight=text.LineHeight=16;
            line.Children.Add(bullet);line.Children.Add(text);form.Children.Add(line);
        };
        foreach(var row in rows){
            var parts=row.Select((v,i)=>i==1?displayNo:i==2?WalletText(v):v).ToArray();
            if(parts.Length==6&&!String.IsNullOrEmpty(parts[5])){
                parts[4]+="\u00a0·\u00a0"+parts[5];
                movement(parts.Take(5).ToArray());
            }else movement(parts);
        }
        if(rows.Length==0)movement(new[]{WalletText(known?"暂无关联流水":"暂未取得关联流水。")});
        var close=WalletDetailButton(WalletText("关闭"),()=>dialog.Close());
        close.Margin=new Thickness(0,12,0,0);close.IsCancel=true;form.Children.Add(close);
        dialog.ContentRendered+=(sender,args)=>close.Focus();
        ShowLedgerDialog(dialog);
    }
    static Button WalletDetailButton(string label,Action click){
        var button=Btn(label,click);
        button.Template=EnterpriseButtonFace;
        button.BorderBrush=Ink("#B9CCE3");button.Foreground=Ink("#18324F");
        button.Height=button.MinHeight=32;button.Padding=new Thickness(12,3,12,3);
        button.Margin=new Thickness(4,5,4,4);
        return button;
    }
    Task EnterpriseBills(DateTime start,DateTime end){return EnterpriseBillsForOrder(start,end,null);}
    static bool QuotedCustomOrder(EnterpriseClient.Item order){
        return order!=null&&order.service=="custom"&&!String.IsNullOrWhiteSpace(order.reference)&&
            !String.IsNullOrWhiteSpace(order.subject)&&order.price>0&&order.couponDeduction>=0&&
            order.couponDeduction<order.price&&order.netFee==order.price-order.couponDeduction&&
            order.paid==0&&order.refunded==0&&order.currency=="CNY";
    }
    void WalletValue(TextBlock target,string caption,string value){
        System.Windows.Automation.AutomationProperties.SetName(target,caption+value);
        if(enterpriseLanguageIndex!=14){target.Text=caption+value;return;}
        target.Inlines.Clear();
        if(!String.IsNullOrEmpty(caption))target.Inlines.Add(caption);
        target.Inlines.Add(new System.Windows.Documents.Run(value){FlowDirection=FlowDirection.LeftToRight});
    }
    void StageLocale(Action update){
        update();
        enterprisePageLocaleRefresh+=update;
    }
    TextBlock StageLabel(string key,int size=BodySize,bool bold=false){
        var label=EnterpriseLabel(key,size,bold);
        StageLocale(()=>label.Text=EnterpriseAccountText(key));
        return label;
    }
    void CustomOrderPage(EnterpriseClient.Item order,DateTime start,DateTime end,int session,bool userRange=false){
        if(account==null||account.role!="admin"||!account.canReadBills||session!=enterprise.SessionRevision||!QuotedCustomOrder(order))return;
        var page=AccountPage("我的应用");
        page.Children[0].Visibility=page.Children[1].Visibility=Visibility.Collapsed;
#if UNIFIED
        WatchStage(page,order,start,end,userRange);
#endif
        var pageTitle=StageLabel("确认订单并付款",PageSize,true);
        pageTitle.Margin=new Thickness(0,0,0,8);page.Children.Add(pageTitle);
        var detail=new StackPanel();
        var orderCard=new Border{Child=detail,MaxWidth=550,Background=Ink("#F8FBFF"),HorizontalAlignment=HorizontalAlignment.Left,
            Margin=new Thickness(0,6,0,14),BorderThickness=new Thickness(1),Padding=new Thickness(12,10,12,10),BorderBrush=Ink("#DBE6F3"),CornerRadius=new CornerRadius(10)};
        orderCard.SetBinding(FrameworkElement.WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=page});
        page.Children.Add(orderCard);
        var orderHeading=EnterpriseLabel(order.subject,SectionSize,true);
        orderHeading.Margin=new Thickness(4,4,4,14);detail.Children.Add(orderHeading);
        Action<string,string,bool,long?> addLine=(label,value,bold,fen)=>{
            var line=new DockPanel();
            var amount=EnterpriseLabel(value,bold?DialogSize:BodySize,bold);
            if(fen.HasValue)StageLocale(()=>amount.Text=value+EnterprisePriceReference(fen.Value));
            amount.Foreground=Ink(bold?"#164E9C":"#18324F");
            amount.TextWrapping=TextWrapping.Wrap;
            if(label!="本期交付"){
                amount.FlowDirection=FlowDirection.LeftToRight;
                StageLocale(()=>amount.TextAlignment=enterpriseLanguageIndex==14?TextAlignment.Left:TextAlignment.Right);
            }else amount.TextAlignment=TextAlignment.Right;
            var caption=StageLabel(label);caption.Foreground=Ink("#18324F");
            caption.Margin=amount.Margin=new Thickness(4,3.75,4,3.75);
            Add(line,caption,Dock.Left);
            line.Children.Add(amount);detail.Children.Add(line);
        };
#if UNIFIED
        addLine("付款企业",UnifiedOwner(account.org),false,null);
#endif
        addLine("本期交付",order.summary??"—",false,null);
        addLine("本期款",Yuan(order.price),false,order.price);
        addLine("可用抵扣","−"+Yuan(order.couponDeduction),false,-order.couponDeduction);
        addLine("本期应付 · 人民币",Yuan(order.netFee),true,order.netFee);
        var scope=EnterpriseLabel(order.content??order.summary??order.subject);scope.Visibility=Visibility.Collapsed;
        const string scopeTitle="查看报价和交付范围";
        var scopeMarker=EnterpriseLabel("＋",14);
        scopeMarker.Width=13;
        scopeMarker.VerticalAlignment=VerticalAlignment.Center;
        var scopeHeading=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        scopeHeading.Children.Add(scopeMarker);
        scopeHeading.Children.Add(StageLabel(scopeTitle));
        var scopeToggle=Btn(scopeTitle,()=>{
            bool open=scope.Visibility!=Visibility.Visible;
            scope.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            scopeMarker.Text=open?"−":"＋";
        });
        scopeToggle.Content=scopeHeading;
        StageLocale(()=>System.Windows.Automation.AutomationProperties.SetName(scopeToggle,EnterpriseAccountText(scopeTitle)));
        scopeToggle.HorizontalAlignment=HorizontalAlignment.Stretch;scopeToggle.HorizontalContentAlignment=HorizontalAlignment.Left;
        scopeToggle.Height=50;scopeToggle.Padding=new Thickness(16,0,16,0);scopeToggle.Margin=new Thickness(0,0,0,12);
        scopeToggle.Foreground=Ink("#18324F");
        page.Children.Add(scopeToggle);
        page.Children.Add(scope);
        var actions=new WrapPanel();
        var returnToApps=CommandButton("返回应用",EnterpriseMyApplications);
        returnToApps.Foreground=Ink("#18324F");returnToApps.BorderBrush=Ink("#B9CCE3");
        actions.Children.Add(returnToApps);
        var confirm=CommandButton("确认并付款",async()=>{
            if(session!=enterprise.SessionRevision||!page.IsLoaded||!QuotedCustomOrder(order))return;
#if UNIFIED
            await RenderEnterpriseBills(start,end,order.reference,null,null,userRange,false,null,order);
#else
            await EnterpriseBillsForOrder(start,end,order.reference);
#endif
        },true);
        actions.Children.Add(confirm);
        StageLocale(()=>{returnToApps.Content=EnterpriseAccountText("返回应用");confirm.Content=EnterpriseAccountText("确认并付款");});
        foreach(Button action in actions.Children){
            action.Template=EnterpriseButtonFace;
            action.Margin=new Thickness(0,0,8,0);action.MinHeight=32;action.Height=32;action.Padding=new Thickness(12,4,12,4);
        }
        page.Children.Add(actions);
    }
    Task EnterpriseBillsForOrder(DateTime start,DateTime end,string currentOrder,
            EnterpriseClient.Item purchase=null,EnterpriseClient.Item quoteAtPurchase=null,bool userRange=false,bool storedRecheck=false){
        return RenderEnterpriseBills(start,end,currentOrder,purchase,quoteAtPurchase,userRange,storedRecheck,null);
    }
    async Task RenderEnterpriseBills(DateTime start,DateTime end,string currentOrder,
            EnterpriseClient.Item purchase,EnterpriseClient.Item quoteAtPurchase,bool userRange,bool storedRecheck,StackPanel giftPage,
            EnterpriseClient.Item reviewedStage=null){
        if(end<start||(end-start).TotalDays>365){ShowLocalizedNotice(()=>WalletText("请选择起止顺序正确、最多 366 天的区间。"));return;}
        var routeCurrent=BeginEnterpriseNavigation();
        int session=enterprise.SessionRevision;
        var profile=await enterprise.Send(new{action="me"});
        if(!routeCurrent()||(giftPage!=null&&!enterpriseLayout.Children.OfType<ScrollViewer>()
                .Any(view=>ReferenceEquals(view.Content,giftPage))))return;
#if UNIFIED
        if(!SameMember(profile,account))throw new UnauthorizedAccessException();
#endif
        // Leave the current receipt and its read-only retry action mounted until both reads finish.
        EnterpriseClient.Item refreshedBills=null,refreshedReceipt=null;
        if(reviewedStage!=null&&profile.canReadBills){
            var previous=enterpriseLayout.Children.OfType<ScrollViewer>().FirstOrDefault();
            refreshedBills=await enterprise.Send(new{action="bills",from=Day(start),to=Day(end)});
            if(!routeCurrent()||!enterpriseLayout.Children.Contains(previous))return;
            if(refreshedBills==null)throw new InvalidDataException("BILLS_UNAVAILABLE");
        }else if(storedRecheck&&profile.canReadBills){
            if(purchase==null||String.IsNullOrWhiteSpace(currentOrder)||purchase.reference!=currentOrder)
                throw new InvalidDataException("ORDER_SCOPE_MISMATCH");
            var previousPage=enterpriseLayout.Children.OfType<ScrollViewer>().FirstOrDefault();
            refreshedBills=await enterprise.Send(new{action="bills",from=Day(start),to=Day(end)});
            if(!routeCurrent()||!enterpriseLayout.Children.Contains(previousPage))return;
            if(refreshedBills==null)throw new InvalidDataException("BILLS_UNAVAILABLE");
            var open=(refreshedBills.pendingOrders??new EnterpriseClient.Item[0]).SingleOrDefault(x=>x.reference==currentOrder);
            if(open==null&&(purchase.storedPaymentAvailable||refreshedBills.paymentStatusAvailable)){
                refreshedReceipt=await ReadServicePayment(purchase,currentOrder);
                if(!routeCurrent()||!enterpriseLayout.Children.Contains(previousPage))return;
            }
        }
        account=profile;
        var body=AccountPage("钱包与账单");
        if(purchase!=null)HighlightNavigation(IsBrandService(purchase.service)?"设置管理":
            BusinessName(purchase.service=="seat_add"?"maintenance":purchase.service));
        var localeUpdates=new List<Action>();
        Action<Action> translate=update=>{localeUpdates.Add(update);update();};
        enterprisePageLocaleRefresh=()=>{
            if(!enterpriseLayout.Children.OfType<ScrollViewer>().Any(view=>ReferenceEquals(view.Content,body)))return;
            foreach(var update in localeUpdates)update();
        };
        var walletHeader=(DockPanel)body.Children[0];
        var heading=walletHeader.Children.OfType<TextBlock>().Single();
        var back=walletHeader.Children.OfType<Button>().Single();
        if(purchase==null)heading.Margin=new Thickness(0,0,0,8);
        translate(()=>{heading.Text=WalletText("钱包与账单");back.Content=WalletText("返回聊天");});
        Func<string,int,TextBlock> walletLabel=(key,size)=>{
            var label=EnterpriseLabel("",size,size==SectionSize);
            translate(()=>label.Text=WalletText(key));
            return label;
        };
        Action<string,int> addWalletLabel=(key,size)=>body.Children.Add(walletLabel(key,size));
        Func<Action,Button> detailsButton=click=>{
            var detail=WalletDetailButton("",click);
            translate(()=>detail.Content=WalletText("查看明细"));
            return detail;
        };
        if(!account.canReadBills){addWalletLabel("管理员尚未开放账单查看权限。",BodySize);return;}
        var data=refreshedBills??await enterprise.Send(new{action="bills",from=Day(start),to=Day(end)});
        if(session!=enterprise.SessionRevision||
           !enterpriseLayout.Children.OfType<ScrollViewer>().Any(view=>ReferenceEquals(view.Content,body)))return;
        var today=BeijingToday();
        var month=new DateTime(today.Year,today.Month,1);
        var monday=today.AddDays(-(((int)today.DayOfWeek+6)%7));
        var assets=new Grid{Margin=new Thickness(0,6,0,12),MinHeight=131};
        assets.ColumnDefinitions.Add(new ColumnDefinition());assets.ColumnDefinitions.Add(new ColumnDefinition());
        var stored=ServicePath(assets,0);var accrued=ServicePath(assets,1);
        if(purchase==null)body.Children.Add(assets);
        else{stored=body;accrued=body;}
        if(data.wallet!=null&&data.wallet.availableBalance.HasValue){
            stored.Children.Add(walletLabel("储值余额",BodySize));
            var available=EnterpriseLabel("",SectionSize,true);
            translate(()=>available.Text=WalletText("人民币")+" "+Yuan(data.wallet.availableBalance.Value)+
                (System.Text.RegularExpressions.Regex.IsMatch(data.wallet.storedUsdt??"",@"\A[0-9]{1,12}\.[0-9]{2}\z")?"　USDT "+data.wallet.storedUsdt:""));
            stored.Children.Add(available);
            if(purchase==null){
                available.Margin=new Thickness(4,1,4,7);
                stored.Children.Add(detailsButton(()=>{
                    if(session==enterprise.SessionRevision&&body.IsLoaded)ShowAssetLedger("储值余额",data.storedMovements);
                }));
            }
        }
#if UNIFIED
        else if(purchase==null){
            stored.Children.Add(walletLabel("储值余额",BodySize));
            stored.Children.Add(walletLabel("暂未取得企业储值余额。",BodySize));
            var refreshBalance=CommandButton("",()=>EnterpriseBills(start,end));
            translate(()=>refreshBalance.Content=WalletText("刷新"));
            stored.Children.Add(refreshBalance);
        }
#endif
        if(purchase!=null){
            var matched=(data.pendingOrders??new EnterpriseClient.Item[0]).SingleOrDefault(x=>x.reference==currentOrder);
            if(storedRecheck&&matched==null){
                // paymentStatusAvailable describes the external statement provider.
                // Stored receipts are read from the original account ledger independently.
                if(purchase.storedPaymentAvailable||data.paymentStatusAvailable){
                    var receipt=refreshedReceipt;
                    if(StoredPaymentMatches(receipt,purchase)){
                        body.Children.Add(EnterpriseLabel(WalletDisplayNumber(purchase)));
                        body.Children.Add(EnterpriseLabel(CashierText("已支付")+" · "+Yuan(receipt.paid),BodySize,true));
                        var service=purchase.service=="seat_add"||purchase.service=="enterprise_plan"?"maintenance":purchase.service;
                        body.Children.Add(CommandButton(CashierText("返回服务"),()=>IsBrandService(service)?EnterpriseSettings():EnterpriseServices(service)));
                        return;
                    }
                }
                body.Children.Add(EnterpriseLabel(WalletDisplayNumber(purchase)));
                body.Children.Add(EnterpriseLabel(CashierText("订单状态已变化，请核对原单。")));
                body.Children.Add(RequeryStoredPayment(body,purchase,session));
                body.Children.Add(CommandButton(WalletText("钱包与账单"),()=>EnterpriseBills(start,end)));
                return;
            }
            if(IsBrandService(purchase.service)){
                if(matched==null||matched.service!=purchase.service||matched.subject!=purchase.subject||
                   matched.price!=purchase.price||matched.refunded!=0||matched.paid<0||matched.couponDeduction<0||
                   (quoteAtPurchase!=null&&(matched.netFee!=quoteAtPurchase.netFee||matched.couponDeduction!=quoteAtPurchase.couponDeduction))||
                   matched.netFee!=matched.price-matched.couponDeduction||matched.netFee<=matched.paid)
                    throw new InvalidDataException("WALLET_BRAND_ORDER_MISMATCH");
                WalletPaymentActions(body,data,matched,matched,session,translate,storedRecheck);
                return;
            }
            if(matched==null||matched.service!=purchase.service||matched.price!=purchase.price||
               matched.paid!=0||matched.refunded!=0||
               (matched.netFee>0?matched.netFee:matched.price)!=(quoteAtPurchase.netFee>0?quoteAtPurchase.netFee:quoteAtPurchase.price)||
               (matched.service=="seat_add"&&matched.seatOrderState!="pending")||
               (matched.service=="enterprise_plan"&&(matched.periodStart!=purchase.periodStart||
                matched.periodEnd!=purchase.periodEnd||matched.quoteVersion!=purchase.quoteVersion||
                matched.periodState!="pending"||matched.periodCovered)))
                throw new InvalidDataException("WALLET_ORDER_MISMATCH");
            if(matched.couponDeduction!=quoteAtPurchase.couponDeduction||
               (quoteAtPurchase.benefit!=null&&matched.benefit!=quoteAtPurchase.benefit))
                throw new InvalidDataException("WALLET_DISCOUNT_MISMATCH");
            matched.units=purchase.units;
            WalletPaymentActions(body,data,matched,quoteAtPurchase,session,translate,storedRecheck);
            return;
        }
        if(data.walletTopupLimit>0){
            var recharge=CommandButton("",()=>EnterpriseWalletRecharge(data.walletTopupLimit,start,end));
            translate(()=>recharge.Content=WalletText("微信扫码充值"));
            body.Children.Add(recharge);
        }
        if(data.walletTopups!=null&&data.walletTopups.Length>0){
            addWalletLabel("储值充值流水",SectionSize);
            foreach(var entry in data.walletTopups){
                var time=new DateTime(1970,1,1).AddSeconds(entry.occurred).AddHours(8);
                body.Children.Add(EnterpriseLabel(time.ToString("yyyy-MM-dd HH:mm")+"　"+entry.reference+"　+"+Yuan(entry.amount),BodySize));
            }
        }
        var outstanding=EnterpriseLabel("",SectionSize,true);
        translate(()=>outstanding.Text=WalletText("当前未付")+"　"+Yuan(data.outstanding));
        accrued.Children.Add(walletLabel("服务包余额",BodySize));
        if(purchase==null){
            string value=data.wallet==null||!data.wallet.serviceBalance.HasValue?"—":Yuan(data.wallet.serviceBalance.Value)+
                (System.Text.RegularExpressions.Regex.IsMatch(data.wallet.serviceUsdt??"",@"\A[0-9]{1,12}\.[0-9]{2}\z")?"　USDT "+data.wallet.serviceUsdt:"");
            var serviceBalance=EnterpriseLabel("",SectionSize,true);
            translate(()=>serviceBalance.Text=value=="—"?value:WalletText("人民币")+" "+value);
            serviceBalance.Margin=new Thickness(4,1,4,7);accrued.Children.Add(serviceBalance);
            var packageDetails=detailsButton(()=>{
                if(session==enterprise.SessionRevision&&body.IsLoaded)ShowAssetLedger("服务包余额",data.serviceMovements);
            });
            packageDetails.IsEnabled=value!="—";accrued.Children.Add(packageDetails);
        }
        var associated=new StackPanel();
        if(data.outstanding!=0)associated.Children.Add(outstanding);
        Func<long?,string> walletAmount=fen=>fen.HasValue?Yuan(fen.Value):"—";
        var plan=data.planAvailable==false?null:data.enterprisePlan;
        if(plan!=null){
            var fee=EnterpriseLabel("",BodySize);
            translate(()=>{
                var copy=String.Format(WalletText("本期维护费预估 · 基础费 {0} · 员工席位 {1} · 可抵 {2} · 预计应付 {3}"),
                    walletAmount(plan.baseFee),walletAmount(plan.seatFee),walletAmount(plan.voucherAvailable==false?null:plan.deduction),
                    walletAmount(plan.voucherAvailable==false?null:plan.due));
                int field=copy.LastIndexOf(" · ",StringComparison.Ordinal);
                if(field<0){fee.Text=copy;return;}
                var labelAndAmount=new List<string>();
                var elements=System.Globalization.StringInfo.GetTextElementEnumerator(copy.Substring(field+3));
                while(elements.MoveNext())labelAndAmount.Add(elements.GetTextElement());
                fee.Text=copy.Substring(0,field+3)+String.Join("\u2060",labelAndAmount);
            });
            fee.TextWrapping=TextWrapping.Wrap;
            associated.Children.Add(fee);
            if(plan.voucherAvailable==false||!plan.issued.HasValue){
                var unavailable=EnterpriseLabel("",BodySize);
                translate(()=>unavailable.Text=SettingText("暂未取得企业券记录。"));
                associated.Children.Add(unavailable);
            }else if(plan.issued==true){
                var voucher=EnterpriseLabel("",SectionSize,true);
                translate(()=>voucher.Text=enterpriseLanguageIndex==0?"人民币 "+walletAmount(plan.remaining)+
                    (plan.remaining.HasValue&&System.Text.RegularExpressions.Regex.IsMatch(plan.usdtQuote??"",@"\A[0-9]{1,12}\.[0-9]{2}\z")?"　等值 "+plan.usdtQuote+" USDT":""):
                    String.Format(WalletText("企业专属抵扣券 · 剩余 {0} · 长期有效"),walletAmount(plan.remaining)));
                var voucherCard=new StackPanel();
                voucherCard.Children.Add(walletLabel("企业抵扣券",BodySize));
                voucherCard.Children.Add(voucher);
                var buttons=new WrapPanel();
                voucher.Margin=new Thickness(4,1,4,7);
                buttons.Children.Add(detailsButton(()=>{
                    if(session==enterprise.SessionRevision&&body.IsLoaded)ShowAssetLedger("企业抵扣券",data.couponMovements);
                }));
                if(account.role=="admin"){
#if UNIFIED
                    var rules=CommandButton("获取与抵扣规则",()=>{
                        if(!body.IsLoaded||enterprisePageSurface!=body||session!=enterprise.SessionRevision)
                            return Task.CompletedTask;
                        return OfferWelcomeGift(true,()=>{
                            if(session!=enterprise.SessionRevision||!SameMember(account,profile)||
                               !HasUnifiedMember(profile)||!account.canReadBills)return Task.CompletedTask;
                            return EnterpriseBillsForOrder(start,end,currentOrder,userRange:userRange);
                        });
                    });
#else
                    var rules=CommandButton("获取与抵扣规则",()=>OfferWelcomeGift(true));
#endif
                    translate(()=>rules.Content=WalletText("获取与抵扣规则"));
                    rules.Background=Brushes.Transparent;rules.BorderThickness=new Thickness(0);
                    rules.Padding=FlowDirection==FlowDirection.RightToLeft?new Thickness(7,5,1,3):new Thickness(1,5,7,3);
                    buttons.Children.Add(rules);
                }
                voucherCard.Children.Add(buttons);
                body.Children.Add(new Border{Child=voucherCard,Padding=new Thickness(12),MinHeight=131,Margin=new Thickness(0,2,0,0),
                    Background=Ink("#F8FBFF"),BorderThickness=new Thickness(1),BorderBrush=Ink("#DBE6F3"),CornerRadius=new CornerRadius(10)});
            }
        }
        var pending=data.pendingOrders??new EnterpriseClient.Item[0];
#if UNIFIED
        pending=pending.Where(x=>x.service!="custom"||(profile.role=="admin"&&x.org==profile.org)).ToArray();
        if(reviewedStage!=null&&!pending.Any(x=>x.service=="custom"&&x.reference==currentOrder)){
            body.Children.Add(StageLabel("本期订单状态已变更，请核对原单。"));
            AddStageRecovery(body,profile,start,end,session,userRange,reviewedStage);
        }
#endif
        if(pending.Length>0){
            addWalletLabel("待付款服务订单",SectionSize);
#if UNIFIED
            var payer=EnterpriseLabel("",BodySize);
            translate(()=>WalletValue(payer,EnterpriseAccountText("付款企业")+" · ",UnifiedOwner(profile.org)));
            body.Children.Add(payer);
#endif
            foreach(var order in pending){
#if UNIFIED
                if(order.service=="custom"){
                    DrawUnifiedStage(body,profile,order,start,end,session,
                        order.reference==currentOrder?reviewedStage:null,userRange);
                    continue;
                }
                if(reviewedStage!=null&&order.reference==currentOrder)continue;
#else
                if(account.role=="admin"&&QuotedCustomOrder(order)&&order.reference!=currentOrder){
                    body.Children.Add(Btn("查看报价和交付范围",()=>CustomOrderPage(order,start,end,session)));
                }
#endif
                var units=Math.Max(1,order.units);
                var serviceName=BusinessName(order.service);
                var subject=order.subject==serviceName?"":" · "+order.subject;
                var net=order.netFee>0?order.netFee:order.price;
                var pendingLabel=EnterpriseLabel("");
                body.Children.Add(pendingLabel);
                translate(()=>{
                    var quantity=order.service=="geo"||order.service=="maintenance"?
                        String.Format(CashierText("{0} 期 · {1} 天"),units,30L*units):
                        String.Format(CashierText("{0} 件"),units);
                    var detail=order.couponDeduction>0?" · "+CashierText("预计抵扣")+" "+Yuan(order.couponDeduction):"";
                    pendingLabel.Text=LocalizedBusinessName(serviceName)+subject+" · "+quantity+detail+
                        " · "+CashierText("待付金额")+" "+Yuan(net-order.paid);
                });
                if(!String.IsNullOrEmpty(order.usdtQuote)){
                    var quote=EnterpriseLabel("",BodySize);
                    translate(()=>quote.Text=CashierText("USDT 报价")+" "+order.usdtQuote);
                    body.Children.Add(quote);
                }
                var orderReference=EnterpriseLabel("",BodySize,order.reference==currentOrder);
                translate(()=>WalletValue(orderReference,"",WalletDisplayNumber(order)));
                if(order.reference==currentOrder)
                    orderReference.Loaded+=(sender,args)=>orderReference.Dispatcher.BeginInvoke(
                        System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>orderReference.BringIntoView()));
                body.Children.Add(orderReference);
                bool seats=order.service=="seat_add";
                var service=seats||order.service=="enterprise_plan"?"maintenance":order.service;
                var serviceBack=CommandButton("",()=>IsBrandService(service)?EnterpriseSettings():EnterpriseServices(service));
                translate(()=>serviceBack.Content=IsBrandService(service)?SettingText("返回设置"):CashierText("返回服务"));
                body.Children.Add(serviceBack);
                var verify=CommandButton("查询到账",async()=>{
                    if(!data.paymentStatusAvailable){await EnterpriseBills(start,end);return;}
                    var receipt=await ReadServicePayment(order,order.reference);
                    if(!body.IsLoaded||session!=enterprise.SessionRevision)return;
                    if(receipt.reference!=order.reference||(receipt.ServiceSpecified&&receipt.service!=order.service)||
                       (order.benefit!=null&&receipt.benefit!=order.benefit))
                        throw new InvalidDataException("PAYMENT_REFERENCE_MISMATCH");
                    var due=receipt.netFee>0?receipt.netFee:((order.service=="trademark"||order.service=="copyright")&&order.netFee>0?order.netFee:order.price);
                    if(receipt.paid==due&&due==net&&receipt.refunded==0&&(!seats||receipt.seatOrderState=="active")&&
                       BusinessPaymentStateMatches(order.service,receipt.StateSpecified,receipt.state)&&
                       (order.service!="enterprise_plan"||StoredPaymentMatches(receipt,order)))
                        await FinishWalletPayment(order.service,()=>body.IsLoaded&&session==enterprise.SessionRevision);
                    else await EnterpriseBills(start,end);
                });
                translate(()=>verify.Content=CashierText("查询到账"));
                if(CanPayFromWallet(data,order)){
                    body.Children.Add(PayFromWallet(body,order,session,translate));
                }else if(data.checkoutAvailable&&order.service!="enterprise_plan"&&(!seats||order.seatOrderState=="pending")){
                    StackPanel payment;
                    var checkoutButton=NativeServiceCheckout(body,order.reference,net-order.paid,()=>body.IsLoaded&&session==enterprise.SessionRevision,
                        translate,out payment,()=>verify);
                    body.Children.Add(checkoutButton);
                }
                if(data.paymentStatusAvailable)body.Children.Add(verify);
                if(order.service=="enterprise_plan"&&order.periodState=="pending"&&order.paid==0&&order.refunded==0)
                    body.Children.Add(CancelPendingPlan(body,order,session,translate));
            }
        }
        var records=new List<Tuple<string,Grid>>();
        var orderFilter=new TextBox{Width=160,FontSize=BodySize,VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=Ink("#767676")};
        var filterGroup=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var filterArea=new Grid{Width=orderFilter.Width};
        orderFilter.MinHeight=22;orderFilter.Height=22;orderFilter.Padding=new Thickness(2,0,2,0);
        filterArea.Children.Add(orderFilter);
        var placeholder=walletLabel("消费项目或单号",BodySize);
        placeholder.VerticalAlignment=VerticalAlignment.Center;placeholder.IsHitTestVisible=false;
        placeholder.TextWrapping=TextWrapping.NoWrap;placeholder.TextTrimming=TextTrimming.CharacterEllipsis;
        translate(()=>System.Windows.Automation.AutomationProperties.SetName(orderFilter,placeholder.Text));
        placeholder.Margin=new Thickness(4,0,0,0);placeholder.Foreground=Ink("#757575");filterArea.Children.Add(placeholder);
        orderFilter.TextChanged+=(sender,args)=>placeholder.Visibility=orderFilter.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        filterGroup.Children.Add(filterArea);
        orderFilter.TextChanged+=(sender,args)=>{
            foreach(var record in records)record.Item2.Visibility=record.Item1.IndexOf(orderFilter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0?
                Visibility.Visible:Visibility.Collapsed;
        };
        if(enterpriseLanguageIndex==0){
            var ordersTitle=walletLabel("订单与流水",SectionSize);
            ordersTitle.Margin=new Thickness(0,0,0,8);body.Children.Add(ordersTitle);
        }
        var periods=new WrapPanel();
        var fromDate=new DatePicker{FontSize=BodySize,SelectedDate=userRange?(DateTime?)start:null};
        var toDate=new DatePicker{FontSize=BodySize,SelectedDate=userRange?(DateTime?)end:null};
        foreach(var range in new[]{new{Title="起始日期",Picker=fromDate},new{Title="结束日期",Picker=toDate}}){
            var field=new Grid{Width=116,Height=22,Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
            var picker=range.Picker;
            picker.BorderBrush=Ink("#767676");picker.Padding=new Thickness(1,0,1,0);
            picker.MinHeight=0;picker.Height=field.Height;
            picker.VerticalContentAlignment=VerticalAlignment.Center;
            field.Children.Add(picker);
            var hint=EnterpriseLabel("年 /月/日");
            hint.Margin=new Thickness(7,0,0,0);hint.Foreground=Ink("#18324F");
            hint.IsHitTestVisible=false;hint.VerticalAlignment=VerticalAlignment.Center;
            field.Children.Add(hint);
            TextBox editor=null;
            Action refreshHint=()=>{
                bool local=enterpriseLanguageIndex==0;
                if(editor!=null&&editor.Template!=null){
                    var watermark=editor.Template.FindName("PART_Watermark",editor) as FrameworkElement;
                    if(watermark!=null)watermark.Visibility=Visibility.Collapsed;
                }
                hint.Text=local?"年 /月/日":picker.Language.GetSpecificCulture().DateTimeFormat.ShortDatePattern;
                hint.FontSize=local?BodySize:12;
                hint.Margin=local?new Thickness(7,0,0,0):new Thickness(0);
                hint.HorizontalAlignment=local?HorizontalAlignment.Stretch:HorizontalAlignment.Center;
                hint.FlowDirection=FlowDirection.LeftToRight;
                hint.Visibility=!picker.SelectedDate.HasValue&&!picker.IsKeyboardFocusWithin&&
                    (editor==null||editor.Text.Length==0)?Visibility.Visible:Visibility.Collapsed;
            };
            picker.Loaded+=(sender,args)=>{
                var calendar=picker.Template.FindName("PART_Button",picker) as Button;
                if(calendar!=null){
                    calendar.Template=WalletCalendarButton;
                    calendar.Width=16;calendar.Height=18;calendar.Margin=new Thickness(0,0,2,0);
                }
                var text=picker.Template.FindName("PART_TextBox",picker) as TextBox;
                if(text!=null&&editor!=text){
                    editor=text;
                    editor.MinHeight=0;editor.Height=20;editor.FontSize=12;
                    editor.Padding=new Thickness(1,0,1,0);
                    editor.VerticalContentAlignment=VerticalAlignment.Center;
                    editor.ApplyTemplate();
                    editor.TextChanged+=(s,a)=>refreshHint();
                }
                refreshHint();
            };
            picker.SelectedDateChanged+=(s,a)=>refreshHint();
            picker.IsKeyboardFocusWithinChanged+=(s,a)=>refreshHint();
            translate(()=>{
                System.Windows.Automation.AutomationProperties.SetName(picker,WalletText(range.Title));
                refreshHint();
            });
            periods.Children.Add(field);
        }
        var search=CommandButton("查询",async()=>{
            if(!fromDate.SelectedDate.HasValue&&!toDate.SelectedDate.HasValue){orderFilter.Focus();return;}
            if(!fromDate.SelectedDate.HasValue||!toDate.SelectedDate.HasValue){ShowLocalizedNotice(()=>WalletText("请选择起止日期。"));return;}
            var filter=orderFilter.Text;
            await EnterpriseBillsForOrder(fromDate.SelectedDate.Value,toDate.SelectedDate.Value,null,userRange:true);
            var view=enterpriseLayout.Children.OfType<ScrollViewer>().LastOrDefault();
            var results=view==null?null:view.Content as StackPanel;
            if(results!=null){
                var field=results.Children.OfType<WrapPanel>().SelectMany(x=>x.Children.OfType<StackPanel>())
                    .SelectMany(x=>x.Children.OfType<Grid>()).SelectMany(x=>x.Children.OfType<TextBox>()).FirstOrDefault(x=>x.Width==160);
                if(field!=null)field.Text=filter;
            }
        },true);
        search.VerticalAlignment=VerticalAlignment.Center;
        search.Background=Brushes.White;search.Foreground=Ink("#163A64");search.Template=EnterpriseButtonFace;
        search.BorderBrush=Ink("#B9CCE3");search.BorderThickness=new Thickness(1);
        search.Margin=new Thickness(8,4,0,4);search.FontWeight=FontWeights.Normal;
        search.MinHeight=32;search.Height=32;search.Padding=new Thickness(12,3,12,3);
        translate(()=>search.Content=WalletText("查询"));
        periods.Children.Add(filterGroup);
        periods.Children.Add(search);
        body.Children.Add(periods);
        var shortcuts=new WrapPanel();
        Action<string,DateTime,DateTime> period=(name,a,b)=>{
            var shortcut=CommandButton("",()=>EnterpriseBillsForOrder(a,b,null,userRange:true));
            translate(()=>shortcut.Content=WalletText(name));
            shortcuts.Children.Add(shortcut);
        };
        period("今天",today,today);period("昨天",today.AddDays(-1),today.AddDays(-1));
        period("本周",monday,today);period("上周",monday.AddDays(-7),monday.AddDays(-1));
        period("本月",month,today);period("上月",month.AddMonths(-1),month.AddDays(-1));
        fromDate.ContextMenu=toDate.ContextMenu=new ContextMenu();
        fromDate.ContextMenu.Items.Add(shortcuts);
        Func<DateTime,string> billDate=date=>enterpriseLanguageIndex==0?date.ToString("M 月 d 日"):Day(date);
        var linkedRows=new List<string[]>();
        var orderLabel=(DataTemplate)System.Windows.Markup.XamlReader.Parse(
            "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='{Binding}' TextWrapping='Wrap' FlowDirection='LeftToRight'/></DataTemplate>");
        var walletTableHeader=Ink("#EDF4FD");
        var walletTableRule=Ink("#E1E9F3");
        Action<bool,string[],string,EnterpriseClient.MeetingBillUsage> row=(header,values,displayNo,meetingUsage)=>{
            var grid=new Grid{MinHeight=header?36:52,Background=header?Brushes.Transparent:Brushes.White,SnapsToDevicePixels=false};
            for(int col=0;col<6;col++)grid.ColumnDefinitions.Add(new ColumnDefinition());
            translate(()=>{
                var widths=enterpriseLanguageIndex==0?new[]{148,162,211,166,73,76}:new[]{141,123,171,155,122,124};
                for(int col=0;col<widths.Length;col++)grid.ColumnDefinitions[col].Width=new GridLength(widths[col],GridUnitType.Star);
            });
            for(int i=0;i<values.Length;i++){
                string value=!header&&i==1?displayNo:values[i];
                var cell=EnterpriseLabel(value,BodySize,header);Grid.SetColumn(cell,i);
                if(header||i==2||i==3){
                    bool service=!header&&i==2;
                    translate(()=>{
                        cell.Text=service&&enterpriseLanguageIndex==8&&value=="功能优化"?"Optimierung":
                            service?LocalizedBusinessName(value):WalletText(value);
                        cell.FlowDirection=localeRows[enterpriseLanguageIndex][0]=="ar"?
                            FlowDirection.RightToLeft:FlowDirection.LeftToRight;
                    });
                }else{
                    cell.FlowDirection=FlowDirection.LeftToRight;
                    if(i==0)translate(()=>cell.Text=values[0]);
                }
                if(i==4)cell.TextAlignment=TextAlignment.Right;
                cell.Margin=new Thickness(8,2,8,2);cell.VerticalAlignment=VerticalAlignment.Center;
                if(!header&&i==1){
                    var button=WalletDetailButton(value,()=>{
                        if(session!=enterprise.SessionRevision||!body.IsLoaded)return;
                        ShowOrderLedger(values,linkedRows,data.linkedFlows!=null,displayNo,meetingUsage);
                    });
                    button.Margin=new Thickness(8,0,0,0);
                    button.FlowDirection=FlowDirection.LeftToRight;
                    translate(()=>System.Windows.Automation.AutomationProperties.SetName(button,WalletText("查看订单")+" "+value));
                    if(value.Length>12){
                        button.ContentTemplate=orderLabel;button.Height=Double.NaN;
                        button.Margin=new Thickness(8,4,0,4);button.ToolTip=value;
                    }
                    Grid.SetColumn(button,i);grid.Children.Add(button);
                }else grid.Children.Add(cell);
            }
            var frame=new Border{Child=grid,Margin=new Thickness(0,header?8:0,0,0),BorderThickness=new Thickness(0,0,0,1),BorderBrush=walletTableRule,SnapsToDevicePixels=true};
            if(header)frame.Background=walletTableHeader;
            frame.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=grid});
            if(!header)records.Add(Tuple.Create(displayNo+" "+values[1]+" "+LocalizedBusinessName(values[2]),grid));
            if(!header&&values[1]==currentOrder){
                grid.Background=Ink("#EAF2FE");
                grid.Loaded+=(sender,args)=>grid.Dispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>grid.BringIntoView()));
            }
            body.Children.Add(frame);
        };
        row(true,new[]{"日期","单号","事项","状态","订单净额","币种"},null,null);
        foreach(var item in data.items){
            var day=new DateTime(1970,1,1).AddSeconds(item.occurred).AddHours(8);
            var net=item.billed;
            if((item.service=="chat"||item.service=="optimization")&&item.couponDeduction>0&&item.couponDeduction<=net)
                net-=item.couponDeduction;
            var state=item.settlementPending?(item.storedDebit>0?"已扣待核":"待核账"):
                item.refunded>0&&item.storedDebit>0&&item.storedRefunded!=item.refunded?"退款到账待核":
                item.refunded>0&&item.refunded==item.paid?"已全退":
                item.refunded>0?"部分退款":item.paid==net?"已付款":item.paid>0?"部分付款":"待付款";
            var orderFields=new[]{billDate(day),item.reference,item.meetingUsage==null?BusinessName(item.service):"会议 AI",state,
                ((net-item.refunded)/100m).ToString("N2",CultureInfo.InvariantCulture),item.currency??"CNY"};
            translate(()=>orderFields[0]=billDate(day));
            row(false,orderFields,WalletDisplayNumber(item),item.meetingUsage);
        }
        var pendingMeetingUsage=(data.meetingPending??new EnterpriseClient.Item[0]).Where(item=>
            item!=null&&item.meetingUsage!=null&&!String.IsNullOrWhiteSpace(item.reference)&&
            item.occurred>0&&item.occurred<=253402271999L&&!data.items.Any(bill=>bill.reference==item.reference));
        bool hasPending=false;
        foreach(var item in pendingMeetingUsage){
            hasPending=true;
            var day=DateTimeOffset.FromUnixTimeSeconds(item.occurred).UtcDateTime.AddHours(8);
            var orderFields=new[]{billDate(day),item.reference,"会议 AI","用量待核对","—","—"};
            translate(()=>orderFields[0]=billDate(day));
            row(false,orderFields,WalletDisplayNumber(item),item.meetingUsage);
        }
        if(data.items.Length==0&&!hasPending){
            var empty=EnterpriseLabel("",BodySize);
            translate(()=>empty.Text=WalletText("所选时段暂无账单。"));
            body.Children.Add(empty);
        }
        var ledger=new StackPanel{Name="LinkedWalletFlows"};
        associated.Children.Insert(0,ledger);
        Action<bool,string[],string> flowRow=(header,values,filterText)=>{
            var grid=new Grid{MinHeight=36,Background=header?Brushes.Transparent:Brushes.White,SnapsToDevicePixels=false};
            foreach(int size in new[]{181,148,97,141,176,93})
                grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(size,GridUnitType.Star)});
            for(int i=0;i<values.Length;i++){
                var value=values[i];
                var cell=EnterpriseLabel(value,BodySize,header);
                cell.Margin=new Thickness(8,4,8,4);cell.VerticalAlignment=VerticalAlignment.Center;
                cell.TextWrapping=TextWrapping.Wrap;
                if(header||i==2)translate(()=>cell.Text=WalletText(value));
                else{
                    cell.FlowDirection=FlowDirection.LeftToRight;
                    if(i==0)translate(()=>cell.Text=values[0]);
                }
                if(i==3||i==4)cell.TextAlignment=TextAlignment.Right;
                Grid.SetColumn(cell,i);grid.Children.Add(cell);
            }
            var frame=new Border{Child=grid,BorderBrush=walletTableRule,BorderThickness=new Thickness(0,0,0,1),SnapsToDevicePixels=true};
            if(header)frame.Background=walletTableHeader;
            frame.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=grid});
            if(!header)records.Add(Tuple.Create(filterText,grid));
            ledger.Children.Add(frame);
        };
        flowRow(true,new[]{"日期","关联单号","项目","本笔变动","交易后余额","币种"},"");
        foreach(var flow in data.linkedFlows??new EnterpriseClient.Item[0]){
            if(flow==null||String.IsNullOrWhiteSpace(flow.reference)||flow.currency!="CNY"||
               flow.occurred<=0||flow.occurred>253402271999L||!flow.delta.HasValue||
               !(flow.kind=="debit"&&flow.delta<0||flow.kind=="refund"&&flow.delta>0))continue;
            var original=data.items.FirstOrDefault(x=>x.reference==flow.reference);
            if(original==null)continue;
            var date=DateTimeOffset.FromUnixTimeSeconds(flow.occurred).UtcDateTime.AddHours(8);
            var kind=flow.kind=="refund"?"退款":"支出";
            string change=(flow.delta>0?"＋":"−")+Math.Abs(flow.delta.Value/100m).ToString("N2",CultureInfo.InvariantCulture);
            string after=flow.balanceAfter.HasValue?(flow.balanceAfter.Value/100m).ToString("N2",CultureInfo.InvariantCulture):"—";
            var fields=new[]{billDate(date),flow.reference,kind,change,after,flow.currency};
            translate(()=>fields[0]=billDate(date));
            linkedRows.Add(fields);
            if(flow.detailOnly)continue;
            string number=WalletDisplayNumber(original);
            var displayed=(string[])fields.Clone();
            displayed[1]=number;
            translate(()=>displayed[0]=fields[0]);
            flowRow(false,displayed,
                number+" "+LocalizedBusinessName(BusinessName(original.service))+" "+WalletText(kind));
        }
        if(ledger.Children.Count==1){
            var noFlow=EnterpriseLabel("",BodySize);
            translate(()=>noFlow.Text=WalletText(data.linkedFlows==null?"暂未取得关联流水。":"暂无关联流水。"));
            ledger.Children.Add(noFlow);
        }
        var total=EnterpriseLabel("",SectionSize,true);
        associated.Children.Add(total);
        translate(()=>total.Text=WalletText("区间账单合计（扣除退款）")+"　"+walletAmount(data.total));
        associated.Visibility=Visibility.Collapsed;
        var show=Btn("查看关联流水",()=>associated.Visibility=associated.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);
        translate(()=>show.Content=WalletText("查看关联流水"));
        show.BorderThickness=new Thickness(0);show.Padding=new Thickness(0);show.Margin=new Thickness(0);show.MinHeight=18;show.Height=18;show.Foreground=Ink("#18324F");
        show.Padding=new Thickness(0,0,0,2);
        body.Children.Add(show);body.Children.Add(associated);
        if(giftPage!=null){
            body.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
                if(session!=enterprise.SessionRevision||account!=profile||!profile.canReadBills||
                    !body.IsLoaded||!enterpriseLayout.Children.OfType<ScrollViewer>().Any(view=>ReferenceEquals(view.Content,body)))return;
                ShowAssetLedger("企业抵扣券",data.couponMovements);
            }));
        }
    }
}

