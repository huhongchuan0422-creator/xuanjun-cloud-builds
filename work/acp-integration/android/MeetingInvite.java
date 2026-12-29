package com.xuanjun.enterprise;

import android.app.*;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.view.*;
import android.widget.*;
import com.xuanjun.mobile.UiLanguage;
import java.util.*;
import org.json.*;

/** Uses the caller's authorized candidates. Callers keep meeting and chat permissions separate. */
final class MeetingInvite extends Dialog {
    private static final int INK=0xff142640, BUTTON_INK=0xff192e48, BORDER=0xffd4e0ee;
    private static final int INVITE_BLUE=0xff1356b5;
    private final Activity host;
    private final UiLanguage ui;
    private final float scale;
    interface Actions {
        default boolean isPreview(){return false;}
        void start(String room);
        void loadPeople(MeetingInvite view,String room);
        void invitePeople(MeetingInvite view,String room,String requestId,Set<String> selected,JSONArray candidates);
        default void addresses(MeetingInvite view,List<String> emails){
            view.problem("仅可从本对话已授权的专家名单中选择。");
        }
    }
    private final Actions controller;
    private final String chat;
    private final Runnable home,settings;
    private final EnterpriseDisplayState.Invite draft=new EnterpriseDisplayState.Invite();
    private Set<String> selected=draft.selection(false);
    private final Map<Set<String>,String> requestIds=new HashMap<>();
    private boolean picking,external,sending,membership;
    private final List<EditText> addresses=new ArrayList<>();
    private final List<TextView> removeActions=new ArrayList<>();
    private LinearLayout fields;
    private LinearLayout body,people;
    private final LinearLayout header,dock;
    private final View headerRule,dockRule;
    private TextView heading,history,status,internalTab,externalTab,confirm;
    private JSONArray candidates;

