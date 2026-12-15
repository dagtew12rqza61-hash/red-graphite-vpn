using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RedGraphite.Core.Engine;
using RedGraphite.Storage.Engine;

namespace RedGraphite.App;

public partial class MainWindow : Window
{
    private readonly EngineProcessManager _engineManager = new();

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _engineManager.StatusChanged += OnStatusChanged;
        _engineManager.LogReceived += OnLogReceived;
        Closed += async (_, _) => await _engineManager.DisposeAsync();
        AppendLog("Runtime manager initialized. No engine has been started.");
    }

    private void OnStatusChanged(object? sender, EngineRuntimeStatus status)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var state = status.State.ToString().ToUpperInvariant();
            this.FindControl<TextBlock>("EngineStateText")!.Text = state;
            this.FindControl<TextBlock>("EngineDetailsText")!.Text =
                status.Error ?? (status.ProcessId is int pid
                    ? $"{status.Engine} process active (PID {pid})"
                    : "VPN-подключение не активно");
            if (status.Error is not null)
                AppendLog($"ERROR: {status.Error}");
            else
                AppendLog($"Engine state: {status.State}");
        });
    }

    private void OnLogReceived(object? sender, string line)
    {
        Dispatcher.UIThread.Post(() => AppendLog(line));
    }

    private void AppendLog(string line)
    {
        var control = this.FindControl<TextBlock>("LogText");
        if (control is null) return;
        var current = control.Text ?? string.Empty;
        var combined = $"{current}{Environment.NewLine}{DateTimeOffset.Now:HH:mm:ss} {line}";
        control.Text = combined.Length > 12000 ? combined[^12000..] : combined;
    }
}
