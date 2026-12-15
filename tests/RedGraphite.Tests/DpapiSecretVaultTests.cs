using RedGraphite.Storage.Security;
using Xunit;

namespace RedGraphite.Tests;

public sealed class DpapiSecretVaultTests
{
    [Fact]
    public async Task StoresRetrievesAndDeletesCurrentUserSecret()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var directory = Path.Combine(Path.GetTempPath(), $"red-graphite-vault-{Guid.NewGuid():N}");
        try
        {
            var vault = new DpapiSecretVault(directory);
            var reference = await vault.StoreAsync("test-secret-value");

            Assert.Equal("test-secret-value", await vault.RetrieveAsync(reference));
            await vault.DeleteAsync(reference);
            Assert.Null(await vault.RetrieveAsync(reference));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RejectsMalformedSecretReferences()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var directory = Path.Combine(Path.GetTempPath(), $"red-graphite-vault-{Guid.NewGuid():N}");
        try
        {
            var vault = new DpapiSecretVault(directory);
            await Assert.ThrowsAsync<ArgumentException>(() => vault.DeleteAsync("../outside"));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
