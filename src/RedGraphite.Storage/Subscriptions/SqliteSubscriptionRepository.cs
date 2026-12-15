using Microsoft.Data.Sqlite;
using RedGraphite.Core.Security;
using RedGraphite.Core.Subscriptions;

namespace RedGraphite.Storage.Subscriptions;

public sealed class SqliteSubscriptionRepository : ISubscriptionRepository
{
    private readonly string _connectionString;
    private readonly ISecretVault _vault;
    public SqliteSubscriptionRepository(string databasePath,ISecretVault vault)
    {
        _vault=vault;
        var full=Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        _connectionString=new SqliteConnectionStringBuilder{DataSource=full,Mode=SqliteOpenMode.ReadWriteCreate,Pooling=false}.ToString();
    }
    public async Task InitializeAsync(CancellationToken cancellationToken=default)
    {
        await using var c=await Open(cancellationToken);
        await using var cmd=c.CreateCommand();
        cmd.CommandText="""CREATE TABLE IF NOT EXISTS subscriptions(id TEXT PRIMARY KEY,name TEXT NOT NULL,source_secret_reference TEXT NOT NULL,refresh_interval_minutes INTEGER NOT NULL,last_updated TEXT NULL,last_error TEXT NULL);""";
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<VpnSubscription>> GetAllAsync(CancellationToken cancellationToken=default)
    {
        var list=new List<VpnSubscription>();
        await using var c=await Open(cancellationToken);
        await using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT id,name,source_secret_reference,refresh_interval_minutes,last_updated,last_error FROM subscriptions;";
        await using var reader=await cmd.ExecuteReaderAsync(cancellationToken);
        var rows=new List<(string id,string name,string secret,int interval,string? updated,string? error)>();
        while(await reader.ReadAsync(cancellationToken)) rows.Add((reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetInt32(3),reader.IsDBNull(4)?null:reader.GetString(4),reader.IsDBNull(5)?null:reader.GetString(5)));
        foreach(var row in rows)
        {
            var url=await _vault.RetrieveAsync(row.secret,cancellationToken);
            if(!Uri.TryCreate(url,UriKind.Absolute,out var source)) continue;
            list.Add(new VpnSubscription(Guid.Parse(row.id),row.name,source,row.updated is null?null:DateTimeOffset.Parse(row.updated),row.error,row.interval));
        }
        return list;
    }
    public async Task SaveAsync(VpnSubscription subscription,CancellationToken cancellationToken=default)
    {
        if(subscription.Source.Scheme is not ("http" or "https")) throw new ArgumentException("Subscription URL must use HTTP or HTTPS.");
        if(subscription.RefreshIntervalMinutes is < 5 or > 10080) throw new ArgumentOutOfRangeException(nameof(subscription));
        string? reference=null;
        var existing=await GetReferenceAsync(subscription.Id,cancellationToken);
        reference=existing;
        if(reference is null) reference=await _vault.StoreAsync(subscription.Source.AbsoluteUri,cancellationToken);
        else
        {
            var old=await _vault.RetrieveAsync(reference,cancellationToken);
            if(!string.Equals(old,subscription.Source.AbsoluteUri,StringComparison.Ordinal))
            {
                var replacement=await _vault.StoreAsync(subscription.Source.AbsoluteUri,cancellationToken);
                await _vault.DeleteAsync(reference,cancellationToken);
                reference=replacement;
            }
        }
        await using var c=await Open(cancellationToken);
        await using var cmd=c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO subscriptions(id,name,source_secret_reference,refresh_interval_minutes,last_updated,last_error)
            VALUES($id,$name,$secret,$interval,$updated,$error)
            ON CONFLICT(id) DO UPDATE SET name=excluded.name,source_secret_reference=excluded.source_secret_reference,
              refresh_interval_minutes=excluded.refresh_interval_minutes,last_updated=excluded.last_updated,last_error=excluded.last_error;
            """;
        cmd.Parameters.AddWithValue("$id",subscription.Id.ToString());cmd.Parameters.AddWithValue("$name",subscription.Name);
        cmd.Parameters.AddWithValue("$secret",reference);cmd.Parameters.AddWithValue("$interval",subscription.RefreshIntervalMinutes);
        cmd.Parameters.AddWithValue("$updated",(object?)subscription.LastUpdated?.ToString("O")??DBNull.Value);
        cmd.Parameters.AddWithValue("$error",(object?)subscription.LastError??DBNull.Value);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
    public async Task DeleteAsync(Guid id,CancellationToken cancellationToken=default)
    {
        var reference=await GetReferenceAsync(id,cancellationToken);
        await using var c=await Open(cancellationToken);await using var cmd=c.CreateCommand();
        cmd.CommandText="DELETE FROM subscriptions WHERE id=$id;";cmd.Parameters.AddWithValue("$id",id.ToString());await cmd.ExecuteNonQueryAsync(cancellationToken);
        if(reference is not null) await _vault.DeleteAsync(reference,cancellationToken);
    }
    private async Task<string?> GetReferenceAsync(Guid id,CancellationToken ct)
    { await using var c=await Open(ct);await using var cmd=c.CreateCommand();cmd.CommandText="SELECT source_secret_reference FROM subscriptions WHERE id=$id;";cmd.Parameters.AddWithValue("$id",id.ToString());return await cmd.ExecuteScalarAsync(ct) as string; }
    private async Task<SqliteConnection> Open(CancellationToken ct){var c=new SqliteConnection(_connectionString);await c.OpenAsync(ct);return c;}
}
