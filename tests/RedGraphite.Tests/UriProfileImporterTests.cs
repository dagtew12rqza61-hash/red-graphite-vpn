using System.Text;
using RedGraphite.Core.Profiles;
using Xunit;

namespace RedGraphite.Tests;

public sealed class UriProfileImporterTests
{
    private readonly UriProfileImporter _importer = new();

    [Fact]
    public void ImportsVlessUriWithoutPersistingCredentials()
    {
        var result = _importer.ImportText("vless://secret-id@edge.example:443?security=reality#Main");

        var profile = Assert.Single(result.Profiles);
        Assert.Equal(VpnProtocol.Vless, profile.Protocol);
        Assert.Equal("edge.example", profile.Server);
        Assert.Equal(443, profile.Port);
        Assert.Equal("Main", profile.Name);
        Assert.DoesNotContain("secret-id", profile.Name);
    }

    [Fact]
    public void ImportsVmessBase64Json()
    {
        const string json = """{"v":"2","ps":"VMess node","add":"vmess.example","port":"8443","id":"secret"}""";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

        var profile = Assert.Single(_importer.ImportText($"vmess://{encoded}").Profiles);
        Assert.Equal(VpnProtocol.Vmess, profile.Protocol);
        Assert.Equal("vmess.example", profile.Server);
        Assert.Equal(8443, profile.Port);
        Assert.Equal("VMess node", profile.Name);
    }

    [Fact]
    public void ImportsShadowsocksUri()
    {
        var profile = Assert.Single(_importer.ImportText("ss://method:password@ss.example:8388#Fast").Profiles);

        Assert.Equal(VpnProtocol.Shadowsocks, profile.Protocol);
        Assert.Equal("ss.example", profile.Server);
        Assert.Equal(8388, profile.Port);
        Assert.Equal("Fast", profile.Name);
    }

    [Fact]
    public void ReturnsFailuresAndContinuesImporting()
    {
        var result = _importer.ImportText("not-a-link\nvless://id@valid.example:443#Valid");

        Assert.Single(result.Profiles);
        Assert.Single(result.Failures);
    }

    [Fact]
    public void IgnoresCommentLines()
    {
        var result = _importer.ImportText("# subscription header\nvless://id@node.example:443");

        Assert.Single(result.Profiles);
        Assert.Empty(result.Failures);
    }
}
