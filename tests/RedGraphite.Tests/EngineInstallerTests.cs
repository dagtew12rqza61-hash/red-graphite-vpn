using Xunit;
using RedGraphite.Core.Engine;
using RedGraphite.Storage.Engine;

namespace RedGraphite.Tests;

public sealed class EngineInstallerTests
{
    [Fact]
    public void ExecutablePath_UsesApplicationManagedEngineDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var installer = new EngineInstaller(installRoot: root);

        Assert.Equal(Path.Combine(root, "xray", "xray.exe"), installer.GetExecutablePath(VpnEngineKind.Xray));
        Assert.Equal(Path.Combine(root, "sing-box", "sing-box.exe"), installer.GetExecutablePath(VpnEngineKind.SingBox));
    }

    [Fact]
    public void SafeArchiveEntry_AllowsFilesInsideInstallDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "red-graphite-engine-test");

        Assert.True(EngineInstaller.IsSafeArchiveEntry(root, "sing-box.exe"));
        Assert.True(EngineInstaller.IsSafeArchiveEntry(root, "data/geoip.db"));
    }

    [Theory]
    [InlineData("../outside.exe")]
    [InlineData("folder/../../outside.exe")]
    [InlineData("/absolute/outside.exe")]
    public void SafeArchiveEntry_RejectsPathTraversal(string entry)
    {
        var root = Path.Combine(Path.GetTempPath(), "red-graphite-engine-test");

        Assert.False(EngineInstaller.IsSafeArchiveEntry(root, entry));
    }

    [Fact]
    public async Task GetStatus_ReturnsNotInstalledWhenBinaryIsMissing()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var installer = new EngineInstaller(installRoot: root);

        var status = await installer.GetStatusAsync(VpnEngineKind.SingBox);

        Assert.False(status.Installed);
        Assert.Null(status.Version);
        Assert.EndsWith(Path.Combine("sing-box", "sing-box.exe"), status.ExecutablePath);
    }
}
