package com.xuanjun.customer.review;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;
import android.view.View;
import java.util.Arrays;

// Only built into nativeqa. Never construct an authenticated session.
public final class ReviewActivity extends Activity implements WorkspacePages.Host {
    private static final class SampleWallet implements WalletPresentation.Examples {
        public String price(int quantity,boolean usdt){
            java.math.BigDecimal total=java.math.BigDecimal.valueOf(20L*quantity);
            return WalletPresentation.money(usdt?total.divide(new java.math.BigDecimal("6.75"),2,java.math.RoundingMode.HALF_UP):total,usdt);
        }
        public String credit(int quantity){
            return WalletPresentation.money(java.math.BigDecimal.valueOf(100L*quantity),false);
        }
        public String[] estimate(String raw,String available,boolean usdt){
            java.math.BigDecimal fee=java.math.BigDecimal.ONE;
            String[] values={"—",WalletPresentation.money(fee,usdt),"—","—"};
            if(!WalletPresentation.validAmount(raw)||!WalletPresentation.validAmount(available))return values;
            java.math.BigDecimal number=new java.math.BigDecimal(raw);
            if(number.compareTo(fee)<=0||number.compareTo(new java.math.BigDecimal(available))>0)return values;
            values[0]=values[3]=WalletPresentation.money(number,usdt);
            values[2]=WalletPresentation.money(number.subtract(fee),usdt);
            return values;
        }
        public WalletPresentation.Order deposit(String value,boolean usdt,String network,boolean trade){
            String date=new java.text.SimpleDateFormat("yyyy-MM-dd",java.util.Locale.ROOT).format(new java.util.Date());
            return new WalletPresentation.Order("示例订单-0001",trade?"任务协作保证金":"余额充值",
                value+(usdt?" USDT":" 元"),usdt?"USDT":"人民币",usdt?"USDT":"微信支付（人民币）",
                trade?"保证金":"充值",date,usdt?network:"","模拟订单，无法付款","未入账");
        }
        public String boundLabel(){return "模拟绑定，未生效";}
        public String resultLabel(){return "模拟操作，未提交";}
        public String rules(boolean usdt){
            return usdt?"手续费 1 USDT/笔，选择与收款地址一致的链。":"单笔最多 ¥200，每日最多 10 笔，合计最多 ¥2,000。手续费最低 ¥1/笔，费率最高 6‰。";
        }
        public String demoLabel(boolean bind){return bind?"微信扫码绑定演示":"微信扫码位置演示，不能付款";}
        public String qrAsset(){return "review-location.png";}
    }

