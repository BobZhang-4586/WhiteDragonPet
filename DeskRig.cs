using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Registration runs at build time. The desktop only selects a pre-rendered pose.
partial class IdleRig {
    // The cheek rests on the palm. Keep both elbows, the laptop and the chair fixed.
    static void BakeRest(){
        using(var chin=new Bitmap("row11.png"))
        using(var blink=new Bitmap("row10.png")){
            var pose=Pixels(chin);
            var lids=Pixels(blink);
            for(int strip=0;strip<6;strip++)using(var row=new Bitmap(880,220)){
                var dst=new byte[880*220*4];
                for(int i=0;i<4;i++){
                    int frame=strip*4+i;
                    double phase=frame*Math.PI/12;
                    double inhale=(1-Math.Cos(phase))*.5;
                    double turn=.017*inhale;
                    double wag=.095*Math.Sin(phase);
                    for(int y=0;y<219;y++)for(int x=0;x<220;x++){
                        double neck=Ease(143,97,y)*Ease(58,89,x)*Ease(191,167,x);
                        double head=neck*Ease(122,93,y);
                        double u=x+head*((Math.Cos(turn)-1)*(x-99)+Math.Sin(turn)*(y-99));
                        double v=y+head*((Math.Cos(turn)-1)*(y-99)-Math.Sin(turn)*(x-99));
                        v+=neck*inhale*(.65+.95*Ease(108,132,y));
                        double lockMotion=Ease(95,62,y)*Ease(56,68,x)*Ease(97,77,x)
                            +Ease(142,168,x)*Ease(194,180,x)*Ease(106,78,y);
                        u-=lockMotion*(1.9*Math.Sin(phase-y*.018)+1.9*Math.Sin(y*.018));
                        double tail=Ease(182,198,x)*Ease(158,110,y)*Ease(84,97,y);
                        u+=tail*((Math.Cos(wag)-1)*(x-191)+Math.Sin(wag)*(y-148));
                        v+=tail*((Math.Cos(wag)-1)*(y-148)-Math.Sin(wag)*(x-191));
                        if(v<0 || v>=219 || u<0 || u>=219)continue;
                        int k=(y*880+i*220+x)*4;
                        DeskSample(pose,440+u,v,dst,k);
                        if(frame==15)ClosedEyes(lids,dst,k,u,v);
                    }
                }
                PinDesk(dst,63+strip);
                Pixels(row,dst);
                row.Save("row"+(63+strip)+".png",ImageFormat.Png);
            }
        }
    }
    // Register the two eyelids from the existing closed-eye pose separately.
    static void ClosedEyes(byte[] lids,byte[] dst,int k,double x,double y){
        bool left=x<116;
        double dx=x-(left?101.8:133.8);
        double dy=y-(left?87.8:81.5)+dx*(left?.31:.14);
        double radius=dx*dx/(left?120:163)+dy*dy/(dy<0?(left?125:164):112);
        if(radius>1.15)return;
        double sx=(left?104:137)+dx*.85;
        double sy=(left?97.7:92.2)+dy*.78-dx*.08;
        // The upturned cheek has a different contour from the keyboard
        // pose. Keep its outline and the edge of the hand outside the lid.
        if(left && sy>100)sx=Math.Max(sx,98+1.18*(sy-100));
        DeskSample(lids,660+sx,sy,dst,k);
    }
    // The hands, expressions and props are the original drawings. Register
    // their shared silhouette once. Never use a whole alternate body to blink.
    static byte[] fixedDesk;
    const int Span=880;
    static int At(int frame,int x,int y){return 4*(Span*y+frame*220+x);}
    static void CopyInk(byte[] src,int from,byte[] dst,int to,double t=1){
        if(t<=0)return;
        for(int c=0;c<4;c++)dst[to+c]=t>=1?src[from+c]:(byte)(.5+dst[to+c]*(1-t)+src[from+c]*t);
    }
    static void SaveDesk(int id,byte[] pixels){
        PinDesk(pixels,id);
        using(var strip=new Bitmap(Span,220)){
            Pixels(strip,pixels);
            strip.Save("row"+id+".png",ImageFormat.Png);
        }
    }
    static void BakeSeated(){
        byte[][] original=new byte[81][];
        foreach(int id in new[]{6,7,8,10,11,12,13,14,24,25,26})
        using(var strip=new Bitmap(assets+"desk/row"+id+".png"))original[id]=Pixels(strip);
        fixedDesk=original[6];
        foreach(string name in new[]{"reach","reaction","completion"})
        using(var sheet=new Bitmap(assets+name+".png")){
            Pixels(sheet,Pixels(sheet));
            for(int r=0;r<3;r++)using(var strip=new Bitmap(Span,220)){
                int id=name=="completion"?78+r:name=="reaction"?15+r:new[]{18,20,21}[r];
                using(var g=Draw(strip))for(int i=0;i<4;i++)
                    g.DrawImage(sheet,new Rectangle(i*220+3,0,214,216),i*362,r*362,362,362,GraphicsUnit.Pixel);
                original[id]=Pixels(strip);
            }
        }
        for(int r=6;r<original.Length;r++)if(original[r]!=null){
            var result=new byte[fixedDesk.Length];
            for(int f=0;f<4;f++)RegisterPose(original,r,f,result);
            SaveDesk(r,result);
        }
    }
    // Keep the keyboard, chair, skirt hem, seat and tail base on their marks.
    // These are anatomical boundaries, not a dissolve between two drawings.
    static double MovingSide(int cell,int x,int y){
        // Follow the outline of the last curl. A horizontal cut here would
        // leave a second floating tip when the head turns away from the user.
        double edge=211-25*Ease(76,94,y)-28*Ease(97,118,y)+6*Ease(121,141,y);
        if(cell==87 || cell==59 || cell==86){
            edge+=9*Ease(93,107,y)*Ease(123,110,y);
            // Protect the inner tail curve when the loose curl drops beside it.
            edge=Math.Min(edge,181+Math.Max(0,104-y)*1.6);
            if(cell==59)edge+=49*Ease(143,129,y);
        }
        if(cell==320 || cell==321)edge+=7*Ease(120,99,y);
        if(cell==322)edge+=48*Ease(78,94,y)*Ease(136,114,y);
        if(cell==97)edge+=19*Ease(119,128,y)*Ease(153,143,y);
        return Ease(edge+2,edge-2,x)*Ease(180,174,y);
    }
    static double Sleeve(int x,int y){
        double waist=179-Math.Max(0,x-148)*.9;
        return Ease(104,115,y)*Ease(waist,waist-4,y)*Ease(62,76,x)*Ease(173,165,x);
    }
    static double Eye(int x,int y,bool both){
        bool left=x<118;
        if(left && !both)return 0;
        double dx=x-(left?104:136),dy=y-(left?95:90)+dx*(left?.035:.19);
        double r=dx*dx/(left?167:246)+dy*dy/(left?96:128);
        return Ease(1.26,.97,r);
    }
    static void RegisterPose(byte[][] raw,int row,int frame,byte[] dst){
        int cell=row*4+frame;
        bool reach=row==18 || row==20;
        bool prop=row>=12 && row<=14;
        bool message=row>=24 && row<=26;
        bool reaction=row>=15 && row<=17;
        bool celebration=row>=78;
        bool still=cell==28 || cell==31 || cell==40 || cell==44 || cell==96 || cell==107;
        for(int y=0;y<220;y++)for(int x=0;x<220;x++){
            int k=At(frame,x,y),basis=At(0,x,y);
            CopyInk(fixedDesk,basis,dst,k);
            if(still)continue;
            // The sleep sheet has a stray fleck above the laptop.
            if(cell==87 && x<63 && y>=105 && y<112){
                Array.Clear(dst,k,4);
                continue;
            }
            if(row==6 || cell==47){
                // The first drawing of the lifted wrist also leads into the palm.
                CopyInk(fixedDesk,At(cell==47?1:frame,x,y),dst,k,
                    Ease(110,121,y)*Ease(168,160,y)*Ease(158,147,x)*Ease(66,77,x));
                continue;
            }
            if(row==10 || row==7){
                // Closed and half-open lids keep the original eye shape.
                double eye=Eye(x,y,row==10);
                if(row==10)CopyInk(raw[10],k,dst,k,eye);
                else {
                    int from=At(frame,x,Math.Min(219,y+2));
                    CopyInk(raw[7],from,dst,k,eye);
                }
                continue;
            }
            if(row==8){
                // Only the playful idle gesture uses the original tongue.
                CopyInk(raw[11],At(2,x,y),dst,k,MovingSide(46,x,y)*Ease(172,157,y));
                double a=(x-118)/8.0,b=(y-97)/6.0;
                if(frame==2)CopyInk(raw[8],At(2,x,y+Math.Min(1,219-y)),dst,k,Ease(1,.60,a*a+b*b));
                continue;
            }
            if(row==11){
                // Palm, sleeve and upturned face are one unbroken drawing.
                CopyInk(raw[row],k,dst,k,MovingSide(cell,x,y)*Ease(172,157,y));
                continue;
            }
            double u=x,v=y;
            if(prop)u-=2*Ease(60,110,x);
            if(reaction || reach || row==21 || celebration){
                u+=Ease(57,110,x)*(celebration?2:1.6);
                v+=Ease(184,152,y)*Ease(65,90,x)*(reach?3:celebration?1:1.65);
            }
            // The open arm passes just above the lid before relaxing.
            if(cell==322)v+=5*Ease(104,68,x)*Ease(83,99,y)*Ease(136,117,y);
            if(row==18 && frame==3){
                // Carry the exact same handle, hands and sleeves as the next
                // drawing. The shoulders and elbows remain on their pivots.
                u=x-2*Ease(60,110,x);
                v=y-9*Ease(109,131,y)*Ease(179,151,y)*Ease(73,91,x)*Ease(155,130,x);
            }
            if(row==20 && frame==3){
                u=x-2*Ease(60,110,x);
                v=y-6*Ease(109,130,y)*Ease(176,151,y)*Ease(72,97,x)*Ease(155,130,x);
            }
            // The reaction and completion sheets have taller heads than
            // typing and palm rest. Register at the collar before sampling,
            // without displacing the hands, cup or other points of contact.
            if(reaction || celebration || prop || row==21){
                double skull=Ease(132,104,y);
                double width=prop?-.028:row==21?.016:celebration?.030:.014;
                double height=prop?(row==12?0:-.028):row==21?.024:celebration?.054:.046;
                // The stretched pose already lifts the jaw toward the horns.
                if(row==80 && frame<3){height=.025;width=.012;}
                if(row==17 && frame==3)height=.018;
                u+=skull*width*(x-119);
                v+=skull*height*(y-110);
            }
            if(u<1 || u>=219 || v<1 || v>=219)continue;
            int id=row,f=frame;
            if(reach && frame==3){id=row==18?12:13;f=0;}
            double weight=1;
            if(reach || cell==60 || cell==64 || cell==68 || cell==84 || message && frame!=0 && row==24 || cell==105)
                weight=Sleeve(x,y)*MovingSide(cell,x,y);
            else weight=MovingSide(cell,x,y);
            if(cell==97)weight=Math.Max(weight,Ease(148,157,x)*Ease(185,178,x)*Ease(115,125,y)*Ease(154,146,y));
            if(weight<=0)continue;
            DeskSample(raw[id],220*f+u,v,dst,k);
            if(weight<1)CopyInk(fixedDesk,basis,dst,k,1-weight);
        }
    }
    static void PinDesk(byte[] pose,int id){
        for(int i=0;i<4;i++)for(int y=0;y<220;y++)for(int x=0;x<220;x++){
            bool lid=y>=111 && x<Math.Min(77,68+(y-117)*.30);
            bool table=y>=154 && x<76 || y>=158 && x<Math.Max(76,102-(y-158)*3.5);
            bool fixedSeat=y>=180 || y>=154 && x>=173;
            if(lid || table || fixedSeat)CopyInk(fixedDesk,At(0,x,y),pose,At(i,x,y));
        }
    }
    // Lean from the waist. Carry the collar and the skull base to the same
    // joint, then let the head counter-rotate to keep her gaze on the laptop.
    static void LeanPoint(double x,double y,double t,double sin,double cos,double headSin,double headCos,
                          out double u,out double v){
        const double hipX=135,hipY=159,neckX=126,neckY=111;
        double dx=x-hipX+3.2*t,dy=y-hipY-1.1*t;
        double tx=hipX+cos*dx+sin*dy,ty=hipY-sin*dx+cos*dy;
        double head=Ease(119,104,ty);
        double hx=tx-neckX,hy=ty-neckY;
        double sx=tx+head*((headCos-1)*hx+headSin*hy);
        double sy=ty+head*((headCos-1)*hy-headSin*hx)-1.85*t*Ease(121,108,ty);
        // The sleeve folds towards a planted wrist while the hips stay seated.
        double sleeve=Ease(96,134,x);
        double body=Ease(139+25*sleeve,109+8*sleeve,y);
        body*=1-Ease(94,116,y)*Ease(98,69,x);
        double back=Ease(72,94,y);
        body*=1-Ease(181-35*back,219-31*back,x);
        u=x+body*(sx-x);
        v=y+body*(sy-y);
    }
    // Nods and side tilts use a smaller pivot than the two-joint lean.
    static void BakeFocus(){
        using(var sheet=new Bitmap("row6.png"))
        using(var blink=new Bitmap("row10.png"))
        using(var wink=new Bitmap("row7.png")){
            var src=Pixels(sheet);
            var lids=Pixels(blink);
            var smile=Pixels(wink);
            double[] degrees={-2.6,-10.5,4.8,1.25},dx={-.6,0,0,0},dy={3.7,0,0,-.85};
            for(int id=69;id<=74;id++)using(var row=new Bitmap(880,220)){
                int kind=id==74?3:id>=72?1:id-69;
                var dst=new byte[880*220*4];
                for(int i=0;i<4;i++){
                    double amount=Ease(0,3,i);
                    if(kind==1)amount=id==73?new[]{1.01,1.018,1.009,1}[i]:Ease(0,7,(id==72?4:0)+i);
                    if(kind==3)amount=new[]{0,.7,1,.45}[i];
                    double angle=degrees[kind]*amount*Math.PI/180;
                    double sn=Math.Sin(angle),cs=Math.Cos(angle);
                    double counter=6.9*amount*Math.PI/180;
                    double headSin=Math.Sin(counter),headCos=Math.Cos(counter);
                    for(int y=0;y<219;y++)for(int x=0;x<219;x++){
                        double u,v;
                        if(kind==1)LeanPoint(x,y,amount,sn,cs,headSin,headCos,out u,out v);
                        else{
                            double weight=Ease(138,108,y)*Ease(211,181,x)*Ease(30,53,x);
                            weight*=1-Ease(96,116,y)*Ease(96,69,x);
                            if(y>78)weight*=1-Ease(174,191,x)*Ease(78,93,y);
                            u=x+weight*((cs-1)*(x-126)+sn*(y-111)-amount*dx[kind]);
                            v=y+weight*((cs-1)*(y-111)-sn*(x-126)-amount*dy[kind]);
                        }
                        if(v<0 || v>=219 || u<0 || u>=219)continue;
                        int k=(880*y+i*220+x)*4;
                        if(kind==3){
                            // The half wink uses one complete eyelid from the
                            // registered blink rather than covering a second lash.
                            if(i==0 || i==3)DeskSample(u>119?lids:src,(u>119?440:0)+u,v,dst,k);
                            else DeskSample(smile,440+u,v,dst,k);
                        }else DeskSample(src,u,v,dst,k);
                        // A soft half-lid comes from her real blink. Keep both corners
                        // of each eye registered while the head moves towards the laptop.
                        bool right=u>119;
                        if(id==72 || id==73){
                            double ex=u-(right?135:104),ey=v-(right?90:95)+ex*(right?.2:.09);
                            if(ex*ex/(right?230:143)+ey*ey/128<1)
                                DeskSample(lids,440+u+(right?.4:0),v+2.0,dst,k);
                        }
                    }
                }
                PinDesk(dst,id);
                Pixels(row,dst);
                row.Save("row"+id+".png",ImageFormat.Png);
            }
        }
    }
    // The near side of the face rises gently with a breath. The cheek stays on
    // the folded arms while asleep. The tail follows a slower, offset rotation.
    static void Hold(int source,int frame,int id,bool asleep){
        using(var sheet=new Bitmap("row"+source+".png"))
        using(var row=new Bitmap(880,220)){
            var pose=Pixels(sheet);
            var dst=new byte[880*220*4];
            for(int i=0;i<4;i++){
                double t=(i+1)*Math.PI*.5,breath=.5-.5*Math.Cos(t);
                double wag=Math.Sin(t)*(asleep?.04:.067);
                for(int y=0;y<219;y++)for(int x=0;x<219;x++){
                    double body=Ease(137,asleep?71:98,y)*Ease(49,84,x)*Ease(194,175,x);
                    double tail=Ease(180,201,x)*Ease(158,111,y)*Ease(84,98,y);
                    double u=x+tail*((Math.Cos(wag)-1)*(x-192)+Math.Sin(wag)*(y-151));
                    double v=y+tail*((Math.Cos(wag)-1)*(y-151)-Math.Sin(wag)*(x-192));
                    v+=body*breath*(asleep?1.2:1);
                    if(id==82){
                        // Opposite thumb beats on the phone, with the screen cradled in her hands.
                        double tap=Ease(111,125,y)*Ease(157,143,y)*Ease(91,101,x)*Ease(142,133,x);
                        v+=tap*(1.75*Math.Sin(t)*Math.Tanh((x-119)*.24)+breath*.7);
                        u+=tap*.45*Math.Cos(t);
                    }
                    if(u>=0 && u<219 && v>=0 && v<219)
                        DeskSample(pose,frame*220+u,v,dst,4*(y*880+i*220+x));
                }
            }
            PinDesk(dst,id);
            Pixels(row,dst);row.Save("row"+id+".png",ImageFormat.Png);
        }
    }
}
