using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Diagnostics;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;

partial class Workspace {
 static void StyleCurrentNewChat(Button link,ComboBox selector){
  var style=new Style(typeof(Button));
  style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));
  style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
  var selected=new DataTrigger{
   Binding=new System.Windows.Data.Binding("IsDropDownOpen"){Source=selector},
   Value=false
  };
  selected.Setters.Add(new Setter(Control.BackgroundProperty,Ink("#dceafb")));
  selected.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(2,0,0,0)));
  selected.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.Bold));
  style.Triggers.Add(selected);
  link.ClearValue(Control.BackgroundProperty);
  link.ClearValue(Control.BorderThicknessProperty);
  link.BorderBrush=Ink("#1765e6");
  link.Style=style;
 }

 Button ChatPill(string name,Action click,bool accent=false){
  var b=Btn(name,click);b.VerticalAlignment=VerticalAlignment.Center;
  b.Padding=new Thickness(14,5,14,5);b.Background=Ink(accent?"#0759c7":"#eff5ff");
  b.Foreground=accent?Brushes.White:Ink("#174bc4");
  b.Template=PillButton;
  return b;
 }
 static readonly ControlTemplate ChatInputTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                  xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
   <Border x:Name='Outline' CornerRadius='16' BorderThickness='1' BorderBrush='#758BA8'
           Background='White' Padding='12,9' SnapsToDevicePixels='True'>
     <ScrollViewer x:Name='PART_ContentHost' Focusable='False' BorderThickness='0'
                   HorizontalScrollBarVisibility='Disabled' VerticalScrollBarVisibility='Auto'/>
   </Border>
   <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Outline' Property='BorderBrush' Value='#3673BC'/></Trigger>
     <Trigger Property='IsKeyboardFocused' Value='True'>
       <Setter TargetName='Outline' Property='BorderBrush' Value='#0759C7'/>
       <Setter TargetName='Outline' Property='BorderThickness' Value='2'/>
       <Setter TargetName='Outline' Property='Padding' Value='11,8'/>
     </Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Outline' Property='Background' Value='#F1F5FA'/></Trigger>
   </ControlTemplate.Triggers>
 </ControlTemplate>");
 static void StyleChatInput(TextBox field){
  field.Template=ChatInputTemplate;
  field.FocusVisualStyle=null;
  field.Padding=new Thickness(0);
  field.MinHeight=48;
 }

}
