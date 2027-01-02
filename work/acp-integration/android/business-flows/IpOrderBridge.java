package com.xuanjun.enterprise;

import android.app.Activity;
import android.content.Intent;
import android.view.View;
import java.util.Map;
import java.util.function.BiConsumer;
import java.util.function.Consumer;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** One instance per signed-in company workspace. The host owns authentication and transport. */
public final class IpOrderBridge {
    public interface Actions extends BusinessLink.Host {
        java.util.List<String> readLocalImage(android.graphics.Bitmap image);
    }
    private final BusinessLink.Drafts drafts=new BusinessLink.Drafts();
    private BusinessLink active;
    private View view;
    private boolean software;

    private static JSONObject originalOrder(JSONObject displayed,JSONObject envelope){
        if(displayed==null||envelope==null)return null;
        JSONObject catalog=envelope.optJSONObject("catalog");
        String ref=displayed.optString("reference"),service=displayed.optString("service");
        if(!BusinessLink.canListCases(service,ref,catalog)||Boolean.FALSE.equals(catalog.opt("rightsAvailable")))return null;
        JSONArray rows=catalog.optJSONArray("items");
        for(int i=0;i<rows.length();i++){
            JSONObject row=rows.optJSONObject(i);
            if(row==null||!ref.equals(row.opt("reference")))continue;
            for(String key:new String[]{"projectId","grantRevision","paid_at","submitted"})
                if(!java.util.Objects.equals(displayed.opt(key),row.opt(key)))return null;
            return row;
        }
        return null;
    }

    public static JSONArray cases(JSONObject displayed,JSONObject envelope){
        JSONObject order=originalOrder(displayed,envelope);
        if(order==null)return null;
        JSONObject reply=envelope.optJSONObject("reply");
        if(reply==null||!order.optString("reference").equals(reply.opt("reference"))||
           !order.optString("service").equals(reply.opt("service")))return null;
        JSONArray cases=reply.optJSONArray("items");
        if(cases==null)return null;
        java.util.Set<String> ids=new java.util.HashSet<>();
        for(int i=0;i<cases.length();i++){
            JSONObject row=cases.optJSONObject(i);
            if(row==null||!(row.opt("caseId") instanceof String)||!(row.opt("title") instanceof String))return null;
            String id=row.optString("caseId");
            if(id.trim().isEmpty()||!ids.add(id)||id.chars().anyMatch(Character::isISOControl)||
               row.optString("title").trim().isEmpty()||row.optLong("submitted",0)<=0)return null;
        }
        return cases;
    }

    public static String receipt(JSONObject displayed,JSONObject entry,JSONObject envelope){
        JSONObject order=originalOrder(displayed,envelope);
        if(order==null||entry==null||!Boolean.TRUE.equals(envelope.optJSONObject("catalog").opt("ipCasesAvailable")))return null;
        JSONObject proof=envelope.optJSONObject("reply");
        if(proof==null||!entry.optString("caseId").equals(proof.opt("caseId"))||
           entry.optLong("submitted",0)!=proof.optLong("submitted",-1))return null;
        if(BusinessLink.matchesMaterialOnly(order,entry,proof))
            return "办理方回执待核实。\n材料签收记录\n"+proof.optString("summary");
        if(!BusinessLink.matchesBusinessReceipt(order,proof))return null;
        String status=BusinessLink.progressLabel(proof.optString("state"))+"\n办理方回执 "+proof.optString("receipt");
        if(!proof.optString("officialSummary").isEmpty())status+="\n官方回执\n"+proof.optString("officialSummary");
        if(!proof.optString("summary").isEmpty())status+="\n材料签收记录\n"+proof.optString("summary");
        return status;
    }

    public static String deliveryReceipt(JSONObject order,JSONObject entry,JSONObject reply){
        if(receipt(order,entry,reply)==null||!Boolean.TRUE.equals(reply.optJSONObject("catalog").opt("ipDeliveryAvailable")))return null;
        JSONObject proof=reply.optJSONObject("reply");
        if(!"completed".equals(proof.opt("state"))||!BusinessLink.matchesBusinessReceipt(originalOrder(order,reply),proof))return null;
        return proof.optString("receipt");
    }

