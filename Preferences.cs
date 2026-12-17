using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

// Only preferences live here. The pet never saves a task, a usage sample or a title.
class Preferences {
    public const int Free=0,Ready=1,Busy=2;
    public const int Rings=0,Bars=1,Hidden=2;
    public int[] frequency=new[]{100,100,100};
    public List<int> muted=new List<int>();
    public Dictionary<string,int> lengths=new Dictionary<string,int>();
    public bool message=true,clouds=true,follow=true,expand=true,request=true,badge=true,sketch=false;
    public bool preferPinned=true,pinIcon=true;
    public bool unread=true,celebrate=true,dot=true;
    public string codexFolder="";
    public bool followLocal,connectionPaused;
    public void SelectFolder(string folder){
        codexFolder=folder;
        connectionPaused=false;
    }
    public int finishTempo=100;
    public int pause=1600,tempo=100,rows=3,gauge=Rings;
    public int classicFont=0,pencilFont=4;
    public bool five=true,tooltip=true,snap=true,entrance=true;

    static int Key(int mode,int action){return mode*100+action;}
    public bool Enabled(int mode,int action){return !muted.Contains(Key(mode,action));}
    public void Toggle(int mode,int action){
        int key=Key(mode,action);
        if(!muted.Remove(key))muted.Add(key);
    }
    public int Duration(int mode,int action){
        int value;
        return lengths.TryGetValue(Key(mode,action).ToString(),out value)?Limit(value,60,200):100;
    }
    public void SetDuration(int mode,int action,int value){
        lengths[Key(mode,action).ToString()]=Limit(value,60,200);
    }
    static int Limit(int n,int min,int max){return Math.Min(max,Math.Max(n,min));}
    static readonly string path=Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData),"WhiteDragonPet.preferences.json");
    static Preferences Normalize(Preferences p){
        if(p==null || p.muted==null || p.lengths==null || p.frequency==null || p.frequency.Length!=3)
            throw new InvalidDataException();
        for(int i=0;i<3;i++)p.frequency[i]=Limit(p.frequency[i],50,150);
        p.rows=Limit(p.rows,1,3);p.pause=Limit(p.pause,600,4000);
        p.tempo=Limit(p.tempo,60,200);p.gauge=Limit(p.gauge,Rings,Hidden);
        p.finishTempo=Limit(p.finishTempo,60,200);
        p.classicFont=Limit(p.classicFont,0,5);p.pencilFont=Limit(p.pencilFont,0,5);
        return p;
    }
    public static Preferences Load(string file=null){
        file=file??path;
        try{
            if(File.Exists(file)){
                return Normalize(new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(file)));
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        catch(InvalidOperationException){}catch(FormatException){}catch(OverflowException){}catch(InvalidDataException){}
        return new Preferences();
    }
    public static bool LocalDrive(string file){
        if(string.IsNullOrEmpty(file) || file.Length<3 || file[1]!=':' || file[2]!='\\' ||
           !char.IsLetter(file[0]) || file.IndexOf(':',2)>=0)return false;
        try{
            var drive=new DriveInfo(file.Substring(0,3)).DriveType;
            return drive==DriveType.Fixed || drive==DriveType.Removable || drive==DriveType.Ram;
        }catch(ArgumentException){}catch(IOException){}catch(UnauthorizedAccessException){}
        return false;
    }
    static void CheckTransferFile(string file){
        if(!LocalDrive(file) || !string.Equals(Path.GetExtension(file),".json",StringComparison.OrdinalIgnoreCase)
            || string.Equals(Path.GetFullPath(file),path,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请选择本机上独立的 JSON 配置文件。");
    }
    const string Format="WhiteDragonPet/1";
    public void Export(string file,int size,bool includeFolder){
        CheckTransferFile(file);
        var json=new JavaScriptSerializer();
        var values=json.Deserialize<Dictionary<string,object>>(json.Serialize(this));
        values.Remove("connectionPaused");
        if(!includeFolder)values.Remove("codexFolder");
        string data=json.Serialize(new {format=Format,size=size,preferences=values});
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,data);
            if(File.Exists(file))File.Replace(temp,file,null);
            else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    // Decode a candidate before replacing anything. Also accept complete older
    // preferences files. Position, startup and consent belong to this machine.
    public Preferences ReadImport(string file,ref int size){
        CheckTransferFile(file);
        const int max=65536;
        var json=new JavaScriptSerializer{MaxJsonLength=max,RecursionLimit=12};
        Dictionary<string,object> values;
        using(var input=File.OpenRead(file)){
            if(input.Length>max)throw new InvalidDataException();
            using(var reader=new StreamReader(input))values=json.DeserializeObject(reader.ReadToEnd()) as Dictionary<string,object>;
        }
        if(values==null)throw new InvalidDataException();
        int dim=size;
        if(values.ContainsKey("format")){
            object raw,px;
            if((values["format"] as string)!=Format || !values.TryGetValue("preferences",out raw) ||
               !values.TryGetValue("size",out px) || !(px is int))throw new InvalidDataException();
            dim=(int)px;
            if(dim<160 || dim>320 || dim%40!=0)throw new InvalidDataException();
            values=raw as Dictionary<string,object>;
        }
        if(values==null || !values.ContainsKey("frequency") || !values.ContainsKey("muted") ||
            !values.ContainsKey("lengths"))throw new InvalidDataException();
        object folder;
        string proposed=values.TryGetValue("codexFolder",out folder)?folder as string:codexFolder;
        values.Remove("codexFolder");values.Remove("connectionPaused");
        var p=Normalize(json.ConvertToType<Preferences>(values));
        foreach(var key in p.lengths.Keys){
            int id;
            if(!int.TryParse(key,out id) || id<0 || id>287 || id.ToString()!=key)throw new InvalidDataException();
        }
        p.connectionPaused=connectionPaused;
        p.codexFolder=connectionPaused?codexFolder:proposed??"";
        size=dim;
        return p;
    }
    public bool Save(string file=null){
        file=file??path;
        try{
            var pending=file+".new";
            File.WriteAllText(pending,new JavaScriptSerializer().Serialize(this));
            if(File.Exists(file))File.Replace(pending,file,file+".bak");
            else File.Move(pending,file);
            return true;
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
}
