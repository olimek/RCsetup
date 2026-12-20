using Microsoft.Data.Sqlite;
using RCsetup.Domain;

namespace RCsetup.Data;

/// <summary>
/// Zapis i odczyt setupów w lokalnej bazie SQLite (W1, tryb offline, bez backendu).
/// Tabela Setups: Id (TEXT, GUID), TemplateId, TemplateVersion, ValuesJson (TEXT), CreatedAt (TEXT, ISO 8601), Name (TEXT).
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
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Setups') WHERE name = 'Name';";
        if (Convert.ToInt64(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "ALTER TABLE Setups ADD COLUMN Name TEXT NOT NULL DEFAULT '';";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Setups') WHERE name = 'Author';";
        if (Convert.ToInt64(cmd.ExecuteScalar()) == 0)
        {
            cmd.CommandText = "ALTER TABLE Setups ADD COLUMN Author TEXT NOT NULL DEFAULT '';";
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "CREATE INDEX IF NOT EXISTS IX_Setups_Template ON Setups(TemplateId, CreatedAt);";
        cmd.ExecuteNonQuery();
    }

    public void Save(Setup setup)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO Setups (Id, TemplateId, TemplateVersion, ValuesJson, CreatedAt, Name, Author)
            VALUES ($id, $tid, $tver, $vals, $created, $name, $author);
            """;
        cmd.Parameters.AddWithValue("$id", setup.Id.ToString());
        cmd.Parameters.AddWithValue("$name", setup.Name);
        cmd.Parameters.AddWithValue("$author", setup.Author);
        cmd.Parameters.AddWithValue("$tid", setup.TemplateId);
        cmd.Parameters.AddWithValue("$tver", setup.TemplateVersion);
        cmd.Parameters.AddWithValue("$vals", SetupJson.Serialize(setup.Values));
        cmd.Parameters.AddWithValue("$created", setup.CreatedAt.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    private const string Select = "SELECT Id, TemplateId, TemplateVersion, ValuesJson, CreatedAt, Name, Author FROM Setups ";

    private static Setup Read(SqliteDataReader row) => new(
        Guid.Parse(row.GetString(0)), row.GetString(1), row.GetInt32(2),
        SetupJson.Deserialize(row.GetString(3)),
        DateTimeOffset.Parse(row.GetString(4), System.Globalization.CultureInfo.InvariantCulture),
        row.GetString(5), row.GetString(6));

    public Setup? Get(Guid id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = Select + "WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    public IReadOnlyList<Setup> ListByTemplate(string templateId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = Select + "WHERE TemplateId = $tid ORDER BY CreatedAt DESC;";
        cmd.Parameters.AddWithValue("$tid", templateId);
        using var reader = cmd.ExecuteReader();
        var result = new List<Setup>();
        while (reader.Read()) result.Add(Read(reader));
        return result;
    }

    public IReadOnlyList<Setup> ListAll()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = Select + "ORDER BY CreatedAt DESC;";
        using var reader = cmd.ExecuteReader();
        var result = new List<Setup>();
        while (reader.Read()) result.Add(Read(reader));
        return result;
    }

    public void Delete(Guid id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Setups WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }
}
