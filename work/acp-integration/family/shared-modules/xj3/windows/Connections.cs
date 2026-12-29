using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;

partial class Workspace {
 static readonly Dictionary<string,string> connectionLabels=new Dictionary<string,string>{
  {"backup","自动备份交件"},{"chat","对话模型"},{"speech","语音转文字"},{"edit","视频剪辑"},
  {"patent_account","国家知识产权局账号"},{"applicant","申请人资料"},{"inventors","发明人资料"},
  {"video_account","视频平台账号"},{"brand","品牌设置"}
 };
 static bool KnownSetting(CenterSession.Setting item){
  return item.capability!=null&&connectionLabels.ContainsKey(item.capability)&&
    item.group==(item.capability=="backup"?"backup":(item.capability=="chat"||item.capability=="speech"||item.capability=="edit")?"models":"account");
 }
 StackPanel connections;
 void DrawConnections(CenterSession.Setting[] items,Feature[] grants){
  if(connections==null)return;
  connections.Children.Clear();
  var titles=grants.GroupBy(x=>x.Project).ToDictionary(g=>g.Key,g=>g.First().Title);
  var refresh=Btn("刷新设置",async()=>await RefreshAccount());
  if(items==null||items.Any(x=>x.uses.Any(u=>!titles.ContainsKey(u.project)))){
   connections.Children.Add(Text("暂未取得项目设置。",14));
  }else if(items.Length==0){
   connections.Children.Add(Text("当前项目无需额外配置。",14));
  }else{
   foreach(var group in new[]{"account","models","backup"}){
    var subset=items.Where(x=>x.group==group).ToArray();
    if(subset.Length==0)continue;
    var heading=Text(group=="account"?"业务资料":group=="backup"?"交付备份":labels["models"],19,true);
    SectionHeading(heading);
    if(group=="backup"){
     var transform=new System.Windows.Media.TransformGroup();
     transform.Children.Add(new System.Windows.Media.ScaleTransform(1.05,1.17,0,6));
     transform.Children.Add(new System.Windows.Media.TranslateTransform(-2,-3));
     heading.RenderTransform=transform;
    }
    var row=new DockPanel();
    if(refresh.Parent==null)Add(row,refresh,Dock.Right);
    row.Children.Add(heading);connections.Children.Add(row);
    foreach(var item in subset){
     int n=item.uses.Count(x=>x.configured==x.required);
     string info=n==item.uses.Length?"已配置 · "+n+" 个项目":n+" / "+item.uses.Length+" 个项目已配置";
     bool backup=group=="backup";
     if(backup)info=item.selected!=null?"已选择目标，实际备份以交付回执为准。":item.overridden?"上次目标现已不可用，请重新选择或撤销。":"仅备份已获授权的文件，不备份整个项目。";
     var frame=Card(connectionLabels[item.capability],info,connections);
     var card=(StackPanel)frame.Child;
     if(backup){
      frame.BorderBrush=System.Windows.Media.Brushes.Transparent;
      frame.Margin=new Thickness(5,4,5,1);
      frame.Padding=new Thickness(14,12,14,17);
      var explanation=(TextBlock)card.Children[1];
      explanation.Foreground=Ink("#49617f");
      explanation.Margin=new Thickness(4,8,4,0);
     }
     if((backup||group=="models")&&item.stamp!=null&&item.choices!=null){
      var controls=new WrapPanel();
      var choices=new ComboBox{Template=WhiteChoice,MinWidth=154,MaxWidth=280,Height=backup?19:29,Padding=new Thickness(backup?2:6),VerticalAlignment=VerticalAlignment.Center};
      if(backup){
       choices.Tag="BackupTarget";
       choices.SetResourceReference(MarginProperty,"BackupTargetMargin");
       choices.SetResourceReference(WidthProperty,"BackupTargetWidth");
       choices.SetResourceReference(HeightProperty,"BackupTargetHeight");
       choices.SetResourceReference(FontSizeProperty,"BackupTargetFontSize");
       choices.Items.Add("请选择");
      }
      foreach(var option in item.choices){
       choices.Items.Add(option);
       if(option.id==item.selected)choices.SelectedItem=option;
      }
      if(backup&&choices.SelectedIndex<0)choices.SelectedIndex=0;
      var note=Text("",13);
      if(backup){
       var presentation=new Style(typeof(TextBlock));
       var blank=new Trigger{Property=TextBlock.TextProperty,Value=""};
       blank.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));presentation.Triggers.Add(blank);
       note.Style=presentation;
      }
      var owner=session;
      var view=connections;
      Func<string,System.Threading.Tasks.Task> save=async selected=>{
       if(owner==null||owner!=session||connections!=view||!card.IsLoaded)return;
       var question=selected==null?"恢复各项目原有的授权配置？":"将所选连接用于下列 "+item.uses.Length+" 个项目？";
       if(backup)question=selected==null?"停止后续备份？已保存的交件不会删除。":"确认将本工作区获准导出的交件自动备份到「"+choices.SelectedItem+"」？";
       if(MessageBox.Show(question,"确认配置",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
       if(owner!=session||connections!=view)return;
       controls.IsEnabled=false;
       try{
        await System.Threading.Tasks.Task.Run(()=>owner.SaveChoice(item,selected));
        if(session==owner&&connections==view)await RefreshAccount();
       }catch(CenterSession.Expired){if(session==owner)ForgetAccount();}
       catch{note.Text="未能确认保存，请刷新设置后核对。";}
       finally{controls.IsEnabled=true;}
      };
      if(item.choices.Length>0){
       if(backup){
        controls.Margin=new Thickness(0,6,0,0);
        var targetLabel=new TextBlock{Text="备份目标",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,4,0)};
        System.Windows.Automation.AutomationProperties.SetLabeledBy(choices,targetLabel);
        System.Windows.Automation.AutomationProperties.SetName(choices,targetLabel.Text);
        controls.Children.Add(targetLabel);
       }
       controls.Children.Add(choices);
       var confirm=Primary(backup?"确认备份目标":"保存连接",async()=>{
        var choice=choices.SelectedItem as CenterSession.Choice;
        if(choice==null){note.Text=backup?"请选择已登记的目标。":"请选择已授权连接。";return;}
        await save(choice.id);
       });
       if(backup){confirm.MinHeight=33;confirm.Padding=new Thickness(12,5,12,5);confirm.RenderTransform=new System.Windows.Media.TranslateTransform(0,1);}
       controls.Children.Add(confirm);
      }
      if(item.overridden)controls.Children.Add(Btn(backup?"撤销备份授权":"恢复原配置",async()=>await save(null)));
      card.Children.Add(controls);card.Children.Add(note);
     }
     if(backup){
      var recent=Text("最近备份",16,true);recent.Margin=new Thickness(4,9,4,6);card.Children.Add(recent);
      bool firstHistoryRow=true;
      Action<string,string,string,bool> addRow=(file,time,status,header)=>{
       var entry=new Grid();foreach(int width in new[]{36,45,19})entry.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,GridUnitType.Star)});
       int index=0;foreach(string value in new[]{file,time,status}){
        var text=Text(value,NativeBody,header);
        if(!header)text.Foreground=Ink("#18324f");
        // Keep each row's height fixed while allowing more space below the header.
        double top=header||firstHistoryRow?5.5:5;
        text.Margin=new Thickness(6,top,6,12.5-top);
        Grid.SetColumn(text,index++);entry.Children.Add(text);
       }
       if(!header)firstHistoryRow=false;
       card.Children.Add(new Border{Child=entry,Margin=new Thickness(3,0,3,0),BorderBrush=Ink("#e1ebf8"),
        BorderThickness=new Thickness(0,0,0,1)});
      };
      addRow("文件","备份时间","结果",true);
      if(item.history==null)card.Children.Add(Text("暂未取得备份记录。"));
      else foreach(var entry in item.history.Where(x=>x!=null).Take(10))addRow(entry.name,entry.completed,entry.result,false);
      continue;
     }
     var list=new StackPanel();
     foreach(var use in item.uses){
      var state=use.configured==use.required?"已配置":use.configured>0?"部分配置":"待配置";
      list.Children.Add(Text(titles[use.project]+" · "+state,14));
     }
     card.Children.Add(new Expander{Header="适用项目",Content=list,IsExpanded=item.uses.Length==1,Margin=new Thickness(0,6,0,0)});
    }
   }
  }
  if(refresh.Parent==null)connections.Children.Add(refresh);
 }
}
