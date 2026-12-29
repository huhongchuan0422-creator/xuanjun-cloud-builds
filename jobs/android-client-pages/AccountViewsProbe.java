package com.xuanjun.enterprise;

import android.graphics.Color;
import android.os.Bundle;
import android.view.WindowInsets;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;

/** Disconnected view harness. Only enter and leave an empty form. */
public final class AccountViewsProbe extends EnterpriseAccountViews {
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        ui=new UiLanguage(this);
        ScrollView outer=new ScrollView(this);
        outer.setBackgroundColor(Color.WHITE);
        panel=new LinearLayout(this);
        panel.setOrientation(LinearLayout.VERTICAL);
        outer.addView(panel);
        if(android.os.Build.VERSION.SDK_INT>=35)outer.setOnApplyWindowInsetsListener((v,insets)->{
            android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
            v.setPadding(safe.left,safe.top,safe.right,safe.bottom);
            return insets;
        });
        setContentView(outer);
        login();
    }
    @Override void clearAccount(){
        panel.removeAllViews();
        status=new TextView(this);
        status.setTextColor(Color.rgb(151,50,20));
        ((ScrollView)panel.getParent()).scrollTo(0,0);
    }
    @Override void login(){clearAccount();loginForm();}
    @Override void loginBrand(EditText field,TextView title,LinearLayout banner){title.setText("");}
    @Override void onSignIn(EditText account,EditText password){throw new AssertionError("No authentication");}
    @Override void resetCode(EditText user,EditText code){throw new AssertionError("No code request");}
    @Override void resetPassword(EditText user,EditText code,EditText first,EditText repeat){throw new AssertionError("No password change");}
}
