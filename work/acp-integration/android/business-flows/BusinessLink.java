package com.xuanjun.enterprise;

import java.util.HashMap;
import java.util.UUID;
import java.util.function.Function;
import org.json.JSONArray;
import org.json.JSONObject;
import org.json.JSONException;

/** One live, already authorized enterprise order. No bearer or tenant data enters module JSON. */
final class BusinessLink implements Function<String,String> {
    /** Owned by one signed-in host. Never put credentials or file contents in these text maps. */
    static final class Drafts {
        private static final class Entry {
            final int remaining;
            final HashMap<String,String> fields;
            final String revision;
            Entry(int remaining,Entry previous,String revision){
                this.revision=revision;
                this.remaining=remaining;
                fields=new HashMap<>();
                if(previous!=null){
                    if(previous.remaining==remaining)fields.putAll(previous.fields);
                    previous.fields.clear();
                }
            }
        }
        private final HashMap<java.util.List<String>,Entry> entries=new HashMap<>();

        java.util.Map<String,String> open(String tenant,String member,String project,String grantRevision,
                                         String service,String reference,JSONArray freshRows)throws JSONException{
            if(!("copyright".equals(service)||"trademark".equals(service)))return null;
            for(String value:new String[]{tenant,member,project,reference})
                if(value==null||value.trim().isEmpty())return null;
            java.util.List<String> key=java.util.Arrays.asList(tenant,member,project,service,reference);
            Entry prior=entries.remove(key);
            int remaining;
            try{
                remaining=freshRows==null?0:grant(freshRows,service,reference);
            }catch(JSONException invalid){
                if(prior!=null)prior.fields.clear();
                throw invalid;
            }
            if(remaining<=0||grantRevision==null||grantRevision.trim().isEmpty()){
                if(prior!=null)prior.fields.clear();
                return null;
            }
            if(prior!=null&&!grantRevision.equals(prior.revision)){
                prior.fields.clear();
                prior=null;
            }
            Entry next=new Entry(remaining,prior,grantRevision);
            entries.put(key,next);
            return next.fields;
        }
        // Legacy services rows identify a paid order only. Never restore them as project drafts.
        private static final class OrderScope {
            final String project,revision;
            final int remaining;
            OrderScope(String project,String revision,int remaining){
                this.project=project;
                this.revision=revision;
                this.remaining=remaining;
            }
        }
        private static OrderScope orderScope(JSONArray rows,String service,String reference)throws JSONException{
            int remaining=grant(rows,service,reference);
            if(remaining<=0)return null;
            for(int i=0;i<rows.length();i++){
                JSONObject row=rows.getJSONObject(i);
                if(!reference.equals(row.opt("reference")))continue;
                long units=BusinessOrder.number(row,"units",0);
                long paidAt=BusinessOrder.number(row,"paid_at",0);
                long first=row.isNull("submitted")?0:BusinessOrder.number(row,"submitted",0);
                if(row.has("units")&&(units<remaining||units>Integer.MAX_VALUE)||
                   row.has("paid_at")&&paidAt<=0||paidAt>253402271999L||first>253402271999L)return null;
                // A legacy project value may invalidate a grant, but cannot create one.
                Object legacy=row.opt("project");
                if(legacy!=null&&legacy!=JSONObject.NULL&&!(legacy instanceof String))return null;
                String tag=legacy instanceof String?(String)legacy:null;
                String version=units+":"+paidAt+":"+first+":"+
                    (tag==null?"-1:":tag.length()+":"+tag)+":";
                if(row.has("projectId")||row.has("grantRevision")){
                    Object project=row.opt("projectId"),revision=row.opt("grantRevision");
                    if(!(project instanceof String)||!(revision instanceof String)||
                        ((String)project).trim().isEmpty()||((String)revision).trim().isEmpty())return null;
                    return new OrderScope("project:"+project,version+revision,remaining);
                }
                return paidAt>0?new OrderScope("order:"+reference,version,remaining):null;
            }
            return null;
        }
        java.util.Map<String,String> openOrder(String tenant,String member,String service,String reference,
                                              JSONArray rows)throws JSONException{
            OrderScope scope;
            try{scope=orderScope(rows,service,reference);}
            catch(JSONException malformed){
                discardOrder(tenant,member,service,reference);
                throw malformed;
            }
            if(scope==null){
                discardOrder(tenant,member,service,reference);
                return null;
            }
            // Direct reopen may precede the next full services reconciliation.
            for(java.util.List<String> key:new java.util.ArrayList<>(entries.keySet())){
                if(key.get(0).equals(tenant)&&key.get(1).equals(member)&&key.get(3).equals(service)&&
                   key.get(4).equals(reference)&&!key.get(2).equals(scope.project))
                    discard(tenant,member,key.get(2),service,reference);
            }
            return open(tenant,member,scope.project,scope.revision,service,reference,rows);
        }
        void discardOrder(String tenant,String member,String service,String reference){
            for(java.util.List<String> key:new java.util.ArrayList<>(entries.keySet())){
                if(key.get(0).equals(tenant)&&key.get(1).equals(member)&&key.get(3).equals(service)&&
                    key.get(4).equals(reference))discard(tenant,member,key.get(2),service,reference);
            }
        }
        void reconcileOrders(String tenant,String member,JSONArray rows){
            if(rows==null)return;
            for(java.util.List<String> key:new java.util.ArrayList<>(entries.keySet())){
                if(!key.get(0).equals(tenant)||!key.get(1).equals(member))continue;
                Entry saved=entries.get(key);
                OrderScope current;
                try{current=orderScope(rows,key.get(3),key.get(4));}
                catch(JSONException malformed){current=null;}
                if(current==null||current.remaining!=saved.remaining||!current.project.equals(key.get(2))||
                    !current.revision.equals(saved.revision))discard(tenant,member,key.get(2),key.get(3),key.get(4));
            }
        }
        void discard(String tenant,String member,String project,String service,String reference){
            Entry old=entries.remove(java.util.Arrays.asList(tenant,member,project,service,reference));
            if(old!=null)old.fields.clear();
        }
        boolean hasPendingText(){
            for(Entry draft:entries.values()){
                for(String text:draft.fields.values())
                    if(text!=null&&text.codePoints().anyMatch(cp->!Character.isSpaceChar(cp)&&!Character.isWhitespace(cp)&&cp>32&&cp!=0x85))return true;
            }
            return false;
        }
        void reconcile(String tenant,String member,String project,JSONArray freshRows){
            if(freshRows==null)return;
            java.util.Iterator<java.util.Map.Entry<java.util.List<String>,Entry>> iterator=entries.entrySet().iterator();
            while(iterator.hasNext()){
                java.util.Map.Entry<java.util.List<String>,Entry> saved=iterator.next();
                java.util.List<String> key=saved.getKey();
                if(!key.get(0).equals(tenant)||!key.get(1).equals(member)||!key.get(2).equals(project))continue;
                Entry draft=saved.getValue();
                int remaining;
                try{
                    remaining=grant(freshRows,key.get(3),key.get(4));
                }catch(JSONException malformed){
                    remaining=0;
                }
                if(remaining!=draft.remaining){
                    draft.fields.clear();
                    iterator.remove();
                }
            }
        }
        void clear(){
            for(Entry draft:entries.values())draft.fields.clear();
            entries.clear();
        }
    }
    interface Progress {
        // Call on the UI thread after case_status and a fresh services read.
        void complete(JSONObject receipt,JSONObject services);
    }
    interface Host {
        boolean active();
        void fill(String title);
        void wallet(String reference);
        default boolean queryProgress(String reference,Progress callback){return false;}
        default void showProgress(String message){}
        default boolean openCaseList(String reference,boolean statusAvailable){return false;}
        default boolean copyrightReceiptAvailable(){return false;}
        default String readCopyrightReceipt(String query){return null;}
        default String readTrademarkReceipt(String query){return null;}
        default boolean focusPreparedOrder(String reference,String title){return false;}
        default Function<String,String> trademarkImageSearch(String reference,String scope){return null;}
        default Function<String,String> trademarkSearch(String reference,String scope){return null;}
        default void orderChanged(){fill("");}
    }
    private final String service,ref,scope=UUID.randomUUID().toString();
    private final int remaining;
    private Host host;
    private Progress pendingProgress;
    private long submitted;
    private Drafts.OrderScope mountedGrant;
    private boolean grantBound;
    private JSONObject legacyGrant;
    private boolean sameGrant(JSONArray rows)throws JSONException{
        if(!grantBound)return grant(rows,service,ref)==remaining&&
            (legacyGrant==null||submissionStatus(legacyGrant,rows)==Submission.UNCHANGED);
        Drafts.OrderScope current=Drafts.orderScope(rows,service,ref);
        return mountedGrant!=null&&current!=null&&current.remaining==remaining&&
            mountedGrant.remaining==remaining&&mountedGrant.project.equals(current.project)&&
            mountedGrant.revision.equals(current.revision);
    }
    // A missing response is retryable. A fresh response with a different grant ends the view.
    private String awaitingFieldsId;
    private JSONObject awaitingOrder;
    boolean retainFieldReadback(String id,JSONObject before)throws JSONException{
        if(!preparationCurrent(id)||host==null||!host.active()||before==null||
           !ref.equals(before.opt("reference"))||!service.equals(before.opt("service"))||
           !sameGrant(new JSONArray().put(before)))return false;
        JSONObject snapshot=new JSONObject();
        for(String key:new String[]{"service","reference","remaining","units","paid_at","submitted","projectId","grantRevision","project"})
            if(before.has(key))snapshot.put(key,before.get(key));
        awaitingOrder=snapshot;
        awaitingFieldsId=id;
        return true;
    }
    // Foreground recovery only. File selection and new submissions still require the original grant.
    boolean recheckOnResume(JSONObject services)throws JSONException{
        if(host!=null&&host.active()&&preparationCurrent(awaitingFieldsId)&&awaitingOrder!=null&&services!=null){
            JSONArray rows=services.optJSONArray("items");
            if(submissionStatus(awaitingOrder,rows)==Submission.RECEIVED){
                for(int i=0;i<rows.length();i++){
                    JSONObject row=rows.getJSONObject(i);
                    if(ref.equals(row.opt("reference"))&&java.util.Objects.equals(awaitingOrder.opt("project"),row.opt("project")))
                        return true;
                }
            }
        }
        return recheckGrant(services);
    }
    boolean recheckGrant(JSONObject services)throws JSONException{
        if(host==null)return false;
        if(!host.active()){revoke();return false;}
        if(services==null||services.optJSONArray("items")==null)return false;
        if(sameGrant(services.getJSONArray("items")))return true;
        Host previous=host;
        revoke();
        previous.orderChanged();
        return false;
    }
    void enableProgress(JSONObject services)throws JSONException{
        submitted=0;
        pendingProgress=null;
        if(host==null||services==null)return;
        JSONArray rows=services.getJSONArray("items");
        if(!grantBound&&legacyGrant==null){
            for(int i=0;i<rows.length();i++){
                JSONObject row=rows.getJSONObject(i);
                if(!ref.equals(row.opt("reference")))continue;
                grantBound=row.has("projectId")||row.has("grantRevision")||row.has("paid_at");
                if(grantBound)mountedGrant=Drafts.orderScope(rows,service,ref);
                else{
                    legacyGrant=new JSONObject();
                    for(String key:new String[]{"service","reference","remaining","units","submitted","project"})
                        if(row.has(key))legacyGrant.put(key,row.get(key));
                }
                break;
            }
        }
        if(!sameGrant(rows)||(!Boolean.TRUE.equals(services.opt("caseStatusAvailable"))&&
            !canListCases(service,ref,services)))return;
        for(int i=0;i<rows.length();i++){
            JSONObject order=rows.getJSONObject(i);
            if(ref.equals(order.opt("reference"))&&!order.isNull("submitted"))
                submitted=BusinessOrder.number(order,"submitted",0);
        }
    }
    enum Submission { UNCONFIRMED, UNCHANGED, RECEIVED, REFUNDED, CHANGED }

