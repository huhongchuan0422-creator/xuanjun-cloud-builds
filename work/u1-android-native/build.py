"""Offline U1 native QA derivative. Reuse the original SDK build and resources without editing either host."""
import hashlib, json, os, re, shutil, struct, subprocess, sys, tempfile
import zipfile
from pathlib import Path
from xml.etree import ElementTree

ROOT=Path(__file__).resolve().parent
BASE=ROOT.parent/'mobile-shell-1219-next'
NATIVE='NativeWorkspaceActivity.java'
PAGES='WorkspacePages.java'
COMPONENTS={
    'files':['CustomerFiles.java'],
    'transport':['CustomerTransport.java','CustomerFrames.java'],
    'settings':['CustomerSettings.java'],
    'payload':['CustomerPayload.java'],
}

def replace(text,old,new):
    if text.count(old)!=1:raise ValueError('unexpected native host: '+old[:80])
    return text.replace(old,new)

def section(text,first,last,new=''):
    start=text.index(first)
    return text[:start]+new+text[text.index(last,start):]

def pack_art_xml():
    artwork=ROOT.parent.parent/'shared-modules/xj3/windows/pack-art.json'
    parts=json.loads(artwork.read_text('utf8'))
    vector=ElementTree.Element('vector',{'xmlns:android':'http://schemas.android.com/apk/res/android',
        'android:width':'24dp','android:height':'24dp','android:viewportWidth':'77',
        'android:viewportHeight':'77'})
    for color,geometry in parts:
        ElementTree.SubElement(vector,'path',{'android:fillColor':color,'android:pathData':geometry})
    return ElementTree.tostring(vector,encoding='unicode')

