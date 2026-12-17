using System;

// Select behavior, handle host events and advance the active timeline.
partial class Motion {
    public Preferences options=new Preferences();
    public int cell=108,previous=-1,offset,delay=50,lift;

    bool facingLeft,changing,reading,celebrating;
    public int range=-95;
    bool desk,rested;
    readonly Random random;
    public bool inbox,finished;
    int work;
    bool justGestured;
    string mode="";
    readonly Timeline sequence=new Timeline();
    public int NextAtlas { get { return sequence.NextAtlas(Atlas); } }
    public int Atlas {get{return Sheet(cell/4,facingLeft);}}
    // The event flag covers the shared phone pickup too. Explicit IDs
    // also cover examples and a return interrupted during the stretch.
    public bool Completing {get{return celebrating || cell/4>=Send && cell/4<=Fly;}}
    public bool Entering {get{return cell>=108 && cell<120;}}
    public Motion():this(new Random()){}
    internal Motion(Random source){random=source;Entrance();}
    public void SkipEntry(){sequence.Clear();cell=Stand*4;mode="outside";}

    int cyclesLeft,cycle,tiltIn=6;
    readonly int[] gestures={Walk,Look,OutsidePhone,Look,Stretch};
    int extra=Stretch;
    int remaining,lastGesture=-1;
    int NextGesture(){
        if(remaining==0){
            for(int i=0;i<gestures.Length;i++){
                if(gestures[i]==Stretch || gestures[i]==Groom)gestures[i]=extra;
            }
            extra=extra==Stretch?Groom:Stretch;
            bool repeat;
            do{
                for(int i=gestures.Length-1;i>0;i--){
                    int j=random.Next(i+1),temp=gestures[i];
                    gestures[i]=gestures[j];gestures[j]=temp;
                }
                repeat=gestures[gestures.Length-1]==lastGesture;
                for(int i=1;i<gestures.Length;i++)repeat|=gestures[i]==gestures[i-1];
            }while(repeat);
            remaining=gestures.Length;
        }
        return lastGesture=gestures[--remaining];
    }
    int Interval(int state,int cycles){
        return Math.Max(1,(int)Math.Round(cycles*100.0/options.frequency[state]));
    }
    void Outside(){
        if(cyclesLeft==0){
            cyclesLeft=Interval(Preferences.Free,random.Next(3,7));
            if(cycle>0){
                // Skip muted cards, including the alternating stretch/groom slots.
                for(int i=0;i<15;i++){
                    int action=NextGesture();
                    if(!options.Enabled(Preferences.Free,action))continue;
                    OutdoorGesture(action);return;
                }
            }
        }
        cycle++;cyclesLeft--;
        bool tilt=--tiltIn<=0;
        if(tilt)tiltIn=Interval(Preferences.Free,random.Next(5,9));
        StandCycle(tilt && options.Enabled(Preferences.Free,Tilt));
    }

    static readonly int[] readyActions={Phone,Daydream,Coffee,Nap,Cheek,Wink};
    static readonly int[] chances={20,22,12,10,22,14};
    int RestChoice(bool low){
        int total=0;
        for(int i=0;i<readyActions.Length;i++)
            if(options.Enabled(Preferences.Ready,readyActions[i]))total+=chances[i];
        if(total==0)return -1;
        if(low && options.Enabled(Preferences.Ready,Nap) && random.Next(10)==0)return Nap;
        int value=random.Next(total);
        for(int i=0;i<readyActions.Length;i++)
            if(options.Enabled(Preferences.Ready,readyActions[i]) && (value-=chances[i])<0)return readyActions[i];
        return -1;
    }
    void Rest(bool low){
        int action=rested && random.Next(100)<80?RestChoice(low):-1;
        if(action<0){
            if(!Resting(cell/4) && cell/4!=Settle && cell!=Think*4+1 && cell!=Think*4+2){
                RaisePalm();
            }
            int cycles=Interval(Preferences.Ready,random.Next(4,6));
            for(int n=0;n<cycles;n++)ChinCycle();
            rested=true;return;
        }
        SeatedGesture(Preferences.Ready,action);
        rested=false;
    }
    int lastSmall=-1;
    int SmallGesture(){
        int start=random.Next(3);
        for(int i=0;i<3;i++){
            int row=Nod+(start+i)%3;
            if(row!=lastSmall && options.Enabled(Preferences.Busy,row))return lastSmall=row;
        }
        return lastSmall>=0 && options.Enabled(Preferences.Busy,lastSmall)?lastSmall:-1;
    }

