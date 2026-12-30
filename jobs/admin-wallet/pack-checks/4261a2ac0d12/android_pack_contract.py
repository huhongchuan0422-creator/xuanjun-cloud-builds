"""Cloud source projection for WalletOrder.java. No transport or view changes."""
from hashlib import sha256


BASE = 'd5d9d4aa9f46c6d527adc0ee2daa0705bc261f94a9ddac270eccbcd7b5edcbf0'

CONTRACT = '''    static WalletOrder pack(String user){
        return pack(user,1);
    }
    static WalletOrder pack(String user,int units){
        check(units>0);
        WalletOrder order=new WalletOrder(user,Collections.singletonMap(PACK,0L));
        order.packUnits=units;
        return order;
    }
    private int packUnits=1;
    private PackCall outstanding;
    private PackReceipt preview;
    private boolean attempted;
    private String settled;

    private void requirePack(String user){
        if(!account.equals(user))throw new SecurityException();
        check(quote!=null && basket.size()==1 && basket.containsKey(PACK));
        check(NONE.equals(quote.benefit) && quote.eligible==0 && quote.discount==0 && quote.due==quote.gross);
        check(quote.reference.matches("[0-9a-f]{32}") && quote.version.matches("[0-9a-f]{32}"));
    }
    final class PackCall {
        final String op;
        private final Quote bound;
        private boolean issued;
        private PackCall(String operation){
            op=operation;
            bound=quote;
        }
        JSONObject body() throws JSONException {
            synchronized(WalletOrder.this){
                check(outstanding==this && quote==bound && !issued);
                JSONObject data=new JSONObject().put("op",op).put("reference",bound.reference)
                    .put("version",bound.version);
                if("pack_pay".equals(op)){
                    check(!attempted);
                    data.put("expectedFen",bound.due).put("termsAccepted",true);
                    attempted=true;
                }
                issued=true;
                return data;
            }
        }
    }
    static final class PackReceipt {
        final String reference,version,state;
        final int units;
        final long dueFen;
        final Long faceFen,storedFen;
        private static Long optional(JSONObject data,String name){
            check(data.has(name));
            if(data.isNull(name))return null;
            Object value=data.opt(name);
            check(value instanceof Integer || value instanceof Long);
            long n=((Number)value).longValue();
            check(n>=0 && n<=9007199254740991L);
            return n;
        }
        private PackReceipt(JSONObject data,Quote q,int count){
            check(data!=null && data.length()==7);
            reference=id(data.opt("reference"));
            version=id(data.opt("version"));
            state=id(data.opt("state"));
            check(q.reference.equals(reference) && q.version.equals(version));
            check(amount(data.opt("units"))==count);
            units=count;
            dueFen=amount(data.opt("dueFen"));
            check(dueFen==q.due && dueFen>0);
            check("QUOTED".equals(state)||"PAID".equals(state)||"REFUNDED".equals(state));
            faceFen=optional(data,"faceFen");
            storedFen=optional(data,"storedFen");
            check(faceFen==null ? !"QUOTED".equals(state) : faceFen>0);
        }
    }
    synchronized PackCall packPreview(String user){
        requirePack(user);
        check(!attempted && settled==null);
        preview=null;
        return outstanding=new PackCall("pack_preview");
    }
    synchronized PackCall packPay(String user,boolean termsAccepted){
        requirePack(user);
        check(termsAccepted && !attempted && settled==null && outstanding==null && preview!=null);
        check(preview.version.equals(quote.version) && preview.reference.equals(quote.reference)
            && preview.dueFen==quote.due && preview.storedFen!=null && preview.storedFen>=quote.due);
        return outstanding=new PackCall("pack_pay");
    }
    synchronized PackCall packRead(String user){
        requirePack(user);
        preview=null;
        return outstanding=new PackCall("pack_read");
    }
    synchronized PackReceipt acceptPack(String user,PackCall call,JSONObject data){
        requirePack(user);
        check(call!=null && outstanding==call && call.issued && call.bound==quote);
        PackReceipt receipt=new PackReceipt(data,quote,packUnits);
        if("QUOTED".equals(receipt.state)){
            check(settled==null && !"pack_pay".equals(call.op));
            if("pack_preview".equals(call.op))preview=receipt;
        }else{
            check(!"REFUNDED".equals(settled) || "REFUNDED".equals(receipt.state));
            if("pack_pay".equals(call.op))check(preview!=null && preview.faceFen.equals(receipt.faceFen));
            settled=receipt.state;
            preview=null;
        }
        outstanding=null;
        return receipt;
    }'''


def project(data):
    """Require the reviewed source and preserve its bytes/text and line endings."""
    source = data.decode('utf-8') if isinstance(data, bytes) else data
    newline = '\r\n' if '\r\n' in source else '\n'
    source = source.replace('\r\n', '\n')
    if sha256(source.encode('utf-8')).hexdigest() != BASE:
        raise ValueError('ANDROID_WALLET_ORDER_DRIFT')
    changes = [
        ('''    static WalletOrder pack(String user){
        // The server supplies the current price for one pack.
        return new WalletOrder(user,Collections.singletonMap(PACK,0L));
    }''', CONTRACT),
        ('.put("key",key).put("units",1)', '.put("key",key).put("units",PACK.equals(key)?packUnits:1)'),
        ('amount(row.opt("units"))==1', 'amount(row.opt("units"))==(PACK.equals(key)?packUnits:1)'),
        ('    void accept(JSONObject data,String choice){', '    synchronized void accept(JSONObject data,String choice){'),
        ('        quote=next;', '''        if(basket.containsKey(PACK)){
            check(!attempted && settled==null);
            outstanding=null;
            preview=null;
        }
        quote=next;'''),
    ]
    for old, new in changes:
        if source.count(old) != 1:
            raise ValueError('ANDROID_PACK_ANCHOR_DRIFT')
        source = source.replace(old, new)
    result = source.replace('\n', newline)
    return result.encode('utf-8') if isinstance(data, bytes) else result
