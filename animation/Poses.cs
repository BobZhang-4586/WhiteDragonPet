// Persistent IDs used by motion, settings, the sprite builder and preview tools.
partial class Motion {
    public const int Climb=0,Sit=1,Turn=2,Walk=3,Look=4,Wave=5,Type=6,Wink=7,Cheek=8,Scroll=9,Blink=10,
        Think=11,Coffee=12,Phone=13,Nap=14,Ask=15,Done=16,Fail=17,CupReach=18,TakePhone=20,Fold=21,Sleep=22,Waiting=23,Message=24,Stand=30,IdleBlink=36,Tilt=40,OutsidePhone=19,
        Rise=50,Stretch=51,Groom=52,TurnLeft=53,WalkLeft=54,Glance=55,Lower=56,Settle=57,Table=58,Breeze=59,Lift=60,Hover=61,Land=62,Chin=63,Nod=69,Lean=70,Ponder=71,Near=72,ReadCloser=73,HalfWink=74,Awkward=75,Sip=76,Daydream=77;
    public const int Send=78,ReachUp=79,StretchDesk=80,StretchHold=81,Tap=82,Fly=83;
    public const int ChairLift=84,ChairCatch=85,YawnPeak=86,YawnReturn=87;
    public static bool DeskLoop(int row){return row>=Chin && row<=Fly;}
    public static bool Resting(int row){return row>=Chin && row<Chin+6;}
    public static bool IsIdle(int row){return row>=Stand && row<Rise;}
    public static bool Standing(int row){
        return row==YawnPeak || row==YawnReturn || (row>=Lift && row<=Land) || row==Breeze || (row>=Stand && row<=Glance) || (row>=Turn && row<=Wave) || row==OutsidePhone || row==Scroll;
    }
    internal static int Sheet(int row,bool left){
        if(left && row==Turn)return TurnLeft;
        if(left && row==Walk)return WalkLeft;
        return row;
    }

    // The first twelve logical tilt frames share standing artwork.
    public static int ResourceRow(int row){
        return row>=Tilt && row<Tilt+3 ? Stand+row-Tilt : row;
    }
    public static bool HasStrip(int row){
        return row>=Sit && row<=YawnReturn && ResourceRow(row)==row;
    }
}
