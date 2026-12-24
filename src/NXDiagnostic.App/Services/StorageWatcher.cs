using NXDiagnostic.Core.Alerts;

namespace NXDiagnostic.App.Services;

/// <summary>Asks Windows about the drives now and then, always in the background and never twice at once.</summary>
public sealed class StorageWatcher(Func<StorageStatus> read, Action<string, Exception> onError) : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly CancellationTokenSource _stop = new();
    private volatile StorageStatus? _current;

    /// <summary>Null until Windows answers.</summary>
    public StorageStatus? Current => _current;

    public void Start() => _ = Task.Run(async () =>
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    _current = read();
                }
                catch (Exception ex)
                {
                    onError("Storage", ex);
                }
            }
            while (await timer.WaitForNextTickAsync(_stop.Token));
        }
        catch (OperationCanceledException)
        {
            // Closing.
        }
    });

    public void Dispose() => _stop.Cancel();
}
