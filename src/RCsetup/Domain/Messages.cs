namespace RCsetup.Domain;

/// <summary>
/// Teksty komunikatów z warstwy Domain i Logic (bez zależności od MAUI, testowalne).
/// Język ustawia aplikacja przez <see cref="IsEnglish"/>; w testach domyślnie polski.
/// </summary>
public static class Messages
{
    public static Func<bool> IsEnglish { get; set; } = () => false;

    public static string T(string pl, string en) => IsEnglish() ? en : pl;
}
