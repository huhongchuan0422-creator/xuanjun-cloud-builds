package com.xuanjun.customer.review;

import android.app.AlertDialog;
import android.content.Context;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.text.InputType;
import android.text.method.PasswordTransformationMethod;
import android.util.AtomicFile;
import android.view.Gravity;
import android.view.View;
import android.view.inputmethod.EditorInfo;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.RadioButton;
import android.widget.RadioGroup;
import android.widget.TextView;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.File;
import java.io.FileNotFoundException;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.KeyStore;
import java.security.MessageDigest;
import java.time.LocalDate;
import java.time.format.DateTimeParseException;
import java.util.Arrays;
import java.util.EnumMap;
import java.util.Map;
import java.util.UUID;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

import com.xuanjun.customer.review.CustomerTransport.Protocol;

/** Device-owned profiles. Only an explicit picker may query their own model directory. */
public final class CustomerSettings {
    private CustomerSettings() {}
    private static final String[] NAMES={"Chat Completions","Responses","Claude Messages","Gemini generateContent"};
    private static final String[] HEADERS={"Authorization","x-api-key","x-goog-api-key","api-key",""};
    private static final String[] AUTH={"Authorization · Bearer","x-api-key","x-goog-api-key","api-key","无需密钥"};
    private static final ExecutorService IO=Executors.newSingleThreadExecutor();
    // Streaming calls check only a revision here. Never retain a credential in the process cache.
    private static final Map<String,String> live=new ConcurrentHashMap<>();
    private static final byte[] bindingKey=new byte[32];
    static {new java.security.SecureRandom().nextBytes(bindingKey);}

    public static final class Selection {
        public final CustomerTransport.Profile profile;
        public final Long maxTokens;
        public final String revision;
        public final String binding;
        final String draftScope;
        private final String owner;
        private Selection(String owner, Slot active, String revision) throws GeneralSecurityException,IOException {
            this.owner=owner;this.profile=active.profile();this.revision=revision;
            this.binding=binding(owner,active);
            this.draftScope=draftScope(owner,active);
            this.maxTokens=active.limit.isEmpty()?null:Long.valueOf(active.limit);
        }
    }

    // Local drafts survive process and credential rotation. No token, private key or quota is part of the name.
    static String draftScope(String owner,Slot slot) throws GeneralSecurityException,IOException{
        MessageDigest digest=MessageDigest.getInstance("SHA-256");
        digest.update(owner.getBytes(StandardCharsets.UTF_8));
        digest.update((byte)0);
        digest.update(slot.protocol.name().getBytes(StandardCharsets.UTF_8));
        digest.update((byte)0);
        byte[] fields=new Slot(slot.protocol,slot.address,slot.model,slot.header,"",slot.version,slot.workspace,"").encode();
        return java.util.Base64.getUrlEncoder().withoutPadding().encodeToString(digest.digest(fields));
    }

    static String binding(String owner,Slot slot) throws GeneralSecurityException,IOException {
        javax.crypto.Mac digest=javax.crypto.Mac.getInstance("HmacSHA256");
        digest.init(new javax.crypto.spec.SecretKeySpec(bindingKey,"HmacSHA256"));
        digest.update(owner.getBytes(StandardCharsets.UTF_8));
        digest.update((byte)0);
        digest.update(slot.protocol.name().getBytes(StandardCharsets.UTF_8));
        digest.update((byte)0);
        byte[] connection=new Slot(slot.protocol,slot.address,slot.model,slot.header,slot.secret,
                slot.version,slot.workspace,"").encode();
        try{return java.util.Base64.getUrlEncoder().withoutPadding().encodeToString(digest.doFinal(connection));}
        finally{Arrays.fill(connection,(byte)0);}
    }

    public static View create(Context context,String accountId,Runnable onSaved) {
        return new Panel(context,owner(accountId),onSaved);
    }

    // Topic choices retain metadata and the opaque binding, never the saved credential.
    static final class ModelChoice {
        final String model,destination;
        private final Protocol protocol;
        final int connection;
        private final String owner,revision,binding,sourceBinding;
        private ModelChoice(Selection selection,String sourceBinding){
            owner=selection.owner;revision=selection.revision;binding=selection.binding;
            protocol=selection.profile.protocol;
            this.sourceBinding=sourceBinding;
            connection=protocol.ordinal()+1;
            model=selection.profile.model;
            destination=java.net.URI.create(selection.profile.endpoint).getRawAuthority();
        }
        boolean matches(Selection selection){
            return selection!=null&&owner.equals(selection.owner)&&revision.equals(selection.revision)&&
                binding.equals(selection.binding);
        }
    }

