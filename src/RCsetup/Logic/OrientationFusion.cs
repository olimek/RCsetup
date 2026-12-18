using System.Numerics;

namespace RCsetup.Logic;

// Integrates device-frame gyroscope rates and corrects tilt using gravity.
// Heading is relative and necessarily drifts; it cannot be corrected without
// an external reference. All timestamps are monotonic seconds.
public sealed class OrientationFusion
{
    public Quaternion? Orientation { get; private set; }
    public bool Interrupted { get; private set; }
    double? lastGyro, lastAccel;
    const float G = 9.80665f;

    public void Acceleration(Vector3 value, double time)
    {
        if (Interrupted || !double.IsFinite(time)) return;
        float length = value.Length();
        if (!float.IsFinite(length) || length < .85f * G || length > 1.15f * G) return;
        Vector3 gravity = value / length;
        if (Orientation is not Quaternion q)
        {
            Orientation = Between(gravity, Vector3.UnitZ);
            lastAccel = time;
            return;
        }
        double dt = lastAccel is double prev ? time - prev : 0;
        lastAccel = time;
        if (dt <= 0 || dt > .5) return;
        var worldGravity = Vector3.Transform(gravity, q);
        var error = Between(worldGravity, Vector3.UnitZ);
        // Two-second time constant: correct roll/pitch, not yaw.
        float gain = (float)(1 - Math.Exp(-dt / 2));
        Orientation = Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, error, gain) * q);
    }

    public void AngularVelocity(Vector3 rate, double time)
    {
        if (Interrupted || !double.IsFinite(time) || !float.IsFinite(rate.Length())) return;
        if (Orientation is not Quaternion q) { lastGyro = null; return; }
        if (lastAccel is not double gravityTime || time - gravityTime > 1)
        { Interrupted = true; Orientation = null; return; }
        if (lastGyro is not double previous) { lastGyro = time; return; }
        double dt = time - previous;
        if (dt <= 0) return;
        lastGyro = time;
        // Do not silently rebase after a missing interval: a stored reference
        // would otherwise appear valid while its yaw is unknown.
        if (dt > .5) { Interrupted = true; Orientation = null; return; }
        float speed = rate.Length();
        if (speed > 0)
        {
            var delta = Quaternion.CreateFromAxisAngle(rate / speed, (float)(speed * dt));
            Orientation = Quaternion.Normalize(q * delta);
        }
    }

    static Quaternion Between(Vector3 from, Vector3 to)
    {
        float d = Math.Clamp(Vector3.Dot(from, to), -1f, 1f);
        if (d < -.99999f)
        {
            var axis = Vector3.Cross(from, Vector3.UnitX);
            if (axis.LengthSquared() < .0001f) axis = Vector3.Cross(from, Vector3.UnitY);
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI);
        }
        var v = Vector3.Cross(from, to);
        return Quaternion.Normalize(new Quaternion(v, 1 + d));
    }
}
