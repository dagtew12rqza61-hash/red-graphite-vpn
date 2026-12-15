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
    private readonly EngineInstaller _installer=new();
    private SqliteProfileRepository? _profileRepository;
    private DpapiSecretVault? _vault;
    private EngineConnectionCoordinator? _connection;
    private SqliteSubscriptionRepository? _subscriptionRepository;
    private SubscriptionAutoRefreshService? _subscriptionScheduler;
    private SubscriptionManager? _subscriptionManager;
    private ProfileCatalog? _catalog;
    private bool _initialized;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _engineManager.StatusChanged+=OnStatusChanged;
        _engineManager.LogReceived+=OnLogReceived;
        this.FindControl<Button>("ConnectButton")!.Click+=async (_,_)=>await ConnectAsync();
        this.FindControl<Button>("DisconnectButton")!.Click+=async (_,_)=>await DisconnectAsync();
        this.FindControl<Button>("RefreshProfilesButton")!.Click+=async (_,_)=>await LoadProfilesAsync();
        this.FindControl<Button>("ImportProfilesButton")!.Click+=async (_,_)=>await ImportProfilesAsync();
        this.FindControl<Button>("AddSubscriptionButton")!.Click+=async (_,_)=>await AddSubscriptionAsync();
        this.FindControl<Button>("RefreshSubscriptionsButton")!.Click+=async (_,_)=>await RefreshSubscriptionsAsync();
        this.FindControl<Button>("InstallEnginesButton")!.Click+=async (_,_)=>await InstallEnginesAsync();
        this.FindControl<ComboBox>("EngineSelector")!.SelectionChanged+=(_,_)=>UpdateEnginePath();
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
            var database=Path.Combine(root,"redgraphite.db");
            _profileRepository=new SqliteProfileRepository(database);
            await _profileRepository.InitializeAsync();
            _subscriptionRepository=new SqliteSubscriptionRepository(database,_vault);
            await _subscriptionRepository.InitializeAsync();
            _connection=new EngineConnectionCoordinator(_profileRepository,_vault,_engineManager);
            var importer=new UriProfileImporter();
            _catalog=new ProfileCatalog(_profileRepository,importer,_vault);
            _subscriptionManager=new SubscriptionManager(new HttpClient(),importer);
            _subscriptionScheduler=new SubscriptionAutoRefreshService(
                ct=>_subscriptionRepository.GetAllAsync(ct),
                RefreshOneSubscriptionAsync);
            _subscriptionScheduler.LogReceived+=(_,line)=>Dispatcher.UIThread.Post(()=>AppendLog(line));
            _subscriptionScheduler.Start();
            _initialized=true;
            await LoadProfilesAsync();
            await LoadSubscriptionsAsync();
            await RefreshEngineInstallStatusAsync();
            AppendLog("DPAPI vault, profile database and subscription scheduler initialized.");
        }
        catch(Exception ex){SetError($"Инициализация не выполнена: {ex.Message}");AppendLog($"Initialization error: {ex.GetType().Name}");}
    }

    private async Task LoadProfilesAsync()
    {
        if(_profileRepository is null)return;
        var profiles=await _profileRepository.GetAllAsync();
        var selector=this.FindControl<ComboBox>("ProfileSelector")!;
        selector.ItemsSource=profiles;selector.SelectedIndex=profiles.Count>0?0:-1;
        SetError(profiles.Count==0?"Профилей пока нет. Вставьте URI профиля и нажмите «Импортировать».":$"Загружено профилей: {profiles.Count}");
    }

    private async Task ImportProfilesAsync()
    {
        try
        {
            if(_catalog is null)throw new InvalidOperationException("Хранилище не готово.");
            var input=this.FindControl<TextBox>("ProfileImportTextBox")!.Text??string.Empty;
            if(string.IsNullOrWhiteSpace(input))throw new InvalidOperationException("Вставьте одну или несколько ссылок профилей.");
            var result=await _catalog.ImportTextAsync(input);
            await LoadProfilesAsync();
            this.FindControl<TextBox>("ProfileImportTextBox")!.Text=string.Empty;
            SetError($"Импортировано: {result.Added}; дубликатов: {result.SkippedAsDuplicates}; ошибок: {result.Failures.Count}.");
            AppendLog($"Profile import complete. Added={result.Added}; duplicates={result.SkippedAsDuplicates}; failures={result.Failures.Count}. Credentials stored in DPAPI.");
        }
        catch(Exception ex){SetError(ex.Message);AppendLog($"IMPORT ERROR: {ex.GetType().Name}");}
    }

    private async Task AddSubscriptionAsync()
    {
        try
        {
            if(_subscriptionRepository is null)throw new InvalidOperationException("Хранилище не готово.");
            var name=this.FindControl<TextBox>("SubscriptionNameText")!.Text?.Trim();
            var url=this.FindControl<TextBox>("SubscriptionUrlText")!.Text?.Trim();
            if(string.IsNullOrWhiteSpace(name)||!Uri.TryCreate(url,UriKind.Absolute,out var source))
                throw new InvalidOperationException("Укажите название и корректный URL подписки.");
            var subscription=new VpnSubscription(Guid.NewGuid(),name,source,RefreshIntervalMinutes:360);
            await _subscriptionRepository.SaveAsync(subscription);
            this.FindControl<TextBox>("SubscriptionNameText")!.Text=string.Empty;
            this.FindControl<TextBox>("SubscriptionUrlText")!.Text=string.Empty;
            await LoadSubscriptionsAsync();
            await RefreshOneSubscriptionAsync(subscription,CancellationToken.None);
            await LoadProfilesAsync();
        }
        catch(Exception ex){SetError($"Ошибка подписки: {ex.GetType().Name}");AppendLog($"SUBSCRIPTION ERROR: {ex.GetType().Name}");}
    }

    private async Task LoadSubscriptionsAsync()
    {
        if(_subscriptionRepository is null)return;
        var subs=await _subscriptionRepository.GetAllAsync();
        var summary=subs.Count==0?"Подписки не добавлены.":string.Join(Environment.NewLine,subs.Select(s=>$"• {s.Name} — {(s.LastUpdated is null?"ожидает обновления":s.LastUpdated.Value.ToLocalTime().ToString("g"))}{(s.LastError is null?"": " · ошибка обновления")}"));
        this.FindControl<TextBlock>("SubscriptionSummaryText")!.Text=summary;
    }

    private async Task RefreshSubscriptionsAsync()
    {
        if(_subscriptionRepository is null) return;
        var subs=await _subscriptionRepository.GetAllAsync();
        foreach(var sub in subs)
        {
            try{await RefreshOneSubscriptionAsync(sub,CancellationToken.None);}
            catch(Exception ex){AppendLog($"Manual subscription refresh failed: {sub.Name}; {ex.GetType().Name}.");}
        }
        await LoadSubscriptionsAsync();await LoadProfilesAsync();
    }

    private async Task RefreshOneSubscriptionAsync(VpnSubscription sub,CancellationToken ct)
    {
        if(_subscriptionManager is null||_catalog is null||_subscriptionRepository is null)return;
        try
        {
            var result=await _subscriptionManager.RefreshAsync(sub,ct);
            var group=$"subscription:{sub.Id:N}";
            var reconciled=await _catalog.ReconcileSubscriptionAsync(new ImportBatchResult(result.Profiles,result.Failures),group,true,ct);
            await _subscriptionRepository.SaveAsync(result.Subscription with{LastError=result.FailedCount>0?$"{result.FailedCount} invalid entries":null},ct);
            AppendLog($"Subscription refreshed: {sub.Name}; added={reconciled.Added}; updated={reconciled.Updated}; removed={reconciled.Removed}; unchanged={reconciled.Unchanged}; rejected={result.FailedCount}.");
        }
        catch(Exception ex) when(ex is not OperationCanceledException)
        {
            await _subscriptionRepository.SaveAsync(sub with{LastError=ex.GetType().Name},ct);
            AppendLog($"Subscription refresh failed: {sub.Name}; {ex.GetType().Name}.");
            throw;
        }
    }

    private async Task ConnectAsync()
    {
        try
        {
            if(!_initialized||_connection is null)throw new InvalidOperationException("Хранилище ещё не инициализировано.");
            var profile=this.FindControl<ComboBox>("ProfileSelector")!.SelectedItem as VpnProfile??throw new InvalidOperationException("Сначала выберите профиль.");
            var engine=this.FindControl<ComboBox>("EngineSelector")!.SelectedIndex==1?VpnEngineKind.Xray:VpnEngineKind.SingBox;
            if(engine==VpnEngineKind.SingBox&&!EngineInstaller.IsAdministrator())
                throw new UnauthorizedAccessException("Для режима sing-box TUN запустите RED GRAPHITE VPN от имени администратора Windows. Установка движков при этом выполняется без повышения прав.");
            var executable=this.FindControl<TextBox>("EnginePathText")!.Text?.Trim();
            if(string.IsNullOrWhiteSpace(executable))throw new InvalidOperationException("Укажите путь к исполняемому файлу движка.");
            await _connection.ConnectAsync(profile.Id,engine,Path.GetFullPath(executable),engine==VpnEngineKind.SingBox);
            SetError("Движок запущен. Для TUN проверьте журнал и права Windows.");
        }
        catch(Exception ex){SetError(ex.Message);AppendLog($"CONNECT ERROR: {ex.Message}");}
    }

    private async Task DisconnectAsync()
    {
        try{if(_connection is not null)await _connection.DisconnectAsync();SetError("VPN отключён. Временная конфигурация удалена.");}
        catch(Exception ex){SetError($"Ошибка отключения: {ex.Message}");AppendLog($"DISCONNECT ERROR: {ex.Message}");}
    }

    private async Task InstallEnginesAsync()
    {
        var button=this.FindControl<Button>("InstallEnginesButton")!;
        var status=this.FindControl<TextBlock>("EngineInstallStatusText")!;
        if(_engineManager.Status.State is EngineProcessState.Running or EngineProcessState.Starting or EngineProcessState.Stopping)
        { SetError("Перед обновлением движков отключите VPN."); return; }
        button.IsEnabled=false;
        try
        {
            status.Text="Загрузка Xray...";
            var xray=await _installer.InstallLatestAsync(VpnEngineKind.Xray);
            AppendLog($"Xray installed: {xray.Version}; SHA-256 verified.");
            status.Text="Загрузка sing-box...";
            var singBox=await _installer.InstallLatestAsync(VpnEngineKind.SingBox);
            AppendLog($"sing-box installed: {singBox.Version}; SHA-256 verified.");
            UpdateEnginePath();
            status.Text=$"Xray {xray.Version} · sing-box {singBox.Version}";
            SetError("Оба движка установлены. SHA-256 и запуск version проверены.");
        }
        catch(Exception ex)
        { status.Text="Ошибка установки"; SetError($"Установка движков не завершена: {ex.Message}"); AppendLog($"ENGINE INSTALL ERROR: {ex.GetType().Name}"); }
        finally { button.IsEnabled=true; }
    }

    private async Task RefreshEngineInstallStatusAsync()
    {
        var xray=await _installer.GetStatusAsync(VpnEngineKind.Xray);
        var singBox=await _installer.GetStatusAsync(VpnEngineKind.SingBox);
        var status=this.FindControl<TextBlock>("EngineInstallStatusText");
        if(status is not null)
        {
            var privilege=EngineInstaller.IsAdministrator()?"администратор":"обычный пользователь";
            status.Text=$"Xray: {(xray.Installed?xray.Version:"нет")} · sing-box: {(singBox.Installed?singBox.Version:"нет")} · Windows: {privilege}";
        }
        UpdateEnginePath();
    }

    private void UpdateEnginePath()
    {
        var engine=this.FindControl<ComboBox>("EngineSelector")?.SelectedIndex==1?VpnEngineKind.Xray:VpnEngineKind.SingBox;
        var control=this.FindControl<TextBox>("EnginePathText");
        if(control is not null)control.Text=_installer.GetExecutablePath(engine);
    }

    private void OnStatusChanged(object? sender,EngineRuntimeStatus status)
    {
        Dispatcher.UIThread.Post(()=>
        {
            this.FindControl<TextBlock>("EngineStateText")!.Text=status.State switch
            {
                EngineProcessState.Running=>"ДВИЖОК РАБОТАЕТ",EngineProcessState.Starting=>"ЗАПУСК",
                EngineProcessState.Stopping=>"ОСТАНОВКА",EngineProcessState.Faulted=>"ОШИБКА",_=>"ОТКЛЮЧЕНО"
            };
            this.FindControl<TextBlock>("EngineDetailsText")!.Text=status.Error??(status.ProcessId is int pid?$"{status.Engine} · PID {pid}":"VPN-подключение не активно");
            this.FindControl<Button>("ConnectButton")!.IsEnabled=status.State is EngineProcessState.Stopped or EngineProcessState.Faulted;
            this.FindControl<Button>("DisconnectButton")!.IsEnabled=status.State is EngineProcessState.Running or EngineProcessState.Starting;
            if(status.Error is not null)SetError(status.Error);
            AppendLog($"Engine state: {status.State}");
        });
    }
    private void OnLogReceived(object? sender,string line)=>Dispatcher.UIThread.Post(()=>AppendLog(line));
    private void SetError(string message)=>Dispatcher.UIThread.Post(()=>this.FindControl<TextBlock>("ErrorText")!.Text=message);
    private void AppendLog(string line)
    {
        var control=this.FindControl<TextBlock>("LogText");if(control is null)return;
        var combined=$"{control.Text}{Environment.NewLine}{DateTimeOffset.Now:HH:mm:ss} {line}";
        control.Text=combined.Length>16000?combined[^16000..]:combined;
    }
    private async Task ShutdownAsync()
    {
        if(_subscriptionScheduler is not null)await _subscriptionScheduler.DisposeAsync();
        if(_connection is not null)await _connection.DisposeAsync();else await _engineManager.DisposeAsync();
    }
}
