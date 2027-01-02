package com.xuanjun.customer.review;

import android.content.Context;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.AtomicFile;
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
import java.security.Key;
import java.security.KeyStore;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

/** One current account's server-verified session, stored only on this installation. */
final class NativeSessionStore {
    private static final String STORE = "AndroidKeyStore";
    private static final String ALIAS = "xuanjun.u1.center.session.v1";
    private static final byte[] PURPOSE = "xuanjun:u1:customer-session:v1".getBytes(StandardCharsets.UTF_8);
    private static final int NONCE_BYTES = 12;
    private static final int TAG_BITS = 128;
    private static final int MAX_SEALED = 4096;
    static final long MAX_SESSION_SECONDS = 720L * 60 * 60;

    static final class State {
        final String account, cookie, csrf;
        final long verifiedAt, expiresAt;
        final boolean cookieOnly;

        State(String account, String cookie, String csrf, long verifiedAt, long expiresAt) throws IOException {
            this(account,cookie,csrf,verifiedAt,expiresAt,false);
        }

        State(String account, String cookie, String csrf, long verifiedAt, long expiresAt, boolean cookieOnly) throws IOException {
            if (account == null || account.isEmpty() || account.length() > 128 ||
                    account.chars().anyMatch(Character::isISOControl) ||
                    !token(cookie) || !token(csrf) || verifiedAt <= 0 || expiresAt <= verifiedAt ||
                    expiresAt - verifiedAt > MAX_SESSION_SECONDS) {
                throw new IOException("Invalid verified session");
            }
            this.account = account;
            this.cookie = cookie;
            this.csrf = csrf;
            this.verifiedAt = verifiedAt;
            this.expiresAt = expiresAt;
            this.cookieOnly = cookieOnly;
        }

        boolean usableAt(long now) {
            return now >= verifiedAt && now < expiresAt;
        }

        private static boolean token(String value) {
            return value != null && value.length() <= 512 && value.matches("[A-Za-z0-9_-]+");
        }
    }

    private static AtomicFile file(Context context) {
        return new AtomicFile(new File(context.getNoBackupFilesDir(), "u1-center-session-v1"));
    }

    static synchronized State read(Context context, long now) throws GeneralSecurityException, IOException {
        AtomicFile storage = file(context);
        byte[] bytes;
        try {
            bytes = storage.readFully();
        } catch (FileNotFoundException missing) {
            return null;
        }
        try {
            State state = open(existingKey(), bytes);
            if (state.usableAt(now)) return state;
            storage.delete();
            return null;
        } finally {
            Arrays.fill(bytes, (byte) 0);
        }
    }

    static synchronized void write(Context context, State state, long now)
            throws GeneralSecurityException, IOException {
        if (!state.usableAt(now)) throw new IOException("Verified session is no longer usable");
        AtomicFile storage = file(context);
        byte[] encoded = seal(findOrCreateKey(), state);
        try {
            FileOutputStream output = storage.startWrite();
            try {
                output.write(encoded);
                storage.finishWrite(output);
            } catch (IOException | RuntimeException error) {
                storage.failWrite(output);
                throw error;
            }
        } finally {
            Arrays.fill(encoded, (byte) 0);
        }
    }

    static synchronized void clear(Context context) {
        file(context).delete();
    }

