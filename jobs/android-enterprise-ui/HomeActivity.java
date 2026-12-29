package org.example.xjhomecheck;
import android.app.Activity;
import android.os.Bundle;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.view.*;
import android.widget.*;
import java.io.*;
import java.util.*;
import org.json.JSONObject;

// Isolated renderer for the native home content view. No account, server, or device permissions.
public final class HomeActivity extends Activity {
    private final Activity a=this;
    private static final int INK=0xff122640,BLUE=0xff155bbb,LINE=0xffe6edf8;
    float scale=1f;
    LinearLayout body;
    Typeface icons;
    String currentRoute="";
    String[] keys={"patent","copyright","trademark","geo","maintenance","query"};
    String[] names={"专利申请","软著申请","商标申请","GEO 优化","企业版维护","知识产权查询"};
    static class Copy {
        String copy(String s){return s;}
        void text(TextView v,String s){v.setText(s);}
    }
    class Nav{void route(String key){currentRoute=key;}}
    static class Sample {
        boolean admin=true,bills=true;String company="示例企业";
        Map<String,String> rooms=new LinkedHashMap<>(),apps=new LinkedHashMap<>(),
            sections=new LinkedHashMap<>(),quotes=new LinkedHashMap<>();
    }
    Copy ui=new Copy();Nav open=new Nav();Sample data=new Sample();
    int checks;
    void expect(boolean ok,String name){
        if(!ok)throw new AssertionError(name);
        checks++;
    }
    void writeTextFile(String name,String content) throws IOException {
        try(OutputStream s=openFileOutput(name,MODE_PRIVATE)){s.write(content.getBytes("UTF-8"));}
    }
    void capture(int width,String variant) throws Exception{
        int w=px(width);
        body.measure(View.MeasureSpec.makeMeasureSpec(w,View.MeasureSpec.EXACTLY), View.MeasureSpec.makeMeasureSpec(0,View.MeasureSpec.UNSPECIFIED));
        body.layout(0,0,w,body.getMeasuredHeight());
        Bitmap b=Bitmap.createBitmap(w,body.getMeasuredHeight(),Bitmap.Config.ARGB_8888);
        Canvas canvas=new Canvas(b);canvas.drawColor(Color.WHITE);body.draw(canvas);
        try(FileOutputStream o=openFileOutput("home-"+width+"-"+variant+".png",MODE_PRIVATE)){b.compress(Bitmap.CompressFormat.PNG,100,o);}
        b.recycle();
    }
    void inspect(int width) throws Exception{
        body=column();body.setPadding(px(16),0,px(16),0);
        home();
        capture(width,"collapsed");
        LinearLayout history=(LinearLayout)body.getChildAt(3);
        TextView label=(TextView)history.getChildAt(0);
        expect(label.getText().toString().equals("聊天记录")&&label.getTypeface().getWeight()==600&&label.getCurrentTextColor()==0xff122b46,"history");
        expect(body.getChildAt(5).getVisibility()==View.GONE,"initially closed");
        int index=0;
        for(int j=0;j<body.getChildCount();j++){
            View possible=body.getChildAt(j);
            if(!(possible instanceof LinearLayout))continue;
            LinearLayout row=(LinearLayout)possible;
            if(row.getChildCount()!=3||!(row.getChildAt(0) instanceof LinearLayout))continue;
            if(index>=6)break;
            for(int column:new int[]{0,2}){
                LinearLayout tile=(LinearLayout)row.getChildAt(column);
                TextView title=(TextView)tile.getChildAt(0);
                expect(names[index].contentEquals(title.getText()),"service "+index);
                expect(title.getTypeface().getWeight()==600&&title.getCurrentTextColor()==0xff142640,"heading weight "+index);
                expect(title.getLineCount()==1&&title.getLayout().getEllipsisCount(0)==0,"heading visible");
                expect(tile.getWidth()>0&&tile.getRight()<=row.getWidth(),"tile bounds");
                if(index<5){
                    TextView q=(TextView)tile.getChildAt(1);
                    expect(q.getTypeface().getWeight()==500&&q.getCurrentTextColor()==0xff23589b,"price");
                    expect(q.getLineCount()>=2,"two lines");
                }
                expect(tile.performClick()&&currentRoute.equals(keys[index]),"same route");
                index++;
            }
        }
        expect(index==6,"six titles");
        expect(history.performClick()&&body.getChildAt(5).getVisibility()==View.VISIBLE,"open");
        capture(width,"expanded");
        expect(history.performClick()&&body.getChildAt(5).getVisibility()==View.GONE,"return");
        capture(width,"returned");
    }

