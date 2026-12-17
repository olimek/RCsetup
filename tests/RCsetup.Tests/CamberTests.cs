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

    [Fact]
    public void TapMotionDoesNotCancelZeroAndOldSamplesCannotBeSaved()
    {
        var m = new CamberMeter();
        for (int i = 0; i <= 800; i += 50) m.Add(i, Vector3.UnitY, 0);
        m.RequestZero(810);
        m.CheckZero(820);
        Assert.True(m.Pending);
        m.Add(850, Vector3.UnitY, .3f);
        for (int i = 900; i <= 1700; i += 50) m.Add(i, Vector3.UnitY, 0);
        m.CheckZero(1710);
        Assert.True(m.Calibrated);
        Assert.False(m.Pending);
        Assert.Null(m.Camber);
        for (int i = 1750; i <= 2550; i += 50) m.Add(i, Vector3.UnitY, 0);
        Assert.Equal(0d, m.Camber!.Value);
        m.RequestZero(2600);
        m.CheckZero(7600);
        Assert.True(m.TimedOut);
        Assert.False(m.Pending);
        Assert.False(m.Calibrated);
        m.RequestZero(7800);
        Assert.False(m.TimedOut);
        m.CancelZero();
        Assert.False(m.Pending);
    }

    [Fact]
    public void HandlesHandTremorAtTenHzButRejectsDrift()
    {
        var meter = new CamberMeter();
        meter.RequestZero(0);
        for (int i = 0; i <= 4; i++)
            meter.Add(i * 100, new Vector3(.08f, 1, i % 2 == 0 ? .006f : -.006f), .07f);
        meter.CheckZero(410);
        Assert.True(meter.Calibrated);
        for (int i = 0; i < 8; i++)
            meter.Add(500 + i * 100, new Vector3(0, 1, i * .006f), 0);
        Assert.Null(meter.Camber);
        Assert.NotNull(meter.Preview);
        meter.Add(1300, Vector3.UnitY, .25f);
        Assert.Null(meter.Preview);
    }

    [Fact]
    public void DisplaySurvivesMotionButCannotBeSavedOrUsedAsZero()
    {
        var m = new CamberMeter();
        m.Track(100, Vector3.UnitY);
        m.Track(200, new Vector3(0, 1, .1f));
        m.ResetWindow();
        Assert.InRange(m.Display(200)!.Value, -5d, -1d);
        m.ZeroFromButton(200);
        Assert.True(m.Pending);
        Assert.Null(m.Camber);
        Assert.Null(m.Display(451));
    }

    [Fact]
    public void ButtonUsesStableReferenceImmediately()
    {
        var m = new CamberMeter();
        for (int i = 0; i <= 5; i++)
        {
            var g = new Vector3(0, 1, .04f);
            m.Track(i * 100, g);
            m.Add(i * 100, g, 0);
        }
        m.ZeroFromButton(500);
        Assert.True(m.Calibrated);
        Assert.False(m.Pending);
        Assert.Equal(0d, m.Display(500)!.Value, 4);
        Assert.Null(m.Camber);
    }

    [Theory]
    [InlineData(ContactFace.Left, .1f, 0f)]
    [InlineData(ContactFace.Right, -.1f, 0f)]
    [InlineData(ContactFace.Back, 0f, .1f)]
    public void InwardTiltIsNegative(ContactFace face, float x, float z)
    {
        var meter = new CamberMeter();
        for (int i = 0; i <= 5; i++)
            meter.Add(i * 100, CamberCapture.Project(new Vector3(x, 1, z), face), 0);
        Assert.Equal(-5.71, meter.Reading!.Value, 2);
    }

    [Fact]
    public void HoldsUntilReleasedAndComparesTwoIndependentReadings()
    {
        var c = new CamberCapture();
        c.Hold(-3);
        c.Hold(2);
        Assert.Equal(-3d, c.Held!.Value);
        c.Repeat();
        Assert.Null(c.Held);
        c.Hold(-3.3);
        Assert.Equal(.3, c.Difference!.Value, 3);
        c.Clear();
        Assert.Null(c.First);
        Assert.Null(c.Held);
    }
}
