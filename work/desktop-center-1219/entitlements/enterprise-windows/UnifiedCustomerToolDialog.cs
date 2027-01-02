using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Workspace {
    const string CustomerReadTextTool="read_selected_text";

    static object CustomerReadTextDefinition(string protocol){
        const string description="请用户选择一个本机 TXT 或 MD 文件，预览并确认后仅返回本次正文。不接受路径或其他参数。";
        var parameters=new{type="object",properties=new System.Collections.Generic.Dictionary<string,object>(),
                           additionalProperties=false};
        if(protocol==CustomerResponses)return new{type="function",name=CustomerReadTextTool,description,parameters};
        if(protocol==CustomerChatCompletions)
            return new{type="function",function=new{name=CustomerReadTextTool,description,parameters}};
        throw new ArgumentException("未知请求协议。");
    }

    static bool CanReviewCustomerTextTools(ICustomerToolReview turn){
        return turn!=null&&turn.Complete&&turn.Calls.Count!=0&&turn.Calls.All(call=>
            call.Name==CustomerReadTextTool&&System.Text.RegularExpressions.Regex.IsMatch(
                call.Arguments,@"\A[ \t\r\n]*\{[ \t\r\n]*\}[ \t\r\n]*\z"));
    }

    CustomerToolResult[] ReviewCustomerTextTools(ICustomerToolReview turn,Func<bool> current,CancellationToken token,
                                                 IReadOnlyList<string> originalAttachments=null,string protocol=null){
        if(!CanReviewCustomerTextTools(turn)||current==null||session==null)return null;
        var owner=session;
        var thread=chatThread;
        int epoch=chatEpoch;
        Func<bool> active=()=>!token.IsCancellationRequested&&session==owner&&chatThread==thread&&
            chatEpoch==epoch&&current();
        Func<CustomerModelSettings> connection=()=>{
            if(!active())return null;
            try{
                var bound=thread.Unified.CustomerModel;
                if(bound!=null&&IsFreeEndpoint(bound.Endpoint)&&CustomerChatActive(owner,thread)&&
                   (bound.Protocol!=protocol||bound.CatalogSource==null||
                    !bound.CatalogSource.StartsWith(FreeBinding,StringComparison.Ordinal)))return null;
                var saved=bound!=null&&bound.CatalogSource!=null&&bound.Protocol==protocol?
                    ReadSelectedProfile(owner.Id,bound):ReadCustomerProfile(owner.Id,protocol);
                return turn.Matches(saved)?saved:null;
            }catch(Exception){return null;}
        };
        var results=new CustomerToolResult[turn.Calls.Count];
        for(int i=0;i<results.Length;i++){
            var settings=connection();
            if(settings==null)return null;
            var call=turn.Calls[i];
            var win=new Window{Owner=this,Title="确认回传文本",Width=580,MinWidth=420,
                SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Background=Ink("#f4f8ff"),FontFamily=FontFamily,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize};
            var box=new StackPanel{Margin=new Thickness(18)};
            win.Content=box;
            var title=Text(settings.Model+" · "+(i+1)+" / "+results.Length,16,true);
            title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            title.ToolTip=title.Text;box.Children.Add(title);
            var destination=Text(CustomerModelEndpoint(settings.Endpoint).Authority,14);
            destination.TextWrapping=TextWrapping.Wrap;box.Children.Add(destination);
            var row=new DockPanel{Margin=new Thickness(0,10,0,6)};
            var pick=Btn("选择文件",()=>{});pick.Name="ChooseCustomerText";
            Add(row,pick,Dock.Left);
            var name=Text("仅限本机 TXT 或 MD 文件",14);
            name.VerticalAlignment=VerticalAlignment.Center;
            name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
            row.Children.Add(name);box.Children.Add(row);
            var preview=new TextBox{Name="CustomerTextPreview",IsReadOnly=true,IsUndoEnabled=false,
                TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                Height=230,Margin=new Thickness(4),Padding=new Thickness(10),Visibility=Visibility.Collapsed};
            System.Windows.Automation.AutomationProperties.SetName(preview,"本次回传正文");
            box.Children.Add(preview);
            var note=Text(results.Length==1?"新选文件只回传预览正文，不发送其文件名或路径。":
                "每次单独确认，全部确认后一起回传。取消将放弃本组。",13);
            note.TextWrapping=TextWrapping.Wrap;box.Children.Add(note);
            var context=Text("续发还会携带本轮原请求及已有工具回包。"+
                (originalAttachments==null||originalAttachments.Count==0?"":
                    "下列原附件会随续发再次发给同一客户接口："+String.Join("、",originalAttachments)),13);
            context.TextWrapping=TextWrapping.Wrap;box.Children.Add(context);
            var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};
            var cancel=Btn("取消",()=>win.DialogResult=false);
            cancel.IsCancel=true;cancel.IsDefault=true;
            var confirm=Primary("确认回传",()=>{});
            confirm.Name="ConfirmCustomerText";confirm.IsEnabled=false;
            actions.Children.Add(cancel);actions.Children.Add(confirm);box.Children.Add(actions);
            // The preview and result share one immutable snapshot. No model argument is a path.
            string snapshot=null;
            bool picking=false;
            pick.Click+=(sender,args)=>{
                if(connection()==null){win.Close();return;}
                snapshot=null;confirm.IsEnabled=false;preview.Clear();preview.Visibility=Visibility.Collapsed;
                name.Text="仅限本机 TXT 或 MD 文件";name.ToolTip=null;
                var picker=new Microsoft.Win32.OpenFileDialog{Title="选择本次回传的文本",
                    Filter="文本或 Markdown 文件|*.txt;*.md",Multiselect=false,DereferenceLinks=false,CheckFileExists=true};
                picking=true;
                try{
                    if(picker.ShowDialog(win)!=true)return;
                    if(connection()==null){win.Close();return;}
                    var file=UnifiedTextFile.Open(picker.FileName);
                    if(connection()==null){win.Close();return;}
                    snapshot=file.Text;
                    preview.Text=snapshot;preview.Visibility=Visibility.Visible;
                    name.Text=file.Name+" · "+snapshot.Length+" 字";name.ToolTip=file.Name;
                    confirm.IsEnabled=true;
                }catch(Exception){
                    name.Text="无法读取，请改选本机普通文本文件。";
                }finally{picking=false;}
            };
            confirm.Click+=(sender,args)=>win.DialogResult=snapshot!=null&&connection()!=null;
            var watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
            watch.Tick+=(sender,args)=>{if(!picking&&!active())win.Close();};
            win.Loaded+=(sender,args)=>watch.Start();
            try{
                if(win.ShowDialog()!=true||snapshot==null||connection()==null)return null;
                results[i]=new CustomerToolResult(call,snapshot,true);
            }finally{watch.Stop();preview.Clear();snapshot=null;}
        }
        return results;
    }
}
