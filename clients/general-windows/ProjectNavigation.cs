using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Workspace {
 static void PaintNavigationLink(Button button,bool current,bool topShortcut,bool footer,bool login){
  bool side=button.Content is StackPanel;
  button.Foreground=Ink(current||!side?"#0759c7":"#263C56");
  button.FontWeight=FontWeights.Normal;
  button.Background=current&&!topShortcut?Ink("#dceafb"):System.Windows.Media.Brushes.Transparent;
  if(side&&button.Height==28)button.Foreground=Ink("#0759c7");
  button.BorderBrush=Ink("#1765e6");
  bool stripe=current&&side&&!footer;
  button.BorderThickness=new Thickness(stripe?2:0,0,0,0);
  if(side)button.Padding=new Thickness(stripe?7:9,0,0,0);
  if(!footer)return;
  button.Template=login||current?SoftButton:FooterLinkFace;
  var label=((StackPanel)button.Content).Children.OfType<TextBlock>().FirstOrDefault();
  if(label!=null)label.FontWeight=current&&!login?FontWeights.Bold:FontWeights.Normal;
 }

}
