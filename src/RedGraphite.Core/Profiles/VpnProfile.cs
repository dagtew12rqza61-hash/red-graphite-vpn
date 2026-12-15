namespace RedGraphite.Core.Profiles;

public enum VpnProtocol { Vless, Vmess, Shadowsocks, Trojan, Socks, Http, Https, WireGuard, OpenVpn, Unknown }

public sealed record VpnProfile(
    Guid Id,
    string Name,
    VpnProtocol Protocol,
    string Server,
    int? Port,
    string? Group,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? SecretReference = null,
    string? EngineOptionsJson = null);

public sealed record ProfileConnectionOptions(
    string? Network = null,
    string? Security = null,
    string? ServerName = null,
    string? Fingerprint = null,
    string? PublicKey = null,
    string? ShortId = null,
    string? SpiderX = null,
    string? Flow = null,
    string? Path = null,
    string? Host = null,
    string? ServiceName = null,
    string? Method = null,
    string? Cipher = null,
    int AlterId = 0,
    string? Tls = null,
    bool AllowInsecure = false);

public sealed record ImportedProfile(
    string Name,
    VpnProtocol Protocol,
    string Server,
    int? Port,
    string SourceFormat,
    string? Remarks = null,
    string? Secret = null,
    ProfileConnectionOptions? Options = null);

public sealed record ImportFailure(string Input, string Reason);
public sealed record ImportBatchResult(IReadOnlyList<ImportedProfile> Profiles, IReadOnlyList<ImportFailure> Failures);
