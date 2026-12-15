using RedGraphite.Core.Engine;
using RedGraphite.Core.Profiles;
using RedGraphite.Core.Security;
using RedGraphite.Storage.Profiles;

namespace RedGraphite.Storage.Engine;

public sealed class EngineConnectionCoordinator:IAsyncDisposable
{
    private readonly IProfileRepository _profiles;private readonly ISecretVault _vault;private readonly IEngineProcessManager _process;
    private readonly IReadOnlyDictionary<VpnEngineKind,IEngineConfigGenerator> _generators;private string? _activeConfig;
    public EngineConnectionCoordinator(IProfileRepository profiles,ISecretVault vault,IEngineProcessManager process)
    {
        _profiles=profiles;_vault=vault;_process=process;
        _generators=new Dictionary<VpnEngineKind,IEngineConfigGenerator>{{VpnEngineKind.Xray,new XrayConfigGenerator()},{VpnEngineKind.SingBox,new SingBoxConfigGenerator()}};
    }
    public async Task ConnectAsync(Guid profileId,VpnEngineKind engine,string executablePath,bool enableTun=true,CancellationToken cancellationToken=default)
    {
        if(_process.Status.State is EngineProcessState.Running or EngineProcessState.Starting)throw new InvalidOperationException("Сначала отключите текущее подключение.");
        if(engine==VpnEngineKind.Xray&&enableTun)throw new InvalidOperationException("Xray запускается в proxy-режиме. Для системного TUN выберите sing-box.");
        var profile=(await _profiles.GetAllAsync(cancellationToken)).SingleOrDefault(x=>x.Id==profileId)??throw new InvalidOperationException("Профиль не найден.");
        if(string.IsNullOrWhiteSpace(profile.SecretReference))throw new InvalidOperationException("У профиля отсутствуют сохранённые учётные данные. Импортируйте профиль заново.");
        var secret=await _vault.RetrieveAsync(profile.SecretReference,cancellationToken)??throw new InvalidOperationException("Секрет профиля отсутствует в DPAPI vault.");
        var generator=_generators[engine];
        var config=generator.Generate(profile,secret,enableTun);
        var directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RedGraphite","Runtime");
        Directory.CreateDirectory(directory);
        var configPath=Path.Combine(directory,$"{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(configPath,config,cancellationToken);
        var request=new EngineProcessLaunchRequest(engine,executablePath,configPath,Path.GetDirectoryName(Path.GetFullPath(executablePath))!);
        try{await _process.StartAsync(request,cancellationToken);_activeConfig=configPath;}
        catch{TryDelete(configPath);throw;}
    }
    public async Task DisconnectAsync(CancellationToken cancellationToken=default)
    {
        try{await _process.StopAsync(cancellationToken);}
        finally{if(_activeConfig is not null){TryDelete(_activeConfig);_activeConfig=null;}}
    }
    private static void TryDelete(string path){try{if(File.Exists(path))File.Delete(path);}catch{}}
    public async ValueTask DisposeAsync(){await DisconnectAsync();await _process.DisposeAsync();}
}
