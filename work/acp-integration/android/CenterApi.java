package com.xuanjun.mobile;

import java.net.URL;
import javax.net.ssl.HttpsURLConnection;
import java.io.*;
import java.nio.charset.StandardCharsets;
import org.json.JSONObject;

public final class CenterApi {
    public static String service(String id){
        switch(id){
            case "chat":return "聊天服务";
            case "optimization":return "功能优化";
            case "patent":return "专利申请";
            case "copyright":return "软著申请";
            case "trademark":return "商标申请";
            case "geo":return "GEO 优化";
            case "maintenance":return "系统维护";
            default:return id;
        }
    }
    private CenterApi(){}
    public static final class AccessDenied extends SecurityException {}
    public static JSONObject post(boolean partner,String bearer,String action,String[] args) throws Exception{
        JSONObject body=new JSONObject().put("action",action);
        if(!partner&&action.equals("request_reset")){
            return request("https://xuanjunai.xin/customer/center/api/request_reset",false,null,
                    new JSONObject().put("email",args[1]));
        }
        if(!partner&&("enterprise_reset_request".equals(action)||"enterprise_reset_verify".equals(action)
                ||"enterprise_reset_complete".equals(action))){
            JSONObject recovery=new JSONObject();
            for(int i=0;i<args.length;i+=2)recovery.put(args[i],args[i+1]);
            return request("https://xuanjunai.xin/customer/center/api/"+action,false,null,recovery);
        }
        for(int i=0;i<args.length;i+=2){
            if((partner&&"amount".equals(args[i]))||"after".equals(args[i])||"seats".equals(args[i])||(!partner&&"submit_case".equals(action)&&"expectedRemaining".equals(args[i]))||(!partner&&"service_order".equals(action)&&"expectedNetFee".equals(args[i]))||"expectedStored".equals(args[i])||"expectedAmount".equals(args[i])||"periodEnd".equals(args[i])||"due".equals(args[i])||"price".equals(args[i])||"units".equals(args[i])||"seq".equals(args[i]))
                body.put(args[i],Long.parseLong(args[i+1]));
            else if("useStoredBalance".equals(args[i])||"visible".equals(args[i])||"pinned".equals(args[i])||"allowed".equals(args[i])||"consent".equals(args[i]))
                body.put(args[i],Boolean.parseBoolean(args[i+1]));
            else if(!partner&&"call_invite".equals(action)&&("memberIds".equals(args[i])||"expertIds".equals(args[i])))
                body.put(args[i],new org.json.JSONArray(args[i+1]));
            else if("project".equals(args[i])&&args[i+1]==null)body.put(args[i],JSONObject.NULL);
            else body.put(args[i],args[i+1]);
        }
        return request(partner?"https://xuanjunai.xin/customer/center/api/partner":
            "https://xuanjunai.xin/customer/center/api/enterprise",partner,bearer,body);
    }
    public static JSONObject ipMaterial(String bearer,JSONObject body)throws Exception{
        String action=body.getString("action");
        if(!"ip_delivery_open".equals(action)&&!"ip_delivery_chunk".equals(action)&&!"ip_material_open".equals(action)&&!"ip_material_chunk".equals(action)&&!"ip_material_finish".equals(action))
            throw new IllegalArgumentException("INVALID_MATERIAL_ACTION");
        return request("https://xuanjunai.xin/customer/center/api/enterprise",false,bearer,body);
    }
    public static JSONObject chatFile(String bearer,JSONObject body)throws Exception{
        return request("https://xuanjunai.xin/customer/center/api/chat-files",false,bearer,body);
    }
    public static JSONObject meeting(String bearer,JSONObject body)throws Exception{
        if(bearer==null||bearer.isEmpty())throw new IllegalArgumentException("INVALID_MEETING_AUTHORITY");
        switch(body.getString("action")){
            case "call_candidates":case "call_history":case "call_invite":case "call_check":case "call_start":case "call_join":
            case "call_consent":case "call_signal":case "call_poll":case "call_leave":
                return request("https://xuanjunai.xin/customer/center/api/enterprise",false,bearer,body);
            default:throw new IllegalArgumentException("INVALID_MEETING_ACTION");
        }
    }
    public interface ReplyPart {void accept(String delta);}
    private static final class StreamInterrupted extends IOException {}
    public static String streamReply(String bearer,String chat,String reference,ReplyPart view)throws Exception{
        long[] cursor={0};
        for(int attempt=0;;attempt++){
            try{
                return streamReplyFrom(bearer,chat,reference,cursor,view);
            }catch(java.net.SocketTimeoutException|java.net.SocketException|StreamInterrupted transientError){
                if(attempt>=1)throw transientError;
                Thread.sleep(300);
            }
        }
    }
    private static String streamReplyFrom(String bearer,String chat,String reference,long[] cursor,ReplyPart view)throws Exception{
        JSONObject body=new JSONObject().put("action","chat_stream").put("chat",chat)
            .put("reference",reference).put("after",cursor[0]);
        HttpsURLConnection connection=(HttpsURLConnection)new URL(
            "https://xuanjunai.xin/customer/center/api/enterprise").openConnection();
        try{
            connection.setConnectTimeout(10000);connection.setReadTimeout(30000);
            connection.setUseCaches(false);connection.setInstanceFollowRedirects(false);
            connection.setRequestMethod("POST");connection.setDoOutput(true);
            connection.setRequestProperty("Content-Type","application/json");
            connection.setRequestProperty("Accept","application/x-ndjson");
            connection.setRequestProperty("Origin","https://xuanjunai.xin");
            connection.setRequestProperty("Authorization","Bearer "+bearer);
            try(OutputStream out=connection.getOutputStream()){
                out.write(body.toString().getBytes(StandardCharsets.UTF_8));
            }
            if(connection.getResponseCode()!=200||connection.getContentType()==null||
                !connection.getContentType().startsWith("application/x-ndjson"))throw new IOException("Invalid stream");
            try(BufferedReader reader=new BufferedReader(new InputStreamReader(connection.getInputStream(),StandardCharsets.UTF_8))){
                long index=cursor[0];
                int total=0;
                String line;
                while((line=reader.readLine())!=null){
                    JSONObject part=new JSONObject(line);
                    if(!chat.equals(part.getString("chat"))||!reference.equals(part.getString("reference")))
                        throw new IOException("Invalid reply scope");
                    if(part.optBoolean("retry")){
                        if(part.getLong("index")!=index||part.has("delta"))throw new IOException("Invalid retry cursor");
                        throw new StreamInterrupted();
                    }
                    if(part.has("done")){
                        String state=part.getString("done");
                        if(part.getLong("index")!=index||part.has("delta")||
                                !("completed".equals(state)||"failed".equals(state)||"cancelled".equals(state)))
                            throw new IOException("Invalid terminal reply");
                        return state;
                    }
                    String delta=part.getString("delta");
                    if(part.getLong("index")!=++index||delta.isEmpty()||(total+=delta.length())>65536)
                        throw new IOException("Invalid reply part");
                    cursor[0]=index;
                    view.accept(delta);
                }
            }
        }finally{connection.disconnect();}
        return null;
    }
    private static JSONObject request(String endpoint,boolean partner,String bearer,JSONObject body)throws Exception{
        HttpsURLConnection c=(HttpsURLConnection)new URL(endpoint).openConnection();
        try{
            c.setConnectTimeout(10000);c.setReadTimeout(20000);
            c.setUseCaches(false);c.setInstanceFollowRedirects(false);
            c.setRequestMethod("POST");c.setDoOutput(true);
            c.setRequestProperty("Content-Type","application/json");
            c.setRequestProperty("Origin","https://xuanjunai.xin");
            if(!partner&&"update_brand".equals(body.optString("action")))c.setRequestProperty("X-Enterprise-Brand","1");
            if(partner)c.setRequestProperty("X-XJ-Partner","android-v1");
            if(bearer!=null)c.setRequestProperty("Authorization","Bearer "+bearer);
            try(OutputStream out=c.getOutputStream()){out.write(body.toString().getBytes(StandardCharsets.UTF_8));}
            int status=c.getResponseCode();
            if(status==403||(!partner&&status==401))throw new AccessDenied();
            if(status!=200)throw new IOException();
            try(InputStream in=c.getInputStream();ByteArrayOutputStream data=new ByteArrayOutputStream()){
                byte[] buf=new byte[4096];int n;
                while((n=in.read(buf))!=-1){
                    if(data.size()+n>4096000)throw new IOException();
                    data.write(buf,0,n);
                }
                return new JSONObject(data.toString("UTF-8"));
            }
        }finally{c.disconnect();}
    }
}
