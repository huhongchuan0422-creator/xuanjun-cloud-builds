using System.Linq;
using System;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

partial class Workspace {
    const string DefaultAssistantName="玄钧AI新";

    static bool StartsWithAssistantMention(string text,string mention){
        return text.StartsWith(mention,StringComparison.Ordinal)&&
            (text.Length==mention.Length||Char.IsWhiteSpace(text[mention.Length]));
    }
    const int BodySize=NativeBody;
    const int SectionSize=NativeSection;
    const int DialogSize=NativeDialog;
    const int PageSize=NativePage;

    static TextBlock EnterpriseLabel(string value,int size=BodySize,bool bold=false){
        var text=SizedText(value,size,bold);
        text.Foreground=Ink("#18324F");return text;
    }

    readonly DockPanel enterpriseLayout=new DockPanel();

    DockPanel enterpriseSidebar;

    void FitEnterpriseWorkspace(){
        if(enterpriseSidebar==null||!enterpriseLayout.Children.Contains(enterpriseSidebar))return;
        double width=enterpriseLayout.ActualWidth;
        // At fractional DPI the arranged panel and its rounded margins need not add up to the viewport.
        var viewport=Content as FrameworkElement;
        double clientWidth=viewport!=null&&viewport.ActualWidth>0?viewport.ActualWidth:width+enterpriseLayout.Margin.Left+enterpriseLayout.Margin.Right;
        bool narrow=width>0&&Math.Round(clientWidth,6)<=900;
        enterpriseSidebar.Width=narrow?Math.Max(150,width*.27):246;
        if(enterprisePageSurface!=null)
            enterprisePageSurface.Margin=narrow?new Thickness(16):new Thickness(28,20,28,20);
    }
    StackPanel enterpriseFooter,enterpriseNavigationRoot;

    readonly List<TextBlock> enterpriseNavigationLabels=new List<TextBlock>();

