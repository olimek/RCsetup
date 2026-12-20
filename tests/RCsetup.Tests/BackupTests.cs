using RCsetup.Domain;
using RCsetup.Logic;
using Xunit;

namespace RCsetup.Tests;

public class BackupTests
{
    [Fact]
    public void BackupKeepsIdsDatesAndValuesOfEverySetup()
    {
        var template = Chassis.Load("test", "universal.json").Template;
        var created = new DateTimeOffset(2026, 12, 20, 10, 30, 0, TimeSpan.Zero);
        var first = new Setup(Guid.NewGuid(), template.Id, template.Version,
            new Dictionary<string, string> { ["camber_front_deg"] = "-6.5", ["track_surface"] = "Beton" },
            created, "Łuki", "Ola");
        var second = new Setup(Guid.NewGuid(), template.Id, template.Version,
            new Dictionary<string, string> { ["toe_rear_per_wheel_deg"] = "2" }, created.AddDays(-1), "Technika");

        var restored = SetupExchange.ReadBackup(SetupExchange.WriteBackup([first, second]), [template]);

        Assert.Equal(2, restored.Count);
        Assert.Equal(first.Id, restored[0].Id);
        Assert.Equal(first.CreatedAt, restored[0].CreatedAt);
        Assert.Equal(first.Author, restored[0].Author);
        Assert.Equal(first.Values.Count, restored[0].Values.Count);
        foreach (var pair in first.Values) Assert.Equal(pair.Value, restored[0].Values[pair.Key]);
        Assert.Equal(second.Id, restored[1].Id);
        Assert.Equal(second.Values.Count, restored[1].Values.Count);
        foreach (var pair in second.Values) Assert.Equal(pair.Value, restored[1].Values[pair.Key]);
    }

    [Fact]
    public void BackupRejectsSingleSetupFile()
    {
        var template = Chassis.Load("test", "universal.json").Template;
        var single = new Setup(Guid.NewGuid(), template.Id, template.Version,
            new Dictionary<string, string>(), DateTimeOffset.UtcNow, "Jeden");
        Assert.Throws<InvalidDataException>(() =>
            SetupExchange.ReadBackup(SetupExchange.Write(single), [template]));
    }
}
