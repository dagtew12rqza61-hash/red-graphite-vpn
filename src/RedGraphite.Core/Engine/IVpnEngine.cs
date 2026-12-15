namespace RedGraphite.Core.Engine;

public interface IVpnEngine
{
    string Id { get; }
    string DisplayName { get; }
    Task<EngineStatus> GetStatusAsync(CancellationToken cancellationToken = default);
    Task StartAsync(EngineLaunchRequest request, CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}

public enum EngineStatus
{
    Stopped,
    Starting,
    Running,
    Stopping,
    Faulted
}

public sealed record EngineLaunchRequest(
    string ConfigurationPath,
    IReadOnlyDictionary<string, string>? Environment = null);
