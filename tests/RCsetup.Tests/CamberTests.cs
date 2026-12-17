using System.Numerics;
using RCsetup.Logic;
using Xunit;

public class CamberTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-7)]
    [InlineData(4)]
    public void CorrectsReferenceAndRejectsMovement(double target)
    {
        var meter = new CamberMeter();
        void Hold(double degrees)
        {
            double a = degrees * Math.PI / 180;
            for (int i = 0; i <= 16; i++)
                meter.Add(i * 50, new Vector3(0, (float)Math.Cos(a), (float)-Math.Sin(a)), 0);
        }
        Hold(6);
        Assert.False(meter.SetZero());
        Hold(1);
        Assert.Null(meter.Camber);
        Assert.True(meter.SetZero());
        Assert.Null(meter.Camber);
        Hold(target + 1);
        Assert.Equal(target, meter.Camber!.Value, 3);
        meter.Add(850, Vector3.UnitY, .2f);
        Assert.Null(meter.Camber);
        Hold(0);
        meter.Add(1200, Vector3.UnitY, 0);
        Assert.Null(meter.Camber);
        Hold(0);
        meter.Add(850, Vector3.UnitX, 0);
        Assert.Null(meter.Camber);
    }
}
