using System;

// Pose order and timing shared by live playback and the settings gallery.
partial class Motion {
    const int KickMs=145;
    // The original left and right kicks keep their frame IDs for the catch.
    // Place one recovery beat between extensions in both directions.
    const string KickOrder="0132";
    void KickCycle(int start=0){
        for(int i=start;i<KickOrder.Length;i++)sequence.Add(Hover,KickOrder[i]-'0',KickMs);
    }
    void RiseFromEdge(){ sequence.Clip(Rise,"0123",155); }
    void TypeCycle(){ sequence.Clip(Type,"0123",135); }
    void WaitForReply(bool enter){
        if(enter)sequence.Clip(Ask,"0123",175);
        sequence.Clip(Waiting,"0123",280);
    }
    void ShowFailure(){
        sequence.Clip(Fail,"0123",185);
        sequence.Add(Fail,3,365);
        sequence.Clip(Fail,"210",175);
    }
    void FinishChinCycle(){
        for(int i=cell-Chin*4+1;i<24;i++)sequence.Add(Chin+i/4,i%4,155);
    }

    void Entrance(){
        // Catch the edge, peek, brace, push, pull a knee over, then settle.
        int[] timing={200,125,235,140,180,245,110,115,155,145,150,380};
        for(int i=0;i<timing.Length;i++)sequence.Add(27+i/4,i%4,timing[i]);
    }
    void TurnSide(int direction,bool outward){
        for(int i=0;i<4;i++)sequence.Add(Turn,outward?i:3-i,105,0,0,direction);
    }
    void Stroll(int distance,int phase=0){
        int steps=Math.Max(12,(int)Math.Round(Math.Abs(distance)/36.0)*12);
        int prev=0;
        for(int i=1;i<=steps;i++){
            double t=(double)i/steps;
            int pos=(int)Math.Round(distance*t*t*(3-2*t));
            sequence.Add(Walk,((i-1)/3+phase)%4,55,pos-prev,i%6==2?-1:0,distance);
            prev=pos;
        }
    }

    void StandCycle(bool smile){
        int blink=smile?100:random.Next(60,107);
        for(int i=0;i<40;i++){
            if(smile && i==13)sequence.Speed=options.Duration(Preferences.Free,Tilt);
            int ms=i==26 || i==27?blink:i==24 || i==29?200-blink:100;
            sequence.Add((smile?Tilt:Stand)+i/4,i%4,ms);
        }
        sequence.Speed=100;
    }
    void OutdoorGesture(int action){
        if(action==Tilt){StandCycle(true);return;}
        sequence.Speed=options.Duration(Preferences.Free,action);
        switch(action){
            case Walk:
                TurnSide(range,true);Stroll(range);TurnSide(range,false);
                sequence.Clip(Wave,"01",165);sequence.Clip(Wave,"2323",230);sequence.Clip(Wave,"10",180);
                TurnSide(-range,true);Stroll(-range);TurnSide(-range,false);
                break;
            case Look:
                sequence.Clip(Turn,"01",135);sequence.Clip(Look,"23",145);
                sequence.Add(Look,0,340);sequence.Add(Look,1,250);
                sequence.Clip(Breeze,"0123",215);
                if(random.Next(2)==0){
                    sequence.Add(Glance,0,165);
                    sequence.Add(Glance,2,245);sequence.Add(Glance,3,760);sequence.Add(Glance,2,265);
                    sequence.Add(Glance,0,170);
                    sequence.Add(Look,1,180);sequence.Clip(Breeze,"2103",175);
                }else{
                    sequence.Clip(Breeze,"0123",245);
                }
                sequence.Add(Look,0,450);
                sequence.Clip(Look,"32",155);sequence.Clip(Turn,"10",155);
                break;
            case OutsidePhone:
                sequence.Clip(OutsidePhone,"012",180);sequence.Add(OutsidePhone,3,500);
                sequence.Add(Scroll,0,340);sequence.Add(Scroll,1,770);
                if(random.Next(2)==0){sequence.Add(Scroll,0,270);sequence.Add(Scroll,3,630);}
                sequence.Add(Scroll,2,620);sequence.Add(Scroll,3,510);
                sequence.Clip(OutsidePhone,"210",185);
                break;
            case Stretch:
                // One yawn, then relax with the mouth closed. Keep the original total duration.
                sequence.Add(Stretch,0,100);sequence.Add(Stretch,1,160);sequence.Add(Stretch,2,130);sequence.Add(Stretch,3,210);
                sequence.Add(YawnPeak,0,280);sequence.Add(YawnPeak,1,240);sequence.Add(YawnPeak,2,350);sequence.Add(YawnPeak,3,575);
                sequence.Add(YawnReturn,0,195);sequence.Add(YawnReturn,1,160);sequence.Add(YawnReturn,2,145);sequence.Add(YawnReturn,3,140);
                break;
            case Groom:
                sequence.Add(Groom,3,240);sequence.Add(Groom,1,390);
                sequence.Add(Groom,2,670);sequence.Add(Groom,1,195);sequence.Add(Groom,3,275);
                break;
        }
        sequence.Speed=100;
    }
    void ChinCycle(){
        int tick=random.Next(145,181);
        for(int i=0;i<24;i++)sequence.Add(Chin+i/4,i%4,i==15?random.Next(120,165):tick);
    }

