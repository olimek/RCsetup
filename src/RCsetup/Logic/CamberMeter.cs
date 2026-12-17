using System.Numerics;

namespace RCsetup.Logic;

public sealed class CamberMeter
{
    private readonly Queue<(long Time, double Angle)> samples = new();
    private double? zero;
    public double? Reading { get; private set; }
    public double? Camber => Reading - zero;
    public bool Calibrated => zero.HasValue;

    private long? deadline;
    public bool Pending => deadline.HasValue;
    public bool TimedOut { get; private set; }

    public void RequestZero(long now)
    {
        zero = null;
        TimedOut = false;
        deadline = now + 5000;
        ResetWindow();
    }

    public void CancelZero() => deadline = null;

    public void CheckZero(long now)
    {
        if (deadline is not long end) return;
        if (now >= end)
        {
            deadline = null;
            TimedOut = true;
        }
        else if (SetZero()) deadline = null;
    }

    public void ResetWindow()
    {
        samples.Clear();
        Reading = null;
    }

    public bool SetZero()
    {
        if (Reading is not double a || Math.Abs(a) > 3) return false;
        zero = a;
        ResetWindow();
        return true;
    }

    // Portrait, screen outward. A wheel tilted inward at the top has negative camber.
    public void Add(long ms, Vector3 g, float speed)
    {
        if (!float.IsFinite(g.Length()) || g.Length() is < .97f or > 1.03f ||
            g.Y < .85f || Math.Abs(g.X) > .05f || !float.IsFinite(speed) || Math.Abs(speed) > .04f)
        {
            ResetWindow();
            return;
        }
        if (samples.Count > 0 && (ms - samples.Last().Time is > 200 or < 0)) ResetWindow();
        samples.Enqueue((ms, -Math.Atan2(g.Z, g.Y) * 180 / Math.PI));
        while (ms - samples.Peek().Time > 800) samples.Dequeue();
        Reading = samples.Count >= 8 && ms - samples.Peek().Time >= 600 &&
            samples.Max(x => x.Angle) - samples.Min(x => x.Angle) <= .3
            ? samples.Average(x => x.Angle) : null;
    }
}
