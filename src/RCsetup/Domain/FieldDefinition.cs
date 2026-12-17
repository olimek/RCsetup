namespace RCsetup.Domain;

/// <summary>
/// Definicja pola z szablonu podwozia (W7). ID jest kluczem wspólnym między szablonami (W8).
/// Etykiety są w językach PL, EN, DE; brakująca etykieta jest błędem walidacji.
/// </summary>
public sealed record FieldDefinition(
    string Id,
    string Section,
    FieldType Type,
    IReadOnlyDictionary<string, string> Labels,
    string? Unit,
    double? Min,
    double? Max,
    IReadOnlyList<string>? Choices);
