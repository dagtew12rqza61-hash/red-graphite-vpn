using Microsoft.Data.Sqlite;
using RedGraphite.Core.Profiles;

namespace RedGraphite.Storage.Profiles;

public sealed class SqliteProfileRepository : IProfileRepository
{
    private readonly string _connectionString;
    public SqliteProfileRepository(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = fullPath, Mode = SqliteOpenMode.ReadWriteCreate, Cache = SqliteCacheMode.Shared, Pooling = false }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA foreign_keys=ON;
            CREATE TABLE IF NOT EXISTS schema_migrations(version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS profiles(
              id TEXT PRIMARY KEY NOT NULL, name TEXT NOT NULL, protocol TEXT NOT NULL, server TEXT NOT NULL,
              port INTEGER NULL, profile_group TEXT NULL, created_at TEXT NOT NULL, updated_at TEXT NOT NULL,
              secret_reference TEXT NULL, engine_options_json TEXT NULL);
            CREATE INDEX IF NOT EXISTS ix_profiles_name ON profiles(name COLLATE NOCASE);
            CREATE INDEX IF NOT EXISTS ix_profiles_group ON profiles(profile_group);
            INSERT OR IGNORE INTO schema_migrations(version,applied_at) VALUES(1,CURRENT_TIMESTAMP);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
        await EnsureColumnAsync(connection, "profiles", "engine_options_json", "TEXT NULL", cancellationToken);
        await using var migration = connection.CreateCommand();
        migration.CommandText = "INSERT OR IGNORE INTO schema_migrations(version,applied_at) VALUES(2,CURRENT_TIMESTAMP);";
        await migration.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<VpnProfile>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,name,protocol,server,port,profile_group,created_at,updated_at,secret_reference,engine_options_json FROM profiles ORDER BY name COLLATE NOCASE;";
        var profiles = new List<VpnProfile>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            profiles.Add(new VpnProfile(Guid.Parse(reader.GetString(0)),reader.GetString(1),Enum.Parse<VpnProtocol>(reader.GetString(2)),
                reader.GetString(3),reader.IsDBNull(4)?null:reader.GetInt32(4),reader.IsDBNull(5)?null:reader.GetString(5),
                DateTimeOffset.Parse(reader.GetString(6)),DateTimeOffset.Parse(reader.GetString(7)),
                reader.IsDBNull(8)?null:reader.GetString(8),reader.IsDBNull(9)?null:reader.GetString(9)));
        return profiles;
    }

    public async Task SaveAsync(VpnProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.Server)) throw new ArgumentException("Profile name and server are required.", nameof(profile));
        if (profile.Port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(profile), "Port must be between 1 and 65535.");
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO profiles(id,name,protocol,server,port,profile_group,created_at,updated_at,secret_reference,engine_options_json)
            VALUES($id,$name,$protocol,$server,$port,$group,$created,$updated,$secret,$options)
            ON CONFLICT(id) DO UPDATE SET name=excluded.name,protocol=excluded.protocol,server=excluded.server,
              port=excluded.port,profile_group=excluded.profile_group,updated_at=excluded.updated_at,
              secret_reference=excluded.secret_reference,engine_options_json=excluded.engine_options_json;
            """;
        command.Parameters.AddWithValue("$id",profile.Id.ToString());
        command.Parameters.AddWithValue("$name",profile.Name);
        command.Parameters.AddWithValue("$protocol",profile.Protocol.ToString());
        command.Parameters.AddWithValue("$server",profile.Server);
        command.Parameters.AddWithValue("$port",(object?)profile.Port??DBNull.Value);
        command.Parameters.AddWithValue("$group",(object?)profile.Group??DBNull.Value);
        command.Parameters.AddWithValue("$created",profile.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$updated",profile.UpdatedAt.ToString("O"));
        command.Parameters.AddWithValue("$secret",(object?)profile.SecretReference??DBNull.Value);
        command.Parameters.AddWithValue("$options",(object?)profile.EngineOptionsJson??DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM profiles WHERE id=$id;";
        command.Parameters.AddWithValue("$id",id.ToString());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task EnsureColumnAsync(SqliteConnection connection,string table,string column,string declaration,CancellationToken ct)
    {
        await using var check=connection.CreateCommand();
        check.CommandText=$"PRAGMA table_info({table});";
        await using var reader=await check.ExecuteReaderAsync(ct);
        while(await reader.ReadAsync(ct)) if(reader.GetString(1).Equals(column,StringComparison.OrdinalIgnoreCase)) return;
        await reader.DisposeAsync();
        await using var alter=connection.CreateCommand();
        alter.CommandText=$"ALTER TABLE {table} ADD COLUMN {column} {declaration};";
        await alter.ExecuteNonQueryAsync(ct);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    { var connection=new SqliteConnection(_connectionString); await connection.OpenAsync(cancellationToken); return connection; }
}
