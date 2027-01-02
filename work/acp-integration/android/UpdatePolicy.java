package com.xuanjun.mobile;

import java.io.IOException;
import java.io.InputStream;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.Arrays;

final class UpdatePolicy {
    static final long MAX_BYTES=256L*1024*1024;
    static boolean ready(boolean resumed,boolean focused,boolean busy,boolean editing){
        return resumed&&focused&&!busy&&!editing;
    }
    static boolean available(String app, long current, String product, long next, long bytes, String hash) {
        return app.equals(product) && next>current && next<=2100000000L && bytes>0 && bytes<=MAX_BYTES
                && hash!=null && hash.matches("[a-f0-9]{64}");
    }
    static boolean matchesArchive(String expectedPackage,long expectedVersion,String packageName,long packageVersion,
                                  byte[][] installedSigners,byte[][] archiveSigners){
        return expectedPackage.equals(packageName)&&expectedVersion==packageVersion&&
            installedSigners!=null&&installedSigners.length>0&&Arrays.deepEquals(installedSigners,archiveSigners);
    }
    static boolean verify(InputStream stream,long expected,String hash) throws IOException {
        try{
            MessageDigest digest=MessageDigest.getInstance("SHA-256");
            byte[] block=new byte[65536];
            long bytes=0;
            for(int n;(n=stream.read(block))!=-1;){
                bytes+=n;
                if(bytes>expected)return false;
                digest.update(block,0,n);
            }
            if(bytes!=expected)return false;
            StringBuilder hex=new StringBuilder();
            for(byte value:digest.digest())hex.append(String.format("%02x",value&255));
            return hex.toString().equals(hash);
        }catch(NoSuchAlgorithmException impossible){throw new AssertionError(impossible);}
    }
}
