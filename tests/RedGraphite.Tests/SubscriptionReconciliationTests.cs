using RedGraphite.Core.Profiles;
using RedGraphite.Core.Security;
using RedGraphite.Storage.Profiles;
using Xunit;

namespace RedGraphite.Tests;

public sealed class SubscriptionReconciliationTests
{
    [Fact]
    public async Task ReconciliationUpdatesAndOnlyRemovesAfterCompleteParse()
    {
        var path=Path.Combine(Path.GetTempPath(),$"red-graphite-{Guid.NewGuid():N}","profiles.db");
        var vault=new TestVault();
        try
        {
            var repository=new SqliteProfileRepository(path);
            await repository.InitializeAsync();
            var catalog=new ProfileCatalog(repository,new UriProfileImporter(),vault);
            var importer=new UriProfileImporter();
            const string group="subscription:test";
            var initial=importer.ImportText("vless://id-a@a.example:443#A\nvless://id-b@b.example:443#B");
            var first=await catalog.ReconcileSubscriptionAsync(initial,group,true);
            Assert.Equal(2,first.Added);
            var before=await repository.GetAllAsync();
            var a=before.Single(p=>p.Server=="a.example");

            var partial=importer.ImportText("vless://id-a@a.example:443#A-renamed\ninvalid-entry");
            var second=await catalog.ReconcileSubscriptionAsync(partial,group,true);
            Assert.Equal(1,second.Updated);
            Assert.Equal(0,second.Removed);
            var afterPartial=await repository.GetAllAsync();
            Assert.Equal(2,afterPartial.Count);
            Assert.Equal(a.Id,afterPartial.Single(p=>p.Server=="a.example").Id);

            var complete=importer.ImportText("vless://id-a@a.example:443#A-renamed");
            var third=await catalog.ReconcileSubscriptionAsync(complete,group,true);
            Assert.Equal(1,third.Removed);
            Assert.Single((await repository.GetAllAsync()).Where(p=>p.Group==group));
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
        {_secrets.TryGetValue(reference,out var value);return Task.FromResult(value);}
        public Task DeleteAsync(string reference,CancellationToken cancellationToken=default)
        {_secrets.Remove(reference);return Task.CompletedTask;}
    }
}
