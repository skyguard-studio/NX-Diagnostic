using NXDiagnostic.Core.Resources;

namespace NXDiagnostic.Core.Inventory;

/// <summary>
/// Runs every provider in the background. A provider that fails or hangs only affects its own section.
/// </summary>
/// <param name="onError">Called from background threads.</param>
public sealed class InventoryCollector(
    IEnumerable<IInventoryProvider> providers, TimeSpan timeout, Action<SectionKind, Exception>? onError = null)
{
    private const int MaxParallel = 3;

    private readonly Entry[] _entries = [.. providers.Select(p => new Entry(p))];

    public IReadOnlyList<SectionKind> Kinds => [.. _entries.Select(e => e.Provider.Kind)];

    /// <summary>Not meant to be called again before the previous call ends.</summary>
    public async Task<IReadOnlyList<InventorySection>> CollectAsync(
        IProgress<InventorySection>? progress = null, CancellationToken ct = default)
    {
        using var slots = new SemaphoreSlim(MaxParallel);

        return await Task.WhenAll(_entries.Select(async entry =>
        {
            await slots.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var section = await CollectOneAsync(entry, ct).ConfigureAwait(false);
                progress?.Report(section);
                return section;
            }
            finally
            {
                slots.Release();
            }
        })).ConfigureAwait(false);
    }

    private async Task<InventorySection> CollectOneAsync(Entry entry, CancellationToken ct)
    {
        var kind = entry.Provider.Kind;

        // A hung Windows call cannot be aborted, so never stack a second one on top of it.
        if (entry.Running is { IsCompleted: false })
            return TimedOut(kind);

        // A dedicated thread keeps a hung call from starving the thread pool.
        var task = Task.Factory.StartNew(
            entry.Provider.Collect, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        entry.Running = task;

        try
        {
            return await task.WaitAsync(timeout, ct).ConfigureAwait(false);
        }
        catch (TimeoutException ex) when (!task.IsCompleted)
        {
            onError?.Invoke(kind, ex);
            // Observe a late failure so it does not surface as an unobserved exception.
            _ = task.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            return TimedOut(kind);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            onError?.Invoke(kind, ex);
            return new InventorySection(kind, SectionStatus.Failed, [], Strings.SectionFailed);
        }
    }

    private static InventorySection TimedOut(SectionKind kind) =>
        new(kind, SectionStatus.TimedOut, [], Strings.SectionTimedOut);

    private sealed class Entry(IInventoryProvider provider)
    {
        public IInventoryProvider Provider => provider;

        public Task? Running { get; set; }
    }
}
