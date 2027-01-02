using System;
using System.IO;
using System.Security.Cryptography;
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

    static readonly Lazy<CenterSessionStore> centerLoginStore=new Lazy<CenterSessionStore>(()=>{
        // Use the installation directory, never the version or a preview build's working directory.
        var location=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();
        string scope;
        using(var sha=SHA256.Create())
            scope=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(location))).Replace("-","");
        return new CenterSessionStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Xuanjun","U1","CenterSession",scope+".bin"));
    });

    static CenterSessionStore StoredCenterSession(){return centerLoginStore.Value;}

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
            if(previous==null||previous.Account==saved.Account&&previous.Token==saved.Token&&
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
        if(centerResumeReading||session!=null||note!=centerResumeNote||!note.IsLoaded||!IsActive)return;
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
            OpenVerifiedUnifiedAccount(candidate,edition,restored,true);
            await RefreshAccount();
        }catch(CenterSession.Expired){
            if(!current())return;
            store.Forget();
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
        ShowView(labels["assistant"]);
        if(restored==null)ConfigureUnifiedBusinessNavigation(false);
    }
}
