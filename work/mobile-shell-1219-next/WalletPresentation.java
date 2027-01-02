package com.xuanjun.customer.review;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.*;

// State for a single signed-in screen. Totals in the production UI come from WalletOrder.
final class WalletPresentation {
    static final class Order {
        final String id,purpose,amount,currency,method,kind,day,network,status,posting;
        Order(String id,String purpose,String amount,String currency,String method,
              String kind,String day,String network,String status,String posting){
            this.id=id;this.purpose=purpose;this.amount=amount;this.currency=currency;
            this.method=method;this.kind=kind;this.day=day;this.network=network;
            this.status=status;this.posting=posting;
        }
        boolean matches(String[] filter){
            return ("全部".equals(filter[0])||currency.equals(filter[0])) &&
                ("全部".equals(filter[1])||kind.equals(filter[1])) &&
                (filter[2].length()!=10||day.compareTo(filter[2])>=0) &&
                (filter[3].length()!=10||day.compareTo(filter[3])<=0);
        }
    }
    static final class Sheet {
        final String title,amount,notice;
        final Map<String,String> options=new LinkedHashMap<>();
        String selected="none";
        Sheet(String title,String amount,String notice){
            this.title=title;this.amount=amount;this.notice=notice;
        }
        void select(String key){
            if(options.containsKey(key))selected=key;
        }
    }
    static final class Withdrawal {
        String scope,unit,recipient,network,status;
        String[] fees;
    }
    // An isolated gallery supplies amounts and states for the approved examples.
    interface Examples {
        String price(int quantity,boolean usdt);
        String credit(int quantity);
        String[] estimate(String value,String balance,boolean usdt);
        Order deposit(String value,boolean usdt,String network,boolean trade);
        String boundLabel();
        String resultLabel();
        String rules(boolean usdt);
        String demoLabel(boolean bind);
        String qrAsset();
    }
    Order order;
    Withdrawal withdrawal;
    boolean bound;
    String tradeValue="",tradeUnit="";
    static int quantity(String text){
        try{
            if(!text.matches("[0-9]{1,3}"))return 0;
            int count=Integer.parseInt(text);
            return count>0&&count<=100?count:0;
        }catch(NumberFormatException e){return 0;}
    }
    static boolean validAmount(String value){
        if(value==null||!value.matches("[0-9]{1,12}(?:[.][0-9]{1,2})?"))return false;
        return new BigDecimal(value).signum()>0;
    }
    static String money(BigDecimal value,boolean usdt){
        String number=value.setScale(2,RoundingMode.HALF_UP).toPlainString();
        return usdt?number+" USDT":"¥"+number;
    }
}
