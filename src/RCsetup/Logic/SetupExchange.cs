using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RCsetup.Domain;

namespace RCsetup.Logic;

public static class SetupExchange
{
    /// <summary>Maksymalny rozmiar pojedynczego setupu (bajty UTF-8).</summary>
    public const int Limit = 262144;
    /// <summary>Maksymalny rozmiar kopii zapasowej wszystkich setupów (bajty UTF-8).</summary>
    public const int BackupLimit = 4194304;
    public const string Format = "RCsetup/1";
    public const string BackupFormat = "RCsetup/backup-1";

    public static string Write(Setup setup)
    {
        var packet = new JsonObject { ["format"] = Format };
        Fill(packet, setup);
        var text = packet.ToJsonString();
        if (Encoding.UTF8.GetByteCount(text) > Limit) throw new InvalidDataException(Messages.T("Plik przekracza 256 KiB.", "File exceeds 256 KiB."));
        return text;
    }

    /// <summary>Kopia zapasowa: wszystkie setupy w jednym pliku, z ID i czasem utworzenia.</summary>
    public static string WriteBackup(IEnumerable<Setup> setups)
    {
        var list = new JsonArray();
        foreach (var setup in setups)
        {
            var packet = new JsonObject
            {
                ["id"] = setup.Id.ToString(),
                ["created"] = setup.CreatedAt.ToString("O", CultureInfo.InvariantCulture)
            };
            Fill(packet, setup);
            list.Add(packet);
        }
        var root = new JsonObject { ["format"] = BackupFormat, ["setups"] = list };
        var text = root.ToJsonString();
        if (Encoding.UTF8.GetByteCount(text) > BackupLimit) throw new InvalidDataException(Messages.T("Kopia przekracza 4 MiB.", "Backup exceeds 4 MiB."));
        return text;
    }

    public static Setup Read(string text, IEnumerable<ChassisTemplate> templates)
    {
        if (Encoding.UTF8.GetByteCount(text) > Limit) throw new InvalidDataException(Messages.T("Za duży plik.", "File too large."));
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        if (root.GetProperty("format").GetString() != Format) throw new InvalidDataException(Messages.T("Nieznany format.", "Unknown format."));
        return FromElement(root, templates, Guid.NewGuid(), DateTimeOffset.UtcNow);
    }

    /// <summary>Odczyt kopii zapasowej. Identyfikatory i daty zapisane w pliku są zachowane.</summary>
    public static IReadOnlyList<Setup> ReadBackup(string text, IEnumerable<ChassisTemplate> templates)
    {
        if (Encoding.UTF8.GetByteCount(text) > BackupLimit) throw new InvalidDataException(Messages.T("Za duży plik kopii.", "Backup file too large."));
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 5 });
        var root = doc.RootElement;
        if (root.GetProperty("format").GetString() != BackupFormat) throw new InvalidDataException(Messages.T("Nieznany format kopii.", "Unknown backup format."));
        var result = new List<Setup>();
        foreach (var packet in root.GetProperty("setups").EnumerateArray())
        {
            if (!Guid.TryParse(packet.GetProperty("id").GetString(), out var id))
                throw new InvalidDataException(Messages.T("Nieprawidłowy identyfikator setupu.", "Invalid setup ID."));
            if (!DateTimeOffset.TryParse(packet.GetProperty("created").GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var created))
                throw new InvalidDataException(Messages.T("Nieprawidłowa data utworzenia.", "Invalid creation date."));
            result.Add(FromElement(packet, templates, id, created));
        }
        return result;
    }

    static void Fill(JsonObject target, Setup setup)
    {
        var values = new JsonObject();
        foreach (var pair in setup.Values) values[pair.Key] = pair.Value;
        target["template"] = setup.TemplateId;
        target["version"] = setup.TemplateVersion;
        target["name"] = setup.Name;
        target["author"] = setup.Author;
        target["values"] = values;
    }

    static Setup FromElement(JsonElement root, IEnumerable<ChassisTemplate> templates, Guid id, DateTimeOffset created)
    {
        var schema = templates.SingleOrDefault(t => t.Id == root.GetProperty("template").GetString());
        if (schema == null || root.GetProperty("version").GetInt32() != schema.Version)
            throw new InvalidDataException(Messages.T("Nieobsługiwana wersja szablonu.", "Unsupported template version."));
        var values = new Dictionary<string,string>();
        foreach (var item in root.GetProperty("values").EnumerateObject())
        {
            var field = schema.Fields.FirstOrDefault(f => f.Id == item.Name);
            var raw = item.Value.GetString();
            if (field == null || raw == null || !SetupForm.Normalize(field,raw,out var normalized)
                || (field.Type == FieldType.Checkbox && normalized is not ("true" or "false"))
                || !values.TryAdd(item.Name,normalized))
                throw new InvalidDataException(Messages.T("Nieprawidłowe pole: ", "Invalid field: ") + item.Name);
        }
        string author = "";
        if (root.TryGetProperty("author", out var authorElement))
        {
            if (authorElement.ValueKind != JsonValueKind.String)
                throw new InvalidDataException(Messages.T("Nieprawidłowy autor.", "Invalid author."));
            author = (authorElement.GetString() ?? "").Trim();
            if (author.Length > 80) throw new InvalidDataException(Messages.T("Autor może mieć maksymalnie 80 znaków.", "Author can have at most 80 characters."));
        }
        return new Setup(id, schema.Id, schema.Version, values, created,
            root.GetProperty("name").GetString() ?? "Import", author);
    }
}
