using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage.Streams;

partial class Workspace {
    async Task OpenSharedKnowledgePreview(Window parent,Func<bool> current){
        var viewer=new SharedKnowledgeViewer(this,current);
        await viewer.Open(parent);
    }

    sealed class SharedKnowledgeViewer {
        const int MaxBytes=15*1024*1024, Block=45000;
        readonly Workspace host;
        readonly Func<bool> current;
        Reply library;

        internal SharedKnowledgeViewer(Workspace host,Func<bool> current){
            this.host=host;this.current=current;
        }

        sealed class Document {
            public string id {get;set;}
            public string filename {get;set;}
            public string name {get;set;}
            public string kind {get;set;}
            public int size {get;set;}
        }
        sealed class Reply {
            public string org {get;set;}
            public string member {get;set;}
            public long? revision {get;set;}
            public Document[] docs {get;set;}
            public string data {get;set;}
            public int size {get;set;}
            public int offset {get;set;}
        }
        async Task<Reply> Request(object body){
            if(!current())throw new OperationCanceledException();
            var response=await host.enterprise.SendWorkforce<Reply>(body);
            if(!current())throw new OperationCanceledException();
            if(response==null||host.account==null||response.org!=host.account.org||response.member!=host.account.id)
                throw new UnauthorizedAccessException();
            return response;
        }

