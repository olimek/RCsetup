using RCsetup.Domain;

namespace RCsetup.Logic;

public sealed record Chassis(string Name, ChassisTemplate Template)
{
    public static Chassis[] Discover()
    {
        const string prefix = "templates/";
        var models = typeof(Chassis).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(n => Load("", n[prefix.Length..]))
            .OrderByDescending(c => c.Template.Id == "universal-drift")
            .ThenBy(c => c.Name, StringComparer.Ordinal)
            .ToArray();
        if (models.Length == 0) throw new InvalidDataException("Brak szablonów podwozi.");
        var duplicate = models.GroupBy(c => c.Template.Id).FirstOrDefault(g => g.Count() > 1);
        if (duplicate != null) throw new InvalidDataException($"Powtórzone ID podwozia {duplicate.Key}");
        return models;
    }

    public static Chassis Load(string name, string file)
    {
        using var stream = typeof(Chassis).Assembly.GetManifestResourceStream("templates/" + file)
            ?? throw new InvalidDataException(file);
        using var reader = new StreamReader(stream);
        var (template, errors) = TemplateJson.Load(reader.ReadToEnd());
        if (template is null) throw new InvalidDataException(file + "\n" + string.Join("\n", errors));
        if (template.Fields.Count == 0) throw new InvalidDataException($"Brak pól w {file}");
        return new(string.IsNullOrWhiteSpace(name) ? template.Name ?? template.Id : name, template);
    }
}
