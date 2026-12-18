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
    [InlineData("universal.json", 84)]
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
        Assert.DoesNotContain(template.Fields, f => f.Id == "toe_front_deg");
        Assert.Contains(template.Fields, f => f.Id == "ackermann_deg");
        foreach (var legacy in Chassis.Discover().Where(c => c.Template.Id != template.Id))
            foreach (var f in legacy.Template.Fields.Where(f => !f.Id.StartsWith("toe_")))
                Assert.Contains(template.Fields, x => x.Id == f.Id);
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

    [Theory]
    [InlineData("Rêve D RDX", 2.6)]
    [InlineData("Rêve D MC-III", 2.6)]
    [InlineData("Własne", null)]
    public void UniversalRatioFollowsModel(string model, double? expected)
    {
        var t = Chassis.Load("", "universal.json").Template;
        var s = new Setup(Guid.NewGuid(), t.Id, t.Version,
            new Dictionary<string, string> { ["chassis_model"] = model }, DateTimeOffset.UtcNow);
        Assert.Equal(expected, FdrCalculator.EffectiveInternalRatio(s, t).Ratio);
    }

    [Fact]
    public void SteeringSignsAndWrap()
    {
        Assert.Equal(2d, SteeringMath.Toe(SteeringMath.Delta(-179, 179), false));
        Assert.Equal(2d, SteeringMath.Toe(SteeringMath.Delta(179, -179), true));
        Assert.Equal(-2d, SteeringMath.Toe(2, true));
        Assert.Equal(8d, SteeringMath.Ackermann(-55, -47));
        Assert.Equal(-8d, SteeringMath.Ackermann(47, 55));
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
            Assert.Equal("", old.Author);
            repo.Save(old with { Name = "Próba", Author = "Michał Żółć" });
            repo = new SetupRepository(path);
            Assert.Equal("Próba", repo.Get(id)!.Name);
            Assert.Equal("Michał Żółć", repo.Get(id)!.Author);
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
}

public class TyreMeasurementTests
{
    [Theory]
    [InlineData(179, -179, 62, 60, true, 63, 59)]
    [InlineData(-1, 1, -60, -62, false, 63, 59)]
    [InlineData(0, 0, 50, 55, true, 50, 55)]
    public void NeutralAndEdgeReversal(double l0, double r0, double l, double r,
        bool left, double inner, double outer)
    {
        var t = SteeringMath.Turn(l0,r0,l,r,left);
        Assert.Equal(inner, t.Inner);
        Assert.Equal(outer, t.Outer);
        Assert.Equal(inner - outer, t.Difference);
    }

    [Fact]
    public void ShortEdgeUsesDeviceXAxis()
    {
        double q = Math.Sqrt(.5);
        Assert.Equal(0d, SteeringMath.Heading(0,0,0,1,true), 6);
        Assert.Equal(90d, SteeringMath.Heading(0,0,q,q,false), 6);
        Assert.Equal(0d, SteeringMath.Line(180, 0), 6);
        var gravity = new System.Numerics.Vector3(.99f, .1f, 0);
        var top = CamberCapture.Project(gravity, ContactFace.Top);
        Assert.Equal(.99f, top.Y);
        Assert.Equal(-.1f, top.Z);
        Assert.Equal(.1f, CamberCapture.Project(gravity, ContactFace.Bottom).Z);
    }
}

public class PairToeTests
{
    [Theory]
    [InlineData(-2, 2, 4)]
    [InlineData(2, -2, -4)]
    [InlineData(178, -178, 4)]
    [InlineData(-179, 179, -2)]
    [InlineData(30, -150, 0)]
    [InlineData(30, -147, 3)]
    [InlineData(45, 224, -1)]
    [InlineData(-1.25, 1, 2.25)]
    public void SignedToeIsIndependentOfCarHeadingAndPhoneReversal(double left, double right, double expected)
    {
        var toe = SteeringMath.PairToe(left, right);
        Assert.Equal(expected, toe.Total, 8);
        Assert.Equal(expected / 2, toe.Mean, 8);
        Assert.Equal(toe, SteeringMath.PairToe(left + 47, right + 47));
    }
}