    private static String freeOwner(String accountId){return "free-"+owner(accountId);}

    private static final String FREE_BASE="https://xuanjunai.xin/free/v1";

    static boolean signedQa(Context context){
        if(android.os.Build.VERSION.SDK_INT<30||!"com.xuanjun.u1.nativeqa".equals(context.getPackageName()))return false;
        String fingerprint="D69CD641E185BF33B3EC1E7A0E9D27C825CF37480D9C65307F9AEDB347F88C66";
        byte[] digest=new byte[32];
        for(int i=0;i<digest.length;i++)digest[i]=(byte)Integer.parseInt(fingerprint.substring(2*i,2*i+2),16);
        return context.getPackageManager().hasSigningCertificate(context.getPackageName(),digest,
            android.content.pm.PackageManager.CERT_INPUT_SHA256);
    }

    static void provisionFree(android.app.Activity activity,String accountId,
            java.util.function.BooleanSupplier current,Runnable saved){
        if(!signedQa(activity)||!current.getAsBoolean())return;
        android.hardware.biometrics.BiometricPrompt prompt=new android.hardware.biometrics.BiometricPrompt.Builder(activity)
            .setTitle("验证本人后录入免费专区授权")
            .setAllowedAuthenticators(android.hardware.biometrics.BiometricManager.Authenticators.BIOMETRIC_STRONG|
                android.hardware.biometrics.BiometricManager.Authenticators.DEVICE_CREDENTIAL).build();
        prompt.authenticate(new android.os.CancellationSignal(),activity.getMainExecutor(),
            new android.hardware.biometrics.BiometricPrompt.AuthenticationCallback(){
                @Override public void onAuthenticationSucceeded(android.hardware.biometrics.BiometricPrompt.AuthenticationResult result){
                    if(current.getAsBoolean())freeInput(activity,accountId,current,saved);
                }
            });
    }

