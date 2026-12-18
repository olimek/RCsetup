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
              ["toe_front_per_wheel_deg"]="-1.5" },DateTimeOffset.UtcNow,"Łuki", "Michał Żółć");
        var b = SetupExchange.Read(SetupExchange.Write(a), [t]);
        Assert.NotEqual(a.Id,b.Id);
        Assert.Equal(a.Name,b.Name);
        Assert.Equal(a.Author,b.Author);
        foreach (var entry in a.Values) Assert.Equal(entry.Value,b.Values[entry.Key]);
    }

    [Fact]
    public void TransferPreservesUnicodeZerosAndOptionalFields()
    {
        var template = Chassis.Load("test", "universal.json").Template;
        var values = new Dictionary<string, string>
        {
            ["chassis_model"] = "Yokomo YD-2",
            ["camber_front_deg"] = "0",
            ["toe_front_per_wheel_deg"] = "-1.5",
            ["spring_front"] = "Miękka",
            ["shock_oil_front"] = "300 cSt",
            ["track_surface"] = "Beton"
        };
        var original = new Setup(Guid.NewGuid(), template.Id, template.Version, values,
            DateTimeOffset.UtcNow, "Łuki • test");
        var copy = SetupExchange.Read(SetupExchange.Write(original), [template]);
        Assert.Equal(original.TemplateId, copy.TemplateId);
        Assert.Equal(original.TemplateVersion, copy.TemplateVersion);
        Assert.Equal(original.Name, copy.Name);
        Assert.Equal(values.Count, copy.Values.Count);
        foreach (var pair in values) Assert.Equal(pair.Value, copy.Values[pair.Key]);
        Assert.False(copy.Values.ContainsKey("shock_oil_rear"));
    }

    [Fact]
    public void ImportsOlderPacketWithoutAuthor()
    {
        var template = Chassis.Load("test", "universal.json").Template;
        var original = new Setup(Guid.NewGuid(), template.Id, template.Version,
            new Dictionary<string, string>(), DateTimeOffset.UtcNow, "Starszy");
        var packet = System.Text.Json.Nodes.JsonNode.Parse(SetupExchange.Write(original))!.AsObject();
        packet.Remove("author");
        Assert.Equal("", SetupExchange.Read(packet.ToJsonString(), [template]).Author);
    }

    [Fact]
    public void RejectsOverlongAuthor()
    {
        var template = Chassis.Load("test", "universal.json").Template;
        var original = new Setup(Guid.NewGuid(), template.Id, template.Version,
            new Dictionary<string, string>(), DateTimeOffset.UtcNow, "Test", new string('A', 81));
        Assert.Throws<InvalidDataException>(() => SetupExchange.Read(SetupExchange.Write(original), [template]));
    }

    [Fact]
    public void RejectsUnsupportedTemplateVersion()
    {
        var template = Chassis.Load("test", "universal.json").Template;
        var original = new Setup(Guid.NewGuid(), template.Id, template.Version + 1,
            new Dictionary<string, string>(), DateTimeOffset.UtcNow, "Nowszy");
        Assert.Throws<InvalidDataException>(() => SetupExchange.Read(SetupExchange.Write(original), [template]));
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
