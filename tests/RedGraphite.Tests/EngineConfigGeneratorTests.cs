using System.Text.Json;
using RedGraphite.Core.Profiles;
using RedGraphite.Storage.Engine;
using Xunit;

namespace RedGraphite.Tests;

public sealed class EngineConfigGeneratorTests
{
    [Fact]
    public void GeneratesXrayVlessRealityConfiguration()
    {
        var now=DateTimeOffset.UtcNow;
        var options=System.Text.Json.JsonSerializer.Serialize(new ProfileConnectionOptions(
            Network:"tcp",Security:"reality",ServerName:"www.example.com",Fingerprint:"chrome",
            PublicKey:"public-key",ShortId:"01",Flow:"xtls-rprx-vision"));
        var profile=new VpnProfile(Guid.NewGuid(),"Reality",VpnProtocol.Vless,"node.example",443,null,now,now,null,options);
        var config=new XrayConfigGenerator().Generate(profile,"""{"id":"00000000-0000-0000-0000-000000000001"}""");
        using var doc=JsonDocument.Parse(config);
        var outbound=doc.RootElement.GetProperty("outbounds")[0];
        Assert.Equal("vless",outbound.GetProperty("protocol").GetString());
        Assert.Equal("reality",outbound.GetProperty("streamSettings").GetProperty("security").GetString());
        Assert.Equal("public-key",outbound.GetProperty("streamSettings").GetProperty("realitySettings").GetProperty("publicKey").GetString());
    }

    [Fact]
    public void GeneratesSingBoxTunAndDnsConfiguration()
    {
        var now=DateTimeOffset.UtcNow;
        var profile=new VpnProfile(Guid.NewGuid(),"VLESS",VpnProtocol.Vless,"node.example",443,null,now,now,null,
            System.Text.Json.JsonSerializer.Serialize(new ProfileConnectionOptions(Security:"tls",ServerName:"node.example")));
        var config=new SingBoxConfigGenerator().Generate(profile,"""{"id":"00000000-0000-0000-0000-000000000001"}""",true);
        using var doc=JsonDocument.Parse(config);
        Assert.Equal("tun",doc.RootElement.GetProperty("inbounds")[0].GetProperty("type").GetString());
        Assert.True(doc.RootElement.GetProperty("inbounds")[0].GetProperty("auto_route").GetBoolean());
        Assert.True(doc.RootElement.TryGetProperty("dns",out _));
    }
}
