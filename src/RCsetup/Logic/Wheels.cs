using RCsetup.Domain;

namespace RCsetup.Logic;

public static class Wheels
{
    public static bool Split(IReadOnlyDictionary<string,string> data, string axle) =>
        data.ContainsKey("split_" + axle);

    public static string Key(string id, bool split, bool right) =>
        split ? id + (right ? "_right" : "_left") : id;

    public static void SetMode(Dictionary<string,string> data, ChassisTemplate template,
        string axle, bool separate, bool useRight = false)
    {
        if (template.Id != "universal-drift" || axle is not ("Front" or "Rear") ||
            Split(data, axle) == separate) return;
        foreach (var f in template.Fields.Where(f => f.Section == axle))
        {
            if (separate)
            {
                if (data.Remove(f.Id, out var value))
                    data[f.Id + "_left"] = data[f.Id + "_right"] = value;
            }
            else
            {
                var selected = data.GetValueOrDefault(Key(f.Id, true, useRight));
                data.Remove(f.Id + "_left");
                data.Remove(f.Id + "_right");
                if (selected == null) data.Remove(f.Id);
                else data[f.Id] = selected;
            }
        }
        if (separate) data["split_" + axle] = "1";
        else data.Remove("split_" + axle);
    }

    public static IEnumerable<FieldDefinition> Expand(ChassisTemplate template,
        IReadOnlyDictionary<string,string> data)
    {
        foreach (var f in template.Fields)
        {
            if (!Split(data, f.Section)) { yield return f; continue; }
            foreach (bool right in new[] { false, true })
            {
                var code = (f.Section == "Front" ? "F" : "R") + (right ? "R" : "L");
                yield return f with { Id = Key(f.Id, true, right),
                    Labels = f.Labels.ToDictionary(x => x.Key, x => code + " · " + x.Value) };
            }
        }
    }

    public static string? ForComparison(Setup setup, FieldDefinition field)
    {
        if (!Split(setup.Values, field.Section)) return setup.Values.GetValueOrDefault(field.Id);
        var l = setup.Values.GetValueOrDefault(field.Id + "_left");
        var r = setup.Values.GetValueOrDefault(field.Id + "_right");
        return l == r ? l : $"L {l ?? "—"} / P {r ?? "—"}";
    }
}
