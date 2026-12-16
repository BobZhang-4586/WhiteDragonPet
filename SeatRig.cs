using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

partial class IdleRig {
    // The table comes from the drawing with both hands in the lap. Its lid
    // and legs match the typing plate. Only the keyboard needed uncovering.
    static Bitmap Cut(Bitmap src,params int[] points){
        var b=new Bitmap(N,N);
        using(var g=Draw(b))
        using(var shape=new GraphicsPath()){
            var v=new Point[points.Length/2];
            for(int i=0;i<v.Length;i++)v[i]=new Point(points[2*i],points[2*i+1]);
            shape.AddPolygon(v);
            g.SetClip(shape);g.DrawImageUnscaled(src,0,0);
        }
        return b;
    }
    static Bitmap DeskPiece(Bitmap src){
        // Work from cell 1 of the reach strip, before the cup is visible.
        using(var frame=src.Clone(new Rectangle(N,0,N,N),PixelFormat.Format32bppArgb))
            return Cut(frame, 28,193,96,193,110,207,127,254,143,254,152,252,194,257,
                195,269,161,278,159,291,128,300,128,359,111,361,100,351,
                100,300,58,295,56,360,26,360,26,257,50,258);
    }
    // Follow the outside curve of the last lock, then the hip and hem.
    // Each row is a set of (height, right edge) pairs in the original art.
    static readonly int[][] outline={
        new[]{130,243,150,239,161,244,167,237,183,235,193,236,203,235,213,229,220,224,226,225,239,237,246,240,255,238,266,234,278,230,285,230,292,227,296,216,318,215,324,207,328,201,331,196,335,185,356,186},
        new[]{130,242,149,236,162,239,169,232,189,231,193,233,202,233,214,224,222,219,240,234,248,236,255,232,265,234,276,231,282,229,290,228,296,220,301,218,310,218,316,215,321,208,326,205,331,192,334,186,356,186},
        new[]{123,227,141,228,158,231,164,228,184,231,201,229,209,230,220,242,235,246,244,244,257,234,268,232,285,229,294,218,303,216,318,201,326,196,330,191,355,192},
        new[]{125,228,145,231,160,232,180,232,185,235,197,230,208,238,220,250,230,254,241,249,252,237,267,233,272,230,281,228,291,227,296,221,301,217,306,216,311,213,316,207,321,200,326,199,331,189,355,193},
        new[]{129,243,144,241,159,248,166,242,179,242,190,247,201,247,214,240,225,248,233,257,241,261,250,259,263,249,276,238,284,236,291,237,298,230,310,224,319,211,323,199,340,198,355,201},
        new[]{132,234,151,237,164,239,180,243,197,245,214,239,230,251,238,252,246,251,251,241,258,239,268,237,275,235,281,234,291,232,296,225,301,215,309,210,315,207,322,190,325,190,330,192,334,194,338,195,345,190,351,186,355,186},
        new[]{135,217,150,218,165,227,174,229,181,221,185,222,193,227,200,230,210,229,220,224,225,227,230,232,240,240,250,239,260,232,270,233,280,229,290,225,294,218,297,199,300,193,320,196,330,194,355,193},
        new[]{147,223,164,221,180,223,191,230,200,226,210,231,220,228,230,221,249,219,260,217,270,219,280,214,290,207,294,195,298,175,310,178,325,183,335,182,341,173,355,170},
        new[]{154,241,168,236,183,236,197,245,203,245,214,231,227,229,229,222,244,224,260,222,273,218,287,217,296,210}
    };
    static double EdgeAt(int[] edge,double y){
        if(y<edge[0])return 280;
        for(int i=2;i<edge.Length;i+=2)if(y<edge[i])
            return edge[i-1]+(edge[i+1]-edge[i-1])*(y-edge[i-2])/(edge[i]-edge[i-2]);
        return edge[edge.Length-1];
    }
    // The working tail swings into place behind the chair. Continue its
    // inner contour where the folded wing and back rail normally cover it.
    static Bitmap SeatTail(Bitmap typing){
        using(var plume=Cut(typing,314,155,356,155,356,308,299,308,299,287,311,239,
            312,230,325,230,319,211,308,193,302,185,305,174)){
            var b=new Bitmap(N,N);
            using(var g=Draw(b))
            using(var p=new GraphicsPath())
            using(var pen=new Pen(Color.FromArgb(118,89,135),2.25f))
            using(var fill=new LinearGradientBrush(new Point(300,162),new Point(300,316),Color.FromArgb(250,244,250),Color.FromArgb(217,197,226))){
                p.AddBezier(303,182,296,205,311,238,287,265);
                p.AddBezier(287,265,278,278,258,288,242,294);
                p.AddBezier(242,294,266,306,305,309,321,294);
                p.AddLine(321,294,327,217);
                p.AddLine(327,217,310,173);
                fill.Blend=new Blend{Factors=new[]{0f,.08f,.22f,1f},Positions=new[]{0f,.57f,.74f,1f}};
                g.FillPath(fill,p);
                g.DrawBezier(pen,303,182,296,205,311,238,287,265);
                g.DrawImageUnscaled(plume,0,0);
            }
            return b;
        }
    }
    static Bitmap SeatedHem(Bitmap lap){
        using(var frame=lap.Clone(new Rectangle(N,0,N,N),PixelFormat.Format32bppArgb))
            return Cut(frame,123,283,148,264,184,250,207,253,231,263,246,276,
                268,287,264,296,227,302,234,321,241,343,222,357,128,359,123,342);
    }
    static readonly int[] ankle={131,333,138,335,147,336,153,335,159,333,168,336,178,335,186,333,196,330};
    static readonly int[] toes={131,323,143,326,150,327,160,330,167,332,177,332,184,330,192,329};
    static readonly int[] drape={65,241,92,255,102,262,120,260,134,257,157,262,167,266,186,278,189,295,224,295};
    static readonly int[] sleeve={70,232,81,256,85,262,96,266,108,264,111,268,122,269,134,263,151,272,168,278,176,277,181,272,187,279,196,283,203,297,209,299,220,296};
    // Match the unscaled face to standing and typing before fitting the skirt
    // to the chair. A global floor correction also compresses the eyelids.
    static Bitmap Bend(byte[] raw,int stride,int step){
        int left=new[]{0,271,543,815}[step%4];
        int top=step<4?90:step<8?542:996;
        // Original sheet landmarks, in each drawing's own coordinates.
        double eye=new[]{156,140,129,128,144,130,125,134,144}[step];
        int crown=new[]{3,5,5,5,18,24,31,31,36}[step];
        int chin=new[]{140,144,144,145,154,165,171,167,181}[step];
        int halfWidth=new[]{77,78,79,80,81,82,84,86,86}[step];
        // The head tips toward the desk, then settles above the keyboard.
        int cx=new[]{180,176,172,168,167,171,181,191,196}[step];
        int high=new[]{16,13,11,11,15,21,25,24,22}[step];
        int neck=new[]{184,183,181,181,184,191,196,195,194}[step];
        int horn=new[]{125,123,126,129,130,127,124,122,126}[step];
        double scale=(neck-high)/(double)(chin-crown);
        int waist=new[]{180,181,183,185,187,189,195,204,205}[step];
        double hem=new[]{1,.57,.20,0,0,0,.37,0,0}[step];
        var pose=new Bitmap(N,N);
        var result=new byte[4*N*N];
        for(int y=0;y<N;y++)for(int x=0;x<N;x++){
            double v=crown+(y-high)/scale,foot=0;
            double below=0;
            if(y>neck){
                double t=(y-neck)/(double)(299-neck);
                v=chin+(292-chin)*t;
                if(y<299)v-=(step<4?14:step<6?8:5)*Math.Sin(t*Math.PI);
                else v=292+(y-299)*63/58.0;
                foot=v;
                v-=hem*(18+30*Ease(223,274,x))*Ease(202,336,y);
            }
            double dx=x-cx;
            double u=eye+dx/1.22;
            u+=(dx*horn/(2*halfWidth)-dx/1.22)*Ease(28,86,Math.Abs(dx))*Ease(212,130,y);
            double body=Ease(neck+4,294,y);
            double hip=157+(x-waist)/1.2;
            u+=(hip-u)*body;
            double boot=131+(x-125)/1.16;
            u+=(boot-u)*Ease(241,285,y)*Ease(264,122,x);
            if(step==7){
                u=eye+dx/1.22+(u-eye-dx/1.22)*Ease(239,164,y);
                if(y>neck)v=chin+1.065*(y-neck)+21*Ease(204,249,y);
                double lower=Ease(216,258,x);
                v-=lower*5*Ease(255,295,y);
                if(v>EdgeAt(drape,u))continue;
            }
            if(hem>0 && u<195){
                double edge=EdgeAt(step==6?toes:ankle,u);
                below=v-edge;
                if(v>edge){
                    if(step==0 || (step<3 && u>186))continue;
                    v=foot;
                }
            }
            if(step==8){
                u=eye+dx/1.22+(u-eye-dx/1.22)*Ease(239,164,y);
                u-=5*Ease(206,239,y)*Ease(254,202,x);
                if(y>neck)v=chin+(y-neck)*.995+(12+10*Ease(246,198,x))*Ease(206,236,y);
                v+=2*Ease(255,296,y)*Ease(224,266,x);
                if(v>EdgeAt(sleeve,u))continue;
            }
            if(y>357 || u<9 || u>=Math.Min(stride/4-left-1,v<248?278:269) || v<0 || v>=359)continue;
            double cover=EdgeAt(outline[step],v)-u;
            if(cover<-.5)continue;
            if(v>=222 && u<72+.31*(v-226) && v<276 || v>=274 && u<131)continue;
            int k=4*(y*N+x);
            DeskSample(raw,left+u,top+v,result,k,stride);
            if(hem>0 && u>=131 && u<195 && y>327 && v<foot && below>=-1.25){
                double line=.75*Ease(-1.3,-.5,below);
                for(int c=0;c<3;c++)result[k+c]=(byte)(result[k+c]*(1-line)+(c==1?86:122)*line*result[k+3]/255.0);
            }
            if(cover<.5)for(int j=k;j<k+4;j++)result[j]=(byte)Math.Round(result[j]*(cover+.5));
        }
        Pixels(pose,result);
        return pose;
    }
    // The original desk illustration only contains the visible end of the
    // chair. Extend the seat underneath the knees when the skirt lifts away.
    static void Wood(Graphics g,Pen pen,int light,int dark,params int[] points){
        var corners=new Point[points.Length/2];
        for(int i=0;i<corners.Length;i++)corners[i]=new Point(points[2*i],points[2*i+1]);
        using(var path=new GraphicsPath()){
            path.AddPolygon(corners);
            using(var wood=new LinearGradientBrush(path.GetBounds(),
                Color.FromArgb(255,Color.FromArgb(light)),Color.FromArgb(255,Color.FromArgb(dark)),25f))
                g.FillPath(wood,path);
            g.DrawPath(pen,path);
        }
    }
    static Bitmap EmptyChair(){
        var chair=new Bitmap(N,N);
        using(var g=Draw(chair))
        using(var pen=new Pen(Color.FromArgb(104,80,99),2.3f)){
            pen.LineJoin=LineJoin.Round;
            // The interior legs, back and side rail are behind the skirt.
            Wood(g,pen,0xdaaf95,0xb58879, 189,299,201,299,199,343,187,342);
            Wood(g,pen,0xd19b84,0xecc8b0, 280,299,291,296,300,343,289,346);
            Wood(g,pen,0xd5a589,0xedc7a9, 248,325,286,317,288,326,249,334);
            Wood(g,pen,0xdab192,0xf1ccae, 237,305,252,304,255,350,242,352);
            Wood(g,pen,0xd6a58d,0xf3d8c3, 236,225,247,224,238,288,224,288);
            Wood(g,pen,0xf4d4bc,0xce9b80, 236,225,303,233,302,249,233,241);
            Wood(g,pen,0xfce2ce,0xd6a586, 293,233,307,235,292,300,278,296);
            Wood(g,pen,0xf6d5bc,0xd6a688, 184,291,246,281,295,293,295,305,237,314,184,304);
            Wood(g,pen,0xffe5ce,0xedc1a5, 184,291,246,281,295,293,235,302);
            using(var light=new Pen(Color.FromArgb(185,255,234,217),2.5f)){
                g.DrawLine(light,296,235,282,294);
                g.DrawLine(light,241,315,244,349);
                g.DrawLine(light,286,308,292,343);
                g.DrawLine(light,237,304,293,295);
            }
        }
        // Match the sampling of the original furniture.
        using(chair)
        using(var scaled=new Bitmap(chair,220,220))return new Bitmap(scaled,N,N);
    }
    // The same foreground is used in either direction. Row 84 holds the
    // four pickup poses. Row 85 holds the furniture only, so the real angle
    // of the last kick survives button-up without tilting the chair.
    static void ChairDrag(Bitmap originalDesk){
        using(var desk=Cut(originalDesk,25,189,109,189,126,256,148,254,151,253,192,258,195,268,155,280,
            153,290,127,299,124,361,21,361))
        using(var air=new Bitmap("row61.png"))
        using(var lap=new Bitmap("row80.png"))
        using(var legs=lap.Clone(new Rectangle(N,0,N,N),PixelFormat.Format32bppArgb))
        using(var raised=air.Clone(new Rectangle(3*N,0,N,N),PixelFormat.Format32bppArgb))
        using(var chair=EmptyChair())
        using(var seated=Cut(legs,116,248,158,248,188,224,237,224,273,224,302,193,310,175,315,156,354,156,361,361,112,361))
        using(var body=Cut(raised,0,0,362,0,362,227,302,225,278,243,268,249,274,264,269,277,
            242,287,232,275,225,257,210,244,198,231,190,222,184,225,176,226,165,227,154,242,134,261,107,252,89,224,0,227))
        using(var skirt=Cut(legs,129,336,143,322,144,303,149,299,168,292,179,287,189,286,199,289,211,296,
            222,307,232,327,242,343,235,356,143,356,129,341))
        using(var poses=new Bitmap(4*N,N))
        using(var furniture=new Bitmap(4*N,N)){
            using(var g=Draw(poses)){
                g.SetClip(new Rectangle(0,0,N,N));
                g.DrawImageUnscaled(seated,0,0);
                g.DrawImageUnscaled(body,20,11);
                g.DrawImageUnscaled(desk,0,0);
                g.ResetClip();
                g.DrawImageUnscaled(raised,N+18,6);
                g.DrawImageUnscaled(skirt,N+9,-42);
                g.DrawImageUnscaled(raised,2*N+10,1);
                g.DrawImageUnscaled(raised,3*N+3,-2);
            }
            using(var g=Draw(furniture))for(int i=0;i<4;i++){
                int drop=new[]{80,0,29,121}[i];
                g.DrawImageUnscaled(chair,i*N,i==3?85:0);
                g.DrawImageUnscaled(desk,i*N,drop);
            }
            poses.Save("row84.png",ImageFormat.Png);
            furniture.Save("row85.png",ImageFormat.Png);
        }
    }
    static void BakeDesk(){
        using(var sheet=new Bitmap(assets+"settle.png"))
        using(var stand=new Bitmap("row30.png"))
        using(var typing=new Bitmap("row6.png"))
        using(var palm=new Bitmap("row11.png"))
        using(var empty=new Bitmap("row18.png"))
        using(var desk=DeskPiece(empty))
        using(var lap=new Bitmap("row80.png"))
        using(var seated=SeatedHem(lap))
        using(var tail=SeatTail(typing))
        using(var chair=EmptyChair()){
            ChairDrag(desk);
            var raw=Pixels(sheet);
            foreach(int row in new[]{58,1,56,57})
            using(var strip=new Bitmap(4*N,N)){
                using(var g=Draw(strip))for(int f=0;f<4;f++){
                    int left=N*f;
                    g.SetClip(new Rectangle(left,0,N,N));
                    if(row==57 && f!=0){
                        int source=f-1;
                        g.DrawImageUnscaled(f==1?typing:palm,left-source*N,0);
                        continue;
                    }
                    int drop=row==58?new[]{144,68,18,0}[f]:0;
                    if(row==58){
                        g.DrawImageUnscaled(chair,left,drop);
                        g.DrawImageUnscaled(stand,left,0);
                        // The front edge of the chair sits in front of the tail.
                        using(var cover=new GraphicsPath()){
                            cover.AddPolygon(new[]{
                                new Point(left+281,225),new Point(left+279,254),new Point(left+265,282),
                                new Point(left+281,307),new Point(left+278,329),new Point(left+251,353),
                                new Point(left+318,353),new Point(left+318,225)});
                            var saved=g.Save();
                            g.SetClip(cover,CombineMode.Intersect);
                            g.DrawImageUnscaled(chair,left,drop);
                            g.Restore(saved);
                        }
                    }else{
                        int n=row==57?8:(row==1?0:4)+f;
                        g.DrawImageUnscaled(tail,left+new[]{-28,-23,-19,-15,-12,-8,-4,0,0}[n],new[]{21,17,13,10,7,4,2,0,0}[n]);
                        g.DrawImageUnscaled(chair,left,0);
                        if(n>=7)g.DrawImageUnscaled(seated,left,0);
                        if(n==8)g.DrawImageUnscaled(desk,left,0);
                        using(var body=Bend(raw,sheet.Width*4,n))
                            g.DrawImageUnscaled(body,left,0);
                        if(n==8)g.SetClip(new Rectangle(left+18,190,106,110));
                    }
                    g.DrawImageUnscaled(desk,left,drop);
                }
                strip.Save("row"+row+".png",ImageFormat.Png);
            }
        }
    }
}

