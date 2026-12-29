package com.xuanjun.enterprise;

import android.content.Context;
import android.database.Cursor;
import android.net.Uri;
import android.provider.OpenableColumns;
import android.util.Base64;
import com.xuanjun.mobile.CenterApi;
import java.io.*;
import java.net.SocketException;
import java.net.SocketTimeoutException;
import java.security.MessageDigest;
import java.util.Arrays;
import java.util.Locale;
import org.json.JSONObject;

final class ChatAttachments {
    static final int BLOCK=128*1024;


    static JSONObject request(String token,String chat,String action,JSONObject fields)throws Exception{
        return CenterApi.chatFile(token,fields.put("chat",chat).put("action",action));
    }

    private static String hex(byte[] bytes){
        StringBuilder value=new StringBuilder(bytes.length*2);
        for(byte part:bytes)value.append(String.format(Locale.ROOT,"%02x",part&255));
        return value.toString();
    }

    static void download(Context context,Uri target,String token,String chat,JSONObject file)throws Exception{
        long size=file.getLong("size");
        String expected=file.getString("sha"),id=file.getString("id");
        if(size<0||!expected.matches("[0-9a-f]{64}"))throw new IOException("Invalid attachment");
        File snapshot=File.createTempFile("attachment-",".part",context.getCacheDir());
        try{
            MessageDigest hash=MessageDigest.getInstance("SHA-256");
            try(OutputStream saved=new FileOutputStream(snapshot)){
                for(long offset=0;offset<size;offset+=BLOCK){
                    if(Thread.currentThread().isInterrupted())throw new InterruptedIOException();
                    JSONObject part=request(token,chat,"read",new JSONObject().put("id",id).put("offset",offset));
                    for(int attempt=0;part.optBoolean("waiting");attempt++){
                        if(attempt>=85)throw new IOException("Source offline");
                        Thread.sleep(350);
                        part=request(token,chat,"read",new JSONObject().put("id",id).put("offset",offset));
                    }
                    byte[] data=Base64.decode(part.getString("data"),Base64.DEFAULT);
                    if(data.length!=Math.min(BLOCK,size-offset))throw new IOException("Attachment chunk mismatch");
                    hash.update(data);
                    saved.write(data);
                }
            }
            if(!expected.equals(hex(hash.digest())))throw new IOException("Attachment digest mismatch");
            try(InputStream source=new FileInputStream(snapshot);
                OutputStream destination=context.getContentResolver().openOutputStream(target,"wt")){
                if(destination==null)throw new IOException("Destination unavailable");
                byte[] buffer=new byte[BLOCK];
                int length;
                while((length=source.read(buffer))!=-1)destination.write(buffer,0,length);
            }
        }finally{
            snapshot.delete();
        }
    }

    static void upload(Context context,Uri uri,String token,String chat)throws Exception{
        String name;
        try(Cursor row=context.getContentResolver().query(uri,new String[]{OpenableColumns.DISPLAY_NAME},null,null,null)){
            if(row==null||!row.moveToFirst())throw new IOException("Missing attachment name");
            name=row.getString(0);
        }
        long size=0;
        MessageDigest hash=MessageDigest.getInstance("SHA-256");
        try(InputStream source=context.getContentResolver().openInputStream(uri)){
            if(source==null)throw new IOException("Source unavailable");
            byte[] buffer=new byte[BLOCK];
            int n;
            while((n=source.read(buffer))!=-1){
                if(Thread.currentThread().isInterrupted())throw new InterruptedIOException();
                size+=n;
                hash.update(buffer,0,n);
            }
        }
        context.getContentResolver().takePersistableUriPermission(uri,android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION);
        String sha=hex(hash.digest());
        JSONObject offer=request(token,chat,"offer",new JSONObject().put("name",name).put("size",size).put("sha",sha));
        if(!offer.getBoolean("complete"))throw new IOException("Offer failed");
        String key=chat+":"+offer.getString("id");
        context.getSharedPreferences("sources",0).edit().putString(key,uri.toString()).putString(key+":sha",sha).apply();
    }
    static void supply(Context context,String token,String chat)throws Exception{
        org.json.JSONArray requests=request(token,chat,"poll",new JSONObject()).getJSONArray("files");
        for(int i=0;i<requests.length();i++){
            JSONObject part=requests.getJSONObject(i);
            String key=chat+":"+part.getString("id");
            android.content.SharedPreferences prefs=context.getSharedPreferences("sources",0);
            String address=prefs.getString(key,null);
            if(address==null)continue;
            Uri uri=Uri.parse(address);
            long offset=part.getLong("offset");
            if(offset<0||offset%BLOCK!=0)continue;
            try(InputStream source=context.getContentResolver().openInputStream(uri)){
                if(source==null)continue;
                byte[] buffer=new byte[BLOCK];
                MessageDigest hash=MessageDigest.getInstance("SHA-256");
                long position=0;
                ByteArrayOutputStream bytes=new ByteArrayOutputStream();
                int n;
                while((n=source.read(buffer))!=-1){
                    hash.update(buffer,0,n);
                    long start=Math.max(position,offset),end=Math.min(position+n,offset+BLOCK);
                    if(end>start)bytes.write(buffer,(int)(start-position),(int)(end-start));
                    position+=n;
                }
                if(!hex(hash.digest()).equals(prefs.getString(key+":sha","")))continue;
                request(token,chat,"supply",part.put("data",Base64.encodeToString(bytes.toByteArray(),Base64.NO_WRAP)));
            }
        }
    }
}
