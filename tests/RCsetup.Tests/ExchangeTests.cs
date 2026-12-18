using RCsetup.Domain;
using RCsetup.Logic;
using Xunit;

namespace RCsetup.Tests;

public class ExchangeTests
{
    [Fact]
    public void TransferCreatesIndependentCopy()
    {
        var t = Chassis.Load("test","universal.json").Template;
        var a = new Setup(Guid.NewGuid(), t.Id, t.Version, new Dictionary<string,string>
            { ["shock_oil_front"]="300 cSt", ["shock_oil_rear"]="250 cSt",
              ["toe_front_per_wheel_deg"]="-1.5" },DateTimeOffset.UtcNow,"Łuki");
        var b = SetupExchange.Read(SetupExchange.Write(a), [t]);
        Assert.NotEqual(a.Id,b.Id);
        Assert.Equal(a.Name,b.Name);
        foreach (var entry in a.Values) Assert.Equal(entry.Value,b.Values[entry.Key]);
    }

    [Theory]
    [InlineData("unknown", "1")]
    [InlineData("pinion_teeth","-3")]
    public void RejectsInvalidFields(string key,string raw)
    {
        var t = Chassis.Load("test","universal.json").Template;
        var a = new Setup(Guid.NewGuid(),t.Id,t.Version,new Dictionary<string,string>{{key,raw}}, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidDataException>(() => SetupExchange.Read(SetupExchange.Write(a), [t]));
    }
}
