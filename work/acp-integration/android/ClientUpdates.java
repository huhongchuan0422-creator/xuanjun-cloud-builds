package com.xuanjun.mobile;

import android.app.*;
import android.content.*;
import android.content.pm.*;
import android.os.*;
import android.widget.Toast;
import java.io.*;
import java.net.URL;
import java.util.*;
import java.util.concurrent.*;
import javax.net.ssl.HttpsURLConnection;
import org.json.JSONObject;

/** Direct distribution only. Android verifies and commits the replacement with user consent. */
public final class ClientUpdates implements Application.ActivityLifecycleCallbacks {
    private static final String ROOT="https://xuanjunai.xin/downloads/updates/android/";
    private static final ExecutorService IO=Executors.newSingleThreadExecutor();
    private static final long RETRY=15*60*1000L;
    private static final long INTERVAL=8*60*60*1000L;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final Activity activity;
    private final Runnable check=this::checkNow;
    private boolean active,checking,awaitingPermission;
    private AlertDialog prompt;
    private long nextCheck;
    private long nextForegroundCheck;
    private final java.util.function.BooleanSupplier busy;
    private File pending;
    private final Runnable retryPrompt=this::offer;
    private ClientUpdates(Activity owner,java.util.function.BooleanSupplier guard){activity=owner;busy=guard;}
    public static void attach(Activity owner){
        attach(owner,()->false);
    }
    public static void attach(Activity owner,java.util.function.BooleanSupplier guard){
        owner.getApplication().registerActivityLifecycleCallbacks(new ClientUpdates(owner,guard));
    }
    public void onActivityResumed(Activity owner){
        if(owner!=activity)return;
        active=true;
        if(awaitingPermission){
            awaitingPermission=false;
            if(!activity.getPackageManager().canRequestPackageInstalls()){
                pending=null;
                nextCheck=SystemClock.elapsedRealtime()+RETRY;
                nextForegroundCheck=nextCheck;
                schedule();
                return;
            }
            // Recheck the feed, package and signer after returning from Android Settings.
            pending=null;
            nextCheck=0;
        }
        if(pending!=null){
            handler.postDelayed(retryPrompt,1000L);
        }else{
            nextCheck=Math.min(nextCheck,nextForegroundCheck);
            schedule();
        }
    }
    private void schedule(){
        handler.removeCallbacks(check);
        if(active&&!checking)handler.postDelayed(check,Math.max(1000L,nextCheck-SystemClock.elapsedRealtime()));
    }
    public void onActivityPaused(Activity owner){
        if(owner==activity){active=false;handler.removeCallbacks(check);handler.removeCallbacks(retryPrompt);}
    }
    public void onActivityDestroyed(Activity owner){
        if(owner!=activity)return;
        active=false;
        handler.removeCallbacks(check);
        handler.removeCallbacks(retryPrompt);pending=null;
        if(prompt!=null)prompt.dismiss();
        owner.getApplication().unregisterActivityLifecycleCallbacks(this);
    }
    public void onActivityCreated(Activity a,Bundle b){}
    public void onActivityStarted(Activity a){}
    public void onActivityStopped(Activity a){}
    public void onActivitySaveInstanceState(Activity a,Bundle b){}

