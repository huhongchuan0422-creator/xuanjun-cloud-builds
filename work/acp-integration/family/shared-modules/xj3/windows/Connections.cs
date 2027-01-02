using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

partial class Workspace {
 static readonly Dictionary<string,string> connectionLabels=new Dictionary<string,string>{
  {"backup","本机交件备份"},{"chat","对话模型"},{"speech","语音转文字"},{"edit","视频剪辑"},
  {"patent_account","国家知识产权局账号"},{"applicant","申请人资料"},{"inventors","发明人资料"},
  {"video_account","视频平台账号"},{"brand","品牌设置"}
 };
 static bool KnownSetting(CenterSession.Setting item){
  return item.capability!=null&&connectionLabels.ContainsKey(item.capability)&&
    item.group==(item.capability=="backup"?"backup":(item.capability=="chat"||item.capability=="speech"||item.capability=="edit")?"models":"account");
 }
 StackPanel connections;
 static void CheckDeliveryPath(string path){
  var root=Path.GetPathRoot(path);
  if(String.IsNullOrEmpty(root)||root.Length!=3||root[1]!=':'||new DriveInfo(root).DriveType!=DriveType.Fixed)
   throw new IOException("Local fixed drive required");
  for(var current=path;!String.IsNullOrEmpty(current);current=Path.GetDirectoryName(current)){
   if(!File.Exists(current)&&!Directory.Exists(current))continue;
   var attributes=File.GetAttributes(current);
   if((attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)
    throw new IOException("Local file or directory required");
  }
 }
 static bool IsBelowDeliveryPath(string path,string root){
  return path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
 }
 static string CopyLocalDelivery(string source,string destinationRoot){
  CheckDeliveryPath(source);
  CheckDeliveryPath(destinationRoot);
  var destinationFolder=Path.Combine(destinationRoot,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(destinationFolder);
  CheckDeliveryPath(destinationFolder);
  var destination=Path.Combine(destinationFolder,Path.GetFileName(source));
  var temporary=Path.Combine(destinationFolder,"."+Guid.NewGuid().ToString("N")+".partial");
  try{
   using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read)){
    using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     input.CopyTo(output);
     output.Flush(true);
    }
    input.Position=0;
    using(var check=new FileStream(temporary,FileMode.Open,FileAccess.Read,FileShare.Read))
    using(var hash=System.Security.Cryptography.SHA256.Create()){
     if(input.Length!=check.Length||!hash.ComputeHash(input).SequenceEqual(hash.ComputeHash(check)))
      throw new IOException("Local copy verification failed");
    }
    File.Move(temporary,destination);
   }
   return destination;
  }finally{
   if(File.Exists(temporary))File.Delete(temporary);
  }
 }
 void DrawLocalDeliveryBackup(StackPanel card){
  var owner=session;
  var view=connections;
  if(owner==null||String.IsNullOrWhiteSpace(owner.Id))return;
  var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  string scope;
  using(var hash=System.Security.Cryptography.SHA256.Create())
   scope=BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(owner.Id))).Replace("-","");
  var root=Path.Combine(local,"Xuanjun","DeliveryBackups",scope);
  var backups=Path.Combine(root,"Backups");
  var restored=Path.Combine(root,"Restored");
  var status=Text("",13);
  var recent=new StackPanel();
  Action<string,string,string,bool> addRow=(file,time,result,heading)=>{
   var row=new Grid();
   foreach(int width in new[]{36,45,19})row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,GridUnitType.Star)});
   int column=0;
   foreach(var value in new[]{file,time,result}){
    var label=Text(value,NativeBody,heading);
    label.Margin=new Thickness(6,5,6,7.5);
    Grid.SetColumn(label,column++);
    row.Children.Add(label);
   }
   recent.Children.Add(new Border{Child=row,Margin=new Thickness(3,0,3,0),
    BorderBrush=Ink("#e1ebf8"),BorderThickness=new Thickness(0,0,0,1)});
  };
  var controls=new WrapPanel{Margin=new Thickness(0,6,0,0)};
  card.Children.Add(Text("备份目标 · 此电脑"));
  card.Children.Add(controls);
  card.Children.Add(status);
  card.Children.Add(Text("最近备份",16,true));
  card.Children.Add(recent);
  Func<bool> current=()=>session==owner&&connections==view&&card.IsLoaded;
  Action refresh=()=>{
   recent.Children.Clear();
   try{
    CheckDeliveryPath(backups);
    var entries=Directory.Exists(backups)?Directory.EnumerateDirectories(backups)
     .Where(folder=>(File.GetAttributes(folder)&FileAttributes.ReparsePoint)==0)
     .OrderByDescending(folder=>folder,StringComparer.Ordinal).Take(10)
     .SelectMany(folder=>Directory.EnumerateFiles(folder))
     .Where(path=>!Path.GetFileName(path).EndsWith(".partial",StringComparison.OrdinalIgnoreCase)).ToArray():new string[0];
    addRow("文件","备份时间","结果",true);
    if(entries.Length==0)recent.Children.Add(Text("暂无本机备份。"));
    foreach(var path in entries)
     addRow(Path.GetFileName(path),File.GetLastWriteTime(path).ToString("g"),"已保存",false);
   }catch(IOException){recent.Children.Add(Text("暂时无法读取本机备份。"));}
   catch(UnauthorizedAccessException){recent.Children.Add(Text("暂时无法读取本机备份。"));}
  };
  Func<bool,Task> run=async restore=>{
   if(!current()||!controls.IsEnabled)return;
   if(restore&&!Directory.Exists(backups)){status.Text="暂无可恢复的本机备份。";return;}
   var picker=new Microsoft.Win32.OpenFileDialog{
    Title=restore?"选择本机备份":"选择有权备份的交件",
    CheckFileExists=true,Multiselect=false,DereferenceLinks=false,
    InitialDirectory=restore?backups:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
   };
   if(picker.ShowDialog(this)!=true||!current())return;
   var file=Path.GetFullPath(picker.FileName);
   if(restore?!IsBelowDeliveryPath(file,backups)||
     !String.Equals(Path.GetDirectoryName(Path.GetDirectoryName(file)),backups,StringComparison.OrdinalIgnoreCase)||
     file.EndsWith(".partial",StringComparison.OrdinalIgnoreCase)
     :IsBelowDeliveryPath(file,local)||IsBelowDeliveryPath(file,Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))){
    status.Text=restore?"请选择此账号的本机备份。":"请选择已导出的交件。";
    return;
   }
   if(MessageBox.Show(this,(restore?"恢复为新的本机副本？":"备份所选文件到此电脑？")+"\n"+Path.GetFileName(file),
    restore?"恢复备份":"备份交件",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes||!current())return;
   controls.IsEnabled=false;
   status.Text=restore?"正在恢复…":"正在备份…";
   try{
    var copy=await Task.Run(()=>CopyLocalDelivery(file,restore?restored:backups));
    if(!current())return;
    status.Text=(restore?"已恢复为本机副本 · ":"已备份到本机 · ")+copy;
    refresh();
   }catch(IOException){if(current())status.Text="操作未完成，请核对文件、磁盘空间和本机位置后重试。";}
   catch(UnauthorizedAccessException){if(current())status.Text="无法访问所选文件或本机目录，请核对权限后重试。";}
   finally{if(current())controls.IsEnabled=true;}
  };
  controls.Children.Add(Primary("备份交件",async()=>await run(false)));
  controls.Children.Add(Btn("恢复备份",async()=>await run(true)));
  refresh();
 }
 void DrawConnections(CenterSession.Setting[] items,Feature[] grants){
  if(connections==null)return;
  connections.Children.Clear();
  var titles=grants.GroupBy(x=>x.Project).ToDictionary(g=>g.Key,g=>g.First().Title);
  var ownerAtRender=session;
  var pageAtRender=connections;
  var refresh=Btn(SettingsCopy("刷新设置"),async()=>{
   if(ownerAtRender==null||session!=ownerAtRender||connections!=pageAtRender||
      currentView!=labels["settings"]||!pageAtRender.IsLoaded)return;
   await RefreshAccount(true);
  });
  var viewState=session==null?null:session.Applications;
  if(!SourceReady(viewState,"projects")||viewState.projects==null){
   connections.Children.Add(Text(ProjectOverviewText(projectHint),14));
  }else if(viewState.projects.Length==0){
   connections.Children.Add(Text(ProjectOverviewText("当前没有已授权项目"),14));
  }else if(!SourceReady(viewState,"settings")||items==null||viewState.projects.Any(p=>!titles.ContainsKey(p.id))||
           items.Any(x=>x.uses.Any(u=>!titles.ContainsKey(u.project)))){
   connections.Children.Add(Text(SettingsCopy("暂未取得项目设置，请刷新重试。"),14));
  }else if(items.Length==0){
   connections.Children.Add(Text(SettingsCopy("当前项目无需额外配置。"),14));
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
     if(backup)info="仅备份您选定并有权导出的文件，保存到本机。";
     var frame=Card(connectionLabels[item.capability],info,connections);
     var card=(StackPanel)frame.Child;
     if(backup){
      frame.BorderBrush=System.Windows.Media.Brushes.Transparent;
      frame.Margin=new Thickness(5,4,5,1);
      frame.Padding=new Thickness(14,12,14,17);
      var explanation=(TextBlock)card.Children[1];
      explanation.Foreground=Ink("#49617f");
      explanation.Margin=new Thickness(4,8,4,0);
      DrawLocalDeliveryBackup(card);
      continue;
     }
     if(group=="models"&&item.stamp!=null&&item.choices!=null){
      var controls=new WrapPanel();
      var choices=new ComboBox{Template=WhiteChoice,MinWidth=154,MaxWidth=280,Height=29,Padding=new Thickness(6),VerticalAlignment=VerticalAlignment.Center};
      foreach(var option in item.choices){
       choices.Items.Add(option);
       if(option.id==item.selected)choices.SelectedItem=option;
      }
      var note=Text("",13);
      var owner=session;
      var view=connections;
      Func<string,System.Threading.Tasks.Task> save=async selected=>{
       if(owner==null||owner!=session||connections!=view||!card.IsLoaded)return;
       var question=selected==null?"恢复各项目原有的授权配置？":"将所选连接用于下列 "+item.uses.Length+" 个项目？";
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
       controls.Children.Add(choices);
       var confirm=Primary("保存连接",async()=>{
        var choice=choices.SelectedItem as CenterSession.Choice;
        if(choice==null){note.Text="请选择已授权连接。";return;}
        await save(choice.id);
       });
       controls.Children.Add(confirm);
      }
      if(item.overridden)controls.Children.Add(Btn("恢复原配置",async()=>await save(null)));
      card.Children.Add(controls);card.Children.Add(note);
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
