using System.Globalization;
using RCsetup.Domain;

namespace RCsetup;

/// <summary>
/// Ustawienia aplikacji (język, jednostki kąta) zapisane w Preferences.
/// Język: "pl" (domyślny) lub "en". Jednostka kąta: "deg" (stopnie, domyślnie) lub "rad" (radiany).
/// </summary>
internal static class AppSettings
{
    internal const string LanguageKey = "lang";
    internal const string AngleUnitKey = "angleUnit";

    internal static bool English => Preferences.Default.Get(LanguageKey, "pl") == "en";
    internal static bool Radians => Preferences.Default.Get(AngleUnitKey, "deg") == "rad";

    /// <summary>Zwraca tekst zgodny z wybranym językiem.</summary>
    internal static string T(string pl, string en) => English ? en : pl;

    /// <summary>Etykieta pola w wybranym języku. Brak tłumaczenia: etykieta polska.</summary>
    internal static string Label(FieldDefinition field)
    {
        if (English && field.Labels.TryGetValue("en", out var en) && !string.IsNullOrWhiteSpace(en)) return en;
        return field.Labels.GetValueOrDefault("pl") ?? field.Id;
    }

    /// <summary>Formatuje kąt w stopniach zapisany jako tekst (np. "-1.5") w wybranej jednostce.</summary>
    internal static string Angle(string? degrees)
    {
        if (string.IsNullOrWhiteSpace(degrees)) return "—";
        if (!Radians) return degrees + "°";
        if (!double.TryParse(degrees, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return degrees + " rad";
        return (value * Math.PI / 180).ToString("0.0000", CultureInfo.InvariantCulture) + " rad";
    }
}
