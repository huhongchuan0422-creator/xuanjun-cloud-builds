import javax.imageio.ImageIO;
import java.awt.image.BufferedImage;
import java.io.File;

/** Read actual glyph bounds from the screenshot, never infer them from the view width. */
public final class WalletMetrics {
    public static void main(String[] args) throws Exception {
        BufferedImage image=ImageIO.read(new File(args[0]));
        if(image==null || (args.length-1)%4!=0)throw new IllegalArgumentException();
        for(int i=1;i<args.length;i+=4){
            int l=Integer.parseInt(args[i]),t=Integer.parseInt(args[i+1]);
            int r=Integer.parseInt(args[i+2]),b=Integer.parseInt(args[i+3]);
            int left=r,right=-1,top=b,bottom=-1;
            for(int y=t;y<b;y++)for(int x=l;x<r;x++){
                int c=image.getRGB(x,y);
                if(((c>>>16)&255)<145 && ((c>>>8)&255)<145 && (c&255)<215){
                    left=Math.min(left,x);right=Math.max(right,x);
                    top=Math.min(top,y);bottom=Math.max(bottom,y);
                }
            }
            if(right<left || bottom<top)throw new IllegalStateException("Empty amount view");
            System.out.printf("%d %d %d %d%n",left,top,right+1,bottom+1);
        }
    }
}
