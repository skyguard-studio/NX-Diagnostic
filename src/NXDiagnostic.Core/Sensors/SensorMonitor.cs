namespace NXDiagnostic.Core.Sensors;

public interface ISensorDevice
{
    string Id { get; }

    /// <summary>Zero means every round.</summary>
    TimeSpan MinimumInterval { get; }

    IReadOnlyList<SensorReading> Read();
}

/// <summary>Opened, read and disposed on the reader thread.</summary>
public interface ISensorSource : IDisposable
{
    IReadOnlyList<ISensorDevice> Open();
}

public enum MonitorState { Starting, Running, Stalled }

/// <summary>
/// The only reader of sensors. There is never a second one: two programs' worth of hardware access at once is a risk to the PC.
/// </summary>
public sealed class SensorMonitor(
    IReadOnlyList<ISensorSource> sources,
    SensorSession session,
    TimeSpan interval,
    TimeProvider time,
    Action<string, Exception>? onError = null) : IDisposable
{
    public const int MaxConsecutiveFailures = 5;
    public static readonly TimeSpan PauseAfterFailures = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan StallLimit = TimeSpan.FromSeconds(10);

    private long _intervalTicks = interval.Ticks;
    private TimeSpan _lastWait = interval;

    /// <summary>Can change while running: it counts from the next round.</summary>
    public TimeSpan Interval
    {
        get => new(Interlocked.Read(ref _intervalTicks));
        set => Interlocked.Exchange(ref _intervalTicks, value.Ticks);
    }

    private readonly ManualResetEventSlim _stop = new();
    private readonly List<DeviceState> _devices = [];
    private Thread? _thread;
    private long _busySince;
    private volatile bool _busy;
    private volatile bool _ready;

    public MonitorState State =>
        _busy && time.GetElapsedTime(Interlocked.Read(ref _busySince)) > StallLimit ? MonitorState.Stalled
        : _ready ? MonitorState.Running
        : MonitorState.Starting;

    public void Start()
    {
        if (_thread is not null)
            throw new InvalidOperationException("Already started.");

        _thread = new Thread(Run) { IsBackground = true, Name = "Sensors", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    /// <summary>Waits briefly for a clean end. A stuck reader is a background thread and does not keep the program open.</summary>
    public void Dispose()
    {
        _stop.Set();
        _thread?.Join(TimeSpan.FromSeconds(2));
    }

    internal void OpenSources()
    {
        foreach (var source in sources)
        {
            Busy(() =>
            {
                try
                {
                    _devices.AddRange(source.Open().Select(d => new DeviceState(d)));
                }
                catch (Exception ex)
                {
                    onError?.Invoke(source.GetType().Name, ex);
                }
            });
        }
    }

    internal void Tick()
    {
        // The gap since the previous round depends on the interval used then, not on the one chosen since.
        session.BeginTick(_lastWait);
        _lastWait = Interval;
        foreach (var state in _devices)
        {
            if (_stop.IsSet)
                return;
            if (state.LastRead is { } last && time.GetElapsedTime(last) < state.Wait)
                continue;

            state.LastRead = time.GetTimestamp();
            Busy(() => ReadDevice(state));
        }

        _ready = true;
    }

    private void Run()
    {
        try
        {
            OpenSources();
            while (!_stop.IsSet)
            {
                var started = time.GetTimestamp();
                Tick();

                // Late rounds are skipped, never queued.
                var elapsed = time.GetElapsedTime(started).TotalMilliseconds;
                var wait = _lastWait.TotalMilliseconds - elapsed % _lastWait.TotalMilliseconds;
                _stop.Wait(TimeSpan.FromMilliseconds(wait));
            }
        }
        catch (Exception ex)
        {
            onError?.Invoke(nameof(SensorMonitor), ex);
        }
        finally
        {
            foreach (var source in sources)
            {
                try
                {
                    source.Dispose();
                }
                catch (Exception ex)
                {
                    onError?.Invoke(source.GetType().Name, ex);
                }
            }
        }
    }

    private void ReadDevice(DeviceState state)
    {
        try
        {
            session.Record(ReadingFilter.Apply(state.Device.Read()));
            state.Failures = 0;
            state.Wait = state.Device.MinimumInterval;
        }
        catch (Exception ex)
        {
            session.MarkUnavailable(state.Device.Id);
            state.Failures++;
            state.Wait = TimeSpan.Zero;
            if (state.Failures == 1)
                onError?.Invoke(state.Device.Id, ex);
            if (state.Failures >= MaxConsecutiveFailures)
            {
                state.Failures = 0;
                state.Wait = PauseAfterFailures;
            }
        }
    }

    private void Busy(Action action)
    {
        Interlocked.Exchange(ref _busySince, time.GetTimestamp());
        _busy = true;
        try
        {
            action();
        }
        finally
        {
            _busy = false;
        }
    }

    private sealed class DeviceState(ISensorDevice device)
    {
        public ISensorDevice Device => device;

        public long? LastRead { get; set; }

        public TimeSpan Wait { get; set; }

        public int Failures { get; set; }
    }
}
