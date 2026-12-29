import javax.imageio.ImageIO;
import java.awt.image.BufferedImage;
import java.io.File;

/** Check each amount row against its own following card edge on the disconnected emulator. */
public final class LedgerEdge {
    public static void main(String[] args) throws Exception {
        BufferedImage im=ImageIO.read(new File(args[0]));
        int scale=Integer.parseInt(args[1]), x=im.getWidth()/2;
        for(int i=2;i<args.length;i++){
            int y=Integer.parseInt(args[i]);
            int end=Math.min(y+145*scale,im.getHeight()-92*scale);
            while(y<end && (im.getRGB(x,y)&0xffffff)!=0xdbe7fa)y++;
            if(y>=end)throw new AssertionError("Missing card edge");
            while(y+1<end && (im.getRGB(x,y+1)&0xffffff)==0xdbe7fa)y++;
            int depth=0;
            for(int j=1;j<=12*scale;j++){
                int c=(im.getRGB(x,y+j)>>>16)&255;
                if(c<240)break;
                if(c<255)depth=j;
            }
            System.out.println(y+" "+depth);
            if(depth<2*scale||depth>11*scale)throw new AssertionError("Unexpected shadow depth");
        }
    }
}
