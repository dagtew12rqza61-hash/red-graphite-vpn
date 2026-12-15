using RedGraphite.Core.Profiles;

namespace RedGraphite.Storage.Profiles;

public sealed record ProfileCatalogImportResult(
    int Added,
    int SkippedAsDuplicates,
    IReadOnlyList<ImportFailure> Failures);

public sealed class ProfileCatalog
{
    private readonly IProfileRepository _repository;
    private readonly IProfileImporter _importer;

    public ProfileCatalog(IProfileRepository repository, IProfileImporter importer)
    {
        _repository = repository;
        _importer = importer;
    }

    public async Task<ProfileCatalogImportResult> ImportTextAsync(
        string text,
        string? group = null,
        CancellationToken cancellationToken = default)
    {
        var parsed = _importer.ImportText(text);
        var existing = await _repository.GetAllAsync(cancellationToken);
        var keys = existing.Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;
        var duplicates = 0;
        var now = DateTimeOffset.UtcNow;

        foreach (var item in parsed.Profiles)
        {
            var key = Key(item);
            if (!keys.Add(key))
            {
                duplicates++;
                continue;
            }

            var profile = new VpnProfile(
                Guid.NewGuid(),
                item.Name,
                item.Protocol,
                item.Server,
                item.Port,
                group,
                now,
                now);

            await _repository.SaveAsync(profile, cancellationToken);
            added++;
        }

        return new ProfileCatalogImportResult(added, duplicates, parsed.Failures);
    }

    private static string Key(VpnProfile profile) =>
        $"{profile.Protocol}|{profile.Server.Trim()}|{profile.Port?.ToString() ?? string.Empty}";

    private static string Key(ImportedProfile profile) =>
        $"{profile.Protocol}|{profile.Server.Trim()}|{profile.Port?.ToString() ?? string.Empty}";
}
