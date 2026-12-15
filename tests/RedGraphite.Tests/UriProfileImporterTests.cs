using System.Text;\nusing System.Text.Json;
using RedGraphite.Core.Profiles;
using Xunit;

namespace RedGraphite.Tests;

public sealed class UriProfileImporterTests
{
    private readonly UriProfileImporter _importer = new();

    [Fact]
    public void ImportsVlessUriAndSeparatesCredentialPayload()
    {
        var result = _importer.ImportText("vless://secret-id@edge.example:443?security=reality&pbk=public-key&sid=01#Main");

        var profile = Assert.Single(result.Profiles);
        Assert.Equal(VpnProtocol.Vless, profile.Protocol);
        Assert.Equal("edge.example", profile.Server);
        Assert.Equal(443, profile.Port);
        Assert.Equal("Main", profile.Name);
        Assert.DoesNotContain("secret-id", profile.Name);\n        var secret = JsonSerializer.Deserialize<Dictionary<string,string>>(profile.Secret!);\n        Assert.Equal("secret-id", secret!["id"]);\n        Assert.Equal("reality", profile.Options!.Security);\n        Assert.Equal("public-key", profile.Options.PublicKey);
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
        Assert.Equal("VMess node", profile.Name);\n        Assert.Contains("secret", profile.Secret);
    }

    [Fact]
    public void ImportsShadowsocksUri()
    {
        var profile = Assert.Single(_importer.ImportText("ss://method:password@ss.example:8388#Fast").Profiles);

        Assert.Equal(VpnProtocol.Shadowsocks, profile.Protocol);
        Assert.Equal("ss.example", profile.Server);
        Assert.Equal(8388, profile.Port);
        Assert.Equal("Fast", profile.Name);\n        Assert.Contains("password", profile.Secret);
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
