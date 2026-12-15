using System.Text;
using System.Text.Json;

namespace RedGraphite.Core.Profiles;

public sealed class UriProfileImporter : IProfileImporter
{
    public ImportBatchResult ImportText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var profiles = new List<ImportedProfile>();
        var failures = new List<ImportFailure>();
        foreach (var raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
            try { profiles.Add(ParseLine(line)); }
            catch (Exception ex) when (ex is ProfileImportException or UriFormatException or JsonException or FormatException or ArgumentException)
            { failures.Add(new ImportFailure(SafeInputLabel(line), ex is ProfileImportException ? ex.Message : "Некорректная или неполная конфигурация профиля.")); }
        }
        return new ImportBatchResult(profiles, failures);
    }

    private static ImportedProfile ParseLine(string input)
    {
        if (input.StartsWith("vmess://", StringComparison.OrdinalIgnoreCase)) return ParseVmess(input);
        if (input.StartsWith("ss://", StringComparison.OrdinalIgnoreCase)) return ParseShadowsocks(input);
        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri)) throw new ProfileImportException("Некорректная ссылка.");
        var protocol = uri.Scheme.ToLowerInvariant() switch
        {
            "vless" => VpnProtocol.Vless, "trojan" => VpnProtocol.Trojan,
            "socks" or "socks5" => VpnProtocol.Socks, "http" => VpnProtocol.Http, "https" => VpnProtocol.Https,
            _ => VpnProtocol.Unknown
        };
        if (protocol == VpnProtocol.Unknown || string.IsNullOrWhiteSpace(uri.Host))
            throw new ProfileImportException("Протокол не поддерживается или сервер не указан.");
        var query = ParseQuery(uri.Query);
        var userInfo = Uri.UnescapeDataString(uri.UserInfo);
        if (string.IsNullOrWhiteSpace(userInfo) && protocol is VpnProtocol.Vless or VpnProtocol.Trojan)
            throw new ProfileImportException("В ссылке отсутствуют учётные данные.");
        string? secret = protocol switch
        {
            VpnProtocol.Vless => JsonSerializer.Serialize(new Dictionary<string,string> { ["id"] = userInfo }),
            VpnProtocol.Trojan => JsonSerializer.Serialize(new Dictionary<string,string> { ["password"] = userInfo }),
            VpnProtocol.Socks or VpnProtocol.Http or VpnProtocol.Https when !string.IsNullOrEmpty(userInfo) => SerializeUserInfo(userInfo),
            _ => null
        };
        var opts = new ProfileConnectionOptions(
            Network: Get(query, "type") ?? Get(query, "network"),
            Security: Get(query, "security"),
            ServerName: Get(query, "sni") ?? Get(query, "servername"),
            Fingerprint: Get(query, "fp"),
            PublicKey: Get(query, "pbk") ?? Get(query, "publickey"),
            ShortId: Get(query, "sid") ?? Get(query, "shortid"),
            SpiderX: Get(query, "spx"),
            Flow: Get(query, "flow"),
            Path: Get(query, "path"),
            Host: Get(query, "host"),
            ServiceName: Get(query, "serviceName"),
            Tls: Get(query, "tls"),
            AllowInsecure: Get(query, "allowInsecure") is "1" or "true");
        if (protocol == VpnProtocol.Vless && string.Equals(opts.Security, "reality", StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrWhiteSpace(opts.PublicKey) || string.IsNullOrWhiteSpace(opts.ShortId)))
            throw new ProfileImportException("Для VLESS Reality обязательны параметры pbk и sid.");
        var name = Decode(uri.Fragment.TrimStart('#'));
        if (string.IsNullOrWhiteSpace(name)) name = $"{protocol} — {uri.Host}";
        return new ImportedProfile(name, protocol, uri.Host, uri.IsDefaultPort ? null : uri.Port, "URI", null, secret, opts);
    }

    private static ImportedProfile ParseVmess(string input)
    {
        var json = DecodeBase64(input["vmess://".Length..]);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var server = GetJson(root, "add");
        if (string.IsNullOrWhiteSpace(server)) throw new ProfileImportException("В VMess JSON отсутствует адрес сервера.");
        var portRaw = GetJson(root, "port");
        if (!int.TryParse(portRaw, out var port) || port is < 1 or > 65535) throw new ProfileImportException("Некорректный порт VMess.");
        var uuid = GetJson(root, "id");
        if (string.IsNullOrWhiteSpace(uuid)) throw new ProfileImportException("В VMess JSON отсутствует UUID.");
        var options = new ProfileConnectionOptions(
            Network: GetJson(root, "net"), Security: GetJson(root, "tls"),
            ServerName: GetJson(root, "sni") ?? GetJson(root, "host"),
            Host: GetJson(root, "host"), Path: GetJson(root, "path"),
            Method: GetJson(root, "scy"), AlterId: int.TryParse(GetJson(root, "aid"), out var aid) ? aid : 0,
            Tls: GetJson(root, "tls"));
        return new ImportedProfile(GetJson(root, "ps") ?? $"VMess — {server}", VpnProtocol.Vmess, server, port,
            "VMess JSON", null, JsonSerializer.Serialize(new Dictionary<string,string> { ["uuid"] = uuid }), options);
    }

    private static ImportedProfile ParseShadowsocks(string input)
    {
        var value = input["ss://".Length..];
        var hash = value.IndexOf('#'); var fragment = hash >= 0 ? value[(hash + 1)..] : "";
        if (hash >= 0) value = value[..hash];
        var q = value.IndexOf('?'); if (q >= 0) value = value[..q];
        string userInfo; string hostPort;
        var at = value.LastIndexOf('@');
        if (at >= 0) { userInfo = value[..at]; hostPort = value[(at + 1)..]; }
        else
        {
            var decoded = DecodeBase64(value);
            at = decoded.LastIndexOf('@');
            if (at < 0) throw new ProfileImportException("Не удалось разобрать Shadowsocks URI.");
            userInfo = decoded[..at]; hostPort = decoded[(at + 1)..];
        }
        if (!Uri.TryCreate("ss://" + hostPort, UriKind.Absolute, out var endpoint) || endpoint.Port is < 1 or > 65535)
            throw new ProfileImportException("Некорректный сервер Shadowsocks.");
        var decodedUser = userInfo.Contains(':') ? Uri.UnescapeDataString(userInfo) : DecodeBase64(userInfo);
        var split = decodedUser.IndexOf(':');
        if (split <= 0 || split == decodedUser.Length - 1) throw new ProfileImportException("В Shadowsocks URI отсутствуют method/password.");
        var method = decodedUser[..split]; var password = decodedUser[(split + 1)..];
        return new ImportedProfile(string.IsNullOrWhiteSpace(fragment) ? $"Shadowsocks — {endpoint.Host}" : Decode(fragment),
            VpnProtocol.Shadowsocks, endpoint.Host, endpoint.Port, "Shadowsocks URI", null,
            JsonSerializer.Serialize(new Dictionary<string,string> { ["password"] = password }),
            new ProfileConnectionOptions(Method: method, Cipher: method));
    }

    private static string SerializeUserInfo(string value)
    {
        var split=value.IndexOf(':');
        if(split<1) return JsonSerializer.Serialize(new Dictionary<string,string>{{"username",value},{"password",""}});
        return JsonSerializer.Serialize(new Dictionary<string,string>{{"username",value[..split]},{"password",value[(split+1)..]}});
    }
    private static Dictionary<string,string> ParseQuery(string query)
    {
        var result = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            result[Uri.UnescapeDataString(pair[0].Replace('+',' '))] = pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+',' ')) : "";
        }
        return result;
    }
    private static string? Get(Dictionary<string,string> values, string key) => values.TryGetValue(key, out var value) ? value : null;
    private static string? GetJson(JsonElement root, string key) => root.TryGetProperty(key, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString() : null;
    private static string DecodeBase64(string value)
    {
        var normalized = value.Replace('-', '+').Replace('_', '/');
        normalized = normalized.PadRight(normalized.Length + ((4 - normalized.Length % 4) % 4), '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
    }
    private static string Decode(string value) { try { return Uri.UnescapeDataString(value); } catch { return value; } }
    private static string SafeInputLabel(string input) => Uri.TryCreate(input, UriKind.Absolute, out var uri) && uri.Host.Length > 0
        ? $"{uri.Scheme}://{uri.Host}" : input.Length > 24 ? input[..24] + "…" : input;
}
