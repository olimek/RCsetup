using System.Text.Json;
using System.Text.Json.Serialization;

namespace RCsetup.Data;

[JsonSerializable(typeof(Dictionary<string, string>), TypeInfoPropertyName = "Values")]
internal partial class SetupContext : JsonSerializerContext { }

public static class SetupJson
{
    public static string Serialize(IReadOnlyDictionary<string, string> values) =>
        JsonSerializer.Serialize(new Dictionary<string, string>(values), SetupContext.Default.Values);

    public static IReadOnlyDictionary<string, string> Deserialize(string json) =>
        JsonSerializer.Deserialize(json, SetupContext.Default.Values) ?? new Dictionary<string, string>();
}
