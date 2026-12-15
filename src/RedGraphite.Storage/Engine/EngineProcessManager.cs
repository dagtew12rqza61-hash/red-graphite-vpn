using System.Diagnostics;
using System.Text.RegularExpressions;
using RedGraphite.Core.Engine;

namespace RedGraphite.Storage.Engine;

public sealed class EngineProcessManager : IEngineProcessManager
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IEngineConfigValidator _validator;

    public EngineProcessManager(IEngineConfigValidator? validator = null)
    { _validator = validator ?? new EngineConfigValidator(); }
    private Process? _process;
    private EngineRuntimeStatus _status = new(EngineProcessState.Stopped, null, null);
    private bool _disposed;

    public EngineRuntimeStatus Status => _status;
    public event EventHandler<string>? LogReceived;
    public event EventHandler<EngineRuntimeStatus>? StatusChanged;

    public async Task StartAsync(EngineProcessLaunchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_process is { HasExited: false })
                throw new InvalidOperationException("A VPN engine process is already running.");
            _process?.Dispose();
            _process = null;

            ValidateRequest(request);
            SetStatus(new EngineRuntimeStatus(EngineProcessState.Starting, request.Engine, null));

            var startInfo = new ProcessStartInfo
            {
                FileName = Path.GetFullPath(request.ExecutablePath),
                WorkingDirectory = Path.GetFullPath(request.WorkingDirectory),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            if (request.Engine == VpnEngineKind.Xray)
            {
                startInfo.ArgumentList.Add("run");
                startInfo.ArgumentList.Add("-c");
                startInfo.ArgumentList.Add(Path.GetFullPath(request.ConfigurationPath));
            }
            else
            {
                startInfo.ArgumentList.Add("run");
                startInfo.ArgumentList.Add("-c");
                startInfo.ArgumentList.Add(Path.GetFullPath(request.ConfigurationPath));
            }

            var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) LogReceived?.Invoke(this, Redact(e.Data)); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) LogReceived?.Invoke(this, e.Data); };
            process.Exited += (_, _) =>
            {
                var exitCode = SafeExitCode(process);
                SetStatus(new EngineRuntimeStatus(
                    exitCode == 0 ? EngineProcessState.Stopped : EngineProcessState.Faulted,
                    request.Engine, null,
                    exitCode == 0 ? null : $"Engine exited with code {exitCode}."));
            };

            if (!process.Start())
                throw new InvalidOperationException("VPN engine process could not be started.");

            _process = process;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            SetStatus(new EngineRuntimeStatus(EngineProcessState.Running, request.Engine, process.Id));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            SetStatus(new EngineRuntimeStatus(EngineProcessState.Faulted, request.Engine, null, ex.Message));
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_process is null || _process.HasExited)
            {
                _process?.Dispose();
                _process = null;
                SetStatus(new EngineRuntimeStatus(EngineProcessState.Stopped, null, null));
                return;
            }

            SetStatus(new EngineRuntimeStatus(EngineProcessState.Stopping, _status.Engine, _process.Id));
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync(cancellationToken);
            _process.Dispose();
            _process = null;
            SetStatus(new EngineRuntimeStatus(EngineProcessState.Stopped, null, null));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        await StopAsync();
        _disposed = true;
        _gate.Dispose();
    }

    private static void ValidateRequest(EngineProcessLaunchRequest request)
    {
        if (!File.Exists(request.ExecutablePath))
            throw new FileNotFoundException("VPN engine executable was not found.", request.ExecutablePath);
        if (!File.Exists(request.ConfigurationPath))
            throw new FileNotFoundException("VPN engine configuration was not found.", request.ConfigurationPath);
        if (!Directory.Exists(request.WorkingDirectory))
            throw new DirectoryNotFoundException("VPN engine working directory was not found.");
        if (request.Engine == VpnEngineKind.Xray &&
            !Path.GetFileName(request.ExecutablePath).Contains("xray", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The selected executable does not look like Xray.");
        if (request.Engine == VpnEngineKind.SingBox &&
            !Path.GetFileName(request.ExecutablePath).Contains("sing-box", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The selected executable does not look like sing-box.");
    }

    private void SetStatus(EngineRuntimeStatus status)
    {
        _status = status;
        StatusChanged?.Invoke(this, status);
    }

    private static string Redact(string line)
    {
        var result=Regex.Replace(line,@"(?i)\\b(vless|vmess|trojan|ss)://\\S+","$1://[REDACTED]");
        return Regex.Replace(result,@"(?i)(""?(?:password|uuid|id|private_key|token)""?\\s*[:=]\\s*"")[^""]*("")","$1[REDACTED]$2");
    }

    private static int? SafeExitCode(Process process)
    {
        try { return process.ExitCode; }
        catch { return null; }
    }
}
