using Microsoft.Data.Sqlite;
using RCsetup.Data;
using RCsetup.Domain;
using RCsetup.Logic;
using Xunit;

namespace RCsetup.Tests;

public class GarageTests
{
    [Theory]
    [InlineData("mc3.json", 81)]
    [InlineData("rdx.json", 29)]
    [InlineData("universal.json", 14)]
    public void TemplatesAreBundled(string file, int count) =>
        Assert.Equal(count, Chassis.Load("test", file).Template.Fields.Count);

    [Theory]
    [InlineData("pinion_teeth", "20,5", false, "")]
    [InlineData("spur_teeth", "0", false, "")]
    [InlineData("internal_ratio", "2,60", true, "2.6")]
    [InlineData("internal_ratio", "NaN", false, "")]
    [InlineData("ride_height_front_mm", "-1", false, "")]
    [InlineData("ride_height_front_mm", "", true, "")]
    public void CheckNumbers(string id, string raw, bool valid, string expected)
    {
        var field = Chassis.Load("RDX", "rdx.json").Template.Fields.Single(f => f.Id == id);
        Assert.Equal(valid, SetupForm.Normalize(field, raw, out var value));
        if (valid) Assert.Equal(expected, value);
    }

    [Fact]
    public void CatalogAndCrossChassisComparison()
    {
        var models = Chassis.Discover();
        var rdx = models.Single(c => c.Name == "Rêve D RDX").Template;
        var mc = models.Single(c => c.Name == "Rêve D MC-III").Template;
        Assert.Equal(1, rdx.Version);
        var a = new Setup(Guid.NewGuid(), rdx.Id, rdx.Version,
            new Dictionary<string, string> { ["pinion_teeth"] = "20" }, DateTimeOffset.UtcNow);
        var b = new Setup(Guid.NewGuid(), mc.Id, mc.Version,
            new Dictionary<string, string> { ["pinion_teeth"] = "20", ["gyro_gain"] = "48",
                ["knuckle"] = "A" }, DateTimeOffset.UtcNow);
        var rows = SetupComparer.Rows(a, rdx, b, mc);
        Assert.Equal(29, rows.Count(r => r.InLeft && r.InRight));
        Assert.Equal("gyro_gain", Assert.Single(rows.Where(r => r.Changed)).Field.Id);
        Assert.False(rows.Single(r => r.Field.Id == "knuckle").InLeft);
        Assert.False(SetupComparer.Rows(b, mc, a, rdx).Single(r => r.Field.Id == "knuckle").InRight);
        Assert.Empty(SetupComparer.Rows(a, rdx, a, rdx));
    }

    [Theory]
    [InlineData("rdx.json", "80", 10.40)]
    [InlineData("rdx.json", "84", 10.92)]
    [InlineData("mc3.json", "80", 10.40)]
    [InlineData("mc3.json", "84", 10.92)]
    public void DefaultRatioMatchesExpectedFdr(string file, string spur, double expected)
    {
        var template = Chassis.Load("test", file).Template;
        var setup = new Setup(Guid.NewGuid(), template.Id, template.Version,
            new Dictionary<string, string> { ["spur_teeth"] = spur, ["pinion_teeth"] = "20" },
            DateTimeOffset.UtcNow);
        Assert.Equal($"FDR  {expected:0.###}", SetupForm.Fdr(setup, template));
    }

    [Theory]
    [InlineData("rdx.json")]
    [InlineData("mc3.json")]
    public void RatioOverrideAndComparison(string file)
    {
        var t = Chassis.Load("test", file).Template;
        var a = new Setup(Guid.NewGuid(), t.Id, t.Version,
            new Dictionary<string, string> { ["spur_teeth"] = "80", ["pinion_teeth"] = "20" },
            DateTimeOffset.UtcNow);
        var b = a with { Values = new Dictionary<string, string>(a.Values) { ["internal_ratio"] = "2.5" } };
        Assert.Equal("FDR  10", SetupForm.Fdr(b, t));
        Assert.Equal("internal_ratio", Assert.Single(SetupComparer.Compare(a, b)).FieldId);
        Assert.Null(FdrCalculator.Calculate(80, 0, 2.6));
    }

