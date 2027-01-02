package com.xuanjun.customer.review;

import java.util.ArrayList;
import java.util.Collections;
import java.util.Locale;
import java.util.Date;
import java.util.TimeZone;
import java.text.SimpleDateFormat;
import org.json.JSONArray;
import org.json.JSONObject;

/** Assemble an owner-checked snapshot before publishing any wallet rows. */
final class WalletStatement {
    interface Fetch { JSONObject get(String cursor) throws Exception; }
    private static String required(JSONObject entry,String field) {
        Object value=entry.opt(field);
        if(!(value instanceof String)||((String)value).trim().isEmpty())throw new IllegalArgumentException("statement field");
        return (String)value;
    }
    static String label(String[] row) {
        return row.length>9&&row[9]!=null&&row[9].matches("[A-Z]{1,2}[0-9]+")?row[9]:row[5];
    }
    static String currency(String[] row){
        String unit=row.length>10?row[10]:"";
        if("USDT".equals(unit))return "USDT";
        if("CNY".equals(unit))return "人民币";
        if(!unit.isEmpty())return "—";
        return row[6].contains("USDT")?"USDT":row[6].contains("¥")||row[6].contains("CNY")?"人民币":"—";
    }
    private static String category(String title,String status,String kind){
        if(!"流水".equals(kind))return kind;
        if("已退回".equals(status)||"已冲正".equals(status))return "冲回";
        if(title.endsWith("充值"))return "充值";
        if("服务包购买".equals(title))return "购买";
        if("已扣款".equals(status))return "消费";
        return kind;
    }
    static String[][] read(String owner,JSONObject benefits,Fetch fetch)throws Exception {
        if(owner==null||owner.trim().isEmpty())throw new SecurityException();
        if(benefits==null||benefits.isNull("statement"))throw new IllegalArgumentException("statement unavailable");
        JSONObject page=benefits.getJSONObject("statement");
        ArrayList<String[]> rows=new ArrayList<>();
        SimpleDateFormat format=new SimpleDateFormat("yyyy-MM-dd HH:mm",Locale.ROOT);
        format.setTimeZone(TimeZone.getTimeZone("Asia/Shanghai"));
        long priorTime=Long.MAX_VALUE,priorSequence=Long.MAX_VALUE,last=Long.MAX_VALUE;
        boolean first=true;
        for(;;){
            if(Thread.currentThread().isInterrupted())throw new InterruptedException();
            if(page==null||((!first||page.has("user_id"))&&!owner.equals(page.opt("user_id"))))throw new SecurityException();
            JSONArray entries=page.getJSONArray("entries");
            if(entries.length()>100||(!first&&entries.length()==0))throw new IllegalArgumentException("statement size");
            for(int i=0;i<entries.length();i++){
                JSONObject entry=entries.getJSONObject(i);
                Object instant=entry.opt("at");
                if(!(instant instanceof Long||instant instanceof Integer))throw new IllegalArgumentException("statement time");
                long at=((Number)instant).longValue();
                if(at<=0||at>=253401000000L||at>last)throw new IllegalArgumentException("statement order");
                last=at;
                String stamp=format.format(new Date(at*1000));
                String title=required(entry,"title"),status=required(entry,"status"),kind=required(entry,"kind");
                Object number=entry.opt("displayNo");
                rows.add(new String[]{"储值余额",stamp.substring(0,10),stamp.substring(11),category(title,status,kind),
                    title,required(entry,"reference"),required(entry,"amount"),"—",status,number instanceof String?(String)number:"",
                    entry.optString("currency","")});
            }
            if(!page.has("nextCursor"))throw new IllegalArgumentException("statement incomplete");
            if(page.isNull("nextCursor"))break;
            String cursor=required(page,"nextCursor");
            if(entries.length()==0||!cursor.matches("[0-9]{1,19}:[0-9]{1,19}"))throw new IllegalArgumentException("statement cursor");
            int colon=cursor.indexOf(':');
            long time=Long.parseLong(cursor.substring(0,colon)),sequence=Long.parseLong(cursor.substring(colon+1));
            if(time!=last||sequence<=0||time>priorTime||time==priorTime&&sequence>=priorSequence)
                throw new IllegalArgumentException("statement cursor order");
            priorTime=time;
            priorSequence=sequence;
            first=false;
            page=fetch.get(cursor);
        }
        // WorkspacePages iterates in reverse for the visible ledger.
        Collections.reverse(rows);
        return rows.toArray(new String[rows.size()][]);
    }
}
