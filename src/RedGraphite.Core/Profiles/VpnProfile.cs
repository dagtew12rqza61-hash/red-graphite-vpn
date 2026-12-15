namespace RedGraphite.Core.Profiles;

public enum VpnProtocol
{
    Vless,
    Vmess,
    Shadowsocks,
    Trojan,
    Socks,
    Http,
    Https,
    WireGuard,
    OpenVpn,
    Unknown
}

public sealed record VpnProfile(
    Guid Id,
    string Name,
    VpnProtocol Protocol,
    string Server,
    int? Port,
    string? Group,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? SecretReference = null);

public sealed record ImportedProfile(
    string Name,
    VpnProtocol Protocol,
    string Server,
    int? Port,
    string SourceFormat,
    string? Remarks = null);

public sealed record ImportFailure(string Input, string Reason);

public sealed record ImportBatchResult(
    IReadOnlyList<ImportedProfile> Profiles,
    IReadOnlyList<ImportFailure> Failures);
