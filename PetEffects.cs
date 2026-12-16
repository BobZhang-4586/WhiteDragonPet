using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Pet {
    int unread;
    float sway,impulse;
    readonly Timer effects=new Timer();
    readonly System.Diagnostics.Stopwatch dotTime=new System.Diagnostics.Stopwatch();
    bool pendingDot,flyRight;
    int previewDot=-1;
    const int DotLifetime=32000;
    bool OnDesk{
        get{
            int row=motion.cell/4;
            return opened && !drag && (Motion.DeskLoop(row) || row>=6 && row<=26 && !Motion.Standing(row));
        }
    }
    static double Ramp(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
    void WakeEffects(){
        if(testing || locked || !Visible || IsDisposed)return;
        effects.Interval=32;effects.Start();
    }
    void DragImpulse(int dx){
        impulse=Math.Max(-5.5f,Math.Min(5.5f,impulse+dx*.145f));
    }
    bool StepSway(){
        impulse*=.81f;
        sway+=(impulse-sway)*.22f;
        if(Math.Abs(sway)<.05 && Math.Abs(impulse)<.05)sway=impulse=0;
        return sway!=0;
    }
    void EffectsFrame(){
        effects.Stop();
        if(locked || !Visible || IsDisposed)return;
        bool tilted=sway!=0 || impulse!=0;
        bool animate=tilted && StepSway();
        int t=(int)dotTime.ElapsedMilliseconds;
        bool expired=dotTime.IsRunning && (t>=DotLifetime || !opened || !options.dot);
        if(expired)dotTime.Reset();
        int next=0;
        if(dotTime.IsRunning && OnDesk){
            // The main pose timer already draws the quiet breathing frames.
            if(t>=1600 && t<6400)next=6400-t;
            else if(t>=7900 && t<14800)next=14800-t;
            else if(t>=16000 && t<22400)next=22400-t;
            else if(t>=23900 && t<DotLifetime-480)next=DotLifetime-480-t;
            else animate=true;
        }
        if(animate || tilted || expired)Present();
        if(animate || next>0){
            effects.Interval=animate?33:next;
            effects.Start();
        }
    }
    void TrackEffects(){
        if(motion.cell==Motion.Fly*4)
            flyRight=options.dot && dotTime.IsRunning && dotTime.ElapsedMilliseconds<DotLifetime;
        if(!opened || !options.dot){dotTime.Reset();pendingDot=false;return;}
        if(!OnDesk)return;
        // A fresh bubble must not emerge through the extended hand or flip
        // the plane's direction while it is already in flight.
        int row=motion.cell/4;
        if(pendingDot && row!=Motion.Fly && (row<Motion.ReachUp || row>Motion.StretchHold)){
            dotTime.Restart();pendingDot=false;WakeEffects();
        }
        if(dotTime.IsRunning && !effects.Enabled)WakeEffects();
    }
    void DrawUnread(Graphics g,float x,float y,float size,float growth){
        if(unread<=0 || !options.unread)return;
        var state=g.Save();
        float scale=Math.Max(20,Math.Min(29,size*.098f))*growth/24;
        int span=unread<10?12:unread<100?16:20;
        g.TranslateTransform(Math.Max(x,(span+2)*scale),y);g.ScaleTransform(scale,scale);
        g.PixelOffsetMode=PixelOffsetMode.Default;
        using(var shape=new GraphicsPath())
        using(var rim=new Pen(Color.FromArgb(117,72,108),1.4f))
        using(var edge=new Pen(Color.FromArgb(255,252,250),3.9f))
        using(var fill=new LinearGradientBrush(new Rectangle(-span,-11,span*2,22),
                Color.FromArgb(245,103,118),Color.FromArgb(208,46,75),90)){
            shape.AddArc(-span,-11,22,22,90,180);
            shape.AddArc(span-22,-11,22,22,270,180);
            shape.CloseFigure();
            g.DrawPath(edge,shape);g.FillPath(fill,shape);g.DrawPath(rim,shape);
            g.ScaleTransform(.83f,.83f);
            g.DrawString(unread>99?"99+":unread.ToString(),font,Brushes.White,new PointF(0,-.4f),center);
        }
        g.Restore(state);
    }
    // The paper airplane is an animation only. It never sends a real message.
    static void DrawPlane(Graphics g,Rectangle dest,int frame,bool besideDot=false){
        var state=g.Save();
        float k=dest.Width/220f;
        g.TranslateTransform(dest.X,dest.Y);g.ScaleTransform(k,k);
        float t=frame/3f;
        // Leave from the top of the phone. When Dot is above the laptop
        // use the open side of the stage instead of crossing either face.
        float direction=besideDot?1:-1;
        float x=103+direction*(8+(besideDot?90:74)*t),y=118-27*t-33*t*t;
        using(var trail=new Pen(Color.FromArgb(170,244,237,255),1.8f){DashStyle=DashStyle.Dot})
        using(var line=new Pen(Color.FromArgb(106,78,150),1.4f){LineJoin=LineJoin.Round})
        using(var fold=new SolidBrush(Color.FromArgb(189,167,227))){
            if(frame>0){
                g.DrawBezier(trail,103,119,103+direction*24*t,117,x-direction*17*t,y+24*t,x-direction*4,y+3);
            }
            g.TranslateTransform(x,y);g.ScaleTransform(-direction,1);g.RotateTransform(-15+31*t);
            float scale=frame==0?.68f:frame==3?.78f:1;
            g.ScaleTransform(scale,scale);
            var paper=new[]{new Point(-11,-9),new Point(11,-4),new Point(5,1),new Point(5,9),new Point(0,6),new Point(-3,10)};
            g.FillPolygon(Brushes.White,paper);
            g.FillPolygon(fold,new[]{paper[0],paper[2],paper[3]});
            g.DrawPolygon(line,paper);g.DrawLine(line,paper[0],paper[2]);
        }
        g.Restore(state);
    }
    // Vector outline traced in the proportions of the user's Dot reference.
    static GraphicsPath DotOutline(){
        var p=new GraphicsPath();
        p.AddBezier(-28,-28,-25,-45,-13,-52,2,-40);
        p.AddBezier(2,-40,18,-48,36,-37,34,-16);
        p.AddBezier(34,-16,48,-2,45,17,28,23);
        p.AddBezier(28,23,25,42,8,49,-7,37);
        p.AddBezier(-7,37,-27,43,-40,32,-39,11);
        p.AddBezier(-39,11,-52,-4,-45,-22,-28,-28);
        p.CloseFigure();return p;
    }
    static void DrawDot(Graphics g,Rectangle dest,int ms,int cell=-1){
        if(ms<0 || ms>=DotLifetime)return;
        double show=Ramp(ms/340.0)*Ramp((DotLifetime-ms)/440.0);
        if(show<.01)return;
        var state=g.Save();
        float unit=dest.Width/220f;
        float x=dest.X+(39+18*(float)(1-show))*unit,y=dest.Y+110*unit;
        float k=Math.Max(.79f,unit)*(float)(.28+.72*show);
        float clearance=Math.Max(0,220-dest.Width)*.18f;
        // Follow the arm on its way up and back. Using the pose also makes
        // an interrupted or reversed stretch retrace the same path.
        int row=cell/4,frame=cell%4;
        double arm=row==Motion.ReachUp?(frame+1)/7.0:
            row==Motion.StretchDesk?(frame==3?.12:frame==2?.66:(frame+5)/7.0):
            row==Motion.StretchHold?1:0;
        clearance+=(37*unit-clearance)*(float)Ramp(arm);
        g.TranslateTransform(x,y-(42*unit+clearance)*(float)show);
        g.ScaleTransform(k,k);
        using(var bubble=new GraphicsPath())
        using(var border=new Pen(Color.FromArgb(108,78,139),1.85f){LineJoin=LineJoin.Round})
        using(var shade=new SolidBrush(Color.FromArgb(64,62,40,99))){
            bubble.AddBezier(-31,0,-31,-17,-20,-28,0,-28);
            bubble.AddBezier(0,-28,20,-28,31,-18,31,0);
            bubble.AddBezier(31,0,31,13,23,21,12,24);
            bubble.AddBezier(12,24,11,28,10,32,14,36);
            bubble.AddBezier(14,36,6,33,2,30,0,26);
            bubble.AddBezier(0,26,-19,26,-31,16,-31,0);
            bubble.CloseFigure();
            g.TranslateTransform(0,1.75f);g.FillPath(shade,bubble);g.TranslateTransform(0,-1.75f);
            g.FillPath(Brushes.White,bubble);g.DrawPath(border,bubble);
        }
        int hop=ms<1600?ms-430:ms-14800;
        double beat=hop>=0 && hop<1040?(hop%520)/520.0:0;
        double jump=beat>0 && beat<.84?4*beat*(.84-beat)/(.84*.84):0;
        double land=beat>=.84?Math.Sin((beat-.84)*Math.PI/.16):0;
        int smile=ms<14000?ms-6400:ms-22400;
        float joy=(float)(Ramp(smile/175.0)*Ramp((1450-smile)/210.0));
        float breath=(float)Math.Sin(ms*.0026);
        g.TranslateTransform(0,(float)(-1-4.3*jump+2*land)+breath*.65f);
        g.RotateTransform(joy*7+(float)jump*(hop<520?-5:5));
        g.ScaleTransform(.445f*(float)(1+.08*land-.035*jump),.445f*(float)(1-.11*land+.048*jump));
        using(var outline=DotOutline())
        using(var fill=new PathGradientBrush(outline))
        using(var eyes=new SolidBrush(Color.FromArgb(32,32,39)))
        using(var pen=new Pen(eyes,6){StartCap=LineCap.Round,EndCap=LineCap.Round}){
            fill.CenterPoint=new PointF(-11,-19);
            fill.CenterColor=Color.FromArgb(250,251,255);
            fill.SurroundColors=new[]{Color.FromArgb(208,214,235)};
            fill.FocusScales=new PointF(.17f,.21f);
            g.FillPath(fill,outline);
            using(var shine=new Pen(Color.FromArgb(202,255,255,255),4.6f){StartCap=LineCap.Round,EndCap=LineCap.Round})
                g.DrawBezier(shine,-28,-23,-20,-24,-22,-31,-17,-34);
            foreach(int dx in new[]{-10,9}){
                if(joy>.43)g.DrawBezier(pen,dx-5,-6,dx-4,-14,dx+4,-14,dx+5,-6);
                else{
                    float h=14*(1-joy);
                    g.FillEllipse(eyes,dx-4.4f,-8-h/2,8.8f,h);
                }
            }
            if(joy>0){
                pen.Width=3.2f;
                g.DrawBezier(pen,-6*joy,3,-4*joy,3+7*joy,4*joy,3+7*joy,6*joy,3);
            }
        }
        g.Restore(state);
    }
}