def activity():
    s=(BASE/NATIVE).read_text('utf8')
    s=replace(s,'ui=new UiLanguage(this);','ui=new UiLanguage(this);getWindow().getDecorView().setLayoutDirection(ui.direction());')
    s=replace(s,'ui.update(config);','ui.update(config);getWindow().getDecorView().setLayoutDirection(ui.direction());')
    s=replace(s,'import com.xuanjun.assist.FreefallCapture;\n','')
    s=replace(s,'    private ScreenDialog screenDialog;\n','')
    s=section(s,'    private void closeScreen(){','    private int dp(int value)')
    s=section(s,'        public Runnable bindScreen(','        public WalletViewData walletData()')
    s=s.replace('closeScreen();','')
    s=replace(s,'        if(screenDialog!=null&&screenDialog.session!=null)screenDialog.end("已离开前台，看屏已停止。");\n','')
    s=replace(s,'        if(screenDialog!=null)screenDialog.result(request,result,data);\n','')
    s=section(s,'        if("com.xuanjun.customer.nativeqa"','        login();')
    s=replace(s,'if(getPackageName().equals("com.xuanjun.customer.review"))','if(getPackageName().equals("com.xuanjun.u1.nativeqa"))')
    s=replace(s,'ClientUpdates.attach(this,()->busy||getCurrentFocus() instanceof EditText||',
              'ClientUpdates.attach(this,()->busy||(pages!=null&&pages.blocksUpdate())||getCurrentFocus() instanceof EditText||')
    s=replace(s,'||\n                (screenDialog!=null&&screenDialog.session!=null));',');')
    s=replace(s,'super.onStart();started=true;}','''super.onStart();started=true;
        boolean fromWorkspacePermission=returningFromWorkspacePermission;
        returningFromWorkspacePermission=false;
        if(pages!=null&&pages.ipPicking())return;
        if(pages!=null&&pages.pickerOpen()){pages.finishPicker();return;}
        if(fromWorkspacePermission)return;
        if(account!=null&&nativeSession==null){restoreNativePage();return;}
        if(recoveryOpen||busy)return;
        resumeNativeSession();
    }
    private void restoreNativePage(){
        if(pages!=null&&(pages.active("company")||pages.active("company-chat")))pages.open("company");
        else if(pages!=null&&pages.active("home"))pages.open("home");
        else if(pages!=null&&(pages.active("messages")||pages.active("meeting")||pages.active("meeting-invite")))pages.open("messages");
        else if(pages!=null&&pages.active("chat"))pages.open("chat");
    }''')
    s=replace(s,'        started=false;','        started=false;\n        returningFromWorkspacePermission=workspacePermissionPending;\n        resumingNativeSession=false;\n        if(pages!=null)pages.hideCompany();')
    s=replace(s,'        leaveView();\n        if(signingOut)login();',
              '        if(signingOut||pages==null||(!pages.toolPicker.open()&&!pages.ipPicking()))leaveView();\n        if(signingOut)login();')
    s=replace(s,'    @Override protected void onDestroy(){leaveView();',
              '    @Override protected void onDestroy(){if(pages!=null)pages.toolPicker.clear();leaveView();')
    s=replace(s,'        generation++;','        if(pages!=null)pages.closeMeeting();\n        generation++;')
    s=replace(s,'    @Override protected void onStop(){','    @Override protected void onPause(){if(pages!=null)pages.pauseChatDictation();super.onPause();}\n    @Override protected void onStop(){')
    s=replace(s,'        super.onStop();','        if(pages!=null)pages.stopChatDictation();\n        PersonalDrafts.onStop();\n        super.onStop();')
    s=replace(s,'    private void login(){','''    private void login(){
        if(account!=null||signingOut)NativeSessionStore.clear(this);
        showLogin();
    }
    private void showLogin(){
        nativeSession=null;''')
    s=replace(s,'            signingOut=true;\n            request(scope->http(scope,"logout",new JSONObject()),result->login());',
              '''            NativeSessionStore.clear(NativeWorkspaceActivity.this);
            nativeSession=null;
            signingOut=true;
            request(scope->http(scope,"logout",new JSONObject()),result->login());''')
    s=replace(s,'        CookieManager loginJar;','''        CookieManager loginJar,resumeJar;
        String resumeProof;
        NativeSessionStore.State verifiedSession,interactionResume;''')
    s=replace(s,'            return ticket==generation&&java.util.Objects.equals(member,account)&&java.util.Objects.equals(csrf,proof);',
              '''            if(interactionResume!=null)return interactionResume==nativeSession&&started;
            return ticket==generation&&java.util.Objects.equals(member,account)&&java.util.Objects.equals(csrf,proof);''')
    s=replace(s,'        scope.nextProof=data.getString("csrf");scope.nextMember=uid;',
              '''        scope.nextProof=data.getString("csrf");scope.nextMember=uid;
        scope.verifiedSession=nativeSessionFrom(data,scope.loginJar,uid,true);''')
    s=replace(s,'                        cookies=scope.loginJar;proof=scope.nextProof;account=scope.nextMember;',
              '''                        cookies=scope.loginJar;proof=scope.nextProof;account=scope.nextMember;
                        saveNativeSession(scope.verifiedSession);''')
    s=replace(s,'        CookieManager cookies=scope.loginJar!=null?scope.loginJar:scope.jar;\n        String proof=scope.loginJar!=null?null:scope.csrf,account=scope.member;',
              '''        boolean resuming="session_resume".equals(action);
        CookieManager cookies=scope.resumeJar!=null?scope.resumeJar:scope.loginJar!=null?scope.loginJar:scope.jar;
        String proof=resuming?scope.resumeProof:scope.loginJar!=null?null:scope.csrf,account=scope.member;''')
    s=replace(s,'            c.setUseCaches(false);','''            if("login".equals(action)||resuming)c.setRequestProperty("X-XJ-Client-Session","native-v1");
            c.setUseCaches(false);''')
    s=replace(s,'            if(status!=200)throw new IOException("Unexpected account response");',
              '''            if(resuming&&status==404)throw new NativeResumeUnavailable();
            if(status!=200)throw new IOException("Unexpected account response");''')
    s=replace(s,'    private JSONObject authenticate(RequestScope scope,String email,String password) throws Exception{',
              (ROOT/'SessionActivity.java.inc').read_text('utf8')+
              '\n    private JSONObject authenticate(RequestScope scope,String email,String password) throws Exception{')
    s=replace(s,'        Button forgot=authButton("忘记密码？",',
              '''        LoginOptions options=new LoginOptions(card,email,password,eye);
        Button forgot=authButton("忘记密码？",''')
    s=section(s,'        Button login=authButton("登录",true,()->{','        login.setBackground(rounded(',
              '''        Button login=authButton("登录",true,()->options.signIn(email,password));
''')
    s=replace(s,'        card.addView(legal);','''        card.addView(legal);
        Button help=authButton("紧急求助",false,this::loginAssistance);
        loginLink(help);
        LinearLayout.LayoutParams helpSlot=box(-2,unit(44),0);
        helpSlot.gravity=Gravity.END;
        card.addView(help,helpSlot);''')
    s=replace(s,'        card.addView(complete,box(-1,unit(44),10));','''        card.addView(complete,box(-1,unit(44),10));
        if(!register){
            Button back=authButton(pages==null?"返回登录":"返回账号设置",false,this::onBackPressed);
            card.addView(back,box(-1,unit(44),6));
        }''')
    s=replace(s,'                else{login();ui.text(feedback,register?"邮箱已验证，请登录。":"密码已重置，请登录。");}',
              '''                else if(register){login();ui.text(feedback,"邮箱已验证，请登录。");}
                else resetCompleted();''')
    s=replace(s,'                if(!register)return http(scope,"reset",body);',
              '''                if(!register){
                    JSONObject reset=http(scope,"reset",body);
                    NativeSessionStore.clear(this);
                    try{
                        if(mail.equalsIgnoreCase(NativeSessionStore.savedAddress(this)))
                            NativeSessionStore.forgetLogin(this);
                    }catch(Exception ignored){/* An unavailable keystore must not turn a completed reset into a retry. */}
                    return reset;
                }''')
    s=replace(s,'        if(request==2461){','''        if(request==2464){
            if(pages!=null)pages.toolPicker.returned(result==RESULT_OK?data:null,started);
            return;
        }
        if(request==2463){
            if(pages!=null)pages.iconPickerResult(result==RESULT_OK?data:null);
            return;
        }
        if(request==2462){
            if(pages!=null)pages.pickerResult(result==RESULT_OK?data:null);
            return;
        }
        if(request==2461){''')
    s=replace(s,'        super.onActivityResult(request,result,data);',
              '        super.onActivityResult(request,result,data);\n        if(pages!=null&&pages.ipFileResult(request,result,data))return;')
    s=replace(s,'    @Override protected void onActivityResult(','''    @Override public void onRequestPermissionsResult(int request,String[] permissions,int[] results){
        super.onRequestPermissionsResult(request,permissions,results);
        if(request==workspacePermissionRequest)workspacePermissionPending=false;
        if(pages!=null){pages.meetingPermission(request,results);pages.chatDictationPermission(request,results);}
    }
    @Override protected void onActivityResult(''')
    start='        public void personalChat('
    end=s.index('\n        }',s.index(start))+len('\n        }')
    s=s[:s.index(start)]+(ROOT/'AccountHost.java.inc').read_text('utf8')+s[end:]
    s=replace(s,'            pages.open("home");','            pages.open(pages.startupPage());')
    s=replace(s,'if(action.equals("wallet_order")||action.equals("native_conversation"))',
              'if(action.equals("wallet_order")||action.equals("personal_pro"))')
    s=replace(s,'                c.setRequestProperty("X-Desktop-Account",account);\n                if(action.equals("native_conversation"))c.setReadTimeout(65000);',
              '''                String owner=action.equals("personal_pro")?java.net.URLEncoder.encode(account,"UTF-8")
                    .replace("+","%20").replace("*","%2A").replace("%7E","~"):account;
                c.setRequestProperty("X-Desktop-Account",owner);''')
    s=replace(s,'            if(status!=200)throw new IOException("Unexpected account response");',
              '''            if(status!=200&&action.equals("enterprise_identity")){
                boolean duplicate=false;
                if(status==409&&input!=null&&"enterprise_create_self".equals(input.opt("action")))
                    duplicate=UnifiedMembership.duplicateName(input,c.getErrorStream());
                throw new EnterpriseIdentityResponse(status,duplicate);
            }
            if(status!=200)throw new IOException("Unexpected account response");''')
    s=replace(s,'        AccessDenied(String action){this.action=action;}',
              '''        final int status;
        AccessDenied(String action,int status){this.action=action;this.status=status;}''')
    s=replace(s,'if(!catalog && (status==401||status==403))throw new AccessDenied(action);',
              'if(!catalog && (status==401||status==403))throw new AccessDenied(action,status);')
    s=replace(s,'    private JSONObject http(RequestScope scope,String action,JSONObject input)throws Exception{',
              '''    private static final class EnterpriseIdentityResponse extends IOException {
        final int status;
        final boolean duplicate;
        EnterpriseIdentityResponse(int status,boolean duplicate){this.status=status;this.duplicate=duplicate;}
    }
    private JSONObject http(RequestScope scope,String action,JSONObject input)throws Exception{''')
    return s

