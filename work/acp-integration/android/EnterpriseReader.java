package com.xuanjun.enterprise;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.view.*;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;
import java.io.*;
import java.nio.charset.StandardCharsets;
import org.json.*;

/** The same offline policy reader is used by both the account form and Settings. */
final class EnterpriseReader {
    private final Activity host;
    private final UiLanguage ui;
    private final float scale;
    private EnterpriseReader(Activity a,UiLanguage copy){
        host=a;ui=copy;
        android.util.DisplayMetrics m=a.getResources().getDisplayMetrics();
        scale=Math.max(.9f,Math.min(1f,m.widthPixels/(390f*m.density)));
    }
    private int px(int n){return Math.round(n*scale*host.getResources().getDisplayMetrics().density);}
    private TextView line(String text,int size,int color){
        TextView view=new TextView(host);view.setText(text);view.setTextSize(size*scale);
        view.setTextColor(color);view.setIncludeFontPadding(false);return view;
    }
    static LinearLayout links(Activity host,UiLanguage ui){
        return new EnterpriseReader(host,ui).links();
    }
    private LinearLayout links(){
        LinearLayout bar=new LinearLayout(host);bar.setGravity(Gravity.CENTER);
        bar.setPadding(0,px(6),0,px(6));
        for(String key:new String[]{"terms","privacy"}){
            TextView link=line("",13,0xff1452a5);ui.text(link,key.equals("terms")?"用户协议":"隐私政策");
            link.setGravity(Gravity.CENTER);link.setPaintFlags(link.getPaintFlags()|Paint.UNDERLINE_TEXT_FLAG);
            link.setMinHeight(px(24));link.setPadding(px(9),0,px(9),0);
            link.setOnClickListener(v->show(key,link));bar.addView(link);
        }
        return bar;
    }
    private JSONObject document(String key)throws IOException,JSONException{
        try(InputStream in=host.getAssets().open("enterprise-legal.json");ByteArrayOutputStream data=new ByteArrayOutputStream()){
            byte[] bytes=new byte[4096];
            for(int count;(count=in.read(bytes))!=-1;)data.write(bytes,0,count);
            return new JSONObject(new String(data.toByteArray(),StandardCharsets.UTF_8)).getJSONObject(key);
        }
    }
    private void show(String key,TextView origin){
        if(host.isFinishing()||host.isDestroyed())return;
        try{
            JSONObject doc=document(key);JSONArray paragraphs=doc.getJSONArray("parts");
            Dialog dialog=new Dialog(host,android.R.style.Theme_Material_Light_NoActionBar);
            FrameLayout shade=new FrameLayout(host);shade.setBackgroundColor(0x70102440);
            LinearLayout card=new LinearLayout(host);card.setOrientation(LinearLayout.VERTICAL);
            GradientDrawable bg=new GradientDrawable();bg.setColor(Color.WHITE);bg.setCornerRadius(px(16));
            card.setBackground(bg);card.setClipToOutline(true);card.setPadding(px(18),0,px(18),px(18));
            LinearLayout header=new LinearLayout(host);header.setGravity(Gravity.CENTER_VERTICAL);header.setPadding(0,px(8),0,px(8));
            TextView heading=line(doc.getString("title"),18,0xff12345c);
            header.addView(heading,new LinearLayout.LayoutParams(0,-2,1));
            TextView close=line("×",25,0xff154370);close.setContentDescription(ui.copy("关闭"));
            close.setGravity(Gravity.CENTER);close.setOnClickListener(v->dialog.dismiss());header.addView(close,px(43),px(44));
            card.addView(header,-1,-2);
            ScrollView scroll=new ScrollView(host);LinearLayout body=new LinearLayout(host);body.setOrientation(LinearLayout.VERTICAL);
            for(int i=0;i<paragraphs.length();i++){
                boolean section=(i&1)!=0;
                TextView text=line(paragraphs.getString(i),section?16:15,0xff12345c);
                text.getPaint().setFakeBoldText(section);
                float lineHeight=text.getTextSize()*(section?1.52f:1.7f);
                text.setLineSpacing(Math.max(0,lineHeight-text.getPaint().getFontSpacing()),1f);
                text.setMinHeight(Math.round(lineHeight));
                LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=px(section?15:5);
                body.addView(text,p);
            }
            scroll.addView(body);card.addView(scroll,new LinearLayout.LayoutParams(-1,-2));
            // Keep the heading outside the scrollable content even with large accessibility fonts.
            FrameLayout bounds=new FrameLayout(host);
            bounds.addView(card,new FrameLayout.LayoutParams(-1,-2,Gravity.CENTER));
            shade.addView(bounds,new FrameLayout.LayoutParams(1,1,Gravity.CENTER));
            shade.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
                int w=Math.min(px(520),Math.round((r-l)*.92f)),h=Math.round((b-t)*.78f);
                if(bounds.getLayoutParams().width!=w||bounds.getLayoutParams().height!=h)
                    bounds.setLayoutParams(new FrameLayout.LayoutParams(w,h,Gravity.CENTER));
            });
            dialog.setContentView(shade);dialog.setTitle(doc.getString("title"));dialog.setCanceledOnTouchOutside(false);
            dialog.getWindow().setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
            dialog.getWindow().clearFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND);
            dialog.setOnDismissListener(d->{if(origin.isAttachedToWindow())origin.requestFocus();});
            dialog.show();dialog.getWindow().setLayout(-1,-1);scroll.scrollTo(0,0);
        }catch(IOException|JSONException invalid){
            Toast.makeText(host,ui.copy("暂时无法读取，请稍后重试。"),Toast.LENGTH_SHORT).show();
        }
    }
}
