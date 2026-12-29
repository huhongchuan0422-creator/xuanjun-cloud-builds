using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

partial class Workspace {
    [DllImport("user32.dll",EntryPoint="SetForegroundWindow")]
    static extern bool ActivateAssistTarget(IntPtr window);
    [DllImport("user32.dll",EntryPoint="RegisterHotKey")]
    static extern bool RegisterAssistStop(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll",EntryPoint="UnregisterHotKey")]
    static extern bool RemoveAssistStop(IntPtr window,int id);

    static async Task<BitmapSource> ReadAssistFrame(EnterpriseScreenTarget target,CancellationToken token){
        var file=Path.Combine(Path.GetDirectoryName(typeof(Workspace).Assembly.Location),"freefall","freefall-view.exe");
        using(var reader=new FreefallWindowBridge(file))
        using(token.Register(reader.Dispose)){
            if(!await Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(target.Window,target.Process,token),token))return null;
            var frame=await reader.CaptureAsync(target.Window,target.Process,target.Started);
            if(frame==null||token.IsCancellationRequested||!FreefallWindowBridge.Active(target.Window,target.Process,target.Started))return null;
            return await Task.Run(()=>EnterpriseWindowActions.FrameSurfaceSafe(target.Window,target.Process,token),token)?frame:null;
        }
    }

    // Retain only a local fingerprint across the confirmation, never pixels from a previous step.
    static string FrameFingerprint(BitmapSource frame){
        if(frame==null)return null;
        var reduced=new TransformedBitmap(frame,new System.Windows.Media.ScaleTransform(
            Math.Min(1.0,160.0/frame.PixelWidth),Math.Min(1.0,120.0/frame.PixelHeight)));
        int stride=(reduced.PixelWidth*reduced.Format.BitsPerPixel+7)/8;
        var pixels=new byte[stride*reduced.PixelHeight];
        reduced.CopyPixels(pixels,stride,0);
        using(var hash=System.Security.Cryptography.SHA256.Create())
            return Convert.ToBase64String(hash.ComputeHash(pixels));
    }

