using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

sealed class ChatFile {
    public bool waiting{get;set;}
    public long offset{get;set;}
    public string before{get;set;}
    public string id{get;set;}
    public string name{get;set;}
    public string sha{get;set;}
    public string data{get;set;}
    public long size{get;set;}
    public long received{get;set;}
    public bool complete{get;set;}
    public bool mine,canAcknowledge,saved,verifySave,verified;
    public string recipient,recipientName,senderName,recipientSuffix,roomRevision;
    public long? savedAt;
    public int? pendingCount;
    public ChatFile[] recipients;
    public int savedCount;
    public long? lastSaved;
    public ChatFile[] files{get;set;}
}

static class LocalFiles {
    public static string Root {
        get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Xuanjun","SharedSources");}
    }
    static string Index(string chat,string id){
        using(var sha=SHA256.Create()){
            var key=sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(chat+"|"+id));
            return Path.Combine(Root,BitConverter.ToString(key)+".source");
        }
    }
    public static void Remember(string chat,string id,string path,string sha){
        Directory.CreateDirectory(Root);
        var bytes=System.Text.Encoding.UTF8.GetBytes(sha+"\n"+new FileInfo(path).LastWriteTimeUtc.Ticks+"\n"+path);
        File.WriteAllBytes(Index(chat,id),ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
    }
    public static async Task<bool> Supply(string chat,string id,long offset,Func<object,Task<ChatFile>> call){
        var index=Index(chat,id);
        if(!File.Exists(index)||offset<0)return false;
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(index),null,DataProtectionScope.CurrentUser);
        var data=System.Text.Encoding.UTF8.GetString(bytes).Split('\n');
        var file=new FileInfo(data[2]);
        if(!file.Exists||file.LastWriteTimeUtc.Ticks.ToString()!=data[1]||offset>=file.Length)return false;
        using(var stream=file.OpenRead()){
            if(offset==0 && await Task.Run(()=>FileTransfer.Hash(stream))!=data[0])return false;
            stream.Position=offset;
            byte[] block=new byte[(int)Math.Min(128*1024,stream.Length-offset)];
            int done=0;
            while(done<block.Length){
                int n=await stream.ReadAsync(block,done,block.Length-done);
                if(n==0)throw new EndOfStreamException();
                done+=n;
            }
            await call(new{action="supply",chat,id,offset,data=Convert.ToBase64String(block)});
            return true;
        }
    }
}

sealed class FileVersionChanged:IOException {}

