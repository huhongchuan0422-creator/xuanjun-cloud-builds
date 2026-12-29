using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.Windows.Media.Imaging;
partial class Workspace {
    void CheckLoginFields(){
        // Only the display controls from EnterpriseClient.cs. No service, sign-in or account lookup.
        var form=new StackPanel{Width=300,HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Top,Background=Brushes.White};
        var root=new Grid{Background=Brushes.White,Children={form}};
        Content=root;
        Action<Action> translate=action=>action();
        bool change=false,inWorkspace=false;
        Action<string,Control> addLabel=(key,control)=>{
            var label=EnterpriseLabel("",BodySize);
            label.Margin=new Thickness(0);label.Foreground=Ink("#18324F");
            form.Children.Add(label);
            translate(()=>{
                label.Text=EnterpriseAccountText(key);
                System.Windows.Automation.AutomationProperties.SetName(control,label.Text);
            });
        };
        var login=new TextBox{Padding=new Thickness(9,4,9,4),VerticalContentAlignment=VerticalAlignment.Center};
        if(!change){
            addLabel("邮箱",login);
            var box=LoginField(login);
            box.Child=null;
            var field=new Grid();
            field.Children.Add(login);
            var tip=new TextBlock{Text=EnterpriseAccountText("请输入邮箱地址"),Foreground=Ink("#788497"),IsHitTestVisible=false,
                Margin=new Thickness(login.Padding.Left,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            field.Children.Add(tip);
            login.TextChanged+=(s,e)=>tip.Visibility=login.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            translate(()=>tip.Text=EnterpriseAccountText("请输入邮箱地址"));
            box.Child=field;
            form.Children.Add(box);
        }
        var password=new PasswordBox{Padding=new Thickness(9,4,9,4),MaxLength=128,VerticalContentAlignment=VerticalAlignment.Center};
        addLabel(change?(inWorkspace?"当前密码":"初始密码"):"密码",password);
        var passwordBox=LoginField(password);
        if(!change){
            var field=new Grid();
            passwordBox.Child=null;
            field.Children.Add(password);
            var tip=new TextBlock{Foreground=Ink("#788497"),IsHitTestVisible=false,
                Margin=new Thickness(password.Padding.Left,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            translate(()=>tip.Text=enterpriseLanguageIndex==0?"请输入密码":EnterpriseAccountText("密码"));
            password.PasswordChanged+=(s,e)=>tip.Visibility=password.SecurePassword.Length==0?Visibility.Visible:Visibility.Collapsed;
            field.Children.Add(tip);
            passwordBox.Child=field;
        }
        form.Children.Add(passwordBox);
        DrawIdle(this);
        var boxes=form.Children.OfType<Border>().ToArray();
        var hints=boxes.Select(v=>((Grid)v.Child).Children.OfType<TextBlock>().Single()).ToArray();
        Need(boxes.Length==2&&login.IsEnabled&&password.IsEnabled,"both inputs");
        Need(hints[0].Text=="请输入邮箱地址"&&hints[1].Text=="请输入密码","original field labels");
        var top=boxes.Select(x=>x.TranslatePoint(new Point(),form).Y).ToArray();
        Action<string,bool,bool> record=(key,email,secret)=>{
            DrawIdle(form);
            Need(hints[0].IsVisible==email&&hints[1].IsVisible==secret,"hint state "+key);
            for(int i=0;i<2;i++){
                Need(boxes[i].ActualWidth==300&&boxes[i].ActualHeight==36,"field bounds");
                Need(boxes[i].TranslatePoint(new Point(),form).Y==top[i],"field moved");
                if(!hints[i].IsVisible)continue;
                Need(!hints[i].IsHitTestVisible,"placeholder cannot intercept input");
                var point=hints[i].TranslatePoint(new Point(),boxes[i]);
                Need(point.X==10,"one pixel border and nine pixels of padding");
                Need(hints[i].Margin.Left==(i==0?login.Padding.Left:password.Padding.Left),"input inset");
            }
            WriteFrame(form,"login-fields-"+key);
            Console.WriteLine("FIELD_STATE "+key+" "+form.ActualWidth+"x"+form.ActualHeight);
        };
        record("empty",true,true);
        login.Text="example@example.invalid";record("mail",false,true);
        password.Password=new string('x',12);record("filled",false,false);
        form.IsEnabled=false;record("busy",false,false);
        form.IsEnabled=true;login.Clear();record("mail-cleared",true,false);
        password.Clear();record("cleared",true,true);
    }
}
