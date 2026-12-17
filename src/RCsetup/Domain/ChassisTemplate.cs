namespace RCsetup.Domain;

/// <summary>
/// Szablon karty setupu jednego podwozia (W7). Ładowany z pliku JSON bez zmian w kodzie.
/// InternalRatio: domyślne przełożenie wewnętrzne do FDR; InternalRatioConfirmed=false oznacza wartość
/// niepotwierdzoną (np. ze źródła wtórnego). Użytkownik może ją nadpisać polem internal_ratio w setupie.
/// </summary>
public sealed record ChassisTemplate(
    string Id,
    int Version,
    IReadOnlyList<FieldDefinition> Fields,
    double? InternalRatio = null,
    bool InternalRatioConfirmed = false,
    string? InternalRatioSource = null,
    string? Name = null);
