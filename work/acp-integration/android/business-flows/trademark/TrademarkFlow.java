package com.xuanjun.enterprise;

import android.app.Activity;
import android.app.AlertDialog;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.widget.ImageView;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.atomic.AtomicInteger;
import android.content.Context;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.text.Editable;
import android.text.InputType;
import android.text.TextWatcher;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.TreeMap;
import java.util.UUID;
import java.util.function.BiConsumer;
import java.util.function.Consumer;
import java.util.function.Function;
import org.json.JSONArray;
import org.json.JSONObject;

/** Enterprise trademark workspace. No account, billing, persistence, network or submission client. */
public final class TrademarkFlow {
    private TrademarkFlow() {}
    private static final AtomicInteger pickerIds=new AtomicInteger();
    private static final int ARTWORK_REQUEST=0x6d00;
    static int pendingPicker(View view){return view instanceof Screen?((Screen)view).picker:-1;}
    public static boolean ownsRequest(int request){return (request&~255)==ARTWORK_REQUEST;}
    public static boolean onActivityResult(View view,int request,int result,Intent data){
        if(!ownsRequest(request))return false;
        if(view instanceof Screen){
            Uri uri=result==Activity.RESULT_OK && data!=null ? data.getData() : null;
            ((Screen)view).selectedArtwork(request,uri);
        }
        return true;
    }
    static byte[] readArtwork(InputStream input)throws IOException{
        if(input==null)throw new IOException();
        ByteArrayOutputStream output=new ByteArrayOutputStream();
        byte[] buffer=new byte[16384];
        int count;
        while((count=input.read(buffer))!=-1){
            if(count==0||Thread.currentThread().isInterrupted()||output.size()+count>15*1024*1024)
                throw new IOException();
            output.write(buffer,0,count);
        }
        byte[] data=output.toByteArray();
        if(data.length<8)throw new IOException();
        boolean png=data[0]==(byte)137&&data[1]==80&&data[2]==78&&data[3]==71&&
            data[4]==13&&data[5]==10&&data[6]==26&&data[7]==10;
        boolean jpeg=data[0]==(byte)255&&data[1]==(byte)216&&data[2]==(byte)255;
        if(!png&&!jpeg)throw new IOException();
        return data;
    }
    static int previewSample(int width,int height)throws IOException{
        if(width<1||height<1||(long)width*height>24000000)throw new IOException();
        int scale=1;
        while(Math.max(width,height)/scale>1024)scale*=2;
        return scale;
    }
    public static View create(Context context, Function<String,String> request) {
        return create(context,request,null);
    }
    /** The optional host binder is for static UI copy only. Never translate applicant data. */
    public static View create(Context context, Function<String,String> request, BiConsumer<TextView,String> binder) {
        return createWithDraft(context,request,binder,null);
    }
    public static View createWithDraft(Context context, Function<String,String> request,
                                       BiConsumer<TextView,String> binder, Map<String,String> draft) {
        Screen screen=new Screen(context,request,binder);
        if(screen.flow.refresh())screen.flow.restoreDraft(draft);
        screen.drawPage();
        return screen;
    }
    static JSONObject preparedFields(View view,String order,String title,String preparation)throws org.json.JSONException{
        if(!(view instanceof Screen)||!view.isAttachedToWindow()||preparation==null||preparation.isEmpty())return null;
        Session f=((Screen)view).flow;
        if(!preparation.equals(f.preparedId)||!f.reference.equals(order)||!f.prepared.equals(title)||
            !stripEdges(f.mark).equals(title)||!f.refresh()||!f.carried||!f.ready())return null;
        JSONArray categories=new JSONArray();
        for(Map.Entry<Integer,Set<String>> entry:new Fees(f.groups).classes.entrySet()){
            categories.put(new JSONObject().put("category",entry.getKey())
                .put("items",new JSONArray(new java.util.TreeSet<>(entry.getValue()))));
        }
        return new JSONObject().put("service","trademark").put("reference",order).put("title",title)
            .put("applicant",stripEdges(f.applicant)).put("applicantType",stripEdges(f.type)).put("contact",stripEdges(f.contact))
            .put("address",stripEdges(f.address)).put("agent",false).put("categories",categories);
    }
    public static void connectText(View view,BiConsumer<String,Consumer<String>> provider){
        if(!(view instanceof Screen)||provider==null)return;
        Screen screen=(Screen)view;
        if(screen.flow.closed||screen.flow.canSearch)return;
        screen.online=provider;screen.flow.remote=true;screen.flow.canSearch=true;screen.drawPage();
    }
    static String assistantFacts(View view){
        if(!(view instanceof Screen))return "";
        Screen screen=(Screen)view;
        Session f=screen.flow;
        if(f.closed)return "";
        return "商标 · 主体资料"+(f.applicantReady()?"已填":"待补")+"，文字检索"+(f.needsRevision?"需优化或重查":f.eligible?"可继续核对":"未取得可用评分")+
            "，图样"+(screen.artwork==null?"未选":"已选")+"，类别项目"+(new Fees(f.groups).valid?"已填":"待核")+"，名称"+(f.prepared.isEmpty()?"未回填":"已回填");
    }
    static void connectReader(View view,Function<Bitmap,List<String>> reader){
        if(view instanceof Screen)((Screen)view).localReader=reader;
    }
    public static void dispose(View view) {
        if (view instanceof Screen) ((Screen)view).shutdown();
    }
    static String str(JSONObject o,String key) {
        Object value=o==null?null:o.opt(key);
        return value instanceof String ? ((String)value).trim() : "";
    }
    static boolean yes(JSONObject o,String key) {
        return o!=null && Boolean.TRUE.equals(o.opt(key));
    }
    static long number(JSONObject o,String key) {
        Object n=o==null ? null : o.opt(key);
        return n instanceof Integer || n instanceof Long ? ((Number)n).longValue() : -1;
    }
    static String money(long fen) {
        return "¥"+BigDecimal.valueOf(fen,2).stripTrailingZeros().toPlainString();
    }
    static boolean priceOK(JSONObject row) {
        long full=number(row,"priceFen"),off=number(row,"deductionFen"),due=number(row,"netFen");
        return full>0 && off>=0 && off<=full && due==full-off && number(row,"units")==1
            && number(row,"discountCount")== (off==0?0:1) && "CNY".equals(str(row,"currency"));
    }
    static boolean hasVisibleText(String value){
        return value!=null&&value.codePoints().anyMatch(cp->{
            int kind=Character.getType(cp);
            return !Character.isSpaceChar(cp)&&!Character.isISOControl(cp)&&
                kind!=Character.FORMAT&&kind!=Character.NON_SPACING_MARK&&kind!=Character.ENCLOSING_MARK&&
                kind!=Character.COMBINING_SPACING_MARK&&kind!=Character.SURROGATE;
        });
    }
    static String stripEdges(String value){
        int start=0,end=value.length();
        while(start<end&&(value.charAt(start)<=' '||Character.isSpaceChar(value.charAt(start))))start++;
        while(end>start&&(value.charAt(end-1)<=' '||Character.isSpaceChar(value.charAt(end-1))))end--;
        return value.substring(start,end);
    }
    static int category(String text) {
        String trimmed=text==null?"":stripEdges(text);
        if(!trimmed.matches("[0-9]{1,2}")) return 0;
        int v=Integer.parseInt(trimmed);
        return v>0 && v<=45?v:0;
    }
    static String code(int n){return String.format(Locale.ROOT,"%02d",n);}
    static List<String> items(String value) {
        Set<String> set=new LinkedHashSet<>();
        for(String s:value.split("[、，,；;\\r\\n]+")) if(hasVisibleText(s)) set.add(stripEdges(s));
        return new ArrayList<>(set);
    }
    static final class Group {
        String code,entries;
        Group(String code,String entries){this.code=code;this.entries=entries;}
    }
    static final class Fees {
        final Map<Integer,Set<String>> classes=new TreeMap<>();
        long official;
        static long fee(int count){
            return count<=0?0:27000L+2700L*Math.max(0,count-10);
        }
        static String breakdown(int count){
            int extra=Math.max(0,count-10);
            String prefix="电子版网上申请（接受电子发文）\n";
            if(count==0)return prefix+"本类未选项目 · ¥270 含 10 项，超出每项 ¥27";
            return prefix+"本类已选 "+count+" 项 · 预计官费 "+money(fee(count))+"\n"+
                (extra>0?"基础费 ¥270 + 超出 "+extra+" 项 × ¥27 = "+money(fee(count)):
                 count==10?"已选满基础 10 项，再选 1 项加收 ¥27":"基础费含 10 项，还可选 "+(10-count)+" 项，超出每项 ¥27");
        }
        boolean valid,standard;
        Fees(List<Group> groups) {
            if(groups.isEmpty())return;
            for(Group row:groups){
                int id=category(row.code);
                List<String> set=items(row.entries);
                if(id==0 || set.isEmpty())return;
                classes.computeIfAbsent(id,key->new LinkedHashSet<>()).addAll(set);
            }
            for(Set<String> set:classes.values()){official+=fee(set.size());}
            valid=true;
            standard=classes.size()==1 && classes.values().iterator().next().size()<=10;
        }
    }
    static final class Session {
        private Function<String,String> request;
        private String preparedId="",scope="",pending="",pendingTitle="";
        String reference="",prepared="",note="",mark="",applicant="",type="",contact="",address="";
        String riskMark="",riskCode="",riskItems="",summary="",application="";
        final List<Group> groups=new ArrayList<>();
        boolean remote,imageVerified,needsRevision,imageResult,closed,busy,profileUsed,canImage,eligible,canSearch,checked,confirm,carried;
        long remaining=-1;
        JSONObject profile,evidence;
        Session(Function<String,String> callback) {
            request=callback;groups.add(new Group("",""));
        }
        private Map<String,String> draft;
        void restoreDraft(Map<String,String> saved){
            if(!connected()||saved==null)return;
            draft=saved;
            if(saved.containsKey("agent")){saved.clear();return;}
            mark=saved.getOrDefault("mark","");
            riskMark=saved.getOrDefault("riskMark","");
            riskCode=saved.getOrDefault("riskCode","");
            riskItems=saved.getOrDefault("riskItems","");
            if(!saved.containsKey("category0"))return;
            groups.clear();
            for(int i=0;saved.containsKey("category"+i);i++){
                groups.add(new Group(saved.get("category"+i),saved.getOrDefault("items"+i,"")));
            }
        }
        void invalidatePreparation(){
            if(preparedId.isEmpty())return;
            String id=preparedId;
            preparedId=prepared="";
            call("invalidate",id,"reference",reference);
        }
        void saveDraft(){
            if(!connected()||draft==null)return;
            draft.clear();
            draft.put("mark",mark);
            draft.put("riskMark",riskMark);
            if(riskIndex>0){groups.get(riskIndex).code=riskCode;groups.get(riskIndex).entries=riskItems;}
            draft.put("riskCode",riskIndex>0?groups.get(0).code:riskCode);
            draft.put("riskItems",riskIndex>0?groups.get(0).entries:riskItems);
            for(int i=0;i<groups.size();i++){
                draft.put("category"+i,groups.get(i).code);
                draft.put("items"+i,groups.get(i).entries);
            }
        }
        void clear() {
            draft=null;
            closed=true;request=null;
            scope=reference=prepared=pending=pendingTitle=note=mark=applicant=type=contact=address="";
            riskMark=riskCode=riskItems=summary=application="";
            checked=confirm=carried=canSearch=profileUsed=false;
            remaining=-1;profile=evidence=null;
            for(Group g:groups)g.code=g.entries="";
            groups.clear();earlierResults="";riskIndex=0;
        }
        boolean connected(){return !closed&&!scope.isEmpty();}
        boolean refresh(){return call("scope",null)!=null;}
        JSONObject call(String action,String id,Object... pairs) {
            if(closed||busy||(!action.equals("scope") && !connected()))return null;
            busy=true;
            try {
                String requestId=id==null?UUID.randomUUID().toString():id;
                JSONObject input=new JSONObject().put("service","trademark").put("action",action).put("requestId",requestId);
                if(!scope.isEmpty())input.put("scope",scope);
                for(int i=0;i<pairs.length;i+=2)input.put((String)pairs[i],pairs[i+1]);
                String raw=request==null?null:request.apply(input.toString());
                if(closed)return null;
                if(raw==null || raw.trim().isEmpty())throw new IllegalStateException();
                JSONObject reply=new JSONObject(raw);
                String state=str(reply,"state"),returnedScope=str(reply,"scope"),order=str(reply,"reference");
                if((action.equals("scope")&&!yes(reply,"ok")) || Arrays.asList("denied","revoked","expired","unauthorized").contains(state)
                    || (!scope.isEmpty()&&!returnedScope.isEmpty()&&!scope.equals(returnedScope))) {
                    clear();return null;
                }
                if(!yes(reply,"ok") || !requestId.equals(str(reply,"requestId")) || returnedScope.isEmpty()
                        || !"trademark".equals(str(reply,"service")))throw new IllegalStateException();
                if(action.equals("scope")){
                    if(order.isEmpty() || (!reference.isEmpty()&&!reference.equals(order))){clear();return null;}
                    scope=returnedScope;reference=order;remaining=number(reply,"remaining");
                    profile=reply.optJSONObject("profile");
                    if((!remote&&canSearch&&!yes(reply,"riskAvailable"))||
                        (canImage&&!yes(reply,"imageAvailable")&&(imageResult||!earlierResults.isEmpty()))){
                        earlierResults="";
                        resetRisk();
                    }
                    canImage=yes(reply,"imageAvailable");
                    canSearch=remote||yes(reply,"riskAvailable");
                    if(profileUsed && (!applicant.equals(str(profile,"applicant"))||!type.equals(str(profile,"type")))){
                        clear();return null;
                    }
                }else if(action.equals("risk")&&reply.has("reference")&&!reference.equals(order)){
                    return null;
                }else if(!action.equals("risk")&&!reference.equals(order)){
                    note="原订单不一致，未采信返回信息。";return null;
                }
                return reply;
            } catch(Exception e) {
                if(!closed)note="服务暂不可用或返回信息不匹配。请在原会话重试。";
                return null;
            } finally {busy=false;}
        }
        void resetRisk(){imageVerified=needsRevision=imageResult=carried=eligible=false;checked=confirm=false;summary="";}
        static boolean searchLine(String text){
            return hasVisibleText(text)&&text.chars().noneMatch(c->Character.isISOControl(c)||
                (c>=0x2028&&c<=0x202e)||(c>=0x2066&&c<=0x2069));
        }
        static boolean validCoverage(JSONArray values){
            if(values==null)return false;
            for(int i=0;i<values.length();i++){
                Object item=values.opt(i);
                if(!(item instanceof String)||!searchLine((String)item))return false;
            }
            return true;
        }
        static boolean validSource(JSONObject row){
            String source=str(row,"source");
            if(!searchLine(source))return false;
            try{
                java.time.LocalDate date=java.time.LocalDate.parse(str(row,"asOf"));
                return !date.isAfter(java.time.LocalDate.now(java.time.ZoneOffset.ofHours(8)));
            }catch(java.time.DateTimeException invalid){return false;}
        }
        void search(){search(null);}
        void search(String gray){search(gray,null);}
        void search(String gray,JSONObject resolved) {
            resetRisk();
            imageResult=gray!=null;
            if(imageResult&&!canImage)return;
            String name=imageResult?"图形初筛":stripEdges(riskMark);
            int id=category(riskCode);
            List<String> list=imageResult?java.util.Collections.singletonList("全类初筛"):items(riskItems);
            if(!hasVisibleText(name)||name.chars().anyMatch(Character::isISOControl) || id==0 || list.isEmpty()){note=id==0?"申请类别填写有误，请输入 01–45。":"请填写商标、01–45 类别和至少一个项目。";return;}
            JSONObject row=resolved!=null?resolved:gray!=null&&canImage?call("risk",null,"name",name,"category",id,"items",new JSONArray(list),"gray64",gray,"consent",true):canSearch?call("risk",null,"consent",true,"name",name,"category",id,"items",new JSONArray(list)):null;
            if(closed)return;
            checked=true;
            StringBuilder out=new StringBuilder(row==null?"填写检查结果 · 尚未查重\n":"").append(name).append(" · 第").append(code(id)).append("类 · ").append(String.join("、",list));
            if(row!=null&&name.equals(str(row,"name"))&&number(row,"category")==id&&
                    (gray==null?"text":"image").equals(str(row,"mode"))&&searchLine(str(row,"assessment"))){
                summary=out+"\n"+str(row,"assessment");
                imageVerified=gray!=null&&yes(row,"imageReviewed");
                needsRevision=gray==null&&!"continue".equals(str(row,"decision"));
                eligible=gray==null&&"continue".equals(str(row,"decision"))&&yes(row,"complete");
                return;
            }
            if(gray!=null){summary=out+"\n图形检索未取得可核结果，请检查服务后重试。";return;}
            int count=0;
            if(str(row,"name").equals(name) && number(row,"category")==id &&
                validCoverage(row.optJSONArray("uncovered")) && validSource(row)){
                out.append("\n数据来源：").append(str(row,"source")).append("　截至 ").append(str(row,"asOf"));
                Set<String> missing=new LinkedHashSet<>();
                JSONArray unlisted=row.optJSONArray("uncovered");
                for(int i=0;unlisted!=null&&i<unlisted.length();i++){
                    if(list.contains(unlisted.optString(i)))missing.add(unlisted.optString(i));
                }
                JSONArray matches=row.optJSONArray("matches");
                for(int i=0;matches!=null&&i<matches.length();i++){
                    JSONObject hit=matches.optJSONObject(i);
                    if(number(hit,"category")!=id || !list.contains(str(hit,"queryItem")) || missing.contains(str(hit,"queryItem")) || !searchLine(str(hit,"group"))
                        || !searchLine(str(hit,"mark")) || !searchLine(str(hit,"item")) || !searchLine(str(hit,"reason")))continue;
                    if(hit.has("queryItems")){
                        JSONArray related=hit.optJSONArray("queryItems");
                        if(related==null||!str(hit,"queryItem").equals(related.opt(0)))continue;
                        boolean within=true;
                        for(int j=0;j<related.length();j++){
                            Object item=related.opt(j);
                            if(!(item instanceof String)||!list.contains(item)||missing.contains(item)){within=false;break;}
                        }
                        if(!within)continue;
                    }
                    out.append("\n").append(str(hit,"mark")).append(" · 类似群 ").append(str(hit,"group"))
                        .append(" · ").append(str(hit,"item")).append("\n近似理由：").append(str(hit,"reason"));
                    count++;
                }
                long omitted=number(row,"omitted");
                if(omitted>0)out.append("\n另有 ").append(omitted).append(" 条候选未展示，请缩小检索范围。");
                for(String item:missing)out.append("\n未覆盖：").append(item);
            }
            out.append(count==0?"\n未能判断。没有匹配结果或覆盖不足，不能推断没有风险。":"\n仅核对以上类似群。读音、外观和含义仍需复核。");
            summary=out.toString();
        }
        boolean carry() {
            if(closed||!confirm||!checked||imageResult||needsRevision)return false;
            return acceptCategory();
        }
        int riskIndex;
        String earlierResults="";
        boolean acceptCategory(){
            invalidatePreparation();
            if(closed||riskIndex>=groups.size())return false;
            mark=stripEdges(riskMark);
            groups.set(riskIndex,new Group(code(category(riskCode)),String.join("\n",items(riskItems))));
            if(riskIndex>0&&earlierResults.isEmpty()){
                riskIndex=0;riskCode=groups.get(0).code;riskItems=groups.get(0).entries;resetRisk();saveDraft();return false;
            }
            String report=earlierResults+summary;
            if(++riskIndex<groups.size()){
                earlierResults=report+"\n";
                riskCode=groups.get(riskIndex).code;riskItems=groups.get(riskIndex).entries;
                resetRisk();saveDraft();return false;
            }
            riskIndex=0;earlierResults="";summary=report;
            riskCode=groups.get(0).code;riskItems=groups.get(0).entries;
            carried=true;confirm=false;saveDraft();return true;
        }
        boolean applicantReady() {
            return hasVisibleText(applicant)&&hasVisibleText(type)&&hasVisibleText(contact)&&hasVisibleText(address);
        }
        boolean validMark() {
            if(!hasVisibleText(mark) || stripEdges(mark).length()>160)return false;
            for(int i=0;i<mark.length();i++)if(Character.isISOControl(mark.charAt(i)))return false;
            return true;
        }
        boolean ready(){return connected()&&remaining>0&&applicantReady()&&validMark()&&new Fees(groups).valid;}
        void prepare(){
            String title=stripEdges(mark);
            if(!carried||!ready()||prepared.equals(title))return;
            if(!pendingTitle.equals(title)){pendingTitle=title;pending=UUID.randomUUID().toString();}
            JSONObject reply=call("prepare",pending,"title",title);
            if(reply==null)return;
            if(!"prepared".equals(str(reply,"state"))){note="尚未确认工作区已接收申请名称。";return;}
            preparedId=pending;prepared=title;pending=pendingTitle="";
        }
        void wallet(){
            JSONObject reply=call("wallet",null,"reference",reference);
            if(reply==null)return;
            if(!reply.has("price")){note="opening".equals(str(reply,"state"))?"正在打开原单钱包。":"钱包状态待核实。";return;}
            JSONObject price=reply.optJSONObject("price");
            if(!priceOK(price)){note="原单金额或优惠不一致，请在钱包核对。";return;}
            note="平台单件权益原价 "+money(number(price,"priceFen"))+"，抵扣 "+money(number(price,"deductionFen"))
                +"，应付 "+money(number(price,"netFen"))+"。";
        }
        void receipt(boolean official){
            evidence=null;
            String n=application.trim();
            if(official&&(n.equals(reference)||n.chars().anyMatch(Character::isISOControl))){
                note="请使用官方申请编号，不能使用原订单号。";return;
            }
            if(official&&n.isEmpty()){note="请填写申请编号。";return;}
            JSONObject reply=official?call("receipt",null,"reference",reference,"applicationNumber",n):
                call("receipt",null,"reference",reference);
            if(reply==null)return;
            if(official&&n.equals(application.trim())&&n.equals(reply.opt("applicationNumber"))&&"verified".equals(str(reply,"state")))
                evidence=reply.optJSONObject("evidence");
            if(!official&&"querying".equals(str(reply,"state"))){
                note="已请求查询原单中已提交申请的进度。";return;
            }
            if(evidence==null)note="未取得相符的官方回执，办理结果待核实。";
        }
        static boolean evidenceNumber(String value){
            return searchLine(value)&&value.codePointCount(0,value.length())<=100&&
                value.codePoints().noneMatch(c->c!=' '&&(Character.isSpaceChar(c)||
                    Character.getType(c)==Character.FORMAT||Character.getType(c)==Character.SURROGATE||
                    Character.getType(c)==Character.PRIVATE_USE||Character.getType(c)==Character.UNASSIGNED));
        }
        String node(String key){
            JSONObject row=evidence==null?null:evidence.optJSONObject(key);
            if(!yes(row,"verified")||application.trim().isEmpty()||!application.trim().equals(row.opt("applicationNumber"))
                ||!reference.equals(row.opt("reference"))||str(row,"evidenceRef").isEmpty()
                ||!str(row,"evidenceRef").equals(row.opt("evidenceRef"))||reference.equals(row.opt("evidenceRef"))
                ||!evidenceNumber(str(row,"evidenceRef"))
                ||row.has("service")&&!"trademark".equals(row.opt("service")))return "未核实";
            String time=str(row,"updatedAt");
            try{
                if(OffsetDateTime.parse(time).isAfter(OffsetDateTime.now()))return "未核实";
            }catch(java.time.DateTimeException invalid){return "未核实";}
            String label;
            switch(str(row,"state")){
                case "confirmed": label="已核实";break;
                case "pending": label="办理中";break;
                case "rejected": label="未通过";break;
                case "revoked": label="已撤销";break;
                default:return "未核实";
            }
            return label+"　"+str(row,"evidenceRef")+"　"+time;
        }
    }
    private static final class Screen extends LinearLayout {
        static final int INK=0xff18324f, BLUE=0xff0754b6, MUTED=0xff475e78, LINE=0xffc8d7e9, LIGHT=0xfff3f7ff;
        final Session flow;
        BiConsumer<TextView,String> binder;
        int page=-1,generation;
        boolean pay,help;
        TextView notice;
        Screen(Context context,Function<String,String> request,BiConsumer<TextView,String> binder){
            super(context);
            this.binder=binder;flow=new Session(request);
            setOrientation(VERTICAL);setGravity(Gravity.START);setBackgroundColor(Color.WHITE);
            setSaveEnabled(false);setSaveFromParentEnabled(false);
            setImportantForAutofill(IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
            setPadding(dp(4),dp(8),dp(4),dp(12));
        }
        @Override protected void onDetachedFromWindow(){shutdown();super.onDetachedFromWindow();}
        private final ExecutorService artworkIo=Executors.newSingleThreadExecutor();
        private int picker=-1,pickerGeneration;
        private boolean reading;
        private Bitmap artwork;
        private byte[] artworkBytes;
        private AlertDialog artworkDialog;
        void clearArtwork(){
            revision++;looking=false;
            flow.earlierResults="";flow.resetRisk();
            if(artworkDialog!=null)artworkDialog.dismiss();
            artworkDialog=null;
            if(artworkBytes!=null)Arrays.fill(artworkBytes,(byte)0);
            artworkBytes=null;
            artwork=null;
        }
        // Call after advancing generation so old listeners cannot rewrite the draft.
        void clearPage(){
            for(int i=0;i<getChildCount();i++){
                View child=getChildAt(i);
                if(child instanceof EditText){
                    EditText field=(EditText)child;
                    field.getText().clear();
                    field.setText("");
                }
            }
            removeAllViews();
        }
        void shutdown(){
            localReader=null;
            if(selector!=null)selector.dismiss();selector=null;online=null;
            generation++;picker=-1;artworkIo.shutdownNow();clearArtwork();
            flow.clear();notice=null;binder=null;clearPage();
        }
        volatile Function<Bitmap,List<String>> localReader;
        boolean pickName;
        void chooseArtwork(){chooseArtwork(false);}
        void chooseArtwork(boolean nameOnly){
            if(picker!=-1||reading||!flow.refresh())return;
            Intent intent=new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE);
            intent.setType("image/*");
            intent.putExtra(Intent.EXTRA_LOCAL_ONLY,true);
            intent.putExtra(Intent.EXTRA_MIME_TYPES,new String[]{"image/png","image/jpeg"});
            picker=ARTWORK_REQUEST+(pickerIds.getAndIncrement()&255);
            pickerGeneration=generation;pickName=nameOnly;
            try{((Activity)getContext()).startActivityForResult(intent,picker);}
            catch(RuntimeException unavailable){
                picker=-1;flow.note="未能打开本机图片选择器。";drawPage();
            }
        }
        void selectedArtwork(int request,Uri uri){
            if(picker!=request||flow.closed)return;
            picker=-1;
            if(uri==null||pickerGeneration!=generation||(page!=1&&page!=-1))return;
            if(!flow.refresh()){drawPage();return;}
            if(!"content".equals(uri.getScheme())){flow.note="请选择本机图样。";drawPage();return;}
            readSelection(uri,pickName,null);
        }
        void readSelection(Uri uri,boolean nameOnly,byte[] existing){
            if(reading||flow.closed)return;
            final int before=revision;
            final String oldName=page==-1?flow.riskMark:flow.mark;
            int version=generation;
            reading=true;
            if(nameOnly&&notice!=null)notice.setText("正在本机识别商标名称…");
            artworkIo.submit(()->{
                byte[] bytes=null;
                Bitmap image=null;
                try(InputStream input=existing==null?getContext().getContentResolver().openInputStream(uri):new java.io.ByteArrayInputStream(existing)){
                    bytes=readArtwork(input);
                    BitmapFactory.Options options=new BitmapFactory.Options();
                    options.inJustDecodeBounds=true;
                    BitmapFactory.decodeByteArray(bytes,0,bytes.length,options);
                    options.inSampleSize=previewSample(options.outWidth,options.outHeight);
                    options.inJustDecodeBounds=false;
                    image=BitmapFactory.decodeByteArray(bytes,0,bytes.length,options);
                }catch(IOException|RuntimeException failure){image=null;}finally{if(existing!=null)Arrays.fill(existing,(byte)0);}
                final List<String> recognized=new ArrayList<>();
                if(nameOnly&&image!=null){
                    try{
                        Function<Bitmap,List<String>> reader=localReader;
                        List<String> lines=reader==null?null:reader.apply(image);
                        if(lines!=null)for(String line:lines){
                            if(line==null)continue;
                            String name=stripEdges(line.replaceFirst("^\\s*(商标名称|商标文字)\\s*[：:]\\s*",""));
                            if(name.length()<=160&&Session.searchLine(name)&&!recognized.contains(name))recognized.add(name);
                            if(recognized.size()>=24)break;
                        }
                    }catch(Exception|LinkageError ignored){recognized.clear();}
                }
                final Bitmap decoded=image;
                final byte[] selected=bytes;
                ((Activity)getContext()).runOnUiThread(()->{
                    reading=false;
                    if(flow.closed||version!=generation||!isAttachedToWindow()||!flow.refresh()){
                        if(selected!=null)Arrays.fill(selected,(byte)0);
                        if(flow.closed&&isAttachedToWindow())drawPage();
                        return;
                    }
                    if(nameOnly){
                        if(selected!=null)Arrays.fill(selected,(byte)0);
                        if(before!=revision||!oldName.equals(page==-1?flow.riskMark:flow.mark)){
                            flow.note="已保留修改后的名称。";drawPage();return;
                        }
                        if(recognized.isEmpty()){flow.note="未识别到清晰名称，请重选图片或手动填写。";drawPage();return;}
                        if(notice!=null)notice.setText("");
                        AlertDialog dialog=new AlertDialog.Builder(getContext()).setTitle("选择识别出的商标名称")
                            .setItems(recognized.toArray(new String[0]),(d,which)->{
                                if(flow.closed||generation!=version||revision!=before||!flow.refresh())return;
                                EditText field=findViewWithTag(page==-1?"RiskMark":"Mark");
                                if(field!=null&&oldName.equals(field.getText().toString())){
                                    field.setText(recognized.get(which));
                                    flow.note="已识别名称，请核对文字。原图未作为标样上传。";drawPage();
                                }
                            }).setNegativeButton("取消",null).create();
                        selector=dialog;dialog.setOnDismissListener(d->{if(selector==dialog)selector=null;});dialog.show();return;
                    }
                    if(decoded==null){
                        if(selected!=null)Arrays.fill(selected,(byte)0);
                        flow.note="请提供不超过 15 MB、2400 万像素的 PNG 或 JPEG。";
                    }else{
                        flow.invalidatePreparation();
                        clearArtwork();
                        if(flow.closed){Arrays.fill(selected,(byte)0);drawPage();return;}
                        artworkBytes=selected;artwork=decoded;flow.note="";
                    }
                    drawPage();
                });
            });
        }
        void showArtwork(){
            if(artwork==null||!flow.refresh()){drawPage();return;}
            ImageView image=new ImageView(getContext());
            image.setImageBitmap(artwork);
            image.setAdjustViewBounds(true);
            artworkDialog=new AlertDialog.Builder(getContext()).setTitle("本地图样 · 原图未上传")
                .setView(image).setPositiveButton("更换图样",(dialog,which)->chooseArtwork())
                .setNegativeButton("移除图样",(dialog,which)->{
                    if(!flow.closed&&flow.refresh()){flow.invalidatePreparation();clearArtwork();}
                    drawPage();
                }).setNeutralButton("关闭",null).show();
        }
        int dp(int n){return Math.round(getResources().getDisplayMetrics().density*n);}
        GradientDrawable box(int color,int stroke){
            GradientDrawable b=new GradientDrawable();b.setColor(color);b.setCornerRadius(dp(6));b.setStroke(dp(1),stroke);return b;
        }
        TextView text(String value,int size,int color,boolean translate){
            TextView t=new TextView(getContext());
            t.setTextColor(color);t.setTextSize(size);t.setTypeface(Typeface.DEFAULT,size>13?Typeface.BOLD:Typeface.NORMAL);
            t.setLineSpacing(0,1.18f);t.setPadding(0,dp(5),0,dp(5));
            if(translate&&binder!=null)binder.accept(t,value);else t.setText(value);
            addView(t);return t;
        }
        void heading(String s){text(s,15,INK,true);}
        void hint(String s){text(s,13,MUTED,true);}
        void data(String s){text(s,13,INK,false);}
        void button(String caption,Runnable action,boolean primary){
            Button b=new Button(getContext());
            b.setAllCaps(false);b.setTextSize(13);b.setTypeface(Typeface.DEFAULT,Typeface.NORMAL);
            b.setTextColor(primary?Color.WHITE:BLUE);b.setBackground(box(primary?BLUE:LIGHT,primary?BLUE:LINE));
            b.setMinWidth(0);b.setMinimumWidth(0);b.setMaxWidth(dp(caption.length()<=4?120:caption.length()<=10?160:220));
            b.setMinHeight(dp(44));b.setPadding(dp(11),dp(6),dp(11),dp(6));
            if(binder!=null)binder.accept(b,caption);else b.setText(caption);
            b.setTag(caption);b.setSingleLine(false);b.setMaxLines(Integer.MAX_VALUE);b.setEllipsize(null);
            int version=generation;
            b.setOnClickListener(v->{
                if(flow.closed||flow.busy||version!=generation||!v.isEnabled())return;
                flow.note="";
                if(!flow.connected()||flow.refresh())action.run();
                if(version==generation&&picker==-1&&!reading)drawPage();
            });
            LayoutParams p=new LayoutParams(LayoutParams.WRAP_CONTENT,LayoutParams.WRAP_CONTENT);p.bottomMargin=dp(5);
            addView(b,p);
        }
        void button(String title,Runnable action){button(title,action,false);}
        void input(String key,String label,String value,Consumer<String> set,boolean multi,int width){
            TextView name=text(label,13,INK,true);
            EditText f=new EditText(getContext());f.setTag(key);f.setId(View.generateViewId());name.setLabelFor(f.getId());
            f.setSaveEnabled(false);f.setTextColor(INK);f.setTextSize(13);f.setBackground(box(Color.WHITE,LINE));
            f.setPadding(dp(9),dp(7),dp(9),dp(7));f.setMaxWidth(dp(width));f.setMinWidth(0);
            f.setSingleLine(!multi);f.setMinHeight(dp(multi?86:44));
            f.setInputType(key.contains("Category")?InputType.TYPE_CLASS_NUMBER:
                InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS|(multi?InputType.TYPE_TEXT_FLAG_MULTI_LINE:0));
            f.setGravity(Gravity.START|(multi?Gravity.TOP:Gravity.CENTER_VERTICAL));
            f.setText(value);int version=generation;
            f.addTextChangedListener(new TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(Editable e){
                    if(!flow.closed && version==generation){flow.note="";if(notice!=null)notice.setText("");set.accept(e.toString());
                        if(!key.equals("Receipt")&&!key.startsWith("Risk"))flow.invalidatePreparation();
                        flow.saveDraft();}
                }
            });
            f.setWidth(dp(width));
            addView(f,new LayoutParams(LayoutParams.WRAP_CONTENT,LayoutParams.WRAP_CONTENT));
        }
        void field(String key,String label,String value,Consumer<String> set){input(key,label,value,set,false,300);}
        final java.util.Map<Integer,Integer> positions=new java.util.HashMap<>();
        void go(int step){
            android.view.ViewParent p=getParent();
            while(p!=null&&!(p instanceof android.widget.ScrollView))p=p.getParent();
            if(p!=null){
                android.widget.ScrollView scroll=(android.widget.ScrollView)p;
                positions.put(page,scroll.getScrollY());
                int y=step<page?positions.getOrDefault(step,0):0;
                post(()->{if(!flow.closed&&page==step)scroll.scrollTo(0,y);});
            }
            if(step==-1&&!flow.carried)flow.resetRisk();
            reviewContacts=false;page=step;flow.confirm=false;
        }
        void drawPage(){
            generation++;notice=null;clearPage();
            if(flow.closed){clearArtwork();hint("当前授权已失效，本页资料已清除。请重新进入工作区。");return;}
            if(!flow.connected()){
                heading("商标服务");button("重新连接",flow::refresh,true);
            }else if(page==-1)risk();
            else {
                text("商标注册",19,INK,true);
                if(flow.carried&&!flow.summary.isEmpty())data(flow.summary+"\n已带入名称及商品项目，请核对主体、标样与费用。");
                String[] labels={"主体资料","标样与名称","类别与项目","材料及费用","官方办理","回执状态"};
                for(int i=0;i<labels.length;i+=2){
                    LinearLayout steps=new LinearLayout(getContext());steps.setOrientation(HORIZONTAL);
                    steps.setBaselineAligned(false);
                    for(int j=i;j<i+2;j++){
                        final int step=j;
                        button(code(j+1)+" "+labels[j],()->go(step),page==j);
                        Button tab=(Button)getChildAt(getChildCount()-1);removeView(tab);
                        tab.setSelected(page==j);
                        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,LayoutParams.WRAP_CONTENT,1f);
                        lp.setMargins(0,0,j==i?dp(6):0,dp(5));steps.addView(tab,lp);
                    }
                    addView(steps,new LayoutParams(LayoutParams.MATCH_PARENT,LayoutParams.WRAP_CONTENT));
                }
                if(!flow.note.isEmpty()){
                    notice=text(flow.note,13,BLUE,false);
                    notice.setAccessibilityLiveRegion(ACCESSIBILITY_LIVE_REGION_POLITE);
                }
                switch(page){
                    case 0:applicant();break;
                    case 1:mark();break;
                    case 2:classes();break;
                    case 3:review();break;
                    case 4:official();break;
                    case 5:receipts();break;
                    default:break;
                }
                if(page>0)button("上一步",()->go(page-1));
                if(page<5&&!(page==3&&(!flow.ready()||reviewContacts||!flow.carried||flow.prepared.isEmpty())))button(new String[]{"下一步","下一步","复核材料与费用","查看官方办理步骤","查看回执状态"}[page],()->{
                    if(page==0&&!flow.applicantReady())flow.note="申请人 · 请填写"+(!hasVisibleText(flow.applicant)?"主体名称":!hasVisibleText(flow.type)?"主体类型":!hasVisibleText(flow.contact)?"联系人":"通信地址")+"，再点“下一步”。";
                    else if(page==0&&flow.eligible&&flow.carried&&artwork==null&&flow.validMark()&&new Fees(flow.groups).valid)go(3);
                    else if(page==1&&!flow.validMark())flow.note="请填写有效商标文字，最多 160 个字符，不含控制字符。";
                    else if(page==2&&!new Fees(flow.groups).valid)flow.note="商品与服务 · 每组填写 01–45 类别及至少一个项目，再复核材料。";
                    else go(page+1);
                },page<3);
                button("返回预查",()->go(-1));
            }
            if(notice==null)notice=text(flow.note,13,BLUE,false);
            notice.setAccessibilityLiveRegion(ACCESSIBILITY_LIVE_REGION_POLITE);
        }
        BiConsumer<String,Consumer<String>> online;
        int revision;
        boolean looking;
        void searchText(){searchText(null);}
        void searchText(String gray){
            if(online==null){flow.search();return;}
            if(looking||flow.closed)return;
            String name=stripEdges(flow.riskMark),id=UUID.randomUUID().toString();
            int category=category(flow.riskCode);List<String> values=items(flow.riskItems);
            if(!hasVisibleText(name)||name.chars().anyMatch(Character::isISOControl)||category==0||values.isEmpty()){flow.search();return;}
            if(name.length()>160){flow.note="商标名称最长 160 个字符。";return;}
            int request=++revision;
            flow.resetRisk();flow.note="正在查询文字商标，请稍候…";looking=true;
            try{
                JSONArray entries=new JSONArray(values);
                String payload=new JSONObject().put("scope",flow.scope).put("service","trademark").put("action","risk")
                    .put("requestId",id).put("name",name).put("category",category).put("items",entries).put("consent",true).toString();
                if(payload.length()>8192)throw new IllegalArgumentException();
                online.accept(payload,raw->post(()->{
                    if(flow.closed||request!=revision||page!=-1||!looking)return;
                    looking=false;
                    if(!flow.refresh()){drawPage();return;}
                    flow.note="未取得查重结果，已保留填写内容。请重试。";
                    try{
                        if(raw==null||raw.length()>8192)throw new IllegalArgumentException();
                        JSONObject r=new JSONObject(raw);
                        if(yes(r,"ok")&&"candidates".equals(str(r,"state"))&&flow.scope.equals(str(r,"scope"))&&
                            flow.reference.equals(str(r,"reference"))&&"trademark".equals(str(r,"service"))&&
                            "text".equals(str(r,"mode"))&&id.equals(str(r,"requestId"))&&name.equals(str(r,"name"))&&
                            number(r,"category")==category&&entries.toString().equals(r.getJSONArray("items").toString())&&Session.searchLine(str(r,"assessment"))){
                            flow.note="";flow.search(null,r);
                            if(gray!=null&&flow.eligible&&artwork!=null&&flow.canImage){
                                String first=flow.summary;
                                flow.search(gray);
                                if(!flow.closed)flow.summary=first+"\n"+flow.summary;
                            }
                        }
                    }catch(Exception ignored){}
                    drawPage();
                }));
            }catch(Exception e){looking=false;flow.note="无法发起查重，请核对填写内容后重试。";}
        }
        static final String[] NICE="化学原料|颜料与涂料|化妆品与清洁用品|燃料与润滑油|医药与卫生用品|金属材料|机械设备|手工具与刀具|科学仪器与计算机软件|医疗器械|灯具与空调|运输工具|军火与烟火|珠宝与钟表|乐器|办公用品与印刷品|橡胶与绝缘材料|皮革与箱包|非金属建筑材料|家具|厨房与家居用具|绳网与篷布|纱线|纺织品与床品|服装鞋帽|纽扣与拉链|地毯与地垫|玩具与体育用品|肉类与加工食品|咖啡、茶与糕点|生鲜农产品|啤酒与无酒精饮料|含酒精饮料（啤酒除外）|烟草与烟具|广告与商业管理|金融与保险|建筑与维修|电信服务|运输与仓储|材料加工|教育与娱乐|科技研发与软件设计|餐饮与住宿|医疗与美容|法律与安全服务".split("\\|"),HINTS="肥料|油漆|洗发液|润滑油|药品|金属门|洗衣机|剪刀|计算机软件|医疗器械|灯|汽车|烟花|首饰|钢琴|印刷品|橡胶|手提包|水泥|家具|杯|帐篷|纱|织物|服装|纽扣|地毯|玩具|牛奶|茶|新鲜水果|啤酒|葡萄酒|香烟|广告|保险|建筑|通信|运输|加工|教育|软件设计|餐厅|医疗|法律服务".split("\\|");
        static final String[] GOODS={"0109 肥料", "0109 农业肥料", "0109 混合肥料", "0109 化学肥料", "0109 植物肥料", "0205 油漆", "0205 油漆粘合剂", "0205 涂料（油漆）", "0205 涂料(油漆)", "0202 黑色(颜料或油漆)", "0205 屋顶毡用涂料（油漆）", "0301 洗发液", "0401 润滑油", "0401 汽车润滑油", "0401 传动带用润滑油", "0401 机动车发动机润滑油", "0401 武器用润滑油脂（武器）", "0501 药品", "0504 医药品", "0501 生化药品", "0501 放射性药品", "0504 药品和兽药", "0501 皮肤病用药品", "0603 金属门", "0603 金属门板", "0608 金属门闩", "0608 金属门环", "0603 金属门框架", "0603 金属门装置", "0724 洗衣机", "0724 家用洗衣机", "0724 投币启动的洗衣机", "0724 装有烘干滚筒的洗衣机", "0810 剪刀", "0810 大剪刀", "0806 理发剪刀", "0810 厨房用剪刀", "0810 树枝修剪刀", "0810 切边大剪刀", "0901 计算机软件（已录制）", "0901 已录制的或可下载的计算机软件平台", "0901 计算机程序（可下载软件）", "0901 已录制的计算机程序（程序）", "0901 计算机外围设备", "0901 可下载的计算机应用软件", "0908 与计算机连接使用的游戏装置", "0908 专与计算机配套使用的视听显示设备", "0913 可调节的计算机显示器支撑臂", "0913 专与计算机配套使用的视听显示设备", "0907 运载工具用导航仪器（随载计算机）", "0901 电子出版物（可下载）", "0901 可下载的手机应用软件", "0901 可下载的电子乐谱", "1001 医疗器械", "1001 医疗器械箱", "1001 医疗器械和仪器", "1002 医疗器械和仪器", "1003 医疗器械和仪器", "1001 肺活量计（医疗器械）", "1101 灯", "1101 夜灯", "1101 电灯", "1101 顶灯", "1103 油灯", "1103 汽灯", "1202 汽车", "1202 公共汽车", "1202 厢式汽车", "1202 汽车底盘", "1202 汽车车轮", "1208 汽车轮胎", "1303 烟花", "1303 烟花爆竹引线", "1402 首饰盒", "1402 首饰包", "1403 玉雕首饰", "1403 珠宝首饰", "1402 首饰专用袋", "1405 宠物用首饰", "1501 钢琴", "1502 钢琴键", "1502 钢琴弦", "1501 自动钢琴", "1502 钢琴键盘", "1502 乐谱纸卷（钢琴）", "1605 印刷品", "1606 印刷品", "1607 印刷品", "1605 散页印刷品", "1607 美术印刷品", "1607 雕刻印刷品", "1701 橡胶水", "1703 橡胶绳", "1703 硬橡胶", "1701 合成橡胶", "1701 再生橡胶", "1702 橡胶制窗挡", "1802 手提包", "1802 女士手提包", "1802 男士手提包", "1802 手提包式公文包", "1802 用于装化妆用品的手提包(空的)", "1904 水泥", "1905 水泥板", "1905 水泥管", "1905 水泥柱", "1905 水泥架", "1904 石棉水泥", "2001 家具", "2012 家具门", "2001 办公家具", "2001 金属家具", "2001 细木工家具", "2012 木制家具隔板", "2101 杯", "2105 茶杯", "2102 玻璃杯", "2105 饮水杯", "2105 保温杯", "2105 咖啡杯", "2202 帐篷", "2202 非野营用帐篷", "2202 纺织品制帐篷", "2202 登山或野营用帐篷", "2301 纱", "2302 麻纱线", "2301 棉线和棉纱", "2302 棉线和棉纱", "2302 细线和细纱", "2301 绣花用纱和线", "2401 织物", "2401 机织物", "2401 纺织织物", "2401 平针织物", "2402 热黏合织物", "2401 纺织纤维织物", "2501 服装", "2502 服装", "2505 服装", "2504 服装", "2503 服装", "2512 服装带", "2603 纽扣", "2603 装饰纽扣", "2603 花式纽扣", "2701 地毯", "2701 小地毯", "2703 地毯底衬", "2703 方块地毯背衬", "2703 小块地毯用底衬", "2703 运载工具用地毯", "2802 玩具", "2802 玩具气球", "2802 智能玩具", "2802 积木（玩具）", "2801 滑梯（玩具）", "2801 游乐场骑乘玩具", "2907 牛奶", "2907 牛奶制品", "2907 蛋白质牛奶", "2907 含水果的牛奶饮品", "2907 牛奶饮料（以牛奶为主）", "3001 咖啡", "3001 咖啡饮料", "3001 研磨的咖啡豆", "3002 茶", "3002 冰茶", "3002 茶饮料", "3006 糕点", "3006 小蛋糕（糕点）", "3006 糕点用糖霜（糖衣）", "3006 糕点用糖霜", "3006 水果糕点", "3001 烘培糕点用可可", "3009 面条为主的预制食物", "3009 面条", "3009 意大利面条", "3105 新鲜水果", "3105 新鲜水果制果篮", "3201 啤酒", "3201 大麦啤酒", "3201 无酒精啤酒", "3201 以啤酒为主的鸡尾酒", "3202 不含酒精的啤酒味饮料", "3201 黑啤酒（烘制麦芽啤酒）", "3301 葡萄酒", "3301 红葡萄酒", "3301 桃红葡萄酒", "3301 酸酒（低等葡萄酒）", "3301 以葡萄酒为主的饮料", "3401 香烟", "3402 香烟盒", "3402 香烟嘴", "3402 香烟烟嘴", "3402 香烟烟管", "3407 电子香烟", "3501 广告", "3501 户外广告", "3501 广告策划", "3501 广告宣传", "3502 组织商业或广告展览", "3502 组织商业或广告交易会", "3601 保险", "3601 保险咨询", "3601 保险信息", "3601 保险经纪", "3601 保险代理", "3702 建筑", "3701 建筑信息", "3701 建筑咨询", "3702 建筑物施工", "3704 清洁建筑物", "3702 建筑设备出租", "3802 光纤通信", "3802 电报通信", "3802 无线电通信", "3802 移动电话通信", "3802 计算机终端通信", "3901 运输", "3904 运输", "3912 运输", "3905 运输", "3901 运输经纪", "3901 物流运输", "4008 油料加工", "4008 食品加工", "4008 茶叶加工", "4008 面粉加工", "4015 药材加工", "4015 燃料加工", "4101 教育", "4101 体育教育", "4101 宗教教育", "4101 学校（教育）", "4102 组织教育或娱乐竞赛", "4102 组织文化或教育展览", "4220 手机软件设计", "4220 计算机软件设计", "4220 软件设计和开发", "4220 图像处理软件设计", "4220 为他人提供计算机软件设计", "4301 餐厅", "4301 中餐厅", "4301 自助餐厅", "4301 自动餐厅", "4301 外卖餐厅服务", "4401 医疗按摩", "4401 医疗保健", "4401 医疗护理", "4401 医疗辅助", "4401 医疗诊所服务", "4506 法律服务", "4506 域名注册（法律服务）", "4506 计算机软件许可（法律服务）", "4506 为他人进行合同谈判的法律服务", "4506 与合同谈判相关的法律服务（替他人）"};
        AlertDialog selector;
        void selection(String codeKey,String itemsKey,String codeValue,String itemValue,Consumer<String> update,Consumer<String> updateItems){
            int number=category(codeValue);
            input(codeKey,"选择申请类别"+(number==0?"":" · "+NICE[number-1]),codeValue,update,false,330);
            input(itemsKey,"选择商品或服务（可多选）\n同一类别选 1–10 项，电子版官费共 270 元。",itemValue,updateItems,true,360);
            EditText codeBox=findViewWithTag(codeKey),goodsBox=findViewWithTag(itemsKey);
            for(EditText f:new EditText[]{codeBox,goodsBox}){
                f.setKeyListener(null);f.setFocusable(false);f.setClickable(true);f.setLongClickable(false);
                f.setHint(f==codeBox?"点击选择类别":"点击选择商品或服务");
                f.setOnClickListener(v->select(codeBox,goodsBox,f==codeBox||number==0));
            }
        }
        void select(EditText codeBox,EditText goodsBox,boolean chooseClass){
            if(selector!=null||!flow.refresh()||flow.closed)return;
            int number=category(codeBox.getText().toString()),epoch=generation;
            LinearLayout form=new LinearLayout(getContext());form.setOrientation(VERTICAL);form.setPadding(dp(16),dp(6),dp(16),dp(6));
            TextView info=new TextView(getContext());info.setTextColor(INK);
            info.setText(chooseClass?"切换类别将清除原类别的项目。":"勾选候选项目，提交前请核对当期目录。");
            form.addView(info);
            EditText filter=new EditText(getContext());filter.setSaveEnabled(false);filter.setSingleLine(true);
            filter.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(48)});
            filter.setHint(chooseClass?"搜索类别或编号":"检索商品关键词");
            if(!chooseClass)filter.setText(HINTS[number-1]);
            form.addView(filter);
            Button lookup=new Button(getContext());lookup.setText("查询候选项目");lookup.setTextColor(BLUE);
            if(!chooseClass&&online!=null)form.addView(lookup);
            android.widget.ScrollView scroll=new android.widget.ScrollView(getContext());
            LinearLayout rows=new LinearLayout(getContext());rows.setOrientation(VERTICAL);scroll.addView(rows);
            form.addView(scroll,new LayoutParams(-1,Math.min(dp(300),getResources().getDisplayMetrics().heightPixels/3)));
            Set<String> selected=new LinkedHashSet<>(items(goodsBox.getText().toString()));
            AlertDialog.Builder builder=new AlertDialog.Builder(getContext()).setTitle(chooseClass?"选择申请类别":"第 "+code(number)+" 类 · 选择项目")
                .setView(form).setNegativeButton("取消",null);
            if(!chooseClass)builder.setPositiveButton("确认选择",(d,w)->{
                if(flow.closed||epoch!=generation||!flow.refresh())return;
                goodsBox.setText(String.join("\n",selected));drawPage();
            });
            AlertDialog dialog=builder.create();selector=dialog;
            dialog.setOnDismissListener(d->{if(selector==dialog)selector=null;});
            if(chooseClass){
                Runnable list=()->{
                    rows.removeAllViews();scroll.scrollTo(0,0);
                    String term=filter.getText().toString().trim();
                    for(int i=1;i<=45;i++){
                        int index=i;
                        String label="第 "+code(i)+" 类 · "+NICE[i-1];
                        boolean matches=label.contains(term)||HINTS[i-1].contains(term);
                        if(!matches)for(String row:GOODS)if(row.startsWith(code(i))&&row.substring(5).contains(term)){matches=true;break;}
                        if(!matches)continue;
                        Button b=new Button(getContext());b.setText(label);b.setTextSize(14);b.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
                        b.setMinHeight(dp(48));b.setTextColor(i==number?Color.WHITE:BLUE);
                        b.setBackground(box(i==number?BLUE:Color.WHITE,LINE));
                        b.setOnClickListener(v->{
                            if(flow.closed||epoch!=generation||!flow.refresh())return;
                            dialog.dismiss();
                            if(index!=number){goodsBox.setText("");codeBox.setText(code(index));drawPage();}
                        });
                        rows.addView(b);
                    }
                };
                filter.addTextChangedListener(new TextWatcher(){
                    public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                    public void onTextChanged(CharSequence s,int start,int before,int count){}
                    public void afterTextChanged(Editable e){list.run();}
                });list.run();
            }else{
                TextView counter=new TextView(getContext());counter.setTag("selectionFees");counter.setTextColor(BLUE);
                counter.setTextSize(13);counter.setPadding(0,dp(4),0,dp(4));form.addView(counter,form.getChildCount()-1);
                Runnable refreshFees=()->{
                    Set<String> names=new LinkedHashSet<>(selected);
                    String key=String.valueOf(goodsBox.getTag());
                    int currentIndex="RiskItems".equals(key)?flow.riskIndex:Integer.parseInt(key.substring(5));
                    for(int i=0;i<flow.groups.size();i++){
                        Group g=flow.groups.get(i);if(i!=currentIndex&&category(g.code)==number)names.addAll(items(g.entries));
                    }
                    counter.setText(Fees.breakdown(names.size()));
                };
                refreshFees.run();
                Set<String> shown=new LinkedHashSet<>();
                BiConsumer<String,String> option=(group,name)->{
                    if(!shown.add(name))return;
                    android.widget.CheckBox b=new android.widget.CheckBox(getContext());b.setTextColor(INK);
                    b.setText(group+"  "+name);b.setMinHeight(dp(48));b.setChecked(selected.contains(name));
                    b.setOnCheckedChangeListener((v,on)->{if(on)selected.add(name);else selected.remove(name);refreshFees.run();});
                    rows.addView(b);
                };
                Runnable reset=()->{rows.removeAllViews();shown.clear();scroll.scrollTo(0,0);for(String x:selected)option.accept("已选",x);};
                reset.run();
                for(String row:GOODS)if(row.startsWith(code(number)))option.accept(row.substring(0,4),row.substring(5));
                if(online==null){
                    info.setText("当前只能选择已缓存项目。连接服务后可检索更多项目。");
                    filter.setText("");
                    filter.addTextChangedListener(new TextWatcher(){
                        public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                        public void onTextChanged(CharSequence s,int start,int before,int count){}
                        public void afterTextChanged(Editable term){
                            reset.run();
                            for(String row:GOODS)if(row.startsWith(code(number))&&row.substring(5).contains(term.toString().trim()))option.accept(row.substring(0,4),row.substring(5));
                        }
                    });
                }
                lookup.setOnClickListener(v->{
                    String term=filter.getText().toString().trim(),id=UUID.randomUUID().toString();
                    if(term.isEmpty()||flow.closed||epoch!=generation||!flow.refresh())return;
                    lookup.setEnabled(false);info.setText("正在查询…");
                    try{
                        String payload=new JSONObject().put("action","goods").put("service","trademark").put("scope",flow.scope)
                            .put("requestId",id).put("category",number).put("keyword",term).put("consent",true).toString();
                        online.accept(payload,raw->post(()->{
                            if(selector!=dialog||flow.closed||epoch!=generation||!flow.refresh())return;
                            lookup.setEnabled(true);
                            if(!term.equals(filter.getText().toString().trim())){info.setText("关键词已变更，请重新查询。");return;}
                            try{
                                if(raw==null||raw.length()>8192)throw new IllegalArgumentException();
                                JSONObject r=new JSONObject(raw);
                                if(!id.equals(str(r,"requestId"))||!term.equals(str(r,"keyword"))||!flow.scope.equals(str(r,"scope"))||
                                    !flow.reference.equals(str(r,"reference"))||!"trademark".equals(str(r,"service"))||number(r,"category")!=number)throw new IllegalArgumentException();
                                if(!"goods".equals(str(r,"state"))){info.setText("quota_exhausted".equals(str(r,"state"))?"免费查重额度今日已用完，请明天再来":"未取得候选，请稍后重试。");return;}
                                JSONArray options=r.getJSONArray("options");reset.run();int count=0;
                                for(int i=0;i<options.length();i++){
                                    JSONObject row=options.getJSONObject(i);String group=str(row,"group"),name=str(row,"name");
                                    if(!group.matches("[0-9]{4}")||!group.startsWith(code(number))||!Session.searchLine(name))continue;
                                    option.accept(group,name);count++;
                                }
                                info.setText(count==0?"未找到候选，请更换关键词。":"标搜网 · "+count+" 个候选，勾选后确认。请核对当期目录。");
                            }catch(Exception bad){info.setText("候选服务不可用，已选项目保留。");}
                        }));
                    }catch(Exception e){lookup.setEnabled(true);info.setText("查询未完成，请重试。");}
                });
            }
            dialog.show();
        }
        void risk(){
            if(flow.groups.size()>1)data("逐类查重 · 第 "+(flow.riskIndex+1)+" / "+flow.groups.size()+" 组"+(flow.earlierResults.isEmpty()?"":"\n已核对\n"+flow.earlierResults));

            text(flow.canImage?(flow.canSearch?"文字与图形查重":"图形查重 · 文字未接通"):(flow.canSearch?"文字查重 · 图形未接通":"填写检查 · 尚未查重"),13,BLUE,true);
            text(artwork!=null&&flow.canImage?"商标图形初筛":flow.canSearch?"商标注册风险预查":"商标信息填写检查",19,INK,true);
            hint(flow.canSearch?"文字可按名称和类别检索。结果仅供核对。":flow.canImage?"当前只能查图形，填写的文字不会送检。":"当前没有授权商标数据，只能检查填写内容，不能判断近似风险。资料暂存在本次工作区，恢复连接后可原位重查。");
            hint(flow.canImage?(artwork!=null?"已选择图样，按类别检索。":"可选择图样进行图形查重。"):"图形库未连接，图样仅供本机预览。");
            List<View> stale=new ArrayList<>();
            Runnable reset=()->{revision++;looking=false;flow.note="";flow.invalidatePreparation();flow.resetRisk();for(View child:stale)child.setVisibility(GONE);};
            field("RiskMark","文字名称",flow.riskMark,x->{flow.riskMark=x;flow.earlierResults="";reset.run();});
            button("从图片识别名称",()->chooseArtwork(true));
            selection("RiskCategory","RiskItems",flow.riskCode,flow.riskItems,x->{flow.riskCode=x;reset.run();},x->{flow.riskItems=x;reset.run();});
            hint("电子版网上申请（接受电子发文） · 每类 ¥270 含 10 项，超出每项 ¥27。");
            hint("商标图样");
            artworkTools();
            if(artwork!=null&&flow.canImage){
                hint(flow.canSearch?"如填写名称，会先查文字。图形检索只发送 64 × 64 灰度缩略图和类别。":"仅发送 64 × 64 灰度缩略图和类别，不检索文字。");
                button("同意发送缩略图并查重",()->{
                    if(artwork==null||!flow.refresh()||!flow.canImage)return;
                    android.graphics.Bitmap thumb=android.graphics.Bitmap.createBitmap(64,64,android.graphics.Bitmap.Config.ARGB_8888);
                    android.graphics.Canvas canvas=new android.graphics.Canvas(thumb);
                    canvas.drawColor(android.graphics.Color.WHITE);
                    float scale=64f/Math.max(artwork.getWidth(),artwork.getHeight());
                    float x=(64-artwork.getWidth()*scale)/2,y=(64-artwork.getHeight()*scale)/2;
                    canvas.drawBitmap(artwork,null,new android.graphics.RectF(x,y,64-x,64-y),new android.graphics.Paint(2));
                    byte[] gray=new byte[4096];
                    for(int i=0;i<gray.length;i++){int c=thumb.getPixel(i%64,i/64);gray[i]=(byte)((77*((c>>16)&255)+150*((c>>8)&255)+29*(c&255))>>8);}
                    thumb.recycle();
                    try{
                        String textReport="";
                        if(flow.canSearch&&hasVisibleText(flow.riskMark)){
                            if(online!=null){searchText(android.util.Base64.encodeToString(gray,android.util.Base64.NO_WRAP|android.util.Base64.URL_SAFE));return;}
                            flow.search();
                            if(!flow.eligible)return;
                            textReport=flow.summary+"\n";
                        }
                        flow.search(android.util.Base64.encodeToString(gray,android.util.Base64.NO_WRAP|android.util.Base64.URL_SAFE));
                        if(!flow.closed)flow.summary=textReport+flow.summary;
                    }finally{Arrays.fill(gray,(byte)0);}
                },true);
            }else if(artwork!=null)hint("未连接图形库，未发送图样。可到中国商标网的“商标近似查询”选择“以图搜图”核对。");
            if((artwork==null||!flow.canImage)&&flow.canSearch)hint("点“开始免费预查”即同意发送商标名称及类别进行检索，不发送图样。");
            if(artwork==null||!flow.canImage)button(flow.canSearch?"开始免费预查":"检查填写内容",()->{if(flow.refresh())searchText();},!flow.eligible);
            if(flow.checked){
                int start=getChildCount();data(flow.summary);
                if(flow.needsRevision)hint("请调整名称或检索范围，重新预查后再继续。");
                else if(flow.imageResult){
                    hint("请核对图形候选。图形相似度不能替代注册率。");
                    if(!flow.canSearch&&hasVisibleText(flow.riskMark))hint("本次只查了图形，文字未查重。请在文字服务恢复后重新核对。");
                    else if(flow.imageVerified)button("核对图形候选并继续",()->{
                        if(!flow.refresh()||!flow.imageVerified||artwork==null)return;
                        if(items(flow.riskItems).isEmpty()){flow.note="请填写商品或服务项目后再检查。";return;}
                        if(flow.acceptCategory())go(0);
                    },true);
                }
                else if(flow.eligible&&artwork==null){
                    button(flow.riskIndex+1<flow.groups.size()?"继续核对下一类":"继续填写主体",()->{
                        if(!flow.eligible||!flow.refresh()||!flow.eligible)return;
                        flow.confirm=true;
                        if(flow.carry())go(flow.applicantReady()?3:0);
                    },true);
                }else hint("尚未完成查重。保留本次填写，恢复数据后重新检查。");
                for(int i=start;i<getChildCount();i++)stale.add(getChildAt(i));
            }
        }
        void applicant(){
            heading("申请人／主体资料");hint("资料仅留在本次工作区会话。离开模块或撤权时清除。");
            if(flow.profileUsed){
                data(flow.applicant+" · "+flow.type);
                button("换用其他主体",()->{flow.invalidatePreparation();flow.profileUsed=false;flow.applicant=flow.type=flow.contact=flow.address="";});
            }else{
                if(!str(flow.profile,"applicant").isEmpty()&&!str(flow.profile,"type").isEmpty())
                    button("复用已有主体资料",()->{
                        if(str(flow.profile,"applicant").isEmpty()||str(flow.profile,"type").isEmpty())return;
                        flow.invalidatePreparation();flow.profileUsed=true;flow.applicant=str(flow.profile,"applicant");flow.type=str(flow.profile,"type");
                        flow.contact=str(flow.profile,"contact");flow.address=str(flow.profile,"address");
                    });
                field("Applicant","主体名称",flow.applicant,x->flow.applicant=x);
                field("ApplicantType","主体类型",flow.type,x->flow.type=x);
            }
            field("Contact","联系人",flow.contact,x->flow.contact=x);
            field("Address","通信地址",flow.address,x->flow.address=x);
            hint("AI 辅助申请人办理");
        }
        void mark(){
            heading("标样与名称");if(flow.carried)hint("已带入预查确认的内容。修改后请重新核对。");
            TextView preview=new TextView(getContext());preview.setTextColor(INK);preview.setTextSize(19);
            Consumer<String> show=x->preview.setText(!hasVisibleText(x)?"尚未填写":x);
            field("Mark","商标文字",flow.mark,x->{flow.mark=x;flow.riskMark=x;flow.carried=false;show.accept(x);});
            button("从图片识别名称",()->chooseArtwork(true));
            hint("文字标样预览");show.accept(flow.mark);addView(preview);
            artworkTools();
        }
        void artworkTools(){
            hint(artwork==null?"可选择本机 PNG 或 JPEG 图样，最大 15 MB。":"已选择图样 · "+artwork.getWidth()+" × "+artwork.getHeight()+" 像素，原图未上传。");
            int version=generation;

            Button select=new Button(getContext());
            select.setText(artwork==null?"选择图样":"预览或更换图样");
            select.setBackground(box(LIGHT,BLUE));select.setTextColor(BLUE);select.setMinHeight(dp(48));
            select.setPadding(dp(14),dp(6),dp(14),dp(6));
            LayoutParams selectLayout=new LayoutParams(LayoutParams.WRAP_CONTENT,LayoutParams.WRAP_CONTENT);
            selectLayout.bottomMargin=dp(8);
            addView(select,selectLayout);
            if(artwork!=null)button("从当前图样识别名称",()->{
                if(!reading&&artworkBytes!=null)readSelection(null,true,artworkBytes.clone());
            });
            select.setOnClickListener(v->{
                if(flow.closed||flow.busy||version!=generation||reading)return;
                if(artwork==null)chooseArtwork();else showArtwork();
            });
        }
        void classes(){
            heading("类别与商品／服务项目");hint("同一类别会合并，并按项目完整名称去重计数。");
            int i=0;
            for(Group g:flow.groups){
                selection("Category"+i,"Items"+i,g.code,g.entries,x->{g.code=x;if(flow.groups.get(0)==g)flow.riskCode=x;flow.carried=false;},x->{g.entries=x;if(flow.groups.get(0)==g)flow.riskItems=x;flow.carried=false;});
                if(flow.groups.size()>1)button("删除该类别行",()->{flow.groups.remove(g);flow.riskCode=flow.groups.get(0).code;flow.riskItems=flow.groups.get(0).entries;flow.invalidatePreparation();flow.saveDraft();flow.carried=false;});
                i++;
            }
            button("添加类别",()->{flow.groups.add(new Group("",""));flow.invalidatePreparation();flow.saveDraft();flow.carried=false;});
        }
        String missing(String s){return !hasVisibleText(s)?"待补":s;}
        boolean reviewContacts;
        void review(){
            heading("材料及费用复核");
            data("主体："+missing(flow.applicant)+" · "+missing(flow.type));
            data("联系人／地址："+(!hasVisibleText(flow.contact)?"待补":"已填")+"／"+(!hasVisibleText(flow.address)?"待补":"已填"));
            data("文字标样："+missing(flow.mark));
            if(artwork!=null){
                ImageView proof=new ImageView(getContext());proof.setImageBitmap(artwork);
                proof.setContentDescription("本案图样");proof.setScaleType(ImageView.ScaleType.FIT_CENTER);
                addView(proof,new LayoutParams(LayoutParams.MATCH_PARENT,dp(108)));
                if(flow.imageResult&&flow.checked&&new Fees(flow.groups).classes.containsKey(category(flow.riskCode)))data(flow.summary);
                else hint("当前图样与申请类别尚无可核对的图形结果，请返回预查。");
                button("返回标样核对或更换",()->go(1));
            }
            button(reviewContacts?"收起联系资料":"查看或修改联系资料",()->reviewContacts=!reviewContacts);
            if(reviewContacts){
                field("ReviewContact","联系人",flow.contact,x->flow.contact=x);
                field("ReviewAddress","通信地址",flow.address,x->flow.address=x);
                button("保存并返回复核",()->{
                    if(!hasVisibleText(flow.contact)||!hasVisibleText(flow.address)){flow.note="请补全联系人和通信地址。";return;}
                    reviewContacts=false;
                });
            }
            hint("AI 辅助申请人办理");
            hint(flow.profileUsed&&yes(flow.profile,"proofReady")?"工作区已核对主体证明。":"主体证明待按官方要求准备。");
            Fees fees=new Fees(flow.groups);
            if(fees.valid)for(Map.Entry<Integer,Set<String>> entry:fees.classes.entrySet())
                data("第"+code(entry.getKey())+"类 · "+entry.getValue().size()+" 项　"+String.join("、",entry.getValue())+"\n"+Fees.breakdown(entry.getValue().size()));
            heading("费用测算");
            if(!fees.valid)hint("类别或项目不完整，未能核算。");
            else {
                data("电子版网上申请（接受电子发文） · 预计官费合计 "+money(fees.official));
                hint("每类 ¥270 含 10 个商品或服务项目，超出每项加收 ¥27。");
                hint("官费以官方缴费通知为准。平台服务费按原订单核对，官费不计入平台钱包。");
            }
            data(flow.remaining>=0?"工作区可用权益 "+flow.remaining+" 件":"工作区权益待核实");
            if(reviewContacts)hint("保存后继续核对。");
            else if(!flow.ready())hint(flow.remaining==0?"无可用次数，请从原服务入口增购。":"材料复核 · 点“上一步”核对类别及项目，再逐步返回核对申请人和商标信息。");
            else if(!flow.carried){hint("名称、图样或类别有修改。请返回预查重新核对。");button("重新查重",()->go(-1),true);}
            else if(flow.prepared.equals(stripEdges(flow.mark))){
                hint("已将“"+flow.prepared+"”回填至原订单。完整材料仍在本页，未向官方申报。");
                button("返回原订单核对",()->{
                    JSONObject reply=flow.call("review_order",flow.preparedId,"reference",flow.reference);
                    if(!flow.closed&&!"focused".equals(str(reply,"state")))flow.note="请从企业服务打开本次订单核对。";
                },true);
            }
            else {hint("仅将商标名称填入工作区原订单，不扣次、不向官方提交。回原订单核对资料后再确认提交。");button("回填商标名称",flow::prepare,true);}
            button("查看原单钱包",flow::wallet);
            button("查看回执状态",()->flow.receipt(false));
        }
        void official(){
            heading(pay?"官方办理 · 核对缴费通知":"电子版网上申请（接受电子发文）");
            button("提交指引",()->pay=false);button("缴费指引",()->pay=true);
            hint(pay?"按同一申请的官方通知核对金额和期限。缴费不能证明已经受理。":
                "AI 辅助申请人办理，由申请人本人核对并提交。请保留官方编号及文件。");
            if(!flow.ready()||!flow.carried||flow.prepared.isEmpty()||!flow.prepared.equals(stripEdges(flow.mark))){
                hint("当前仅供查看说明。请先完成查重、补齐主体并在材料页核对原单。");
                if(!flow.carried)button("返回查重",()->go(-1),true);
                else if(!flow.applicantReady())button("补齐主体资料",()->go(0),true);
                else button("返回材料复核",()->go(3),true);
                return;
            }
            hint("未连接官方账号。打开外部窗口不会传递草稿、凭据或签名。");
            button(pay?"打开官方缴费窗口":"打开官方提交窗口",this::openOfficial,true);
            button("退出指引",()->help=true);
            if(help)hint("请在官方窗口内退出账号并关闭窗口。工作区无法代为退出。");
        }
        void openOfficial(){
            if(!flow.refresh()||!flow.ready()||!flow.carried||!flow.prepared.equals(stripEdges(flow.mark)))return;
            try {
                Intent link=new Intent(Intent.ACTION_VIEW,Uri.parse("https://sbj.cnipa.gov.cn/sbj/wssq/"));
                link.addCategory(Intent.CATEGORY_BROWSABLE);
                getContext().startActivity(link);
            }catch(RuntimeException e){flow.note="无法打开官方窗口，请检查系统浏览器。";}
        }
        String timeline(){
            String correction=flow.node("correction");
            return "提交 · "+flow.node("submission")+"\n缴费 · "+flow.node("payment")+
                "\n受理 · "+flow.node("acceptance")+"\n注册 · "+flow.node("registration")+("未核实".equals(correction)?"":"\n补正通知 · "+correction);
        }
        void receipts(){
            heading("查同一申请的官方回执");
            hint("请从商标网上服务系统的申请记录或官方受理通知书中查找申请号。不要填写支付订单号。收到补正通知请按期限补交，办结后回原案查看交付文件。");
            TextView status=new TextView(getContext());status.setTextSize(13);status.setTextColor(INK);
            status.setLineSpacing(dp(4),1.15f);
            input("Receipt","申请编号",flow.application,x->{flow.application=x;flow.evidence=null;status.setText(timeline());},false,308);
            button("查看回执",()->flow.receipt(true),true);button("前往官方窗口核对",this::openOfficial);
            status.setText(timeline());addView(status);
        }
    }
}
