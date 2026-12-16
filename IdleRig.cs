using System;
using System.IO;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Bake the articulated poses once. The desktop process only plays sprite strips.
partial class IdleRig {
    static double Ease(double a,double b,double x){
        double t=Math.Max(0,Math.Min(1,(x-a)/(b-a)));
        return t*t*(3-2*t);
    }
    static byte[] Pixels(Bitmap b,byte[] output=null){
        var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),
            output==null?ImageLockMode.ReadOnly:ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        if(output==null){
            output=new byte[data.Stride*b.Height];
            Marshal.Copy(data.Scan0,output,0,output.Length);
            for(int i=0;i<output.Length;i+=4)
                if(output[i+3]<86)Array.Clear(output,i,4);
        }else Marshal.Copy(output,0,data.Scan0,output.Length);
        b.UnlockBits(data);
        return output;
    }
    static void Sample(byte[] src,double x,double y,byte[] dst,int k,int stride=1448*4){
        int ix=(int)x,iy=(int)y,i=iy*stride+ix*4;
        double u=x-ix,v=y-iy;
        for(int c=0;c<4;c++,i++)
            dst[k+c]=(byte)(.5+(1-v)*((1-u)*src[i]+u*src[i+4])+v*((1-u)*src[i+stride]+u*src[i+stride+4]));
    }
    static string assets="";
    static void StandingStrip(byte[] src,int row,int start,byte[] yawn=null){
        using(var strip=new Bitmap(1520,380)){
            var dst=new byte[1520*380*4];
            for(int i=0;i<4;i++)Pose(src,dst,start+i,yawn);
            Pixels(strip,dst);
            strip.Save("row"+row+".png",ImageFormat.Png);
        }
    }
    static void BakeYawn(byte[] src){
        using(var sheet=new Bitmap(assets+"yawn.png")){
            if(sheet.Width!=1448 || sheet.Height!=1086)throw new InvalidDataException("Unexpected yawn artwork dimensions.");
            var yawn=Pixels(sheet);
            StandingStrip(src,51,0,yawn);
            StandingStrip(src,86,4,yawn);
            StandingStrip(src,87,8,yawn);
        }
    }
    static void Main(string[] args){
        assets=Path.Combine(args[0],"art")+Path.DirectorySeparatorChar;
        Climb();
        BakeSeated();
        using(var sheet=new Bitmap(assets+"idle.png")){
            var src=Pixels(sheet);
            for(int r=0;r<20;r++)if(r<10 || r>=13)StandingStrip(src,30+r,r*4);
            BakeYawn(src);
        }
        // Register the same crown height and ground line before runtime scaling.
        Bake("gestures",new[]{-1,4,-1},
             new[]{207,552,901,1256,182,530,877,1230,200,553,905,1255},
             new[]{13,13,13,13,374,374,370,373,728,728,728,728},
             new[]{346,348,345,347,710,710,710,710,1072,1072,1073,1072});
        // Row 2 supplies the first three turn frames reused by the return sheet.
        Bake("transitions",new[]{2,19,9},
             new[]{205,550,890,1249,207,552,900,1248,207,552,900,1248},
             new[]{10,10,11,10,369,369,370,370,728,728,728,729},
             new[]{356,357,357,358,717,717,717,717,1075,1075,1075,1075});
        Bake("moments",new[]{50,-1,52},
             new[]{202,546,897,1236,206,551,894,1236,206,552,894,1239},
             new[]{18,15,3,1,359,358,359,358,722,722,724,722},
             new[]{329,333,339,340,701,701,701,701,1070,1070,1070,1070});
        Bake("stroll",new[]{53,54,5},
             new[]{205,541,882,1225,198,537,878,1216,206,551,895,1239},
             new[]{10,10,8,6,365,366,365,368,723,722,722,720},
             new[]{358,356,355,359,711,708,707,708,1074,1074,1075,1075});
        Bake("return",new[]{2,3,55},
             new[]{220,561,905,1230,220,565,907,1246,216,563,904,1245},
             new[]{5,6,8,6,361,361,361,362,719,721,720,720},
             new[]{355,355,354,355,707,707,708,709,1075,1074,1074,1074});
        // Keep lift and landing from the long-hair sheet. The four original
        // startled poses are already registered in the 220 px coordinate space.
        Bake("hover",new[]{60,-1,62},
             new[]{204,549,898,1243,204,549,898,1245,204,549,898,1246},
             new[]{11,12,9,10,367,367,367,367,727,727,727,725},
             new[]{355,347,343,335,693,690,691,687,1057,1065,1068,1071});
        File.Copy(assets+"drag.png","row61.png",true);
        BakeWindow();
        BakeRest();
        BakeFocus();
        Hold(21,3,22,true);
        Hold(15,3,23,false);
        Hold(26,0,75,false);
        Hold(12,2,76,false);
        Hold(14,1,77,false);
        Hold(80,1,81,false);
        Hold(78,1,82,false);
        Hold(78,2,83,false);
        Register();
        BakeDesk();
    }
    // Keep lashes and fine outlines sharp at fractional positions in the desk and chair drawings.
    static double Cubic(double a,double b,double c,double d,double t){
        return b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
    }
    static void DeskSample(byte[] src,double x,double y,byte[] dst,int k,int pitch=880*4){
        int col=(int)x,row=(int)y;
        if(row<1 || row>=src.Length/pitch-2 || col<1 || col>=pitch/4-2 || (x==col && y==row)){
            Sample(src,x,y,dst,k,pitch);
            return;
        }
        int center=row*pitch+4*col;
        double u=x-col,v=y-row;
        for(int c=3;c>=0;c--){
            int i=center+c-pitch;
            double a=Cubic(src[i-4],src[i],src[i+4],src[i+8],u);i+=pitch;
            double b=Cubic(src[i-4],src[i],src[i+4],src[i+8],u);i+=pitch;
            double d=Cubic(src[i-4],src[i],src[i+4],src[i+8],u);i+=pitch;
            double e=Cubic(src[i-4],src[i],src[i+4],src[i+8],u);
            dst[k+c]=(byte)Math.Max(0,Math.Min(c==3?255:dst[k+3],Cubic(a,b,d,e,v)+.5));
        }
    }
    const int N=362;
    static Graphics Draw(Bitmap b){
        var g=Graphics.FromImage(b);
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        return g;
    }
    static void Climb(){
        // Hands stay on a single ledge while she pulls herself up.
        int[] centers={181,542,904,1261,180,543,907,1260,178,540,910,1268};
        using(var sheet=new Bitmap(assets+"climb.png"))
        for(int i=0;i<3;i++)using(var strip=new Bitmap(4*N,N)){
            int edge=new[]{348,681,1052}[i],height=new[]{240,318,361}[i];
            // Match the distance between the eyes in the final kneeling
            // drawing and the first rise. One lens for the entire climb.
            const int width=308;
            int h=(int)Math.Round(height*width/348.0);
            // The two braced drawings are taller in the source sheet.
            // Preserve the ledge and wrists while the knees clear the edge.
            int[] crown={0,0,0,0,164,149,124,94,69,57,49,44};
            int[] excess={0,0,0,0,6,0,6,7,14,11,8,5};
            using(var g=Draw(strip))for(int j=0;j<4;j++){
                int f=4*i+j;
                g.DrawImage(sheet,new Rectangle(j*N+(N-width)/2,N-h,width,h),
                    centers[f]-174,edge-height,348,height,GraphicsUnit.Pixel);
            }
            if(i==0){strip.Save("row27.png",ImageFormat.Png);continue;}
            var source=Pixels(strip);
            var dst=(byte[])source.Clone();
            for(int j=0;j<4;j++){
                int f=4*i+j;
                if(excess[f]==0)continue;
                for(int y=2;y<N-2;y++){
                    double t=y-crown[f];
                    double dy=excess[f]*Math.Min(1,(t-75)/170)*Ease(-19,0,t)*Ease(254,179,t)*Ease(324,290,y);
                    if(Math.Abs(dy)<.01)continue;
                    if(y+dy<1 || y+dy>=N-2)throw new InvalidDataException("Climb sample "+f);
                    for(int x=12;x<N-12;x++)
                        DeskSample(source,N*j+x,y+dy,dst,4*((y*4+j)*N+x),N*16);
                }
            }
            Pixels(strip,dst);
            strip.Save("row"+(27+i)+".png",ImageFormat.Png);
        }
    }
    // Each group has one model-to-camera transform, never an animated zoom.
    static void Register(){
        for(int r=1;r<=87;r++){
            if(r==84 || r==85 || r>=40 && r<=42 || r>=27 && r<=29 || r==1 || r>=56 && r<=58)continue;
            string path="row"+r+".png";
            using(var strip=new Bitmap(4*N,N)){
                using(var src=new Bitmap(path))
                using(var g=Draw(strip)){
                    int n=src.Height;
                    int w=n==220?360:380,x=(N-w)/2,y=n==220?11:3;
                    // One fixed lens for all four kicks. Keep the curved
                    // hair tip and chin at the same distance as the chair poses.
                    if(r==61){w=366;x=-2;y=-3;}
                    for(int i=0;i<4;i++){
                        int left=i*N;
                        g.SetClip(new Rectangle(left,0,N,N));
                        if(n==w)g.DrawImageUnscaled(src,left+x-i*n,y);
                        else g.DrawImage(src,new Rectangle(left+x,y,w,w),i*n,0,n,n,GraphicsUnit.Pixel);
                        if(n==220 && r!=61)LidMark(g,left+x+47.6f*w/220,y+136.1f*w/220,w*.79f/220);
                    }
                }
                strip.Save(path,ImageFormat.Png);
            }
        }
    }
    static void LidMark(Graphics g,float x,float y,float k){
        var state=g.Save();
        g.PixelOffsetMode=PixelOffsetMode.Default;
        using(var mat=new Matrix(k,k*.088f,k*.28f,k*.94f,x,y))
        using(var stroke=new Pen(Color.White,1.84f))
        using(var back=new SolidBrush(Color.FromArgb(184,156,207))){
            g.Transform=mat;
            g.FillEllipse(back,-9.2f,-9.2f,18.4f,18.4f);
            stroke.LineJoin=LineJoin.Round;
            stroke.EndCap=stroke.StartCap=LineCap.Round;
            using(var loop=new GraphicsPath()){
                loop.AddLine(-3.15f,1.82f,-3.15f,-5.85f);
                loop.AddLine(-3.15f,-5.85f,1.91f,-8.77f);
                loop.AddArc(-.71f,-9.47f,10.52f,10.52f,-120,142);
                for(int i=0;i<6;i++){g.DrawPath(stroke,loop);g.RotateTransform(60);}
            }
        }
        g.Restore(state);
    }
}
