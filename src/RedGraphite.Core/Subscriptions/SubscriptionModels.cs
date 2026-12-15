using RedGraphite.Core.Profiles;

namespace RedGraphite.Core.Subscriptions;

public sealed record VpnSubscription(Guid Id,string Name,Uri Source,DateTimeOffset? LastUpdated=null,string? LastError=null,int RefreshIntervalMinutes=360);
public sealed record SubscriptionRefreshResult(VpnSubscription Subscription,int ImportedCount,int FailedCount,IReadOnlyList<ImportedProfile> Profiles,IReadOnlyList<ImportFailure> Failures);
public sealed record SubscriptionReconcileResult(int Added,int Updated,int Removed,int Unchanged,IReadOnlyList<ImportFailure> Failures);