def pages():
    s=(BASE/PAGES).read_text('utf8')
    s=replace(s,'drafts.getOrDefault("language","简体中文")','host.uiLanguage().languageName()')
    s=replace(s,'case "language":settingsForm(id,"界面语言",new String[]{"简体中文","繁體中文","English"},"保存语言");break;',
              'case "language":interfaceLanguage();break;')
    s=replace(s,'        main.addView(footer);','''        main.addView(footer);
        LinearLayout version=line();
        version.setGravity(Gravity.CENTER);
        TextView title=text("当前版本",13,0xff536986,false);
        host.uiLanguage().text(title,"当前版本");
        version.addView(title);
        TextView value=text("",13,0xff536986,false);
        value.setTextDirection(View.TEXT_DIRECTION_LTR);
        try{
            android.content.pm.PackageInfo info=a.getPackageManager().getPackageInfo(a.getPackageName(),0);
            long code=android.os.Build.VERSION.SDK_INT>=28?info.getLongVersionCode():info.versionCode;
            String name=info.versionName==null?"":info.versionName.trim();
            host.uiLanguage().rawText(value,name.isEmpty()?Long.toString(code):name+" ("+code+")");
        }catch(android.content.pm.PackageManager.NameNotFoundException|RuntimeException unavailable){
            host.uiLanguage().text(value,"未获取");
        }
        LinearLayout.LayoutParams versionSlot=lp(-2,-2,0);
        versionSlot.setMarginStart(dp(6));
        version.addView(value,versionSlot);
        main.addView(version,lp(-1,-2,6));''')
    s=section(s,'        default Runnable bindScreen(','        default void personalChat(')
    s=replace(s,'        reward();tileRow("我的项目"','        homeCompanyActions();tileRow("我的项目"')
    s=replace(s,'"我的项目","管理聊天记录","任务调度中心"','"我的项目","查看聊天记录","任务调度中心"')
    s=section(s,'        default void personalChat(','\n    }','''        UnifiedMembership selectedCompany();
        void releaseCompany();
        void suspendCompany();
        String companyAccessIssue();
        void changeAccountPassword(String current,String next,java.util.function.Consumer<String> failure);
        void companyInvitations(String action,String id,String org,
            java.util.function.Consumer<org.json.JSONObject> result,Runnable unavailable);
        void createEnterprise(String company,String request,
            java.util.function.BooleanSupplier visible,java.util.function.Consumer<String> submitted,Runnable duplicate,Runnable unavailable);
        void registerIp(UnifiedMembership member,com.xuanjun.enterprise.IpOrderBridge.Registration application,java.util.function.Consumer<String> done);
        void transferIpFile(UnifiedMembership member,org.json.JSONObject order,org.json.JSONObject entry,org.json.JSONObject original,
                       String kind,android.net.Uri uri,String digest,java.util.function.Consumer<String> done);
        void saveIpDelivery(UnifiedMembership member,org.json.JSONObject order,org.json.JSONObject entry,String receipt,android.net.Uri uri,java.util.function.Consumer<Boolean> done);
        void readIpCase(UnifiedMembership member,String service,String ref,String id,java.util.function.Consumer<org.json.JSONObject> done);
        void lookupIp(UnifiedMembership member,String ref,String query,java.util.function.Consumer<String> done);
        java.util.List<String> readIpImage(android.graphics.Bitmap image);
        void enterprise(String action,UnifiedMembership selected,
            java.util.function.Consumer<List<UnifiedMembership>> list,
            java.util.function.Consumer<org.json.JSONObject> rows,Runnable unavailable);
        void openApplication(UnifiedMembership member,String subject,
            java.util.function.Consumer<ApplicationWorkspace> loaded,Runnable unavailable);
        void personalBenefits(java.util.function.Consumer<org.json.JSONObject> loaded);
        void messageMemberships(java.util.function.Consumer<List<UnifiedMembership>> loaded,Runnable unavailable);
        void selectMessageCompany(UnifiedMembership selected,Runnable loaded,Runnable unavailable);
        void messageInbox(org.json.JSONArray cursor,java.util.function.Consumer<MessageInbox.Page> loaded,Runnable unavailable);
        void openMessageRoom(UnifiedMembership selected,MessageInbox.Link link,String revision,long after,
            java.util.function.Consumer<MessageInbox.Room> loaded,Runnable unavailable);
        java.util.function.BooleanSupplier personalGroupAuthority(MessageInbox.Link link,MessageInbox.Room room);
        NativeMeetingSignaling meetingRoom(MessageInbox.Link link,MessageInbox.Room room)throws java.io.IOException;
        String previousCompany();
        void rememberCompany(String org);
        String personalAccount();
        void readAppColors(java.util.function.Consumer<java.util.Set<String>> loaded,Runnable unavailable);
        void appColorOrder(String color,String reference,String version,boolean pay,
            java.util.function.Consumer<org.json.JSONObject> complete);
        void appearanceQuote(String kind,List<String> targets,java.util.function.Consumer<Boolean> complete);
        com.xuanjun.mobile.UiLanguage uiLanguage();
        void personalProState(java.util.function.Consumer<org.json.JSONObject> loaded,Runnable unavailable);
        void inviteCompanyDiscussion(UnifiedMembership member,String request,String email,
            java.util.function.BooleanSupplier open,java.util.function.Consumer<String> complete);
        void invitePersonalDiscussion(String localId,String email,java.util.function.BooleanSupplier current,
                                      java.util.function.Consumer<String> complete);
        void readPersonalDiscussions(String room,long after,java.util.function.BooleanSupplier visible,
                                     java.util.function.Consumer<org.json.JSONObject> loaded,Runnable unavailable);
        void sharePersonalDiscussion(String room,String text,String requestId,java.util.function.BooleanSupplier visible,
                                     Runnable acknowledged,Runnable unavailable);
        java.util.function.BooleanSupplier currentChat();
        java.util.function.Supplier<UnifiedMembership.PrivateAccess> privateAuthority(UnifiedMembership member,EmployeeRole employee,CompanyThread topic);
''')
    s=section(s,'    private void dock(){','    // Keep the approved',
              (ROOT/'WorkspacePages.java.inc').read_text('utf8')+'\n'+(ROOT/'WorkspaceGoals.java.inc').read_text('utf8')+'\n'+(ROOT/'WorkspaceMeeting.java.inc').read_text('utf8')+'\n'+(ROOT/'WorkspaceDictation.java.inc').read_text('utf8')+'\n')
    s=s.replace('a.requestPermissions(', '((NativeWorkspaceActivity)a).requestWorkspacePermissions(')
    s=section(s,'        case "meeting":','        case "meeting-invite":',
              '        case "meeting":meetingRoomPage();break;\n')
    s=replace(s,'        case "meeting-invite":case "chat-invite":',
              '        case "meeting-invite":meetingInvitePage();break;\n        case "chat-invite":')
    s=section(s,'    private void personalComposer(','    private void home(){')
    s=replace(s,'''        int pad=dp(parent==null?15:9);top.setPadding(pad,0,parent==null?dp(17):pad,0);
        top.addView(circle(0xf479,"打开导航",this::drawer),lp(dp(46),dp(46),0));''','''        int pad=dp(parent==null?15:9);top.setPadding(pad,0,parent==null?dp(17):pad,0);
        if(sharedHeaderWithoutDrawer())top.addView(new View(a),lp(dp(46),dp(46),0));
        else top.addView(navigationControl(),lp(dp(46),dp(46),0));''')
    s=replace(s,'        root.addView(top,lp(-1,dp(65),0));','''        if("chat".equals(page))unifiedHeader(top);
        if("company-chat".equals(page)){
            top.removeAllViews();top.addView(navigationControl(),lp(dp(46),dp(46),0));
            top.addView(circle(0xf12f,"返回",this::back),lp(dp(46),dp(46),0));
            UnifiedMembership member=host.selectedCompany();
            boolean same=companyThread!=null&&companyThread.belongs(host.personalAccount(),member);
            if(same)heading.setText(member.company);
            else host.uiLanguage().text(heading,"企业会话");
            heading.setSingleLine(true);heading.setEllipsize(android.text.TextUtils.TruncateAt.END);
            heading.setContentDescription(heading.getText());
            tap(heading,heading.getText()+" · "+host.uiLanguage().copy("选择企业"),()->openWorkspaceArea("company"));
            top.addView(heading,weight(-1));
            top.addView(new View(a),lp(dp(46),dp(46),0));
        }else if("company".equals(page)){
            top.removeAllViews();top.addView(navigationControl(),lp(dp(46),dp(46),0));
            LinearLayout center=line();center.setGravity(Gravity.CENTER);
            companyLogo=new ImageView(a);companyLogo.setImageResource(R.drawable.xuanjun);
            companyLogo.setScaleType(ImageView.ScaleType.FIT_CENTER);
            center.addView(companyLogo,lp(dp(66),dp(42),0));
            heading.setPadding(dp(8),0,dp(8),0);center.addView(heading,lp(-2,-1,0));
            top.addView(center,weight(-1));companyShortcut=new FrameLayout(a);
            top.addView(companyShortcut,lp(dp(46),dp(46),0));companyHeader(null);
        }
        root.addView(top,lp(-1,dp(65),0));''')
    s=replace(s,'head.addView(close,lp(dp(44),dp(44),0));v.addView(head);',
              '''boolean enterprise=enterpriseDrawer();
        int drawerWidth=Math.min(dp(enterprise?365:328),(int)(a.getResources().getDisplayMetrics().widthPixels*(enterprise?.81f:.84f)));
        if(enterprise){
            GradientDrawable paper=bg(WHITE,0,0);
            float radius=dp(20);
            paper.setCornerRadii(new float[]{0,0,radius,radius,radius,radius,0,0});
            v.setBackground(paper);
            brand.setScaleType(ImageView.ScaleType.FIT_CENTER);
            brand.setLayoutParams(lp(dp(92),dp(32),0));
            head.addView(new View(a),weight(1));
            close.setBackground(bg(0xfff4f8fd,23,0));
            head.setPadding(dp(14),dp(12),dp(14),dp(12));
            head.addView(close,lp(dp(46),dp(46),0));
        }else head.addView(close,lp(dp(44),dp(44),0));
        v.addView(head);
        if(enterprise)v.addView(divider(),lp(-1,dp(1),0));
        addWorkspaceNavigationSwitch(v);''')
    s=replace(s,'        for(int i=0;i<route.length;i++){\n            String key=route[i],label=copy[i];','''        if(enterprise)list.setPadding(dp(16),dp(7),dp(16),dp(10));
        if(enterprise){
            java.util.LinkedHashMap<String,String> menu=companyNavigation();
            route=menu.keySet().toArray(new String[0]);
            copy=menu.values().toArray(new String[0]);
            glyph=new int[route.length];
            for(int n=0;n<route.length;n++)glyph[n]=companyGlyph(route[n],copy[n]);
        }
        for(int i=0;i<route.length;i++){
            String key=route[i],label=copy[i];''')
    s=replace(s,'            if(i==3||i==4||i==5||i==9)list.addView','''            String group=enterprise?companyGroup(key,i==0?"":route[i-1]):null;
            if(group!=null){
                list.addView(divider(0xffedf1f6),lp(-1,dp(1),15));
                TextView heading=text(group,16,INK,true);
                heading.setPadding(dp(12),dp(12),dp(12),dp(6));
                host.uiLanguage().text(heading,group);
                list.addView(heading,lp(-1,-2,0));
            }
            if(!enterprise&&(i==3||i==4||i==5||i==9))list.addView''')
    s=replace(s,'int color=key.equals(page)?BLUE:INK;',
              'int color=drawerRouteSelected(key)?BLUE:INK;')
    s=replace(s,'        v.addView(foot);d.setContentView(v);d.getWindow().setGravity(Gravity.START);',
              '''        if(!enterprise)list.setPadding(0,0,0,dp(14));
        sc.setClipChildren(true);sc.setClipToPadding(true);
        sc.setFillViewport(true);
        v.addView(divider(),lp(-1,dp(1),0));
        if(enterprise)foot.setPadding(dp(12),0,dp(12),0);
        v.addView(foot,lp(-1,dp(46),enterprise?10:4));
        v.setOnApplyWindowInsetsListener((view,insets)->{
            int edge=enterprise?0:dp(14);
            view.setPadding(edge,Math.max(enterprise?0:dp(20),insets.getSystemWindowInsetTop()),edge,
                Math.max(dp(enterprise?10:14),insets.getSystemWindowInsetBottom()));return insets;
        });
        d.setContentView(v);d.getWindow().setGravity(Gravity.START);''')
    s=replace(s,'d.getWindow().setLayout(Math.min(dp(328),(int)(a.getResources().getDisplayMetrics().widthPixels*.84f)),-1);d.show();',
              '''d.show();d.getWindow().setLayout(drawerWidth,-1);v.requestApplyInsets();
        if(enterprise)bindCompanyDrawer(d,sc,route,copy);''')
    s=replace(s,'tap(r,label,()->{d.dismiss();show(key);});list.addView(r,lp(-1,dp(48),3));',
              'tap(r,label,()->{d.dismiss();if(enterprise)openCompanyNavigation(key,label);else show(key);});list.addView(r,lp(-1,dp(48),3));')
    s=replace(s,'params.leftMargin=dp(8);foot.addView(option,params);continue;',
              '''if(enterprise){
                    if(key.equals("search"))foot.addView(new View(a),weight(1));
                    if(option instanceof TextView)((TextView)option).setTextSize(20*scale());
                }
                params.leftMargin=dp(enterprise?5:8);foot.addView(option,params);continue;''')
    s=replace(s,'TextView b=button("新建对话",true,()->{d.dismiss();newChat();show(key);});',
              '''if(enterprise){
                LinearLayout compose=line();compose.setGravity(Gravity.CENTER);
                compose.setPadding(dp(14),0,dp(14),0);compose.setBackground(bg(0xff1455b8,24,0));
                compose.addView(icon(0xf4ca,19,WHITE),lp(dp(20),dp(22),0));
                TextView caption=uiLabel("新建对话",16,WHITE,true);
                caption.setPadding(dp(4),0,0,0);
                caption.setMaxWidth(Math.max(dp(60),drawerWidth-dp(182)));
                compose.addView(caption);
                tap(compose,host.uiLanguage().copy("新建对话"),()->{d.dismiss();newDrawerConversation(true);});
                foot.addView(compose,lp(-2,dp(44),0));
                continue;
            }
            TextView b=button("新建对话",true,()->{d.dismiss();newDrawerConversation(false);});''')
    s=replace(s,'        case "chat":chat();break;','''        case "chat":unifiedChat();break;
        case "company":companyHome();break;
        case "company-chat":unifiedChat();break;
        case "my-benefits":personalBenefits();break;
        case "messages":unifiedMessages();break;''')
    s=section(s,'        case "change-password":','        case "sign-out":',
              '''        case "change-password":accountPasswordForm();break;
''')
    s=section(s,'        case "appearance":','        case "backup":',
              '''        case "appearance":personalAppearance();break;
        case "theme":personalPalette();break;
        case "nav-settings":personalStartupSettings();break;
''')
    s=section(s,'        case "backup":','        case "feedback":',
              '''        case "backup":pair(card("备份和恢复"),"生成备份",()->deliveryBackup(false),
            "从备份恢复",()->deliveryBackup(true));break;
''')
    s=replace(s,'    private View attachment(boolean restore){',
              (ROOT/'DeliveryBackupPages.java.inc').read_text('utf8')+'\n    private View attachment(boolean restore){')
    s=replace(s,'        link("查看无业务状态","empty-home");\n','')
    s=replace(s,'    private static final String[][] pages={','''    private static final String[][] pages={
        {"my-benefits","我的权益","chat"},
        {"company","企业",null},{"company-chat","企业私聊","company"},{"messages","消息",null},''')
    s=replace(s,'        if(!"completed-order".equals(id)','''        leaveCustomerChat();
        if(active("chat")&&!"chat".equals(id))conversations.rememberDraft();
        if("home".equals(id)||"company".equals(id)||"chat".equals(id)||"company-chat".equals(id))
            enterpriseNavigation=null;
        workspaceNavigationControl=null;
        if(!meetingPage(id))closeMeeting();
        if("company-chat".equals(id)&&(companyThread==null||!companyThread.belongs(host.personalAccount(),host.selectedCompany())))return open("company");
        if("company-chat".equals(id))recentCompanyChat=companyThread;
        else if(recentCompanyChat!=null&&!companyThreads.contains(recentCompanyChat))recentCompanyChat=null;
        if(!"company-chat".equals(id))companyThread=null;
        if(!"company".equals(id)&&!"company-chat".equals(id)&&!meetingPage(id))host.suspendCompany();
        if("home".equals(id)||"chat".equals(id)){host.rememberCompany(null);host.releaseCompany();}
        if("company".equals(id)&&!restoreCompany())host.rememberCompany("");
        if(!"completed-order".equals(id)''')
    s=replace(s,'    void clear(){','    void clear(){\n        clearIpOrder();toolPicker.clear();textToolGrants.clear();clearEnterpriseCreation();clearIconPicker();closeMeeting();enterpriseNavigation=null;pendingPicker=null;leaveCustomerChat();companyThreads.clear();companyThread=null;recentCompanyChat=null;host.releaseCompany();')
    s=replace(s,'    private void newChat(){','    private void newChat(){\n        conversations.rememberDraft();')
    s=replace(s,'        String target=visits.previous(parent);','''        if(active("meeting"))meetingBackToRoom();
        String target=visits.previous(parent);''')
    s=replace(s,'    private void group(String name){','    private TextView group(String name){')
    s=replace(s,'        main.addView(title,lp(-1,recordHeight(title,30),20));',
              '        main.addView(title,lp(-1,recordHeight(title,30),20));\n        return title;')
    # Translate UI keys at presentation only. Never translate user messages, names,
    # editable values, protocol identifiers or the backing values of selectors.
    s=replace(s,'heading=text(title,17,INK,true);heading.setGravity',
              'heading=uiLabel(title,17,INK,true);heading.setGravity')
    s=replace(s,'TextView v=text(label,16,primary?WHITE:SECONDARY_INK,primary);',
              'TextView v=uiLabel(label,16,primary?WHITE:SECONDARY_INK,primary);')
    s=replace(s,'tap(v,label,click);','tap(v,label,click);host.uiLanguage().description(v,label);')
    s=replace(s,'e.setHint(hint);','host.uiLanguage().hint(e,hint);')
    s=replace(s,'TextView title=text(name,17,INK,true);','TextView title=uiLabel(name,17,INK,true);')
    s=replace(s,'private void link(String label,String next){row(label,',
              'private void link(String label,String next){row(host.uiLanguage().copy(label),')
    s=replace(s,'TextView title=text(label,16,color,false);',
              '''boolean selected=enterprise&&color==BLUE;
            if(enterprise)r.setSelected(selected);
            TextView title=key.startsWith("application:")?text(label,16,color,selected):uiLabel(label,16,color,selected);''')
    s=replace(s,'tap(r,label,()->{d.dismiss();if(enterprise)',
              'tap(r,key.startsWith("application:")?label:host.uiLanguage().copy(label),()->{d.dismiss();if(enterprise)')
    s=replace(s,'tile.addView(text(title,small?16:17,INK,true),lp(-1,dp(26),0));',
              'tile.addView(uiLabel(title,small?16:17,INK,true),lp(-1,-2,0));')
    s=replace(s,'tap(tile,title,','tap(tile,host.uiLanguage().copy(title),')
    s=replace(s,'target.addView(text(title,16,INK,false),lp(-1,dp(25),gap));',
              'target.addView(uiLabel(title,16,INK,false),lp(-1,-2,gap));')
    s=replace(s,'TextView b=text(name,13,0xff1452a5,false);','TextView b=uiLabel(name,13,0xff1452a5,false);')
    s=replace(s,'tap(b,name,()->host.legal(key));','tap(b,host.uiLanguage().copy(name),()->host.legal(key));')
    s=replace(s,'top.addView(text(title,compact?16:17,INK,true)','top.addView(uiLabel(title,compact?16:17,INK,true)')
    s=replace(s,'tap(value,title,()->new android.app.AlertDialog.Builder(a)',
              'tap(value,host.uiLanguage().copy(title),()->new android.app.AlertDialog.Builder(a)')
    s=re.sub(r'(?<![\w.])text\(("([^"\\\n]*[\u3400-\u9fff][^"\\\n]*)"),',r'uiLabel(\1,',s)
    s=re.sub(r'(?<![\w.])(row|card|empty)\(("[^"\\\n]*[\u3400-\u9fff][^"\\\n]*")(?=,|\))',
             r'\1(host.uiLanguage().copy(\2)',s)
    s=re.sub(r'(?<![\w.])(heading|notice|status|submit|feedback)\.setText\(("[^"\\\n]*[\u3400-\u9fff][^"\\\n]*")\);',
             r'host.uiLanguage().text(\1,\2);',s)
    return s