        internal async Task Open(Window owner){
            library=await Request(new{action="knowledge_list"});
            if(!library.revision.HasValue||library.docs==null)throw new InvalidDataException();
            var pane=new DockPanel{Margin=new Thickness(22)};
            var dialog=Dialog(owner,"原企业共享资料",pane,760);
            Add(pane,EnterpriseLabel("原企业共享资料 · 仅供查看，不能用作本机岗位引用。",BodySize,true),Dock.Top);
            var query=new TextBox{Margin=new Thickness(0,10,0,5),MinHeight=32};
            System.Windows.Automation.AutomationProperties.SetName(query,"搜索原企业共享资料");
            Add(pane,query,Dock.Top);
            Add(pane,Btn("关闭",dialog.Close),Dock.Bottom);
            var rows=new StackPanel();
            pane.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            Action draw=()=>{
                rows.Children.Clear();
                foreach(var doc in library.docs.Where(d=>d!=null&&!String.IsNullOrEmpty(d.id)&&!String.IsNullOrEmpty(d.filename)&&
                    (d.filename.IndexOf(query.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0||
                    (d.name??"").IndexOf(query.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0))){
                    var row=new DockPanel{Margin=new Thickness(0,6,0,6)};
                    Add(row,Btn(Archive(Extension(doc))?"详情":"预览",()=>Preview(dialog,doc)),Dock.Right);
                    var label=EnterpriseLabel(doc.name+" · "+doc.filename+" · "+doc.kind+" · "+SizeText(doc));
                    label.TextWrapping=TextWrapping.Wrap;row.Children.Add(label);rows.Children.Add(row);
                }
                if(rows.Children.Count==0)rows.Children.Add(EnterpriseLabel("没有匹配的共享资料。"));
            };
            query.TextChanged+=(s,e)=>draw();
            draw();
            if(current())dialog.ShowDialog();
        }

        Window Dialog(Window owner,string title,DockPanel content,int width){
            return new Window{Owner=owner,Title=title,Width=Math.Min(width,SystemParameters.WorkArea.Width*.94),
                Height=Math.Min(680,SystemParameters.WorkArea.Height*.88),WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Content=content,FontFamily=NativeTypeface,FontSize=BodySize,Background=Brushes.White,ShowInTaskbar=false,
                Language=host.Language,FlowDirection=host.FlowDirection};
        }

        static string Extension(Document d){return Path.GetExtension(d.filename).TrimStart('.').ToUpperInvariant();}
        static bool Archive(string ext){return "|ZIP|RAR|7Z|TAR|GZ|BZ2|XZ|TGZ|ZST|".Contains("|"+ext+"|");}
        static bool Photo(string ext){return "|PNG|JPG|JPEG|GIF|WEBP|BMP|".Contains("|"+ext+"|");}
        static string SizeText(Document d){
            return d.size>=1048576?(d.size/1048576d).ToString("0.00")+" MB":Math.Ceiling(d.size/1024d)+" KB";
        }

        async Task<byte[]> ReadPreview(Document doc,Window window,int length){
            var bytes=new byte[length];
            for(int pos=0;pos<length;){
                if(!window.IsVisible)throw new OperationCanceledException();
                var reply=await Request(new{action="knowledge_preview",doc.id,library.revision,offset=pos});
                var chunk=Convert.FromBase64String(reply.data);
                if(chunk.Length==0||chunk.Length>Block||reply.size!=doc.size||reply.offset!=pos+chunk.Length||
                    reply.offset>doc.size)throw new InvalidDataException();
                System.Buffer.BlockCopy(chunk,0,bytes,pos,Math.Min(length-pos,chunk.Length));
                pos=reply.offset;
            }
            return bytes;
        }

        void Preview(Window owner,Document doc){
            if(!current())return;
            var pane=new DockPanel{Margin=new Thickness(20)};
            var dialog=Dialog(owner,doc.name,pane,840);
            var header=new DockPanel();
            Add(header,Btn("关闭",dialog.Close),Dock.Right);
            header.Children.Add(EnterpriseLabel(doc.name+(doc.filename==doc.name?"":"\n"+doc.filename),BodySize,true));
            Add(pane,header,Dock.Top);
            var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            Add(pane,bar,Dock.Bottom);
            var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Ink("#F3F7FD"),Padding=new Thickness(10)};
            pane.Children.Add(scroll);
            dialog.Loaded+=async(s,e)=>{
                try{
                    var ext=Extension(doc);
                    bool text=ext=="TXT"||ext=="CSV"||ext=="MD";
                    if(Archive(ext)){
                        scroll.Content=EnterpriseLabel(doc.filename+" · "+ext+" 压缩包 · "+SizeText(doc)+"。仅显示文件信息，未解压。");
                        return;
                    }
                    if(!text&&!Photo(ext)&&ext!="PDF"){
                        scroll.Content=EnterpriseLabel("此格式暂不支持正文预览。可选择 PDF、图片或文本文件。");
                        return;
                    }
                    if(doc.size<1||doc.size>MaxBytes)throw new InvalidDataException();
                    scroll.Content=EnterpriseLabel("正在读取资料…");
                    var bytes=await ReadPreview(doc,dialog,text?Math.Min(1048576,doc.size):doc.size);
                    if(!current()||!dialog.IsVisible)return;
                    if(text){
                        var label=EnterpriseLabel(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF')+(doc.size>bytes.Length?"\n仅预览前 1 MB":""));
                        label.TextWrapping=TextWrapping.Wrap;
                        scroll.Content=label;
                    }else if(ext=="PDF")await ShowPdf(dialog,scroll,bar,bytes);
                    else scroll.Content=new Image{Source=BrandBitmap(bytes,1024),Stretch=Stretch.Uniform};
                }catch(UnauthorizedAccessException){dialog.Close();owner.Close();host.ShowAccountNotice("权限已变化，请重新读取。");}
                catch(OperationCanceledException){if(dialog.IsVisible)dialog.Close();}
                catch(Exception){scroll.Content=EnterpriseLabel("无法读取资料，请重新选择文件或刷新知识库。");}
            };
            dialog.ShowDialog();
        }

        // Adapt the inbox Windows Runtime contracts without an SDK or a temporary plaintext file.
        static Task<T> Complete<T>(IAsyncOperation<T> op){
            var task=new TaskCompletionSource<T>();
            op.Completed=(a,status)=>{try{task.SetResult(a.GetResults());}catch(Exception ex){task.SetException(ex);}};
            return task.Task;
        }
        static Task Complete(IAsyncAction op){
            var task=new TaskCompletionSource<bool>();
            op.Completed=(a,status)=>{try{a.GetResults();task.SetResult(true);}catch(Exception ex){task.SetException(ex);}};
            return task.Task;
        }
        async Task ShowPdf(Window dialog,ScrollViewer scroll,StackPanel bar,byte[] bytes){
            var source=new InMemoryRandomAccessStream();
            dialog.Closed+=(s,e)=>source.Dispose();
            using(var writer=new DataWriter(source)){
                writer.WriteBytes(bytes);
                await Complete(writer.StoreAsync());
                writer.DetachStream();
            }
            source.Seek(0);
            var pdf=await Complete(PdfDocument.LoadFromStreamAsync(source));
            if(!dialog.IsVisible||!current())return;
            uint index=0;
            var label=EnterpriseLabel("");
            Button back=null,next=null;
            Func<Task> draw=async()=>{
                bar.IsEnabled=false;
                try{
                    using(var page=pdf.GetPage(index))
                    using(var sink=new InMemoryRandomAccessStream()){
                        var settings=new PdfPageRenderOptions{DestinationWidth=960};
                        await Complete(page.RenderToStreamAsync(sink,settings));
                        sink.Seek(0);
                        using(var reader=new DataReader(sink)){
                            var frame=new byte[sink.Size];
                            await Complete(reader.LoadAsync((uint)sink.Size));
                            reader.ReadBytes(frame);
                            if(!dialog.IsVisible||!current())return;
                            scroll.Content=new Image{Source=BrandBitmap(frame,960),Stretch=Stretch.Uniform};
                            scroll.ScrollToTop();
                        }
                    }
                }catch(Exception){scroll.Content=EnterpriseLabel("此页无法预览。");}
                finally{
                    back.IsEnabled=index>0;
                    next.IsEnabled=index+1<pdf.PageCount;
                    label.Text=(index+1)+" / "+pdf.PageCount;
                    bar.IsEnabled=true;
                }
            };
            back=Btn("上一页",async()=>{if(index>0){index--;await draw();}});
            next=Btn("下一页",async()=>{if(index+1<pdf.PageCount){index++;await draw();}});
            bar.Children.Add(back);bar.Children.Add(label);bar.Children.Add(next);
            await draw();
        }
    }
}
