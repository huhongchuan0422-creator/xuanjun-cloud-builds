package com.xuanjun.customer.review;

import java.math.BigDecimal;
import java.util.*;
import org.json.*;

/** An account-bound quote and its original order receipt. No local balance mutation. */
final class WalletOrder {
    static final String PACK="service-pack", NONE="none";
    static final List<String> CHOICES=Collections.unmodifiableList(Arrays.asList(NONE,"newcomer","invitation","service_pack"));
    static final long LIMIT=99999999999999L;
    final String account, requestId;
    final SortedMap<String,Long> basket;
    final long expected;
    final int units;
    private Quote quote;
    private PackReceipt receipt;
    private volatile boolean awaitingRead;
    private String packSource;

    private static void check(boolean ok){
        if(!ok)throw new IllegalArgumentException("Invalid wallet data");
    }
    static String id(Object value){
        check(value instanceof String && ((String)value).matches("[A-Za-z0-9_][A-Za-z0-9_.:-]{0,127}"));
        return (String)value;
    }
    static long amount(Object value){
        check(value instanceof Integer || value instanceof Long);
        long n=((Number)value).longValue();
        check(n>=0 && n<=LIMIT);
        return n;
    }
    static SortedMap<String,Long> offers(JSONArray rows){
        check(rows!=null && rows.length()<=2000);
        SortedMap<String,Long> prices=new TreeMap<>();
        Set<String> duplicates=new HashSet<>();
        for(int i=0;i<rows.length();i++){
            JSONObject row=rows.optJSONObject(i);
            if(row==null || !Boolean.TRUE.equals(row.opt("listed")))continue;
            String key=id(row.opt("key"));
            JSONObject pricesByCurrency=row.optJSONObject("prices");
            Object raw=pricesByCurrency==null?null:pricesByCurrency.opt("CNY");
            // wallet_order provides quotes for listed products. checkoutPath is never opened.
            if(PACK.equals(key) || !(raw instanceof String) ||
                !((String)raw).matches("(?:0|[1-9][0-9]{0,11})(?:\\.[0-9]{1,2})?"))continue;
            long fen=new BigDecimal((String)raw).movePointRight(2).longValueExact();
            if(fen>0 && prices.put(key,fen)!=null)duplicates.add(key);
        }
        // An item identified only by key cannot disambiguate two billing modes.
        for(String key:duplicates)prices.remove(key);
        return prices;
    }
    WalletOrder(String user,Map<String,Long> selected){
        this(user,selected,1,UUID.randomUUID().toString().replace("-",""));
    }
    private WalletOrder(String user,Map<String,Long> selected,int count,String original){
        account=id(user);
        requestId=id(original);
        check(count>0&&count<=100&&(count==1||selected.containsKey(PACK)));
        units=count;
        check(!selected.isEmpty() && selected.size()<=100);
        long total=0;
        for(Map.Entry<String,Long> entry:selected.entrySet()){
            id(entry.getKey());
            long price=amount(entry.getValue());
            check(price>0 || (selected.size()==1 && PACK.equals(entry.getKey())));
            check(!PACK.equals(entry.getKey()) || selected.size()==1);
            total+=price;
        }
        expected=amount(total);
        basket=Collections.unmodifiableSortedMap(new TreeMap<>(selected));
    }
    static WalletOrder pack(String user){
        return pack(user,1);
    }
    static WalletOrder pack(String user,int count){
        return new WalletOrder(user,Collections.singletonMap(PACK,count*2000L),count,
            UUID.randomUUID().toString().replace("-",""));
    }
    static final class Quote {
        final String reference, version, benefit;
        final long gross,eligible,discount,due;
        final Set<String> choices;
        Quote(JSONObject data){
            reference=id(data.opt("reference"));version=id(data.opt("version"));
            benefit=id(data.opt("benefit"));
            gross=amount(data.opt("grossFen"));eligible=amount(data.opt("eligibleFen"));
            discount=amount(data.opt("discountFen"));due=amount(data.opt("dueFen"));
            check(gross>0 && eligible<=gross && discount<=eligible && due==gross-discount);
            check(NONE.equals(benefit)==(discount==0));
            JSONArray offered=data.optJSONArray("availableBenefits");
            check(offered!=null && offered.length()<=CHOICES.size());
            Set<String> entries=new HashSet<>();
            for(int i=0;i<offered.length();i++){
                String option=id(offered.opt(i));
                check(CHOICES.contains(option) && entries.add(option));
            }
            check(entries.contains(NONE) && entries.contains(benefit) && (eligible>0 || entries.size()==1));
            choices=Collections.unmodifiableSet(entries);
        }
    }
    Quote current(){return quote;}
    private JSONArray items() throws JSONException {
        JSONArray items=new JSONArray();
        for(String key:basket.keySet())items.put(new JSONObject().put("key",key).put("units",units));
        return items;
    }
    JSONObject prepare() throws JSONException {
        return new JSONObject().put("op","prepare").put("request_id",requestId).put("items",items());
    }
    JSONObject request(String choice) throws JSONException {
        if(quote==null){
            check(NONE.equals(choice));
            return prepare();
        }
        check(quote.choices.contains(choice));
        return new JSONObject().put("op","review").put("reference",quote.reference)
            .put("version",quote.version).put("benefit",choice);
    }
    // A replay of prepare returns the latest selection, including a review whose response was lost.
    void readBack(JSONObject data){
        check(quote!=null);
        accept(data,id(data.opt("benefit")));
    }
    void accept(JSONObject data,String choice){
        check(data!=null && account.equals(data.opt("user_id")) && requestId.equals(data.opt("request_id"))
            && "pending".equals(data.opt("state")) && "CNY".equals(data.opt("currency")));
        JSONArray items=data.optJSONArray("items");
        check(items!=null && items.length()==basket.size());
        int index=0;
        for(String key:basket.keySet()){
            JSONObject row=items.optJSONObject(index++);
            check(row!=null && row.length()==2 && key.equals(row.opt("key")) && amount(row.opt("units"))==units);
        }
        Quote next=new Quote(data);
        check(next.benefit.equals(choice) && (expected==0 || next.gross==expected));
        check(!basket.containsKey(PACK) || (next.eligible==0 && next.due==2000L*units));
        if(quote==null)check(NONE.equals(choice));
        else check(quote.reference.equals(next.reference) && quote.gross==next.gross &&
            quote.eligible==next.eligible && quote.choices.contains(choice));
        // Only the scalar benefit and discountFen belong to this contract.
        check(data.length()==13);
        if(basket.containsKey(PACK))packSource=data.toString();
        quote=next;
    }
    // Only the original, account-bound quote. Never persist payment consent or credentials.
    String packSource(){return packSource;}
    static WalletOrder resumePack(String owner,String raw)throws JSONException{
        JSONObject data=new JSONObject(raw);
        int count=data.getJSONArray("items").getJSONObject(0).getInt("units");
        WalletOrder order=new WalletOrder(owner,Collections.singletonMap(PACK,count*2000L),count,id(data.opt("request_id")));
        order.accept(data,NONE);
        order.awaitingRead=true;
        return order;
    }

