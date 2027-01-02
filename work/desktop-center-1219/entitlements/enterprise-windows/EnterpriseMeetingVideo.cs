using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Workspace {
    const int MeetingVideoMaxWidth=640,MeetingVideoMaxHeight=480,MeetingVideoMaxPeers=16;
    const int MeetingVideoMaxLine=MeetingVideoMaxWidth*MeetingVideoMaxHeight*4+4096;
    readonly object meetingVideoGate=new object();
    readonly Dictionary<string,MeetingVideoFrame> meetingVideoPending=new Dictionary<string,MeetingVideoFrame>(StringComparer.Ordinal);
    readonly Dictionary<string,Image> meetingVideoImages=new Dictionary<string,Image>(StringComparer.Ordinal);
    readonly HashSet<string> meetingVideoSources=new HashSet<string>(StringComparer.Ordinal);
    EnterpriseClient.Item meetingVideoOwner;
    WrapPanel meetingVideoTiles;
    Button meetingVideoToggle;
    TextBlock meetingVideoStatus;
    DispatcherTimer meetingVideoTick;
    bool meetingVideoRequested,meetingVideoReady;
    int meetingVideoRequestRevision;
    string meetingVideoStatusKey;

    sealed class MeetingVideoFrame {
        public string kind,source,bgr;
        public int width,height,revision;
        public bool enabled;
    }

    void AddMeetingVideo(EnterpriseClient.Item room,DockPanel content){
        EndMeetingVideo();
        lock(meetingVideoGate)meetingVideoOwner=room;
        var section=new StackPanel{Margin=new Thickness(0,0,0,8)};
        var row=new WrapPanel();
        meetingVideoToggle=Btn(MeetingText("开启摄像头"),()=>ToggleMeetingCamera(room));
        meetingVideoToggle.IsEnabled=false;
        row.Children.Add(meetingVideoToggle);
        meetingVideoStatusKey="摄像头已关闭";
        meetingVideoStatus=EnterpriseLabel(MeetingText(meetingVideoStatusKey));
        row.Children.Add(meetingVideoStatus);
        section.Children.Add(row);
        meetingVideoTiles=new WrapPanel{MaxHeight=160};
        section.Children.Add(new ScrollViewer{Content=meetingVideoTiles,MaxHeight=160,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Add(content,section,Dock.Top);
        meetingVideoTick=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(75)};
        meetingVideoTick.Tick+=PaintMeetingVideo;
        meetingVideoTick.Start();
    }

    void ToggleMeetingCamera(EnterpriseClient.Item room){
        if(meeting!=room||meetingVideoOwner!=room||!meetingVideoReady)return;
        var enable=!meetingVideoRequested;
        if(enable&&MessageBox.Show(meetingWindow,MeetingText("允许本次会议使用摄像头？"),
            MeetingText("开启摄像头"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        if(meeting!=room||meetingVideoOwner!=room||!meetingVideoReady)return;
        meetingVideoRequested=enable;
        meetingVideoStatusKey=enable?"正在开启摄像头":"正在关闭摄像头";
        RefreshMeetingVideoLabels();
        int revision=++meetingVideoRequestRevision;
        try{MediaCommand(new{kind="video_capture",enabled=enable,revision});}
        catch(IOException){SetMeetingCameraState(false,true);}
        catch(InvalidOperationException){SetMeetingCameraState(false,true);}
    }

    void SetMeetingCameraState(bool enabled,bool failed){
        if(meetingVideoToggle==null)return;
        meetingVideoRequested=enabled;
        meetingVideoToggle.IsEnabled=meetingVideoReady;
        meetingVideoStatusKey=failed?"摄像头不可用":enabled?"摄像头已开启":"摄像头已关闭";
        RefreshMeetingVideoLabels();
    }

    void RefreshMeetingVideoLabels(){
        if(meetingVideoToggle==null)return;
        meetingVideoToggle.Content=MeetingText(meetingVideoRequested?"关闭摄像头":"开启摄像头");
        meetingVideoStatus.Text=MeetingText(meetingVideoStatusKey);
    }

    void RefreshMeetingVideo(EnterpriseClient.Item room,EnterpriseClient.Item[] joined){
        if(meetingVideoOwner!=room||meetingVideoTiles==null)return;
        var members=joined.Where(p=>p.id!=room.selfId&&!String.IsNullOrEmpty(p.id)).Take(MeetingVideoMaxPeers).ToArray();
        lock(meetingVideoGate){
            meetingVideoSources.Clear();
            foreach(var member in members)meetingVideoSources.Add(member.id);
            foreach(var id in meetingVideoPending.Keys.Where(id=>!meetingVideoSources.Contains(id)).ToArray())
                meetingVideoPending.Remove(id);
        }
        foreach(var id in meetingVideoImages.Keys.Where(id=>!members.Any(p=>p.id==id)).ToArray()){
            var image=meetingVideoImages[id];
            image.Source=null;
            meetingVideoTiles.Children.Remove((UIElement)image.Parent);
            meetingVideoImages.Remove(id);
        }
        foreach(var member in members){
            Image image;
            if(!meetingVideoImages.TryGetValue(member.id,out image)){
                var tile=new StackPanel{Width=160,Margin=new Thickness(0,4,8,4),Visibility=Visibility.Collapsed};
                tile.Children.Add(EnterpriseLabel(""));
                image=new Image{Height=96,Stretch=Stretch.Uniform};
                tile.Children.Add(image);
                meetingVideoTiles.Children.Add(tile);
                meetingVideoImages[member.id]=image;
            }
            ((TextBlock)((StackPanel)image.Parent).Children[0]).Text=MeetingSpeakerName(member,joined);
        }
    }

    // Media stdout is background-thread input. Accept only the current room and latest bounded frame per participant.
    bool TryReceiveMeetingVideo(EnterpriseClient.Item room,string line){
        if(String.IsNullOrEmpty(line)||line.Length>MeetingVideoMaxLine)return false;
        if(line.IndexOf("\"video_",StringComparison.Ordinal)<0)return false;
        MeetingVideoFrame frame;
        try{frame=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=MeetingVideoMaxLine}
            .Deserialize<MeetingVideoFrame>(line);}
        catch(ArgumentException){return true;}
        catch(InvalidOperationException){return true;}
        if(frame==null)return true;
        switch(frame.kind){
            case "video_ready":
            case "video_state":
            case "video_error":
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(meeting!=room||meetingVideoOwner!=room||meetingVideoToggle==null)return;
                    if(frame.kind=="video_ready"){
                        meetingVideoReady=frame.enabled;
                        meetingVideoToggle.IsEnabled=frame.enabled;
                        if(!frame.enabled)SetMeetingCameraState(false,true);
                    }else if(frame.revision==meetingVideoRequestRevision)
                        SetMeetingCameraState(frame.kind=="video_state"&&frame.enabled&&meetingVideoRequested,
                            frame.kind=="video_error");
                }));
                return true;
            case "video_clear":
                if(String.IsNullOrEmpty(frame.source))return true;
                lock(meetingVideoGate){
                    if(meetingVideoOwner==room&&meetingVideoSources.Contains(frame.source))
                        meetingVideoPending[frame.source]=frame;
                }
                return true;
            case "video_frame":
                if(frame.width<1||frame.height<1||frame.width>MeetingVideoMaxWidth||frame.height>MeetingVideoMaxHeight||
                   frame.bgr==null||frame.bgr.Length!=((frame.width*frame.height*3+2)/3)*4||
                   String.IsNullOrEmpty(frame.source))return true;
                lock(meetingVideoGate){
                    if(meetingVideoOwner==room&&meetingVideoSources.Contains(frame.source))
                        meetingVideoPending[frame.source]=frame;
                }
                return true;
            default:return false;
        }
    }

    void PaintMeetingVideo(object sender,EventArgs args){
        MeetingVideoFrame[] frames;
        lock(meetingVideoGate){
            if(meetingVideoOwner==null||meeting!=meetingVideoOwner||meetingVideoPending.Count==0)return;
            frames=meetingVideoPending.Values.ToArray();
            meetingVideoPending.Clear();
        }
        foreach(var frame in frames){
            Image image;
            if(!meetingVideoImages.TryGetValue(frame.source,out image))continue;
            if(frame.kind=="video_clear"){
                image.Source=null;
                ((UIElement)image.Parent).Visibility=Visibility.Collapsed;
                continue;
            }
            byte[] pixels;
            try{pixels=Convert.FromBase64String(frame.bgr);}catch(FormatException){continue;}
            int stride=frame.width*3;
            if(pixels.Length!=stride*frame.height)continue;
            var bitmap=image.Source as WriteableBitmap;
            if(bitmap==null||bitmap.PixelWidth!=frame.width||bitmap.PixelHeight!=frame.height){
                bitmap=new WriteableBitmap(frame.width,frame.height,96,96,PixelFormats.Bgr24,null);
                image.Source=bitmap;
            }
            bitmap.WritePixels(new Int32Rect(0,0,frame.width,frame.height),pixels,stride,0);
            ((UIElement)image.Parent).Visibility=Visibility.Visible;
        }
    }

    void EndMeetingVideo(){
        if(meetingVideoTick!=null){
            meetingVideoTick.Stop();
            meetingVideoTick.Tick-=PaintMeetingVideo;
            meetingVideoTick=null;
        }
        lock(meetingVideoGate){
            meetingVideoOwner=null;
            meetingVideoPending.Clear();
            meetingVideoSources.Clear();
        }
        foreach(var image in meetingVideoImages.Values)image.Source=null;
        meetingVideoImages.Clear();
        if(meetingVideoTiles!=null)meetingVideoTiles.Children.Clear();
        meetingVideoTiles=null;meetingVideoToggle=null;meetingVideoStatus=null;
        meetingVideoRequested=meetingVideoReady=false;
        meetingVideoStatusKey=null;
        meetingVideoRequestRevision=0;
    }
}


