using RedGraphite.Core.Profiles;

namespace RedGraphite.Core.Engine;

public interface IEngineConfigGenerator
{
    string EngineName { get; }
    string Generate(VpnProfile profile,string secretJson,bool enableTun=true);
}
