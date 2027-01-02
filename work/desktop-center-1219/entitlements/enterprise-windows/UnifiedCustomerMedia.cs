using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

partial class Workspace {
    internal const string CustomerChatCompletions="chat-completions";
    internal const string CustomerResponses="responses";

    // The caller supplies only this turn's locally selected, confirmed files.
    // Never consult chat-file transfers, cached documents, or past turns here.
    internal static object[] CustomerMediaContent(string protocol,string text,IReadOnlyList<string> paths,
                                                  Action<string,string> observed=null){
        bool responses=protocol==CustomerResponses;
        if(!responses&&protocol!=CustomerChatCompletions)
            throw new InvalidDataException("当前协议未配置附件格式，未发送。");
        var blocks=new List<object>();
        if(!String.IsNullOrEmpty(text))
            blocks.Add(new{type=responses?"input_text":"text",text});
        if(paths!=null)foreach(var path in paths){
            var bytes=ReadCustomerAttachment(path);
            var filename=Path.GetFileName(path);
            var mime=CustomerFileMime(Path.GetExtension(filename).ToLowerInvariant());
            string encoded;
            try{
                if(observed!=null){
                    using(var hash=SHA256.Create())
                        observed(path,Convert.ToBase64String(hash.ComputeHash(bytes)));
                }
                encoded=Convert.ToBase64String(bytes);
            }
            finally{Array.Clear(bytes,0,bytes.Length);}
            if(!responses&&(mime=="audio/wav"||mime=="audio/mpeg")){
                blocks.Add(new{type="input_audio",input_audio=new{data=encoded,format=mime=="audio/wav"?"wav":"mp3"}});
                continue;
            }
            string data="data:"+mime+";base64,"+encoded;
            if(mime.StartsWith("image/",StringComparison.Ordinal)){
                if(responses)blocks.Add(new{type="input_image",image_url=data,detail="auto"});
                else blocks.Add(new{type="image_url",image_url=new{url=data}});
            }else{
                // File transport is not a claim that the selected model accepts this format.
                if(responses)blocks.Add(new{type="input_file",filename,file_data=data});
                else blocks.Add(new{type="file",file=new{filename,file_data=data}});
            }
        }
        if(blocks.Count==0)throw new InvalidDataException("请先填写正文或选择附件。");
        return blocks.ToArray();
    }

    static void CheckCustomerAttachmentPath(string path){
        if(String.IsNullOrEmpty(path)||path.Length<4||path[1]!=':'||path[2]!='\\'||
           path.IndexOf(':',2)>=0||!String.Equals(Path.GetFullPath(path),path,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请选择本机文件。");
        var drive=new DriveInfo(path.Substring(0,3));
        if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)
            throw new InvalidDataException("请选择本机磁盘上的文件。");
        // Check parent metadata first. Never hydrate an online-only file to prepare a request.
        const FileAttributes indirect=FileAttributes.ReparsePoint|FileAttributes.Offline|
            (FileAttributes)(0x40000|0x400000);
        for(int i=2;i>=0;i=path.IndexOf('\\',i+1)){
            if((File.GetAttributes(path.Substring(0,i==2?3:i))&indirect)!=0)
                throw new InvalidDataException("请选择本机普通目录中的附件。");
        }
        if((File.GetAttributes(path)&(indirect|FileAttributes.Directory|FileAttributes.Device))!=0)
            throw new InvalidDataException("请选择已保存在本机的普通文件。");
    }

    static byte[] ReadCustomerAttachment(string path){
        CheckCustomerAttachmentPath(path);
        return File.ReadAllBytes(path);
    }

    static string CustomerFileMime(string extension){
        switch(extension){
            case ".jpg": case ".jpeg":return "image/jpeg";
            case ".png":return "image/png";
            case ".gif":return "image/gif";
            case ".webp":return "image/webp";
            case ".mp3":return "audio/mpeg";
            case ".wav":return "audio/wav";
            case ".mp4":return "video/mp4";
            case ".webm":return "video/webm";
            case ".pdf":return "application/pdf";
            case ".txt":return "text/plain";
            case ".md":return "text/markdown";
            case ".csv":return "text/csv";
            case ".json":return "application/json";
            case ".doc":return "application/msword";
            case ".xls":return "application/vnd.ms-excel";
            case ".ppt":return "application/vnd.ms-powerpoint";
            case ".docx":return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
            case ".xlsx":return "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            case ".pptx":return "application/vnd.openxmlformats-officedocument.presentationml.presentation";
            default:return "application/octet-stream";
        }
    }
}
