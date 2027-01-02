package com.xuanjun.assist;

import java.nio.ByteBuffer;
import java.util.Arrays;

/** Freefall v0.3.0 protocol v1 x-media. No commands, audio, storage or retries. */
public final class FreefallFrames implements AutoCloseable {
    public interface Channel {
        // Bound to one authorized session. Check current scope and connection on every offer.
        boolean authorized();
        // Offer synchronously without blocking. The byte array expires on return.
        boolean offer(byte[] binary);
        void disconnect();
    }
    private Channel channel;
    private long sequence;
    private double last = -1;
    public FreefallFrames(Channel channel){this.channel=channel;}
    public synchronized boolean ready(){
        if(channel==null)return false;
        if(channel.authorized())return true;
        close();
        return false;
    }
    public synchronized boolean send(double seconds,byte[] jpeg){
        if(!ready())return false;
        if(!Double.isFinite(seconds)||seconds<0||seconds<=last||sequence>0xffffffffL||
           jpeg==null||jpeg.length<4||jpeg.length>4194304||jpeg[0]!=-1||jpeg[1]!=-40||
           jpeg[jpeg.length-2]!=-1||jpeg[jpeg.length-1]!=-39)return false;
        last=seconds;
        byte[] packet=ByteBuffer.allocate(13+jpeg.length).put((byte)1).putDouble(seconds)
            .putInt((int)sequence++).put(jpeg).array();
        try {
            if(channel.offer(packet))return true;
            close();
            return false;
        } catch(RuntimeException failure){close();throw failure;}
        finally{Arrays.fill(packet,(byte)0);}
    }
    public synchronized void close(){
        Channel c=channel;
        channel=null;
        if(c!=null)c.disconnect();
    }
}
