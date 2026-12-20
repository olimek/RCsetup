using System.Text.Json;
using System.Text.Json.Serialization;
using RCsetup.Domain;

namespace RCsetup.Logic;

/// <summary>
/// Wczytywanie szablonu podwozia z JSON (W7). Plik nie wymaga zmian w kodzie.
/// Zwraca szablon i listę błędów walidacji; przy błędach szablon nie jest używany.
/// </summary>
public static partial class TemplateJson
{
    [JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip)]
    [JsonSerializable(typeof(TemplateDto))]
    internal partial class TemplateContext : JsonSerializerContext { }

    public static (ChassisTemplate? Template, IReadOnlyList<string> Errors) Load(string json)
    {
        ChassisTemplate? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(json, TemplateContext.Default.TemplateDto)?.ToDomain();
        }
        catch (JsonException ex)
        {
            return (null, new[] { Messages.T($"Błąd składni JSON: {ex.Message}", $"JSON syntax error: {ex.Message}") });
        }

        if (parsed is null)
            return (null, new[] { "Pusty dokument szablonu." });

        var errors = TemplateValidator.Validate(parsed);
        return errors.Count == 0 ? (parsed, errors) : (null, errors);
    }

    internal sealed class TemplateDto
    {
        public string Id { get; set; } = "";
        public string? Name { get; set; }
        public int Version { get; set; }
        public List<FieldDto> Fields { get; set; } = new();
        public double? InternalRatio { get; set; }
        public bool InternalRatioConfirmed { get; set; }
        public string? InternalRatioSource { get; set; }

        public ChassisTemplate ToDomain() => new(
            Id, Version, Fields.Select(f => f.ToDomain()).ToList(),
            InternalRatio, InternalRatioConfirmed, InternalRatioSource, string.IsNullOrWhiteSpace(Name) ? null : Name.Trim());
    }

    internal sealed class FieldDto
    {
        public string Id { get; set; } = "";
        public string Section { get; set; } = "";
        public string Type { get; set; } = "";
        public Dictionary<string, string> Labels { get; set; } = new();
        public string? Unit { get; set; }
        public double? Min { get; set; }
        public double? Max { get; set; }
        public List<string>? Choices { get; set; }

        public FieldDefinition ToDomain() => new(
            Id,
            Section,
            Enum.TryParse<FieldType>(Type, ignoreCase: true, out var t) ? t : FieldType.Text,
            Labels,
            Unit,
            Min,
            Max,
            Choices);
    }
}
