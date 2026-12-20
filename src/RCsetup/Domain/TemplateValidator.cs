namespace RCsetup.Domain;

/// <summary>
/// Walidacja szablonu (W7). Zwraca listę błędów; pusta lista = szablon poprawny.
/// Sprawdza: niepuste ID, unikalność ID pól, etykiety PL/EN/DE, zakres min ≤ max.
/// </summary>
public static class TemplateValidator
{
    public static readonly string[] RequiredLanguages = { "pl", "en", "de" };

    public static IReadOnlyList<string> Validate(ChassisTemplate template)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(template.Id))
            errors.Add("Szablon: puste ID.");
        if (template.Version < 1)
            errors.Add(Messages.T($"Szablon '{template.Id}': wersja musi być >= 1.", $"Template '{template.Id}': version must be >= 1."));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in template.Fields)
        {
            if (string.IsNullOrWhiteSpace(f.Id))
                errors.Add($"Szablon '{template.Id}': pole bez ID.");
            else if (!seen.Add(f.Id))
                errors.Add($"Szablon '{template.Id}': zduplikowane ID pola '{f.Id}'.");

            foreach (var lang in RequiredLanguages)
            {
                if (!f.Labels.TryGetValue(lang, out var label) || string.IsNullOrWhiteSpace(label))
                    errors.Add(Messages.T($"Pole '{f.Id}': brak etykiety '{lang}'.", $"Field '{f.Id}': missing label '{lang}'."));
            }

            if (f.Min is double min && f.Max is double max && min > max)
                errors.Add(Messages.T($"Pole '{f.Id}': min ({min}) > max ({max}).", $"Field '{f.Id}': min ({min}) > max ({max})."));

            if (f.Type == FieldType.Choice && (f.Choices is null || f.Choices.Count == 0))
                errors.Add(Messages.T($"Pole '{f.Id}': typ Choice wymaga listy wyborów.", $"Field '{f.Id}': Choice type needs a list of choices."));
        }

        return errors;
    }
}