    static boolean hasSubmittedCase(JSONObject list,String service,String reference,String request,String title){
        return hasSubmittedCase(list,service,reference,request,title,false);
    }
    static boolean hasSubmittedCase(JSONObject list,String service,String reference,String request,String title,boolean requireBinding){
        if(list==null||!service.equals(list.opt("service"))||!reference.equals(list.opt("reference"))||
           request==null||request.trim().isEmpty()||title==null||title.trim().isEmpty())return false;
        java.util.HashSet<String> ids=new java.util.HashSet<>();
        boolean found=false;
        try{
            JSONArray rows=list.getJSONArray("items");
            for(int i=0;i<rows.length();i++){
                JSONObject row=rows.getJSONObject(i);
                Object id=row.opt("caseId");
                long time=BusinessOrder.number(row,"submitted",0);
                if(!(id instanceof String)||((String)id).trim().isEmpty()||!ids.add((String)id)||
                   time<=0||time>253402271999L)return false;
                if(request.equals(id)&&title.equals(row.opt("title")))found=!requireBinding||Boolean.TRUE.equals(row.opt("fieldBound"));
            }
            return found;
        }catch(JSONException malformed){return false;}
    }
    static boolean submissionReceipt(JSONObject order,JSONObject reply){
        if(order==null||reply==null||!(order.opt("reference") instanceof String)||
            order.optString("reference").trim().isEmpty()||
            !("copyright".equals(order.opt("service"))||"trademark".equals(order.opt("service")))||
            !order.opt("reference").equals(reply.opt("reference"))||
            (reply.has("service")&&!order.opt("service").equals(reply.opt("service"))))return false;
        try{
            long submitted=BusinessOrder.number(reply,"submitted",0);
            return submitted>0&&submitted<=253402271999L;
        }catch(JSONException invalid){return false;}
    }

