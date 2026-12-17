// Native pixel coordinates used by both offline drawing and live composition.
static class DeskLayout {
    public const int CellSize=362, BadgeX=37, BadgeY=200;
    static readonly int[] entry={144,68,18,0};
    // Index 0 holds furniture for any kick on release. Indices 1-3 accompany
    // the character-only frames of ChairLift. Frame 0 of ChairLift is complete.
    static readonly int[] desk={80,0,29,121};
    static readonly int[] chair={0,0,0,85};
    static readonly int[] liftX={0,18,10,3}, liftY={0,6,1,-2};
    public static int EntryDrop(int frame){ return entry[frame]; }
    public static int CatchDrop(int stage){ return desk[stage]; }
    public static int ChairDrop(int stage){ return chair[stage]; }
    public static int LiftX(int stage){ return liftX[stage]; }
    public static int LiftY(int stage){ return liftY[stage]; }

    public static bool SeatedPlate(int row){
        return row>=Motion.Type && row<=26 && row!=Motion.Scroll && row!=Motion.OutsidePhone
            || Motion.DeskLoop(row);
    }

    // Address physical artwork here. ChairLift 1-3 have no table of their own.
    public static int SupportDrop(int row,int frame){
        if(row==Motion.Table)return EntryDrop(frame);
        if(row==Motion.ChairCatch)return CatchDrop(frame);
        if(SeatedPlate(row) || row==Motion.Sit || row==Motion.Lower ||
            row==Motion.Settle || row==Motion.ChairLift && frame==0)return 0;
        return -1;
    }

    public static int BadgeDrop(int row,int frame){
        if(row==Motion.Table)return EntryDrop(frame);
        if(row==Motion.ChairCatch)return CatchDrop(0);
        if(row==Motion.ChairLift && frame>0)return CatchDrop(frame);
        return 0;
    }
}
