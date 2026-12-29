package com.xuanjun.customer.review;
import org.json.JSONArray;
import org.json.JSONObject;

public final class WalletStatementTest {
    static JSONObject entry(long time,Object number,String ref)throws Exception{
        return new JSONObject().put("kind","流水").put("at",time).put("title","对公到账充值")
            .put("amount","+¥10.00").put("status","已入账").put("reference",ref).put("displayNo",number);
    }
    static JSONObject page(JSONObject entry,String next)throws Exception{
        return new JSONObject().put("entries",new JSONArray().put(entry)).put("nextCursor",next==null?JSONObject.NULL:next);
    }
    static void reject(JSONObject first,JSONObject response)throws Exception{
        try{
            WalletStatement.read("A",new JSONObject().put("statement",first),cursor->response);
        }catch(IllegalArgumentException|SecurityException expected){return;}
        throw new AssertionError("invalid page accepted");
    }
    public static void main(String[] args)throws Exception{
        for(JSONObject invalid:new JSONObject[]{new JSONObject(),new JSONObject().put("statement",JSONObject.NULL)}){
            try{
                WalletStatement.read("A",invalid,c->{throw new AssertionError();});
                throw new AssertionError("missing source displayed as empty");
            }catch(IllegalArgumentException expected){}
        }
        JSONObject empty=new JSONObject().put("entries",new JSONArray()).put("nextCursor",JSONObject.NULL);
        assert WalletStatement.read("A",new JSONObject().put("statement",empty),c->null).length==0;
        reject(new JSONObject().put("entries",new JSONArray()),null);
        System.out.println("PASS missing and null source, missing cursor and true empty ledger distinguished");
        JSONObject one=entry(1704067200L,"FW1042","opaque-a");
        JSONObject two=entry(1704067200L,"X2","opaque-b").put("status","已退回");
        String cursor="1704067200:101";
        JSONObject first=page(one,cursor),next=page(two,null).put("user_id","A");
        int[] calls={0};
        String[][] rows=WalletStatement.read("A",new JSONObject().put("statement",first),c->{
            assert c.equals(cursor);calls[0]++;return next;
        });
        assert rows.length==2&&calls[0]==1;
        assert rows[1][1].equals("2024-01-01")&&rows[1][2].equals("08:00");
        assert rows[1][5].equals("opaque-a")&&WalletStatement.label(rows[1]).equals("FW1042");
        assert rows[0][5].equals("opaque-b")&&WalletStatement.label(rows[0]).equals("X2");
        assert rows[0][3].equals("冲回")&&rows[1][3].equals("充值");
        assert WalletStatement.label(new String[]{"","","","","","legacy"}).equals("legacy");
        for(Object bad:new Object[]{JSONObject.NULL,"","a123","AAA123","A123 ","W-3",9,"Z１２","D4\n"}){
            String[][] invalid=WalletStatement.read("A",new JSONObject().put("statement",page(entry(100,bad,"original"),null)),c->null);
            assert WalletStatement.label(invalid[0]).equals("original");
        }
        reject(first,page(two,null).put("user_id","B"));
        reject(first,page(two,cursor).put("user_id","A"));
        reject(first,page(entry(1704067201L,null,"bad"),null).put("user_id","A"));
        reject(first,page(two,null));
        reject(page(one,"bad"),next);
        reject(page(one,null).put("user_id","B"),next);
        System.out.println("PASS owner-bound paging, order, timestamps, raw reference, display fallback, cursor and user rejection");
    }
}
