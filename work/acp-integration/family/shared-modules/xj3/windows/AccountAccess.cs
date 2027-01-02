using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
 // Published terms and privacy text from the approved shared reader.
 static readonly string[][] Notices={
  new[]{"用户协议","实际服务边界以公开状态、方案、合同及验收记录为准。","交付边界","规划中或内部验证能力不自动等于生产可交付；第三方规则与权限持续适用。","费用与续费","开发、订阅、用量、第三方及维护费用分别约定；进入订阅管理不代表授权自动扣款。","用户责任","提供合法且获授权的输入，保护账号访问，核对重要输出，并遵守第三方平台规则。","停用、导出与终止","服务停用、数据导出、保留及终止以方案、合同和适用法律为准。","协议更新","重大变更标注更新日期，并依法履行通知或重新同意流程。"},
  new[]{"隐私政策","我们仅为明确目的并在授权范围内处理信息。","数据范围","所需数据取决于选定模块与接入方式；不会在普通聊天中索取凭据。","使用、保存与导出","使用、保存、导出和删除安排在交付时确认；公开共创记录不暴露客户身份、联系方式、经营数据或凭据。","用户选择与权利","你可以通过已核验咨询入口了解访问、更正、导出或删除安排，具体以法律要求和交付约定为准。","敏感信息与凭据","不要通过普通聊天发送密码、令牌、敏感访问凭据或身份证件；确有需要时使用受保护入口或官方授权流程。","政策更新","重大变更会标注更新日期，并在需要时于生效前提示。"}
 };
 StackPanel LegalLinks(){
  var linksRow=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(.8,0,1.2,0)};
  foreach(var doc in Notices){
   var caption=SettingsCopy(doc[0]);
   var open=Btn(caption,()=>OpenNotice(doc));
   open.Background=System.Windows.Media.Brushes.Transparent;open.BorderThickness=new Thickness(0);
   open.Margin=new Thickness(4,0,4,0);open.Padding=new Thickness(5,2,5,2);
   open.Content=new TextBlock{Text=caption,TextDecorations=TextDecorations.Underline,Foreground=Ink("#1452A5")};
   System.Windows.Automation.AutomationProperties.SetName(open,caption);linksRow.Children.Add(open);
  }
  return linksRow;
 }
 void OpenNotice(string[] doc){
  // Keep the reader content-sized within the same 92vw / 78vh limits as the approved reader.
  var shade=new Grid{Background=Ink("#70102440"),UseLayoutRounding=false};
  foreach(int n in new[]{4,92,4})shade.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(n,GridUnitType.Star)});
  foreach(int n in new[]{11,78,11})shade.RowDefinitions.Add(new RowDefinition{Height=new GridLength(n,GridUnitType.Star)});
  var dock=new DockPanel();
  var dialog=new Border{Name="NoticeReader",Background=Ink("#ffffff"),CornerRadius=new CornerRadius(16),
   MaxWidth=520,VerticalAlignment=VerticalAlignment.Center,Child=dock};
  Grid.SetColumn(dialog,1);Grid.SetRow(dialog,1);shade.Children.Add(dialog);
  var previous=System.Windows.Input.Keyboard.FocusedElement;
  Action dismiss=()=>{
   layers.Children.Remove(shade);layers.Children[0].IsEnabled=true;
   if(previous!=null)System.Windows.Input.Keyboard.Focus(previous);
  };
  var close=new Button{Name="NoticeClose",Content="×",Width=42,Height=42,Padding=new Thickness(0),FontSize=25,
   Foreground=Ink("#154370"),Background=Ink("#ffffff"),BorderThickness=new Thickness(0),
   Cursor=System.Windows.Input.Cursors.Hand,Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
   <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
    <Border Background='{TemplateBinding Background}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   </ControlTemplate>")};
  System.Windows.Automation.AutomationProperties.SetName(close,SettingsCopy("关闭"));
  close.Click+=(s,e)=>dismiss();
  shade.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;dismiss();}};
  System.Windows.Input.KeyboardNavigation.SetTabNavigation(shade,System.Windows.Input.KeyboardNavigationMode.Cycle);
  var head=new DockPanel{Margin=new Thickness(18,8,18,8)};
  var title=SizedText(SettingsCopy(doc[0]),18,false);title.Foreground=Ink("#12345c");title.Margin=new Thickness(0);title.VerticalAlignment=VerticalAlignment.Center;
  Add(head,close,Dock.Right);head.Children.Add(title);Add(dock,head,Dock.Top);
  var body=new StackPanel{Margin=new Thickness(18,0,18,23)};
  for(int i=1;i<doc.Length;i++){
   bool heading=i%2==0;
   var line=SizedText(doc[i],heading?16:15,heading);
   line.Foreground=Ink("#12345c");line.Margin=new Thickness(0,heading?15:i==doc.Length-1?2:5,0,i==doc.Length-1?3:0);
   line.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;line.LineHeight=heading?20:25.5;
   body.Children.Add(line);
  }
  dock.Children.Add(new ScrollViewer{Name="NoticeBody",Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  layers.Children[0].IsEnabled=false;layers.Children.Add(shade);close.Focus();
 }

 Action closeAccountDialog;
 void DismissAccountDialog(){if(closeAccountDialog!=null)closeAccountDialog();}
 void AccountDialog(string title,bool fromAccountMenu=false){
  var owner=session;
  if(owner==null||(!fromAccountMenu&&currentView!=labels["settings"])||closeAccountDialog!=null)return;
  bool renaming=title=="账号昵称"||title=="设置昵称"||title=="修改昵称";
#if UNIFIED
  if(renaming&&(account!=null||fromAccountMenu))return;
#else
  if(renaming)return;
#endif
  var origin=System.Windows.Input.Keyboard.FocusedElement;
  bool changing=title=="修改密码",resetting=title=="忘记密码";
  var layer=new Border{Background=Ink("#1a000000")};
  System.Windows.Input.KeyboardNavigation.SetTabNavigation(layer,System.Windows.Input.KeyboardNavigationMode.Cycle);
  var content=new StackPanel();
  var frame=new Border{Child=content,Width=402,Background=Ink("#ffffff"),BorderThickness=new Thickness(1),
    BorderBrush=Ink("#cadef6"),CornerRadius=new CornerRadius(12),Padding=new Thickness(20),VerticalAlignment=VerticalAlignment.Center};
  layer.Child=frame;
  var heading=Text(SettingsCopy(title),16,true);heading.Foreground=Ink("#18324f");heading.Margin=new Thickness(0,0,0,changing?0:resetting?5:6);content.Children.Add(heading);
  Action<string,Control> addInput=(caption,field)=>{
   caption=SettingsCopy(caption);
   var label=Text(caption);label.Foreground=Ink("#18324f");label.Margin=new Thickness(0,changing?10:6,0,4);
   content.Children.Add(label);
   System.Windows.Automation.AutomationProperties.SetName(field,caption);
   field.BorderThickness=new Thickness(0);field.Background=System.Windows.Media.Brushes.Transparent;
   field.VerticalContentAlignment=VerticalAlignment.Center;
   var outline=new Border{BorderBrush=Ink("#cadef6"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),IsHitTestVisible=false};
   field.IsKeyboardFocusWithinChanged+=(s,e)=>{
    outline.BorderBrush=Ink(field.IsKeyboardFocusWithin?"#101010":"#cadef6");
    outline.BorderThickness=new Thickness(field.IsKeyboardFocusWithin?2:1);
   };
   content.Children.Add(new Grid{Children={field,outline}});
  };
  var email=new TextBox{MinHeight=31,Padding=new Thickness(6,2,6,2),BorderBrush=Ink("#c2d8ff")};
  var fields=new System.Collections.Generic.List<PasswordBox>();
  if(changing){
   foreach(string name in new[]{"当前密码","新密码","确认新密码"}){
    var input=new PasswordBox{MinHeight=31,MaxLength=128,Padding=new Thickness(6,1,6,1),BorderBrush=Ink("#c2d8ff")};
    addInput(name,input);fields.Add(input);
   }
  }else if(renaming){
   addInput("账号昵称（最多 24 字，留空保存可清除）",email);
  }else if(resetting){
   addInput("账号邮箱",email);
  }else{
   var question=Text(SettingsCopy("确认退出当前账号？"));question.Margin=new Thickness(0,6,0,4);question.Foreground=Ink("#18324f");
   content.Children.Add(question);
  }
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
  bool savingNickname=false;
  Action cancelEdit=()=>{if(!savingNickname)DismissAccountDialog();};
  var cancel=Btn(SettingsCopy("取消"),cancelEdit);
  Action saveName=null;
  var accept=Primary(SettingsCopy(renaming?"保存":changing?"确认修改":resetting?"发送重置邮件":"确认退出"),async()=>{
   if(renaming){if(saveName!=null)saveName();return;}
#if UNIFIED
   if(changing){
    if(session==owner&&layer.IsEnabled)await ChangeUnifiedPassword(owner,layer,fields);
    return;
   }
#endif
   if(session!=owner||changing)return;
   if(resetting&&!email.Text.Contains("@")){email.Focus();return;}
   string address=email.Text.Trim();DismissAccountDialog();
   if(!resetting){await SignOut();return;}
   panel.Children.Clear();
   Access(true,address,(mail,secret,message)=>{
    if(session!=owner)return;
    if(!String.IsNullOrEmpty(message))ForgetAccount();else ShowView(labels["settings"]);
   },panel,true);
  });
#if !UNIFIED
  if(changing){
   accept.IsEnabled=false;accept.ToolTip="当前服务未提供修改密码入口";
   ToolTipService.SetShowOnDisabled(accept,true);
  }
#endif
  foreach(var b in new[]{cancel,accept}){
   b.MinHeight=30;b.Margin=new Thickness(8,0,0,0);b.Padding=new Thickness(11,3,11,3);actions.Children.Add(b);
  }
  cancel.MinWidth=50;accept.MinWidth=resetting?102:76;
  content.Children.Add(actions);
  closeAccountDialog=()=>{
   foreach(var input in fields)input.Clear();
   email.Clear();layers.Children.Remove(layer);layers.Children[0].IsEnabled=true;closeAccountDialog=null;
   if(session==owner&&origin!=null)System.Windows.Input.Keyboard.Focus(origin);
  };
  layer.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){cancelEdit();e.Handled=true;}};
  layers.Children[0].IsEnabled=false;layers.Children.Add(layer);
