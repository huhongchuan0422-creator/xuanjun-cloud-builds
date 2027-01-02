package com.xuanjun.customer.review;

// Read-only presentation fields. No checkout, account or balance state is changed here.
final class WalletViewData {
    String[] stored={"—","—"}, income={"—","—"}, pack={"—","—"};
    String[][] movements={},coupons={};
    // A ledger entry alone does not establish a payment method, order amount or payment status.
    WalletPresentation.Order completedOrder;
    String available="—",granted="—",used="—",expired="—",rate="",example="",hundredTotal="—";
    String freeCoupon,invitedCoupons;
    final java.util.List<String[]> voucherCards=new java.util.ArrayList<>();
    private static String cny(long fen){
        return String.format(java.util.Locale.US,"¥%,.2f",java.math.BigDecimal.valueOf(fen,2));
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
        voucherCards.clear();
        available=granted=used=expired="—";rate="";
        org.json.JSONArray rows=data.optJSONArray("walletVouchers");
        long now=System.currentTimeMillis()/1000;
        long left=-1,knownAvailable=-1;
        if(rows==null){
            org.json.JSONObject first=data.optJSONObject("coupon"),invite=data.optJSONObject("invitationCoupons");
            boolean firstKnown=data.has("coupon")&&data.isNull("coupon")
                ||first!=null&&"CNY".equals(first.optString("currency"))&&Boolean.FALSE.equals(first.opt("usable"));
            Object inviteCount=invite==null?null:invite.opt("count");
            boolean inviteKnown=(inviteCount instanceof Integer||inviteCount instanceof Long)
                &&((Number)inviteCount).longValue()==0;
            if(first!=null&&"CNY".equals(first.optString("currency"))&&Boolean.TRUE.equals(first.opt("usable"))
                &&first.optLong("expires")>now&&first.optInt("remainingUses")>0&&first.optInt("remainingUses")<=5){
                long value=first.optLong("remainingFen",-1);
                if(value>0&&value<=100000){
                    left=value;firstKnown=true;
                    voucherCards.add(new String[]{cny(100000).replace(".00",""),"1","1","0","0"});
                }
            }
            if(invite!=null&&invite.optLong("nextExpiry")>now&&invite.optLong("faceFen")==10000){
                int count=invite.optInt("count",-1);
                if(count>0&&count<=50){
                    left=Math.max(left,0)+10000L*count;inviteKnown=true;
                    voucherCards.add(new String[]{cny(10000).replace(".00",""),"—",String.valueOf(count),"—","—"});
                }
            }
            // Older summaries can omit either source. A confirmed balance is
            // still usable, but it is only a lower bound until both are known.
            if(left>0){
                knownAvailable=left;
                boolean partial=!firstKnown||!inviteKnown;
                availableAmount(left,partial);
                if(partial)left=-1;
            }
        }
        if(rows!=null)try{
            java.util.Map<Long,int[]> groups=new java.util.TreeMap<>(java.util.Collections.reverseOrder());
            long total=0,spent=0,remaining=0;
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
                if(index==1&&row.isNull("spentFen"))known=false;
                else{
                    long debit=WalletOrder.amount(row.opt("spentFen"));
                    if(debit>face||(index==0&&debit==face))return;
                    spent+=debit;
                    if(index==0)remaining+=face-debit;
                }
                total+=face;
                int[] counts=groups.get(face);
                if(counts==null){counts=new int[3];groups.put(face,counts);}
                counts[index]++;
            }
            for(java.util.Map.Entry<Long,int[]> item:groups.entrySet()){
                int[] n=item.getValue();
                voucherCards.add(new String[]{cny(item.getKey()).replace(".00",""),String.valueOf(n[0]+n[1]+n[2]),String.valueOf(n[0]),String.valueOf(n[1]),String.valueOf(n[2])});
            }
            left=remaining;availableAmount(left);granted=cny(total);
            if(known){used=cny(spent);expired=cny(total-spent-left);}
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
