using System.Numerics;

namespace RCsetup.Logic;

// Rotations map the phone's axes to the sensor's gravity-aligned frame.
public static class CasterMath
{
    const double RadToDeg = 180.0 / Math.PI;

    public static double Sweep(Quaternion reference, Quaternion current, Vector3? contactNormal = null)
    {
        var a = Vector3.Transform(contactNormal ?? Vector3.UnitZ, reference);
        var b = Vector3.Transform(contactNormal ?? Vector3.UnitZ, current);
        a.Z = b.Z = 0;
        if (a.LengthSquared() < .25f || b.LengthSquared() < .25f) return double.NaN;
        a = Vector3.Normalize(a); b = Vector3.Normalize(b);
        return Math.Atan2(Vector3.Cross(a, b).Z, Vector3.Dot(a, b)) * RadToDeg;
    }

    public static double Difference(Quaternion a, Quaternion b)
    {
        double dot = Math.Clamp(Math.Abs(Quaternion.Dot(a, b)), 0, 1);
        return 2 * Math.Acos(dot) * RadToDeg;
    }

    // The phone's back touches the outside of the selected tyre, screen facing out.
    // Positive caster means the top of the steering axis is toward the rear.
    public static double? Calculate(Quaternion reference, Quaternion first, Quaternion second, bool left, Vector3? contactNormal = null)
    {
        double a = Sweep(reference, first, contactNormal), b = Sweep(reference, second, contactNormal);
        if (!double.IsFinite(a) || !double.IsFinite(b) || a * b >= 0 ||
            Math.Abs(a) < 14 || Math.Abs(b) < 14 || Math.Abs(a) > 27 || Math.Abs(b) > 27 ||
            Math.Abs(Math.Abs(a) - Math.Abs(b)) > 5) return null;
        var rotation = Quaternion.Normalize(second * Quaternion.Inverse(first));
        var axis = new Vector3(rotation.X, rotation.Y, rotation.Z);
        if (axis.LengthSquared() < .01f) return null;
        axis = Vector3.Normalize(axis);
        if (axis.Z < 0) axis = -axis;
        if (axis.Z < .5f) return null;
        var outward = Vector3.Transform(contactNormal ?? Vector3.UnitZ, reference);
        outward.Z = 0;
        if (outward.LengthSquared() < .25f) return null;
        outward = Vector3.Normalize(outward);
        var forward = Vector3.Cross(outward, Vector3.UnitZ) * (left ? 1 : -1);
        var caster = Math.Atan2(-Vector3.Dot(axis, forward), axis.Z) * RadToDeg;
        return double.IsFinite(caster) && Math.Abs(caster) <= 45 ? caster : null;
    }
}