    // Saving a password and retaining a revocable server session are independent.
    // The email can be restored without decrypting the password on launch.
    private static final byte[] LOGIN_NAME="xuanjun:u1:login-name:v1".getBytes(StandardCharsets.UTF_8);
    private static AtomicFile loginFile(Context context) {
        return new AtomicFile(new File(context.getNoBackupFilesDir(),"u1-login-v1"));
    }
    private static byte[] passwordScope(String email) {
        return ("xuanjun:u1:login-password:v1:"+email).getBytes(StandardCharsets.UTF_8);
    }
    static synchronized void rememberLogin(Context context,String email,String password)
            throws GeneralSecurityException, IOException {
        if(email.isEmpty()||password.isEmpty())throw new IOException("Missing sign-in fields");
        SecretKey key=findOrCreateKey();
        byte[] name=encrypt(key,email.getBytes(StandardCharsets.UTF_8),LOGIN_NAME);
        byte[] value=encrypt(key,password.getBytes(StandardCharsets.UTF_8),passwordScope(email));
        if(name.length>MAX_SEALED||value.length>MAX_SEALED)throw new IOException("Invalid saved sign-in");
        AtomicFile file=loginFile(context);
        FileOutputStream raw=file.startWrite();
        try {
            DataOutputStream out=new DataOutputStream(raw);
            out.writeInt(name.length);out.write(name);out.write(value);out.flush();
            file.finishWrite(raw);
        } catch(IOException|RuntimeException failure) {
            file.failWrite(raw);throw failure;
        }
    }
    private static String loginValue(Context context,String email) throws IOException,GeneralSecurityException {
        byte[] data=loginFile(context).readFully();
        try(DataInputStream in=new DataInputStream(new ByteArrayInputStream(data))) {
            int n=in.readInt();
            if(n<=0||n>MAX_SEALED||n>=in.available())throw new IOException("Invalid login record");
            byte[] name=new byte[n];in.readFully(name);
            SecretKey key=existingKey();
            byte[] plain=decrypt(key,name,LOGIN_NAME);
            String address;
            try{address=new String(plain,StandardCharsets.UTF_8);}
            finally{Arrays.fill(plain,(byte)0);}
            if(email==null)return address;
            if(!email.equals(address))throw new IOException("Saved account changed");
            byte[] value=new byte[in.available()];in.readFully(value);
            plain=decrypt(key,value,passwordScope(address));
            try{return new String(plain,StandardCharsets.UTF_8);}
            finally{Arrays.fill(plain,(byte)0);}
        }
    }
    static synchronized String savedAddress(Context context) throws IOException,GeneralSecurityException {
        try{return loginValue(context,null);}
        catch(FileNotFoundException missing){return "";}
    }
    static synchronized String passwordForLogin(Context context,String email) throws IOException,GeneralSecurityException {
        if(email==null||email.isEmpty())throw new IOException("Missing account");
        return loginValue(context,email);
    }
    static synchronized void forgetLogin(Context context) {
        loginFile(context).delete();
    }

    static final class EnterpriseCreation {
        final String request, name;
        EnterpriseCreation(String request,String name) throws IOException {
            if(request==null||!request.matches("[0-9a-f]{32}")||name==null||name.trim().isEmpty()||
                    name.codePointCount(0,name.length())>80||name.codePoints().anyMatch(Character::isISOControl))
                throw new IOException("Invalid enterprise creation record");
            this.request=request;this.name=name;
        }
    }

    private static byte[] enterpriseCreationScope(String account){
        return ("xuanjun:u1:enterprise-creation:v1:"+CustomerSettings.owner(account)).getBytes(StandardCharsets.UTF_8);
    }

    private static AtomicFile enterpriseCreationFile(Context context,String account){
        return new AtomicFile(new File(context.getNoBackupFilesDir(),"enterprise-creation-v1-"+CustomerSettings.owner(account)));
    }

    static synchronized EnterpriseCreation readEnterpriseCreation(Context context,String account)
            throws GeneralSecurityException,IOException {
        AtomicFile file=enterpriseCreationFile(context,account);
        byte[] data;
        try{data=file.readFully();}
        catch(FileNotFoundException missing){
            if(file.getBaseFile().exists())throw missing;
            return null;
        }
        byte[] plain=decrypt(existingKey(),data,enterpriseCreationScope(account));
        try(DataInputStream fields=new DataInputStream(new ByteArrayInputStream(plain))){
            EnterpriseCreation value=new EnterpriseCreation(fields.readUTF(),fields.readUTF());
            if(fields.available()!=0)throw new IOException("Unexpected enterprise creation fields");
            return value;
        }finally{Arrays.fill(plain,(byte)0);}
    }

    static synchronized void saveEnterpriseCreation(Context context,String account,String request,String name)
            throws GeneralSecurityException,IOException {
        if(readEnterpriseCreation(context,account)!=null)throw new IOException("An enterprise creation is pending");
        EnterpriseCreation value=new EnterpriseCreation(request,name);
        ByteArrayOutputStream raw=new ByteArrayOutputStream();
        try(DataOutputStream output=new DataOutputStream(raw)){
            output.writeUTF(value.request);output.writeUTF(value.name);
        }
        byte[] data=encrypt(findOrCreateKey(),raw.toByteArray(),enterpriseCreationScope(account));
        AtomicFile file=enterpriseCreationFile(context,account);
        FileOutputStream out=file.startWrite();
        try{out.write(data);file.finishWrite(out);}
        catch(IOException|RuntimeException error){file.failWrite(out);throw error;}
        if(!Arrays.equals(data,file.readFully()))throw new IOException("Enterprise creation record not persisted");
    }

