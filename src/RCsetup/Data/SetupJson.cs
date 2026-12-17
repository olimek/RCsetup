using System.Text.Json;

namespace RCsetup.Data;

/// <summary>Serializacja wartości pól setupu (słownik ID pola → wartość tekstowa) do JSON.</summary>
public static class SetupJson
{
    public static string Serialize(IReadOnlyDictionary<string, string> values) =>
        JsonSerializer.Serialize(values);

    public static IReadOnlyDictionary<string, string> Deserialize(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json)
        ?? new Dictionary<string, string>();
}