    // The elbow follows the same drawn arc in both directions.
    void RaisePalm(){
        sequence.Add(Think,3,130);sequence.Add(Think,1,165);
    }
    void LowerPalm(int ms,bool type){
        sequence.Add(Think,1,ms);sequence.Add(Think,3,ms);
        sequence.Add(type?Type:Think,0,ms);
    }
    void SeatedGesture(int state,int action){
        bool quiet=state==Preferences.Ready;
        bool cheek=action==Think || action==Cheek;
        // A resting hand never needs to visit the keys before a gesture.
        // A yawn starts right next to the cheek. A cup and phone sit lower.
        bool reach=quiet && !cheek && action!=Wink;
        if(reach){
            sequence.Add(Think,1,130);
            if(action!=Nap)sequence.Add(Cheek,3,120);
        }
        if(!quiet)sequence.Add(Type,0,105);
        sequence.Speed=options.Duration(state,cheek?Cheek:action);
        switch(action){
            case Wink:
                if(quiet){
                    sequence.Add(Cheek,0,120);sequence.Add(Cheek,1,495);
                    sequence.Add(Cheek,0,170);sequence.Add(Chin,0,205);
                    break;
                }
                sequence.Add(Wink,0,120);sequence.Add(Wink,1,170);sequence.Add(HalfWink,0,120);
                sequence.Add(Wink,2,145);sequence.Clip(HalfWink,"12",175);
                sequence.Add(HalfWink,3,170);sequence.Add(Wink,3,205);
                break;
            case Lean:
                sequence.Clip(Lean,"0123",74);sequence.Clip(Near,"0123",86);
                sequence.Clip(ReadCloser,"0123",255);sequence.Add(Near,3,190);
                sequence.Clip(Near,"210",90);sequence.Clip(Lean,"3210",98);
                break;
            case Nod:
                sequence.Clip(Nod,"0123",95);sequence.Add(Nod,3,100);sequence.Clip(Nod,"210",105);break;
            case Ponder:
                sequence.Clip(Ponder,"012",145);
                sequence.Clip(Ponder,"3333",210);
                sequence.Clip(Ponder,"210",135);break;
            case Coffee:
                sequence.Clip(CupReach,quiet?"123":"0123",135);sequence.Add(Coffee,0,180);sequence.Add(Coffee,1,205);sequence.Add(Coffee,2,160);
                sequence.Clip(Sip,"0123",quiet?260:185);
                sequence.Add(Coffee,1,180);sequence.Add(Coffee,quiet?3:0,quiet?450:195);
                sequence.Clip(CupReach,quiet?"321":"3210",135);
                break;
            case Phone:
                sequence.Clip(TakePhone,quiet?"123":"0123",155);
                sequence.Clip(Phone,"0112121",425);sequence.Add(Phone,0,380);
                sequence.Clip(TakePhone,quiet?"321":"3210",170);break;
            case Daydream:
                sequence.Add(Nap,0,180);sequence.Add(Nap,1,310);sequence.Clip(Daydream,"0123210",295);
                sequence.Add(Nap,1,285);sequence.Add(Nap,0,230);break;
            case Nap:
                if(!quiet)sequence.Add(Nap,0,205);
                sequence.Add(Nap,2,560);
                sequence.Clip(Fold,"0123",235);sequence.Clip(Sleep,"01230123",335);
                sequence.Clip(Fold,"210",205);sequence.Add(Nap,0,195);break;
            case Cheek:
            case Think:
                if(quiet){
                    sequence.Add(Chin+3,2,110);sequence.Add(Cheek,2,600);
                    sequence.Add(Chin+3,2,125);sequence.Add(Chin,0,145);
                }else{
                    RaisePalm();
                    // Extend the thoughtful pause, keeping the blink at its natural pace.
                    for(int i=0;i<24;i++)sequence.Add(Chin+i/4,i%4,i>=14 && i<=16?120:180);
                    LowerPalm(130,true);
                }
                break;
        }
        sequence.Speed=100;
        if(reach){
            sequence.Add(Cheek,3,120);sequence.Add(Think,1,155);
        }else if(!quiet && action==Coffee)sequence.Add(Type,0,120);
    }
    // A prop carried through an interruption stays in the same hand.
    void PresentPhone(bool inHand,int start){
        if(!inHand)sequence.Clip(start,"0123",140);
        else if(AtLap(cell/4,cell%4))sequence.Add(start,3,125);
    }
    static bool AtLap(int row,int f){
        return row==TakePhone && (f==1 || f==2) || row==26 && f==1;
    }
    void MessageReaction(bool inHand=false){
        sequence.Speed=options.tempo;
        PresentPhone(inHand,Message);
        sequence.Clip(25,"012",200);sequence.Add(25,3,475);
        sequence.Speed=100;
        sequence.Add(26,0,options.pause/5);
        for(int i=0;i<4;i++)sequence.Add(Awkward,i,options.pause/5);
        sequence.Speed=options.tempo;
        sequence.Add(25,0,145);sequence.Add(TakePhone,3,135);
        sequence.Clip(26,"123",160);
        sequence.Speed=100;
    }
    static bool HasPhone(int row,int f){
        return row==Phone || row==Tap || row==Fly || row==Send ||
            AtLap(row,f) || (row==TakePhone || row==Message) && f==3 || row==25 ||
            row==Awkward || row==26 && f==0;
    }
    void FinishTask(bool inHand=false){
        sequence.Speed=options.finishTempo;
        PresentPhone(inHand,TakePhone);
        sequence.Add(Send,1,180);sequence.Clip(Tap,"012301",115);
        sequence.Clip(Fly,"0123",120);sequence.Add(Send,2,285);
        sequence.Add(Send,1,155);sequence.Add(Send,3,155);sequence.Clip(TakePhone,"210",135);
        sequence.Add(ReachUp,0,210);sequence.Clip(ReachUp,"123",165);
        sequence.Clip(StretchDesk,"01",165);sequence.Clip(StretchHold,"0123",210);
        sequence.Clip(StretchDesk,"02",175);sequence.Clip(ReachUp,"21",155);
        sequence.Add(StretchDesk,3,235);sequence.Add(ReachUp,0,180);
        sequence.Add(Think,0,175);
        sequence.Speed=100;
    }
    void CloseEyes(int close=42,int pause=88,int open=52){
        sequence.Clip(Blink,"012",close);sequence.Add(Blink,3,pause);sequence.Clip(Blink,"210",open);
    }

    // The gallery plays the very same frames as the live character, with no polling.
    public void Example(int state,int action){
        sequence.Clear();offset=lift=0;facingLeft=false;sequence.Speed=100;
        if(action==Climb){Entrance();RiseFromEdge();sequence.Add(Stand,0,500);return;}
        if(state==Preferences.Free){
            if(action==Stand)StandCycle(false);
            else {sequence.Add(Stand,0,320);OutdoorGesture(action);sequence.Add(Stand,0,590);}
            return;
        }
        if(action==Chin){ChinCycle();return;}
        if(action==Type){for(int i=0;i<3;i++)TypeCycle();return;}
        if(state==Preferences.Ready)sequence.Add(Chin,0,455);
        else sequence.Clip(Type,"0123",120);
        if(action==Message)MessageReaction();
        else if(action==Blink)CloseEyes();
        else if(action==Send)FinishTask();
        else SeatedGesture(state,action);
        if(state==Preferences.Ready)sequence.Add(Chin,0,650);
        else sequence.Clip(Type,"01230",120);
    }
}
