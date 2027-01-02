using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

partial class Workspace {
    static string LocalEditText(string text){
        return text.Replace("\r\n","\n").Replace('\r','\n');
    }

    static bool TryAssistSendRecipient(string spoken,ChatFile[] recipients,out string name){
        name="";
        if(spoken=="发送文件")return true;
        const string prefix="发送给";
        if(!spoken.StartsWith(prefix,StringComparison.Ordinal)||recipients==null)return false;
        var candidate=spoken.Substring(prefix.Length).Trim();
        if(candidate.Length==0||!recipients.Any(person=>person!=null&&
            String.Equals(person.name,candidate,StringComparison.OrdinalIgnoreCase)))return false;
        name=candidate;
        return true;
    }
    static string RecipientLabel(ChatFile[] members,ChatFile member){
        bool duplicate=members.Count(x=>x.name==member.name)>1;
        int length=Math.Min(6,member.id.Length);
        while(duplicate&&length<member.id.Length&&members.Any(x=>x!=member&&x.name==member.name&&
            x.id.EndsWith(member.id.Substring(member.id.Length-length),StringComparison.Ordinal)))length++;
        return duplicate?"尾号 "+member.id.Substring(member.id.Length-length)+" · "+member.name:member.name;
    }
    static Window RecipientWindow(Window parent,string company,string roomTitle,string fileName,long size,
                                  ChatFile[] members,string spoken,Func<bool> current){
        var win=new Window{Owner=parent,Title="发送文件",Width=430,MaxHeight=480,SizeToContent=SizeToContent.Height,
            Background=Ink("#f4f8ff"),FontFamily=parent.FontFamily,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize};
        var box=new StackPanel{Margin=new Thickness(20)};
        win.Content=box;
        var header=new DockPanel();
        var bytes=Text(size.ToString("N0")+" 字节",13);
        bytes.VerticalAlignment=VerticalAlignment.Center;
        Add(header,bytes,Dock.Right);
        var file=Text(fileName,16,true);
        file.TextWrapping=TextWrapping.NoWrap;file.TextTrimming=TextTrimming.CharacterEllipsis;file.ToolTip=fileName;
        header.Children.Add(file);box.Children.Add(header);
        var location=Text(company+" · "+roomTitle,13);
        location.MaxHeight=48;location.ToolTip=location.Text;box.Children.Add(location);
        var search=new TextBox{Name="RecipientSearch",Text=spoken,Padding=new Thickness(8),Margin=new Thickness(4)};
        System.Windows.Automation.AutomationProperties.SetName(search,"搜索收件人");
        box.Children.Add(search);
        var list=new ListBox{Name="FileRecipients",MaxHeight=148,MinHeight=55,Margin=new Thickness(4)};
        box.Children.Add(list);
        var note=Text("",13);note.MaxHeight=50;box.Children.Add(note);
        var controls=new WrapPanel();
        var confirm=Btn("确认发送",()=>{});
        confirm.Name="ConfirmRecipient";confirm.Background=Ink("#195bcd");confirm.Foreground=System.Windows.Media.Brushes.White;
        confirm.IsEnabled=false;
        controls.Children.Add(confirm);controls.Children.Add(Btn("取消",()=>win.Close()));box.Children.Add(controls);
        list.SelectionChanged+=(s,e)=>{
            var selected=list.SelectedItem as ListBoxItem;
            confirm.IsEnabled=selected!=null;
            note.Text=selected==null?"请选择收件人。":"仅发送给 "+selected.Content;
            note.ToolTip=note.Text;
        };
        Action refresh=()=>{
            list.SelectedIndex=-1;
            list.Items.Clear();
            confirm.IsEnabled=false;
            foreach(var member in members){
                if(member.name.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)<0)continue;
                var label=RecipientLabel(members,member);
                list.Items.Add(new ListBoxItem{Content=label,ToolTip=label,Padding=new Thickness(8,5,8,5),Tag=member});
            }
            note.Text=list.Items.Count==0?"没有匹配的成员，请修改姓名。":"请选择收件人。";
            // A spoken name is only a filter, including when exactly one member matches.
            if(spoken.Length>0&&list.Items.Count>0)note.Text="请核对姓名，手动选择收件人。";
        };
        search.TextChanged+=(s,e)=>refresh();
        refresh();
        confirm.Click+=(s,e)=>{
            if(!current()){win.Close();return;}
            var row=list.SelectedItem as ListBoxItem;
            if(row==null||!row.IsEnabled)return;
            win.Tag=row.Tag;win.DialogResult=true;
        };
        var watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        watch.Tick+=(s,e)=>{if(!current())win.Close();};
        win.Loaded+=(s,e)=>watch.Start();win.Closed+=(s,e)=>watch.Stop();
        return win;
    }

    Window CreateAssistEditor(Window parent,UnifiedTextFile file,Func<bool> current,Action stopAssist){
        return CreateScopedAssistEditor(parent,file,current,null,stopAssist);
    }
    Window CreateScopedAssistEditor(Window parent,UnifiedTextFile file,Func<bool> current,Action pauseAssist,Action stopAssist){
        var dialog=new Window{Owner=parent,Title="编辑文件",Width=620,Height=465,MinWidth=420,MinHeight=300,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
            FontFamily=FontFamily,Background=Ink("#f4f8ff")};
        var body=new DockPanel{Margin=new Thickness(18)};
        dialog.Content=body;
        var title=Text(file.Name,17,true);
        title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
        title.ToolTip=file.Name;
        Add(body,title,Dock.Top);
        var tools=new WrapPanel();
        Add(body,tools,Dock.Bottom);
        var notice=Text("可直接编辑或口述文字。保存前请核对内容。",13);
        notice.Name="EditNotice";notice.TextWrapping=TextWrapping.Wrap;
        Add(body,notice,Dock.Bottom);
        var edit=new TextBox{Name="EditDocument",Text=file.Text,AcceptsReturn=true,AcceptsTab=true,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap,
            FontSize=15,Padding=new Thickness(12),Margin=new Thickness(4,8,4,8),
            BorderBrush=Ink("#aac3e5")};
        System.Windows.Automation.AutomationProperties.SetName(edit,"文件正文");
        body.Children.Add(edit);
        var mic=Btn("语音输入",()=>{});
        var save=Primary("保存",()=>{});
        save.Name="SaveDocument";
        var cancel=Btn("返回",()=>dialog.Close());
        tools.Children.Add(mic);tools.Children.Add(save);tools.Children.Add(cancel);
        var saved=LocalEditText(file.Text);
        bool prepared=false,assistStopped=false;
        Action stopVoice=null;
        Action reset=()=>{
            prepared=false;save.Content="保存";
            save.IsEnabled=saved!=LocalEditText(edit.Text);
        };
        Action prepare=()=>{
            stopVoice();reset();
            if(!current()){dialog.Close();return;}
            if(!save.IsEnabled){notice.Text="没有待保存的修改。";return;}
            prepared=true;save.Content="确认保存";
            notice.Text="将替换所选文件。检查正文后点击确认保存。";
        };
        var thread=chatThread;
        var room=thread==null?null:thread.Unified.Room;
        var revision=thread==null?null:thread.Unified.RoomRevision;
        var send=Btn("发送给…",()=>{});
        send.Name="SendDocument";
        bool maySend=IsUnifiedEnterprise(thread)&&!String.IsNullOrEmpty(room);
        if(maySend)tools.Children.Insert(2,send);
        Func<bool> valid=()=>!assistStopped&&dialog.IsVisible&&current()&&maySend&&thread==chatThread&&
            UnifiedChatAllowed(thread)&&thread.Unified.Room==room&&thread.Unified.RoomRevision==revision;
        ChatFile[] voiceRecipients=null;
        if(maySend)dialog.Loaded+=async(s,e)=>{
            try{
                if(!valid())return;
                var client=await UnifiedChannel(thread);
                if(!valid())return;
                var answer=await TransferInRoom(client,new{action="recipients",chat=room},revision);
                if(valid())voiceRecipients=answer.recipients;
            }catch(Exception){
                // A named utterance is ordinary dictation until the room confirms the roster.
                voiceRecipients=null;
            }
        };
        var attempts=new Dictionary<string,string>();
        Func<string,Task> choose=async spoken=>{
            if(!valid()||!send.IsEnabled)return;
            stopVoice();
            if(saved!=LocalEditText(edit.Text)){notice.Text="请先保存修改，再选择收件人。";return;}
            send.IsEnabled=edit.IsEnabled=mic.IsEnabled=false;
            notice.Text="正在核对本会话成员…";
            bool submitted=false;
            try{
                var client=await UnifiedChannel(thread);
                if(!valid())return;
                var answer=await TransferInRoom(client,new{action="recipients",chat=room},revision);
                if(!valid())return;
                var people=answer.recipients;
                if(people==null||people.Any(x=>x==null||String.IsNullOrWhiteSpace(x.name)||String.IsNullOrWhiteSpace(x.id)))
                    throw new InvalidDataException();
                if(people.Length==0){notice.Text="当前会话暂无可接收文件的其他企业成员。";return;}
                var picker=RecipientWindow(dialog,UnifiedOwner(thread.Unified.Org),UnifiedDisplayTitle(thread),file.Name,file.ByteLength,
                    people,spoken,valid);
                if(picker.ShowDialog()!=true||!valid()){notice.Text="已取消，未发送文件。";return;}
                var person=(ChatFile)picker.Tag;
                var sha=file.CheckedDigest();
                string key=person.id+"|"+sha,request;
                if(!attempts.TryGetValue(key,out request))attempts[key]=request=Guid.NewGuid().ToString("N");
                if(!valid())return;
                submitted=true;
                var receipt=await TransferInRoom(client,new{action="offer_to",chat=room,request_id=request,
                    recipient=person.id,recipientName=person.name,recipientRevision=person.roomRevision,
                    name=file.Name,size=file.ByteLength,sha},revision);
                if(!valid())return;
                if(receipt==null||!receipt.complete||receipt.recipient!=person.id||String.IsNullOrEmpty(receipt.id))
                    throw new InvalidDataException();
                file.BindOffer(room,receipt.id,sha);
                attempts.Remove(key);
                notice.Text="已登记发给 "+RecipientLabel(people,person)+" 的附件，等待传输和对方保存。请保持对话打开，在聊天附件中刷新查看保存回执。";
            }catch(UnauthorizedAccessException){
                if(valid())notice.Text="会话或成员权限已变化，请重新选择收件人。";
            }catch(Exception){
                if(valid())notice.Text=submitted?"附件登记结果未确认，请先刷新附件核对原单。":"请核对文件版本、成员和会话权限。";
            }finally{if(dialog.IsVisible){edit.IsEnabled=true;send.IsEnabled=mic.IsEnabled=!assistStopped;}}
        };
        send.Click+=async(s,e)=>await choose("");
        stopVoice=BindDictation(edit,mic,save,reset,spoken=>{
            if(!current()){dialog.Close();return true;}
            if(assistStopped)return true;
            if(CancelAssistCommand(spoken)){
                stopVoice();reset();notice.Text="已取消操作，正文未变。";return true;
            }
            var stop=ScreenStopRequest(spoken);
            if(stop!=null){
                stopVoice();
                if(stop=="停止协助"){
                    assistStopped=true;
                    mic.IsEnabled=send.IsEnabled=false;
                    reset();
                    stopAssist();
                    if(saved==LocalEditText(edit.Text))dialog.Close();
                    else notice.Text="协助已停止。修改尚未保存，可手动保存或返回。";
                }
                else{
                    reset();
                    if(pauseAssist!=null)pauseAssist();
                    notice.Text=pauseAssist==null?"已暂停语音输入。":"已暂停协助，正文已保留。";
                }
                return true;
            }
            string name;
            if(TryAssistSendRecipient(spoken,valid()?voiceRecipients:null,out name)){
                stopVoice();
                if(!maySend){notice.Text="请在已建立的企业会话中发送附件。";return true;}
                dialog.Dispatcher.BeginInvoke(new Action(async()=>await choose(name)));
                return true;
            }
            if(ManualAssistConfirmation(spoken)){
                stopVoice();notice.Text="请核对正文，手动点击保存。";return true;
            }
            if(spoken=="保存文件"||spoken=="确认保存"||spoken=="保存"){
                prepare();return true;
            }
            return false;
        },reset,text=>notice.Text=text);
        edit.TextChanged+=(s,e)=>{
            if(prepared)notice.Text="内容已修改，请重新核对。";
            reset();
        };
        save.Click+=(s,e)=>{
            if(!prepared){prepare();return;}
            if(!current()){dialog.Close();return;}
            var next=LocalEditText(edit.Text);
            try{
                file.Save(next,current);
                saved=next;
                notice.Text="已保存。";
            }catch(UnauthorizedAccessException){notice.Text="未保存，请检查文件权限和当前授权。";}
            catch(Exception){notice.Text="未保存。请核对文件是否已被修改或占用。";}
            reset();
        };
        var watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        watch.Tick+=(s,e)=>{if(!current())dialog.Close();};
        dialog.ContentRendered+=(s,e)=>{edit.Focus();edit.CaretIndex=edit.Text.Length;watch.Start();};
        dialog.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;dialog.Close();}
            if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;prepare();}
        };
        dialog.Closing+=(s,e)=>{
            stopVoice();
            if(current()&&saved!=LocalEditText(edit.Text)){
                watch.Stop();
                var leave=MessageBox.Show(dialog,"放弃尚未保存的修改？","编辑文件",MessageBoxButton.YesNo,
                    MessageBoxImage.Question,MessageBoxResult.No);
                if(leave!=MessageBoxResult.Yes&&current()){e.Cancel=true;watch.Start();}
            }
        };
        dialog.Closed+=(s,e)=>{watch.Stop();edit.IsUndoEnabled=false;edit.Clear();};
        reset();
        return dialog;
    }
}
