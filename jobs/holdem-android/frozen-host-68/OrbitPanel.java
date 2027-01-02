package com.xuanjun.customer.review;

import android.content.Context;
import android.graphics.*;
import android.view.*;
import java.util.Random;

// Native counterpart of general-desktop-review-current/orbit-review. No remote tiles.
final class OrbitPanel extends View {
    private final boolean full,sample;
    private final Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG);
    private static final int PALE=0xffa8bfd4,WHITE=0xffedf6ff,LINE=0xff203958,BLUE=0xff62b9ff;
    private final Bitmap brand,earth;
    private final int[] texture,surface;
    private static final int SIDE=512;
    private float zoom=1,x0,y0;
    private double lon=69,lat=19;
    private boolean playing=true,dragging,dirty=true;
    private long last;
    private final int mid,base,r;
    private Bitmap read(String path,int factor){
        try(java.io.InputStream stream=getContext().getAssets().open(path)){
            BitmapFactory.Options opts=new BitmapFactory.Options();opts.inSampleSize=factor;
            return BitmapFactory.decodeStream(stream,null,opts);
        }catch(java.io.IOException ex){throw new IllegalStateException(ex);}
    }
    OrbitPanel(Context c,boolean overview,boolean sample){
        super(c);this.sample=sample;full=overview;mid=full?363:335;base=full?486:418;r=full?78:96;
        brand=read("orbit/brand.png",4);
        Bitmap textureImage=read("orbit/earth-daymap.jpg",1);
        tw=textureImage.getWidth();th=textureImage.getHeight();texture=new int[tw*th];
        textureImage.getPixels(texture,0,tw,0,0,tw,th);textureImage.recycle();
        earth=Bitmap.createBitmap(SIDE,SIDE,Bitmap.Config.ARGB_8888);surface=new int[SIDE*SIDE];
        setBackgroundColor(0xff070e1e);setContentDescription("全球生态数字孪生，可交互地球");setClickable(true);
    }
    private final int tw,th;
    private int[] index;
    private void render(){
        if(dirty){
            if(index==null)index=new int[SIDE*SIDE];
            double az=Math.toRadians(lat),sin=Math.sin(az),cos=Math.cos(az);
            for(int y=0,k=0;y<SIDE;y++)for(int x=0;x<SIDE;x++,k++){
                double dx=(2*x+1.0)/SIDE-1,dy=1-(2*y+1.0)/SIDE,z2=1-dx*dx-dy*dy;
                if(z2<0){index[k]=-1;continue;}
                double z=Math.sqrt(z2);
                int v=(int)(th*(.5-Math.asin(Math.max(-1,Math.min(1,dy*cos+z*sin)))/Math.PI));
                int u=(int)(tw*(.5+Math.atan2(dx,z*cos-dy*sin)/(Math.PI*2)));
                index[k]=Math.min(th-1,v)*tw+(u%tw);
            }
            dirty=false;
        }
        int shift=(int)(tw*((lon%360+360)%360)/360);
        for(int k=0;k<surface.length;k++){
            int n=index[k];if(n<0)continue;
            int off=n+shift;
            surface[k]=texture[n%tw+shift>=tw?off-tw:off];
        }
        earth.setPixels(surface,0,SIDE,0,0,SIDE,SIDE);
    }
    private void ink(int color){pen.setColor(color);pen.setShader(null);pen.setStyle(Paint.Style.FILL);pen.setTypeface(Typeface.DEFAULT);pen.setTextAlign(Paint.Align.LEFT);}
    private void text(Canvas c,String s,float x,float y,int size,int color,boolean bold){
        ink(color);pen.setTextSize(size);if(bold)pen.setTypeface(Typeface.DEFAULT_BOLD);c.drawText(s,x,y,pen);
    }
    private void line(Canvas c,float x,float y,float end,float yy,int color,float thickness){
        ink(color);pen.setStrokeWidth(thickness);c.drawLine(x,y,end,yy,pen);
    }
    private void frame(Canvas c,int x,int y,int w,int h){
        ink(LINE);pen.setStrokeWidth(1);pen.setStyle(Paint.Style.STROKE);c.drawRoundRect(x,y,x+w,y+h,8,8,pen);
    }
    private void marker(Canvas c,String name,double east,double north,int radius){
        double angle=Math.toRadians(east-lon),phi=Math.toRadians(north),l=Math.toRadians(lat);
        double t=Math.cos(angle)*Math.cos(phi),z=Math.sin(l)*Math.sin(phi)+Math.cos(l)*t;
        if(z<.05)return;
        float x=195+(float)(Math.sin(angle)*Math.cos(phi)*radius);
        float y=mid-(float)((Math.cos(l)*Math.sin(phi)-Math.sin(l)*t)*radius);
        ink(WHITE);c.drawCircle(x,y,2.7f,pen);
        pen.setTextSize(11);pen.setTypeface(Typeface.DEFAULT_BOLD);pen.setShadowLayer(3,0,1,0xff061227);
        float px=x+5,py=y+3;if(px+pen.measureText(name)>372)px=x-pen.measureText(name)-4;
        pen.setStyle(Paint.Style.STROKE);pen.setStrokeWidth(3);pen.setColor(0xff19304b);c.drawText(name,px,py,pen);
        pen.setStyle(Paint.Style.FILL);pen.setColor(WHITE);c.drawText(name,px,py,pen);pen.clearShadowLayer();
    }
    private void globe(Canvas c){
        int radius=Math.round(r*zoom);c.save();c.clipRect(0,full?264:225,390,base+23);
        Random rand=new Random(42);
        for(int n=0;n<220;n++){
            ink(0x80509aca);c.drawCircle(rand.nextInt(390),mid-120+rand.nextInt(260),.25f+rand.nextFloat()*.55f,pen);
        }
        ink(WHITE);pen.setShader(new RadialGradient(195,mid,radius*1.85f,new int[]{0xff245b99,0xff145fa7,0x4a0f54a4,0x0010397c},new float[]{0,.54f,.62f,1},Shader.TileMode.CLAMP));
        c.drawCircle(195,mid,radius*1.85f,pen);ink(WHITE);
        c.drawBitmap(earth,null,new RectF(195-radius,mid-radius,195+radius,mid+radius),pen);
        pen.setShader(new RadialGradient(180,mid-radius*.2f,radius*1.35f,new int[]{0x08053a74,0x26022154,0xb001112e},new float[]{0,.6f,1},Shader.TileMode.CLAMP));
        c.drawCircle(195,mid,radius,pen);ink(0xff64befa);pen.setStyle(Paint.Style.STROKE);pen.setStrokeWidth(1.5f);c.drawCircle(195,mid,radius,pen);
        marker(c,"罗马",12.5,41.9,radius);marker(c,"迪拜",55.3,25.2,radius);
        if(full)marker(c,"纽约",-74,40.7,radius);
        else{marker(c,"北美洲",-101,44,radius);marker(c,"欧洲",20,52,radius);marker(c,"亚洲",85,45,radius);marker(c,"非洲",18,9,radius);}
        c.restore();
        int x=full?18:180;text(c,"待核",x,base+12,17,PALE,true);text(c,"调度中心 · 执行中",full?18:153,base+28,full?12:10,WHITE,true);
        for(int i=0;i<3;i++){
            int bx=(full?281:298)+i*(full?40:33);ink(0xff0b182c);c.drawCircle(bx,base+18,full?17:14,pen);
            ink(0xff304d68);pen.setStrokeWidth(1);pen.setStyle(Paint.Style.STROKE);c.drawCircle(bx,base+18,full?17:14,pen);
            text(c,new String[]{"＋","−","⟳"}[i],bx-6,base+22,14,WHITE,false);
        }
        int bottom=base+(full?42:24);line(c,16,bottom,374,bottom,LINE,1);
        text(c,"地图 · Natural Earth / World Atlas",100,bottom+20,12,PALE,true);
    }
    private void charts(Canvas c,int top){
        for(int j=0;j<4;j++){
            int x=j%2==0?15:203,y=top+j/2*165;line(c,x,y-18,x+171,y-18,LINE,1);
            line(c,x+1,y+2,x+1,y+16,0xff58ccff,3);
            text(c,new String[]{"生态增长","全域业务量","自动完成率","生态健康"}[j],x+10,y+15,15,WHITE,true);
            if(!sample){text(c,"暂无可核实的数据",x+22,y+80,12,PALE,false);continue;}
            if(j<3)text(c,"示例数据",x,y+36,11,PALE,false);
            if(j==0){
                for(int k=0;k<4;k++)for(int a=0;a<171;a+=6)line(c,x+a,y+59+k*15,x+a+2,y+59+k*15,LINE,1);
                int[] val={91,79,83,61,64,42,36,21,14};
                for(int k=1;k<9;k++)line(c,x+(k-1)*21.3f,y+44+val[k-1]*.57f,x+k*21.3f,y+44+val[k]*.57f,BLUE,1.6f);
            }else if(j==1){
                int[] values={96,74,61,45,39};
                for(int k=0;k<5;k++){
                    int yy=y+54+k*21;
                    text(c,new String[]{"市场营销","客户服务","产品研发","运营","维护"}[k],x,yy+4,11,WHITE,false);
                    ink(LINE);c.drawRoundRect(x+67,yy-4,x+172,yy+4,4,4,pen);
                    pen.setShader(new LinearGradient(x+67,0,x+167,0,0xff346adc,0xff5ae2ff,Shader.TileMode.CLAMP));
                    c.drawRoundRect(x+67,yy-4,x+67+values[k]*1.05f,yy+4,4,4,pen);
                }
            }else if(j==2){
                ink(0xff48c6e8);pen.setStyle(Paint.Style.STROKE);pen.setStrokeWidth(10);
                c.drawArc(x+43,y+51,x+129,y+137,-90,339.48f,false,pen);text(c,"94.3%",x+65,y+99,14,WHITE,true);
            }else text(c,"暂无可核实的数据",x+26,y+80,12,PALE,false);
        }
        text(c,"工作量趋势",20,top+352,15,WHITE,true);text(c,"暂无可核实的数据",140,top+402,12,PALE,false);
        text(c,"任务调度中心总览",20,top+466,16,WHITE,true);text(c,"等待正式全中心数据",20,top+494,13,PALE,false);
        String[] names={"项目总数","登记任务","任务切片","完成任务","健康完成","当前卡点","工作台已解决","送达至领取","领取至交付","会诊至恢复"};
        for(int i=0;i<10;i++){int x=12+186*(i%2),y=top+510+60*(i/2);frame(c,x,y,180,54);text(c,names[i],x+10,y+21,12,PALE,false);text(c,"待核",x+10,y+40,12,WHITE,true);}
    }
    @Override protected void onDraw(Canvas c){
        float ratio=getWidth()/390f;c.save();c.scale(ratio,ratio);
        ink(WHITE);c.drawBitmap(brand,null,new RectF(12,full?10:5,62,full?35:30),pen);
        text(c,"全球生态数字孪生",full?70:72,full?28:23,16,WHITE,false);
        frame(c,full?200:210,full?8:2,142,29);text(c,"等待正式全中心数据",full?210:220,full?27:21,12,0xff60deff,false);
        frame(c,12,43,68,34);text(c,playing?"Ⅱ 暂停":"播放",24,65,13,WHITE,false);
        line(c,12,full?85:76,378,full?85:76,LINE,1);
        String[] names={"累计服务用户","覆盖国家","自动完成率","共享能力","累计有效工作量"};
        for(int i=0;i<5;i++){
            int x=full?(12+186*(i%2)):new int[]{12,135,12,194,257}[i];
            int y=full?90+i/2*59:new int[]{101,101,178,178,76}[i];
            if(full)frame(c,x,y,i==4?366:180,i==4?47:53);
            ink(0xff214b60);pen.setStrokeWidth(1);pen.setStyle(Paint.Style.STROKE);c.drawCircle(x+20,y+26,12,pen);
            text(c,new String[]{"♧","◎","ϟ","◇","▤"}[i],x+14,y+30,13,0xff6cdeff,false);
            text(c,names[i],x+38,y+(i==4&&full?28:21),13,PALE,false);
            text(c,i==4?"昨日 待核 今日 待核":"待核",x+(i==4&&full?244:38),y+(i==4&&full?28:39),i==4?10:12,i==4?0xff6ee9dd:PALE,true);
        }
        long now=android.os.SystemClock.uptimeMillis();
        if(playing&&!dragging&&last!=0)lon+=Math.min(150,now-last)*.001;
        if(last==0||dirty||(int)(lon*tw/360)!=(int)(lastAngle*tw/360)){render();lastAngle=lon;}
        last=now;globe(c);charts(c,full?560:492);c.restore();
        if(playing&&!dragging&&isShown())postInvalidateDelayed(90);
    }
    private double lastAngle;
    @Override public boolean onTouchEvent(MotionEvent event){
        float scale=390f/getWidth(),x=event.getX()*scale,y=event.getY()*scale;
        switch(event.getActionMasked()){
        case MotionEvent.ACTION_DOWN:
            x0=x;y0=y;dragging=Math.hypot(x-195,y-mid)<r*zoom;
            if(dragging)getParent().requestDisallowInterceptTouchEvent(true);return true;
        case MotionEvent.ACTION_MOVE:
            if(dragging){lon-=(x-x0)*.4;lat=Math.max(-85,Math.min(85,lat+(y-y0)*.3));dirty=true;x0=x;y0=y;invalidate();}return true;
        case MotionEvent.ACTION_UP:
            if(!dragging&&x>=12&&x<=80&&y>=41&&y<=78)playing=!playing;
            if(!dragging&&Math.abs(y-base-18)<20&&x>260){int idx=Math.round((x-(full?281:298))/(full?40:33));
                if(idx==0)zoom=Math.min(2.5f,zoom*1.2f);else if(idx==1)zoom=Math.max(.65f,zoom/1.2f);else if(idx==2){zoom=1;lat=18;lon=69;dirty=true;}}
            performClick();invalidate();
        case MotionEvent.ACTION_CANCEL:dragging=false;getParent().requestDisallowInterceptTouchEvent(false);return true;
        default:return super.onTouchEvent(event);
        }
    }
    @Override public boolean performClick(){super.performClick();return true;}
    @Override protected void onMeasure(int w,int h){
        int width=MeasureSpec.getSize(w);setMeasuredDimension(width,Math.round(width*(full?1380:1312)/390f));
    }
}
