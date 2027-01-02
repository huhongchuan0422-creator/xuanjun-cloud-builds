// Same Center account and order book as the original native workspace.
    private WorkspacePages coachPayment;
    private int coachPaymentEpoch;
    private boolean coachCanQuote(WalletOrder order){
        return !isDestroyed()&&!isFinishing()&&!coachGuest&&!coachChecking&&!recheckAccount&&!coachInBackground
            &&order!=null&&order==pending&&account!=null&&account.equals(order.account)&&sessionRef!=null;
    }
    private void coachReleasePayment(){
        coachPaymentEpoch++;
        WorkspacePages old=coachPayment;
        coachPayment=null;
        if(old!=null){
            if(pages==old)pages=null;
            old.clear();
        }
    }
    private void coachQuoted(WalletOrder order,LinearLayout source,String ref,int epoch){
        if(!coachCanQuote(order)||source!=content||ref==null||!ref.equals(sessionRef))return;
        if(epoch!=coachPaymentEpoch){
            // A reply to a dismissed sheet may update the same order, but must not reopen it.
            if(coachPayment==null)coachWallet(false);
            return;
        }
        coachPresentQuote(order);
    }
    private void coachPresentQuote(WalletOrder order){
        if(busy||!coachCanQuote(order)||order.current()==null)return;
        coachReleasePayment();
        final LinearLayout source=content;
        final String ref=sessionRef;
        final WorkspacePages active=coachCommon();
        pages=coachPayment=active;
        showWalletSheet(order);
        active.coachOnPaymentClose(()->{
            if(active!=coachPayment)return;
            coachReleasePayment();
            if(!busy&&source==content&&ref.equals(sessionRef)&&coachCanQuote(order))coachWallet(false);
        });
    }
    private void coachWallet(boolean benefitsOnly) {
        coachReleasePayment();
        coachCloseChat();
        if(account==null&&!coachGuest){coachLogout();return;}
        coachInFront=false;
        layout();
        final String owner=account;
        final LinearLayout active=content;
        final LinearLayout bar=new LinearLayout(this);
        bar.setGravity(Gravity.CENTER_VERTICAL);
        bar.setBackgroundColor(Color.WHITE);
        Button back=workspaceAction("←",false,this::coachPreferences);
        back.setContentDescription("返回");
        bar.addView(back,new LinearLayout.LayoutParams(dp(54),dp(48)));
        TextView heading=label(benefitsOnly?"我的权益":"钱包",17,true);
        heading.setGravity(Gravity.CENTER);
        bar.addView(heading,new LinearLayout.LayoutParams(0,-2,1));
        bar.addView(new android.view.View(this),new LinearLayout.LayoutParams(dp(54),dp(48)));
        root.addView(bar,0,new LinearLayout.LayoutParams(-1,dp(60)));
        LinearLayout nav=coachNavBar();
        for(String target:new String[]{"主页","牌局库","玄钧AI新","设置"})
            nav.addView(coachNav(target,workspaceAction(target,false,()->coachTab(target))),new LinearLayout.LayoutParams(0,dp(54),1));
        root.addView(nav);
        content.setPadding(dp(20),dp(6),dp(20),dp(18));
        if(coachGuest){
            if(benefitsOnly)card("我的权益","登录后查看本人权益和抵扣券。");
            else{
                coachMoneyActions(coachMoneyPanel("储值余额","未登录"),new String[]{"充值","提现","储值明细"},new Runnable[]{null,null,null});
                coachMoneyActions(coachMoneyPanel("收入余额","未登录"),new String[]{"提现","收入明细"},new Runnable[]{null,null});
                card("服务包余额","登录后查看本人服务包。");
                card("抵扣券","登录后查看本人可用券。");
            }
            content.addView(workspaceAction("去登录",true,this::coachLogout));return;
        }
        if(!benefitsOnly && pending!=null && owner.equals(pending.account)){
            WalletOrder current=pending;
            orderCard();
            if(current.current()!=null)content.addView(workspaceAction("查看订单",false,()->{
                if(content==active&&coachCanQuote(current))coachPresentQuote(current);
            }));
        }
        Button reload=workspaceAction("重新读取",false,()->coachWallet(benefitsOnly));
        content.addView(reload);
        request(()->{
            JSONObject response=http("benefits",null);
            if(!owner.equals(response.opt("user_id")))throw new SecurityException();
            return response;
        },result->{
            if(content!=active||!owner.equals(account))return;
            JSONObject data=result.optJSONObject("benefits");
            if(data==null){feedback.setText("当前账号数据暂时无法读取。");return;}
            content.removeView(reload);
            if(!benefitsOnly){
                String balance="未提供";
                JSONObject wallet=data.optJSONObject("storedWallet");
                if(wallet!=null&&"CNY".equals(wallet.optString("currency","CNY"))){
                    try{balance=yuan(WalletOrder.amount(wallet.opt("availableBalance")));}
                    catch(IllegalArgumentException ignored){}
                }
                LinearLayout stored=coachMoneyPanel("储值余额",balance);
                coachMoneyActions(stored,new String[]{"充值","提现","储值明细"},new Runnable[]{null,null,null});
                LinearLayout earned=coachMoneyPanel("收入余额","未提供");
                final LinearLayout records=column();
                coachMoneyActions(earned,new String[]{"提现","收入明细"},new Runnable[]{null,()->{
                    if(content!=active||coachGuest||!owner.equals(account)||coachInBackground||coachCenterTab!=null)return;
                    records.removeAllViews();
                    records.addView(label("仅展示已核实的返佣记录。未取得明细时可重新读取。",13,false));
                    coachEcoRead(owner,resultData->{
                        if(content!=active||!owner.equals(account)||coachInBackground||recheckAccount)return;
                        records.removeAllViews();
                        records.addView(label("本次返回的返佣记录不代表可提现余额。",13,false));
                        coachIncomeRows(records,"个人推荐",resultData.optJSONArray("commissions"),false);
                        coachIncomeRows(records,"企业分成",resultData.optJSONArray("enterpriseIncome"),true);
                        records.addView(label("每类最多显示最近 100 笔。",13,false));
                    });
                }});
                earned.addView(records);
                final JSONObject packData=data.optJSONObject("servicePacks");
                String total="未提供";
                final StringBuilder details=new StringBuilder();
                try{
                    List<JSONObject> activePacks=WalletOrder.activePacks(packData,System.currentTimeMillis()/1000);
                    long available=0;
                    for(JSONObject lot:activePacks){
                        long amount=lot.getLong("availableFen");
                        available+=amount;
                        String scope="platform".equals(lot.optString("scope"))?"全平台":productName(lot.optString("scope"));
                        String end=lot.isNull("expires")?"无固定到期日":java.text.DateFormat.getDateInstance().format(new java.util.Date(lot.optLong("expires")*1000))+" 到期";
                        details.append(scope).append(" · ").append(yuan(amount)).append(" · ").append(end).append("\n");
                    }
                    if(packData!=null&&packData.has("availableFen")&&"CNY".equals(packData.optString("currency")))total=yuan(available);
                }catch(IllegalArgumentException|org.json.JSONException badData){details.setLength(0);}
                LinearLayout packs=coachMoneyPanel("服务包余额",total);
                coachMoneyActions(packs,new String[]{"选购服务包","服务包明细"},
                    new Runnable[]{()->prepare(WalletOrder.pack(owner)),details.length()>0?()->new android.app.AlertDialog.Builder(this)
                        .setTitle("服务包明细").setMessage(details.toString()).setPositiveButton("关闭",null).show():null});
            }
            JSONObject c=data.optJSONObject("coupon"), invitations=data.optJSONObject("invitationCoupons");
            String voucher="暂无可核实的抵扣券";
            if(c!=null&&Boolean.TRUE.equals(c.opt("usable"))&&"CNY".equals(c.optString("currency"))){
                try{
                    long remaining=WalletOrder.amount(c.opt("remainingFen"));
                    long uses=WalletOrder.amount(c.opt("remainingUses"));
                    long expires=c.optLong("expires");
                    if(remaining>0&&uses>0&&expires>System.currentTimeMillis()/1000&&expires<253401000000L){
                        voucher=yuan(remaining)+" · 剩余 "+uses+" 次 · "+
                           java.text.DateFormat.getDateInstance().format(new java.util.Date(expires*1000))+" 到期";
                    }
                }catch(IllegalArgumentException ignored){}
            }
            card(benefitsOnly?"新人抵扣券":"抵扣券",voucher);
            if(benefitsOnly){
                if(invitations!=null){
                    try{
                        long n=WalletOrder.amount(invitations.opt("count"));
                        if(n>0)card("邀请券",n+" 张");
                    }catch(IllegalArgumentException ignored){}
                }
                content.addView(workspaceActionCopy("功能超市",false,this::loadOffers));
                if(pending!=null&&owner.equals(pending.account))content.addView(workspaceActionCopy("查看当前订单",false,()->coachWallet(false)));
            }else{
                card("钱包记录","当前账户接口未提供储值流水、可提现余额及 USDT 数据。充值和提现暂不可用。");
            }
            content.addView(reload);
        });
    }
    private void coachIncomeRows(LinearLayout panel,String kind,JSONArray rows,boolean enterprise){
        if(rows==null||rows.length()>100){
            panel.addView(label(kind+"明细未提供",14,false));return;
        }
        if(rows.length()==0){panel.addView(label(kind+"暂无记录",14,false));return;}
        StringBuilder lines=new StringBuilder();
        int settled=0,pendingCount=0,returned=0;
        java.math.BigDecimal net=java.math.BigDecimal.ZERO;
        for(int i=0;i<rows.length();i++){
            JSONObject entry=rows.optJSONObject(i);
            if(entry==null||!entry.optString("creditedFen","").matches("-?[0-9]{1,16}")
                    ||!entry.optString("at","").matches("[0-9]{1,12}")||entry.optLong("at")<=0||entry.optLong("at")>253402300799L){
                panel.addView(label(kind+"明细待核对",14,false));return;
            }
            String credited=entry.optString("creditedFen","");
            String paid=entry.optString("paidFen",""),back=entry.optString("refundedFen","");
            if(Math.abs(Long.parseLong(credited))>9007199254740991L||
                enterprise&&(!paid.matches("[0-9]{1,16}")||!back.matches("[0-9]{1,16}")||
                Long.parseLong(paid)>9007199254740991L||Long.parseLong(back)>Long.parseLong(paid))){
                panel.addView(label(kind+"明细待核对",14,false));return;
            }
            if(i>0)lines.append("\n");
            lines.append(coachEcoDate(entry.optLong("at"))).append("  ");
            if(enterprise&&Long.parseLong(paid)==0){
                pendingCount++;lines.append("待结算");continue;
            }
            // Match the common ledger. Keep signed adjustments from the server.
            boolean refund=enterprise&&Long.parseLong(back)==Long.parseLong(paid);
            if(refund)returned++;else settled++;
            java.math.BigDecimal amount=java.math.BigDecimal.valueOf(Long.parseLong(credited),2);
            net=net.add(amount);
            lines.append(refund?"已退款":"已结算").append("  ¥").append(amount.toPlainString());
        }
        panel.addView(label(kind+" · "+rows.length()+" 笔",14,true));
        panel.addView(label("结算净额 ¥"+net.setScale(2).toPlainString(),14,true));
        panel.addView(label("已结算 "+settled+" 笔"+(enterprise?" · 待结算 "+pendingCount+" 笔 · 已退款 "+returned+" 笔":""),13,false));
        panel.addView(label(lines.toString(),14,false));
    }
    private LinearLayout coachMoneyPanel(String title,String cny){
        return coachCommon().coachBalance(content,title,cny);
    }
    private void coachMoneyActions(LinearLayout panel,String[] titles,Runnable[] actions){
        LinearLayout row=new LinearLayout(this);
        for(int i=0;i<titles.length;i++){
            Runnable handler=actions[i];
            Button b=workspaceAction(titles[i],i==0,handler!=null?handler:()->{});
            b.setEnabled(handler!=null);
            if(handler==null)b.setAlpha(.55f);
            b.setMinWidth(0);b.setMinimumWidth(0);b.setPadding(dp(6),0,dp(6),0);
            GradientDrawable bg=rounded(i==0?BLUE:Color.WHITE,8);
            bg.setStroke(dp(1),i==0?BLUE:0xffbad1f5);
            b.setBackground(bg);
            LinearLayout.LayoutParams args=new LinearLayout.LayoutParams(-2,dp(44));
            args.rightMargin=dp(6);
            row.addView(b,args);
        }
        panel.addView(row);
    }
