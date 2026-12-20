using System.Text.RegularExpressions;
using Xunit;

namespace RCsetup.Tests;

/// <summary>
/// Wykrywa polskie teksty w kodzie interfejsu, które nie przechodzą przez AppSettings.T / Messages.T.
/// Tekst jest dozwolony tylko w wywołaniu T (albo w 2 poprzednich liniach takiego wywołania)
/// oraz na liście danych <see cref="DataLiterals"/>.
/// </summary>
public class LocalizationTests
{
    static readonly Regex Literal = new(@"""(?:[^""\\\n]|\\.)*""");
    static readonly Regex PolishLetters = new("[ąćęłńóśźżĄĆĘŁŃÓŚŹŻ]");

    // Wartości zapisywane lub porównywane jako dane, nie wyświetlane użytkownikowi.
    static readonly HashSet<string> DataLiterals = new() { "tył", "Inne / własne", "Polski" };

    // Polskie słowa bez znaków diakrytycznych, których nie wykrywa PolishLetters.
    static readonly string[] PolishWordsWithoutDiacritics = { "Stopnie", "Radiany", "Wybierz", "Zapisz", "Usun", "Kopiuj", "Importuj", "Udostepnij", "Porownaj", "Szczegoly", "Anuluj" };

    static string SourceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "RCsetup")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "RCsetup");
    }

    static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj");

    [Fact]
    public void PolishTextOnlyAppearsInsideTranslationCalls()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(SourceRoot(), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !IsBuildOutput(f)))
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                foreach (Match match in Literal.Matches(lines[i]))
                {
                    var text = match.Value[1..^1];
                    bool polish = PolishLetters.IsMatch(text) || PolishWordsWithoutDiacritics.Any(w => text.Contains(w, StringComparison.Ordinal));
                    if (!polish || DataLiterals.Contains(text)) continue;
                    int start = Math.Max(0, i - 2);
                    bool translated = Enumerable.Range(start, i - start + 1).Any(j => lines[j].Contains("T("));
                    if (!translated) offenders.Add($"{Path.GetFileName(file)}:{i + 1}: {text}");
                }
            }
        }
        Assert.True(offenders.Count == 0,
            "Polskie teksty bez AppSettings.T / Messages.T:\n" + string.Join("\n", offenders));
    }
}