    // Unmodified view methods below are supplied with isolated callbacks. No account request.
    final class SignInLinks extends android.content.ContextWrapper {
        boolean busy;
        TextView email;
        int routed;
        SignInLinks(int width){
            super(HomeActivity.this.createConfigurationContext(configuration(width)));
            email=new TextView(this);
        }
        void accountForm(boolean create,String unused){routed=create?1:2;}
    private int dp(int value){return Math.round(value*getResources().getDisplayMetrics().density);}
    private LinearLayout column(){LinearLayout view=new LinearLayout(this);view.setOrientation(LinearLayout.VERTICAL);return view;}
    private GradientDrawable rounded(int color,int radius){
        GradientDrawable drawable=new GradientDrawable();drawable.setColor(color);drawable.setCornerRadius(dp(radius));return drawable;
    }
    private TextView label(String value,int size,boolean strong){
        TextView label=new TextView(this);label.setText(value);label.setTextSize(size);label.setTextColor(INK);
        if(strong)label.setTypeface(Typeface.DEFAULT,Typeface.BOLD);
        return label;
    }
    private TextView labelCopy(String key,int size,boolean strong){
        TextView label=label(key,size,strong);ui.text(label,key);return label;
    }
    private Button actionCopy(String key,boolean primary,Runnable handler){
        Button button=action(key,primary,handler);ui.text(button,key);return button;
    }
    private Button action(String value,boolean primary,Runnable handler){
        Button button=new Button(this);button.setAllCaps(false);button.setMinHeight(dp(48));
        button.setText(value);button.setTextColor(primary?Color.WHITE:BLUE);
        button.setBackground(rounded(primary?BLUE:Color.TRANSPARENT,12));
        button.setOnClickListener(v->{if(!busy)handler.run();});return button;
    }
    private float accountScale(){
        return Math.max(.82f,Math.min(1.08f,getResources().getConfiguration().screenWidthDp/390f));
    }
    private int unit(int value){
        return Math.round(value*accountScale()*getResources().getDisplayMetrics().density);
    }
    private TextView accountText(String key,int size,boolean bold){
        TextView view=labelCopy(key,size,bold);view.setTextSize(size*accountScale());
        view.setTextColor(recoveryOpen?0xff142640:0xff112747);
        view.getPaint().setFakeBoldText(bold);
        if(bold)emphasize(view);
        return view;
    }
    private void emphasize(TextView v){
        v.setTypeface(Typeface.DEFAULT_BOLD);
        v.getPaint().setStyle(Paint.Style.FILL_AND_STROKE);
        v.getPaint().setStrokeWidth(v.getTextSize()*.023f);
    }
    private void loginLink(Button link){
        link.setTextColor(0xff1759d2);
        link.setTypeface(android.os.Build.VERSION.SDK_INT>=28
            ?Typeface.create(Typeface.DEFAULT,600,false):Typeface.create("sans-serif-medium",Typeface.NORMAL));
    }
    private boolean recoveryOpen;
    private static final int AUTH_BLUE=0xff175bbf;
    private LinearLayout.LayoutParams box(int width,int height,int top){
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(width,height);
        p.topMargin=unit(top);return p;
    }
    private Button authButton(String key,boolean primary,Runnable task){
        Button b=actionCopy(key,primary,task);
        b.setStateListAnimator(null);b.setElevation(0);b.setTranslationZ(0);b.setIncludeFontPadding(false);
        b.setMinWidth(0);b.setMinimumWidth(0);b.setMinHeight(0);b.setMinimumHeight(0);
        b.setPadding(unit(8),0,unit(8),0);b.setLetterSpacing(0);b.setTextSize((primary?16:14)*accountScale());
        b.setTypeface(Typeface.DEFAULT,primary?Typeface.BOLD:Typeface.NORMAL);
        if(primary)emphasize(b);
        b.getPaint().setFakeBoldText(primary);
        b.setTextColor(primary?Color.WHITE:AUTH_BLUE);
        b.setBackground(rounded(primary?AUTH_BLUE:Color.TRANSPARENT,10));return b;
    }

