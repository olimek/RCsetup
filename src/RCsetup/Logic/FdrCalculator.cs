namespace RCsetup.Logic;

/// <summary>
/// FDR (final drive ratio) = spur / pinion × przełożenie wewnętrzne.
/// Wzór: rc-setup-research/drift-setup-fields.md, pkt 2.4 (84 / 20 × 2,6 = 10,92).
/// Przełożenie wewnętrzne pochodzi z szablonu podwozia; kod go nie szacuje.
/// Zwraca null, gdy dane są niepełne lub niedodatnie.
/// </summary>
public static class FdrCalculator
{
    public static double? Calculate(double? spurTeeth, double? pinionTeeth, double? internalRatio)
    {
        if (spurTeeth is not double s || pinionTeeth is not double p || internalRatio is not double r)
            return null;
        if (s <= 0 || p <= 0 || r <= 0)
            return null;
        return s / p * r;
    }

    /// <summary>
    /// Przełożenie wewnętrzne do użycia: wartość z setupu (pole internal_ratio), jeśli jest liczbą dodatnią,
    /// w przeciwnym razie domyślna z szablonu. Confirmed=false, gdy użyto niepotwierdzonej wartości z szablonu.
    /// </summary>
    public static (double? Ratio, bool Confirmed) EffectiveInternalRatio(
        RCsetup.Domain.Setup setup, RCsetup.Domain.ChassisTemplate template)
    {
        if (setup.Values.TryGetValue("internal_ratio", out var raw)
            && double.TryParse(raw, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v)
            && v > 0)
            return (v, true);
        if (template.Id == "universal-drift" &&
            setup.Values.TryGetValue("chassis_model", out var model))
        {
            var match = Defaults.Value.FirstOrDefault(c => c.Name == model && c.Template.Id != template.Id);
            if (match != null) return (match.Template.InternalRatio, match.Template.InternalRatioConfirmed);
        }
        return (template.InternalRatio, template.InternalRatioConfirmed);
    }
    private static readonly Lazy<Chassis[]> Defaults = new(Chassis.Discover);
}
