namespace RedGraphite.Core.Engine;

public enum VpnEngineKind { Xray, SingBox }
public enum EngineProcessState { Stopped, Starting, Running, Stopping, Faulted }

public sealed record EngineLaunchRequest(
    VpnEngineKind Engine,
    string ExecutablePath,
    string ConfigurationPath,
    string WorkingDirectory);

public sealed record EngineStatus(
    EngineProcessState State,
    VpnEngineKind? Engine,
    int? ProcessId,
    string? Error = null);

public interface IEngineProcessManager : IAsyncDisposable
{
    EngineStatus Status { get; }
    event EventHandler<string>? LogReceived;
    event EventHandler<EngineStatus>? StatusChanged;
    Task StartAsync(EngineLaunchRequest request, CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}
