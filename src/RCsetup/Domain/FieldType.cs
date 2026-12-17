namespace RCsetup.Domain;

/// <summary>Typ pola karty setupu (W1, W7). Zakres wartości: dane w szablonie JSON.</summary>
public enum FieldType
{
    Number,
    Choice,
    Checkbox,
    Text,
    PartNumber
}
