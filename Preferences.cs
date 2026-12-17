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
    public bool followLocal;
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
    public static Preferences Load(string file=null){
        file=file??path;
        try{
            if(File.Exists(file)){
                var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(file));
                if(p==null || p.muted==null || p.lengths==null || p.frequency==null || p.frequency.Length!=3)
                    return new Preferences();
                for(int i=0;i<3;i++)p.frequency[i]=Limit(p.frequency[i],50,150);
                p.rows=Limit(p.rows,1,3);p.pause=Limit(p.pause,600,4000);
                p.tempo=Limit(p.tempo,60,200);p.gauge=Limit(p.gauge,Rings,Hidden);
                p.finishTempo=Limit(p.finishTempo,60,200);
                p.classicFont=Limit(p.classicFont,0,5);p.pencilFont=Limit(p.pencilFont,0,5);
                return p;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        catch(InvalidOperationException){}catch(FormatException){}catch(OverflowException){}
        return new Preferences();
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