def conversations():
    s=(BASE/'ConversationList.java').read_text('utf8')
    s=replace(s,'        boolean sending;','''        boolean sending,customerStream;
        UUID localId=UUID.randomUUID();
        String draftScope;
        long latestMessageMillis;
        String customerRevision,customerBinding,receipt="";
        String latestReceipt="";
        Set<String> asked=new HashSet<>();
        List<CustomerFiles.Item> documents=new ArrayList<>();
        private final Map<String,Entry> connectionStates=new HashMap<>();
        String unboundDraft(){
            Entry unbound=connectionStates.get("");
            return unbound==null?"":unbound.draft;
        }
        void clearUnboundDraft(){connectionStates.remove("");}
        Map<UUID,String> originals(Map<UUID,String> saved){
            Map<UUID,String> choices=new LinkedHashMap<>();
            String same=saved.getOrDefault(localId,unboundDraft());
            if(!same.isEmpty())choices.put(localId,same);
            choices.putAll(saved);
            return choices;
        }
        boolean canLoadOriginal(){
            return customerRevision!=null&&draft.isEmpty()&&documents.isEmpty()&&
                !deleted&&project.isEmpty()&&chatProject.isEmpty()&&chatScope.isEmpty();
        }
        void selectConnection(String binding,String revision){
            customerRevision=revision;
            if(Objects.equals(customerBinding,binding))return;
            if(customerBinding!=null){
                Entry previous=new Entry("");
                previous.copyConnectionState(this);
                connectionStates.put(customerBinding,previous);
            }
            Entry next=connectionStates.remove(binding);
            copyConnectionState(next==null?new Entry(""):next);
            customerBinding=binding;
        }
        private void copyConnectionState(Entry source){
            draft=source.draft;
            messages=source.messages;
            documents=source.documents;
            asked=source.asked;
            receipt=source.receipt;
            latestReceipt=source.latestReceipt;
            customerStream=source.customerStream;
        }
''')
    s=replace(s,'final List<String> messages=','List<String> messages=')
    s=replace(s,'if(include)output.add(e);','if(include&&visible(e))output.add(e);')
    s=replace(s,'case "删除":e.deleted=true;', 'case "删除":if(local!=null)local.remove(e.localId,writeFailed);e.deleted=true;')
    s=replace(s,'void enter(Entry item){if(all.contains(item)&&!item.deleted)active=item;}',
              'void enter(Entry item){if(all.contains(item)&&!item.deleted&&visible(item)){cold=false;active=item;}}')
    s=replace(s,'all.clear();start();','all.clear();local=null;writeFailed=()->{};start();')
    return replace(s,'    void start(){','''    static final class PendingText {
        final UUID request,chat;
        final String digest,question;
        PendingText(UUID request,UUID chat,String digest,String question){
            this.request=request;this.chat=chat;this.digest=digest;this.question=question;
        }
    }
    interface Drafts {
        String scope();
        UUID selected();
        Map<UUID,String> rows();
        Collection<PendingText> unresolved();
        void select(UUID id,Runnable failed);
        void edit(UUID id,String text,Runnable failed);
        void remove(UUID id,Runnable failed);
        boolean beforeSend(PendingText turn);
        void resolve(UUID request,boolean confirmedUnsent,Runnable failed);
    }
    Drafts local;
    private Runnable writeFailed=()->{};
    private boolean cold=true;
    private boolean visible(Entry e){
        return e.draftScope==null||local!=null&&e.draftScope.equals(local.scope());
    }
    private static String draftTitle(String text){
        String line=text.trim();
        if(line.isEmpty())return "本机草稿";
        return line.substring(0,line.offsetByCodePoints(0,Math.min(24,line.codePointCount(0,line.length()))));
    }
    boolean ordinary(Entry e){
        return !e.deleted&&e.project.isEmpty()&&e.chatProject.isEmpty()&&e.chatScope.isEmpty();
    }
    void useDrafts(Drafts store,Runnable unavailable){
        local=store;writeFailed=unavailable;
        if(store==null)return;
        if(cold&&ordinary(active)&&store.selected()!=null&&active.title.isEmpty()&&active.draft.isEmpty())
            active.localId=store.selected();
        cold=false;
        Set<UUID> known=new HashSet<>();
        for(Entry row:all)if(visible(row))known.add(row.localId);
        for(Map.Entry<UUID,String> item:store.rows().entrySet()){
            UUID id=item.getKey();
            if(id.equals(active.localId)){
                if(ordinary(active)&&active.draft.isEmpty()&&active.documents.isEmpty())active.draft=item.getValue();
                continue;
            }
            if(!known.add(id))continue;
            Entry row=new Entry(draftTitle(item.getValue()));
            row.localId=id;row.draftScope=store.scope();all.add(0,row);
        }
        StringBuilder held=new StringBuilder();
        for(PendingText item:store.unresolved()){
            if(item.chat.equals(active.localId)&&ordinary(active)){
                active.asked.add(item.digest);
                held.append("本机请求号 ").append(item.request).append("\\n").append(item.question).append("\\n\\n");
            }else if(known.add(item.chat)){
                Entry row=new Entry("待核 · "+draftTitle(item.question));
                row.localId=item.chat;row.draftScope=store.scope();all.add(0,row);
            }
        }
        if(held.length()>0){
            active.receipt="有请求待核，点此查看原文。请核对厂商记录。";
            active.latestReceipt=active.receipt+"\\n"+held;
        }
        if(ordinary(active))store.select(active.localId,writeFailed);
    }
    void keepText(Entry entry,boolean alreadyDispatched){
        if(local==null||!ordinary(entry))return;
        if(!entry.documents.isEmpty()||alreadyDispatched)
            local.remove(entry.localId,writeFailed);
        else local.edit(entry.localId,entry.draft,writeFailed);
    }
    List<Entry> inboxRows(){
        List<Entry> rows=new ArrayList<>();
        for(Entry entry:all)if(!entry.deleted&&!entry.archived&&visible(entry))rows.add(entry);
        return rows;
    }
    void rememberDraft(){
        if(all.contains(active)||active.draft.isEmpty())return;
        active.title=draftTitle(active.draft);
        if(local!=null&&ordinary(active))active.draftScope=local.scope();
        all.add(0,active);
    }
    void receive(String original,String answer){
        rememberDraft();
        active.messages.add(original);active.messages.add(answer);active.draft="";
        active.latestMessageMillis=System.currentTimeMillis();
    }
    void start(){
        cold=false;
        if(local!=null)local.select(null,writeFailed);
        ''')


