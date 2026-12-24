using NXDiagnostic.Core.Inventory;

namespace NXDiagnostic.Tests;

public class InventoryCollectorTests
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);

    [Fact]
    public async Task One_failure_does_not_affect_the_rest()
    {
        var errors = new List<SectionKind>();
        var collector = new InventoryCollector(
            [new FakeProvider(SectionKind.Cpu), new FakeProvider(SectionKind.Gpu, () => throw new InvalidOperationException()), new FakeProvider(SectionKind.Disks)],
            TimeSpan.FromSeconds(5), (kind, _) => errors.Add(kind));

        var sections = await collector.CollectAsync();

        Assert.Equal([SectionKind.Cpu, SectionKind.Gpu, SectionKind.Disks], sections.Select(s => s.Kind));
        Assert.Equal([SectionStatus.Ok, SectionStatus.Failed, SectionStatus.Ok], sections.Select(s => s.Status));
        Assert.NotNull(sections[1].Message);
        Assert.Equal([SectionKind.Gpu], errors);
    }

    [Fact]
    public async Task A_stuck_provider_times_out_and_is_not_started_again_while_stuck()
    {
        using var release = new ManualResetEventSlim();
        var calls = 0;
        var stuck = new FakeProvider(SectionKind.Disks, () => { Interlocked.Increment(ref calls); release.Wait(); });
        var collector = new InventoryCollector([stuck, new FakeProvider(SectionKind.Cpu)], Short);

        var first = await collector.CollectAsync().WaitAsync(TimeSpan.FromSeconds(5));
        var second = await collector.CollectAsync().WaitAsync(TimeSpan.FromSeconds(5));
        release.Set();

        Assert.Equal([SectionStatus.TimedOut, SectionStatus.Ok], first.Select(s => s.Status));
        Assert.Equal(SectionStatus.TimedOut, second[0].Status);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Cancellation_stops_waiting()
    {
        using var release = new ManualResetEventSlim();
        using var cts = new CancellationTokenSource(50);
        var collector = new InventoryCollector([new FakeProvider(SectionKind.Cpu, release.Wait)], TimeSpan.FromSeconds(30));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => collector.CollectAsync(null, cts.Token));
        release.Set();
    }
}

internal sealed class FakeProvider(SectionKind kind, Action? action = null) : IInventoryProvider
{
    public SectionKind Kind => kind;

    public InventorySection Collect()
    {
        action?.Invoke();
        return new InventorySection(kind, SectionStatus.Ok, [new InventoryGroup(null, [new InventoryItem("Dato", null)])]);
    }
}
