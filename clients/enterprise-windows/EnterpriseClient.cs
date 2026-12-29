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

    static readonly ControlTemplate EnterpriseButtonFace=CreateEnterpriseButtonFace("0.5");
    static readonly ControlTemplate InviteMemberFace=CreateEnterpriseButtonFace("1");
    static ControlTemplate CreateEnterpriseButtonFace(string disabledOpacity){
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Border x:Name='Plate' CornerRadius='6' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'>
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

}
