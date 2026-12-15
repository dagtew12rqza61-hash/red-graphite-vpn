using System.Text.Json;
using System.Text.Json.Nodes;
using RedGraphite.Core.Engine;
using RedGraphite.Core.Profiles;

namespace RedGraphite.Storage.Engine;

public sealed class XrayConfigGenerator:IEngineConfigGenerator
{
    public string EngineName=>"xray";
    public string Generate(VpnProfile p,string secretJson,bool enableTun=true)
    {
        var secrets=EngineProfileOptions.ReadSecrets(secretJson);var o=EngineProfileOptions.Read(p);
        if(p.Protocol is VpnProtocol.Vless or VpnProtocol.Vmess or VpnProtocol.Trojan or VpnProtocol.Https)
        {
            var network=o.Network?.ToLowerInvariant();
            if(network is not (null or "" or "tcp" or "ws" or "websocket" or "grpc"))
                throw new NotSupportedException($"Xray transport '{network}' is not implemented by this config generator.");
            if(o.Security is not (null or "" or "none" or "tls" or "reality"))
                throw new NotSupportedException($"Xray security '{o.Security}' is not supported.");
            if(string.Equals(o.Security,"reality",StringComparison.OrdinalIgnoreCase)&&p.Protocol!=VpnProtocol.Vless)
                throw new NotSupportedException("Reality is currently supported only for VLESS profiles.");
        }
        JsonObject outbound;
        switch(p.Protocol)
        {
            case VpnProtocol.Vless:
                outbound=new JsonObject{["tag"]="proxy",["protocol"]="vless",["settings"]=new JsonObject{["vnext"]=new JsonArray(new JsonObject{["address"]=p.Server,["port"]=p.Port??443,["users"]=new JsonArray(new JsonObject{["id"]=EngineProfileOptions.Required(secrets,"id"),["encryption"]="none",["flow"]=o.Flow??""})})}};
                break;
            case VpnProtocol.Vmess:
                outbound=new JsonObject{["tag"]="proxy",["protocol"]="vmess",["settings"]=new JsonObject{["vnext"]=new JsonArray(new JsonObject{["address"]=p.Server,["port"]=p.Port??443,["users"]=new JsonArray(new JsonObject{["id"]=EngineProfileOptions.Required(secrets,"uuid"),["alterId"]=o.AlterId,["security"]=o.Method??"auto"})})}};
                break;
            case VpnProtocol.Trojan:
                outbound=new JsonObject{["tag"]="proxy",["protocol"]="trojan",["settings"]=new JsonObject{["servers"]=new JsonArray(new JsonObject{["address"]=p.Server,["port"]=p.Port??443,["password"]=EngineProfileOptions.Required(secrets,"password")})}};
                break;
            case VpnProtocol.Shadowsocks:
                outbound=new JsonObject{["tag"]="proxy",["protocol"]="shadowsocks",["settings"]=new JsonObject{["servers"]=new JsonArray(new JsonObject{["address"]=p.Server,["port"]=p.Port??8388,["method"]=o.Method??"aes-128-gcm",["password"]=EngineProfileOptions.Required(secrets,"password")})}};
                break;
            case VpnProtocol.Socks:
            case VpnProtocol.Http:
            case VpnProtocol.Https:
                var users=new JsonArray();
                if(secrets.TryGetValue("username",out var username))
                    users.Add(new JsonObject{["user"]=username,["pass"]=secrets.GetValueOrDefault("password")??""});
                var server=new JsonObject{["address"]=p.Server,["port"]=p.Port??(p.Protocol==VpnProtocol.Socks?1080:p.Protocol==VpnProtocol.Https?443:80)};
                if(users.Count>0)server["users"]=users;
                outbound=new JsonObject{["tag"]="proxy",["protocol"]=p.Protocol==VpnProtocol.Socks?"socks":"http",["settings"]=new JsonObject{["servers"]=new JsonArray(server)}};
                break;
            default: throw new NotSupportedException($"Xray config generation does not support {p.Protocol}.");
        }
        if(p.Protocol is VpnProtocol.Vless or VpnProtocol.Vmess or VpnProtocol.Trojan)
        {
            var security=(p.Protocol is VpnProtocol.Trojan or VpnProtocol.Https) && NormalizeSecurity(o.Security)=="none"?"tls":NormalizeSecurity(o.Security);
            var stream=new JsonObject{["network"]=NormalizeNetwork(o.Network),["security"]=security};
            if(security=="reality")
                stream["realitySettings"]=new JsonObject{["serverName"]=o.ServerName??p.Server,["fingerprint"]=o.Fingerprint??"chrome",["publicKey"]=o.PublicKey,["shortId"]=o.ShortId,["spiderX"]=o.SpiderX??""};
            else if(security=="tls")
                stream["tlsSettings"]=new JsonObject{["serverName"]=o.ServerName??p.Server,["fingerprint"]=o.Fingerprint??"chrome",["allowInsecure"]=o.AllowInsecure};
            if(NormalizeNetwork(o.Network)=="ws")stream["wsSettings"]=new JsonObject{["path"]=o.Path??"/",["headers"]=new JsonObject{["Host"]=o.Host??o.ServerName??p.Server}};
            if(NormalizeNetwork(o.Network)=="grpc")stream["grpcSettings"]=new JsonObject{["serviceName"]=o.ServiceName??""};
            outbound["streamSettings"]=stream;
        }
        var root=new JsonObject{["log"]=new JsonObject{["loglevel"]="warning"},["inbounds"]=new JsonArray(new JsonObject{["tag"]="socks-in",["listen"]="127.0.0.1",["port"]=10808,["protocol"]="socks",["settings"]=new JsonObject{["udp"]=true}}),["outbounds"]=new JsonArray(outbound,new JsonObject{["tag"]="direct",["protocol"]="freedom"},new JsonObject{["tag"]="block",["protocol"]="blackhole"}),["routing"]=new JsonObject{["domainStrategy"]="AsIs",["rules"]=new JsonArray(new JsonObject{["type"]="field",["ip"]=new JsonArray("geoip:private"),["outboundTag"]="direct"})}};
        return root.ToJsonString(new JsonSerializerOptions{WriteIndented=true});
    }
    private static string NormalizeNetwork(string? n)=>string.IsNullOrWhiteSpace(n)?"tcp":n.ToLowerInvariant() switch{"httpupgrade"=>"httpupgrade","h2"=>"http","websocket"=>"ws",var x=>x};
    private static string NormalizeSecurity(string? s)=>s?.ToLowerInvariant() switch{"reality"=>"reality","tls"=>"tls",_=>"none"};
}
