package com.xuanjun.customer.review;

import android.app.Activity;
import java.io.IOException;
import java.util.Arrays;
import java.util.List;
import java.util.function.BooleanSupplier;
import java.util.function.Consumer;

// One direct turn. Only the four selected provider transports see body bytes.
final class CustomerTurn {
    private final Activity activity;
    private final String account;
    private final CustomerSettings.Selection selection;
    private final BooleanSupplier current;
    private final BooleanSupplier authority;
    private final Runnable expired;
    private final EmployeeRole employee;
    private final CustomerTransport transport;
    boolean allowTextTool;
    CustomerToolPicker toolPicker;
    private volatile CustomerTransport toolTransport;
    private volatile boolean cancelled;
    private volatile boolean dispatched;
    BooleanSupplier beforeDispatch;
    Runnable cancelledBeforeSend;
    Runnable afterTurn;
    TopicUsage meter;
    String usageKind="对话",usageRequest;
    CustomerTransport.Result invoke(CustomerTransport route,byte[] body,Consumer<String> delta,
            String kind,String requestId)throws IOException{
        if(meter==null)return route.send(body,null,delta);
        return meter.invoke(route,body,delta,kind,requestId);
    }
    boolean dispatched(){return dispatched;}
    CustomerTurn(Activity activity,String account,CustomerSettings.Selection selection,BooleanSupplier current,
                 BooleanSupplier authority,Runnable expired){
        this(activity,account,selection,current,authority,expired,null);
    }
    CustomerTurn(Activity activity,String account,CustomerSettings.Selection selection,BooleanSupplier current,
                 BooleanSupplier authority,Runnable expired,EmployeeRole employee){
        this.activity=activity;this.account=account;this.selection=selection;this.current=current;
        this.authority=authority;this.expired=expired;this.employee=employee;
        transport=new CustomerTransport(selection.profile,this::active);
    }
    private boolean foreground(){return !cancelled&&current.getAsBoolean();}
    private boolean authorized(){
        if(!foreground())return false;
        if(authority==null||authority.getAsBoolean())return foreground();
        activity.runOnUiThread(()->{if(foreground())expired.run();});
        return false;
    }
    private boolean active(){
        if(!foreground())return false;
        try{return CustomerSettings.isCurrent(activity,account,selection);}
        catch(Exception unavailable){return false;}
    }
    synchronized void cancel(){
        cancelled=true;
        if(toolPicker!=null)activity.runOnUiThread(()->toolPicker.cancel(this));
        CustomerTransport next=toolTransport;
        if(next!=null)new Thread(next::cancel,"U1-close-tool").start();
        // Disconnect can block in a TLS provider and must not stall the UI.
        new Thread(transport::cancel,"U1-close-direct").start();
    }
    private final java.util.ArrayList<String> toolReceipts=new java.util.ArrayList<>();
    private java.math.BigInteger known=java.math.BigInteger.ZERO;
    private boolean incompleteUsage;
    private void noteToolReceipt(CustomerTransport.Result result){
        toolReceipts.add("第 "+(toolReceipts.size()+1)+" 笔 · "+receipt(result));
        if(result.usage==null)incompleteUsage=true;
        else known=known.add(java.math.BigInteger.valueOf(result.usage.total));
    }
    boolean allUsageKnown(CustomerTransport.Result result){return !incompleteUsage&&result.usage!=null;}
    String toolSummary(){
        if(toolReceipts.isEmpty())return "";
        StringBuilder text=new StringBuilder();
        for(String one:toolReceipts)text.append('\n').append(one);
        if(incompleteUsage&&known.signum()==0)return text.append("\n本问总量待核").toString();
        return text.append(incompleteUsage?"\n本问已知 ":"\n本问合计 ").append(known).append(" Token")
            .append(incompleteUsage?"，总量待核":"").toString();
    }
    void start(List<String> history,String question,boolean streaming,Consumer<String> delta,
               Consumer<CustomerTransport.Result> finished,Consumer<String> failed){
        start(history,question,streaming,java.util.Collections.emptyList(),delta,finished,failed);
    }
    void start(List<String> history,String question,boolean streaming,List<CustomerFiles.Item> files,Consumer<String> delta,
               Consumer<CustomerTransport.Result> finished,Consumer<String> failed){
        new Thread(()->{
            byte[] body=null;
            boolean savingRequest=false;
            boolean reviewing=false;
            try{
                if(!active())throw new IOException();
                CustomerTransport.Profile profile=selection.profile;
                Long max=profile.protocol==CustomerTransport.Protocol.CLAUDE?selection.maxTokens:null;
                if(!files.isEmpty()&&!authorized())return;
                List<CustomerPayload.Attachment> ready=files.isEmpty()?java.util.Collections.emptyList():
                    CustomerFiles.confirmed(activity,files,this::active);
                body=CustomerPayload.text(profile,max,history,question,streaming,ready);
                if(employee!=null){
                    byte[] plain=body;
                    try{body=employee.bind(profile.protocol,plain);}
                    finally{Arrays.fill(plain,(byte)0);}
                }
                boolean tools=allowTextTool&&toolPicker!=null&&meter!=null;
                if(tools){
                    byte[] plain=body;
                    try{body=CustomerToolFrames.declare(profile,plain);}
                    finally{Arrays.fill(plain,(byte)0);}
                }
                if(!authorized())return;
                if(!active())throw new IOException();
                savingRequest=beforeDispatch!=null;
                if(savingRequest&&!beforeDispatch.getAsBoolean()){
                    activity.runOnUiThread(()->{if(foreground())failed.accept("本机草稿状态未更新，未发送。请重开聊天重试。");});
                    return;
                }
                synchronized(this){
                    if(!active())throw new IOException("Connection changed before dispatch");
                    dispatched=true;
                }
                Consumer<String> append=part->activity.runOnUiThread(()->{
                    if(active()&&delta!=null)delta.accept(part);
                });
                CustomerTransport.Result reply=invoke(transport,body,append,usageKind,usageRequest);
                java.util.HashSet<String> seen=new java.util.HashSet<>();
                while(tools&&reply.toolComplete&&(reply.actualModel==null||profile.model.equals(reply.actualModel))){
                    reviewing=true;
                    noteToolReceipt(reply);
                    if(!active())throw new IOException("Selection changed");
                    if(!authorized())return;
                    CustomerToolFrames calls=CustomerToolFrames.read(profile,reply,seen);
                    List<String> values=new java.util.ArrayList<>();
                    String destination=profile.model+" · "+new java.net.URL(profile.endpoint).getHost()+
                        (reply.actualModel==null?"（本笔未报告实际型号）":"");
                    for(int index=1;index<=calls.count();index++){
                        if(!active())throw new IOException("Selection changed");
                        String value=toolPicker.review(activity,this,this::active,this::authorized,destination,index,calls.count());
                        if(value==null){
                            activity.runOnUiThread(()->{if(foreground())failed.accept("已取消本轮工具回传。草稿保留，未续发。"+toolSummary());});
                            return;
                        }
                        values.add(value);
                    }
                    if(!active())throw new IOException("Selection changed");
                    if(!authorized())return;
                    byte[] previous=body;
                    try{body=calls.continueWith(previous,values);}
                    finally{Arrays.fill(previous,(byte)0);values.clear();}
                    synchronized(this){
                        if(!active())throw new IOException("Selection changed");
                        toolTransport=new CustomerTransport(profile,this::active);
                    }
                    reviewing=false;
                    try{
                        reply=invoke(toolTransport,body,append,"工具续发",null);
                    }catch(IOException|RuntimeException missing){
                        incompleteUsage=true;
                        toolReceipts.add("第 "+(toolReceipts.size()+1)+" 笔 · 工具续发未取得完整回执，用量待核");
                        throw missing;
                    }
                }
                final CustomerTransport.Result result=reply;
                if(!toolReceipts.isEmpty())noteToolReceipt(result);
                if(!authorized())return;
                activity.runOnUiThread(()->{
                    if(!foreground())return;
                    if(active())finished.accept(result);else failed.accept("连接已变更，未采用回包。");
                });
            }catch(CustomerToolPicker.AccessChanged changed){
                // authorized() handles expiry. Do not overwrite it with a cancellation message.
                return;
            }catch(Exception unavailable){
                final String error=reviewing?"未能核对本轮工具请求或 UTF-8 文本。未续发，草稿已保留。"+toolSummary():
                    dispatched?"未确认厂商的完整回包。实际型号及用量待核，请先核对厂商记录。"+toolSummary():
                    files.isEmpty()?"未发送，请核对模型连接和输出设置。":"附件格式不支持、已变化或无法读取，整条未发送。请重新选择。";
                activity.runOnUiThread(()->{if(foreground())failed.accept(error);});
            }finally{
                try{
                    if(savingRequest&&!dispatched&&cancelledBeforeSend!=null)cancelledBeforeSend.run();
                }finally{
                    if(body!=null)Arrays.fill(body,(byte)0);
                    if(afterTurn!=null)activity.runOnUiThread(afterTurn);
                }
            }
        },"U1-direct").start();
    }
    static String receipt(CustomerTransport.Result result){
        String actual=result.actualModel==null||result.actualModel.isEmpty()?"厂商未报告实际型号":"实际型号 "+result.actualModel;
        CustomerTransport.Usage used=result.usage;
        if(used==null)return actual+" · 用量待核";
        if(used.input==null||used.output==null)
            return actual+" · 合计 "+used.total+" Token（未分输入和输出）";
        return actual+" · 输入 "+used.input+"，输出 "+used.output+
            (used.thinking!=null&&used.thinking>0?"，思考 "+used.thinking:"")+
            (used.tool!=null&&used.tool>0?"，工具 "+used.tool:"")+"，合计 "+used.total+" Token";
    }

