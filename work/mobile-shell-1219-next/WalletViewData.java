package com.xuanjun.customer.review;

// Read-only presentation fields. No checkout, account or balance state is changed here.
final class WalletViewData {
    String[] stored={"—","—"}, income={"—","—"}, pack={"—","—"};
    String[][] movements={},coupons={};
    boolean statementLoaded;
    boolean invitationVouchersUnknown;
    final java.util.Map<String,java.util.List<String>> voucherSources=new java.util.HashMap<>();
    // A ledger entry alone does not establish a payment method, order amount or payment status.
    WalletPresentation.Order completedOrder;
    String available="—",granted="—",used="—",expired="—",rate="",example="",hundredTotal="—";
    String freeCoupon,invitedCoupons;
    final java.util.List<String[]> voucherCards=new java.util.ArrayList<>();
    private static String cny(long fen){
        return String.format(java.util.Locale.US,"¥%,.2f",java.math.BigDecimal.valueOf(fen,2));
    }
    private static String token(Object value){
        if(!(value instanceof Number))return "—";
        try{
            java.math.BigDecimal n=new java.math.BigDecimal(value.toString()).stripTrailingZeros();
            if(n.signum()<0||n.scale()>6)return "—";
            return n.setScale(Math.max(2,n.scale())).toPlainString();
        }catch(NumberFormatException invalid){return "—";}
    }
    void readBalances(org.json.JSONObject data){
        stored=new String[]{"—","—"};income=new String[]{"—","—"};
        org.json.JSONObject funds=data.optJSONObject("storedWallet"),report=data.optJSONObject("statement");
        if(funds!=null&&"CNY".equals(funds.opt("currency")))try{
            stored[0]=cny(WalletOrder.amount(funds.opt("availableBalance")));
        }catch(IllegalArgumentException missing){/* no amount without an authoritative integer */}
        if(report==null)return;
        stored[1]=token(report.opt("storedUsdt"));
        income[1]=token(report.opt("earningsUsdt"));
        try{income[0]=cny(WalletOrder.amount(report.opt("earningsFen")));}
        catch(IllegalArgumentException missing){/* Independent currencies. */}
    }
    private void source(long face,String line){
        String key=cny(face).replace(".00","");
        if(!voucherSources.containsKey(key))voucherSources.put(key,new java.util.ArrayList<>());
        voucherSources.get(key).add(line);
    }
    private void availableAmount(long fen){
        availableAmount(fen,false);
    }
    private void availableAmount(long fen,boolean partial){
        available=(partial?"≥ ":"")+cny(fen);
        java.math.RoundingMode rounding=partial?java.math.RoundingMode.DOWN:java.math.RoundingMode.HALF_UP;
        rate=(partial?"≥ ":"≈ ")+java.math.BigDecimal.valueOf(fen).divide(java.math.BigDecimal.valueOf(675),2,rounding).toPlainString()+" USDT";
    }
    void readVouchers(org.json.JSONObject data){
        voucherCards.clear();voucherSources.clear();
        available=granted=used=expired="—";rate="";
        org.json.JSONArray rows=data.optJSONArray("walletVouchers");
        boolean partialLedger=Boolean.FALSE.equals(data.opt("walletVouchersComplete"))||
                Boolean.FALSE.equals(data.opt("invitationCouponsAvailable"));
        invitationVouchersUnknown=Boolean.FALSE.equals(data.opt("invitationCouponsAvailable"))||
                partialLedger&&data.isNull("invitationCoupons");
        if(partialLedger)rows=null;
        long now=System.currentTimeMillis()/1000;
        long left=-1,knownAvailable=-1;
        {
            org.json.JSONObject first=data.optJSONObject("coupon"),invite=data.optJSONObject("invitationCoupons");
            boolean firstKnown=data.has("coupon")&&data.isNull("coupon");
            boolean inviteKnown=false;
            long issuedMin=0,spentMin=0;
            if(first!=null&&"WEB-23".equals(data.opt("rule"))&&"CNY".equals(first.opt("currency")))try{
                long value=WalletOrder.amount(first.opt("remainingFen"));
                long uses=WalletOrder.amount(first.opt("remainingUses"));
                long expiry=WalletOrder.amount(first.opt("expires"));
                if(value<=100000&&uses<=5&&expiry>0&&expiry<253402300800L){
                    boolean active=value>0&&uses>0&&expiry>now;
                    if(Boolean.valueOf(active).equals(first.opt("usable"))){
                        firstKnown=true;
                        issuedMin=100000;spentMin=100000-value;
                        if(active){
                            left=value;
                            source(100000,"新人抵扣券 · 剩余券额 "+cny(value));
                            voucherCards.add(new String[]{cny(100000).replace(".00",""),"1","1","0","0"});
                        }
                    }
                }
            }catch(IllegalArgumentException missing){/* Partial source. */}
            if(invite!=null&&!invitationVouchersUnknown)try{
                long count=WalletOrder.amount(invite.opt("count"));
                long face=WalletOrder.amount(invite.opt("faceFen"));
                if(count==0&&face==10000&&invite.isNull("nextExpiry"))inviteKnown=true;
                if(count>0&&count<=50&&face==10000&&WalletOrder.amount(invite.opt("nextExpiry"))>now){
                    left=Math.max(left,0)+10000L*count;inviteKnown=true;
                    issuedMin+=10000L*count;
                    source(10000,"邀请券 · 可用 "+count+" 张");
                    voucherCards.add(new String[]{cny(10000).replace(".00",""),"—",String.valueOf(count),"—","—"});
                }
            }catch(IllegalArgumentException missing){/* Partial source. */}
            // Older summaries can omit either source. A confirmed balance is
            // still usable, but it is only a lower bound until both are known.
            if(issuedMin>0)granted="≥ "+cny(issuedMin);
            if(spentMin>0)used="≥ "+cny(spentMin);
            if(left>0){
                knownAvailable=left;
                boolean partial=partialLedger||!firstKnown||!inviteKnown;
                availableAmount(left,partial);
                if(partial)left=-1;
            }else if(firstKnown&&inviteKnown&&!partialLedger){left=0;availableAmount(0);}
            // The separate newcomer record never represents an entire wallet.
            if(partialLedger){
                org.json.JSONObject detail=data.optJSONObject("newcomerVoucher");
                if(firstKnown&&first!=null&&detail!=null&&"newcomer".equals(detail.opt("kind")))try{
                    long face=WalletOrder.amount(detail.opt("faceFen"));
                    long spent=WalletOrder.amount(detail.opt("spentFen"));
                    long issued=WalletOrder.amount(detail.opt("issuedAt"));
                    long expires=WalletOrder.amount(detail.opt("expires"));
                    long balance=WalletOrder.amount(first.opt("remainingFen"));
                    long uses=WalletOrder.amount(first.opt("remainingUses"));
                    String state=first.optBoolean("usable")?"available":balance==0||uses==0?"used":"expired";
                    if(face!=100000||spent>face||face-spent!=balance||issued<=0||issued>now||
                            expires<=issued||expires!=WalletOrder.amount(first.opt("expires"))||
                            !state.equals(detail.opt("state")))return;
                    boolean valid="available".equals(state),consumed="used".equals(state);
                    String label=cny(face).replace(".00","");
                    voucherSources.remove(label);
                    voucherCards.removeIf(card->label.equals(card[0]));
                    voucherCards.add(0,new String[]{label,"1",valid?"1":"0",consumed?"1":"0",!valid&&!consumed?"1":"0"});
                    source(face,"新人抵扣券 · "+(valid?"可用":consumed?"已用":"已过期")+
                        " · 已消费 "+cny(spent)+(valid?" · 剩余券额 ":" · 已失效 ")+cny(balance));
                    if(!valid&&balance>0)expired="≥ "+cny(balance);
                }catch(IllegalArgumentException invalid){/* Retain only the verified summary. */}
                return;
            }
        }
        if(rows!=null)try{
            java.util.Map<String,java.util.List<String>> details=new java.util.HashMap<>();
            java.util.Map<Long,int[]> groups=new java.util.TreeMap<>(java.util.Collections.reverseOrder());
            long total=0,spent=0,remaining=0,forfeited=0;
            boolean known=true;
            for(int i=0;i<rows.length();i++){
                org.json.JSONObject row=rows.optJSONObject(i);
                if(row==null)return;
                long face=WalletOrder.amount(row.opt("faceFen"));
                long expiry=WalletOrder.amount(row.opt("expires")),issued=WalletOrder.amount(row.opt("issuedAt"));
                String state=row.optString("state"),kind=row.optString("kind");
                int index="available".equals(state)?0:"used".equals(state)?1:"expired".equals(state)?2:-1;
                if(index<0||issued<=0||issued>now||expiry<=issued||(index==0&&expiry<=now)
                    ||!("newcomer".equals(kind)||"invitation".equals(kind))||face<=0||face>100000)return;
                String detail="newcomer".equals(kind)?"新人抵扣券":"邀请券";
                detail+=" · "+new String[]{"可用","已用","已过期"}[index];
                if(index==1&&row.isNull("spentFen"))known=false;
                else{
                    long debit=WalletOrder.amount(row.opt("spentFen"));
                    if(debit>face||(index==0&&debit==face))return;
                    spent+=debit;
                    if(index==0){remaining+=face-debit;detail+=" · 剩余券额 "+cny(face-debit);}
                    else forfeited+=face-debit;
                    detail+=" · 已消费 "+cny(debit);
                }
                String key=cny(face).replace(".00","");
                if(!details.containsKey(key))details.put(key,new java.util.ArrayList<>());
                details.get(key).add(detail);
                total+=face;
                int[] counts=groups.get(face);
                if(counts==null){counts=new int[3];groups.put(face,counts);}
                counts[index]++;
            }
            if(knownAvailable>remaining||left>=0&&left!=remaining)return;
            voucherCards.clear();voucherSources.clear();voucherSources.putAll(details);
            used=expired="—";
            for(java.util.Map.Entry<Long,int[]> item:groups.entrySet()){
                int[] n=item.getValue();
                voucherCards.add(new String[]{cny(item.getKey()).replace(".00",""),String.valueOf(n[0]+n[1]+n[2]),String.valueOf(n[0]),String.valueOf(n[1]),String.valueOf(n[2])});
            }
            left=remaining;availableAmount(left);granted=cny(total);
            if(known){used=cny(spent);expired=cny(forfeited);}
            else{
                if(spent>0)used="≥ "+cny(spent);
                if(forfeited>0)expired="≥ "+cny(forfeited);
            }
        }catch(IllegalArgumentException invalid){return;}
        org.json.JSONObject report=data.optJSONObject("statement");
        if(report!=null)try{
            long total=WalletOrder.amount(report.opt("couponReceivedFen"));
            long debit=WalletOrder.amount(report.opt("couponSpentFen"));
            long lost=WalletOrder.amount(report.opt("couponExpiredFen"));
            if(debit>total||lost>total-debit||(left>=0&&left!=total-debit-lost)||knownAvailable>total-debit-lost)return;
            availableAmount(total-debit-lost);granted=cny(total);used=cny(debit);expired=cny(lost);
        }catch(IllegalArgumentException unavailable){/* Retain verified rows. */}
    }
    String unitPrice="—",unitCredit="—",limit="—",selection="—";
    long packUnitFen;
    int availablePacks;
    String packIssue;
    String packCount="1";
    boolean canReviewPack(int count){
        return packIssue==null&&packUnitFen>0&&count>0&&count<=availablePacks;
    }
    void clearPackQuote(){
        packIssue=null;
        pack[0]="—";
        unitPrice=unitCredit=limit="—";
        packUnitFen=0;
        availablePacks=0;
    }
}
