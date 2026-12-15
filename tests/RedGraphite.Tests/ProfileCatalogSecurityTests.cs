using System.Text.Json;
using RedGraphite.Core.Profiles;
using RedGraphite.Core.Security;
using RedGraphite.Storage.Profiles;
using Xunit;

namespace RedGraphite.Tests;

public sealed class ProfileCatalogSecurityTests
{
    [Fact]
    public async Task ImportedCredentialIsStoredOutsideProfileMetadata()
    {
        var path=Path.Combine(Path.GetTempPath(),$"red-graphite-{Guid.NewGuid():N}","profiles.db");
        var vault=new TestVault();
        try
        {
            var repository=new SqliteProfileRepository(path);
            await repository.InitializeAsync();
            var catalog=new ProfileCatalog(repository,new UriProfileImporter(),vault);
            var result=await catalog.ImportTextAsync("vless://secret-uuid@node.example:443?security=reality&pbk=public&sid=01");
            Assert.Equal(1,result.Added);
            var profile=Assert.Single(await repository.GetAllAsync());
            Assert.NotNull(profile.SecretReference);
            Assert.DoesNotContain("secret-uuid",JsonSerializer.Serialize(profile));
            var storedSecret=await vault.RetrieveAsync(profile.SecretReference!);
            Assert.NotNull(storedSecret);
            Assert.Contains("secret-uuid",storedSecret);
        }
        finally
        {
            var directory=Path.GetDirectoryName(path);
            if(directory is not null&&Directory.Exists(directory))Directory.Delete(directory,true);
        }
    }

    private sealed class TestVault:ISecretVault
    {
        private readonly Dictionary<string,string> _secrets=new();
        public Task<string> StoreAsync(string secret,CancellationToken cancellationToken=default)
        {var id=Guid.NewGuid().ToString("N");_secrets[id]=secret;return Task.FromResult(id);}
        public Task<string?> RetrieveAsync(string reference,CancellationToken cancellationToken=default)
        { _secrets.TryGetValue(reference,out var secret);return Task.FromResult(secret); }
        public Task DeleteAsync(string reference,CancellationToken cancellationToken=default)
        {_secrets.Remove(reference);return Task.CompletedTask;}
    }
}
