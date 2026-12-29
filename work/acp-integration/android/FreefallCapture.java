package com.xuanjun.assist;

import android.app.*;
import android.content.Intent;
import android.graphics.*;
import android.hardware.display.*;
import android.media.*;
import android.media.projection.*;
import android.os.*;
import android.util.DisplayMetrics;
import java.io.ByteArrayOutputStream;
import java.nio.ByteBuffer;
import java.util.Arrays;
import java.util.function.BooleanSupplier;
import java.util.function.BiConsumer;

public final class FreefallCapture extends Service {
    private static final String STOP="com.xuanjun.assist.STOP";
    private static final String ID="freefall";
    private static Session current;
    private static int next=0x5100;
    private interface LocalChannel extends FreefallFrames.Channel {}
    /** Local-only v1 media consumer. No storage or socket. Only the current preview is retained. */
    public static FreefallFrames.Channel localView(BooleanSupplier authorized,
            BiConsumer<Integer,Integer> firstFrame,Runnable disconnected){
        return localView(authorized,firstFrame,disconnected,null);
    }
    public static FreefallFrames.Channel localView(BooleanSupplier authorized,
            BiConsumer<Integer,Integer> firstFrame,Runnable disconnected,android.widget.ImageView preview){
        final Handler ui=new Handler(Looper.getMainLooper());
        return new LocalChannel(){
            private volatile boolean closed;
            private volatile boolean reported;
            private final java.util.concurrent.atomic.AtomicBoolean queued=new java.util.concurrent.atomic.AtomicBoolean();
            private Bitmap shown;
            private void erase(Bitmap image){
                if(image==null||image.isRecycled())return;
                if(image.isMutable())image.eraseColor(Color.TRANSPARENT);
                image.recycle();
            }
            public boolean authorized(){return !closed&&authorized.getAsBoolean();}
            public boolean offer(byte[] packet){
                if(!authorized()||packet==null||packet.length<17||packet[0]!=1)return false;
                BitmapFactory.Options bounds=new BitmapFactory.Options();
                bounds.inJustDecodeBounds=true;
                BitmapFactory.decodeByteArray(packet,13,packet.length-13,bounds);
                int width=bounds.outWidth,height=bounds.outHeight;
                if(width<=0||height<=0||width>1280||height>1280||!"image/jpeg".equals(bounds.outMimeType))return false;
                if((reported&&preview==null)||!queued.compareAndSet(false,true))return authorized();
                BitmapFactory.Options options=new BitmapFactory.Options();
                options.inMutable=true;options.inSampleSize=1;
                if(preview!=null)while(Math.max(width,height)/options.inSampleSize>512)options.inSampleSize*=2;
                Bitmap decoded=BitmapFactory.decodeByteArray(packet,13,packet.length-13,options);
                if(decoded==null||!authorized()){
                    erase(decoded);queued.set(false);return false;
                }
                if(!ui.post(()->{
                    try{
                        if(!authorized()||(preview!=null&&!preview.isAttachedToWindow()))return;
                        if(preview!=null){
                            Bitmap previous=shown;
                            preview.setImageBitmap(decoded);
                            shown=decoded;erase(previous);
                        }
                        if(!reported){reported=true;firstFrame.accept(width,height);}
                    }finally{
                        if(shown!=decoded)erase(decoded);
                        queued.set(false);
                    }
                })){erase(decoded);queued.set(false);return false;}
                return authorized();
            }
            public void disconnect(){
                if(closed)return;
                closed=true;ui.post(()->{
                    if(preview!=null)preview.setImageDrawable(null);
                    erase(shown);shown=null;disconnected.run();
                });
            }
        };
    }
    // Main thread only. Bind one Android permission request to one live view-only session.
    public static final class Session {
        private FreefallFrames frames;
        private boolean local;
        private int request;
        private int accepted;
        private FreefallCapture running;
        public boolean active(){return current==this;}
        public boolean awaitingConsent(){return active()&&request!=0;}
        public void ask(Activity host,FreefallFrames.Channel channel){
            if(current!=null||next>0x7fff)throw new IllegalStateException();
            local=channel instanceof LocalChannel;
            frames=new FreefallFrames(channel);
            if(!frames.ready())return;
            current=this;
            request=next++;
            try {
                host.startActivityForResult(host.getSystemService(MediaProjectionManager.class)
                    .createScreenCaptureIntent(),request);
            }catch(RuntimeException denied){stop(host);}
        }
        public boolean result(Activity host,int code,int result,Intent data){
            if(code<0x5100||code>=next)return false;
            if(current!=this||code!=request)return true;
            request=0;
            if(result!=Activity.RESULT_OK||data==null||!frames.ready()){stop(host);return true;}
            try {
                accepted=code;
                if(host.startForegroundService(new Intent(host,FreefallCapture.class)
                    .putExtra("id",code).putExtra("grant",data))==null)stop(host);
            }catch(RuntimeException denied){stop(host);}
            return true;
        }
        public void stop(Activity host){
            if(current!=this)return;
            if(running!=null){running.finish();return;}
            boolean starting=accepted!=0;
            current=null;
            accepted=request=0;
            frames.close();
            if(starting)try{host.stopService(new Intent(host,FreefallCapture.class));}catch(RuntimeException ignored){}
        }
    }
    private final Handler main=new Handler(Looper.getMainLooper());
    private Session owner;
    private ImageReader reader;
    private VirtualDisplay display;
    private MediaProjection projection;
    private HandlerThread encoder;
    private long start;
    private volatile FreefallFrames live;
    private int grantId;
    public IBinder onBind(Intent i){return null;}
    private void finish(){
        main.removeCallbacksAndMessages(null);
        FreefallFrames pipe=live;
        live=null;
        if(owner!=null&&owner.frames==pipe){
            if(owner==current)current=null;
            owner.running=null;
        }
        owner=null;grantId=0;
        if(pipe!=null)try{pipe.close();}catch(RuntimeException ignored){}
        if(display!=null){try{display.release();}catch(RuntimeException ignored){}display=null;}
        if(reader!=null){try{reader.close();}catch(RuntimeException ignored){}reader=null;}
        if(projection!=null){try{projection.stop();}catch(RuntimeException ignored){}projection=null;}
        if(encoder!=null){encoder.quitSafely();encoder=null;}
        stopForeground(true);
        stopSelf();
    }
    public void onDestroy(){finish();super.onDestroy();}
    public int onStartCommand(Intent i,int flags,int id){
        if(i==null||STOP.equals(i.getAction())){
            if(i==null||live==null||grantId==i.getIntExtra("id",-1))finish();
            return START_NOT_STICKY;
        }
        if(current==null||current.accepted!=i.getIntExtra("id",-1)||current.accepted==0){
            if(live==null)stopSelf(id);
            return START_NOT_STICKY;
        }
        owner=current;
        owner.running=this;
        grantId=owner.accepted;
        owner.accepted=0;
        live=owner.frames;
        final FreefallFrames bound=live;
        try{
            NotificationManager nm=getSystemService(NotificationManager.class);
            nm.createNotificationChannel(new NotificationChannel(ID,"屏幕分享",NotificationManager.IMPORTANCE_LOW));
            PendingIntent stop=PendingIntent.getService(this,grantId,new Intent(this,FreefallCapture.class)
                .setAction(STOP).putExtra("id",grantId),PendingIntent.FLAG_IMMUTABLE);
            startForeground(5142,new Notification.Builder(this,ID).setSmallIcon(android.R.drawable.ic_menu_view)
                .setContentTitle(owner.local?"看屏仅在本机运行，未连接远端":"正在分享屏幕")
                .setOngoing(true).addAction(0,owner.local?"停止看屏":"停止分享",stop).build());
            if(!live.ready())throw new IllegalStateException();
            projection=getSystemService(MediaProjectionManager.class).getMediaProjection(
                Activity.RESULT_OK,(Intent)i.getParcelableExtra("grant"));
            projection.registerCallback(new MediaProjection.Callback(){
                public void onStop(){if(live==bound)finish();}
            },main);
            DisplayMetrics m=getResources().getDisplayMetrics();
            double scale=Math.min(1d,1280d/Math.max(m.widthPixels,m.heightPixels));
            int w=(int)(m.widthPixels*scale),h=(int)(m.heightPixels*scale);
            reader=ImageReader.newInstance(w,h,PixelFormat.RGBA_8888,2);
            encoder=new HandlerThread(ID);
            encoder.start();
            start=SystemClock.elapsedRealtime();
            reader.setOnImageAvailableListener(source->encode(source,bound),new Handler(encoder.getLooper()));
            display=projection.createVirtualDisplay(ID,w,h,m.densityDpi,
                DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR,reader.getSurface(),null,main);
            if(display==null)throw new IllegalStateException();
            main.post(new Runnable(){public void run(){
                if(live!=bound)return;
                if(!bound.ready())finish();else main.postDelayed(this,250);
            }});
        }catch(RuntimeException denied){finish();}
        return START_NOT_STICKY;
    }
    private long last;
    private static final class Scratch extends ByteArrayOutputStream{
        void wipe(){Arrays.fill(buf,(byte)0);reset();}
    }
    private void encode(ImageReader source,FreefallFrames pipe){
        if(live!=pipe)return;
        byte[] pixels=null;
        Scratch out=new Scratch();
        try(Image image=source.acquireLatestImage()){
            long now=SystemClock.elapsedRealtime();
            if(image==null||pipe==null||now-last<500||!pipe.ready())return;
            last=now;
            Image.Plane p=image.getPlanes()[0];
            int w=image.getWidth(),h=image.getHeight();
            if(p.getPixelStride()!=4)throw new IllegalStateException();
            pixels=new byte[w*h*4];
            ByteBuffer raw=p.getBuffer(),tight=ByteBuffer.wrap(pixels);
            for(int y=0;y<h;y++){
                raw.limit(raw.capacity()).position(y*p.getRowStride());
                raw.limit(raw.position()+w*4);
                tight.put(raw);
            }
            tight.flip();
            Bitmap b=Bitmap.createBitmap(w,h,Bitmap.Config.ARGB_8888);
            try {
                b.copyPixelsFromBuffer(tight);
                if(!b.compress(Bitmap.CompressFormat.JPEG,75,out))throw new IllegalStateException();
            }finally{b.eraseColor(Color.TRANSPARENT);b.recycle();}
            byte[] jpeg=out.toByteArray();
            try{if(live==pipe&&!pipe.send((now-start)/1000d,jpeg))main.post(()->{if(live==pipe)finish();});}
            finally{Arrays.fill(jpeg,(byte)0);}
        }catch(RuntimeException failure){main.post(()->{if(live==pipe)finish();});}
        finally{if(pixels!=null)Arrays.fill(pixels,(byte)0);out.wipe();}
    }
}
