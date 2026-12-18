using RCsetup.Data;
using RCsetup.Domain;
using RCsetup.Logic;
using Xunit;

namespace RCsetup.Tests;

// Niezależny zapis geometrii kół L/P (camber 4 koła, caster 2 koła przednie).
// Pola osiowe (camber_*_deg, caster_front_deg) pozostają bez zmian i nie są kopiowane do pól kół.
public class WheelGeometryTests
{
    static ChassisTemplate Universal() => Chassis.Load("test", "universal.json").Template;

    [Theory]
    [InlineData("camber_front_left_deg", "Front")]
    [InlineData("camber_front_right_deg", "Front")]
    [InlineData("camber_rear_left_deg", "Rear")]
    [InlineData("camber_rear_right_deg", "Rear")]
    [InlineData("caster_front_left_deg", "Front")]
    [InlineData("caster_front_right_deg", "Front")]
    public void PerWheelFieldsExistAsNumbersInDegrees(string id, string section)
    {
        var field = Universal().Fields.Single(f => f.Id == id);
        Assert.Equal(FieldType.Number, field.Type);
        Assert.Equal("deg", field.Unit);
        Assert.Equal(section, field.Section);
    }

    [Theory]
    [InlineData("camber_front_deg")]
    [InlineData("camber_rear_deg")]
    [InlineData("caster_front_deg")]
    public void AxleFieldsRemain(string id) =>
        Assert.Contains(Universal().Fields, f => f.Id == id);

    [Fact]
    public void TemplateValidatesAndVersionIsTwo()
    {
        var template = Universal();
        Assert.Empty(TemplateValidator.Validate(template));
        // Wersja 2: zmiana układu pól. Zapisy universal-drift v1 wymagają migracji (właściciel: brak zapisów v1).
        Assert.Equal(2, template.Version);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("-4,5", "-4.5")]
    [InlineData("", null)]
    public void PerWheelCamberNormalizes(string raw, string? expected)
    {
        var field = Universal().Fields.Single(f => f.Id == "camber_front_left_deg");
        Assert.True(SetupForm.Normalize(field, raw, out var value));
        Assert.Equal(expected ?? "", value);
    }

    [Fact]
    public void LegacyExchangeFileImportsWithoutFabricatingWheelValues()
    {
        var templates = Chassis.Discover().Select(c => c.Template).ToList();
        const string legacy = """
            {"format":"RCsetup/1","template":"universal-drift","version":2,"name":"Stary",
             "values":{"chassis_model":"Rêve D RDX","camber_front_deg":"-6","caster_front_deg":"7"}}
            """;
        var setup = SetupExchange.Read(legacy, templates);
        Assert.Equal("-6", setup.Values["camber_front_deg"]);
        Assert.Equal("7", setup.Values["caster_front_deg"]);
        Assert.False(setup.Values.ContainsKey("camber_front_left_deg"));
        Assert.False(setup.Values.ContainsKey("camber_front_right_deg"));
        Assert.False(setup.Values.ContainsKey("caster_front_left_deg"));
        Assert.False(setup.Values.ContainsKey("caster_front_right_deg"));
    }

    [Fact]
    public void VersionOneExchangeFileIsRejected()
    {
        var templates = Chassis.Discover().Select(c => c.Template).ToList();
        const string v1 = """
            {"format":"RCsetup/1","template":"universal-drift","version":1,"name":"v1",
             "values":{"chassis_model":"Rêve D RDX","camber_front_deg":"-6"}}
            """;
        Assert.Throws<InvalidDataException>(() => SetupExchange.Read(v1, templates));
    }

    [Fact]
    public void DifferentLeftRightValuesSurviveExchangeRoundTrip()
    {
        var templates = Chassis.Discover().Select(c => c.Template).ToList();
        var original = new Setup(Guid.NewGuid(), "universal-drift", 2, new Dictionary<string, string>
        {
            ["chassis_model"] = "Rêve D RDX",
            ["camber_front_left_deg"] = "-3",
            ["camber_front_right_deg"] = "-5",
            ["caster_front_left_deg"] = "6",
            ["caster_front_right_deg"] = "8",
            ["camber_rear_left_deg"] = "0",
        }, DateTimeOffset.UtcNow, "Test L/P", "Test");
        var imported = SetupExchange.Read(SetupExchange.Write(original), templates);
        foreach (var (key, value) in original.Values)
            Assert.Equal(value, imported.Values[key]);
        Assert.Equal("-3", imported.Values["camber_front_left_deg"]);
        Assert.Equal("-5", imported.Values["camber_front_right_deg"]);
    }

    [Fact]
    public void DifferentLeftRightValuesSurviveSqliteReopen()
    {
        var path = Path.GetTempFileName();
        try
        {
            var id = Guid.NewGuid();
            var setup = new Setup(id, "universal-drift", 2, new Dictionary<string, string>
            {
                ["caster_front_left_deg"] = "6",
                ["caster_front_right_deg"] = "8",
                ["camber_front_left_deg"] = "-3",
                ["camber_front_right_deg"] = "-5",
            }, DateTimeOffset.UtcNow, "L/P", "");
            new SetupRepository(path).Save(setup);
            var reopened = new SetupRepository(path).Get(id)!;
            Assert.Equal("6", reopened.Values["caster_front_left_deg"]);
            Assert.Equal("8", reopened.Values["caster_front_right_deg"]);
            Assert.Equal("-3", reopened.Values["camber_front_left_deg"]);
            Assert.Equal("-5", reopened.Values["camber_front_right_deg"]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ComparerReportsOnlyDifferingWheel()
    {
        var template = Universal();
        var a = new Setup(Guid.NewGuid(), template.Id, 1,
            new Dictionary<string, string> { ["camber_front_left_deg"] = "-3", ["camber_front_right_deg"] = "-3" },
            DateTimeOffset.UtcNow);
        var b = a with { Id = Guid.NewGuid(), Values = new Dictionary<string, string>
            { ["camber_front_left_deg"] = "-3", ["camber_front_right_deg"] = "-4" } };
        var diff = SetupComparer.Compare(a, b);
        var single = Assert.Single(diff);
        Assert.Equal("camber_front_right_deg", single.FieldId);
        Assert.Equal("-3", single.Left);
        Assert.Equal("-4", single.Right);
    }
}
