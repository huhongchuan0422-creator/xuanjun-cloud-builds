package com.xuanjun.customer.review;

import android.content.Context;
import android.util.AtomicFile;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicInteger;
import javax.crypto.Cipher;
import javax.crypto.spec.GCMParameterSpec;

/** Local text drafts and a separate journal of unresolved turns. No chat history or attachments. */
final class PersonalDrafts implements ConversationList.Drafts {
    private static final ExecutorService IO=Executors.newSingleThreadExecutor(task->{
        Thread thread=new Thread(task,"U1-local-drafts");thread.setDaemon(true);return thread;
    });
    private static final AtomicInteger pending=new AtomicInteger();
    final String scope;
    private final boolean unbound;
    private final String alias;
    private final CustomerSettings.Keys keys;
    private final Storage storage;
    final Records loaded;
    private volatile Edit latest;
    private volatile boolean failed;
    interface Storage {
        byte[] read() throws IOException;
        void write(byte[] bytes) throws IOException;
    }
    static final class Records {
        final Map<UUID,String> rows=new LinkedHashMap<>();
        final Map<UUID,ConversationList.PendingText> journal=new LinkedHashMap<>();
        UUID active;
        boolean contains(UUID id){
            if(id==null)return false;
            if(rows.containsKey(id))return true;
            for(ConversationList.PendingText p:journal.values())if(id.equals(p.chat))return true;
            return false;
        }
        boolean select(UUID id){
            UUID next=contains(id)?id:null;
            if(Objects.equals(active,next))return false;
            active=next;return true;
        }
        boolean remove(UUID id){
            boolean removed=rows.remove(id)!=null;
            if(Objects.equals(active,id)&&!contains(id))active=null;
            return removed;
        }
        boolean edit(UUID id,String text){
            if(text.isEmpty())return remove(id);
            boolean changed=!text.equals(rows.put(id,text));
            return select(id)||changed;
        }
    }
    private static UUID id(DataInputStream in)throws IOException{return new UUID(in.readLong(),in.readLong());}
    private static void put(DataOutputStream out,UUID value)throws IOException{
        out.writeLong(value.getMostSignificantBits());out.writeLong(value.getLeastSignificantBits());
    }
    private static void put(DataOutputStream out,String value)throws IOException{
        byte[] data=value.getBytes(StandardCharsets.UTF_8);
        out.writeInt(data.length);out.write(data);Arrays.fill(data,(byte)0);
    }
    private static String text(DataInputStream in,byte[] plain)throws IOException{
        int size=in.readInt();
        if(size<=0||size>in.available())throw new IOException();
        String value=new String(plain,plain.length-in.available(),size,StandardCharsets.UTF_8);
        if(in.skipBytes(size)!=size)throw new IOException();
        return value;
    }
    private static final class Edit {
        final UUID id;
        final String text;
        Edit(UUID id,String text){this.id=id;this.text=text;}
    }

