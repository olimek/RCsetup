using RCsetup.Domain;

namespace RCsetup.Logic;

public sealed record Chassis(string Name, ChassisTemplate Template)
{
    public static Chassis Load(string name, string file)
    {
        using var stream = typeof(Chassis).Assembly.GetManifestResourceStream("templates/" + file)
            ?? throw new InvalidDataException(file);
        using var reader = new StreamReader(stream);
        var (template, errors) = TemplateJson.Load(reader.ReadToEnd());
        return new(name, template ?? throw new InvalidDataException(string.Join("\n", errors)));
    }
}
