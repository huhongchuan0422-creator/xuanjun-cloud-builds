package com.xuanjun.mobile;
import android.graphics.*;
import ai.onnxruntime.*;
import java.util.*;
import java.nio.FloatBuffer;
import java.io.*;
import android.os.SystemClock;

// Android CPU adapter for the Xuanjun OCR Gateway pinned RapidOCR models.
// One detection pass; correct text lines individually, without rotating and rereading a whole page.
public final class DeviceOcr implements AutoCloseable {
    final OrtEnvironment env;
    final OrtSession det,cls,rec;
    final String[] alphabet;
    public static final String[] FILES={"PP-OCRv6_det_small.onnx","ch_ppocr_mobile_v2.0_cls_mobile.onnx","PP-OCRv6_rec_small.onnx"};
    public DeviceOcr(File dir)throws Exception{
        this(dir,null);
    }
    public DeviceOcr(android.content.res.AssetManager assets)throws Exception{
        this(null,assets);
    }
    private OrtSession load(File dir,android.content.res.AssetManager assets,int i,OrtSession.SessionOptions opt)throws Exception{
        if(assets==null)return env.createSession(new File(dir,FILES[i]).getPath(),opt);
        try(InputStream in=assets.open("ocr/"+FILES[i]);ByteArrayOutputStream buf=new ByteArrayOutputStream()){
            byte[] chunk=new byte[32768];int n;
            while((n=in.read(chunk))!=-1)buf.write(chunk,0,n);
            return env.createSession(buf.toByteArray(),opt);
        }
    }
    private DeviceOcr(File dir,android.content.res.AssetManager assets)throws Exception{
        env=OrtEnvironment.getEnvironment();
        try(OrtSession.SessionOptions opt=new OrtSession.SessionOptions()){
            opt.setIntraOpNumThreads(3);
            opt.setInterOpNumThreads(1);
            det=load(dir,assets,0,opt);
            cls=load(dir,assets,1,opt);
            rec=load(dir,assets,2,opt);
        }
        alphabet=rec.getMetadata().getCustomMetadata().get("character").split("\n");
        if(alphabet.length!=18708)throw new IOException("dictionary");
    }
    public void close()throws OrtException{rec.close();cls.close();det.close();}
    float[] predict(OrtSession model, Bitmap bitmap, int width,int height,int pad) throws OrtException {
        Bitmap scaled=Bitmap.createScaledBitmap(bitmap,width,height,true);
        int[] pixels=new int[width*height];
        scaled.getPixels(pixels,0,width,0,0,width,height);
        if(scaled!=bitmap)scaled.recycle();
        int n=pad*height;
        float[] input=new float[3*n];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            int v=pixels[y*width+x],k=y*pad+x;
            input[k]=(v&255)/127.5f-1;
            input[n+k]=((v>>8)&255)/127.5f-1;
            input[2*n+k]=((v>>16)&255)/127.5f-1;
        }
        try(OnnxTensor tensor=OnnxTensor.createTensor(env,FloatBuffer.wrap(input),new long[]{1,3,height,pad});
            OrtSession.Result result=model.run(Collections.singletonMap("x",tensor))){
            FloatBuffer b=((OnnxTensor)result.get(0)).getFloatBuffer();
            float[] out=new float[b.remaining()];b.get(out);return out;
        }
    }
    static Bitmap crop(Bitmap src,int[] q,int count,int w,int h){
        double xx=0,yy=0,xy=0,x=0,y=0;
        for(int i=0;i<count;i++){double a=q[i]%w,b=q[i]/w;x+=a;y+=b;xx+=a*a;xy+=a*b;yy+=b*b;}
        xx-=x*x/count;yy-=y*y/count;xy-=x*y/count;
        double angle=.5*Math.atan2(2*xy,xx-yy);
        double c=Math.cos(angle),s=Math.sin(angle);
        double left=1e9,right=-1e9,top=1e9,bottom=-1e9;
        for(int i=0;i<count;i++){
            double a=q[i]%w,b=q[i]/w,u=a*c+b*s,v=-a*s+b*c;
            left=Math.min(u,left);right=Math.max(u,right);top=Math.min(v,top);bottom=Math.max(v,bottom);
        }
        double height=bottom-top+1, width=right-left+1;
        if(height<3||width<8)return null;
        double p=.71*width*height/(width+height);
        int outW=Math.max(1,(int)Math.round((width+2*p)*48/(height+2*p)));
        if(outW>2048)return null;
        Bitmap line=Bitmap.createBitmap(outW,48,Bitmap.Config.ARGB_8888);
        Canvas canvas=new Canvas(line);canvas.drawColor(Color.WHITE);
        canvas.scale((float)(outW/(width+2*p)),(float)(48/(height+2*p)));
        canvas.translate((float)(p-left),(float)(p-top));
        canvas.rotate((float)-Math.toDegrees(angle));
        canvas.scale((float)w/src.getWidth(),(float)h/src.getHeight());
        canvas.drawBitmap(src,0,0,new Paint(Paint.FILTER_BITMAP_FLAG));
        return line;
    }
    public long detectMs,orientMs,readMs;
    public synchronized List<String> read(Bitmap src)throws OrtException{
        long start=SystemClock.elapsedRealtime();
        double factor=960.0/Math.max(src.getWidth(),src.getHeight());
        int w=Math.max(32,32*(int)Math.round(src.getWidth()*factor/32)),h=Math.max(32,32*(int)Math.round(src.getHeight()*factor/32));
        float[] score=predict(det,src,w,h,w);
        if(score.length!=w*h)throw new IllegalStateException("map");
        int[] q=new int[w*h];
        List<String> lines=new ArrayList<>();
        detectMs=SystemClock.elapsedRealtime()-start;orientMs=readMs=0;
        for(int i=0;i<score.length;i++){
            if(score[i]<.3f)continue;
            q[0]=i;int count=1;double sum=score[i];score[i]=0;
            for(int k=0;k<count;k++){
                int a=q[k]%w,b=q[k]/w;
                for(int u=Math.max(0,a-1);u<=Math.min(w-1,a+1);u++)for(int v=Math.max(0,b-1);v<=Math.min(h-1,b+1);v++){
                    int j=v*w+u;if(score[j]>=.3f){q[count++]=j;sum+=score[j];score[j]=0;}
                }
            }
            if(count<25||sum/count<.5)continue;
            Bitmap line=crop(src,q,count,w,h);
            if(line==null)continue;
            long t=SystemClock.elapsedRealtime();
            float[] orientation=predict(cls,line,Math.min(192,line.getWidth()),48,192);
            if(orientation[1]>.9){
                Matrix rotation=new Matrix();rotation.setRotate(180);
                Bitmap prev=line;line=Bitmap.createBitmap(prev,0,0,prev.getWidth(),48,rotation,true);prev.recycle();
            }
            orientMs+=SystemClock.elapsedRealtime()-t;
            int len=line.getWidth();t=SystemClock.elapsedRealtime();
            float[] output=predict(rec,line,len,48,Math.max(320,len));line.recycle();
            StringBuilder sb=new StringBuilder();int last=-1;
            for(int j=0;j<output.length;j+=18710){
                int best=0;
                for(int k=1;k<18710;k++)if(output[j+k]>output[j+best])best=k;
                if(best!=0 && best!=last)sb.append(best==18709?" ":alphabet[best-1]);
                last=best;
            }
            if(sb.length()>0)lines.add(sb.toString());
            readMs+=SystemClock.elapsedRealtime()-t;
        }
        return lines;
    }
}

