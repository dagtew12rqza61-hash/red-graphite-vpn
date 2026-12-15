using System.Text.Json;
using System.Text.Json.Nodes;
using RedGraphite.Core.Engine;
using RedGraphite.Core.Profiles;

namespace RedGraphite.Storage.Engine;

public sealed class SingBoxConfigGenerator:IEngineConfigGenerator
{
    public string EngineName=>"sing-box";
    public string Generate(VpnProfile p,string secretJson,bool enableTun=true)
    {
        var secrets=EngineProfileOptions.ReadSecrets(secretJson);var o=EngineProfileOptions.Read(p);
        if(p.Protocol is VpnProtocol.Vless or VpnProtocol.Vmess or VpnProtocol.Trojan)
        {
            var transportName=o.Network?.ToLowerInvariant();
            if(transportName is not (null or "" or "tcp" or "ws" or "websocket" or "grpc"))
                throw new NotSupportedException($"sing-box transport '{transportName}' is not implemented by this config generator.");
            if(o.Security is not (null or "" or "none" or "tls" or "reality"))
                throw new NotSupportedException($"sing-box security '{o.Security}' is not supported.");
            if(string.Equals(o.Security,"reality",StringComparison.OrdinalIgnoreCase)&&p.Protocol!=VpnProtocol.Vless)
                throw new NotSupportedException("Reality is currently supported only for VLESS profiles.");
        }
        var outbound=new JsonObject{["tag"]="proxy",["server"]=p.Server,["server_port"]=p.Port??443};
        switch(p.Protocol)
        {
            case VpnProtocol.Vless:
                outbound["type"]="vless";outbound["uuid"]=EngineProfileOptions.Required(secrets,"id");outbound["flow"]=o.Flow??"";
                break;
            case VpnProtocol.Vmess:
                outbound["type"]="vmess";outbound["uuid"]=EngineProfileOptions.Required(secrets,"uuid");outbound["alter_id"]=o.AlterId;outbound["security"]=o.Method??"auto";
                break;
            case VpnProtocol.Trojan:
                outbound["type"]="trojan";outbound["password"]=EngineProfileOptions.Required(secrets,"password");
                break;
            case VpnProtocol.Shadowsocks:
                outbound["type"]="shadowsocks";outbound["method"]=o.Method??"aes-128-gcm";outbound["password"]=EngineProfileOptions.Required(secrets,"password");
                break;
            case VpnProtocol.Socks:
            case VpnProtocol.Http:
            case VpnProtocol.Https:
                outbound["type"]=p.Protocol==VpnProtocol.Socks?"socks":"http";
                if(secrets.TryGetValue("username",out var username)){outbound["username"]=username;outbound["password"]=secrets.GetValueOrDefault("password")??"";}
                if(p.Port is null)outbound["server_port"]=p.Protocol==VpnProtocol.Socks?1080:p.Protocol==VpnProtocol.Https?443:80;
                break;
            default:throw new NotSupportedException($"sing-box config generation does not support {p.Protocol}.");
        }
        if(!string.IsNullOrWhiteSpace(o.Security)||(p.Protocol is VpnProtocol.Trojan or VpnProtocol.Https))
        {
            var tls=new JsonObject{["enabled"]=true,["server_name"]=o.ServerName??p.Server,["insecure"]=o.AllowInsecure};
            if(!string.IsNullOrWhiteSpace(o.Fingerprint))tls["utls"]=new JsonObject{["enabled"]=true,["fingerprint"]=o.Fingerprint};
            if(string.Equals(o.Security,"reality",StringComparison.OrdinalIgnoreCase))
                tls["reality"]=new JsonObject{["enabled"]=true,["public_key"]=o.PublicKey,["short_id"]=o.ShortId};
            outbound["tls"]=tls;
        }
        var network=o.Network?.ToLowerInvariant();
        if(network=="ws")outbound["transport"]=new JsonObject{["type"]="ws",["path"]=o.Path??"/",["headers"]=new JsonObject{["Host"]=o.Host??p.Server}};
        else if(network=="grpc")outbound["transport"]=new JsonObject{["type"]="grpc",["service_name"]=o.ServiceName??""};
        var inbounds=new JsonArray();
        if(enableTun)inbounds.Add(new JsonObject{["type"]="tun",["tag"]="tun-in",["interface_name"]="RedGraphite",["address"]=new JsonArray("172.19.0.1/30"),["auto_route"]=true,["strict_route"]=true,["dns_mode"]="hijack",["stack"]="system"});
        else inbounds.Add(new JsonObject{["type"]="mixed",["tag"]="mixed-in",["listen"]="127.0.0.1",["listen_port"]=2080});
        var root=new JsonObject{
          ["log"]=new JsonObject{["level"]="info",["timestamp"]=true},
          ["dns"]=new JsonObject{
            ["servers"]=new JsonArray(
              new JsonObject{["type"]="https",["tag"]="remote-dns",["server"]="1.1.1.1",["server_port"]=443,["path"]="/dns-query",["tls"]=new JsonObject{["enabled"]=true,["server_name"]="cloudflare-dns.com"},["detour"]="proxy"},
              new JsonObject{["type"]="local",["tag"]="direct"}),
            ["final"]="remote-dns",["strategy"]="prefer_ipv4"},
          ["inbounds"]=inbounds,
          ["outbounds"]=new JsonArray(outbound,new JsonObject{["type"]="direct",["tag"]="direct"},new JsonObject{["type"]="block",["tag"]="block"}),
          ["route"]=new JsonObject{["auto_detect_interface"]=true,["final"]="proxy",["rules"]=new JsonArray(new JsonObject{["ip_is_private"]=true,["outbound"]="direct"})}
        };
        return root.ToJsonString(new JsonSerializerOptions{WriteIndented=true});
    }
}
