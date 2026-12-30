package com.xuanjun.customer.review;

import android.content.Context;
import android.graphics.*;
import android.util.JsonReader;
import android.view.*;
import java.io.*;
import java.util.ArrayList;
import java.util.Arrays;

// General app review: empty-home embeds the desktop orbit, overview adds app=1.
// Geometry uses the 390 CSS-pixel viewport. The workspace owns the header and tabs.
final class OrbitPanel extends View {
    private static final int PALE=0xffb3c6df, MUTED=0xff9db5ce, WHITE=0xffecf5ff,
        EDGE=0xff203551, MINT=0xff52ebbd, BLUE=0xff62b9ff, SIDE=300, TW=1800, TH=900;
    private static final double RAD=Math.PI/180;
    private static final String PENDING="待核", WAITING="等待正式全中心数据", RUNNING="调度中心 · 执行中";
    private static final String[] LABELS={"累计服务用户","覆盖国家","累计有效工作量","自动完成率","共享能力"};
    private static final int[] TINTS={0xff66e5ff,0xff739aff,0xff66e4f7,0xff62eec3,0xffb4a1ff};
    private static final String[] STATS={"项目总数","登记任务","任务切片","完成任务","健康完成","当前卡点","工作台已解决","送达至领取","领取至交付","会诊至恢复"};
    private static final String[] WORK={"市场营销","客户服务","产品研发","运营","维护"};
    static final class ChartData {
        final String label,completion;
        final int[] share,growth;
        ChartData(String label,String completion,int[] share,int[] growth){
            this.label=label;this.completion=completion;
            this.share=share.clone();this.growth=growth.clone();
        }
    }
    private static final String[] REGIONS={"北美洲","欧洲","南美洲","亚洲","非洲","大洋洲"};
    private static final double[] REGION_COORDS={-101,44,20,52,-60,-14,85,45,18,9,139,-26};
    private static final String[] COUNTRIES={"中国","印度","俄罗斯","英国","法国","美国","加拿大","巴西","澳大利亚","埃及","南非","日本"};
    private static final double[] COUNTRY_COORDS={102,35,79,22,91,60,-2,55,3,47,-101,38,-106,56,-52,-13,134,-26,30,27,24,-29,138,37};
    private static final String[] CITIES={"北京","上海","重庆","广州","香港","伦敦","巴黎","华盛顿","纽约","东京","新加坡","悉尼","柏林","多伦多"};
    private static final double[] CITY_COORDS={116.4,39.9,121.47,31.23,106.55,29.56,113.26,23.13,114.17,22.32,-.13,51.5,2.35,48.86,-77.04,38.9,-74,40.71,139.69,35.68,103.82,1.35,151.21,-33.87,13.4,52.52,-79.38,43.65};
    private final boolean full;
    private final ChartData sample;
    private final Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG);
    private final Path path=new Path();
    private final Bitmap brand,earth;
    private final int[] texture=new int[TW*TH],surface=new int[SIDE*SIDE];
    private final int[] row=new int[SIDE*SIDE];
    private final float[] column=new float[SIDE*SIDE],light=new float[SIDE*SIDE];
    private final float[] stars=new float[330*3];
    private final float[] occupied=new float[10];
    private final RectF statusBounds=new RectF(),activityBounds=new RectF(),mapTextBounds=new RectF();
    private final android.graphics.Rect glyphBounds=new android.graphics.Rect();
    private final float globeTop,mapTop,mid,radius,chartTop,buttonsY;
    private final ColorFilter whiteInk=new ColorMatrixColorFilter(new float[]{
        0,0,0,0,255, 0,0,0,0,255, 0,0,0,0,255,
        -.34016f,-1.14432f,-.11552f,1.3f,0});
    private final Shader background,backgroundLight;
    private static volatile float[][] sharedBorders;
    private boolean playing=true,dragging,dirty=true;
    private float x0,y0,zoom=1;
    private long last,elapsed,hold;
    // The settled view of the reference route is Washington, not a fixed screen label.
    private double lon=-77.04,lat=38.9,lastLongitude=Double.NaN;
    private double cr,sr,cp,sp;
    private float globeRadius;

    private Bitmap read(String file,int sampleSize){
        try(InputStream input=getContext().getAssets().open("orbit/"+file)){
            BitmapFactory.Options opts=new BitmapFactory.Options();
            opts.inSampleSize=sampleSize;
            return BitmapFactory.decodeStream(input,null,opts);
        }catch(IOException ex){throw new IllegalStateException(ex);}
    }

    OrbitPanel(Context context,boolean overview,ChartData sample){
        super(context);
        this.sample=sample;full=overview;
        globeTop=full?263:224;
        float height=full?292.5f:249.6f;
        float canvasHeight=full?height-80:height*1.04f;
        mid=globeTop+(full?0:-height*.04f)+canvasHeight*.467f;
        radius=canvasHeight*.37f;
        mapTop=globeTop+height-(full?28:32);
        buttonsY=globeTop+height-(full?51.5f:56);
        ink(WHITE);pen.setFakeBoldText(true);
        pen.setTextSize(full?17:15);
        labelBounds(statusBounds,PENDING,full?18:195,buttonsY-(full?6:3),!full,3);
        pen.setTextSize(full?12:10);
        labelBounds(activityBounds,RUNNING,full?18:195,buttonsY+(full?11:13),!full,3);
        chartTop=globeTop+height+16;
        background=new LinearGradient(0,0,850,396,new int[]{0xff070f20,0xff050b19,0xff071021},
            new float[]{0,.46f,1},Shader.TileMode.CLAMP);
        backgroundLight=new RadialGradient(195,465,264,0x520a244d,0x000a244d,Shader.TileMode.CLAMP);
        brand=read("brand.png",4);
        Bitmap image=read("earth-daymap.jpg",1);
        Bitmap scaled=Bitmap.createScaledBitmap(image,TW,TH,true);
        scaled.getPixels(texture,0,TW,0,0,TW,TH);
        if(image!=scaled)image.recycle();
        scaled.recycle();
        earth=Bitmap.createBitmap(SIDE,SIDE,Bitmap.Config.ARGB_8888);
        long seed=42;
        for(int i=0;i<stars.length;i++){
            seed=(1664525L*seed+1013904223L)&0xffffffffL;
            stars[i]=seed/4294967296f;
        }
        setBackgroundColor(0xff040916);
        setContentDescription("全球生态数字孪生，可交互地球，"+WAITING);
        setClickable(true);
    }

    // Only read the numeric line array in the existing World Atlas asset. Never execute JS.
    private float[][] readBorders(){
        try(BufferedReader reader=new BufferedReader(new InputStreamReader(
                getContext().getAssets().open("orbit/boundaries.js"),"UTF-8"))){
            String prefix="window.reviewBoundaries=";
            for(int i=0;i<prefix.length();i++)if(reader.read()!=prefix.charAt(i))return new float[0][];
            JsonReader lines=new JsonReader(reader);
            ArrayList<float[]> result=new ArrayList<>();
            float[] buffer=new float[384];
            lines.beginArray();
            while(lines.hasNext()){
                lines.beginArray();
                int n=0;
                while(lines.hasNext()){
                    lines.beginArray();
                    double east=lines.nextDouble()*RAD,north=lines.nextDouble()*RAD;
                    lines.endArray();
                    if(n+3>buffer.length)buffer=Arrays.copyOf(buffer,buffer.length*2);
                    buffer[n++]=(float)(Math.sin(east)*Math.cos(north));
                    buffer[n++]=(float)Math.sin(north);
                    buffer[n++]=(float)(Math.cos(east)*Math.cos(north));
                }
                lines.endArray();
                if(n>=6)result.add(Arrays.copyOf(buffer,n));
            }
            lines.endArray();
            return result.toArray(new float[result.size()][]);
        }catch(IOException|IllegalStateException|NumberFormatException ex){return new float[0][];}
    }

    private void ink(int color){
        pen.setShader(null);pen.setStyle(Paint.Style.FILL);pen.setColor(color);
        pen.setTypeface(Typeface.DEFAULT);pen.setFakeBoldText(false);
        pen.setTextAlign(Paint.Align.LEFT);pen.setStrokeCap(Paint.Cap.BUTT);
    }
    private void text(Canvas c,String s,float x,float y,float size,int color,boolean bold){
        ink(color);pen.setTextSize(size);pen.setFakeBoldText(bold);c.drawText(s,x,y,pen);
    }
    private void center(Canvas c,String s,float x,float y,float size,int color,boolean bold){
        ink(color);pen.setTextSize(size);pen.setFakeBoldText(bold);
        pen.setTextAlign(Paint.Align.CENTER);c.drawText(s,x,y,pen);
    }
    private void line(Canvas c,float x,float y,float end,float yy,int color,float thickness){
        ink(color);pen.setStrokeWidth(thickness);c.drawLine(x,y,end,yy,pen);
    }
    private void frame(Canvas c,float x,float y,float w,float h,float r,int color){
        ink(color);pen.setStrokeWidth(1);pen.setStyle(Paint.Style.STROKE);
        c.drawRoundRect(x+.5f,y+.5f,x+w-.5f,y+h-.5f,r,r,pen);
    }
    private void badge(Canvas c,float x,float y,float w){
        ink(0xff0c2939);c.drawRoundRect(x,y,x+w,y+29,6,6,pen);
        frame(c,x,y,w,29,6,0xff1b455a);
        pen.setTextScaleX(1.025f);
        center(c,WAITING,x+w/2,y+18,12,0xff90eaff,false);
        pen.setTextScaleX(1);
    }
    private void header(Canvas c){
        // CSS grayscale(1) invert(1) contrast(1.6) with a screen blend over navy.
        ink(WHITE);pen.setColorFilter(whiteInk);
        float top=full?10:4;
        c.drawBitmap(brand,null,new RectF(12,top,62,top+25),pen);
        pen.setColorFilter(null);
        text(c,"全球生态数字孪生",full?71:72,full?28:22,full?15:16,0xffc8dbf5,false);
        badge(c,full?200:210,full?8:2,132);
        float y=full?43:40,w=full?65:69;
        frame(c,12,y,full?w+1:w,32,8,0xff2a4361);
        if(playing){
            int color=0xffd2e5fc;
            ink(color);pen.setTextSize(13);pen.setFakeBoldText(true);
            float width=pen.measureText("暂停");
            float x=12+(w-width-14)/2;
            // Draw the approved Roman numeral caps rather than relying on device font fallback.
            c.drawRect(x,y+11,x+10,y+12.4f,pen);
            c.drawRect(x,y+20,x+10,y+21.4f,pen);
            c.drawRect(x+2,y+12,x+3.5f,y+20,pen);
            c.drawRect(x+6.5f,y+12,x+8,y+20,pen);
            center(c,"暂停",x+14+width/2,y+21,13,color,true);
        }else center(c,"播放",12+w/2,y+21,13,0xffd2e5fc,true);
        float dividerY=full?84.5f:74.5f;
        line(c,12,dividerY,378,dividerY,EDGE,1);
    }

    private void symbol(Canvas c,int id,float x,float y){
        int tint=TINTS[id];
        ink(WHITE);pen.setShader(new LinearGradient(x-8,y-10,x+8,y+10,
            (tint&0x00ffffff)|0x24000000,0xff0b172b,Shader.TileMode.CLAMP));
        c.drawCircle(x,y,12,pen);
        ink((tint&0x00ffffff)|0x45000000);pen.setStrokeWidth(1);pen.setStyle(Paint.Style.STROKE);
        c.drawCircle(x,y,11.5f,pen);
        c.save();c.translate(x,y);c.scale(.56f,.56f);c.translate(-12,-12);
        pen.setStrokeWidth(1.7f);pen.setColor(tint);
        pen.setStrokeCap(Paint.Cap.ROUND);pen.setStrokeJoin(Paint.Join.ROUND);
        path.rewind();
        switch(id){
            case 0:
                c.drawCircle(9,7,4,pen);
                path.moveTo(2,21);path.lineTo(2,19);path.quadTo(2,14,9,14);path.quadTo(16,14,16,19);path.lineTo(16,21);
                path.moveTo(16,4);path.quadTo(22,7,16,11);path.moveTo(18,15);path.quadTo(22,16,22,21);break;
            case 1:
                c.drawCircle(12,12,10,pen);path.moveTo(2,12);path.lineTo(22,12);
                path.moveTo(12,2);path.quadTo(2,12,12,22);path.quadTo(22,12,12,2);break;
            case 2:
                path.moveTo(8,4);path.lineTo(4,4);path.lineTo(4,21);path.lineTo(20,21);path.lineTo(20,4);path.lineTo(16,4);
                path.addRect(8,2,16,7,Path.Direction.CW);path.moveTo(8,14);path.lineTo(11,17);path.lineTo(17,11);break;
            case 3:
                path.moveTo(14,2);path.lineTo(4,14);path.lineTo(11,14);path.lineTo(10,22);path.lineTo(20,9);path.lineTo(13,9);path.close();break;
            case 4:
                path.moveTo(12,2);path.lineTo(2,7.5f);path.lineTo(2,17.5f);path.lineTo(12,23);path.lineTo(22,17.5f);path.lineTo(22,7.5f);path.close();
                path.moveTo(2,7.5f);path.lineTo(12,13);path.lineTo(22,7.5f);path.moveTo(12,13);path.lineTo(12,23);break;
        }
        c.drawPath(path,pen);c.restore();
    }

    private void metric(Canvas c,int id,float x,float y){
        symbol(c,id,x,y);
        float left=x+(full?18:20);
        text(c,LABELS[id],left,y-(full?5:3),full?13:12,PALE,false);
        text(c,PENDING,left,y+(full?13:14),full?13:12,MUTED,true);
    }
    private void kpis(Canvas c){
        if(full){
            for(int i=0;i<4;i++){
                int x=12+186*(i%2),y=89+59*(i/2);
                frame(c,x,y,180,53,8,EDGE);metric(c,i<2?i:i+1,x+20,y+26.5f);
            }
            frame(c,12,207,366,48,8,EDGE);symbol(c,2,32,231);
            text(c,LABELS[2],50,235,13,PALE,false);
            text(c,"昨日",257,236,12,MUTED,false);text(c,PENDING,287,236,12,MINT,true);
            text(c,"今日",317,236,12,MUTED,false);text(c,PENDING,347,236,12,MINT,true);
        }else{
            line(c,134.5f,108,134.5f,142,EDGE,1);line(c,256.5f,77,256.5f,173,EDGE,1);
            line(c,195.5f,193,195.5f,224,EDGE,1);
            metric(c,0,28,126);metric(c,1,153,126);symbol(c,2,274,126);
            text(c,"累计有效工作",294,92,12,PALE,false);text(c,"量",294,111,12,PALE,false);
            text(c,"昨日",294,126,10,MUTED,false);text(c,PENDING,294,141,10,MINT,true);
            text(c,"今日",294,156,10,MUTED,false);text(c,PENDING,294,170,10,MINT,true);
            metric(c,3,29,205);metric(c,4,214,205);
        }
        float divider=globeTop+(full?-.5f:.5f);
        line(c,12,divider,378,divider,0xff314463,1);
    }

    private void render(){
        // Inverse orthographic projection. Cache latitude-dependent rows; rotation only shifts longitude.
        if(dirty){
            for(int y=0,k=0;y<SIDE;y++)for(int x=0;x<SIDE;x++,k++){
                double dx=(2*x+1.0)/SIDE-1,dy=1-(2*y+1.0)/SIDE,z2=1-dx*dx-dy*dy;
                if(z2<=0){row[k]=-1;continue;}
                double z=Math.sqrt(z2);
                double phi=Math.asin(Math.max(-1,Math.min(1,dy*cp+z*sp)));
                row[k]=Math.min(TH-1,(int)(TH*(.5-phi/Math.PI)))*TW;
                column[k]=(float)(TW*(.5+Math.atan2(dx,z*cp-dy*sp)/(2*Math.PI)));
                light[k]=(float)(.65+.30*z+.14*Math.max(0,dy-dx));
            }
            dirty=false;
        }
        float shift=(float)(TW*((lon%360+360)%360)/360);
        for(int k=0;k<surface.length;k++){
            if(row[k]<0)continue;
            int color=texture[row[k]+(int)(column[k]+shift)%TW];
            float shade=light[k];
            surface[k]=Color.rgb(Math.min(255,(int)(((color>>16)&255)*shade+.5f)),
                Math.min(255,(int)(((color>>8)&255)*shade+.5f)),
                Math.min(255,(int)((color&255)*shade+.5f)));
        }
        earth.setPixels(surface,0,SIDE,0,0,SIDE,SIDE);lastLongitude=lon;
    }

    private void borders(Canvas c){
        if(sharedBorders==null)sharedBorders=readBorders();
        path.rewind();
        for(float[] p:sharedBorders){
            boolean visible=false;
            for(int j=0;j<p.length;j+=3){
                double z=p[j]*sr+p[j+2]*cr;
                if(p[j+1]*sp+z*cp<=0){visible=false;continue;}
                float x=195+globeRadius*(float)(p[j]*cr-p[j+2]*sr);
                float y=mid-globeRadius*(float)(p[j+1]*cp-z*sp);
                if(visible)path.lineTo(x,y);else path.moveTo(x,y);
                visible=true;
            }
        }
        ink(0xaab6e4fc);pen.setStrokeWidth(.65f);pen.setStyle(Paint.Style.STROKE);c.drawPath(path,pen);
    }
    private float px,py;
    private boolean project(double east,double north){
        double dl=(east-lon)*RAD,phi=north*RAD,depth=Math.cos(dl)*Math.cos(phi);
        px=195+globeRadius*(float)(Math.sin(dl)*Math.cos(phi));
        py=mid-globeRadius*(float)(Math.cos(lat*RAD)*Math.sin(phi)-Math.sin(lat*RAD)*depth);
        return Math.sin(phi)*sp+depth*cp>.18;
    }
    private void labelBounds(RectF box,String label,float x,float baseline,boolean centered,float pad){
        pen.getTextBounds(label,0,label.length(),glyphBounds);
        float width=pen.measureText(label);
        if(centered)x-=width*.5f;
        box.set(x+Math.min(0,glyphBounds.left)-pad,baseline+glyphBounds.top-pad,
            x+Math.max(width,glyphBounds.right)+pad,baseline+glyphBounds.bottom+pad);
    }
    private boolean hitsOverlay(RectF box){
        if(RectF.intersects(box,statusBounds)||RectF.intersects(box,activityBounds))return true;
        float reach=full?19:15.5f;
        return box.bottom>=mapTop||box.intersects((full?280.5f:298)-reach,buttonsY-reach,
            (full?360.5f:364)+reach,buttonsY+reach);
    }
    private boolean mapLabel(Canvas c,String label,float x,float y,boolean city){
        ink(WHITE);pen.setTextSize(city?12:11);pen.setFakeBoldText(city);
        labelBounds(mapTextBounds,label,x,y,!city,city?2:1.5f);
        if(hitsOverlay(mapTextBounds))return false;
        pen.setTextAlign(city?Paint.Align.LEFT:Paint.Align.CENTER);
        pen.setStrokeWidth(city?4:3);pen.setStyle(Paint.Style.STROKE);
        pen.setColor(city?0xff05152d:0xff0a1d32);c.drawText(label,x,y,pen);
        pen.setStyle(Paint.Style.FILL);pen.setColor(0xffeefaff);c.drawText(label,x,y,pen);
        return true;
    }
    private void labels(Canvas c){
        if(!full||zoom>=1.55f){
            String[] names=zoom<1.55f?REGIONS:zoom<4?COUNTRIES:CITIES;
            double[] positions=zoom<1.55f?REGION_COORDS:zoom<4?COUNTRY_COORDS:CITY_COORDS;
            int used=0;
            for(int i=0;i<names.length&&used<10;i++){
                if(!project(positions[2*i],positions[2*i+1]))continue;
                float inset=full?12:0;
                // Label collision bounds belong to the globe canvas, not the map credit strip.
                float canvasHeight=full?212.5f:259.6f,canvasTop=mid-canvasHeight*.467f;
                if(px<32+inset||px>358-inset||py<canvasTop+34||py>canvasTop+canvasHeight-34)continue;
                boolean collision=false;
                for(int j=0;j<used;j+=2)if(Math.abs(occupied[j]-px)<58&&Math.abs(occupied[j+1]-py)<24)collision=true;
                if(collision||!mapLabel(c,names[i],px,py,false))continue;
                occupied[used++]=px;occupied[used++]=py;
            }
        }
        if(zoom<1.55f&&project(-77.04,38.9)){
            mapTextBounds.set(px-4,py-4,px+4,py+4);
            if(hitsOverlay(mapTextBounds))return;
            ink(0xffdbf7ff);c.drawCircle(px,py,3.8f,pen);
            mapLabel(c,"华盛顿",px+8,py-9,true);
        }
    }
    private void controls(Canvas c){
        float y=buttonsY;
        if(full){
            text(c,PENDING,18,y-6,17,MUTED,true);
            text(c,RUNNING,18,y+11,12,0xffbbdeff,true);
        }else{
            center(c,PENDING,195,y-3,15,MUTED,true);
            center(c,RUNNING,195,y+13,10,0xffbbdeff,true);
        }
        float buttonRadius=full?17:13.5f;
        for(int i=0;i<3;i++){
            float x=(full?280.5f:298)+i*(full?40:33);
            ink(0x9109172b);c.drawCircle(x,y,buttonRadius,pen);
            ink(0xff2f4b66);pen.setStyle(Paint.Style.STROKE);pen.setStrokeWidth(1);c.drawCircle(x,y,buttonRadius,pen);
            if(i<2){
                line(c,x-4,y,x+4,y,WHITE,1);
                if(i==0)line(c,x,y-4,x,y+4,WHITE,1);
            }else{
                ink(WHITE);pen.setStyle(Paint.Style.STROKE);pen.setStrokeWidth(1.35f);
                c.drawArc(x-5,y-5,x+5,y+5,22,306,false,pen);
                path.rewind();path.moveTo(x+.6f,y-2.2f);path.lineTo(x+4.6f,y-1.4f);path.lineTo(x+5.6f,y-5.1f);c.drawPath(path,pen);
            }
        }
        float bottom=mapTop+(full?28:32);
        ink(WHITE);pen.setShader(new LinearGradient(16,0,374,0,new int[]{0x00102745,0xcb102745,0xbb0d2945,0x000d2945},
            new float[]{0,.15f,.8f,1},Shader.TileMode.CLAMP));
        c.drawRect(16,mapTop,374,bottom,pen);
        pen.setShader(new LinearGradient(16,0,374,0,new int[]{0x0029799a,0xff29799a,0x0029799a},null,Shader.TileMode.CLAMP));
        c.drawRect(16,mapTop,374,mapTop+1,pen);c.drawRect(16,bottom-1,374,bottom,pen);
        center(c,"地图 · Natural Earth / World Atlas",195,(mapTop+bottom)*.5f+4,12,0xffabc9e2,true);
    }
    private void globe(Canvas c){
        globeRadius=radius*zoom;
        cr=Math.cos(lon*RAD);sr=Math.sin(lon*RAD);cp=Math.cos(lat*RAD);sp=Math.sin(lat*RAD);
        if(dirty||lon!=lastLongitude)render();
        c.save();
        float w=full?366:410,h=full?212.5f:259.6f,top=mid-h*.467f;
        c.clipRect(12,globeTop,378,full?globeTop+h:mapTop);
        float r=globeRadius;
        ink(WHITE);pen.setShader(new RadialGradient(195,mid,r*1.72f,
            new int[]{0xff0a2c69,0xff0c397a,0x771758ac,0x321255b6,0x000c3980},
            new float[]{0,.51f,.59f,.67f,1},Shader.TileMode.CLAMP));
        c.drawCircle(195,mid,r*1.72f,pen);
        ink(WHITE);
        for(int i=0;i<stars.length;i+=3){
            float x=195+(stars[i]-.5f)*w,y=top+stars[i+1]*h,a=stars[i+2];
            float edge=Math.max(0,Math.min(1,Math.min(stars[i+1],1-stars[i+1])/.09f));
            pen.setColor(Color.argb((int)((.09f+.48f*a)*255*edge),137,200,255));
            c.drawRect(x,y,x+1.45f*a,y+1.45f*a,pen);
        }
        ink(WHITE);pen.setShader(new RadialGradient(195,mid,r+12,new int[]{0x00226fd3,0x991778ea,0x001778ea},
            new float[]{0,r/(r+12),1},Shader.TileMode.CLAMP));c.drawCircle(195,mid,r+12,pen);
        ink(WHITE);c.drawBitmap(earth,null,new RectF(195-r,mid-r,195+r,mid+r),pen);
        borders(c);
        ink(WHITE);pen.setShader(new LinearGradient(0,mid+r*.15f,0,mid+r,0x00030c21,0xdb010815,Shader.TileMode.CLAMP));
        c.drawCircle(195,mid,r,pen);
        ink(0xbf65caff);pen.setStrokeWidth(1.4f);pen.setStyle(Paint.Style.STROKE);c.drawCircle(195,mid,r,pen);
        pen.setColor(0xff94e7ff);pen.setStrokeWidth(1.65f);
        c.drawArc(195-r,mid-r,195+r,mid+r,-158.7f,122.6f,false,pen);
        labels(c);c.restore();controls(c);
    }

    private void heading(Canvas c,String title,float x,float y){
        ink(WHITE);pen.setShader(new LinearGradient(0,y+2,0,y+17,0xff8bf5ff,0xff297eff,Shader.TileMode.CLAMP));
        c.drawRoundRect(x,y+2,x+3,y+17,1.5f,1.5f,pen);
        text(c,title,x+13,y+15.5f,15,WHITE,true);
    }
    private void waiting(Canvas c,float x,float y,float width,float height){
        ink(WHITE);pen.setShader(new LinearGradient(x,y,x+width,y+height,0x44143757,0x00143757,Shader.TileMode.CLAMP));
        c.drawRoundRect(x,y,x+width,y+height,9,9,pen);
        center(c,PENDING,x+width/2,y+height/2+5,14,MUTED,false);
    }
    private void plotDays(Canvas c,long[] data,long low,long high,float x,float y,float width,float height,int color){
        float previous=0;
        for(int i=0;i<30;i++){
            float next=y+height*(high==low?.5f:(float)((double)(high-data[i])/(high-low)));
            if(i>0)line(c,x+width*(i-1)/29,previous,x+width*i/29,next,color,1.6f);
            previous=next;
        }
    }
    private void seriesCaption(Canvas c,String s,float x,float y,float width,int color){
        ink(color);pen.setTextSize(11);
        float size=11*Math.min(1f,width/Math.max(1f,pen.measureText(s)));
        center(c,s,x,y,size,color,false);
    }
    private void charts(Canvas c){
        float y=chartTop;
        Issued snapshot=sample==null?issued:null;
        if(snapshot!=null&&System.currentTimeMillis()>=snapshot.until)snapshot=null;
        boolean series=snapshot!=null&&snapshot.cumulative!=null;
        for(int i=0;i<4;i++){
            float x=i%2==0?15:203;
            float top=y+(i/2)*(full?166:164);
            if(i>=2)line(c,x,top-6,x+172,top-6,EDGE,1);
            heading(c,i==0?"生态增长":i==1?"全域业务量":i==2?"自动完成率":"生态健康",x,top);
            if(i==0&&series){
                long[] totals=snapshot.cumulative;
                seriesCaption(c,"本发布方 · 累计完成 "+totals[29],x+86,top+41,169,PALE);
                plotDays(c,totals,totals[0],totals[29],x+4,top+52,164,65,0xff57e6d1);
                seriesCaption(c,"7天 +"+snapshot.done7+"    30天 +"+snapshot.done30,x+86,top+139,168,0xff57e6d1);
                continue;
            }
            if(i==3||sample==null||sample.share.length!=WORK.length||sample.growth.length!=9){
                waiting(c,x,top+26,172,119);continue;
            }
            text(c,sample.label,x,top+(full?39:38),full?12:10,0xff9eafc6,false);
            float chartY=top+(full?48.5f:47);
            if(i==0){
                // The 300 x 105 reference canvas scales uniformly to the panel width.
                c.save();c.translate(x,chartY);c.scale(172f/300,172f/300);
                for(int row=24;row<=102;row+=26)for(int dash=0;dash<300;dash+=9)
                    line(c,dash,row,Math.min(300,dash+4),row,0xff37526b,1);
                path.rewind();path.moveTo(0,sample.growth[0]);
                for(int j=1;j<sample.growth.length;j++)path.lineTo(j*37.25f,sample.growth[j]);
                ink(BLUE);pen.setStrokeWidth(3);pen.setStyle(Paint.Style.STROKE);c.drawPath(path,pen);c.restore();
            }else if(i==1){
                for(int k=0;k<WORK.length;k++){
                    float cy=chartY+7.7f+k*21.4f,start=x+67,end=start+105*sample.share[k]/100f;
                    text(c,WORK[k],x,cy+4,11,WHITE,false);
                    ink(0xff203550);c.drawRoundRect(start,cy-3.5f,x+172,cy+3.5f,4,4,pen);
                    pen.setShader(new LinearGradient(start,0,end,0,0xff386ddc,0xff59d8f2,Shader.TileMode.CLAMP));
                    c.drawRoundRect(start,cy-3.5f,end,cy+3.5f,4,4,pen);
                }
            }else{
                float cx=x+86,cy=chartY+31;
                ink(0xff4bd0ed);pen.setStyle(Paint.Style.STROKE);pen.setStrokeWidth(7);
                c.drawCircle(cx,cy,23.5f,pen);
                pen.setColor(0xff8884ff);c.drawArc(cx-23.5f,cy-23.5f,cx+23.5f,cy+23.5f,135,90,false,pen);
                pen.setColor(0xfffacd87);c.drawArc(cx-23.5f,cy-23.5f,cx+23.5f,cy+23.5f,225,90,false,pen);
                center(c,sample.completion,cx,cy+4,13,WHITE,true);
            }
        }
        float strip=y+328;
        line(c,12,strip,378,strip,EDGE,1);heading(c,"工作量趋势",12,strip+15);
        if(series){
            seriesCaption(c,"本发布方 · 近30天（北京时间）",103,strip+45,179,PALE);
            seriesCaption(c,"签发 "+snapshot.sent30,238,strip+45,88,0xff62b9ff);
            seriesCaption(c,"完成 "+snapshot.done30,331,strip+45,89,0xff57e6d1);
            plotDays(c,snapshot.sent,0,snapshot.peak,16,strip+54,358,48,0xff62b9ff);
            plotDays(c,snapshot.done,0,snapshot.peak,16,strip+54,358,48,0xff57e6d1);
        }else waiting(c,12,strip+(full?45:46),366,full?61:60);
        float centerTop=strip+114;
        line(c,12,centerTop,378,centerTop,EDGE,1);
        heading(c,"任务调度中心总览",12,centerTop+10);
        if(snapshot==null)badge(c,12,centerTop+(full?49:53),132);
        else center(c,"仅统计已签发任务",78,centerTop+(full?67:71),12,0xff90eaff,false);
        for(int i=0;i<STATS.length;i++){
            int x=12+187*(i%2);float yy=centerTop+(full?101:104)+(full?69.5f:68.75f)*(i/2);
            ink(0xff0b192d);c.drawRoundRect(x,yy,x+179,yy+61,8,8,pen);
            frame(c,x,yy,179,61,8,EDGE);
            text(c,STATS[i],x+10,yy+22,12,PALE,false);
            String value=snapshot==null?null:snapshot.values[i];
            text(c,value==null?PENDING:value,x+10,yy+47,14,MUTED,false);
        }
    }
    private boolean detail;
    private int generation;
    private Issued issued;
    private final Runnable refresh=this::readIssued;
    private final Runnable expire=()->{issued=null;invalidate();};
    @Override protected void onAttachedToWindow(){
        super.onAttachedToWindow();
        if(sample==null)readIssued();
    }
    @Override protected void onDetachedFromWindow(){
        generation++;removeCallbacks(refresh);removeCallbacks(expire);issued=null;
        super.onDetachedFromWindow();
    }
    private void readIssued(){
        final int ticket=++generation;
        new Thread(()->{
            Issued next=null;
            try{next=Issued.fetch();}catch(Exception unavailable){/* keep unknown distinct from zero */}
            final Issued result=next;
            new android.os.Handler(android.os.Looper.getMainLooper()).post(()->{
                if(ticket!=generation||!isAttachedToWindow())return;
                removeCallbacks(expire);
                long ttl=result==null?0:result.until-System.currentTimeMillis();
                issued=ttl>0?result:null;
                if(issued!=null)postDelayed(expire,ttl);
                invalidate();postDelayed(refresh,30000);
            });
        },"orbit-issued").start();
    }
    static final class Issued {
        final String[] values=new String[10];
        final long until;
        long[] sent,done,cumulative;
        long done7,done30,sent30,peak;
        private void readSeries(org.json.JSONObject root,long registered,long completed)throws Exception{
            if(!root.has("issued")&&!root.has("completed"))return;
            org.json.JSONArray a=root.getJSONArray("issued"),b=root.getJSONArray("completed");
            if(a.length()!=30||b.length()!=30)throw new IOException();
            sent=new long[30];done=new long[30];cumulative=new long[30];
            for(int i=0;i<30;i++){
                sent[i]=count(a.get(i));done[i]=count(b.get(i));
                sent30+=sent[i];done30+=done[i];
                if(i>=23)done7+=done[i];
                peak=Math.max(peak,Math.max(sent[i],done[i]));
            }
            if(sent30>registered||done30>completed)throw new IOException();
            long running=completed-done30;
            for(int i=0;i<30;i++)cumulative[i]=running+=done[i];
        }
        static long count(Object v)throws IOException{
            if(!(v instanceof Integer||v instanceof Long))throw new IOException();
            long n=((Number)v).longValue();
            if(n<0||n>9007199254740991L)throw new IOException();
            return n;
        }
        Issued(String raw,long now)throws Exception{
            org.json.JSONObject j=new org.json.JSONObject(raw);
            if(count(j.get("schemaVersion"))!=1||!"issued-tickets".equals(j.get("scope"))
                ||!Boolean.FALSE.equals(j.get("coverageVerified"))||!"UTC+08:00".equals(j.get("timezone")))throw new IOException();
            long stamp=java.time.Instant.parse(j.getString("generatedAt")).toEpochMilli();
            until=Math.addExact(stamp,60000L);
            if(now<stamp||now>=until)throw new IOException();
            org.json.JSONObject c=j.getJSONObject("counts");
            long total=count(c.get("registered")),sum=0;
            for(String key:new String[]{"running","completed","held","waiting","failed","closed"})sum+=count(c.get(key));
            if(sum!=total)throw new IOException();
            values[1]=""+total;values[3]=""+count(c.get("completed"));
            readSeries(j,total,count(c.get("completed")));
            if(!c.isNull("workbenchResolved"))values[6]=""+count(c.get("workbenchResolved"));
            int i=7;
            for(String key:new String[]{"claim","delivery","consultation"}){
                if(!j.isNull(key)){
                    org.json.JSONObject s=j.getJSONObject(key);
                    Object m=s.get("medianSeconds"),p=s.get("p90Seconds");
                    if(count(s.get("n"))==0||!(m instanceof Number)||!(p instanceof Number))throw new IOException();
                    double median=((Number)m).doubleValue(),high=((Number)p).doubleValue();
                    if(!(median>=0&&median<=high&&Double.isFinite(high)))throw new IOException();
                    values[i]=String.format(java.util.Locale.ROOT,"中位 %.2f 秒",median);
                }
                i++;
            }
        }
        static Issued fetch()throws Exception{
            javax.net.ssl.HttpsURLConnection h=(javax.net.ssl.HttpsURLConnection)
                new java.net.URL("https://xuanjunai.xin/api/public/task-center/issued/v1").openConnection();
            h.setConnectTimeout(5000);h.setReadTimeout(5000);h.setInstanceFollowRedirects(false);h.setUseCaches(false);
            try{
                if(h.getResponseCode()!=200)throw new IOException();
                try(InputStream in=h.getInputStream();ByteArrayOutputStream bytes=new ByteArrayOutputStream()){
                    byte[] b=new byte[2048];int n;
                    while((n=in.read(b))!=-1){if(bytes.size()+n>16384)throw new IOException();bytes.write(b,0,n);}
                    return new Issued(bytes.toString("UTF-8"),System.currentTimeMillis());
                }
            }finally{h.disconnect();}
        }
    }
    void detailVisible(boolean visible){detail=visible;last=0;invalidate();}
    @Override protected void onDraw(Canvas c){
        float ratio=getWidth()/390f;
        if(ratio<=0)return;
        c.save();c.scale(ratio,ratio);
        ink(WHITE);pen.setShader(background);c.drawPaint(pen);
        pen.setShader(backgroundLight);c.drawPaint(pen);
        header(c);kpis(c);
        long now=android.os.SystemClock.uptimeMillis();
        if(!detail&&playing&&!dragging&&last!=0){
            long dt=Math.min(200,now-last);
            elapsed+=dt;
            if(zoom<=1.6f&&elapsed>hold)lon=(lon+dt*.001)%360;
        }
        last=now;globe(c);charts(c);c.restore();
        if(!detail&&playing&&!dragging&&isShown()&&zoom<=1.6f)postInvalidateDelayed(90);
    }
    @Override public boolean onTouchEvent(MotionEvent event){
        float scale=390f/Math.max(1,getWidth()),x=event.getX()*scale,y=event.getY()*scale;
        switch(event.getActionMasked()){
        case MotionEvent.ACTION_DOWN:
            x0=x;y0=y;
            dragging=y>=globeTop&&y<mapTop&&Math.hypot(x-195,y-mid)<radius*zoom
                &&!(Math.abs(y-buttonsY)<=20&&x>260);
            if(dragging)getParent().requestDisallowInterceptTouchEvent(true);
            return true;
        case MotionEvent.ACTION_MOVE:
            if(dragging){
                lon-=(x-x0)*.35/Math.max(zoom,1);lat=Math.max(-85,Math.min(85,lat+(y-y0)*.3/Math.max(zoom,1)));
                dirty=true;x0=x;y0=y;invalidate();
            }
            return true;
        case MotionEvent.ACTION_UP:
            if(dragging)hold=elapsed+1000;
            if(!dragging&&x>=12&&x<=81&&y>=40&&y<=77)playing=!playing;
            if(!dragging&&Math.abs(y-buttonsY)<20&&x>260){
                int idx=Math.round((x-(full?280.5f:298))/(full?40:33));
                if(idx==0)zoom=Math.min(8,zoom*1.8f);
                else if(idx==1)zoom=Math.max(.77f,zoom/1.8f);
                else if(idx==2){zoom=1;lat=18;lon=69;dirty=true;}
                hold=idx==2?0:elapsed+4500;
            }
            performClick();last=0;invalidate();
            // Release the scroll parent for both completed and cancelled globe gestures.
        case MotionEvent.ACTION_CANCEL:
            dragging=false;getParent().requestDisallowInterceptTouchEvent(false);invalidate();return true;
        default:return super.onTouchEvent(event);
        }
    }
    @Override public boolean performClick(){super.performClick();return true;}
    @Override protected void onMeasure(int w,int h){
        int width=MeasureSpec.getSize(w);setMeasuredDimension(width,Math.round(width*(chartTop+900.5f)/390f));
    }
}
