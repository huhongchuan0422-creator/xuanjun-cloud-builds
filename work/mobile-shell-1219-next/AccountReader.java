package com.xuanjun.customer.review;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Color;
import android.graphics.drawable.GradientDrawable;
import android.view.Gravity;
import android.view.View;
import android.view.Window;
import android.view.ViewGroup.LayoutParams;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import org.json.JSONArray;
import org.json.JSONObject;

// Fixed title and independently scrollable article, shared by sign-in and settings.
final class AccountReader {
    private final Activity activity;
    private final float scale;
    private final float density;
    private AccountReader(Activity owner){
        activity=owner;
        density=owner.getResources().getDisplayMetrics().density;
        scale=Math.max(.82f,Math.min(1.08f,owner.getResources().getConfiguration().screenWidthDp/390f));
    }
    private int dp(float n){return Math.round(n*scale*density);}
    private TextView type(String value,int size,boolean bold){
        TextView t=new TextView(activity);
        t.setText(value);t.setTextSize(size*scale);t.setTextColor(0xff12345c);
        t.setGravity(Gravity.CENTER_VERTICAL|Gravity.START);t.setIncludeFontPadding(false);
        t.getPaint().setFakeBoldText(bold);t.setTextAlignment(View.TEXT_ALIGNMENT_GRAVITY);
        return t;
    }
    static void present(Activity owner,int index) throws java.io.IOException,org.json.JSONException{
        try(InputStream stream=owner.getAssets().open("account-legal.json");ByteArrayOutputStream out=new ByteArrayOutputStream()){
            byte[] buffer=new byte[2048];int n;
            while((n=stream.read(buffer))!=-1)out.write(buffer,0,n);
            JSONObject doc=new JSONArray(out.toString("UTF-8")).getJSONObject(index);
            new AccountReader(owner).show(doc.getString("title"),doc.getJSONArray("parts"));
        }
    }
    private void show(String title,JSONArray parts) throws org.json.JSONException{
        Dialog reader=new Dialog(activity);
        reader.requestWindowFeature(Window.FEATURE_NO_TITLE);
        reader.setCanceledOnTouchOutside(false);
        FrameLayout scrim=new FrameLayout(activity);
        scrim.setBackgroundColor(0x70102440);
        scrim.setOnApplyWindowInsetsListener((view,i)->{
            view.setPadding(i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop(),
                i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());return i;
        });
        LinearLayout panel=new LinearLayout(activity){
            @Override protected void onMeasure(int w,int h){
                int available=MeasureSpec.getSize(w);
                int width=Math.min(dp(520),Math.min(Math.round(available*.92f),available-dp(36)));
                int maxHeight=Math.round(MeasureSpec.getSize(h)*.78f);
                super.onMeasure(MeasureSpec.makeMeasureSpec(Math.max(0,width),MeasureSpec.EXACTLY),
                    MeasureSpec.makeMeasureSpec(maxHeight,MeasureSpec.AT_MOST));
            }
        };
        panel.setOrientation(LinearLayout.VERTICAL);
        GradientDrawable fill=new GradientDrawable();fill.setColor(Color.WHITE);fill.setCornerRadius(dp(16));
        panel.setBackground(fill);panel.setClipToOutline(true);panel.setPadding(dp(18),0,dp(18),dp(18));
        LinearLayout header=new LinearLayout(activity);header.setGravity(Gravity.CENTER_VERTICAL);
        TextView heading=type(title,18,false);
        header.addView(heading,new LinearLayout.LayoutParams(0,-2,1));
        TextView close=type("×",25,false);close.setGravity(Gravity.CENTER);close.setTextColor(0xff154370);
        close.setContentDescription("关闭");close.setFocusable(true);close.setOnClickListener(v->reader.dismiss());
        header.addView(close,new LinearLayout.LayoutParams(dp(42),dp(42)));
        panel.addView(header,new LinearLayout.LayoutParams(-1,dp(58)));
        ScrollView scroll=new ScrollView(activity);LinearLayout article=new LinearLayout(activity);
        article.setOrientation(LinearLayout.VERTICAL);
        for(int i=0;i<parts.length();i++){
            boolean subtitle=(i%2)==1;
            TextView t=type(parts.getString(i),subtitle?16:15,subtitle);
            int height=dp(subtitle?24:25.5f);
            t.setMinHeight(height);t.setLineSpacing(Math.max(0,height-t.getLineHeight()),1f);
            LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=dp(subtitle?15:5);
            if(i==parts.length()-1)p.bottomMargin=dp(5);
            article.addView(t,p);
        }
        scroll.addView(article);panel.addView(scroll,new LinearLayout.LayoutParams(-1,-2));
        scrim.addView(panel,new FrameLayout.LayoutParams(LayoutParams.WRAP_CONTENT,LayoutParams.WRAP_CONTENT,Gravity.CENTER));
        reader.setContentView(scrim);Window window=reader.getWindow();
        window.setBackgroundDrawableResource(android.R.color.transparent);window.setDimAmount(0);
        reader.show();window.setLayout(LayoutParams.MATCH_PARENT,LayoutParams.MATCH_PARENT);scrim.requestApplyInsets();
    }
}
