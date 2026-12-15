using System.Net;
using System.Text;
using RedGraphite.Core.Profiles;

namespace RedGraphite.Core.Subscriptions;

public sealed class SubscriptionManager
{
    private const int MaximumResponseBytes = 5 * 1024 * 1024;
    private readonly HttpClient _httpClient;
    private readonly IProfileImporter _importer;

    public SubscriptionManager(HttpClient httpClient, IProfileImporter importer)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _importer = importer ?? throw new ArgumentNullException(nameof(importer));
    }

    public async Task<SubscriptionRefreshResult> RefreshAsync(
        VpnSubscription subscription,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        if (subscription.Source.Scheme is not ("https" or "http"))
            throw new InvalidOperationException("Subscription URL must use HTTP or HTTPS.");

        using var request = new HttpRequestMessage(HttpMethod.Get, subscription.Source);
        request.Headers.UserAgent.ParseAdd("RED-GRAPHITE-VPN/0.1");
        using var response = await _httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is > MaximumResponseBytes)
            throw new InvalidDataException("Subscription response exceeds the 5 MiB limit.");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken);
            if (read == 0) break;
            if (buffer.Length + read > MaximumResponseBytes)
                throw new InvalidDataException("Subscription response exceeds the 5 MiB limit.");
            buffer.Write(chunk, 0, read);
        }

        var content = Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF').Trim();
        if (!content.Contains("://", StringComparison.Ordinal))
        {
            try
            {
                var normalized = content.Replace('-', '+').Replace('_', '/');
                normalized = normalized.PadRight(normalized.Length + ((4 - normalized.Length % 4) % 4), '=');
                content = Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
            }
            catch (FormatException)
            {
                throw new InvalidDataException("Subscription payload is neither a URI list nor valid Base64.");
            }
        }

        var parsed = _importer.ImportText(content);
        if (parsed.Profiles.Count == 0 && parsed.Failures.Count == 0)
            throw new InvalidDataException("Subscription contains no supported profiles.");

        var updated = subscription with { LastUpdated = DateTimeOffset.UtcNow, LastError = null };
        return new SubscriptionRefreshResult(updated, parsed.Profiles.Count, parsed.Failures.Count, parsed.Profiles, parsed.Failures);
    }
}
