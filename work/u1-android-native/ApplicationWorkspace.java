package com.xuanjun.customer.review;

import java.io.IOException;
import java.util.Arrays;
import java.util.HashSet;
import java.util.Iterator;
import java.util.Set;
import org.json.JSONObject;

// Only the original metadata response is accepted. Open-records responses are out of scope.
final class ApplicationWorkspace {
    final String product,project,feature;
    final long revision;

    ApplicationWorkspace(JSONObject body)throws IOException{
        if(body==null)throw invalid();
        Set<String> keys=new HashSet<>(Arrays.asList("product","project","feature","revision"));
        for(Iterator<String> rows=body.keys();rows.hasNext();)if(!keys.remove(rows.next()))throw invalid();
        if(!keys.isEmpty())throw invalid();
        product=read(body,"product","[a-z0-9-]{1,80}");
        project=read(body,"project","[A-Za-z0-9_-]{1,100}");
        feature=read(body,"feature","[A-Za-z0-9_-]{1,100}");
        Object value=body.opt("revision");
        if(!(value instanceof Integer)&&!(value instanceof Long))throw invalid();
        revision=((Number)value).longValue();
        if(revision<=0||revision>=(1L<<53))throw invalid();
    }

    static boolean validSubject(String subject){
        return subject!=null&&!subject.trim().isEmpty()&&
            subject.codePointCount(0,subject.length())<=160&&subject.codePoints().noneMatch(Character::isISOControl);
    }

    private static String read(JSONObject body,String key,String format)throws IOException{
        Object value=body.opt(key);
        if(!(value instanceof String)||!((String)value).matches(format))throw invalid();
        return (String)value;
    }

    private static IOException invalid(){return new IOException("Invalid application route");}
}
