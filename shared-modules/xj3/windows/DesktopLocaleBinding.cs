using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;

partial class Workspace {
 sealed class DesktopLanguageChange : INotifyPropertyChanged {
  public event PropertyChangedEventHandler PropertyChanged;
  public int Revision { get; private set; }
  public void Refresh(){
   Revision++;
   var changed=PropertyChanged;
   if(changed!=null)changed(this,new PropertyChangedEventArgs("Revision"));
  }
 }
 sealed class DesktopCopyConverter : IValueConverter {
  readonly Func<string> copy;
  public DesktopCopyConverter(Func<string> translate){copy=translate;}
  public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture){return copy();}
  public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture){return Binding.DoNothing;}
 }
 readonly DesktopLanguageChange desktopLanguageChange=new DesktopLanguageChange();
 T BindDesktopCopy<T>(T element,DependencyProperty property,Func<string> copy) where T:DependencyObject{
  BindingOperations.SetBinding(element,property,new Binding("Revision"){
   Source=desktopLanguageChange,Mode=BindingMode.OneWay,Converter=new DesktopCopyConverter(copy)
  });
  return element;
 }
}