    static boolean canOpenOrder(JSONObject displayed,JSONArray fresh,String service,String reference){
        if(displayed==null||service==null||reference==null||
           !service.equals(displayed.opt("service"))||!reference.equals(displayed.opt("reference"))||
           !"available".equals(displayed.opt("state"))||submissionStatus(displayed,fresh)!=Submission.UNCHANGED)return false;
        try{
            if(grant(fresh,service,reference)<=0)return false;
            if(displayed.has("projectId")||displayed.has("grantRevision")||displayed.has("paid_at"))
                return Drafts.orderScope(fresh,service,reference)!=null;
            return true; // Legacy order-only screens cannot restore a project draft.
        }catch(JSONException invalid){return false;}
    }
    static Submission submissionStatus(JSONObject before,JSONArray rows){
        if(before==null||rows==null||!(before.opt("reference") instanceof String))return Submission.UNCONFIRMED;
        JSONObject current=null;
        for(int i=0;i<rows.length();i++){
            JSONObject row=rows.optJSONObject(i);
            if(row==null)return Submission.UNCONFIRMED;
            if(!before.opt("reference").equals(row.opt("reference")))continue;
            if(current!=null)return Submission.UNCONFIRMED;
            current=row;
        }
        if(current==null)return Submission.UNCONFIRMED;
        for(String field:new String[]{"service","units","paid_at","projectId","grantRevision","project"}){
            if(!java.util.Objects.equals(before.opt(field),current.opt(field)))return Submission.CHANGED;
        }
        if("refunded".equals(current.opt("state")))return Submission.REFUNDED;
        try{
            long previous=BusinessOrder.number(before,"remaining",0);
            long left=BusinessOrder.number(current,"remaining",-1);
            if(previous<1||left<0)return Submission.UNCONFIRMED;
            if(left==previous&&"available".equals(current.opt("state"))&&
                java.util.Objects.equals(before.opt("submitted"),current.opt("submitted")))return Submission.UNCHANGED;
            if(left==previous-1&&(left==0?"submitted":"available").equals(current.opt("state"))&&
                submissionReceipt(before,current))return Submission.RECEIVED;
            return Submission.CHANGED;
        }catch(JSONException malformed){return Submission.UNCONFIRMED;}
    }