    /** Local per-topic receipts. No prompts, responses, endpoint addresses, files or credentials. */
    static final class TopicUsage {
        final android.content.SharedPreferences journal,legacy;
        final String model,oldPrefix;
        final boolean free;
        volatile boolean storageFailed;
        TopicUsage(Activity activity,String account,UnifiedMembership member,String topic,
                   CustomerSettings.Selection selected){
            String org=member==null?"":member.org;
            String oldScope=account+"\n"+org+"\n"+topic;
            String grant=member==null?"":member.id+"\n"+member.revision;
            model=selected.profile.model;
            free=selected.profile.freeZone();
            oldPrefix=digest(oldScope)+".";
            String scope=digest(oldScope+"\n"+grant+"\n"+selected.draftScope);
            journal=activity.getSharedPreferences("u1-topic-usage-"+scope.replace('/','_'),0);
            // Old voice records never stored the member or grant revision.
            // A new grant for the same organisation cannot inherit those records.
            legacy=member==null?activity.getSharedPreferences("u1-voice-usage",0):null;
        }
        static String digest(String value){
            try{return android.util.Base64.encodeToString(java.security.MessageDigest.getInstance("SHA-256")
                .digest(value.getBytes(java.nio.charset.StandardCharsets.UTF_8)),android.util.Base64.NO_WRAP);}
            catch(java.security.NoSuchAlgorithmException impossible){throw new IllegalStateException(impossible);}
        }
        CustomerTransport.Result invoke(CustomerTransport route,byte[] body,Consumer<String> delta,
                                       String kind,String original)throws IOException{
            String id=original==null?java.util.UUID.randomUUID().toString():original;
            long time=System.currentTimeMillis();
            write(id,time,kind,null,null);
            CustomerTransport.Result reply=route.send(body,null,delta,trace->write(id,time,kind,trace,null));
            write(id,time,kind,reply.providerRequestId,reply);
            return reply;
        }
        private void write(String id,long time,String kind,String ref,CustomerTransport.Result result){
            try{
                synchronized(TopicUsage.class){
                    String prior=journal.getString(id,null);
                    org.json.JSONObject record=prior==null?new org.json.JSONObject().put("model",model)
                        .put("free",free).put("time",time).put("kind",kind):new org.json.JSONObject(prior);
                    if(!record.isNull("total"))return;
                    if(ref!=null&&!ref.isEmpty())record.put("reference",ref);
                    if(result!=null){
                        record.put("status",result.status).put("actual",result.actualModel)
                            .put("complete",result.complete).put("toolComplete",result.toolComplete);
                        if(result.usage!=null)record.put("total",result.usage.total).put("input",result.usage.input)
                            .put("output",result.usage.output).put("thinking",result.usage.thinking).put("tool",result.usage.tool);
                    }
                    record.put("pending",record.isNull("total"));
                    if(!journal.edit().putString(id,record.toString()).commit())storageFailed=true;
                }
            }catch(Exception error){storageFailed=true;}
        }
        private void read(java.util.Map<String,org.json.JSONObject> rows,android.content.SharedPreferences source,boolean old){
            for(java.util.Map.Entry<String,?> pair:source.getAll().entrySet()){
                if(old&&!pair.getKey().startsWith(oldPrefix))continue;
                try{
                    org.json.JSONObject row=new org.json.JSONObject((String)pair.getValue());
                    if(!model.equals(row.opt("model"))||!Boolean.valueOf(free).equals(row.opt("free")))continue;
                    String id=old?pair.getKey().substring(oldPrefix.length()):pair.getKey();
                    String ref=row.optString("reference","");
                    String key=ref.isEmpty()?"local:"+id:"upstream:"+ref;
                    row.put("id",id);
                    org.json.JSONObject previous=rows.get(key);
                    if(previous==null||previous.isNull("total")&&!previous.optBoolean("conflict"))rows.put(key,row);
                    else if(!row.isNull("total")&&!previous.optBoolean("conflict")){
                        for(String field:new String[]{"total","input","output","thinking","tool","actual"}){
                            if(previous.isNull(field)||row.isNull(field)||previous.optString(field).equals(row.optString(field)))continue;
                            previous.remove("total");
                            previous.put("conflict",true);
                            break;
                        }
                        if(!previous.optBoolean("conflict")&&previous.isNull("input")&&!row.isNull("input"))rows.put(key,row);
                    }
                }catch(Exception error){storageFailed=true;}
            }
        }
        String describe(boolean details){
            java.util.Map<String,org.json.JSONObject> rows=new java.util.LinkedHashMap<>();
            read(rows,journal,false);
            if(legacy!=null)read(rows,legacy,true);
            java.util.ArrayList<org.json.JSONObject> ordered=new java.util.ArrayList<>(rows.values());
            ordered.sort((one,two)->Long.compare(two.optLong("time"),one.optLong("time")));
            java.math.BigInteger known=java.math.BigInteger.ZERO;
            int pending=0;
            StringBuilder body=new StringBuilder();
            java.text.DateFormat date=java.text.DateFormat.getDateTimeInstance();
            for(org.json.JSONObject row:ordered){
                long total=row.optLong("total",-1);
                if(total<0)pending++;
                else known=known.add(java.math.BigInteger.valueOf(total));
                if(!details)continue;
                body.append("\n\n").append(date.format(new java.util.Date(row.optLong("time"))))
                    .append(" · ").append(row.optString("kind","语音转文字")).append("\n")
                    .append(total<0?"用量待核":total+" Token");
                if(row.optBoolean("conflict"))body.append(" · 同一回执数据不一致");
                if(total>=0&&!row.isNull("input")&&!row.isNull("output"))
                    body.append(" · 输入 ").append(row.optLong("input")).append(" · 输出 ").append(row.optLong("output"));
                if(total>=0&&row.optLong("thinking")>0)body.append(" · 思考 ").append(row.optLong("thinking"));
                if(total>=0&&row.optLong("tool")>0)body.append(" · 工具 ").append(row.optLong("tool"));
                if(!row.isNull("actual")&&!model.equals(row.optString("actual")))
                    body.append("\n实际返回 ").append(row.optString("actual"));
                if(row.has("status"))body.append("\nHTTP ").append(row.optInt("status"));
                if(row.has("complete"))body.append(row.optBoolean("toolComplete")?" · 工具请求":
                    row.optBoolean("complete")?" · 回复完整":" · 回复未完成");
                body.append("\n请求号 ").append(row.optString("id"));
                if(row.has("reference"))body.append("\n回执号 ").append(row.optString("reference"));
            }
            String summary=rows.isEmpty()?(storageFailed?"本话题用量未能读取":"当前连接暂无本话题用量记录"):pending==rows.size()?"用量待核 "+pending+" 笔":
                (pending==0&&!storageFailed?"合计 ":"已知 ")+known+" Token"+(pending==0?"":" · 待核 "+pending+" 笔");
            if(storageFailed)summary+=" · 本机记录不完整";
            return details?model+" · "+(free?"免费算力":"本人连接计费")+"\n"+summary+body:summary;
        }
    }
}
