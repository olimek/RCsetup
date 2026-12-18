using System.Numerics;
using RCsetup.Logic;
using Xunit;

namespace RCsetup.Tests;

public class OrientationFusionTests
{
    [Fact]
    public void AlignsGravityForDifferentPhoneOrientations()
    {
        foreach (var g in new[] { Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitY })
        {
            var fusion = new OrientationFusion();
            fusion.Acceleration(g * 9.80665f, 0);
            var rotated = Vector3.Transform(g, fusion.Orientation!.Value);
            Assert.InRange(Vector3.Distance(rotated, Vector3.UnitZ), 0, .0001);
        }
    }

    [Fact]
    public void IntegratesAQuarterTurnAndBack()
    {
        var f = new OrientationFusion();
        f.Acceleration(Vector3.UnitZ * 9.80665f, 0);
        f.AngularVelocity(Vector3.Zero, 0);
        for (int i = 1; i <= 100; i++) { f.Acceleration(Vector3.UnitZ * 9.80665f, i * .01); f.AngularVelocity(Vector3.UnitZ * (MathF.PI / 2), i * .01); }
        Assert.InRange(CasterMath.Sweep(Quaternion.Identity, f.Orientation!.Value, Vector3.UnitX), 89.9, 90.1);
        for (int i = 101; i <= 200; i++) { f.Acceleration(Vector3.UnitZ * 9.80665f, i * .01); f.AngularVelocity(-Vector3.UnitZ * (MathF.PI / 2), i * .01); }
        Assert.InRange(CasterMath.Difference(Quaternion.Identity, f.Orientation!.Value), 0, .1);
    }

    [Fact]
    public void RejectsInterruptedGyroscopeAndInvalidAcceleration()
    {
        var f = new OrientationFusion();
        f.Acceleration(Vector3.Zero, 0);
        Assert.Null(f.Orientation);
        f.Acceleration(Vector3.UnitZ * 9.80665f, .1);
        f.AngularVelocity(Vector3.Zero, .1);
        f.AngularVelocity(Vector3.Zero, 1);
        Assert.True(f.Interrupted);
        Assert.Null(f.Orientation);
    }
}
