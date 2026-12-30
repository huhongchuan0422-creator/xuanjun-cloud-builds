package org.example.rocheck;
import android.app.Activity;
import android.view.View;
import android.os.Bundle;
import android.graphics.*;
import org.json.*;
import java.io.*;
import java.lang.reflect.*;
import java.net.*;
import javax.net.ssl.HttpsURLConnection;
import java.security.cert.Certificate;
public class Check extends Activity {
 static final String TAG="GraphProbe";
 static volatile int hits;
 static class Simulated extends HttpsURLConnection {
   Simulated(URL u){super(u);}
   public void connect(){}
   public boolean usingProxy(){return false;}
   public void disconnect(){}
   public String getCipherSuite(){return null;}
   public Certificate[] getLocalCertificates(){return null;}
   public Certificate[] getServerCertificates(){return null;}
   public int getResponseCode(){return 200;}
   public InputStream getInputStream() throws IOException {
     if(!getURL().getPath().endsWith("/issued/v1"))throw new IOException();
     try{
       hits++;
       JSONArray sent=new JSONArray(),done=new JSONArray();
       for(int i=0;i<30;i++){sent.put(i%2==0?6:5);done.put(i%3==0?1:2);}
       JSONObject counts=new JSONObject().put("running",100).put("completed",70).put("registered",170).put("held",0).put("waiting",0).put("failed",0).put("closed",0);
       JSONObject sample=new JSONObject().put("schemaVersion",1).put("scope","issued-tickets").put("timezone","UTC+08:00").put("coverageVerified",false).put("counts",counts)
         .put("generatedAt",java.time.Instant.now().minusSeconds(49).toString()).put("issued",sent).put("completed",done);
       return new ByteArrayInputStream(sample.toString().getBytes("UTF-8"));
     }catch(Exception e){throw new IOException(e);}
   }
 }
 static class Local extends URLStreamHandler {
   protected URLConnection openConnection(URL u){return new Simulated(u);}
 }
 ClassLoader cl;
 Class<?> type(String n)throws Exception{return cl.loadClass("com.xuanjun.customer.review."+n);}
 static Object field(Object x,String n)throws Exception{Field f=x.getClass().getDeclaredField(n);f.setAccessible(true);return f.get(x);}
 View chart;boolean offline,full;
 int count(Bitmap b,int left,int top,int right,int bottom,int rgb){
   int tally=0;
   for(int x=left;x<right;x++)for(int y=top;y<bottom;y++)if(b.getPixel(x,y)==rgb)tally++;
   return tally;
 }
 void require(boolean ok,String why){if(!ok)throw new AssertionError(why);}
 void inspect(boolean expired){
  try{
   int w=chart.getWidth(),h=chart.getHeight();
   require(w==780,"width "+w);
   Bitmap bitmap=Bitmap.createBitmap(w,h,Bitmap.Config.ARGB_8888);
   chart.draw(new Canvas(bitmap));
   int y=Math.round(((Float)field(chart,"chartTop"))*2);
   int a=count(bitmap,32,y+99,375,y+242,0xff57e6d1);
   int b=count(bitmap,24,y+756,755,y+874,0xff62b9ff);
   int c=count(bitmap,24,y+756,755,y+874,0xff57e6d1);
   int demo=count(bitmap,30,y+92,375,y+232,0xff62b9ff);
   String stage=(full?"overview":"empty-home")+(offline?"-review":expired?"-expired":"-live");
   android.util.Log.i(TAG,stage+" hits="+hits+" growth="+a+" sent="+b+" done="+c+" example="+demo);
   try(FileOutputStream out=openFileOutput(stage+".png",MODE_PRIVATE)){
     Bitmap.createBitmap(bitmap,0,y,w,878).compress(Bitmap.CompressFormat.PNG,100,out);
   }
   Object state=field(chart,"issued");
   if(offline)require(hits==0&&state==null&&demo>100&&a==0&&b==0&&c==0,"demo mixed");
   else if(expired)require(hits==1&&state==null&&a==0&&b==0&&c==0,"stale");
   else{
     require(hits==1&&state!=null&&a>100&&b>100&&c>100&&demo==0,"missing lines");
     require((Long)field(state,"sent30")==165L&&(Long)field(state,"done30")==50L&&(Long)field(state,"done7")==12L,"totals");
     long[] totals=(long[])field(state,"cumulative");
     require(totals[0]==21&&totals[29]==70,"running total");
   }
   android.util.Log.i(TAG,"PASS "+stage);
  }catch(Throwable e){android.util.Log.e(TAG,"check failed",e);}
 }
 public void onCreate(Bundle state){
  super.onCreate(state);
  try{
   URL.setURLStreamHandlerFactory(s->s.equals("https")?new Local():null);
   offline=getIntent().getBooleanExtra("offline",false);
   full=getIntent().getBooleanExtra("full",false);
   String apk=getPackageManager().getApplicationInfo(getIntent().getStringExtra("source"),0).sourceDir;
   cl=new dalvik.system.PathClassLoader(apk,getClassLoader());
   Object review=null;
   if(offline){
     Object activity=type("ReviewActivity").newInstance();
     review=activity.getClass().getMethod("reviewCharts").invoke(activity);
   }
   Constructor<?> constructor=type("OrbitPanel").getDeclaredConstructor(android.content.Context.class,boolean.class,type("OrbitPanel$ChartData"));
   constructor.setAccessible(true);
   chart=(View)constructor.newInstance(this,full,review);
   android.widget.ScrollView shell=new android.widget.ScrollView(this);
   shell.addView(chart);setContentView(shell);
   chart.postDelayed(()->inspect(false),2750);
   if(!offline)chart.postDelayed(()->inspect(true),13300);
  }catch(Throwable e){android.util.Log.e(TAG,"fixture failed",e);finish();}
 }
}