    public interface DeliverySource { JSONObject read(JSONObject body)throws Exception; }

    public static String materialReceipt(JSONObject order,JSONObject entry,JSONObject envelope){
        if(receipt(order,entry,envelope)==null)return null;
        JSONObject proof=envelope.optJSONObject("reply");
        if(!BusinessLink.matchesBusinessReceipt(originalOrder(order,envelope),proof))return null;
        String state=proof.optString("state");
        boolean correction="needs_material".equals(state);
        if(!correction&&!"processing".equals(state)&&!"received".equals(state))return null;
        JSONObject catalog=envelope.optJSONObject("catalog");
        if(!Boolean.TRUE.equals(catalog.opt(correction?"ipCorrectionsAvailable":"ipMaterialsAvailable")))return null;
        return proof.optString("receipt");
    }

    public static String materialFile(android.content.ContentResolver resolver,android.net.Uri uri,
            String kind,String expected,JSONObject order,JSONObject entry,String notice,
            java.util.function.BooleanSupplier current,DeliverySource sender)throws Exception{
        if(uri==null||!"content".equals(uri.getScheme())||!current.getAsBoolean())throw new java.io.IOException();
        byte[] bytes=null;
        try{
            try(java.io.InputStream input=resolver.openInputStream(uri)){
                if(input==null)throw new java.io.IOException();
                if("artwork".equals(kind)){
                    bytes=TrademarkFlow.readArtwork(input);
                    android.graphics.BitmapFactory.Options options=new android.graphics.BitmapFactory.Options();
                    options.inJustDecodeBounds=true;
                    android.graphics.BitmapFactory.decodeByteArray(bytes,0,bytes.length,options);
                    TrademarkFlow.previewSample(options.outWidth,options.outHeight);
                }else{
                    java.io.ByteArrayOutputStream output=new java.io.ByteArrayOutputStream();
                    byte[] block=new byte[16384];
                    for(int n;(n=input.read(block))!=-1;){
                        if(!current.getAsBoolean()||n==0||output.size()+n>15*1024*1024)throw new java.io.IOException();
                        output.write(block,0,n);
                    }
                    bytes=output.toByteArray();
                    CopyrightFlow.Rules.fingerprint(new java.io.ByteArrayInputStream(bytes));
                }
            }
            if(!current.getAsBoolean())throw new java.io.IOException();
            String digest=BusinessLink.sha256(bytes);
            if(expected==null)return digest;
            if(!digest.equals(expected)||sender==null)throw new java.io.IOException();
            JSONObject response=BusinessLink.transferMaterial(order.getString("service"),order.getString("reference"),
                entry.getString("caseId"),kind,notice,bytes,current,sender::read);
            return "received".equals(response.opt("state"))?response.getString("receipt"):null;
        }finally{if(bytes!=null)java.util.Arrays.fill(bytes,(byte)0);}
    }

    /** Reuse the original delivery contract; no bytes are kept in the Activity or the draft. */
    public static void saveDelivery(String service,String ref,String id,String receipt,
            android.content.ContentResolver resolver,android.net.Uri uri,
            java.util.function.BooleanSupplier current,DeliverySource source)throws Exception{
        if(uri==null||!"content".equals(uri.getScheme())||!current.getAsBoolean())throw new java.io.IOException();
        byte[] bytes=BusinessLink.readDelivery(service,ref,id,receipt,current,source::read);
        try{
            CopyrightFlow.Rules.deliveryPdf(bytes);
            BusinessLink.confirmDelivery(service,ref,id,receipt,bytes,current,source::read);
            if(!current.getAsBoolean())throw new java.io.IOException();
            try(java.io.OutputStream out=resolver.openOutputStream(uri,"wt")){
                if(out==null)throw new java.io.IOException();
                for(int pos=0;pos<bytes.length;pos+=40960){
                    if(!current.getAsBoolean())throw new java.io.IOException();
                    out.write(bytes,pos,Math.min(40960,bytes.length-pos));
                }
                out.flush();
            }
            if(!current.getAsBoolean())throw new java.io.IOException();
            try(java.io.InputStream saved=resolver.openInputStream(uri)){
                BusinessLink.verifySavedDelivery(saved,bytes,current);
            }
        }finally{java.util.Arrays.fill(bytes,(byte)0);}
    }

