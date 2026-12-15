using RedGraphite.Core.Profiles;

namespace RedGraphite.Storage.Profiles;

public interface IProfileRepository
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VpnProfile>> GetAllAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(VpnProfile profile, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