    private static void freeInput(android.app.Activity activity,String accountId,
            java.util.function.BooleanSupplier current,Runnable saved){
        LinearLayout body=new LinearLayout(activity);
        body.setOrientation(LinearLayout.VERTICAL);
        body.setSaveFromParentEnabled(false);
        body.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        body.setImportantForContentCapture(View.IMPORTANT_FOR_CONTENT_CAPTURE_NO_EXCLUDE_DESCENDANTS);
        int pad=Math.round(20*activity.getResources().getDisplayMetrics().density);
        body.setPadding(pad,pad,pad,0);
        TextView address=new TextView(activity);
        address.setText(FREE_BASE+"\n仅用于本机当前账号。核验后请选择型号保存，不发送对话。");
        body.addView(address);
        EditText field=new EditText(activity){
            @Override public boolean onTextContextMenuItem(int id){return false;}
        };
        field.setSingleLine(true);
        field.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        field.setTransformationMethod(new PasswordTransformationMethod(){
            @Override public CharSequence getTransformation(CharSequence source,View view){
                return new CharSequence(){
                    public int length(){return source.length();}
                    public char charAt(int index){return '\u2022';}
                    public CharSequence subSequence(int start,int end){
                        char[] mask=new char[end-start];Arrays.fill(mask,'\u2022');return new String(mask);
                    }
                    public String toString(){return subSequence(0,length()).toString();}
                };
            }
            @Override public void onTextChanged(CharSequence text,int start,int before,int count){}
        });
        field.setImeOptions(EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING|EditorInfo.IME_FLAG_NO_EXTRACT_UI|EditorInfo.IME_ACTION_DONE);
        field.setSaveEnabled(false);
        field.setLongClickable(false);
        field.setFilterTouchesWhenObscured(true);
        field.setHint("免费专区专用授权");
        body.addView(field);
        TextView status=new TextView(activity);
        body.addView(status);
        Button verify=new Button(activity);
        verify.setText("核验免费目录");
        body.addView(verify);
        android.widget.ScrollView scroll=new android.widget.ScrollView(activity);
        scroll.addView(body);
        AlertDialog window=new AlertDialog.Builder(activity).setTitle("Claw 免费算力").setView(scroll)
            .setNegativeButton("取消",null).create();
        window.getWindow().addFlags(android.view.WindowManager.LayoutParams.FLAG_SECURE);
        java.util.concurrent.atomic.AtomicBoolean open=new java.util.concurrent.atomic.AtomicBoolean(true);
        java.util.concurrent.atomic.AtomicReference<CustomerTransport> reading=new java.util.concurrent.atomic.AtomicReference<>();
        window.setOnDismissListener(ignored->{
            open.set(false);field.getText().clear();body.removeAllViews();
            CustomerTransport call=reading.getAndSet(null);
            if(call!=null)new Thread(call::cancel,"U1-free-close").start();
        });
        verify.setOnClickListener(v->{
            if(!current.getAsBoolean()){window.dismiss();return;}
            if(field.length()==0)return;
            String value=field.getText().toString();
            field.getText().clear();
            verify.setEnabled(false);field.setEnabled(false);
            status.setText("正在核验免费专区…");
            IO.execute(()->{
                try{
                    // Discovery uses only GET /free/v1/models. No model is selected by discovery.
                    Slot pending=new Slot(Protocol.CHAT,FREE_BASE+"/chat/completions","directory","Authorization",value,"","","");
                    CustomerTransport call=new CustomerTransport(pending.profile(),()->open.get()&&current.getAsBoolean());
                    reading.set(call);
                    java.util.Set<String> ids=call.clawModels();
                    reading.set(null);
                    if(ids.isEmpty())throw new IOException();
                    activity.runOnUiThread(()->{
                        if(!open.get()||!current.getAsBoolean()){window.dismiss();return;}
                        body.removeView(field);body.removeView(verify);
                        status.setText("选择免费型号以保存授权。保存后请在当前话题确认切换。");
                        for(String id:ids){
                            Button option=new Button(activity);
                            option.setText(id);option.setAllCaps(false);
                            body.addView(option);
                            option.setOnClickListener(choice->{
                                if(!current.getAsBoolean()){window.dismiss();return;}
                                window.setCancelable(false);
                                window.getButton(AlertDialog.BUTTON_NEGATIVE).setEnabled(false);
                                for(int i=0;i<body.getChildCount();i++)body.getChildAt(i).setEnabled(false);
                                status.setText("正在保存…");
                                IO.execute(()->{
                                    try{
                                        if(!open.get()||!current.getAsBoolean()){
                                            activity.runOnUiThread(window::dismiss);return;
                                        }
                                        saveFreeGrant(activity,accountId,pending.withModel(id));
                                        activity.runOnUiThread(()->{
                                            window.dismiss();
                                            if(current.getAsBoolean())saved.run();
                                        });
                                    }catch(Exception failure){
                                        activity.runOnUiThread(()->{
                                            window.setCancelable(true);
                                            window.getButton(AlertDialog.BUTTON_NEGATIVE).setEnabled(true);
                                            status.setText("保存未完成，请关闭后重新核对。");
                                        });
                                    }
                                });
                            });
                        }
                    });
                }catch(Exception failure){
                    reading.set(null);
                    activity.runOnUiThread(()->{
                        if(!open.get()||!current.getAsBoolean()){window.dismiss();return;}
                        status.setText("未取得免费模型，原授权未更改。");
                        field.setEnabled(true);verify.setEnabled(true);
                    });
                }
            });
        });
        window.show();
    }

    private static synchronized void saveFreeGrant(Context context,String accountId,Slot grant)
            throws IOException,GeneralSecurityException {
        String scope=freeOwner(accountId);
        Store store=new Store(context,scope);
        Slots slots=new Slots();
        if(grant!=null){
            if(!grant.profile().freeZone())throw new IllegalArgumentException("Expected free-zone authorization");
            slots.save(scope,grant,store.keys);
        }
        store.write(slots);
        live.put(scope,slots.version());
    }

