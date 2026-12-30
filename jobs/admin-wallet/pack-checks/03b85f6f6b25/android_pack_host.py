"""Cloud projection on the statement-enabled general Android host.

Uses the original request queue, cookie jar, CSRF, account header and page
generation. No transport, profile switch, background payment or retry loop.
"""
from hashlib import sha256


BASE = '47999530d078598f4dac94a245793bfb46cfbbbc819958e0f90a3622ca79eafc'

FLOW = '''    // These references belong only to the current login. A lost payment
    // response must not turn a new quantity selection into another debit.
    private WalletOrder packUnconfirmed,packClosed;
    private WalletOrder.PackCall packLatest;
    private final java.util.concurrent.atomic.AtomicReference<WalletOrder.PackCall> queuedPack=
        new java.util.concurrent.atomic.AtomicReference<>();
    private static final class PackAttempt {volatile boolean notDebited;}
    private PackAttempt packAttempt;
    private static final class PackNotDebited extends IOException {}

    private static boolean packRefusal(HttpsURLConnection connection,JSONObject sent){
        try(InputStream input=connection.getErrorStream();ByteArrayOutputStream output=new ByteArrayOutputStream()){
            if(input==null)return false;
            byte[] buffer=new byte[512];int count;
            while((count=input.read(buffer))!=-1){
                if(output.size()+count>4096)return false;
                output.write(buffer,0,count);
            }
            JSONObject refusal=new JSONObject(output.toString("UTF-8"));
            return "PACK_NOT_DEBITED".equals(refusal.opt("code"))
                &&sent.getString("reference").equals(refusal.opt("reference"))
                &&sent.getString("version").equals(refusal.opt("version"));
        }catch(Exception unknown){return false;}
    }

    private void startPack(int units){
        if(busy||signingOut||pages==null||!pages.active("packages")||account==null||proof==null||units<=0)return;
        if(packUnconfirmed!=null){
            queryPack(packUnconfirmed);
            return;
        }
        // The ordinary basket cache is keyed by SKU, not by pack quantity.
        packLatest=null;
        pending=WalletOrder.pack(account,units);
        submitChoice(WalletOrder.NONE);
    }

    private boolean packVisible(WalletOrder order){
        return !busy&&!signingOut&&pages!=null&&proof!=null&&order!=null
            &&order.account.equals(account)&&order.current()!=null
            &&(order==pending||order==packUnconfirmed)
            &&(packUnconfirmed==null||packUnconfirmed==order);
    }

    private void queryPack(WalletOrder order){
        if(!packVisible(order)||!pages.activePackVisit(pages.packVisit()))return;
        try{
            WalletOrder.PackCall call=(order==packUnconfirmed||order==packClosed)
                ?order.packRead(account):order.packPreview(account);
            exchangePack(order,call);
        }catch(IllegalArgumentException invalid){
            ui.text(feedback,"服务包订单暂时无法核实。");
        }
    }

    private void exchangePack(WalletOrder order,WalletOrder.PackCall call){
        final RequestScope origin=new RequestScope();
        final WorkspacePages view=pages;
        final long visit=view.packVisit();
        final PackAttempt attempt=packAttempt;
        final WalletOrder.Quote quote=order.current();
        final WalletOrder.PackReceipt[] answer={null};
        packLatest=call;
        request(scope->{
            if(!origin.current()||!order.account.equals(scope.member))throw new IOException();
            try{
                if("pack_pay".equals(call.op)&&!queuedPack.compareAndSet(call,null))throw new IOException();
                JSONObject response=http(scope,"wallet_order",call.body());
                if(!scope.current())throw new IOException();
                answer[0]=order.acceptPack(scope.member,call,response);
                return response;
            }catch(PackNotDebited refused){
                if("pack_pay".equals(call.op)&&attempt!=null)attempt.notDebited=true;
                return new JSONObject();
            }catch(SecurityException denied){
                // Preserve the existing authorization and session-expiry handling.
                throw denied;
            }catch(Exception unavailable){
                // Leave the order unresolved. Only an explicit query may follow.
                return new JSONObject();
            }
        },ignored->{
            if(!origin.live()||pages!=view||!view.activePackVisit(visit)
                    ||packLatest!=call||!packVisible(order)||order.current()!=quote)return;
            WalletOrder.PackReceipt receipt=answer[0];
            if(receipt!=null&&"QUOTED".equals(receipt.state)&&"pack_read".equals(call.op)
                    &&packUnconfirmed==order&&attempt!=null&&attempt==packAttempt&&attempt.notDebited){
                // A generic 409, timeout or QUOTED alone never permits a second charge.
                packClosed=order;
                packUnconfirmed=null;
                packAttempt=null;
                ui.text(feedback,"原单已核实未扣款，请重新选择份数并确认。");
                return;
            }
            if(receipt!=null&&("PAID".equals(receipt.state)||"REFUNDED".equals(receipt.state))){
                packClosed=order;
                if(packUnconfirmed==order){packUnconfirmed=null;packAttempt=null;}
                servicePackData=null;
            }
            Runnable query=()->{
                if(origin.live()&&pages==view&&view.activePackVisit(visit)
                        &&packLatest==call&&order.current()==quote)queryPack(order);
            };
            Runnable confirm=null;
            if("pack_preview".equals(call.op)&&receipt!=null&&"QUOTED".equals(receipt.state)
                    &&receipt.storedFen!=null&&receipt.storedFen>=receipt.dueFen&&packUnconfirmed==null){
                // Only the original sheet's explicit acceptance invokes this callback.
                confirm=()->{
                    if(!origin.live()||pages!=view||!view.activePackVisit(visit)||packLatest!=call||!packVisible(order)
                            ||order.current()!=quote||packUnconfirmed!=null||packClosed==order)return;
                    WalletOrder.PackCall payment=order.packPay(order.account,true);
                    packAttempt=new PackAttempt();
                    packUnconfirmed=order;
                    queuedPack.set(payment);
                    exchangePack(order,payment);
                };
            }
            view.presentPack(receipt,confirm,query);
        },"请查询原服务包订单。");
    }
'''


