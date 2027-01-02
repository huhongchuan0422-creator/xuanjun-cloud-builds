package com.xuanjun.customer.review;

import android.content.Context;
import android.util.AtomicFile;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import javax.crypto.Cipher;
import javax.crypto.spec.GCMParameterSpec;

/** On-device copies of explicitly selected business drafts. */
final class DeliveryBackup {
    static final class Copy {
        final UUID id;
        final long createdAt;
        Copy(UUID id,long createdAt){this.id=id;this.createdAt=createdAt;}
    }
    private final File directory;
    private final String alias;

    DeliveryBackup(Context context,String account)throws Exception{
        String owner=CustomerSettings.owner(account);
        directory=new File(context.getNoBackupFilesDir(),"delivery-v1-"+owner);
        alias="u1.delivery.v1."+owner;
    }
    static Map<UUID,String> drafts(Context context,String account)throws Exception{
        return PersonalDrafts.open(context,account,CustomerSettings.current(context,account)).rows();
    }
    List<Copy> copies()throws IOException{
        List<Copy> copies=new ArrayList<>();
        if(!directory.exists())return copies;
        File[] files=directory.listFiles();
        if(files==null)throw new IOException("Cannot read backup directory");
        for(File file:files){
            if(!file.isFile())continue;
            try{copies.add(new Copy(UUID.fromString(file.getName()),file.lastModified()));}
            catch(IllegalArgumentException ignored){/* Ignore uncommitted copies. */}
        }
        copies.sort(Comparator.comparingLong((Copy copy)->copy.createdAt).reversed());
        return copies;
    }
    void create(String draft)throws Exception{
        if(draft.isEmpty())throw new IOException("Empty draft");
        if(!directory.isDirectory()&&!directory.mkdir())throw new IOException("Cannot create backup directory");
        UUID id=UUID.randomUUID();
        File target=new File(directory,id.toString());
        if(target.exists())throw new IOException("Backup already exists");
        AtomicFile file=new AtomicFile(target);
        byte[] plain=draft.getBytes(StandardCharsets.UTF_8);
        try{
            Cipher cipher=cipher(id,null);
            byte[] encrypted=cipher.doFinal(plain);
            FileOutputStream out=file.startWrite();
            try{
                out.write(cipher.getIV());
                out.write(encrypted);
                file.finishWrite(out);
            }catch(IOException|RuntimeException failure){
                file.failWrite(out);
                throw failure;
            }
            if(!draft.equals(read(id)))throw new IOException("Backup verification failed");
        }finally{
            Arrays.fill(plain,(byte)0);
        }
    }
    String read(UUID id)throws Exception{
        byte[] data=new AtomicFile(new File(directory,id.toString())).readFully();
        if(data.length<28)throw new IOException("Invalid backup");
        byte[] plain=cipher(id,data).doFinal(data,12,data.length-12);
        try{return new String(plain,StandardCharsets.UTF_8);}
        finally{Arrays.fill(plain,(byte)0);}
    }
    private Cipher cipher(UUID id,byte[] encrypted)throws Exception{
        Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");
        CustomerSettings.DeviceKeys keys=new CustomerSettings.DeviceKeys();
        if(encrypted==null)cipher.init(Cipher.ENCRYPT_MODE,keys.get(alias,true));
        else cipher.init(Cipher.DECRYPT_MODE,keys.get(alias,false),new GCMParameterSpec(128,encrypted,0,12));
        cipher.updateAAD((alias+"."+id).getBytes(StandardCharsets.UTF_8));
        return cipher;
    }
}