    Action BindScreenCommands(StackPanel page,string chat,AssistFocus targets,
                              Button stop,WrapPanel actions,Func<bool> current){
        var body=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(0,6,0,0)};
        page.Children.Add(body);
        var pause=Btn("暂停",()=>{});
        pause.Visibility=Visibility.Collapsed;actions.Children.Insert(2,pause);
        const int hotkey=0x4A57;
        var host=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        bool registered=false;
        System.Windows.Interop.HwndSourceHook onStop=delegate(IntPtr h,int message,IntPtr id,IntPtr unused,ref bool handled){
            if(message==0x0312&&id.ToInt32()==hotkey&&registered){
                handled=true;
                stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            return IntPtr.Zero;
        };
        var stopHint=EnterpriseLabel("",BodySize);
        body.Children.Add(stopHint);
        var command=new TextBox{MaxLength=400,MinHeight=34,Padding=new Thickness(8,4,8,4),
            VerticalContentAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
        var excerpt=new TextBox{MaxLength=650,MaxHeight=100,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Visibility=Visibility.Collapsed};
        var inventory=EnterpriseLabel("",BodySize);
        var response=EnterpriseLabel("",BodySize);
        inventory.TextWrapping=response.TextWrapping=TextWrapping.Wrap;
        System.Windows.Automation.AutomationProperties.SetName(command,"看屏指令");
        System.Windows.Automation.AutomationProperties.SetName(excerpt,"待发送的窗口文字，可删改");
        var instructionLabel=EnterpriseLabel("输入指令或启动语音。口述后说“询问助手”即可提问，说“停止协助”可撤销。",BodySize);
        instructionLabel.TextWrapping=TextWrapping.Wrap;
        body.Children.Add(instructionLabel);
        body.Children.Add(command);
        var bar=new WrapPanel();
        var read=Btn("读取窗口",()=>{});
        var recognize=Btn("识别窗口文字",()=>{});
        var mic=Btn(VoiceCaption(),()=>{});
        var ask=EnterprisePrimary("询问 AI",()=>{});
        var voice=new CheckBox{Content="语音讲解",IsChecked=true,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(8,0,0,0)};
        foreach(var item in new Control[]{mic,read,recognize,ask,voice})bar.Children.Add(item);
        body.Children.Add(bar);
        body.Children.Add(inventory);
        body.Children.Add(excerpt);
        var disclosure=EnterpriseLabel("图像在本机处理。提问会将指令、控件名称及选中文字发送至单独的企业 AI 对话。",BodySize);
        disclosure.TextWrapping=TextWrapping.Wrap;
        body.Children.Add(disclosure);
        body.Children.Add(response);
        var execute=EnterprisePrimary("确认执行这一步",()=>{});
        execute.Visibility=Visibility.Collapsed;
        body.Children.Add(execute);
        Action update=null;
        Action stopDictation=null;
        stopDictation=BindDictation(command,mic,ask,()=>update(),words=>{
            Button trigger;
            switch(words){
                case "停止协助":trigger=stop;break;
                case "暂停协助":trigger=pause;break;
                case "读取窗口":trigger=read;break;
                case "询问助手":trigger=ask;break;
                default:return false;
            }
            stopDictation();
            if(current()&&trigger.IsEnabled&&trigger.IsVisible)
                trigger.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        });
        SpeechSynthesizer speech=null;
        EnterpriseWindowActions window=null;
        CancellationTokenSource lifetime=null;
        ScreenStep pending=null;
        string lastFrame=null;
        bool busy=false,paused=false;
        Action dismiss=()=>{
            if(pending!=null)response.Text="";
            pending=null;execute.Visibility=Visibility.Collapsed;
        };
        Action stopVoice=()=>{
            if(speech==null)return;
            try{speech.SpeakAsyncCancelAll();}catch(InvalidOperationException){}
        };
        Action<string> say=text=>{
            if(voice.IsChecked!=true||String.IsNullOrWhiteSpace(text))return;
            try{
                if(speech==null)speech=new SpeechSynthesizer();
                stopVoice();
                speech.SpeakAsync(text.Length>400?text.Substring(0,400):text);
            }catch(Exception){response.Text+="\n本机语音播放不可用，请查看文字。";}
        };
        voice.Unchecked+=(s,e)=>stopVoice();
        mic.PreviewMouseDown+=(s,e)=>stopVoice();
        Action clear=()=>{
            dismiss();
            lastFrame=null;
            if(registered){
                registered=false;
                if(!host.IsDisposed){RemoveAssistStop(host.Handle,hotkey);host.RemoveHook(onStop);}
            }
            if(window!=null)window.Stop();
            window=null;
            if(lifetime!=null){lifetime.Cancel();lifetime.Dispose();lifetime=null;}
            stopVoice();stopDictation();
            stopHint.Text="";
            inventory.Text=response.Text=excerpt.Text="";
            excerpt.Visibility=Visibility.Collapsed;
            busy=false;
        };
        update=()=>{
            bool ready=!paused&&!busy&&window!=null;
            command.IsEnabled=excerpt.IsEnabled=read.IsEnabled=recognize.IsEnabled=mic.IsEnabled=ready;
            ask.IsEnabled=ready&&!String.IsNullOrWhiteSpace(command.Text)&&!Equals(mic.Content,"■");
            execute.IsEnabled=ready&&pending!=null&&screenConsent.ControlGranted;
        };
        Action start=()=>{
            clear();
            var target=targets.SelectedItem as EnterpriseScreenTarget;
            if(!current()||target==null||!screenConsent.ViewGranted)return;
            try{
                window=new EnterpriseWindowActions(target.Window);
                lifetime=new CancellationTokenSource();
                int stopKey=8;
                if(host!=null&&!host.IsDisposed){
                    for(;stopKey<=11;stopKey++){
                        registered=RegisterAssistStop(host.Handle,hotkey,0x4003,(uint)(0x6F+stopKey));
                        if(registered)break;
                    }
                }
                if(registered)host.AddHook(onStop);
                stopHint.Text=registered?"按 Ctrl + Alt + F"+stopKey+" 随时停止并撤销。":"返回这里点击「停止并撤销」即可结束协助。";
                body.Visibility=pause.Visibility=Visibility.Visible;
                paused=false;pause.Content="暂停";
                targets.ShowGrant();
                response.Text="可以直接提问，或先读取窗口核对控件。";
            }catch(Exception){screenConsent.Stop();targets.SelectedItem=null;}
            update();
        };
        targets.Changed=()=>{
            clear();command.Clear();body.Visibility=pause.Visibility=Visibility.Collapsed;
            if(targets.SelectedItem!=null&&screenConsent.ViewGranted)start();
            else update();
        };
        stop.Click+=(s,e)=>{clear();command.Clear();body.Visibility=pause.Visibility=Visibility.Collapsed;update();};
        pause.Click+=(s,e)=>{
            var target=targets.SelectedItem as EnterpriseScreenTarget;
            if(!current()||target==null)return;
            if(paused){
                screenConsent.GrantView();
                start();
                targets.Paused=false;
            }else{
                paused=targets.Paused=true;clear();ReleaseEnterpriseFrame();
                targets.Downgrade();
                screenConsent.Select(chat,target.Window,target.Process,target.Started);
                
                pause.Content="继续看屏";response.Text="已暂停，继续后需重新授权操作。";
                update();
            }
        };
        command.TextChanged+=(s,e)=>{dismiss();update();};
        excerpt.TextChanged+=(s,e)=>{dismiss();update();};
        Func<EnterpriseScreenTarget,bool,bool> authorized=(target,act)=>current()&&target!=null&&
            targets.SelectedItem==target&&screenConsent.Allows(chat,target.Window,target.Process,target.Started,act)&&
            FreefallWindowBridge.Matches(target.Window,target.Process,target.Started);
        Func<EnterpriseScreenTarget,CancellationToken,Task<bool>> focus=async(target,token)=>{
            if(!authorized(target,false))return false;
            ActivateAssistTarget(target.Window);
            await Task.Delay(150,token);
            return authorized(target,false)&&FreefallWindowBridge.Active(target.Window,target.Process,target.Started);
        };
        Func<bool,bool,Task> inspect=async(ocr,apply)=>{
            var target=targets.SelectedItem as EnterpriseScreenTarget;
            if(busy||window==null||!authorized(target,apply))return;
            var worker=window;
            var token=lifetime.Token;
            var step=pending;
            if(apply&&step==null)return;
            stopDictation();dismiss();busy=true;update();
            inventory.Text="";excerpt.Clear();excerpt.Visibility=Visibility.Collapsed;
            response.Text=apply?"正在核对操作目标…":"正在读取所选窗口…";
            try{
                if(apply){
                    var scope=await enterprise.Send(new{action="chat_open",chat,after=Int64.MaxValue});
                    if(token.IsCancellationRequested||!authorized(target,true))return;
                    if(scope==null||scope.chat!=chat||scope.external)throw new UnauthorizedAccessException();
                }
                if(!await focus(target,token)){
                    if(!token.IsCancellationRequested)response.Text="窗口未在前台，请恢复所选窗口后重试。";
                    return;
                }
                string outcome="";
                if(apply){
                    if(!authorized(target,true)||token.IsCancellationRequested)return;
                    say(step.Text==null?"正在执行，"+step.Action:"正在填写所选输入框。");
                    outcome=await Task.Run(()=>worker.Execute(step.Number,step.Text,true),token);
                    await Task.Delay(350,token);
                }
                if(!authorized(target,apply)||token.IsCancellationRequested)return;
                if(!FreefallWindowBridge.Active(target.Window,target.Process,target.Started)){
                    response.Text=outcome+" 已暂停，请切回授权窗口核对。";return;
                }
                var controls=await Task.Run(()=>worker.Read(),token);
                if(!authorized(target,apply)||token.IsCancellationRequested)return;
                if(!FreefallWindowBridge.Active(target.Window,target.Process,target.Started)){
                    response.Text=outcome+" 窗口已切换，请重新读取。";return;
                }
                inventory.Text=controls;
                response.Text=apply?outcome+" 已重新读取控件。":"已读取控件，请核对后询问。";
                if(!controls.StartsWith("已拒绝")){
                    var frame=await ReadAssistFrame(target,token);
                    if(token.IsCancellationRequested||!authorized(target,false))return;
                    var previous=lastFrame;
                    lastFrame=FrameFingerprint(frame);
                    if(frame==null)response.Text+=" 未取得窗口画面。";
                    else if(apply&&previous!=null){
                        response.Text+=lastFrame==previous?" 窗口画面未变，请核对结果。":" 已回看，窗口画面有变化。";
                    }
                    if(ocr&&frame!=null){
                        response.Text="正在本机识别窗口文字…";
                        var png=new PngBitmapEncoder();
                        int stride=(frame.PixelWidth*frame.Format.BitsPerPixel+7)/8;
                        var pixels=new byte[checked(stride*frame.PixelHeight)];
                        frame.CopyPixels(pixels,stride,0);
                        // Freefall's background JPEG decoder owns its metadata. Only copy the pixels here.
                        var local=BitmapSource.Create(frame.PixelWidth,frame.PixelHeight,96,96,frame.Format,
                            frame.Palette,pixels,stride);
                        png.Frames.Add(BitmapFrame.Create(local));
                        using(var data=new MemoryStream()){
                            png.Save(data);
                            var text=await BusinessOcr.Recognize(data.ToArray());
                            if(token.IsCancellationRequested||!authorized(target,false))return;
                            excerpt.Text=text.Length>650?text.Substring(0,650):text;
                            excerpt.Select(0,0);
                            excerpt.Visibility=Visibility.Visible;
                            response.Text=(text.Length>650?"仅显示前 650 字。":"")+"选中需要提问的文字。未选中时不发送识别内容。";
                        }
                    }
                }
                if(apply)say(response.Text);
                if(FreefallWindowBridge.Active(target.Window,target.Process,target.Started))Activate();
            }catch(UnauthorizedAccessException){
                if(!token.IsCancellationRequested){
                    stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    ShowAccountNotice("会话授权已变化，已停止协助。");
                }
            }catch(OperationCanceledException){}
            catch(Exception){if(!token.IsCancellationRequested)response.Text=apply?"操作结果未确认，请查看窗口。":"无法读取，请核对授权窗口。";}
            finally{if(!token.IsCancellationRequested){busy=false;update();}}
        };
        read.Click+=async(s,e)=>await inspect(false,false);
        recognize.Click+=async(s,e)=>await inspect(true,false);
        execute.Click+=async(s,e)=>await inspect(false,true);
        ask.Click+=async(s,e)=>{
            var target=targets.SelectedItem as EnterpriseScreenTarget;
            if(busy||window==null||!authorized(target,false)||String.IsNullOrWhiteSpace(command.Text))return;
            var direct=command.Text.Trim().TrimEnd('。','！','!','.');
            if(direct=="停止协助"||direct=="暂停协助"){
                command.Clear();
                (direct=="停止协助"?stop:pause).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return;
            }
            var token=lifetime.Token;
            bool act=screenConsent.ControlGranted;
            if(String.IsNullOrWhiteSpace(inventory.Text)||inventory.Text.StartsWith("已拒绝")){
                await inspect(false,false);
                if(token.IsCancellationRequested||!authorized(target,act)||String.IsNullOrWhiteSpace(inventory.Text)
                    ||inventory.Text.StartsWith("已拒绝"))return;
            }
            string request=command.Text.Trim(),controls=inventory.Text;
            stopDictation();dismiss();busy=true;update();
            try{
                var proposed=act?(ScreenFieldStep(controls,request)??ScreenNavigationStep(controls,request)):null;
                if(proposed==null){
                    response.Text="AI 正在分析所选窗口…";
                    var prompt=ScreenInstruction(request,controls,excerpt.SelectedText,act);
                    var reply=await RequestIsolatedAssistantReply(prompt,()=>authorized(target,act),token);
                    if(token.IsCancellationRequested||!authorized(target,act)||command.Text.Trim()!=request||
                       inventory.Text!=controls)return;
                    proposed=ParseScreenStep(reply,controls,request,act);
                }
                response.Text=proposed.Explanation;
                if(proposed.Number>0){
                    pending=proposed;
                    response.Text+="\n待确认："+proposed.Action;
                    execute.Visibility=Visibility.Visible;
                    execute.BringIntoView();
                }
                say(proposed.Explanation);
            }catch(OperationCanceledException){}
            catch(EnterpriseClient.ChatBalanceException){if(!token.IsCancellationRequested)response.Text="余额不足，请先核对企业钱包。";}
            catch(UnauthorizedAccessException){if(!token.IsCancellationRequested)response.Text="当前账号无法使用企业助手，请核对授权。";}
            catch(Exception){if(!token.IsCancellationRequested)response.Text="未取得完整回复，请核对助手授权、网络和请求长度。";}
            finally{if(!token.IsCancellationRequested){busy=false;update();}}
        };
        return ()=>{
            clear();command.Clear();
            if(speech!=null){speech.Dispose();speech=null;}
        };
    }
}
