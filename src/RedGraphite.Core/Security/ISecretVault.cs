namespace RedGraphite.Core.Security;

public interface ISecretVault
{
    Task<string> StoreAsync(string secret, CancellationToken cancellationToken = default);
    Task<string?> RetrieveAsync(string reference, CancellationToken cancellationToken = default);
    Task DeleteAsync(string reference, CancellationToken cancellationToken = default);
}
