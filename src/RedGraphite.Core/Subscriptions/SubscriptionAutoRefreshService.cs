namespace RedGraphite.Core.Subscriptions;

public sealed class SubscriptionAutoRefreshService : IAsyncDisposable
{
    private readonly Func<CancellationToken,Task<IReadOnlyList<VpnSubscription>>> _getSubscriptions;
    private readonly Func<VpnSubscription,CancellationToken,Task> _refresh;
    private readonly TimeSpan _scanInterval;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    public event EventHandler<string>? LogReceived;
    public SubscriptionAutoRefreshService(
        Func<CancellationToken,Task<IReadOnlyList<VpnSubscription>>> getSubscriptions,
        Func<VpnSubscription,CancellationToken,Task> refresh,
        TimeSpan? scanInterval=null)
    { _getSubscriptions=getSubscriptions;_refresh=refresh;_scanInterval=scanInterval??TimeSpan.FromMinutes(1); }
    public void Start()
    {
        if(_loop is not null) return;
        _cts=new CancellationTokenSource();
        _loop=RunAsync(_cts.Token);
    }
    private async Task RunAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            try
            {
                var now=DateTimeOffset.UtcNow;
                foreach(var sub in await _getSubscriptions(ct))
                {
                    if(ct.IsCancellationRequested) break;
                    if(sub.LastUpdated is null || now-sub.LastUpdated.Value>=TimeSpan.FromMinutes(sub.RefreshIntervalMinutes))
                    {
                        try { await _refresh(sub,ct);LogReceived?.Invoke(this,$"Subscription refreshed: {sub.Name}"); }
                        catch(OperationCanceledException) when(ct.IsCancellationRequested){return;}
                        catch(Exception ex){LogReceived?.Invoke(this,$"Subscription refresh failed ({sub.Name}): {ex.GetType().Name}");}
                    }
                }
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested){return;}
            catch(Exception ex){LogReceived?.Invoke(this,$"Subscription scheduler error: {ex.GetType().Name}");}
            await Task.Delay(_scanInterval,ct);
        }
    }
    public async ValueTask DisposeAsync()
    {
        if(_cts is null)return;
        _cts.Cancel();
        if(_loop is not null) try{await _loop;}catch(OperationCanceledException){}
        _cts.Dispose();_cts=null;_loop=null;
    }
}
