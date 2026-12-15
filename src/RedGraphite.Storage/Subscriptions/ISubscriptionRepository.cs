using RedGraphite.Core.Subscriptions;

namespace RedGraphite.Storage.Subscriptions;

public interface ISubscriptionRepository
{
    Task InitializeAsync(CancellationToken cancellationToken=default);
    Task<IReadOnlyList<VpnSubscription>> GetAllAsync(CancellationToken cancellationToken=default);
    Task SaveAsync(VpnSubscription subscription,CancellationToken cancellationToken=default);
    Task DeleteAsync(Guid id,CancellationToken cancellationToken=default);
}
