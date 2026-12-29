using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Speech.Recognition;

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
    Action BindDictation(TextBox entry,Button mic,Button send,Action stopped=null,Func<string,bool> command=null,Action started=null){
        SpeechRecognitionEngine listener=null;
        bool previousSendState=false;
        bool recognizing=false;
        Action stop=()=>{
            var old=listener;
            if(old==null)return;
            listener=null;
            try{if(recognizing)old.RecognizeAsyncCancel();}
            finally{recognizing=false;old.Dispose();}
            mic.Content=VoiceCaption();
            send.IsEnabled=previousSendState;
            enterpriseNotice.Text="";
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
                if(recognizer==null){ShowLocalizedNotice(()=>MeetingText("语音识别不可用"));return;}
                var engine=new SpeechRecognitionEngine(recognizer.Id);
                listener=engine;
                engine.LoadGrammar(new DictationGrammar());
                engine.SetInputToDefaultAudioDevice();
                engine.SpeechRecognized+=(sender,result)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(listener!=engine||String.IsNullOrWhiteSpace(result.Result.Text))return;
                    if(command!=null&&command(result.Result.Text.Trim().TrimEnd('。','！','？','.','!','?')))return;
                    entry.SelectedText=result.Result.Text;
                    entry.CaretIndex=entry.SelectionStart+entry.SelectionLength;
                }));
                engine.RecognizeCompleted+=(sender,result)=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(listener==engine){recognizing=false;stop();}
                }));
                mic.Content="■";
                if(started!=null)started();
                send.IsEnabled=false;
                engine.RecognizeAsync(RecognizeMode.Multiple);
                recognizing=true;
                ShowLocalizedNotice(()=>MeetingText("正在听写 · 再点麦克风停止"));
            }catch(Exception){
                stop();
                ShowLocalizedNotice(()=>MeetingText("无法启动听写，请检查麦克风。"));
            }
        };
        entry.Unloaded+=(s,e)=>stop();
        return stop;
    }
}
