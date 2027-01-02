    private static final String NATIVE_COOKIE="__Host-xj_customer";
    private volatile NativeSessionStore.State nativeSession;
    private boolean resumingNativeSession,renewingInteraction;
    private boolean workspacePermissionPending,returningFromWorkspacePermission;
    private int workspacePermissionRequest;
    private long lastInteractionRenewal;
    private static final class NativeResumeUnavailable extends IOException {}

    private static long sessionNow(){return System.currentTimeMillis()/1000;}

    private boolean automaticSignIn(){
        // Pre-option builds already restored a verified session on launch.
        return getSharedPreferences("u1-login-options",MODE_PRIVATE).getBoolean("auto",true);
    }
    private void loginAssistance(){
        if(busy||account!=null)return;
        new android.app.AlertDialog.Builder(this)
            .setTitle(ui.copy("紧急求助"))
            .setMessage(ui.copy("账户登录、邮箱验证或访问异常时，可向企业管理员求助。"))
            .setPositiveButton(ui.copy("返回登录"),null).show();
    }
    private void resetCompleted(){
        // Reset revokes the previous login. Leave no live workspace behind the completion page.
        login();
        accountLayout("重设完成");
        root.setBackgroundColor(Color.WHITE);
        content.removeAllViews();content.setGravity(Gravity.CENTER);
        content.setPadding(unit(17),0,unit(17),0);
        TextView message=accountText("密码已重设",16,false);
        message.setGravity(Gravity.CENTER);message.setTextColor(0xff526783);
        message.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);
        content.addView(message,box(-1,-2,0));
        content.addView(authButton("返回登录",true,this::login),box(-1,unit(46),18));
    }
    private void forgetChangedLogin(String owner)throws Exception{
        String address=NativeSessionStore.savedAddress(this);
        if(address==null||address.isEmpty())return;
        android.content.SharedPreferences preferences=getSharedPreferences("u1-login-options",MODE_PRIVATE);
        if(!CustomerSettings.owner(owner+"\n"+address).equals(preferences.getString("rememberedOwner","")))return;
        NativeSessionStore.forgetLogin(this);
        preferences.edit().remove("rememberedOwner").apply();
    }
    private final class LoginOptions {
        final CheckBox remember=new CheckBox(NativeWorkspaceActivity.this);
        final CheckBox automatic=new CheckBox(NativeWorkspaceActivity.this);
        String stored="";
        boolean useSaved;
        LoginOptions(LinearLayout card,EditText email,EditText password,android.view.View eye){
            try{stored=NativeSessionStore.savedAddress(NativeWorkspaceActivity.this);}
            catch(Exception unreadable){
                Toast.makeText(NativeWorkspaceActivity.this,"无法读取已保存的账号，请手动登录。",Toast.LENGTH_SHORT).show();
            }
            email.setText(stored);
            remember.setChecked(!stored.isEmpty());
            automatic.setChecked(automaticSignIn());
            LinearLayout line=new LinearLayout(NativeWorkspaceActivity.this);
            for(CheckBox check:new CheckBox[]{remember,automatic}){
                check.setSaveEnabled(false);check.setTextSize(14*accountScale());check.setTextColor(INK);
                check.setButtonTintList(android.content.res.ColorStateList.valueOf(BLUE));
                check.setMinHeight(unit(44));check.setGravity(Gravity.CENTER_VERTICAL);
                check.setImportantForAutofill(android.view.View.IMPORTANT_FOR_AUTOFILL_NO);
                ui.text(check,check==remember?"保存密码":"自动登录");
                line.addView(check,new LinearLayout.LayoutParams(0,-2,1f));
            }
            card.addView(line,box(-1,-2,3));
            Runnable refresh=()->{
                useSaved=remember.isChecked()&&!stored.isEmpty()&&stored.equals(email.getText().toString().trim())
                    &&password.length()==0;
                ui.hint(password,useSaved?"••••••••":"请输入密码，至少 8 位");
                eye.setVisibility(useSaved?android.view.View.INVISIBLE:android.view.View.VISIBLE);
            };
            android.text.TextWatcher watcher=new android.text.TextWatcher(){
                public void beforeTextChanged(CharSequence s,int start,int count,int after){}
                public void onTextChanged(CharSequence s,int start,int before,int count){}
                public void afterTextChanged(android.text.Editable s){refresh.run();}
            };
            email.addTextChangedListener(watcher);password.addTextChangedListener(watcher);
            remember.setOnCheckedChangeListener((v,checked)->{
                if(!checked){
                    NativeSessionStore.forgetLogin(NativeWorkspaceActivity.this);
                    getSharedPreferences("u1-login-options",MODE_PRIVATE).edit().remove("rememberedOwner").apply();
                    stored="";
                }
                refresh.run();
            });
            automatic.setOnCheckedChangeListener((v,checked)->{
                getSharedPreferences("u1-login-options",MODE_PRIVATE).edit().putBoolean("auto",checked).apply();
                if(!checked)NativeSessionStore.clear(NativeWorkspaceActivity.this);
            });
            refresh.run();
        }
        void signIn(EditText email,EditText password){
            if(busy)return;
            String address=email.getText().toString().trim();
            String entered=password.getText().toString();
            final boolean saved=useSaved&&stored.equals(address)&&entered.isEmpty();
            if(address.isEmpty()||entered.isEmpty()&&!saved){
                ui.text(feedback,"请输入邮箱地址和密码。");
                focusInvalid(address.isEmpty()?email:password);
                return;
            }
            final boolean requested=remember.isChecked();
            request(scope->{
                String value=saved?NativeSessionStore.passwordForLogin(NativeWorkspaceActivity.this,address):entered;
                return authenticate(scope,address,value);
            },result->{
                if(requested&&remember.isChecked()&&address.equals(email.getText().toString().trim())){
                    try{
                        if(!saved)NativeSessionStore.rememberLogin(NativeWorkspaceActivity.this,address,entered);
                        getSharedPreferences("u1-login-options",MODE_PRIVATE).edit()
                            .putString("rememberedOwner",CustomerSettings.owner(account+"\n"+address)).apply();
                    }
                    catch(Exception unavailable){
                        Toast.makeText(NativeWorkspaceActivity.this,"已登录，但未能在本机保存密码。",Toast.LENGTH_LONG).show();
                    }
                }
                password.setText("");workspace("项目");
            });
        }
    }

    void requestWorkspacePermissions(String[] permissions,int request){
        workspacePermissionRequest=request;
        workspacePermissionPending=true;
        try{requestPermissions(permissions,request);}
        catch(RuntimeException error){workspacePermissionPending=false;throw error;}
    }

    private static NativeSessionStore.State nativeSessionFrom(JSONObject data,CookieManager jar,String member,boolean login)
            throws Exception{
        if(!member.equals(WalletOrder.id(data.opt("user_id"))))throw new SecurityException("Session account changed");
        Object expiry=data.opt("expire");
        boolean legacy=login&&!data.has("expire");
        if(!legacy&&!(expiry instanceof Integer)&&!(expiry instanceof Long))
            throw new IOException("Invalid session expiration");
        long now=sessionNow(),lifetime=0;
        String cookie=null;
        for(java.net.HttpCookie candidate:jar.getCookieStore().get(URI.create(ORIGIN))){
            if(!NATIVE_COOKIE.equals(candidate.getName()))continue;
            if(cookie!=null||!candidate.getSecure()||!candidate.isHttpOnly()||
               !"/".equals(candidate.getPath())||candidate.hasExpired())
                throw new SecurityException("Invalid session cookie");
            cookie=candidate.getValue();
            lifetime=candidate.getMaxAge();
        }
        // Legacy logins have only the server cookie lifetime. Never extend a session cookie.
        if(legacy&&lifetime<=0)return null;
        long expires=legacy?now+Math.min(lifetime,NativeSessionStore.MAX_SESSION_SECONDS):
            Math.min(((Number)expiry).longValue(),now+NativeSessionStore.MAX_SESSION_SECONDS);
        return new NativeSessionStore.State(member,cookie,data.getString("csrf"),now,expires,legacy);
    }

    private void saveNativeSession(NativeSessionStore.State verified){
        nativeSession=verified;
        if(verified==null){NativeSessionStore.clear(this);return;}
        lastInteractionRenewal=android.os.SystemClock.elapsedRealtime();
        if(!automaticSignIn()){NativeSessionStore.clear(this);return;}
        try{NativeSessionStore.write(this,verified,sessionNow());}
        catch(Exception unavailable){
            // AtomicFile can still hold the last verified session after a failed renewal write.
            try{
                NativeSessionStore.State previous=NativeSessionStore.read(this,sessionNow());
                if(previous!=null&&previous.account.equals(verified.account)&&
                   previous.cookie.equals(verified.cookie)&&previous.csrf.equals(verified.csrf))return;
            }catch(Exception unreadable){/* No verified local copy to retain. */}
            NativeSessionStore.clear(this);
        }
    }

    private static CookieManager resumeCookie(NativeSessionStore.State stored)throws IOException{
        long remaining=stored.expiresAt-sessionNow();
        if(remaining<=0)throw new IOException("Saved session expired");
        CookieManager jar=new CookieManager(null,CookiePolicy.ACCEPT_ORIGINAL_SERVER);
        jar.put(URI.create(ORIGIN+"/customer/center/api/session_resume"),
            java.util.Collections.singletonMap("Set-Cookie",java.util.Collections.singletonList(
                NATIVE_COOKIE+"="+stored.cookie+"; Path=/; Secure; HttpOnly; SameSite=Strict; Max-Age="+remaining)));
        return jar;
    }

    private NativeSessionStore.State verifyStoredSession(RequestScope scope,NativeSessionStore.State saved)
            throws Exception{
        scope.resumeJar=resumeCookie(saved);
        if(saved.cookieOnly){
            JSONObject identity=http(scope,"me",null);
            if(!saved.account.equals(WalletOrder.id(identity.opt("user_id")))||!saved.usableAt(sessionNow()))
                throw new SecurityException("Session no longer valid");
            return saved;
        }
        scope.resumeProof=saved.csrf;
        return nativeSessionFrom(http(scope,"session_resume",new JSONObject()),scope.resumeJar,saved.account,false);
    }

    @Override public void onUserInteraction(){
        super.onUserInteraction();
        final NativeSessionStore.State active=nativeSession;
        if(active==null||account==null||!started||!hasWindowFocus()||signingOut||resumingNativeSession||
           renewingInteraction||workspacePermissionPending||(pages!=null&&pages.pickerOpen()))return;
        if(!active.usableAt(sessionNow())){sessionInteractionRejected();return;}
        if(active.cookieOnly)return;
        long now=android.os.SystemClock.elapsedRealtime();
        // Merge bursts of user actions without scheduling any future renewal.
        if(now-lastInteractionRenewal<60000)return;
        lastInteractionRenewal=now;
        renewingInteraction=true;
        final RequestScope scope=new RequestScope();
        scope.interactionResume=active;
        network.submit(()->{
            NativeSessionStore.State verified=null;
            boolean rejected=false;
            try{
                if(scope.current())verified=verifyStoredSession(scope,active);
            }catch(AccessDenied denied){
                // Only the already open workspace may confirm its original identity.
                // A refused renewal neither extends expiry nor authorizes a cold start.
                rejected=scope.current()&&sessionRejected(scope,denied);
            }catch(SecurityException denied){rejected=true;}
            catch(Exception unavailable){/* The existing validated session retains its original expiry. */}
            final NativeSessionStore.State renewal=verified;
            final boolean denied=rejected;
            runOnUiThread(()->{
                renewingInteraction=false;
                if(!scope.live()||resumingNativeSession)return;
                if(denied){sessionInteractionRejected();return;}
                if(renewal==null)return;
                cookies=scope.resumeJar;proof=renewal.csrf;
                saveNativeSession(renewal);
            });
        });
    }

    private void sessionInteractionRejected(){
        login();
        if(feedback!=null)ui.text(feedback,"登录已失效，请重新登录。");
    }

    private void resumeNativeSession(){
        if(resumingNativeSession||signingOut)return;
        if(account==null&&!automaticSignIn())return;
        resumingNativeSession=true;busy=true;
        final RequestScope scope=new RequestScope();
        final NativeSessionStore.State active=nativeSession;
        final boolean fromWorkspace=account!=null;
        if(fromWorkspace&&root!=null)root.setVisibility(android.view.View.INVISIBLE);
        else if(feedback!=null)ui.text(feedback,"正在核对上次登录…");
        network.submit(()->{
            try{
                if(!scope.current()||!started)return;
                NativeSessionStore.State saved=active!=null?active:NativeSessionStore.read(this,sessionNow());
                if(saved==null||!saved.usableAt(sessionNow())){
                    resumeEnded(scope,fromWorkspace,true,fromWorkspace?"登录已失效，请重新登录。":"");
                    return;
                }
                if(scope.member!=null&&!scope.member.equals(saved.account)){
                    resumeEnded(scope,true,true,"登录身份已变化，请重新登录。");
                    return;
                }
                if(!scope.current()||!started)return;
                NativeSessionStore.State verified=verifyStoredSession(scope,saved);
                runOnUiThread(()->{
                    if(!scope.live()||!started)return;
                    resumingNativeSession=false;busy=false;
                    if(!fromWorkspace&&!automaticSignIn()){
                        if(feedback!=null)feedback.setText("");
                        return;
                    }
                    cookies=scope.resumeJar;proof=verified.csrf;account=verified.account;
                    saveNativeSession(verified);
                    if(feedback!=null)feedback.setText("");
                    if(fromWorkspace&&pages!=null){
                        if(root!=null)root.setVisibility(android.view.View.VISIBLE);
                        restoreNativePage();
                    }else workspace("项目");
                });
            }catch(SecurityException rejected){
                resumeEnded(scope,fromWorkspace,true,"登录已失效，请重新登录。");
            }catch(NativeResumeUnavailable unsupported){
                resumeEnded(scope,fromWorkspace,false,"当前服务暂不支持恢复登录。请重新登录。");
            }catch(Exception unavailable){
                resumeEnded(scope,fromWorkspace,false,"暂时无法核对上次登录。可重开应用重试或重新登录。");
            }
        });
    }

    private void resumeEnded(RequestScope scope,boolean fromWorkspace,boolean clear,String message){
        runOnUiThread(()->{
            if(!scope.live()||!started)return;
            resumingNativeSession=false;busy=false;
            if(clear)NativeSessionStore.clear(this);
            if(fromWorkspace)showLogin();
            if(feedback!=null)ui.text(feedback,message);
        });
    }