    static String progressLabel(String state){
        switch(state){
            case "received":return "办理方已收件";
            case "processing":return "办理中";
            case "needs_material":return "需补充材料";
            case "completed":return "办理完成";
            case "rejected":return "未通过";
            default:return "状态待核";
        }
    }
    private static String progressTime(long seconds){
        return java.time.Instant.ofEpochSecond(seconds).atOffset(java.time.ZoneOffset.ofHours(8))
            .format(java.time.format.DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm"));
    }
    // The submitted-order page also covers exhausted orders. Its source must be a fresh services reply.
    static boolean canListCases(String service,String reference,JSONObject catalog){
        if(catalog==null||reference==null||reference.trim().isEmpty()||
           !("copyright".equals(service)||"trademark".equals(service))||
           !(Boolean.TRUE.equals(catalog.opt("ipCaseListAvailable"))||Boolean.TRUE.equals(catalog.opt("ipCasesAvailable"))))
            return false;
        JSONArray rows=catalog.optJSONArray("items");
        boolean found=false;
        try{
            for(int i=0;rows!=null&&i<rows.length();i++){
                JSONObject row=rows.getJSONObject(i);
                if(!reference.equals(row.opt("reference")))continue;
                long stamp=BusinessOrder.number(row,"submitted",0);
                if(found||!service.equals(row.opt("service"))||stamp<=0||stamp>253402271999L||
                   !("available".equals(row.opt("state"))||"submitted".equals(row.opt("state"))))return false;
                found=true;
            }
        }catch(JSONException invalid){return false;}
        return found;
    }
    static String orderProgress(String service,String reference,JSONObject services,JSONObject result){
        String unavailable="未取得相符的原订单，请刷新后重试。";
        if(!("copyright".equals(service)||"trademark".equals(service))||
            reference==null||reference.trim().isEmpty()||services==null)return unavailable;
        JSONArray rows=services.optJSONArray("items");
        if(rows==null)return unavailable;
        JSONObject order=null;
        for(int i=0;i<rows.length();i++){
            JSONObject row=rows.optJSONObject(i);
            if(row==null)return unavailable;
            if(!reference.equals(row.opt("reference")))continue;
            if(order!=null||!service.equals(row.opt("service")))return unavailable;
            order=row;
        }
        if(order==null)return unavailable;
        if("refunded".equals(order.opt("state")))return "已退款，使用权限已收回。";
        if(!("submitted".equals(order.opt("state"))||"available".equals(order.opt("state"))))return unavailable;
        try{
            long received=BusinessOrder.number(order,"submitted",0);
            if(received<=0||received>253402271999L)return unavailable;
            String platform="平台已收件 · "+progressTime(received)+"（北京时间）";
            if(!Boolean.TRUE.equals(services.opt("caseStatusAvailable"))||!matchesBusinessReceipt(order,result))
                return platform+"\n办理方回执待核实。";
            return platform+"\n"+progressLabel(result.getString("state"))+
                "\n办理方回执 "+result.getString("receipt")+"\n"+progressTime(result.getLong("updated"))+"（北京时间）";
        }catch(JSONException invalid){return unavailable;}
    }
    private void finishProgress(JSONObject result,JSONObject services){
        if(host==null)return;
        if(!host.active()){revoke();return;}
        String unavailable="未取得相符的办理方回执，进度待核实。";
        try{
            if(services==null||services.optJSONArray("items")==null){
                host.showProgress(unavailable);
                return;
            }
            JSONArray rows=services.getJSONArray("items");
            JSONObject order=null;
            if(sameGrant(rows)){
                for(int i=0;i<rows.length();i++){
                    JSONObject row=rows.getJSONObject(i);
                    if(ref.equals(row.opt("reference")))order=row;
                }
            }
            if(order==null||order.isNull("submitted")||BusinessOrder.number(order,"submitted",0)!=submitted){
                Host previous=host;
                revoke();
                previous.orderChanged();
                return;
            }
            long units=BusinessOrder.number(order,"units",0);
            boolean multiple=units>remaining&&units-remaining>1;
            if((multiple||result==null)&&canListCases(service,ref,services)&&
               host.openCaseList(ref,Boolean.TRUE.equals(services.opt("ipCasesAvailable"))))return;
            host.showProgress("原订单 "+ref+" · 已提交申请的办理进度\n"+orderProgress(service,ref,services,result));
        }catch(JSONException invalid){host.showProgress(unavailable);}
    }
    private boolean queryProgress(){
        if(submitted<=0)return false;
        if(pendingProgress!=null)return true;
        Progress request=new Progress(){
            @Override public void complete(JSONObject receipt,JSONObject services){
                if(pendingProgress!=this)return;
                pendingProgress=null;
                finishProgress(receipt,services);
            }
        };
        pendingProgress=request;
        try{
            if(host.queryProgress(ref,request))return true;
        }catch(RuntimeException unavailable){
            // The host could not schedule the read. Allow a retry from the order.
        }
        pendingProgress=null;
        return false;
    }
    private volatile String currentPreparation;
    boolean preparationCurrent(String id){
        return id!=null&&!id.isEmpty()&&id.equals(currentPreparation);
    }
    private final HashMap<String,String> applied=new HashMap<>();
    private static final String DENIED="{\"ok\":false,\"state\":\"denied\"}";
    BusinessLink(String service,String ref,int remaining,Host host){
        if(!("trademark".equals(service)||"copyright".equals(service))||
            ref==null||ref.trim().isEmpty()||remaining<=0||host==null)throw new IllegalArgumentException();
        this.service=service;this.ref=ref;this.remaining=remaining;this.host=host;
    }
    // Match the Windows request for the same paid unit, including retries after remount.
    static String caseRequestId(String service,String reference,int remaining){
        if(!("copyright".equals(service)||"trademark".equals(service))||
            reference==null||reference.trim().isEmpty()||remaining<1)throw new IllegalArgumentException();
        for(int i=0;i<reference.length();i++)
            if(Character.isISOControl(reference.charAt(i)))throw new IllegalArgumentException();
        String payload="xj-case-v1\n"+service+"\n"+remaining+"\n"+reference;
        return sha256(payload.getBytes(java.nio.charset.StandardCharsets.UTF_8));
    }
    private static String sha256(byte[] input){
        try{
            byte[] bytes=java.security.MessageDigest.getInstance("SHA-256").digest(input);
            StringBuilder hex=new StringBuilder(64);
            for(byte value:bytes){
                hex.append(Character.forDigit((value&255)>>>4,16));
                hex.append(Character.forDigit(value&15,16));
            }
            return hex.toString();
        }catch(java.security.NoSuchAlgorithmException unavailable){
            throw new IllegalStateException(unavailable);
        }
    }
    static void verifySavedDelivery(java.io.InputStream source,byte[] document,
            java.util.function.BooleanSupplier active)throws java.io.IOException{
        if(source==null||document==null||document.length==0)throw new java.io.IOException("missing delivery");
        byte[] buffer=new byte[40960];
        try{
            int offset=0;
            while(offset<document.length){
                if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
                int count=source.read(buffer,0,Math.min(buffer.length,document.length-offset));
                if(count<=0)throw new java.io.IOException("short delivery");
                for(int i=0;i<count;i++)
                    if(buffer[i]!=document[offset+i])throw new java.io.IOException("delivery mismatch");
                offset+=count;
            }
            if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
            if(source.read()!=-1)throw new java.io.IOException("extended delivery");
            if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
        }finally{java.util.Arrays.fill(buffer,(byte)0);}
    }
    private static void requireDeliveryScope(String service,String reference,String caseId,String receipt){
        if(!"copyright".equals(service)&&!"trademark".equals(service))throw new IllegalArgumentException();
        for(String v:new String[]{reference,caseId})
            if(v==null||v.trim().isEmpty()||v.chars().anyMatch(Character::isISOControl))throw new IllegalArgumentException();
        if(reference.length()>180||caseId.length()>100||!validReceiptNumber(receipt)||
            receipt.equals(reference)||receipt.equals(caseId))throw new IllegalArgumentException();
    }
    static void confirmDelivery(String service,String reference,String caseId,String receipt,byte[] document,
            java.util.function.BooleanSupplier active,MaterialSender sender)throws Exception{
        if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
        requireDeliveryScope(service,reference,caseId,receipt);
        JSONObject scope=new JSONObject().put("service",service).put("reference",reference)
            .put("caseId",caseId).put("receipt",receipt);
        JSONObject row=sender.send(new JSONObject(scope.toString()).put("action","ip_delivery_open"));
        if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
        for(java.util.Iterator<String> keys=scope.keys();keys.hasNext();){
            String k=keys.next();
            if(!scope.get(k).equals(row.opt(k)))throw new JSONException("delivery changed");
        }
        if(!Integer.valueOf(document.length).equals(row.opt("size"))||
           !sha256(document).equals(row.opt("sha256")))throw new JSONException("document changed");
        if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
    }
    static byte[] readDelivery(String service,String reference,String caseId,String receipt,
            java.util.function.BooleanSupplier active,MaterialSender sender)throws Exception{
        requireDeliveryScope(service,reference,caseId,receipt);
        JSONObject scope=new JSONObject().put("service",service).put("reference",reference)
            .put("caseId",caseId).put("receipt",receipt);
        byte[] data=null;
        boolean verified=false;
        try{
            for(int offset=0;;){
                if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
                JSONObject body=new JSONObject(scope.toString()).put("action",data==null?"ip_delivery_open":"ip_delivery_chunk");
                if(data!=null)body.put("offset",offset);
                JSONObject row=sender.send(body);
                if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
                for(java.util.Iterator<String> keys=scope.keys();keys.hasNext();){
                    String k=keys.next();
                    if(!scope.get(k).equals(row.opt(k)))throw new JSONException("delivery scope");
                }
                if(data==null){
                    int size=(Integer)row.get("size");
                    if(size<5||size>15*1024*1024||!((String)row.get("sha256")).matches("[0-9a-f]{64}")||
                        ((String)row.get("binding")).trim().isEmpty())throw new JSONException("delivery manifest");
                    for(String k:new String[]{"size","sha256","binding"})scope.put(k,row.get(k));
                    data=new byte[size];
                    continue;
                }
                int count=Math.min(40960,data.length-offset);
                String encoded=(String)row.get("data");
                if(!Integer.valueOf(offset).equals(row.opt("offset"))||encoded.length()!=4*((count+2)/3))
                    throw new JSONException("delivery offset");
                byte[] part=java.util.Base64.getDecoder().decode(encoded);
                try{
                    if(part.length!=count)throw new JSONException("delivery length");
                    System.arraycopy(part,0,data,offset,count);
                }finally{java.util.Arrays.fill(part,(byte)0);}
                offset+=count;
                if(offset==data.length)break;
            }
            if(!"%PDF-".equals(new String(data,0,5,java.nio.charset.StandardCharsets.US_ASCII))||
                !sha256(data).equals(scope.get("sha256")))throw new JSONException("delivery digest");
            if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
            verified=true;
            return data;
        }finally{if(!verified&&data!=null)java.util.Arrays.fill(data,(byte)0);}
    }
    interface MaterialSender {
        JSONObject send(JSONObject body)throws Exception;
    }
    private static boolean validReceiptNumber(String value){
        return value!=null&&!value.isEmpty()&&value.length()<=100&&value.equals(value.trim())&&
            value.codePoints().noneMatch(c->c!=' '&&(Character.isISOControl(c)||Character.isSpaceChar(c)||
                Character.getType(c)==Character.FORMAT||Character.getType(c)==Character.PRIVATE_USE||
                Character.getType(c)==Character.SURROGATE));
    }
    static JSONObject transferMaterial(String service,String reference,String caseId,String kind,String correction,
                                       byte[] content,java.util.function.BooleanSupplier active,MaterialSender sender)throws Exception{
        if("fields".equals(kind))throw new IllegalArgumentException();
        return transferBoundMaterial(service,reference,caseId,kind,correction,content,active,sender);
    }
    // Same restricted field schema and ordinal key order as the Windows client.
    private static String fieldJson(Object value)throws JSONException{
        if(value instanceof JSONObject){
            JSONObject map=(JSONObject)value;
            java.util.TreeSet<String> keys=new java.util.TreeSet<>();
            for(java.util.Iterator<String> it=map.keys();it.hasNext();)keys.add(it.next());
            java.util.StringJoiner out=new java.util.StringJoiner(",","{","}");
            for(String key:keys)out.add(fieldJson(key)+":"+fieldJson(map.get(key)));
            return out.toString();
        }
        if(value instanceof JSONArray){
            JSONArray rows=(JSONArray)value;
            java.util.StringJoiner out=new java.util.StringJoiner(",","[","]");
            for(int i=0;i<rows.length();i++)out.add(fieldJson(rows.get(i)));
            return out.toString();
        }
        if(value instanceof Boolean||value instanceof Integer)return value.toString();
        if(!(value instanceof String))throw new IllegalArgumentException();
        String text=(String)value;
        if(text.codePoints().anyMatch(c->(c<32&&c!='\n'&&c!='\r'&&c!='\t')||Character.getType(c)==Character.SURROGATE))
            throw new IllegalArgumentException();
        return "\""+text.replace("\\","\\\\").replace("\"","\\\"").replace("\n","\\n")
            .replace("\r","\\r").replace("\t","\\t")+"\"";
    }
    static JSONObject transferPreparedFields(JSONObject cases,boolean available,String service,String reference,String caseId,
            String title,JSONObject fields,java.util.function.BooleanSupplier active,MaterialSender sender)throws Exception{
        if(!available||!active.getAsBoolean()||fields==null||!hasSubmittedCase(cases,service,reference,caseId,title,true))
            throw new IllegalArgumentException();
        byte[] bytes=preparedBytes(service,reference,caseId,title,fields);
        try{
            try{return transferBoundMaterial(service,reference,caseId,"fields",null,bytes,active,sender);}
            catch(java.net.SocketTimeoutException|java.net.SocketException|java.io.EOFException lost){
                if(Thread.currentThread().isInterrupted()||!active.getAsBoolean())throw lost;
                // Reopen once by the same id, never repeat the case registration.
                return transferBoundMaterial(service,reference,caseId,"fields",null,bytes,active,sender);
            }
        }finally{java.util.Arrays.fill(bytes,(byte)0);}
    }
    static String registrationDigest(String service,String reference,String caseId,String title,JSONObject fields)throws JSONException{
        byte[] bytes=preparedBytes(service,reference,caseId,title,fields);
        try{return sha256(bytes);}finally{java.util.Arrays.fill(bytes,(byte)0);}
    }
    private static boolean validApplicationText(String value,boolean multiline){
        if(value==null||value.isEmpty())return false;
        boolean visible=false;
        for(int i=0;i<value.length();){
            int cp=value.codePointAt(i),kind=Character.getType(cp);
            i+=Character.charCount(cp);
            if(Character.isSpaceChar(cp)||Character.isWhitespace(cp)||cp==0x85){
                if(!multiline&&(kind!=Character.SPACE_SEPARATOR||i==1||i==value.length()))return false;
                continue;
            }
            switch(kind){
                case Character.CONTROL:case Character.FORMAT:case Character.SURROGATE:
                case Character.PRIVATE_USE:case Character.UNASSIGNED:return false;
                case Character.NON_SPACING_MARK:case Character.COMBINING_SPACING_MARK:
                case Character.ENCLOSING_MARK:break;
                default:visible=true;
            }
        }
        return visible;
    }
    private static byte[] preparedBytes(String service,String reference,String caseId,String title,JSONObject fields)throws JSONException{
        JSONObject form=new JSONObject(fields.toString());
        String extra="copyright".equals(service)?"code version complete ownership description aiUsage":"contact address agent categories";
        String[] keys=("service reference title applicant applicantType "+extra).split(" ");
        if(form.length()!=keys.length||!service.equals(form.opt("service"))||
            !reference.equals(form.opt("reference"))||!title.equals(form.opt("title")))throw new IllegalArgumentException();
        for(String key:keys){
            if("categories".equals(key)){
                JSONArray rows=form.getJSONArray(key);
                if(rows.length()==0)throw new IllegalArgumentException();
                for(int i=0;i<rows.length();i++){
                    JSONObject row=rows.getJSONObject(i);
                    if(row.length()!=2||!(row.opt("category") instanceof Integer))throw new IllegalArgumentException();
                    JSONArray items=row.getJSONArray("items");
                    for(int j=0;j<items.length();j++)if(!(items.opt(j) instanceof String)||!validApplicationText(items.getString(j),false))throw new IllegalArgumentException();
                }
            }else if("agent".equals(key)?!Boolean.FALSE.equals(form.opt(key)):!(form.opt(key) instanceof String))
                throw new IllegalArgumentException();
        }
        String textKeys="copyright".equals(service)?"title applicant version description":"title applicant applicantType contact address";
        for(String key:textKeys.split(" "))if(!validApplicationText(form.getString(key),"description".equals(key)))throw new IllegalArgumentException();
        if("copyright".equals(service))form.put("description",form.getString("description").replace("\r\n","\n").replace('\r','\n'));
        return fieldJson(form.put("caseId",caseId)).getBytes(java.nio.charset.StandardCharsets.UTF_8);
    }
    private static JSONObject transferBoundMaterial(String service,String reference,String caseId,String kind,String correction,
                                       byte[] content,java.util.function.BooleanSupplier active,MaterialSender sender)throws Exception{
        final int block=40*1024;
        boolean valid="fields".equals(kind)?("copyright".equals(service)||"trademark".equals(service)):
            "copyright".equals(service)?("original".equals(kind)||"signed".equals(kind)):
            "trademark".equals(service)&&"artwork".equals(kind);
        if(!valid||content==null||content.length==0||content.length>15*1024*1024||
            reference==null||reference.length()>180||caseId==null||caseId.length()>100||
            correction!=null&&(!validReceiptNumber(correction)||
                correction.equals(reference)||correction.equals(caseId)))
            throw new IllegalArgumentException();
        for(String value:new String[]{reference,caseId,correction==null?"initial":correction})
            if(value.trim().isEmpty()||value.chars().anyMatch(Character::isISOControl))throw new IllegalArgumentException();
        String digest=sha256(content);
        String stable=String.join("\n","xj-material-v1",service,reference,caseId,kind,correction==null?"":correction,digest);
        String requestId=sha256(stable.getBytes(java.nio.charset.StandardCharsets.UTF_8));
        JSONObject metadata=new JSONObject().put("service",service).put("reference",reference)
            .put("caseId",caseId).put("kind",kind).put("size",content.length).put("sha256",digest).put("requestId",requestId);
        if(correction!=null)metadata.put("correctionReceipt",correction);
        int offset=0;
        String action="ip_material_open";
        while(true){
            if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
            JSONObject body=new JSONObject(metadata.toString()).put("action",action);
            int count=Math.min(block,content.length-offset);
            if("ip_material_chunk".equals(action)){
                byte[] part=java.util.Arrays.copyOfRange(content,offset,offset+count);
                try{body.put("offset",offset).put("data",java.util.Base64.getUrlEncoder().encodeToString(part));}
                finally{java.util.Arrays.fill(part,(byte)0);}
            }
            JSONObject result=sender.send(body);
            if(!active.getAsBoolean())throw new java.util.concurrent.CancellationException();
            if(result==null||result.has("correctionReceipt")!=(correction!=null))throw new JSONException("material scope");
            for(java.util.Iterator<String> keys=metadata.keys();keys.hasNext();){
                String key=keys.next();
                if(!metadata.get(key).equals(result.opt(key)))throw new JSONException("material mismatch");
            }
            long received=BusinessOrder.number(result,"received",-1);
            if(received<0||received>content.length||received!=content.length&&received%block!=0)
                throw new JSONException("material offset");
            String state=result.getString("state");
            if("received".equals(state)){
                Object proof=result.opt("receipt");
                if(received!=content.length||!(proof instanceof String)||!validReceiptNumber((String)proof)||
                    proof.equals(reference)||
                    proof.equals(caseId)||proof.equals(requestId)||proof.equals(correction))throw new JSONException("material receipt");
                return result;
            }
            if("pending".equals(state)){
                if(received!=content.length)throw new JSONException("pending offset");
                if("ip_material_finish".equals(action))return result;
                action="ip_material_finish";
                continue;
            }
            if(!"uploading".equals(state)||"ip_material_chunk".equals(action)&&received!=offset+count)
                throw new JSONException("material progress");
            if("ip_material_finish".equals(action))return result;
            offset=(int)received;
            action=offset==content.length?"ip_material_finish":"ip_material_chunk";
        }
    }
    // The enterprise service reports order progress, not official filing acceptance.
    static boolean matchesMaterialOnly(JSONObject order,JSONObject entry,JSONObject reply){
        if(order==null||entry==null||reply==null||!"material_only".equals(reply.opt("state"))||
           reply.has("receipt")||reply.has("officialSummary")||!(reply.opt("summary") instanceof String)||
           reply.optString("summary").trim().isEmpty())return false;
        try{
            long first=BusinessOrder.number(order,"submitted",0),stamp=BusinessOrder.number(entry,"submitted",0);
            long updated=BusinessOrder.number(reply,"updated",0);
            return ("copyright".equals(order.opt("service"))||"trademark".equals(order.opt("service")))&&
                order.getString("service").equals(reply.opt("service"))&&
                ("available".equals(order.opt("state"))||"submitted".equals(order.opt("state")))&&
                !order.getString("reference").trim().isEmpty()&&order.getString("reference").equals(reply.opt("reference"))&&
                !entry.getString("caseId").trim().isEmpty()&&entry.getString("caseId").equals(reply.opt("caseId"))&&
                first>0&&stamp>=first&&stamp==BusinessOrder.number(reply,"submitted",0)&&updated>=stamp&&updated<=253402271999L;
        }catch(JSONException invalid){return false;}
    }
    static boolean matchesBusinessReceipt(JSONObject order, JSONObject result){
        if(order==null||result==null)return false;
        Object service=order.opt("service"),reference=order.opt("reference");
        if(!("submitted".equals(order.opt("state"))||"available".equals(order.opt("state")))||
            !("copyright".equals(service)||"trademark".equals(service))||
            !(reference instanceof String)||((String)reference).trim().isEmpty()||
            !reference.equals(result.opt("reference"))||!service.equals(result.opt("service")))return false;
        Object receipt=result.opt("receipt");
        if(!(receipt instanceof String))return false;
        String number=(String)receipt;
        if(!validReceiptNumber(number))return false;
        try{
            long submitted=BusinessOrder.number(order,"submitted",0);
            long updated=BusinessOrder.number(result,"updated",0);
            if(submitted<=0||updated<submitted||updated>253402271999L)return false;
            if(number.equals(reference)||number.equals(result.opt("caseId")))return false;
            if(result.has("caseId")){
                Object id=result.opt("caseId");
                long stamp=BusinessOrder.number(result,"submitted",0);
                if(!(id instanceof String)||((String)id).trim().isEmpty()||
                   ((String)id).chars().anyMatch(Character::isISOControl)||stamp<submitted||stamp>updated)return false;
            }else if(order.has("units")){
                long units=BusinessOrder.number(order,"units",0);
                long remaining=BusinessOrder.number(order,"remaining",-1);
                if(remaining<0||units-remaining!=1)return false;
            }
        }catch(JSONException invalid){return false;}
        Object state=result.opt("state");
        return "received".equals(state)||"processing".equals(state)||"needs_material".equals(state)||
            "completed".equals(state)||"rejected".equals(state);
    }
    static int grant(JSONArray rows,String service,String ref)throws JSONException{
        if(rows==null||ref==null||ref.trim().isEmpty()||
            !("copyright".equals(service)||"trademark".equals(service)))return 0;
        int count=0;
        boolean found=false;
        for(int i=0;i<rows.length();i++){
            JSONObject row=rows.getJSONObject(i);
            if(!ref.equals(row.opt("reference")))continue;
            if(found||!service.equals(row.opt("service"))||!"available".equals(row.opt("state")))return 0;
            found=true;
            long n=BusinessOrder.number(row,"remaining",0);
            if(n>Integer.MAX_VALUE)return 0;
            if(row.has("units")){
                long units=BusinessOrder.number(row,"units",0);
                if(units<n||units>Integer.MAX_VALUE)return 0;
            }
            count=(int)n;
        }
        return count;
    }
    // Capture before user confirmation. A second preparation with the same title is a new decision.
    String confirmedPreparation(String title,JSONArray rows,java.util.function.BiPredicate<String,JSONArray> captured){
        String id=currentPreparation;
        if(id==null||captured==null||!captured.test(title,rows)||!id.equals(currentPreparation)||
           !captureMaterialCheck(title).test(title,rows))return null;
        return id;
    }
    java.util.function.BiPredicate<String,JSONArray> captureMaterialCheck(String title){
        String preparation=currentPreparation;
        return (currentTitle,rows)->{
            if(host==null)return false;
            if(!host.active()){
                revoke();
                return false;
            }
            if(preparation==null||!preparation.equals(currentPreparation)||rows==null||
                title==null||!title.equals(currentTitle)||!title.equals(applied.get(preparation)))return false;
            try{
                return sameGrant(rows);
            }catch(JSONException invalid){
                return false;
            }
        };
    }
    private Function<String,String> searchProvider(){
        if(host==null||!"trademark".equals(service))return null;
        try{return host.trademarkSearch(ref,scope);}
        catch(RuntimeException unavailable){return null;}
    }
    private Function<String,String> imageProvider(){
        if(host==null||!"trademark".equals(service))return null;
        try{return host.trademarkImageSearch(ref,scope);}catch(RuntimeException e){return null;}
    }
    private String search(JSONObject input,String id)throws JSONException{
        if(!"trademark".equals(service)||id.trim().isEmpty()||!(input.opt("name") instanceof String)||
            !(input.opt("category") instanceof Integer))return DENIED;
        int category=input.getInt("category");
        String name=input.getString("name");
        JSONArray items=input.optJSONArray("items");
        if(name.trim().isEmpty()||category<1||category>45||items==null||items.length()==0)return DENIED;
        for(int i=0;i<items.length();i++)
            if(!(items.opt(i) instanceof String)||items.getString(i).trim().isEmpty())return DENIED;
        boolean visual=input.has("gray64");
        if(visual&&(!(input.opt("gray64") instanceof String)||input.getString("gray64").length()!=5464||!Boolean.TRUE.equals(input.opt("consent"))))return DENIED;
        Function<String,String> provider=visual?imageProvider():searchProvider();
        String unavailable=new JSONObject().put("ok",false).put("state","unavailable").put("service",service)
            .put("scope",scope).put("requestId",id).toString();
        if(provider==null)return unavailable;
        JSONObject query=new JSONObject().put("action","risk").put("service",service).put("scope",scope)
            .put("requestId",id).put("name",name).put("category",category).put("items",items);
        try{
            if(Boolean.TRUE.equals(input.opt("consent")))query.put("consent",true);
            if(visual)query.put("gray64",input.getString("gray64")).put("consent",true);
            String raw=provider.apply(query.toString());
            if(host==null||!host.active()||(visual?imageProvider():searchProvider())==null||raw==null||raw.length()>8192)return unavailable;
            JSONObject reply=new JSONObject(raw);
            if(!Boolean.TRUE.equals(reply.opt("ok"))||!"candidates".equals(reply.opt("state"))||
                !scope.equals(reply.opt("scope"))||!service.equals(reply.opt("service"))||
                !id.equals(reply.opt("requestId"))||!name.equals(reply.opt("name"))||
                !Integer.valueOf(category).equals(reply.opt("category"))||
                reply.has("reference")&&!ref.equals(reply.opt("reference")))return unavailable;
            JSONArray echoed=reply.optJSONArray("items");
            if(echoed==null||echoed.length()!=items.length())return unavailable;
            for(int i=0;i<items.length();i++)
                if(!items.getString(i).equals(echoed.opt(i)))return unavailable;
            return raw;
        }catch(JSONException|RuntimeException failure){return unavailable;}
    }
    private String officialReceipt(String number,String id)throws JSONException{
        if(number.trim().isEmpty()||!number.equals(number.trim())||number.equals(ref)||
            number.chars().anyMatch(Character::isISOControl)||id.trim().isEmpty())return DENIED;
        String identifier="copyright".equals(service)?"flowSerial":"applicationNumber";
        JSONObject query=new JSONObject().put("action","receipt").put("service",service)
            .put("reference",ref).put("scope",scope).put("requestId",id).put(identifier,number);
        try{
            String raw="copyright".equals(service)?host.readCopyrightReceipt(query.toString()):
                host.readTrademarkReceipt(query.toString());
            if(host==null||!host.active()){revoke();return DENIED;}
            if("copyright".equals(service)&&(!id.equals(currentPreparation)||!host.copyrightReceiptAvailable()))return null;
            if(raw==null||raw.length()>8192)return null;
            JSONObject reply=new JSONObject(raw);
            if(!Boolean.TRUE.equals(reply.opt("ok"))||!"verified".equals(reply.opt("state"))||
                !service.equals(reply.opt("service"))||!ref.equals(reply.opt("reference"))||
                !scope.equals(reply.opt("scope"))||!id.equals(reply.opt("requestId"))||
                !number.equals(reply.opt(identifier))||reply.optJSONObject("evidence")==null)return null;
            return raw;
        }catch(JSONException|RuntimeException missing){return null;}
    }
    void revoke(){legacyGrant=null;awaitingOrder=null;awaitingFieldsId=null;pendingProgress=null;host=null;currentPreparation=null;applied.clear();}
    @Override public String apply(String raw){
        try{
            if(host==null)return DENIED;
            if(!host.active()){
                revoke();
                return DENIED;
            }
            if(raw==null||raw.length()>8192)return DENIED;
            JSONObject in=new JSONObject(raw);
            for(String key:new String[]{"action","service","reference","requestId","scope","title","applicationNumber"})
                if(in.has(key)&&!(in.opt(key) instanceof String))return DENIED;
            String action=in.getString("action"),id=in.optString("requestId","");
            if(id.length()>128||id.chars().anyMatch(Character::isISOControl)||
                in.has("service")&&!service.equals(in.opt("service"))||
                in.has("reference")&&!ref.equals(in.opt("reference"))||
                (!"scope".equals(action)||!in.optString("scope","").isEmpty())&&
                !scope.equals(in.opt("scope")))return DENIED;
            String state="available",message="当前订单可用。";
            switch(action){
            case "scope":break;
            case "risk":return search(in,id);
            case "prepare":
                String title=in.getString("title").trim();
                if(id.trim().isEmpty()||title.isEmpty()||title.length()>160||
                    title.matches("(?s).*\\p{Cntrl}.*"))return DENIED;
                if(applied.containsKey(id)){
                    if(!id.equals(currentPreparation)||!title.equals(applied.get(id)))return DENIED;
                }else{
                    if(applied.size()>=128)return DENIED;
                    host.fill(title);
                    currentPreparation=id;
                    applied.put(id,title);
                }
                state="prepared";message="已回填原申请名称，未提交或扣次。";break;
            case "review_order":
                if(!ref.equals(in.opt("reference"))||id.isEmpty()||!id.equals(currentPreparation)||!applied.containsKey(id))return DENIED;
                state=host.focusPreparedOrder(ref,applied.get(id))?"focused":"unavailable";
                message="focused".equals(state)?"已定位原订单。":"此入口未连接原单，请从企业服务打开本次订单。";break;
            case "invalidate":
                if(!ref.equals(in.opt("reference"))||!id.equals(currentPreparation))return DENIED;
                currentPreparation=null;
                host.fill("");
                state="invalidated";
                message="材料已变更，请重新核对。";
                break;
            case "receipt":
                if(!ref.equals(in.opt("reference")))return DENIED;
                if(in.has("flowSerial")&&(!"copyright".equals(service)||!id.equals(currentPreparation)||
                    in.has("applicationNumber")))return DENIED;
                if(in.has("flowSerial")&&host.copyrightReceiptAvailable()){
                    if(!(in.opt("flowSerial") instanceof String))return DENIED;
                    String official=officialReceipt(in.getString("flowSerial"),id);
                    if(official!=null)return official;
                }
                if("trademark".equals(service)&&in.has("applicationNumber")){
                    String official=officialReceipt(in.getString("applicationNumber"),id);
                    if(official!=null)return official;
                }
                if(!in.has("applicationNumber")&&!in.has("flowSerial")&&queryProgress()){
                    state="querying";message="已请求查询原订单办理进度。";
                }else{
                    state="unknown";message="尚未核实官方受理状态。";
                }
                break;
            case "wallet":
                if(!ref.equals(in.opt("reference")))return DENIED;
                pendingProgress=null;
                host.wallet(ref);state="opening";message="正在打开同一订单。";break;
            default:return DENIED;
            }
            return new JSONObject().put("ok",true).put("service",service).put("scope",scope)
                .put("requestId",id).put("reference",ref).put("remaining",remaining)
                .put("state",state).put("message",message).put("verified",false)
                .put("copyrightReceiptAvailable","copyright".equals(service)&&host!=null&&host.copyrightReceiptAvailable())
                .put("imageAvailable","scope".equals(action)&&imageProvider()!=null).put("riskAvailable","scope".equals(action)&&searchProvider()!=null).toString();
        }catch(JSONException|IllegalArgumentException invalid){return DENIED;}
    }
}