#if UNIFIED
  if(renaming){
   var status=Text("正在读取昵称…");status.TextWrapping=TextWrapping.Wrap;
   content.Children.Insert(content.Children.Count-1,status);
   var clear=Btn("清空",()=>{email.Clear();email.Focus();});
   actions.Children.Insert(0,clear);
   Func<bool> current=()=>session==owner&&account==null&&currentView==labels["settings"]&&layers.Children.Contains(layer);
   string previous=null;
   bool mustCheck=false;
   Func<bool,Task> update=async save=>{
    if(!current())return;
    var name=email.Text.Trim();
    if(save&&(name.Contains("@")||System.Text.Encoding.UTF32.GetByteCount(name)>96)){
     status.Text="昵称最多 24 字，不能包含 @。";email.Focus();return;
    }
    accept.IsEnabled=clear.IsEnabled=email.IsEnabled=false;
    savingNickname=save;
    cancel.IsEnabled=!savingNickname;
    bool checkingSave=!save&&mustCheck;
    status.Text=save?"正在保存…":checkingSave?"正在核对上次保存…":"正在读取昵称…";
    bool conflict=false;
    try{
     if(save){
      try{name=await Task.Run(()=>owner.SaveNickname(previous,name));}
      catch(CenterSession.NicknameChanged){conflict=true;}
      if(!current())return;
     }
     var latest=await Task.Run(()=>owner.ReadNickname());
     if(!current())return;
     previous=latest;
     heading.Text=WalletCopy(latest.Length==0?"设置昵称":"修改昵称");
     mustCheck=false;
     if(conflict||(save&&latest!=name))
      status.Text="昵称已在别处更新，当前"+(latest==""?"为空":"为「"+latest+"」")+"。已保留输入，请核对后再保存。";
     else if(checkingSave&&latest!=name)
      status.Text="当前昵称"+(latest==""?"为空":"为「"+latest+"」")+"。输入已保留，请核对后再保存。";
     else{
      email.Text=latest;
      status.Text=!save&&!checkingSave?"":latest==""?"昵称已清空。":"昵称已保存。";
     }
    }catch(CenterSession.Expired){if(current()){DismissAccountDialog();ForgetAccount();}return;}
    catch(CenterSession.Throttled){status.Text="修改过于频繁，请稍后重试。";}
    catch(ArgumentException){status.Text="昵称格式不符合要求，请修改后重试。";}
    catch{
     mustCheck=mustCheck||save;
     status.Text=mustCheck?"保存结果未确认，请先核对当前昵称。":"无法读取昵称，请重试。";
    }
    finally{
     savingNickname=false;
     if(current()){
      cancel.IsEnabled=true;
      accept.Content=mustCheck?"核对昵称":previous==null?"重试":"保存";
      accept.IsEnabled=true;
      clear.IsEnabled=email.IsEnabled=previous!=null&&!mustCheck;
      if(email.IsEnabled)email.Focus();else accept.Focus();
     }
    }
   };
   email.TextChanged+=(s,e)=>{if(email.IsEnabled)status.Text="";};
   saveName=async()=>{if(accept.IsEnabled)await update(previous!=null&&!mustCheck);};
   saveName();return;
  }
