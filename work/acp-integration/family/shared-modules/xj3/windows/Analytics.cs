using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Globalization;

partial class Workspace{
 static Border ChangeBadge(CenterSession.Metric m){
  var change=SizedText(m.delta,12,true);
  change.Margin=new Thickness(4,2,4,2);change.Foreground=Ink("#385d85");
  return new Border{Child=change,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,
   Background=Ink(m.value>=m.previous?"#e3f8f4":"#fff1e9"),CornerRadius=new CornerRadius(4)};
 }
 static void Analytics(StackPanel box,CenterSession.Operating op,bool alternate,bool overview){
  var chartRow=new UniformGrid{Columns=1};
  Action<string,Action<DrawingContext>> draw=(label,render)=>{
   bool trend=chartRow.Children.Count==0&&op.trend!=null&&op.trend.points.Length>1&&op.trend.metric==op.metrics[0].label;
   var chart=new DrawingGroup();
   using(var g=chart.Open()){
    g.DrawRectangle(Brushes.White,null,new Rect(0,0,280,146));
    if(!overview&&!trend)g.PushTransform(new TranslateTransform(0,-5));
    render(g);
    if(!overview&&!trend)g.Pop();
   }
   var tile=new StackPanel();
   tile.Children.Add(SizedText(label,trend?15:12,true));
   tile.Children.Add(new Image{Source=new DrawingImage(chart),MaxHeight=trend?111:overview?168:130,Stretch=Stretch.Uniform});
   chartRow.Children.Add(new Border{Child=tile,BorderBrush=Ink("#dce8fb"),BorderThickness=new Thickness(trend?0:1),CornerRadius=new CornerRadius(9),Margin=new Thickness(3,trend?3:overview?3:15,3,trend?6:overview?6:8),Padding=new Thickness(trend?0:5)});
  };
  Action<DrawingContext,string,double,double> write=(g,str,x,y)=>{
   var ft=new FormattedText(str,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),11,Ink("#405d83"),VisualTreeHelper.GetDpi(box).PixelsPerDip);
   g.DrawText(ft,new Point(Math.Max(0,Math.Min(280-ft.Width,x-ft.Width/2)),y));
  };
  var blue=Ink("#2060e5");
  var trendInk=alternate?Ink("#00958c"):blue;
  var trendFill=Ink(alternate?"#d5f5f1":"#e1edff");
  if(op.trend!=null&&op.trend.points.Length>1)draw(op.trend.metric+" · 趋势",g=>{
   var rows=op.trend.points;double max=Math.Max(1,rows.Max(x=>x.value));
   for(int y=28;y<=112;y+=42)g.DrawLine(new Pen(Ink("#deebfa"),1),new Point(20,y),new Point(260,y));
   var curve=new StreamGeometry();
   using(var c=curve.Open()){
    c.BeginFigure(new Point(22,112),true,false);
    double prevY=112;
    for(int i=0;i<rows.Length;i++){
     double step=236d/(rows.Length-1),x=22+i*step,y=112-84*rows[i].value/max;
     if(i==0)c.LineTo(new Point(x,y),false,false);
     else c.BezierTo(new Point(x-step/2,prevY),new Point(x-step/2,y),new Point(x,y),true,false);
     prevY=y;
    }
    c.LineTo(new Point(258,112),false,false);
   }
   g.DrawGeometry(trendFill,new Pen(trendInk,2.4),curve);
   for(int i=0;i<rows.Length;i++){
    var at=new Point(22+i*236d/(rows.Length-1),112-84*rows[i].value/max);
    g.DrawEllipse(trendInk,null,at,3,3);
    if(rows.Length<=7||i==0||i==rows.Length/2||i==rows.Length-1){
     write(g,rows[i].label,at.X,122);write(g,rows[i].value.ToString("N0"),at.X,at.Y-21);
    }
   }
  });
  var pairs=op.metrics.Where(x=>x.previous.HasValue).Take(3).ToArray();
  if(pairs.Length>0)draw((overview?"":"本期与上期 · ")+op.period+" / "+op.comparison,g=>{
   double max=Math.Max(1,pairs.Max(x=>Math.Max(x.value,x.previous.Value)));
   for(int i=0;i<pairs.Length;i++){
    var m=pairs[i];double x=overview?2+(i+.5)*276/pairs.Length:(i+.5)*280/pairs.Length;
    for(int j=0;j<2;j++){
     long n=j==0?m.value:m.previous.Value;
     double h=n*83d/max,c=x+(j==0?-19:19);
     g.DrawRoundedRectangle(j==0?blue:Ink("#a8c7ff"),null,new Rect(c-12,113-h,24,h),4,4);
     write(g,n.ToString("N0"),c,94-h);
    }
    write(g,m.label,x,122);
   }
  });
  if(op.composition!=null)draw(op.composition.metric+" · 构成",g=>{
   var parts=op.composition.points;double total=parts.Sum(x=>(double)x.value);
   var colors=new[]{"#275ddd","#11b7aa","#ffaf3d","#9065df","#45a9ff","#ee7792","#607398","#9cad4a"};
   double angle=0;
   Func<double,Point> pt=r=>new Point(65+44*Math.Sin(r),72-44*Math.Cos(r));
   for(int i=0;i<parts.Length;i++){
    var p=parts[i];double share=p.value/total;var color=Ink(colors[i%8]);
    if(share>=1)g.DrawEllipse(null,new Pen(color,19),new Point(65,72),44,44);
    else if(share>0){
     var path=new StreamGeometry();
     using(var c=path.Open()){
      c.BeginFigure(pt(angle),false,false);angle+=share*2*Math.PI;
      c.ArcTo(pt(angle),new Size(44,44),0,share>.5,SweepDirection.Clockwise,true,false);
     }
     g.DrawGeometry(null,new Pen(color,19),path);
    }
    double y=72+(i-(parts.Length-1)/2d)*Math.Min(25,130d/parts.Length);
    g.DrawEllipse(color,null,new Point(135,y),4,4);
    write(g,p.label,171,y-8);write(g,share.ToString("P1"),245,y-8);
   }
   write(g,total.ToString("N0"),65,64);
  });
  if(op.trend!=null&&op.trend.points.Length>1&&op.trend.metric==op.metrics[0].label){
   var chart=chartRow.Children[0];chartRow.Children.RemoveAt(0);
   var hero=new DockPanel();
   var lead=new StackPanel{Width=144,Margin=new Thickness(0,0,0,4),VerticalAlignment=VerticalAlignment.Center};
   var m=op.metrics[0];
   var metricCaption=Text(m.label,14);metricCaption.Margin=new Thickness(4,2,4,6);lead.Children.Add(metricCaption);
   var main=SizedText(m.value.ToString("N0"),40,true);main.Foreground=Ink("#0759c7");
   lead.Children.Add(new Viewbox{Child=main,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left});
   if(m.delta!=null){var badge=ChangeBadge(m);badge.Margin=new Thickness(3,4,0,0);lead.Children.Add(badge);}
   Add(hero,lead,Dock.Left);hero.Children.Add(chart);
   box.Children.Insert(1,hero);
  }
  if(chartRow.Children.Count>0){
   if(!overview)chartRow.Margin=new Thickness(0,0,2.4,0);
   chartRow.SizeChanged+=(s,e)=>chartRow.Columns=chartRow.ActualWidth>=400?chartRow.Children.Count:1;
   box.Children.Add(chartRow);
  }
  if(op.insights!=null&&op.insights.Length>0){
   if(overview){
    var details=new StackPanel();var caption=SizedText("数据分析",14,true);caption.Margin=new Thickness(5,3,4,5);details.Children.Add(caption);
    var insight=Text(String.Join("。",op.insights));insight.Margin=new Thickness(4,9,4,3);details.Children.Add(insight);
    box.Children.Add(new Border{Child=details,Background=Ink("#f1f6fc"),CornerRadius=new CornerRadius(8),Padding=new Thickness(10,14,9,10),Margin=new Thickness(3,4,3,2)});
    return;
   }
   var body=new DockPanel{Margin=new Thickness(3,3,3,2)};
   var label=SizedText("洞察",15,true);label.Foreground=trendInk;
   label.Margin=new Thickness(6,5,6,6);
   Add(body,new Border{Background=trendFill,CornerRadius=new CornerRadius(5),Child=label,VerticalAlignment=VerticalAlignment.Top},Dock.Left);
   var insightText=SizedText(String.Join("。",op.insights),12,false);
   insightText.Margin=new Thickness(8,6,4,2);
   body.Children.Add(insightText);box.Children.Add(body);
  }
 }
}
