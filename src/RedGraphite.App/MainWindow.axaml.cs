using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RedGraphite.Core.Engine;
using RedGraphite.Core.Profiles;
using RedGraphite.Core.Subscriptions;
using RedGraphite.Storage.Engine;
using RedGraphite.Storage.Profiles;
using RedGraphite.Storage.Security;
using RedGraphite.Storage.Subscriptions;

namespace RedGraphite.App;

public partial class MainWindow:Window
{
    private readonly EngineProcessManager _engineManager=new(new EngineConfigValidator());
    private SqliteProfileRepository? _profileRepository;
    private DpapiSecretVault? _vault;
    private EngineConnectionCoordinator? _connection;
    private SqliteSubscriptionRepository? _subscriptionRepository;
    private SubscriptionAutoRefreshService? _subscriptionScheduler;
    private bool _initialized;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _engineManager.StatusChanged+=OnStatusChanged;
        _engineManager.LogReceived+=OnLogReceived;
        FindControl<Button>("ConnectButton")!.Click+=async (_,_)=>await ConnectAsync();
        FindControl<Button>("DisconnectButton")!.Click+=async (_,_)=>await DisconnectAsync();
        FindControl<Button>("RefreshProfilesButton")!.Click+=async (_,_)=>await LoadProfilesAsync();
        FindControl<ComboBox>("EngineSelector")!.SelectionChanged+=(_,_)=>UpdateEnginePath();
        Opened+=async (_,_)=>await InitializeAsync();
        Closed+=async (_,_)=>await ShutdownAsync();
        UpdateEnginePath();
    }

    private async Task InitializeAsync()
    {
        if(_initialized)return;
        try
        {
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RedGraphite");
            Directory.CreateDirectory(root);
            _vault=new DpapiSecretVault();
            _profileRepository=new SqliteProfileRepository(Path.Combine(root,"redgraphite.db"));
            await _profileRepository.InitializeAsync();
            _subscriptionRepository=new SqliteSubscriptionRepository(Path.Combine(root,"redgraphite.db"),_vault);
            await _subscriptionRepository.InitializeAsync();
            _connection=new EngineConnectionCoordinator(_profileRepository,_vault,_engineManager);
            var importer=new UriProfileImporter();
            var catalog=new ProfileCatalog(_profileRepository,importer,_vault);
            var subscriptionManager=new SubscriptionManager(new HttpClient(),importer);
            _subscriptionScheduler=new SubscriptionAutoRefreshService(
                ct=>_subscriptionRepository.GetAllAsync(ct),
                async (sub,ct)=>
                {
                    try
                    {
                        var result=await subscriptionManager.RefreshAsync(sub,ct);
                        await catalog.ImportBatchAsync(new ImportBatchResult(result.Profiles,Array.Empty<ImportFailure>()),sub.Name,ct);
                        await _subscriptionRepository.SaveAsync(result.Subscription,ct);
                    }
                    catch(Exception ex) when(ex is not OperationCanceledException)
                    {
                        await _subscriptionRepository.SaveAsync(sub with{LastError=ex.Message},ct);
                        throw;
                    }
                });
            _subscriptionScheduler.LogReceived+=(_,line)=>Dispatcher.UIThread.Post(()=>AppendLog(line));
            _subscriptionScheduler.Start();
            _initialized=true;
            await LoadProfilesAsync();
            AppendLog("Secure profile storage and subscription scheduler initialized.");
        }
        catch(Exception ex)
        {
            SetError($"Инициализация не выполнена: {ex.Message}");
            AppendLog($"Initialization error: {ex.Message}");
        }
    }

    private async Task LoadProfilesAsync()
    {
        if(_profileRepository is null)return;
        var profiles=await _profileRepository.GetAllAsync();
        var selector=FindControl<ComboBox>("ProfileSelector")!;
        selector.ItemsSource=profiles;
        selector.SelectedIndex=profiles.Count>0?0:-1;
        if(profiles.Count==0)SetError("Профилей пока нет. Импортируйте VLESS/VMess/Trojan/SS URI или добавьте подписку.");
        else SetError($"Загружено профилей: {profiles.Count}");
    }

    private async Task ConnectAsync()
    {
        try
        {
            if(!_initialized||_connection is null)throw new InvalidOperationException("Хранилище ещё не инициализировано.");
            var profile=FindControl<ComboBox>("ProfileSelector")!.SelectedItem as VpnProfile
                ??throw new InvalidOperationException("Сначала выберите профиль.");
            var engine=FindControl<ComboBox>("EngineSelector")!.SelectedIndex==1?VpnEngineKind.Xray:VpnEngineKind.SingBox;
            var executable=FindControl<TextBox>("EnginePathText")!.Text?.Trim();
            if(string.IsNullOrWhiteSpace(executable))throw new InvalidOperationException("Укажите путь к исполняемому файлу движка.");
            await _connection.ConnectAsync(profile.Id,engine,Path.GetFullPath(executable),engine==VpnEngineKind.SingBox);
            SetError("Движок запущен. Проверяйте журнал на сообщения о состоянии TUN и маршрутов.");
        }
        catch(Exception ex){SetError(ex.Message);AppendLog($"CONNECT ERROR: {ex.Message}");}
    }

    private async Task DisconnectAsync()
    {
        try
        {
            if(_connection is not null)await _connection.DisconnectAsync();
            SetError("VPN отключён. Временная конфигурация удалена.");
        }
        catch(Exception ex){SetError($"Ошибка отключения: {ex.Message}");AppendLog($"DISCONNECT ERROR: {ex.Message}");}
    }

    private void UpdateEnginePath()
    {
        var engine=FindControl<ComboBox>("EngineSelector")?.SelectedIndex==1?"xray":"sing-box";
        var executable=engine=="xray"?"xray.exe":"sing-box.exe";
        var path=Path.Combine(AppContext.BaseDirectory,"engines",engine,executable);
        var control=FindControl<TextBox>("EnginePathText");
        if(control is not null)control.Text=path;
    }

    private void OnStatusChanged(object? sender,EngineRuntimeStatus status)
    {
        Dispatcher.UIThread.Post(()=>
        {
            FindControl<TextBlock>("EngineStateText")!.Text=status.State switch
            {
                EngineProcessState.Running=>"ДВИЖОК РАБОТАЕТ",
                EngineProcessState.Starting=>"ЗАПУСК",
                EngineProcessState.Stopping=>"ОСТАНОВКА",
                EngineProcessState.Faulted=>"ОШИБКА",
                _=>"ОТКЛЮЧЕНО"
            };
            FindControl<TextBlock>("EngineDetailsText")!.Text=status.Error??(status.ProcessId is int pid?$"{status.Engine} · PID {pid}":"VPN-подключение не активно");
            FindControl<Button>("ConnectButton")!.IsEnabled=status.State is EngineProcessState.Stopped or EngineProcessState.Faulted;
            FindControl<Button>("DisconnectButton")!.IsEnabled=status.State is EngineProcessState.Running or EngineProcessState.Starting;
            if(status.Error is not null)SetError(status.Error);
            AppendLog($"Engine state: {status.State}");
        });
    }

    private void OnLogReceived(object? sender,string line)=>Dispatcher.UIThread.Post(()=>AppendLog(line));
    private void SetError(string message)=>Dispatcher.UIThread.Post(()=>FindControl<TextBlock>("ErrorText")!.Text=message);
    private void AppendLog(string line)
    {
        var control=FindControl<TextBlock>("LogText");if(control is null)return;
        var combined=$"{control.Text}{Environment.NewLine}{DateTimeOffset.Now:HH:mm:ss} {line}";
        control.Text=combined.Length>16000?combined[^16000..]:combined;
    }
    private async Task ShutdownAsync()
    {
        if(_subscriptionScheduler is not null)await _subscriptionScheduler.DisposeAsync();
        if(_connection is not null)await _connection.DisposeAsync();
        else await _engineManager.DisposeAsync();
    }
}