        void observe(int width) throws Exception {
            LinearLayout card=column();
        Button forgot=authButton("忘记密码？",false,()->accountForm(false,email.getText().toString().trim()));
        loginLink(forgot);forgot.setPadding(0,0,0,unit(7));
        LinearLayout.LayoutParams right=box(-2,unit(45),0);right.gravity=Gravity.END;card.addView(forgot,right);

        LinearLayout links=new LinearLayout(this);links.setGravity(Gravity.CENTER);
        TextView hint=accountText("还没有账号？",14,false);hint.setTextColor(0xff53647e);links.addView(hint);
        Button register=authButton("注册账号",false,()->accountForm(true,email.getText().toString().trim()));
        loginLink(register);
        register.setPaddingRelative(Math.round(hint.getPaint().measureText(" ")),0,0,0);
        links.addView(register,box(-2,unit(36),0));
        links.setTranslationY(unit(3));
        card.addView(links,box(-1,-2,13));

            body=card;
            capture(width,"links");
            expect(forgot.getTypeface().getWeight()==600&&register.getTypeface().getWeight()==600,"semibold");
            expect(forgot.getPaint().getStyle()==Paint.Style.FILL&&register.getPaint().getStyle()==Paint.Style.FILL,"no overstrike");
            expect(register.getPaddingStart()==Math.round(hint.getPaint().measureText(" "))&&register.getPaddingEnd()==0,"one inline space");
            int x1=hint.getLeft(), x2=register.getRight();
            expect(Math.abs(x1+x2-links.getWidth())<=1&&hint.getLineCount()==1&&register.getLineCount()==1,"hint centered");
            expect(forgot.getHeight()==unit(45)&&register.getHeight()==unit(36),"link hit heights");
            expect(forgot.performClick()&&routed==2&&register.performClick()&&routed==1,"targets preserved");
        }
    }
    static android.content.res.Configuration configuration(int w){
        android.content.res.Configuration config=new android.content.res.Configuration();
        config.screenWidthDp=w; return config;
    }
    static class EnterprisePages {
        static final int DOCK_RULE=HomeActivity.DOCK_RULE,DOCK_MUTED=HomeActivity.DOCK_MUTED;
        static void selectedDockLabel(TextView t){homeWeight(t,700,.009f);}
        static void emphasis(TextView t){HomeActivity.emphasis(t);}
    }
    final class InviteDock {
        final Set<String> selected=new HashSet<>();
        void update(){}
        CheckBox nativeBox(int width,boolean memberMode){
            scale=Math.max(.9f,Math.min(1f,width/390f));picking=true;membership=memberMode;
            String id="item",name="Item";
            LinearLayout row=row();
            CheckBox check=new CheckBox(host){
                @Override protected void onDraw(android.graphics.Canvas canvas){
                    // Center the platform check glyph within the existing 24dp touch column.
                    android.graphics.drawable.Drawable icon=getButtonDrawable();
                    int excess=icon==null?0:icon.getIntrinsicWidth()-getWidth();
                    if(!isChecked()||excess<=0){super.onDraw(canvas);return;}
                    int saved=canvas.save();
                    canvas.translate((getLayoutDirection()==View.LAYOUT_DIRECTION_RTL?1:-1)*excess*.5f,0);
                    super.onDraw(canvas);
                    canvas.restoreToCount(saved);
                }
            };check.setContentDescription(name);
            android.graphics.drawable.Drawable checkedIcon=check.getButtonDrawable();
            GradientDrawable outline=bg(Color.TRANSPARENT,0xff777777,2);outline.setSize(dp(18),dp(18));
            android.graphics.drawable.StateListDrawable indicator=new android.graphics.drawable.StateListDrawable();
            indicator.addState(new int[]{android.R.attr.state_checked},checkedIcon);
            indicator.addState(new int[0],new android.graphics.drawable.InsetDrawable(outline,dp(3)));
            check.setButtonDrawable(indicator);check.setBackground(null);
            check.setButtonTintList(new android.content.res.ColorStateList(
                    new int[][]{{android.R.attr.state_checked},{}},new int[]{0xff005cc8,0xff777777}));
            check.setChecked(selected.contains(id));row.addView(check,dp(24),dp(44));
            check.setOnCheckedChangeListener((v,yes)->{if(yes)selected.add(id);else selected.remove(id);update();});

            row.setOnClickListener(v->check.toggle());
            return check;
        }
        boolean picking,membership,sending;
        Activity host=HomeActivity.this; float scale;
        LinearLayout dock,header;View headerRule,dockRule;
        Runnable home,settings;
        void navigate(Runnable next){throw new AssertionError("unused");}
    private boolean callPicker(){return picking&&!membership;}
    private boolean compactCallPicker(){return callPicker()&&host.getResources().getConfiguration().screenWidthDp<=360;}
    private int dp(int n){return Math.round(n*(callPicker()?1f:scale)*host.getResources().getDisplayMetrics().density);}
    private LinearLayout column(){LinearLayout l=new LinearLayout(host);l.setOrientation(LinearLayout.VERTICAL);return l;}
    private LinearLayout row(){LinearLayout l=new LinearLayout(host);l.setGravity(Gravity.CENTER_VERTICAL);return l;}
    private View divider(LinearLayout l,int color){View line=new View(host);line.setBackgroundColor(color);l.addView(line,-1,dp(1));return line;}
    private void fitFrame(){
        // The call picker uses the same unscaled frame units as its body; other states use the dialog scale.
        resizeHeight(header,dp(65));
        resizeHeight(headerRule,dp(1));
        resizeHeight(dockRule,dp(1));
        // The invitation picker may switch from scaled to full-size frame units.
        // Keep the approved asymmetric insets instead of vertically centering the tab.
        int height=dp(66),top=dp(5),bottom=dp(8);
        resizeHeight(dock,height);
        dock.setPadding(dp(10),top,dp(10),bottom);
        for(int i=0;i<dock.getChildCount();i++){
            View item=dock.getChildAt(i);
            resizeHeight(item,height-top-bottom);
            item.setBackground(bg(item.isSelected()?0xffedf5ff:Color.WHITE,0,18));
        }
    }
    private void resizeHeight(View view,int height){
        ViewGroup.LayoutParams params=view.getLayoutParams();
        if(params.height!=height){
            params.height=height;
            view.setLayoutParams(params);
        }
    }
    private GradientDrawable bg(int color,int stroke,int radius){
        GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(radius));
        if(stroke!=0)d.setStroke(dp(1),stroke);return d;
    }
    private TextView text(String key,int size,boolean bold){
        TextView t=new TextView(host);if(!key.isEmpty())ui.text(t,key);
        t.setTextColor(INK);t.setTextSize(size*scale);if(bold)EnterprisePages.emphasis(t);
        return t;
    }

