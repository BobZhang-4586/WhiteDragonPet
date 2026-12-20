using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading.Tasks;

[assembly: AssemblyTitle("White Dragon Pet")]
[assembly: AssemblyProduct("White Dragon Pet")]
[assembly: AssemblyVersion("1.1.2.0")]
[assembly: AssemblyFileVersion("1.1.2.0")]
[assembly: AssemblyInformationalVersion("1.1.2")]

partial class Pet:Form {
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point p,ref Size s,IntPtr src,ref Point zero,int key,ref int blend,int flags);
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential)]
    struct DibHeader {
        public int bytes,width,height;
        public short planes,bits;
        public int compression,imageSize,xResolution,yResolution,used,important;
    }
    [DllImport("gdi32.dll",SetLastError=true)]
    static extern IntPtr CreateDIBSection(IntPtr dc,ref DibHeader info,uint usage,out IntPtr pixels,IntPtr section,uint offset);

    // Layered windows consume a premultiplied, top-down bitmap. Draw into it directly.
    sealed class Surface:IDisposable {
        public readonly IntPtr dc;
        readonly IntPtr dib,original,pixels;
        [DllImport("msvcrt.dll",CallingConvention=CallingConvention.Cdecl)]
        static extern IntPtr memset(IntPtr address,int fill,UIntPtr count);
        public void Clear(int first,int rows){
            int stride=image.Width*4;
            memset(IntPtr.Add(pixels,first*stride),0,(UIntPtr)(rows*stride));
        }
        public readonly Bitmap image;
        public Surface(int w,int h){
            var info=new DibHeader{bytes=Marshal.SizeOf(typeof(DibHeader)),width=w,height=-h,planes=1,bits=32};
            dc=CreateCompatibleDC(IntPtr.Zero);
            if(dc==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
            try{
                dib=CreateDIBSection(dc,ref info,0,out pixels,IntPtr.Zero,0);
                if(dib==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
                original=SelectObject(dc,dib);
                if(original==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
                image=new Bitmap(w,h,w*4,PixelFormat.Format32bppPArgb,pixels);
            }catch{Dispose();throw;}
        }
        public void Dispose(){
            if(image!=null)image.Dispose();
            if(original!=IntPtr.Zero)SelectObject(dc,original);
            if(dib!=IntPtr.Zero)DeleteObject(dib);
            DeleteDC(dc);
        }
    }
    protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x8080080;return c;}}
    protected override bool ShowWithoutActivation {get{return true;}}
    Feed feed;
    readonly Motion motion=new Motion();
    Preferences options;
    SettingsPanel settings;
    readonly Timer clock=new Timer(),poll=new Timer(),dismiss=new Timer{Interval=40};
    readonly NotifyIcon tray=new NotifyIcon();
    Surface surface;
    Bitmap buffer;
    // Home is the foot of the character in screen coordinates. The much larger
    // transparent drawing surface can move independently to fit the clouds.
    Point home,grab,pressAt,origin;
    Rectangle workArea;
    int CenterX,Foot,listCapacity;
    bool below,compactPanel;
    bool drag,hover,locked,pressed,testing;
    int size=240;
    Feed.Job[] jobs=new Feed.Job[0];
    Feed.Job current;
    Point pointer;
    const int Extra=263;
    int scroll;
    const string instanceName="Local\\WhiteDragonPet_v1";
    readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WhiteDragonPet.position");
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly SolidBrush ink=new SolidBrush(Color.FromArgb(86,65,108));
    readonly Font font=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font heading=new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly StringFormat center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};

    static readonly string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"WhiteDragonPet.lnk");
    public Pet():this(false){}
    public Pet(bool demo):this(demo,false){}
    Pet(bool demo,bool windowCheck){
        testing=demo || windowCheck;
        options=testing?new Preferences():Preferences.Load();
        firstLaunch=!testing && !File.Exists(config);
        feed=new Feed(null,options);
        motion.options=options;
        Text="小白 · Codex";FormBorderStyle=FormBorderStyle.None;
        TopMost=true;ShowInTaskbar=false;
        ResetHome();
        try{
            if(!testing && File.Exists(config)){
                var a=File.ReadAllText(config).Split(',').Select(int.Parse).ToArray();
                if(a.Length>=3 && a[2]>=120 && a[2]<=320){
                    size=a[2]==180?240:a[2];
                    home=new Point(a[0],a[1]);
                    if(a.Length==3){
                        // The previous file stored the padded window corner, not the anchor.
                        home.Offset(SizeW/2,size+226);
                        var r=AreaAt(home);
                        if(r.Right-SizeW-a[0]<25)home.X=r.Right-size/2-1;
                    }
                }
            }
        }catch(Exception){}
        LayoutPet();
        StartPosition=FormStartPosition.Manual;Location=origin;
        if(demo)return;
        if(!options.entrance){entry=false;motion.SkipEntry();}
        menu.Font=font;
        menu.Items.Add("显示 / 隐藏",null,(s,e)=>Toggle());
        menu.Items.Add("打开设置面板",null,(s,e)=>BeginInvoke((Action)ShowSettings));
        menu.Items.Add("退出桌宠",null,(s,e)=>Close());
        ContextMenuStrip=menu;tray.ContextMenuStrip=menu;
        tray.Text=Text;
        using(var thumb=Smile(32)){
            IntPtr h=thumb.GetHicon();tray.Icon=(Icon)Icon.FromHandle(h).Clone();DestroyIcon(h);
        }
        menu.AutoClose=true;
        // A non-activating layered window can miss the foreground change.
        menu.Opened+=(s,e)=>dismiss.Start();
        menu.Closed+=(s,e)=>dismiss.Stop();
        dismiss.Tick+=(s,e)=>DismissMenuOutside(Cursor.Position,Control.MouseButtons);
        tray.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ShowSettings();};
        MouseDown+=(s,e)=>{
            if(menu.Visible)DismissMenuOutside(PointToScreen(e.Location),e.Button);
            if(e.Button!=MouseButtons.Left)return;
            if(GuideVisible && GuideBox.Contains(e.Location)){
                guidePress=GuideChoice(e.Location);
                return;
            }
            if(e.Clicks==2){pressed=false;Capture=false;BeginInvoke((Action)ShowSettings);return;}
            // The first pickup paints synchronously when the pointer
            // crosses the drag threshold. Use the press to start its decode.
            int row=motion.cell/4;
            if(Motion.Resting(row))Prepare(Motion.Think);
            else if(row==Motion.Type)Prepare(Motion.Done);
            else if(Motion.IsIdle(row))Prepare(Motion.Lift);
            pressAt=PointToScreen(e.Location);
            grab=new Point(e.X-CenterX,e.Y-Foot);pressed=true;
        };
        MouseMove+=(s,e)=>{
            int before=Target();bool quota=OverQuota;
            pointer=e.Location;
            if(Target()<0)scroll=0;
            if(!drag && (before!=Target() || quota!=OverQuota))Present();
            if(!pressed)return;
            var cursor=PointToScreen(e.Location);
            bool wasDragging=drag;
            if(!drag && (Math.Abs(cursor.X-pressAt.X)>4 || Math.Abs(cursor.Y-pressAt.Y)>4)){
                motion.Grab();drag=true;entry=false;Capture=true;clock.Interval=20;
            }
            if(drag){
                int oldCenter=CenterX,oldFoot=Foot;
                workArea=Screen.FromPoint(cursor).WorkingArea;
                int previousX=home.X;
                home=Constrain(new Point(cursor.X-grab.X,cursor.Y-grab.Y),workArea,false);
                DragImpulse(home.X-previousX);
                if(Math.Abs(impulse)>.05f && (!effects.Enabled || effects.Interval>34))WakeEffects();
                Arrange(home,workArea);
                // Between animation ticks most mouse events only move the window.
                if(wasDragging && oldCenter==CenterX && oldFoot==Foot)Location=origin;
                else if(!wasDragging){frameDue=0;TickPet();}
                else Present();
            }
        };
        MouseUp+=(s,e)=>{
            int choice=guidePress;guidePress=0;
            if(e.Button==MouseButtons.Left && choice!=0 && GuideVisible && GuideChoice(e.Location)==choice){
                if(choice==3)BeginInvoke((Action)(()=>{
                    hintUntil=default(DateTime);ShowSettings();
                    if(settings!=null)settings.ShowConnection();
                    Present();
                }));
                else AnswerConnection(choice==1);
            }
            Drop();
        };
        MouseCaptureChanged+=(s,e)=>{if(!Capture && drag)Drop();};
        MouseEnter+=(s,e)=>{hover=true;pointer=PointToClient(Cursor.Position);if(!drag)Present();};
        MouseWheel+=(s,e)=>{
            if(Target()<0 || jobs.Length<=ListRows)return;
            scroll=Math.Max(0,Math.Min(jobs.Length-ListRows,scroll+(below?-1:1)*Math.Sign(e.Delta)));Present();
        };
        MouseLeave+=(s,e)=>{scroll=0;hover=false;expanded=false;if(!drag)Present();};
        clock.Tick+=(s,e)=>TickPet();
        effects.Tick+=(s,e)=>EffectsFrame();
        poll.Tick+=(s,e)=>RefreshFeed();
        if(!testing)Shown+=(s,e)=>{tray.Visible=true;RefreshFeed();TickPet();clock.Start();};
        Microsoft.Win32.SystemEvents.SessionSwitch+=SessionChange;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChange;
        FormClosed+=(s,e)=>{
            clock.Stop();poll.Stop();tray.Visible=false;
            if(settings!=null)settings.Close();
        };
    }
    protected override void Dispose(bool disposing){
        if(disposing && surface!=null){
            Microsoft.Win32.SystemEvents.SessionSwitch-=SessionChange;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChange;
            if(!reading)feed.StopWatching();
            clock.Dispose();poll.Dispose();effects.Dispose();tray.Dispose();menu.Dispose();dismiss.Dispose();
            ClearPoseCache();
            surface.Dispose();surface=null;
            if(meter!=null)meter.Dispose();
            font.Dispose();heading.Dispose();note.Dispose();ink.Dispose();center.Dispose();trim.Dispose();
            left.Dispose();wrap.Dispose();
            if(pencil!=null)pencil.Dispose();
            foreach(var f in faces)if(f!=null)f.Dispose();
        }
        base.Dispose(disposing);
    }
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
    static Bitmap Smile(int pixels){
        var thumb=new Bitmap(pixels,pixels);
        using(var bytes=Assembly.GetExecutingAssembly().GetManifestResourceStream("row46"))
        using(var src=new Bitmap(bytes))
        using(var g=Graphics.FromImage(thumb)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(src,new Rectangle(0,0,pixels,pixels),362+73,16,227,205,GraphicsUnit.Pixel);
        }
        return thumb;
    }
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    void DismissMenuOutside(Point point,MouseButtons buttons){
        if(buttons==MouseButtons.None)return;
        if(menu.Visible && !menu.Bounds.Contains(point))
            menu.Close(ToolStripDropDownCloseReason.AppClicked);
    }
    void ShowSettings(){
        if(menu.Visible)menu.Close();
        if(settings==null || settings.IsDisposed){
            settings=new SettingsPanel(this,false);
            if(NeedsSetup)settings.ShowConnection();
            settings.FormClosed+=(s,e)=>{settings=null;};
            settings.Show();
        }
        if(settings!=null){settings.Activate();SetForegroundWindow(settings.Handle);}
    }
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    bool gripping;
    void Grip(bool on){
        if(gripping==on)return;
        // Keep the taskbar clickable while fingertips hang over its top edge.
        int style=GetWindowLong(Handle,-20);
        SetWindowLong(Handle,-20,on?style|32:style&~32);
        gripping=on;
    }
    static void Startup(bool on){
        dynamic w=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        if(File.Exists(link)){
            if(!string.Equals((string)w.CreateShortcut(link).TargetPath,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
                throw new IOException("启动目录中已存在其他同名快捷方式。");
            if(!on)File.Delete(link);
        }else if(on){
            dynamic l=w.CreateShortcut(link);l.TargetPath=Application.ExecutablePath;
            l.WorkingDirectory=Application.StartupPath;l.Save();
        }
    }
    void SessionChange(object sender,Microsoft.Win32.SessionSwitchEventArgs e){
        if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock)locked=true;
        if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionUnlock)locked=false;
        ResumePet();
    }
    void ResumePet(){
        if(settings!=null && !settings.IsDisposed)settings.SyncPlayback();
        if(!locked && Visible)clock.Interval=30;
        clock.Enabled=Visible&&!locked;poll.Enabled=clock.Enabled && !reading;
        if(!clock.Enabled){
            effects.Stop();
            if(!reading)feed.StopWatching();
            ClearPoseCache();
        }
    }
    void Toggle(){Visible=!Visible;ResumePet();}
    static Rectangle AreaAt(Point feet){
        return Screen.FromPoint(new Point(feet.X,feet.Y-1)).WorkingArea;
    }
    void Drop(){
        pressed=false;
        if(!drag)return;
        drag=false;Capture=false;impulse=0;
        motion.Release(opened?status:"outside");
        LayoutPet();pointer=PointToClient(Cursor.Position);
        // Paint the chair in this mouse event, before saving the position.
        frameDue=0;clock.Interval=20;TickPet();Save();
    }
    void DisplayChange(object sender,EventArgs e){
        if(IsDisposed || !IsHandleCreated)return;
        BeginInvoke((Action)(()=>{if(!IsDisposed){LayoutPet();Present();}}));
    }
    void ResizePet(int value){
        if(value==size)return;
        ClearPoseCache();
        size=value;LayoutPet();Save();Present();
    }
    void ResetHome(){
        var r=Screen.PrimaryScreen.WorkingArea;
        home=new Point(r.Right-1,r.Bottom);
    }
    int SizeW{get{return Math.Max((int)(size*1.25),380);}}
    static int Clamp(int x,int low,int high){return Math.Max(low,Math.Min(high,x));}
    Point Constrain(Point feet,Rectangle r,bool snap){
        int edge=(size+1)/2+1;
        int x=Clamp(feet.X,r.Left+edge,r.Right-edge);
        int y=Clamp(feet.Y,r.Top+size+6,r.Bottom);
        if(snap && options.snap && r.Bottom-y<20)y=r.Bottom;
        return new Point(x,y);
    }
    void Arrange(Point feet,Rectangle r){
        int above=feet.Y-size-r.Top,under=r.Bottom-feet.Y;
        // Put the whole stack below her only when the space above is tight.
        below=above<132+Clamp(jobs.Length,1,options.rows)*RowHeight+8 && under>above;
        int space=below?under:above;
        compactPanel=space<132+RowHeight+8;
        listCapacity=Clamp((space-132-8)/RowHeight,1,options.rows);
        scroll=Clamp(scroll,0,jobs.Length-ListRows);
        int x=Clamp(feet.X-Width/2,r.Left,r.Right-Width);
        origin=new Point(x,below?feet.Y-size-8:feet.Y-Height);
        CenterX=feet.X-origin.X;Foot=feet.Y-origin.Y;
    }
    void LayoutPet(){
        Size=new Size(SizeW,size+226+Extra);
        if(surface==null || buffer.Size!=Size){
            var next=new Surface(Width,Height);
            if(surface!=null)surface.Dispose();
            surface=next;buffer=surface.image;retainedCloud=false;
        }
        workArea=AreaAt(home);
        home=Constrain(home,workArea,true);
        Arrange(home,workArea);
        int left=home.X-workArea.Left-size/2-2,right=workArea.Right-home.X-size/2-2;
        motion.range=left>=105 || left>=right?-Math.Min(105,left):Math.Min(105,right);
    }
    void Save(){
        if(testing)return;
        try{File.WriteAllText(config,home.X+","+home.Y+","+size+",2");}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    string status="";
    bool opened;
    Limits.Window[] windows=new Limits.Window[0];
    string details="";
    void UpdateLimits(){
        var q=feed.quota;
        windows=q==null?new Limits.Window[0]:q.ForDisplay(DateTime.Now,options.five);
        details=windows.Length==0?"暂无有效额度记录":(string.IsNullOrEmpty(q.plan_type)?"Codex":q.plan_type)+"  ·  "+feed.Updated+" 更新";
    }
    bool reading;
    bool NeedsSetup{get{return options.connectionPaused || feed.NeedsFolder || feed.Issue==Feed.Problem.Window;}}
    bool connectionSaveFailed;
    void AnswerConnection(bool allow){
        if(feed.SuggestedFolder==null)return;
        feed.Answer(options,allow);
        connectionSaveFailed=!testing && !options.Save();
        Reconnect();
        if(settings!=null && !settings.IsDisposed)settings.ConnectionChanged();
        if(!testing){
            Present();
            if(connectionSaveFailed)MessageBox.Show(this,"选择已生效，但没能保存。下次启动时可能需要重新选择。",
                "小白 · 保存失败",MessageBoxButtons.OK,MessageBoxIcon.None);
        }
    }
    // Show one quiet setup hint after the host has had time to create its files.
    // A decision about a different directory stays visible until answered.
    int guidePress;
    DateTime missingSince;
    bool hintShown,firstLaunch;
    DateTime hintUntil;
    void CheckGuide(DateTime now){
        if(feed.desktop)firstLaunch=false;
        if((!feed.NeedsFolder && !(firstLaunch && feed.Issue==Feed.Problem.Window)) || feed.SuggestedFolder!=null){
            missingSince=hintUntil=default(DateTime);
            return;
        }
        if(missingSince==default(DateTime))missingSince=now;
        if(!hintShown && settings==null && (now-missingSince).TotalSeconds>=12){
            hintShown=true;hintUntil=now.AddSeconds(18);
        }
    }
    bool GuideVisible{get{return !entry && !drag && status=="" && jobs.Length==0 &&
        (feed.SuggestedFolder!=null || (options.clouds && DateTime.UtcNow<hintUntil));}}
    Rectangle GuideBox{get{return new Rectangle(Clamp(CenterX-178,5,Width-361),
        below?Foot+9:Foot-size-131,356,118);}}
    Rectangle GuideButton(bool allow){
        var r=GuideBox;return new Rectangle(r.Left+(allow?14:184),r.Top+72,158,36);
    }
    int GuideChoice(Point p){
        if(!GuideBox.Contains(p))return 0;
        if(feed.SuggestedFolder==null)return 3;
        return GuideButton(true).Contains(p)?1:GuideButton(false).Contains(p)?2:0;
    }
    void DrawGuide(Graphics g){
        var r=GuideBox;
        Pill(g,r,Color.GhostWhite,Color.FromArgb(118,95,139));
        bool ask=feed.SuggestedFolder!=null;
        bool noHost=feed.Issue==Feed.Problem.Window;
        g.DrawString(ask?"找到默认目录啦，要读取任务吗？":noHost?"还没看到 Codex 窗口":"还没找到本机任务",heading,ink,
            new Rectangle(r.X,r.Y+5,r.Width,32),center);
        g.DrawString(ask?"这里可能是另一个账号的记录":noHost?"打开桌面版，或点这里设置命令行":feed.Issue==Feed.Problem.Empty?
            "先在 Codex 里发一条新任务试试":"点这里检查连接，选择会话目录",note,ink,
            new Rectangle(r.X,r.Y+35,r.Width,31),center);
        var purple=Color.FromArgb(115,78,159);
        if(!ask){
            var button=new Rectangle(r.X+82,r.Y+72,192,36);
            Pill(g,button,purple);g.DrawString("打开连接诊断",font,Brushes.White,button,center);
            return;
        }
        var yes=GuideButton(true);var no=GuideButton(false);
        Pill(g,yes,purple);Pill(g,no,Color.FromArgb(235,227,248));
        g.DrawString("允许读取",font,Brushes.White,yes,center);
        g.DrawString("不读，罢工！",font,ink,no,center);
    }
    void Reconnect(){
        if(!reading)feed.StopWatching();
        feed=new Feed(null,options);
        guidePress=0;missingSince=hintUntil=default(DateTime);
        if(options.connectionPaused)opened=false;
        jobs=new Feed.Job[0];current=null;unread=scroll=0;status="";
        motion.inbox=motion.finished=pendingDot=false;dotTime.Reset();
        UpdateLimits();
        if(!testing && Visible && !locked)RefreshFeed();
    }
    async void RefreshFeed(){
        if(reading)return;
        reading=true;poll.Stop();
        var active=feed;
        try{
            bool watchDot=options.dot,watchUnread=options.unread;
            await Task.Run(()=>active.Poll(watchUnread,watchDot,true));
            if(active!=feed || IsDisposed)return;
            CheckGuide(DateTime.UtcNow);
            var previous=status;
            var previousMain=MainJob;
            bool wake=opened!=feed.open || feed.notify || feed.finished || feed.dotMessage || unread!=feed.unread;
            opened=feed.open;jobs=feed.jobs;current=feed.current;
            unread=feed.unread;
            if(feed.dotMessage && options.dot)pendingDot=true;
            if(feed.finished && options.celebrate)motion.finished=true;
            status=TaskPhase();
            wake|=previous!=status;
            scroll=Math.Min(scroll,Math.Max(0,jobs.Length-ListRows));
            if(wake && clock.Interval>250 && (motion.cell/4<24 || Motion.DeskLoop(motion.cell/4) || Motion.Standing(motion.cell/4)))clock.Interval=30;
            if(feed.notify && options.message)motion.inbox=true;
            if(!opened){motion.inbox=motion.finished=false;dotTime.Reset();pendingDot=false;}
            UpdateLimits();
            // Switching tabs can leave the phase and job count unchanged.
            // Redraw the cloud without advancing the animation clock.
            var nextMain=MainJob;
            if((previousMain==null?null:previousMain.id)!=(nextMain==null?null:nextMain.id))Present();
        }catch(Exception){
            if(active==feed){
                active.Connection="读取异常，将自动重试";
                status="";windows=new Limits.Window[0];details="暂时无法读取";
            }
        }finally{
            reading=false;
            if(active!=feed)active.StopWatching();
            if(!IsDisposed && Visible && !locked){
                if(active!=feed)RefreshFeed();
                else{poll.Interval=opened?1550:4500;poll.Start();}
            }else feed.StopWatching();
            if(settings!=null && !settings.IsDisposed)settings.ConnectionChanged();
        }
    }
    bool entry=true;
    int returnSteps=0,edgeY;
    long frameDue;
    // Keep timer rounding from accumulating across a sequence. A late frame
    // still gets a visible hold and a long pause starts a fresh clock.
    int NextInterval(long start,int duration){
        long hz=System.Diagnostics.Stopwatch.Frequency;
        long late=(start-frameDue)*1000/hz;
        int trim=late>0 && late<=32?Math.Min(duration/4,(int)late):0;
        frameDue=start+(duration-trim)*hz/1000;
        int cost=(int)((System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000/hz);
        return Math.Max(20,duration-Math.Min(cost+trim,duration/2));
    }
    void TickPet(){
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        if(drag)entry=false;
        // Moving from the taskbar to a saved floating location has its own clock.
        if(!entry || motion.Entering || edgeY<=home.Y || returnSteps==0)
            motion.Step(drag?"drag":opened?status:"outside",windows.Any(w=>w.Left<=10));
        int duration=motion.delay;
        Grip(entry && motion.Entering && motion.cell<116);
        if(entry && motion.Entering){
            edgeY=workArea.Bottom;
            Arrange(new Point(home.X,edgeY+(gripping?(int)Math.Round(size*8/362.0):0)),workArea);
        }else if(entry && edgeY>home.Y && returnSteps<12){
            int remaining=11-returnSteps++;
            Arrange(new Point(home.X,home.Y+(edgeY-home.Y)*remaining*remaining/144),workArea);
            duration=35;
        }else if(!drag){
            Arrange(Constrain(new Point(home.X+motion.offset,home.Y),workArea,false),workArea);
        }
        if(!motion.Entering && (edgeY<=home.Y || returnSteps>=12))entry=false;
        TrackEffects();Present();
        PrepareNextPose();
        clock.Interval=NextInterval(start,duration);
    }
    void Present(){
        if(!Visible || locked || IsDisposed)return;
        PaintPet();
        Point p=origin,z=Point.Empty;Size sz=Size;int blend=0x1ff0000;
        UpdateLayeredWindow(Handle,IntPtr.Zero,ref p,ref sz,surface.dc,ref z,0,ref blend,2);
    }
    static void Pill(Graphics g,Rectangle r,Color color,Color? border=null){
        using(var b=new SolidBrush(color))using(var path=new GraphicsPath()){
            int d=Math.Min(r.Width,Math.Min(22,r.Height));
            foreach(int k in new[]{0,1,2,3})path.AddArc(k==0||k==3?r.X:r.Right-d,k<2?r.Y:r.Bottom-d,d,d,180+90*k,90);
            path.CloseFigure();g.FillPath(b,path);
            if(r.Height>10)using(var pen=new Pen(border??Color.FromArgb(162,137,186),1.6f))g.DrawPath(pen,path);
        }
    }
    readonly StringFormat trim=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
    readonly StringFormat wrap=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter};
    static GraphicsPath Cloud(Rectangle r){
        var path=new GraphicsPath();
        path.AddBezier(9,69,-2,65,-1,35,8,31);
        path.AddBezier(8,31,8,15,17,5,26,12);
        path.AddBezier(26,12,31,0,42,-1,48,8);
        path.AddBezier(48,8,56,-2,68,1,72,13);
        path.AddBezier(72,13,82,5,93,16,92,32);
        path.AddBezier(92,32,102,37,101,65,92,69);
        path.AddBezier(92,69,91,86,83,95,74,89);
        path.AddBezier(74,89,68,101,57,101,51,93);
        path.AddBezier(51,93,44,102,32,100,27,89);
        path.AddBezier(27,89,18,96,8,86,9,69);
        path.CloseFigure();
        using(var m=new Matrix(r.Width/100f,0,0,r.Height/100f,r.X,r.Y))path.Transform(m);
        return path;
    }
    const int RowHeight=110;
    int ListRows{get{return Math.Min(listCapacity,jobs.Length);}}
    Rectangle MainCloud{
        get{
            return new Rectangle(Clamp(CenterX-135,5,Width-275),below?Foot+28:Foot-size-132,270,94);
        }
    }
    Rectangle ProgressList{
        get{
            int height=ListRows*RowHeight;
            int top=below?MainCloud.Bottom+1:MainCloud.Top-1-height;
            if(compactPanel)top=below?MainCloud.Top-8:MainCloud.Bottom-height+8;
            return new Rectangle(Clamp(MainCloud.Left-47,8,Width-372),top,364,height);
        }
    }
    Feed.Job MainJob{get{return Feed.Primary(jobs,current,options);}}
    string TaskPhase(){
        var job=MainJob;
        return job!=null && job.start!=default(DateTime)?job.phase:feed.status;
    }
    int MainIndex(){
        int index=Array.IndexOf(jobs,MainJob);
        return index<0?jobs.Length:index;
    }
    Rectangle ModeBadge{get{return new Rectangle(MainCloud.Right-68,MainCloud.Top+16,32,22);}}
    Rectangle PinBadge{get{return new Rectangle(MainCloud.Right-35,MainCloud.Top+2,29,29);}}
    // A filled loop belongs to the visible job. An outline signals a background job.
    static void DrawLoop(Graphics g,Rectangle r,bool filled){
        Color violet=Color.FromArgb(121,83,163);
        using(var badge=new GraphicsPath())
        using(var bg=new SolidBrush(filled?violet:Color.GhostWhite))
        using(var outline=new Pen(filled?Color.GhostWhite:violet,1.6f))
        using(var stroke=new Pen(filled?Color.White:violet,Math.Max(2f,r.Width*.073f)))
        using(var loop=new GraphicsPath()){
            badge.AddArc(r.Left,r.Top,r.Height,r.Height,90,180);
            badge.AddArc(r.Right-r.Height,r.Top,r.Height,r.Height,270,180);
            badge.CloseFigure();
            g.FillPath(bg,badge);g.DrawPath(outline,badge);
            loop.AddBezier(0,0,-5,-7,-10,-6,-10,0);
            loop.AddBezier(-10,0,-10,6,-5,7,0,0);
            loop.AddBezier(0,0,5,-7,10,-6,10,0);
            loop.AddBezier(10,0,10,6,5,7,0,0);
            loop.CloseFigure();
            using(var transform=new Matrix(r.Width/34f,0,0,r.Height/24f,r.Left+r.Width*.5f,r.Top+r.Height*.5f))
                loop.Transform(transform);
            g.DrawPath(stroke,loop);
        }
    }
    int Target(){
        if(!options.expand || !options.clouds || !hover || jobs.Length==0)return -1;
        var panel=ProgressList;
        int gap=below?panel.Top-pointer.Y:pointer.Y-panel.Bottom+1;
        if(expanded && gap>0 && gap<=16 && Math.Abs(pointer.X-MainCloud.Left-135)<130)return MainIndex();
        if(expanded && panel.Contains(pointer))
            return jobs.Length-1-scroll-(below?pointer.Y-panel.Top:panel.Bottom-1-pointer.Y)/RowHeight;
        if(options.pinIcon && PinBadge.Contains(pointer) && MainJob.pin>0)return MainIndex();
        if(options.badge && ModeBadge.Contains(pointer) && jobs.Any(j=>j.persistent))return MainIndex();
        if(Rectangle.Inflate(MainCloud,5,5).Contains(pointer))using(var path=Cloud(MainCloud))if(path.IsVisible(pointer))return MainIndex();
        return -1;
    }
    bool expanded;
    static string Elapsed(Feed.Job job){
        var span=DateTime.UtcNow-job.start;
        return (span.TotalHours>=1?(int)span.TotalHours+":":"")+span.Minutes.ToString("00")+":"+span.Seconds.ToString("00");
    }
    void Progress(Graphics g,int over){
        Rectangle panel=ProgressList;
        // An almost transparent hit area keeps the list open between cloud outlines.
        using(var hit=new SolidBrush(Color.FromArgb(1,255,255,255)))
            g.FillRectangle(hit,panel.X,panel.Y-(below?15:0),panel.Width,panel.Height+15);
        int center=panel.X+panel.Width/2;
        for(int i=0;i<ListRows;i++){
            int index=jobs.Length-1-scroll-i;
            var j=jobs[index];
            int top=below?panel.Top+i*RowHeight:panel.Bottom-(i+1)*RowHeight;
            var bounds=new Rectangle(panel.X,top,panel.Width,RowHeight);
            DrawBubble(g,bounds,false,index==over);
            if(options.pinIcon && j.pin>0)DrawPin(g,new Rectangle(bounds.Right-44,top+6,26,26));
            int indent=options.badge && j.persistent?30:0;
            if(indent>0)DrawLoop(g,new Rectangle(center-137,top+20,27,20),true);
            g.DrawString(j.title,BubbleFont,ink,new Rectangle(center-135+indent,top+17,180-indent,26),left);
            g.DrawString(Elapsed(j),note,ink,new Rectangle(center+44,top+18,92,24),this.center);
            g.DrawString(j.activity??j.phase,BubbleFont,ink,new Rectangle(center-145,top+42,290,26),trim);
            g.DrawString(!options.request || string.IsNullOrEmpty(j.request)?j.phase:j.request,BubbleNote,ink,new Rectangle(center-132,top+67,264,24),trim);
        }
        if(jobs.Length>ListRows && ListRows>0){
            int h=panel.Height*ListRows/jobs.Length;
            int d=scroll*(panel.Height-h)/(jobs.Length-ListRows);
            int y=below?panel.Top+d:panel.Bottom-h-d;
            g.FillRectangle(Brushes.Thistle,panel.Right+1,y+5,4,Math.Max(4,h-10));
        }
    }
    readonly Font note=new Font("Microsoft YaHei UI",17,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly StringFormat left=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
    void Tasks(Graphics g){
        if(!options.clouds || (jobs.Length==0 && status=="")){expanded=false;return;}
        int mid=MainCloud.Left+135,over=Target();
        expanded=over>=0;
        var r=MainCloud;
        using(var pen=new Pen(Color.FromArgb(118,95,139),1.85f)){
            if(!compactPanel || !expanded)DrawBubble(g,r,true,false);
            int side=CenterX<mid-10?-1:1;
            int stem=Clamp(CenterX,mid-53,mid+53);
            foreach(var dot in new[]{new Rectangle(stem+side*29-7,below?r.Top-15:r.Bottom+4,15,11),new Rectangle(stem+side*15-4,below?r.Top-26:r.Bottom+19,8,7)}){
                if(options.sketch)Paper.Dot(g,dot);
                else {g.FillEllipse(Brushes.GhostWhite,dot);g.DrawEllipse(pen,dot);}
            }
        }
        if(jobs.Length==0){g.DrawString(status,BubbleHeading,ink,r,center);return;}
        if(compactPanel && expanded){Progress(g,over);return;}
        var job=expanded && over<jobs.Length?jobs[over]:MainJob;
        bool loop=options.badge && jobs.Any(j=>j.persistent);
        MainText(g,r,job.title,job.activity??job.phase,loop,Face(FaceIndex));
        if(loop)DrawLoop(g,ModeBadge,job.persistent);
        if(options.pinIcon && job.pin>0)DrawPin(g,PinBadge);
        if(expanded)Progress(g,over);
    }
    void MainText(Graphics g,Rectangle r,string title,string activity,bool loop,Lettering face){
        var label=g.MeasureString(activity,face.title).Width>219?face.body:face.title;
        g.DrawString(title,face.body,ink,new Rectangle(r.X+34,r.Y+18,loop?165:202,25),left);
        g.DrawString(activity,label,ink,new Rectangle(r.X+21,r.Y+43,228,31),trim);
    }
    int RingWidth{get{return size<200?46:size<240?52:58;}}
    bool WeekOnly{get{return windows.Length==1 && windows[0].window_minutes==10080;}}
    Rectangle QuotaBox{
        get{
            if(options.gauge==Preferences.Rings){
                int right=Math.Min(Width-4,CenterX+(int)Math.Round(size*.479));
                int w=Math.Max(1,windows.Length)*RingWidth;
                int h=windows.Length==0 || WeekOnly?RingWidth:(int)Math.Ceiling(71*RingWidth/58.0);
                return new Rectangle(right-w,Foot-h-2,w,h);
            }
            int width=windows.Length>1?298:228;
            return new Rectangle(Clamp(CenterX-width/2,4,Width-width-4),Foot-44,width,41);
        }
    }
    bool OverQuota{get{return hover && options.tooltip && options.gauge!=Preferences.Hidden && QuotaBox.Contains(pointer);}}
    static Color PercentColor(int remaining){
        return remaining>=60?Color.FromArgb(16,132,76):
               remaining>=20?Color.FromArgb(192,137,0):Color.FromArgb(210,49,69);
    }
    void BarLabel(Graphics g,Rectangle box,Limits.Window w,Font face){
        string prefix=w.Label+" 剩余",value=w.Left+"%";
        using(var color=new SolidBrush(PercentColor(w.Left)))
        using(var format=StringFormat.GenericTypographic){
            format.LineAlignment=StringAlignment.Center;
            float a=g.MeasureString(prefix,face,PointF.Empty,format).Width;
            float b=g.MeasureString(value,face,PointF.Empty,format).Width;
            float x=box.X+(box.Width-a-b-5)*.5f,y=box.Y+box.Height*.5f;
            g.DrawString(prefix,face,ink,new PointF(x,y),format);
            g.DrawString(value,face,color,new PointF(x+a+5,y),format);
        }
    }
    // Use the ink bounds, so the percent mark and font bearings never shift the number.
    void RingGlyph(Graphics g,string text,Brush brush,float cx,float cy,float width,float height){
        using(var glyph=new GraphicsPath())
        using(var format=StringFormat.GenericDefault){
            glyph.AddString(text,font.FontFamily,(int)FontStyle.Bold,32,PointF.Empty,format);
            var bounds=glyph.GetBounds();
            float scale=Math.Min(width/bounds.Width,height/bounds.Height);
            using(var m=new Matrix(scale,0,0,scale,cx-(bounds.X+bounds.Width/2)*scale,cy-(bounds.Y+bounds.Height/2)*scale))
                glyph.Transform(m);
            g.FillPath(brush,glyph);
        }
    }
    // All three lengths are in units of the radius. The tiny gaps are not
    // part of the quota. At 12 o'clock the two parts of the arc join.
    const float SlashCenter=.63f,SlashHalf=.225f;
    static GraphicsPath Meter(float cx,float cy,float r,int percent){
        const float end=6,begin=90-end;
        const float deg=(float)(Math.PI/180);
        const float first=(90+end)*deg,last=(270-begin)*deg;
        float slash=2*SlashHalf*(float)Math.Sqrt(2);
        float distance=(first+slash+last)*percent/100f;
        var path=new GraphicsPath();
        if(percent<=0)return path;
        var circle=new RectangleF(cx-r,cy-r,2*r,2*r);
        path.AddArc(circle,-90,Math.Min(90+end,distance/deg));
        if(distance>first){
            float t=Math.Min(1,(distance-first)/slash);
            float x=cx+r*(SlashCenter+SlashHalf),y=cy+r*(SlashCenter-SlashHalf);
            path.StartFigure();
            path.AddLine(x,y,x-2*r*SlashHalf*t,y+2*r*SlashHalf*t);
        }
        if(distance>first+slash){
            path.StartFigure();
            path.AddArc(circle,begin,Math.Min(270-begin,(distance-first-slash)/deg));
        }
        return path;
    }
    static void PercentDot(Graphics g,Pen ink,float x,float y,float r){
        var circle=new RectangleF(x-r,y-r,2*r,2*r);
        g.FillEllipse(Brushes.GhostWhite,circle);
        g.DrawEllipse(ink,circle);
    }
    void Ring(Graphics g,int x,int y,Limits.Window w){
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(RingWidth/58f,RingWidth/58f);
        g.PixelOffsetMode=PixelOffsetMode.Default;
        bool single=WeekOnly;
        float cx=28.5f,cy=single?28.5f:44.5f,r=single?21.5f:19.25f;
        var face=single?new RectangleF(1,1,55,55):new RectangleF(3.75f,19.75f,49.5f,49.5f);
        using(var border=new Pen(Color.FromArgb(157,132,184),1.45f))
        using(var rail=new Pen(Color.FromArgb(135,PercentColor(w.Left)),4.25f))
        using(var hollow=new Pen(Color.GhostWhite,2.35f))
        using(var active=new Pen(PercentColor(w.Left),4.25f))
        using(var dot=new Pen(PercentColor(w.Left),2.1f))
        using(var color=new SolidBrush(PercentColor(w.Left)))
        using(var track=Meter(cx,cy,r,100)){
            g.FillEllipse(Brushes.GhostWhite,face);
            g.DrawEllipse(border,face);
            rail.StartCap=rail.EndCap=hollow.StartCap=hollow.EndCap=
                active.StartCap=active.EndCap=LineCap.Round;
            g.DrawPath(rail,track);
            g.DrawPath(hollow,track);
            if(w.Left>0)using(var inkPath=Meter(cx,cy,r,w.Left))g.DrawPath(active,inkPath);
            float mid=r*SlashCenter,dist=single?4.7f:4.3f;
            PercentDot(g,dot,cx+mid-dist,cy+mid-dist,single?3.05f:2.8f);
            PercentDot(g,dot,cx+mid+dist,cy+mid+dist,single?3.05f:2.8f);
            if(!single){
                RingGlyph(g,w.Label,ink,25.8f,40.4f,23,13.6f);
                Pill(g,new Rectangle(2,1,54,21),Color.FromArgb(255,252,248,255));
            }
            RingGlyph(g,w.Left.ToString(),color,single?25.7f:27.5f,single?25.5f:11.5f,29.5f,single?15.5f:14);
        }
        g.Restore(state);
    }
    static void BarTrack(Graphics g,Rectangle track,int left){
        Pill(g,track,Color.FromArgb(229,218,240));
        track.Width=(int)Math.Round(track.Width*left/100.0);
        if(track.Width>0)Pill(g,track,PercentColor(left));
    }
    // Use the existing pose clock. Waiting for the first valid report
    // should neither start a network request nor keep another timer alive.
    void Connecting(Graphics g,Rectangle box,float turn){
        var gray=Color.FromArgb(103,107,123);
        var border=Color.FromArgb(156,159,173);
        var track=Color.FromArgb(218,220,229);
        var paper=Color.FromArgb(249,249,252);
        using(var mark=new SolidBrush(gray)){
            if(options.gauge==Preferences.Rings){
                var saved=g.Save();
                g.TranslateTransform(box.X,box.Y);
                g.ScaleTransform(RingWidth/58f,RingWidth/58f);
                g.PixelOffsetMode=PixelOffsetMode.Default;
                using(var fill=new SolidBrush(paper))
                using(var edge=new Pen(border,1.45f))
                using(var rail=new Pen(track,4.25f))
                using(var spin=new Pen(gray,4.25f)){
                    g.FillEllipse(fill,1,1,55,55);
                    g.DrawEllipse(edge,1,1,55,55);
                    g.DrawEllipse(rail,7,7,43,43);
                    spin.StartCap=spin.EndCap=LineCap.Round;
                    g.DrawArc(spin,7,7,43,43,turn*360-90,96);
                    for(int i=0;i<3;i++){
                        float radius=2.55f+.65f*(float)Math.Cos(2*Math.PI*(turn-i/3f));
                        g.FillEllipse(mark,19.5f+i*9-radius,28.5f-radius,2*radius,2*radius);
                    }
                }
                g.Restore(saved);
            }else{
                Pill(g,box,paper,border);
                var label=new Rectangle(box.Left,box.Top,box.Width,29);
                g.DrawString("正在连接",font,mark,label,center);
                var rail=new Rectangle(box.Left+12,box.Top+29,box.Width-24,5);
                Pill(g,rail,track);
                int width=rail.Width/4;
                int shift=(int)Math.Round((rail.Width-width)*(.5-.5*Math.Cos(turn*2*Math.PI)));
                Pill(g,new Rectangle(rail.Left+shift,rail.Top,width,rail.Height),gray);
            }
        }
    }
    void Quota(Graphics g){
        if(options.gauge==Preferences.Hidden)return;
        var bar=QuotaBox;
        if(windows.Length==0){
            float turn=((uint)Environment.TickCount%2048)/2048f;
            Connecting(g,bar,turn);
            if(OverQuota){
                var tip=new Rectangle(Clamp(CenterX-144,4,Width-292),bar.Top-42,288,36);
                Pill(g,tip,Color.GhostWhite);
                g.DrawString("正在等待 Codex 更新额度",font,ink,tip,center);
            }
            return;
        }
        if(OverQuota){
            var tip=new Rectangle(Clamp(CenterX-178,4,Width-360),bar.Top-62,356,57);
            Pill(g,tip,Color.GhostWhite);
            string resets=options.gauge==Preferences.Rings && WeekOnly?
                "重置时间 "+windows[0].Reset.ToString("MM/dd HH:mm"):
                string.Join("    ",windows.Select(w=>w.Label+" "+w.Reset.ToString("MM/dd HH:mm")));
            g.DrawString(details+"\n"+resets,font,ink,tip,center);
        }
        // Only the static gauge is reusable. Hover details and the connection
        // animation above continue to follow the current pointer and clock.
        int first=windows[0].Left,second=windows.Length==2?windows[1].Left:-1;
        int period=windows[0].window_minutes,other=second<0?0:windows[1].window_minutes;
        const int pad=3;
        var bounds=Rectangle.Inflate(bar,pad,pad);
        if(meter==null || meter.Size!=bounds.Size || first!=meterLeft || second!=meterRight ||
           period!=meterPeriod || other!=meterOther){
            if(meter==null || meter.Size!=bounds.Size){
                if(meter!=null)meter.Dispose();
                meter=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
            }
            using(var stamp=Graphics.FromImage(meter)){
                stamp.Clear(Color.Transparent);
                stamp.SmoothingMode=g.SmoothingMode;
                stamp.TextRenderingHint=g.TextRenderingHint;
                stamp.PixelOffsetMode=g.PixelOffsetMode;
                DrawMeter(stamp,new Rectangle(new Point(pad,pad),bar.Size));
            }
            meterLeft=first;meterRight=second;meterPeriod=period;meterOther=other;
        }
        g.DrawImageUnscaled(meter,bounds.Location);
    }
    Bitmap meter;
    int meterLeft,meterRight,meterPeriod,meterOther;
    void DrawMeter(Graphics g,Rectangle bar){
        if(options.gauge==Preferences.Rings){
            for(int i=0;i<windows.Length;i++)Ring(g,bar.X+i*RingWidth,bar.Y,windows[i]);
            return;
        }
        Pill(g,bar,Color.FromArgb(255,252,248,255));
        for(int i=0;i<windows.Length;i++){
            var w=windows[i];int width=bar.Width/windows.Length;
            var box=new Rectangle(bar.X+i*width,bar.Y,width,29);
            BarLabel(g,box,w,font);
            BarTrack(g,new Rectangle(box.X+12,box.Bottom,width-24,5),w.Left);
        }
    }
    // The collapsed cloud sits entirely outside the sprite. Leave it in
    // the existing DIB until its data, placement or typography changes.
    bool retainedCloud;
    int cloudCenter,cloudFace;
    bool cloudSketch,cloudLoop,cloudSolid,cloudPin;
    string cloudTitle,cloudText;
    bool ClearFrame(){
        var job=OnDesk && options.clouds && !hover && !below && motion.lift==0 &&
            !dotTime.IsRunning && previewDot<0 && Foot==buffer.Height ? MainJob:null;
        bool reuse=false;
        if(job!=null){
            bool loop=options.badge && jobs.Any(j=>j.persistent),pin=options.pinIcon && job.pin>0;
            string label=job.activity??job.phase;
            reuse=retainedCloud && cloudCenter==CenterX && cloudFace==FaceIndex &&
                cloudSketch==options.sketch && cloudTitle==job.title && cloudText==label &&
                cloudLoop==loop && cloudSolid==job.persistent && cloudPin==pin;
            cloudCenter=CenterX;cloudFace=FaceIndex;cloudSketch=options.sketch;
            cloudTitle=job.title;cloudText=label;cloudLoop=loop;cloudSolid=job.persistent;cloudPin=pin;
        }
        retainedCloud=job!=null;
        int start=reuse?Foot-size:0;
        surface.Clear(start,buffer.Height-start);
        return reuse;
    }
    void PaintPet(){
        bool reuse=ClearFrame();
        using(var g=Graphics.FromImage(buffer)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            Sprite(g,motion.cell);
            if(GuideVisible){DrawGuide(g);return;}
            if(!OnDesk)return;
            if(FaceIndex!=0)g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            if(!reuse)Tasks(g);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            // Empty samples on other settings pages have no quota overlay.
            if(!testing || windows.Length!=0)Quota(g);
        }
    }
    void CheckPlacement(){
        int count=0;
        var sizes=new[]{160,200,240,280,320};
        foreach(int dim in sizes){
            size=dim;LayoutPet();
            foreach(var strip in strips.Values)strip.Dispose();
            strips.Clear();
            foreach(var r in new[]{new Rectangle(0,0,1920,1020),new Rectangle(-1280,-200,1280,680),
                                  new Rectangle(1920,120,1024,600)}){
                foreach(int x in new[]{r.Left-500,r.Left+r.Width/2,r.Right+500})
                foreach(int y in new[]{r.Top-500,r.Top+(r.Height+size)/2,r.Bottom+500}){
                    var foot=Constrain(new Point(x,y),r,true);
                    Arrange(foot,r);
                    if(origin.X+CenterX!=foot.X || origin.Y+Foot!=foot.Y)throw new Exception("Anchor moved");
                    if(x<r.Left && foot.X!=r.Left+dim/2+1 || x>r.Right && foot.X!=r.Right-dim/2-1 ||
                       y<r.Top && foot.Y!=r.Top+dim+6 || y>r.Bottom && foot.Y!=r.Bottom)
                        throw new Exception("Edge padding");
                    foreach(int style in new[]{Preferences.Rings,Preferences.Bars}){
                        options.gauge=style;
                        foreach(var box in new[]{MainCloud,ProgressList,QuotaBox}){
                            Rectangle visible=box;visible.Offset(origin);
                            if(!r.Contains(visible) || !new Rectangle(Point.Empty,Size).Contains(box))
                                throw new Exception("Cut off "+visible+" in "+r+" @ "+dim);
                        }
                        expanded=false;hover=true;pointer=new Point(MainCloud.X+135,MainCloud.Y+44);
                        if(Target()!=MainIndex())throw new Exception("Main hover");
                        expanded=true;
                        for(int i=0;i<ListRows;i++){
                            pointer=new Point(ProgressList.Left+150,below?ProgressList.Top+45+i*RowHeight:
                                ProgressList.Bottom-45-i*RowHeight);
                            if(Target()!=jobs.Length-1-i)throw new Exception("Task row");
                        }
                        pointer=new Point(QuotaBox.Right-23,Foot-21);
                        if(!OverQuota || Target()!=-1)throw new Exception("Quota hit");
                        count++;
                    }
                    if(dim==240 && r.X==0 && x!=r.Width/2 && y!=((r.Height+dim)/2)){
                        options.gauge=Preferences.Rings;
                        pointer=new Point(MainCloud.Left+135,MainCloud.Top+49);
                        motion.cell=Motion.Type*4;PaintPet();
                        buffer.Save("corner-"+(below?"top":"bottom")+(x<r.Left?"-left":"-right")+".png",ImageFormat.Png);
                    }
                }
                options.snap=true;
                var nearBottom=new Point(r.Left+172,r.Bottom-12);
                if(Constrain(nearBottom,r,true).Y!=r.Bottom)throw new Exception("Bottom snap");
                options.snap=false;
                if(Constrain(nearBottom,r,true).Y!=nearBottom.Y)throw new Exception("Free positioning");
                options.snap=true;
            }
        }
        Console.WriteLine("PASS: "+count+" placements, above/below, hover order, negative monitor origin, free positioning and docking");
    }
    static void CheckMenu(Pet p){
        p.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,100,100,0));
        p.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,102,100,0));
        p.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,102,100,0));
        if(p.drag || p.pressed)throw new Exception("Click drag threshold");
        p.OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,102,100,0));
        Application.DoEvents();
        if(p.settings==null || !p.settings.Visible || p.drag)throw new Exception("Double click");
        var panel=p.settings;
        p.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,100,100,0));
        p.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,100,100,0));
        if(p.settings!=panel || !panel.Visible)throw new Exception("Pet click closed settings");
        if(p.menu.Items.Count!=3)throw new Exception("Menu");
        p.menu.Show(Cursor.Position);
        p.DismissMenuOutside(p.menu.Bounds.Location,MouseButtons.Left);
        if(!p.menu.Visible)throw new Exception("Inside click");
        p.DismissMenuOutside(new Point(p.menu.Left-2,p.menu.Top),MouseButtons.Left);
        if(p.menu.Visible)throw new Exception("Outside click");
        SettingsPanel.VerifyDismissal(p,panel);
        p.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,100,100,0));
        p.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,110,110,0));
        if(!p.drag)throw new Exception("Drag");
        p.Drop();p.opened=true;p.status="work";p.entry=false;
        for(int i=0;i<40;i++)p.TickPet();
        p.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,p.CenterX,p.Foot-125,0));
        p.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,p.CenterX-27,p.Foot-151,0));
        if(!p.drag || p.OnDesk)throw new Exception("Seated drag");
        for(int i=0;i<30;i++)p.TickPet();
        if(p.motion.cell/4!=Motion.Hover)throw new Exception("Seated hover");
        p.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,p.CenterX-50,p.Foot-133,0));
        p.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,p.CenterX-50,p.Foot-133,0));
        if(p.drag || p.Capture)throw new Exception("Mouse release");
        if(p.motion.cell/4!=Motion.ChairCatch)throw new Exception("Chair missing at button-up");
        for(int i=0;i<24;i++)p.TickPet();
        if(!p.OnDesk || p.motion.offset!=0)throw new Exception("Seated drop");
        p.locked=true;p.ResumePet();
        if(p.clock.Enabled || p.effects.Enabled || p.poll.Enabled || p.strips.Count!=0 || p.upcoming!=null)
            throw new Exception("Background work after session lock");
        p.locked=false;p.ResumePet();
        if(!p.clock.Enabled || !p.poll.Enabled)throw new Exception("Did not resume");
        p.poll.Stop();p.TickPet();
        if(p.strips.Count==0)throw new Exception("Pose missing after resume");
    }
    [STAThread]static void Main(string[] args){
        SetProcessDPIAware();
        if(args.Contains("--fonts-check")){FontSamples();return;}
        if(args.Contains("--settings-check")){SettingsPanel.Verify();return;}
        if(args.Contains("--startup")){Startup(true);return;}
        if(args.Contains("--menu-check")){
            // Match the application's normal WinForms lifetime. Keep the feed,
            // tray, startup shortcut and persisted preferences out of this test.
            Application.EnableVisualStyles();
            Exception error=null;
            using(var p=new Pet(false,true)){
                p.Shown+=(s,e)=>p.BeginInvoke((Action)(()=>{
                    try{CheckMenu(p);}
                    catch(Exception ex){error=ex;}
                    finally{p.Close();}
                }));
                Application.Run(p);
            }
            if(error!=null){Console.Error.WriteLine(error);Environment.ExitCode=1;return;}
            Console.WriteLine("PASS: settings survive outside clicks and focus loss, menu dismisses, Esc and X close, both drags, release and disposal");
            return;
        }
        if(args.Contains("--feed-check")){
            var f=new Feed(null,Preferences.Load());f.Poll();
            System.Collections.Generic.Dictionary<string,int> pins;
            Console.WriteLine("route matched active="+(f.current!=null && f.current.start!=default(DateTime) && DesktopRoute.Read(f.Folder,out pins)==f.current.id));
            Console.WriteLine("persistent tasks="+f.jobs.Count(j=>j.persistent));
            Console.WriteLine("activity labels="+f.jobs.Count(j=>!string.IsNullOrEmpty(j.activity))+" stale reply labels="+f.jobs.Count(j=>j.activity=="整理回复"));
            Console.WriteLine("titles="+f.jobs.Count(j=>!j.title.StartsWith("对话 "))+" requests="+f.jobs.Count(j=>!string.IsNullOrEmpty(j.request)));
            Console.WriteLine("desktop={0} tasks={1} phase={2} quota={3}",f.desktop,f.count,f.status,f.quota==null?"none":f.quota.plan_type);
            return;
        }
        if(args.Contains("--check")){
            using(var p=new Pet(true)){
                p.Arrange(new Point(1799,1020),new Rectangle(0,0,1920,1020));p.opened=true;p.status="执行中";long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                p.windows=new[]{new Limits.Window{window_minutes=10080,used_percent=5,resets_at=now+430000}};
                for(int row=1;row<=Motion.YawnReturn;row++){
                    int width=p.Row(row).Width;
                    bool cropped=Motion.IsIdle(row) || Motion.Resting(row);
                    if(width<=0 || width%4!=0 || width>4*p.size || !cropped && width!=4*p.size)
                        throw new InvalidDataException();
                }
                p.jobs=new[]{"整理课程笔记","检查文档","制作桌宠","检查数据"}.Select((t,i)=>new Feed.Job{title=t,activity=i==0?"刚刚 · 读取 Pet.cs":"正在修改 Monitor.cs",phase=i==0?"思考中":"执行中",request="检查桌宠的气泡样式和多任务切换效果",start=DateTime.UtcNow.AddMinutes(-20+i)}).ToArray();
                p.jobs[1].persistent=p.jobs[3].persistent=true;
                p.pointer=new Point(p.CenterX,p.MainCloud.Top+45);p.hover=true;p.details="Plus · 模拟额度";
                for(int i=0;i<100;i++)p.motion.Step("执行中",false);
                p.motion.previous=24;
                foreach(int frame in new[]{24,25,26,27,28,29,30,31}){
                    p.motion.cell=frame;p.PaintPet();
                    Console.WriteLine("alpha "+frame+" "+p.buffer.GetPixel(p.CenterX,330+Extra).A);
                }
                p.buffer.Save("check.png",ImageFormat.Png);
                p.hover=false;p.PaintPet();p.buffer.Save("main.png",ImageFormat.Png);
                p.hover=true;p.pointer=new Point(p.CenterX,p.MainCloud.Top+45);p.PaintPet();
                if(p.Target()!=3)throw new Exception("Main task");
                p.current=p.jobs[1];if(p.Target()!=1)throw new Exception("Route selection");
                p.current=new Feed.Job{title="当前对话",activity="当前对话空闲"};p.PaintPet();
                if(p.Target()!=4)throw new Exception("Idle route");
                p.current=null;
                p.pointer=new Point(p.Width/2,p.ProgressList.Top+20);
                if(p.Target()!=1)throw new Exception("List order");
                p.scroll=1;
                if(p.Target()!=0)throw new Exception("Older task");
                p.PaintPet();p.buffer.Save("older.png",ImageFormat.Png);p.scroll=0;
                p.options.gauge=Preferences.Bars;
                p.pointer=new Point(p.Width/2,p.Foot-20);
                p.windows=new Limits{primary=p.windows[0],secondary=new Limits.Window{window_minutes=300,used_percent=20,resets_at=now+6000}}.Visible(DateTime.Now);
                p.current=p.jobs[2];
                p.PaintPet();p.buffer.Save("limits.png",ImageFormat.Png);
                p.options.gauge=Preferences.Rings;p.hover=false;p.PaintPet();
                p.buffer.Save("rings.png",ImageFormat.Png);p.current=null;
                p.current=p.jobs[0];p.jobs[1].pin=1;p.jobs[3].pin=2;
                p.jobs[1].title="制作白龙娘桌宠";p.jobs[1].activity="正在思考";p.jobs[1].phase="思考中";
                if(p.MainIndex()!=1 || p.TaskPhase()!="思考中")throw new Exception("Pinned phase");
                p.PaintPet();p.buffer.Save("pin.png",ImageFormat.Png);
                p.hover=true;p.pointer=new Point(p.PinBadge.Left+15,p.PinBadge.Top+10);
                if(p.Target()!=1)throw new Exception("Pin hit");
                p.PaintPet();p.buffer.Save("pin-list.png",ImageFormat.Png);
                p.pointer=new Point(p.ProgressList.Left+123,p.ProgressList.Bottom-45);
                if(p.Target()!=3)throw new Exception("Hover overrides pin");
                p.hover=false;p.PaintPet();
                if(p.MainIndex()!=1 || p.expanded)throw new Exception("Return to pin");
                p.current=null;
                using(var edges=new Pet(true)){
                    edges.opened=true;edges.jobs=p.jobs;edges.windows=p.windows;edges.CheckPlacement();
                }
                p.jobs[1].pin=p.jobs[3].pin=0;
                p.hover=false;
                p.jobs=p.jobs.Take(2).ToArray();p.PaintPet();p.hover=true;p.pointer=new Point(p.CenterX,p.MainCloud.Top+45);p.PaintPet();p.buffer.Save("two.png",ImageFormat.Png);p.hover=false;
                p.jobs=p.jobs.Take(1).ToArray();p.PaintPet();p.buffer.Save("one.png",ImageFormat.Png);
                p.jobs=new Feed.Job[0];p.status="";
                p.motion.cell=46;p.PaintPet();p.buffer.Save("chin.png",ImageFormat.Png);
                p.opened=false;p.motion.cell=4;p.PaintPet();p.buffer.Save("sit.png",ImageFormat.Png);
                p.motion.cell=20;p.motion.lift=0;p.PaintPet();
                p.buffer.Save("stand.png",ImageFormat.Png);
                p.motion.cell=Motion.Stand*4+3;p.PaintPet();
                p.buffer.Save("idle.png",ImageFormat.Png);
                p.motion.cell=110;p.motion.lift=0;p.PaintPet();
                using(var icon=Smile(64))icon.Save("smile.png",ImageFormat.Png);
                p.buffer.Save("climb.png",ImageFormat.Png);
                foreach(int dim in new[]{160,320}){
                    foreach(var strip in p.strips.Values)strip.Dispose();
                    p.strips.Clear();p.size=dim;p.LayoutPet();p.Arrange(new Point(1920-dim/2-1,1020),new Rectangle(0,0,1920,1020));
                    p.opened=true;p.motion.cell=24;p.motion.lift=0;p.hover=true;
                    p.pointer=new Point(p.CenterX,p.MainCloud.Top+45);
                    p.jobs=new[]{new Feed.Job{phase="执行中",start=DateTime.UtcNow}};
                    p.jobs[0].title="这是一个模拟的很长的多任务对话标题";
                    p.jobs[0].request="测试悬停时长对话的文字换行效果，确保它不会溢出思考气泡和额度显示区域，也不会挡住龙角。";
                    p.PaintPet();p.buffer.Save("scale"+dim+".png",ImageFormat.Png);
                }
            }
            return;
        }
        bool first;
        using(var mutex=new System.Threading.Mutex(true,instanceName,out first)){
            if(!first)return;
            Application.EnableVisualStyles();Application.Run(new Pet());
        }
    }
}
