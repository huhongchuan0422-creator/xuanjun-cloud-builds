package com.xuanjun.customer.review;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.provider.OpenableColumns;
import android.widget.ScrollView;
import android.widget.TextView;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.Locale;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.Semaphore;
import java.util.function.BooleanSupplier;

// Only the Android document picker can supply a URI. Model arguments never become file paths.
final class CustomerToolPicker {
    private final Semaphore lane=new Semaphore(1,true);
    private static final class Request {
        final CustomerTurn owner;
        final CompletableFuture<Uri> file=new CompletableFuture<>();
        final CompletableFuture<Boolean> confirmed=new CompletableFuture<>();
        AlertDialog dialog;
        Request(CustomerTurn owner){this.owner=owner;}
        void stop(){
            file.complete(null);
            confirmed.complete(false);
            if(dialog!=null)dialog.dismiss();
        }
    }
    private volatile Request active;
    private Request picking;
    private boolean returned;
    private Uri selected;
    boolean open(){return picking!=null;}
    boolean busy(){return active!=null;}
    void returned(Intent data,boolean started){
        if(picking==null)return;
        returned=true;
        selected=data!=null&&data.getClipData()==null?data.getData():null;
        if(started)resume();
    }
    void resume(){
        if(!returned||picking==null)return;
        Request request=picking;
        Uri value=selected;
        picking=null;selected=null;returned=false;
        request.file.complete(request==active?value:null);
    }
    void cancel(CustomerTurn turn){
        Request request=active;
        if(request!=null&&request.owner==turn)request.stop();
    }
    void clear(){
        Request request=active;
        if(request!=null)request.stop();
        picking=null;returned=false;selected=null;
    }
    private static String read(Activity activity,Uri uri,BooleanSupplier valid)throws Exception{
        if(!"content".equals(uri.getScheme())||!valid.getAsBoolean())throw new IOException();
        try(Cursor c=activity.getContentResolver().query(uri,new String[]{OpenableColumns.DISPLAY_NAME},null,null,null)){
            if(c==null||!c.moveToFirst()||c.isNull(0))throw new IOException();
            String name=c.getString(0).toLowerCase(Locale.ROOT);
            if(!name.endsWith(".txt")&&!name.endsWith(".md"))throw new IOException();
        }
        if(!valid.getAsBoolean())throw new IOException();
        try(InputStream in=activity.getContentResolver().openInputStream(uri)){
            if(in==null)throw new IOException();
            ByteArrayOutputStream out=new ByteArrayOutputStream();
            byte[] chunk=new byte[8192];
            try{
                int n;
                while((n=in.read(chunk))!=-1){
                    if(!valid.getAsBoolean())throw new IOException();
                    out.write(chunk,0,n);
                }
                byte[] bytes=out.toByteArray();
                try{return StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(bytes)).toString();}
                finally{Arrays.fill(bytes,(byte)0);}
            }finally{Arrays.fill(chunk,(byte)0);}
        }
    }
    static final class AccessChanged extends Exception {}
    String review(Activity activity,CustomerTurn owner,BooleanSupplier valid,BooleanSupplier authorized,String destination,int index,int count)throws Exception{
        lane.acquire();
        Request request=new Request(owner);
        try{
            // The lane and the external document picker can each outlive a grant.
            // Refresh authority on the worker only, never in a UI callback.
            if(!authorized.getAsBoolean())throw new AccessChanged();
            if(!valid.getAsBoolean())return null;
            active=request;
            activity.runOnUiThread(()->{
                if(!valid.getAsBoolean()||picking!=null||request.file.isDone()){request.stop();return;}
                try{
                    request.dialog=new AlertDialog.Builder(activity).setTitle("读取所选文本 "+index+"/"+count)
                        .setMessage(destination+" 请求读取一份本机 TXT 或 MD 文档。选择后可预览全文，确认前不回传。")
                        .setNegativeButton("取消",(d,k)->request.file.complete(null))
                        .setOnCancelListener(d->request.file.complete(null))
                        .setPositiveButton("选择文件",(d,k)->{
                            if(!valid.getAsBoolean()||request.file.isDone()){request.stop();return;}
                            picking=request;
                            try{
                                activity.startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT)
                                    .addCategory(Intent.CATEGORY_OPENABLE).setType("*/*")
                                    .putExtra(Intent.EXTRA_LOCAL_ONLY,true).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION),2464);
                            }catch(RuntimeException ex){picking=null;request.file.completeExceptionally(ex);}
                        }).show();
                }catch(RuntimeException ex){request.file.completeExceptionally(ex);}
            });
            Uri uri=request.file.get();
            if(uri==null||!valid.getAsBoolean())return null;
            if(!authorized.getAsBoolean())throw new AccessChanged();
            String text=read(activity,uri,valid);
            if(!authorized.getAsBoolean())throw new AccessChanged();
            activity.runOnUiThread(()->{
                if(!valid.getAsBoolean()||request.confirmed.isDone()){request.stop();return;}
                try{
                    TextView body=new TextView(activity);
                    body.setPadding(32,22,32,22);body.setText(text);body.setTextIsSelectable(true);
                    ScrollView scroll=new ScrollView(activity);scroll.addView(body);
                    request.dialog=new AlertDialog.Builder(activity).setTitle("核对全文 · "+index+"/"+count)
                        .setMessage("仅将下方正文交给 "+destination+"，按当前话题计量。全部核对后才会续发。")
                        .setView(scroll).setNegativeButton("取消",(d,k)->request.confirmed.complete(false))
                        .setOnCancelListener(d->request.confirmed.complete(false))
                        .setPositiveButton("确认本次正文",(d,k)->request.confirmed.complete(valid.getAsBoolean())).show();
                }catch(RuntimeException ex){request.confirmed.completeExceptionally(ex);}
            });
            return request.confirmed.get()&&valid.getAsBoolean()?text:null;
        }finally{
            if(active==request)active=null;
            lane.release();
        }
    }
}