    public View open(Activity activity, String tenant, String member, String service,
                     JSONObject displayed, JSONObject fresh, Actions actions,
                     BiConsumer<String,Consumer<String>> lookup) throws JSONException {
        if(active!=null||activity==null||activity.isFinishing()||activity.isDestroyed()||
           displayed==null||fresh==null||actions==null||!actions.active()||
           Boolean.FALSE.equals(fresh.opt("rightsAvailable")))return null;
        String ref=displayed.optString("reference","");
        JSONArray rows=fresh.optJSONArray("items");
        int remaining=BusinessLink.grant(rows,service,ref);
        if(remaining<=0||!BusinessLink.canOpenOrder(displayed,rows,service,ref))return null;
        Map<String,String> draft=drafts.openOrder(tenant,member,service,ref,rows);
        if(draft==null)return null;
        BusinessLink link=new BusinessLink(service,ref,remaining,actions);
        active=link;
        software="copyright".equals(service);
        try {
            link.enableProgress(fresh);
            view=software?CopyrightFlow.createWithDraft(activity,link,draft):
                TrademarkFlow.createWithDraft(activity,link,(label,value)->label.setText(value),draft);
            if(software)CopyrightFlow.connectReader(view,actions::readLocalImage);
            else TrademarkFlow.connectReader(view,actions::readLocalImage);
            if(!software&&lookup!=null&&Boolean.TRUE.equals(fresh.opt("trademarkTextAvailable")))
                TrademarkFlow.connectText(view,(payload,done)->{
                    if(active!=link||!actions.active())return;
                    lookup.accept(payload,result->{
                        if(active==link&&actions.active())done.accept(result);
                    });
                });
            if(!actions.active()){clear();return null;}
            return view;
        } catch(JSONException|RuntimeException failure){
            clear();
            throw failure;
        }
    }

    public boolean resume(JSONObject fresh){
        BusinessLink current=active;
        if(current==null)return false;
        try {
            if(fresh!=null&&!Boolean.FALSE.equals(fresh.opt("rightsAvailable"))&&
               current.recheckOnResume(fresh)&&current==active)return true;
        } catch(JSONException invalid){ /* No usable grant. */ }
        if(current==active)clear();
        return false;
    }