WEBRTC_AAR = 'a7fce0bd117e52e7dcf5f89a8a706ff4b7c03fb54f496fb404a03f87b215e343'
WEBRTC_REVISION = '45da21b2e48019b9b7c4ef158e73aad7cfb7793e'
WEBRTC_LIBRARY = 'libjingle_peerconnection_so.so'


def meeting_dependency(stage):
    aar = os.environ.get('XJ_ANDROID_WEBRTC_AAR')
    notice_record = os.environ.get('XJ_ANDROID_WEBRTC_NOTICES')
    if not aar and not notice_record:
        (stage/'MeetingMediaBinding.java').write_text('''package com.xuanjun.customer.review;
final class MeetingMediaBinding {
    static NativeMeetingController.Media create(android.app.Activity host,
            java.util.function.BooleanSupplier authorized,NativeMeetingController.MediaEvents events){
        return null;
    }
}
''','utf8')
        return False
    if not aar or not notice_record:
        raise ValueError('Set the reviewed WebRTC AAR and matching notice record together')
    record_path = Path(notice_record).resolve(strict=True)
    record = json.loads(record_path.read_text('utf8'))
    notices = {'LICENSE.md', 'PATENTS', 'PUBLISHER-LICENSE'}
    if (set(record) != {'aarSha256','webrtcRevision','architecture','files'} or
        record.get('aarSha256') != WEBRTC_AAR or record.get('webrtcRevision') != WEBRTC_REVISION or
        record.get('architecture') != 'arm64-v8a' or set(record.get('files', {})) != notices):
        raise ValueError('WebRTC license record must match the reviewed Android ARM64 release')
    stage_media = stage/'meeting-webrtc'
    stage_media.mkdir()
    for name in sorted(notices):
        notice = (record_path.parent/name).read_bytes()
        if not notice.strip() or hashlib.sha256(notice).hexdigest() != record['files'][name]:
            raise ValueError('WebRTC notice does not match its reviewed digest: '+name)
        (stage_media/name).write_bytes(notice)
    (stage_media/'review.json').write_text(json.dumps(record,sort_keys=True),'utf8')
    with Path(aar).open('rb') as source:
        if hashlib.file_digest(source,'sha256').hexdigest() != WEBRTC_AAR:
            raise ValueError('WebRTC AAR does not match the reviewed Maven release')
        source.seek(0)
        with zipfile.ZipFile(source) as archive:
            library = archive.read('jni/arm64-v8a/'+WEBRTC_LIBRARY)
            (stage_media/'classes.jar').write_bytes(archive.read('classes.jar'))
    if library[:6] != b'\x7fELF\x02\x01' or struct.unpack_from('<H',library,18)[0] != 183:
        raise ValueError('Expected WebRTC ARM64 ELF')
    offset = struct.unpack_from('<Q',library,32)[0]
    size, count = struct.unpack_from('<HH',library,54)
    loads = [struct.unpack_from('<Q',library,i+48)[0]
             for i in range(offset,offset+size*count,size) if struct.unpack_from('<I',library,i)[0]==1]
    if not loads or min(loads) < 16384:
        raise ValueError('WebRTC load segments must be 16 KiB aligned')
    (stage_media/WEBRTC_LIBRARY).write_bytes(library)
    for name in ('AndroidNativeMeetingMedia.java','MeetingMediaBinding.java'):
        shutil.copyfile(ROOT/name,stage/name)
    manifest = stage/'AndroidManifest.xml'
    document = ElementTree.parse(manifest)
    namespace = 'http://schemas.android.com/apk/res/android'
    ElementTree.register_namespace('android',namespace)
    attribute = '{'+namespace+'}'
    root = document.getroot()
    position = list(root).index(root.find('application'))
    for name in ('CAMERA','MODIFY_AUDIO_SETTINGS'):
        root.insert(position,ElementTree.Element('uses-permission',{attribute+'name':'android.permission.'+name}))
        position += 1
    for name in ('camera',):
        root.insert(position,ElementTree.Element('uses-feature',
                    {attribute+'name':'android.hardware.'+name,attribute+'required':'false'}))
        position += 1
    root.find('application').set(attribute+'extractNativeLibs','false')
    root.find('application').set(attribute+'supportsRtl','true')
    document.write(manifest,encoding='utf-8')
    return True