    static synchronized void clearEnterpriseCreation(Context context,String account,String request)
            throws GeneralSecurityException,IOException {
        EnterpriseCreation saved=readEnterpriseCreation(context,account);
        if(saved!=null&&saved.request.equals(request))enterpriseCreationFile(context,account).delete();
    }

    private static KeyStore keyStore() throws GeneralSecurityException, IOException {
        KeyStore keys = KeyStore.getInstance(STORE);
        keys.load(null);
        return keys;
    }

    private static SecretKey existingKey() throws GeneralSecurityException, IOException {
        Key key = keyStore().getKey(ALIAS, null);
        if (!(key instanceof SecretKey)) throw new GeneralSecurityException("Session key unavailable");
        return (SecretKey) key;
    }

    private static SecretKey findOrCreateKey() throws GeneralSecurityException, IOException {
        KeyStore keys = keyStore();
        if (keys.containsAlias(ALIAS)) {
            Key key = keys.getKey(ALIAS, null);
            if (!(key instanceof SecretKey)) throw new GeneralSecurityException("Invalid session key");
            return (SecretKey) key;
        }
        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, STORE);
        generator.init(new KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setKeySize(256)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setRandomizedEncryptionRequired(true)
                .build());
        return generator.generateKey();
    }

    static byte[] seal(SecretKey key, State state) throws GeneralSecurityException, IOException {
        ByteArrayOutputStream encoded = new ByteArrayOutputStream();
        DataOutputStream fields = new DataOutputStream(encoded);
        fields.writeUTF(state.account);
        fields.writeUTF(state.cookie);
        fields.writeUTF(state.csrf);
        fields.writeLong(state.verifiedAt);
        fields.writeLong(state.expiresAt);
        if(state.cookieOnly)fields.writeBoolean(true);
        return encrypt(key,encoded.toByteArray(),PURPOSE);
    }

    private static byte[] encrypt(SecretKey key,byte[] plain,byte[] purpose) throws GeneralSecurityException {
        try {
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.ENCRYPT_MODE, key);
            cipher.updateAAD(purpose);
            byte[] nonce = cipher.getIV();
            if (nonce.length != NONCE_BYTES) throw new GeneralSecurityException("Invalid session nonce");
            byte[] ciphertext = cipher.doFinal(plain);
            byte[] result = Arrays.copyOf(nonce, NONCE_BYTES + ciphertext.length);
            System.arraycopy(ciphertext, 0, result, NONCE_BYTES, ciphertext.length);
            return result;
        } finally {
            Arrays.fill(plain, (byte) 0);
        }
    }

    static State open(SecretKey key, byte[] encoded) throws GeneralSecurityException, IOException {
        byte[] plain=decrypt(key,encoded,PURPOSE);
        try (DataInputStream fields = new DataInputStream(new ByteArrayInputStream(plain))) {
            String account=fields.readUTF(),cookie=fields.readUTF(),csrf=fields.readUTF();
            long verified=fields.readLong(),expires=fields.readLong();
            boolean cookieOnly=fields.available()==1&&fields.readBoolean();
            State state = new State(account,cookie,csrf,verified,expires,cookieOnly);
            if (fields.available() != 0) throw new IOException("Unexpected session fields");
            return state;
        } finally {
            Arrays.fill(plain, (byte) 0);
        }
    }

    private static byte[] decrypt(SecretKey key,byte[] encoded,byte[] purpose)
            throws GeneralSecurityException,IOException {
        if (encoded.length <= NONCE_BYTES + TAG_BITS / 8 || encoded.length > MAX_SEALED)
            throw new IOException("Invalid encrypted session size");
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE, key, new GCMParameterSpec(TAG_BITS, encoded, 0, NONCE_BYTES));
        cipher.updateAAD(purpose);
        return cipher.doFinal(encoded,NONCE_BYTES,encoded.length-NONCE_BYTES);
    }
}
