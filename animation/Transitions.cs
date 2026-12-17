using System;

// Enter, reverse, interrupt and return from the currently displayed pose.
partial class Motion {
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
            sequence.Add(id/4,id%4,dragPath?32:brisk?(step<4?35:42):step<4?65:step<8?110:step<12?135:145);
        }
    }
    public void Grab(){
        changing=reading=celebrating=false;sequence.Clear();lift=0;mode="drag";
        desk=false;offset=0;resumeSeat=-1;
        int at=Array.IndexOf(seatPath,cell),row=cell/4,f=cell%4;
        if(row==Hover || row==ChairCatch){
            // Keep the foot that was extended when the user caught her again.
            KickCycle(KickOrder.IndexOf((char)('0'+f))+(row==Hover?1:0));
            return;
        }
        if(row==ChairLift){
            for(int i=f+1;i<4;i++)sequence.Add(ChairLift,i,36);
            return;
        }
        if(at>=0 && row!=Lower && row!=Settle){
            // A grab before she actually sits is still a standing pickup.
            SeatPath(at,-1,true);
        }else if(!Standing(row) && !Entering){
            // Release the wrist or finish putting away a prop. The knees
            // are still bent as the hands open. Never route via Stand/Lift.
            if(Resting(row) || row==Think && f==2 || row==Cheek && f!=3 || cell==Settle*4+3){
                sequence.Add(Think,1,34);
            }else if(at<0 && row!=Done && cell!=Think*4+1){
                sequence.Speed=75;ReturnHands(true);sequence.Speed=100;
            }
            if(cell!=Done*4+1)sequence.Add(Done,1,34);
            sequence.Clip(ChairLift,"0123",36);
            return;
        }else if(row!=Lift && row!=Land){
            // Grabbing a walking pet establishes a new anchor at the cursor.
            // Finish only the visible gesture, not the trip back to her old spot.
            sequence.Speed=30;FinishGesture();sequence.Speed=100;
        }
        int start=row==Lift?f+1:row==Land?4-f:0;
        for(int i=start;i<4;i++)sequence.Add(Lift,i,34);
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
            if(row==Hover)sequence.Add(ChairCatch,f,52);
            for(int i=row==ChairLift?f-1:2;i>=0;i--)sequence.Add(ChairLift,i,i==0?60:48);
            if(row!=ChairLift || f>0)sequence.Add(Done,2,85);
            sequence.Add(Done,1,55);
            if(next=="")sequence.Add(Think,1,92);
            else sequence.Add(Type,1,55);
        }else if(row==Lift || row==Hover || row==Land || row==ChairLift || row==ChairCatch){
            // Codex may have closed during a drag. Only use the floor then.
            if(row==ChairLift)for(int i=f+1;i<4;i++)sequence.Add(ChairLift,i,36);
            if((row==Hover || row==ChairCatch) && (f==1 || f==2))sequence.Add(Hover,3,50);
            int start=row==Lift?3-f:row==Land?f+1:0;
            for(int i=start;i<4;i++)sequence.Add(Land,i,52);
        }else if(!Standing(row) && !Entering){
            desk=true;
            if(Resting(row))mode="";
            else ReturnHands(true);
        }else {sequence.Speed=35;FinishGesture();sequence.Speed=100;}
    }

    // Put objects away and come back through a familiar pose before changing tasks.
    void ReturnHands(bool urgent){
        int row=cell/4,f=cell%4,ms=urgent?42:105;
        if(row==Cheek && f==3){
            if(!urgent)sequence.Add(Think,3,ms);
            return;
        }
        if(Resting(row) || row==Cheek || row==Think && f==2){
            LowerPalm(ms,!urgent);return;
        }else if(row==Think && f==1)sequence.Add(Think,3,ms);
        else if(row==Wink || row==HalfWink){
            if(row==HalfWink && (f==1 || f==2) || row==Wink && f==2)sequence.Add(HalfWink,3,ms);
            if(row==HalfWink || f==2)sequence.Add(Wink,3,ms);
        }else if(row==Blink){
            for(int i=f-1;i>=0;i--)sequence.Add(Blink,i,ms);
        }else if(row==ReadCloser || row==Near || row==Lean){
            int at=row==ReadCloser?7:row==Near?4+f:f;
            for(int n=at-(urgent?2:1);n>0;n-=urgent?2:1)sequence.Add(n>=4?Near:Lean,n%4,urgent?42:72);
            if(at>0)sequence.Add(Lean,0,ms);
        }else if(row==Ponder || row==Nod){
            for(int i=f-1;i>=0;i--)sequence.Add(row,i,ms);
        }else if(row==CupReach || row==Coffee || row==Sip){
            int at=row==Sip?7:row==Coffee?4+(f==3?0:f):f;
            for(int n=at-1;n>=0;n-=urgent?2:1)sequence.Add(n>=4?Coffee:CupReach,n%4,ms);
        }else if(row==ReachUp || row==StretchDesk || row==StretchHold){
            int at=row==StretchHold?6:row==StretchDesk?(f<2?4+f:f==2?3:1):f;
            for(int i=at-1;i>=0;i-=urgent && i>=3?2:1)
                sequence.Add(i>=4?StretchDesk:ReachUp,i%4,ms);
        }else if(HasPhone(row,f)){
            if(!AtLap(row,f) && row!=TakePhone && row!=Message)sequence.Add(TakePhone,3,ms);
            if(!AtLap(row,f))sequence.Add(TakePhone,2,ms);
            if(row!=TakePhone || f!=1)sequence.Add(TakePhone,1,ms);
            sequence.Add(TakePhone,0,ms);
        }else if(row==TakePhone || row==Message || row==26){
            if(row==Message && f==2)sequence.Add(Message,1,ms);
            if(row==Message && f>0)sequence.Add(Message,0,ms);
            else if(row==TakePhone && f>0 || row==26 && f==2)sequence.Add(TakePhone,0,ms);
        }else if(row==Fold || row==Sleep){
            for(int i=row==Sleep?2:f-1;i>=0;i--)sequence.Add(Fold,i,ms);
            sequence.Add(Nap,0,ms);
        }else if(row==Nap || row==Daydream){
            if(row==Daydream)sequence.Add(Nap,1,ms);
            if(row==Nap && f==3)sequence.Add(Nap,2,ms);
            sequence.Add(Nap,0,ms);
        }else if(row==Waiting || (row>=Ask && row<=Fail)){
            for(int i=row==Waiting?2:f-1;i>=0;i--)sequence.Add(row==Waiting?Ask:row,i,ms);
        }
        if(sequence.Count>0 || row==Think && f==3)sequence.Add(Think,0,ms);
    }
    void FinishGesture(){
        int row=cell/4,f=cell%4;
        if(offset!=0){
            int home=-offset;
            if(row==Wave){if(f>=2)sequence.Add(Wave,1,95);sequence.Add(Wave,0,100);}
            if(Math.Abs(home)<12){
                // Settle a partial step without running a full walk cycle in place.
                int toward=facingLeft?-1:1;
                int n=row==Turn?f+1:4;
                for(int i=n-1;i>=0;i--)sequence.Add(Turn,i,90,home*(n-i)/n-home*(n-1-i)/n,0,toward);
            }else{
                bool aligned=facingLeft==(home<0);
                if(row==Turn && aligned){
                    for(int i=f+1;i<4;i++)sequence.Add(Turn,i,95,0,0,home);
                }else if(row!=Walk || !aligned){
                    if(row==Walk)TurnSide(-home,false);
                    if(row==Turn)for(int i=f-1;i>=0;i--)sequence.Add(Turn,i,95,0,0,-home);
                    TurnSide(home,true);
                }
                Stroll(home,row==Walk && aligned?(f+1)%4:0);TurnSide(home,false);
            }
        }else if(row==Walk)TurnSide(facingLeft?-1:1,false);
        else if(row==Wave){
            if(f>=2)sequence.Add(Wave,1,95);
            if(f>=1)sequence.Add(Wave,0,100);
        }else if(Entering || row==Rise){
            if(Entering)for(int i=cell+1;i<120;i++)sequence.Add(i/4,i%4,105);
            for(int i=Entering?0:f+1;i<4;i++)sequence.Add(Rise,i,120);
        }else if(row==Look || row==Glance || row==Breeze){
            if(row==Glance){if(f==3)sequence.Add(Glance,2,115);if(f>=2)sequence.Add(Glance,0,125);}
            if(row==Breeze || row==Glance || f==1)sequence.Add(Look,0,140);
            if(row==Breeze || row==Glance || f<2)sequence.Add(Look,3,100);
            if(row==Breeze || row==Glance || f!=2)sequence.Add(Look,2,100);
            sequence.Clip(Turn,"10",105);
        }else if(row==Scroll || row==OutsidePhone){
            for(int i=row==Scroll?2:f-1;i>=0;i--)sequence.Add(OutsidePhone,i,110);
        }else if(row==Stretch){
            for(int i=f-1;i>=0;i--)sequence.Add(Stretch,i,110);
        }else if(row==YawnPeak || row==YawnReturn){
            // Lower raised arms from the nearest point. Never reopen the mouth.
            int start=row==YawnReturn?f+1:f<2?1:0;
            for(int i=start;i<4;i++)sequence.Add(YawnReturn,i,100);
        }else if(row==Groom){
            if(f==1 || f==2)sequence.Add(Groom,3,165);
        }else if(row==Turn){
            for(int i=f-1;i>=0;i--)sequence.Add(Turn,i,100,0,0,facingLeft?-1:1);
        }else if(row>=Tilt && row<Rise){
            // Finish a partial tilt along the return arc without reversing twice.
            int at=cell-Tilt*4;
            if(at>13 && at<39){
                for(int i=at<22?52-at:Math.Max(30,at+1);i<40;i+=2)sequence.Add(Tilt+i/4,i%4,80);
            }
        }
    }
}