    private void checkNow(){
        if(!active||checking)return;
        checking=true;
        IO.execute(()->{
            try{
                File apk=stage(activity.getApplicationContext());
                handler.post(()->finishCheck(apk,INTERVAL));
            }catch(Exception error){
                handler.post(()->finishCheck(null,RETRY));
            }
        });
    }
    private void finishCheck(File apk,long interval){
        checking=false;
        long now=SystemClock.elapsedRealtime();
        nextCheck=now+interval;
        nextForegroundCheck=now+RETRY;
        pending=apk;
        if(apk==null)schedule();else offer();
    }
    private void offer(){
        handler.removeCallbacks(retryPrompt);
        if(!active||pending==null||activity.isFinishing()||activity.isDestroyed())return;
        if(!UpdatePolicy.ready(active,activity.hasWindowFocus(),busy.getAsBoolean(),
                activity.getCurrentFocus() instanceof android.widget.EditText)){
            handler.postDelayed(retryPrompt,5000L);
            return;
        }
        File apk=pending;
        pending=null;
        schedule();
        if(!apk.isFile()){nextCheck=0;schedule();return;}
        prompt=new AlertDialog.Builder(activity).setTitle("新版本已下载")
            .setMessage("请先保存当前工作。继续后由系统确认安装，安装期间应用会关闭。")
            .setNegativeButton("稍后",null)
            .setPositiveButton("继续更新",(dialog,which)->{
                if(!active||busy.getAsBoolean()){
                    pending=apk;handler.removeCallbacks(check);
                    if(active)handler.postDelayed(retryPrompt,5000L);
                    return;
                }
                if(!activity.getPackageManager().canRequestPackageInstalls()){
                    try{
                        awaitingPermission=true;
                        activity.startActivity(new Intent(android.provider.Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                            android.net.Uri.fromParts("package",activity.getPackageName(),null)));
                    }catch(ActivityNotFoundException|SecurityException unavailable){
                        awaitingPermission=false;
                        Toast.makeText(activity,"请在系统设置中查看此应用的安装权限。",Toast.LENGTH_LONG).show();
                    }
                    return;
                }
                IO.execute(()->{
                    try{install(activity.getApplicationContext(),apk);}
                    catch(Exception error){handler.post(()->Toast.makeText(activity.getApplicationContext(),
                        "更新未完成，原版本仍可用。",Toast.LENGTH_LONG).show());}
                });
            }).show();
    }
    private static HttpsURLConnection connection(String path)throws IOException {
        HttpsURLConnection c=(HttpsURLConnection)new URL(ROOT+path).openConnection();
        c.setUseCaches(false);c.setInstanceFollowRedirects(false);
        c.setConnectTimeout(10000);c.setReadTimeout(30000);
        c.setRequestProperty("Accept-Encoding","identity");
        return c;
    }
    private static long version(PackageInfo p){
        return Build.VERSION.SDK_INT>=28?p.getLongVersionCode():p.versionCode;
    }
    private static byte[][] signerBytes(Signature[] signatures){
        if(signatures==null)return null;
        byte[][] values=new byte[signatures.length][];
        for(int i=0;i<signatures.length;i++)values[i]=signatures[i].toByteArray();
        return values;
    }
    private static boolean matchesDigest(File apk,long size,String hash)throws IOException{
        if(!apk.isFile()||apk.length()!=size)return false;
        try(InputStream in=new FileInputStream(apk)){
            return UpdatePolicy.verify(in,size,hash);
        }
    }
    private static void verifyArchive(PackageManager manager,PackageInfo installed,File apk,String app,long code)
            throws IOException{
        PackageInfo candidate=manager.getPackageArchiveInfo(apk.getPath(),PackageManager.GET_SIGNATURES);
        if(candidate==null||!UpdatePolicy.matchesArchive(app,code,candidate.packageName,version(candidate),
                signerBytes(installed.signatures),signerBytes(candidate.signatures)))throw new IOException("identity");
    }
    static synchronized File stage(Context context)throws Exception{
        String app=context.getPackageName();
        String path=app+"/";
        HttpsURLConnection feed=connection(path+"latest.json");
        JSONObject release;
        try{
            if(feed.getResponseCode()==404)return null;
            if(feed.getResponseCode()!=200)throw new IOException();
            try(InputStream in=feed.getInputStream();ByteArrayOutputStream buffer=new ByteArrayOutputStream()){
                byte[] bytes=new byte[1024];
                for(int n;(n=in.read(bytes))!=-1;){
                    if(buffer.size()+n>8192)throw new IOException();
                    buffer.write(bytes,0,n);
                }
                release=new JSONObject(buffer.toString("UTF-8"));
            }
        }finally{feed.disconnect();}
        PackageManager manager=context.getPackageManager();
        PackageInfo installed=manager.getPackageInfo(app,PackageManager.GET_SIGNATURES);
        long code=release.getLong("versionCode"),size=release.getLong("bytes");
        String hash=release.getString("sha256");
        if(!UpdatePolicy.available(app,version(installed),release.getString("package"),code,size,hash))return null;
        File directory=new File(context.getCacheDir(),"updates");
        if(!directory.isDirectory()&&!directory.mkdirs())throw new IOException();
        File apk=new File(directory,hash+".apk");
        if(matchesDigest(apk,size,hash)){
            verifyArchive(manager,installed,apk,app,code);
        }else{
            // Android's archive parser expects an .apk suffix. Keep the staged file separate
            // from every verified APK until its digest and signer have been checked.
            File part=new File(directory,hash+".part.apk");
            // A killed download may leave a partial file that would prevent its own retry.
            if(part.isFile()&&!part.delete())throw new IOException("unfinished download");
            if(directory.getUsableSpace()<size*2+32*1024*1024)throw new IOException();
            HttpsURLConnection download=connection(path+code+".apk");
            try{
                if(download.getResponseCode()!=200||download.getContentLengthLong()!=size)throw new IOException();
                try(InputStream in=download.getInputStream();OutputStream out=new FileOutputStream(part)){
                    byte[] bytes=new byte[65536];long copied=0;
                    for(int n;(n=in.read(bytes))!=-1;){
                        copied+=n;
                        if(copied>size)throw new IOException();
                        out.write(bytes,0,n);
                    }
                }
                if(!matchesDigest(part,size,hash))throw new IOException("digest");
                verifyArchive(manager,installed,part,app,code);
                if(!part.renameTo(apk))throw new IOException();
            }finally{download.disconnect();part.delete();}
        }
        // Keep verified APKs available while the next installation and any recovery are pending.
        File[] old=directory.listFiles();
        if(old!=null)for(File part:old){
            if(part.isFile()&&part.getName().matches("[a-f0-9]{64}\\.part(\\.apk)?"))part.delete();
        }
        return apk;
    }
    private static void install(Context context,File apk)throws Exception {
        PackageInstaller installer=context.getPackageManager().getPackageInstaller();
        PackageInstaller.SessionParams params=new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        params.setAppPackageName(context.getPackageName());
        if(Build.VERSION.SDK_INT>=31)params.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_REQUIRED);
        int id=installer.createSession(params);
        boolean committed=false;
        try(PackageInstaller.Session session=installer.openSession(id)){
            try(InputStream input=new FileInputStream(apk);OutputStream out=session.openWrite("base.apk",0,apk.length())){
                byte[] buffer=new byte[65536];
                for(int n;(n=input.read(buffer))!=-1;)out.write(buffer,0,n);
                session.fsync(out);
            }
            Intent status=new Intent(context,InstallStatus.class);
            int flags=PendingIntent.FLAG_UPDATE_CURRENT;
            if(Build.VERSION.SDK_INT>=31)flags|=PendingIntent.FLAG_MUTABLE;
            session.commit(PendingIntent.getBroadcast(context,id,status,flags).getIntentSender());
            committed=true;
        }finally{if(!committed)installer.abandonSession(id);}
    }
    public static final class InstallStatus extends BroadcastReceiver{
        @Override public void onReceive(Context context,Intent response){
            int state=response.getIntExtra(PackageInstaller.EXTRA_STATUS,PackageInstaller.STATUS_FAILURE);
            if(state==PackageInstaller.STATUS_PENDING_USER_ACTION){
                Intent confirmation=response.getParcelableExtra(Intent.EXTRA_INTENT);
                if(confirmation!=null){
                    try{context.startActivity(confirmation.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));return;}
                    catch(ActivityNotFoundException|SecurityException ignored){}
                }
            }
            Toast.makeText(context,state==PackageInstaller.STATUS_SUCCESS?"更新完成":"更新未完成，原版本仍可用。",Toast.LENGTH_LONG).show();
        }
    }
}
