using RedGraphite.Core.Profiles;
using RedGraphite.Storage.Profiles;
using Xunit;

namespace RedGraphite.Tests;

public sealed class SqliteProfileRepositoryTests
{
    [Fact]
    public async Task SavesReadsUpdatesAndDeletesProfiles()
    {
        var path = Path.Combine(Path.GetTempPath(), $"red-graphite-{Guid.NewGuid():N}", "profiles.db");
        try
        {
            var repository = new SqliteProfileRepository(path);
            await repository.InitializeAsync();

            var now = DateTimeOffset.UtcNow;
            var profile = new VpnProfile(Guid.NewGuid(), "Node A", VpnProtocol.Vless,
                "node.example", 443, "Test", now, now);

            await repository.SaveAsync(profile);
            var stored = Assert.Single(await repository.GetAllAsync());
            Assert.Equal(profile.Id, stored.Id);
            Assert.Equal(profile.Server, stored.Server);

            var updated = profile with { Name = "Node B", UpdatedAt = DateTimeOffset.UtcNow };
            await repository.SaveAsync(updated);
            Assert.Equal("Node B", Assert.Single(await repository.GetAllAsync()).Name);

            await repository.DeleteAsync(profile.Id);
            Assert.Empty(await repository.GetAllAsync());
        }
        finally
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is not null && Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
