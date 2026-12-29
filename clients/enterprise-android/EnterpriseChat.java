package com.xuanjun.enterprise;

import android.app.Activity;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.view.*;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;
import java.io.*;

/** Native chat widgets shared by the authenticated host and its offline visual-review adapter. */
final class EnterpriseChat {
    interface Action {void invoke(String route);}
    private final Activity host;
    private final UiLanguage ui;
    private final LinearLayout chatHeader,panel,chatFooter;
    private final boolean guest;
    private final String section;
    private boolean optimizing;
    private final Action action;
    private final Typeface icons;
    private final float scale;
    final TextView phone;
    final EditText input;
    EnterpriseChat(Activity host,UiLanguage ui,LinearLayout header,LinearLayout content,LinearLayout footer,String section,boolean guest,Action action){
        this.host=host;this.ui=ui;this.chatHeader=header;this.panel=content;this.chatFooter=footer;
        this.section=section;this.guest=guest;this.action=action;
        android.util.DisplayMetrics m=host.getResources().getDisplayMetrics();
        scale=Math.max(.9f,Math.min(1f,m.widthPixels/(390f*m.density)));
        icons=Typeface.createFromAsset(host.getAssets(),"enterprise-icons.ttf");
        optimizing=section!=null&&(section.startsWith("optimization")||section.equals("saas-quote"));
        phone=chatBar();input=new EditText(host);ui.hint(input,"发送消息");
        if(optimizing)optimizationTabs();
    }
    private static final String[] OPT_KEYS={"optimization","optimization-system","optimization-feature","saas-quote"};
    private static final String[] OPT_NAMES={"智能优化","新增系统","新增工具","系统报价"};
    private void optimizationTabs(){
        LinearLayout bar=new LinearLayout(host);
        HorizontalScrollView scroll=new HorizontalScrollView(host){
            @Override protected void onLayout(boolean changed,int l,int t,int r,int b){
                super.onLayout(changed,l,t,r,b);
                // Reveal only the clipped edge on entry or resize. Keep manual scrolling intact.
                if(!changed||getWidth()==0)return;
                for(int i=0;i<bar.getChildCount();i++){
                    View chosen=bar.getChildAt(i);
                    if(!chosen.isSelected())continue;
                    int start=bar.getLeft()+chosen.getLeft(),end=start+chosen.getWidth();
                    if(start<getScrollX())scrollTo(start,0);
                    else if(end>getScrollX()+getWidth())scrollTo(end-getWidth(),0);
                    break;
                }
            }
        };
        scroll.setHorizontalScrollBarEnabled(false);scroll.addView(bar);
        for(int i=0;i<OPT_KEYS.length;i++){
            String id=OPT_KEYS[i];boolean chosen=id.equals(section);
            TextView tab=action(OPT_NAMES[i],()->action.invoke(id));tab.setSelected(chosen);tab.setTextSize(16*scale);
            tab.setTextColor(chosen?Color.WHITE:0xff0c294e);
            GradientDrawable line=rounded(chosen?0xff1356b5:Color.WHITE,chosen?0:0xffd4e0ee);
            line.setCornerRadius(dp(8));tab.setBackground(line);tab.setPadding(dp(13),0,dp(13),0);
            LinearLayout.LayoutParams at=new LinearLayout.LayoutParams(-2,dp(44));
            if(i>0)at.setMarginStart(dp(6));bar.addView(tab,at);
        }
        LinearLayout.LayoutParams pos=new LinearLayout.LayoutParams(-1,dp(44));pos.topMargin=dp(19);panel.addView(scroll,pos);
        if(section.equals("saas-quote")){
            LinearLayout note=new LinearLayout(host);note.setOrientation(LinearLayout.VERTICAL);
            GradientDrawable frame=rounded(Color.WHITE,0xffe1e9f3);frame.setCornerRadius(dp(16));note.setBackground(frame);
            TextView title=new TextView(host),copy=new TextView(host);ui.text(title,"暂无报价");ui.text(copy,"可以在下方说明需求。");
            title.getPaint().setFakeBoldText(true);title.setTextColor(0xff122640);copy.setTextColor(0xff122640);
            title.setTextSize(16*scale);copy.setTextSize(16*scale);title.setPadding(0,0,0,dp(9));
            note.setPadding(dp(17),dp(17),dp(17),dp(17));note.addView(title);note.addView(copy);
            LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=dp(18);p.bottomMargin=dp(2);panel.addView(note,p);
        }
    }
    private int dp(int n){return Math.round(n*host.getResources().getDisplayMetrics().density*scale);}
    private GradientDrawable rounded(int fill,int stroke){
        GradientDrawable g=new GradientDrawable();g.setColor(fill);g.setCornerRadius(dp(18));
        if(stroke!=0)g.setStroke(dp(1),stroke);return g;
    }
    private TextView reviewIcon(String glyph,String label,int size){
        TextView v=new TextView(host);v.setTypeface(icons);v.setText(glyph);v.setTextSize(size*scale);
        v.setContentDescription(ui.copy(label));v.setTextColor(0xff102344);v.setGravity(Gravity.CENTER);
        GradientDrawable bg=rounded(0xfff4f8fd,0);bg.setCornerRadius(dp(24));v.setBackground(bg);return v;
    }
    private TextView action(String label,Runnable click){
        TextView t=new TextView(host);ui.text(t,label);t.setTextColor(0xff184b91);
        t.setGravity(Gravity.CENTER);t.setOnClickListener(v->click.run());return t;
    }
    void allowInvitation(){
        TextView add=action("邀请成员",()->action.invoke("invite"));add.setTextColor(0xff155bbc);
        add.setTextSize(16*scale);add.setPadding(dp(12),0,dp(12),0);add.setMinHeight(dp(44));
        LinearLayout.LayoutParams at=new LinearLayout.LayoutParams(-2,-2);at.gravity=Gravity.END;at.topMargin=dp(16);panel.addView(add,at);
    }
    String prompt(){
        if(section==null)return ui.copy("今天先从哪项工作开始？");
        switch(section){
            case "optimization":return ui.copy("描述你现在用的功能、遇到的问题和期望的效果。");
            case "optimization-system":return ui.copy("新系统要解决什么问题？谁来使用？");
            case "optimization-feature":return ui.copy("你想添加什么工具？需要接入哪个业务环节？");
            case "saas-quote":return ui.copy("你希望报价包含哪些功能和服务？");
            case "综合管理":return ui.copy("你们主要做生产、销售还是贸易？眼下最想理顺哪项管理工作？");
            case "财务管理":return ui.copy("你现在怎么核对收支和回款？");
            case "采购管理":return ui.copy("从提出采购需求到验收付款，哪一步最容易卡住？");
            case "销售管理":return ui.copy("从跟进客户到签单回款，哪一步最需要帮忙？");
            default:return ui.copy("你想先理顺哪项工作？");
        }
    }
    private static Bitmap chatMark;
    static Bitmap loadChatMark(Activity host){
        if(chatMark!=null)return chatMark;
        try(InputStream data=host.getAssets().open("xuanjun-ai-xin.png")){
            BitmapFactory.Options options=new BitmapFactory.Options();options.inSampleSize=2;
            Bitmap source=BitmapFactory.decodeStream(data,null,options);if(source==null)return null;
            int w=source.getWidth(),h=source.getHeight();
            int[] pixels=new int[w*h];source.getPixels(pixels,0,w,0,0,w,h);source.recycle();
            int[] b=EnterpriseEntry.inkBounds(pixels,w,h);
            if(b!=null)chatMark=Bitmap.createBitmap(pixels,b[1]*w+b[0],w,b[2],b[3],Bitmap.Config.ARGB_8888);
        }catch(IOException unavailable){return null;}
        return chatMark;
    }
    private Bitmap headerMark(){
        Bitmap source=loadChatMark(host);
        if(source==null)return null;
        int width=dp(59),height=Math.round(width*(float)source.getHeight()/source.getWidth());
        Bitmap icon=source;
        // Downsample the original transparent glyph by powers of two before the final fit.
        while(icon.getWidth()>width*2){
            Bitmap smaller=Bitmap.createScaledBitmap(icon,icon.getWidth()/2,icon.getHeight()/2,true);
            if(icon!=source)icon.recycle();
            icon=smaller;
        }
        Bitmap result=Bitmap.createScaledBitmap(icon,width,height,true);
        if(icon!=source&&icon!=result)icon.recycle();
        return result;
    }
    private TextView chatBar(){
        panel.setPadding(dp(16),0,dp(16),dp(18));

        FrameLayout bar=new FrameLayout(host);
        TextView menu=reviewIcon("\uf479","打开工作区导航",25);
        menu.setTextColor(0xff142640);menu.setPadding(0,dp(4),0,0);
        menu.setOnClickListener(v->{action.invoke("drawer");});
        bar.addView(menu,new FrameLayout.LayoutParams(dp(46),dp(46),Gravity.CENTER_VERTICAL|Gravity.START));
        ImageView mark=new ImageView(host);mark.setScaleType(ImageView.ScaleType.FIT_CENTER);
        mark.setPadding(0,0,0,0);mark.setContentDescription("玄钧AI新");mark.setImageBitmap(headerMark());
        mark.setTranslationX(-dp(1));mark.setTranslationY(dp(1));
        if(mark.getDrawable()!=null)mark.getDrawable().setFilterBitmap(true);
        bar.addView(mark,new FrameLayout.LayoutParams(dp(59),dp(26),Gravity.CENTER));
        TextView phone=reviewIcon("\uf5c1","会议通话",22);
        phone.setTextColor(0xff142640);phone.setPadding(0,dp(4),dp(4),0);
        phone.setEnabled(false);phone.setAlpha(.45f);
        bar.addView(phone,new FrameLayout.LayoutParams(dp(46),dp(46),Gravity.CENTER_VERTICAL|Gravity.END));
        if(section!=null){
            mark.setVisibility(View.GONE);phone.setVisibility(View.GONE);
            TextView name=new TextView(host);name.setText(section);name.setTextSize(17*scale);
            if(optimizing)
                for(int i=0;i<OPT_KEYS.length;i++)if(OPT_KEYS[i].equals(section))ui.text(name,OPT_NAMES[i]);
            ((FrameLayout.LayoutParams)menu.getLayoutParams()).width=dp(40);
            TextView back=reviewIcon("\uf12f","返回",22);back.setOnClickListener(v->action.invoke(optimizing?"back":"project"));
            back.setTextColor(0xff142640);back.setPadding(0,dp(4),0,0);
            FrameLayout.LayoutParams b=new FrameLayout.LayoutParams(dp(40),dp(46),Gravity.CENTER_VERTICAL|Gravity.START);
            b.setMarginStart(dp(40));bar.addView(back,b);name.setPadding(dp(24),0,0,0);
            EnterprisePages.pageHeading(name);name.setTranslationY(-dp(1));
            bar.addView(name,new FrameLayout.LayoutParams(-2,-2,Gravity.CENTER));
        }
        bar.setPadding(dp(15),0,dp(15),0);chatHeader.addView(bar,-1,dp(65));
        View line=new View(host);line.setBackgroundColor(EnterprisePages.HEADER_RULE);
        chatHeader.addView(line,-1,dp(1));

        return phone;
    }
    void messageBubble(String text,boolean own){
        TextView message=new TextView(host);message.setText(text);message.setTextSize(17*scale);
        message.setMinHeight(Math.round(50.35f*scale*host.getResources().getDisplayMetrics().density));
        message.setGravity(Gravity.CENTER_VERTICAL|Gravity.START);
        message.setLineSpacing(Math.max(0,message.getTextSize()*1.55f-message.getLineHeight()),1f);
        message.setTextColor(0xff142640);
        int r=dp(20),s=dp(5);
        GradientDrawable bg=rounded(own?0xffeaf2ff:0xfff1f4f8,0);
        bg.setCornerRadii(new float[]{r,r,r,r,own?s:r,own?s:r,own?r:s,own?r:s});
        message.setBackground(bg);message.setPaddingRelative(dp(16),dp(12),dp(!own&&section==null?19:16),dp(12));
        message.setMaxWidth(Math.round((host.getResources().getDisplayMetrics().widthPixels-dp(32))*.86f));
        LinearLayout.LayoutParams where=new LinearLayout.LayoutParams(-2,-2);
        where.gravity=own?Gravity.END:Gravity.START;where.topMargin=dp(section==null?27:optimizing?35:43);where.bottomMargin=dp(10);
        panel.addView(message,where);
    }
    void showComposer(boolean external,boolean group){
        showComposer(external,group,null);
    }
    void showComposer(boolean external,boolean group,java.util.function.Consumer<java.util.function.IntConsumer> reviewPicker){
        LinearLayout footer=new LinearLayout(host){
            private final Paint shade=new Paint(Paint.ANTI_ALIAS_FLAG);
            @Override protected void onMeasure(int widthSpec,int heightSpec){
                // Leave the dock and the active row of tools reachable above the keyboard.
                if(MeasureSpec.getMode(heightSpec)!=MeasureSpec.UNSPECIFIED){
                    int remaining=MeasureSpec.getSize(heightSpec)-dp(67+48);
                    int limit=remaining<dp(185)?1:remaining<dp(244)?2:4;
                    if(input.getMaxLines()!=limit)input.setMaxLines(limit);
                }
                super.onMeasure(widthSpec,heightSpec);
            }
            @Override protected void dispatchDraw(Canvas canvas){
                View composer=getChildAt(0);
                if(composer!=null){
                    shade.setColor(0x031556b8);
                    for(int layer=5;layer>0;layer--){
                        float spread=dp(layer),radius=composer.getHeight()/2f+spread;
                        canvas.drawRoundRect(composer.getLeft()-spread,composer.getTop()-spread+dp(2),
                            composer.getRight()+spread,composer.getBottom()+spread+dp(2),radius,radius,shade);
                    }
                }
                super.dispatchDraw(canvas);
            }
        };footer.setOrientation(LinearLayout.VERTICAL);
        footer.setPadding(dp(16),dp(4),dp(16),dp(28));
        LinearLayout row=new LinearLayout(host);row.setGravity(Gravity.CENTER_VERTICAL);
        GradientDrawable border=rounded(Color.WHITE,0xffdce4f1);border.setCornerRadius(dp(28));
        row.setBackground(border);row.setPadding(dp(8),dp(6),dp(16),dp(6));
        TextView attach=reviewIcon("\uf64d","附件",25);
        TextView preview=reviewPicker==null?null:new TextView(host);
        if(reviewPicker!=null){
            preview.setVisibility(View.GONE);preview.setTextColor(0xff192e48);
            preview.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
            attach.setOnClickListener(v->reviewPicker.accept(count->{
                if(!attach.isAttachedToWindow()||count==0)return;
                if(count<0){if(preview.getVisibility()==View.VISIBLE)return;ui.text(preview,"暂时无法选择文件。");}
                else ui.text(preview,"已选择 {0} 个文件（仅预览）",String.valueOf(count));
                preview.setVisibility(View.VISIBLE);
            }));
        }else attach.setOnClickListener(v->{
            
            PopupMenu menu=new PopupMenu(host,v);
            menu.getMenu().add(ui.copy("上传附件")).setOnMenuItemClickListener(it->{action.invoke("upload");return true;});
            menu.getMenu().add(ui.copy("查看附件")).setOnMenuItemClickListener(it->{action.invoke("files");return true;});
            menu.show();
        });
        TextView dictate=reviewIcon("\uf490","语音转文字",23),submit=reviewIcon("\uf139","发送",30);
        for(TextView icon:new TextView[]{attach,dictate,submit}){
            icon.setBackgroundColor(Color.TRANSPARENT);icon.setTextColor(0xff14447e);
        }
        row.addView(attach,dp(44),dp(44));
        input.setBackgroundColor(Color.TRANSPARENT);input.setTextSize(16*scale);input.setSingleLine(false);input.setMaxLines(4);
        input.setPadding(dp(8),dp(8),dp(4),dp(8));input.setMinHeight(dp(44));
        row.addView(input,new LinearLayout.LayoutParams(0,-2,1));
        // No audio collection without an approved speech input connection.
        dictate.setEnabled(false);dictate.setTextColor(0xff155bbb);dictate.setTextSize(24*scale);
        dictate.setTranslationY(dp(1));submit.setTranslationY(dp(1));
        if(section==null){
            LinearLayout.LayoutParams mic=new LinearLayout.LayoutParams(dp(44),dp(44));mic.setMarginEnd(dp(11));
            row.addView(dictate,mic);
        }

        submit.setOnClickListener(v->{action.invoke("send");});
        row.addView(submit,dp(44),dp(44));footer.addView(row,-1,-2);
        if(preview!=null)footer.addView(preview,-1,-2);
        LinearLayout tools=new LinearLayout(host);
        TextView screen=action("看屏协助",()->action.invoke("assist")),mention=action("@AI",()->{
            if(!input.getText().toString().contains("@AI"))input.getText().insert(0,"@AI ");
            input.requestFocus();
        }),optimize=action("智能优化",()->action.invoke("optimize"));
        screen.setEnabled(!external&&!guest);screen.setAlpha(screen.isEnabled()?1f:.5f);
        mention.setEnabled(!external&&group);mention.setAlpha(mention.isEnabled()?1f:.5f);
        optimize.setEnabled(!external);optimize.setAlpha(external?.5f:1f);
        for(TextView button:new TextView[]{screen,mention,optimize}){
            button.setPadding(dp(4),0,dp(4),dp(4));button.setTextSize(14);button.setMinHeight(dp(42));
            button.setBackground(rounded(0xfff2f6fb,0));
            LinearLayout.LayoutParams cell=new LinearLayout.LayoutParams(0,-2,1);
            if(button!=screen)cell.setMarginStart(dp(6));tools.addView(button,cell);
        }
        if(section==null)footer.addView(tools,-1,-2);else footer.setPadding(dp(16),dp(4),dp(16),dp(16));chatFooter.addView(footer,-1,-2);
        LinearLayout dock=new LinearLayout(host);dock.setPadding(dp(10),dp(5),dp(10),dp(8));
        for(String name:new String[]{"主页","玄钧AI新","设置"}){
            boolean active=name.equals(section==null||optimizing?"玄钧AI新":"主页");
            LinearLayout cell=new LinearLayout(host);cell.setGravity(Gravity.CENTER);cell.setOrientation(LinearLayout.VERTICAL);
            TextView icon=reviewIcon(name.equals("玄钧AI新")?"\uf24a":name.equals("主页")?"\uf3d9":"\uf3e5",name,22);
            icon.setBackgroundColor(Color.TRANSPARENT);icon.setTextColor(active?0xff155bbb:EnterprisePages.DOCK_MUTED);
            TextView caption=new TextView(host);ui.text(caption,name);caption.setTextColor(icon.getCurrentTextColor());caption.setTextSize(13);
            if(active){EnterprisePages.selectedDockLabel(caption);cell.setBackground(rounded(0xffedf5ff,0));}
            caption.setGravity(Gravity.CENTER);
            caption.measure(0,0);
            int room=Math.max(1,dp(53)-caption.getMeasuredHeight());
            icon.measure(0,0);
            while(icon.getMeasuredHeight()>room&&icon.getTextSize()>1f){
                float size=icon.getTextSize();
                icon.setTextSize(android.util.TypedValue.COMPLEX_UNIT_PX,
                    Math.max(1f,Math.min(size-1f,size*room/icon.getMeasuredHeight())));
                icon.measure(0,0);
            }
            cell.addView(icon);cell.addView(caption);cell.setSelected(active);
            if(!active)cell.setOnClickListener(v->{action.invoke(name.equals("主页")?"project":name.equals("设置")?"settings":"chat");});
            if(name.equals("设置")&&guest){cell.setEnabled(false);cell.setAlpha(.5f);}
            dock.addView(cell,new LinearLayout.LayoutParams(0,dp(53),1));
        }
        View line=new View(host);line.setBackgroundColor(0xffeaf0f6);chatFooter.addView(line,-1,dp(1));chatFooter.addView(dock,-1,-2);
    }
}
