namespace RedGraphite.Core.Subscriptions;

public sealed record VpnSubscription(
    Guid Id,
    string Name,
    Uri Source,
    DateTimeOffset? LastUpdated = null,
    string? LastError = null);

public sealed record SubscriptionRefreshResult(
    VpnSubscription Subscription,
    int ImportedCount,
    int FailedCount,
    IReadOnlyList<Profiles.ImportedProfile> Profiles);
