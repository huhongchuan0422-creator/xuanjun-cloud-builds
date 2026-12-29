using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;

// Local Xuanjun OCR Gateway models, read only through private process pipes.
internal static class BusinessOcr {
    internal static string Registration(string raw,string region){
        var options=System.Text.RegularExpressions.RegexOptions.IgnoreCase;
        if(!System.Text.RegularExpressions.Regex.IsMatch(region,"^[A-Z]{2}$"))return null;
        var found=new System.Collections.Generic.HashSet<string>();
        foreach(var line in raw.Normalize(NormalizationForm.FormKC).ToUpperInvariant().Split('\n')){
            var clean=System.Text.RegularExpressions.Regex.Replace(line.Trim(),@"\s+"," ");
            if(region=="CN"){
                var compact=clean.Replace(" ","");
                foreach(System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(compact,@"(?<![A-Z0-9])[0-9ABCDEFGHJKLMNPQRTUWXY]{18}(?![A-Z0-9])"))
                    found.Add(match.Value);
            }else{
                var m=System.Text.RegularExpressions.Regex.Match(clean,@"(?:REGISTRATION|COMPANY|BUSINESS|LICENSE|REGISTER|REG)\s*(?:NO\.?|NUMBER|ID|#)\s*[:#-]?\s*([A-Z0-9./-]{3,64})\b",options);
                if(m.Success)found.Add(m.Groups[1].Value);
            }
        }
        if(found.Count==1)foreach(var value in found)return value;
        return null;
    }
    static Process child;
    static readonly object sync=new object();
    static BusinessOcr(){
        AppDomain.CurrentDomain.ProcessExit+=(s,e)=>Stop();
        if(System.Windows.Application.Current!=null)
            System.Windows.Application.Current.Exit+=(s,e)=>Stop();
    }
    internal static void Stop(){
        var process=System.Threading.Interlocked.Exchange(ref child,null);
        if(process==null)return;
        try{
            process.StandardInput.Close();
            if(process.WaitForExit(3000))process.Dispose();
        }catch(InvalidOperationException){}catch(IOException){}
    }
    static string Query(byte[] bytes){
        lock(sync){
            try{
                if(bytes.Length>8388608)throw new InvalidDataException();
                if(child==null||child.HasExited){
                    if(child!=null)child.Dispose();
                    var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"XuanjunOcr.exe");
                    var start=new ProcessStartInfo(path){
                        WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,
                        UseShellExecute=false,CreateNoWindow=true,
                        RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
                    };
                    child=Process.Start(start);
                    child.ErrorDataReceived+=(s,e)=>{};
                    child.BeginErrorReadLine();
                }
                if(bytes.Length==0)return "";
                var send=new BinaryWriter(child.StandardInput.BaseStream);
                var receive=new BinaryReader(child.StandardOutput.BaseStream);
                send.Write(bytes.Length);send.Write(bytes);send.Flush();
                int count=receive.ReadInt32();
                if(count<=0||count>131072)throw new InvalidDataException();
                var result=receive.ReadBytes(count);
                if(result.Length!=count)throw new EndOfStreamException();
                return Encoding.UTF8.GetString(result);
            }catch{
                if(child!=null){
                    try{child.StandardInput.Close();}catch{}
                    child.Dispose();child=null;
                }
                throw;
            }finally{Array.Clear(bytes,0,bytes.Length);}
        }
    }
    internal static void Prepare(){
        Task.Run(()=>{try{Query(new byte[0]);}catch{}});
    }
    internal static async Task<string> Recognize(byte[] bytes){
        var read=Task.Run(()=>Query(bytes));
        if(await Task.WhenAny(read,Task.Delay(60000))!=read)throw new TimeoutException();
        return await read;
    }
}
