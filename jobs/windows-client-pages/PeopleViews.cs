// The application reads a directory and a conversation before showing these controls.
// The runner supplies display values only. Neither operation to invite nor to pay is included.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Workspace {
    static string InvitationText(string title){return title;}
    static string EnterpriseAccountText(string title){return title;}
    static TextBlock BindDesktopCopy(TextBlock b,DependencyProperty property,Func<string> get){
        b.SetValue(property,get());return b;
    }
    sealed class DisplayMember {
        public string id,nickname,fullname,name,maskedEmail;
        public DisplayMember(string key,string nick,string title,string email){
            id=key;nickname=nick;name=fullname=title;maskedEmail=email;
        }
    }
    static readonly DisplayMember[] membersSample={
        new DisplayMember("a","小林","林示例","li•••@e•••.invalid"),
        new DisplayMember("b","小周","周示例","zh•••@e•••.invalid"),
        new DisplayMember("c","","陈示例","ch•••@e•••.invalid")
    };
    static IEnumerable<T> Nodes<T>(DependencyObject root) where T:DependencyObject {
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var node in Nodes<T>(VisualTreeHelper.GetChild(root,i)))yield return node;
    }
    async Task RenderRoster(DisplayMember[] members,string[] ids){
        var people=new{members};
        var conversation=new{memberIds=ids};
        var account=new{id="owner"};
        string target="offline",activeChat=target;
        var enterpriseInvitationNotices=new Dictionary<string,List<Tuple<string,object>>>();
        var joined=new HashSet<string>(conversation.memberIds,StringComparer.Ordinal);
        var selections=new Dictionary<CheckBox,DisplayMember>();
        var all=new CheckBox{Content=InvitationText("允许查看此窗口的全部共享历史"),Margin=new Thickness(4,14,4,14)};
        var host=enterpriseLayout.Children.OfType<Grid>().LastOrDefault();
        if(host==null||activeChat!=target||host.Children.OfType<Border>().Any(x=>Equals(x.Tag,"invite")))return;
        var form=new StackPanel{Margin=new Thickness(18)};
        var panel=new Border{Child=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            Tag="invite",Width=345,HorizontalAlignment=HorizontalAlignment.Right,Background=Brushes.White,
            BorderBrush=Ink("#C7D9ED"),BorderThickness=new Thickness(1,0,0,0)};
        var shadow=new Border{Width=345,HorizontalAlignment=HorizontalAlignment.Right,IsHitTestVisible=false,
            Background=Brushes.White,Effect=new System.Windows.Media.Effects.DropShadowEffect{
                BlurRadius=24,Direction=180,ShadowDepth=8,Opacity=.125,Color=Color.FromRgb(24,50,79)}};
        var done=new TaskCompletionSource<bool>();
        var bar=new DockPanel();
        var closeInvite=Btn("×",()=>done.TrySetResult(false));
        closeInvite.BorderThickness=new Thickness(0);closeInvite.Padding=new Thickness(0);
        closeInvite.Height=closeInvite.MinHeight=30;closeInvite.Width=closeInvite.MinWidth=32;
        closeInvite.Margin=new Thickness(0);closeInvite.FontSize=18;closeInvite.Foreground=Ink("#18324F");
        Add(bar,closeInvite,Dock.Right);
        var inviteLabel=EnterpriseLabel(InvitationText("邀请成员"),SectionSize,true);
        inviteLabel.Margin=new Thickness(0);bar.Children.Add(inviteLabel);
        form.Children.Add(bar);
        var tabs=new WrapPanel{Margin=new Thickness(0,1,0,0)};
        var staffTab=Btn(InvitationText("本企业成员"),()=>{});
        var externalTab=Btn(enterpriseLanguageIndex==0?"外部专家":InvitationText("外部成员注册邮箱"),()=>{});
        foreach(var tab in new[]{staffTab,externalTab}){
            tab.Height=tab.MinHeight=32;tab.Margin=new Thickness(0,0,8,0);tab.Padding=new Thickness(12,3,12,3);
        }
        tabs.Children.Add(staffTab);tabs.Children.Add(externalTab);form.Children.Add(tabs);
        var listHint=EnterpriseLabel(enterpriseLanguageIndex==0?"仅列出未加入这条对话的成员。":InvitationText("本企业成员"));
        listHint.Foreground=Ink("#18324F");listHint.Margin=new Thickness(0,14,0,16);
        form.Children.Add(listHint);
        var mode=new CheckBox{Content=InvitationText("管理已加入成员"),Margin=new Thickness(4,5,4,5),
            Visibility=joined.Any(id=>id!=account.id)?Visibility.Visible:Visibility.Collapsed};
        form.Children.Add(mode);
        var roster=new StackPanel();
        var rosterFrame=new ScrollViewer{Content=roster,MaxHeight=236,Margin=new Thickness(0,10,0,9),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        rosterFrame.ScrollChanged+=(s,e)=>{
            // The approved list has a separate bottom edge. Keep the total space
            // below a fully visible list unchanged when that edge is included.
            double bottom=selections.Count>0&&rosterFrame.ScrollableHeight==0?8:9;
            if(rosterFrame.Margin.Bottom!=bottom)rosterFrame.Margin=new Thickness(0,10,0,bottom);
        };
        form.Children.Add(rosterFrame);
        Action showRoster=()=>{
            selections.Clear();roster.Children.Clear();
            foreach(var person in people.members??new DisplayMember[0]){
                if(joined.Contains(person.id)!=(mode.IsChecked==true))continue;
                var row=new DockPanel{SnapsToDevicePixels=false};
                string label=String.Join(" · ",new[]{person.nickname,person.fullname??person.name,person.maskedEmail}
                    .Where(value=>!String.IsNullOrWhiteSpace(value)));
                var select=InviteSelection(label);
                selections.Add(select,person);
                row.Children.Add(select);
                var card=new StackPanel{Margin=new Thickness(8,8,8,2)};
                card.Children.Add(EnterpriseLabel(SettingText("昵称")+" "+(String.IsNullOrWhiteSpace(person.nickname)?"—":person.nickname),BodySize,true));
                card.Children.Add(EnterpriseLabel(SettingText("姓名")+" "+(person.fullname??person.name)));
                var emailLabel=EnterpriseLabel(String.IsNullOrWhiteSpace(person.maskedEmail)?"—":person.maskedEmail,12);
                emailLabel.Foreground=Ink("#506783");card.Children.Add(emailLabel);
                foreach(TextBlock text in card.Children)text.Margin=new Thickness(4,1,4,1);
                select.Content=card;
                var frame=new Border{Child=row,BorderBrush=Ink("#DCE6F2"),
                    BorderThickness=new Thickness(1,1,1,0),MinHeight=70,SnapsToDevicePixels=true};
                if(roster.Children.Count>0){
                    var layers=new Grid();
                    frame.Child=null;
                    frame.BorderThickness=new Thickness(1,0,1,0);
                    row.Margin=new Thickness(0,1,0,0);
                    layers.Children.Add(row);
                    layers.Children.Add(new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,
                        Background=Ink("#E5EDF6"),IsHitTestVisible=false});
                    frame.Child=layers;
                }
                roster.Children.Add(frame);
            }
            if(roster.Children.Count!=0){
                var firstRow=(Border)roster.Children[0];
                var lastRow=(Border)roster.Children[roster.Children.Count-1];
                firstRow.CornerRadius=new CornerRadius(8,8,0,0);
                lastRow.CornerRadius=firstRow==lastRow?new CornerRadius(8):new CornerRadius(0,0,8,8);
                lastRow.BorderThickness=firstRow==lastRow?new Thickness(1):new Thickness(1,0,1,1);
                lastRow.MinHeight+=1;
                lastRow.Padding=new Thickness(0,0,0,1);
            }
            if(selections.Count==0)roster.Children.Add(EnterpriseLabel(
                InvitationText(mode.IsChecked==true?"暂无已加入员工。":"暂无可邀请员工。"),BodySize));
        };
        showRoster();
        var externalTitle=EnterpriseLabel(InvitationText("外部成员注册邮箱"),BodySize,true);
        form.Children.Add(externalTitle);
        var emailRows=new StackPanel();
        var emails=new List<TextBox>();
        var removeEmailButtons=new List<Button>();
        Action addEmail=null;
        addEmail=()=>{
            all.IsChecked=false;
            var row=new DockPanel();
            var email=new TextBox{MinHeight=34,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,3,0,3)};
            emails.Add(email);
            System.Windows.Automation.AutomationProperties.SetName(email,InvitationText("注册邮箱"));
            Button remove=null;
            remove=Btn("−",()=>{
                if(emails.Count==1)return;
                all.IsChecked=false;
                email.Clear();
                emails.Remove(email);emailRows.Children.Remove(row);
                removeEmailButtons.Remove(remove);
                foreach(var button in removeEmailButtons)button.IsEnabled=emails.Count>1;
            });
            removeEmailButtons.Add(remove);
            foreach(var button in removeEmailButtons)button.IsEnabled=emails.Count>1;
            var add=Btn("+",()=>{addEmail();emails.Last().Focus();});
            System.Windows.Automation.AutomationProperties.SetName(remove,InvitationText("移除邮箱输入框"));
            System.Windows.Automation.AutomationProperties.SetName(add,InvitationText("添加邮箱输入框"));
            Add(row,remove,Dock.Right);
            Add(row,add,Dock.Right);
            row.Children.Add(email);
            emailRows.Children.Add(row);
        };
        addEmail();
        var emailPanel=new DockPanel();
        emailPanel.Children.Add(new ScrollViewer{Content=emailRows,MaxHeight=133,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        form.Children.Add(emailPanel);
        all.Visibility=Visibility.Collapsed;
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
        form.Children.Add(actions);
        var note=EnterpriseLabel(InvitationText("默认可查看邀请生效后发送的消息，即使稍后才打开。外部成员只获邀访问这条对话。"),BodySize);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,-2,0,13);note.Foreground=Ink("#475E78");
        var visibilityNote=note.Text;
        form.Children.Add(note);
        // Keep the join action anchored when the optional history permission appears.
        form.Children.Add(all);
        bool outsideTab=false;
        Func<bool> hasSelection=()=>outsideTab?emails.Any(email=>!String.IsNullOrWhiteSpace(email.Text)):
            selections.Keys.Any(check=>check.IsChecked==true);
        var confirm=EnterprisePrimary(InvitationText("邀请"),()=>{throw new InvalidOperationException("Sending excluded");});
        var normal=enterpriseLanguageIndex==0?"加入对话":InvitationText("邀请");
        Action updateSelection=()=>{
            confirm.IsEnabled=hasSelection();
            all.IsEnabled=outsideTab||mode.IsChecked!=true;
            bool visible=confirm.IsEnabled&&all.IsEnabled;
            if(!visible)all.IsChecked=false;
            all.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        };
        Action<bool> switchTab=outside=>{
            if(outsideTab!=outside)all.IsChecked=false;
            outsideTab=outside;
            staffTab.Background=outside?Brushes.White:Ink("#145CC7");staffTab.Foreground=outside?Ink("#145CC7"):Brushes.White;
            externalTab.Background=outside?Ink("#145CC7"):Brushes.White;externalTab.Foreground=outside?Brushes.White:Ink("#145CC7");
            staffTab.BorderBrush=outside?Ink("#B9CCE3"):staffTab.Background;
            externalTab.BorderBrush=outside?externalTab.Background:Ink("#B9CCE3");
            note.Text=outside||enterpriseLanguageIndex!=0?visibilityNote:"默认可查看邀请生效后发送的消息。";
            listHint.Visibility=rosterFrame.Visibility=outside?Visibility.Collapsed:Visibility.Visible;
            externalTitle.Visibility=emailPanel.Visibility=outside?Visibility.Visible:Visibility.Collapsed;
            if(outside)foreach(var selection in selections.Keys)selection.IsChecked=false;
            confirm.Template=!outside&&mode.IsChecked!=true?InviteMemberFace:EnterpriseButtonFace;
            confirm.Content=outside&&enterpriseLanguageIndex==0?"发送邀请":
                !outside&&mode.IsChecked==true?InvitationText("移除成员"):normal;
            updateSelection();
        };
        staffTab.Click+=(s,e)=>switchTab(false);externalTab.Click+=(s,e)=>switchTab(true);
        RoutedEventHandler updateMemberSelection=(s,e)=>{
            var check=e.OriginalSource as CheckBox;
            if(check!=null&&selections.ContainsKey(check)){
                all.IsChecked=false;
                updateSelection();
            }
        };
        form.AddHandler(CheckBox.CheckedEvent,updateMemberSelection);
        form.AddHandler(CheckBox.UncheckedEvent,updateMemberSelection);
        form.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((s,e)=>{
            var email=e.OriginalSource as TextBox;
            if(email!=null&&emails.Contains(email)){
                all.IsChecked=false;
                if(outsideTab)note.Text=visibilityNote;
                updateSelection();
            }
        }));
        switchTab(false);confirm.Content=normal;updateSelection();
        mode.Checked+= (s,e)=>{all.IsChecked=false;showRoster();switchTab(outsideTab);};
        mode.Unchecked+=(s,e)=>{all.IsChecked=false;showRoster();switchTab(outsideTab);};
        actions.Margin=new Thickness(-4,0,0,0);
        actions.Children.Add(confirm);
        var historyHeading=EnterpriseLabel(enterpriseLanguageIndex==0?"邀请历史":InvitationText("邀请成员"),SectionSize,true);
        historyHeading.Margin=new Thickness(0,4,0,0);form.Children.Add(historyHeading);
        List<Tuple<string,object>> events;
        if(enterpriseInvitationNotices.TryGetValue(target,out events)){
            foreach(var item in events)form.Children.Add(EnterpriseLabel(String.Format(InvitationText(item.Item1),item.Item2)));
        }else if(enterpriseLanguageIndex==0){
            var noEvents=EnterpriseLabel("暂无邀请记录");noEvents.Margin=new Thickness(0,0,0,0);
            noEvents.Foreground=Ink("#18324F");form.Children.Add(noEvents);
        }
        panel.Unloaded+=(s,e)=>done.TrySetResult(false);
        panel.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)done.TrySetResult(false);};
        var conversationSurface=host.Children.OfType<DockPanel>().FirstOrDefault();
        var priorHeight=conversationSurface==null?Double.NaN:conversationSurface.Height;
        var priorAlignment=conversationSurface==null?VerticalAlignment.Stretch:conversationSurface.VerticalAlignment;
        Action fitConversation=()=>{
            if(conversationSurface!=null)conversationSurface.Height=Math.Max(0,Math.Min(480,host.ActualHeight-
                conversationSurface.Margin.Top-conversationSurface.Margin.Bottom));
        };
        SizeChangedEventHandler fitOnResize=(s,a)=>fitConversation();
        if(conversationSurface!=null){
            conversationSurface.VerticalAlignment=VerticalAlignment.Top;
            fitConversation();host.SizeChanged+=fitOnResize;
        }
        host.Children.Add(shadow);host.Children.Add(panel);
        closeInvite.Focus();
        bool confirmed=await done.Task;
        host.Children.Remove(panel);host.Children.Remove(shadow);
        if(conversationSurface!=null){
            host.SizeChanged-=fitOnResize;
            conversationSurface.Height=priorHeight;conversationSurface.VerticalAlignment=priorAlignment;
        }
        Need(!confirmed,"No invitations permitted");
    }
    void RenderName(StackPanel body,string current,Action<Action> translate){
        var conversation=new{aiNickname=current};
        var title=new StackPanel{Orientation=Orientation.Horizontal};
        var defaultName=EnterpriseLabel("");
        defaultName.VerticalAlignment=VerticalAlignment.Center;defaultName.Margin=new Thickness(0);
        defaultName.Foreground=Ink("#18324F");
        translate(()=>defaultName.Text=enterpriseLanguageIndex==0?"默认名称：":SettingText("AI 昵称"));
        title.Children.Add(defaultName);
        var defaultMark=AssistantIdentity(null);
        defaultMark.Margin=new Thickness(0);
        title.Children.Add(defaultMark);
        body.Children.Add(title);
        var name=new TextBox{Text=conversation.aiNickname??"",MaxLength=40,Width=300,
            Padding=new Thickness(8),Margin=new Thickness(4),HorizontalAlignment=HorizontalAlignment.Left};
        var nicknameLabel=EnterpriseLabel("");nicknameLabel.Margin=new Thickness(0,12,0,1);nicknameLabel.Foreground=Ink("#18324F");
        body.Children.Add(nicknameLabel);
        translate(()=>{
            nicknameLabel.Text=enterpriseLanguageIndex==0?"自定义昵称":SettingText("AI 昵称");
            System.Windows.Automation.AutomationProperties.SetName(name,SettingText("AI 昵称"));
        });
        body.Children.Add(ProfileField(name,"输入这个对话的 AI 昵称"));
        var previewTitle=EnterpriseLabel("",SectionSize,true);
        var previewArea=new StackPanel();
        previewArea.Children.Add(previewTitle);
        body.Children.Add(new Border{Child=previewArea,Padding=new Thickness(12),Width=480,MinHeight=167,HorizontalAlignment=HorizontalAlignment.Left,
            BorderBrush=Ink("#CFDEF0"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,1,0,0)});
        translate(()=>previewTitle.Text=enterpriseLanguageIndex==0?"修改效果预览":SettingText("昵称预览"));
        var preview=new StackPanel{Margin=new Thickness(0,1,0,0)};
        previewArea.Children.Add(preview);
        Action refresh=()=>{
            string value=String.IsNullOrWhiteSpace(name.Text)?DefaultAssistantName:name.Text.Trim();
            preview.Children.Clear();
            foreach(var context in new[]{EnterpriseAccountText("本对话 AI"),enterpriseLanguageIndex==0?"群聊里的点名":"@"}){
                var sample=new DockPanel{MinHeight=43,Margin=new Thickness(0,5,0,5)};
                var sampleName=EnterpriseLabel(context);sampleName.Foreground=Ink("#526B85");sampleName.VerticalAlignment=VerticalAlignment.Center;
                bool groupSample=context=="群聊里的点名";
                sampleName.Width=groupSample?109:104;Add(sample,sampleName,Dock.Left);
                if(groupSample){
                    var at=EnterpriseLabel("@",BodySize,true);at.Margin=new Thickness(2,0,0,0);
                    at.VerticalAlignment=VerticalAlignment.Center;Add(sample,at,Dock.Left);
                }
                var identity=AssistantIdentity(value);
                identity.VerticalAlignment=VerticalAlignment.Center;
                identity.HorizontalAlignment=HorizontalAlignment.Left;
                if(identity is TextBlock)((TextBlock)identity).TextWrapping=TextWrapping.Wrap;
                if(identity is Image)identity.Margin=new Thickness(groupSample?3:6,0,0,0);
                sample.Children.Add(identity);
                preview.Children.Add(sample);
            }
        };
        name.TextChanged+=(s,e)=>refresh();
        translate(refresh);
        var checkout=EnterprisePrimary("",()=>{throw new InvalidOperationException("Quoting excluded");});
        var rate=EnterpriseLabel("");
        rate.Foreground=Ink("#526B85");
        rate.Margin=new Thickness(0,rate.Margin.Top,rate.Margin.Right,rate.Margin.Bottom);
        body.Children.Add(rate);
        translate(()=>{
            rate.Text=enterpriseLanguageIndex==0?"人民币 ¥9.90 / 次。付款确认后生效。":"";
            checkout.Content=enterpriseLanguageIndex==0?"确认预览并查看报价":String.Format(SettingText("确认预览并下单 · {0} / 次"),Yuan(990));
        });
        checkout.Template=InviteMemberFace;
        checkout.IsEnabled=!String.IsNullOrWhiteSpace(name.Text);
        name.TextChanged+=(sender,args)=>checkout.IsEnabled=!String.IsNullOrWhiteSpace(name.Text);
        checkout.Margin=new Thickness(0,10,0,12);
        body.Children.Add(checkout);
    }
    readonly List<object> personViews=new List<object>();
    void PersonFrame(FrameworkElement element,string id,string scope,object notes){
        DrawIdle(element);
        var measured=RailRectangle();
        Need(element.ActualWidth>0&&element.ActualHeight>0,"visible "+id);
        var root=(FrameworkElement)Content;
        DrawIdle(root);
        var origin=element.TranslatePoint(new Point(),root);
        var frame=new RenderTargetBitmap((int)Math.Round(root.ActualWidth),(int)Math.Round(root.ActualHeight),96,96,PixelFormats.Pbgra32);
        frame.Render(root);
        int x=(int)Math.Round(origin.X),y=(int)Math.Round(origin.Y);
        int width=(int)Math.Round(element.ActualWidth),height=(int)Math.Round(element.ActualHeight);
        Need(x>=0&&y>=0&&x+width<=frame.PixelWidth&&y+height<=frame.PixelHeight,id+" capture bounds");
        var crop=new CroppedBitmap(frame,new Int32Rect(x,y,width,height));
        var bytes=new byte[4*width*height];
        crop.CopyPixels(bytes,width*4,0);
        int ink=0,visiblePixels=0;
        for(int at=0;at<bytes.Length;at+=4){
            if(bytes[at+3]!=255)continue;
            visiblePixels++;
            if(bytes[at+2]<140&&bytes[at+1]<165)ink++;
        }
        Need(ink>250&&visiblePixels>width*height*.95,id+" empty capture");
        var checks=new List<object>();
        if(id.StartsWith("invite-")){
            var panel=(Border)element;
            foreach(var item in MemberRows(panel).Where(v=>v.IsVisible)){
                var ring=(Border)item.Template.FindName("MemberRing",item);
                var center=Relative(ring,panel);
                int cx=(int)Math.Round(center.X),cy=(int)Math.Round(center.Y);
                Need(cx>=8&&cy>=8&&cx+8<width&&cy+8<height,"circle within panel");
                int blue=0,white=0;
                for(int j=-6;j<6;j++)for(int k=-6;k<6;k++){
                    int a=((cy+j)*width+cx+k)*4;
                    if(bytes[a+2]<90&&bytes[a+1]<160&&bytes[a]>165)blue++;
                    if(bytes[a+2]>175&&bytes[a+1]>175&&bytes[a]>190)white++;
                }
                Console.WriteLine("CIRCLE "+id+" "+blue+" "+white+" "+item.IsChecked);
                Need(item.IsChecked==true?blue>=70&&white>=4:blue<=3&&white>=125,"ink and state disagree "+id);
                checks.Add(new{cx,cy,blue,white});
            }
        }
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(crop));
        using(var dest=File.Create(Path.Combine(output,id+".png")))encoder.Save(dest);
        personViews.Add(new {id,scope,client=measured,x,y,width,height,ink,visiblePixels,circles=checks,notes});
        Console.WriteLine("NATIVE_PERSON "+id+" "+measured[0]+"x"+measured[1]+" "+element.ActualWidth+"x"+element.ActualHeight);
    }
    static CheckBox[] MemberRows(Border panel){
        return Nodes<CheckBox>(panel).Where(c=>c.Template!=null&&c.Template.FindName("MemberRing",c)!=null).ToArray();
    }
    static void ToggleMember(CheckBox box) {
        var peer=new CheckBoxAutomationPeer(box);
        var toggle=(IToggleProvider)peer.GetPattern(PatternInterface.Toggle);
        toggle.Toggle();
        DrawIdle(box);
    }
    static Point Relative(FrameworkElement e,FrameworkElement host,double x=.5,double y=.5){
        return e.TranslatePoint(new Point(e.ActualWidth*x,e.ActualHeight*y),host);
    }
    static void HitMember(Border panel,CheckBox member,Point point,string label){
        var hit=HitVisual(panel.InputHitTest(point) as DependencyObject);
        Need(hit!=null&&(hit==member||member.IsAncestorOf(hit)),label+" not bound to member");
    }
    static void TapViewButton(Button button){
        Need(button.IsVisible&&button.IsEnabled,"Button unavailable");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));DrawIdle(button);
    }
    static Button FindButton(DependencyObject host,string label){
        return Nodes<Button>(host).Single(b=>b.IsVisible&&Equals(b.Content,label));
    }
    static object[] RosterGeometry(Border panel){
        return MemberRows(panel).Select(b=>{
            var p=Relative(b,panel,0,0);
            var ring=(Border)b.Template.FindName("MemberRing",b);
            var r=Relative(ring,panel,0,0);
            return (object)new{left=p.X,top=p.Y,width=b.ActualWidth,height=b.ActualHeight,
                          circleX=r.X,circleY=r.Y,selected=b.IsChecked==true};
        }).ToArray();
    }
    void CheckInvitation(int width,int height){
        SetRailSize(width,height);
        MountRail(-1,0,0);
        var host=enterpriseLayout.Children.OfType<Grid>().Last();
        var surface=host.Children.OfType<DockPanel>().First();
        var draft=new TextBox{Text="未发送草稿",CaretIndex=2};
        surface.Children.Add(draft);
        double previous=surface.ActualHeight;
        string prefix="invite-"+width+"-";
        var opened=RenderRoster(membersSample,new[]{"owner"});
        DrawIdle(this);
        var panel=host.Children.OfType<Border>().Single(b=>Equals(b.Tag,"invite"));
        var rows=MemberRows(panel);
        Need(rows.Length==3&&panel.ActualWidth==345,"three candidates at 345");
        var confirm=FindButton(panel,"加入对话");
        Need(!confirm.IsEnabled,"empty selection");
        var history=Nodes<CheckBox>(panel).Single(c=>Equals(c.Content,"允许查看此窗口的全部共享历史"));
        Need(history.Visibility==Visibility.Collapsed,"history not initially offered");
        for(int i=0;i<rows.Length;i++){
            var c=rows[i];
            var name=AutomationProperties.GetName(c);
            Need(name.Contains(membersSample[i].fullname)&&name.Contains(membersSample[i].maskedEmail),"accessible profile");
            var labels=((StackPanel)c.Content).Children.OfType<TextBlock>().ToArray();
            Need(labels.Length==3&&labels[0].Text=="昵称 "+(i==2?"—":membersSample[i].nickname)
                 &&labels[1].Text=="姓名 "+membersSample[i].fullname&&labels[2].Text==membersSample[i].maskedEmail,"profile fields");
            Need(c.ActualWidth>275&&c.ActualHeight>=68,"row reach");
            var ring=(Border)c.Template.FindName("MemberRing",c);
            Need(ring.ActualWidth==18&&ring.ActualHeight==18&&ring.CornerRadius.TopLeft==9,"circle");
            Need(c.FocusVisualStyle!=null,"keyboard focus style");
            foreach(var label in labels)HitMember(panel,c,Relative(label,panel,.08),"label");
            HitMember(panel,c,Relative(ring,panel),"ring");
            HitMember(panel,c,Relative(c,panel,.65,.5),"blank");
        }
        PersonFrame(panel,prefix+"empty","native invitation panel",RosterGeometry(panel));
        ToggleMember(rows[0]);
        var check=(TextBlock)rows[0].Template.FindName("MemberTick",rows[0]);
        Need(rows[0].IsChecked==true&&check.IsVisible&&confirm.IsEnabled&&history.IsVisible,"selected feedback");
        Need(NavColor(((Border)rows[0].Template.FindName("MemberRing",rows[0])).Background)=="#FF125BC5","checked fill");
        PersonFrame(panel,prefix+"one","native invitation panel",RosterGeometry(panel));
        history.IsChecked=true;
        ToggleMember(rows[1]);
        Need(rows.Count(x=>x.IsChecked==true)==2&&history.IsChecked==false,"recipient change clears history permission");
        PersonFrame(panel,prefix+"two","native invitation panel",RosterGeometry(panel));
        ToggleMember(rows[0]);ToggleMember(rows[1]);
        Need(!confirm.IsEnabled&&!check.IsVisible&&!history.IsVisible,"cleared state");
        PersonFrame(panel,prefix+"clear","native invitation panel",RosterGeometry(panel));
        ToggleMember(rows[2]);
        TapViewButton(FindButton(panel,"外部专家"));
        Need(rows.All(r=>r.IsChecked!=true)&&!history.IsVisible,"no inherited selection");
        var plus=FindButton(panel,"+");TapViewButton(plus);
        var fields=Nodes<TextBox>(panel).Where(b=>b.IsVisible).ToArray();
        Need(fields.Length==2,"two external inputs");
        fields[1].Text="sample@example.invalid";DrawIdle(panel);
        PersonFrame(panel,prefix+"external","two offline email fields",new{fields=fields.Length});
        TapViewButton(Nodes<Button>(panel).Where(b=>b.IsVisible&&Equals(b.Content,"−")).Last());
        Need(Nodes<TextBox>(panel).Count(b=>b.IsVisible)==1,"one external input remains");
        TapViewButton(FindButton(panel,"本企业成员"));
        Need(rows.All(r=>r.IsChecked!=true)&&!confirm.IsEnabled,"tab switch restored no selection");
        TapViewButton(FindButton(panel,"×"));DrawIdle(this);
        Need(opened.IsCompleted&&!opened.IsFaulted&&!host.Children.OfType<Border>().Any(),"invitation closed");
        Need(Math.Abs(surface.ActualHeight-previous)<.1&&draft.Text=="未发送草稿"&&draft.CaretIndex==2,"restore underlying draft");
        opened=RenderRoster(membersSample,new[]{"owner","b"});DrawIdle(this);
        panel=host.Children.OfType<Border>().Single(b=>Equals(b.Tag,"invite"));
        Need(MemberRows(panel).Length==2&&!MemberRows(panel).Any(c=>AutomationProperties.GetName(c).Contains("周示例")),"exclude existing");
        var mode=Nodes<CheckBox>(panel).Single(c=>Equals(c.Content,"管理已加入成员"));
        ToggleMember(mode);
        Need(MemberRows(panel).Length==1&&AutomationProperties.GetName(MemberRows(panel)[0]).Contains("周示例"),"manage joined");
        Need(!FindButton(panel,"移除成员").IsEnabled,"no automatic removal");
        PersonFrame(panel,prefix+"joined","existing member list",RosterGeometry(panel));
        TapViewButton(FindButton(panel,"×"));DrawIdle(this);
        Need(opened.IsCompleted&&!opened.IsFaulted,"close second panel");
    }
    void CheckNameView(int width,int height){
        SetRailSize(width,height);MountRail(-1,0,0);
        var area=(DockPanel)enterprisePageSurface;
        var body=new StackPanel{Background=Brushes.White,Width=480,HorizontalAlignment=HorizontalAlignment.Left};
        var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        area.Children.Add(scroll);
        var updates=new List<Action>();
        RenderName(body,"",action=>{updates.Add(action);action();});
        DrawIdle(body);
        var input=Nodes<TextBox>(body).Single();
        var quote=FindButton(body,"确认预览并查看报价");
        var preview=body.Children.OfType<Border>().Single(b=>b.Width==480);
        string prefix="nickname-"+width+"-";
        Need(input.MaxLength==40&&!quote.IsEnabled&&Nodes<Image>(body).Count()==3,"default name and disabled quote");
        Need(NavColor(preview.BorderBrush)=="#FFCFDEF0","preview border");
        Need(NavColor(Nodes<TextBlock>(body).Single(x=>x.Text.StartsWith("人民币 ¥9.90")).Foreground)=="#FF526B85","muted rate");
        var baseBounds=Relative(quote,body,0,0);
        PersonFrame(body,prefix+"default","native nickname body",new{x=baseBounds.X,y=baseBounds.Y});
        var value=String.Concat(Enumerable.Repeat("长昵称甲乙丙丁戊",5));
        Need(value.Length==40,"40-code-unit fixture");
        input.Text=value;DrawIdle(body);
        foreach(var update in updates)update();
        DrawIdle(body);
        var labels=Nodes<TextBlock>(preview).Where(t=>t.Text==value).ToArray();
        Need(input.Text==value&&labels.Length==2&&quote.IsEnabled,"two updated previews");
        Need(Nodes<TextBlock>(preview).Count(t=>t.Text=="@")==1,"single mention marker");
        Need(labels.All(t=>t.ActualHeight>20&&Relative(t,preview,1,1).X<=preview.ActualWidth&&
              Relative(t,preview,1,1).Y<=preview.ActualHeight),"long nickname wraps inside");
        Need(Relative(labels[0],preview,1,1).Y<=Relative(labels[1],preview,0,0).Y,"sample rows overlap");
        Need(Relative(quote,body,0,0).Y>=Relative(preview,body,1,1).Y,"quote below preview");
        PersonFrame(body,prefix+"long","native nickname body",new{count=value.Length,heights=labels.Select(t=>t.ActualHeight).ToArray()});
        input.Text="   ";DrawIdle(body);
        Need(!quote.IsEnabled&&Nodes<Image>(body).Count()==3,"whitespace");
        input.Text="";DrawIdle(body);
        Need(!quote.IsEnabled&&Relative(quote,body,0,0)==baseBounds,"restored quote origin");
        PersonFrame(body,prefix+"return","native nickname body",new{x=baseBounds.X,y=baseBounds.Y});
    }
    void CheckPersonViews(){
        foreach(var size in new[]{new[]{1140,806},new[]{806,525}}){
            CheckInvitation(size[0],size[1]);
            CheckNameView(size[0],size[1]);
        }
        File.WriteAllText(Path.Combine(output,"people.json"),serializer.Serialize(personViews));
    }
}
