using System;

// The drag threshold uses physical desktop coordinates, so following the pointer with the window cannot hide a drag.
public sealed class TapGesture
{
    public enum Result { None, Tap, Drag }
    public bool Pending {get; private set;}
    float startX,startY,startTime,radius;
    public void Begin(float x,float y,float now,float tolerance)
    {
        startX=x;startY=y;startTime=now;radius=tolerance;Pending=true;
    }
    public void Cancel() {Pending=false;}
    public Result Step(float x,float y,float now,bool held,bool released)
    {
        if(!Pending)return Result.None;
        float dx=x-startX,dy=y-startY;
        if(dx*dx+dy*dy>radius*radius || now-startTime>.36f) {
            Pending=false;
            return held && !released ? Result.Drag : Result.None;
        }
        if(released){Pending=false;return Result.Tap;}
        if(!held)Pending=false;
        return Result.None;
    }
}