    static String unboundScope(String account){return "unbound-"+CustomerSettings.owner(account);}
    // Called on the model-settings worker, never in a text watcher.
    static PersonalDrafts open(Context context,String account,CustomerSettings.Selection selection) throws Exception {
        if(selection==null){
            if(!CustomerSettings.isUnbound(account))throw new IOException();
            return storage(context,account,unboundScope(account));
        }
        if(!CustomerSettings.isCurrent(context,account,selection))throw new IOException();
        return storage(context,account,selection.draftScope);
    }
    static Map<UUID,String> originals(Context context,String account,CustomerSettings.Selection selection)throws Exception{
        if(!CustomerSettings.isCurrent(context,account,selection))throw new IOException();
        return Collections.unmodifiableMap(storage(context,account,unboundScope(account)).rows());
    }
    private static PersonalDrafts storage(Context context,String account,String scope)throws Exception{
        String owner=CustomerSettings.owner(account);
        AtomicFile file=new AtomicFile(new File(context.getNoBackupFilesDir(),"personal-draft-v1-"+scope));
        return new PersonalDrafts(owner,scope,new CustomerSettings.DeviceKeys(),new Storage(){
            public byte[] read()throws IOException{
                try{return file.readFully();}
                catch(FileNotFoundException missing){
                    if(file.getBaseFile().exists())throw missing;
                    return null;
                }
            }
            public void write(byte[] data)throws IOException{
                FileOutputStream out=file.startWrite();
                try{out.write(data);file.finishWrite(out);}
                catch(IOException|RuntimeException failure){file.failWrite(out);throw failure;}
                if(!Arrays.equals(data,file.readFully()))throw new IOException();
            }
        });
    }
    PersonalDrafts(String owner,String scope,CustomerSettings.Keys keys,Storage storage)throws Exception{
        this.scope=scope;this.keys=keys;this.storage=storage;
        unbound=scope.equals("unbound-"+owner);
        alias="u1.personal.draft.v1."+owner;
        loaded=IO.submit(this::read).get();
    }
    private Cipher cipher(byte[] sealed)throws GeneralSecurityException,IOException{
        Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");
        if(sealed==null)cipher.init(Cipher.ENCRYPT_MODE,keys.get(alias,true));
        else cipher.init(Cipher.DECRYPT_MODE,keys.get(alias,false),new GCMParameterSpec(128,sealed,0,12));
        cipher.updateAAD((alias+"."+scope).getBytes(StandardCharsets.UTF_8));
        return cipher;
    }
    private Records read()throws Exception{
        Records result=new Records();
        byte[] data=storage.read();
        if(data==null)return result;
        if(data.length<28)throw new IOException();
        byte[] plain=cipher(data).doFinal(data,12,data.length-12);
        try{
            DataInputStream in=new DataInputStream(new ByteArrayInputStream(plain));
            if(in.readBoolean())result.active=id(in);
            int rows=in.readInt();
            if(rows<0)throw new IOException();
            for(int i=0;i<rows;i++)if(result.rows.put(id(in),text(in,plain))!=null)throw new IOException();
            while(in.available()>0){
                UUID request=id(in);
                ConversationList.PendingText pending=new ConversationList.PendingText(request,id(in),in.readUTF(),text(in,plain));
                if(result.journal.put(request,pending)!=null)throw new IOException();
            }
            if(result.active!=null&&!result.contains(result.active))throw new IOException();
            return result;
        }finally{Arrays.fill(plain,(byte)0);}
    }
    private void write(Records records)throws Exception{
        ByteArrayOutputStream output=new ByteArrayOutputStream();
        DataOutputStream out=new DataOutputStream(output);
        out.writeBoolean(records.active!=null);
        if(records.active!=null)put(out,records.active);
        out.writeInt(records.rows.size());
        for(Map.Entry<UUID,String> item:records.rows.entrySet()){
            put(out,item.getKey());put(out,item.getValue());
        }
        for(ConversationList.PendingText item:records.journal.values()){
            put(out,item.request);put(out,item.chat);out.writeUTF(item.digest);put(out,item.question);
        }
        Cipher cipher=cipher(null);
        byte[] iv=cipher.getIV();
        if(iv.length!=12)throw new GeneralSecurityException();
        byte[] plain=output.toByteArray();
        try{
            byte[] data=Arrays.copyOf(iv,12+cipher.getOutputSize(plain.length));
            int count=cipher.doFinal(plain,0,plain.length,data,12);
            storage.write(count+12==data.length?data:Arrays.copyOf(data,count+12));
        }finally{Arrays.fill(plain,(byte)0);}
    }
    private void change(java.util.function.Predicate<Records> update,Runnable unavailable){
        change(null,update,unavailable);
    }
    private void change(Edit edit,java.util.function.Predicate<Records> update,Runnable unavailable){
        pending.incrementAndGet();
        IO.execute(()->{
            try{
                Edit newer=latest;
                if(edit!=null&&newer!=null&&newer!=edit&&newer.id.equals(edit.id))return;
                Records records=read();
                if(update.test(records))write(records);
                if(edit!=null&&latest==edit)latest=null;
                failed=false;
            }catch(Exception error){
                if(!failed)unavailable.run();
                failed=true;
            }finally{pending.decrementAndGet();}
        });
    }
    public String scope(){return scope;}
    public UUID selected(){return loaded.active;}
    public Map<UUID,String> rows(){return loaded.rows;}
    public Collection<ConversationList.PendingText> unresolved(){return loaded.journal.values();}
    public void edit(UUID id,String text,Runnable unavailable){
        Edit edit=new Edit(id,text);latest=edit;
        change(edit,records->records.edit(id,edit.text),unavailable);
    }
    public void select(UUID id,Runnable unavailable){
        latest=null;
        change(records->records.select(id),unavailable);
    }
    public void remove(UUID id,Runnable unavailable){
        latest=null;
        change(records->records.remove(id),unavailable);
    }
    // Must complete on the sending worker before transport dispatch. Failure leaves the turn unsent.
    public boolean beforeSend(ConversationList.PendingText turn){
        if(unbound)return false;
        try{
            return IO.submit(()->{
                Records records=read();
                if(records.journal.containsKey(turn.request))return false;
                records.rows.remove(turn.chat,turn.question);
                records.journal.put(turn.request,turn);
                write(records);
                return true;
            }).get();
        }catch(Exception unavailable){return false;}
    }
    public void resolve(UUID request,boolean confirmedUnsent,Runnable unavailable){
        change(records->{
            ConversationList.PendingText turn=records.journal.get(request);
            if(turn==null)return false;
            if(confirmedUnsent){
                String other=records.rows.putIfAbsent(turn.chat,turn.question);
                if(other!=null&&!other.equals(turn.question))return false;
            }
            records.journal.remove(request);
            if(!records.contains(records.active))records.active=null;
            return true;
        },unavailable);
    }
    static boolean busy(){return pending.get()>0;}
    static void onStop(){
        if(!busy())return;
        try{IO.submit(()->{}).get(800,TimeUnit.MILLISECONDS);}
        catch(InterruptedException interrupted){Thread.currentThread().interrupt();}
        catch(TimeoutException|ExecutionException pendingWrite){/* Writes continue on the same serial worker. */}
    }
}
