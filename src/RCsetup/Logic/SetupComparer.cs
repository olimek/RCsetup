using RCsetup.Domain;

namespace RCsetup.Logic;

/// <summary>Jedna różnica wartości pola między dwoma setupami (W3, W8).</summary>
public sealed record FieldDifference(string FieldId, string? Left, string? Right);

public sealed record ComparisonRow(FieldDefinition Field, string? Left, string? Right,
    bool InLeft, bool InRight)
{
    public bool Changed => InLeft && InRight && Left != Right;
}

public static class SetupComparer
{
    // Empty values and fields absent from a chassis are distinct.
    public static IReadOnlyList<ComparisonRow> Rows(Setup a, ChassisTemplate first,
        Setup b, ChassisTemplate second)
    {
        var left = first.Fields.ToDictionary(f => f.Id);
        var right = second.Fields.ToDictionary(f => f.Id);
        var rows = new List<ComparisonRow>();
        foreach (var field in first.Fields.Concat(second.Fields).DistinctBy(f => f.Id))
        {
            a.Values.TryGetValue(field.Id, out var x);
            b.Values.TryGetValue(field.Id, out var y);
            bool inLeft = left.ContainsKey(field.Id), inRight = right.ContainsKey(field.Id);
            if (first.Id == second.Id && x == y) continue;
            rows.Add(new(field, x, y, inLeft, inRight));
        }
        return rows.OrderByDescending(r => r.Changed)
            .ThenByDescending(r => r.InLeft && r.InRight)
            .ThenByDescending(r => r.Left != null || r.Right != null).ToList();
    }

    public static IReadOnlyList<FieldDifference> Compare(Setup left, Setup right)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var k in left.Values.Keys) ids.Add(k);
        foreach (var k in right.Values.Keys) ids.Add(k);

        var result = new List<FieldDifference>();
        foreach (var id in ids)
        {
            left.Values.TryGetValue(id, out var l);
            right.Values.TryGetValue(id, out var r);
            if (!string.Equals(l, r, StringComparison.Ordinal))
                result.Add(new FieldDifference(id, l, r));
        }
        return result;
    }
}
