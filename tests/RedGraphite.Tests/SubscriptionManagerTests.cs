using System.Net;
using System.Text;
using RedGraphite.Core.Profiles;
using RedGraphite.Core.Subscriptions;
using Xunit;

namespace RedGraphite.Tests;

public sealed class SubscriptionManagerTests
{
    [Fact]
    public async Task RefreshesBase64UriSubscription()
    {
        const string payload = "vless://uuid@node.example:443#Node%20A";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
        using var client = new HttpClient(new StubHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(encoded)
        }));
        var manager = new SubscriptionManager(client, new UriProfileImporter());
        var subscription = new VpnSubscription(Guid.NewGuid(), "Test", new Uri("https://sub.example/list"));

        var result = await manager.RefreshAsync(subscription);

        Assert.Equal(1, result.ImportedCount);
        Assert.Equal(0, result.FailedCount);
        Assert.Equal("node.example", Assert.Single(result.Profiles).Server);
        Assert.NotNull(result.Subscription.LastUpdated);
    }

    [Fact]
    public async Task RejectsNonHttpSubscriptionSources()
    {
        using var client = new HttpClient(new StubHandler(new HttpResponseMessage(HttpStatusCode.OK)));
        var manager = new SubscriptionManager(client, new UriProfileImporter());
        var subscription = new VpnSubscription(Guid.NewGuid(), "Invalid", new Uri("file:///C:/secret.txt"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.RefreshAsync(subscription));
    }

    private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }
}
