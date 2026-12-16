using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Registration runs at build time. The desktop only selects a pre-rendered pose.
partial class IdleRig {
    // The standing idle drawing supplies the entire character, even at full stretch.
    // Borrow only the new forearms, upper arms and open mouth in local coordinates.
    // Sweep out gently with the rising arms, then settle back to neutral.
    static readonly int[] yawnPhase={0,1,2,4,6,8,10,12,9,6,3,0};
    static readonly int[] yawnEyes={0,0,1,1,2,2,2,3,3,3,1,0};
    static readonly int[,] yawnPose={
        // Sheet origin, elbow, fist or open palm, arm radius.
        {   0,  0, 0,  0, 0,  0, 0},
        { 550,  0,30,227,53,261,11},
        { 901,  2,31,217,29,249,12},
        {1249,  0,31,218,25,199,12},
        { 202,362,35,209,32,184,13},
        { 550,363,35,200,53,164,14},
        { 901,360,52,176,80,155,13},
        {1250,356,55,166,86,134,14},
        { 203,723,50,203,81,168,14},
        { 552,722,38,216,58,200,14},
        { 901,721,30,227,53,260,11}
    };
    static double ArmMask(double x,double y,double ax,double ay,double bx,double by,double radius){
        double dx=bx-ax,dy=by-ay;
        double t=Math.Max(0,Math.Min(1,((x-ax)*dx+(y-ay)*dy)/(dx*dx+dy*dy)));
        double u=x-ax-dx*t,v=y-ay-dy*t;
        return Ease(radius+4,radius,Math.Sqrt(u*u+v*v));
    }
    static void PutDetail(byte[] sheet,byte[] pixel,byte[] dst,int k,int n,double u,double v,double weight){
        if(weight<=0)return;
        Sample(sheet,yawnPose[n,0]+u,yawnPose[n,1]+v,pixel,0);
        for(int c=0;c<4;c++)dst[k+c]=(byte)(.5+dst[k+c]*(1-weight)+pixel[c]*weight);
    }
    static void YawnLayer(byte[] sheet,byte[] pixel,byte[] dst,int k,int n,double u,double v){
        double x=Math.Abs(u);
        if(n==0 || n==11 || x>108 || v<110 || v>282)return;
        int ex=yawnPose[n,2],ey=yawnPose[n,3],wx=yawnPose[n,4],wy=yawnPose[n,5],r=yawnPose[n,6];
        // Cover the former arm position too, leaving the brooch and collar in place.
        double rest=Ease(12,17,x)*Ease(40,32,x)*Ease(182,190,v)*Ease(247,239,v);
        double upper=ArmMask(x,v,20,196,ex,ey,r);
        double forearm=ArmMask(x,v,ex,ey,wx,wy,r);
        double radius=Math.Sqrt((x-wx)*(x-wx)+(v-wy)*(v-wy));
        double fist=Ease(22,18,radius);
        // Reuse the same side seams while the hands are clear of the waist.
        if(n>=3 && n<=9){
            double seam=u+(u<0?-1:2)*Ease(216,238,v);
            PutDetail(sheet,pixel,dst,k,7,seam,v,rest*Ease(201,209,v));
            rest*=Ease(210,203,v);
        }
        double weight=Math.Max(Math.Max(upper,forearm),Math.Max(fist,rest))*Ease(6,11,x);
        // Preserve the jaw line between the lifted fists.
        weight*=Math.Max(Ease(18,28,x),Ease(181,186,v));
        if(n>=3 && n<=6)weight=Math.Max(weight,Ease(15,9,x)*Ease(150,154,v)*Ease(177,173,v));
        if(n==6 || n==8){
            // Keep the ear tips and wing edges of the idle drawing.
            double hand=Ease(20,17,radius);
            weight*=Math.Max(hand,Ease(wx+1,wx-5,x));
        }
        PutDetail(sheet,pixel,dst,k,n,u,v,weight);
    }
    static void Pose(byte[] src,byte[] dst,int n,byte[] yawn=null){
        int f=yawn==null?n%40:yawnPhase[n];
        byte[] pixel=yawn==null?null:new byte[4];
        double phase=f*Math.PI/20;
        double lean=n<40?0:Ease(13,22,f)*(1-Ease(29,39,f));
        double angle=lean*Math.PI/30,cs=Math.Cos(angle),sn=Math.Sin(angle);
        int face=n<40?(f==25||f==28?1:f==26||f==27?2:0):
            (f<18||f>34?0:f==18||f==34?1:f>=22&&f<=29?4:3);
        if(yawn!=null)face=yawnEyes[n];
        int[] fx={552,552,898,898,1245},fy={0,360,360,716,716};
        // Angles accumulate along each lock. A travelling bend lags toward the ends.
        double[,] hair=new double[2,8];
        for(int side=0;side<2;side++)
            for(int j=1;j<8;j++)
                hair[side,j]=hair[side,j-1]+30*Math.Sin(.068*Math.Sin(phase-.52*j+.32*side));
        for(int py=0;py<380;py++)for(int px=0;px<380;px++){
            double x=px-190,y=py,ax=Math.Abs(x);
            if(y<0||y>365||ax>178)continue;
            double outer=Ease(21+Math.Max(0,y-220)*.29,57+Math.Max(0,y-220)*.19,ax);
            double head=1-Ease(181,202+47*outer,y);
            double u=x+head*((cs-1)*x+sn*(y-181));
            double v=y+head*((cs-1)*(y-181)-sn*x);
            double joint=Math.Min(6.99,Math.Max(0,(y-152)/30));
            int j=(int)joint,s=x<0?0:1;
            double flow=hair[s,j]+(hair[s,j+1]-hair[s,j])*(joint-j);
            // The folded wing hinges at the shoulder, behind the long locks.
            double wing=Ease(68,114,ax)*Ease(165,196,y)*(1-Ease(213,239,y));
            v-=wing*3*Math.Sin(phase+.5);
            // Keep the base behind the hair. The upper tail follows the lower joint.
            double tail=Ease(93,119,x)*Ease(319,230,y)*Ease(155,186,y);
            double wag=.133*Math.Sin(phase-.4)+.049*Math.Sin(phase-1.1);
            u-=outer*flow*(1-tail);
            u+=tail*((Math.Cos(wag)-1)*(x-95)+Math.Sin(wag)*(y-302));
            v+=tail*((Math.Cos(wag)-1)*(y-302)-Math.Sin(wag)*(x-95));
            if(v<0||v>=360||Math.Abs(u)>172)continue;
            int k=4*(py*1520+n%4*380+px);
            bool expression=face!=0 && ((Math.Abs(u)<47 && v>=124 && v<=155) ||
                (face==4 && Math.Abs(u)<14 && v>155 && v<174));
            int pose=expression?face:0;
            Sample(src,fx[pose]+u,fy[pose]+v,dst,k);
            if(yawn!=null)YawnLayer(yawn,pixel,dst,k,n,u,v);
        }
    }
    static void BakeWindow(){
        // Keep the sill fixed when the head turns. Only the window fades.
        using(var turn=new Bitmap("row2.png"))
        using(var look=new Bitmap("back-poses.png"))
        using(var window=new Bitmap("window-poses.png"))
        using(var composite=new Bitmap(1520,380))
        using(var breeze=new Bitmap(1520,380))
        using(var backdrop=window.Clone(new Rectangle(278,10,78,104),PixelFormat.Format32bppArgb)){
            var pixels=Pixels(look);
            var moving=new byte[pixels.Length];
            for(int i=0;i<4;i++){
                // A small follow-through in the rear locks and the tail, with the head fixed.
                double phase=(i+1)*Math.PI/2;
                double angle=.086*Math.Sin(phase);
                for(int y=1;y<363;y++)for(int x=5;x<375;x++){
                    double tail=Ease(104,66,x)*Ease(321,223,y)*Ease(163,196,y);
                    double u=x+tail*((Math.Cos(angle)-1)*(x-89)+Math.Sin(angle)*(y-302));
                    double v=y+tail*((Math.Cos(angle)-1)*(y-302)-Math.Sin(angle)*(x-89));
                    double lockWeight=Ease(155,330,y)*(1-tail);
                    double lag=(y-155)*.009;
                    u+=lockWeight*4.3*(Math.Sin(phase-lag)+Math.Sin(lag));
                    Sample(pixels,380+u,v,moving,4*(y*1520+i*380+x),1520*4);
                }
            }
            Pixels(breeze,moving);
            using(var g=Graphics.FromImage(look))
            using(var h=Graphics.FromImage(breeze)){
                for(int i=0;i<4;i++){
                    g.DrawImageUnscaled(backdrop,i*380+287,10);
                    h.DrawImageUnscaled(backdrop,i*380+287,10);
                }
            }
            using(var g=Graphics.FromImage(composite)){
                g.DrawImage(look,new Rectangle(0,0,760,380),0,0,760,380,GraphicsUnit.Pixel);
                for(int i=2;i<4;i++){
                    using(var attr=new ImageAttributes()){
                        attr.SetColorMatrix(new ColorMatrix{Matrix33=i==2?.33f:.74f});
                        g.DrawImage(backdrop,new Rectangle(380*i+287,10,78,104),0,0,78,104,GraphicsUnit.Pixel,attr);
                    }
                    g.DrawImage(turn,new Rectangle(380*i,0,380,380),380*i,0,380,380,GraphicsUnit.Pixel);
                }
            }
            composite.Save("row4.png",ImageFormat.Png);
            look.Save("row55.png",ImageFormat.Png);
            breeze.Save("row59.png",ImageFormat.Png);
        }
    }
    // Drawing-space corrections in pixels, independent of playback time.
    static int JawOffset(int row,int frame){
        switch(row){
            case 2:return new[]{1,3,5,0}[frame];
            case 3:return new[]{1,1,2,3}[frame];
            case 5:return 2;
            case 19:return new[]{3,2,1,0}[frame];
            case 50:return new[]{-4,0,5,5}[frame];
            case 52:return 5;
            case 53:return new[]{3,3,4,4}[frame];
            case 54:return new[]{7,9,6,9}[frame];
            case 55:return new[]{6,0,2,1}[frame];
            default:return 0;
        }
    }
    static void Bake(string name,int[] rows,int[] centers,int[] top,int[] bottom){
        using(var sheet=new Bitmap(assets+name+".png")){
            var src=Pixels(sheet);
            for(int r=0;r<3;r++)if(rows[r]>=0)using(var row=new Bitmap(1520,380)){
                var dst=new byte[1520*380*4];
                // Keep the forward-facing flower clip until it turns out of sight.
                bool profile=name=="return" && r==0;
                if(profile)using(var front=new Bitmap("row2.png"))dst=Pixels(front);
                for(int i=profile?3:0;i<4;i++){
                    int k=r*4+i;
                    // A bent knee lowers the crown while the head stays close to full size.
                    int height=rows[r]==50?new[]{314,323,338,346}[i]:346;
                    double scale=(bottom[k]-top[k])/(double)height;
                    int id=rows[r];
                    bool lift=id==60 || id==62;
                    int bend=lift?(id==60?i:3-i):0;
                    // Bring the lower jaw to the same mark as standing.
                    // Preserve foreshortening in profile and leave the feet
                    // and the hands holding the phone in their own positions.
                    int correction=JawOffset(id,i);
                    // Lead the outstretched hands with a turn about the
                    // collar, and unwind the same arc on the way down.
                    double angle=-.145*Ease(0,3,bend),cs=Math.Cos(angle),sn=Math.Sin(angle);
                    for(int y=lift?1:7;y<361;y++)for(int x=10;x<370;x++){
                        double u=centers[k]+(x-190)*(lift?1:scale);
                        double v=lift?top[k]+y-11:bottom[k]+(y-357)*scale;
                        if(lift){
                            double head=Ease(241,169,y);
                            u+=head*((cs-1)*(x-190)+sn*(y-179));
                            v+=head*((cs-1)*(y-179)-sn*(x-190));
                            v+=bend*1.5*Ease(182,12,y);
                            // The outer hair and hem follow the lift. The
                            // shoes stay below the dress as the knees tuck.
                            double edge=Ease(30,68,Math.Abs(x-190));
                            v+=Ease(216,304,y)*Ease(1,3,bend)*(5+10*edge);
                            u+=(x-190)*.073*Ease(215,290,y)*Ease(1,3,bend);
                        }else if(correction!=0){
                            int crown=357-height;
                            v-=scale*correction*Ease(crown+4,crown+162,y)*Ease(crown+231,crown+172,y);
                        }
                        if(u>=362*i && u<362*(i+1)-1 && v>=0 && v<1085 && v>=top[k]-2 && v<bottom[k]+2)
                            Sample(src,u,v,dst,4*(1520*y+380*i+x));
                    }
                }
                Pixels(row,dst);
                row.Save(rows[r]==4?"window-poses.png":rows[r]==55?"back-poses.png":"row"+rows[r]+".png",ImageFormat.Png);
            }
        }
    }
}
