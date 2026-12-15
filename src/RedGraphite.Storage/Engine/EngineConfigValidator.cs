using System.Diagnostics;
using RedGraphite.Core.Engine;

namespace RedGraphite.Storage.Engine;

public sealed class EngineConfigValidator:IEngineConfigValidator
{
    public async Task<EngineConfigValidationResult> ValidateAsync(EngineProcessLaunchRequest request,CancellationToken cancellationToken=default)
    {
        var info=new ProcessStartInfo{FileName=Path.GetFullPath(request.ExecutablePath),WorkingDirectory=Path.GetFullPath(request.WorkingDirectory),UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
        if(request.Engine==VpnEngineKind.Xray){info.ArgumentList.Add("run");info.ArgumentList.Add("-test");info.ArgumentList.Add("-c");}
        else {info.ArgumentList.Add("check");info.ArgumentList.Add("-c");}
        info.ArgumentList.Add(Path.GetFullPath(request.ConfigurationPath));
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        using var process=new Process{StartInfo=info};
        try
        {
            if(!process.Start())return new EngineConfigValidationResult(false,"Validator process did not start.",-1);
            var stdout=process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr=process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var output=(await stdout)+"\n"+(await stderr);
            return new EngineConfigValidationResult(process.ExitCode==0,Sanitize(output),process.ExitCode);
        }
        catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested)
        {
            try{process.Kill(true);}catch{}
            return new EngineConfigValidationResult(false,"Engine configuration validation timed out.",-1);
        }
    }
    private static string Sanitize(string value)
    {
        var lines=value.Split('\n').Where(x=>!x.Contains("password",StringComparison.OrdinalIgnoreCase)&&!x.Contains("uuid",StringComparison.OrdinalIgnoreCase)&&!x.Contains("private_key",StringComparison.OrdinalIgnoreCase));
        var result=string.Join(Environment.NewLine,lines);
        return result.Length>3000?result[..3000]:result;
    }
}
