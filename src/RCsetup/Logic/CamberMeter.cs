using RCsetup.Domain;
using System.Numerics;

namespace RCsetup.Logic;

public sealed class CamberMeter
{
    private readonly Queue<(long Time, double Angle)> samples = new();
    private double? zero;
    public double? Reading { get; private set; }
    public double? Camber => Pending ? null : Reading - zero;
    private double? filtered;
    private long filteredAt;

    // Visual feedback only. Never used to calibrate or save a reading.
    public void Track(long ms, Vector3 g)
    {
        if (!float.IsFinite(g.Length()) || g.Y < .35f) return;
        var raw = -Math.Atan2(g.Z, g.Y) * 180 / Math.PI;
        long dt = ms - filteredAt;
        filtered = filtered is double old && dt is >= 0 and <= 250
            ? old + (raw - old) * (1 - Math.Exp(-Math.Max(1L, dt) / 110.0))
            : raw;
        filteredAt = ms;
    }

    public double? Display(long now) => now - filteredAt is >= 0 and <= 250
        ? filtered - (zero ?? 0) : null;

    public void ZeroFromButton(long now)
    {
        if (!SetZero()) RequestZero(now);
        else TimedOut = false;
    }
    public bool Calibrated => zero.HasValue;

    public const float MotionLimit = .15f;
    public const double ReferenceLimit = 5;
    public double? Preview { get; private set; }
    public string Hint { get; private set; } = Messages.T("Czekam na próbki.", "Waiting for samples.");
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
        Preview = null;
        Hint = Messages.T("Czekam na próbki.", "Waiting for samples.");
        samples.Clear();
        Reading = null;
    }

    public bool SetZero()
    {
        if (Reading is not double a || Math.Abs(a) > ReferenceLimit) return false;
        zero = a;
        ResetWindow();
        return true;
    }

    // Portrait, screen outward. A wheel tilted inward at the top has negative camber.
    public void Add(long ms, Vector3 g, float speed)
    {
        var magnitude = g.Length();
        var reason = !float.IsFinite(magnitude) || magnitude is < .90f or > 1.10f
            ? Messages.T("Odłóż telefon na stabilne podparcie.", "Put the phone on a stable support.")
            : g.Y < .80f || Math.Abs(g.X) > .18f ? Messages.T("Trzymaj telefon pionowo, wybraną krawędzią w pionie. Wyrównaj boki.", "Hold the phone upright, chosen edge vertical. Level the sides.")
            : !float.IsFinite(speed) || Math.Abs(speed) > MotionLimit ? "Wykryto ruch telefonu." : null;
        if (reason != null)
        {
            ResetWindow();
            Hint = reason;
            return;
        }
        if (samples.Count > 0 && (ms - samples.Last().Time is > 250 or < 0)) ResetWindow();
        double angle = -Math.Atan2(g.Z, g.Y) * 180 / Math.PI;
        Preview = angle - (zero ?? 0);
        samples.Enqueue((ms, angle));
        while (ms - samples.Peek().Time > 750 || samples.Count > 128) samples.Dequeue();
        Reading = null;
        Hint = Messages.T("Zbieram próbki…", "Collecting samples…");
        if (samples.Count < 5 || ms - samples.Peek().Time < 350) return;

        var values = samples.Select(s => s.Angle).ToArray();
        int half = values.Length / 2;
        double drift = Math.Abs(values.Take(half).Average() - values.TakeLast(half).Average());
        Array.Sort(values);
        int trim = values.Length / 8;
        double span = values[values.Length - 1 - trim] - values[trim];
        if (span > 1.2 || drift > .45 || Math.Abs(angle - values[half]) > 1.2)
        {
            Hint = $"Ustabilizuj telefon. Rozrzut {span:F1}°, zmiana {drift:F1}°.";
            return;
        }
        Reading = values.Skip(trim).Take(values.Length - 2 * trim).Average();
        Hint = Math.Abs(Reading.Value) > ReferenceLimit ? "Wzorzec poza zakresem ±5°." : "Odczyt stabilny.";
    }
}

public enum ContactFace { Back, Left, Right, Top, Bottom }

public sealed class CamberCapture
{
    public static Vector3 Project(Vector3 g, ContactFace face) => face switch
    {
        ContactFace.Left => new(g.Z, g.Y, g.X),
        ContactFace.Right => new(g.Z, g.Y, -g.X),
        ContactFace.Top => new(g.Z, g.X, -g.Y),
        ContactFace.Bottom => new(g.Z, g.X, g.Y),
        _ => g
    };

    public double? First { get; private set; }
    public double? Held { get; private set; }
    public double? Difference => First is double a && Held is double b ? Math.Abs(a - b) : null;

    public void Hold(double degrees)
    {
        if (Held == null && double.IsFinite(degrees)) Held = degrees;
    }

    public void Repeat()
    {
        First = Held;
        Held = null;
    }

    public void Clear() => First = Held = null;
}
