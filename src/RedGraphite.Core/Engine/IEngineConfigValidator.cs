namespace RedGraphite.Core.Engine;

public sealed record EngineConfigValidationResult(bool IsValid,string Output,int ExitCode);
public interface IEngineConfigValidator
{
    Task<EngineConfigValidationResult> ValidateAsync(EngineProcessLaunchRequest request,CancellationToken cancellationToken=default);
}
