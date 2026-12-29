package com.xuanjun.enterprise;
import android.app.Activity;
import android.os.Bundle;
import android.view.View;
import android.view.WindowInsets;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;
import org.json.*;
import java.util.Set;

/** Offline-only host. No network, microphone, input service, real user, storage or purchase. */
public final class IsolatedViews extends Activity implements MeetingInvite.Actions {
    private MeetingInvite sheet;
    private String billRef="FW1042";
    private int walletReturnScroll=-1;
    @Override public boolean isPreview(){return true;}
    @Override public void start(String room){throw new UnsupportedOperationException("No call in the view runner");}
    @Override public void invitePeople(MeetingInvite view,String room,String requestId,Set<String> selected,JSONArray candidates){
        throw new UnsupportedOperationException("No delivery in the view runner");
    }
    private static JSONObject participant(String id,String nick,String name,String masked)throws JSONException{
        return new JSONObject().put("id",id).put("kind","member").put("name",name)
              .put("fullname",name).put("nickname",nick).put("maskedEmail",masked);
    }
    @Override public void loadPeople(MeetingInvite view,String room){
        if(view!=sheet||!"offline".equals(room))throw new IllegalStateException();
        try{
            JSONArray people=new JSONArray()
                .put(participant("review-1","小林","林示例","li•••@e•••.invalid"))
                .put(participant("review-2","小周","周示例","zh•••@e•••.invalid"))
                .put(participant("review-3","","陈示例","ch•••@e•••.invalid"));
            view.render("call_candidates",people);
            view.render("call_history",new JSONArray());
        }catch(JSONException invalid){throw new IllegalStateException(invalid);}
    }
    @Override protected void onDestroy(){
        if(sheet!=null){sheet.dismiss();sheet=null;}
        super.onDestroy();
    }
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        getWindow().setStatusBarColor(0xffffffff);
        getWindow().setNavigationBarColor(0xffffffff);
        String first=getIntent().getStringExtra("page");
        display(first==null?"gift":first);
    }
    private void display(String target){
        LinearLayout root=new LinearLayout(this),header=new LinearLayout(this),content=new LinearLayout(this),footer=new LinearLayout(this);
        for(LinearLayout element:new LinearLayout[]{root,header,content,footer})element.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(android.graphics.Color.WHITE);
        root.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        root.setSaveFromParentEnabled(false);
        if(android.os.Build.VERSION.SDK_INT>=35)root.setOnApplyWindowInsetsListener((v,insets)->{
            android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
            v.setPadding(safe.left,safe.top,safe.right,safe.bottom);return insets;
        });
        ScrollView scroll=new ScrollView(this);scroll.addView(content);root.addView(header,-1,-2);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));root.addView(footer,-1,-2);
        setContentView(root);
        UiLanguage ui=new UiLanguage(this);
        if("meeting".equals(target)||"meeting-invite".equals(target)||"invite".equals(target)){
            display("chat");
            sheet=new MeetingInvite(this,ui,this,"offline",()->{},()->{},()->{});
            sheet.show();
            if("invite".equals(target))sheet.chooseMembers();
            else if("meeting-invite".equals(target))sheet.choose();
            return;
        }
        if("chat".equals(target)){
            EnterpriseChat view=new EnterpriseChat(this,ui,header,content,footer,null,false,route->{
                if("assist".equals(route))display("screen-assist");
            });
            view.allowInvitation();
            view.input.setSaveEnabled(false);
            view.messageBubble(view.prompt(),false);
            view.showComposer(false,true);
            return;
        }
        EnterprisePages.Data model=new EnterprisePages.Data();
        if("screen-assist".equals(target))model.reviewAssist=key->{
            switch(key){
                case "view-screen":return "预览 · 仅看屏";
                case "operate-screen":return "预览 · 看屏及操作";
                case "stop-screen":return "已停止协助";
                default:throw new IllegalArgumentException(key);
            }
        };
        model.company="示例企业";model.admin=true;model.bills=true;
        model.fullNameHint="示例成员";model.assignedName="玄钧AI新";
        model.giftQuote="¥5,000.00 ≈ 740.74 USDT";
        model.giftOrigin="coupon-balance";
        model.coupon="¥4,980.00 ≈ 737.78 USDT";
        model.coupons.add(new String[]{"抵扣券核销","−¥20.00 ≈ 2.96 USDT"});
        model.coupons.add(new String[]{"企业专属抵扣券发放","+¥5,000.00 ≈ 740.74 USDT"});
        // Reuse the two synthetic orders and return-state contract of the Android review host.
        model.billRef=billRef;
        model.balance="¥150.00";model.packageBalance="¥100.00";model.usdt="0.00";model.packageUsdt="0.00";
        model.balances.add(new String[]{"退款","+¥30.00"});model.balances.add(new String[]{"支出","−¥80.00"});
        model.packageEntries.add(new String[]{"购入服务包","+¥100.00"});
        String details="2026-12-24 · FW1042 · 人民币";
        model.ledger.add(new String[]{"企业版维护费","¥50.00",details,"部分退款","FW1042"});
        model.ledger.add(new String[]{"员工席位","¥30.00","2026-12-23 · FW1041 · 人民币","已付款","FW1041"});
        model.movements.add(new String[]{"退款","+¥30.00",details,"余额 ¥150.00","FW1042"});
        model.movements.add(new String[]{"支出","−¥80.00",details,"余额 ¥120.00","FW1042"});
        new EnterprisePages(this,ui,model,route->{
            if("wallet".equals(target)&&"bill-detail".equals(route)){
                walletReturnScroll=model.walletReturnScroll;
                billRef=model.billRef;
                display(route);return;
            }
            if("wallet".equals(route)){
                if(!"bill-detail".equals(target))walletReturnScroll=-1;
                display(route);return;
            }
            if("coupon-balance".equals(route)||"gift".equals(route)||"chat".equals(route))display(route);
        },header,content,footer,target);
        if("wallet".equals(target)&&walletReturnScroll>=0){
            int offset=walletReturnScroll;
            walletReturnScroll=-1;
            scroll.post(()->{if(content.getParent()==scroll)scroll.scrollTo(0,offset);});
        }
    }
}