def meeting_build_source(build_source):
    build_source = replace(build_source, "'-classpath',jar,'-d',classes,",
                           "'-classpath',str(jar)+os.pathsep+str(Path.cwd()/'meeting-webrtc/classes.jar'),'-d',classes,")
    build_source = replace(build_source, "'--output',d,*classes.rglob('*.class'))",
                           "'--output',d,*classes.rglob('*.class'),Path.cwd()/'meeting-webrtc/classes.jar')")
    build_source = replace(build_source, "z.write(d/'classes.dex','classes.dex')",
                           """z.write(d/'classes.dex','classes.dex')
        media=Path.cwd()/'meeting-webrtc'
        z.write(media/'libjingle_peerconnection_so.so','lib/arm64-v8a/libjingle_peerconnection_so.so',compress_type=zipfile.ZIP_STORED)
        for name in ('LICENSE.md','PATENTS','PUBLISHER-LICENSE','review.json'):
            z.write(media/name,'assets/licenses/webrtc/'+name)""")
    build_source = replace(build_source,"'zipalign','-f','4'","'zipalign','-f','-P','16','4'")
    build_source = replace(build_source,"'zipalign','-c','4'","'zipalign','-c','-P','16','4'")
    return replace(build_source,"        dex=z.read('classes.dex')", """        dex=z.read('classes.dex')
        assert b'Lorg/webrtc/PeerConnection;' in dex
        assert z.read('lib/arm64-v8a/libjingle_peerconnection_so.so')==(Path.cwd()/'meeting-webrtc/libjingle_peerconnection_so.so').read_bytes()
        for name in ('LICENSE.md','PATENTS','PUBLISHER-LICENSE','review.json'):
            assert z.read('assets/licenses/webrtc/'+name)==(Path.cwd()/'meeting-webrtc'/name).read_bytes()""")