    private static WorkspaceState snapshot(){
        WorkspaceState s=new WorkspaceState();
        s.offline=true;
        s.passwordNotice="模拟操作，密码未修改";
        s.analysisNotice="经营分析暂不可用，消息未发送。";s.rewardSuffix=" · 模拟操作，未提交或发奖";s.examples=new SampleWallet();
        s.pastInvites.addAll(Arrays.asList("lin@example.invalid","zhou@example.invalid","chen@example.invalid","li@example.invalid"));
        s.projects.addAll(Arrays.asList("项目一","项目二"));
        s.history.addAll(Arrays.asList("产品需求讨论","项目周报"));
        s.defaultContact=new String[]{"项目资料整理","¥120","小林"};
        s.tokens.add(new String[]{"阿里云","Qwen2.5","¥12 / 百万 Token","云桥算力"});
        s.tokens.add(new String[]{"DeepSeek","DeepSeek-V3","¥28 / 百万 Token","星河算力"});
        s.tasks.add(s.defaultContact);
        s.tasks.add(new String[]{"客户问题汇总","¥180","小周"});
        s.summary=new String[]{"1 项待验收","1 笔待支付","有 1 项任务待验收，1 笔订单待支付。先核对交付内容，再检查待付订单的金额和期限。"};
        s.job=new String[]{"交付检查","待验收","页面和测试记录","1 项"};
        s.usage=new String[]{"模型示例","模型示例","1,200 Token","待结算"};
        s.meetingParticipants=new String[]{"已加入","待加入"};
        s.membership="任务协作会员 · 7 天";s.trialDescription="注册赠送 7 天任务协作会员。";
        s.referralCopy=new String[]{"推荐收益 · 30%","累计可计毛利为正时，按其 30% 返佣。","按好友实际消费的适用自营服务核算，购买服务包和第三方费用不计佣。"};
        s.netAmounts=new String[]{"+¥30.00","−¥15.00","¥15.00"};
        s.ecv="14 ECV";
        s.ecvLog.add(new String[]{"合格消费 · +2 ECV","12-25 14:20","14 ECV","示例订单 01"});
        s.ecvLog.add(new String[]{"推荐奖励 · +1 ECV","12-24 10:30","12 ECV","示例推荐 01"});
        s.invites.add(new String[]{"小林 · li***@example.com","邀请绑定","12-24 10:30","注册","12-24 10:32","首次消费","12-25 14:20","消费情况","已完成 1 笔","抵扣券奖励","¥100.00 ≈ 14.81 USDT"});
        s.invites.add(new String[]{"chen***@example.com","邀请绑定","12-25 09:15","注册","12-25 09:17","首次消费","未消费","抵扣券奖励","未获券"});
        s.referrals.add(new String[]{"li***@example.com","12-24 10:30"});s.referrals.add(new String[]{"chen***@example.com","12-25 09:15"});
        s.commissions.add(new String[]{"小林 · 示例订单 01","12-25 14:20 · 适用自营服务消费","+¥30.00 · 已入账","12-26 09:10 · 退款冲回","−¥15.00 · 已冲回"});
        s.updateNote="暂时无法检查更新。";s.micNote="麦克风未启用。";
        return s;
    }
    private WorkspacePages pages;
    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        if (!"com.xuanjun.customer.nativeqa".equals(getPackageName())) { finish(); return; }
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR | View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        getWindow().setStatusBarColor(0xffffffff);
        getWindow().setNavigationBarColor(0xffffffff);
        pages = new WorkspacePages(this,this,snapshot());
        String id=getIntent().getStringExtra("page");
        if(!pages.open(id==null?"home":id))finish();
    }
    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        String id=intent.getStringExtra("page");
        if(pages!=null&&pages.open(id==null?"home":id))setIntent(intent);
    }
    @Override protected void onActivityResult(int request,int result,Intent data) {
        super.onActivityResult(request,result,data);
        if(request==2461 && pages!=null)pages.picked(result==RESULT_OK?data:null);
    }
    @Override public void onBackPressed(){if(pages!=null)pages.back();else finish();}
    public void account(String page){finish();}
    public void logout(){finish();}
    public void catalog(){pages.open("catalog");}
    public org.json.JSONArray catalogData(){
        try(java.io.InputStream stream=getAssets().open("review-catalog.json");
                java.io.ByteArrayOutputStream out=new java.io.ByteArrayOutputStream()){
            byte[] bytes=new byte[2048];int n;
            while((n=stream.read(bytes))!=-1)out.write(bytes,0,n);
            return new org.json.JSONArray(out.toString("UTF-8"));
        }catch(Exception e){throw new IllegalStateException(e);}
    }
    public OrbitPanel.ChartData reviewCharts(){
        return new OrbitPanel.ChartData("示例数据","94.3%",new int[]{96,74,61,45,39},
                new int[]{91,79,83,61,64,42,36,21,14});
    }
    public WalletViewData walletData(){
        WalletViewData d=new WalletViewData();
        d.stored=new String[]{"¥198.00","0.00"};d.income=new String[]{"¥0.00","0.00"};d.pack=d.income.clone();
        d.available=d.granted="¥6,000.00 ≈ 888.89 USDT";
        d.used=d.expired="¥0.00 ≈ 0.00 USDT";d.rate="共用一份额度，按 1 USDT ≈ ¥6.75 折算。";
        d.coupons=new String[][]{{"¥1,000.00 ≈ 148.15 USDT","1","1","0","0","coupon"},{"¥100.00 ≈ 14.81 USDT","50","50","0","0","coupon-hundred"}};
        d.example="例如，自营服务折后 ¥200.00 ≈ 29.63 USDT，另有第三方费用 ¥30.00 ≈ 4.44 USDT，券额充足时最多抵 ¥100.00 ≈ 14.81 USDT，实付 ¥130.00 ≈ 19.26 USDT。";
        d.hundredTotal="¥5,000.00 ≈ 740.74 USDT";d.unitPrice="¥20.00 / 2.96 USDT";
        d.unitCredit="¥100.00 服务余额（约 14.81 USDT）";d.limit="100 份";d.selection="实付 ¥20.00 · 到账 ¥100.00 服务余额";
        d.movements=new String[][]{
          {"储值余额","2026-12-25","10:30","充值","微信充值","CZ-1001","+¥300.00","¥300.00","已入账"},
          {"服务包","2026-12-25","11:20","购买","服务包购买到账","FW-1001","+¥100.00","¥100.00","已入账"},
          {"收入余额","2026-12-25","14:20","返佣","返佣入账","SR-1001","+¥30.00","¥30.00","已入账"},
          {"服务包","2026-12-26","09:30","消费","服务包抵扣","FW-1002","−¥100.00","¥0.00","已入账"},
          {"储值余额","2026-12-26","11:02","提现","微信提现","TX-1001","−¥102.00","¥198.00","已入账"},
          {"收入余额","2026-12-26","14:20","冲回","返佣冲回","SR-1002","−¥30.00","¥0.00","已冲回"}
        };
        d.completedOrder=new WalletPresentation.Order("CZ-1001","微信充值","¥300.00","人民币",
            "微信","充值","2026-12-25","","已完成","已入账");
        return d;
    }
    public void wallet(){pages.open("wallet");}
    public void legal(int index){
        try{AccountReader.present(this,index);}
        catch(java.io.IOException|org.json.JSONException e){throw new IllegalStateException(e);}
    }
}