    // A directory belongs to one picker instance, never to another account or chat.
    static final class Directory {
        private volatile boolean closed;
        private volatile CustomerTransport reading;
        boolean failed,empty;
        void close(){
            closed=true;
            CustomerTransport active=reading;
            if(active!=null)new Thread(active::cancel,"U1-close-directory").start();
        }
        java.util.List<ModelChoice> choices(Context context,String accountId,
                                            java.util.function.BooleanSupplier current)throws IOException {
            return choices(context,accountId,current,false);
        }
        java.util.List<ModelChoice> choices(Context context,String accountId,
                java.util.function.BooleanSupplier current,boolean free)throws IOException {
            String owner=free?freeOwner(accountId):owner(accountId);
            Store store=new Store(context,owner);
            Slots slots;
            synchronized(CustomerSettings.class){
                slots=store.read();
                live.put(owner,slots.version());
            }
            java.util.List<ModelChoice> result=new java.util.ArrayList<>();
            for(Protocol protocol:slots.sealed.keySet()){
                if(closed||!current.getAsBoolean())throw new java.io.InterruptedIOException();
                try{
                    Slot slot=slots.open(owner,protocol,store.keys);
                    Selection source=new Selection(owner,slot,slots.version());
                    if(source.profile.freeZone()!=free)continue;
                    if(!source.profile.hasClawDirectory()){
                        result.add(new ModelChoice(source,source.binding));continue;
                    }
                    // No network I/O under the profile lock. Revocation can interrupt discovery.
                    CustomerTransport call=new CustomerTransport(source.profile,
                        ()->!closed&&current.getAsBoolean()&&slots.version().equals(live.get(owner)));
                    reading=call;
                    java.util.Set<String> ids;
                    try{ids=call.clawModels();}finally{reading=null;}
                    if(ids.isEmpty())empty=true;
                    for(String id:ids){
                        Selection candidate=new Selection(owner,slot.withModel(id),slots.version());
                        result.add(new ModelChoice(candidate,source.binding));
                    }
                }catch(IOException|GeneralSecurityException|IllegalArgumentException unreadable){
                    failed=true;
                }
            }
            if(closed||!current.getAsBoolean())throw new java.io.InterruptedIOException();
            synchronized(CustomerSettings.class){
                Slots latest=store.read();
                if(!slots.version().equals(latest.version())||!slots.sealed.keySet().equals(latest.sealed.keySet()))
                    throw new IOException("Model connection changed");
            }
            return result;
        }
    }

    static synchronized Selection forChat(Context context,String accountId,ModelChoice choice)
            throws IOException,GeneralSecurityException {
        if(choice==null)return current(context,accountId);
        String owner=choice.owner.equals(freeOwner(accountId))?freeOwner(accountId):owner(accountId);
        if(!choice.owner.equals(owner))throw new IOException();
        Store store=new Store(context,owner);
        Slots slots=store.read();
        if(!slots.version().equals(choice.revision))throw new IOException();
        Slot slot=slots.open(owner,choice.protocol,store.keys);
        if(slot==null||!binding(owner,slot).equals(choice.sourceBinding))throw new IOException();
        if(slot.profile().freeZone()!=owner.equals(freeOwner(accountId)))throw new IOException();
        if(!slot.model.equals(choice.model)){
            if(!slot.profile().hasClawDirectory())throw new IOException();
            slot=slot.withModel(choice.model);
        }
        Selection selection=new Selection(owner,slot,slots.version());
        if(!choice.matches(selection))throw new IOException();
        live.put(owner,selection.revision);
        return selection;
    }

    /** Read on the caller's worker thread. Absent or unreadable never selects another protocol. */
    public static synchronized Selection current(Context context,String accountId) {
        if(accountId==null||accountId.trim().isEmpty())return null;
        String owner=owner(accountId);
        try {
            Store file=new Store(context,owner);
            Slots slots=file.read();
            if(slots.active!=null){
                Slot chosen=slots.open(owner,slots.active,file.keys);
                Selection selection=new Selection(owner,chosen,slots.version());
                if(selection.profile.freeZone())throw new IOException();
                live.put(owner,selection.revision);
                return selection;
            }
            // Only a successful read with no active profile authorizes the separate unbound slot.
            live.put(owner,"");
            return null;
        }catch(IOException|GeneralSecurityException|RuntimeException unavailable){
            // Local keys are never replaced on read failures.
        }
        live.remove(owner);
        return null;
    }

    static boolean isUnbound(String accountId){
        return accountId!=null&&!accountId.trim().isEmpty()&&"".equals(live.get(owner(accountId)));
    }

    public static boolean isCurrent(Context context,String accountId,Selection selection){
        if(context==null||selection==null||accountId==null||accountId.trim().isEmpty())return false;
        return selection.owner.equals(selection.profile.freeZone()?freeOwner(accountId):owner(accountId))&&
            selection.revision.equals(live.get(selection.owner));
    }

    static String owner(String accountId){
        if(accountId==null||accountId.trim().isEmpty())throw new IllegalArgumentException("Signed-in account required");
        try{
            byte[] digest=MessageDigest.getInstance("SHA-256").digest(accountId.getBytes(StandardCharsets.UTF_8));
            return java.util.Base64.getUrlEncoder().withoutPadding().encodeToString(digest);
        }catch(GeneralSecurityException unavailable){throw new IllegalStateException("Account storage unavailable");}
    }

