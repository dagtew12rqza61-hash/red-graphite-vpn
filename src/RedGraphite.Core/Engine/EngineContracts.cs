namespace RedGraphite.Core.Engine;

public enum VpnEngineKind { Xray, SingBox }
public enum EngineProcessState { Stopped, Starting, Running, Stopping, Faulted }

public sealed record EngineProcessLaunchRequest(
    VpnEngineKind Engine,
    string ExecutablePath,
    string ConfigurationPath,
    string WorkingDirectory);

public sealed record EngineRuntimeStatus(
    EngineProcessState State,
    VpnEngineKind? Engine,
    int? ProcessId,
    string? Error = null);

public interface IEngineProcessManager : IAsyncDisposable
{
    EngineRuntimeStatus Status { get; }
    event EventHandler<string>? LogReceived;
    event EventHandler<EngineRuntimeStatus>? StatusChanged;
    Task StartAsync(EngineProcessLaunchRequest request, CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}
