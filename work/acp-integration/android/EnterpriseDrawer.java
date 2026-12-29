package com.xuanjun.enterprise;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.view.*;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;
import java.util.Map;

/** One drawer renderer. Only entries supplied by the host are shown. */
final class EnterpriseDrawer extends Dialog {
    private final Activity host;
    private final UiLanguage ui;
    private final Typeface icons;
    private final float scale;
    private final LinearLayout list;
    private final EnterprisePages.Open open;
    private final String selected;
    private final ScrollView scroll;
    static final class Position { int offset; String route; }
    void showFrom(Position position){
        scroll.addOnLayoutChangeListener(new View.OnLayoutChangeListener(){
            public void onLayoutChange(View v,int l,int t,int r,int b,int ol,int ot,int or,int ob){
                if(b<=t)return;
                v.removeOnLayoutChangeListener(this);
                scroll.scrollTo(0,position.offset);
                if(selected!=null&&!selected.equals(position.route)){
                    for(int i=0;i<list.getChildCount();i++){
                        View row=list.getChildAt(i);
                        if(!row.isSelected())continue;
                        int y=scroll.getScrollY();
                        if(row.getTop()<y)scroll.scrollTo(0,row.getTop());
                        else if(row.getBottom()>y+scroll.getHeight())scroll.scrollTo(0,row.getBottom()-scroll.getHeight());
                        break;
                    }
                }
            }
        });
        setOnDismissListener(d->{position.offset=scroll.getScrollY();position.route=selected;});
        show();
    }

