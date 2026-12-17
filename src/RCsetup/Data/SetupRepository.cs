using Microsoft.Data.Sqlite;
using RCsetup.Domain;

namespace RCsetup.Data;

/// <summary>
/// Zapis i odczyt setupów w lokalnej bazie SQLite (W1, tryb offline, bez backendu).
/// Tabela Setups: Id (TEXT, GUID), TemplateId, TemplateVersion, ValuesJson (TEXT), CreatedAt (TEXT, ISO 8601).
/// </summary>
public sealed class SetupRepository
{
    private readonly string _connectionString;

    public SetupRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Setups (
                Id TEXT PRIMARY KEY NOT NULL,
                TemplateId TEXT NOT NULL,
                TemplateVersion INTEGER NOT NULL,
                ValuesJson TEXT NOT NULL,
                CreatedAt TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void Save(Setup setup)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO Setups (Id, TemplateId, TemplateVersion, ValuesJson, CreatedAt)
            VALUES ($id, $tid, $tver, $vals, $created);
            """;
        cmd.Parameters.AddWithValue("$id", setup.Id.ToString());
        cmd.Parameters.AddWithValue("$tid", setup.TemplateId);
        cmd.Parameters.AddWithValue("$tver", setup.TemplateVersion);
        cmd.Parameters.AddWithValue("$vals", SetupJson.Serialize(setup.Values));
        cmd.Parameters.AddWithValue("$created", setup.CreatedAt.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public Setup? Get(Guid id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT TemplateId, TemplateVersion, ValuesJson, CreatedAt FROM Setups WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        return new Setup(
            id,
            reader.GetString(0),
            reader.GetInt32(1),
            SetupJson.Deserialize(reader.GetString(2)),
            DateTimeOffset.Parse(reader.GetString(3), System.Globalization.CultureInfo.InvariantCulture));
    }

    public IReadOnlyList<Setup> ListByTemplate(string templateId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id FROM Setups WHERE TemplateId = $tid ORDER BY CreatedAt;";
        cmd.Parameters.AddWithValue("$tid", templateId);
        var ids = new List<Guid>();
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
                ids.Add(Guid.Parse(reader.GetString(0)));
        }

        var result = new List<Setup>(ids.Count);
        foreach (var id in ids)
        {
            var s = Get(id);
            if (s is not null)
                result.Add(s);
        }
        return result;
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }
}
