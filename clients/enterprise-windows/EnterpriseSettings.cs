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
    static string Yuan(long fen){return "¥"+(fen/100m).ToString("N2",CultureInfo.InvariantCulture);}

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

    static readonly ControlTemplate WalletCalendarButton=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Grid Background='Transparent'>
  <Path Stroke='#161616' StrokeThickness='1' HorizontalAlignment='Center' VerticalAlignment='Center'
        Data='M 0.5,2.5 H 10.5 V 11.5 H 0.5 Z M 0.5,4.5 H 10.5 M 2.5,0.5 V 3 M 8.5,0.5 V 3'/>
 </Grid>
</ControlTemplate>");
    void ShowLedgerDialog(Window dialog){
        var host=(DockPanel)Content;
        var shade=new Border{Background=Ink("#66173551")};
        shade.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=host});
        shade.SetBinding(HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=host});
        var overlay=new Canvas{Height=0,ClipToBounds=false,Children={shade}};
        DockPanel.SetDock(overlay,Dock.Top);
        Panel.SetZIndex(overlay,1000);
        host.Children.Insert(0,overlay);
        try{dialog.ShowDialog();}
        finally{host.Children.Remove(overlay);}
    }

}