        void observe(int width) throws Exception {
            scale=Math.max(.9f,Math.min(1f,width/390f));
            LinearLayout root=column();TextView menu=new TextView(host);menu.setTypeface(icons);
            header=column();root.addView(header,-1,dp(65));headerRule=divider(root,HEADER_RULE);
        dockRule=divider(root,EnterprisePages.DOCK_RULE);
        dock=row();
        for(String label:new String[]{"主页","玄钧AI新","设置"}){
            boolean active=label.equals("玄钧AI新");
            LinearLayout item=column();item.setGravity(Gravity.CENTER);item.setSelected(active);
            item.setOnClickListener(v->{if(!sending)navigate(active?null:label.equals("主页")?home:settings);});
            TextView icon=text("",22,false),caption=text(label,13,false);
            if(active)EnterprisePages.selectedDockLabel(caption);
            icon.setTypeface(menu.getTypeface());icon.setText(active?"\uf24a":label.equals("主页")?"\uf3d9":"\uf3e5");
            icon.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
            icon.setTextColor(active?0xff155bbb:EnterprisePages.DOCK_MUTED);caption.setTextColor(icon.getCurrentTextColor());
            icon.setGravity(Gravity.CENTER);caption.setGravity(Gravity.CENTER);
            item.addView(icon);item.addView(caption);
            dock.addView(item,new LinearLayout.LayoutParams(0,dp(53),1));
        }
        root.addView(dock,-1,dp(66));

            body=root;
            for(int i=0;i<3;i++){
                picking=i==1;fitFrame();
                capture(width,i==1?"picker":i==0?"meeting":"back");
                View selected=dock.getChildAt(1);
                expect(selected.isSelected()&&selected.getTop()==dp(5),"dock top");
                expect(dock.getHeight()-selected.getBottom()==dp(8),"dock bottom");
                expect(((GradientDrawable)selected.getBackground()).getCornerRadius()==dp(18),"corner");
                expect(dock.getChildAt(0).getHeight()==selected.getHeight()&&dock.getChildAt(2).getHeight()==selected.getHeight(),"equal height");
                if(picking)expect(selected.getHeight()==53,"unscaled visible picker");
            }
        }
    }

    private float testDensity;
    private int dp(float x){return Math.round(testDensity*x);}
    private static final int WHITE=0xffffffff;
    private GradientDrawable bg(int fill,int radius,int stroke){
        GradientDrawable g=new GradientDrawable();g.setColor(fill);g.setCornerRadius(dp(radius));
        if(stroke!=0)g.setStroke(dp(1),stroke);
        return g;
    }
    private static int inviteSymbolSize(boolean sheet,boolean plus){return sheet?16:plus?14:20;}
    private void editorResize(final EditText field){
        android.graphics.drawable.StateListDrawable frame=new android.graphics.drawable.StateListDrawable();
        GradientDrawable focused=bg(WHITE,12,0);
        focused.setStroke(dp(2),0xff101010);
        frame.addState(new int[]{android.R.attr.state_focused},focused);
        frame.addState(new int[]{},field.getBackground());
        field.setBackground(frame);
        // Leave all three lines usable in the 72 dp editor when the caret is active.
        field.setOnFocusChangeListener((view,active)->{
            int vertical=active?0:dp(8);
            view.setPadding(dp(11),vertical,dp(11),vertical);
        });
        field.setForeground(new android.graphics.drawable.Drawable(){
            final android.graphics.Paint pen=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
            public void draw(android.graphics.Canvas canvas){
                pen.setColor(0xff707070);pen.setStrokeWidth(Math.max(1,dp(.8f)));
                float x=field.getScrollX()+getBounds().right-dp(3),y=field.getScrollY()+getBounds().bottom-dp(3);
                for(int length:new int[]{3,7})canvas.drawLine(x-dp(length),y,x,y-dp(length),pen);
            }
            public void setAlpha(int alpha){pen.setAlpha(alpha);}
            public void setColorFilter(android.graphics.ColorFilter f){pen.setColorFilter(f);}
            public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
        });
        field.setOnTouchListener(new View.OnTouchListener(){
            boolean dragging;
            float start;
            int original;
            public boolean onTouch(View view,MotionEvent event){
                int action=event.getActionMasked();
                if(action==MotionEvent.ACTION_DOWN){
                    dragging=event.getX()>=view.getWidth()-dp(24)&&event.getY()>=view.getHeight()-dp(24);
                    if(!dragging)return false;
                    start=event.getRawY();original=view.getHeight();
                    view.getParent().requestDisallowInterceptTouchEvent(true);
                }
                if(!dragging)return false;
                if(action==MotionEvent.ACTION_MOVE||action==MotionEvent.ACTION_CANCEL){
                    ViewGroup.LayoutParams params=view.getLayoutParams();
                    params.height=action==MotionEvent.ACTION_CANCEL?original:
                        Math.max(dp(72),original+Math.round(event.getRawY()-start));
                    view.setLayoutParams(params);
                }
                if(action==MotionEvent.ACTION_UP||action==MotionEvent.ACTION_CANCEL||action==MotionEvent.ACTION_POINTER_DOWN){
                    dragging=false;view.getParent().requestDisallowInterceptTouchEvent(false);
                }
                return true;
            }
        });
    }
    private static int choiceInset(boolean small){return small?8:15;}
    private android.graphics.drawable.Drawable calendarGlyph(){
        return new android.graphics.drawable.Drawable(){
            public int getIntrinsicWidth(){return dp(12);}
            public int getIntrinsicHeight(){return dp(12);}
            public void draw(android.graphics.Canvas c){
                android.graphics.Paint p=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
                float line=Math.max(1,dp(1)),half=line/2f;
                float left=getBounds().left+dp(1),top=getBounds().top;
                float right=getBounds().right-dp(1),bottom=getBounds().bottom;
                p.setColor(0xff101010);p.setStrokeWidth(line);p.setStyle(android.graphics.Paint.Style.STROKE);
                // Align the outlines to full physical pixels at odd and even densities.
                c.drawRoundRect(left+half,top+dp(2)+half,right-half,bottom-dp(1)+half,dp(1),dp(1),p);
                c.drawLine(left,top+dp(4)+half,right,top+dp(4)+half,p);
                for(float x:new float[]{left+dp(2)+half,right-dp(2)-half})
                    c.drawLine(x,top+dp(1),x,top+dp(3),p);
            }
            public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
            public void setAlpha(int alpha){}
            public void setColorFilter(android.graphics.ColorFilter filter){}
        };
    }

    private void controls() throws Exception{
        expect(choiceInset(true)==8 && choiceInset(false)==15,"picker positions");
        expect(inviteSymbolSize(true,true)==16&&inviteSymbolSize(true,false)==16&&inviteSymbolSize(false,true)==14&&inviteSymbolSize(false,false)==20,"invitation glyphs");
        for(float density:new float[]{1,1.5f,2,2.625f,3}){
            testDensity=density;
            android.graphics.drawable.Drawable glyph=calendarGlyph();
            int size=dp(12);
            expect(glyph.getIntrinsicHeight()==size&&glyph.getIntrinsicWidth()==size,"calendar size");
            Bitmap icon=Bitmap.createBitmap(size,size,Bitmap.Config.ARGB_8888);
            glyph.setBounds(0,0,size,size);glyph.draw(new Canvas(icon));
            for(int i=dp(1);i<size-dp(1);i++)expect(icon.getPixel(i,dp(4))==0xff101010,"full pixel line "+density+" "+i);
            expect(icon.getPixel(0,0)==0 && icon.getPixel(size/2,dp(7))==0,"calendar has clear center and margins");
            try(FileOutputStream image=openFileOutput("fields-"+size+".png",MODE_PRIVATE)){icon.compress(Bitmap.CompressFormat.PNG,100,image);}
            LinearLayout wrapper=new LinearLayout(this);EditText field=new EditText(this);
            field.setBackground(bg(WHITE,12,0xffb5cdff));field.setText("测试");
            wrapper.addView(field,dp(316),dp(72));editorResize(field);
            int exact=View.MeasureSpec.EXACTLY;
            wrapper.measure(View.MeasureSpec.makeMeasureSpec(dp(316),exact),View.MeasureSpec.makeMeasureSpec(dp(72),exact));
            wrapper.layout(0,0,dp(316),dp(72));
            expect(field.getForeground()!=null&&field.getHeight()==dp(72),"field grip present");
            for(int action:new int[]{MotionEvent.ACTION_DOWN,MotionEvent.ACTION_MOVE,MotionEvent.ACTION_CANCEL}){
                MotionEvent touch=MotionEvent.obtain(10L,100L+action,action,dp(312),dp(action==MotionEvent.ACTION_MOVE?92:68),0);
                field.dispatchTouchEvent(touch);touch.recycle();
                expect(field.getLayoutParams().height==dp(72)+(action==MotionEvent.ACTION_MOVE?dp(92)-dp(68):0),"resize and cancel");
            }
            expect("测试".equals(field.getText().toString()),"field unchanged");
        }
    }
    private static final String[] OPT_KEYS={"optimization","optimization-system","optimization-feature","saas-quote"};
    private static final String[] OPT_NAMES={"智能优化","新增系统","新增工具","系统报价"};
    final class QuoteTabs {
        private final Activity host=HomeActivity.this;
        private final LinearLayout panel=column();
        private final float scale;
        private final String section;
        private final NavAction action=new NavAction();
        private final class NavAction {String next;void invoke(String id){next=id;}}
        QuoteTabs(int width,String key){
            scale=Math.max(.9f,Math.min(1f,width/390f));
            section=key;
            panel.setPadding(dp(16),0,dp(16),0);optimizationTabs();
        }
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

    private TextView action(String label,Runnable click){
        TextView t=new TextView(host);ui.text(t,label);t.setTextColor(0xff184b91);
        t.setGravity(Gravity.CENTER);t.setOnClickListener(v->click.run());return t;
    }

        void frame(int width,String phase) throws Exception{
            panel.measure(View.MeasureSpec.makeMeasureSpec(width,View.MeasureSpec.EXACTLY),View.MeasureSpec.makeMeasureSpec(0,View.MeasureSpec.UNSPECIFIED));
            panel.layout(0,0,width,panel.getMeasuredHeight());
            Bitmap img=Bitmap.createBitmap(width,panel.getMeasuredHeight(),Bitmap.Config.ARGB_8888);
            Canvas c=new Canvas(img);c.drawColor(Color.WHITE);panel.draw(c);
            try(FileOutputStream o=openFileOutput("tabs-"+width+"-"+phase+".png",MODE_PRIVATE)){img.compress(Bitmap.CompressFormat.PNG,100,o);}
            img.recycle();
        }
        boolean visible(HorizontalScrollView viewport,View tab){
            return tab.getLeft()>=viewport.getScrollX()&&tab.getRight()<=viewport.getWidth()+viewport.getScrollX();
        }
        void inspectTabs(int width) throws Exception {
            frame(width,"selected");
            HorizontalScrollView v=(HorizontalScrollView)panel.getChildAt(0);
            LinearLayout bar=(LinearLayout)v.getChildAt(0);
            TextView first=(TextView)bar.getChildAt(0),last=(TextView)bar.getChildAt(3);
            expect(bar.getChildCount()==4&&last.isSelected()&&visible(v,last),"quote completely in view");
            expect(last.getLayout().getEllipsisCount(0)==0 && last.getLineCount()==1,"quote label readable");
            int right=v.getScrollX();
            expect(right>0&&right==bar.getWidth()-v.getWidth(),"minimum entry offset");
            v.scrollTo(0,0);panel.requestLayout();frame(width,"left");
            expect(v.getScrollX()==0&&visible(v,first),"left edge persists after layout");
            expect(first.performClick()&&"optimization".equals(action.next),"first tab routes normally");
            v.scrollTo(right,0);panel.requestLayout();frame(width,"right");
            expect(visible(v,last)&&last.performClick()&&"saas-quote".equals(action.next),"last tab routes normally");
            QuoteTabs start=new QuoteTabs(width,"optimization");start.frame(width,"initial");
            HorizontalScrollView viewport=(HorizontalScrollView)start.panel.getChildAt(0);
            expect(viewport.getScrollX()==0,"first tab initially shown");
            QuoteTabs reopened=new QuoteTabs(width,"saas-quote");reopened.frame(width,"again");
            expect(((HorizontalScrollView)reopened.panel.getChildAt(0)).getScrollX()==right,"same quote on reentry");
        }
    }
    final ArrayList<CheckBox> boxes=new ArrayList<>();
    void checkFailure(Throwable error){
        try {writeTextFile("result.txt","FAIL "+error+" "+error.getStackTrace()[0]);}catch(IOException ignored){}
    }
    void showControls() throws Exception {
        writeTextFile("result.txt","PENDING");
        LinearLayout root=column();
        root.setBackgroundColor(Color.WHITE);
        root.setPadding(16,10,0,0);
        for(int width:new int[]{320,360,361,390,390}){
            CheckBox checkbox=new InviteDock().nativeBox(width,boxes.size()==4);
            boxes.add(checkbox);
            root.addView((View)checkbox.getParent());
        }
        setContentView(root);
        root.postDelayed(()->{
            try{
                // CompoundButton toggles before it reports whether an extra OnClickListener handled the event.
                for(CheckBox item:boxes){
                    expect(!item.isChecked(),"box initially clear");
                    item.performClick();
                    expect(item.isChecked(),"box selected by native click");
                }
                sampleControls(root,0);
            }catch(Throwable t){checkFailure(t);}
        },250);
    }
    void sampleControls(LinearLayout root,int pass){
        int[] origin=new int[2];root.getLocationInWindow(origin);
        Bitmap frame=Bitmap.createBitmap(72,260,Bitmap.Config.ARGB_8888);
        Rect viewport=new Rect(origin[0],origin[1],origin[0]+72,origin[1]+260);
        PixelCopy.request(getWindow(),viewport,frame,result->{
            try{
                expect(result==PixelCopy.SUCCESS,"own application surface");
                try(FileOutputStream image=openFileOutput("checks-"+pass+".png",MODE_PRIVATE)){frame.compress(Bitmap.CompressFormat.PNG,100,image);}
                for(int i=0;i<boxes.size();i++){
                    CheckBox box=boxes.get(i);
                    int[] location=new int[2];box.getLocationInWindow(location);
                    int cx=location[0]-origin[0]+box.getWidth()/2,cy=location[1]-origin[1]+box.getHeight()/2;
                    int color=0,ink=0,white=0;
                    for(int y=-10;y<=10;y++)for(int x=-10;x<=10;x++){
                        int pixel=frame.getPixel(cx+x,cy+y);
                        boolean blue=Color.blue(pixel)>130&&Color.red(pixel)<105;
                        if(blue)color++;
                        if(Math.abs(x)<=5&&Math.abs(y)<=5){
                            if(blue)ink++;
                            if(Color.red(pixel)>210&&Color.green(pixel)>210&&Color.blue(pixel)>210)white++;
                        }
                    }
                    System.out.println("BOX_FRAME "+pass+" "+i+" "+color+" "+ink+" "+white);
                    expect(box.isChecked()==(pass<2),"check state retained");
                    if(pass==1){
                        expect(color>95&&ink>46&&white>4,"filled field and light check "+i+" pixels "+color+" "+ink+" "+white);
                    }else if(pass==2)expect(ink==0&&white>100,"cleared box");
                }
                if(pass==1)for(CheckBox item:boxes)expect(((View)item.getParent()).performClick()&&!item.isChecked(),"row toggles off");
                if(pass<2)root.postDelayed(()->{try{sampleControls(root,pass+1);}catch(Throwable t){checkFailure(t);}},950);
                else writeTextFile("result.txt","PASS "+checks+" SDK "+android.os.Build.VERSION.SDK_INT+" density "+getResources().getDisplayMetrics().density);
            }catch(Throwable t){checkFailure(t);}
        },new android.os.Handler(getMainLooper()));
    }
    static String displayNumber(JSONObject row,String reference){
        if(reference==null||reference.trim().isEmpty())return "";
        Object number=row.opt("displayNo");
        return number instanceof String&&((String)number).matches("[A-Z]{1,2}[0-9]+")
            ?(String)number:reference;
    }

    private void displayChecks() throws Exception{
        Set<String> labels=new HashSet<>();
        LinearLayout samples=column();
        for(String id:new String[]{"F1042","FW1042","W1042","XY007"}){
            String ref="ui-source-"+labels.size();
            JSONObject sample=new JSONObject().put("displayNo",id).put("reference",ref);
            String label=displayNumber(sample,ref);
            TextView view=new TextView(this);view.setTextSize(14);view.setText(label);
            view.measure(View.MeasureSpec.makeMeasureSpec(96,View.MeasureSpec.AT_MOST),View.MeasureSpec.makeMeasureSpec(0,View.MeasureSpec.UNSPECIFIED));
            expect(label.equals(id)&&labels.add(label)&&ref.equals(sample.getString("reference")),"prefix, leading zero and original key");
            expect(view.getLineCount()==1&&view.getMeasuredWidth()<=96,"short number fits");
            view.setTextColor(0xff18324f);view.setGravity(Gravity.CENTER);
            samples.addView(view,96,32);
        }
        for(Object id:new Object[]{"","F","xyz123","ABC123","F1 2","F1042\n","  F1042","F１２","XXX",JSONObject.NULL,1042}){
            String old="source-full-112233";
            expect(old.equals(displayNumber(new JSONObject().put("displayNo",id),old)),"legacy visible code unchanged");
        }
        for(String blank:new String[]{"","  ",null})
            expect(displayNumber(new JSONObject().put("displayNo","F1042"),blank).isEmpty(),"no fabricated identifier");
        samples.measure(View.MeasureSpec.makeMeasureSpec(96,View.MeasureSpec.EXACTLY),View.MeasureSpec.makeMeasureSpec(128,View.MeasureSpec.EXACTLY));
        samples.layout(0,0,96,128);
        Bitmap frame=Bitmap.createBitmap(96,128,Bitmap.Config.ARGB_8888);
        Canvas canvas=new Canvas(frame);canvas.drawColor(Color.WHITE);samples.draw(canvas);
        Set<String> shapes=new HashSet<>();
        for(int i=0;i<4;i++){
            ArrayList<Integer> ink=new ArrayList<>();
            for(int y=2;y<30;y++)for(int x=2;x<94;x++)if(Color.red(frame.getPixel(x,32*i+y))<170)ink.add(y*96+x);
            expect(ink.size()>=24&&shapes.add(ink.toString()),"distinct label drawing "+i);
            System.out.println("NUMBER_INK "+i+" "+ink.size());
        }
        try(FileOutputStream paper=openFileOutput("label-distinction.png",MODE_PRIVATE)){frame.compress(Bitmap.CompressFormat.PNG,100,paper);}
        System.out.println("DISPLAY_LABELS_PASS");
    }
    protected void onCreate(Bundle saved){
        super.onCreate(saved);
        try {
            icons=Typeface.createFromAsset(getAssets(),"enterprise-icons.ttf");
            data.rooms.put("sample","本机示例");data.sections.put("section:1","示例栏目");
            for(int i=0;i<5;i++)data.quotes.put(keys[i],"¥100/件\n≈ 15.00 USDT/件");
            for(int w:new int[]{320,390}){inspect(w);new SignInLinks(w).observe(w);new InviteDock().observe(w);}
            controls();displayChecks();for(int w:new int[]{320,390})new QuoteTabs(w,"saas-quote").inspectTabs(w);data.admin=false;body=column();home();
            for(int i=0;i<body.getChildCount();i++)
                if(body.getChildAt(i) instanceof TextView)expect(!((TextView)body.getChildAt(i)).getText().toString().equals("企业服务"),"staff view");
            showControls();
        } catch(Throwable t){
            try{writeTextFile("result.txt","FAIL "+t+" "+t.getStackTrace()[0]);}catch(Exception ignored){}
        }
    }
    private int px(int n){return Math.round(n*scale*a.getResources().getDisplayMetrics().density);}
    private LinearLayout column(){LinearLayout c=new LinearLayout(a);c.setOrientation(LinearLayout.VERTICAL);return c;}
    private LinearLayout row(){LinearLayout r=new LinearLayout(a);r.setGravity(Gravity.CENTER_VERTICAL);return r;}
    private GradientDrawable box(int fill,int line,int radius){
        GradientDrawable b=new GradientDrawable();b.setColor(fill);b.setCornerRadius(px(radius));
        if(line!=0)b.setStroke(Math.max(1,px(1)),line);return b;
    }
    static void emphasis(TextView t){
        t.setTypeface(Typeface.DEFAULT,Typeface.BOLD);t.getPaint().setFakeBoldText(true);
        t.getPaint().setStyle(android.graphics.Paint.Style.FILL_AND_STROKE);
        t.getPaint().setStrokeWidth(t.getTextSize()*.033f);
    }
    private TextView text(String key,int size,boolean bold){
        TextView t=new TextView(a);if(!key.isEmpty())ui.text(t,key);t.setTextSize(size*scale);t.setTextColor(INK);
        if(bold)emphasis(t);
        return t;
    }
    private TextView icon(String code,int size,String label,String route){
        TextView t=text("",size,false);t.setTypeface(icons);t.setText(code);t.setGravity(Gravity.CENTER);
        t.setContentDescription(ui.copy(label));t.setBackground(box(0xfff4f8fd,0,25));
        if(route!=null)t.setOnClickListener(v->open.route(route));return t;
    }
    static final int HEADER_RULE=0xffebeff5,DOCK_RULE=0xffeaf0f6;
    private void divider(LinearLayout parent){divider(parent,LINE);}
    private void divider(LinearLayout parent,int color){View v=new View(a);v.setBackgroundColor(color);parent.addView(v,-1,px(1));}

    private void group(String name){
        TextView h=text(name,17,true);h.setMinHeight(px(50));h.setGravity(Gravity.CENTER_VERTICAL);
        h.setPadding(0,px(20),0,px(4));body.addView(h);
    }

    private void append(LinearLayout panel,View view,int gap,int height){
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,height>0?px(height):-2);
        lp.topMargin=px(gap);panel.addView(view,lp);
    }

    private LinearLayout link(LinearLayout parent,String name,String route){
        return link(parent,name,route,LINE);
    }
    private LinearLayout link(LinearLayout parent,String name,String route,int dividerColor){
        LinearLayout line=row();line.setMinimumHeight(px(51));line.setPadding(px(2),0,px(2),0);
        boolean business=route.contains(":");
        TextView value=text(business?"":name,16,false);if(business)value.setText(name);
        line.addView(value,new LinearLayout.LayoutParams(0,-2,1));line.addView(text("›",16,false));
        value.setTextColor(0xff192e48);line.setOnClickListener(v->open.route(route));
        LinearLayout.LayoutParams pos=new LinearLayout.LayoutParams(-1,-2);
        if(parent.getChildCount()>0&&parent.getChildAt(parent.getChildCount()-1).getClass()==View.class)pos.topMargin=px(7);
        parent.addView(line,pos);divider(parent,dividerColor);return line;
    }

    private void homeWeight(TextView label,int weight){homeWeight(label,weight,weight==700?.016f:0f);}
    private static final int HEADER_INK=0xff142640;
    static final int DOCK_MUTED=0xff5b6a7e;
    static void pageHeading(TextView label){label.setTextColor(HEADER_INK);homeWeight(label,600,.016f);}
    static void homeWeight(TextView label,int weight,float stroke){
        label.setTypeface(android.os.Build.VERSION.SDK_INT>=28
            ? Typeface.create(Typeface.DEFAULT,weight,false)
            : Typeface.create(weight<600?"sans-serif-medium":"sans-serif",weight>=700?Typeface.BOLD:Typeface.NORMAL));
        label.getPaint().setFakeBoldText(false);
        label.getPaint().setStyle(stroke>0?android.graphics.Paint.Style.FILL_AND_STROKE:android.graphics.Paint.Style.FILL);
        label.getPaint().setStrokeWidth(label.getTextSize()*stroke);
    }
    private void home(){
        body.setClipChildren(false);
        LinearLayout org=row();org.setMinimumHeight(px(31));TextView name=text("",16,true);name.setText(data.company);
        TextView role=text(data.admin?"管理员":"员工",13,false);
        homeWeight(name,600);name.setTranslationY(-px(4));role.setTranslationY(-px(3));
        org.addView(name,new LinearLayout.LayoutParams(0,-2,1));org.addView(role);body.addView(org,-1,-2);
        LinearLayout newChat=link(body,"新建聊天","new-chat");
        newChat.setMinimumHeight(px(44));
        for(int i=0;i<newChat.getChildCount();i++)newChat.getChildAt(i).setTranslationY(-px(3));
        LinearLayout toggle=row();toggle.setMinimumHeight(px(44));TextView historyLabel=text("聊天记录",16,true);
        homeWeight(historyLabel,600,.005f);historyLabel.setTextColor(0xff122b46);
        historyLabel.setTranslationY(px(1));
        toggle.addView(historyLabel,new LinearLayout.LayoutParams(0,-2,1));
        TextView plus=text("",13,false);plus.setTextColor(0xff527197);plus.setText("＋");toggle.addView(plus);body.addView(toggle,-1,-2);divider(body,0xffe5edf7);
        LinearLayout history=column();history.setVisibility(View.GONE);body.addView(history,-1,-2);
        for(Map.Entry<String,String> e:data.rooms.entrySet())link(history,e.getValue(),e.getKey());
        toggle.setOnClickListener(v->{boolean show=history.getVisibility()!=View.VISIBLE;history.setVisibility(show?View.VISIBLE:View.GONE);plus.setText(show?"−":"＋");});
        group("我的应用");homeWeight((TextView)body.getChildAt(body.getChildCount()-1),700);
        for(Map.Entry<String,String> e:data.apps.entrySet())link(body,e.getValue(),e.getKey());
        if(data.admin){
            group("企业服务");homeWeight((TextView)body.getChildAt(body.getChildCount()-1),700);
            Map<String,String> products=new LinkedHashMap<>();
            products.put("patent","专利申请");products.put("copyright","软著申请");products.put("trademark","商标申请");
            products.put("geo","GEO 优化");products.put("maintenance","企业版维护");products.put("query","知识产权查询");
            grid(products,true);
        }
        if(!data.sections.isEmpty()||data.admin){
            group("企业管理");homeWeight((TextView)body.getChildAt(body.getChildCount()-1),700,.007f);Map<String,String> sections=new LinkedHashMap<>(data.sections);
            sections.values().remove("综合管理");
            if(data.admin)sections.put("section-add","＋");grid(sections,false);
        }
        if(data.bills){
            LinearLayout wallet=link(body,"钱包与账单","wallet");
            ((LinearLayout.LayoutParams)wallet.getLayoutParams()).topMargin=px(17);
            TextView caption=(TextView)wallet.getChildAt(0);caption.setTextSize(17*scale);homeWeight(caption,700,.009f);
            wallet.setPadding(0,0,0,0);
            body.getChildAt(body.indexOfChild(wallet)+1).setVisibility(View.GONE);
            body.setPadding(px(16),px(16),px(16),px(33));
        }
    }
    private void grid(Map<String,String> items,boolean service){
        String[] symbols={"\uf3d1","\uf263","\uf1f7","\uf3fb","\uf17a","\uf4cf","\uf199","\uf459"};
        int[] colors={0xff14998b,0xff7259c5,0xff2074ae,0xff2673dc};
        LinearLayout line=null;int index=0;
        for(Map.Entry<String,String> entry:items.entrySet()){
            String key=entry.getKey(),label=entry.getValue();
            if(index%2==0){line=row();line.setClipChildren(false);LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);if(index>0)p.topMargin=px(14);body.addView(line,p);}
            LinearLayout tile=column();tile.setMinimumHeight(px(service?137:108));tile.setPadding(px(service?("query".equals(key)?18:11):17),px(15),px(10),px(14));
            tile.setBackground(serviceTileBackground());
            TextView heading=text("",15,true);heading.setText(service?ui.copy(label):label);
            homeWeight(heading,600,service?(index<2?.006f:.009f):.010f);
            if(service){heading.setTextColor(HEADER_INK);heading.setTranslationY(px(1));}
            tile.addView(heading);
            boolean add=key.equals("section-add");
            if(add){tile.setGravity(Gravity.CENTER_VERTICAL);heading.setTextColor(BLUE);heading.setContentDescription(ui.copy("新增管理板块"));}
            if(service&&data.quotes.containsKey(key)){
                TextView quote=text("",13,false);quote.setText(data.quotes.get(key));quote.setTextColor(0xff23589b);homeWeight(quote,500);
                quote.setLetterSpacing(.025f);append(tile,quote,5,0);
            }
            if(!add)tile.addView(new Space(a),new LinearLayout.LayoutParams(0,px(9),1));
            TextView symbol=icon(symbols[index%symbols.length],24,"",null);symbol.setBackground(null);symbol.setTextColor(colors[index%colors.length]);
            symbol.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
            symbol.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);if(!add)tile.addView(symbol);
            tile.setOnClickListener(v->open.route(key));
            if(!service&&data.admin&&key.startsWith("section:"))tile.setOnLongClickListener(v->{open.route("edit-"+key);return true;});
            if(index%2!=0)line.addView(new Space(a),px(14),1);
            // A horizontally weighted tile must measure its own height inside a vertical ScrollView.
            line.addView(tile,new LinearLayout.LayoutParams(0,-2,1));index++;
        }
        if(index%2!=0&&line!=null){line.addView(new Space(a),px(14),1);line.addView(new Space(a),new LinearLayout.LayoutParams(0,1,1));}
    }
    private android.graphics.drawable.Drawable serviceTileBackground(){
        GradientDrawable fill=box(Color.WHITE,0xffdbe7fa,20);
        android.graphics.Paint paint=new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
        paint.setColor(Color.WHITE);
        paint.setShadowLayer(px(8),0,px(4),0x10243e63);
        return new android.graphics.drawable.Drawable(){
            @Override public void draw(android.graphics.Canvas canvas){
                android.graphics.Rect bounds=getBounds();
                canvas.drawRoundRect(bounds.left+1,bounds.top+1,bounds.right-1,bounds.bottom-1,px(20),px(20),paint);
                fill.setBounds(bounds);
                fill.draw(canvas);
            }
            @Override public int getOpacity(){return android.graphics.PixelFormat.TRANSLUCENT;}
            @Override public void setAlpha(int alpha){paint.setAlpha(alpha);fill.setAlpha(alpha);}
            @Override public void setColorFilter(android.graphics.ColorFilter filter){fill.setColorFilter(filter);}
        };
    }
}
