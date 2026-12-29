import javax.imageio.ImageIO;
import java.awt.image.BufferedImage;
import java.io.File;

/** Measure the actual lower border and the paint below it, excluding system bars. */
public final class AccountMetrics {
    public static void main(String[] args) throws Exception {
        BufferedImage view=ImageIO.read(new File(args[0]));
        int w=Integer.parseInt(args[1]), x=w/2;
        if(view.getWidth()!=w||view.getHeight()!=844)throw new AssertionError("Viewport");
        int bottom=750;
        while(bottom>440&&(view.getRGB(x,bottom)&0xffffff)!=0xdbe7fa)bottom--;
        if(bottom<=440)throw new AssertionError("Cannot locate the lower card edge");
        int ink=0;
        for(int dy=1;dy<=14;dy++){
            int rgb=view.getRGB(x,bottom+dy);
            int delta=255-((rgb>>>16)&255);
            if(delta>0)ink++;
            if(delta>10)throw new AssertionError("Excess paint outside the card");
        }
        System.out.println("ACCOUNT_EDGE "+new File(args[0]).getName()+" bottom="+bottom+" shadowRows="+ink);
        if(ink==0||ink>=14)throw new AssertionError("Missing or clipped shadow");
    }
}