def project(data):
    """Accept the pinned activity bytes or the CI loader's normalized text."""
    source = data.decode('utf-8-sig') if isinstance(data, bytes) else data
    source = source.lstrip('\ufeff').replace('\r\r\n', '\n').replace('\r\n', '\n')
    if sha256(source.encode('utf-8')).hexdigest() != BASE:
        raise ValueError('ANDROID_PACK_ACTIVITY_DRIFT')
    replacements = (
        ('    private void leaveView(){\n        generation++;',
         '''    private void leaveView(){
        generation++;
        // Cancel only a payment still waiting for the network worker.
        if(queuedPack.getAndSet(null)!=null){packUnconfirmed=null;packAttempt=null;}'''),
        ('            if(status!=200)throw new IOException("Unexpected account response");',
         '''            if(status==409&&"wallet_order".equals(action)&&input!=null
                    &&"pack_pay".equals(input.opt("op"))&&packRefusal(c,input))throw new PackNotDebited();
            if(status!=200)throw new IOException("Unexpected account response");'''),
        ('        account=null;pending=null;orders.clear();closeScreen();',
         '''        queuedPack.set(null);packAttempt=null;packUnconfirmed=null;packClosed=null;packLatest=null;
        account=null;pending=null;orders.clear();closeScreen();'''),
        ('        public void form(String action){',
         '''        public void pack(int units){if(!frozen())startPack(units);}
        public void form(String action){'''),
        ('case "service-pack":prepare(WalletOrder.pack(account));break;',
         'case "service-pack":pack(1);break;'),
        ('            if("package-balance".equals(route)&&servicePackData!=null)servicePacks(servicePackData);',
         '''            if(("wallet".equals(route)||"orders".equals(route))&&packUnconfirmed!=null&&packUnconfirmed!=pending){
                WalletOrder order=packUnconfirmed;
                WalletOrder.Quote quote=order.current();
                pages.addOrderRow(quote.reference,yuan(quote.due),()->queryPack(order));
            }
            if("package-balance".equals(route)&&servicePackData!=null)servicePacks(servicePackData);'''),
        ('    private void prepare(WalletOrder created){', FLOW + '    private void prepare(WalletOrder created){'),
        ('        WalletOrder order=pending;\n        request(scope->{',
         '''        WalletOrder order=pending;
        final WorkspacePages quoteView=pages;
        final long quoteVisit=quoteView==null?-1:quoteView.packVisit();
        request(scope->{'''),
        ('            if(pending==order && order.account.equals(account)&&pages!=null){',
         '''            if(order.basket.containsKey(WalletOrder.PACK)&&(quoteView==null||pages!=quoteView
                    ||!quoteView.activePackVisit(quoteVisit)))return;
            if(pending==order && order.account.equals(account)&&pages!=null){'''),
        ('        boolean pack=order.basket.containsKey(WalletOrder.PACK);',
         '''        boolean pack=order.basket.containsKey(WalletOrder.PACK);
        if(pack){queryPack(order);return;}'''),
        ('        cardCopy("待支付订单",()->quote.reference',
         '''        if(order.basket.containsKey(WalletOrder.PACK)){
            content.addView(workspaceActionCopy("查询原单",false,()->queryPack(order)));
            return;
        }
        cardCopy("待支付订单",()->quote.reference'''),
    )
    for before, after in replacements:
        if source.count(before) != 1:
            raise ValueError('ANDROID_PACK_ACTIVITY_ANCHOR_DRIFT')
        source = source.replace(before, after)
    return source.encode('utf-8') if isinstance(data, bytes) else source
