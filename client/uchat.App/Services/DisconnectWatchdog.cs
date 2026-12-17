namespace uchat.App.Services;

internal sealed class DisconnectWatchdog : IDisposable
{
    private CancellationTokenSource? _cts;

    public void Start(TimeSpan delay, Func<Task> onTimeoutAsync)
    {
        var cts = new CancellationTokenSource();
        if (Interlocked.CompareExchange(ref _cts, cts, null) is not null)
        {
            cts.Dispose();
            return;
        }

        _ = RunAsync(cts, delay, onTimeoutAsync);
    }

    public void Cancel()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        finally
        {
            cts.Dispose();
        }
    }

    private async Task RunAsync(CancellationTokenSource cts, TimeSpan delay, Func<Task> onTimeoutAsync)
    {
        try
        {
            await Task.Delay(delay, cts.Token);
            if (!cts.IsCancellationRequested)
            {
                await onTimeoutAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // Reconnected or logged out before timeout.
        }
        finally
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref _cts, null, cts), cts))
            {
                cts.Dispose();
            }
        }
    }

    public void Dispose() => Cancel();
}