    EnterpriseDrawer(Activity host,UiLanguage ui,String selected,EnterprisePages.Data data,boolean guest,EnterprisePages.Open open){
        super(host);this.host=host;this.ui=ui;this.selected=selected;this.open=open;
        requestWindowFeature(Window.FEATURE_NO_TITLE);
        icons=Typeface.createFromAsset(host.getAssets(),"enterprise-icons.ttf");
        android.util.DisplayMetrics m=host.getResources().getDisplayMetrics();
        scale=Math.max(.9f,Math.min(1f,m.widthPixels/(390f*m.density)));
        LinearLayout root=column();root.setBackgroundColor(Color.WHITE);
        LinearLayout bar=row();bar.setPadding(px(18),0,px(18),0);
        ImageView mark=new ImageView(host);mark.setImageBitmap(EnterpriseChat.loadChatMark(host));
        mark.setScaleType(ImageView.ScaleType.FIT_CENTER);mark.setContentDescription("玄钧AI新");
        bar.addView(mark,px(92),px(42));bar.addView(new Space(host),new LinearLayout.LayoutParams(0,1,1));
        bar.addView(icon("\uf62a","关闭导航",this::dismiss),px(46),px(46));root.addView(bar,-1,px(70));
        divider(root);scroll=new ScrollView(host);list=column();
        list.setPadding(px(18),px(5),px(18),px(16));scroll.addView(list);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        if(!guest)entry("主页","\uf3d9","project");
        entry("玄钧AI新","\uf24a","chat");
        if(!guest){
            divider(list);entry("我的应用","","apps");
            for(Map.Entry<String,String> app:data.apps.entrySet())entry(app.getValue(),"",app.getKey());
        }
        divider(list);label("聊天");
        LinearLayout history=row();TextView head=text("聊天记录",true);history.addView(head,new LinearLayout.LayoutParams(0,-2,1));
        TextView toggle=text("",false);toggle.setText("＋");history.addView(toggle);list.addView(history,-1,px(44));
        LinearLayout entries=column();entries.setVisibility(View.GONE);list.addView(entries,-1,-2);
        for(Map.Entry<String,String> room:data.rooms.entrySet()){
            TextView title=text("",false);title.setText(room.getValue());title.setGravity(Gravity.CENTER_VERTICAL);
            title.setOnClickListener(v->go(room.getKey()));entries.addView(title,-1,px(44));
        }
        history.setOnClickListener(v->{
            if(data.rooms.isEmpty()){go("history");return;}
            boolean expand=entries.getVisibility()!=View.VISIBLE;entries.setVisibility(expand?View.VISIBLE:View.GONE);
            toggle.setText(expand?"−":"＋");
        });divider(list);
        if(!guest){
            entry("智能优化","\uf56b","optimization");
            if(!data.sections.isEmpty()){
                divider(list);label("企业管理");
                for(Map.Entry<String,String> term:data.sections.entrySet()){
                    String name=term.getValue();
                    String code=name.equals("财务管理")?"\uf50f":name.equals("采购管理")?"\uf242":name.equals("销售管理")?"\uf3f2":"\uf1cc";
                    entry(name,code,term.getKey());
                }
            }
            if(data.admin||data.bills){divider(list);label("服务");}
            if(data.admin)entry("企业版维护","\uf5db","maintenance");
            if(data.bills)entry("钱包与账单","\uf615","wallet");
        }
        LinearLayout bottom=row();bottom.setPadding(px(12),px(10),px(12),px(10));
        if(!guest){
            TextView create=text("新建对话",true);create.setTextColor(Color.WHITE);create.setGravity(Gravity.CENTER);
            create.setBackground(background(0xff1556b8,22));create.setOnClickListener(v->go("new-chat"));
            bottom.addView(create,px(119),px(44));bottom.addView(new Space(host),new LinearLayout.LayoutParams(0,1,1));
            bottom.addView(icon("\uf52a","搜索",()->go("search")),px(46),px(46));
            bottom.addView(new Space(host),px(8),1);
            bottom.addView(icon("\uf3e5","设置",()->go("settings")),px(46),px(46));divider(root);
            root.addView(bottom,-1,-2);
        }
        setContentView(root);Window win=getWindow();win.setGravity(Gravity.START);
        win.setBackgroundDrawable(new android.graphics.drawable.ColorDrawable(Color.TRANSPARENT));
        win.setLayout(Math.min(px(320),Math.round(m.widthPixels*.81f)),-1);
    }
    private int px(int n){return Math.round(n*scale*host.getResources().getDisplayMetrics().density);}
    private LinearLayout row(){LinearLayout l=new LinearLayout(host);l.setGravity(Gravity.CENTER_VERTICAL);return l;}
    private LinearLayout column(){LinearLayout l=new LinearLayout(host);l.setOrientation(LinearLayout.VERTICAL);return l;}
    private void divider(LinearLayout l){View v=new View(host);v.setBackgroundColor(0xffe9f0f9);l.addView(v,-1,px(1));}
    private GradientDrawable background(int color,int radius){GradientDrawable g=new GradientDrawable();g.setColor(color);g.setCornerRadius(px(radius));return g;}
    private TextView text(String key,boolean bold){
        TextView v=new TextView(host);if(!key.isEmpty())ui.text(v,key);v.setTextColor(0xff122640);
        v.setTextSize(16*scale);if(bold)v.getPaint().setFakeBoldText(true);return v;
    }
    private TextView icon(String glyph,String name,Runnable click){
        TextView v=text("",false);v.setTypeface(icons);v.setText(glyph);v.setTextSize(22*scale);v.setGravity(Gravity.CENTER);
        v.setBackground(background(0xfff3f6fa,24));v.setContentDescription(ui.copy(name));v.setOnClickListener(w->click.run());return v;
    }
    private void label(String title){
        TextView v=text(title,true);v.setPadding(px(12),px(18),0,px(6));list.addView(v);
    }
    private void go(String key){dismiss();open.route(key);}
    void entry(String label,String glyph,String route){
        boolean active=route.equals(selected);LinearLayout line=row();line.setPadding(px(12),0,px(12),0);
        if(!glyph.isEmpty()){
            TextView mark=text("",false);mark.setText(glyph);mark.setTypeface(icons);mark.setTextSize(20*scale);
            mark.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);if(active)mark.setTextColor(0xff155bbb);
            line.addView(mark,px(38),-2);
        }
        TextView title=text("",active||route.equals("apps"));
        if(route.contains(":"))title.setText(label);else ui.text(title,label);
        if(active){line.setBackground(background(0xffe8f1ff,21));title.setTextColor(0xff155bbb);}
        line.addView(title);line.setOnClickListener(v->go(route));line.setSelected(active);
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,px(49));p.bottomMargin=px(7);list.addView(line,p);
    }
}