#endif
  if(changing)fields[0].Focus();else if(resetting)email.Focus();else cancel.Focus();
 }
#if UNIFIED
 Border visibleAccessCard;
 sealed partial class CenterSession {
  public void ResetFromMail(string token,string password){
   var receipt=Call<System.Collections.Generic.Dictionary<string,object>>("reset",new{token,password});
   object changed;
   if(receipt==null||!receipt.TryGetValue("reset",out changed)||!Object.Equals(changed,true))
    throw new System.IO.InvalidDataException();
  }
 }
 void ResetAccess(string address,Action<string,string,string> done,Panel target,bool requested,Action<string> resetCompleted){
  var host=target??panel;
  var root=new StackPanel();
  var card=LoginCard(root);
  host.Children.Add(card);
  var api=new CenterSession();
  var title=Text("",26,true);
  title.Margin=new Thickness(9,6,4,4);
  var email=new TextBox{Name="AccessEmail",Text=address};
  var code=new PasswordBox{Name="AccessCode",MaxLength=512};
  var password=new PasswordBox{Name="AccessPassword",MaxLength=128};
  var repeat=new PasswordBox{Name="AccessRepeat",MaxLength=128};
  foreach(Control field in new Control[]{email,code,password,repeat}){
   field.Padding=new Thickness(10,6,10,6);field.MinHeight=35;
   field.Margin=new Thickness(2,1,2,1);field.BorderBrush=Ink("#aab1bd");
  }
  var status=Text("");
  int step=0;
  string notice="";
  var nextMail=DateTime.MinValue;
  Action clearPasswords=()=>{password.Clear();repeat.Clear();};
  Action clear=()=>{code.Clear();clearPasswords();};
  Action<string> showNotice=key=>{
   notice=key;
   status.Text=key==""?"":SettingsCopy(key);
   status.Visibility=key==""?Visibility.Collapsed:Visibility.Visible;
  };
  var send=Primary("",()=>{});send.Name="AccessSend";
  var existing=Btn("",()=>{});existing.Name="AccessExistingCode";
  var advance=Primary("",()=>{});advance.Name="AccessNext";
  var previous=Btn("",()=>{});previous.Name="AccessPrevious";
  var submit=Primary("",()=>{});submit.Name="AccessSubmit";
  var back=Btn("",()=>{});back.Name="AccessReturn";
  foreach(var button in new[]{send,existing,advance,previous,submit,back}){
   bool primary=button==send||button==advance||button==submit;
   button.Template=FlatLoginButton;button.Padding=new Thickness(12,5,12,5);
   button.MinHeight=34;button.Margin=new Thickness(4,4,4,3);
   button.BorderBrush=Ink(primary?"#a2b6e9":"#dce8ff");
   if(primary)button.Background=Ink("#2056df");
  }
  Action<Control,string> fieldRow=(field,key)=>{
   var label=SettingsCopy(key);
   System.Windows.Automation.AutomationProperties.SetName(field,label);
   root.Children.Add(Text(label));root.Children.Add(field);
  };
  var options=new WrapPanel();
  Action render=()=>{
   options.Children.Clear();
   root.Children.Clear();
   title.Text=SettingsCopy(step==0?"忘记密码":step==1?"输入重置码":step==2?"重设密码":"密码重设完成");
   root.Children.Add(title);
   if(step==0){
    root.Children.Add(Text(SettingsCopy("重设后，原登录会话将失效。")));
    fieldRow(email,"注册邮箱");
    send.Content=SettingsCopy("继续，获取验证码");existing.Content=SettingsCopy("已有重置码");
    options.Children.Add(send);options.Children.Add(existing);
   }else if(step==1){
    root.Children.Add(Text(email.Text.Trim()));
    fieldRow(code,"邮件中的重置码");
    // This endpoint consumes the reset code only together with the new password.
    root.Children.Add(Text(SettingsCopy("重设时会一并验证邮件中的重置码。")));
    advance.Content=SettingsCopy("下一步");options.Children.Add(advance);
   }else if(step==2){
    fieldRow(password,"新密码（8 至 128 个字符）");fieldRow(repeat,"确认新密码");
    submit.Content=SettingsCopy("确认重设");options.Children.Add(submit);
   }else root.Children.Add(Text(SettingsCopy("密码已更新，请重新登录。")));
   if(step==1||step==2){previous.Content=SettingsCopy("上一步");options.Children.Add(previous);}
   back.Content=SettingsCopy(requested&&step<3?"返回设置":"返回登录");
   showNotice(notice);root.Children.Add(status);root.Children.Add(options);root.Children.Add(back);
   scroll.ScrollToTop();
  };
  Action<int,string> move=(to,message)=>{
   step=to;notice=message;render();
   if(step==0)email.Focus();else if(step==1)code.Focus();else if(step==2)password.Focus();else back.Focus();
  };
  Func<bool> validEmail=()=>{
   if(ValidMemberAddress(email.Text.Trim()))return true;
   showNotice("请输入邮箱地址");email.Focus();return false;
  };
  Func<bool,Task> perform=async completing=>{
   if(!root.IsEnabled||!card.IsLoaded||step!=(completing?2:0)||!validEmail())return;
   if(!completing&&DateTime.UtcNow<nextMail){showNotice("请稍后再发送，或使用已收到的邮件。");return;}
   string mail=email.Text.Trim(),token=code.Password.Trim(),secret=password.Password;
   if(completing&&(secret.Length<8||secret!=repeat.Password)){
    showNotice("请确认两次密码一致，且至少 8 个字符。");return;
   }
   root.IsEnabled=false;showNotice("正在处理…");
   try{
    if(!completing){
     await Task.Run(()=>api.SendCode(true,mail));
     if(!card.IsLoaded)return;
     nextMail=DateTime.UtcNow.AddSeconds(60);
     move(1,"如该邮箱可用于找回密码，请查收验证码。");
    }else{
     await Task.Run(()=>api.ResetFromMail(token,secret));
     if(!card.IsLoaded)return;
     clear();
     if(resetCompleted!=null)resetCompleted(mail);
     move(3,"");
    }
   }catch(CenterSession.Throttled){showNotice("操作频繁，请稍后再试。");}
   catch(CenterSession.Expired){
    if(completing){clear();move(1,"重设未通过，请核对最新邮件和填写的信息。");}
    else showNotice("未能发送，请核对邮箱或稍后重试。");
   }catch{
    if(completing){clear();move(1,"重设结果未确认，请先尝试登录。");}
    else showNotice("未确认发送结果，请检查网络和收件箱。");
   }finally{root.IsEnabled=true;token=secret=null;}
  };
  send.Click+=async(s,e)=>await perform(false);
  existing.Click+=(s,e)=>{if(step==0&&root.IsEnabled&&validEmail())move(1,"");};
  advance.Click+=(s,e)=>{
   if(step!=1||!root.IsEnabled)return;
   if(String.IsNullOrWhiteSpace(code.Password)){showNotice("请填写邮件中的重置码。");return;}
   move(2,"");
  };
  previous.Click+=(s,e)=>{if(step==1)clear();else clearPasswords();move(step-1,"");};
  submit.Click+=async(s,e)=>await perform(true);
  back.Click+=(s,e)=>{
   clear();host.Children.Remove(card);
   done(step==3?email.Text.Trim():address,null,step==3?SettingsCopy("密码已更新，请重新登录。"):"");
  };
  SelectionChangedEventHandler translate=(s,e)=>move(step,notice);
  languages.SelectionChanged+=translate;
  visibleAccessCard=card;
  card.Unloaded+=(s,e)=>{
   clear();languages.SelectionChanged-=translate;
   if(visibleAccessCard==card)visibleAccessCard=null;
  };
  render();
  if(requested){
   RoutedEventHandler start=null;start=async(s,e)=>{card.Loaded-=start;await perform(false);};card.Loaded+=start;
  }else{card.UpdateLayout();email.Focus();}
 }
