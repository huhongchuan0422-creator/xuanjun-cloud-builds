package com.xuanjun.enterprise;

import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Color;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.text.Editable;
import android.text.TextWatcher;
import android.view.View;
import android.widget.*;
import org.json.JSONObject;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.time.LocalDate;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.function.Function;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Enterprise Android adapter of the owned v0.4.3 registration workflow. No remote filing. */
public final class CopyrightFlow {
    private CopyrightFlow(){}
    private static final AtomicInteger codes=new AtomicInteger();
    private static final int BASE=0x6C00;
    public static View create(Context context, Function<String,String> request){
        return new Form(context,Objects.requireNonNull(request));
    }
    public static View createWithDraft(Context context, Function<String,String> request, Map<String,String> draft){
        Form form=new Form(context,Objects.requireNonNull(request));
        if(!form.closed)form.restoreDraft(draft);
        return form;
    }
    // UI thread. Never advance a detached, replaced or edited preparation.
    static boolean preparedFields(View view,String order,String title,String preparation,
                                   java.util.function.Consumer<JSONObject> receive){
        if(!(view instanceof Form)||receive==null||preparation==null||preparation.isEmpty())return false;
        Form f=(Form)view;
        if(!preparation.equals(f.id)||!f.reference.equals(order)||!f.value("product").equals(title))return false;
        return verifyBeforeSubmission(view,()->{
            if(!preparation.equals(f.id)||!f.reference.equals(order)||!f.value("product").equals(title)||!f.precheck())return;
            try{
                JSONObject fields=new JSONObject().put("service","copyright").put("reference",order).put("title",title)
                    .put("applicant",f.value("applicant")).put("applicantType",f.yes("company")?"company":"person")
                    .put("code",f.yes("company")?f.value("code"):"").put("version",f.value("version"))
                    .put("complete",f.value("complete")).put("description",f.value("existingText")).put("aiUsage","none")
                    .put("ownership",f.yes("independent")?"independent":f.yes("collab")?"collab":"assign");
                receive.accept(fields);
            }catch(org.json.JSONException invalid){throw new IllegalStateException(invalid);}
        });
    }
    public static boolean verifyBeforeSubmission(View view,Runnable advance){
        if(!(view instanceof Form)||advance==null||!view.isAttachedToWindow())return false;
        Form form=(Form)view;
        if(form.closed||!form.prepared||!form.paired||form.loading||form.pending!=-1||!form.authorize())return false;
        String preparation=form.id;
        if(preparation.isEmpty())return false;
        Runnable current=()->{
            if(!form.closed&&form.isAttachedToWindow()&&form.prepared&&form.paired&&preparation.equals(form.id)&&form.authorize())
                advance.run();
        };
        form.verifyFiles(current);
        return true;
    }
    static String assistantFacts(View view){
        if(!(view instanceof Form))return "";
        Form f=(Form)view;
        if(f.closed)return "";
        return "软著 · 主体资料"+(f.value("applicant").isEmpty()?"未填":"已填")+"，软件名称"+(f.value("product").isEmpty()?"未填":"已填")+
            "，版本"+(f.value("version").isEmpty()?"未填":"已填")+"，完成日期"+(f.value("complete").isEmpty()?"未填":"已填")+
            "，原件核对"+(f.yes("reviewed")?"已确认":"待核")+"，功能说明"+Rules.length(f.value("existingText"))+"字，签章"+(f.paired?"已关联":"待关联")+"，名称"+(f.prepared?"已回填":"未回填");
    }
    static void connectReader(View view,java.util.function.Function<Bitmap,List<String>> reader){
        if(view instanceof Form)((Form)view).localReader=reader;
    }
    public static void dispose(View view){
        if(view instanceof Form)((Form)view).dispose();
    }
    static int pendingPicker(View view){return view instanceof Form?((Form)view).pending:-1;}
    public static boolean ownsRequest(int requestCode){return (requestCode&~255)==BASE;}
    public static boolean onActivityResult(View view,int requestCode,int resultCode,Intent data){
        if(!ownsRequest(requestCode))return false;
        if(view instanceof Form)((Form)view).selected(requestCode,resultCode==Activity.RESULT_OK&&data!=null?data.getData():null);
        return true;
    }
    static final class Rules {
        static boolean validEvidenceId(String value){
            return value!=null&&value.equals(value.trim())&&length(value)>0&&value.codePointCount(0,value.length())<=100&&
                value.codePoints().noneMatch(c->c!=' '&&(Character.isSpaceChar(c)||Character.isISOControl(c)||
                    Character.getType(c)==Character.FORMAT||Character.getType(c)==Character.SURROGATE||
                    Character.getType(c)==Character.PRIVATE_USE||Character.getType(c)==Character.UNASSIGNED));
        }
        static int length(String s){
            return (int)s.codePoints().filter(c->{
                int kind=Character.getType(c);
                return !Character.isWhitespace(c)&&!Character.isSpaceChar(c)&&!Character.isISOControl(c)&&
                    kind!=Character.FORMAT&&kind!=Character.NON_SPACING_MARK&&kind!=Character.COMBINING_SPACING_MARK&&
                    kind!=Character.ENCLOSING_MARK&&kind!=Character.SURROGATE;
            }).count();
        }
        static String review(boolean company,String applicant,String code,String product,String version,String date,boolean ownership,boolean confirmed){
            if(length(applicant)==0||length(product)==0||length(version)==0||date.isEmpty()||!ownership)return "核对信息 · 请补齐"+(length(applicant)==0?"申请人全称":length(product)==0?"软件全称":length(version)==0?"软件版本号":date.isEmpty()?"开发完成日期":"权利来源")+"，再点“核对并继续”。";
            if(product.length()>160||product.codePoints().anyMatch(Character::isISOControl))return "软件全称请控制在 160 个字符以内，不含控制字符。";
            if(company&&!code.matches("[0-9ABCDEFGHJKLMNPQRTUWXY]{18}"))return "请核对企业统一社会信用代码。";
            try{if(!date.matches("[0-9]{4}-[0-9]{2}-[0-9]{2}"))return "请核对开发完成日期。";
                LocalDate completed=LocalDate.parse(date);
                if(completed.getYear()==0)return "请核对开发完成日期。";
                if(completed.isAfter(LocalDate.now(java.time.ZoneOffset.ofHours(8))))return "开发完成日期不能晚于今天（北京时间）。";
            }
            catch(Exception e){return "请核对开发完成日期。";}
            return confirmed?"":"请先对照原件核对字段并确认。";
        }
        static String reviewRecord(Map<String,String> values,boolean company,String ownership,boolean confirmed,
                                   String digest,java.time.Instant recognizedAt)throws org.json.JSONException{
            if(!review(company,values.get("applicant"),values.get("code"),values.get("product"),
                values.get("version"),values.get("complete"),Arrays.asList("independent","collab","assign").contains(ownership),
                confirmed).isEmpty())return null;
            JSONObject fields=new JSONObject();
            for(String key:new String[]{"applicant","product","version","complete"})fields.put(key,values.get(key));
            fields.put("code",company?values.get("code"):"").put("ownership",ownership);
            Object source=JSONObject.NULL;
            if(digest!=null&&recognizedAt!=null)source=new JSONObject().put("sha256",digest)
                .put("engine","DeviceOcr").put("recognizedAt",recognizedAt.toString());
            return new JSONObject().put("schema","xj-internal-review-0.4")
                .put("status","内部核对记录，非官方申请材料；未提交").put("applicantType",company?"company":"person")
                .put("fields",fields).put("source",source).put("manuallyConfirmed",true)
                .put("confirmedAt",java.time.Instant.now().toString()).put("stampAuthentication","未验证")
                .put("remaining",new org.json.JSONArray(Arrays.asList("主体证明及适用权属附件","发表、分类和技术环境等官网字段",
                    "同版本源程序和文档","官网要求及正式签章页"))).toString();
        }
        static String precheck(boolean used,boolean none,String text,boolean fields,boolean materials){
            if(used)return "有 AI 相关使用，请先向登记机构确认。";
            if(!none)return "请核实 AI 使用情况。";
            int n=length(text);
            if(n<500||n>1300)return "材料预检 · 功能说明当前 "+n+" 字，请调整至 500–1300 字后再预检。";
            return fields&&materials?"":"材料预检 · 请核对并勾选"+(!fields?"当次官网表单":"同版本源码、文档和权属材料")+"。";
        }
        static String pair(String first,String second,boolean confirmed,String a,String b){
            if(!validEvidenceId(first)||!first.equals(second))return "两份材料流水号须一致且非空。";
            if(!confirmed)return "签章关联 · 请核对原件和签章成品，勾选两处确认后再关联。";
            if(a.isEmpty()||b.isEmpty())return "请提供原件与签章成品 PDF。";
            return a.equals(b)?"两份材料字节完全相同，请核实是否遗漏签章。":"";
        }
        static byte[] deliveryPdf(byte[] document)throws Exception{
            try{
                fingerprint(new java.io.ByteArrayInputStream(document));
                return document;
            }catch(Exception invalid){
                java.util.Arrays.fill(document,(byte)0);
                throw invalid;
            }
        }
        static String fingerprint(InputStream input)throws Exception{
            MessageDigest hash=MessageDigest.getInstance("SHA-256");
            byte[] block=new byte[16384],header=new byte[9],tail=new byte[4096];
            int total=0,n;
            while((n=input.read(block))!=-1){
                if(Thread.currentThread().isInterrupted()||total+n>15*1024*1024)throw new IOException();
                if(total<header.length)System.arraycopy(block,0,header,total,Math.min(n,header.length-total));
                int copied=Math.min(n,tail.length);
                int retained=Math.min(total,tail.length-copied);
                if(retained>0)System.arraycopy(tail,Math.min(total,tail.length)-retained,tail,0,retained);
                System.arraycopy(block,n-copied,tail,retained,copied);
                hash.update(block,0,n);total+=n;
            }
            if(total<9||!new String(header,StandardCharsets.US_ASCII).matches("%PDF-(1\\.[0-7]|2\\.0)[\\r\\n]"))
                throw new IOException();
            int length=Math.min(total,tail.length);
            Matcher end=Pattern.compile("startxref[ \\t\\r\\n]+([0-9]{1,20})[ \\t\\r\\n]+%%EOF[ \\t\\r\\n]*\\z")
                .matcher(new String(tail,0,length,StandardCharsets.US_ASCII));
            if(!end.find())throw new IOException();
            try{
                long offset=Long.parseLong(end.group(1));
                if(offset<9||offset>=total-length+end.start())throw new IOException();
            }catch(NumberFormatException invalid){throw new IOException(invalid);}
            return digestText(hash.digest());
        }
        static String digestText(byte[] digest){
            StringBuilder hex=new StringBuilder();
            for(byte v:digest)hex.append(String.format(Locale.ROOT,"%02x",v&255));
            return hex.toString();
        }
        static int formDirection(List<String> raw){
            List<String> labels=Arrays.asList("申请人类别","申请人全称","企业统一社会信用代码","软件全称","软件版本号","开发完成日期","发表状态","权利来源","情况补充");
            Set<Integer> seen=new HashSet<>();
            boolean ordered=true;
            int last=-1;
            for(String block:raw)for(String row:block.split("\n")){
                int i=labels.indexOf(row.replaceAll("[\\s　]+","").replaceFirst("[:：|丨]+$",""));
                if(i>=0&&seen.add(i)){
                    if(i<last)ordered=false;
                    last=i;
                }
            }
            return seen.size()<4?0:ordered?1:-1;
        }
        static Map<String,String> parse(List<String> lines){
            String[][] labels={{"applicant","申请人全称","企业名称","公司名称"},{"code","企业统一社会信用代码","统一社会信用代码"},
                {"product","软件全称"},{"version","软件版本号","版本号"},{"complete","开发完成日期"},{"ownership","权利来源"}};
            Map<String,String> data=new HashMap<>();
            Set<String> conflicts=new HashSet<>();
            List<String> rows=new ArrayList<>();
            for(String raw:lines)rows.addAll(Arrays.asList(raw.split("\\r\\n|[\\r\\n\\f\\x0B\\x85\\u2028\\u2029]",-1)));
            Set<String> headings=new HashSet<>();
            for(String[] group:labels)for(int j=1;j<group.length;j++)headings.add(group[j]);
            Set<String> stops=new HashSet<>(headings);
            stops.addAll(Arrays.asList("申请人类别","发表状态","情况补充","内部资料核对","签章","身份证号","联系电话","联系人","地址"));
            Map<Integer,String> pairs=new HashMap<>();
            for(int i=0;i+1<rows.size();i++){
                String heading=rows.get(i).replaceAll("[\\s　]+","").replaceFirst("[:：|丨]+$","");
                if(!headings.contains(heading))continue;
                String next=rows.get(i+1).replaceAll("[\\s　]+","");
                if(next.isEmpty()||stops.stream().anyMatch(next::startsWith)||next.matches(".*[:：□].*"))continue;
                pairs.put(i,heading);
            }
            if(new HashSet<>(pairs.values()).size()>=2)for(Map.Entry<Integer,String> entry:pairs.entrySet()){
                int i=entry.getKey();
                rows.set(i,entry.getValue()+"："+rows.get(i+1));
                rows.set(i+1,"");
            }
            for(String part:rows){
                String line=part.replaceAll("[\\s　]+","");
                for(String[] group:labels)for(int j=1;j<group.length;j++)if(line.startsWith(group[j])){
                    String value=line.substring(group[j].length()).replaceFirst("^[:：|丨 ]+","");
                    if("product".equals(group[0])||"applicant".equals(group[0])||"version".equals(group[0])){
                        int at=0,matched=0;
                        while(at<part.length()&&matched<group[j].length())
                            if(!Character.isWhitespace(part.charAt(at++)))matched++;
                        value=part.substring(at).replaceFirst("^[\\s　:：|丨]+","").replaceFirst("[\\s　]+$","");
                    }
                    if(value.isEmpty()||conflicts.contains(group[0]))continue;
                    String prior=data.get(group[0]);
                    if(prior!=null&&!prior.equals(value)){
                        data.remove(group[0]);
                        conflicts.add(group[0]);
                    }else data.put(group[0],value);
                }
            }
            if(data.containsKey("ownership")&&!data.get("ownership").matches("独立开发|合作开发|委托开发|合作|委托|合作[或／/]委托|受让|受让取得|获许可改进|受让[或／/]获许可改进"))
                data.remove("ownership");
            if(data.containsKey("code"))data.put("code",data.get("code").toUpperCase(Locale.ROOT));
            if(data.containsKey("complete")){
                Matcher m=Pattern.compile("(20[0-9]{2})[年./-]([0-9]{1,2})[月./-]([0-9]{1,2})日?").matcher(data.get("complete"));
                data.put("complete",m.matches()?String.format(Locale.ROOT,"%s-%02d-%02d",m.group(1),Integer.parseInt(m.group(2)),Integer.parseInt(m.group(3))):"");
            }
            return data;
        }
        static String verifiedReceipt(JSONObject reply,String serial,String original,String signed,String reference){
            if(reply==null||!validEvidenceId(serial)||original.isEmpty()||signed.isEmpty()||original.equals(signed)||
                !"verified".equals(reply.opt("state"))||!serial.equals(reply.opt("flowSerial")))return "";
            JSONObject proof=reply.optJSONObject("evidence");
            if(proof==null||!Boolean.TRUE.equals(proof.opt("verified"))||
                (proof.has("service")&&!"copyright".equals(proof.opt("service")))||
                (proof.has("reference")&&!reference.equals(proof.opt("reference")))||
                (proof.has("flowSerial")&&!serial.equals(proof.opt("flowSerial")))||
                !original.equals(proof.opt("originalSha256"))||!signed.equals(proof.opt("signedSha256")))return "";
            String number=field(proof,"evidenceRef"),time=field(proof,"updatedAt");
            if(!validEvidenceId(number)||!number.equals(proof.opt("evidenceRef"))||number.equals(reference))return "";
            try{
                if(java.time.OffsetDateTime.parse(time).isAfter(java.time.OffsetDateTime.now()))return "";
            }catch(java.time.DateTimeException invalid){return "";}
            String label;
            switch(field(proof,"state")){
                case "received":label="已收件";break;
                case "accepted":label="已受理";break;
                case "needs_material":label="需补正";break;
                case "rejected":label="未通过";break;
                case "completed":label="办理完成";break;
                case "revoked":label="已撤销";break;
                default:return "";
            }
            return label+" · 回执 "+number+" · "+time;
        }
        static String field(JSONObject r,String key){Object value=r.opt(key);return value instanceof String?((String)value).trim():"";}
        static boolean matches(JSONObject r,String scope,String ref,String id){
            return r!=null&&Boolean.TRUE.equals(r.opt("ok"))&&!scope.isEmpty()&&scope.equals(field(r,"scope"))&&
                "copyright".equals(field(r,"service"))&&!ref.isEmpty()&&ref.equals(field(r,"reference"))&&
                !id.isEmpty()&&id.equals(field(r,"requestId"));
        }
    }

