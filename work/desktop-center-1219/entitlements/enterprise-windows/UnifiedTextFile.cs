using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using FILETIME=System.Runtime.InteropServices.ComTypes.FILETIME;
using System.Text;
using Microsoft.Win32.SafeHandles;

// The caller supplies the full path returned by the user's OpenFileDialog.
internal sealed class UnifiedTextFile {
    readonly string path;
    readonly Encoding encoding;
    byte[] version;
    Stamp stamp;
    string original;
    internal string Name { get { return Path.GetFileName(path); } }
    internal string Text { get; private set; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Stamp {
        internal FileAttributes Attributes;
        internal FILETIME Created,Accessed,Written;
        internal uint Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        internal bool SameFile(Stamp other){
            return Volume==other.Volume&&IndexHigh==other.IndexHigh&&IndexLow==other.IndexLow&&
                Written.dwHighDateTime==other.Written.dwHighDateTime&&Written.dwLowDateTime==other.Written.dwLowDateTime;
        }
    }

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,FileShare share,
        IntPtr security,FileMode mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle handle,out Stamp value);

    // Offline, RECALL_ON_OPEN, PINNED, UNPINNED and RECALL_ON_DATA_ACCESS.
    const FileAttributes CloudOrLink=FileAttributes.Offline|FileAttributes.ReparsePoint|
        (FileAttributes)(0x40000|0x80000|0x100000|0x400000);