def build():
    dist=ROOT/'dist'
    dist.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT,prefix='native-') as stage:
        tmp=Path(stage)
        for source in BASE.glob('*.java'):
            if source.name not in (NATIVE,PAGES,'MainActivity.java','ReviewActivity.java'):
                shutil.copyfile(source,tmp/source.name)
        local=['AndroidManifest.xml','UnifiedMembership.java','CustomerTurn.java','CompanyThread.java','DirectReceipt.java','EmployeeRole.java','MessageInbox.java','NativeMeetingSignaling.java','NativeSessionStore.java','ApplicationWorkspace.java']
        local.extend(['CustomerToolPicker.java','CustomerToolFrames.java'])
        local.append('PersonalDrafts.java')
        local.append('DeliveryBackup.java')
        for f in local:shutil.copyfile(ROOT/f,tmp/f)
        local.append('NativeMeetingController.java')
        shutil.copyfile(ROOT/'NativeMeetingController.java',tmp/'NativeMeetingController.java')
        meeting_media=meeting_dependency(tmp)
        for component,files in COMPONENTS.items():
            for f in files:shutil.copyfile(ROOT.parent/('u1-android-customer-'+component)/f,tmp/f)
        (tmp/NATIVE).write_text(activity(),'utf8')
        (tmp/PAGES).write_text(pages(),'utf8')
        (tmp/'ConversationList.java').write_text(conversations(),'utf8')
        (tmp/'unified_pack_art.xml').write_text(pack_art_xml(),'utf8')
        # Apply the same resources, catalog, javac, D8, align and binary checks as the native candidate.
        b=(BASE/'build.py').read_text('utf8')
        b=replace(b,'base = Path(__file__).resolve().parent\nos.chdir(base)',
                  'base = Path('+repr(str(BASE))+')\nos.chdir(Path(__file__).parent)')
        b=replace(b,'d=Path(path) if build_dir!=base else Path(path).relative_to(base)','d=Path(path).relative_to(Path.cwd())')
        b=section(b,"    s=Path('MainActivity.java')","    res=d/'res/drawable-nodpi'")
        b=replace(b,"    call('aapt2','compile','--dir',res.parent,'-o',resources)",
                  "    shutil.copyfile('unified_pack_art.xml',res/'unified_pack_art.xml')\n"
                  "    call('aapt2','compile','--dir',res.parent,'-o',resources)")
        ip_sources=['BusinessLink.java', 'BusinessOrder.java', 'IpOrderBridge.java', 'copyright/CopyrightFlow.java', 'trademark/TrademarkFlow.java']
        for ip in ip_sources:
            shutil.copyfile(ROOT.parent/'acp-integration/android/business-flows'/ip,tmp/Path(ip).name)
        extra=local[1:]+sum(COMPONENTS.values(),[])+['MeetingMediaBinding.java']+[Path(ip).name for ip in ip_sources]
        if meeting_media:
            extra.append('AndroidNativeMeetingMedia.java')
            b=meeting_build_source(b)
            import ip_ocr
            ip_ocr.stage(tmp)
            extra.append("DeviceOcr.java")
            b=ip_ocr.integrate(b,replace)
        b=replace(b,"'NativeWorkspaceActivity.java','WalletOrder.java'","'NativeWorkspaceActivity.java',*"+repr(extra)+",android_shared/'CenterApi.java','WalletOrder.java'")
        b=replace(b,"'FreefallFrames.java','FreefallCapture.java',",'')
        b=replace(b,"        z.write(android_shared/'Freefall-LICENSE.txt','assets/licenses/Freefall.txt')\n",'')
        b=replace(b,"assert b'com/xuanjun/assist/FreefallCapture' in dex","assert b'com/xuanjun/assist/FreefallCapture' not in dex")
        b=replace(b,"'Xuanjun-AI-{version}-native-{variant}-unsigned.apk'","'Xuanjun-U1-{version}-native-qa-unsigned.apk'")
        b=replace(b,"(base/f).read_bytes()","Path(f).read_bytes()")
        b=replace(b,"'AndroidManifest.xml','build.py']","'AndroidManifest.xml','build.py',*"+repr(extra)+"]")
        b=replace(b,"assert b'addJavascriptInterface' not in dex","""assert b'addJavascriptInterface' not in dex and b'android/webkit/WebView' not in dex
        assert b'enterprise_identity' in dex and b'UnifiedMembership' in dex
        assert b'enterprise_create_self' in dex
        assert b'native_conversation' not in dex""")
        (tmp/'build.py').write_text(b,'utf8')
        subprocess.run([sys.executable,'-B','build.py'],cwd=tmp,check=True,env=dict(os.environ,XJ_ANDROID_BUILD_DIR=stage))
        apk=next(tmp.glob('Xuanjun-U1-*.apk'))
        name=apk.name.split('-native-qa-')[0]
        with zipfile.ZipFile(tmp/(name+'-native-source.zip'),'w',compression=zipfile.ZIP_DEFLATED) as z:
            for f in ['build.py','AccountHost.java.inc','WorkspacePages.java.inc','WorkspaceGoals.java.inc','WorkspaceMeeting.java.inc','WorkspaceDictation.java.inc','SessionActivity.java.inc','DeliveryBackupPages.java.inc',*local]:
                z.write(ROOT/f,f)
            for ip in ip_sources:
                z.write(tmp/Path(ip).name,'business-flows/'+ip)
            z.write(ROOT/'ip_ocr.py','ip_ocr.py')
            if meeting_media:z.write(tmp/'DeviceOcr.java','generated/DeviceOcr.java')
            for f in ('MeetingMediaBinding.java','AndroidManifest.xml'):
                z.write(tmp/f,'generated/'+f)
            if meeting_media:
                z.write(ROOT/'AndroidNativeMeetingMedia.java','AndroidNativeMeetingMedia.java')
                z.write(tmp/'meeting-webrtc/review.json','generated/meeting-webrtc-review.json')
            for group,files in COMPONENTS.items():
                for f in files:z.write(tmp/f,'u1-android-customer-'+group+'/'+f)
            for f in (NATIVE,PAGES,'ConversationList.java','build.py','unified_pack_art.xml'):
                z.write(tmp/f,'generated/'+f)
        for f in tmp.glob('Xuanjun-U1-*'):os.replace(f,dist/f.name)

if __name__=='__main__':build()
