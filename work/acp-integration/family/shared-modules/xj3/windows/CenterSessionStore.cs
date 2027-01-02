using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;

// Storage only. Every recovered session has to be verified by the Center before opening the workspace.
internal sealed class CenterSessionStore {
    internal const string CookieName="__Host-xj_customer";
    internal static readonly Uri Origin=new Uri("https://xuanjunai.xin/");
    static readonly byte[] Entropy=Encoding.UTF8.GetBytes("xuanjun-u1/windows/center-session/v1");
    const int MaxRecordBytes=8192;
    readonly string path;

    internal CenterSessionStore(string path){
        this.path=Path.GetFullPath(path);
    }

    internal sealed class Entry {
        internal readonly string Account,Csrf,Token;
        internal readonly DateTime ExpiresUtc;
        internal Entry(string account,string csrf,string token,DateTime expiresUtc){
            Account=account;Csrf=csrf;Token=token;ExpiresUtc=expiresUtc;
        }

        internal Cookie Cookie(){
            return new Cookie(CookieName,Token,"/"){
                Secure=true,HttpOnly=true,Expires=ExpiresUtc
            };
        }
    }

    static bool SafeAccount(string value){
        if(String.IsNullOrWhiteSpace(value)||value.Length>512||value.Trim()!=value)return false;
        foreach(char c in value)if(Char.IsControl(c))return false;
        return true;
    }

    static bool SafeSecret(string value){
        if(String.IsNullOrEmpty(value)||value.Length>512)return false;
        foreach(char c in value)
            if(!((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||c=='_'||c=='-'))return false;
        return true;
    }

    static bool Valid(Entry entry,DateTime nowUtc){
        return entry!=null&&nowUtc.Kind==DateTimeKind.Utc&&entry.ExpiresUtc.Kind==DateTimeKind.Utc&&
            entry.ExpiresUtc>nowUtc&&entry.ExpiresUtc-nowUtc<=TimeSpan.FromHours(720)&&
            SafeAccount(entry.Account)&&SafeSecret(entry.Csrf)&&SafeSecret(entry.Token);
    }

    internal static Entry FromVerifiedLogin(string account,string csrf,Cookie cookie,DateTime nowUtc,
                                            DateTime? serverExpiresUtc=null){
        if(cookie==null||cookie.Name!=CookieName||cookie.Path!="/"||!cookie.Secure||!cookie.HttpOnly||
           !String.Equals(cookie.Domain,Origin.Host,StringComparison.OrdinalIgnoreCase)||cookie.Expired)return null;
        var expiry=cookie.Expires.ToUniversalTime();
        if(serverExpiresUtc.HasValue){
            if(serverExpiresUtc.Value.Kind!=DateTimeKind.Utc)return null;
            if(serverExpiresUtc.Value<expiry)expiry=serverExpiresUtc.Value;
        }
        var entry=new Entry(account,csrf,cookie.Value,expiry);
        return Valid(entry,nowUtc)?entry:null;
    }

    internal Entry Read(DateTime nowUtc,string expectedAccount=null){
        byte[] clear=null;
        try{
            byte[] encrypted;
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(file.Length<=0||file.Length>MaxRecordBytes)return null;
                using(var reader=new BinaryReader(file))encrypted=reader.ReadBytes((int)file.Length);
            }
            clear=ProtectedData.Unprotect(encrypted,Entropy,DataProtectionScope.CurrentUser);
            if(clear.Length>MaxRecordBytes)return null;
            using(var stream=new MemoryStream(clear,false))
            using(var reader=new BinaryReader(stream,new UTF8Encoding(false,true))){
                if(reader.ReadByte()!=1)return null;
                var entry=new Entry(reader.ReadString(),reader.ReadString(),reader.ReadString(),
                    new DateTime(reader.ReadInt64(),DateTimeKind.Utc));
                if(stream.Position!=stream.Length||!Valid(entry,nowUtc)||
                   (expectedAccount!=null&&!String.Equals(entry.Account,expectedAccount,StringComparison.Ordinal)))
                    return null;
                return entry;
            }
        }catch(IOException){return null;}
         catch(UnauthorizedAccessException){return null;}
         catch(CryptographicException){return null;}
         catch(ArgumentException){return null;}
         catch(FormatException){return null;}
        finally{if(clear!=null)Array.Clear(clear,0,clear.Length);}
    }

    internal bool Save(Entry entry,DateTime nowUtc){
        if(!Valid(entry,nowUtc))return false;
        string temporary=null;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] encrypted;
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream)){
                try{
                    writer.Write((byte)1);
                    writer.Write(entry.Account);writer.Write(entry.Csrf);writer.Write(entry.Token);
                    writer.Write(entry.ExpiresUtc.Ticks);
                    var clear=stream.ToArray();
                    try{encrypted=ProtectedData.Protect(clear,Entropy,DataProtectionScope.CurrentUser);}
                    finally{Array.Clear(clear,0,clear.Length);}
                }finally{
                    Array.Clear(stream.GetBuffer(),0,(int)stream.Length);
                }
            }
            temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                file.Write(encrypted,0,encrypted.Length);file.Flush(true);
            }
            if(File.Exists(path))File.Replace(temporary,path,null);
            else File.Move(temporary,path);
            return true;
        }catch(IOException){return false;}
         catch(UnauthorizedAccessException){return false;}
         catch(CryptographicException){return false;}
        finally{if(temporary!=null)Delete(temporary);}
    }

    internal bool Forget(){return Delete(path);}

    static bool Delete(string file){
        try{File.Delete(file);return true;}
        catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
}
