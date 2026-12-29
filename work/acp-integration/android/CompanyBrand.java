package com.xuanjun.enterprise;

import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.net.Uri;
import android.util.Base64;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.Locale;
import org.json.JSONObject;

/** Only public branding is cached. No credentials, sessions or account profiles. */
final class CompanyBrand {
    private static String key(String login) throws Exception {
        byte[] bytes=login.trim().toLowerCase(Locale.ROOT).getBytes(StandardCharsets.UTF_8);
        return "brand-"+Base64.encodeToString(MessageDigest.getInstance("SHA-256").digest(bytes),
            Base64.URL_SAFE|Base64.NO_WRAP|Base64.NO_PADDING);
    }
    static void store(Context app,String login,JSONObject profile){
        if(login==null||login.trim().isEmpty())return;
        try{
            JSONObject brand=new JSONObject();
            for(String name:new String[]{"company","logo","background","slogan"})brand.put(name,profile.optString(name,""));
            android.util.AtomicFile file=new android.util.AtomicFile(new File(app.getFilesDir(),key(login)));
            FileOutputStream out=file.startWrite();
            try{out.write(brand.toString().getBytes(StandardCharsets.UTF_8));file.finishWrite(out);}
            catch(Exception error){file.failWrite(out);}
            app.getSharedPreferences("login-brand",Context.MODE_PRIVATE).edit()
                .putString("company",brand.optString("company")).putString("slogan",brand.optString("slogan")).apply();
        }catch(Exception ignored){}
    }
    static JSONObject load(Context app,String login){
        if(login.isEmpty())return null;
        try{
            File f=new File(app.getFilesDir(),key(login));
            if(!f.isFile()||f.length()>1100000)return null;
            return new JSONObject(new String(new android.util.AtomicFile(f).readFully(),StandardCharsets.UTF_8));
        }catch(Exception ignored){return null;}
    }
    private static BitmapFactory.Options sample(BitmapFactory.Options size,int limit) throws IOException {
        int edge=Math.max(size.outWidth,size.outHeight);
        if(size.outHeight<=0||size.outWidth<=0)throw new IOException("Invalid image");
        BitmapFactory.Options opts=new BitmapFactory.Options();
        opts.inSampleSize=1;
        while(edge/opts.inSampleSize>limit)opts.inSampleSize*=2;
        return opts;
    }
    static Bitmap decode(String encoded,boolean cover){
        if(encoded.isEmpty()||encoded.length()>(cover?950000:60000))return null;
        try{
            byte[] bytes=Base64.decode(encoded,Base64.DEFAULT);
            BitmapFactory.Options size=new BitmapFactory.Options();size.inJustDecodeBounds=true;
            BitmapFactory.decodeByteArray(bytes,0,bytes.length,size);
            return BitmapFactory.decodeByteArray(bytes,0,bytes.length,sample(size,cover?1440:96));
        }catch(Exception invalid){return null;}
    }
    static String encode(Context app,Uri uri,boolean cover)throws IOException{
        if(!"content".equals(uri.getScheme()))throw new IOException("Expected selected content");
        BitmapFactory.Options size=new BitmapFactory.Options();size.inJustDecodeBounds=true;
        try(InputStream in=app.getContentResolver().openInputStream(uri)){BitmapFactory.decodeStream(in,null,size);}
        Bitmap image;
        try(InputStream in=app.getContentResolver().openInputStream(uri)){
            image=BitmapFactory.decodeStream(in,null,sample(size,cover?2880:192));
        }
        if(image==null)throw new IOException("Cannot read image");
        int limit=cover?1440:96;
        for(int attempt=0;attempt<5;attempt++){
            double ratio=Math.min(1.0,(double)limit/Math.max(image.getWidth(),image.getHeight()));
            Bitmap scaled=Bitmap.createScaledBitmap(image,Math.max(1,(int)(image.getWidth()*ratio)),
                Math.max(1,(int)(image.getHeight()*ratio)),true);
            ByteArrayOutputStream out=new ByteArrayOutputStream();
            if(!scaled.compress(cover?Bitmap.CompressFormat.JPEG:Bitmap.CompressFormat.PNG,88-attempt*8,out))
                throw new IOException("Image conversion failed");
            String text=Base64.encodeToString(out.toByteArray(),Base64.NO_WRAP);
            if(text.length()<=(cover?950000:60000))return text;
            limit=limit*4/5;
        }
        throw new IOException("Cannot compress image");
    }
}
