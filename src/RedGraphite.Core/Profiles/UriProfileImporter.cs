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

        foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            try
            {
                profiles.Add(ParseLine(line));
            }
            catch (ProfileImportException ex)
            {
                failures.Add(new ImportFailure(SafeInputLabel(line), ex.Message));
            }
            catch (JsonException)
            {
                failures.Add(new ImportFailure(SafeInputLabel(line), "Некорректный JSON в VMess-конфигурации."));
            }
            catch (UriFormatException)
            {
                failures.Add(new ImportFailure(SafeInputLabel(line), "Некорректный формат URI."));
            }
        }

        return new ImportBatchResult(profiles, failures);
    }

    private static ImportedProfile ParseLine(string input)
    {
        if (input.StartsWith("vmess://", StringComparison.OrdinalIgnoreCase))
            return ParseVmess(input);

        if (input.StartsWith("ss://", StringComparison.OrdinalIgnoreCase))
            return ParseShadowsocks(input);

        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri))
            throw new ProfileImportException("Некорректная ссылка.");

        var protocol = uri.Scheme.ToLowerInvariant() switch
        {
            "vless" => VpnProtocol.Vless,
            "trojan" => VpnProtocol.Trojan,
            "socks" or "socks5" => VpnProtocol.Socks,
            "http" => VpnProtocol.Http,
            "https" => VpnProtocol.Https,
            _ => VpnProtocol.Unknown
        };

        if (protocol == VpnProtocol.Unknown)
            throw new ProfileImportException("Протокол пока не поддерживается импортёром URI.");

        if (string.IsNullOrWhiteSpace(uri.Host))
            throw new ProfileImportException("В ссылке не указан сервер.");

        var name = DecodeName(uri.Fragment);
        if (string.IsNullOrWhiteSpace(name))
            name = $"{protocol} — {uri.Host}";

        return new ImportedProfile(name, protocol, uri.Host, uri.IsDefaultPort ? null : uri.Port, "URI");
    }

    private static ImportedProfile ParseVmess(string input)
    {
        var encoded = input["vmess://".Length..].Trim();
        var json = DecodeBase64(encoded);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var server = GetString(root, "add");
        if (string.IsNullOrWhiteSpace(server))
            throw new ProfileImportException("В VMess JSON отсутствует адрес сервера.");

        var portText = GetString(root, "port");
        int? port = int.TryParse(portText, out var parsedPort) && parsedPort is > 0 and <= 65535
            ? parsedPort : null;

        var name = GetString(root, "ps");
        if (string.IsNullOrWhiteSpace(name))
            name = $"VMess — {server}";

        return new ImportedProfile(name, VpnProtocol.Vmess, server, port, "VMess JSON");
    }

    private static ImportedProfile ParseShadowsocks(string input)
    {
        var value = input["ss://".Length..];
        var fragmentIndex = value.IndexOf('#');
        var fragment = fragmentIndex >= 0 ? value[(fragmentIndex + 1)..] : string.Empty;
        if (fragmentIndex >= 0)
            value = value[..fragmentIndex];

        var queryIndex = value.IndexOf('?');
        if (queryIndex >= 0)
            value = value[..queryIndex];

        string hostPort;
        var atIndex = value.LastIndexOf('@');
        if (atIndex >= 0)
        {
            hostPort = value[(atIndex + 1)..];
        }
        else
        {
            var decoded = DecodeBase64(value);
            var decodedAt = decoded.LastIndexOf('@');
            if (decodedAt < 0)
                throw new ProfileImportException("Не удалось разобрать адрес Shadowsocks.");
            hostPort = decoded[(decodedAt + 1)..];
        }

        if (!Uri.TryCreate($"ss://{hostPort}", UriKind.Absolute, out var uri) ||
            string.IsNullOrWhiteSpace(uri.Host) || uri.Port is < 1 or > 65535)
            throw new ProfileImportException("Некорректный адрес или порт Shadowsocks.");

        var name = DecodeName(fragment);
        if (string.IsNullOrWhiteSpace(name))
            name = $"Shadowsocks — {uri.Host}";

        return new ImportedProfile(name, VpnProtocol.Shadowsocks, uri.Host, uri.Port, "Shadowsocks URI");
    }

    private static string DecodeBase64(string value)
    {
        try
        {
            var normalized = value.Replace('-', '+').Replace('_', '/');
            normalized = normalized.PadRight(normalized.Length + ((4 - normalized.Length % 4) % 4), '=');
            return Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
        }
        catch (FormatException)
        {
            throw new ProfileImportException("Некорректные данные Base64.");
        }
    }

    private static string? GetString(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    private static string DecodeName(string fragment)
    {
        if (string.IsNullOrEmpty(fragment))
            return string.Empty;

        try { return Uri.UnescapeDataString(fragment.TrimStart('#')); }
        catch (UriFormatException) { return fragment.TrimStart('#'); }
    }

    private static string SafeInputLabel(string input)
    {
        if (Uri.TryCreate(input, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host))
            return $"{uri.Scheme}://{uri.Host}";
        return input.Length > 24 ? input[..24] + "…" : input;
    }
}