    static void CheckLocal(string file){
        if(String.IsNullOrEmpty(file)||file.Length<4||file[1]!=':'||file[2]!='\\'||file.IndexOf(':',2)>=0||
           !String.Equals(Path.GetFullPath(file),file,StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("请选择本机文件。");
        string ext=Path.GetExtension(file);
        if(!String.Equals(ext,".txt",StringComparison.OrdinalIgnoreCase)&&!String.Equals(ext,".md",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请选择 TXT 或 MD 文本。");
        var drive=new DriveInfo(file.Substring(0,3));
        if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)
            throw new UnauthorizedAccessException("请选择本机磁盘上的文本。");
        foreach(string key in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"}){
            string cloud=Environment.GetEnvironmentVariable(key);
            if(!String.IsNullOrEmpty(cloud)&&file.StartsWith(cloud.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("请选择同步目录以外的本机文件。");
        }
        // Inspect parent metadata from the root down before touching the file.
        for(int i=2;i>=0;i=file.IndexOf('\\',i+1)){
            string parent=file.Substring(0,i==2?3:i);
            if((File.GetAttributes(parent)&CloudOrLink)!=0)
                throw new UnauthorizedAccessException("请选择本机普通目录。");
        }
        if((File.GetAttributes(file)&(CloudOrLink|FileAttributes.Directory|FileAttributes.ReadOnly|FileAttributes.Device))!=0)
            throw new UnauthorizedAccessException("请选择可编辑的本机普通文本。");
    }

    internal static FileStream OpenLocal(string file,out Stamp info){
        // Do not follow a replacement link or recall offline data when opening the final component.
        const uint openReparsePoint=0x00200000,openNoRecall=0x00100000;
        var handle=CreateFile(file,0x80000000,FileShare.Read|FileShare.Delete,
            IntPtr.Zero,FileMode.Open,openReparsePoint|openNoRecall,IntPtr.Zero);
        try{
            if(handle.IsInvalid||!GetFileInformationByHandle(handle,out info))
                throw new IOException("文件无法读取，请核对占用情况和权限。");
            if((info.Attributes&(CloudOrLink|FileAttributes.Directory|FileAttributes.ReadOnly|FileAttributes.Device))!=0)
                throw new UnauthorizedAccessException("请选择可编辑的本机普通文本。");
            return new FileStream(handle,FileAccess.Read);
        }catch{handle.Dispose();throw;}
    }

    static byte[] Read(FileStream input){
        if(input.Length>Int32.MaxValue)throw new IOException("文本过大，无法完整读取。");
        var bytes=new byte[(int)input.Length];
        for(int at=0;at<bytes.Length;){
            int n=input.Read(bytes,at,bytes.Length-at);
            if(n==0)throw new EndOfStreamException();
            at+=n;
        }
        return bytes;
    }

    static string Normalize(string text){return text.Replace("\r\n","\n").Replace('\r','\n');}
    UnifiedTextFile(string file,byte[] data,Stamp info){
        path=file;version=data;stamp=info;
        if(data.Length>=2&&data[0]==0xff&&data[1]==0xfe)encoding=new UnicodeEncoding(false,true,true);
        else if(data.Length>=2&&data[0]==0xfe&&data[1]==0xff)encoding=new UnicodeEncoding(true,true,true);
        else encoding=new UTF8Encoding(data.Length>=3&&data[0]==0xef&&data[1]==0xbb&&data[2]==0xbf,true);
        int skip=encoding.GetPreamble().Length;
        try{original=encoding.GetString(data,skip,data.Length-skip);}
        catch(DecoderFallbackException){throw new InvalidDataException("文件须为 UTF-8 或带 BOM 的 UTF-16 文本。");}
        if(original.IndexOf('\0')>=0)throw new InvalidDataException("所选文件不是普通文本。");
        Text=Normalize(original);
    }
    internal static UnifiedTextFile Open(string path){
        CheckLocal(path);
        Stamp info;
        using(var stream=OpenLocal(path,out info))return new UnifiedTextFile(path,Read(stream),info);
    }

    internal string CheckedDigest(){
        CheckLocal(path);
        Stamp now;
        using(var stream=OpenLocal(path,out now)){
            if(!stamp.SameFile(now)||stream.Length!=version.Length||!Read(stream).SequenceEqual(version))
                throw new IOException("文件已变化，请重新打开。");
            stream.Position=0;
            return FileTransfer.Hash(stream);
        }
    }
    internal long ByteLength {get{return version.LongLength;}}
    internal void BindOffer(string room,string id,string digest){
        if(CheckedDigest()!=digest)throw new IOException("文件已变化，请重新打开。");
        LocalFiles.Remember(room,id,path,digest);
    }

    string RestoreBreaks(string text){
        var breaks=new[]{'\r','\n'};
        var output=new StringBuilder(text.Length);
        int from=0,prior=0;
        string ending=Environment.NewLine;
        for(int at=text.IndexOf('\n');at>=0;at=text.IndexOf('\n',from)){
            int next=original.IndexOfAny(breaks,prior);
            if(next>=0){
                ending=original[next]=='\n'?"\n":next+1<original.Length&&original[next+1]=='\n'?"\r\n":"\r";
                prior=next+ending.Length;
            }else prior=original.Length;
            output.Append(text,from,at-from).Append(ending);
            from=at+1;
        }
        return output.Append(text,from,text.Length-from).ToString();
    }

    internal void Save(string text,Func<bool> current){
        if(current==null||!current())throw new OperationCanceledException();
        if(text==null||text.IndexOf('\0')>=0)throw new InvalidDataException("请输入普通文本。");
        text=Normalize(text);
        var restored=RestoreBreaks(text);
        byte[] bytes;
        try{bytes=encoding.GetPreamble().Concat(encoding.GetBytes(restored)).ToArray();}
        catch(EncoderFallbackException){throw new InvalidDataException("内容包含无法保存的字符。");}
        CheckLocal(path);
        var tmp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
        bool staged=false;
        try{
            using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                staged=true;
                output.Write(bytes,0,bytes.Length);output.Flush(true);
            }
            Stamp replacement,seen;
            using(var pending=OpenLocal(tmp,out replacement)){
                if(!Read(pending).SequenceEqual(bytes))throw new IOException("暂存内容核对失败。");
            }
            if(!current())throw new OperationCanceledException();
            CheckLocal(path);
            using(var active=OpenLocal(path,out seen)){
                if(!stamp.SameFile(seen)||active.Length!=version.Length||!Read(active).SequenceEqual(version))
                    throw new IOException("原文件已变化，请重新打开后再编辑。");
                if(!current())throw new OperationCanceledException();
                File.Replace(tmp,path,null);
                staged=false;
                stamp=replacement;version=bytes;original=restored;Text=text;
            }
        }finally{
            if(staged)File.Delete(tmp);
        }
    }
}

