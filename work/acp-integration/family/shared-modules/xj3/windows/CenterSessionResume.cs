using System;
using System.IO;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Documents;

partial class Workspace {
    sealed partial class CenterSession {
        internal void CheckIdentityAfterRenewalRejection(){Check();}
    }

    bool centerResumeAttempted, centerResumeReading;
    TextBlock centerResumeNote;
    CenterSession renewingCenterOwner;
    DateTime nextCenterRenew;
    bool centerRenewing;

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetCurrentPackageFamilyName(ref uint length,StringBuilder family);

    static readonly Lazy<string> centerLoginScope=new Lazy<string>(()=>{
        // Keep unpackaged previews and MSI installations isolated by their original directory.
        var location=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();
        string scope;
        using(var sha=SHA256.Create())
            scope=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(location))).Replace("-","");
        // MSIX directories contain the version. Pin this installation's existing opaque
        // scope to the OS-reported package family, without enumerating or copying credentials.
        try{
            uint length=128;
            var family=new StringBuilder((int)length);
            if(GetCurrentPackageFamilyName(ref length,family)!=0||family.Length==0)return scope;
            using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
                @"Software\Xuanjun\U1\PackageLogin\"+family.ToString())){
                var saved=key.GetValue("Scope") as string;
                if(saved!=null&&saved.Length==64&&Array.TrueForAll(saved.ToCharArray(),Uri.IsHexDigit))
                    return saved.ToUpperInvariant();
                key.SetValue("Scope",scope,Microsoft.Win32.RegistryValueKind.String);
            }
        }catch(EntryPointNotFoundException){}
        catch(UnauthorizedAccessException){}
        catch(System.Security.SecurityException){}
        catch(IOException){}
        return scope;
    });
    static readonly Lazy<CenterSessionStore> centerLoginStore=new Lazy<CenterSessionStore>(()=>{
        return new CenterSessionStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Xuanjun","U1","CenterSession",centerLoginScope.Value+".bin"));
    });

    static CenterSessionStore StoredCenterSession(){return centerLoginStore.Value;}

    // One product-specific Generic item. Never enumerate credentials or open Windows domain logins.
    static class NativeLoginChoice {
        const uint Generic=1,LocalMachine=2;
        static string Target{get{return "Xuanjun/U1/CenterLogin/"+centerLoginScope.Value;}}
        static string Key{get{return @"HKEY_CURRENT_USER\Software\Xuanjun\U1\Login\"+centerLoginScope.Value;}}
        internal static bool Auto{
            get{
                try{return Equals(Microsoft.Win32.Registry.GetValue(Key,"Resume",1)??1,1);}
                catch(Exception){return false;}
            }
        }
        internal static bool SetAuto(bool enabled){
            bool cleared=enabled||StoredCenterSession().Forget();
            try{
                Microsoft.Win32.Registry.SetValue(Key,"Resume",enabled?1:0,Microsoft.Win32.RegistryValueKind.DWord);
                return cleared;
            }catch(Exception){return false;}
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Credential {
            internal uint Flags,Type;
            internal string TargetName,Comment;
            internal System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            internal uint Size;
            internal IntPtr Blob;
            internal uint Persist,AttributeCount;
            internal IntPtr Attributes;
            internal string Alias,UserName;
        }
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern bool CredReadW(string target,uint type,uint flags,out IntPtr record);
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern bool CredWriteW(ref Credential item,uint flags);
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern bool CredDeleteW(string target,uint type,uint flags);
        [DllImport("advapi32.dll",ExactSpelling=true)]
        static extern void CredFree(IntPtr record);
        // The login page asks only for the saved address. Convert the password only on a user's login click.
        internal static string Read(string address=null,string owner=null,bool remove=false){
            IntPtr record=IntPtr.Zero;
            try{
                if(!CredReadW(Target,Generic,0,out record))return null;
                var item=(Credential)Marshal.PtrToStructure(record,typeof(Credential));
                if(item.Type!=Generic||item.TargetName!=Target||String.IsNullOrEmpty(item.Comment)||
                   String.IsNullOrEmpty(item.UserName)||owner!=null&&item.Comment!=owner||
                   address!=null&&!String.Equals(address,item.UserName,StringComparison.OrdinalIgnoreCase))return null;
                if(remove)return CredDeleteW(Target,Generic,0)?null:item.UserName;
                if(item.Blob==IntPtr.Zero||item.Size==0||item.Size>2560||item.Size%2!=0)return null;
                return address==null?item.UserName:Marshal.PtrToStringUni(item.Blob,(int)item.Size/2);
            }catch(Exception){return remove?String.Empty:null;}
            finally{if(record!=IntPtr.Zero)CredFree(record);}
        }
        internal static bool Save(string address,string owner,string password){
            var bytes=Encoding.Unicode.GetBytes(password);
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try{
                var item=new Credential{Type=Generic,TargetName=Target,UserName=address,Comment=owner,
                    Persist=LocalMachine,Size=(uint)bytes.Length,Blob=pin.AddrOfPinnedObject()};
                return CredWriteW(ref item,0);
            }catch(Exception){return false;}
            finally{Array.Clear(bytes,0,bytes.Length);pin.Free();}
        }
    }

    void ForgetSavedCenterPassword(string owner){
        if(!String.IsNullOrEmpty(owner))NativeLoginChoice.Read(null,owner,true);
    }

    async Task RenewCenterSessionAfterInput(){
        var owner=session;
        if(!useStandaloneLogin||!IsActive||owner==null||owner.RememberedLogin==null)return;
        if(renewingCenterOwner!=owner){renewingCenterOwner=owner;nextCenterRenew=DateTime.MinValue;}
        var now=DateTime.UtcNow;
        if(centerRenewing||now<nextCenterRenew)return;
        nextCenterRenew=now.AddMinutes(1);
        var saved=owner.RememberedLogin;
        int seq=loginGeneration;
        centerRenewing=true;
        Func<bool> current=()=>owner==session&&seq==loginGeneration;
        try{
            bool renewed=await Task.Run(()=>{
                try{owner.RenewRememberedLogin(saved);return true;}
                catch(CenterSession.Expired){
                    // Check the active identity before treating a renewal rejection as logout.
                    owner.CheckIdentityAfterRenewalRejection();
                    return false;
                }
            });
            if(!current()||!renewed)return;
            var store=StoredCenterSession();
            var previous=store.Read(DateTime.UtcNow);
            if(NativeLoginChoice.Auto&&previous!=null&&previous.Account==saved.Account&&previous.Token==saved.Token&&
               previous.ExpiresUtc<owner.RememberedLogin.ExpiresUtc)
                store.Save(owner.RememberedLogin,DateTime.UtcNow);
        }catch(CenterSession.Expired){
            if(current())ForgetAccount();
        }catch(Exception){
            // A transient failure must not replace the previously verified expiry.
        }finally{centerRenewing=false;}
    }

    async Task TryFirstCenterResume(){
        if(centerResumeAttempted||!IsActive||!useStandaloneLogin||session!=null||
           centerResumeNote==null||!centerResumeNote.IsLoaded)return;
        centerResumeAttempted=true;
        await TryCenterResume(centerResumeNote);
    }

    async Task TryCenterResume(TextBlock note){
        if(centerResumeReading||session!=null||note!=centerResumeNote||!note.IsLoaded||!IsActive||!NativeLoginChoice.Auto)return;
        var store=StoredCenterSession();
        var saved=store.Read(DateTime.UtcNow);
        if(saved==null)return;
        var candidate=new CenterSession();
        int seq=++loginGeneration;
        Func<bool> current=()=>seq==loginGeneration&&note==centerResumeNote&&note.IsLoaded&&session==null;
        centerResumeReading=true;
        note.Text="正在恢复登录…";
        try{
            await Task.Run(()=>candidate.Resume(saved));
            if(!current())return;
            var edition=LastEdition(candidate.Id);
            var restored=await RestoreEdition(candidate,edition);
            if(!current())return;
            var prior=store.Read(DateTime.UtcNow,saved.Account);
            if(!NativeLoginChoice.Auto||prior==null||prior.Token!=saved.Token){note.Text="";return;}
            OpenVerifiedUnifiedAccount(candidate,edition,restored,true);
            await RefreshAccount();
        }catch(CenterSession.Expired){
            if(!current())return;
            var prior=store.Read(DateTime.UtcNow,saved.Account);
            if(prior!=null&&prior.Token==saved.Token)store.Forget();
            note.Text="登录已失效，请重新登录。";
        }catch(Exception){
            if(!current())return;
            note.Text="暂时无法验证上次登录。";
            var retry=new Hyperlink(new Run("重试"));
            retry.Click+=async(s,e)=>await TryCenterResume(note);
            note.Inlines.Add(new Run(" "));
            note.Inlines.Add(retry);
        }finally{
            centerResumeReading=false;
        }
    }

    void OpenVerifiedUnifiedAccount(CenterSession candidate,string edition,EnterpriseClient restored,bool remember){
        ForgetAccount(false);
        session=candidate;
        if(remember){
            var store=StoredCenterSession();
            var verified=candidate.RememberedLogin;
            if(verified==null)store.Forget();
            else if(!store.Save(verified,DateTime.UtcNow)){
                // A failed refresh write can leave a still-valid copy of this same verified login.
                var previous=store.Read(DateTime.UtcNow,verified.Account);
                if(previous==null||previous.Token!=verified.Token||previous.Csrf!=verified.Csrf)
                    store.Forget();
            }
        }
        ShowProjectHint();
        DrawChatList();
        StartUnifiedEdition(edition,restored);
        // Install the same navigation handler used by a click before selecting the
        // landing page. The first personal login has no enterprise rail to do this.
        if(restored==null)ConfigureUnifiedBusinessNavigation(false);
        ShowView(labels["assistant"]);
    }
}
