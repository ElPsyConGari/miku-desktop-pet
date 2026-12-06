using System;

class GazeRangeTests
{
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }

    static GazeTarget Look(float x, float y, float scale)
    {
        return GazeRange.Evaluate(x * scale, y * scale, 100 * scale, 230 * scale,
                                  100 * scale, 30 * scale, 200 * scale);
    }

    static void Main()
    {
        Check(Look(100,230,1).Weight == 1 && Look(100,230,1).Yaw == 0, "face center");
        Check(Look(132,270,1).Pitch > 8 && Look(132,270,1).Yaw > 3, "upper right");
        Check(Look(30,180,1).Yaw < -8, "left side");
        Check(Look(100,30,1).Pitch >= -8, "feet cause only a slight downward glance");
        Check(Look(800,-300,1).Weight == 0, "far across desktop is ignored");
        Check(Look(100,365,1).Weight == 0, "above the upper boundary");
        var edge = Look(188,180,1);
        Check(edge.Weight > 0 && edge.Weight < 1, "soft boundary");
        Check(Math.Abs(edge.Weight - Look(188,180,1.5f).Weight) < .001, "scales with pet height");
        Check(GazeRange.Evaluate(580,270,548,230,548,30,200).Pitch == Look(132,270,1).Pitch, "moving the pet moves its range");
    }
}