    static final class Slot {
        final Protocol protocol;
        final String address,model,header,secret,version,workspace,limit;
        Slot(Protocol protocol,String address,String model,String header,String secret,String version,String workspace,String limit){
            this.protocol=protocol;this.address=address;this.model=model;this.header=header;this.secret=secret;
            this.version=version;this.workspace=workspace;this.limit=limit;
        }
        private Slot withModel(String id){
            return new Slot(protocol,address,id,header,secret,version,workspace,limit);
        }
        boolean sameBinding(Slot other){
            return other!=null&&protocol==other.protocol&&address.equals(other.address)&&model.equals(other.model)
                &&header.equals(other.header)&&version.equals(other.version)&&workspace.equals(other.workspace);
        }
        Slot resolve(Slot previous){
            if(!header.isEmpty()&&secret.isEmpty()&&sameBinding(previous))
                return new Slot(protocol,address,model,header,previous.secret,version,workspace,limit);
            return this;
        }
        CustomerTransport.Profile profile(){
            if(protocol==null||!Arrays.asList(HEADERS).contains(header)||header.isEmpty()!=secret.isEmpty()
                    ||!model.equals(model.trim())||model.isEmpty()||!model.chars().noneMatch(Character::isISOControl))
                throw new IllegalArgumentException("Invalid connection");
            if(protocol==Protocol.CLAUDE){
                try{LocalDate.parse(version);}catch(DateTimeParseException invalid){throw new IllegalArgumentException("Invalid version");}
                if(!limit.matches("[0-9]+")||Long.parseLong(limit)<=0)throw new IllegalArgumentException("Invalid output amount");
            }else if(!version.isEmpty()||!workspace.isEmpty()||!limit.isEmpty())throw new IllegalArgumentException("Unexpected fields");
            return new CustomerTransport.Profile(protocol,address,model,header.isEmpty()?"Authorization":header,
                secret,version,workspace);
        }
        byte[] encode() throws IOException {
            ByteArrayOutputStream bytes=new ByteArrayOutputStream();
            DataOutputStream out=new DataOutputStream(bytes);
            for(String value:new String[]{address,model,header,secret,version,workspace,limit}){
                byte[] data=value.getBytes(StandardCharsets.UTF_8);
                out.writeInt(data.length);out.write(data);Arrays.fill(data,(byte)0);
            }
            return bytes.toByteArray();
        }
        static Slot decode(Protocol protocol,byte[] plain) throws IOException {
            DataInputStream in=new DataInputStream(new ByteArrayInputStream(plain));
            String[] values=new String[7];
            for(int i=0;i<values.length;i++){
                byte[] data=readBytes(in);
                values[i]=new String(data,StandardCharsets.UTF_8);
                Arrays.fill(data,(byte)0);
            }
            if(in.available()!=0)throw new IOException();
            return new Slot(protocol,values[0],values[1],values[2],values[3],values[4],values[5],values[6]);
        }
    }

    private static byte[] readBytes(DataInputStream in) throws IOException {
        int n=in.readInt();
        if(n<0||n>in.available())throw new IOException();
        byte[] data=new byte[n];in.readFully(data);return data;
    }

    interface Keys {
        SecretKey get(String alias,boolean create) throws GeneralSecurityException,IOException;
    }
    static final class DeviceKeys implements Keys {
        private static final String PROVIDER="AndroidKeyStore";
        public SecretKey get(String alias,boolean create) throws GeneralSecurityException,IOException{
            KeyStore store=KeyStore.getInstance(PROVIDER);
            store.load(null);
            SecretKey stored=(SecretKey)store.getKey(alias,null);
            if(stored!=null)return stored;
            if(!create)throw new GeneralSecurityException();
            KeyGenerator generator=KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES,PROVIDER);
            generator.init(new KeyGenParameterSpec.Builder(alias,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT)
                .setKeySize(256).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
            return generator.generateKey();
        }
    }

