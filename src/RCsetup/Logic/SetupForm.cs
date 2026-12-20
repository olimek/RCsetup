using System.Globalization;
using RCsetup.Domain;

namespace RCsetup.Logic;

public static class SetupForm
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static bool Normalize(FieldDefinition field, string input, out string value)
    {
        value = input.Trim();
        if (value.Length == 0) return true;
        if (field.Type == FieldType.Choice) return field.Choices?.Contains(value) == true;
        if (field.Type != FieldType.Number) return true;

        if (!decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowLeadingSign |
            NumberStyles.AllowDecimalPoint, Invariant, out var n)) return false;
        if ((double)n < field.Min || (double)n > field.Max) return false;
        if (field.Id is "spur_teeth" or "pinion_teeth" && (n <= 0 || decimal.Truncate(n) != n))
            return false;
        if (field.Id == "internal_ratio" && n <= 0) return false;
        value = n.ToString("0.############################", Invariant);
        return true;
    }

    public static string Fdr(Setup setup, ChassisTemplate template)
    {
        double? Teeth(string key) => setup.Values.TryGetValue(key, out var raw)
            && double.TryParse(raw, NumberStyles.Float, Invariant, out var n) ? n : null;

        var (ratio, confirmed) = FdrCalculator.EffectiveInternalRatio(setup, template);
        var result = FdrCalculator.Calculate(Teeth("spur_teeth"), Teeth("pinion_teeth"), ratio);
        if (result is null) return "FDR  —";
        return $"FDR  {result:0.###}" + (confirmed ? "" : Messages.T($"  ·  przyjęto {ratio} (niepotwierdzone)", $"  ·  assumed {ratio} (unconfirmed)"));
    }
}