static class FileTransfer {
    public const string Filter="所有文件|*.*|文档、图片、音视频和压缩包|*.txt;*.md;*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.csv;*.rtf;*.odt;*.jpg;*.jpeg;*.png;*.webp;*.gif;*.bmp;*.heic;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg;*.opus;*.amr;*.mp4;*.mov;*.avi;*.mkv;*.webm;*.m4v;*.wmv;*.zip;*.rar;*.7z;*.tar;*.gz;*.bz2;*.xz";
    public static string Hash(Stream stream){
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    public static Task Upload(string path,string chat,Func<object,Task<ChatFile>> call,Action<int> progress,CancellationToken cancel){
        return UploadRequest(path,chat,call,progress,cancel,Guid.NewGuid().ToString("N"));
    }
    public static async Task UploadRequest(string path,string chat,Func<object,Task<ChatFile>> call,Action<int> progress,CancellationToken cancel,string request,Action<string> verify=null){
        using(var stream=File.OpenRead(path)){
            string sha=await Task.Run(()=>Hash(stream));
            cancel.ThrowIfCancellationRequested();
            if(verify!=null)verify(sha);
            var name=Path.GetFileName(path);
            object offer=request==null?(object)new{action="offer",chat,name,size=stream.Length,sha}:
                new{action="offer",chat,name,size=stream.Length,sha,request_id=request};
            ChatFile info=null;
            try{info=await call(offer);}
            catch(WebException ex){
                if(ex.Status!=WebExceptionStatus.Timeout && ex.Status!=WebExceptionStatus.ReceiveFailure
                    && ex.Status!=WebExceptionStatus.ConnectionClosed)throw;
                cancel.ThrowIfCancellationRequested();
            }
            if(info==null)info=await call(offer);
            if(!info.complete||String.IsNullOrEmpty(info.id))throw new InvalidDataException();
            LocalFiles.Remember(chat,info.id,path,sha);
            progress(100);
        }
    }
    public static async Task<bool?> Download(string path,string chat,ChatFile info,Func<object,Task<ChatFile>> call,Action<int> progress,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        bool overwrite=File.Exists(path);
#if UNIFIED
        UnifiedTextFile.Stamp original=new UnifiedTextFile.Stamp();
        string originalDigest=null;
        if(overwrite){
            using(var initial=UnifiedTextFile.OpenLocal(path,out original))
                originalDigest=await Task.Run(()=>Hash(initial),cancel);
        }
#endif
        string part=path+"."+Guid.NewGuid().ToString("N")+".part";
        bool staged=false;
        try{
            using(var stream=File.Open(part,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                staged=true;
                var lastProgress=DateTime.UtcNow;
                while(stream.Position<info.size){
                    cancel.ThrowIfCancellationRequested();
                    var result=await call(new{action="read",chat,info.id,offset=stream.Position});
                    if(result.waiting){
                        if(!await LocalFiles.Supply(chat,info.id,stream.Position,call)){
                            await Task.Delay(350,cancel);
                            if((DateTime.UtcNow-lastProgress).TotalSeconds>30)
                                throw new IOException("发送设备暂未响应，请在对方上线后重试。");
                        }
                        continue;
                    }
                    lastProgress=DateTime.UtcNow;
                    var bytes=Convert.FromBase64String(result.data);
                    if(bytes.Length==0||stream.Position+bytes.Length>info.size)throw new InvalidDataException();
                    await stream.WriteAsync(bytes,0,bytes.Length,cancel);
                    progress((int)(stream.Position*99/info.size));
                }
                stream.Position=0;
                if(await Task.Run(()=>Hash(stream))!=info.sha)throw new InvalidDataException();
            }
            cancel.ThrowIfCancellationRequested();
            if(info.verifySave){
                var permit=await call(new{action="verify_save",chat,info.id,info.sha,info.size});
                if(permit==null||!permit.verified||permit.id!=info.id)throw new UnauthorizedAccessException();
            }
            cancel.ThrowIfCancellationRequested();
            if(!overwrite)File.Move(part,path);
            else{
#if UNIFIED
                UnifiedTextFile.Stamp now;
                using(var destination=UnifiedTextFile.OpenLocal(path,out now)){
                    if(!original.SameFile(now)||originalDigest!=await Task.Run(()=>Hash(destination),cancel))
                        throw new IOException("目标文件已变化，请重新选择保存位置。");
                    cancel.ThrowIfCancellationRequested();
                    File.Replace(part,path,null);
                }
#else
                File.Replace(part,path,null);
#endif
            }
            staged=false;
            progress(100);
            if(!info.canAcknowledge||info.mine)return null;
            if(cancel.IsCancellationRequested)return false;
            try{
                var reply=await call(new{action="saved",chat,info.id,info.sha,info.size});
                return reply!=null&&reply.id==info.id&&reply.saved;
            }catch(Exception){
                // The destination file is already committed. Never retry the file write for a missing receipt.
                return false;
            }
        }finally{if(staged)File.Delete(part);}
    }
}

partial class Workspace {
    void ShowChatFiles(string chat,Func<object,Task<ChatFile>> call,bool shared,string[] selected=null,Func<string,string> translate=null){
        Func<string,string> local=translate??(key=>key);
        var box=new Window{Width=560,Height=530,Owner=this,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#ffffff"),FontFamily=FontFamily,FontSize=NativeBody};
        BindDesktopCopy(box,TitleProperty,()=>local("聊天附件"));
        box.SetBinding(LanguageProperty,new System.Windows.Data.Binding("Language"){Source=this});
        var root=new DockPanel{Margin=new Thickness(20)};
        box.Content=root;
        var files=new StackPanel();var queued=new StackPanel();
        Func<string,int,bool,TextBlock> text=(key,size,bold)=>BindDesktopCopy(Text("",size,bold),TextBlock.TextProperty,()=>local(key));
        Func<string,Action,Button> button=(key,click)=>BindDesktopCopy(Btn("",click),ContentControl.ContentProperty,()=>local(key));
        var hint=text(shared?"文件留在本机。成员手动下载时需保持发送设备在线。":"原文件保存在本机。",14,false);
        Add(root,hint,Dock.Top);
        Add(root,text("支持多选和拖入文件 · 点附件下载到本机",13,false),Dock.Top);
        var status=Text("",14);
        Action<string,object[]> showStatus=(key,values)=>BindDesktopCopy(status,TextBlock.TextProperty,
            ()=>String.Format(local(key),values));
        var group=new WrapPanel();
        Add(root,status,Dock.Bottom);Add(root,group,Dock.Bottom);
        var content=new StackPanel();content.Children.Add(queued);content.Children.Add(files);
        root.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var paths=new List<string>();
        var sends=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var versions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        CancellationTokenSource transfer=null;
        Button upload=null;
        Action updateUpload=()=>upload.IsEnabled=transfer==null&&paths.Count>0;
        Action render=null;
        render=()=>{
            updateUpload();
            queued.Children.Clear();
            foreach(string path in paths){
                string key=path;
                queued.Children.Add(Btn(Path.GetFileName(key)+"   ×",()=>{paths.Remove(key);sends.Remove(key);versions.Remove(key);render();}));
            }
        };
        var stop=button("取消传输",()=>{if(transfer!=null)transfer.Cancel();});
        stop.IsEnabled=false;
        Func<Func<CancellationToken,Task>,Task> run=async operation=>{
            if(transfer!=null)return;
            transfer=new CancellationTokenSource();
            content.IsEnabled=false;stop.IsEnabled=true;
            foreach(UIElement child in group.Children)child.IsEnabled=child==stop;
            try{await operation(transfer.Token);}
            catch(OperationCanceledException){showStatus("传输已取消。",new object[0]);}
            catch(IOException error){status.Text=local(error.Message);}
            catch(Exception){showStatus("传输未确认，请核对账号权限、文件大小和网络后重试。",new object[0]);}
            finally{
                transfer.Dispose();transfer=null;content.IsEnabled=true;
                foreach(UIElement child in group.Children)if(child!=upload)child.IsEnabled=child!=stop;
                updateUpload();
            }
        };
        Action<int> progress=value=>showStatus("传输进度 {0}%",new object[]{value});
        string before=null;
        Button more=null;
        Func<string,CancellationToken,Task> page=async (cursor,token)=>{
            ChatFile result;
            try{result=await call(new{action="list",chat,before=cursor});}
            catch(Exception){
                token.ThrowIfCancellationRequested();
                showStatus("无法读取附件列表，请刷新重试。",new object[0]);
                return;
            }
            token.ThrowIfCancellationRequested();
            if(result==null||result.files==null||result.files.Any(file=>file==null||
                String.IsNullOrEmpty(file.id)||String.IsNullOrEmpty(file.name))||
                (!String.IsNullOrEmpty(result.before)&&(result.files.Length==0||
                    result.before==cursor||result.before!=result.files[result.files.Length-1].id))){
                showStatus("无法读取附件列表，请刷新重试。",new object[0]);
                return;
            }
            if(cursor==null){
                files.Children.Clear();
                files.Children.Add(text(shared?"聊天附件":"已上传",16,true));
            }
            files.Children.Remove(more);
            before=result.before;
            foreach(var file in result.files){
                var item=file;
                var download=Btn("",async()=>{
                    var save=new Microsoft.Win32.SaveFileDialog{FileName=Path.GetFileName(item.name),OverwritePrompt=true};
                    if(save.ShowDialog(box)==true)await run(async ct=>{
                        var receipt=await FileTransfer.Download(save.FileName,chat,item,call,progress,ct);
                        if(receipt.HasValue)showStatus(receipt.Value?"已保存，回执已确认。":"已保存，回执未确认。",new object[0]);
                    });
                });
                files.Children.Add(BindDesktopCopy(download,ContentControl.ContentProperty,()=>item.name+" · "+local("另存为")));
                if(shared&&item.mine&&!String.IsNullOrEmpty(item.recipientName))
                    files.Children.Add(BindDesktopCopy(Text("",13),TextBlock.TextProperty,()=>
                        String.Format(local("仅发送给 {0}"),String.IsNullOrEmpty(item.recipientSuffix)?item.recipientName:
                            "尾号 "+item.recipientSuffix+" · "+item.recipientName)));
                if(shared&&!item.mine&&!String.IsNullOrEmpty(item.senderName)){
                    files.Children.Add(BindDesktopCopy(Text("",13),TextBlock.TextProperty,()=>
                        String.Format(local("{0} 发给你"),item.senderName)+
                        (item.savedAt>0&&item.savedAt<253402214400L?" · "+String.Format(local("已保存于 {0}"),
                          DateTimeOffset.FromUnixTimeSeconds(item.savedAt.Value).ToLocalTime().ToString("g")):"")));
                }
                if(shared&&item.mine){
                    files.Children.Add(BindDesktopCopy(Text("",13),TextBlock.TextProperty,()=>
                        item.savedCount>0&&item.lastSaved>0&&item.lastSaved<253402214400L?
                        String.Format(local("{0} 人已保存 · 最近 {1}"),item.savedCount,
                            DateTimeOffset.FromUnixTimeSeconds(item.lastSaved.Value).ToLocalTime().ToString("g")):
                        local("等待保存回执")));
                }
            }
            int count=files.Children.OfType<Button>().Count();
            if(!String.IsNullOrEmpty(before))files.Children.Add(more);
            showStatus("已列出 {0} 个附件",new object[]{count});
        };
        more=button("加载更多",async()=>await run(token=>page(before,token)));
        Func<CancellationToken,Task> refresh=token=>page(null,token);
        Func<string[],Task> queue=async chosen=>{
            var additions=chosen.Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(path=>!versions.ContainsKey(path)).ToArray();
            if(additions.Length==0)return;
            await run(async ct=>{
                var opened=new List<FileStream>();
                try{
                    foreach(var path in additions)opened.Add(File.OpenRead(path));
                    var digests=await Task.Run(()=>opened.Select(FileTransfer.Hash).ToArray(),ct);
                    ct.ThrowIfCancellationRequested();
                    for(int i=0;i<additions.Length;i++)versions.Add(additions[i],digests[i]);
                    paths.AddRange(additions);
                    render();
                    showStatus("",new object[0]);
                }catch(Exception error){
                    if(!(error is IOException)&&!(error is UnauthorizedAccessException))throw;
                    ct.ThrowIfCancellationRequested();
                    showStatus("无法读取所选文件，请重新选择。",new object[0]);
                }
                finally{foreach(var stream in opened)stream.Dispose();}
            });
        };
        box.AllowDrop=true;
        box.Drop+=async(sender,args)=>{
            if(transfer!=null)return;
            var dropped=args.Data.GetData(DataFormats.FileDrop) as string[];
            if(dropped!=null)await queue(dropped);
        };
        group.Children.Add(button("选择文件",async()=>{
            var filter=FileTransfer.Filter.Split('|');
            for(int i=0;i<filter.Length;i+=2)filter[i]=local(filter[i]);
            var picker=new Microsoft.Win32.OpenFileDialog{Filter=String.Join("|",filter),Multiselect=true};
            if(picker.ShowDialog(box)==true)await queue(picker.FileNames);
        }));
        upload=Primary("",async()=>await run(async ct=>{
            if(paths.Count==0){showStatus("请先选择文件。",new object[0]);return;}
            var failed=new List<string>();
            var changed=new List<string>();
            foreach(string path in paths.ToArray()){
                showStatus("核对文件 {0}",new object[]{Path.GetFileName(path)});
                string request=null;
                if(shared&&!sends.TryGetValue(path,out request))sends[path]=request=Guid.NewGuid().ToString("N");
                try{
                    await FileTransfer.UploadRequest(path,chat,call,progress,ct,request,sha=>{
                        if(versions[path]!=sha)throw new FileVersionChanged();
                    });
                }catch(FileVersionChanged){changed.Add(Path.GetFileName(path));continue;}
                catch(OperationCanceledException){throw;}
                catch(Exception){failed.Add(Path.GetFileName(path));continue;}
                paths.Remove(path);sends.Remove(path);versions.Remove(path);render();
            }
            await refresh(ct);
            if(changed.Count>0)showStatus("文件已变更，请核对原单后移除并重新选择：{0}",new object[]{String.Join("、",changed)});
            else if(failed.Count>0)showStatus("未上传，保留待重试：{0}",new object[]{String.Join("、",failed)});
        }));
        updateUpload();
        group.Children.Add(BindDesktopCopy(upload,ContentControl.ContentProperty,()=>local("上传")));
        group.Children.Add(button("刷新",async()=>await run(refresh)));
        group.Children.Add(stop);
        box.Closed+=(s,e)=>{if(transfer!=null)transfer.Cancel();};
        box.Loaded+=async(s,e)=>{
            if(selected!=null)await queue(selected);
            if(box.IsVisible)await run(refresh);
        };
#if UNIFIED
        var original=shared&&IsUnifiedEnterprise(chatThread)&&chatThread.Unified.Room==chat?history:null;
        RoutedEventHandler leave=(s,e)=>{if(box.IsVisible)box.Close();};
        if(original!=null)original.Unloaded+=leave;
        try{box.ShowDialog();}
        finally{if(original!=null)original.Unloaded-=leave;}
#else
        box.ShowDialog();
#endif
    }
}


internal static class DesktopToolPins {
    const string Resource="xj.desktop.tools.json";
    static readonly string[] Names={"node.exe","server.mjs","package.json"};
    static readonly Dictionary<string,string> Values=Read();
    static string Digest(object value){
        string hex=value as string;
        if(hex==null||hex.Length!=64||!hex.All(Uri.IsHexDigit))throw new InvalidDataException();
        return hex.ToLowerInvariant();
    }
    static Dictionary<string,object> Component(Dictionary<string,object> root,string name){
        var part=(Dictionary<string,object>)root[name];
        string version=part["version"] as string;
        if(version==null||!System.Text.RegularExpressions.Regex.IsMatch(version,@"\A[0-9]+\.[0-9]+\.[0-9]+\z"))
            throw new InvalidDataException();
        return part;
    }
    static Dictionary<string,string> Read(){
        try{
            var assembly=typeof(DesktopToolPins).Assembly;
            if(!assembly.GetManifestResourceNames().Contains(Resource,StringComparer.Ordinal)){
                return new Dictionary<string,string>{
                    {"freefall","6e5e20c8364f09bedc91a521a4f56771339a03fc52218cd0c4fc7d0545b08d58"},
                    {"node.exe","3602f2bb1a10f2cbab4c36886218a33c1ab3db87290e73b033c46c77147d0237"},
                    {"server.mjs","881ba519669278740b52671e07be4220c67fc0e9933bedb13d44367723a1104e"},
                    {"package.json","6efa9e348f7c9e4e41581ec4f51f0e115f61a08c4e273be31f9f768a4f06397b"}
                };
            }
            using(var stream=assembly.GetManifestResourceStream(Resource)){
                if(stream==null||stream.Length<2||stream.Length>1048576)return null;
                using(var reader=new StreamReader(stream,new System.Text.UTF8Encoding(false,true),false)){
                    var parser=new System.Web.Script.Serialization.JavaScriptSerializer{RecursionLimit=32};
                    string raw=reader.ReadToEnd().TrimStart('\uFEFF');
                    var root=parser.Deserialize<Dictionary<string,object>>(raw);
                    var files=(Dictionary<string,object>)Component(root,"context")["digests"];
                    var result=new Dictionary<string,string>();
                    foreach(string name in Names)result.Add(name,Digest(files[name]));
                    if(root.ContainsKey("freefall"))result.Add("freefall",Digest(Component(root,"freefall")["sha256"]));
                    return result;
                }
            }
        }catch(Exception){return null;}
    }
    internal static string Freefall {get{string hash;return Values!=null&&Values.TryGetValue("freefall",out hash)?hash.ToUpperInvariant():null;}}
    internal static IDictionary<string,string> Context {
        get{
            var result=new Dictionary<string,string>();
            if(Values!=null)foreach(string name in Names)result.Add(name,Values[name]);
            return result;
        }
    }
}

internal static class LocalContextBridge {
    internal static IDictionary<string,string> BundledHashes {
        get{return DesktopToolPins.Context;}
    }
    static void Send(System.Diagnostics.Process p,object message){
        byte[] data=System.Text.Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(message)+"\n");
        p.StandardInput.BaseStream.Write(data,0,data.Length);
        p.StandardInput.BaseStream.Flush();
    }
    static Dictionary<string,object> Request(System.Diagnostics.Process p,int id,string method,object parameters){
        Send(p,new{jsonrpc="2.0",id,method,@params=parameters});
        var parser=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=262144};
        for(int attempt=0;attempt<16;attempt++){
            string line=p.StandardOutput.ReadLine();
            if(line==null)throw new EndOfStreamException();
            var row=parser.Deserialize<Dictionary<string,object>>(line);
            if(!row.ContainsKey("id"))continue;
            if(!Object.Equals(row["id"],id)||!row.ContainsKey("result"))break;
            var result=row["result"] as Dictionary<string,object>;
            if(result==null||result.ContainsKey("isError")&&!Object.Equals(result["isError"],false))break;
            return result;
        }
        throw new InvalidDataException();
    }
    static string[] Queries(string question,string history){
        var queries=new List<string>();
        foreach(System.Text.RegularExpressions.Match token in System.Text.RegularExpressions.Regex.Matches(question,@"[\u3400-\u9fff]{2,}|[a-zA-Z0-9_]{3,}")){
            var word=token.Value;
            for(int length=Math.Min(24,word.Length);length>=2;length--){
                var hit=Enumerable.Range(0,word.Length-length+1).Select(i=>word.Substring(i,length))
                    .FirstOrDefault(x=>history.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
                if(hit!=null){queries.Add(hit);break;}
                if(word[0]<128)break;
            }
            if(queries.Count>=4)break;
        }
        return queries.Distinct().ToArray();
    }
    // Input is a bounded series of (user,assistant) pairs. Preserve questions and latest pair.
    internal static string[] Compact(string folder,IDictionary<string,string> hashes,string[] history,string question,int maxHistoryChars){
        var pinned=BundledHashes;
        if(pinned.Count!=3||hashes==null||pinned.Any(pair=>!hashes.ContainsKey(pair.Key)||
            !String.Equals(hashes[pair.Key],pair.Value,StringComparison.OrdinalIgnoreCase)))return history;
        if(history==null||history.Length<4||history.Length>32||history.Length%2!=0||history.Any(String.IsNullOrEmpty)||
           String.IsNullOrWhiteSpace(question)||question.Length>4096||maxHistoryChars<=0)return history;
        int index=1;
        for(int i=3;i<history.Length-2;i+=2)if(history[i].Length>history[index].Length)index=i;
        string original=history[index];
        if(original.Length<240||original.Length>32768||original.Contains("```"))return history;
        // A keyword excerpt cannot determine which fact a later correction supersedes.
        if(history.Concat(new[]{question}).Any(turn=>System.Text.RegularExpressions.Regex.IsMatch(turn,
            @"更正|纠正|修订|改为|改到|改成|现定|最新决定|原定|推翻|作废|以.+为准|\b(?:correction|corrected|instead|supersedes|updated decision|previously scheduled)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|
            System.Text.RegularExpressions.RegexOptions.CultureInvariant)))return history;
        var sentences=System.Text.RegularExpressions.Regex.Matches(original,@"[^\r\n。！？!?]+[。！？!?]*")
            .Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Value.Trim()).Where(v=>v.Length>0).ToArray();
        if(sentences.Length<3||sentences.Length>256)return history;
        string[] queries=Queries(question,original);
        if(queries.Length==0)return history;
        string scratch=null;
        var pins=new List<FileStream>();
        try{
            folder=Path.GetFullPath(folder);
            if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return history;
            foreach(string name in new[]{"node.exe","server.mjs","package.json"}){
                string path=Path.Combine(folder,name);
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return history;
                var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);pins.Add(stream);
                using(var sha=SHA256.Create())
                    if(!String.Equals(pinned[name],BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),StringComparison.OrdinalIgnoreCase))return history;
            }
            scratch=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"xj-context-"+Guid.NewGuid().ToString("N"))).FullName;
            var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(folder,"node.exe"),
                "--no-addons --permission --allow-worker --allow-fs-read=\""+folder+"\" --allow-fs-read=\""+scratch+"\" --allow-fs-write=\""+scratch+"\" \""+
                Path.Combine(folder,"server.mjs")+"\" --agent codex"){
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=scratch,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=System.Text.Encoding.UTF8
            };
            var env=info.EnvironmentVariables;env.Clear();
            foreach(string key in new[]{"SystemRoot","WINDIR","ComSpec"})env[key]=Environment.GetEnvironmentVariable(key);
            foreach(string key in new[]{"TEMP","TMP","HOME","USERPROFILE","APPDATA","LOCALAPPDATA"})env[key]=scratch;
            env["PATH"]=Environment.SystemDirectory;env["DO_NOT_TRACK"]="1";
            using(var p=System.Diagnostics.Process.Start(info)){
                try{
                    p.BeginErrorReadLine();
                    using(var timeout=new System.Threading.Timer(_=>{try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}},null,8000,Timeout.Infinite)){
                        var init=Request(p,1,"initialize",new{protocolVersion="2024-11-05",capabilities=new{},clientInfo=new{name="xj-desktop",version="1"}});
                        var server=(Dictionary<string,object>)init["serverInfo"];
                        if(!Object.Equals(server["name"],"context-mode"))return history;
                        Send(p,new{jsonrpc="2.0",method="notifications/initialized"});
                        string source="history"+Guid.NewGuid().ToString("N");
                        string content=String.Join("\n\n",sentences.Select((s,i)=>"## segment"+i+"\n\n"+s));
                        Request(p,2,"tools/call",new{name="ctx_index",arguments=new{source,content}});
                        var result=Request(p,3,"tools/call",new{name="ctx_search",arguments=new{source,queries}});
                        var hits=((System.Collections.IEnumerable)result["content"]).Cast<Dictionary<string,object>>().Select(r=>r["text"] as string)
                            .Where(s=>s!=null&&s.Contains(source+" #")).ToArray();
                        var keep=sentences.Where(s=>hits.Any(h=>h.Contains(s))&&queries.Any(q=>s.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
                        if(keep.Length==0)return history;
                        string excerpt="【历史回答摘录】\n"+String.Join("\n…\n",keep);
                        if(excerpt.Length>original.Length*3/4||excerpt.Length>maxHistoryChars)return history;
                        var output=(string[])history.Clone();
                        output[index]=excerpt;
                        return output;
                    }
                }finally{
                    try{p.StandardInput.Close();if(!p.WaitForExit(500)){p.Kill();p.WaitForExit(1000);}}
                    catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
            }
        }catch(Exception){return history;}
        finally{
            foreach(var stream in pins)stream.Dispose();
            if(scratch!=null)try{Directory.Delete(scratch,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}

// Read-only Freefall helper. Owner must dispose on revoke, chat change or exit.
internal sealed class FreefallWindowBridge : IDisposable {
    internal static readonly string FreefallViewSha256=DesktopToolPins.Freefall;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    readonly string exe;
    readonly object gate=new object();
    System.Diagnostics.Process running;
    bool disposed,busy,frameCancelled;
    public FreefallWindowBridge(string exePath){exe=Path.GetFullPath(exePath);}
    public static bool Matches(IntPtr hwnd,int pid,long processStartTicks){
        int current;
        if(hwnd==IntPtr.Zero||pid<=0||GetWindowThreadProcessId(hwnd,out current)==0||current!=pid)return false;
        try{using(var p=System.Diagnostics.Process.GetProcessById(pid))
            return !p.HasExited&&p.StartTime.ToUniversalTime().Ticks==processStartTicks;
        }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        return false;
    }
    public static bool Active(IntPtr hwnd,int pid,long ticks){
        return hwnd!=IntPtr.Zero&&hwnd==GetForegroundWindow()&&IsWindowVisible(hwnd)&&!IsIconic(hwnd)&&Matches(hwnd,pid,ticks);
    }
    static void Stop(System.Diagnostics.Process p){
        try{if(p!=null&&!p.HasExited)p.Kill();}
        catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint affinity);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmIsCompositionEnabled(out bool enabled);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int what,out int value,int size);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref DIB info,uint mode,out IntPtr pixels,IntPtr section,uint offset);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool GdiFlush();
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct Bounds{public int Left,Top,Right,Bottom;}
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct DIB{public int Size,Width,Height;public ushort Planes,Bits;public int Compression,Length,X,Y,Used,Important;}
    bool Printable(IntPtr hwnd,int pid,long ticks){
        bool enabled;int cloaked;uint affinity;
        lock(gate)if(disposed||frameCancelled)return false;
        return Active(hwnd,pid,ticks)&&!IsHungAppWindow(hwnd)&&DwmIsCompositionEnabled(out enabled)==0&&enabled&&
            DwmGetWindowAttribute(hwnd,14,out cloaked,4)==0&&cloaked==0&&
            GetWindowDisplayAffinity(hwnd,out affinity)&&affinity==0;
    }
    // Only a bound Freefall WGC CreateForWindow RPC failure can reach this path.
    // No desktop DC: the target itself paints to a private memory bitmap.
    System.Windows.Media.Imaging.BitmapSource RenderBoundWindow(IntPtr hwnd,int pid,long ticks){
        Bounds r;
        if(!Printable(hwnd,pid,ticks)||!GetWindowRect(hwnd,out r))return null;
        int w=r.Right-r.Left,h=r.Bottom-r.Top;
        if(w<=0||h<=0||w>8192||h>8192||(long)w*h>16777216)return null;
        var info=new DIB{Size=40,Width=w,Height=-h,Planes=1,Bits=32};
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero),bitmap=IntPtr.Zero,previous=IntPtr.Zero,pixels;
        if(dc==IntPtr.Zero)return null;
        try{
            bitmap=CreateDIBSection(dc,ref info,0,out pixels,IntPtr.Zero,0);
            if(bitmap==IntPtr.Zero||pixels==IntPtr.Zero)return null;
            previous=SelectObject(dc,bitmap);
            if(previous==IntPtr.Zero||!Printable(hwnd,pid,ticks)||!PrintWindow(hwnd,dc,2)||!GdiFlush()||!Printable(hwnd,pid,ticks))return null;
            var frame=System.Windows.Media.Imaging.BitmapSource.Create(w,h,96,96,System.Windows.Media.PixelFormats.Bgr32,null,pixels,w*h*4,w*4);
            frame.Freeze();return Printable(hwnd,pid,ticks)?frame:null;
        }finally{
            if(previous!=IntPtr.Zero)SelectObject(dc,previous);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }
    internal void CancelFrame(){lock(gate){frameCancelled=true;Stop(running);}}
    public void Dispose(){lock(gate){disposed=true;Stop(running);}}
    public async Task<System.Windows.Media.Imaging.BitmapSource> CaptureAsync(IntPtr hwnd,int pid,long processStartTicks){
        if(FreefallViewSha256==null)return null;
        lock(gate){if(disposed||busy)return null;busy=true;frameCancelled=false;}
        try{
            return await Task.Run<System.Windows.Media.Imaging.BitmapSource>(()=>{
                if(!Printable(hwnd,pid,processStartTicks))return null;
                using(var file=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var sha=SHA256.Create())
                using(var helper=new System.Diagnostics.Process()){
                    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=FreefallViewSha256)return null;
                    long time=new DateTime(processStartTicks,DateTimeKind.Utc).ToFileTimeUtc();
                    helper.StartInfo=new System.Diagnostics.ProcessStartInfo(exe,string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0} {1} {2}",hwnd.ToInt64(),pid,time)){
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                        WorkingDirectory=Path.GetDirectoryName(exe)
                    };
                    lock(gate){if(disposed||frameCancelled||!Active(hwnd,pid,processStartTicks)||!helper.Start())return null;running=helper;}
                    try{
                        var diagnostics=helper.StandardError.ReadToEndAsync();
                        using(var deadline=new System.Threading.Timer(_=>{lock(gate){if(running==helper)Stop(helper);}},null,15000,Timeout.Infinite))
                        using(var bytes=new MemoryStream()){
                            var buffer=new byte[32768];int count;
                            while((count=helper.StandardOutput.BaseStream.Read(buffer,0,buffer.Length))>0){
                                if(bytes.Length+count>16*1024*1024)return null;
                                bytes.Write(buffer,0,count);
                            }
                            if(!helper.WaitForExit(1000)||!Active(hwnd,pid,processStartTicks))return null;
                            if(helper.ExitCode==2&&bytes.Length==0&&diagnostics.Wait(500)){
                                var reason=diagnostics.Result.Trim();
                                if(reason.StartsWith("capture: window item:",StringComparison.Ordinal)&&reason.EndsWith("(0x800706BE)",StringComparison.Ordinal))
                                    return RenderBoundWindow(hwnd,pid,processStartTicks);
                            }
                            if(helper.ExitCode!=0||bytes.Length<4)return null;
                            bytes.Position=0;
                            var decoder=new System.Windows.Media.Imaging.JpegBitmapDecoder(bytes,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                            var frame=decoder.Frames[0];frame.Freeze();
                            return Printable(hwnd,pid,processStartTicks)?frame:null;
                        }
                    }finally{lock(gate){Stop(helper);running=null;}}
                }
            }).ConfigureAwait(false);
        }catch(IOException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        catch(UnauthorizedAccessException){}catch(NotSupportedException){}catch(FormatException){}catch(ArgumentException){}
        finally{lock(gate)busy=false;}
        return null;
    }
}

// Shared native feedback dialog. The host owns the session, draft and transport.
internal static class RewardFeedbackView {
    static System.Windows.Media.Brush Color(string hex) {
        return (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex);
    }
    static TextBlock Label(string text,double size,bool bold=false) {
        return new TextBlock { Text=text,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
            Foreground=Color("#15304c"),TextWrapping=TextWrapping.Wrap,LineHeight=size*1.55,
            LineStackingStrategy=LineStackingStrategy.BlockLineHeight };
    }
    static readonly ControlTemplate ButtonFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border Background='{TemplateBinding Background}' CornerRadius='9' Padding='{TemplateBinding Padding}'>
 <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
 <ControlTemplate.Triggers>
 <Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.85'/></Trigger>
 <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.55'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
    static Button ActionButton(string title,bool primary) {
        return new Button { Content=title,FontSize=primary?15:14,Template=ButtonFace,
            Background=Color(primary?"#155bbc":"#ffffff"),Foreground=Color(primary?"#ffffff":"#123456"),
            Padding=new Thickness(9,0,9,0),Height=38,HorizontalAlignment=HorizontalAlignment.Left,
            Cursor=System.Windows.Input.Cursors.Hand };
    }
    static string[] SelectScreenshots(Window owner) {
        var picker=new Microsoft.Win32.OpenFileDialog {
            Title="选择截图",Multiselect=true,CheckFileExists=true,RestoreDirectory=true,
            Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp"
        };
        return picker.ShowDialog(owner)==true?picker.FileNames:null;
    }
    static System.Windows.Media.Imaging.BitmapImage ReadPreview(string file) {
        // Decode into a bounded in-memory preview. Never register a chat source or retain an open stream.
        using(var stream=File.OpenRead(file)){
            var decoder=System.Windows.Media.Imaging.BitmapDecoder.Create(stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation,
                System.Windows.Media.Imaging.BitmapCacheOption.None);
            var frame=decoder.Frames[0];
            int width=frame.PixelWidth,height=frame.PixelHeight;
            if(width<=0||height<=0||(long)width*height>64000000)throw new InvalidDataException();
            stream.Position=0;
            var preview=new System.Windows.Media.Imaging.BitmapImage();
            preview.BeginInit();
            preview.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            preview.StreamSource=stream;
            if(width>=height)preview.DecodePixelWidth=Math.Min(width,400);
            else preview.DecodePixelHeight=Math.Min(height,400);
            preview.EndInit();
            preview.Freeze();
            return preview;
        }
    }
    public static Grid Create(Action close,Func<string,Task<string>> submit,Func<Task<string>> progress,
                              string initialProgress=null,bool compact=true) {
        return Build(close,submit,progress,initialProgress,compact,SelectScreenshots);
    }
    internal static Grid Build(Action close,Func<string,Task<string>> submit,Func<Task<string>> progress,
                              string initialProgress,bool compact,Func<Window,string[]> choose) {
        var root=new Grid { Background=Color("#70122843") };
        NameScope.SetNameScope(root,new NameScope());
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(root,System.Windows.Input.KeyboardNavigationMode.Cycle);
        var body=new StackPanel();
        var scroller=new ScrollViewer { Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        var card=new Border { Background=Color("#ffffff"),CornerRadius=new CornerRadius(16),
            Padding=new Thickness(compact?16:18),HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center,Child=scroller };
        root.Children.Add(card);
        root.SizeChanged+=(s,e)=>{
            card.Width=Math.Max(0,Math.Min(compact?336:420,root.ActualWidth*.92));
            card.MaxHeight=Math.Max(0,compact?root.ActualHeight-40:root.ActualHeight*.8);
        };
        var heading=new Grid{Height=compact?28:25};
        var dismiss=ActionButton("×",false);dismiss.Name="RewardClose";dismiss.FontSize=24;
        dismiss.Height=28;dismiss.Width=30;dismiss.Padding=new Thickness(0);dismiss.HorizontalAlignment=HorizontalAlignment.Right;
        System.Windows.Automation.AutomationProperties.SetName(dismiss,"关闭");
        var title=Label("找问题，领奖励",14,true);
        title.RenderTransform=new System.Windows.Media.TranslateTransform(0,compact?-1:-2);
        heading.Children.Add(title);heading.Children.Add(dismiss);body.Children.Add(heading);
        var reward=Label("每个核实有效的问题奖励 2 点生态权益值和 50 元抵扣券。",14);
        reward.Margin=new Thickness(0,8,0,0);body.Children.Add(reward);
        const string limit="每单最多抵 50%（上限 ¥50）", expiry="有效期 30 天 · 限用 1 次";
        var terms=Label(limit+" · "+expiry,12);
        terms.Foreground=Color("#49617f");terms.LineHeight=compact?17:15;
        terms.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        double fullWidth=terms.DesiredSize.Width;
        terms.SizeChanged+=(s,e)=>{
            if(!e.WidthChanged||e.NewSize.Width<=0)return;
            terms.Text=limit+(e.NewSize.Width<fullWidth?"\n":" · ")+expiry;
        };
        body.Children.Add(terms);
        body.Children.Add(Label("问题描述",14));
        var input=new TextBox {Name="RewardDescription",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalContentAlignment=VerticalAlignment.Top,
            MaxLength=4000,FontSize=14,Padding=new Thickness(7),BorderThickness=new Thickness(0),Background=System.Windows.Media.Brushes.Transparent,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Foreground=Color("#15304c")};
        System.Windows.Automation.AutomationProperties.SetName(input,"问题描述");
        var hint=Label("在哪个页面，做了什么，出现了什么问题？",13);
        hint.Margin=new Thickness(8,compact?9:5,8,7);hint.Foreground=Color("#65788c");hint.IsHitTestVisible=false;
        // Paint the focus outline over the existing frame without moving the text or the caret.
        var focusRing=new Border{IsHitTestVisible=false,Margin=new Thickness(-1),CornerRadius=new CornerRadius(8),
            BorderThickness=new Thickness(2),BorderBrush=Color("#101010"),Visibility=Visibility.Collapsed};
        input.IsKeyboardFocusWithinChanged+=(s,e)=>focusRing.Visibility=input.IsKeyboardFocusWithin?Visibility.Visible:Visibility.Collapsed;
        var entry=new Grid{Children={input,hint,focusRing}};
        input.TextChanged+=(s,e)=>hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        body.Children.Add(new Border { Child=entry,Height=compact?105:78,CornerRadius=new CornerRadius(8),
            BorderBrush=Color("#d1def3"),BorderThickness=new Thickness(1),Margin=new Thickness(0,compact?5:7,0,14) });
        body.Children.Add(Label("添加截图（选填）",14));
        var pickerRow=new DockPanel();
        var pick=ActionButton("选择文件",false);
        pick.Name="RewardChoose";pick.FontSize=13;pick.Height=25;pick.Width=72;
        pick.Background=Color("#efefef");pick.Foreground=Color("#000000");
        pick.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border BorderThickness='1' BorderBrush='#767676' CornerRadius='2' Background='{TemplateBinding Background}'>
  <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#e3e3e3'/></Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='Background' Value='#dceaff'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
        DockPanel.SetDock(pick,Dock.Left);pickerRow.Children.Add(pick);
        var picked=Label("未选择文件",13);picked.Name="RewardFiles";
        picked.TextTrimming=TextTrimming.CharacterEllipsis;picked.TextWrapping=TextWrapping.NoWrap;
        picked.Margin=new Thickness(4,0,0,0);picked.VerticalAlignment=VerticalAlignment.Center;
        pickerRow.Children.Add(picked);
        body.Children.Add(new Border { Child=pickerRow,MinHeight=compact?43:41,Padding=new Thickness(8,0,8,0),
            CornerRadius=new CornerRadius(8),BorderBrush=Color("#d1def3"),BorderThickness=new Thickness(1),
            Margin=new Thickness(0,5,0,14) });
        var fileNote=Label("",13);fileNote.Visibility=Visibility.Collapsed;
        fileNote.Margin=new Thickness(0,0,0,6);
        body.Children.Add(fileNote);
        var previews=new StackPanel();previews.Name="RewardPreviews";body.Children.Add(previews);
        var send=ActionButton("提交问题",true);send.Name="RewardSubmit";send.IsEnabled=submit!=null;
        if(compact)send.Height=41;
        body.Children.Add(send);
        var line=new Grid{Margin=compact?new Thickness(0,0,0,9):new Thickness(0,15,0,15)};
        line.Children.Add(Label("处理进度",16,true));
        var refresh=ActionButton("刷新进度",false);refresh.Height=25;refresh.HorizontalAlignment=HorizontalAlignment.Right;
        if(progress!=null)line.Children.Add(refresh);
        body.Children.Add(line);
        var status=Label(initialProgress??(submit==null?"反馈服务暂不可用":"暂无记录"),14);status.Name="RewardStatus";
        status.Margin=new Thickness(0,0,0,2);
        body.Children.Add(status);
        foreach(FrameworkElement element in new FrameworkElement[]{dismiss,input,send,status,pick,picked,previews})root.RegisterName(element.Name,element);
        dismiss.Click+=(s,e)=>close();
        root.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;close();}};
        root.Loaded+=(s,e)=>dismiss.Focus();
        bool busy=false;
        bool choosing=false;
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Action<string> updateFiles=error=>{
            int count=previews.Children.Count;
            picked.Text=count==0?"未选择文件":count==1?
                (string)((FrameworkElement)previews.Children[0]).Tag:"已选择 "+count+" 张截图";
            fileNote.Text=error+(count==0?"":"截图仅在本地预览，关闭后清除。移除全部截图后可提交文字。");
            fileNote.Visibility=fileNote.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
            send.IsEnabled=!busy&&!choosing&&count==0&&submit!=null;
        };
        root.Unloaded+=(s,e)=>{paths.Clear();previews.Children.Clear();picked.Text="未选择文件";};
        pick.Click+=async(s,e)=>{
            if(busy||choosing||!root.IsLoaded)return;
            choosing=true;pick.IsEnabled=send.IsEnabled=false;
            string error="";
            try{
                var files=choose(Window.GetWindow(root));
                if(files==null||!root.IsLoaded)return;
                foreach(var file in files){
                    if(!root.IsLoaded)return;
                    if(String.IsNullOrWhiteSpace(file)||paths.Contains(file))continue;
                    System.Windows.Media.Imaging.BitmapImage preview;
                    try{preview=await Task.Run(()=>ReadPreview(file));}
                    catch(Exception){error="部分图片无法读取，请重新选择。";continue;}
                    if(!root.IsLoaded)return;
                    string filename=Path.GetFileName(file);
                    var lineItem=new DockPanel{Tag=filename,Margin=new Thickness(0,2,0,8)};
                    var remove=ActionButton("移除",false);
                    System.Windows.Automation.AutomationProperties.SetName(remove,"移除 "+filename);
                    DockPanel.SetDock(remove,Dock.Right);lineItem.Children.Add(remove);
                    var thumbnail=new Image{Source=preview,Width=78,Height=56,Stretch=System.Windows.Media.Stretch.Uniform};
                    System.Windows.Automation.AutomationProperties.SetName(thumbnail,filename);
                    DockPanel.SetDock(thumbnail,Dock.Left);lineItem.Children.Add(thumbnail);
                    var caption=Label(filename,13);caption.Margin=new Thickness(6,0,0,0);
                    caption.VerticalAlignment=VerticalAlignment.Center;lineItem.Children.Add(caption);
                    paths.Add(file);previews.Children.Add(lineItem);
                    remove.Click+=(o,args)=>{
                        thumbnail.Source=null;paths.Remove(file);previews.Children.Remove(lineItem);
                        updateFiles("");pick.Focus();
                    };
                }
            }catch(Exception){error="无法打开图片选择器，请重试。";}
            finally{
                choosing=false;pick.IsEnabled=!busy;
                if(root.IsLoaded)updateFiles(error);
            }
        };
        Func<bool,Task> request=async post=>{
            if(choosing||(post&&paths.Count!=0))return;
            if(busy||!root.IsLoaded||(post?submit==null:progress==null))return;
            string text=input.Text.Trim();
            if(post&&text.Length==0){status.Text="请填写问题描述。";input.Focus();return;}
            busy=true;pick.IsEnabled=send.IsEnabled=refresh.IsEnabled=false;
            try{
                string result=post?await submit(text):await progress();
                if(!root.IsLoaded)return;
                status.Text=result??"进度待核实。";
                if(post&&result!=null&&input.Text.Trim()==text)input.Clear();
            }catch{
                if(root.IsLoaded)status.Text=post?"提交未确认，请先核对进度。":"进度暂时无法刷新。";
            }finally{busy=false;pick.IsEnabled=true;send.IsEnabled=submit!=null&&paths.Count==0;refresh.IsEnabled=progress!=null;}
        };
        send.Click+=async(s,e)=>await request(true);
        refresh.Click+=async(s,e)=>await request(false);
        return root;
    }
}

