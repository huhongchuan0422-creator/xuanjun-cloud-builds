package com.xuanjun.agent;

import android.app.Activity;
import android.app.AlertDialog;
import java.io.*;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.UUID;
import javax.net.ssl.HttpsURLConnection;
import org.json.JSONObject;

/** ACP JSON-RPC over the authenticated Center transport. No credentials in URLs. */
public final class AcpClient {
    private AcpClient(){}
    private static String handshake(String bearer,String cookie,String chat) throws Exception {
        if((bearer==null)==(cookie==null))throw new SecurityException();
        String id=UUID.randomUUID().toString();
        JSONObject params=new JSONObject().put("protocolVersion",1).put("clientCapabilities",new JSONObject());
        JSONObject request=new JSONObject().put("jsonrpc","2.0").put("method","initialize").put("id",id).put("params",params);
        URL endpoint=new URL("https://xuanjunai.xin/customer/center/api/acp");
        HttpsURLConnection connection=(HttpsURLConnection)endpoint.openConnection();
        try {
            connection.setUseCaches(false);
            connection.setInstanceFollowRedirects(false);
            connection.setConnectTimeout(8000);connection.setReadTimeout(16000);
            connection.setRequestMethod("POST");connection.setDoOutput(true);
            connection.setRequestProperty("Content-Type","application/json");
            connection.setRequestProperty("Origin","https://xuanjunai.xin");
            connection.setRequestProperty("X-XJ-ACP","android-v1");
            if(bearer!=null){
                connection.setRequestProperty("Authorization","Bearer "+bearer);
                connection.setRequestProperty("X-Enterprise-Chat",chat);
            } else connection.setRequestProperty("Cookie",cookie);
            try(OutputStream out=connection.getOutputStream()){
                out.write(request.toString().getBytes(StandardCharsets.UTF_8));
            }
            if(connection.getResponseCode()==403)throw new SecurityException();
            if(connection.getResponseCode()!=200)return "执行端尚未连接，请在电脑上检查连接。";
            try(InputStream in=connection.getInputStream();ByteArrayOutputStream data=new ByteArrayOutputStream()){
                byte[] buf=new byte[4096];int n;
                while((n=in.read(buf))!=-1){
                    if(data.size()+n>65536)throw new IOException();
                    data.write(buf,0,n);
                }
                JSONObject response=new JSONObject(data.toString("UTF-8"));
                if(!id.equals(response.getString("id"))||!"2.0".equals(response.getString("jsonrpc")))throw new IOException();
                JSONObject result=response.getJSONObject("result");
                if(result.getInt("protocolVersion")!=1)throw new IOException();
                return "执行端已连接 · "+result.getJSONObject("agentInfo").getString("name");
            }
        } finally {connection.disconnect();}
    }
    public static void check(Activity activity,String bearer,String cookie,String chat){
        AlertDialog dialog=new AlertDialog.Builder(activity).setTitle("ACP 执行端").setMessage("正在检查连接…")
            .setPositiveButton("关闭",null).show();
        new Thread(()->{
            String message;
            try{message=handshake(bearer,cookie,chat);}
            catch(SecurityException e){message="请登录并确认当前账号权限。";}
            catch(Exception e){message="连接未确认，请稍后重试。";}
            String result=message;
            activity.runOnUiThread(()->{
                if(!activity.isDestroyed()&&!activity.isFinishing()&&dialog.isShowing())dialog.setMessage(result);
            });
        },"acp-connect").start();
    }
}
