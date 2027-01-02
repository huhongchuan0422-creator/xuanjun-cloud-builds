package com.xuanjun.enterprise;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

// Server prices are integer fen. Every displayed or settled order must match its own quote.
final class BusinessOrder {
    final String reference,service,subject;
    final long gross,net;
    final int units;
    private BusinessOrder(String ref,String service,String subject,int units,long gross,long net){
        this.reference=ref;this.service=service;this.subject=subject;this.units=units;
        this.gross=gross;this.net=net;
    }
    static long number(JSONObject o,String key,long absent) throws JSONException {
        if(!o.has(key))return absent;
        Object v=o.get(key);
        if(!(v instanceof Integer || v instanceof Long))throw new JSONException("money type");
        long n=((Number)v).longValue();
        if(n<0)throw new JSONException("negative amount");
        return n;
    }
    // A create/status reply may omit the discount fields. Never override the locked total.
    private static long benefit(JSONObject o,long expected,String service) throws JSONException {
        boolean ip="copyright".equals(service)||"trademark".equals(service);
        if(!"CNY".equals(o.optString("currency","CNY"))||o.isNull("currency")&&o.has("currency"))
            throw new JSONException("currency mismatch");
        long saving=0;
        for(String key:new String[]{"couponDeduction","packUsedFen","servicePackDeduction","invitationDeduction"}){
            long value=number(o,key,0);
            if(value==0)continue;
            if(ip&&!"couponDeduction".equals(key))throw new JSONException("wrong enterprise benefit");
            if(saving!=0)throw new JSONException("multiple benefits");
            saving=value;
        }
        if(expected>=0){
            if((saving!=0||o.has("couponDeduction")||o.has("packUsedFen")||
                o.has("servicePackDeduction")||o.has("invitationDeduction"))&&saving!=expected)
                throw new JSONException("changed discount");
            saving=expected;
        }
        if(ip&&o.has("benefit")){
            Object selected=o.opt("benefit");
            if(!"coupon".equals(selected)&&!"none".equals(selected))throw new JSONException("unknown benefit");
            if((expected>=0||o.has("couponDeduction"))&&"coupon".equals(selected)!=(saving>0))
                throw new JSONException("benefit changed");
        }
        int count=saving==0?0:1;
        long declared=number(o,"discountCount",count);
        JSONArray list=o.optJSONArray("discounts");
        if(declared>1||((expected>=0||saving!=0)&&declared!=count)||
           o.has("discounts")&&(list==null||list.length()!=declared))
            throw new JSONException("discount count");
        return saving;
    }
    static long selectedDue(JSONObject row,String service,String choice)throws JSONException{
        if(!("copyright".equals(service)||"trademark".equals(service))||
           !service.equals(row.opt("service"))||!("none".equals(choice)||"coupon".equals(choice))||
           !choice.equals(row.opt("benefit"))||!"CNY".equals(row.opt("currency"))||
           !row.has("netFee")||!row.has("couponDeduction"))throw new JSONException("benefit not locked");
        JSONArray options=row.optJSONArray("availableBenefits");
        boolean offered=false;
        for(int i=0;options!=null&&i<options.length();i++)
            if(choice.equals(options.opt(i)))offered=true;
        if(!offered)throw new JSONException("benefit not offered");
        return due(row);
    }
    static long due(JSONObject o) throws JSONException {
        long price=number(o,"price",-1),net=number(o,"netFee",price);
        if(price<=0||net<=0||net>price||benefit(o,price-net,o.optString("service"))!=price-net||
            price!=net&&!o.has("couponDeduction")&&!o.has("packUsedFen")&&
            !o.has("servicePackDeduction")&&!o.has("invitationDeduction"))
            throw new JSONException("benefit mismatch");
        return net;
    }
    static BusinessOrder created(JSONObject order,String service,String subject,int units,long price,long net) throws JSONException {
        String ref=order.getString("reference");
        if(!(order.get("reference") instanceof String)||ref.trim().isEmpty()||!service.equals(order.opt("service"))||
            !subject.equals(order.opt("subject"))||number(order,"price",-1)!=price||
            units<1||number(order,"units","seat_add".equals(service)?units:1)!=units||price<=0||net<=0||net>price||
            number(order,"netFee",net)!=net)throw new JSONException("wrong order");
        benefit(order,price-net,service);
        return new BusinessOrder(ref,service,subject,units,price,net);
    }
    JSONObject find(JSONArray pending) throws JSONException {
        JSONObject result=null;
        if(pending!=null)for(int i=0;i<pending.length();i++){
            JSONObject row=pending.getJSONObject(i);
            if(!reference.equals(row.optString("reference")))continue;
            if(result!=null||!reference.equals(row.opt("reference"))||!service.equals(row.opt("service"))||gross!=number(row,"price",-1)||
                !subject.equals(row.opt("subject"))||number(row,"units",1)!=units||
                net!=due(row)||number(row,"paid",0)>=net||number(row,"refunded",0)!=0)
                throw new JSONException("ambiguous wallet order");
            result=row;
        }
        return result;
    }
    static boolean confirmed(JSONObject receipt,String ref,String service,long net) throws JSONException {
        long price=number(receipt,"price",-1);
        if(price>=0&&price<net)return false;
        benefit(receipt,price<0?-1:price-net,service);
        return ref.equals(receipt.opt("reference"))&&(!receipt.has("service")||service.equals(receipt.opt("service")))&&
            (!receipt.has("state")||"paid".equals(receipt.opt("state")))&&
            net>0&&number(receipt,"netFee",net)==net&&number(receipt,"paid",-1)==net&&
            number(receipt,"refunded",-1)==0&&(!"seat_add".equals(service)||"active".equals(receipt.optString("seatOrderState")));
    }
    static boolean matchesPayment(JSONObject response,String ref,String service,long gross,long net,long remaining)throws JSONException{
        if(!ref.equals(response.opt("reference"))||(response.has("service")&&!service.equals(response.opt("service")))||
           number(response,"refunded",0)!=0||
           number(response,"amount",remaining)!=remaining||number(response,"price",gross)!=gross||
           number(response,"netFee",remaining)!=remaining||remaining<=0||remaining>net||net>gross)return false;
        benefit(response,gross-net,service);
        return true;
    }