    static int Response(string status){
        if(status=="等待授权" || status=="等待回复")return Ask;
        if(status=="任务完成")return Done;
        if(status.StartsWith("任务") || status.StartsWith("网络") || status.StartsWith("连接中断"))return Fail;
        return -1;
    }
    void Work(string next){
        int k=work++%26;
        int action=-1;
        int chance=options.frequency[Preferences.Busy];
        int roll=random.Next(100);
        bool breathe=justGestured;
        justGestured=false;
        if(roll<75*chance/100 && (k==4 || (k==17 && random.Next(2)==0))){
            CloseEyes();return;
        }
        if(!breathe && roll<62*chance/100){
            if(k==17)action=SmallGesture();
            else if(k==9)action=Wink;
            else if(k==14)action=Cheek;
            else if(k==22)action=random.Next(3)==0?Coffee:SmallGesture();
            else if(next=="思考中" && k%3==1)action=random.Next(2)==0?SmallGesture():Think;
            else if(next=="检查结果" && k%4==1){CloseEyes(68,136,78);return;}
            else if(chance>130 && k==1)action=SmallGesture();
        }
        if(action>=0 && options.Enabled(Preferences.Busy,action==Think?Cheek:action)){
            justGestured=true;
            SeatedGesture(Preferences.Busy,action);
        }else TypeCycle();
    }
    void Choose(string next,bool low){
        if(next=="drag"){KickCycle();return;}
        bool wanted=next!="outside";
        changing=false;
        if(Entering){RiseFromEdge();changing=true;}
        if(wanted!=desk || resumeSeat>=0){
            changing=true;
            if(!wanted){inbox=false;cycle=cyclesLeft=0;}
            if(resumeSeat>=0){
                SeatPath(resumeSeat,!wanted?-1:next==""?14:12,true);
                resumeSeat=-1;
            }else if(wanted){
                if(!Entering)FinishGesture();
                SeatPath(-1,next==""?14:12,mode=="drag");
            }else{
                SeatPath(Resting(cell/4) || cell==Think*4+2?15:13,-1,false);
            }
            rested=false;desk=wanted;work=0;justGestured=false;mode=next;
            if(sequence.Count>0)return;
            changing=false;
        }
        int response=Response(next);
        bool same=next==mode;
        mode=next;
        if(changing)return;
        if(!desk)Outside();
        else if(next=="")Rest(low);
        else if(response==Ask){
            WaitForReply(!same || cell/4!=Waiting);
        }else if(response==Done || response==Fail){
            if(!Resting(cell/4)){
                if(response==Fail && !same)ShowFailure();
                RaisePalm();
            }
            ChinCycle();
        }else{rested=false;Work(next);}
    }
    void Interrupt(string next){
        if(next=="drag")return;
        // The last pose is still visible after the queue has emptied.
        // Reverse from it too, so a hand or table step never skips or repeats.
        if(desk!=(next!="outside") && resumeSeat<0){
            int at=Array.IndexOf(seatPath,cell);
            if(at>=0){sequence.Clear();resumeSeat=at;return;}
        }
        if(changing)return;
        if(reading && next!="outside")return;
        if(next=="outside")reading=celebrating=false;
        if(desk && inbox && next!="outside" && options.message){
            bool inHand=HasPhone(cell/4,cell%4);
            sequence.Clear();if(!inHand)ReturnHands(true);
            celebrating=false;inbox=false;mode=next;rested=false;reading=true;
            MessageReaction(inHand);return;
        }
        if(celebrating && next!="outside")return;
        if(desk && finished && next!="outside"){
            finished=false;
            if(options.celebrate){
                bool inHand=HasPhone(cell/4,cell%4);
                sequence.Clear();if(!inHand)ReturnHands(false);
                celebrating=true;mode=next;rested=false;justGestured=true;
                FinishTask(inHand);return;
            }
        }
        if(next==mode || Entering || cell/4==Sit)return;
        if(!desk){if(mode=="outside")sequence.Clear();return;}
        // A completion already settled on her palm. Keep breathing through
        // the end of the banner instead of lowering and lifting her arm again.
        if(next=="" && Resting(cell/4)){
            if(Response(mode)<0){
                sequence.Clear();
                FinishChinCycle();
            }
            mode=next;return;
        }
        if(next=="outside" || mode=="" || next=="" || Response(next)!=Response(mode)){
            sequence.Clear();
            if(next!="outside" || !Resting(cell/4))ReturnHands(false);
            if(sequence.Count>0)changing=true;
        }
    }
    public void Step(string next,bool low){
        if(next!=mode)rested=false;
        if(next=="outside")inbox=finished=false;
        if(sequence.Count==0)changing=reading=celebrating=false;
        Interrupt(next);
        if(sequence.Count==0)Choose(next,low);
        Advance();
    }
    public bool Advance(){
        if(sequence.Count==0)return false;
        var item=sequence.Dequeue();
        previous=cell;cell=item.cell;delay=item.ms;offset+=item.dx;lift=item.dy;
        facingLeft=item.left;return true;
    }
}
