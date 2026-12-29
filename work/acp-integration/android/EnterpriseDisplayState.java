package com.xuanjun.enterprise;

import java.util.*;
import java.util.function.Predicate;

/** Pure, per-view selection and filtering rules. No persistence or account access. */
final class EnterpriseDisplayState {
    private EnterpriseDisplayState(){}
    static boolean adminPage(String page){
        return Arrays.asList("ai-name","enterprise-info","staff","cert","cert-verified","brand").contains(page);
    }
    static int seatPreviewCount(String raw){
        try{return Math.max(1,Math.min(99,Integer.parseInt(raw)));}catch(NumberFormatException invalid){return 1;}
    }
    static boolean sectionNameAvailable(String value,String previous,Collection<String> used){
        return value!=null&&!value.trim().isEmpty()&&value.length()<=20&&
                (value.equals(previous)||!used.contains(value.trim()));
    }
    static String parent(String page){
        switch(page){
            case "login":case "project":case "chat":case "settings":return "";
            case "first-password":case "reset":case "login-help":return "login";
            case "reset-done":return "reset";
            case "screen-assist":case "invite":case "meeting":case "optimization":return "chat";
            case "meeting-invite":return "meeting";
            case "optimization-system":case "optimization-feature":case "saas-quote":return "optimization";
            case "profile":case "password":case "ai-name":case "enterprise-info":case "languages":
            case "feedback":case "urgent":case "cert":case "help":case "brand":case "staff":case "reward":return "settings";
            case "cert-verified":return "cert";
            case "stored-balance":case "service-balance":case "coupon-balance":case "bill-detail":case "recharge":case "receipt":return "wallet";
            case "gift":return "coupon-balance";
            case "checkout-patent":case "patent-submit":return "patent";
            case "checkout":case "copyright-flow":return "copyright";
            case "checkout-trademark":case "trademark-flow":return "trademark";
            case "checkout-geo":case "geo-flow":return "geo";
            case "checkout-maintenance":case "checkout-seats":return "maintenance";
            case "checkout-seat-payment":return "checkout-seats";
            case "checkout-custom":return "saas-quote";
            default:return "project";
        }
    }
    static int tab(String page){
        String root=page;
        for(String next=parent(root);!next.isEmpty();next=parent(root))root=next;
        return "login".equals(root)?-1:"settings".equals(root)?2:"chat".equals(root)?1:0;
    }
    static final class Invite {
        private final Set<String> members=new LinkedHashSet<>(),experts=new LinkedHashSet<>();
        Set<String> selection(boolean external){return external?experts:members;}
        void clear(){members.clear();experts.clear();}
        static boolean duplicate(List<String> values){
            Set<String> seen=new HashSet<>();
            for(String value:values)if(!seen.add(value.trim().toLowerCase(Locale.ROOT)))return true;
            return false;
        }
        boolean ready(boolean external,List<String> fields,Predicate<String> valid){
            if(!external)return !members.isEmpty();
            if(fields.isEmpty()||fields.size()==1&&fields.get(0).trim().isEmpty())return !experts.isEmpty();
            if(!experts.isEmpty()||duplicate(fields))return false;
            for(String email:fields)if(!valid.test(email.trim()))return false;
            return true;
        }
    }
    static boolean matches(String[] row,String query,String start,String end){
        if(row==null||row.length<5)return false;
        String search=(row[0]+" · "+(row.length>5?row[5]:row[4])).toLowerCase(Locale.ROOT);
        if(!search.contains(query.trim().toLowerCase(Locale.ROOT)))return false;
        if(start.isEmpty()&&end.isEmpty())return true;
        if(row[2]==null||row[2].length()<10)return false;
        String date=row[2].substring(0,10);
        return (start.isEmpty()||start.compareTo(date)<=0)&&(end.isEmpty()||date.compareTo(end)<=0);
    }
    static List<String[]> related(List<String[]> transactions,String ref){
        List<String[]> result=new ArrayList<>();
        if(ref!=null&&!ref.isEmpty())for(String[] row:transactions)
            if(row!=null&&row.length>=5&&ref.equals(row[4]))result.add(row);
        return result;
    }
}
