// Native display and editing controls only. No authentication or account service.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Threading.Tasks;
partial class Workspace {
    sealed class LoginViewport : ScrollViewer {
        protected override Size MeasureOverride(Size available){
            var measured=base.MeasureOverride(available);
            // The parent subtracts the native non-client area and any visible notice.
            if(!Double.IsInfinity(available.Height))measured.Height=available.Height;
            return measured;
        }
    }
    sealed class NoticeVisibility : System.Windows.Data.IValueConverter{
        public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture){
            return String.IsNullOrWhiteSpace(value as string)?Visibility.Collapsed:Visibility.Visible;
        }
        public object ConvertBack(object value,Type type,object parameter,System.Globalization.CultureInfo culture){
            return System.Windows.Data.Binding.DoNothing;
        }
    }
    void RecoveryFields(){
        SetRailSize(1140,761);
        var form=new StackPanel();
        var card=new Border{MaxWidth=366,Margin=new Thickness(16),Padding=new Thickness(27),
            CornerRadius=new CornerRadius(15),Background=Brushes.White,BorderBrush=Ink("#d7e2f0"),
            BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center,Child=form};
        var notice=EnterpriseLabel("",BodySize);
        string noticeKey="",email="case@example.invalid";
        Action enterprisePageLocaleRefresh=null;
        var translations=new List<Action>();
        Action<string> showNotice=key=>{
            noticeKey=key;
            notice.Text=EnterpriseAccountText(key);
        };
        Action<Action> translate=update=>{translations.Add(update);update();};
        Action<string,Control> fieldLabel=(key,input)=>{
            var label=EnterpriseLabel("",BodySize);label.Margin=new Thickness(0);label.Foreground=Ink("#18324F");
            form.Children.Add(label);
            input.Padding=new Thickness(9,4,9,4);input.VerticalContentAlignment=VerticalAlignment.Center;
            var box=LoginField(input);
            if(key=="邮箱"||key=="六位验证码"){
                var emailField=(TextBox)input;
                var tip=EnterpriseLabel("");
                tip.IsHitTestVisible=false;tip.VerticalAlignment=VerticalAlignment.Center;tip.Margin=new Thickness(input.Padding.Left,0,0,0);
                tip.Foreground=Ink("#758299");
                Action update=()=>tip.Visibility=String.IsNullOrEmpty(emailField.Text)?Visibility.Visible:Visibility.Collapsed;
                emailField.TextChanged+=(s,e)=>update();update();
                translate(()=>tip.Text=enterpriseLanguageIndex==0?(key=="邮箱"?"输入注册邮箱":"输入六位验证码"):EnterpriseAccountText(key));
                box.Child=null;box.Child=new Grid{Children={input,tip}};
            }
            form.Children.Add(box);
            translate(()=>{
                label.Text=enterpriseLanguageIndex!=0?EnterpriseAccountText(key):key=="邮箱"?"注册邮箱":
                    key=="六位验证码"?"邮箱验证码":key.StartsWith("新密码")?"新密码":EnterpriseAccountText(key);
                System.Windows.Automation.AutomationProperties.SetName(input,label.Text);
            });
        };
        Action<string> layout=heading=>{
            card.Margin=heading=="重设密码"?new Thickness(16,16,16,18):new Thickness(16);
            form.ToolTip=null;form.Children.Clear();
            translations.Clear();
            var badge=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,14)};
            var mark=AssistantIdentity(null);mark.Height=74;mark.Width=148;mark.MaxWidth=148;mark.Margin=new Thickness(0);
            RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
            badge.Children.Add(mark);
            var edition=EnterpriseLabel("",SectionSize,true);
            edition.VerticalAlignment=VerticalAlignment.Center;edition.Margin=new Thickness(12,0,0,0);
            badge.Children.Add(edition);form.Children.Add(badge);
            translate(()=>edition.Text=EnterpriseAccountText("企业版"));
            var bar=new DockPanel();
            var title=EnterpriseLabel("",PageSize,true);title.Margin=new Thickness(0,0,0,16);
            form.Children.Add(bar);
            enterprisePageLocaleRefresh=()=>{
                title.Text=EnterpriseAccountText(heading);
                notice.Text=EnterpriseAccountText(noticeKey);
                foreach(var update in translations)update();
            };
            bar.Children.Add(title);
            enterprisePageLocaleRefresh();
        };
        Content=new Grid{Background=Brushes.White,Children={card}};
        Action<string,Func<Task>,bool> addButton=(key,action,primary)=>{
            var button=primary?EnterprisePrimary("",()=>{}):Btn("",()=>{});
            button.Template=EnterpriseButtonFace;button.Padding=new Thickness(primary?13:12,4,primary?13:12,4);
            button.MinHeight=32;button.Height=32;button.MinWidth=0;button.Margin=new Thickness(0,primary?0:12,0,0);
            if(primary&&key=="返回")button.Margin=new Thickness(0,-2,0,0);
            if(!primary){button.BorderBrush=Ink("#B9CCE3");button.Foreground=Ink("#18324F");}
            translate(()=>button.Content=enterpriseLanguageIndex!=0?EnterpriseAccountText(key):
                key=="发送验证码"?"继续，获取验证码":key=="返回"?"返回登录":
                key=="验证邮箱"?"验证并继续":key=="重设密码"?"确认重设":EnterpriseAccountText(key));
            form.Children.Add(button);
        };
        foreach(var step in new[]{"邮箱","六位验证码","邮箱","六位验证码","新密码"}){
            layout(step=="邮箱"?"忘记密码":step=="六位验证码"?"验证邮箱":"重设密码");
            Need(form.ToolTip==null,"old address after transition");
            if(step=="新密码"){
                fieldLabel(step,new PasswordBox());fieldLabel("确认新密码",new PasswordBox());
                DrawIdle(this);
                Need(Nodes<PasswordBox>(form).Count()==2,"password inputs");
                continue;
            }
            TextBox box;
            if(step=="邮箱"){
                box=new TextBox{MaxLength=254};fieldLabel(step,box);
            }else{
            if(!String.IsNullOrEmpty(email))form.ToolTip=email;
            var input=new TextBox{Padding=new Thickness(10),MaxLength=6};
            fieldLabel("六位验证码",input);
                box=input;
                Need(Equals(form.ToolTip,email),"verification address");
            }
            addButton(step=="邮箱"?"发送验证码":"验证邮箱",null,true);
            addButton(step=="邮箱"?"返回":"返回修改邮箱",null,false);
            DrawIdle(this);
            Need(form.Children.OfType<Button>().Count()==2,"both actions");
            var hint=Nodes<TextBlock>(form).Single(l=>l.Text.StartsWith("输入"));
            var border=Nodes<Border>(form).First(b=>b.Child is Grid);
            Need(hint.IsVisible&&hint.TranslatePoint(new Point(),border).X==10,"input padding");
            Need(!hint.IsHitTestVisible,"hint interception");
            box.Text=step=="邮箱"?email:"000000";DrawIdle(this);
            Need(!hint.IsVisible,"visible on input");box.Clear();DrawIdle(this);
            Need(hint.IsVisible,"restore after clear");
            var root=(FrameworkElement)Content;
            var origin=card.TranslatePoint(new Point(),root);
            var frame=new RenderTargetBitmap(1140,761,96,96,PixelFormats.Pbgra32);
            frame.Render(root);
            var crop=new CroppedBitmap(frame,new Int32Rect((int)Math.Round(origin.X),(int)Math.Round(origin.Y),
                (int)Math.Round(card.ActualWidth),(int)Math.Round(card.ActualHeight)));
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));
            using(var file=File.Create(Path.Combine(output,step=="邮箱"?"recovery-address.png":"recovery-code.png")))png.Save(file);
        }
    }
    void HelpView(int clientWidth,int clientHeight){
        SetRailSize(clientWidth,clientHeight);
        var shell=new DockPanel{Background=Brushes.White};
        var enterpriseLayout=new DockPanel();
        shell.Children.Add(enterpriseLayout);Content=shell;
        bool outside=true,returned=false;
        var form=new StackPanel();
        var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,14)};
        var mark=AssistantIdentity(null);
        mark.Height=74;mark.Width=148;mark.MaxWidth=148;mark.Margin=new Thickness(0);
        RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
        brand.Children.Add(mark);
        var edition=EnterpriseLabel(EnterpriseAccountText("企业版"),SectionSize,true);
        edition.VerticalAlignment=VerticalAlignment.Center;edition.Margin=new Thickness(12,0,0,0);
        brand.Children.Add(edition);form.Children.Add(brand);
        var supportHeading=EnterpriseLabel(EnterpriseAccountText("紧急求助"),PageSize,true);
        supportHeading.Margin=new Thickness(0,1,0,10);form.Children.Add(supportHeading);
        var supportIntro=EnterpriseLabel(enterpriseLanguageIndex==0?"登录受阻或客户端不可用时，可在这里留言。":SettingText("请描述遇到的问题，不要填写密码或验证码。"));
        supportIntro.Foreground=Ink("#294C75");supportIntro.Margin=new Thickness(0,2,0,4);
        form.Children.Add(new Border{Child=supportIntro,Background=Ink("#EDF5FF"),BorderBrush=Ink("#2469C5"),
            BorderThickness=new Thickness(3,0,0,0),CornerRadius=new CornerRadius(4),
            Padding=new Thickness(12,10,12,10),Margin=new Thickness(0,4,0,8)});
        enterpriseLayout.Children.Clear();
        var card=new Border{MaxWidth=366,Padding=new Thickness(27),CornerRadius=new CornerRadius(15),
            Background=Brushes.White,BorderBrush=Ink("#d7e2f0"),BorderThickness=new Thickness(1),
            VerticalAlignment=VerticalAlignment.Center,Child=form,Margin=new Thickness(0,0,0,2)};
        enterpriseLayout.Children.Add(new LoginViewport{Content=card,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalContentAlignment=VerticalAlignment.Center,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,PanningMode=PanningMode.VerticalOnly});
        var type=new ComboBox{Template=EnterpriseLanguageFace,Height=38,Width=300,HorizontalAlignment=HorizontalAlignment.Left,
            Background=Brushes.White,BorderBrush=Ink("#B9CCE3"),
            Items={"无法登录","客户端不可用","其他紧急问题"},SelectedIndex=0,Margin=new Thickness(0,0,0,8)};
        if(outside){
            var typeLabel=EnterpriseLabel("故障类型");typeLabel.Margin=new Thickness(0,3,0,5);typeLabel.Foreground=Ink("#18324F");
            System.Windows.Automation.AutomationProperties.SetName(type,typeLabel.Text);
            form.Children.Add(typeLabel);form.Children.Add(type);
        }
        var problemLabel=EnterpriseLabel("故障说明");
        problemLabel.Margin=outside?new Thickness(0,4,0,5):new Thickness(0,0,0,5);
        problemLabel.Foreground=Ink("#18324F");form.Children.Add(problemLabel);
        var input=new TextBox{MaxLength=900,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=68,MaxHeight=120,Padding=new Thickness(8)};
        System.Windows.Automation.AutomationProperties.SetName(input,SettingText("填写问题描述"));
        var description=LoginField(input);input.MinHeight=50;input.Height=50;
        description.Child=null;
        var compose=new Grid();compose.Children.Add(input);
        var grip=new System.Windows.Controls.Primitives.Thumb{Width=12,Height=12,Margin=new Thickness(0,0,2,2),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Cursor=System.Windows.Input.Cursors.SizeNS};
        grip.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'><Grid Background='Transparent'><Path Stroke='#767676' StrokeThickness='0.9' Data='M3.5,10.5 L10.5,3.5 M7.5,10.5 L10.5,7.5'/></Grid></ControlTemplate>");
        grip.DragDelta+=(s,e)=>input.Height=Math.Min(120,Math.Max(50,input.ActualHeight+e.VerticalChange));
        compose.Children.Add(grip);description.Child=compose;
        description.Width=description.MaxWidth=outside?310:480;
        description.Margin=new Thickness(0,0,0,outside?8:9);
        form.Children.Add(description);
        var email=new TextBox{MaxLength=254,Padding=new Thickness(8)};
        var callbackLabel=EnterpriseLabel("回访邮箱（选填）");
        callbackLabel.Margin=outside?new Thickness(0,3,0,1):new Thickness(0,2,0,1);
        callbackLabel.Foreground=Ink("#18324F");
        System.Windows.Automation.AutomationProperties.SetName(email,callbackLabel.Text);
        form.Children.Add(callbackLabel);form.Children.Add(LoginField(email));
        var status=EnterpriseLabel("",BodySize);
        status.TextWrapping=TextWrapping.Wrap;
        status.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Text"){Source=status,Converter=new NoticeVisibility()});
        form.Children.Add(status);
        var submit=EnterprisePrimary(enterpriseLanguageIndex==0?"提交留言":SettingText("提交反馈"),()=>{});
        submit.Template=EnterpriseButtonFace;submit.Margin=new Thickness(0,0,0,outside?12:1);form.Children.Add(submit);
        if(outside){
            var close=Btn(enterpriseLanguageIndex==0?"返回登录":EnterpriseAccountText("返回"),()=>returned=true);
            close.Template=EnterpriseButtonFace;close.Margin=new Thickness(0);close.Height=close.MinHeight=32;
            close.Padding=new Thickness(12,3,12,3);close.Foreground=Ink("#18324F");close.BorderBrush=Ink("#B9CCE3");
            form.Children.Add(close);
        }
        var reminder=EnterpriseLabel(enterpriseLanguageIndex==0?(outside?"无需登录。请不要填写密码或验证码。":"请不要填写登录密码或验证码。"):
            SettingText("请描述遇到的问题，不要填写密码或验证码。"));
        reminder.Foreground=Ink("#526B85");
        reminder.Margin=outside?new Thickness(0,2,0,14):new Thickness(0,1,0,12);
        form.Children.Add(reminder);
        DrawIdle(this);RailRectangle();
        var scroll=(ScrollViewer)enterpriseLayout.Children[0];
        var back=FindButton(form,"返回登录");
        Need(type.Items.Count==3&&type.SelectedIndex==0,"types");
        Need(input.ActualHeight==50,"initial height");
        WriteFrame(shell,"help-"+clientWidth+"-top");
        grip.RaiseEvent(new DragDeltaEventArgs(0,150){RoutedEvent=Thumb.DragDeltaEvent});
        DrawIdle(this);Need(input.ActualHeight==120,"maximum height");
        status.Text="请填写故障说明。";DrawIdle(this);scroll.ScrollToEnd();DrawIdle(this);
        Need(Live(back,shell)&&Live(submit,shell),"bottom buttons");
        Need(Relative(reminder,shell,1,1).Y<=shell.ActualHeight,"reminder clipped");
        if(clientHeight==525)Need(scroll.VerticalOffset>0,"short scroll");
        WriteFrame(shell,"help-"+clientWidth+"-bottom");
        Console.WriteLine("HELP_VIEW "+clientWidth+" "+clientHeight+" offset="+scroll.VerticalOffset+" end="+scroll.ScrollableHeight);
        grip.RaiseEvent(new DragDeltaEventArgs(0,-150){RoutedEvent=Thumb.DragDeltaEvent});
        DrawIdle(this);Need(input.ActualHeight==50,"minimum height");
        TapViewButton(back);Need(returned,"back event");
    }
}
