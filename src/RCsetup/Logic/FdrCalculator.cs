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
}