    [Fact]
    public void UniversalCardPreservesValuesAndComparesDifferentChassis()
    {
        var template = Chassis.Discover()[0].Template;
        Assert.Equal("universal-drift", template.Id);
        Assert.DoesNotContain(template.Fields, f => f.Id is "spur_teeth" or "toe_front_deg");
        var camber = template.Fields.Single(f => f.Id == "camber_front_deg");
        Assert.True(SetupForm.Normalize(camber, "-3,5", out var angle));
        Assert.Equal("-3.5", angle);
        var oil = template.Fields.Single(f => f.Id == "shock_oil_front");
        Assert.True(SetupForm.Normalize(oil, "  MST #10 ", out var oilValue));
        Assert.Equal("MST #10", oilValue);

        var path = Path.GetTempFileName();
        try
        {
            var a = new Setup(Guid.NewGuid(), template.Id, template.Version,
                new Dictionary<string, string> { ["chassis_model"] = "MST RMX", ["camber_front_deg"] = angle,
                    ["shock_oil_front"] = oilValue }, DateTimeOffset.UtcNow);
            var b = a with { Id = Guid.NewGuid(), Values = new Dictionary<string, string>(a.Values)
                { ["chassis_model"] = "Yokomo MD", ["camber_front_deg"] = "0" } };
            var repo = new SetupRepository(path);
            repo.Save(a);
            repo.Save(b);
            var first = repo.Get(a.Id)!;
            var second = repo.Get(b.Id)!;
            Assert.Equal("MST #10", first.Values["shock_oil_front"]);
            Assert.False(first.Values.ContainsKey("toe_front_per_wheel_deg"));
            Assert.Contains(SetupComparer.Rows(first, template, second, template),
                row => row.Changed && row.Field.Id == "camber_front_deg" && row.Left == "-3.5" && row.Right == "0");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void LegacyDatabaseSurvivesUpgradeAndEditing()
    {
        var path = Path.GetTempFileName();
        var id = Guid.NewGuid();
        try
        {
            using (var db = new SqliteConnection($"Data Source={path}"))
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE Setups(Id TEXT PRIMARY KEY, TemplateId TEXT, TemplateVersion INTEGER,
                        ValuesJson TEXT, CreatedAt TEXT);
                    INSERT INTO Setups VALUES($id,'reve-d-rdx',1,'{"pinion_teeth":"20"}','2026-12-17T10:00:00+00:00');
                    """;
                cmd.Parameters.AddWithValue("$id", id.ToString());
                cmd.ExecuteNonQuery();
            }
            var repo = new SetupRepository(path);
            var old = Assert.Single(repo.ListByTemplate("reve-d-rdx"));
            Assert.Equal("", old.Name);
            repo.Save(old with { Name = "Próba" });
            repo = new SetupRepository(path);
            Assert.Equal("Próba", repo.Get(id)!.Name);
            Assert.Equal("20", Assert.Single(repo.ListByTemplate("reve-d-rdx")).Values["pinion_teeth"]);
            Assert.Empty(repo.ListByTemplate("reve-d-mc3"));
            repo.Delete(id);
            Assert.Null(repo.Get(id));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void SeparateWheelsRoundTripAndRejoinIndependently()
    {
        var t = Chassis.Load("test", "universal.json").Template;
        var data = new Dictionary<string,string> { ["camber_front_deg"] = "-3",
            ["shock_oil_front"] = "150 cSt", ["camber_rear_deg"] = "-1" };
        var legacy = new Setup(Guid.NewGuid(), t.Id, t.Version,
            new Dictionary<string,string>(data), DateTimeOffset.UtcNow) { Name = "test" };
        Wheels.SetMode(data, t, "Front", true);
        Assert.Equal("-3", data["camber_front_deg_left"]);
        Assert.Equal("-1", data["camber_rear_deg"]);
        Assert.Empty(SetupComparer.Rows(legacy, t, legacy with { Values = data }, t));
        data["camber_front_deg_right"] = "-4";
        Wheels.SetMode(data, t, "Rear", true);
        data["camber_rear_deg_left"] = "-2";
        var path = Path.GetTempFileName();
        try
        {
            var repo = new SetupRepository(path);
            repo.Save(legacy with { Values = data });
            var saved = repo.Get(legacy.Id)!;
            Assert.Equal(2, SetupComparer.Rows(legacy, t, saved, t).Count);
            var copy = new Dictionary<string,string>(saved.Values);
            Assert.Equal(23, Wheels.Expand(t, copy).Count());
            Wheels.SetMode(copy, t, "Front", false, true);
            Assert.Equal("-4", copy["camber_front_deg"]);
            Assert.Equal("150 cSt", copy["shock_oil_front"]);
            Assert.Equal("-2", copy["camber_rear_deg_left"]);
            Assert.False(copy.ContainsKey("camber_front_deg_left"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }
}
