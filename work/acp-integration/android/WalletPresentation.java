package com.xuanjun.enterprise;

import java.math.BigDecimal;
import java.util.*;
import org.json.*;

/** Read-only projection of the existing enterprise bills response. No account or network access. */
final class WalletPresentation {
    static final class Quote {
        final String reference,displayNo,subject,summary,scope;
        final long price,deduction,net;
        private Quote(JSONObject order,long gross,long saving,long due){
            reference=string(order,"reference");
            displayNo=displayNumber(order,reference);
            subject=string(order,"subject");
            summary=string(order,"summary");
            String detail=string(order,"content");
            scope=!detail.isEmpty()?detail:!summary.isEmpty()?summary:subject;
            price=gross;deduction=saving;net=due;
        }
    }
    private static final WalletPresentation NONE=new WalletPresentation(0,Collections.emptyMap());
    final long limit;
    final Map<String,Quote> orders;
    private WalletPresentation(long limit,Map<String,Quote> orders){
        this.limit=limit;this.orders=Collections.unmodifiableMap(orders);
    }
    private static String string(JSONObject obj,String key){
        Object value=obj.opt(key);
        return value instanceof String?((String)value).trim():"";
    }
    static String displayNumber(JSONObject row,String reference){
        if(reference==null||reference.trim().isEmpty())return "";
        Object number=row.opt("displayNo");
        return number instanceof String&&((String)number).matches("[A-Z]{1,2}[0-9]+")
            ?(String)number:reference;
    }
    static final class Movement {
        final String kind,label,reference,displayNo;
        final long at,delta;
        final Long after;
        Movement(String kind,String label,String reference,String displayNo,long at,long delta,Long after){
            this.kind=kind;
            this.displayNo=displayNo;
            this.label=label;this.reference=reference;this.at=at;this.delta=delta;this.after=after;
        }
    }
    private static Long integer(Object n){
        if(!(n instanceof Long||n instanceof Integer))return null;
        long value=((Number)n).longValue();
        return value>=-9007199254740991L&&value<=9007199254740991L?value:null;
    }
    // Null means unavailable. An explicitly empty array alone proves there were no rows.
    static List<Movement> movements(JSONObject bills,String field){
        JSONArray rows=bills.optJSONArray(field);
        if(rows==null)return null;
        List<Movement> result=new ArrayList<>();
        for(int i=0;i<rows.length();i++){
            JSONObject row=rows.optJSONObject(i);
            if(row==null||!"CNY".equals(row.opt("currency")))return null;
            Long at=integer(row.opt("occurred")),delta=integer(row.opt("delta")),after=integer(row.opt("balanceAfter"));
            if(at==null||at<=0||at>253402271999L||delta==null||delta==0)return null;
            String ref=string(row,"reference"),kind=string(row,"kind"),label;
            switch(field+"/"+kind){
                case "linkedFlows/debit":case "storedMovements/debit":label="支出";break;
                case "linkedFlows/refund":case "storedMovements/refund":label="退款";break;
                case "storedMovements/wechat":label="微信充值";break;
                case "storedMovements/owner_credit":label="补充值";break;
                case "storedMovements/bank_credit":label="对公到账充值";break;
                case "storedMovements/bank_reversal":label="对公充值冲正";break;
                case "couponMovements/issue":label="企业专属抵扣券发放";break;
                case "couponMovements/redeem":label="抵扣券核销";break;
                case "couponMovements/refund":label="抵扣券退回";break;
                case "serviceMovements/purchase":label="购入服务包";break;
                case "serviceMovements/spend":label="服务包抵扣";break;
                case "serviceMovements/refund":label="服务包退回";break;
                case "serviceMovements/reversal":label="服务包冲正";break;
                default:return null;
            }
            boolean debit="debit".equals(kind)||"bank_reversal".equals(kind)||"redeem".equals(kind)||
                    "spend".equals(kind)||"reversal".equals(kind);
            if(debit!=(delta<0)||(!"issue".equals(kind)&&(ref.isEmpty()||!ref.equals(row.opt("reference")))))return null;
            result.add(new Movement(kind,label,ref,displayNumber(row,ref),at,delta,after!=null&&after>=0?after:null));
        }
        return result;
    }
    private static Quote readOrder(JSONObject item){
        if(!"custom".equals(item.opt("service"))||!"CNY".equals(item.opt("currency"))||
           string(item,"reference").isEmpty()||string(item,"subject").isEmpty())return null;
        try{
            long price=BusinessOrder.number(item,"price",-1);
            long saving=BusinessOrder.number(item,"couponDeduction",0);
            long due=BusinessOrder.number(item,"netFee",-1);
            // Older pending-order projections omit zero paid/refunded fields.
            if(price<=0||saving>=price||due!=price-saving||BusinessOrder.due(item)!=due||
               BusinessOrder.number(item,"paid",0)!=0||BusinessOrder.number(item,"refunded",0)!=0||
               BusinessOrder.number(item,"storedPaid",0)!=0||BusinessOrder.number(item,"storedRefunded",0)!=0)return null;
            return new Quote(item,price,saving,due);
        }catch(JSONException invalid){return null;}
    }
    static WalletPresentation read(JSONObject profile,JSONObject bills,String actor,String focused){
        if(profile==null||bills==null||actor==null||actor.trim().isEmpty()||!actor.equals(profile.opt("id"))||
           !"admin".equals(profile.opt("role"))||!Boolean.TRUE.equals(profile.opt("canReadBills")))return NONE;
        long limit=0;
        try{limit=BusinessOrder.number(bills,"walletTopupLimit",0);}catch(JSONException invalid){/* Ignore only the invalid limit. */}
        Map<String,Quote> eligible=new LinkedHashMap<>();
        Set<String> seen=new HashSet<>();
        JSONArray pending=bills.optJSONArray("pendingOrders");
        for(int i=0;pending!=null&&i<pending.length();i++){
            JSONObject item=pending.optJSONObject(i);if(item==null)continue;
            String ref=string(item,"reference");
            if(ref.isEmpty()||ref.equals(focused))continue;
            if(!seen.add(ref)){eligible.remove(ref);continue;}
            Quote quote=readOrder(item);
            if(quote!=null)eligible.put(ref,quote);
        }
        return new WalletPresentation(limit,eligible);
    }
    static long previewFen(String value,long limit){
        if(limit<=0||value==null||!value.trim().matches("[0-9]{1,17}(?:[.][0-9]{1,2})?"))return 0;
        try{
            long fen=new BigDecimal(value.trim()).movePointRight(2).longValueExact();
            return fen>0&&fen<=limit?fen:0;
        }catch(ArithmeticException overflow){return 0;}
    }
}
