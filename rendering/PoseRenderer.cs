using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading.Tasks;

// Decode, cache, tilt and composite the pose chosen by Motion.
partial class Pet {
    class Strip:IDisposable {
        public Bitmap art;
        public long used;
        public Strip(int index,int size){
            using(var bytes=Assembly.GetExecutingAssembly().GetManifestResourceStream("row"+index))
            using(var src=new Bitmap(bytes)){
                art=new Bitmap(size*4,size,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(art)){
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src,0,0,size*4,size);
                }
            }
            if(Motion.IsIdle(index) || Motion.Resting(index))TrimSides(size);
        }
        // Idle strips stay resident across cycles. Trim only fully transparent
        // columns common to all four cells, after the normal high-quality scale.
        void TrimSides(int size){
            var rect=new Rectangle(0,0,4*size,size);
            var format=PixelFormat.Format32bppPArgb;
            var data=art.LockBits(rect,ImageLockMode.ReadOnly,format);
            Bitmap packed=null;
            try{
                int margin=size/2;
                var row=new int[rect.Width];
                for(int y=0;y<size;y++){
                    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                    for(int start=0;start<row.Length;start+=size){
                        for(int i=0;i<margin;i++){
                            if((row[start+i]|row[start+size-1-i])!=0){margin=i;break;}
                        }
                    }
                    if(margin<size/20)return;
                }
                int w=size-2*margin;
                if(w<=0)return;
                packed=new Bitmap(4*w,size,format);
                var dest=packed.LockBits(new Rectangle(0,0,4*w,size),ImageLockMode.WriteOnly,format);
                try{
                    for(int y=0;y<size;y++){
                        Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                        for(int i=0;i<4;i++)
                            Marshal.Copy(row,i*size+margin,IntPtr.Add(dest.Scan0,y*dest.Stride+i*w*4),w);
                    }
                }finally{packed.UnlockBits(dest);}
            }finally{art.UnlockBits(data);}
            art.Dispose();art=packed;
        }
        public void Dispose(){art.Dispose();}
    }
    readonly System.Collections.Generic.Dictionary<int,Strip> strips=new System.Collections.Generic.Dictionary<int,Strip>();
    long useCount;
    bool outdoors;
    Task<Strip> upcoming;
    int upcomingIndex,upcomingSize;
    void DiscardUpcoming(){
        if(upcoming==null)return;
        // The worker touches only the embedded strip. Drain it before GDI+
        // shuts down. Playback calls this only for an already finished task.
        var stale=upcoming;upcoming=null;
        try{stale.Result.Dispose();}
        catch(AggregateException){/* Unused speculative decode failed. */}
    }
    // Decode just one known successor. Only the UI thread owns the cache.
    void Prepare(int next){
        int index=Motion.ResourceRow(next),width=size;
        if(index<0 || strips.ContainsKey(index))return;
        if(upcoming!=null){
            if(!upcoming.IsCompleted || upcomingIndex==index && upcomingSize==width)return;
            DiscardUpcoming();
        }
        upcomingIndex=index;upcomingSize=width;
        upcoming=Task.Run(()=>new Strip(index,width));
    }
    Bitmap Row(int index){
        index=Motion.ResourceRow(index);
        // Keep both layers resident through pickup, hover and catch.
        bool free=Motion.Standing(index) || index==Motion.ChairLift || index==Motion.ChairCatch;
        if(free!=outdoors){
            outdoors=free;
            foreach(var row in strips.Values)row.Dispose();
            strips.Clear();
        }
        // Once typing resumes, the six palm-rest rows are no longer needed.
        if(index==Motion.Type && strips.Count>4){
            for(int i=Motion.Chin;i<Motion.Chin+6;i++){
                Strip idle;
                if(strips.TryGetValue(i,out idle)){strips.Remove(i);idle.Dispose();}
            }
        }
        Strip strip;
        if(!strips.TryGetValue(index,out strip)){
            // Ten ordinary strips persist between gestures. Two slots rotate through rarer poses.
            int capacity=free?12:Motion.Resting(index)?7:4;
            while(strips.Count>=capacity){
                int remove=strips.Where(a=>free ? a.Key<Motion.Stand || a.Key>=Motion.Tilt : a.Key!=Motion.Type)
                    .OrderBy(a=>a.Value.used).First().Key;
                strips[remove].Dispose();strips.Remove(remove);
            }
            if(upcoming!=null && upcomingIndex==index && upcomingSize==size){
                var task=upcoming;upcoming=null;
                strip=task.GetAwaiter().GetResult();
            }else strip=new Strip(index,size);
            strips[index]=strip;
        }
        strip.used=++useCount;
        return strip.art;
    }

    void ClearPoseCache(){
        DiscardUpcoming();
        foreach(var row in strips.Values)row.Dispose();
        strips.Clear();
        if(tilted!=null){tilted.Dispose();tilted=null;tile=tiltLine=null;}
    }

    // The first kick and the resting loops enter the queue only after the
    // lift or landing has finished. Decode during the preceding motion.
    void PrepareNextPose(){
        int row=motion.cell/4;
        if(motion.cell==Motion.ChairLift*4)Prepare(Motion.ChairCatch);
        else if(drag && (row==Motion.ChairLift || row==Motion.Lift))Prepare(Motion.Hover);
        else if(drag && row==Motion.Hover)Prepare(opened?Motion.ChairCatch:Motion.Land);
        else if(!drag && row==Motion.Land)Prepare(Motion.Stand);
        else {
            int next=motion.NextAtlas;
            if(next<0 && motion.cell==Motion.Think*4+1 && opened && status=="")next=Motion.Chin;
            Prepare(next);
        }
    }

    // The new chair stays behind both kicks. The fixed foreground mask
    // follows the same projected desk edge as sample/Layers.js.
    static Region FrontFurniture(Rectangle dest,int stage){
        float unit=dest.Width/(float)DeskLayout.CellSize;
        float top=dest.Y+DeskLayout.CatchDrop(stage)*unit;
        // Above the keyboard only the lid belongs in front. A full-width
        // rectangle here also catches the resampled chair edge at x=199
        // when the desk is 80 units below the seat on release.
        var front=new Region(new RectangleF(dest.X,top+180*unit,135*unit,65*unit));
        front.Union(new RectangleF(dest.X,top+244*unit,196*unit,29*unit));
        front.Union(new RectangleF(dest.X,top+272*unit,190*unit,90*unit));
        return front;
    }
    // Rotate only the current cell. GDI+ takes most of a 36 ms pickup
    // frame to resample a tilted strip at the largest size. Blend the
    // four premultiplied pixels directly, reusing one frame and one line.
    Bitmap tilted;
    int[] tile,tiltLine;
    // Interpolate red/blue and alpha/green as two independent 16-bit lanes.
    static uint Blend(uint a,uint b,uint t){
        const uint mask=0x00ff00ff;
        uint rb=(a&mask)*(256-t)+(b&mask)*t+0x00800080;
        uint ag=((a>>8)&mask)*(256-t)+((b>>8)&mask)*t+0x00800080;
        return ((rb>>8)&mask)|(ag&0xff00ff00);
    }
    void DrawPose(Graphics g,Bitmap art,int x,Rectangle dest,float angle){
        if(angle==0){
            int span=art.Width/4;
            dest.X+=(size-span)/2;dest.Width=span;
            g.DrawImage(art,dest,x/size*span,0,span,size,GraphicsUnit.Pixel);
            return;
        }
        // Leave a clear border for the bilinear taps and the swinging hem.
        int pitch=size+2,pad=(size+17)/18,width=size+2*pad;
        const PixelFormat fmt=PixelFormat.Format32bppPArgb;
        if(tilted==null || tilted.Width!=width){
            if(tilted!=null)tilted.Dispose();
            tilted=new Bitmap(width,width,fmt);
            tile=new int[pitch*pitch];tiltLine=new int[width];
        }
        var source=art.LockBits(new Rectangle(x,0,size,size),ImageLockMode.ReadOnly,fmt);
        try{
            for(int j=0;j<size;j++)Marshal.Copy(IntPtr.Add(source.Scan0,j*source.Stride),tile,(j+1)*pitch+1,size);
        }finally{art.UnlockBits(source);}
        // Inverse rotation about the same pivot as the hanging pose. Step
        // in 16.16 coordinates so each scanline only needs two additions.
        double rad=angle*Math.PI/180;
        int cs=(int)Math.Round(65536*Math.Cos(rad)),sn=(int)Math.Round(65536*Math.Sin(rad));
        double px=CenterX-dest.X-.5,py=size*.35-.5;
        int startX=(int)Math.Round((1+px)*65536-(pad+px)*cs-(pad+py)*sn);
        int startY=(int)Math.Round((1+py)*65536+(pad+px)*sn-(pad+py)*cs);
        var target=tilted.LockBits(new Rectangle(0,0,width,width),ImageLockMode.WriteOnly,fmt);
        try{
            for(int j=0;j<width;j++,startX+=sn,startY+=cs){
                int u=startX,v=startY;
                for(int i=0;i<width;i++,u+=cs,v-=sn){
                    int col=u>>16,row=v>>16;
                    if((uint)col>size || (uint)row>size){tiltLine[i]=0;continue;}
                    int a=row*pitch+col,b=a+pitch;
                    if((tile[a]|tile[a+1]|tile[b]|tile[b+1])==0){tiltLine[i]=0;continue;}
                    uint dx=(uint)(u>>8)&255,dy=(uint)(v>>8)&255;
                    tiltLine[i]=(int)Blend(Blend((uint)tile[a],(uint)tile[a+1],dx),
                        Blend((uint)tile[b],(uint)tile[b+1],dx),dy);
                }
                Marshal.Copy(tiltLine,0,IntPtr.Add(target.Scan0,j*target.Stride),width);
            }
        }finally{tilted.UnlockBits(target);}
        g.DrawImageUnscaled(tilted,dest.X-pad,dest.Y-pad);
    }

    void DrawCatch(Graphics g,Rectangle dest,Bitmap pose,int x,int stage,float angle){
        Bitmap still=Row(Motion.ChairCatch);
        using(var front=FrontFurniture(dest,stage)){
            var saved=g.Save();
            g.SetClip(front,CombineMode.Exclude);
            g.DrawImage(still,dest,stage*size,0,size,size,GraphicsUnit.Pixel);
            g.Restore(saved);
            DrawPose(g,pose,x,dest,angle);
            saved=g.Save();
            g.SetClip(front,CombineMode.Intersect);
            g.DrawImage(still,dest,stage*size,0,size,size,GraphicsUnit.Pixel);
            g.Restore(saved);
        }
    }
    // Every pose uses the same camera and floor, including the drag loop.
    void Sprite(Graphics g,int cell){
        int row=cell/4,frame=cell%4;
        var dest=new Rectangle(CenterX-size/2,Foot-size+motion.lift,size,size);
        bool caught=row==Motion.ChairCatch;
        var atlas=Row(caught?Motion.Hover:motion.Atlas);
        int x=frame*size;
        float turn=Math.Abs(sway)>.05f?sway:0;
        if(caught || row==Motion.ChairLift && frame>0){
            DrawCatch(g,dest,atlas,x,caught?0:frame,caught?turn:turn*frame/3f);
        }else if(turn!=0 && (row==Motion.Lift || row==Motion.Hover || row==Motion.Land)){
            float weight=row==Motion.Hover?1:row==Motion.Lift?frame/3f:1-frame/3f;
            DrawPose(g,atlas,x,dest,turn*weight);
        }else DrawPose(g,atlas,x,dest,0);
        Laptop(g,dest,cell);
        int dot=testing?previewDot:dotTime.IsRunning?(int)dotTime.ElapsedMilliseconds:-1;
        bool visibleDot=options.dot && dot>=0 && dot<DotLifetime && OnDesk && !motion.Completing;
        if(visibleDot)DrawDot(g,dest,dot);
        if(row==Motion.Fly)DrawPlane(g,dest,cell%4);
    }
    // The white knot is part of the registered lid. Follow its top-left
    // corner while the desk rises, including on a reversed short drag.
    void Laptop(Graphics g,Rectangle dest,int cell){
        int row=cell/4;
        if(!opened || unread<=0 || Motion.Standing(row) || motion.Entering)return;
        float k=dest.Width/(float)DeskLayout.CellSize;
        int drop=DeskLayout.BadgeDrop(row,cell%4);
        DrawUnread(g,dest.X+DeskLayout.BadgeX*k,dest.Y+(DeskLayout.BadgeY+drop)*k,dest.Width,1f);
    }
}
