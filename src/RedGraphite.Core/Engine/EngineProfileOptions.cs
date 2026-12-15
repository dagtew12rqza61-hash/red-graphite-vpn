using System.Text.Json;
using RedGraphite.Core.Profiles;

namespace RedGraphite.Core.Engine;

public static class EngineProfileOptions
{
    public static ProfileConnectionOptions Read(VpnProfile profile)
    {
        if(string.IsNullOrWhiteSpace(profile.EngineOptionsJson))return new ProfileConnectionOptions();
        return JsonSerializer.Deserialize<ProfileConnectionOptions>(profile.EngineOptionsJson)??new ProfileConnectionOptions();
    }
    public static Dictionary<string,string> ReadSecrets(string secretJson)
        =>JsonSerializer.Deserialize<Dictionary<string,string>>(secretJson)??new Dictionary<string,string>();
    public static string Required(Dictionary<string,string> secrets,string key)
        =>secrets.TryGetValue(key,out var value)&&!string.IsNullOrWhiteSpace(value)?value:throw new InvalidOperationException($"Missing profile credential: {key}");
}
