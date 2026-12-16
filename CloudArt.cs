using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

partial class Pet {
    Paper pencil;
    Paper Sketch{get{return pencil??(pencil=new Paper());}}
    static readonly string[] faceNames={"微软雅黑","幼圆","华文楷体","方正舒体","华文新魏","华文行楷"};
    int FaceIndex{get{return options.sketch?options.pencilFont:options.classicFont;}}
    readonly Lettering[] faces=new Lettering[faceNames.Length];
    Lettering Face(int id){return faces[id]??(faces[id]=new Lettering(id));}
    Font BubbleHeading{get{return Face(FaceIndex).title;}}
    Font BubbleFont{get{return Face(FaceIndex).body;}}
    Font BubbleNote{get{return Face(FaceIndex).caption;}}
    sealed class Lettering:IDisposable {
        public readonly Font title,body,caption;
        public readonly bool installed;
        public Lettering(int id){
            string family=id==0?"Microsoft YaHei UI":faceNames[id];
            try{using(var candidate=new FontFamily(family))installed=candidate.IsStyleAvailable(FontStyle.Regular);}
            catch(ArgumentException){}
            if(!installed){family="Microsoft YaHei UI";id=0;}
            var style=id<=2?FontStyle.Bold:FontStyle.Regular;
            title=new Font(family,id==0?20:id==1?21:24,style,GraphicsUnit.Pixel);
            body=new Font(family,id==0?18:id==1?19:19.5f,style,GraphicsUnit.Pixel);
            caption=new Font(family,id<=1?17:19,FontStyle.Regular,GraphicsUnit.Pixel);
        }
        public void Dispose(){title.Dispose();body.Dispose();caption.Dispose();}
    }
    static void FontSamples(){
        using(var p=new Pet(true))
        using(var b=new Bitmap(976,420))
        using(var g=Graphics.FromImage(b))
        using(var brush=new SolidBrush(Color.FromArgb(246,241,255))){
            g.Clear(Color.FromArgb(52,53,82));
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            for(int i=0;i<faceNames.Length;i++){
                int x=35+312*(i%3),y=26+i/3*194;
                var r=new Rectangle(x,y+39,270,94);
                var face=p.Face(i);
                g.DrawString((i+1)+"   "+faceNames[i],p.font,brush,new Rectangle(x,y,270,30),p.center);
                p.DrawBubble(g,r,true,false,true);
                p.MainText(g,r,"制作白龙娘桌宠","正在思考",false,face);
                Paper.Dot(g,new Rectangle(x+159,r.Bottom+4,15,11));
                Paper.Dot(g,new Rectangle(x+147,r.Bottom+19,8,7));
            }
            b.Save("Fonts.png",ImageFormat.Png);
        }
    }
    void DrawBubble(Graphics g,Rectangle bounds,bool main,bool selected,bool? style=null){
        if(style??options.sketch){
            var stamp=Sketch.Stamp(bounds.Size,main?0:selected?2:1);
            var target=new Rectangle(bounds.X-4,bounds.Y-4,stamp.Width,stamp.Height);
            g.DrawImage(stamp,target,0,0,stamp.Width,stamp.Height,GraphicsUnit.Pixel);
            return;
        }
        using(var path=Cloud(bounds))
        using(var pen=new Pen(main?Color.FromArgb(118,95,139):selected?
                Color.FromArgb(126,88,159):Color.FromArgb(156,135,178),main?1.85f:1.8f)){
            g.FillPath(selected?Brushes.Lavender:Brushes.GhostWhite,path);
            g.DrawPath(pen,path);
        }
    }
    // A small enamel pushpin sits across the cloud outline, outside the text.
    static void DrawPin(Graphics g,Rectangle r){
        var state=g.Save();
        g.TranslateTransform(r.X+r.Width*.5f,r.Y+r.Height*.5f);
        g.ScaleTransform(r.Width/28f,r.Height/28f);
        g.RotateTransform(34);
        using(var body=new GraphicsPath())
        using(var rim=new Pen(Color.FromArgb(255,252,247),4.4f))
        using(var edge=new Pen(Color.FromArgb(99,66,112),1.65f))
        using(var lacquer=new LinearGradientBrush(new Rectangle(-8,-12,16,16),
                Color.FromArgb(255,192,196),Color.FromArgb(229,126,159),90)){
            rim.LineJoin=edge.LineJoin=LineJoin.Round;
            rim.StartCap=rim.EndCap=edge.StartCap=edge.EndCap=LineCap.Round;
            body.AddBezier(-5,-8,-9,-13,9,-13,5,-8);
            body.AddLine(5,-8,4,-3);
            body.AddBezier(4,-3,7,-2,8,0,8,2);
            body.AddBezier(8,2,5,4,-5,4,-8,2);
            body.AddBezier(-8,2,-8,0,-6,-2,-4,-3);
            body.CloseFigure();
            g.DrawLine(rim,0,1,0,13);g.DrawPath(rim,body);
            g.DrawLine(edge,0,1,0,13);
            g.FillPath(lacquer,body);g.DrawPath(edge,body);
            g.DrawArc(edge,-5,-10,10,3,0,180);
            g.FillEllipse(Brushes.White,-3,-6,2,4);
        }
        g.Restore(state);
    }
    // Bake each line once. Redrawing random marks on every tick produces shimmer.
    sealed class Paper:IDisposable {
        readonly Bitmap[] stamps=new Bitmap[3];
        public void Dispose(){
            foreach(var b in stamps)if(b!=null)b.Dispose();
        }
        public static void Dot(Graphics g,Rectangle dot){
            using(var a=new Pen(Color.FromArgb(124,93,149),1.7f))
            using(var b=new Pen(Color.FromArgb(152,148,115,184),1.1f)){
                g.FillEllipse(Brushes.FloralWhite,dot);g.DrawEllipse(a,dot);
                dot.Offset(-1,1);g.DrawArc(b,dot,55,225);
            }
        }
        public Bitmap Stamp(Size size,int type){
            if(stamps[type]!=null)return stamps[type];
            var bmp=new Bitmap(size.Width+8,size.Height+8,PixelFormat.Format32bppPArgb);
            var random=new Random(733+size.Width);
            using(var g=Graphics.FromImage(bmp))
            using(var shape=Cloud(new Rectangle(4,4,size.Width,size.Height))){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                shape.Flatten(null,.18f);
                var pts=shape.PathPoints;
                for(int i=0;i<pts.Length;i++){
                    var p=pts[i];
                    pts[i].X+=(float)(Math.Sin(p.Y*.115+p.X*.03)*1.15+random.NextDouble()*.7);
                    pts[i].Y+=(float)(Math.Cos(p.X*.117+p.Y*.08)*1.25+random.NextDouble()*.65);
                }
                using(var paper=new LinearGradientBrush(new Rectangle(Point.Empty,bmp.Size),
                    type==2?Color.FromArgb(250,243,255):Color.FromArgb(255,253,248),
                    type==2?Color.FromArgb(232,219,255):Color.FromArgb(251,245,255),90)){
                    g.FillPolygon(paper,pts);
                }
                using(var clip=new GraphicsPath())
                using(var hatch=new Pen(Color.FromArgb(44,156,104,185),1.2f))
                using(var grain=new Pen(Color.FromArgb(24,151,119,157),.65f)){
                    clip.AddPolygon(pts);
                    g.SetClip(clip);
                    for(int x=1;x<bmp.Width+8;x+=4){
                        int y=bmp.Height-10-random.Next(7);
                        g.DrawLine(hatch,x,y,x-11,y+14);
                    }
                    for(int i=0;i<1100;i++){
                        int x=random.Next(bmp.Width),y=random.Next(bmp.Height);
                        g.DrawLine(grain,x,y,x+1.2f,y-.7f);
                    }
                    g.ResetClip();
                }
                for(int pass=0;pass<4;pass++){
                    PointF[] line=(PointF[])pts.Clone();
                    double offset=pass==0?0:pass==1?1.5:-1;
                    for(int i=0;i<line.Length;i++){
                        line[i].X+=(float)(offset+(random.NextDouble()-.5)*1.7);
                        line[i].Y+=(float)(offset+(random.NextDouble()-.5)*1.6);
                    }
                    using(var pen=new Pen(Color.FromArgb(pass==0?217:pass==1?112:72,
                        type==1?142:105,type==1?110:75,142),pass==0?1.8f:1.08f)){
                        pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
                        if(pass<2)g.DrawPolygon(pen,line);
                        else for(int i=1;i<line.Length;i++)if(random.Next(3)!=0)g.DrawLine(pen,line[i-1],line[i]);
                    }
                }
            }
            return stamps[type]=bmp;
        }
    }
}