    public static final class Registration {
        private final BusinessLink link;
        private final String preparation,service,reference,title,request,digest;
        private final int remaining;
        private final JSONObject before,fields;
        private final java.util.concurrent.atomic.AtomicBoolean sent=new java.util.concurrent.atomic.AtomicBoolean();
        private Registration(BusinessLink link,String preparation,JSONObject before,JSONObject fields,int remaining)throws JSONException{
            this.link=link;this.preparation=preparation;this.remaining=remaining;
            this.before=new JSONObject(before.toString());
            this.fields=new JSONObject(fields.toString());
            service=fields.getString("service");reference=fields.getString("reference");title=fields.getString("title");
            request=BusinessLink.caseRequestId(service,reference,remaining);
            digest=BusinessLink.registrationDigest(service,reference,request,title,fields);
        }
        public boolean same(Registration other){
            return other!=null&&link==other.link&&preparation.equals(other.preparation)
                &&request.equals(other.request)&&digest.equals(other.digest);
        }
        public boolean current(){return link.preparationCurrent(preparation);}
        public String reference(){return reference;}
        public String service(){return service;}
        public String[] begin(JSONObject catalog)throws Exception{
            if(!current()||!intake(catalog)||!BusinessLink.canOpenOrder(before,catalog.optJSONArray("items"),service,reference)
               ||!sent.compareAndSet(false,true))throw new java.io.IOException();
            return new String[]{"reference",reference,"title",title,"request_id",request,
                "expectedRemaining",Integer.toString(remaining),"fieldDigest",digest};
        }
        public String reconcile(JSONObject catalog,JSONObject cases,java.util.function.BooleanSupplier live,
                                DeliverySource transport)throws Exception{
            if(!sent.get()||!current()||!live.getAsBoolean()||!intake(catalog)||
               BusinessLink.submissionStatus(before,catalog.optJSONArray("items"))!=BusinessLink.Submission.RECEIVED||
               !BusinessLink.hasSubmittedCase(cases,service,reference,request,title,true))return null;
            String registered="平台已登记，案件号 "+request+"。";
            try{
                JSONObject reply=BusinessLink.transferPreparedFields(cases,true,service,reference,request,title,fields,
                    ()->live.getAsBoolean()&&current(),body->{
                        if(!digest.equals(body.opt("sha256")))throw new JSONException("Changed application");
                        return transport.read(body);
                    });
                if("received".equals(reply.opt("state")))return registered+"资料已签收，回执 "+reply.getString("receipt")+"。官方受理以正式回执为准。";
            }catch(Exception interrupted){/* Keep registration separate from field receipt. */}
            return registered+"资料签收待核实，请查询原案。";
        }
    }
    private static boolean intake(JSONObject services){
        return services!=null&&!Boolean.FALSE.equals(services.opt("rightsAvailable"))&&
            Boolean.TRUE.equals(services.opt("ipFieldsAvailable"))&&Boolean.TRUE.equals(services.opt("ipCasesAvailable"));
    }

