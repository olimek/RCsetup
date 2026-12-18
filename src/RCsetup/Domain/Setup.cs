namespace RCsetup.Domain;

/// <summary>
/// Zapisany setup (W1): ID szablonu, wersja szablonu i wartości pól według ID pola.
/// Wartości są przechowywane jako tekst; interpretacja wg FieldDefinition.Type.
/// </summary>
public sealed record Setup(
    Guid Id,
    string TemplateId,
    int TemplateVersion,
    IReadOnlyDictionary<string, string> Values,
    DateTimeOffset CreatedAt,
    string Name = "",
    string Author = "");