// A Windows activation request only. The external app owns the account, consent and task.
internal static class DesktopSkydive {
    internal const string Family="OpenAI.Codex_2p2nqsd0c76g0";
    const string Publisher="CN=50BDFD77-8903-4850-9FFE-6E8522F64D5B";
    internal const string Download="https://apps.microsoft.com/detail/9PLM9XGG6VKS";
    internal enum Availability { Missing, Update, Ready, Unverified }
    const int More=122,Store=3;

    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint chars,IntPtr buffer);
    [System.Runtime.InteropServices.DllImport("kernelbase.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
    static extern int GetStagedPackageOrigin(string package,out int origin);
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string package,ref uint chars,System.Text.StringBuilder path);

    [System.Runtime.InteropServices.ComImport,System.Runtime.InteropServices.Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),
     System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    interface Activation {
        [System.Runtime.InteropServices.PreserveSig]
        int ActivateApplication([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]string app,
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]string args,
            uint options,out uint pid);
    }
    internal static Availability InspectManifest(Stream xml, int origin){
        if(origin!=Store)return Availability.Unverified;
        var doc=new System.Xml.XmlDocument{XmlResolver=null};
        using(var reader=System.Xml.XmlReader.Create(xml,new System.Xml.XmlReaderSettings{
            XmlResolver=null,DtdProcessing=System.Xml.DtdProcessing.Prohibit,MaxCharactersInDocument=2097152
        }))doc.Load(reader);
        var identity=doc.SelectSingleNode("/*[local-name()='Package']/*[local-name()='Identity']") as System.Xml.XmlElement;
        if(identity==null||identity.GetAttribute("Name")!="OpenAI.Codex"||
           identity.GetAttribute("Publisher")!=Publisher)return Availability.Unverified;
        var apps=doc.SelectNodes("/*[local-name()='Package']/*[local-name()='Applications']/*[local-name()='Application' and @Id='Skydive']");
        if(apps.Count==0)return Availability.Update;
        if(apps.Count!=1)return Availability.Unverified;
        var app=(System.Xml.XmlElement)apps[0];
        if(app.GetAttribute("EntryPoint")!="Windows.FullTrustApplication"||
           app.GetAttribute("Executable").Replace('\\','/')!="app/ChatGPT.exe"||
           app.GetAttribute("Parameters","http://schemas.microsoft.com/appx/manifest/uap/windows10/10")!="--open-skydive")
            return Availability.Unverified;
        return Availability.Ready;
    }
    internal static Availability Probe(){
        IntPtr names=IntPtr.Zero,buffer=IntPtr.Zero;
        try {
            uint count=0,chars=0;
            int result=GetPackagesByPackageFamily(Family,ref count,names,ref chars,buffer);
            if(result==0&&count==0)return Availability.Missing;
            if(result!=More||count==0||count>64||chars==0||chars>65536)return Availability.Unverified;
            names=System.Runtime.InteropServices.Marshal.AllocHGlobal(checked((int)count*IntPtr.Size));
            buffer=System.Runtime.InteropServices.Marshal.AllocHGlobal(checked((int)chars*2));
            if(GetPackagesByPackageFamily(Family,ref count,names,ref chars,buffer)!=0)return Availability.Unverified;
            Availability? resolved=null;
            for(int i=0;i<count;i++){
                var package=System.Runtime.InteropServices.Marshal.PtrToStringUni(
                    System.Runtime.InteropServices.Marshal.ReadIntPtr(names,i*IntPtr.Size));
                // Package full names have five fields. Ignore resource packs.
                var parts=package.Split('_');
                if(parts.Length!=5||parts[0]!="OpenAI.Codex"||parts[4]!="2p2nqsd0c76g0")return Availability.Unverified;
                if(parts[3].Length!=0)continue;
                int origin;
                if(resolved.HasValue||GetStagedPackageOrigin(package,out origin)!=0||origin!=Store)
                    return Availability.Unverified;
                uint length=0;
                if(GetPackagePathByFullName(package,ref length,null)!=More||length<2||length>32768)return Availability.Unverified;
                var dir=new System.Text.StringBuilder((int)length);
                if(GetPackagePathByFullName(package,ref length,dir)!=0)return Availability.Unverified;
                using(var source=File.OpenRead(Path.Combine(dir.ToString(),"AppxManifest.xml")))
                    resolved=InspectManifest(source,origin);
                if(resolved==Availability.Ready&&!File.Exists(Path.Combine(dir.ToString(),"app","ChatGPT.exe")))
                    return Availability.Unverified;
            }
            return resolved??Availability.Missing;
        }catch(Exception){return Availability.Unverified;}
        finally{
            if(names!=IntPtr.Zero)System.Runtime.InteropServices.Marshal.FreeHGlobal(names);
            if(buffer!=IntPtr.Zero)System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
        }
    }
    static bool Activate(string app){
        object manager=null;
        try{
            manager=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"),true));
            uint pid;
            return ((Activation)manager).ActivateApplication(app,null,2,out pid)>=0;
        }finally{if(manager!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(manager);}
    }
    internal static bool Open(Availability seen,Func<bool> current,Func<Availability> probe,Func<string,bool> activate){
        return seen==Availability.Ready&&current()&&probe()==seen&&current()&&activate(Family+"!Skydive");
    }
    static System.Windows.Media.Brush Color(string s){
        return (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(s);
    }
    // The external application owns screen sharing and its stop control.
    internal static void Show(Window owner,Func<bool> authorized,bool traditional,Action<Window> track=null,Action computerUse=null){
        if(!owner.IsVisible||!authorized())return;
        Func<string,string,string> tr=(cn,tw)=>traditional?tw:cn;
        var win=new Window{Owner=owner,Title=tr("看屏协助","看屏協助"),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            AllowsTransparency=true,Background=System.Windows.Media.Brushes.Transparent,
            Width=Math.Min(440,owner.ActualWidth*.94),SizeToContent=SizeToContent.Height};
        var body=new StackPanel{Margin=new Thickness(20,20,20,24)};
        var title=new TextBlock{Text=win.Title,FontSize=17,FontWeight=FontWeights.Bold,Foreground=Color("#18324F"),
            Margin=new Thickness(0,0,0,16)};
        body.Children.Add(title);
        var style=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='6' Padding='{TemplateBinding Padding}'>
  <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.85'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.55'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
        Func<string,bool,Button> btn=(text,primary)=>new Button{Content=text,Template=style,Height=32,FontSize=14,
            Margin=primary?new Thickness(0,0,4,0):new Thickness(4,0,0,0),Padding=new Thickness(6,0,6,0),
            Foreground=Color(primary?"#FFFFFF":"#18324F"),Background=Color(primary?"#1356B5":"#FFFFFF"),
            BorderBrush=Color(primary?"#1356B5":"#B9CCE3"),Cursor=System.Windows.Input.Cursors.Hand};
        var externalHelp=tr("仅打开 Skydive 需要支持它的 ChatGPT 桌面应用。","僅開啟 Skydive 需要支援它的 ChatGPT 桌面應用程式。");
        var help=computerUse==null?externalHelp:
            tr("内置看屏协助可独立使用。先选择要共享的窗口，再授权操作。","內建看屏協助可獨立使用。先選擇要共享的視窗，再授權操作。")+"\n"+externalHelp;
        var status=new TextBlock{Text=help,TextWrapping=TextWrapping.Wrap,Foreground=Color("#18324F"),
            Margin=new Thickness(0,0,0,12)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        body.Children.Add(status);
        var start=btn(tr("打开 Skydive","開啟 Skydive"),true);
        start.ToolTip=externalHelp;
        System.Windows.Automation.AutomationProperties.SetHelpText(start,externalHelp);
        bool useBuiltIn=false;
        if(computerUse==null)body.Children.Add(start);
        else{
            var choices=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=2};
            choices.Children.Add(start);
            var local=btn(tr("内置看屏协助","內建看屏協助"),false);
            local.Click+=(s,e)=>{
                if(!authorized())return;
                useBuiltIn=true;
                win.Close();
            };
            choices.Children.Add(local);
            body.Children.Add(choices);
        }
        var close=btn("×",false);
        close.Width=32;close.Padding=new Thickness(0);close.BorderBrush=System.Windows.Media.Brushes.Transparent;
        close.VerticalAlignment=VerticalAlignment.Top;close.HorizontalAlignment=HorizontalAlignment.Right;
        close.Margin=new Thickness(0,7,8,0);
        System.Windows.Automation.AutomationProperties.SetName(close,tr("关闭","關閉"));
        close.Click+=(s,e)=>win.Close();
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;win.Close();}};
        var grid=new Grid();grid.Children.Add(body);grid.Children.Add(close);
        win.Content=new Border{Child=grid,Background=Color("#FFFFFF"),BorderBrush=Color("#C6D7E9"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10)};
        bool opening=false;
        Func<bool> current=()=>owner.IsVisible&&win.IsVisible&&authorized();
        start.Click+=(s,e)=>{
            if(opening||!current())return;
            opening=true;
            try{
                var seen=Probe();
                if(!current())return;
                if(seen==Availability.Missing||seen==Availability.Update){
                    status.Text=tr("请在 Microsoft Store 安装或更新 ChatGPT 桌面应用，再回来打开 Skydive。","請在 Microsoft Store 安裝或更新 ChatGPT 桌面應用程式，再回來開啟 Skydive。");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Download){UseShellExecute=true});
                    return;
                }
                if(seen==Availability.Unverified){
                    status.Text=tr("无法核实已安装的 Skydive。","無法核實已安裝的 Skydive。");
                    return;
                }
                if(Open(seen,current,Probe,Activate)){win.Close();return;}
            }catch(Exception){}
            finally{opening=false;}
            status.Text=tr("未能打开 Skydive。","未能開啟 Skydive。");
        };
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
        timer.Tick+=(s,e)=>{if(win.IsVisible&&!authorized())win.Close();};
        timer.Start();
        try{
            if(track!=null)track(win);
            win.ShowDialog();
        }finally{
            timer.Stop();
            if(track!=null)track(null);
        }
        if(useBuiltIn&&owner.IsVisible&&authorized())computerUse();
    }
}
