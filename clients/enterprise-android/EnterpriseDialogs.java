package com.xuanjun.enterprise;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.LayerDrawable;
import android.graphics.drawable.StateListDrawable;
import android.text.InputFilter;
import android.view.*;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;
import java.util.Collection;
import java.util.function.Consumer;

/** Native secondary states. Dismissing always returns to the original host view. */
final class EnterpriseDialogs {
    private final Activity a;
    private final UiLanguage ui;
    private final float scale;
    private final Dialog dialog;
    private final LinearLayout content;
    private final int width;
    private int px(int units){return Math.round(units*scale*a.getResources().getDisplayMetrics().density);}
    private GradientDrawable shape(int color,int outline,int radius){
        GradientDrawable b=new GradientDrawable();b.setColor(color);b.setCornerRadius(px(radius));
        if(outline!=0)b.setStroke(px(1),outline);return b;
    }
    private EnterpriseDialogs(Activity a,UiLanguage ui,int width,int padding,boolean outline){
        this.a=a;this.ui=ui;this.width=width;
        android.util.DisplayMetrics m=a.getResources().getDisplayMetrics();
        scale=Math.max(.9f,Math.min(1f,m.widthPixels/(390f*m.density)));
        dialog=new Dialog(a,android.R.style.Theme_Material_Light_NoActionBar);
        dialog.getWindow().setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
        dialog.getWindow().clearFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND);
        dialog.getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        dialog.setCanceledOnTouchOutside(false);
        content=new LinearLayout(a);content.setOrientation(LinearLayout.VERTICAL);
        content.setPadding(px(padding),px(padding),px(padding),px(padding));
        content.setBackground(shape(Color.WHITE,outline?0xffdbe6f4:0,16));
    }
    private void show(){
        if(a.isFinishing()||a.isDestroyed())return;
        FrameLayout dim=new FrameLayout(a);dim.setBackgroundColor(0x70102440);
        ScrollView scroll=new ScrollView(a);scroll.addView(content,-1,-2);
        int screen=a.getResources().getDisplayMetrics().widthPixels;
        dim.addView(scroll,new FrameLayout.LayoutParams(Math.min(px(width),screen-px(32)),-2,Gravity.CENTER));
        dim.setPadding(0,px(16),0,px(16));
        dialog.setContentView(dim);dialog.show();dialog.getWindow().setLayout(-1,-1);
    }
    private TextView label(String text,int size,boolean bold){
        TextView v=new TextView(a);v.setText(text);v.setTextSize(size*scale);v.setTextColor(0xff142640);
        v.setGravity(Gravity.CENTER_VERTICAL);v.setIncludeFontPadding(false);v.setMinHeight(px(size==16?25:23));
        if(bold){v.setTypeface(Typeface.DEFAULT,Typeface.BOLD);v.getPaint().setFakeBoldText(true);}
        return v;
    }
    private void add(View v,int gap,int minHeight){
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=px(gap);
        if(minHeight>0)v.setMinimumHeight(px(minHeight));content.addView(v,p);
    }
    private TextView button(String title,boolean primary,Runnable task){
        TextView b=label(ui.copy(title),15,primary);b.setGravity(Gravity.CENTER);
        b.setTextColor(primary?Color.WHITE:0xff192e48);b.setPadding(px(12),0,px(12),0);b.setMinHeight(px(44));
        b.setBackground(shape(primary?0xff1556b8:Color.WHITE,primary?0:0xffcfdef7,9));
        if(task!=null)b.setOnClickListener(v->task.run());
        else{b.setEnabled(false);b.setAlpha(.58f);}
        return b;
    }
    private void close(boolean border){
        TextView x=button("×",false,dialog::dismiss);x.setContentDescription(ui.copy("关闭"));
        if(!border){x.setBackgroundColor(Color.WHITE);x.setTextSize(21*scale);}
        add(x,0,44);
    }
    static void notice(Activity host,UiLanguage ui,String heading,String message){
        EnterpriseDialogs window=new EnterpriseDialogs(host,ui,352,21,true);
        window.add(window.label(ui.copy(heading),16,true),0,25);
        window.add(window.label(ui.copy(message),16,false),10,25);
        window.add(window.button("确定",true,window.dialog::dismiss),10,44);window.show();
    }
    static void section(Activity host,UiLanguage ui,String current,Collection<String> names,Consumer<String> onSave){
        EnterpriseDialogs window=new EnterpriseDialogs(host,ui,300,16,false);
        window.close(false);
        TextView title=window.label(ui.copy("板块名称"),15,false);window.add(title,10,23);
        EditText field=new EditText(host);field.setSingleLine();field.setTextSize(15*window.scale);
        field.setTextColor(0xff142640);field.setSaveEnabled(false);field.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        field.setId(View.generateViewId());title.setLabelFor(field.getId());
        field.setFilters(new InputFilter[]{new InputFilter.LengthFilter(20)});
        field.setPadding(window.px(9),0,window.px(9),0);field.setText(current);field.setSelection(field.length());
        field.setBackground(window.shape(Color.WHITE,0xffcfdef7,12));field.setMinHeight(window.px(42));
        window.add(field,4,42);
        window.add(window.button("确定",true,()->{
            String value=field.getText().toString().trim();
            if(!EnterpriseDisplayState.sectionNameAvailable(value,current,names)){
                field.setError(ui.copy("请输入未使用的名称"));field.requestFocus();return;
            }
            window.dialog.dismiss();if(!value.equals(current))onSave.accept(value);
        }),10,44);
        window.show();
    }
    static void wallet(Activity host,UiLanguage ui,String title,String amount,String existingAction,Runnable continueOrder){
        wallet(host,ui,title,amount,null,0,existingAction,continueOrder);
    }
    static void wallet(Activity host,UiLanguage ui,String title,String amount,String verifiedBreakdown,long deduction,
                       String existingAction,Runnable continueOrder){
        walletChoice(host,ui,title,amount,verifiedBreakdown,deduction,existingAction,continueOrder,null);
    }
    static void walletChoice(Activity host,UiLanguage ui,String title,String amount,String verifiedBreakdown,long deduction,
                       String existingAction,Runnable continueOrder,java.util.function.Consumer<String> choice){
        EnterpriseDialogs window=new EnterpriseDialogs(host,ui,336,17,true);
        window.close(true);window.add(window.label(ui.copy("钱包支付"),16,true),10,24);
        window.add(window.label(ui.copy(title),15,true),0,23);
        window.add(window.label(amount==null||amount.isEmpty()?ui.copy("等待报价"):amount,15,false),0,23);
        boolean locked=verifiedBreakdown!=null;
        String[] selection={"none"};
        window.benefits(locked,deduction,choice==null?null:selection);
        window.add(window.label(locked?verifiedBreakdown:ui.copy("暂未取得钱包核价及可用余额。"),15,false),0,23);
        LinearLayout actions=new LinearLayout(host);actions.setGravity(Gravity.CENTER_VERTICAL);
        if(!locked)actions.addView(window.button("确认支付",false,null),-2,-2);
        // Only a host-supplied, existing action can open the original quantity/brand or seat quote flow.
        if((continueOrder!=null||choice!=null)&&existingAction!=null){
            actions.addView(new Space(host),new LinearLayout.LayoutParams(0,1,1));
            actions.addView(window.button(existingAction,true,()->{
                if(!window.dialog.isShowing())return;
                window.dialog.dismiss();if(choice!=null)choice.accept(selection[0]);else continueOrder.run();
            }),-2,-2);
        }
        window.content.addView(actions,-1,-2);window.show();
    }
    private GradientDrawable radioCircle(int fill,int border){
        GradientDrawable circle=shape(fill,border,0);circle.setShape(GradientDrawable.OVAL);
        circle.setSize(px(42),px(42));return circle;
    }
    private LayerDrawable selectedIndicator(int blue){
        int gap=px(42)-px(24),pad=gap/2;
        GradientDrawable dot=radioCircle(blue,0);
        dot.setSize(px(24),px(24));
        LayerDrawable checked=new LayerDrawable(new android.graphics.drawable.Drawable[]{
            radioCircle(Color.WHITE,blue),dot});
        checked.setLayerInset(1,pad,pad,gap-pad,gap-pad);
        return checked;
    }
    private StateListDrawable radioIndicator(){
        // Hover follows the pointer, never the selected discount category.
        StateListDrawable indicator=new StateListDrawable();
        indicator.addState(new int[]{android.R.attr.state_checked,android.R.attr.state_hovered},selectedIndicator(0xff005cc8));
        indicator.addState(new int[]{android.R.attr.state_checked},selectedIndicator(0xff0075ff));
        indicator.addState(new int[0],radioCircle(Color.WHITE,0xff767676));
        return indicator;
    }
    private void benefits(boolean locked,long deduction,String[] selection){
        FrameLayout group=new FrameLayout(a);LinearLayout choices=new LinearLayout(a);
        choices.setOrientation(LinearLayout.VERTICAL);choices.setPadding(px(13),px(16),px(13),px(11));
        choices.setBackground(shape(Color.WHITE,0xff9e9e9e,0));
        FrameLayout.LayoutParams frame=new FrameLayout.LayoutParams(-1,-2);frame.setMargins(px(2),px(12),px(2),0);group.addView(choices,frame);
        TextView legend=label(ui.copy("优惠方式"),15,false);legend.setBackgroundColor(Color.WHITE);
        legend.setPadding(px(2),0,px(2),0);FrameLayout.LayoutParams pos=new FrameLayout.LayoutParams(-2,-2);pos.setMarginStart(px(13));group.addView(legend,pos);
        String[] labels={"不使用优惠","企业抵扣券","服务包"};
        RadioButton[] radio=new RadioButton[labels.length];
        for(int i=0;i<labels.length;i++){
            int index=i;LinearLayout item=new LinearLayout(a);item.setOrientation(LinearLayout.VERTICAL);
            FrameLayout frameButton=new FrameLayout(a);
            RadioButton value=new RadioButton(a);value.setContentDescription(ui.copy(labels[i]));value.setChecked(i==(locked&&deduction>0?1:0));
            value.setButtonTintList(null);value.setBackground(null);value.setButtonDrawable(radioIndicator());
            value.setMinWidth(0);value.setMinHeight(0);value.setPadding(0,0,0,0);radio[i]=value;
            FrameLayout.LayoutParams control=new FrameLayout.LayoutParams(px(42),px(42),Gravity.CENTER);
            control.setMarginStart(px(5));frameButton.addView(value,control);
            item.addView(frameButton,-1,px(49));item.addView(label(ui.copy(labels[i]),15,false));
            View.OnClickListener choose=v->{if(selection!=null)selection[0]=index==1?"coupon":"none";for(int j=0;j<radio.length;j++)radio[j].setChecked(j==index);};
            if(locked||(selection!=null&&index==2))value.setEnabled(false);
            else{item.setOnClickListener(choose);value.setOnClickListener(choose);}
            choices.addView(item,-1,-2);
        }
        add(group,0,255);
    }
}
