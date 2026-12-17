using RCsetup.Domain;

namespace RCsetup.Logic;

/// <summary>Jedna różnica wartości pola między dwoma setupami (W3, W8).</summary>
public sealed record FieldDifference(string FieldId, string? Left, string? Right);

/// <summary>
/// Porównanie dwóch setupów po ID pól (W3: dokładnie różniące się pola; W8: wspólne ID).
/// Pole liczy się jako różne, gdy wartości nie są równe po porównaniu ordinal (bez zmiany wielkości liter).
/// Pole obecne tylko w jednym setupie jest różne (drugi brak = null).
/// </summary>
public static class SetupComparer
{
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
