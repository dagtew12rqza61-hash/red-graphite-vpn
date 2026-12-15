using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using RedGraphite.Core.Subscriptions;
using RedGraphite.Core.Profiles;
using RedGraphite.Core.Security;

namespace RedGraphite.Storage.Profiles;

public sealed record ProfileCatalogImportResult(int Added,int SkippedAsDuplicates,IReadOnlyList<ImportFailure> Failures);

public sealed class ProfileCatalog
{
    private readonly IProfileRepository _repository;private readonly IProfileImporter _importer;private readonly ISecretVault _vault;
    public ProfileCatalog(IProfileRepository repository,IProfileImporter importer,ISecretVault vault){_repository=repository;_importer=importer;_vault=vault;}
    public Task<ProfileCatalogImportResult> ImportTextAsync(string text,string? group=null,CancellationToken cancellationToken=default)
        =>ImportBatchAsync(_importer.ImportText(text),group,cancellationToken);
    public async Task<ProfileCatalogImportResult> ImportBatchAsync(ImportBatchResult parsed,string? group=null,CancellationToken cancellationToken=default)
    {
        var existing=(await _repository.GetAllAsync(cancellationToken)).ToList();
        var keys=existing.Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added=0;var duplicates=0;var now=DateTimeOffset.UtcNow;
        foreach(var item in parsed.Profiles)
        {
            var duplicate=false;
            if(string.IsNullOrWhiteSpace(item.Secret)) duplicate=!keys.Add(Key(item));
            else
                foreach(var candidate in existing)
                    if(await EquivalentAsync(item,candidate,cancellationToken)){duplicate=true;break;}
            if(duplicate){duplicates++;continue;}
            string? reference=null;
            try
            {
                if(!string.IsNullOrWhiteSpace(item.Secret)) reference=await _vault.StoreAsync(item.Secret,cancellationToken);
                var profile=new VpnProfile(Guid.NewGuid(),item.Name,item.Protocol,item.Server,item.Port,group,now,now,reference,
                    item.Options is null?null:JsonSerializer.Serialize(item.Options));
                await _repository.SaveAsync(profile,cancellationToken);
                existing.Add(profile);
                added++;
            }
            catch
            {
                if(reference is not null)await _vault.DeleteAsync(reference,CancellationToken.None);
                throw;
            }
        }
        return new ProfileCatalogImportResult(added,duplicates,parsed.Failures);
    }
    public async Task<SubscriptionReconcileResult> ReconcileSubscriptionAsync(
        ImportBatchResult parsed,string subscriptionGroup,bool allowRemoval,CancellationToken cancellationToken=default)
    {
        var existing=(await _repository.GetAllAsync(cancellationToken)).Where(p=>p.Group==subscriptionGroup).ToList();
        var used=new HashSet<Guid>();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var added=0;var updated=0;var unchanged=0;var removed=0;
        foreach(var item in parsed.Profiles)
        {
            var identity=Identity(item);
            if(!seen.Add(identity)){unchanged++;continue;}
            VpnProfile? match=null;
            foreach(var candidate in existing.Where(p=>!used.Contains(p.Id)))
                if(await EquivalentAsync(item,candidate,cancellationToken)){match=candidate;break;}
            if(match is not null)
            {
                used.Add(match.Id);
                var options=item.Options is null?null:JsonSerializer.Serialize(item.Options);
                if(match.Name!=item.Name||match.EngineOptionsJson!=options)
                {
                    await _repository.SaveAsync(match with{Name=item.Name,UpdatedAt=DateTimeOffset.UtcNow,EngineOptionsJson=options},cancellationToken);
                    updated++;
                }
                else unchanged++;
                continue;
            }
            string? reference=null;
            try
            {
                if(!string.IsNullOrWhiteSpace(item.Secret))reference=await _vault.StoreAsync(item.Secret,cancellationToken);
                var now=DateTimeOffset.UtcNow;
                await _repository.SaveAsync(new VpnProfile(Guid.NewGuid(),item.Name,item.Protocol,item.Server,item.Port,
                    subscriptionGroup,now,now,reference,item.Options is null?null:JsonSerializer.Serialize(item.Options)),cancellationToken);
                added++;
            }
            catch
            {
                if(reference is not null)await _vault.DeleteAsync(reference,CancellationToken.None);
                throw;
            }
        }
        if(allowRemoval&&parsed.Failures.Count==0&&parsed.Profiles.Count>0)
        {
            foreach(var stale in existing.Where(p=>!used.Contains(p.Id)))
            {
                await _repository.DeleteAsync(stale.Id,cancellationToken);
                if(stale.SecretReference is not null)await _vault.DeleteAsync(stale.SecretReference,cancellationToken);
                removed++;
            }
        }
        return new SubscriptionReconcileResult(added,updated,removed,unchanged,parsed.Failures);
    }

    private async Task<bool> EquivalentAsync(ImportedProfile incoming,VpnProfile existing,CancellationToken ct)
    {
        if(incoming.Protocol!=existing.Protocol||!incoming.Server.Equals(existing.Server,StringComparison.OrdinalIgnoreCase)||incoming.Port!=existing.Port)
            return false;
        var options=incoming.Options is null?null:JsonSerializer.Serialize(incoming.Options);
        if(!string.Equals(options,existing.EngineOptionsJson,StringComparison.Ordinal))return false;
        if(incoming.Secret is null)return existing.SecretReference is null;
        if(existing.SecretReference is null)return false;
        var stored=await _vault.RetrieveAsync(existing.SecretReference,ct);
        return string.Equals(incoming.Secret,stored,StringComparison.Ordinal);
    }

    private static string Identity(ImportedProfile item)
    {
        var secretHash=item.Secret is null?"":Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(item.Secret)));
        return $"{item.Protocol}|{item.Server.ToLowerInvariant()}|{item.Port}|{(item.Options is null?"":JsonSerializer.Serialize(item.Options))}|{secretHash}";
    }

    private static string Key(VpnProfile p)=>$"{p.Protocol}|{p.Server.Trim()}|{p.Port?.ToString()??""}|{p.EngineOptionsJson}";
    private static string Key(ImportedProfile p)=>$"{p.Protocol}|{p.Server.Trim()}|{p.Port?.ToString()??""}|{(p.Options is null?"":JsonSerializer.Serialize(p.Options))}";
}
