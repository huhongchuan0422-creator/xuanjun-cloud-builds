package com.xuanjun.enterprise;

import android.graphics.Color;
import android.os.Bundle;
import android.view.WindowInsets;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;

/** Disconnected view harness. Only enter and leave an empty form. */
public final class AccountViewsProbe extends EnterpriseAccountViews {
    private LinearLayout root;
    private int left,top,right,bottom,gesture;
    private boolean loginPage;
    private void applySafeArea(){
        root.setPadding(left,loginPage?0:top,right,loginPage?Math.max(bottom,gesture):bottom);
    }
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        ui=new UiLanguage(this);
        ScrollView outer=new ScrollView(this);
        outer.setBackgroundColor(Color.WHITE);
        panel=new LinearLayout(this);
        panel.setOrientation(LinearLayout.VERTICAL);
        outer.addView(panel);
        root=new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.addView(outer,new LinearLayout.LayoutParams(-1,0,1));
        if(android.os.Build.VERSION.SDK_INT>=35)root.setOnApplyWindowInsetsListener((v,insets)->{
            android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
            top=safe.top;bottom=safe.bottom;left=safe.left;right=safe.right;
            gesture=insets.getInsets(WindowInsets.Type.mandatorySystemGestures()).bottom;
            applySafeArea();
            return insets;
        });
        setContentView(root);
        if("first-password".equals(getIntent().getStringExtra("page"))){
            firstPassword(this::login,(old,fresh,repeat)->{throw new AssertionError("No password change");});
        }else login();
    }
    @Override void clearAccount(){
        loginPage=false;applySafeArea();
        panel.removeAllViews();
        status=new TextView(this);
        status.setTextColor(Color.rgb(151,50,20));
        ((ScrollView)panel.getParent()).scrollTo(0,0);
    }
    @Override void login(){clearAccount();loginPage=true;applySafeArea();loginForm();}
    @Override void loginBrand(EditText field,TextView title,LinearLayout banner){title.setText(EnterpriseEntry.banner("远山科技",""));}
    @Override void onSignIn(EditText account,EditText password){throw new AssertionError("No authentication");}
    @Override void resetCode(EditText user,EditText code){throw new AssertionError("No code request");}
    @Override void resetPassword(EditText user,EditText code,EditText first,EditText repeat){throw new AssertionError("No password change");}
}
