namespace RCsetup.Domain;

/// <summary>Wpis słownika wspólnych pól (W8): ID, typ, jednostka; etykiety pochodzą z szablonów podwozi.</summary>
public sealed record CommonField(string Id, FieldType Type, string? Unit, bool Computed = false);

/// <summary>
/// Słownik wspólnych ID pól (W8). Źródło: rc-setup-research/drift-setup-fields.md, sekcja 4,
/// zatwierdzona przez właściciela 2026-12-17 jako punkt wyjścia (lista może się zmienić).
/// Ackermann i kod sprężyny są tekstem, bo źródła nie podają jednostki (sekcja 3, pkt 4 i 5).
/// </summary>
public static class CommonFields
{
    public static readonly IReadOnlyList<CommonField> All = new CommonField[]
    {
        new("camber_front_deg", FieldType.Number, "deg"),
        new("camber_rear_deg", FieldType.Number, "deg"),
        new("caster_deg", FieldType.Number, "deg"),
        new("toe_front_deg", FieldType.Number, "deg"),
        new("toe_rear_deg", FieldType.Number, "deg"),
        new("ride_height_front_mm", FieldType.Number, "mm"),
        new("ride_height_rear_mm", FieldType.Number, "mm"),
        new("ackermann", FieldType.Text, null),
        new("shock_position", FieldType.Text, null),
        new("shock_length_mm", FieldType.Number, "mm"),
        new("shock_oil", FieldType.Text, null),
        new("piston_holes_mm", FieldType.Text, null),
        new("spring_code", FieldType.Text, null),
        new("diff_front_type", FieldType.Text, null),
        new("diff_rear_type", FieldType.Text, null),
        new("diff_oil", FieldType.Text, null),
        new("spur_teeth", FieldType.Number, "T"),
        new("pinion_teeth", FieldType.Number, "T"),
        new("internal_ratio", FieldType.Number, null),
        new("fdr", FieldType.Number, null, Computed: true),
        new("motor_position", FieldType.Text, null),
        new("battery_position", FieldType.Text, null),
        new("tire", FieldType.Text, null),
        new("compound", FieldType.Text, null),
        new("wheel_offset_mm", FieldType.Number, "mm"),
        new("bumper_weight_g", FieldType.Number, "g"),
        new("gyro_gain_pct", FieldType.Number, "%"),
        new("epa_throttle_pct", FieldType.Number, "%"),
        new("epa_brake_pct", FieldType.Number, "%"),
        new("track_surface", FieldType.Text, null),
        new("traction", FieldType.Text, null),
        new("indoor_outdoor", FieldType.Text, null),
        new("temperature", FieldType.Text, null),
    };

    private static readonly HashSet<string> Ids = All.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);

    public static bool IsCommon(string fieldId) => Ids.Contains(fieldId);
}
