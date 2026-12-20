using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class Limits {
    public class Window {
        public double? used_percent {get;set;}
        public int window_minutes {get;set;}
        public long? resets_at {get;set;}
        // Older rollouts and newer app-server events use different field names.
        public double? usedPercent {set{used_percent=value;}}
        public int windowDurationMins {set{window_minutes=value;}}
        public long? resetsAt {set{resets_at=value;}}
        public DateTime Reset {get{return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(resets_at.Value).ToLocalTime();}}
        public bool Active(DateTime now){
            return window_minutes>0 && used_percent>=0 && used_percent<=100 &&
                resets_at>0 && resets_at<253402300800L && Reset>now;
        }
        public string Label {get{return window_minutes==10080?"周":window_minutes%60==0?window_minutes/60+"h":window_minutes+"m";}}
        public int Left {get{return Math.Max(0,Math.Min(100,(int)Math.Round(100-used_percent.Value)));}}
    }
    public string plan_type {get;set;}
    public string limit_id {get;set;}
    public string limit_name {get;set;}
    public string planType {set{plan_type=value;}}
    public string limitId {set{limit_id=value;}}
    public string limitName {set{limit_name=value;}}
    public Window primary {get;set;}
    public Window secondary {get;set;}
    public Window[] Visible(DateTime now){
        return new[]{primary,secondary}.Where(w=>w!=null && w.Active(now))
            .GroupBy(w=>w.window_minutes).OrderBy(g=>g.Key).Select(g=>g.First()).ToArray();
    }
    public Window[] ForDisplay(DateTime now,bool five){
        bool allowFive=five && string.Equals(plan_type,"plus",StringComparison.OrdinalIgnoreCase);
        return Visible(now).Where(w=>w.window_minutes!=300 || allowFive).ToArray();
    }
    public class Payload {
        public Limits rate_limits {get;set;}
        public Limits rateLimits {set{rate_limits=value;}}
        public Dictionary<string,Limits> rateLimitsByLimitId {get;set;}
        public Dictionary<string,Limits> rate_limits_by_limit_id {set{rateLimitsByLimitId=value;}}
    }
    public class Record {public Payload payload {get;set;}}
    public static Limits Decode(string line){
        var record=new JavaScriptSerializer().Deserialize<Record>(line);
        var p=record==null?null:record.payload;
        if(p==null)return null;
        Limits q;
        if(p.rateLimitsByLimitId==null || !p.rateLimitsByLimitId.TryGetValue("codex",out q))q=p.rate_limits;
        if(q==null || (q.primary==null && q.secondary==null))return null;
        if(q.limit_id=="codex")return q;
        if(!string.IsNullOrEmpty(q.limit_id) || !string.IsNullOrEmpty(q.limit_name))return null;
        // Legacy unlabelled Codex snapshots only qualify for known usage windows.
        return new[]{q.primary,q.secondary}.Any(w=>w!=null && (w.window_minutes==300 || w.window_minutes==10080))?q:null;
    }
}
// Read only the selected route and per-thread status signals.
static class DesktopRoute {
    const string Library="winsqlite3.dll";
    [DllImport(Library)]static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Library,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int bytes,out IntPtr stmt,IntPtr tail);
    [DllImport(Library)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Library)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int column);
    [DllImport(Library)]static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Library)]static extern int sqlite3_close(IntPtr db);
    static string Scalar(string folder,string database,string sql){
        var file=Path.GetFullPath(Path.Combine(folder,"..",database));
        if(!File.Exists(file))return null;
        IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        try{
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)!=0)return null;
            if(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero)!=0 || sqlite3_step(stmt)!=100)return null;
            return Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0));
        }catch(DllNotFoundException){return null;}catch(EntryPointNotFoundException){return null;}
        finally{
            if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
    }
    public static string Read(string folder,out Dictionary<string,int> pinned){
        // Read both preferences in the same snapshot. Empty order means unpinned,
        // even if the legacy list still contains the previous selection.
        string state=Scalar(folder,".codex-global-state.sqlite",
            @"SELECT COALESCE(MAX(CASE WHEN key='desktop-last-route-v1' THEN value END),'')
              || char(30) || COALESCE(MAX(CASE WHEN key='app-server-pinned-thread-order-v1' THEN value END),
                                     MAX(CASE WHEN key='pinned-thread-ids' THEN value END),'[]')
              FROM settings WHERE key IN ('desktop-last-route-v1','app-server-pinned-thread-order-v1','pinned-thread-ids')")??"";
        string[] parts=state.Split((char)30);
        pinned=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        if(parts.Length==2){
            try{
                var order=new JavaScriptSerializer().Deserialize<string[]>(parts[1]);
                if(order!=null)foreach(string id in order){
                    Guid thread;
                    if(Guid.TryParseExact(id,"D",out thread) && !pinned.ContainsKey(id))pinned.Add(id,pinned.Count+1);
                }
            }catch(ArgumentException){}catch(InvalidOperationException){}
        }
        var match=Regex.Match(parts[0],@"""route""\s*:\s*""/local/([a-fA-F0-9-]{36})");
        return match.Success?match.Groups[1].Value:null;
    }
    sealed class ReceiptState {
        public Dictionary<string,Dictionary<string,string[]>> unreadByIdentity {get;set;}
    }
    public static HashSet<string> LocalUnread(string json){
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(string.IsNullOrEmpty(json))return ids;
        try{
            var state=new JavaScriptSerializer().Deserialize<ReceiptState>(json);
            if(state==null || state.unreadByIdentity==null)return ids;
            foreach(var hosts in state.unreadByIdentity.Values){
                if(hosts==null)continue;
                foreach(var pair in hosts){
                    if(pair.Value==null || !(pair.Key=="local" || pair.Key.StartsWith("local:",StringComparison.Ordinal)))continue;
                    foreach(string id in pair.Value){
                        Guid thread;
                        if(Guid.TryParseExact(id,"D",out thread))ids.Add(id);
                    }
                }
            }
        }catch(ArgumentException){}catch(InvalidOperationException){}
        return ids;
    }
    public static string Receipts(string folder){
        return Scalar(folder,".codex-global-state.sqlite",
            "SELECT value FROM settings WHERE key='electron-thread-read-state-v1' LIMIT 1");
    }
    public static string NetworkLabel(string message){
        if(string.IsNullOrEmpty(message))return null;
        bool timeout=Regex.IsMatch(message,@"(?i)timed out|time[ _-]?out|ETIMEDOUT|连接超时|请求超时|网络超时");
        if(!timeout && !Regex.IsMatch(message,@"(?i)stream disconnected|connection reset|connection closed|网络连接中断"))return null;
        string label=timeout?"网络连接超时":"网络连接中断";
        var retry=Regex.Match(message,@"(?i)(?:retrying|reconnecting|重试)[^\d]{0,30}(\d{1,2})/(\d{1,2})");
        if(retry.Success)return (timeout?"网络超时":"连接中断")+" · 重试 "+retry.Groups[1].Value+"/"+retry.Groups[2].Value;
        return Regex.IsMatch(message,@"(?i)retrying|reconnecting|正在重试")?label+" · 重试中":label;
    }
    public static string Signal(string folder,string id,DateTime since,DateTime now){
        Guid thread;
        if(!Guid.TryParseExact(id,"D",out thread))return null;
        long ticks=since.ToUniversalTime().Ticks-621355968000000000L;
        long seconds=(now.Ticks-621355968000000000L)/10000000;
        // The live stream announces a reasoning item before its rollout entry is
        // committed. Only return a label and the event time, never its contents.
        string sql=@"SELECT CASE
            WHEN target LIKE 'codex_core::compact%' THEN 'compact'
            WHEN target='codex_core::stream_events_utils' THEN CASE
                WHEN instr(feedback_log_body,'handle_output_item_done')>0 THEN 'done'
                WHEN instr(feedback_log_body,'item_type=""reasoning""')>0 THEN
                    CASE WHEN "+seconds+@"-ts>=18 THEN 'deep' ELSE 'thinking' END
                WHEN instr(feedback_log_body,'item_type=""message""')>0 THEN 'writing'
                WHEN instr(feedback_log_body,'tool_call')>0 OR instr(feedback_log_body,'function_call')>0 THEN 'tool' END
            ELSE substr(feedback_log_body,1,1600) END FROM logs WHERE thread_id='"+thread.ToString("D")+
            "' AND ts>="+ticks/10000000+" AND (ts>"+ticks/10000000+" OR ts_nanos>"+(ticks%10000000)*100+
            @") AND ((level IN ('WARN','ERROR') AND target IN ('codex_core::responses_retry','codex_core::client'))
              OR target IN ('codex_core::compact_remote_v2::attempt','codex_core::compact_remote::attempt')
              OR (target='codex_core::stream_events_utils' AND
                  (instr(feedback_log_body,'item_type=')>0 OR instr(feedback_log_body,'handle_output_item_done')>0)))
              ORDER BY ts DESC,ts_nanos DESC LIMIT 1";
        var value=Scalar(folder,"logs_2.sqlite",sql);
        if(value=="thinking")return "正在思考";
        if(value=="deep")return "雷霆大思考";
        if(value=="compact")return "正在压缩上下文";
        if(value=="writing")return "正在撰写消息";
        if(value=="tool")return "准备调用工具";
        return NetworkLabel(value);
    }
}
// ChatGPT desktop emits a paired "forward show"/"show" event for a Dot
// notification. Read only new local log tails and retain no message contents.
sealed class DotSignal {
    readonly string root;
    readonly Dictionary<string,long> offsets=new Dictionary<string,long>();
    readonly Queue<int> recent=new Queue<int>();
    readonly byte[] chunk=new byte[65536];
    bool primed;
    DateTime previous;
    public DotSignal(string path=null){
        root=path??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages","OpenAI.Codex_2p2nqsd0c76g0","LocalCache","Local","Codex","Logs");
    }
    public void Pause(){
        if(!primed)return;
        primed=false;offsets.Clear();recent.Clear();previous=default(DateTime);
    }
    bool Receive(string header,DateTime now){
        const string key="notificationId=orbit-message-";
        int at=header.IndexOf(key,StringComparison.Ordinal);
        if(at>=0 && header.Contains("[desktop-notifications]") && header.Contains("kind=agent-message ")){
            int stop=header.IndexOfAny(new[]{' ','\r','\t'},at);
            int hash=header.Substring(at,(stop<0?header.Length:stop)-at).GetHashCode();
            if(recent.Contains(hash))return false;
            recent.Enqueue(hash);
            if(recent.Count>32)recent.Dequeue();
        }else if(!header.Contains("event=orbit.messaging.stage ") || !header.Contains("roomKind=dot ") ||
                 !header.Contains("stage=client.first_response ") || !header.Contains("outcome=success "))return false;
        if((now-previous).TotalSeconds<2)return false;
        previous=now;return true;
    }
    public bool Poll(DateTime utc){
        bool signal=false;
        try{
            foreach(var day in new[]{utc.Date,utc.ToLocalTime().Date}.Distinct()){
                string dir=Path.Combine(root,day.ToString("yyyy/MM/dd",System.Globalization.CultureInfo.InvariantCulture));
                if(!Directory.Exists(dir))continue;
                foreach(var file in new DirectoryInfo(dir).EnumerateFiles("codex-desktop-*-t0-*.log")){
                    if((utc-file.LastWriteTimeUtc).TotalMinutes>3)continue;
                    long pos;
                    if(!offsets.TryGetValue(file.FullName,out pos) && !primed)pos=file.Length;
                    if(pos>file.Length)pos=0;
                    if(pos!=file.Length){
                        using(var f=file.Open(FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                            f.Position=Math.Max(pos,f.Length-chunk.Length);
                            long begin=f.Position;
                            int size=f.Read(chunk,0,chunk.Length),start=0;
                            for(int i=0;i<size;i++){
                                if(chunk[i]!=10)continue;
                                string line=Encoding.UTF8.GetString(chunk,start,Math.Min(1600,i-start));
                                if(line.Length>=24 && (line.Contains("notificationId=orbit-message-") || line.Contains("stage=client.first_response"))){
                                    DateTime stamp;
                                    if(DateTime.TryParse(line.Substring(0,24),out stamp) && Math.Abs((utc-stamp.ToUniversalTime()).TotalSeconds)<30)
                                        signal|=Receive(line.TrimEnd('\r')+" ",utc);
                                }
                                start=i+1;pos=begin+start;
                            }
                            if(size==chunk.Length && start==0)pos=begin+size;
                        }
                    }
                    offsets[file.FullName]=pos;
                }
            }
            primed=true;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return signal;
    }
}
class Feed {
    class Session {
        public long offset;
        public DateTime stamp, start;
        public string phase="",action="",call="";
        public DateTime changed;
        public bool active,skip,persistent,completed;
        public string id,title,request="";
        public DateTime message;
    }
    public class Job {
        public string id,title,phase,request,activity;
        public bool persistent;
        public int pin;
        public DateTime start;
    }
    public Job[] jobs=new Job[0];
    public Job current;
    public bool notify,finished;
    public int unread;
    string lastReceipts;
    HashSet<string> unreadIds=new HashSet<string>();
    public static Job Primary(Job[] running,Job route,Preferences options){
        if(running.Length==0)return null;
        if(options.preferPinned){
            Job first=null;
            foreach(Job job in running)
                if(job.pin>0 && (first==null || job.pin<first.pin))first=job;
            if(first!=null)return first;
        }
        return options.follow && route!=null?route:running[running.Length-1];
    }
    public Job SelectJob(string id){
        if(jobs.Length==0)return null;
        if(id==null)return jobs[jobs.Length-1];
        var active=jobs.FirstOrDefault(j=>string.Equals(j.id,id,StringComparison.OrdinalIgnoreCase));
        if(active!=null)return active;
        string title;
        titles.TryGetValue(id,out title);
        return new Job{id=id,title=title??"当前对话",activity="当前对话空闲",phase=""};
    }
    readonly Dictionary<string,string> titles=new Dictionary<string,string>();
    long indexSize=-1;
    void Titles(){
        var index=new FileInfo(Path.Combine(root,"..","session_index.jsonl"));
        if(!index.Exists || index.Length==indexSize)return;
        var json=new JavaScriptSerializer();
        using(var f=index.Open(FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var reader=new StreamReader(f)){
            string line;
            while((line=reader.ReadLine())!=null){
                try{
                    var item=json.Deserialize<Dictionary<string,string>>(line);
                    if(item!=null && item.ContainsKey("id") && item.ContainsKey("thread_name"))titles[item["id"]]=item["thread_name"];
                }catch(ArgumentException){}catch(InvalidOperationException){}
            }
        }
        indexSize=index.Length;
    }
    static string ShortRequest(string line){
        var match=Regex.Match(line,@"""type"":""input_text"",""text"":""((?:[^""\\]|\\.)*)");
        if(!match.Success)return "";
        string text=match.Groups[1].Value;
        if(text.Contains("# My request:"))text=text.Substring(text.LastIndexOf("# My request:")+13);
        text=Regex.Replace(text,@"\\[nrt]|[\r\n\t]+"," ").Trim();
        if(text.StartsWith("<") || text.StartsWith("#") || text.StartsWith("[") ||
            Regex.IsMatch(text,@"(?i)token|password|secret|密码|密钥|sk-|[a-z0-9_-]{24,}"))return "";
        return text.Length>52?text.Substring(0,51)+"…":text;

    }
    readonly Dictionary<string,Session> files=new Dictionary<string,Session>(StringComparer.OrdinalIgnoreCase);
    // Notifications are hints. Only the polling worker reads sessions or changes
    // the index. Reconcile after directory changes, overflow and missed writes.
    readonly HashSet<string> changedFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    FileSystemWatcher watcher;
    DateTime nextScan;
    bool rescan;
    volatile bool watchFailed;
    public void StopWatching(){
        if(watcher!=null){watcher.Dispose();watcher=null;}
        lock(changedFiles){changedFiles.Clear();rescan=true;}
    }
    void Watch(){
        if(watchFailed){StopWatching();watchFailed=false;}
        if(watcher!=null)return;
        try{
            watcher=new FileSystemWatcher(root){
                IncludeSubdirectories=true,
                NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.FileName|NotifyFilters.DirectoryName
            };
            watcher.Changed+=(s,e)=>{
                if(!e.FullPath.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase))return;
                lock(changedFiles){
                    if(changedFiles.Count>=512)rescan=true;
                    else changedFiles.Add(e.FullPath);
                }
            };
            watcher.Created+=(s,e)=>{lock(changedFiles)rescan=true;};
            watcher.Deleted+=(s,e)=>{lock(changedFiles)rescan=true;};
            watcher.Renamed+=(s,e)=>{lock(changedFiles)rescan=true;};
            watcher.Error+=(s,e)=>{watchFailed=true;lock(changedFiles)rescan=true;};
            watcher.EnableRaisingEvents=true;
        }catch(Exception e){
            StopWatching();
            if(!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                 e is System.ComponentModel.Win32Exception))throw;
        }
    }
    void UpdateFiles(DateTime now,bool incremental){
        if(incremental)Watch();
        else if(watcher!=null)StopWatching();
        bool full;
        string[] pending;
        lock(changedFiles){
            full=watcher==null || rescan || now>=nextScan;
            pending=full?null:changedFiles.ToArray();
            changedFiles.Clear();rescan=false;
        }
        if(!full){
            // Check active files even if a writer is still holding them open.
            var targets=new HashSet<string>(pending,files.Comparer);
            foreach(var file in files)
                if(file.Value.active && (now-file.Value.stamp).TotalHours<6)targets.Add(file.Key);
            foreach(var path in targets){
                Session s;
                if(!files.TryGetValue(path,out s)){
                    if(Path.GetFileName(path).StartsWith("rollout-",StringComparison.OrdinalIgnoreCase))full=true;
                    continue;
                }
                var info=new FileInfo(path);
                if(!info.Exists){full=true;break;}
                ReadChanges(info,s);
            }
            if(!full)return;
        }
        nextScan=DateTime.MinValue;
        var removed=new HashSet<string>(files.Keys,files.Comparer);
        foreach(var file in new DirectoryInfo(root).EnumerateFiles("rollout-*.jsonl",SearchOption.AllDirectories)){
            removed.Remove(file.FullName);
            Session s;
            files.TryGetValue(file.FullName,out s);
            ReadChanges(file,s);
        }
        foreach(var path in removed)files.Remove(path);
        nextScan=now.AddSeconds(45);
    }
    void ReadChanges(FileInfo f,Session s){
        if(s==null || s.offset>f.Length){
            if(f.Name.Length<42)return;
            files[f.FullName]=s=new Session{id=f.Name.Substring(f.Name.Length-42,36)};
        }
        if(!s.skip && s.offset!=f.Length){
            try{Read(f,s);}
            catch(IOException){lock(changedFiles)changedFiles.Add(f.FullName);}
        }
    }
    readonly string root,defaultFolder;
    DotSignal dots;
    readonly Func<bool> detect;
    readonly bool followLocal,paused;
    public string Folder {get{return root;}}
    public readonly string Source;
    public string Host="", Connection="正在检测";
    public enum Problem { None, Window, Missing, Empty, Format, Permission, Retry, Paused }
    public Problem Issue {get;private set;}
    public string SuggestedFolder {get;private set;}
    public bool NeedsFolder {get{return Issue==Problem.Missing || Issue==Problem.Permission ||
        Issue==Problem.Empty || Issue==Problem.Format;}}
    void Report(Problem problem,string message){
        Issue=problem;Connection=message;
        // Check only the directory's existence. Never inspect another profile's
        // records until the user explicitly selects the suggested location.
        SuggestedFolder=(problem==Problem.Missing || problem==Problem.Permission) && Source=="CODEX_HOME" &&
            !string.Equals(root,defaultFolder,StringComparison.OrdinalIgnoreCase) &&
            Directory.Exists(defaultFolder)?defaultFolder:null;
        if(SuggestedFolder!=null){
            open=false;quota=null;StopWatching();dots.Pause();
        }
    }
    public void Answer(Preferences options,bool allow){
        if(SuggestedFolder==null)return;
        if(allow)options.SelectFolder(SuggestedFolder);
        else options.connectionPaused=true;
    }
    public bool desktop;
    public static string Sessions(string value,bool manual){
        if(string.IsNullOrWhiteSpace(value))return null;
        try{
            var dir=Environment.ExpandEnvironmentVariables(value.Trim().Trim('"')).Replace('/','\\');
            if(dir.StartsWith("~\\",StringComparison.Ordinal))
                dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),dir.Substring(2));
            if(!Regex.IsMatch(dir,@"^[a-zA-Z]:\\") || dir.Substring(2).IndexOfAny(new[]{'*','?',':','"'})>=0)return null;
            dir=Path.GetFullPath(dir).TrimEnd('\\');
            string child=dir+@"\sessions";
            if(!Preferences.LocalDrive(child))return null;
            if(string.Equals(Path.GetFileName(dir),"sessions",StringComparison.OrdinalIgnoreCase)){
                // A real CODEX_HOME can itself be named sessions.
                return !manual && Directory.Exists(child)?child:dir;
            }
            if(manual && !Directory.Exists(child)){
                string nested=dir+@"\.codex\sessions";
                if(Directory.Exists(nested))return nested;
            }
            return child;
        }catch(ArgumentException){}catch(NotSupportedException){}catch(IOException){}
        return null;
    }
    public static bool ValidateImportedFolder(Preferences candidate){
        if(string.IsNullOrEmpty(candidate.codexFolder) || candidate.connectionPaused)return true;
        string dir=Sessions(candidate.codexFolder,true);
        if(dir!=null && Directory.Exists(dir)){candidate.codexFolder=dir;return true;}
        candidate.codexFolder="";
        return false;
    }
    public Feed(string folder=null):this(folder,null){}
    public Feed(string folder,Preferences options,Func<bool> detector=null)
        :this(folder,options,detector,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex")){}
    internal Feed(string folder,Preferences options,Func<bool> detector,string defaultHome){
        defaultFolder=Sessions(defaultHome,false);
        detect=detector??Desktop;
        followLocal=options!=null && options.followLocal;
        paused=folder==null && options!=null && options.connectionPaused;
        string manual=options==null?null:options.codexFolder;
        string env=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(paused){
            Source="已暂停";Report(Problem.Paused,"罢工中，未读取任务");
        }else if(folder!=null){
            root=folder;Source="测试目录";desktop=open=true;nextDesktop=DateTime.MaxValue;
        }else if(!string.IsNullOrWhiteSpace(manual)){
            Source="手动选择";root=Sessions(manual,true);
        }else if(!string.IsNullOrWhiteSpace(env)){
            Source="CODEX_HOME";root=Sessions(env,false);
        }else{
            Source="默认目录";root=defaultFolder;
        }
        dots=new DotSignal(folder==null?null:Path.Combine(root,"DotTestLogs"));
    }
    readonly byte[] buf=new byte[65536],head=new byte[4096];
    DateTime quotaTime, lastScan, end, nextDesktop;
    string result;
    public Limits quota;
    public bool open;
    public int count;
    public string status="";
    public DateTime started;
    public string Updated {get{return quotaTime.ToLocalTime().ToString("MM/dd HH:mm");}}
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    IntPtr hostWindow;
    int hostPid;
    // Packaged apps have a versioned install folder, but a stable data folder.
    public static string PackageLogs(string executable){
        var parent=Directory.GetParent(executable);
        for(int i=0;parent!=null && i<4;i++,parent=parent.Parent){
            var match=Regex.Match(parent.Name,@"^(OpenAI\.(?:Codex|ChatGPT))_[\d.]+_\w+?__([a-z0-9]+)$",RegexOptions.IgnoreCase);
            if(match.Success)return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Packages",match.Groups[1].Value+"_"+match.Groups[2].Value,"LocalCache","Local","Codex","Logs");
        }
        return null;
    }
    internal static bool HostImage(string name,string path){
        return !string.IsNullOrEmpty(path) &&
            path.IndexOf(@"\resources\",StringComparison.OrdinalIgnoreCase)<0 &&
            (name=="Codex" || (name=="ChatGPT" && PackageLogs(path)!=null));
    }
    bool Desktop(){
        int owner;
        bool cached=hostWindow!=IntPtr.Zero && IsWindowVisible(hostWindow) &&
            GetWindowThreadProcessId(hostWindow,out owner)!=0 && owner==hostPid;
        // The combined Windows app can be named ChatGPT. Prefer a dedicated
        // Codex window if opened later, without losing the combined host.
        foreach(string name in new[]{"Codex","ChatGPT"}){
            if(cached && Host==name)return true;
            bool found=false;
            foreach(var p in Process.GetProcessesByName(name))using(p){
                try{
                    if(found || p.MainWindowHandle==IntPtr.Zero || !IsWindowVisible(p.MainWindowHandle))continue;
                    var path=p.MainModule.FileName;
                    if(HostImage(name,path)){
                        var logs=PackageLogs(path);
                        if(logs==null){
                            var local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Codex","Logs");
                            if(Directory.Exists(local))logs=local;
                        }
                        if(hostPid!=p.Id)dots=new DotSignal(logs);
                        Host=name;
                        hostPid=p.Id;hostWindow=p.MainWindowHandle;found=true;
                    }
                }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
            }
            if(found)return true;
        }
        hostWindow=IntPtr.Zero;Host="";
        return false;
    }
    // Only show an allowlisted action and, when safe, a short basename.
    static string Describe(string header){
        var name=Regex.Match(header,@"""name"":""([^""]+)""").Groups[1].Value;
        string h=header.ToLowerInvariant();
        if(name=="request_user_input" || h.Contains("tools.request_user_input"))return "等待回复";
        if(name=="wait" || name=="wait_agent" || h.Contains("tools.write_stdin"))return "等待工具返回";
        if(name.Contains("imagegen") || h.Contains("tools.image_gen__"))return "生成图片";
        if(name.Contains("web.run") || h.Contains("tools.web__run"))return "搜索网页";
        if(name.Contains("view_image") || h.Contains("tools.view_image"))return "查看图片";
        if(name.Contains("cua_repl") || h.Contains("cua."))return "操作桌面";
        if(name.Contains("notion") || h.Contains("tools.mcp__codex_apps__notion"))return "处理 Notion 页面";
        if(h.Contains("apply_patch") || h.Contains("write_text(") || h.Contains("set-content") || h.Contains("writefile("))
            return FileAction("修改",header);
        if(Regex.IsMatch(h,@"\b(pytest|tests\.exe|vitest|jest|unittest|cargo test|npm (run )?test|dotnet test)\b"))return "运行测试";
        if(Regex.IsMatch(h,@"\b(build\.ps1|csc\.exe|npm run build|dotnet build|cargo build)\b"))return "编译项目";
        if(h.Contains("compress-archive"))return "打包文件";
        if(h.Contains("git diff") || h.Contains("git status"))return "检查代码改动";
        if(h.Contains("select-string") || h.Contains("rg "))return "搜索文件内容";
        if(h.Contains("get-content") || h.Contains("read_text(") || h.Contains("readfile(") || h.Contains("cat "))return FileAction("读取",header);
        if(h.Contains("get-childitem") || h.Contains("readdir"))return "查看目录";
        if(h.Contains("get-process"))return "检查进程";
        if(h.Contains("exec_command") || name=="shell" || name=="shell_command")return "执行命令";
        return "调用工具";
    }
    static string FileAction(string verb,string header){
        var file=Regex.Match(header,@"(?i)(?<![\w.-])[\w-][\w.-]{0,34}\.(?:cs|js|ts|tsx|jsx|py|ps1|html|css|md|docx|xlsx|pptx|pdf|cpp|rs|go|java|vue|csv|json|txt)\b");
        if(!file.Success || Regex.IsMatch(file.Value,@"(?i)secret|pass|credential|token|auth|key|[\da-z]{18}"))return verb+"文件";
        return verb+" "+file.Value;
    }
    Job Snapshot(Session s,DateTime now){
        var j=new Job{id=s.id,start=s.start,phase=s.phase,request=s.request,persistent=s.persistent,
            title=string.IsNullOrWhiteSpace(s.title)?"对话 "+s.start.ToLocalTime().ToString("HH:mm"):s.title};
        if(s.phase!="等待授权" && s.phase!="等待回复")
            j.activity=DesktopRoute.Signal(root,s.id,s.changed,now);
        if(j.activity=="正在思考" || j.activity=="雷霆大思考")j.phase="思考中";
        if(j.activity==null)j.activity=Activity(s,now);
        return j;
    }
    static string Activity(Session s,DateTime now){
        var age=(now-s.changed).TotalSeconds;
        if(s.phase=="思考中")return age>=18?"雷霆大思考":"正在思考";
        if(s.phase=="执行中")return "正在"+s.action;
        if(s.phase=="检查结果" && s.action!="")return (age<8?"刚刚 · ":"已返回 · ")+s.action;
        return s.phase;
    }
    // A mode toggle can follow another content item. On subsequent turns
    // the desktop can send only its per-turn persistence directive. Require
    // both the instruction and the dated deadline in that same host item.
    static bool? PersistentMode(string header){
        const string text="\"type\":\"input_text\",\"text\":\"";
        const string toggle=text+"<persistent_mode>";
        int at=header.LastIndexOf(toggle,StringComparison.Ordinal);
        if(at>=0){
            int start=at+toggle.Length;
            string flag=header.Substring(start,Math.Min(360,header.Length-start));
            int end=flag.IndexOf('<');
            if(end>=0)flag=flag.Substring(0,end);
            if(flag.Contains("no longer apply"))return false;
            if(flag.Contains("in persistent mode"))return true;
        }
        const string directive=text+"<developer_instructions>";
        at=header.LastIndexOf(directive,StringComparison.Ordinal);
        if(at<0)return null;
        string body=header.Substring(at+directive.Length);
        int next=body.IndexOf("\"}",StringComparison.Ordinal);
        if(next>=0)body=body.Substring(0,next);
        if(body.IndexOf("Be extremely persistent.",StringComparison.Ordinal)<0)return null;
        if(Regex.IsMatch(body,@"The task deadline is 20\d\d-\d\d-\d\d \d\d:\d\d:\d\d UTC\."))
            return true;
        return null;
    }
    // Strip formatting only outside strings. Work on a bounded prefix even for tool output.
    static string Compact(string text){
        bool quoted=false;
        StringBuilder result=null;
        for(int i=0;i<text.Length;i++){
            char ch=text[i];
            if(!quoted && (ch=='\ufeff' || char.IsWhiteSpace(ch))){
                if(result==null)result=new StringBuilder(text.Length).Append(text,0,i);
                continue;
            }
            if(result!=null)result.Append(ch);
            if(ch=='"')quoted=!quoted;
            else if(quoted && ch=='\\' && i+1<text.Length){
                i++;if(result!=null)result.Append(text[i]);
            }
        }
        return result==null?text:result.ToString();
    }
    // Newer rollouts insert a numeric ordinal after the timestamp. Match both
    // headers before the bounded JSON fallback, even when the body exceeds 4 KiB.
    static readonly Regex standard=new Regex(@"^\{""timestamp"":""([^""]+)"",(?:""ordinal"":[0-9]+,)?""type"":""([a-z_]+)"",""payload"":\{""type"":""([a-z_]+)""");
    class Header {
        public string timestamp {get;set;}
        public string type {get;set;}
        public EventData payload {get;set;}
    }
    class EventData {public string type {get;set;}}
    bool HeaderFields(int size,long length,out string line,out string type,out DateTime t){
        t=default(DateTime);type=null;
        line=Encoding.UTF8.GetString(head,0,Math.Min(220,size));
        var match=standard.Match(line);
        string timestamp;
        if(match.Success){
            timestamp=match.Groups[1].Value;type=match.Groups[3].Value;
            if(type=="message")line=Compact(Encoding.UTF8.GetString(head,0,size));
        }else{
            line=Compact(Encoding.UTF8.GetString(head,0,size));
            match=standard.Match(line);
            if(match.Success){
                timestamp=match.Groups[1].Value;type=match.Groups[3].Value;
            }else{
                // A reordered record must be complete. Never take a nested item for the event.
                if(length>size || !line.StartsWith("{") || !line.Contains("\"payload\":"))return false;
                try{
                    var h=new JavaScriptSerializer().Deserialize<Header>(line);
                    if(h==null || h.payload==null)return false;
                    type=h.type=="compacted"?h.type:h.payload.type;
                    timestamp=h.timestamp;
                }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}
            }
        }
        return !string.IsNullOrEmpty(type) && DateTime.TryParse(timestamp,System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out t);
    }
    // Scan backwards for the latest lifecycle entry, keeping only short headers.
    void Read(FileInfo info,Session s){
        using(var f=info.Open(FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            long pos=f.Length, floor=s.offset>pos?0:s.offset;
            if(pos==floor)return;
            if(floor==0){
                int n0=f.Read(buf,0,(int)Math.Min(2048,pos));
                if(Compact(Encoding.UTF8.GetString(buf,0,n0)).Contains("\"source\":{\"subagent\"")){
                    s.skip=true;return;
                }
            }
            long committed=floor,lineEnd=pos;
            bool lifecycle=false,usage=false;
            bool? persistent=null;
            string phase=null,action=null,call=null;
            DateTime changed=default(DateTime);
            // The worker reads one rollout at a time. Only the filled prefix is examined.
            int carry=0;
            while(pos>floor && !(lifecycle && usage)){
                int n=(int)Math.Min(buf.Length,pos-floor);
                f.Position=pos-=n;
                if(f.Read(buf,0,n)!=n)return;
                int edge=n;
                for(int i=n-1;i>=-1;i--){
                    if(i>=0 && buf[i]!=10)continue;
                    int len=Math.Min(edge-i-1,head.Length);
                    int keep=Math.Min(carry,head.Length-len);
                    if(keep>0)Buffer.BlockCopy(head,0,head,len,keep);
                    Buffer.BlockCopy(buf,i+1,head,0,len);
                    carry=len+keep;edge=i;
                    if(i<0 && pos>floor)break;
                    long lineStart=pos+i+1,length=lineEnd-lineStart;
                    lineEnd=lineStart-1;
                    if(committed==floor){committed=lineStart;carry=0;continue;}
                    int size=carry;carry=0;
                    string line,type;
                    DateTime t;
                    if(size<40 || !HeaderFields(size,length,out line,out type,out t))continue;
                    if(t>s.stamp)s.stamp=t;
                    if(floor==0 && (DateTime.UtcNow-t).TotalHours>6 && usage && !unreadIds.Contains(s.id))lifecycle=true;
                    // Only a host mode marker belonging to this turn can set the badge.
                    // We scan backwards, so the first explicit change is the newest one.
                    if(!lifecycle && !persistent.HasValue && type=="message" &&
                        line.Contains("\"type\":\"response_item\"") && line.Contains("\"role\":\"developer\"")){
                        persistent=PersistentMode(Compact(Encoding.UTF8.GetString(head,0,size)));
                    }
                    if(type=="message" && line.Contains("\"role\":\"user\"") && t>s.message && !lifecycle){
                        s.message=t;
                        s.request=ShortRequest(Compact(Encoding.UTF8.GetString(head,0,size)));
                        if(lastScan!=default(DateTime) && (floor!=0 || t>=lastScan.AddSeconds(-2)))notify=true;
                        if(phase==null){phase="处理新消息";changed=t;}
                    }
                    if(type=="token_count" && !usage){
                        if(t<=quotaTime)usage=true;
                        else if(length<=65536){
                            try{
                                byte[] record=head;
                                if(length>size){
                                    // A multi-limit update can exceed the ordinary 4 KiB header.
                                    record=new byte[(int)length];f.Position=lineStart;
                                    if(f.Read(record,0,record.Length)!=record.Length)continue;
                                }
                                var q=Limits.Decode(Encoding.UTF8.GetString(record,0,(int)length).TrimStart('\ufeff'));
                                if(q!=null){
                                    quota=q;quotaTime=t;usage=true;
                                }
                            }catch(ArgumentException){}catch(InvalidOperationException){}
                        }
                    }
                    if(lifecycle)continue;
                    string network=null;
                    if(type=="stream_error" || type=="error" || type=="network_error" || type=="warning"){
                        string msg=Encoding.UTF8.GetString(head,0,size);
                        if(type=="stream_error" || type=="network_error" ||
                           Regex.IsMatch(msg,@"(?i)network|connect|stream|request|ETIMEDOUT|网络|连接|请求"))
                            network=DesktopRoute.NetworkLabel(msg);
                    }
                    if(network!=null && (type!="error" || network.Contains("重试"))){
                        if(phase==null){phase=network;changed=t;}
                        continue;
                    }
                    if(type=="task_started" || type=="task_complete" || type=="turn_aborted" || type=="error"){
                        bool wasRunning=s.active;
                        lifecycle=true;s.active=type=="task_started";s.completed=type=="task_complete";s.start=t;
                        s.persistent=s.active && persistent==true;
                        if(!s.active && lastScan!=default(DateTime) && (wasRunning || t>lastScan)){
                            if(s.completed)finished=true;
                            if(t>end){
                                end=t;result=network!=null?network:type=="task_complete"?"任务完成":type=="turn_aborted"?"任务已中止":"任务出错";
                            }
                        }
                    }else if(type=="function_call" || type=="custom_tool_call"){
                        string h=Compact(Encoding.UTF8.GetString(head,0,size));
                        string id=Regex.Match(h,@"""call_id"":""([^""]+)""").Groups[1].Value;
                        if(phase!="处理新消息" && action==null && (call==null || call==id)){
                            action=Describe(h);call=id;
                            if(phase==null){
                                phase=action.StartsWith("等待")?action:"执行中";changed=t;
                            }
                        }
                    }else if(phase==null){
                        if(type=="reasoning" || type=="agent_reasoning" || type=="reasoning_started")phase="思考中";
                        else if(type=="compacted" || type=="context_compacted")phase="上下文压缩完成";
                        else if(type=="context_compaction_started")phase="正在压缩上下文";
                        else if(type=="item_started" || type=="item_completed"){
                            string header=Compact(Encoding.UTF8.GetString(head,0,Math.Min(size,512)));
                            if(header.Contains("\"item\":{\"type\":\"ContextCompaction\""))
                                phase=type=="item_started"?"正在压缩上下文":"上下文压缩完成";
                            if(header.Contains("\"item\":{\"type\":\"Reasoning\""))phase="思考中";
                        }
                        else if(type=="message" && line.Contains("\"role\":\"assistant\"")){
                            var msg=Compact(Encoding.UTF8.GetString(head,0,size));
                            if(msg.Contains("\"phase\":\"final_answer\""))phase="正在答复";
                            else if(msg.Contains("\"phase\":\"commentary\""))phase="更新进度";
                        }else if(type.EndsWith("_output")){
                            string output=Encoding.UTF8.GetString(head,0,size);
                            phase=!Regex.IsMatch(output,@"(?i)exit code[: ]+0\b|exit_code\\?"":\s*0\b") && Regex.IsMatch(output,@"(?i)ETIMEDOUT|ConnectTimeout|connection timed out|connect timed out|网络连接超时|连接尝试失败|连接方在一段时间后没有正确答复")?"工具连接超时":"检查结果";
                            call=Regex.Match(line,@"""call_id"":""([^""]+)""").Groups[1].Value;
                        }else if(type=="exec_approval_request" || type=="apply_patch_approval_request")phase="等待授权";
                        if(phase!=null)changed=t;
                    }
                    if(lifecycle && usage)break;
                }
            }
            if(!lifecycle && persistent.HasValue && s.active)s.persistent=persistent.Value;
            if(phase!=null || lifecycle){
                if(lifecycle || phase=="处理新消息"){s.action="";s.call="";}
                if(action!=null){s.action=action;s.call=call;}
                else if(call!=null && call!=s.call)s.action="";
                s.phase=phase??"处理中";s.changed=changed==default(DateTime)?s.start:changed;
            }
            s.offset=committed;
        }
    }
    public bool dotMessage;
    public void Poll(bool watchUnread=true,bool watchDot=true,bool incremental=false){
        // Only an explicit answer or a new connection from Settings can resume.
        if(paused || SuggestedFolder!=null)return;
        if(DateTime.UtcNow>=nextDesktop){
            // The closed-host poll is 4.5s. Do not skip a full poll when reopening.
            desktop=detect();nextDesktop=DateTime.UtcNow.AddSeconds(desktop?5:4);
        }
        current=null;notify=finished=dotMessage=false;count=unread=0;status="";jobs=new Job[0];
        var now=DateTime.UtcNow;
        open=desktop;
        if(!desktop || !watchDot)dots.Pause();
        if(!desktop && !followLocal){
            Report(Problem.Window,"等待桌面窗口");StopWatching();lastScan=now;return;
        }
        if(root==null){Report(Problem.Missing,"路径无效，请选择本机目录");return;}
        if(!Directory.Exists(root)){
            Report(Problem.Missing,"目录不存在或无法访问");StopWatching();quota=null;quotaTime=default(DateTime);
            files.Clear();titles.Clear();indexSize=-1;lastScan=default(DateTime);return;
        }
        try{
            if(desktop && watchDot)dotMessage=dots.Poll(now);
            Titles();
            var receipts=desktop && watchUnread?DesktopRoute.Receipts(root):null;
            if(receipts!=lastReceipts){
                unreadIds=DesktopRoute.LocalUnread(receipts);lastReceipts=receipts;
            }
            var unseen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            UpdateFiles(now,incremental);
            var running=new List<Session>();
            bool recognized=false;
            foreach(var s in files.Values){
                if(s.skip)continue;
                if(s.stamp!=default(DateTime))recognized=true;
                if(s.active && (now-s.stamp).TotalHours<6){
                    titles.TryGetValue(s.id,out s.title);
                    running.Add(s);
                }
                if(s.completed && unreadIds.Contains(s.id))unseen.Add(s.id);
            }
            unread=unseen.Count;
            // An archived thread no longer has a rollout in the live sessions tree.
            jobs=running.OrderBy(s=>s.start).Select(s=>Snapshot(s,now)).ToArray();
            count=jobs.Length;
            if(files.Count==0)Report(Problem.Empty,"等待首条会话记录");
            else if(!recognized)Report(Problem.Format,"尚未识别日志格式");
            else Report(Problem.None,count>0?count+" 个任务进行中":"已连接，当前空闲");
            if(count>0){
                if(!desktop){open=true;current=jobs[count-1];}
                else{
                    Dictionary<string,int> pins;
                    current=SelectJob(DesktopRoute.Read(root,out pins));
                    foreach(var job in jobs)pins.TryGetValue(job.id,out job.pin);
                }
                var working=current.start==default(DateTime)?jobs[count-1]:current;
                status=working.phase;started=working.start;
            }
            else if((now-end).TotalSeconds<5){status=result;open=true;}
            lastScan=now;
        }catch(IOException){Report(Problem.Retry,"读取失败，将自动重试");}
        catch(UnauthorizedAccessException){Report(Problem.Permission,"没有读取权限");}
    }
}
