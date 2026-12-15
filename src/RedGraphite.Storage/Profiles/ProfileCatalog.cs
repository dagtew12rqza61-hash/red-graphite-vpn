using System.Text.Json;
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
        var existing=await _repository.GetAllAsync(cancellationToken);
        var keys=existing.Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added=0;var duplicates=0;var now=DateTimeOffset.UtcNow;
        foreach(var item in parsed.Profiles)
        {
            if(string.IsNullOrWhiteSpace(item.Secret)&&!keys.Add(Key(item))){duplicates++;continue;}
            string? reference=null;
            try
            {
                if(!string.IsNullOrWhiteSpace(item.Secret)) reference=await _vault.StoreAsync(item.Secret,cancellationToken);
                var profile=new VpnProfile(Guid.NewGuid(),item.Name,item.Protocol,item.Server,item.Port,group,now,now,reference,
                    item.Options is null?null:JsonSerializer.Serialize(item.Options));
                await _repository.SaveAsync(profile,cancellationToken);added++;
            }
            catch
            {
                if(reference is not null)await _vault.DeleteAsync(reference,CancellationToken.None);
                throw;
            }
        }
        return new ProfileCatalogImportResult(added,duplicates,parsed.Failures);
    }
    private static string Key(VpnProfile p)=>$"{p.Protocol}|{p.Server.Trim()}|{p.Port?.ToString()??""}|{p.EngineOptionsJson}";
    private static string Key(ImportedProfile p)=>$"{p.Protocol}|{p.Server.Trim()}|{p.Port?.ToString()??""}|{(p.Options is null?"":JsonSerializer.Serialize(p.Options))}";
}
