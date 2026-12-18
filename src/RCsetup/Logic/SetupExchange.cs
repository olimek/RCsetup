using System.Text.Json;
using System.Text.Json.Nodes;
using RCsetup.Domain;

namespace RCsetup.Logic;

public static class SetupExchange
{
    public const int Limit = 262144;

    public static string Write(Setup setup)
    {
        var values = new JsonObject();
        foreach (var pair in setup.Values) values[pair.Key] = pair.Value;
        var packet = new JsonObject
        {
            ["format"] = "RCsetup/1", ["template"] = setup.TemplateId,
            ["version"] = setup.TemplateVersion, ["name"] = setup.Name, ["author"] = setup.Author, ["values"] = values
        };
        var text = packet.ToJsonString();
        if (System.Text.Encoding.UTF8.GetByteCount(text) > Limit) throw new InvalidDataException("Plik przekracza 256 KiB.");
        return text;
    }

    public static Setup Read(string text, IEnumerable<ChassisTemplate> templates)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(text) > Limit) throw new InvalidDataException("Za duży plik.");
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        if (root.GetProperty("format").GetString() != "RCsetup/1") throw new InvalidDataException("Nieznany format.");
        var schema = templates.SingleOrDefault(t => t.Id == root.GetProperty("template").GetString());
        if (schema == null || root.GetProperty("version").GetInt32() != schema.Version)
            throw new InvalidDataException("Nieobsługiwana wersja szablonu.");
        var values = new Dictionary<string,string>();
        foreach (var item in root.GetProperty("values").EnumerateObject())
        {
            var field = schema.Fields.FirstOrDefault(f => f.Id == item.Name);
            var raw = item.Value.GetString();
            if (field == null || raw == null || !SetupForm.Normalize(field,raw,out var normalized)
                || (field.Type == FieldType.Checkbox && normalized is not ("true" or "false"))
                || !values.TryAdd(item.Name,normalized))
                throw new InvalidDataException("Nieprawidłowe pole: " + item.Name);
        }
        string author = "";
        if (root.TryGetProperty("author", out var authorElement))
        {
            if (authorElement.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("Nieprawidłowy autor.");
            author = (authorElement.GetString() ?? "").Trim();
            if (author.Length > 80) throw new InvalidDataException("Autor może mieć maksymalnie 80 znaków.");
        }
        return new Setup(Guid.NewGuid(),schema.Id,schema.Version,values,DateTimeOffset.UtcNow,
            root.GetProperty("name").GetString() ?? "Import", author);
    }
}