    // Each account has one atomic file. Protocol slots are sealed independently with separate aliases.
    static final class Slots {
        final EnumMap<Protocol,byte[]> sealed=new EnumMap<>(Protocol.class);
        Protocol active;
        String revision="";
        private static String alias(String owner,Protocol protocol){return "u1.profile.v1."+owner+"."+protocol.name();}
        String version(){return revision;}
        Slot open(String owner,Protocol protocol,Keys keys) throws GeneralSecurityException,IOException{
            byte[] bytes=sealed.get(protocol);
            if(bytes==null)return null;
            if(bytes.length<28)throw new IOException();
            String alias=alias(owner,protocol);
            Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.DECRYPT_MODE,keys.get(alias,false),new GCMParameterSpec(128,bytes,0,12));
            cipher.updateAAD(alias.getBytes(StandardCharsets.UTF_8));
            byte[] data=cipher.doFinal(bytes,12,bytes.length-12);
            try{return Slot.decode(protocol,data);}finally{Arrays.fill(data,(byte)0);}
        }
        void save(String owner,Slot slot,Keys keys) throws GeneralSecurityException,IOException {
            slot.profile();
            String alias=alias(owner,slot.protocol);
            Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.ENCRYPT_MODE,keys.get(alias,true));
            cipher.updateAAD(alias.getBytes(StandardCharsets.UTF_8));
            byte[] iv=cipher.getIV(),data=slot.encode();
            try{
                if(iv.length!=12)throw new GeneralSecurityException();
                byte[] encrypted=cipher.doFinal(data);
                byte[] result=Arrays.copyOf(iv,iv.length+encrypted.length);
                System.arraycopy(encrypted,0,result,iv.length,encrypted.length);
                sealed.put(slot.protocol,result);active=slot.protocol;revision=UUID.randomUUID().toString();
            }finally{Arrays.fill(data,(byte)0);}
        }
        void remove(Protocol which){
            sealed.remove(which);
            if(active==which){active=null;revision="";}
        }
        byte[] encode() throws IOException{
            ByteArrayOutputStream buf=new ByteArrayOutputStream();
            DataOutputStream out=new DataOutputStream(buf);
            out.writeUTF(active==null?"":active.name());out.writeUTF(revision);
            for(Map.Entry<Protocol,byte[]> entry:sealed.entrySet()){
                out.writeUTF(entry.getKey().name());out.writeInt(entry.getValue().length);out.write(entry.getValue());
            }
            return buf.toByteArray();
        }
        static Slots decode(byte[] bytes) throws IOException{
            Slots slots=new Slots();
            DataInputStream in=new DataInputStream(new ByteArrayInputStream(bytes));
            String active=in.readUTF();slots.active=active.isEmpty()?null:Protocol.valueOf(active);
            slots.revision=in.readUTF();
            while(in.available()>0){
                Protocol key=Protocol.valueOf(in.readUTF());
                if(slots.sealed.put(key,readBytes(in))!=null)throw new IOException();
            }
            if((slots.active==null)!=slots.revision.isEmpty()||slots.active!=null&&!slots.sealed.containsKey(slots.active))
                throw new IOException();
            return slots;
        }
    }
    private static final class Store {
        final AtomicFile file;
        final String owner;
        final Keys keys=new DeviceKeys();
        Store(Context context,String owner){
            this.owner=owner;
            file=new AtomicFile(new File(context.getNoBackupFilesDir(),"customer-model-v1-"+owner));
        }
        Slots read()throws IOException {
            try{return Slots.decode(file.readFully());}catch(FileNotFoundException missing){
                if(file.getBaseFile().exists()||new File(file.getBaseFile().getPath()+".bak").exists())throw missing;
                return new Slots();
            }
        }
        void write(Slots slots)throws IOException {
            byte[] data=slots.encode();
            FileOutputStream stream=file.startWrite();
            try{stream.write(data);file.finishWrite(stream);}
            catch(IOException|RuntimeException error){file.failWrite(stream);throw error;}
            if(!Arrays.equals(data,file.readFully()))throw new IOException();
            live.put(owner,slots.revision);
        }
    }

    private static final class Panel extends LinearLayout {
        final Store store;
        final Runnable onSaved;
        final TextView status;
        final RadioGroup protocols,auth;
        final EditText endpoint,model,key,version,workspace,limit;
        final LinearLayout claude;
        final Button save,remove;
        Protocol protocol;
        String boundVersion="";
        boolean restoring;
        volatile int generation;

        Panel(Context context,String owner,Runnable onSaved){
            super(context);
            this.store=new Store(context,owner);this.onSaved=onSaved;
            setOrientation(VERTICAL);setPadding(dp(16),dp(16),dp(16),dp(16));
            setBackground(round(0xffffffff,16,0xffe1e9f3));
            setSaveFromParentEnabled(false);
            setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
            label(this,"客户自配模型",17,true);
            status=label(this,"仅保存在本机当前账号，保存不会发起请求。",13,false);
            status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
            protocols=options("请求协议",NAMES);
            endpoint=field(this,"HTTPS 完整请求地址","https://",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_URI);
            model=field(this,"模型 ID","按服务商提供的名称填写",InputType.TYPE_CLASS_TEXT);
            auth=options("密钥发送方式",AUTH);
            key=field(this,"客户密钥","请填入密钥本身",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
            key.setTransformationMethod(PasswordTransformationMethod.getInstance());
            claude=new LinearLayout(context);claude.setOrientation(VERTICAL);addView(claude);
            version=field(claude,"anthropic-version","YYYY-MM-DD",InputType.TYPE_CLASS_TEXT);
            workspace=field(claude,"anthropic-workspace-id","选填",InputType.TYPE_CLASS_TEXT);
            limit=field(claude,"输出 Token 上限","按接口要求填写正整数",InputType.TYPE_CLASS_NUMBER);
            save=action("保存并使用",true);
            remove=action("移除此协议的本机连接",false);
            auth.setOnCheckedChangeListener((group,id)->{
                key.setText("");key.setEnabled(index(auth)!=HEADERS.length-1);
            });
            protocols.setOnCheckedChangeListener((group,id)->{
                int at=index(group);
                if(at>=0&&!restoring)load(Protocol.values()[at]);
            });
            save.setOnClickListener(v->commit(false));
            remove.setOnClickListener(v->new AlertDialog.Builder(context)
                .setMessage("移除本机当前账号的这项连接？")
                .setNegativeButton("取消",null).setPositiveButton("移除",(d,w)->commit(true)).show());
            claude.setVisibility(GONE);
            ready(false);
        }
        @Override protected void onAttachedToWindow(){super.onAttachedToWindow();load(null);}
        @Override protected void onDetachedFromWindow(){
            ++generation;clearForm();super.onDetachedFromWindow();
        }
        int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
        GradientDrawable round(int fill,int radius,int border){
            GradientDrawable shape=new GradientDrawable();
            shape.setColor(fill);shape.setCornerRadius(dp(radius));
            if(border!=0)shape.setStroke(dp(1),border);
            return shape;
        }
        TextView label(LinearLayout parent,String title,int sp,boolean bold){
            TextView t=new TextView(getContext());
            t.setText(title);t.setTextSize(sp);t.setTextColor(sp==13?0xff536986:0xff142640);
            if(bold)t.setTypeface(Typeface.DEFAULT_BOLD);
            t.setPadding(0,dp(parent.getChildCount()==0?0:10),0,dp(5));
            parent.addView(t,new LayoutParams(-1,-2));return t;
        }
        EditText field(LinearLayout parent,String title,String hint,int type){
            TextView titleView=label(parent,title,14,false);
            EditText e=new EditText(getContext());e.setId(generateViewId());titleView.setLabelFor(e.getId());
            e.setTextSize(16);e.setSingleLine(true);e.setHint(hint);e.setMinHeight(dp(45));
            e.setInputType(type==InputType.TYPE_CLASS_NUMBER?type:type|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
            e.setImeOptions(EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING|EditorInfo.IME_FLAG_NO_EXTRACT_UI);
            e.setTextColor(0xff142640);e.setHintTextColor(0xff778497);e.setSaveEnabled(false);
            e.setPadding(dp(11),dp(8),dp(11),dp(8));e.setBackground(round(0xffffffff,12,0xffb5cdff));
            parent.addView(e,new LayoutParams(-1,-2));return e;
        }
        RadioGroup options(String title,String[] labels){
            label(this,title,14,true);
            RadioGroup group=new RadioGroup(getContext());group.setOrientation(VERTICAL);
            for(String caption:labels){
                RadioButton b=new RadioButton(getContext());b.setId(generateViewId());
                b.setText(caption);b.setTextSize(15);b.setMinHeight(dp(42));b.setTextColor(0xff142640);
                group.addView(b);
            }
            addView(group,new LayoutParams(-1,-2));return group;
        }
        Button action(String title,boolean primary){
            Button button=new Button(getContext());
            button.setText(title);button.setAllCaps(false);button.setMinHeight(dp(45));button.setTextSize(16);
            button.setGravity(Gravity.CENTER);button.setTextColor(primary?0xffffffff:0xff1758c1);
            button.setBackground(round(primary?0xff175bbf:0xffffffff,10,primary?0:0xffb6cfff));
            LayoutParams lp=new LayoutParams(-1,-2);lp.topMargin=dp(12);addView(button,lp);return button;
        }
        int index(RadioGroup group){
            return group.indexOfChild(group.findViewById(group.getCheckedRadioButtonId()));
        }
        void ready(boolean enabled){
            for(int i=0;i<protocols.getChildCount();i++)protocols.getChildAt(i).setEnabled(enabled);
            boolean open=enabled&&protocol!=null;
            for(int i=0;i<auth.getChildCount();i++)auth.getChildAt(i).setEnabled(open);
            for(EditText e:new EditText[]{endpoint,model,version,workspace,limit})e.setEnabled(open);
            key.setEnabled(open&&index(auth)!=HEADERS.length-1);
            save.setEnabled(open);save.setAlpha(open?1f:.55f);remove.setEnabled(open);
        }
        void clearForm(){
            auth.clearCheck();key.setText("");key.setHint("请填入密钥本身");
            for(EditText e:new EditText[]{endpoint,model,version,workspace,limit})e.setText("");
        }
        void load(Protocol requested){
            int ticket=++generation;
            clearForm();protocol=null;ready(false);remove.setVisibility(GONE);
            status.setText("正在读取本机连接…");
            IO.execute(()->{
                try{
                    Slots slots;
                    synchronized(CustomerSettings.class){slots=store.read();}
                    Protocol choice=requested==null?slots.active:requested;
                    Slot data=choice==null?null:slots.open(store.owner,choice,store.keys);
                    post(()->{
                        if(generation!=ticket||!isAttachedToWindow())return;
                        restoring=true;
                        if(choice==null)protocols.clearCheck();
                        else protocols.check(protocols.getChildAt(choice.ordinal()).getId());
                        restoring=false;
                        protocol=choice;boundVersion=slots.version();
                        claude.setVisibility(protocol==Protocol.CLAUDE?VISIBLE:GONE);
                        if(data!=null){
                            endpoint.setText(data.address);model.setText(data.model);
                            auth.check(auth.getChildAt(Arrays.asList(HEADERS).indexOf(data.header)).getId());
                            if(!data.secret.isEmpty())key.setHint("已保存，连接不变时留空沿用");
                            version.setText(data.version);workspace.setText(data.workspace);limit.setText(data.limit);
                            remove.setVisibility(VISIBLE);
                        }
                        status.setText(choice==null?"请选择协议。连接只保存到本机当前账号。":
                            slots.active==choice?"当前使用此协议。密钥不回显。":"保存并使用后才切换连接。");
                        ready(true);
                    });
                }catch(Exception error){failure(ticket,"无法读取本机连接，请检查设备密钥状态。");}
            });
        }
        void failure(int ticket,String message){
            post(()->{
                if(ticket!=generation||!isAttachedToWindow())return;
                status.setText(message);ready(true);status.requestRectangleOnScreen(new android.graphics.Rect(0,0,status.getWidth(),status.getHeight()));
            });
        }
        void commit(boolean delete){
            Protocol choice=protocol;
            if(choice==null||!isAttachedToWindow())return;
            int mode=index(auth);
            if(!delete&&mode<0){auth.getChildAt(0).requestFocus();status.setText("请选择密钥发送方式。");return;}
            Slot input=delete?null:new Slot(choice,endpoint.getText().toString(),model.getText().toString(),
                HEADERS[mode],key.getText().toString(),version.getText().toString(),
                workspace.getText().toString(),limit.getText().toString());
            String expected=boundVersion;
            int ticket=++generation;
            key.setText("");ready(false);
            IO.execute(()->{
                try{
                    synchronized(CustomerSettings.class){
                        if(generation!=ticket)return;
                        Slots slots=store.read();
                        if(!slots.version().equals(expected)){failure(ticket,"连接已变化，请重新选择协议。");return;}
                        if(delete)slots.remove(choice);
                        else{
                            Slot next=input;
                            if(input.secret.isEmpty()&&!input.header.isEmpty())
                                next=input.resolve(slots.open(store.owner,choice,store.keys));
                            if(generation!=ticket)return;
                            slots.save(store.owner,next,store.keys);
                        }
                        if(generation!=ticket)return;
                        store.write(slots);
                    }
                    post(()->{
                        if(ticket!=generation||!isAttachedToWindow())return;
                        load(choice);
                        if(onSaved!=null)onSaved.run();
                    });
                }catch(IllegalArgumentException invalid){
                    failure(ticket,"请核对 HTTPS 地址、模型 ID、鉴权和协议参数。更换连接时请重新填写密钥。");
                }catch(Exception error){failure(ticket,"本机连接未保存，请检查设备密钥状态。");}
            });
        }
    }
}
