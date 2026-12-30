"""Attach service-pack checkout to the approved Android workspace page."""


def project(pages: str) -> str:
    newline = '\r\n' if '\r\n' in pages else '\n'

    def splice(old, new):
        nonlocal pages
        old, new = (part.replace('\n', newline) for part in (old, new))
        if pages.count(old) != 1:
            raise ValueError('ANDROID_PACK_PAGE_ANCHOR')
        pages = pages.replace(old,new)

    splice('        default void form(String action){}',
           '        default void form(String action){}\n        default void pack(int units){}')
    splice('''    void presentPayment(WalletPresentation.Sheet sheet,java.util.function.Consumer<String> requestQuote){
        if(overlay!=null)overlay.dismiss();''',
           '''    void presentPayment(WalletPresentation.Sheet sheet,java.util.function.Consumer<String> requestQuote){
        presentPayment(sheet,requestQuote,null,null);
    }
    private void presentPayment(WalletPresentation.Sheet sheet,java.util.function.Consumer<String> requestQuote,
                                Runnable confirmPack,Runnable queryPack){
        if(overlay!=null)overlay.dismiss();''')
    splice('''        TextView pay=button("确认支付",false,()->{});pay.setEnabled(false);pay.setTextSize(14*scale());pay.setMinHeight(0);
        body.addView(pay,lp(-2,dp(43),13));centeredPanel(d,body,336);
    }
    private void packForm(WalletViewData data){''',
           '''        TextView pay=button("确认支付",false,()->{});pay.setEnabled(false);pay.setTextSize(14*scale());pay.setMinHeight(0);
        if(confirmPack!=null){
            CheckBox consent=checkOption("我已阅读并同意服务包规则：限平台自营服务，不可提现，不抵第三方费用或任务协作保证金。",false,
                    accepted->pay.setEnabled(accepted));
            body.addView(consent,lp(-1,-2,8));
            pay.setOnClickListener(v->{
                if(overlay!=d||!d.isShowing()||host.frozen()||!consent.isChecked()||!pay.isEnabled())return;
                pay.setEnabled(false);
                d.dismiss();
                confirmPack.run();
            });
        }
        body.addView(pay,lp(-2,dp(43),13));
        if(queryPack!=null)body.addView(button("查询原单",false,()->{
            if(overlay==d&&d.isShowing()&&!host.frozen()){d.dismiss();queryPack.run();}
        }),lp(-2,dp(43),8));
        centeredPanel(d,body,336);
    }
    private String packFen(long fen){
        return "¥"+java.math.BigDecimal.valueOf(fen,2).toPlainString();
    }
    void presentPack(WalletOrder.PackReceipt receipt,Runnable confirm,Runnable query){
        if(state.examples!=null)return;
        String title=receipt==null?"服务包原单":"购买服务包 · "+receipt.units+" 份";
        String amount=receipt==null?"—":packFen(receipt.dueFen);
        String note="尚未取得可核对的付款回执，请查询原单。";
        if(receipt!=null){
            String stateText="PAID".equals(receipt.state)?"已支付":"REFUNDED".equals(receipt.state)?"已退款":"待支付";
            note="原单 "+receipt.reference+" · "+stateText+
                (receipt.faceFen==null?"":" · 服务包到账面额 "+packFen(receipt.faceFen))+
                (receipt.storedFen==null?"":" · 可用储值 "+packFen(receipt.storedFen));
        }
        boolean payable=receipt!=null&&"QUOTED".equals(receipt.state)&&receipt.dueFen>0&&
            receipt.storedFen!=null&&receipt.storedFen>=receipt.dueFen;
        WalletPresentation.Sheet sheet=new WalletPresentation.Sheet(title,amount,note);
        sheet.options.put("none","不使用优惠");
        presentPayment(sheet,null,payable?confirm:null,query);
    }
    private void packForm(WalletViewData data){''')
    splice('''        amount.setEnabled(sample!=null);currency.setEnabled(sample!=null);
        TextView submit=button("去付款",true,()->{
            if(sample==null){host.form("service-pack");return;}
            int count=WalletPresentation.quantity(amount.getText().toString());
            if(count==0){amount.requestFocus();return;}''',
           '''        currency.setEnabled(sample!=null);
        TextView submit=button("去付款",true,()->{
            int count=WalletPresentation.quantity(amount.getText().toString());
            if(count==0){amount.requestFocus();return;}
            if(sample==null){
                if(!host.frozen()&&"人民币".contentEquals(currency.getText()))host.pack(count);
                return;
            }''')
    splice('    private String page,parent,project;',
           '    private String page,parent,project;\n    private long packVisitGeneration;')
    splice('    boolean hasOpenPage(){return page!=null;}',
           '''    long packVisit(){return packVisitGeneration;}
    boolean activePackVisit(long visit){
        return visit==packVisitGeneration&&("packages".equals(page)||"wallet".equals(page)||"orders".equals(page));
    }
    boolean hasOpenPage(){return page!=null;}''')
    splice('''    void clear(){
        selectedChatProject=null;''',
           '''    void clear(){
        packVisitGeneration++;
        selectedChatProject=null;''')
    splice('''            if(!id.equals(page)){
                conversations.resetSelection();conversations.filter=0;''',
           '''            if(!id.equals(page)){
                packVisitGeneration++;
                conversations.resetSelection();conversations.filter=0;''')
    return pages

