using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

partial class Pet {
    // An on-demand preview uses the production renderer and a separate motion
    // queue. It has no tray, feed timer, session data or file writes.
    sealed class SettingsPanel:Form {
        const int W=1040,H=700,X=201,L=470,StageX=695,StageW=320;
        static readonly Color paper=Color.FromArgb(255,254,252),lilac=Color.FromArgb(245,240,251),
            border=Color.FromArgb(224,215,236),violet=Color.FromArgb(115,78,159),
            dark=Color.FromArgb(65,50,85),muted=Color.FromArgb(113,99,131),accent=Color.FromArgb(146,108,192);
        static readonly string[] tabs={"动作与节奏","消息反应","任务气泡","剩余额度","桌面偏好","连接诊断"};
        static readonly string[] leads={"点选动作就能预览，右侧开关控制她会不会主动做。","点选画面可从那一步预览，所有提示都保持静音。","两种样式会分别记住你选的字体。","圆环靠在桌角，横条铺在桌子下方。","调整小白的大小、位置和出场方式。","检查小白能否看到 Codex 窗口、任务和额度。"};
        static readonly string[] events={"收到消息","任务完成","Dot 来信"};
        static readonly string[] modes={"休闲","待命","工作"};
        static readonly string[] descriptions={"Codex 关闭时，平时站在桌面上。","Codex 开着，暂时没有任务，平时坐着托腮。","任务运行中，平时专心敲键盘。"};
        static readonly int[][] actions={
            new[]{Motion.Look,Motion.Tilt,Motion.OutsidePhone,Motion.Walk,Motion.Stretch,Motion.Groom},
            new[]{Motion.Phone,Motion.Daydream,Motion.Coffee,Motion.Nap,Motion.Wink,Motion.Cheek},
            new[]{Motion.Lean,Motion.Wink,Motion.Nod,Motion.Ponder,Motion.Cheek,Motion.Coffee}
        };
        static readonly string[][] names={
            new[]{"看窗外","歪头笑","刷手机","散步挥手","伸懒腰","理头发"},
            new[]{"玩手机","发呆乱看","喝咖啡","打瞌睡","眨单眼","托腮笑"},
            new[]{"凑近看","眨单眼","轻点头","偏头想","托腮思考","喝咖啡"}
        };
        static readonly int[][] cards={
            new[]{4*4,46*4+1,9*4+1,5*4+2,Motion.YawnPeak*4+3,52*4+2},
            new[]{13*4+1,14*4+1,12*4+3,21*4+3,Motion.Cheek*4+1,Motion.Cheek*4+2},
            new[]{72*4+3,7*4+2,69*4+3,71*4+3,11*4+2,12*4+2}
        };
        readonly Pet owner,sample=new Pet(true);
        Preferences pref{get{return owner.options;}}
        readonly bool test;
        readonly Font title=new Font("Microsoft YaHei UI",26,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font h=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font body=new Font("Microsoft YaHei UI",16,FontStyle.Regular,GraphicsUnit.Pixel);
        readonly Font small=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        readonly Font detail=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        readonly Bitmap portrait=Smile(62);
        readonly Dictionary<int,Bitmap> thumbs=new Dictionary<int,Bitmap>();
        readonly Timer play=new Timer(),flush=new Timer{Interval=400};
        readonly StringFormat textFormat=new StringFormat{
            LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter
        };
        readonly List<Target> hit=new List<Target>();
        readonly int[] choice={0,0,0};
        readonly int[] pixels={160,200,240,280,320};
        readonly Rectangle stage=new Rectangle(StageX,94,StageW,536);
        class Target {
            public Rectangle rect;public Action<Point> run;public Action<int> nudge;
        }
        float zoom;
        int page,mode,reaction,active=-1,keyboard=-1,lastGauge,previewTime;
        int selected{get{return choice[mode];}}
        int action{get{return actions[mode][selected];}}
        bool pause,dirty,failed,reset,login,moving,showExamples;
        Point down;
        Target sliding;
        string warning="",notice="";
        public SettingsPanel(Pet parent,bool testing){
            owner=parent;test=testing;Text="小白 · 桌宠设置";
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;KeyPreview=true;
            StartPosition=FormStartPosition.Manual;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            using(var g=CreateGraphics()){
                float dpi=Math.Min(1.28f,Math.Max(1,g.DpiX/96f));
                zoom=test?1:Math.Min(dpi,Math.Min((area.Width-24f)/W,(area.Height-24f)/H));
            }
            ClientSize=new Size((int)Math.Round(W*zoom),(int)Math.Round(H*zoom));
            Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            using(var outline=Round(new Rectangle(0,0,Width,Height),21*zoom))Region=new Region(outline);
            lastGauge=pref.gauge==Preferences.Bars?Preferences.Bars:Preferences.Rings;
            mode=!owner.opened?Preferences.Free:owner.status==""?Preferences.Ready:Preferences.Busy;
            login=!test && File.Exists(link);
            play.Tick+=(s,e)=>NextFrame();
            flush.Tick+=(s,e)=>SaveChanges();
            Shown+=(s,e)=>SyncPlayback();
            FormClosing+=(s,e)=>SaveChanges();
            StartExample();
        }
        protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ClassStyle|=0x20000;return p;}}
        protected override void Dispose(bool disposing){
            if(disposing && !IsDisposed){
                play.Dispose();flush.Dispose();
                foreach(var image in thumbs.Values)image.Dispose();
                sample.Dispose();portrait.Dispose();title.Dispose();body.Dispose();h.Dispose();
                small.Dispose();detail.Dispose();textFormat.Dispose();
            }
            base.Dispose(disposing);
        }
        public void SyncPlayback(){
            play.Enabled=!test && Visible && !pause && !owner.locked;
            if(owner.locked)sample.ClearPoseCache();
        }
        void SaveChanges(){
            flush.Stop();
            if(test || owner.testing || !dirty)return;
            failed=!pref.Save();dirty=failed;
            if(!failed)owner.connectionSaveFailed=false;
            Invalidate();
        }
        void Changed(){
            if(!test){
                dirty=true;flush.Stop();flush.Start();
                if(!pref.message)owner.motion.inbox=false;
                if(!pref.celebrate)owner.motion.finished=false;
                if(!pref.dot){owner.dotTime.Reset();owner.pendingDot=false;}
                owner.status=owner.TaskPhase();
                var location=owner.origin;location.Offset(owner.CenterX,owner.Foot);
                owner.UpdateLimits();owner.Arrange(location,owner.workArea);
                owner.Present();
            }
            StartExample();Invalidate();
        }
        void Go(int tab){
            page=tab;active=keyboard=-1;reset=showExamples=false;
            warning=notice="";StartExample();Invalidate();
        }
        void Restore(){
            if(!reset){reset=true;Invalidate();return;}
            reset=false;
            // Reset appearance and behavior without authorizing a different profile.
            owner.options=new Preferences{codexFolder=pref.codexFolder,connectionPaused=pref.connectionPaused};
            owner.motion.options=pref;lastGauge=Preferences.Rings;
            if(!test){owner.Reconnect();owner.ResizePet(240);}
            Changed();
        }
        void ChangeLogin(){
            if(test || owner.testing)return;
            try{Startup(!login);login=File.Exists(link);warning="";}
            catch(Exception){warning="启动设置未保存，请检查启动目录中的同名快捷方式。";}
            StartExample();Invalidate();
        }
        static GraphicsPath Round(Rectangle r,float radius){
            var path=new GraphicsPath();
            float d=Math.Min(Math.Min(r.Width,r.Height),2*radius);
            path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure();return path;
        }
        static void Box(Graphics g,Rectangle r,Color color,int radius,Color edge=default(Color),float weight=1){
            using(var path=Round(r,radius)){
                using(var fill=new SolidBrush(color))g.FillPath(fill,path);
                if(!edge.IsEmpty)using(var line=new Pen(edge,weight))g.DrawPath(line,path);
            }
        }
        void TextAt(Graphics g,string s,Font f,Color c,int x,int y,int w,int height=27,StringAlignment align=StringAlignment.Near){
            textFormat.Alignment=align;
            using(var brush=new SolidBrush(c))g.DrawString(s,f,brush,new Rectangle(x,y,w,height),textFormat);
        }
        void Center(Graphics g,string s,Font f,Color c,Rectangle r){
            TextAt(g,s,f,c,r.X,r.Y,r.Width,r.Height,StringAlignment.Center);
        }
        void Area(Rectangle r,Action run){hit.Add(new Target{rect=r,run=pt=>run()});}
        bool Hot{get{return active==hit.Count;}}
        void Button(Graphics g,Rectangle r,string label,Action run,bool selected=false){
            Box(g,r,selected?violet:Hot?lilac:Color.White,11,selected?violet:border);
            Center(g,label,body,selected?Color.White:violet,r);
            Area(r,run);
        }
        void Switch(Graphics g,int x,int y,bool on,bool enabled=true){
            var fill=enabled?(on?accent:Color.FromArgb(176,166,191)):border;
            Box(g,new Rectangle(x,y,39,23),fill,12);
            g.FillEllipse(Brushes.White,x+(on?18:3),y+3,17,17);
        }
        void Segments(Graphics g,Rectangle r,string[] labels,int value,Action<int> change){
            Box(g,r,lilac,13);
            for(int j=0;j<labels.Length;j++){
                int i=j;
                int x0=r.X+i*r.Width/labels.Length,x1=r.X+(i+1)*r.Width/labels.Length;
                var box=new Rectangle(x0+3,r.Y+3,x1-x0-6,r.Height-6);
                if(i==value || Hot)Box(g,box,i==value?Color.White:Color.FromArgb(251,248,255),10,i==value?border:Color.Empty);
                Center(g,labels[i],r.Width/labels.Length>=88?h:small,i==value?violet:muted,box);
                Area(new Rectangle(x0,r.Y,x1-x0,r.Height),()=>change(i));
            }
        }
        void Slider(Graphics g,int y,string label,int value,int min,int max,int step,Action<int> change,bool seconds=false){
            TextAt(g,label,h,dark,X,y,360);
            string amount=seconds?(value/1000.0).ToString("0.0")+" 秒":(value/100.0).ToString("0.0")+" 倍";
            TextAt(g,amount,h,violet,X+350,y,120,28,StringAlignment.Far);
            int start=X+10,finish=X+L-10,cy=y+50;
            int x=start+(value-min)*(finish-start)/(max-min);
            Box(g,new Rectangle(start,cy-3,finish-start,6),border,3);
            if(x>start)Box(g,new Rectangle(start,cy-3,x-start,6),accent,3);
            for(int n=min;n<=max;n+=step){
                int tick=start+(n-min)*(finish-start)/(max-min);
                g.FillEllipse(Brushes.White,tick-1,cy-1,2,2);
            }
            using(var pen=new Pen(violet,Hot?3:2)){
                g.FillEllipse(Brushes.White,x-9,cy-9,18,18);g.DrawEllipse(pen,x-9,cy-9,18,18);
            }
            TextAt(g,"短一些",small,muted,X,cy+12,117);
            TextAt(g,"久一点",small,muted,X+L-100,cy+12,100,27,StringAlignment.Far);
            Action<int> set=n=>{n=Clamp(n,min,max);if(n!=value)change(n);};
            hit.Add(new Target{rect=new Rectangle(X,cy-16,L,32),run=pt=>{
                int n=(int)Math.Round((pt.X-start)*(max-min)/(double)(finish-start)/step);
                change(Clamp(min+n*step,min,max));
            },nudge=d=>set(value+d*step)});
        }
        static void Glyph(Graphics g,int type,int x,int y,Color color){
            var saved=g.Save();g.TranslateTransform(x,y);
            using(var p=new Pen(color,1.85f)){
                p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
                switch(type){
                    case 0:
                        g.DrawEllipse(p,1,1,22,22);g.DrawPolygon(p,new[]{new Point(10,7),new Point(17,12),new Point(10,17)});break;
                    case 1:
                        using(var r=Round(new Rectangle(5,1,14,22),3))g.DrawPath(p,r);
                        g.DrawLine(p,10,19,14,19);g.DrawLine(p,10,4,14,4);break;
                    case 2:
                        using(var path=Cloud(new Rectangle(0,1,24,16)))g.DrawPath(p,path);
                        g.DrawEllipse(p,13,19,3,3);break;
                    case 3:
                        g.DrawArc(p,2,2,20,20,-90,270);g.DrawArc(p,6,6,12,12,0,270);g.DrawLine(p,12,1,12,6);break;
                    case 4:
                        using(var r=Round(new Rectangle(1,3,22,14),3))g.DrawPath(p,r);
                        g.DrawLine(p,12,17,12,21);g.DrawLine(p,7,21,17,21);break;
                    case 5:
                        g.DrawArc(p,3,3,18,18,-120,285);g.DrawLines(p,new[]{new Point(2,2),new Point(2,9),new Point(9,9)});break;
                    case 6:
                        g.DrawEllipse(p,2,2,20,20);g.DrawLine(p,12,6,12,12);g.DrawLine(p,12,12,16,14);break;
                    case 7:
                        g.DrawBezier(p,1,12,7,1,17,1,23,12);g.DrawBezier(p,1,12,7,23,17,23,23,12);
                        g.DrawEllipse(p,9,9,6,6);break;
                    case 8:
                        g.DrawLine(p,12,1,12,6);g.DrawLine(p,12,18,12,23);
                        g.DrawLine(p,1,12,6,12);g.DrawLine(p,18,12,23,12);
                        g.DrawEllipse(p,4,4,16,16);g.DrawEllipse(p,10,10,4,4);break;
                    case 9:
                        g.DrawLine(p,12,2,12,12);g.DrawArc(p,3,4,18,18,-60,300);break;
                    case 10:
                        g.DrawLine(p,5,5,19,19);g.DrawLine(p,19,5,5,19);break;
                    case 11:
                        g.DrawLine(p,2,21,22,21);g.DrawLine(p,12,2,12,16);
                        g.DrawLines(p,new[]{new Point(6,10),new Point(12,16),new Point(18,10)});break;
                    case 12:
                        g.DrawLine(p,2,22,22,22);g.DrawLine(p,12,4,12,17);
                        g.DrawLines(p,new[]{new Point(6,10),new Point(12,4),new Point(18,10)});break;
                    case 13:
                        g.DrawLine(p,7,3,7,20);g.DrawLine(p,16,3,16,20);break;
                    case 14:
                        g.DrawLines(p,new[]{new Point(4,12),new Point(10,18),new Point(21,5)});break;
                    case 18:
                        g.DrawLine(p,8,2,8,8);g.DrawLine(p,16,2,16,8);
                        g.DrawLine(p,4,8,20,8);g.DrawArc(p,5,4,14,14,0,180);
                        g.DrawLine(p,12,18,12,22);break;
                    case 15:
                        g.DrawLine(p,4,5,20,5);g.DrawLine(p,4,12,20,12);g.DrawLine(p,4,19,15,19);break;
                }
            }
            g.Restore(saved);
        }
        void Option(Graphics g,int y,int icon,string label,bool on,Action run,bool enabled=true,string tip=null){
            int height=page==2?39:tip==null?52:76;
            var r=new Rectangle(X,y,L,height);
            bool hover=Hot && enabled;
            if(hover)Box(g,r,lilac,11);
            if(icon==16)DrawLoop(g,new Rectangle(X+6,y+height/2-10,30,21),true);
            else if(icon==17)DrawPin(g,new Rectangle(X+8,y+height/2-13,26,26));
            else Glyph(g,icon,X+9,y+height/2-12,enabled?violet:muted);
            TextAt(g,label,body,enabled?dark:muted,X+46,y+(tip==null?(height-26)/2:11),350);
            if(tip!=null)TextAt(g,tip,detail,muted,X+46,y+37,370);
            Switch(g,X+L-49,y+height/2-11,on,enabled);
            if(enabled)Area(r,run);
        }
        Bitmap Thumb(int cell){
            Bitmap art;
            if(thumbs.TryGetValue(cell,out art))return art;
            int row=cell/4;
            using(var stream=typeof(Pet).Assembly.GetManifestResourceStream("row"+row))
            using(var src=new Bitmap(stream)){
                art=new Bitmap(96,96,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(art)){
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    int px=src.Height;
                    var bounds=new Rectangle(0,0,96,96);
                    g.DrawImage(src,bounds,cell%4*px,0,px,px,GraphicsUnit.Pixel);
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                }
            }
            thumbs[cell]=art;return art;
        }
        void Navigation(Graphics g){
            g.Clear(paper);
            using(var fill=new LinearGradientBrush(new Rectangle(0,0,174,H),Color.FromArgb(242,236,251),Color.FromArgb(249,245,253),90))
                g.FillRectangle(fill,0,0,174,H);
            g.DrawImage(portrait,new Rectangle(14,20,60,60));
            TextAt(g,"小白",title,dark,79,18,90,36);
            TextAt(g,"桌宠设置",small,muted,80,53,90);
            for(int i=0;i<tabs.Length;i++){
                int j=i,y=122+i*61;
                var box=new Rectangle(12,y,150,50);
                if(i==page || Hot)Box(g,box,i==page?Color.White:Color.FromArgb(249,247,253),14);
                Glyph(g,i==5?18:i,26,y+13,i==page?violet:muted);
                TextAt(g,tabs[i],i==page?h:body,i==page?violet:dark,57,y,103,50);
                Area(box,()=>Go(j));
            }
            if(reset)TextAt(g,"保留连接、位置和自启",detail,muted,9,546,160,44,StringAlignment.Center);
            var restore=new Rectangle(14,597,146,44);
            if(Hot || reset)Box(g,restore,Color.White,12,border);
            Glyph(g,5,28,607,violet);
            TextAt(g,reset?"确认恢复":"恢复默认",body,violet,59,596,102,45);
            Area(restore,Restore);
            var close=new Rectangle(W-52,15,37,37);
            if(Hot)Box(g,close,lilac,15);
            Glyph(g,10,W-45,21,muted);Area(close,Close);
            TextAt(g,tabs[page],title,dark,X,19,L,42);
            TextAt(g,leads[page],small,muted,X,60,L,27);
            TextAt(g,"实时预览",h,dark,StageX+2,39,154,32);
            if(failed)TextAt(g,"保存失败",small,Color.DarkRed,34,650,121);
            else {
                Glyph(g,14,28,651,Color.FromArgb(103,143,127));
                TextAt(g,dirty?"正在保存":"自动保存",small,muted,58,649,112);
            }
            if(warning!="")TextAt(g,warning,small,Color.Firebrick,X,650,L,30);
            else if(notice!="")TextAt(g,notice,small,violet,X,650,L,30);
        }
        void Actions(Graphics g){
            Segments(g,new Rectangle(X,102,L,47),modes,mode,i=>{mode=i;StartExample();Invalidate();});
            TextAt(g,descriptions[mode],small,muted,X,155,L,28);
            TextAt(g,"出现频率",h,dark,X,195,95,41);
            Segments(g,new Rectangle(X+100,194,L-100,43),new[]{"很少","偶尔","适中","较多","活跃"},
                (pref.frequency[mode]-50)/25,i=>{pref.frequency[mode]=50+25*i;Changed();});
            for(int i=0;i<6;i++){
                int j=i,id=actions[mode][i],x=X+i%2*241,y=254+i/2*94;
                bool on=pref.Enabled(mode,id);
                var block=new Rectangle(x,y,229,83);
                var toggle=new Rectangle(x+177,y+17,52,50);
                bool chosen=i==selected;
                Box(g,block,chosen?lilac:Hot || active==hit.Count+1?Color.FromArgb(252,249,255):Color.White,
                    15,chosen?accent:border,chosen?1.8f:1);
                g.DrawImage(Thumb(cards[mode][i]),new Rectangle(x+1,y+5,73,73));
                TextAt(g,names[mode][i],h,on?dark:muted,x+76,y+14,106,28);
                TextAt(g,on?(pref.Duration(mode,id)/100.0).ToString("0.0")+" 倍时长":"已关闭",detail,muted,x+76,y+43,102,25);
                Switch(g,x+181,y+30,on);
                Area(toggle,()=>{choice[mode]=j;pref.Toggle(mode,id);Changed();});
                Area(block,()=>{choice[mode]=j;StartExample();Invalidate();});
            }
            Slider(g,560,names[mode][selected]+"的时长",pref.Duration(mode,action),60,200,10,
                   n=>{pref.SetDuration(mode,action,n);Changed();});
        }
        void Reactions(Graphics g){
            Segments(g,new Rectangle(X,102,L,47),events,reaction,i=>{reaction=i;StartExample();Invalidate();});
            var list=reaction==0?new[]{"拿起手机","读消息","无语一下"}:
                reaction==1?new[]{"打字","发出去啦","伸个懒腰"}:new[]{"冒出来","跳两下","笑一笑"};
            int[] poses=reaction==0?new[]{99,101,104}:reaction==1?
                new[]{Motion.Tap*4+1,Motion.Fly*4+2,Motion.StretchHold*4+1}:new[]{330,660,6910};
            Box(g,new Rectangle(X,166,L,148),lilac,17);
            for(int i=0;i<3;i++){
                int x=X+10+152*i;
                if(Hot)Box(g,new Rectangle(x+5,171,137,138),Color.White,13);
                if(reaction==2){
                    var s=g.Save();g.TranslateTransform(x+72,220);g.ScaleTransform(1.36f,1.36f);
                    DrawDot(g,new Rectangle(-39,-68,220,220),poses[i]);g.Restore(s);
                }else{
                    var r=new Rectangle(x+24,174,96,96);
                    g.DrawImage(Thumb(poses[i]),r);
                    if(poses[i]/4==Motion.Fly)DrawPlane(g,r,poses[i]%4);
                }
                TextAt(g,list[i],body,dark,x,273,145,30,StringAlignment.Center);
                if(i<2)TextAt(g,"›",title,accent,x+138,213,26,38,StringAlignment.Center);
                int pos=i;
                Area(new Rectangle(x+5,171,137,138),()=>{
                    StartExample();
                    if(reaction==2){previewTime=new[]{0,408,2108}[pos];NextFrame();}
                    else if(reaction==0?pref.message:pref.celebrate)Seek(poses[pos]);
                    Invalidate();
                });
            }
            if(reaction==2){
                Option(g,335,2,"在笔记本上方显示 Dot",pref.dot,()=>{pref.dot=!pref.dot;Changed();},
                    true,"收到 Dot 来信时，漫画气泡会从屏幕里冒出来。");
                Box(g,new Rectangle(X,455,L,115),lilac,13);
                TextAt(g,"小白只展示 Dot 的表情，不显示消息正文。",body,dark,X+18,470,L-36,30);
                TextAt(g,"气泡停留约半分钟，中间会跳一跳、笑一笑。",small,muted,X+18,503,L-36);
                TextAt(g,"仅在 Codex 桌面端记录到来信时出现。",small,muted,X+18,530,L-36);
                return;
            }
            if(reaction==1){
                Option(g,327,1,"任务完成时发消息、伸懒腰",pref.celebrate,()=>{pref.celebrate=!pref.celebrate;Changed();},
                    true,"发消息只是小白的动画，不会真的发送任何内容。");
                Option(g,415,7,"显示未读任务数",pref.unread,()=>{pref.unread=!pref.unread;Changed();},
                    true,"笔记本左上角标出已完成、还未查看的本地对话数。");
                Slider(g,535,"完成动作的时长",pref.finishTempo,60,200,10,n=>{pref.finishTempo=n;Changed();});
                return;
            }
            Option(g,327,1,"收到新消息时拿起手机",pref.message,()=>{pref.message=!pref.message;Changed();},
                true,"在任意对话发送新消息时触发。");
            Slider(g,424,"看手机的动作时长",pref.tempo,60,200,10,n=>{pref.tempo=n;Changed();});
            Slider(g,538,"无语表情停留时间",pref.pause,600,4000,100,n=>{pref.pause=n;Changed();},true);
        }
        void CloudSettings(Graphics g){
            for(int i=0;i<2;i++){
                bool hand=i==1,chosen=hand==pref.sketch;
                int x=X+i*241;
                var r=new Rectangle(x,98,229,122);
                Box(g,r,chosen || Hot?lilac:Color.White,14,chosen?accent:border,chosen?1.8f:1);
                var save=g.Save();
                g.TranslateTransform(x+8,104);g.ScaleTransform(.79f,.79f);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
                var area=new Rectangle(0,0,270,94);
                sample.DrawBubble(g,area,true,false,hand);
                sample.MainText(g,area,"小白的日常","正在思考",false,sample.Face(hand?pref.pencilFont:pref.classicFont));
                g.Restore(save);
                Center(g,hand?"手绘":"经典",body,chosen?violet:muted,new Rectangle(x,180,229,34));
                Area(r,()=>{pref.sketch=hand;Changed();});
            }
            for(int j=0;j<faceNames.Length;j++){
                int i=j;var r=new Rectangle(X+i%3*159,234+i/3*46,152,39);
                bool chosen=sample.FaceIndex==i;
                var face=sample.Face(i);
                Box(g,r,chosen?lilac:Hot?Color.FromArgb(252,249,255):Color.White,10,chosen?violet:border,chosen?1.7f:1);
                Center(g,face.installed?faceNames[i]:"缺少"+faceNames[i],face.installed?face.body:detail,
                    !face.installed?Color.Gray:chosen?violet:dark,r);
                if(face.installed)Area(r,()=>{if(pref.sketch)pref.pencilFont=i;else pref.classicFont=i;Changed();});
            }
            Option(g,330,2,"显示任务气泡",pref.clouds,()=>{pref.clouds=!pref.clouds;Changed();});
            Option(g,369,12,"优先显示运行中的置顶对话",pref.preferPinned,()=>{pref.preferPinned=!pref.preferPinned;showExamples=false;Changed();},pref.clouds);
            Option(g,408,17,"在置顶对话旁显示图钉",pref.pinIcon,()=>{pref.pinIcon=!pref.pinIcon;Changed();},pref.clouds);
            Option(g,447,8,"跟随当前对话，关闭后显示最新任务",pref.follow,()=>{pref.follow=!pref.follow;showExamples=false;Changed();},pref.clouds);
            Option(g,486,16,"用 ∞ 标出持续模式",pref.badge,()=>{pref.badge=!pref.badge;Changed();},pref.clouds);
            Option(g,525,7,"悬停时展开任务列表",pref.expand,()=>{pref.expand=!pref.expand;showExamples=pref.expand;Changed();},pref.clouds);
            Option(g,564,15,"展开时显示最近的请求摘要",pref.request,()=>{pref.request=!pref.request;showExamples=true;Changed();},pref.clouds && pref.expand);
            if(pref.clouds && pref.expand){
                TextAt(g,"最多同时展开",body,dark,X+10,611,170,36);
                Segments(g,new Rectangle(X+182,607,L-182,43),new[]{"1 条","2 条","3 条"},pref.rows-1,
                    n=>{pref.rows=n+1;showExamples=true;Changed();});
            }
        }
        void Gauges(Graphics g){
            for(int i=0;i<2;i++){
                int id=i,x=X+241*i;
                var box=new Rectangle(x,105,229,153);
                bool chosen=lastGauge==i;
                Box(g,box,chosen || Hot?lilac:Color.White,15,chosen?accent:border,chosen?1.8f:1);
                if(id==0){
                    var win=sample.windows;
                    if(sample.WeekOnly)sample.Ring(g,x+85,138,win[0]);
                    else{sample.Ring(g,x+58,131,win[0]);sample.Ring(g,x+116,131,win[1]);}
                }else{
                    Pill(g,new Rectangle(x+22,144,185,43),Color.GhostWhite);
                    sample.BarLabel(g,new Rectangle(x+22,144,185,29),sample.windows[sample.windows.Length-1],body);
                    BarTrack(g,new Rectangle(x+32,174,165,5),sample.windows[sample.windows.Length-1].Left);
                }
                Center(g,id==0?"桌角圆环":"底部横条",h,chosen?violet:muted,new Rectangle(x,207,229,34));
                Area(box,()=>{pref.gauge=lastGauge=id;showExamples=false;Changed();});
            }
            Option(g,285,3,"显示剩余额度",pref.gauge!=Preferences.Hidden,
                ()=>{pref.gauge=pref.gauge==Preferences.Hidden?lastGauge:Preferences.Hidden;Changed();},
                true,"没有有效的用量记录时自动隐藏。");
            Option(g,376,6,"显示 5 小时额度",pref.five,()=>{pref.five=!pref.five;Changed();},
                pref.gauge!=Preferences.Hidden,"仅在 Plus 账号提供有效的 5h 数据时显示。");
            Option(g,467,7,"悬停查看重置时间",pref.tooltip,()=>{pref.tooltip=!pref.tooltip;showExamples=pref.tooltip;Changed();},
                pref.gauge!=Preferences.Hidden,"查看各项额度的重置时间与上次更新。");
            Box(g,new Rectangle(X,569,L,75),lilac,13);
            TextAt(g,"示例中的 5h 和周额度均为模拟数据。",body,muted,X+18,578,L-36,28);
            TextAt(g,"桌面上只显示 Codex 最近上报的有效剩余量。",small,muted,X+18,607,L-36,26);
        }
        void DesktopSettings(Graphics g){
            TextAt(g,"显示大小",h,dark,X,104,L);
            for(int i=0;i<pixels.Length;i++){
                int value=pixels[i],x=X+95*i,dim=43+i*9;
                var box=new Rectangle(x,144,88,129);
                bool chosen=owner.size==value;
                Box(g,box,chosen || Hot?lilac:Color.White,13,chosen?accent:border,chosen?1.8f:1);
                g.DrawImage(Thumb(120),new Rectangle(x+44-dim/2,231-dim,dim,dim));
                Center(g,value+" px",small,chosen?violet:dark,new Rectangle(x,231,88,34));
                Area(box,()=>{if(test)owner.size=value;else owner.ResizePet(value);StartExample();Invalidate();});
            }
            Option(g,293,11,"贴近任务栏时自动吸附",pref.snap,()=>{pref.snap=!pref.snap;Changed();},
                true,"松手时距工作区底部不足 20 像素就自动站稳。");
            Option(g,377,12,"从任务栏爬上来",pref.entrance,()=>{pref.entrance=!pref.entrance;Changed();},
                true,"启动时先探头、攀住边沿，再回到上次的位置。");
            Option(g,461,9,"登录 Windows 时启动",login,ChangeLogin,true,"登录后自动打开小白。");
            Button(g,new Rectangle(X,554,148,46),"回到右下角",()=>{
                if(!test){owner.ResetHome();owner.LayoutPet();owner.Save();owner.Present();}
                StartExample();Invalidate();
            });
            Button(g,new Rectangle(X+161,554,148,46),"导出配置",()=>Transfer(false));
            Button(g,new Rectangle(X+322,554,148,46),"导入配置",()=>Transfer(true));
            TextAt(g,"配置保存在本机，不含任务内容、位置或启动项。",small,muted,X,609,L);
        }
        void Transfer(bool importing){
            if(test || owner.testing)return;
            warning=notice="";
            using(FileDialog dialog=importing?(FileDialog)new OpenFileDialog{CheckFileExists=true}:
                    new SaveFileDialog{FileName="小白配置.json",OverwritePrompt=true}){
                dialog.Filter="小白配置 (*.json)|*.json";
                dialog.DefaultExt="json";dialog.AddExtension=true;dialog.RestoreDirectory=true;
                dialog.Title=importing?"从本机导入小白配置":"导出小白配置到本机";
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    if(importing)ImportSettings(dialog.FileName);
                    else{
                        bool include=false;
                        if(!pref.connectionPaused && !string.IsNullOrEmpty(pref.codexFolder)){
                            var result=MessageBox.Show(this,"是否附带本机的 Codex 目录？路径可能含有用户名，分享给别人请选“否”。",
                                "导出配置",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
                            if(result==DialogResult.Cancel)return;
                            include=result==DialogResult.Yes;
                        }
                        pref.Export(dialog.FileName,owner.size,include);
                        notice=include?"已导出，文件包含本机目录，请勿公开分享。":"已导出，不含本机路径和会话。";
                    }
                }catch(Exception e){
                    if(!(e is IOException || e is UnauthorizedAccessException || e is InvalidDataException ||
                        e is ArgumentException || e is InvalidOperationException || e is FormatException ||
                        e is OverflowException || e is InvalidCastException || e is NotSupportedException))throw;
                    warning=importing?"无法导入，请选择本机的有效小白配置。":"无法导出，请选择可写的本机 JSON 文件。";
                }
                Invalidate();
            }
        }
        void ImportSettings(string file){
            int size=owner.size;
            var candidate=pref.ReadImport(file,ref size);
            bool valid=Feed.ValidateImportedFolder(candidate);
            string info=candidate.connectionPaused?"保留当前罢工状态。":
                !valid?"原 Codex 目录无效，将忽略并重新识别。":
                string.IsNullOrEmpty(candidate.codexFolder)?"自动识别本机 Codex 目录。":
                "将读取以下目录的本机任务："+Environment.NewLine+candidate.codexFolder;
            string summary="将应用动作、气泡、额度和 "+size+" px 显示设置。"+Environment.NewLine+info;
            if(candidate.followLocal && !pref.followLocal)summary+=Environment.NewLine+"配置已开启无桌面窗口时跟随本地任务。";
            if(MessageBox.Show(this,summary,"应用导入的配置？",MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
            SaveChanges();
            if(failed || !candidate.Save()){warning="无法保存新配置，原设置已保留。";return;}
            owner.options=candidate;owner.motion.options=candidate;
            lastGauge=pref.gauge==Preferences.Bars?Preferences.Bars:Preferences.Rings;
            owner.Reconnect();owner.ResizePet(size);
            Changed();flush.Stop();dirty=false;owner.connectionSaveFailed=false;
            notice=!valid?"已导入，已忽略失效目录，正在重新识别。":
                pref.connectionPaused?"已导入。保持罢工，选好目录即可复工。":"已导入配置。位置和开机启动未改变。";
        }
        bool StandPreview{get{return pref.connectionPaused || owner.feed.SuggestedFolder!=null;}}
        public void ConnectionChanged(){
            if(page!=5)return;
            if(sample.opened==StandPreview)StartExample();
            Invalidate();
        }
        public void ShowConnection(){Go(5);}
        void ApplyConnection(){
            warning="";
            if(!test)owner.Reconnect();
            Changed();
        }
        void PickFolder(){
            if(test || owner.testing)return;
            using(var dialog=new FolderBrowserDialog{Description="选 .codex 或它的 sessions 文件夹，不要选软件安装目录",ShowNewFolderButton=false}){
                dialog.SelectedPath=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                var folder=Feed.Sessions(dialog.SelectedPath,true);
                if(folder==null || !Directory.Exists(folder)){
                    warning="未找到本机 sessions 文件夹，已保留原设置。";Invalidate();return;
                }
                pref.SelectFolder(folder);
                ApplyConnection();
            }
        }
        void ConnectionSettings(Graphics g){
            var feed=owner.feed;
            bool manual=!string.IsNullOrWhiteSpace(pref.codexFolder);
            bool paused=pref.connectionPaused,ask=feed.SuggestedFolder!=null;
            bool demo=test && feed.Issue==Feed.Problem.None;
            string host=paused?"已暂停检测":demo?"Codex":feed.Host.Length>0?feed.Host:"未检测到窗口";
            string state=demo?"1 个任务进行中":!test && !owner.Visible?"已隐藏，监测暂停":feed.Connection;
            string usage=paused || ask?"未读取":demo || owner.windows.Length>0?"已收到有效报告":"等待有效报告";
            string source=demo?"默认目录":feed.Source;
            string path=paused?"没有读取会话，选好目录就能复工。":source=="默认目录"?
                @"%USERPROFILE%\.codex\sessions":feed.Folder??"路径无效";
            if(path.Length>39)path="…"+path.Substring(path.Length-38);
            Box(g,new Rectangle(X,103,L,173),lilac,18);
            string[] labels={"桌面窗口","会话记录","剩余额度"},values={host,state,usage};
            for(int i=0;i<3;i++){
                int y=113+i*51;
                Glyph(g,i==0?4:i==1?2:3,X+17,y+13,violet);
                TextAt(g,labels[i],body,dark,X+54,y,112,50);
                TextAt(g,values[i],body,violet,X+157,y,L-178,50,StringAlignment.Far);
            }
            TextAt(g,"会话目录",h,dark,X,297,130,36);
            TextAt(g,source,small,violet,X+130,297,L-130,36,StringAlignment.Far);
            TextAt(g,path,small,muted,X,336,L,32);
            Button(g,new Rectangle(X,383,148,45),"选择目录",PickFolder,manual || paused || (feed.NeedsFolder && !ask));
            Button(g,new Rectangle(X+161,383,148,45),paused?"恢复自动识别":"自动识别",()=>{
                pref.SelectFolder("");ApplyConnection();
            },!manual && !paused && !feed.NeedsFolder);
            Button(g,new Rectangle(X+322,383,148,45),"重新检测",()=>{
                warning="";if(!test)owner.Reconnect();Invalidate();
            });
            string tip=ask?"默认目录可能属于另一账号。允许我读取吗？":
                paused?"点「选择目录」指定会话位置，或恢复自动识别。":
                feed.Issue==Feed.Problem.Window?"先打开 Codex 桌面版。只用命令行请开启下方选项。":
                feed.Issue==Feed.Problem.Empty?"先在本机发一条新任务，我会自动检测。":
                feed.Issue==Feed.Problem.Format?"记录格式无法识别，请检查目录或新建本机任务。":
                feed.NeedsFolder?"点「选择目录」，选 .codex 或 sessions 文件夹。":
                feed.Issue==Feed.Problem.Retry?"读取暂时中断，我会自动重试。":
                "我会跟随本机记录。更换目录时再手动选择。";
            TextAt(g,tip,small,muted,X,438,L,31);
            if(ask){
                Button(g,new Rectangle(X,489,226,52),"允许读取默认目录",()=>owner.AnswerConnection(true),true);
                Button(g,new Rectangle(X+244,489,226,52),"不读，罢工！",()=>owner.AnswerConnection(false));
            }else{
                Option(g,486,18,"无桌面窗口时跟随本地任务",pref.followLocal,
                    ()=>{pref.followLocal=!pref.followLocal;ApplyConnection();},!paused,"适用于命令行任务。没有任务时，小白照常休闲。");
            }
            Box(g,new Rectangle(X,575,L,68),lilac,13);
            TextAt(g,ask?@"默认目录为 %USERPROFILE%\.codex\sessions":
                "选择会话数据目录，不要选 Codex 安装目录。",detail,muted,X+13,580,L-26,28);
            TextAt(g,ask?"未获允许前不读取。拒绝后保持站立，随时可复工。":
                "仅支持本机记录。云端或远程任务可能无法显示。",detail,muted,X+13,607,L-26,28);
            if(owner.connectionSaveFailed)TextAt(g,"未能保存，本次选择仅在当前运行期间生效。",small,Color.Firebrick,X,650,L,30);
        }
        static Limits.Window[] ExampleWindows(bool five){
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var week=new Limits.Window{window_minutes=10080,used_percent=14,resets_at=now+234000};
            var hours=new Limits.Window{window_minutes=300,used_percent=63,resets_at=now+2700};
            return five?new[]{hours,week}:new[]{week};
        }
        void StartExample(){
            pause=false;previewTime=0;
            sample.options=pref;sample.motion.options=pref;
            int dim=page==4?owner.size:page==2?211:244;
            if(sample.size!=dim){
                sample.size=dim;
                sample.ClearPoseCache();sample.LayoutPet();
            }
            sample.jobs=page==2?new[]{
                new Feed.Job{title="制作白龙娘桌宠",phase="思考中",activity="正在思考",persistent=true,pin=1,request="调整小白的动作衔接",start=DateTime.UtcNow.AddMinutes(-12)},
                new Feed.Job{title="整理笔记",phase="执行中",activity="正在读取文件",request="归纳本章的重点",start=DateTime.UtcNow.AddMinutes(-6)},
                new Feed.Job{title="检查界面",phase="执行中",activity="正在运行测试",request="核对各档大小的布局",start=DateTime.UtcNow.AddMinutes(-3)}
            }:new Feed.Job[0];
            sample.current=page==2?sample.jobs[1]:null;
            sample.windows=page==3?ExampleWindows(pref.five):new Limits.Window[0];
            sample.details="Plus · 模拟额度";sample.hover=sample.expanded=false;
            sample.Arrange(new Point(800,1080),new Rectangle(0,0,1600,1080));
            int state=page==0?mode:page==4 || (page==5 && StandPreview)?Preferences.Free:Preferences.Busy;
            sample.unread=page==1 && reaction==1?3:0;
            sample.previewDot=-1;
            int clip=page==0?action:page==1?reaction==0 && pref.message?Motion.Message:reaction==1 && pref.celebrate?Motion.Send:Motion.Type:
                page==4?pref.entrance?Motion.Climb:Motion.Stand:state==Preferences.Free?Motion.Stand:Motion.Type;
            sample.opened=state!=Preferences.Free;
            sample.motion.range=-78;
            sample.motion.Example(state,clip);
            NextFrame();
            SyncPlayback();
        }
        void Seek(int target){
            while(sample.motion.cell!=target && sample.motion.Advance()){}
            previewTime=0;play.Interval=Math.Max(250,sample.motion.delay);
        }
        void NextFrame(){
            if(pause)return;
            if(page==1 && reaction==2 && pref.dot){
                // Shorten only the quiet intervals in the gallery.
                if(previewTime%136==0 && !sample.motion.Advance()){
                    sample.motion.Example(Preferences.Busy,Motion.Type);sample.motion.Advance();
                }
                sample.previewDot=previewTime<2120?previewTime:
                    previewTime<4050?6400+previewTime-2120:DotLifetime-450+previewTime-4050;
                previewTime=(previewTime+34)%5100;
                play.Interval=34;
            }else{
              if(!sample.motion.Advance()){
                if(page==2 || page==3){
                    sample.motion.Example(Preferences.Busy,Motion.Type);sample.motion.Advance();
                }else{StartExample();return;}
              }
              previewTime+=sample.motion.delay;
              if(page==2)sample.jobs[0].activity=new[]{"正在思考","正在修改动画","正在压缩上下文","雷霆大思考"}[(previewTime/3000)%4];
              play.Interval=sample.motion.delay;
            }
            Invalidate(new Rectangle((int)(StageX*zoom),(int)(94*zoom),(int)(StageW*zoom)+2,(int)(536*zoom)+2));
        }
        void DrawStage(Graphics g){
            var s=g.Save();
            using(var path=Round(stage,22))
            using(var sky=new LinearGradientBrush(stage,Color.FromArgb(239,235,251),Color.FromArgb(220,226,245),83)){
                g.FillPath(sky,path);g.SetClip(path,CombineMode.Intersect);
            }
            int sx=StageX;
            using(var glaze=new SolidBrush(Color.FromArgb(126,255,255,255)))
            using(var shade=new SolidBrush(Color.FromArgb(58,133,111,176))){
                g.FillEllipse(glaze,sx-85,168,163,75);g.FillEllipse(glaze,sx+210,288,182,94);
                g.FillEllipse(glaze,sx+240,274,100,65);
                g.FillEllipse(shade,sx+50,sample.opened && page!=3?498:508,230,23);
            }
            foreach(var point in new[]{new Point(99,228),new Point(253,192),new Point(53,356),new Point(294,396)})
                g.FillPolygon(Brushes.White,new[]{new Point(sx+point.X,point.Y-9),new Point(sx+point.X+2,point.Y-2),
                    new Point(sx+point.X+7,point.Y),new Point(sx+point.X+2,point.Y+2),new Point(sx+point.X,point.Y+9),
                    new Point(sx+point.X-2,point.Y+2),new Point(sx+point.X-7,point.Y),new Point(sx+point.X-2,point.Y-2)});
            using(var shelf=new SolidBrush(Color.FromArgb(252,250,255)))g.FillRectangle(shelf,sx,521,StageW,114);
            using(var edge=new Pen(border,1.5f))g.DrawLine(edge,sx,521,sx+StageW,521);
            bool expandNow=showExamples || stage.Contains(mouse);
            sample.hover=expandNow && (page==2 || page==3);
            sample.pointer=page==2?new Point(sample.CenterX,sample.MainCloud.Y+55):
                new Point(sample.QuotaBox.Right-24,sample.Foot-25);
            sample.PaintPet();
            sample.Prepare(sample.motion.NextAtlas);
            int w=sample.Width;
            int height=sample.size+12;
            if(page==2 && pref.clouds)height=sample.Foot-(sample.expanded?sample.ProgressList.Top:sample.MainCloud.Top)+5;
            float scale=Math.Min(1,397f/height);
            if((page==2 && sample.expanded) || page==3 && sample.hover)scale=Math.Min(scale,(StageW-6f)/w);
            if(page==4)scale=Math.Min(scale,309f/sample.size);
            int position=sample.motion.offset;
            if(page==0 && mode==0 && action==Motion.Walk){scale=.84f;position+=39;}
            int outW=(int)Math.Round(w*scale),outH=(int)Math.Round(height*scale);
            var dest=new Rectangle(sx+(StageW-outW)/2+position,521-outH,outW,outH);
            g.DrawImage(sample.buffer,dest,0,sample.Foot-height,w,height,GraphicsUnit.Pixel);
            string name=page==0?names[mode][selected]:page==1?events[reaction]:
                page==2?pref.clouds?pref.sketch?"手绘气泡":"经典气泡":"气泡已隐藏":
                page==3?pref.gauge==Preferences.Hidden?"额度已隐藏":pref.gauge==Preferences.Rings?"桌角圆环":"底部横条":
                page==5?pref.connectionPaused?"罢工中":StandPreview?"等你选择":"工作状态示例":owner.size+" px";
            string info=page==0?modes[mode]+"  ·  "+(pref.Enabled(mode,action)?"已启用":"已关闭，仍可预览"):
                page==1?(reaction==0?pref.message:reaction==1?pref.celebrate:pref.dot)?"示例动画  ·  全程静音":"动作已关闭":page==2?pref.clouds && pref.expand?"移入预览区可展开示例对话":"使用示例对话":
                page==3?"示例数据，实际按账号显示":page==5?"实际连接状态见左侧":pref.entrance?"启动时从任务栏爬上来":"启动时直接出现";
            Center(g,name,h,dark,new Rectangle(StageX,534,StageW,36));
            Center(g,info,small,muted,new Rectangle(StageX+4,573,StageW-8,33));
            g.Restore(s);
            using(var path=Round(stage,22))using(var edge=new Pen(border,1.3f))g.DrawPath(edge,path);
            var run=new Rectangle(StageX+22,641,130,40);
            var replay=new Rectangle(StageX+168,641,130,40);
            if(Hot)Box(g,run,lilac,12);
            Glyph(g,pause?0:13,run.X+15,run.Y+8,violet);
            TextAt(g,pause?"继续":"暂停",body,violet,run.X+48,run.Y,75,40);
            Area(run,()=>{pause=!pause;SyncPlayback();Invalidate();});
            if(Hot)Box(g,replay,lilac,12);
            Glyph(g,5,replay.X+15,replay.Y+8,violet);
            TextAt(g,"重播",body,violet,replay.X+48,replay.Y,75,40);
            Area(replay,()=>{StartExample();Invalidate();});
        }
        Point mouse=new Point(-1,-1);
        void Render(Graphics g,float scale){
            g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            hit.Clear();Navigation(g);
            switch(page){
                case 0:Actions(g);break;
                case 1:Reactions(g);break;
                case 2:CloudSettings(g);break;
                case 3:Gauges(g);break;
                case 4:DesktopSettings(g);break;
                case 5:ConnectionSettings(g);break;
            }
            DrawStage(g);
            if(keyboard>=0 && keyboard<hit.Count)
                using(var p=new Pen(violet,1.4f){DashStyle=DashStyle.Dot})
                using(var path=Round(hit[keyboard].rect,8))g.DrawPath(p,path);
            using(var path=Round(new Rectangle(1,1,W-2,H-2),20))
            using(var edge=new Pen(border,1.4f))g.DrawPath(edge,path);
        }
        protected override void OnPaint(PaintEventArgs e){Render(e.Graphics,zoom);}
        int Hit(Point pt){return hit.FindIndex(a=>a.rect.Contains(pt));}
        Point Local(Point p){return new Point((int)(p.X/zoom),(int)(p.Y/zoom));}
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            var pt=Local(e.Location);int index=Hit(pt);
            keyboard=-1;active=index;
            if(index<0){
                if(pt.Y<92){moving=true;down=e.Location;Capture=true;}
                if(stage.Contains(pt)){showExamples=!showExamples;Invalidate();}
                return;
            }
            var target=hit[index];
            if(target.nudge!=null){sliding=target;Capture=true;}
            if(reset && target.rect.Y!=597)reset=false;
            target.run(pt);
        }
        protected override void OnMouseUp(MouseEventArgs e){
            moving=false;sliding=null;Capture=false;base.OnMouseUp(e);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(moving){
                Location=new Point(Cursor.Position.X-down.X,Cursor.Position.Y-down.Y);return;
            }
            var pt=Local(e.Location);
            bool within=stage.Contains(pt)!=stage.Contains(mouse);
            mouse=pt;
            if(sliding!=null){sliding.run(pt);return;}
            int n=Hit(pt);
            if(within || n!=active){
                active=n;Cursor=n<0?Cursors.Default:hit[n].nudge==null?Cursors.Hand:Cursors.SizeWE;
                if(within && !stage.Contains(pt))showExamples=false;
                Invalidate();
            }
        }
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);
            active=-1;mouse=new Point(-1,-1);showExamples=false;Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys){
            if(keys==Keys.Escape){Close();return true;}
            if(hit.Count==0)return base.ProcessCmdKey(ref msg,keys);
            if(keys==Keys.Tab || keys==(Keys.Shift|Keys.Tab)){
                keyboard=(keyboard+hit.Count+((keys&Keys.Shift)!=0?-1:1))%hit.Count;
                Invalidate();return true;
            }
            if(keyboard>=0 && keyboard<hit.Count){
                var item=hit[keyboard];
                if(keys==Keys.Space || keys==Keys.Enter){
                    item.run(new Point(item.rect.X+item.rect.Width/2,item.rect.Y+item.rect.Height/2));return true;
                }
                if(item.nudge!=null && (keys==Keys.Left || keys==Keys.Right)){
                    item.nudge(keys==Keys.Left?-1:1);return true;
                }
            }
            return base.ProcessCmdKey(ref msg,keys);
        }
        void Shot(string file,float scale){
            using(var b=new Bitmap((int)Math.Round(W*scale),(int)Math.Round(H*scale)))
            using(var g=Graphics.FromImage(b)){
                Render(g,scale);
                b.Save(file+".png",ImageFormat.Png);
            }
        }
        void Press(int x,int y){
            var index=Hit(new Point(x,y));
            if(index<0)throw new Exception("No control at "+x+","+y);
            hit[index].run(new Point(x,y));
        }
        public static void VerifyDismissal(Pet owner,SettingsPanel panel){
            panel.OnDeactivate(EventArgs.Empty);
            Application.DoEvents();
            if(owner.settings!=panel || !panel.Visible)throw new Exception("Focus loss closed settings");
            owner.ShowSettings();
            if(owner.settings!=panel)throw new Exception("Reopening replaced settings");
            var msg=new Message();
            panel.ProcessCmdKey(ref msg,Keys.Escape);
            if(owner.settings!=null)throw new Exception("Escape did not close settings");
            owner.ShowSettings();
            Application.DoEvents();
            owner.settings.Press(W-33,33);
            if(owner.settings!=null)throw new Exception("X did not close settings");
        }
        static void VerifyConnection(){
            // Test process only. Neither option may inspect the user's own sessions.
            string previous=Environment.GetEnvironmentVariable("CODEX_HOME");
            string demo=Path.GetFullPath("demo-home");
            string fallback=Directory.CreateDirectory(Path.Combine(demo,"sessions")).FullName;
            try{
                Environment.SetEnvironmentVariable("CODEX_HOME","invalid-relative-path");
                using(var p=new Pet(false,true))
                using(var panel=new SettingsPanel(p,true)){
                    p.entry=false;p.motion.SkipEntry();p.motion.cell=Motion.Stand*4;
                    p.feed=new Feed(null,p.options,()=>true,demo);
                    p.feed.Host="Codex";p.feed.Poll(false,false);
                    if(!p.GuideVisible || p.feed.SuggestedFolder!=fallback)throw new Exception("Missing permission prompt");
                    panel.ShowConnection();panel.Shot("connection-ask",1);
                    foreach(int dim in new[]{160,200,240,280,320}){
                        p.ClearPoseCache();p.size=dim;p.LayoutPet();
                        var screen=new Rectangle(0,0,1366,768);
                        foreach(var feet in new[]{new Point(dim/2,dim+6),new Point(1365-dim/2,768)}){
                            p.Arrange(feet,screen);
                            Rectangle box=p.GuideBox;box.Offset(p.origin);
                            if(!screen.Contains(box) || !p.ClientRectangle.Contains(p.GuideBox))
                                throw new Exception("Guide clipped");
                            p.PaintPet();
                            if(dim==240)p.buffer.Save(p.below?"ask-below.png":"ask-above.png",ImageFormat.Png);
                        }
                    }
                    var no=p.GuideButton(false);
                    var click=new MouseEventArgs(MouseButtons.Left,1,no.X+35,no.Y+12,0);
                    p.OnMouseDown(click);p.OnMouseUp(click);
                    if(!p.options.connectionPaused || p.opened || p.GuideVisible)throw new Exception("Pause button");
                    panel.ConnectionChanged();panel.Shot("connection-paused",.84f);
                    panel.Restore();panel.Restore();
                    if(!p.options.connectionPaused)throw new Exception("Reset resumed reading");
                    panel.Press(X+220,400);
                    if(p.options.connectionPaused || p.options.codexFolder!="")throw new Exception("Resume button");
                    p.feed=new Feed(null,p.options,()=>true,demo);p.feed.Host="Codex";p.feed.Poll(false,false);
                    panel.ConnectionChanged();panel.Shot("connection-ask-small",.76f);
                    panel.Press(X+98,510);
                    if(p.options.connectionPaused || p.feed.Folder!=fallback)throw new Exception("Allow button");
                    panel.Restore();panel.Restore();
                    if(p.options.codexFolder!=fallback)throw new Exception("Reset switched profile");
                    p.feed=new Feed(null,new Preferences(),()=>true,Path.Combine(demo,"none"));
                    p.feed.Poll(false,false);
                    var now=DateTime.UtcNow;
                    p.CheckGuide(now);
                    if(p.GuideVisible)throw new Exception("Premature hint");
                    p.CheckGuide(now.AddSeconds(13));
                    if(!p.GuideVisible || p.GuideChoice(p.GuideBox.Location)!=3)throw new Exception("No setup hint");
                    p.PaintPet();p.buffer.Save("connection-guide.png",ImageFormat.Png);
                    p.hintUntil=now.AddSeconds(-1);
                    p.CheckGuide(now.AddMinutes(2));
                    if(p.GuideVisible)throw new Exception("Repeated setup hint");
                }
            }finally{Environment.SetEnvironmentVariable("CODEX_HOME",previous);}
        }
        public static void Verify(){
            VerifyConnection();
            using(var owner=new Pet(true))
            using(var box=new SettingsPanel(owner,true)){
                box.mode=2;box.Go(0);box.Seek(Motion.ReadCloser*4);
                box.Shot("actions",1);
                box.Press(X+199,292);
                if(owner.options.Enabled(2,Motion.Lean))throw new Exception("Action switch");
                box.Press(X+111,294);box.Press(X+450,610);
                if(owner.options.Duration(2,Motion.Lean)<170)throw new Exception("Duration");
                box.Press(X+42,114);box.Shot("free",.86f);
                if(box.mode!=0)throw new Exception("Free");
                box.Press(X+230,114);box.Shot("ready",1);
                if(box.mode!=1)throw new Exception("Ready");
                box.Press(70,198);box.Seek(104);box.Shot("message",1);
                box.Press(X+235,120);box.Seek(Motion.Fly*4+2);box.Shot("finish",1);
                if(box.sample.unread!=3 || box.sample.motion.cell/4!=Motion.Fly)throw new Exception("Finished preview");
                box.Press(X+444,453);box.Press(X+444,365);
                if(owner.options.unread || owner.options.celebrate)throw new Exception("Finish switches");
                box.Press(X+444,453);box.Press(X+444,365);
                box.Press(X+390,120);box.Shot("dot-start",1);box.Press(X+380,200);
                for(int i=0;i<13;i++)box.NextFrame();
                if(box.sample.previewDot<6600 || box.sample.unread!=0)throw new Exception("Dot seek");
                box.Shot("dot",1);
                box.Press(X+445,371);
                if(owner.options.dot || box.sample.previewDot!=-1)throw new Exception("Dot switch");
                box.Press(X+445,371);
                box.Press(70,268);box.Shot("clouds",1);
                if(box.page!=2)throw new Exception("Navigation");
                if(box.sample.MainIndex()!=0 || !owner.options.pinIcon)throw new Exception("Pinned preview");
                box.Press(X+445,428);
                if(owner.options.pinIcon || box.sample.MainIndex()!=0)throw new Exception("Independent pin icon");
                box.Press(X+445,428);box.Press(X+445,390);
                if(box.sample.MainIndex()!=1)throw new Exception("Current conversation");
                box.Press(X+445,466);
                if(box.sample.MainIndex()!=2)throw new Exception("Newest task");
                box.Press(X+445,466);box.Press(X+445,390);
                box.Press(X+50,128);box.Press(X+212,250);box.showExamples=true;
                box.Shot("classic",1);
                if(owner.options.sketch || owner.options.classicFont!=1)throw new Exception("Font selection");
                box.Press(X+392,156);
                if(!owner.options.sketch || owner.options.pencilFont!=4)throw new Exception("Independent fonts");
                box.Press(70,320);box.Shot("quota",1);
                box.Press(X+445,412);box.Shot("weekly",1);
                if(!box.sample.WeekOnly || box.sample.QuotaBox.Height!=box.sample.RingWidth)
                    throw new Exception("Single weekly ring");
                box.Press(X+445,412);
                if(box.sample.WeekOnly || box.sample.windows.Length!=2)throw new Exception("Dual rings");
                box.Press(X+360,160);box.showExamples=true;box.Shot("bars",1);
                if(owner.options.gauge!=Preferences.Bars)throw new Exception("Bars");
                box.Press(70,384);box.Shot("desktop",1);
                box.Press(70,450);box.Shot("connection",1);
                box.Press(X+438,523);
                if(!box.pref.followLocal)throw new Exception("Local follow switch");
                box.Shot("connection-small",.76f);
                box.Press(70,613);box.Press(70,613);
                if(box.pref.followLocal)throw new Exception("Local follow reset");
                if(!owner.options.clouds || owner.options.sketch || owner.options.classicFont!=0)
                    throw new Exception("Classic bubble and YaHei reset");
                if(owner.options.gauge!=Preferences.Rings || !owner.options.Enabled(2,Motion.Lean))throw new Exception("Reset");
                Console.WriteLine("PASS: gallery, sliders, per-mode switches, message, fonts, bubbles, quota, desktop, reset");
            }
        }
    }
}
