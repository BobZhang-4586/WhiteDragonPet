using System;
using System.Collections.Generic;

class Motion {
    public Preferences options=new Preferences();
    public const int Climb=0,Sit=1,Turn=2,Walk=3,Look=4,Wave=5,Type=6,Wink=7,Cheek=8,Scroll=9,Blink=10,
        Think=11,Coffee=12,Phone=13,Nap=14,Ask=15,Done=16,Fail=17,CupReach=18,TakePhone=20,Fold=21,Sleep=22,Waiting=23,Message=24,Stand=30,IdleBlink=36,Tilt=40,OutsidePhone=19,
        Rise=50,Stretch=51,Groom=52,TurnLeft=53,WalkLeft=54,Glance=55,Lower=56,Settle=57,Table=58,Breeze=59,Lift=60,Hover=61,Land=62,Chin=63,Nod=69,Lean=70,Ponder=71,Near=72,ReadCloser=73,HalfWink=74,Awkward=75,Sip=76,Daydream=77;
    public const int Send=78,ReachUp=79,StretchDesk=80,StretchHold=81,Tap=82,Fly=83;
    public const int ChairLift=84,ChairCatch=85,YawnPeak=86,YawnReturn=87;
    public static bool DeskLoop(int row){return row>=Chin && row<=Fly;}
    public static bool Resting(int row){return row>=Chin && row<Chin+6;}
    public static bool IsIdle(int row){return row>=Stand && row<Rise;}
    public int cell=108,previous=-1,offset,delay=50,lift;