    MeetingInvite(Activity host,UiLanguage ui,Actions controller,String chat,Runnable home,Runnable settings,Runnable drawer){
        super(host,android.R.style.Theme_Material_Light_NoActionBar);
        this.host=host;this.ui=ui;this.controller=controller;this.chat=chat;this.home=home;this.settings=settings;
        android.util.DisplayMetrics metrics=host.getResources().getDisplayMetrics();
        scale=Math.max(.9f,Math.min(1f,metrics.widthPixels/(390f*metrics.density)));
        setCanceledOnTouchOutside(false);
        LinearLayout root=column();root.setBackgroundColor(Color.WHITE);
        if(android.os.Build.VERSION.SDK_INT>=35){
            root.setOnApplyWindowInsetsListener((v,insets)->{
                android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
                v.setPadding(safe.left,safe.top,safe.right,safe.bottom);return insets;
            });
        }
        header=row();header.setPadding(dp(15),0,dp(15),0);
        TextView menu=action("",v->navigate(drawer)),back=action("",v->onBackPressed());
        menu.setTypeface(Typeface.createFromAsset(host.getAssets(),"enterprise-icons.ttf"));menu.setText("\uf479");
        back.setTypeface(menu.getTypeface());back.setText("\uf12f");
        menu.setContentDescription(ui.copy("打开导航"));back.setContentDescription(ui.copy("返回"));
        for(TextView key:new TextView[]{menu,back}){
            key.setTextColor(INK);key.setBackground(bg(0xfff4f8fd,0,25));key.setTextSize((key==menu?25:22)*scale);key.setPadding(0,dp(4),0,0);
            header.addView(key,dp(40),dp(46));
        }
        heading=text("会议通话",17,true);heading.setGravity(Gravity.CENTER);EnterprisePages.pageHeading(heading);
        heading.setPadding(0,0,dp(54),0);
        header.addView(heading,new LinearLayout.LayoutParams(0,-2,1));
        root.addView(header,-1,dp(65));headerRule=divider(root,EnterprisePages.HEADER_RULE);
        ScrollView scroll=new ScrollView(host){
            @Override protected int computeScrollDeltaToGetChildRectOnScreen(android.graphics.Rect rect){
                // Keep the email focus outline inside the viewport during IME resize.
                if(findFocus() instanceof EditText){
                    rect=new android.graphics.Rect(rect);
                    rect.inset(0,-dp(5));
                }
                return super.computeScrollDeltaToGetChildRectOnScreen(rect);
            }
        };
        scroll.setVerticalScrollBarEnabled(false);body=column();
        body.setPadding(dp(16),dp(19),dp(16),dp(18));
        scroll.addView(body);root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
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
        setContentView(root);getWindow().setLayout(-1,-1);meeting();
    }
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
    private TextView action(String key,View.OnClickListener listener){
        TextView t=text(key,16,false);t.setTextColor(BUTTON_INK);t.setGravity(Gravity.CENTER);t.setPadding(dp(13),0,dp(13),0);
        t.setMinHeight(dp(44));t.setBackground(bg(Color.WHITE,BORDER,8));
        t.setOnClickListener(v->{if(!sending)listener.onClick(v);});return t;
    }
    private void place(LinearLayout parent,View child,int space){
        LinearLayout.LayoutParams param=new LinearLayout.LayoutParams(-1,-2);
        param.topMargin=dp(space);parent.addView(child,param);
    }
    private void navigate(Runnable next){dismiss();if(next!=null)next.run();}
    @Override public void onBackPressed(){
        if(sending)return;
        if(picking&&!membership)meeting();else dismiss();
    }
    private void meeting(){
        picking=false;fitFrame();body.removeAllViews();ui.text(heading,"会议通话");
        body.setPadding(dp(16),dp(19),dp(16),dp(18));
        LinearLayout card=column();card.setBackground(bg(Color.WHITE,0xffe1e9f3,16));card.setPadding(dp(17),dp(16),dp(17),dp(17));card.setElevation(dp(1));
        LinearLayout line=row();line.setMinimumHeight(dp(25));
        TextView topic=text("企业讨论",16,true);EnterprisePages.homeWeight(topic,700,.009f);
        line.addView(topic,new LinearLayout.LayoutParams(0,-2,1));
        TextView state=text("会议未开始",16,false);line.addView(state);card.addView(line);
        place(card,action("邀请通话",v->choose()),10);
        boolean preview=controller.isPreview();
        TextView all=preview?action("开始预览通话",v->ui.text(state,"会议通话预览中")):
            action("开始通话",v->ui.dialog(host).titleKey("语音讨论")
            .messageKey("将呼叫本对话内全部成员。").negativeKey("取消",null)
            .positiveKey("开始通话",(d,i)->{if(isShowing()){dismiss();controller.start(chat);}}).show());
        all.setTextColor(Color.WHITE);all.setBackground(bg(INVITE_BLUE,0,8));place(card,all,9);
        TextView end=action("结束通话",v->{if(preview)ui.text(state,"会议已结束");});
        end.setEnabled(preview);place(card,end,9);place(body,card,7);
    }
    void chooseMembers(){membership=true;choose();}
    void choose(){
        body.removeAllViews();picking=true;external=false;candidates=null;
        fitFrame();
        int side=dp(compactCallPicker()?11:16);
        int top=callPicker()?dp(compactCallPicker()?80:85)-dp(65)-dp(1):dp(19);
        body.setPadding(side,top,side,dp(18));
        draft.clear();fields=null;addresses.clear();removeActions.clear();requestIds.clear();
        ui.text(heading,membership?"邀请成员":"邀请通话");
        LinearLayout tabs=row();internalTab=action("本企业成员",v->switchTab(false));externalTab=action("外部专家",v->switchTab(true));
        if(callPicker()){
            internalTab.setMinWidth(dp(106));
            externalTab.setMinWidth(dp(90));
        }
        tabs.addView(internalTab);tabs.addView(new Space(host),dp(6),1);tabs.addView(externalTab);body.addView(tabs);
        people=column();place(body,people,8);
        confirm=action("邀请通话",v->submit());
        android.graphics.drawable.StateListDrawable inviteButton=new android.graphics.drawable.StateListDrawable();
        inviteButton.addState(new int[]{android.R.attr.state_enabled},bg(INVITE_BLUE,0,9));
        inviteButton.addState(new int[]{},bg(0xff719ad3,0,9));
        confirm.setBackground(inviteButton);confirm.setTextColor(Color.WHITE);confirm.getPaint().setFakeBoldText(true);place(body,confirm,10);
        body.addView(new Space(host),-1,dp(10));
        status=text("正在连接…",16,false);status.setMinHeight(dp(25));place(body,status,0);
        TextView caption=text("邀请历史",15,true);EnterprisePages.homeWeight(caption,700,.009f);caption.setMinHeight(dp(23));
        place(body,caption,0);history=text("正在连接…",16,false);history.setMinHeight(dp(25));place(body,history,0);
        switchTab(false);controller.loadPeople(this,chat);
    }
    private void switchTab(boolean other){
        external=other;selected=draft.selection(other);people.removeAllViews();
        for(TextView tab:new TextView[]{internalTab,externalTab}){
            boolean active=(tab==externalTab)==external;
            tab.setBackground(bg(active?INVITE_BLUE:Color.WHITE,active?0:BORDER,9));tab.setTextColor(active?Color.WHITE:BUTTON_INK);tab.setSelected(active);
        }
        ui.text(confirm,other?"发送邀请":membership?"加入对话":"邀请通话");update();
        LinearLayout.LayoutParams confirmLayout=(LinearLayout.LayoutParams)confirm.getLayoutParams();
        confirmLayout.topMargin=dp(other?17:10);
        confirm.setLayoutParams(confirmLayout);
        if(candidates==null)return;
        status.setVisibility(View.GONE);
        if(other){
            if(fields==null){fields=column();addressRow(0,false);}
            people.addView(fields);
            for(EditText address:addresses)address.setEnabled(true);
            validateFields();
        }
        for(int i=0;i<candidates.length();i++){
            JSONObject person=candidates.optJSONObject(i);
            if(person==null||!(external?"expert":"member").equals(person.optString("kind")))continue;
            String id=person.optString("id",""),name=person.optString("name","").trim();
            if(id.isEmpty()||name.isEmpty())continue;
            String nick=person.optString("nickname","").trim(),masked=person.optString("maskedEmail","");
            LinearLayout row=row(),details=column();row.setPadding(dp(2),0,dp(2),0);
            TextView display=text("",16,false);display.setTextColor(BUTTON_INK);display.setMinHeight(dp(24));display.setGravity(Gravity.CENTER_VERTICAL);
            String full=person.optString("fullname","").trim();
            display.setText(external?name:(nick.isEmpty()?"—":nick)+" · "+(full.isEmpty()?name:full));details.addView(display);
            if(masked.contains("*")||masked.contains("•")){
                TextView hint=text("",13,false);hint.setTextColor(BUTTON_INK);hint.setText(masked);
                hint.setTextSize(13.33f*scale);hint.setLetterSpacing(.075f);
                hint.setMinHeight(dp(24));hint.setGravity(Gravity.CENTER_VERTICAL);details.addView(hint);
            }
            row.addView(details,new LinearLayout.LayoutParams(0,-2,1));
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
            row.setOnClickListener(v->check.toggle());row.setMinimumHeight(dp(68));people.addView(row);divider(people,0xffe8edf4);
        }
        if(people.getChildCount()==0)place(people,text("暂无可邀请员工。",15,false),10);
    }
    private void addressRow(int index,boolean focus){
        LinearLayout line=row();
        EditText email=new EditText(host);email.setSingleLine(true);email.setTextSize(16*scale);
        email.setInputType(android.text.InputType.TYPE_CLASS_TEXT|android.text.InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
        email.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);email.setSaveEnabled(false);
        ui.hint(email,"对方绑定邮箱");email.setTextColor(INK);email.setPadding(dp(10),0,dp(10),0);
        email.setBackground(bg(Color.WHITE,0xffd4e0ee,12));
        email.setHintTextColor(0xff757575);
        // The plain LinearLayout otherwise skips drawing the email focus overlay.
        body.setWillNotDraw(false);
        com.xuanjun.mobile.InviteFocusRing.bind(body,email,0xff1356b5,dp(2),dp(2),dp(12));
        line.addView(email,new LinearLayout.LayoutParams(0,dp(46),1));
        TextView plus=action("＋",v->addressRow(addresses.indexOf(email)+1,true));
        TextView minus=action("−",v->{
            if(addresses.size()==1)return;
            int at=addresses.indexOf(email);if(at<0)return;
            addresses.remove(at);removeActions.remove(at);fields.removeView(line);validateFields();
        });
        plus.setContentDescription(ui.copy("添加邮箱输入框"));minus.setContentDescription(ui.copy("移除邮箱输入框"));
        for(TextView key:new TextView[]{plus,minus}){
            key.setBackground(bg(Color.WHITE,0xffd4e0ee,9));
            key.setTextColor(0xff142640);
            key.setPadding(0,0,0,0);key.setTextSize(20*scale);
            LinearLayout.LayoutParams pos=new LinearLayout.LayoutParams(dp(44),dp(46));pos.setMarginStart(dp(5));line.addView(key,pos);
        }
        LinearLayout.LayoutParams pos=new LinearLayout.LayoutParams(-1,-2);pos.topMargin=dp(7);
        addresses.add(index,email);removeActions.add(index,minus);fields.addView(line,index,pos);
        email.addTextChangedListener(new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(android.text.Editable text){validateFields();}
        });
        validateFields();
        if(focus)email.requestFocus();
    }
    private List<String> emailValues(){
        List<String> result=new ArrayList<>();
        for(EditText address:addresses)result.add(address.getText().toString().trim().toLowerCase(Locale.ROOT));
        return result;
    }
    private void validateFields(){
        for(TextView minus:removeActions){minus.setEnabled(addresses.size()>1);minus.setAlpha(minus.isEnabled()?1f:.6f);}
        List<String> values=emailValues();
        if(EnterpriseDisplayState.Invite.duplicate(values))problem("邮箱重复，请核对。");
        else status.setVisibility(View.GONE);
        update();
    }
    void problem(String message){
        status.setVisibility(View.VISIBLE);ui.text(status,message);
    }
    void setHistoryText(String message){history.setText(message);}
    void reviewSelection(String message){
        sending=false;
        for(int i=0;i<people.getChildCount();i++)if(people.getChildAt(i) instanceof LinearLayout){
            LinearLayout item=(LinearLayout)people.getChildAt(i);
            if(item!=fields){item.setEnabled(true);item.getChildAt(1).setEnabled(true);}
        }
        update();problem(message);
    }
    void render(String action,JSONArray items){
        if(!picking)return;
        if("call_candidates".equals(action)){
            if(items==null){ui.text(status,"无法读取本对话的邀请名单，请返回后重试。");return;}
            candidates=items;status.setText("");status.setVisibility(View.GONE);switchTab(external);return;
        }
        if(items==null){ui.text(history,"邀请历史暂不可用。");return;}
        StringBuilder lines=new StringBuilder();
        for(int i=0;i<items.length();i++){
            JSONObject entry=items.optJSONObject(i);
            if(entry==null||!chat.equals(entry.optString("chat")))continue;
            JSONArray peers=entry.optJSONArray("participants");if(peers==null)continue;
            for(int k=0;k<peers.length();k++){
                JSONObject p=peers.optJSONObject(k);
                if(p==null||entry.optString("caller").equals(p.optString("id")))continue;
                String name=p.optString("name","");if(name.isEmpty())continue;
                if(lines.length()>0)lines.append('\n');
                lines.append(name).append(" · ").append(ui.copy(state(p.optString("state"))));
            }
        }
        if(lines.length()==0)ui.text(history,"暂无邀请记录");else history.setText(lines);
    }
    private String state(String state){
        switch(state){
            case "ringing":return "等待接听";case "joined":return "已加入";
            case "left":return "已离开";case "declined":return "已拒绝";case "missed":return "未接听";default:return "状态待核";
        }
    }
    private void update(){
        boolean ok=candidates!=null&&draft.ready(external,emailValues(),s->android.util.Patterns.EMAIL_ADDRESS.matcher(s).matches());
        confirm.setEnabled(!sending&&ok);
    }
    private void submit(){
        if(candidates==null||sending||!confirm.isEnabled())return;
        if(selected.isEmpty()){if(external)controller.addresses(this,emailValues());return;}
        sending=true;update();status.setVisibility(View.VISIBLE);ui.text(status,"正在连接…");
        for(int i=0;i<people.getChildCount();i++)if(people.getChildAt(i) instanceof LinearLayout){
            LinearLayout item=(LinearLayout)people.getChildAt(i);
            if(item==fields){for(EditText email:addresses)email.setEnabled(false);continue;}
            item.setEnabled(false);item.getChildAt(1).setEnabled(false);
        }
        String key=requestIds.computeIfAbsent(new HashSet<>(selected),set->UUID.randomUUID().toString());
        controller.invitePeople(this,chat,key,selected,candidates);
    }
    void failed(){
        sending=false;switchTab(external);problem("邀请未确认，请核对成员权限或返回后重试。");
    }
}
