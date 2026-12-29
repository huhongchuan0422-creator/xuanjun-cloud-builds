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

    static long previewFen(String value,long limit){
        if(limit<=0||value==null||!value.trim().matches("[0-9]{1,17}(?:[.][0-9]{1,2})?"))return 0;
        try{
            long fen=new BigDecimal(value.trim()).movePointRight(2).longValueExact();
            return fen>0&&fen<=limit?fen:0;
        }catch(ArithmeticException overflow){return 0;}
    }
}
