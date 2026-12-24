using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Tests;

public class SensorMonitorTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private readonly FakeTime _time = new();
    private readonly List<string> _errors = [];

    private sealed class Device(string id, Func<double?> read, TimeSpan minimum = default) : ISensorDevice
    {
        public int Reads { get; private set; }

        public string Id => id;

        public TimeSpan MinimumInterval => minimum;

        public IReadOnlyList<SensorReading> Read()
        {
            Reads++;
            return [new SensorReading(new SensorInfo(id, id, id, HardwareKind.Gpu, SensorKind.Load, id), read())];
        }
    }

    private sealed class Source(Func<ISensorDevice[]> open) : ISensorSource
    {
        public bool Disposed { get; private set; }

        public IReadOnlyList<ISensorDevice> Open() => open();

        public void Dispose() => Disposed = true;
    }

    private (SensorMonitor Monitor, SensorSession Session) Create(params Source[] sources)
    {
        var session = new SensorSession(_time);
        return (new SensorMonitor(sources, session, Interval, _time, (what, _) => _errors.Add(what)), session);
    }

    private void Ticks(SensorMonitor monitor, int count)
    {
        for (var i = 0; i < count; i++)
        {
            monitor.Tick();
            _time.Advance(2);
        }
    }

    [Fact]
    public void A_source_that_cannot_open_does_not_stop_the_others()
    {
        var (monitor, session) = Create(new Source(() => throw new InvalidOperationException()), new Source(() => [new Device("ok", () => 5)]));
        monitor.OpenSources();
        Ticks(monitor, 1);

        Assert.Equal("ok", Assert.Single(session.Snapshot()).Info.Id);
        Assert.Single(_errors);
        Assert.Equal(MonitorState.Running, monitor.State);
    }

    [Fact]
    public void A_failing_device_pauses_and_comes_back()
    {
        var broken = false;
        var bad = new Device("bad", () => broken ? throw new InvalidOperationException() : 7);
        var good = new Device("good", () => 5);
        var (monitor, session) = Create(new Source(() => [bad, good]));
        monitor.OpenSources();
        Ticks(monitor, 1);

        broken = true;
        Ticks(monitor, 50);
        Assert.Equal(1 + SensorMonitor.MaxConsecutiveFailures, bad.Reads);
        Assert.Equal(51, good.Reads);
        Assert.Null(session.Snapshot()[0].Current);
        Assert.Single(_errors);

        broken = false;
        _time.Advance(SensorMonitor.PauseAfterFailures.TotalSeconds);
        Ticks(monitor, 1);
        Assert.Equal(7, session.Snapshot()[0].Current);
    }

    [Fact]
    public void Slow_devices_are_read_at_their_own_pace()
    {
        var disk = new Device("disk", () => 35, TimeSpan.FromSeconds(60));
        var (monitor, _) = Create(new Source(() => [disk]));
        monitor.OpenSources();
        Ticks(monitor, 31);

        Assert.Equal(2, disk.Reads);
    }

    [Fact]
    public void A_stuck_reading_is_reported_and_does_not_block_closing()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var stuck = new Device("stuck", () => { entered.Set(); release.Wait(); return 1; });
        var (monitor, _) = Create(new Source(() => [stuck]));
        monitor.Start();
        Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));

        _time.Advance(11);
        Assert.Equal(MonitorState.Stalled, monitor.State);

        var closing = System.Diagnostics.Stopwatch.StartNew();
        monitor.Dispose();
        Assert.InRange(closing.Elapsed.TotalSeconds, 0, 4);
        Assert.Equal(1, stuck.Reads);
        release.Set();
    }

    [Fact]
    public void Closing_releases_the_sources()
    {
        var source = new Source(() => [new Device("ok", () => 5)]);
        var (monitor, _) = Create(source);
        monitor.Start();
        SpinWait.SpinUntil(() => monitor.State == MonitorState.Running, 5000);

        monitor.Dispose();

        Assert.True(source.Disposed);
    }
}