    bool facingLeft,changing,reading,celebrating;
    int speed=100;
    static int Sheet(int row,bool left){
        if(left && row==Turn)return TurnLeft;
        if(left && row==Walk)return WalkLeft;
        return row;
    }
    public int Atlas {get{return Sheet(cell/4,facingLeft);}}
    public int NextAtlas {
        get{
            int current=Atlas;
            foreach(var f in sequence){
                int row=Sheet(f.cell/4,f.left);
                if(row!=current)return row;
            }
            return -1;
        }
    }
    public int range=-95;
    bool desk,rested;
    readonly Random random;
    public bool inbox,finished;
    int work;
    bool justGestured;
    string mode="";
    struct Frame { public int cell,ms,dx,dy; public bool left; }
    readonly Queue<Frame> sequence=new Queue<Frame>(112);
    public bool Entering {get{return cell>=108 && cell<120;}}
    public Motion():this(new Random()){}
    internal Motion(Random source){random=source;Entrance();}
    void Entrance(){
        // Catch the edge, peek, brace, push, pull a knee over, then settle.
        int[] timing={200,125,235,140,180,245,110,115,155,145,150,380};
        for(int i=0;i<timing.Length;i++)Add(27+i/4,i%4,timing[i]);
    }
    public void SkipEntry(){sequence.Clear();cell=Stand*4;mode="outside";}
    void Add(int row,int frame,int ms,int dx=0,int dy=0,int direction=0){
        sequence.Enqueue(new Frame{cell=4*row+frame,ms=Math.Max(30,(ms*speed+50)/100),dx=dx,dy=dy,left=direction<0});
    }
    void Clip(int row,string frames,int ms){
        foreach(char c in frames)Add(row,c-'0',ms);
    }
    public static bool Standing(int row){
        return row==YawnPeak || row==YawnReturn || (row>=Lift && row<=Land) || row==Breeze || (row>=Stand && row<=Glance) || (row>=Turn && row<=Wave) || row==OutsidePhone || row==Scroll;
    }
    void TurnSide(int direction,bool outward){
        for(int i=0;i<4;i++)Add(Turn,outward?i:3-i,105,0,0,direction);
    }
    void Stroll(int distance,int phase=0){
        int steps=Math.Max(12,(int)Math.Round(Math.Abs(distance)/36.0)*12);
        int prev=0;
        for(int i=1;i<=steps;i++){
            double t=(double)i/steps;
            int pos=(int)Math.Round(distance*t*t*(3-2*t));
            Add(Walk,((i-1)/3+phase)%4,55,pos-prev,i%6==2?-1:0,distance);
            prev=pos;
        }
    }
    // Normal Codex open/close and interruptions before the knees bend.
    static readonly int[] seatPath={
        Table*4,Table*4+1,Table*4+2,Table*4+3,Sit*4,Sit*4+1,Sit*4+2,Sit*4+3,
        Lower*4,Lower*4+1,Lower*4+2,Lower*4+3,Settle*4,Settle*4+2,Settle*4+3
    };
    int resumeSeat=-1;
    void SeatPath(int from,int to,bool brisk){
        int direction=from<to?1:-1;
        bool dragPath=brisk && mode=="drag";
        for(int step=from;step!=to;){
            step+=direction;
            if(step<0)break;
            // For a partial desk reversal preserve the endpoint and wrist.
            if(dragPath && step!=to && (step&1)!=0 && step!=13)continue;
            int id=seatPath[step];
            Add(id/4,id%4,dragPath?32:brisk?(step<4?35:42):step<4?65:step<8?110:step<12?135:145);
        }
    }
    public void Grab(){
        changing=reading=celebrating=false;sequence.Clear();lift=0;mode="drag";
        desk=false;offset=0;resumeSeat=-1;
        int at=Array.IndexOf(seatPath,cell),row=cell/4,f=cell%4;
        if(row==Hover || row==ChairCatch){
            // Keep the foot that was extended when the user caught her again.
            for(int i=row==Hover?f+1:f;i<4;i++)Add(Hover,i,145);
            return;
        }
        if(row==ChairLift){
            for(int i=f+1;i<4;i++)Add(ChairLift,i,36);
            return;
        }
        if(at>=0 && row!=Lower && row!=Settle){
            // A grab before she actually sits is still a standing pickup.
            SeatPath(at,-1,true);
        }else if(!Standing(row) && !Entering){
            // Release the wrist or finish putting away a prop. The knees
            // are still bent as the hands open. Never route via Stand/Lift.
            if(Resting(row) || row==Think && f==2 || row==Cheek && f==2 || cell==Settle*4+3){
                Add(Think,1,34);
            }else if(at<0 && row!=Done && cell!=Think*4+1){
                speed=75;ReturnHands(true);speed=100;
            }
            if(cell!=Done*4+1)Add(Done,1,34);
            Clip(ChairLift,"0123",36);
            return;
        }else if(row!=Lift && row!=Land){
            // Grabbing a walking pet establishes a new anchor at the cursor.
            // Finish only the visible gesture, not the trip back to her old spot.
            speed=30;FinishGesture();speed=100;
        }
        int start=row==Lift?f+1:row==Land?4-f:0;
        for(int i=start;i<4;i++)Add(Lift,i,34);
    }
    public void Release(string next){
        sequence.Clear();mode="drag";rested=false;changing=true;
        int row=cell/4,f=cell%4;
        resumeSeat=Array.IndexOf(seatPath,cell);
        if(resumeSeat>=0)return;
        if(next!="outside" && (row==Hover || row==ChairCatch || row==ChairLift)){
            desk=true;mode=next;work=0;justGestured=false;
            // The very first frame restores the chair under the current kick.
            // For a short pull reverse only the part already seen. The last
            // pickup frame has a lowered chair and is never used on the way in.
            if(row==Hover)Add(ChairCatch,f,52);
            for(int i=row==ChairLift?f-1:2;i>=0;i--)Add(ChairLift,i,i==0?60:48);
            if(row!=ChairLift || f>0)Add(Done,2,85);
            Add(Done,1,55);
            if(next=="")Add(Think,1,92);
            else Add(Type,1,55);
        }else if(row==Lift || row==Hover || row==Land || row==ChairLift || row==ChairCatch){
            // Codex may have closed during a drag. Only use the floor then.
            if(row==ChairLift)for(int i=f+1;i<4;i++)Add(ChairLift,i,36);
            if((row==Hover || row==ChairCatch) && (f==1 || f==2))Add(Hover,3,50);
            int start=row==Lift?3-f:row==Land?f+1:0;
            for(int i=start;i<4;i++)Add(Land,i,52);
        }else if(!Standing(row) && !Entering){
            desk=true;
            if(Resting(row))mode="";
            else ReturnHands(true);
        }else {speed=35;FinishGesture();speed=100;}
    }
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
    void StandCycle(bool smile){
        int blink=smile?100:random.Next(60,107);
        for(int i=0;i<40;i++){
            if(smile && i==13)speed=options.Duration(Preferences.Free,Tilt);
            int ms=i==26 || i==27?blink:i==24 || i==29?200-blink:100;
            Add((smile?Tilt:Stand)+i/4,i%4,ms);
        }
        speed=100;
    }
    void OutdoorGesture(int action){
        if(action==Tilt){StandCycle(true);return;}
        speed=options.Duration(Preferences.Free,action);
        switch(action){
            case Walk:
                TurnSide(range,true);Stroll(range);TurnSide(range,false);
                Clip(Wave,"01",165);Clip(Wave,"2323",230);Clip(Wave,"10",180);
                TurnSide(-range,true);Stroll(-range);TurnSide(-range,false);
                break;
            case Look:
                Clip(Turn,"01",135);Clip(Look,"23",145);
                Add(Look,0,340);Add(Look,1,250);
                Clip(Breeze,"0123",215);
                if(random.Next(2)==0){
                    Add(Glance,0,165);
                    Add(Glance,2,245);Add(Glance,3,760);Add(Glance,2,265);
                    Add(Glance,0,170);
                    Add(Look,1,180);Clip(Breeze,"2103",175);
                }else{
                    Clip(Breeze,"0123",245);
                }
                Add(Look,0,450);
                Clip(Look,"32",155);Clip(Turn,"10",155);
                break;
            case OutsidePhone:
                Clip(OutsidePhone,"012",180);Add(OutsidePhone,3,500);
                Add(Scroll,0,340);Add(Scroll,1,770);
                if(random.Next(2)==0){Add(Scroll,0,270);Add(Scroll,3,630);}
                Add(Scroll,2,620);Add(Scroll,3,510);
                Clip(OutsidePhone,"210",185);
                break;
            case Stretch:
                // One yawn, then relax with the mouth closed. Keep the original total duration.
                Add(Stretch,0,100);Add(Stretch,1,160);Add(Stretch,2,130);Add(Stretch,3,210);
                Add(YawnPeak,0,280);Add(YawnPeak,1,240);Add(YawnPeak,2,350);Add(YawnPeak,3,575);
                Add(YawnReturn,0,195);Add(YawnReturn,1,160);Add(YawnReturn,2,145);Add(YawnReturn,3,140);
                break;
            case Groom:
                Add(Groom,3,240);Add(Groom,1,390);
                Add(Groom,2,670);Add(Groom,1,195);Add(Groom,3,275);
                break;
        }
        speed=100;
    }
    void ChinCycle(){
        int tick=random.Next(145,181);
        for(int i=0;i<24;i++)Add(Chin+i/4,i%4,i==15?random.Next(120,165):tick);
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
    // The elbow follows the same drawn arc in both directions.
    void RaisePalm(){
        Add(Think,3,130);Add(Think,1,165);
    }
    void LowerPalm(int ms,bool type){
        Add(Think,1,ms);Add(Think,3,ms);
        Add(type?Type:Think,0,ms);
    }
    void SeatedGesture(int state,int action){
        bool quiet=state==Preferences.Ready;
        bool cheek=action==Think || action==Cheek;
        if(quiet && !cheek)LowerPalm(130,false);
        if(!quiet)Add(Type,0,105);
        speed=options.Duration(state,cheek?Cheek:action);
        switch(action){
            case Wink:
                Add(Wink,0,120);Add(Wink,1,170);Add(HalfWink,0,120);
                Add(Wink,2,145);Clip(HalfWink,"12",175);
                Add(HalfWink,3,170);Add(Wink,3,205);
                break;
            case Lean:
                Clip(Lean,"0123",74);Clip(Near,"0123",86);
                Clip(ReadCloser,"0123",255);Add(Near,3,190);
                Clip(Near,"210",90);Clip(Lean,"3210",98);
                break;
            case Nod:
                Clip(Nod,"0123",95);Add(Nod,3,100);Clip(Nod,"210",105);break;
            case Ponder:
                Clip(Ponder,"0123",120);Add(Ponder,3,240);Clip(Ponder,"210",120);break;
            case Coffee:
                Clip(CupReach,"0123",135);Add(Coffee,0,180);Add(Coffee,1,205);Add(Coffee,2,160);
                Clip(Sip,"0123",quiet?260:185);
                Add(Coffee,1,180);Add(Coffee,quiet?3:0,quiet?450:195);
                Clip(CupReach,"3210",135);
                break;
            case Phone:
                Clip(TakePhone,"0123",155);
                Clip(Phone,"0112121",425);Add(Phone,0,380);
                Clip(TakePhone,"3210",170);break;
            case Daydream:
                Add(Nap,0,180);Add(Nap,1,310);Clip(Daydream,"0123210",295);
                Add(Nap,1,285);Add(Nap,0,230);break;
            case Nap:
                Add(Nap,0,205);Add(Nap,2,560);
                Clip(Fold,"0123",235);Clip(Sleep,"01230123",335);
                Clip(Fold,"210",205);Add(Nap,0,195);break;
            case Cheek:
            case Think:
                if(quiet){
                    Add(Think,2,190);Add(Cheek,2,520);Add(Think,2,290);
                }else{
                    RaisePalm();
                    for(int i=0;i<24;i++)Add(Chin+i/4,i%4,i==15?120:125);
                    LowerPalm(130,true);
                }
                break;
        }
        speed=100;
        if(!cheek){
            if(action==Coffee)Add(quiet?Think:Type,0,120);
            if(quiet)RaisePalm();
        }
    }
    // A prop carried through an interruption stays in the same hand.
    void PresentPhone(bool inHand,int start){
        if(!inHand)Clip(start,"0123",140);
        else if(AtLap(cell/4,cell%4))Add(start,3,125);
    }
    static bool AtLap(int row,int f){
        return row==TakePhone && (f==1 || f==2) || row==26 && f==1;
    }
    void MessageReaction(bool inHand=false){
        speed=options.tempo;
        PresentPhone(inHand,Message);
        Clip(25,"012",200);Add(25,3,475);
        speed=100;
        Add(26,0,options.pause/5);
        for(int i=0;i<4;i++)Add(Awkward,i,options.pause/5);
        speed=options.tempo;
        Add(25,0,145);Add(TakePhone,3,135);
        Clip(26,"123",160);
        speed=100;
    }
    static bool HasPhone(int row,int f){
        return row==Phone || row==Tap || row==Fly || row==Send ||
            AtLap(row,f) || (row==TakePhone || row==Message) && f==3 || row==25 ||
            row==Awkward || row==26 && f==0;
    }
    void FinishTask(bool inHand=false){
        speed=options.finishTempo;
        PresentPhone(inHand,TakePhone);
        Add(Send,1,180);Clip(Tap,"012301",115);
        Clip(Fly,"0123",120);Add(Send,2,285);
        Add(Send,1,155);Add(Send,3,155);Clip(TakePhone,"210",135);
        Add(ReachUp,0,210);Clip(ReachUp,"123",165);
        Clip(StretchDesk,"01",165);Clip(StretchHold,"0123",210);
        Clip(StretchDesk,"02",175);Clip(ReachUp,"21",155);
        Add(StretchDesk,3,235);Add(ReachUp,0,180);
        Add(Think,0,175);
        speed=100;
    }
    // Put objects away and come back through a familiar pose before changing tasks.
    void ReturnHands(bool urgent){
        int row=cell/4,f=cell%4,ms=urgent?42:105;
        if(Resting(row) || row==Cheek || row==Think && f==2){
            LowerPalm(ms,!urgent);return;
        }else if(row==Think && f==1)Add(Think,3,ms);
        else if(row==Wink || row==HalfWink){
            if(row==HalfWink && (f==1 || f==2) || row==Wink && f==2)Add(HalfWink,3,ms);
            if(row==HalfWink || f==2)Add(Wink,3,ms);
        }else if(row==Blink){
            for(int i=f-1;i>=0;i--)Add(Blink,i,ms);
        }else if(row==ReadCloser || row==Near || row==Lean){
            int at=row==ReadCloser?7:row==Near?4+f:f;
            for(int n=at-(urgent?2:1);n>0;n-=urgent?2:1)Add(n>=4?Near:Lean,n%4,urgent?42:72);
            if(at>0)Add(Lean,0,ms);
        }else if(row==Ponder || row==Nod){
            for(int i=f-1;i>=0;i--)Add(row,i,ms);
        }else if(row==CupReach || row==Coffee || row==Sip){
            int at=row==Sip?7:row==Coffee?4+(f==3?0:f):f;
            for(int n=at-1;n>=0;n-=urgent?2:1)Add(n>=4?Coffee:CupReach,n%4,ms);
        }else if(row==ReachUp || row==StretchDesk || row==StretchHold){
            int at=row==StretchHold?6:row==StretchDesk?(f<2?4+f:f==2?3:1):f;
            for(int i=at-1;i>=0;i-=urgent && i>=3?2:1)
                Add(i>=4?StretchDesk:ReachUp,i%4,ms);
        }else if(HasPhone(row,f)){
            if(!AtLap(row,f) && row!=TakePhone && row!=Message)Add(TakePhone,3,ms);
            if(!AtLap(row,f))Add(TakePhone,2,ms);
            if(row!=TakePhone || f!=1)Add(TakePhone,1,ms);
            Add(TakePhone,0,ms);
        }else if(row==TakePhone || row==Message || row==26){
            if(row==Message && f==2)Add(Message,1,ms);
            if(row==Message && f>0)Add(Message,0,ms);
            else if(row==TakePhone && f>0 || row==26 && f==2)Add(TakePhone,0,ms);
        }else if(row==Fold || row==Sleep){
            for(int i=row==Sleep?2:f-1;i>=0;i--)Add(Fold,i,ms);
            Add(Nap,0,ms);
        }else if(row==Nap || row==Daydream){
            if(row==Daydream)Add(Nap,1,ms);
            if(row==Nap && f==3)Add(Nap,2,ms);
            Add(Nap,0,ms);
        }else if(row==Waiting || (row>=Ask && row<=Fail)){
            for(int i=row==Waiting?2:f-1;i>=0;i--)Add(row==Waiting?Ask:row,i,ms);
        }
        if(sequence.Count>0 || row==Think && f==3)Add(Think,0,ms);
    }
    void FinishGesture(){
        int row=cell/4,f=cell%4;
        if(offset!=0){
            int home=-offset;
            if(row==Wave){if(f>=2)Add(Wave,1,95);Add(Wave,0,100);}
            if(Math.Abs(home)<12){
                // Settle a partial step without running a full walk cycle in place.
                int toward=facingLeft?-1:1;
                int n=row==Turn?f+1:4;
                for(int i=n-1;i>=0;i--)Add(Turn,i,90,home*(n-i)/n-home*(n-1-i)/n,0,toward);
            }else{
                bool aligned=facingLeft==(home<0);
                if(row==Turn && aligned){
                    for(int i=f+1;i<4;i++)Add(Turn,i,95,0,0,home);
                }else if(row!=Walk || !aligned){
                    if(row==Walk)TurnSide(-home,false);
                    if(row==Turn)for(int i=f-1;i>=0;i--)Add(Turn,i,95,0,0,-home);
                    TurnSide(home,true);
                }
                Stroll(home,row==Walk && aligned?(f+1)%4:0);TurnSide(home,false);
            }
        }else if(row==Walk)TurnSide(facingLeft?-1:1,false);
        else if(row==Wave){
            if(f>=2)Add(Wave,1,95);
            if(f>=1)Add(Wave,0,100);
        }else if(Entering || row==Rise){
            if(Entering)for(int i=cell+1;i<120;i++)Add(i/4,i%4,105);
            for(int i=Entering?0:f+1;i<4;i++)Add(Rise,i,120);
        }else if(row==Look || row==Glance || row==Breeze){
            if(row==Glance){if(f==3)Add(Glance,2,115);if(f>=2)Add(Glance,0,125);}
            if(row==Breeze || row==Glance || f==1)Add(Look,0,140);
            if(row==Breeze || row==Glance || f<2)Add(Look,3,100);
            if(row==Breeze || row==Glance || f!=2)Add(Look,2,100);
            Clip(Turn,"10",105);
        }else if(row==Scroll || row==OutsidePhone){
            for(int i=row==Scroll?2:f-1;i>=0;i--)Add(OutsidePhone,i,110);
        }else if(row==Stretch){
            for(int i=f-1;i>=0;i--)Add(Stretch,i,110);
        }else if(row==YawnPeak || row==YawnReturn){
            // Lower raised arms from the nearest point. Never reopen the mouth.
            int start=row==YawnReturn?f+1:f<2?1:0;
            for(int i=start;i<4;i++)Add(YawnReturn,i,100);
        }else if(row==Groom){
            if(f==1 || f==2)Add(Groom,3,165);
        }else if(row==Turn){
            for(int i=f-1;i>=0;i--)Add(Turn,i,100,0,0,facingLeft?-1:1);
        }else if(row>=Tilt && row<Rise){
            // Finish a partial tilt along the return arc without reversing twice.
            int at=cell-Tilt*4;
            if(at>13 && at<39){
                for(int i=at<22?52-at:Math.Max(30,at+1);i<40;i+=2)Add(Tilt+i/4,i%4,80);
            }
        }
    }
    static int Response(string status){
        if(status=="等待授权" || status=="等待回复")return Ask;
        if(status=="任务完成")return Done;
        if(status.StartsWith("任务") || status.StartsWith("网络") || status.StartsWith("连接中断"))return Fail;
        return -1;
    }
    void CloseEyes(int close=42,int pause=88,int open=52){
        Clip(Blink,"012",close);Add(Blink,3,pause);Clip(Blink,"210",open);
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
        }else Clip(Type,"0123",135);
    }
    void Choose(string next,bool low){
        if(next=="drag"){Clip(Hover,"0123",145);return;}
        bool wanted=next!="outside";
        changing=false;
        if(Entering){Clip(Rise,"0123",155);changing=true;}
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
            if(!same || cell/4!=Waiting)Clip(Ask,"0123",175);
            Clip(Waiting,"0123",280);
        }else if(response==Done || response==Fail){
            if(!Resting(cell/4)){
                if(response==Fail && !same){
                    Clip(Fail,"0123",185);Add(Fail,3,365);Clip(Fail,"210",175);
                }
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
                for(int i=cell-Chin*4+1;i<24;i++)Add(Chin+i/4,i%4,155);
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
    // The gallery plays the very same frames as the live character, with no polling.
    public void Example(int state,int action){
        sequence.Clear();offset=lift=0;facingLeft=false;speed=100;
        if(action==Climb){Entrance();Clip(Rise,"0123",155);Add(Stand,0,500);return;}
        if(state==Preferences.Free){
            if(action==Stand)StandCycle(false);
            else {Add(Stand,0,320);OutdoorGesture(action);Add(Stand,0,590);}
            return;
        }
        if(action==Chin){ChinCycle();return;}
        if(action==Type){Clip(Type,"012301230123",135);return;}
        if(state==Preferences.Ready)Add(Chin,0,455);
        else Clip(Type,"0123",120);
        if(action==Message)MessageReaction();
        else if(action==Blink)CloseEyes();
        else if(action==Send)FinishTask();
        else SeatedGesture(state,action);
        if(state==Preferences.Ready)Add(Chin,0,650);
        else Clip(Type,"01230",120);
    }
}