#endif
 void Access(bool reset,string address,Action<string,string,string> done,Panel target=null,bool requested=false,Action<string> resetCompleted=null){
#if UNIFIED
  if(reset){ResetAccess(address,done,target,requested,resetCompleted);return;}
#endif
  var host=target??panel;
  var title=reset?"找回密码":"注册玄钧账号";
  var hint=reset?"重置后，旧登录会话将失效。":"一个账号通用官网和桌面版。";
  Border card;
  StackPanel root;
#if UNIFIED
  if(target!=null&&!requested){
   root=new StackPanel();
   card=LoginCard(root);
   host.Children.Add(card);
   var heading=Text(title,26,true);heading.Margin=new Thickness(9,6,4,4);
   root.Children.Add(heading);root.Children.Add(Text(hint,14));
  }else
#endif
  {
   card=Card(title,hint,host);
   if(target!=null)card.MaxWidth=420;
   root=(StackPanel)card.Child;
  }
  Func<string,string> accessCopy=key=>key;
#if UNIFIED
  accessCopy=key=>EnterpriseLocaleText(enterpriseAccountRows,key,Math.Max(0,languages.SelectedIndex));
#endif
  var email=new TextBox{Name="AccessEmail",Padding=new Thickness(10),Text=address};
  var emailLabel=Text(accessCopy("邮箱"));
  root.Children.Add(emailLabel);root.Children.Add(email);
  var options=new WrapPanel();root.Children.Add(options);
  var send=Primary(reset?"发送重置邮件":accessCopy("发送验证码"),()=>{});send.Name="AccessSend";
  var fields=new StackPanel{Visibility=Visibility.Collapsed};
  var code=new PasswordBox{Name="AccessCode",MaxLength=reset?512:6,Padding=new Thickness(10)};
  var existing=Btn(reset?"已有重置码":"已有验证码",()=>{
   fields.Visibility=Visibility.Visible;fields.UpdateLayout();code.Focus();
  });
  options.Children.Add(send);options.Children.Add(existing);
  var status=Text("");root.Children.Add(status);root.Children.Add(fields);
  fields.Children.Add(Text(reset?"邮件中的重置码":"六位邮箱验证码"));fields.Children.Add(code);
  var nick=new TextBox{Padding=new Thickness(10)};
  if(!reset){fields.Children.Add(Text("昵称（选填）"));fields.Children.Add(nick);}
  var pass=new PasswordBox{Name="AccessPassword",MaxLength=128,Padding=new Thickness(10)};
  var again=new PasswordBox{Name="AccessRepeat",MaxLength=128,Padding=new Thickness(10)};
  fields.Children.Add(Text("新密码（8 至 128 个字符）"));fields.Children.Add(pass);
  var confirmLabel=Text(accessCopy("确认新密码"));
  fields.Children.Add(confirmLabel);fields.Children.Add(again);
  var submit=Primary(reset?"重置密码":"注册并登录",()=>{});submit.Name="AccessSubmit";
  fields.Children.Add(submit);
  Action clear=()=>{pass.Clear();again.Clear();code.Clear();};
  card.Unloaded+=(s,e)=>clear();
  email.TextChanged+=(s,e)=>{clear();status.Text="";};
  var back=Btn(accessCopy("返回登录"),()=>{clear();host.Children.Remove(card);done(email.Text.Trim(),null,"");});
  root.Children.Add(back);
#if UNIFIED
  SelectionChangedEventHandler refreshAccessCopy=(s,e)=>{
   emailLabel.Text=accessCopy("邮箱");
   confirmLabel.Text=accessCopy("确认新密码");
   back.Content=accessCopy("返回登录");
   if(!reset)send.Content=accessCopy("发送验证码");
  };
  languages.SelectionChanged+=refreshAccessCopy;
  visibleAccessCard=card;
  card.Unloaded+=(s,e)=>{
   languages.SelectionChanged-=refreshAccessCopy;
   if(visibleAccessCard==card)visibleAccessCard=null;
  };
  if(target!=null&&!requested){
   foreach(Control field in new Control[]{email,code,nick,pass,again}){
    field.Padding=new Thickness(10,6,10,6);field.MinHeight=35;
    field.Margin=new Thickness(2,1,2,1);field.BorderBrush=Ink("#aab1bd");
   }
   foreach(var button in new[]{send,existing,submit,back}){
    button.Template=FlatLoginButton;button.Padding=new Thickness(12,5,12,5);
    button.MinHeight=34;button.Margin=new Thickness(4,4,4,3);
    bool primary=button==send||button==submit;
    button.BorderBrush=Ink(primary?"#a2b6e9":"#dce8ff");
    if(primary)button.Background=Ink("#2056df");
   }
   scroll.ScrollToTop();
  }
#endif
  var api=new CenterSession();var next=DateTime.MinValue;
  Func<bool,Task> request=async verify=>{
   if(!root.IsEnabled||!card.IsLoaded)return;
   string mail=email.Text.Trim();
   if(!mail.Contains("@")){status.Text="请填写邮箱。";return;}
   if(!verify&&DateTime.UtcNow<next){status.Text="请稍后再发送，或使用已收到的邮件。";return;}
   string token=code.Password.Trim(),secret=pass.Password,name=nick.Text.Trim();
   if(verify){
    if(token.Length==0||(!reset&&!System.Text.RegularExpressions.Regex.IsMatch(token,"^[0-9]{6}$"))){status.Text=reset?"请填写重置码。":"请填写六位数字验证码。";return;}
    if(secret.Length<8||secret!=again.Password){status.Text="请确认两次密码一致，且至少 8 个字符。";return;}
   }
   root.IsEnabled=false;status.Text="正在处理…";
   try{
    if(!verify){
     await Task.Run(()=>api.SendCode(reset,mail));
     if(!card.IsLoaded)return;
     next=DateTime.UtcNow.AddSeconds(60);fields.Visibility=Visibility.Visible;
     status.Text=reset?"如该邮箱已注册，请查收重置邮件。":"请查看邮箱，已有账号可直接返回登录。";
    }else{
     await Task.Run(()=>api.Complete(reset,mail,token,secret,name));
     if(!card.IsLoaded)return;
     clear();host.Children.Remove(card);
     if(reset&&resetCompleted!=null)resetCompleted(mail);
     done(mail,reset?null:secret,reset?"密码已重置，请用新密码登录。":"");
    }
   }catch(CenterSession.Throttled){status.Text=accessCopy("操作频繁，请稍后再试。");}
   catch(CenterSession.Expired){status.Text=verify?"验证未通过，请核对最新邮件和填写的信息。":"未能发送，请核对邮箱或稍后重试。";}
   catch{status.Text=verify?"结果未确认，请检查网络并尝试登录。":"未确认邮件发送结果，请检查网络和收件箱。";}
   finally{root.IsEnabled=true;token=secret=null;}
  };
  send.Click+=async(s,e)=>await request(false);
  if(requested&&reset){
   RoutedEventHandler start=null;start=async(s,e)=>{card.Loaded-=start;await request(false);};card.Loaded+=start;
  }
  submit.Click+=async(s,e)=>await request(true);
  if(target!=null&&!requested){
   // The login card holding the previous focus has just been collapsed.
   card.UpdateLayout();
   email.Focus();
  }
 }
 readonly Grid layers=new Grid();
 Border welcome;
 long welcomeEnd;
 void DismissWelcome(){
  if(welcome==null)return;
  layers.Children.Remove(welcome);welcome=null;layers.Children[0].IsEnabled=true;
 }
 void Welcome(CenterSession owner){
  long now=Now();
  if(session!=owner||welcome!=null||owner.TrialEnd<=now||owner.TrialEnd>now+604800)return;
  welcomeEnd=owner.TrialEnd;
  var body=new StackPanel();
  var hero=new StackPanel();
  var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(4,0,0,0)};
  row.Children.Add(new Border{Background=Ink("#ffffff"),CornerRadius=new CornerRadius(6),Padding=new Thickness(6,1,6,1),Child=new Image{Source=logo,Width=76,Height=32}});
  var tag=Text("  注册成功",14);tag.Foreground=Ink("#ffffff");row.Children.Add(tag);hero.Children.Add(row);
  var title=Text("你的新人礼已到账",26,true);title.Foreground=Ink("#ffffff");hero.Children.Add(title);
  var blue=new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Color.FromRgb(20,61,195),System.Windows.Media.Color.FromRgb(22,127,246),25);
  body.Children.Add(new Border{CornerRadius=new CornerRadius(18,18,0,0),Background=blue,Padding=new Thickness(23,14,23,16),Child=hero});
  var items=new StackPanel{Margin=new Thickness(24,10,24,18)};body.Children.Add(items);
  items.Children.Add(Text("7 天免费会员",20,true));
  items.Children.Add(Text("任务协作 · "+Beijing(welcomeEnd)+" 到期",14));
  if(balance!=null&&balance.verifiedOwner&&!balance.empty){
   var c=balance.coupon;
   if(c!=null&&c.currency=="CNY"&&c.usable&&c.remainingFen>0&&c.remainingFen<=100000&&c.remainingUses>0&&c.remainingUses<=5&&c.expires>now&&c.expires<253401000000L){
    welcomeEnd=Math.Min(welcomeEnd,c.expires);
    var block=new StackPanel();
    var amount=Text("新人抵扣券  ¥"+(c.remainingFen/100m).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture),18,true);
    amount.Foreground=Ink("#174ec5");block.Children.Add(amount);
    block.Children.Add(Text("剩余 "+c.remainingUses+" 次 · "+Beijing(c.expires)+" 到期",13));
    block.Children.Add(Text("90 天内最多抵扣 5 笔订单，每笔最多抵扣适用自营服务折后价的 50%。第三方费用除外。",14));
    items.Children.Add(new Border{Background=Ink("#edf5ff"),CornerRadius=new CornerRadius(14),Padding=new Thickness(12,6,12,8),Margin=new Thickness(0,8,0,8),Child=block});
   }
   if(balance.registrationECV>0)items.Children.Add(Text("注册赠送 "+balance.registrationECV+" ECV",15,true));
  }
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
  items.Children.Add(actions);
  var detail=Btn("查看我的权益",()=>{DismissWelcome();if(session==owner)ShowView(labels["benefits"]);});
  detail.Name="WelcomeBenefits";actions.Children.Add(detail);
  var start=Primary("开始使用",DismissWelcome);actions.Children.Add(start);
  var box=new Border{Width=458,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Background=Ink("#ffffff"),CornerRadius=new CornerRadius(18),Child=body};
  welcome=new Border{Background=Ink("#66051d46"),Child=new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Center}};
  welcome.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;DismissWelcome();}};
  layers.Children[0].IsEnabled=false;layers.Children.Add(welcome);start.Focus();
 }
}