    static final class PackReceipt {
        final String state;
        final Long stored;
        final long credit;
        PackReceipt(JSONObject data,Quote original,int units){
            check(data!=null&&original.reference.equals(data.opt("reference"))&&original.version.equals(data.opt("version")));
            check(amount(data.opt("units"))==units&&amount(data.opt("dueFen"))==original.due);
            credit=amount(data.opt("faceFen"));
            check(credit==units*10000L);
            state=id(data.opt("state"));
            check("QUOTED".equals(state)||"PAID".equals(state)||"REFUNDED".equals(state));
            stored=data.isNull("storedFen")?null:amount(data.opt("storedFen"));
            check(stored!=null||"QUOTED".equals(state));
        }
        boolean settled(){return !"QUOTED".equals(state);}
    }
    PackReceipt receipt(){return receipt;}
    boolean needsRead(){return awaitingRead;}
    boolean mayPay(){
        return !awaitingRead&&quote!=null&&basket.containsKey(PACK)&&receipt!=null&&!receipt.settled()
            &&receipt.stored!=null&&receipt.stored>=quote.due;
    }
    JSONObject packRequest(boolean pay)throws JSONException{
        check(basket.containsKey(PACK)&&quote!=null&&(!pay||mayPay()));
        String op=pay?"pack_pay":awaitingRead||receipt!=null?"pack_read":"pack_preview";
        JSONObject body=new JSONObject().put("op",op).put("reference",quote.reference).put("version",quote.version);
        if(pay){
            body.put("expectedFen",quote.due).put("termsAccepted",true);
            awaitingRead=true;
        }
        return body;
    }
    PackReceipt validate(JSONObject data){
        check(quote!=null&&basket.containsKey(PACK));
        PackReceipt next=new PackReceipt(data,quote,units);
        if(receipt!=null&&receipt.settled())check(next.settled()&&
            (!"REFUNDED".equals(receipt.state)||"REFUNDED".equals(next.state)));
        return next;
    }
    void record(PackReceipt value){
        receipt=value;
        awaitingRead=false;
    }

    static List<JSONObject> activePacks(JSONObject packs,long now){
        check(packs!=null && "CNY".equals(packs.opt("currency")));
        long total=amount(packs.opt("availableFen")),sum=0;
        JSONArray lots=packs.optJSONArray("lots");
        check(total<=2000000 && lots!=null);
        List<JSONObject> valid=new ArrayList<>();
        for(int i=0;i<lots.length();i++){
            JSONObject lot=lots.optJSONObject(i);
            check(lot!=null && lot.opt("scope") instanceof String && lot.has("expires"));
            String scope=lot.optString("scope");
            check(!scope.trim().isEmpty() && scope.length()<=180);
            long value=amount(lot.opt("availableFen"));
            check(value>0 && value<=total-sum);
            sum+=value;
            if(!lot.isNull("expires")){
                long end=amount(lot.opt("expires"));
                check(end>0 && end<253401000000L);
                if(end<=now)continue;
            }
            valid.add(lot);
        }
        check(sum==total);
        return valid;
    }
}
