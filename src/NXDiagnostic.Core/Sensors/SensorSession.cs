namespace NXDiagnostic.Core.Sensors;

/// <summary>Statistics and history since the program started or the last reset. Safe to use from any thread.</summary>
public sealed class SensorSession(TimeProvider time)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Series> _series = [];
    private readonly List<Series> _ordered = [];
    private long _start = time.GetTimestamp();
    private double? _lastTick;
    private double _activeSeconds;

    /// <summary>Changes whenever there is something new to show.</summary>
    public long Version { get; private set; }

    /// <summary>Time actually measured: suspensions do not count.</summary>
    public TimeSpan Active
    {
        get { lock (_gate) return TimeSpan.FromSeconds(_activeSeconds); }
    }

    /// <summary>Position of the present moment on the history's time axis.</summary>
    public double Now => time.GetElapsedTime(_start).TotalSeconds;

    /// <summary>Call before each round of readings.</summary>
    public void BeginTick(TimeSpan interval)
    {
        lock (_gate)
        {
            var now = Now;
            if (_lastTick is { } last)
            {
                var delta = now - last;
                if (delta > Math.Max(10, 3 * interval.TotalSeconds))
                    _ordered.ForEach(s => s.Break(last + interval.TotalSeconds));
                else
                    _activeSeconds += delta;
            }

            _lastTick = now;
            Version++;
        }
    }

    public void Record(IReadOnlyList<SensorReading> readings)
    {
        lock (_gate)
        {
            var now = Now;
            foreach (var reading in readings)
            {
                if (!_series.TryGetValue(reading.Info.Id, out var series))
                {
                    // A sensor that has never given a valid value is not worth a row.
                    if (reading.Value is null)
                        continue;
                    _series[reading.Info.Id] = series = new Series(reading.Info);
                    _ordered.Add(series);
                }

                series.Record(now, reading.Value);
            }

            Version++;
        }
    }

    /// <summary>The device stopped answering: keep its statistics but stop showing an old value as current.</summary>
    public void MarkUnavailable(string deviceId)
    {
        lock (_gate)
        {
            foreach (var series in _ordered.Where(s => s.Info.DeviceId == deviceId))
                series.Record(Now, null);
            Version++;
        }
    }

    public IReadOnlyList<SensorSnapshot> Snapshot()
    {
        lock (_gate)
            return [.. _ordered.Select(s => s.Snapshot())];
    }

    public (double[] X, double[] Y) History(string sensorId, TimeSpan window)
    {
        lock (_gate)
            return _series.TryGetValue(sensorId, out var series) ? series.History.Range(Now - window.TotalSeconds) : ([], []);
    }

    /// <summary>Starts over from the values on screen, so slow sensors do not disappear until their next reading.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _start = time.GetTimestamp();
            _lastTick = null;
            _activeSeconds = 0;
            _ordered.ForEach(s => s.Restart());
            Version++;
        }
    }

    private sealed class Series(SensorInfo info)
    {
        private double? _current;
        private SustainedValue _sustained = NewSustained(info);
        private double _min, _max, _sum;
        private long _count;

        public SensorInfo Info => info;

        public SeriesHistory History { get; private set; } = new();

        public void Record(double now, double? value)
        {
            _current = value;
            if (value is not { } v)
            {
                Break(now);
                return;
            }

            _min = _count == 0 ? v : Math.Min(_min, v);
            _max = _count == 0 ? v : Math.Max(_max, v);
            _sum += v;
            _count++;
            History.Add(now, v);
            _sustained.Add(now, v);
        }

        public void Break(double at)
        {
            History.AddGap(at);
            _sustained.Break();
        }

        public void Restart()
        {
            History = new SeriesHistory();
            _sustained = NewSustained(info);
            (_min, _max, _sum, _count) = (0, 0, 0, 0);
            Record(0, _current);
        }

        public SensorSnapshot Snapshot() => new(info, _current, _min, _max, _count > 0 ? _sum / _count : 0, _count, _sustained.Peak);

        // Memory use jumps around, so it is judged by its five-minute average.
        private static SustainedValue NewSustained(SensorInfo info) =>
            new(info is { Hardware: HardwareKind.Memory, Role: SensorRole.TotalLoad } ? TimeSpan.FromMinutes(5) : null);
    }
}