    /** Pin the preparation before re-reading the order. Reusing a title never reuses consent. */
    public Consumer<JSONObject> preview(String order,String title,Consumer<String> display,Consumer<Registration> ready){
        BusinessLink link=active;
        View form=view;
        if(link==null||form==null||title==null||title.isEmpty())return null;
        java.util.function.BiPredicate<String,JSONArray> captured=link.captureMaterialCheck(title);
        return services->{
            if(active!=link||view!=form||!form.isAttachedToWindow())return;
            if(!resume(services)){display.accept("原订单授权已变化，请返回企业服务重新选择。");return;}
            JSONArray rows=services.optJSONArray("items");
            String id=link.confirmedPreparation(title,rows,captured);
            if(id==null){display.accept("资料已变化，请重新核对。");return;}
            Consumer<JSONObject> render=fields->{
                if(active!=link||view!=form||!form.isAttachedToWindow()||!captured.test(title,rows))return;
                if(fields==null||!order.equals(fields.optString("reference"))||!title.equals(fields.optString("title"))){
                    display.accept("未能取得本案资料，请返回核对。");return;
                }
                boolean intake=intake(services);
                String service=software?"copyright":"trademark";
                final int remaining;
                final Registration registration;
                try{
                    remaining=BusinessLink.grant(rows,service,order);
                    if(remaining<1||!service.equals(fields.opt("service"))){
                        display.accept("本单授权或可用次数已变化，请刷新企业服务。");return;
                    }
                    JSONObject original=null;
                    for(int i=0;i<rows.length();i++)if(order.equals(rows.getJSONObject(i).opt("reference")))original=rows.getJSONObject(i);
                    if(original==null)throw new JSONException("Missing order");
                    registration=new Registration(link,id,original,fields,remaining);
                }catch(JSONException|IllegalArgumentException invalid){
                    display.accept(software?"请返回核对申请人、软件信息和功能说明。":"请返回核对主体、商标名称及各类商品项目。");
                    return;
                }
                StringBuilder text=new StringBuilder("原单预览 · ").append(order)
                    .append("\n本单剩余 ").append(remaining).append(" 次。")
                    .append(intake?"平台登记成功扣 1 次，届时剩余 "+(remaining-1)+" 次。":"资料接收服务暂不可用，请保留草稿，恢复后再核对。")
                    .append("\n").append(software?"软件名称":"商标名称").append("：").append(title)
                    .append("\n申请人：").append(fields.optString("applicant"));
                if(software){
                    String owner=fields.optString("ownership");
                    String rights="independent".equals(owner)?"独立开发":"collab".equals(owner)?"合作或委托":
                        "assign".equals(owner)?"受让或获许可改进":null;
                    if(rights==null){display.accept("权利来源待核对，请返回申请信息。");return;}
                    text.append("\n版本：").append(fields.optString("version"))
                        .append("\n完成日期：").append(fields.optString("complete"))
                        .append("\n权利来源：").append(rights)
                        .append("\n签章原件与成品已在本机核对，不随表单发送。")
                        .append("\n功能说明：").append(fields.optString("description"));
                    if(intake)text.append("\n接收方：本企业配置的资料接收服务。登记后发送申请人、企业代码（如适用）、软件信息、权属和功能说明。");
                }else{
                    JSONArray categories=fields.optJSONArray("categories");
                    if(categories==null||categories.length()==0){display.accept("请重新核对商品类别。");return;}
                    long total=0;
                    for(int i=0;i<categories.length();i++){
                        JSONObject group=categories.optJSONObject(i);
                        JSONArray items=group==null?null:group.optJSONArray("items");
                        if(items==null||items.length()==0){display.accept("请重新核对商品项目。");return;}
                        long fee=TrademarkFlow.Fees.fee(items.length());
                        total+=fee;
                        text.append("\n第 ").append(group.optInt("category")).append(" 类 · ")
                            .append(items.length()).append(" 项 · ").append(TrademarkFlow.money(fee)).append("：");
                        for(int j=0;j<items.length();j++)text.append(j==0?"":"、").append(items.optString(j));
                    }
                    text.append("\n电子版网上申请（接受电子发文）预计官费合计 ").append(TrademarkFlow.money(total))
                        .append("，以官方缴费通知为准，不计入平台钱包。")
                        .append("\n联系方式请在材料复核页展开核对。");
                    if(intake)text.append("\n接收方：本企业配置的资料接收服务。登记后发送申请人、联系人、地址、商标名称、类别和项目，图样不随表单发送。");
                }
                display.accept(text.append("\n仅预览，未发送材料、未扣次、未向官方提交。").toString());
                if(intake&&registration.current())ready.accept(registration);
            };
            if(software){
                if(!CopyrightFlow.preparedFields(form,order,title,id,render)&&active==link)
                    display.accept("请先核对软件资料及签章文件。");
            }else{
                try{render.accept(TrademarkFlow.preparedFields(form,order,title,id));}
                catch(JSONException invalid){display.accept("商标资料不完整，请返回核对。");}
            }
        };
    }

    public int pendingPicker(){
        if(active==null||view==null)return -1;
        return software?CopyrightFlow.pendingPicker(view):TrademarkFlow.pendingPicker(view);
    }

    public boolean result(int request,int status,Intent data){
        if(request<0||request!=pendingPicker())return false;
        return software?CopyrightFlow.onActivityResult(view,request,status,data):
            TrademarkFlow.onActivityResult(view,request,status,data);
    }

    public void leave(View owner){
        if(owner!=null&&owner==view)leave();
    }

    private void leave(){
        BusinessLink previous=active;
        View old=view;
        active=null;
        view=null;
        if(previous!=null)previous.revoke();
        if(old!=null){
            if(software)CopyrightFlow.dispose(old);else TrademarkFlow.dispose(old);
            if(old.getParent() instanceof android.view.ViewGroup)
                ((android.view.ViewGroup)old.getParent()).removeView(old);
        }
    }

    public void clear(){
        leave();
        drafts.clear();
    }
}
