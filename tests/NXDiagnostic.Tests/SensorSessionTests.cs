using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Tests;

internal sealed class FakeTime : TimeProvider
{
    private long _ticks = 1;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    public void Advance(double seconds) => Interlocked.Add(ref _ticks, TimeSpan.FromSeconds(seconds).Ticks);
}

public class SensorSessionTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private readonly FakeTime _time = new();
    private readonly SensorSession _session;

    public SensorSessionTests() => _session = new SensorSession(_time);

    internal static SensorInfo Info(string id, SensorKind kind = SensorKind.Temperature, HardwareKind hardware = HardwareKind.Gpu) =>
        new(id, "dev", "Dispositivo", hardware, kind, id);

    private void Read(double? value, double after = 2)
    {
        _session.BeginTick(Interval);
        _session.Record([new SensorReading(Info("t"), value)]);
        _time.Advance(after);
    }

    [Theory]
    [InlineData(SensorKind.Temperature, 0.0, null)]
    [InlineData(SensorKind.Temperature, -10.0, null)]
    [InlineData(SensorKind.Temperature, 255.0, null)]
    [InlineData(SensorKind.Temperature, 54.0, 54.0)]
    [InlineData(SensorKind.Load, 100.4, 100.0)]
    [InlineData(SensorKind.Load, double.NaN, null)]
    [InlineData(SensorKind.Fan, 0.0, 0.0)]
    [InlineData(SensorKind.Clock, 0.0, null)]
    [InlineData(SensorKind.Other, -1.0, null)]
    public void Impossible_values_are_discarded(SensorKind kind, double raw, double? expected) =>
        Assert.Equal(expected, ReadingFilter.Apply([new SensorReading(Info("x", kind), raw)])[0].Value);

    [Theory]
    [InlineData(-10.0, null)]
    [InlineData(45.0, 1.55)]
    public void Processor_registers_are_trusted_only_with_a_real_temperature(double temperature, double? voltage)
    {
        var filtered = ReadingFilter.Apply(
        [
            new SensorReading(Info("load", SensorKind.Load, HardwareKind.Cpu), 12),
            new SensorReading(Info("volt", SensorKind.Voltage, HardwareKind.Cpu), 1.55),
            new SensorReading(Info("temp", SensorKind.Temperature, HardwareKind.Cpu), temperature),
        ]);

        Assert.Equal(12, filtered[0].Value);
        Assert.Equal(voltage, filtered[1].Value);
    }

    [Fact]
    public void Statistics_ignore_missing_readings()
    {
        Read(40);
        Read(60);
        Read(null);

        var sensor = Assert.Single(_session.Snapshot());
        Assert.Null(sensor.Current);
        Assert.Equal((40, 60, 50, 2), (sensor.Min, sensor.Max, sensor.Average, sensor.Count));
    }

    [Fact]
    public void Sensor_without_any_valid_value_is_not_listed()
    {
        Read(null);
        Assert.Empty(_session.Snapshot());
    }

    [Fact]
    public void Suspension_leaves_a_gap_and_is_not_counted()
    {
        Read(40);
        Read(41, after: 3600);
        Read(42);
        _session.BeginTick(Interval);

        Assert.Equal(TimeSpan.FromSeconds(4), _session.Active);
        var (x, y) = _session.History("t", TimeSpan.FromHours(24));
        Assert.Equal([40, 41, double.NaN, 42], y);
        Assert.Equal(4, x[2]);
    }

    [Fact]
    public void Reset_starts_over_from_the_current_value()
    {
        Read(40);
        Read(60);
        _session.Reset();

        var sensor = Assert.Single(_session.Snapshot());
        Assert.Equal((60, 60, 60, 1), (sensor.Min, sensor.Max, sensor.Average, sensor.Count));
        Assert.Equal(TimeSpan.Zero, _session.Active);
        Assert.Single(_session.History("t", TimeSpan.FromHours(1)).Y);
    }

    [Fact]
    public void History_keeps_full_detail_then_minutes_then_forgets()
    {
        var history = new SeriesHistory();
        for (var second = 0; second <= 30 * 3600; second += 2)
            history.Add(second, second < 28 * 3600 ? 10 : 20);

        Assert.InRange(history.PointCount, 3600 + 22 * 60 - 5, 3600 + 22 * 60 + 5);
        var (x, y) = history.Range(0);
        Assert.InRange(x[0], 6 * 3600 - 60, 6 * 3600 + 60);
        Assert.Equal(x.Order(), x);
        Assert.Equal((10, 20), (y[0], y[^1]));
    }

    [Theory]
    [InlineData(SensorKind.Temperature, 54.4, "54 °C")]
    [InlineData(SensorKind.Load, 0, "0 %")]
    [InlineData(SensorKind.Voltage, 0.75, "0,750 V")]
    [InlineData(SensorKind.Throughput, 0, "0 B/s")]
    [InlineData(SensorKind.Throughput, 1_500_000, "1,5 MB/s")]
    [InlineData(SensorKind.Data, 8589934592, "8 GB")]
    public void Sensor_values_show_their_unit(SensorKind kind, double value, string expected) =>
        Assert.Equal(expected, Format.Sensor(kind, value));
}