    static boolean canPayStored(JSONObject row,long available){
        try {
            if(row==null||available<=0||!Boolean.TRUE.equals(row.opt("storedPaymentAvailable"))||
                !(row.opt("reference") instanceof String)||row.getString("reference").trim().isEmpty()||
                !(row.opt("service") instanceof String)||row.getString("service").trim().isEmpty()||
                !row.has("netFee")||number(row,"paid",0)!=0||number(row,"refunded",0)!=0||
                number(row,"storedPaid",0)!=0||number(row,"storedRefunded",0)!=0||
                "seat_add".equals(row.optString("service"))&&!"pending".equals(row.optString("seatOrderState")))return false;
            String code=row.getString("service");
            if(!("patent".equals(code)||"copyright".equals(code)||"trademark".equals(code)||
                 "geo".equals(code)||"maintenance".equals(code)||"seat_add".equals(code)))return false;
            long amount=due(row);
            return amount<=100000000000000L&&amount<=available&&
                number(row,"price",-1)-amount==number(row,"couponDeduction",0);
        } catch(JSONException invalid){return false;}
    }
    static boolean storedPaid(JSONObject row,JSONObject receipt,long expected){
        try {
            if(!canPayStored(row,expected)||expected!=due(row)||receipt==null)return false;
            String ref=row.getString("reference"),service=row.getString("service");
            long discount=number(row,"couponDeduction",0);
            if(number(row,"price",-1)-expected!=discount)return false;
            return ref.equals(receipt.opt("reference"))&&"CNY".equals(receipt.opt("currency"))&&
                "paid".equals(receipt.opt("state"))&&number(receipt,"amount",-1)==0&&
                number(receipt,"couponDeduction",-1)==discount&&number(receipt,"netFee",-1)==expected&&
                number(receipt,"storedPaid",-1)==expected&&number(receipt,"storedRefunded",-1)==0&&
                confirmed(receipt,ref,service,expected);
        } catch(JSONException invalid){return false;}
    }
}
