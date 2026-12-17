namespace RCsetup.Domain;

/// <summary>Szablon karty setupu jednego podwozia (W7). Ładowany z pliku JSON bez zmian w kodzie.</summary>
public sealed record ChassisTemplate(
    string Id,
    int Version,
    IReadOnlyList<FieldDefinition> Fields);