    static readonly ControlTemplate EnterpriseButtonFace=CreateEnterpriseButtonFace("0.5");
    static readonly ControlTemplate InviteMemberFace=CreateEnterpriseButtonFace("1");
    static readonly ControlTemplate EnterpriseNavFace=CreateEnterpriseButtonFace("0.5",7);
    static ControlTemplate CreateEnterpriseButtonFace(string disabledOpacity,int radius=6){
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Border x:Name='Plate' CornerRadius='"+radius+@"' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'>
 <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Plate' Property='Opacity' Value='0.86'/></Trigger>
 <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Plate' Property='Opacity' Value='"+disabledOpacity+@"'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate>");
    }
    static readonly ControlTemplate EnterpriseLanguageFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
 <Grid><ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}' ClickMode='Press'>
 <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border CornerRadius='6' Background='{Binding Background,RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderBrush='{Binding BorderBrush,RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderThickness='1'/></ControlTemplate></ToggleButton.Template></ToggleButton>
 <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' Margin='12,0,22,0' VerticalAlignment='Center'/>
 <Path IsHitTestVisible='False' Data='M0,0 L4,4 L8,0' Stroke='#193756' StrokeThickness='1.5' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,6,0'/>
 <Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}'>
 <Border Background='White' BorderThickness='1' BorderBrush='#C5DAF2' MinWidth='126' MaxHeight='320'><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border>
 </Popup></Grid></ControlTemplate>");

    readonly DockPanel enterpriseTop=new DockPanel{Height=60,Margin=new Thickness(1,1,1,0),Background=Brushes.White,Visibility=Visibility.Collapsed};

    Button EnterprisePrimary(string label,Action click){
        var button=Primary(label,click);
        button.Background=button.BorderBrush=Ink("#125BC5");button.SnapsToDevicePixels=true;
        button.BorderThickness=new Thickness(0);button.FontWeight=FontWeights.Normal;
        button.Template=EnterpriseButtonFace;
        button.MinHeight=32;button.Height=32;button.Padding=new Thickness(13,4,13,4);
        return button;
    }

    LinearGradientBrush loginBackdrop;
    Brush LoginBackground(){
        if(loginBackdrop==null){
            loginBackdrop=new LinearGradientBrush(Colors.White,Color.FromRgb(232,242,255),0){
                MappingMode=BrushMappingMode.Absolute
            };
            // The approved 152-degree CSS gradient projects the entire login rectangle onto its axis.
            double angle=152*Math.PI/180;
            double dx=Math.Sin(angle),dy=-Math.Cos(angle);
            Action fit=()=>{
                double length=enterpriseLayout.ActualWidth*dx+enterpriseLayout.ActualHeight*dy;
                if(length>0)loginBackdrop.EndPoint=new Point(dx*length,dy*length);
            };
            enterpriseLayout.SizeChanged+=(sender,args)=>fit();
            fit();
        }
        return loginBackdrop;
    }
    Border LoginField(Control input){
        input.BorderThickness=new Thickness(0);input.Background=Brushes.Transparent;
        input.MinHeight=34;
        var border=new Border{Child=input,MaxWidth=300,HorizontalAlignment=HorizontalAlignment.Left,
            Width=300,Background=Brushes.White,BorderBrush=Ink("#BECFE1"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Margin=new Thickness(0,4,0,12)};
        input.IsKeyboardFocusWithinChanged+=(sender,args)=>border.BorderBrush=Ink(input.IsKeyboardFocusWithin?"#0759c7":"#BECFE1");
        return border;
    }

    readonly List<Button> navigationItems=new List<Button>();

    void HighlightNavigation(string caption){
        foreach(var button in enterpriseTop.Children.OfType<Button>()){
            string route=button.Tag as string;
            if(route!="wallet"&&route!="benefits")continue;
            bool current=route=="wallet"?caption=="钱包与账单":caption==SettingText("企业专属抵扣券");
            button.Background=Ink(current?"#DDEBFC":"#F4F8FE");
            button.Foreground=Ink(current?"#145CC7":"#18324F");
            button.BorderBrush=Ink(current?"#79AFFF":"#C5DAF2");
            button.FontWeight=current?FontWeights.SemiBold:FontWeights.Normal;
        }
        var selected=navigationItems.FirstOrDefault(b=>Equals(b.Tag,caption));
        var section=selected==null?null:selected.Parent as StackPanel;
        bool service=section!=null&&Equals(section.Tag,"企业服务");
        if(service)section.Visibility=Visibility.Visible;
        foreach(var item in navigationItems){
            bool active=String.Equals(item.Tag as string,caption,StringComparison.Ordinal);
            bool parent=service&&Equals(item.Tag,"企业服务");
            if(parent)item.Content=EnterpriseNavigationText("企业服务");
            PaintEnterpriseNavButton(item,active,parent);
            if(item.Parent is StackPanel&&Equals(((StackPanel)item.Parent).Tag,"企业服务")){
                item.Padding=new Thickness(active?22:24,6,10,6);
                var line=item.Content as DockPanel;
                if(line!=null)foreach(var cell in line.Children.OfType<TextBlock>()){
                    cell.FontWeight=active&&cell.Tag is long?FontWeights.Bold:FontWeights.Normal;
                    if(!(cell.Tag is long)&&!Equals(cell.Tag,"service-unit"))cell.Foreground=Ink("#24425F");
                }
            }else if(item.Parent==enterpriseFooter||item.Parent==enterpriseNavigationRoot)
                item.Padding=new Thickness(active?8:10,6,10,6);
            else if(item.Parent is Grid&&((item.Tag as string)??"").StartsWith("conversation:",StringComparison.Ordinal))
                item.Padding=new Thickness(active?22:24,5,32,5);
        }
    }

    static void PaintEnterpriseNavButton(Button item,bool active,bool parent=false){
        item.Template=EnterpriseNavFace;
        item.Background=active?Ink("#DCEAFB"):Brushes.Transparent;
        item.Foreground=Ink(active||parent?"#0754B6":"#24425F");
        item.BorderThickness=new Thickness(active?2:0,0,0,0);
        item.BorderBrush=Ink("#1A66CD");
        item.FontWeight=active||parent?FontWeights.Bold:FontWeights.Normal;
    }
    Button Quiet(Button button,bool selected=false){
        button.HorizontalAlignment=HorizontalAlignment.Stretch;
        PaintEnterpriseNavButton(button,selected);
        button.FontSize=BodySize;
        button.HorizontalContentAlignment=HorizontalAlignment.Left;
        button.Margin=new Thickness(6,0,6,0);button.MinHeight=35.5;
        button.Padding=new Thickness(selected?8:10,6,10,6);
        return button;
    }

    static CheckBox InviteSelection(string label){
        // The member profile and the circle form one native check box, just like
        // the single label in the approved view. A click cannot toggle twice.
        var selection=new CheckBox{HorizontalAlignment=HorizontalAlignment.Stretch,
            VerticalAlignment=VerticalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand};
        var line=new FrameworkElementFactory(typeof(DockPanel),"MemberRow");
        line.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var slot=new FrameworkElementFactory(typeof(Border));
        slot.SetValue(DockPanel.DockProperty,Dock.Right);
        slot.SetValue(FrameworkElement.WidthProperty,26.0);
        slot.SetValue(FrameworkElement.HeightProperty,26.0);
        slot.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,8,0));
        slot.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        line.AppendChild(slot);
        System.Windows.Automation.AutomationProperties.SetName(selection,label);
        var ring=new FrameworkElementFactory(typeof(Border),"MemberRing");
        ring.SetValue(Border.WidthProperty,18.0);
        ring.SetValue(Border.HeightProperty,18.0);
        ring.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
        ring.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        ring.SetValue(Border.BorderBrushProperty,Ink("#7C9BBD"));
        ring.SetValue(Border.BackgroundProperty,Brushes.White);
        var tick=new FrameworkElementFactory(typeof(TextBlock),"MemberTick");
        tick.SetValue(TextBlock.TextProperty,"\u2713");
        tick.SetValue(TextBlock.FontFamilyProperty,new System.Windows.Media.FontFamily("Segoe UI Symbol"));
        tick.SetValue(TextBlock.FontSizeProperty,12.0);
        tick.SetValue(TextBlock.ForegroundProperty,Brushes.White);
        tick.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        tick.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        tick.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
        ring.AppendChild(tick);
        slot.AppendChild(ring);
        var profile=new FrameworkElementFactory(typeof(ContentPresenter));
        profile.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(ContentControl.ContentProperty));
        line.AppendChild(profile);
        var shape=new ControlTemplate(typeof(CheckBox)){VisualTree=line};
        var checkedState=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
        checkedState.Setters.Add(new Setter(Border.BackgroundProperty,Ink("#125BC5"),"MemberRing"));
        checkedState.Setters.Add(new Setter(Border.BorderBrushProperty,Ink("#125BC5"),"MemberRing"));
        checkedState.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible,"MemberTick"));
        shape.Triggers.Add(checkedState);
        var outline=new FrameworkElementFactory(typeof(Border));
        outline.SetValue(FrameworkElement.WidthProperty,26.0);
        outline.SetValue(FrameworkElement.HeightProperty,26.0);
        outline.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right);
        outline.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        outline.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,8,0));
        outline.SetValue(Border.BorderThicknessProperty,new Thickness(2));
        outline.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
        outline.SetValue(Border.BorderBrushProperty,Ink("#125BC5"));
        outline.SetValue(UIElement.IsHitTestVisibleProperty,false);
        var focus=new Style(typeof(Control));
        focus.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(Control)){VisualTree=outline}));
        selection.FocusVisualStyle=focus;
        selection.Template=shape;
        return selection;
    }

}
