using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
#if !UNIFIED
using System.Speech.Recognition;
#endif

partial class Workspace {
    static Button ComposerIcon(string glyph,string label) {
        var button=new Button{Content=glyph,ToolTip=label,Width=40,Height=40,
            FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=17,
            Foreground=Ink("#334760"),Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        return button;
    }
    static void ComposerTooltip(Button button,string label){
        button.ToolTip=label;
        System.Windows.Automation.AutomationProperties.SetName(button,label);
    }
    string VoiceCaption(){return enterpriseLanguageIndex==0?"语音转文字":MeetingText("语音录入");}
    // Ambiguous confirmations can only explain the manual step, never prepare or run it.
    static bool ManualAssistConfirmation(string spoken){
        return spoken=="确认操作"||spoken=="確認操作"||
            System.Text.RegularExpressions.Regex.IsMatch(spoken,@"\A[千签簽牵牽前][人仁任认認]操作\z");
    }
    static bool CancelAssistCommand(string spoken){
        return !String.IsNullOrWhiteSpace(spoken)&&System.Text.RegularExpressions.Regex.IsMatch(spoken,
            @"\A(?:暂时|暫時)?(?:请|請)?(?:别|別|不用|不要|不|取消)\s*(?:打开|打開|开启|開啟|点击|點擊|编辑|編輯|发送|發送|保存|确认|確認|准备|準備|停止|暂停|暫停|操作|$)");
    }
#if !UNIFIED
    static readonly string[] AssistNegations={"别","不要","不用","不","请别","请不要","取消","別","請別","請不要"};
    static void LoadAssistGrammar(SpeechRecognitionEngine engine){
        var culture=engine.RecognizerInfo.Culture;
        string[] words;
        switch(culture.TwoLetterISOLanguageName){
            case "zh":words=new[]{"停止协助","停止看屏","停止操作","暂停协助","暂停操作","立即停止","请立即停止协助","准备操作","确认操作","準備操作","確認操作","打开预览","点击预览","点击下一页","点击上一页","点击目录","点击详情","打开文件","编辑文件","打开记事本","打开计算器","開啟記事本","開啟計算機","发送文件","保存文件","确认保存"};break;
            case "en":words=new[]{"stop","pause"};break;
            default:return;
        }
        var builder=new GrammarBuilder{Culture=culture};
        if(culture.TwoLetterISOLanguageName=="zh"){
            var actions=words.Where(w=>w.StartsWith("打开")||w.StartsWith("開啟")||w.StartsWith("点击")||
                w=="编辑文件"||w.EndsWith("操作")||w.EndsWith("保存")||w.EndsWith("文件")).Concat(new[]{"保存","发送"});
            var cancel=new GrammarBuilder{Culture=culture};
            cancel.Append(new Choices("暂时","暫時"),0,1);
            cancel.Append(new Choices(AssistNegations));
            cancel.Append(new Choices(actions.ToArray()));
            engine.LoadGrammar(new Grammar(cancel){Priority=10});
        }
        builder.Append(new Choices(words));
        engine.LoadGrammar(new Grammar(builder){Priority=10});
    }
    // A second pass may interrupt assistance, never authorize a positive action.
    static string AssistInterruption(RecognitionResult result,RecognizerInfo recognizer){
        if(result==null)return null;
        var halt=ScreenStopRequest(result.Text);
        if(halt!=null)return halt;
        if(CancelAssistCommand(result.Text))return "取消";
        if(recognizer.Culture.TwoLetterISOLanguageName!="zh")return null;
        try{
            var audio=result.Audio;
            if(audio==null||audio.Duration.TotalSeconds>5)return null;
            using(var wave=new System.IO.MemoryStream())
            using(var check=new SpeechRecognitionEngine(recognizer.Id)){
                audio.WriteToWaveStream(wave);wave.Position=0;
                LoadAssistGrammar(check);
                var context=new GrammarBuilder{Culture=recognizer.Culture};
                context.Append(new Choices("开始协助","继续协助","开始操作","继续操作","恢复操作","正在操作","结束操作"));
                check.LoadGrammar(new Grammar(context){Priority=10});
                string rejected=null;
                check.SpeechRecognitionRejected+=(s,e)=>{if(e.Result!=null)rejected=e.Result.Text;};
                check.SetInputToWaveStream(wave);
                var heard=check.Recognize(TimeSpan.FromSeconds(2));
                var text=heard==null?rejected:heard.Text;
                halt=ScreenStopRequest(text);
                // A short stop phrase must cover the utterance, not a fragment of longer dictation.
                var original=result.Text.Trim().TrimEnd('。','！','？','.','!','?');
                if(original.Length==4&&original.EndsWith("操作")&&
                    (text=="确认操作"||text=="確認操作"))return "确认操作";
                if(halt!=null&&original.Length<=text.Length+1){
                    // A competing verb followed by 操作 is not consent to pause dictation.
                    if(halt=="暂停协助"&&(original.Length>text.Length||original.EndsWith("操作")||
                        original.StartsWith("开")||original.StartsWith("開")))return null;
                    return halt;
                }
                if(heard!=null&&CancelAssistCommand(text)&&System.Text.RegularExpressions.Regex.IsMatch(
                    original,@"\A(?:(?:请|請)?(?:别|別|不|取消).*(?:操作|保存)|.{0,2}(?:打开|打開|開啟|点击|點擊|编辑|編輯|发送|發送|保存|确认|確認).*)\z"))return "取消";
                return null;
            }
        }catch(Exception){return null;}
    }
#endif
    Action BindDictation(TextBox entry,Button mic,Button send,Action stopped=null,Func<string,bool> command=null,Action started=null,
                         Action<string> feedback=null){
        var originalCaption=mic.Content;
        Action<string> notify=label=>{
            if(feedback==null)ShowLocalizedNotice(()=>MeetingText(label));
            else feedback(label);
        };
#if UNIFIED
        PaidSpeech listener=null;
        bool previousSendState=false,finishing=false,starting=false;
        int revision=0;
        Action stop=()=>{
            revision++;
            var old=listener;
            listener=null;
            finishing=false;
            if(old==null)return;
            old.Dispose();
            mic.Content=feedback==null?VoiceCaption():originalCaption;
            send.IsEnabled=previousSendState;
            if(feedback==null)enterpriseNotice.Text="";else feedback("");
            if(stopped!=null)stopped();
        };
        mic.Click+=(s,e)=>{
            if(starting||finishing)return;
            if(listener!=null){
                var ending=listener;
                finishing=true;
                try{ending.Finish(()=>{if(listener==ending)stop();});}
                catch(Exception){if(listener==ending){stop();notify("语音识别不可用");}}
                return;
            }
            var owner=session;
            var member=account;
            var client=enterprise;
            var chat=activeChat;
            var thread=chatThread;
            var model=thread==null?null:thread.Unified.CustomerModel;
            var region=unifiedChatIdentity;
            int run=++revision;
            Func<bool> current=()=>revision==run&&entry.IsLoaded&&mic.IsLoaded&&session==owner&&
                account==member&&enterprise==client&&activeChat==chat&&unifiedChatIdentity==region&&
                chatThread==thread&&(thread==null||thread.Unified.CustomerModel==model);
            starting=true;
            try{
                var speech=StartPaidSpeech(current,text=>{
                    if(!current()||String.IsNullOrWhiteSpace(text))return;
                    if(command!=null){
                        var phrase=text.Trim().TrimEnd('。','！','？','.','!','?').Trim();
                        if(command(ScreenStopRequest(phrase)??phrase))return;
                    }
                    if(!current()||entry.IsReadOnly)return;
                    entry.SelectedText=text;
                    entry.CaretIndex=entry.SelectionStart+entry.SelectionLength;
                },message=>{
                    if(revision!=run)return;
                    bool visible=current();
                    stop();
                    if(visible){
                        if(feedback!=null)feedback(message);
                        else enterpriseNotice.Text=message;
                    }
                });
                if(speech==null)return;
                if(!current()){speech.Dispose();return;}
                listener=speech;
                previousSendState=send.IsEnabled;
                mic.Content="■";
                send.IsEnabled=false;
                if(started!=null)started();
                if(current())notify("正在听写 · 再点麦克风停止");
            }catch(Exception){
                if(revision==run){stop();notify("无法启动听写，请检查麦克风。");}
            }finally{starting=false;}
        };
#else
        SpeechRecognitionEngine listener=null;
        bool previousSendState=false;
        bool recognizing=false;
        Action stop=()=>{
            var old=listener;
            if(old==null)return;
            listener=null;
            try{if(recognizing)old.RecognizeAsyncCancel();}
            finally{recognizing=false;old.Dispose();}
            mic.Content=feedback==null?VoiceCaption():originalCaption;
            send.IsEnabled=previousSendState;
            if(feedback==null)enterpriseNotice.Text="";else feedback("");
            if(stopped!=null)stopped();
        };
        mic.Click+=(s,e)=>{
            if(listener!=null){stop();return;}
            previousSendState=send.IsEnabled;
            try{
                var culture=CultureInfo.GetCultureInfo(Language.IetfLanguageTag);
                var installed=SpeechRecognitionEngine.InstalledRecognizers();
                var recognizer=installed.FirstOrDefault(item=>item.Culture.Equals(culture));
                if(recognizer==null&&culture.IsNeutralCulture)
                    recognizer=installed.FirstOrDefault(item=>item.Culture.TwoLetterISOLanguageName==culture.TwoLetterISOLanguageName);
                if(recognizer==null){notify("语音识别不可用");return;}
                var engine=new SpeechRecognitionEngine(recognizer.Id);
                listener=engine;
                if(feedback!=null)LoadAssistGrammar(engine);
                engine.LoadGrammar(new DictationGrammar());
                engine.SetInputToDefaultAudioDevice();
                Action<RecognitionResult,bool> heard=(phrase,accepted)=>{
                    if(phrase==null)return;
                    string interrupt=feedback!=null&&command!=null?AssistInterruption(phrase,recognizer):null;
                    Dispatcher.BeginInvoke(new Action(()=>{
                        if(listener!=engine)return;
                        if(interrupt!=null){command(interrupt);return;}
                        if(!accepted||String.IsNullOrWhiteSpace(phrase.Text))return;
                        if(command!=null&&command(phrase.Text.Trim().TrimEnd('。','！','？','.','!','?')))return;
                        entry.SelectedText=phrase.Text;
                        entry.CaretIndex=entry.SelectionStart+entry.SelectionLength;
                    }));
                };
                engine.SpeechRecognized+=(sender,result)=>heard(result.Result,true);
                if(feedback!=null)engine.SpeechRecognitionRejected+=(sender,result)=>heard(result.Result,false);
                engine.RecognizeCompleted+=(sender,result)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(listener==engine){recognizing=false;stop();}
                }));
                mic.Content="■";
                if(started!=null)started();
                send.IsEnabled=false;
                engine.RecognizeAsync(RecognizeMode.Multiple);
                recognizing=true;
                notify("正在听写 · 再点麦克风停止");
            }catch(Exception){
                stop();
                notify("无法启动听写，请检查麦克风。");
            }
        };
#endif
        entry.Unloaded+=(s,e)=>stop();
        return stop;
    }
}