    private static final class Form extends LinearLayout {
        static final String TEMPLATE="<!doctype html><html lang=\"zh-Hans\"><head><meta charset=\"utf-8\"><title>软著办理信息确认表</title><style>@page{size:A4;margin:15mm}body{max-width:180mm;margin:15mm auto;color:#172744;font:14px/1.7 system-ui,sans-serif}h1{font-size:24px;margin:5px 0}table{border-collapse:collapse;width:100%;margin:16px 0}th,td{border:1px solid #57667e;padding:8px;text-align:left;height:25px}th{width:34%;background:#eef4ff}.sign{height:80px;border:1px solid #57667e;padding:10px}.note{color:#455778;font-size:12px}@media print{body{margin:0}button{display:none}}</style></head><body><div class=\"note\">玄钧 AI · 仅供客户资料确认，不是官方表格或代理授权书</div><h1>软著办理信息确认表</h1><p>请确认已填写内容，补填空白项。无需在本表贴身份证、上传源码或填写验证码。</p><table><tr><th>申请人类别</th><td>□ 企业／组织　□ 个人</td></tr><tr><th>申请人全称</th><td></td></tr><tr><th>企业统一社会信用代码</th><td></td></tr><tr><th>软件全称</th><td></td></tr><tr><th>软件版本号</th><td></td></tr><tr><th>开发完成日期</th><td>　　　年　　　月　　　日</td></tr><tr><th>发表状态</th><td>□ 未发表　□ 已发表（首次日期、地点：　　　　）</td></tr><tr><th>权利来源</th><td>□ 独立开发　□ 合作／委托　□ 受让／获许可改进</td></tr><tr><th>情况补充</th><td></td></tr></table><p>本人／本单位确认以上资料真实，供本次软著资料核对使用。正式申报以中国版权保护中心要求为准。</p><div class=\"sign\">内部资料核对（选填）：　　　　　　　　　　　　日期：　　　　年　　　月　　　日</div><p class=\"note\">填完后请用清晰、完整、无遮挡的照片或扫描件返回。官方确认签章页应在官网填报后另行下载处理。</p></body></html>";
        static final int BLUE=0xff1f62da,INK=0xff172744;
        static final String[] STAGES={"一页表","核对信息","材料预检","签章关联","原单预览"};
        final Map<String,EditText> fields=new LinkedHashMap<>();
        final Map<String,CompoundButton> flags=new LinkedHashMap<>();
        final LinearLayout[] pages=new LinearLayout[5];
        final Handler main=new Handler(Looper.getMainLooper());
        final ExecutorService io=Executors.newSingleThreadExecutor();
        final TextView heading,notice;
        final TextView[] caseSummary=new TextView[3];
        TextView counter,binding,original,signed,hostReceipt;
        Button prepare,receipt,wallet;
        volatile java.util.function.Function<Bitmap,List<String>> localReader;
        Function<String,String> bridge;
        String scope="",reference="",id="",first="",second="",pick="";
        boolean paired,receiptAvailable;
        Uri originalUri,signedUri;
        String recognizedDigest;
        java.time.Instant recognizedAt;
        int pending=-1,step;
        volatile int epoch;
        boolean busy,prepared,changing;
        volatile boolean closed;
        private Map<String,String> draft;
        private TextView draftNotice;
        private boolean restoredSoftware;
        private static final List<String> draftKeys=Arrays.asList("product","version","complete","existingText");
        void restoreDraft(Map<String,String> saved){
            if(saved==null)return;
            draftNotice.setText("同一授权订单可恢复软件信息。离页清除申请人和文件。");
            changing=true;
            try{
                for(String key:draftKeys){
                    fields.get(key).setText(saved.getOrDefault(key,""));
                    if(!value(key).isEmpty())restoredSoftware=true;
                }
                if(restoredSoftware)((RadioGroup)flags.get("company").getParent()).clearCheck();
                counter.setText("本地参考计数 "+Rules.length(value("existingText"))+" 字，官网计数为准。");
                draft=saved;
            }finally{changing=false;}
        }
        void saveDraft(){
            if(closed||draft==null)return;
            for(String key:draftKeys)draft.put(key,fields.get(key).getText().toString());
        }
        Form(Context context,Function<String,String> request){
            super(context);bridge=request;setOrientation(VERTICAL);setBackgroundColor(Color.WHITE);
            setPadding(dp(8),dp(6),dp(8),dp(12));
            setSaveEnabled(false);setSaveFromParentEnabled(false);
            setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
            heading=label(this,"");heading.setTextSize(17);heading.setTypeface(null,android.graphics.Typeface.BOLD);
            notice=label(this,"");notice.setTag("notice");notice.setAccessibilityLiveRegion(ACCESSIBILITY_LIVE_REGION_POLITE);
            for(int i=0;i<5;i++){pages[i]=new LinearLayout(context);pages[i].setOrientation(VERTICAL);addView(pages[i],-1,-2);}
            changing=true;build();changing=false;if(authorize())show(0);
        }
        int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
        TextView label(LinearLayout parent,String text){
            TextView t=new TextView(getContext());t.setTextColor(INK);t.setTextSize(13);t.setPadding(0,dp(5),0,dp(5));t.setText(text);
            parent.addView(t,-1,-2);return t;
        }
        Button button(LinearLayout p,String key,String value,boolean primary,Runnable action){
            // Reserve space above the host navigation when a primary action is scrolled into view.
            Button b=new Button(getContext()){
                @Override public boolean requestRectangleOnScreen(android.graphics.Rect area,boolean immediate){
                    if(!primary||area.bottom<getHeight())return super.requestRectangleOnScreen(area,immediate);
                    android.graphics.Rect visible=new android.graphics.Rect(area);
                    visible.bottom+=dp(12);
                    return super.requestRectangleOnScreen(visible,immediate);
                }
            };b.setTag(key);b.setText(value);b.setAllCaps(false);b.setTextSize(13);
            b.setMinWidth(0);b.setMinHeight(dp(48));b.setMaxWidth(dp(220));b.setPadding(dp(12),dp(6),dp(12),dp(6));
            GradientDrawable bg=new GradientDrawable();bg.setCornerRadius(dp(8));bg.setColor(primary?BLUE:Color.WHITE);
            bg.setStroke(dp(1),0xffcedef4);b.setBackground(bg);b.setTextColor(primary?Color.WHITE:INK);
            LayoutParams lp=new LayoutParams(-2,-2);lp.setMargins(0,dp(4),0,dp(primary?10:4));p.addView(b,lp);
            b.setOnClickListener(v->{
                if(closed||busy||!b.isEnabled()||p.getVisibility()!=VISIBLE||!authorize())return;
                notice.setText("");
                try{action.run();}catch(RuntimeException ex){if(!closed)notice.setText("操作未完成，请核对材料后重试。");}
            });return b;
        }
        void field(LinearLayout p,String key,String title,int stage){
            label(p,title);EditText v=new EditText(getContext());v.setTag(key);v.setContentDescription(title);
            v.setSaveEnabled(false);v.setTextColor(INK);v.setTextSize(13);v.setMinHeight(dp(48));v.setSingleLine(stage!=2);
            v.setImeOptions(android.view.inputmethod.EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);
            if(stage==2){v.setMinLines(4);v.setMaxLines(9);v.setGravity(android.view.Gravity.TOP);}
            int max=dp(key.equals("complete")?148:stage==2||stage==3?308:300);
            v.setMaxWidth(max);v.setMinWidth(max);p.addView(v,-2,-2);fields.put(key,v);
            v.addTextChangedListener(new TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(Editable s){
                    if(changing||closed)return;
                    if(stage==2)counter.setText("本地参考计数 "+Rules.length(s.toString())+" 字，官网计数为准。");
                    invalidateEvidence(stage,true);
                    if(closed)return;
                    if(stage==3)flags.get("flow".equals(key)?"originalConfirm":"signedConfirm").setChecked(false);
                    if(draftKeys.contains(key))saveDraft();
                }
            });
        }
        void group(LinearLayout p,int stage,String... pairs){
            RadioGroup group=new RadioGroup(getContext());p.addView(group,-1,-2);
            for(int i=0;i<pairs.length;i+=2){
                RadioButton v=new RadioButton(getContext());v.setId(View.generateViewId());v.setTag(pairs[i]);
                v.setSaveEnabled(false);v.setText(pairs[i+1]);v.setTextColor(INK);v.setTextSize(13);v.setMinHeight(dp(48));
                flags.put(pairs[i],v);group.addView(v,-1,-2);
            }
            group.setOnCheckedChangeListener((g,chosen)->invalidateEvidence(stage,true));
        }
        void check(LinearLayout p,String key,String text,int stage){
            CheckBox box=new CheckBox(getContext());box.setTag(key);box.setText(text);box.setTextSize(13);box.setTextColor(INK);
            box.setMinHeight(dp(48));box.setSaveEnabled(false);p.addView(box,-1,-2);flags.put(key,box);
            box.setOnCheckedChangeListener((v,c)->invalidateEvidence(stage,false));
        }
        void advancePreparation(){
            if(closed||busy||loading||pending!=-1||prepared)return;
            if(!review()){show(1);review();return;}
            if(!precheck()){show(2);precheck();return;}
            show(3);
            if(!paired){bindForPreparation();return;}
            prepare();
        }
        void bindForPreparation(){
            String failure=Rules.pair(value("flow"),value("signedFlow"),yes("originalConfirm")&&yes("signedConfirm"),first,second);
            if(!failure.isEmpty()){binding.setText(failure);notice.setText("资料预检已通过。请核对签章页和流水号。");return;}
            verifyFiles(this::finishPrepare);
        }
        void portalAddress(LinearLayout page,String key){
            button(page,key,"复制版权中心官网地址",false,()->{
                android.content.ClipboardManager clipboard=(android.content.ClipboardManager)getContext().getSystemService(Context.CLIPBOARD_SERVICE);
                if(clipboard==null){notice.setText("无法复制，请使用上方官网地址。");return;}
                clipboard.setPrimaryClip(android.content.ClipData.newPlainText("中国版权保护中心","https://www.ccopyright.com.cn/"));
                notice.setText("已复制官网地址。请在可访问官网的浏览器中本人登录，核对后返回本页继续。");
            });
        }
        void build(){
            LinearLayout p=pages[0];
            label(p,"拍摄或扫描填好的信息确认表，识别仅在本机进行。也可直接手工填写。");
            button(p,"download","保存一页表",false,()->pick("download"));
            button(p,"ocr","导入并识别",true,()->pick("ocr"));
            label(p,"导入或填写后按步骤自动检查。缺项会暂停，提交前由本人核对。");
            button(p,"manual","手工填写",false,()->show(1));
            draftNotice=label(p,"仅供资料核对，无需上传证件或源码。离开业务或撤权后清除本次资料。");
            p=pages[1];group(p,1,"company","企业／组织","person","个人");flags.get("company").setChecked(true);
            field(p,"applicant","申请人全称",1);field(p,"code","企业统一社会信用代码（仅核格式，个人免填）",1);
            field(p,"product","软件全称",1);field(p,"version","软件版本号",1);field(p,"complete","开发完成日期（yyyy-MM-dd）",1);
            label(p,"权利来源");group(p,1,"independent","独立开发","collab","合作或委托","assign","受让或获许可改进");
            check(p,"reviewed","已对照原件逐项确认",1);
            button(p,"reviewNext","核对并继续",true,()->{if(review())show(2);});
            button(p,"backEntry","返回一页表",false,()->show(0));
            button(p,"exportReview","下载内部核对记录",false,()->{if(review())pick("review");});
            p=pages[2];caseSummary[0]=label(p,"");caseSummary[0].setTag("caseSummary2");label(p,"本步核对表单与材料。请本人使用已实名账号登录中国版权保护中心官网（www.ccopyright.com.cn），进入软件著作权登记，逐项比对 R11 表单，确认同版本材料齐全。下一步只关联签章文件，无需重复核表。\n\n开发、文档和登记材料的 AI 使用情况");
            portalAddress(p,"portalCheckAddress");
            group(p,2,"used","有相关使用","none","经办人已核对，未使用");
            field(p,"existingText","现有功能说明（参考 500–1300 字，不计空白）",2);counter=label(p,"");
            check(p,"fieldCheck","已逐项核对当次官网表单",2);check(p,"materialCheck","已核对同版本源码、人工文档和权属材料",2);
            button(p,"precheck","材料预检",true,()->{if(precheck())show(3);});
            button(p,"backReview","返回核对信息",false,()->show(1));
            p=pages[3];caseSummary[1]=label(p,"");caseSummary[1].setTag("caseSummary3");label(p,"表单预检已通过。请从官网取得正式签章页并签章。下方分别选择原件和签章成品，核对流水号后继续。");
            label(p,"关联两份签章文件后进入原单预览。只回填软件名称，文件留在本机，不扣次、不申报。");
            field(p,"flow","官方签章页流水号",3);button(p,"original","选择原件 PDF",false,()->pick("original"));original=label(p,"");
            check(p,"originalConfirm","已核对官方原件与本案一致",3);
            field(p,"signedFlow","签章成品流水号",3);button(p,"signed","选择签章成品 PDF",false,()->pick("signed"));signed=label(p,"");
            check(p,"signedConfirm","已核对签章成品与本案一致",3);
            button(p,"bind","检查两份文件",false,this::bind);binding=label(p,"");binding.setTag("binding");
            prepare=button(p,"prepare","核对并预览原单",true,this::advancePreparation);
            button(p,"backCheck","返回材料预检",false,()->show(2));
            p=pages[4];caseSummary[2]=label(p,"");caseSummary[2].setTag("caseSummary4");label(p,"原单预览 · 提交后可查询业务回执。需补正时按通知回原案补交，办结后从原案查看交付文件。官方受理以中国版权保护中心记录为准。");
            hostReceipt=label(p,"");hostReceipt.setTag("hostReceipt");
            button(p,"orderReview","核对原单回填内容",false,()->{
                if(closed||busy)return;
                hostReceipt.setText("本次回填清单 · "+(prepared?"仅软件全称："+value("product"):"尚未回填")+
                    "\n申请人、版本、说明和文件未随名称发送。未提交，未扣次。"+
                    (paired?"\n本机已关联原件与签章成品，流水号："+value("flow"):"\n尚缺签章关联，请返回“签章关联”。"));
                toTop();
            });
            button(p,"returnOrder","返回原订单核对",false,()->{
                if(!prepared){notice.setText("尚未回填，请先核对材料。");return;}
                JSONObject response=call("review_order");
                if(!closed&&(response==null||!"focused".equals(response.optString("state"))))
                    notice.setText("当前入口无法定位原单，请从企业服务打开本次订单。");
            });
            button(p,"editReview","修改申请信息",false,()->show(1));
            button(p,"editDescription","核对功能说明与材料",false,()->show(2));
            receipt=button(p,"receipt","查询业务回执",false,()->order("receipt"));
            wallet=button(p,"wallet","查看原单钱包",false,()->order("wallet"));
            label(p,"原单预览不代表已申报。请本人在中国版权保护中心（www.ccopyright.com.cn）核对后提交，并保存流水号。");
            portalAddress(p,"portalReviewAddress");
            button(p,"back","返回签章关联",false,()->show(3));
        }
        void refreshSummary(int page){
            for(TextView summary:caseSummary)if(summary!=null)summary.setText("");
            if(page>=2)caseSummary[page-2].setText("本案 · "+value("product")+"　"+value("version")+"\n申请人："+value("applicant")+"　开发完成："+value("complete")+
                "\n权利来源："+(yes("independent")?"独立开发":yes("collab")?"合作或委托":"受让或获许可改进")+
                "\n功能说明："+Rules.length(value("existingText"))+" 字　签章材料："+(paired?"已关联":"未关联")+"。修改请逐步返回核对信息。");
        }
        void show(int page){
            refreshSummary(page);
            step=page;epoch++;clearFocus();heading.setText((page+1)+" / 5　"+STAGES[page]);
            if(page==1&&restoredSoftware&&!yes("company")&&!yes("person"))
                notice.setText("已恢复软件信息。请重选主体和权利来源，重填申请人信息，重新核对文件并确认。");
            for(int i=0;i<5;i++)pages[i].setVisibility(i==page?VISIBLE:GONE);
            prepare.setEnabled(!prepared);receipt.setEnabled(prepared);wallet.setEnabled(prepared&&!reference.isEmpty());
            if(!prepared)hostReceipt.setText("还没有业务回执。已提交的申请可回原订单查询进度。");
            toTop();
        }
        void toTop(){
            post(()->{if(!closed&&getWidth()>0)requestRectangleOnScreen(new android.graphics.Rect(0,0,getWidth(),dp(100)),true);});
        }
        boolean yes(String key){return flags.get(key).isChecked();}
        String value(String key){
            String text=fields.get(key).getText().toString();
            int start=0,end=text.length();
            while(start<end&&(text.charAt(start)<=' '||Character.isSpaceChar(text.charAt(start))))start++;
            while(end>start&&(text.charAt(end-1)<=' '||Character.isSpaceChar(text.charAt(end-1))))end--;
            return text.substring(start,end);
        }
        void invalidateEvidence(int stage,boolean edited){
            if(changing||closed)return;
            if(prepared){
                prepared=false;
                call("invalidate");
                if(closed)return;
                prepare.setEnabled(true);
                receipt.setEnabled(false);
                wallet.setEnabled(false);
                hostReceipt.setText("");
            }
            id="";
            paired=false; if(step>=2)refreshSummary(step);
            changing=true;dirty=true;epoch++;binding.setText("");notice.setText("");
            if(stage<3){
                if(stage==1&&edited)flags.get("reviewed").setChecked(false);
                if(stage==1||edited){flags.get("fieldCheck").setChecked(false);flags.get("materialCheck").setChecked(false);}
                fields.get("flow").setText("");fields.get("signedFlow").setText("");
                flags.get("originalConfirm").setChecked(false);flags.get("signedConfirm").setChecked(false);
                originalUri=signedUri=null;
                first=second=id="";prepared=false;original.setText("");signed.setText("");hostReceipt.setText("");
            }
            changing=false;
        }
        boolean error(String s){
            if(s.isEmpty())return true;
            notice.setText(s);toTop();return false;
        }
        boolean review(){
            if(!yes("company")&&!yes("person"))return error("请选择企业／组织或个人。");
            return error(Rules.review(yes("company"),value("applicant"),value("code"),value("product"),value("version"),
                value("complete"),yes("independent")||yes("collab")||yes("assign"),yes("reviewed")));
        }
        boolean precheck(){
            return review()&&error(Rules.precheck(yes("used"),yes("none"),value("existingText"),yes("fieldCheck"),yes("materialCheck")));
        }
        boolean matchesSelection(Uri uri,String expected){
            if(uri==null)return false;
            try(InputStream input=getContext().getContentResolver().openInputStream(uri)){
                return input!=null&&Rules.fingerprint(input).equals(expected);
            }catch(Exception unavailable){return false;}
        }
        void bind(){
            if(!precheck())return;
            String result=Rules.pair(value("flow"),value("signedFlow"),yes("originalConfirm")&&yes("signedConfirm"),first,second);
            if(!result.isEmpty()){binding.setText(result);return;}
            verifyFiles(null);
        }
        void verifyFiles(Runnable after){
            if(loading||pending!=-1)return;
            Uri source=originalUri,completed=signedUri;
            String expectedFirst=first,expectedSecond=second;
            int mine=++epoch;
            loading=true;
            binding.setText("");
            io.submit(()->{
                boolean sourceValid=matchesSelection(source,expectedFirst);
                boolean completedValid=matchesSelection(completed,expectedSecond);
                main.post(()->{
                    loading=false;
                    if(closed||mine!=epoch||!authorize())return;
                    if(!sourceValid||!completedValid){
                        invalidateEvidence(3,true);
                        if(closed)return;
                        if(!sourceValid){
                            first="";originalUri=null;original.setText("");
                            flags.get("originalConfirm").setChecked(false);
                        }
                        if(!completedValid){
                            second="";signedUri=null;signed.setText("");
                            flags.get("signedConfirm").setChecked(false);
                        }
                        if(step==4)show(3);
                        binding.setText("文件已变化或无法读取，请重新选择并核对相应材料。");
                        return;
                    }
                    paired=true; if(step>=2)refreshSummary(step);
                    binding.setText("已在本机关联，流水号由本人录入，签章真实性未验证。未上传官网。\n原件 SHA-256 "+first+"\n成品 SHA-256 "+second);
                    if(after!=null)after.run();
                });
            });
        }
        JSONObject call(String action){
            if(closed||busy||bridge==null)return null;
            busy=true;
            try{
                JSONObject q=new JSONObject().put("action",action).put("service","copyright");
                if(!"scope".equals(action)){
                    q.put("scope",scope).put("requestId",id).put("reference",reference);
                    if("receipt".equals(action)&&paired&&receiptAvailable)q.put("flowSerial",value("flow"));
                    if("prepare".equals(action))q.put("title",value("product"));
                }
                JSONObject r=new JSONObject(bridge.apply(q.toString()));
                if(closed)return null;
                if(!Boolean.TRUE.equals(r.opt("ok"))){
                    if("revoked".equals(Rules.field(r,"state"))||"denied".equals(Rules.field(r,"state"))||
                        !scope.equals(Rules.field(r,"scope")))dispose();
                    return null;
                }
                if(!"copyright".equals(Rules.field(r,"service"))||!scope.isEmpty()&&!scope.equals(Rules.field(r,"scope"))){dispose();return null;}
                return r;
            }catch(Exception failure){return null;}finally{busy=false;}
        }
        boolean authorize(){
            JSONObject r=call("scope");
            if(r==null){dispose();return false;}
            String next=Rules.field(r,"scope"),ref=Rules.field(r,"reference");
            if(next.isEmpty()||ref.isEmpty()||!scope.isEmpty()&&!reference.equals(ref)){dispose();return false;}
            receiptAvailable=Boolean.TRUE.equals(r.opt("copyrightReceiptAvailable"));
            scope=next;reference=ref;return true;
        }
        void prepare(){
            if(prepared||loading||pending!=-1||!precheck())return;
            if(paired)verifyFiles(this::finishPrepare);
        }
        void finishPrepare(){
            if(closed||!paired)return;
            if(id.isEmpty())id=UUID.randomUUID().toString();
            JSONObject r=call("prepare");
            if(closed)return;
            if(!Rules.matches(r,scope,reference,id)||!"prepared".equals(Rules.field(r,"state"))){
                error("未完成回填，请核对原单后重试。");return;
            }
            prepared=true;hostReceipt.setText("软件全称已填入原订单。仅回填名称，尚未提交。请核对原单回填内容。");show(4);
        }
        void order(String action){
            if(!prepared)return;
            if("receipt".equals(action)&&paired&&receiptAvailable){
                verifyFiles(()->finishOrder(action));return;
            }
            finishOrder(action);
        }
        void finishOrder(String action){
            JSONObject r=call(action);
            if(closed)return;
            if(!Rules.matches(r,scope,reference,id)){hostReceipt.setText("未取得相符的原单回执，请核对后重试。");return;}
            if("receipt".equals(action)&&paired&&receiptAvailable){
                String verified=Rules.verifiedReceipt(r,value("flow"),first,second,reference);
                if(!verified.isEmpty()){hostReceipt.setText(verified);return;}
            }
            hostReceipt.setText("原订单 "+reference+"　"+("wallet".equals(action)?"已请求打开原单钱包。":
                "querying".equals(Rules.field(r,"state"))?"已请求查询原单中已提交申请的进度。":"暂未取得可核实的回执，办理进度待核实。请在原订单查询。"));
        }
        boolean dirty,loading;
        int pickerEpoch;
        void pick(String kind){
            if(pending!=-1||loading){error("正在处理上一份材料，请稍后重试。");return;}
            boolean record="review".equals(kind),output=record||"download".equals(kind);
            Intent picker=new Intent(output?Intent.ACTION_CREATE_DOCUMENT:Intent.ACTION_OPEN_DOCUMENT);
            picker.addCategory(Intent.CATEGORY_OPENABLE);
            picker.putExtra(Intent.EXTRA_LOCAL_ONLY,true);
            picker.setType(record?"application/json":output?"text/html":"ocr".equals(kind)?"image/*":"application/pdf");
            if(output)picker.putExtra(Intent.EXTRA_TITLE,record?"软著内部核对记录-非官方.json":"软著办理信息确认表.html");
            pick=kind;pending=BASE+(codes.getAndIncrement()&255);pickerEpoch=epoch;
            try{((Activity)getContext()).startActivityForResult(picker,pending);}
            catch(RuntimeException ex){pending=-1;pick="";error("无法打开文件选择器，请手工填写或稍后重试。");}
        }
        void selected(int code,Uri uri){
            if(closed||pending!=code)return;
            pending=-1;String kind=pick;pick="";
            if(pickerEpoch!=epoch||!authorize()||uri==null)return;
            if(!"content".equals(uri.getScheme())){error("请选择本机文件。");return;}
            boolean record="review".equals(kind);
            boolean ocr="ocr".equals(kind),download=record||"download".equals(kind),isSigned="signed".equals(kind);
            String document=TEMPLATE;
            if(record){
                if(!review())return;
                Map<String,String> values=new HashMap<>();
                for(String key:new String[]{"applicant","code","product","version","complete"})values.put(key,value(key));
                String ownership=yes("independent")?"independent":yes("collab")?"collab":"assign";
                try{
                    document=Rules.reviewRecord(values,yes("company"),ownership,yes("reviewed"),recognizedDigest,recognizedAt);
                }catch(org.json.JSONException invalid){error("无法生成内部核对记录。");return;}
                if(document==null)return;
            }
            final String outputText=document;
            if(!ocr&&!download){
                invalidateEvidence(3,true);
                if(closed)return;
                if(isSigned){signedUri=null;second="";signed.setText("");}else{originalUri=null;first="";original.setText("");}
                flags.get(kind+"Confirm").setChecked(false);binding.setText("");
            }
            loading=true;int mine=++epoch;
            notice.setText(ocr?"本机识别中，可切换为手工填写。":"正在处理本机文件。");
            io.submit(()->{
                Map<String,String> result=new HashMap<>();
                try{
                    if(download){
                        if(closed||mine!=epoch||Thread.currentThread().isInterrupted())throw new IOException();
                        byte[] encoded=outputText.getBytes(StandardCharsets.UTF_8);
                        try(OutputStream out=getContext().getContentResolver().openOutputStream(uri,"wt")){
                            if(out==null||closed||mine!=epoch||Thread.currentThread().isInterrupted())throw new IOException();
                            out.write(encoded);
                        }finally{Arrays.fill(encoded,(byte)0);}
                        result.put("saved","yes");
                    }else{
                        try(InputStream in=getContext().getContentResolver().openInputStream(uri)){
                            if(in==null)throw new IOException();
                            if(ocr)result.putAll(recognize(in));else result.put("hash",Rules.fingerprint(in));
                        }
                    }
                }catch(Exception failure){result.clear();}
                main.post(()->{
                    loading=false;
                    if(closed||mine!=epoch||!authorize())return;
                    if(download){notice.setText(result.containsKey("saved")?(record?"已保存内部核对记录，尚未提交。":"已保存空白信息确认表。"):"未能保存，请重试。");return;}
                    if(ocr){fill(result);return;}
                    notice.setText("");
                    if(!result.containsKey("hash")){error("请提供完整且不超过 15 MB 的 PDF。");return;}
                    dirty=true;
                    if(isSigned){signedUri=uri;second=result.get("hash");signed.setText("已选签章成品");}
                    else{originalUri=uri;first=result.get("hash");original.setText("已选官方原件");}
                });
            });
        }
        Map<String,String> recognize(InputStream in)throws Exception{
            ByteArrayOutputStream buffer=new ByteArrayOutputStream();
            byte[] chunk=new byte[16384];int n;
            while((n=in.read(chunk))!=-1){
                if(Thread.currentThread().isInterrupted()||buffer.size()+n>15*1024*1024)throw new IOException();
                buffer.write(chunk,0,n);
            }
            byte[] bytes=buffer.toByteArray();
            BitmapFactory.Options options=new BitmapFactory.Options();options.inJustDecodeBounds=true;
            Bitmap image=null;
            try{
                BitmapFactory.decodeByteArray(bytes,0,bytes.length,options);
                if(options.outWidth<1||options.outHeight<1||(long)options.outWidth*options.outHeight>20000000L)throw new IOException();
                options.inJustDecodeBounds=false;options.inSampleSize=1;
                while(Math.max(options.outWidth,options.outHeight)/options.inSampleSize>2400)options.inSampleSize*=2;
                image=BitmapFactory.decodeByteArray(bytes,0,bytes.length,options);
                if(image==null||Thread.currentThread().isInterrupted())throw new IOException();
                Map<String,String> fields=new HashMap<>();
                for(int angle:new int[]{0,90,270,180}){
                    if(Thread.currentThread().isInterrupted()||closed)throw new IOException();
                    android.graphics.Matrix matrix=new android.graphics.Matrix();
                    matrix.postRotate(angle);
                    Bitmap trial=angle==0?image:Bitmap.createBitmap(image,0,0,image.getWidth(),image.getHeight(),matrix,true);
                    try{
                        java.util.function.Function<Bitmap,List<String>> reader=localReader;
                        if(reader==null)throw new IOException("Local OCR unavailable");
                        List<String> lines=reader.apply(trial);
                        if(lines==null||closed)throw new IOException("Local OCR unavailable");
                        int direction=Rules.formDirection(lines);
                        if(direction==1||(angle==0&&direction==0)){
                            fields=Rules.parse(lines);
                            break;
                        }
                    }finally{if(trial!=image)trial.recycle();}
                }
                fields.put("sourceDigest",Rules.digestText(MessageDigest.getInstance("SHA-256").digest(bytes)));
                return fields;
            }finally{Arrays.fill(bytes,(byte)0);if(image!=null)image.recycle();}
        }
        void fill(Map<String,String> data){
            String digest=data.remove("sourceDigest");
            if(digest!=null&&digest.equals(recognizedDigest)){
                show(1);
                String time=java.time.format.DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm")
                    .withZone(java.time.ZoneId.systemDefault()).format(recognizedAt);
                notice.setText("已识别同一张表，保留现有核对内容。识别时间 "+time);
                return;
            }
            if(data.values().stream().noneMatch(value->Rules.length(value)>0)){
                show(1);notice.setText("未识别到可用字段，已保留原填写内容。");return;
            }
            invalidateEvidence(1,true);
            if(closed)return;
            changing=true;
            for(String k:new String[]{"applicant","code","product","version","complete"})fields.get(k).setText(data.getOrDefault(k,""));
            fields.get("existingText").setText("");counter.setText("");
            ((RadioGroup)flags.get("independent").getParent()).clearCheck();
            ((RadioGroup)flags.get("used").getParent()).clearCheck();
            String rights=data.getOrDefault("ownership","");
            boolean a=rights.contains("独立开发"),b=rights.contains("合作")||rights.contains("委托"),c=rights.contains("受让")||rights.contains("许可");
            if((a?1:0)+(b?1:0)+(c?1:0)==1)flags.get(a?"independent":b?"collab":"assign").setChecked(true);
            recognizedDigest=digest;
            recognizedAt=java.time.Instant.now();
            changing=false;saveDraft();show(1);notice.setText("请对照原件核对识别结果并补齐空白。");
        }
        void dispose(){
            for(TextView summary:caseSummary)if(summary!=null)summary.setText("");
            draft=null;
            if(closed)return;
            originalUri=signedUri=null;
            paired=receiptAvailable=false;
            recognizedDigest=null;recognizedAt=null;
            closed=true;epoch++;localReader=null;bridge=null;pending=-1;pick=scope=reference=id=first=second="";
            io.shutdownNow();main.removeCallbacksAndMessages(null);
            for(EditText field:fields.values()){
                // Empty the existing Editable before replacing it on revocation.
                field.getText().clear();
                field.setText("");
                field.clearFocus();
            }
            for(CompoundButton flag:flags.values())flag.setChecked(false);
            notice.setText("");binding.setText("");hostReceipt.setText("");counter.setText("");original.setText("");signed.setText("");
            removeAllViews();label(this,"会话已结束，请从当前账号重新进入软著申请。");
        }
    }
    public static boolean hasWork(View view){
        if(!(view instanceof Form))return false;
        Form f=(Form)view;
        return !f.closed&&(f.dirty||f.loading||f.busy||f.pending!=-1||f.prepared);
    }
}
