package com.xuanjun.mobile;
import java.util.*;
import java.util.regex.*;
import java.text.Normalizer;

public final class BusinessFields {
    private static final Pattern CN=Pattern.compile("(?<![A-Z0-9])[0-9A-HJ-NP-RTUWXY]{2}[0-9]{6}[0-9A-HJ-NP-RTUWXY]{10}(?![A-Z0-9])");
    private static final Pattern REG=Pattern.compile("(?:REGISTRATION|COMPANY|BUSINESS|LICENSE|REGISTER|REG)\\s*(?:NO\\.?|NUMBER|ID|#)\\s*[:#-]?\\s*([A-Z0-9./-]{3,64})\\b");
    public static String number(List<String> lines,String region){
        Set<String> values=new HashSet<>();
        for(String s:lines){
            String line=Normalizer.normalize(s,Normalizer.Form.NFKC).toUpperCase(Locale.ROOT);
            boolean cn="CN".equals(region);
            Matcher m=cn?CN.matcher(line.replaceAll("\\s+","")):REG.matcher(line);
            while(m.find())values.add(m.group(cn?0:1));
        }
        return values.size()==1?values.iterator().next():null;
    }
    public static String name(List<String> lines){
        Set<String> names=new HashSet<>();
        for(String s:lines){
            String text=s.replaceAll("\\s+","").replaceFirst("^(企业名称|个体工商户名称|名称)[:：]?","");
            if(!text.matches("^(住所|地址|经营范围|法定代表人|发证机关|登记机关).*")&&
                text.matches("[一-鿿A-Za-z0-9（）()·]{3,100}(有限公司|公司|合作社|事务所|中心|商行|工厂)"))names.add(text);
        }
        return names.size()==1?names.iterator().next():null;
    }
}
