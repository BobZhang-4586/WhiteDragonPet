using System;
using System.Collections.Generic;

// Frame durations are fixed when queued. A later tempo change only affects new frames.
sealed class Timeline {
    public struct Frame { public int cell,ms,dx,dy; public bool left; }
    readonly Queue<Frame> frames=new Queue<Frame>(112);
    public int Speed=100;
    public int Count { get { return frames.Count; } }
    public void Clear(){ frames.Clear(); }
    public Frame Dequeue(){ return frames.Dequeue(); }

    public int NextAtlas(int current){
        foreach(var item in frames){
            int row=Motion.Sheet(item.cell/4,item.left);
            if(row!=current)return row;
        }
        return -1;
    }
    public void Add(int row,int frame,int ms,int dx=0,int dy=0,int direction=0){
        if(frame<0 || frame>=4 || row<Motion.Sit || row>Motion.YawnReturn || ms<=0)
            throw new ArgumentOutOfRangeException("frame","Invalid row, frame or duration.");
        frames.Enqueue(new Frame{
            cell=4*row+frame, ms=Math.Max(30,(ms*Speed+50)/100),
            dx=dx, dy=dy, left=direction<0
        });
    }
    public void Clip(int row,string frames,int ms){
        foreach(char c in frames)Add(row,c-'0',ms);
    }
}
