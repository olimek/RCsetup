using System.Numerics;
using RCsetup.Logic;
using Xunit;

namespace RCsetup.Tests;

public class CasterTests
{
    static Quaternion Turn(Vector3 axis, double degrees) => Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), (float)(degrees * Math.PI / 180));

    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 10)]
    [InlineData(true, -7)]
    [InlineData(false, -7)]
    public void RecoversCasterForBothWheels(bool left, double caster)
    {
        // Phone +Z points outward, +Y points up.
        var initial = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(Math.PI / 2));
        var outward = Vector3.Transform(Vector3.UnitZ, initial);
        var forward = Vector3.Cross(outward, Vector3.UnitZ) * (left ? 1 : -1);
        var axis = Vector3.UnitZ - forward * (float)Math.Tan(caster * Math.PI / 180) + outward * .15f;
        var first = Turn(axis, -20) * initial;
        var second = Turn(axis, 20) * initial;
        var result = CasterMath.Calculate(initial, first, second, left);
        Assert.NotNull(result);
        Assert.InRange(result.Value, caster - .05, caster + .05);
    }

    [Fact]
    public void RejectsSameSideAndInsufficientSweep()
    {
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(Math.PI / 2));
        Assert.Null(CasterMath.Calculate(q, Turn(Vector3.UnitZ, 5) * q, Turn(Vector3.UnitZ, 20) * q, true));
        Assert.Null(CasterMath.Calculate(q, Turn(Vector3.UnitZ, -5) * q, Turn(Vector3.UnitZ, 5) * q, true));
    }

    [Fact]
    public void QuaternionSignDoesNotAffectReturnCheck()
    {
        var q = Quaternion.Identity;
        Assert.InRange(CasterMath.Difference(q, new Quaternion(0, 0, 0, -1)), 0, .001);
    }
}
