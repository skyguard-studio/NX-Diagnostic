using NXDiagnostic.App.Controls;
using NXDiagnostic.App.ViewModels;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Tests;

public class SensorPagesTests
{
    private readonly SensorSession _session = new(new FakeTime());

    private void Record(params (string Device, HardwareKind Hardware, SensorKind Kind, SensorRole Role, double Value)[] readings)
    {
        _session.BeginTick(TimeSpan.FromSeconds(2));
        _session.Record([.. readings.Select((r, i) =>
            new SensorReading(new SensorInfo($"{r.Device}/{r.Kind}/{i}", r.Device, r.Device, r.Hardware, r.Kind, $"{r.Kind} {i}", r.Role), r.Value))]);
    }

    [Fact]
    public void Summary_explains_missing_temperature_and_hides_idle_adapters()
    {
        Record(
            ("cpu", HardwareKind.Cpu, SensorKind.Load, SensorRole.TotalLoad, 12),
            ("wifi", HardwareKind.Network, SensorKind.Throughput, SensorRole.Download, 0),
            ("gpu", HardwareKind.Gpu, SensorKind.Temperature, SensorRole.MainTemperature, 41));
        var page = new SummaryViewModel();
        page.Update(_session);

        Assert.Equal([Strings.Section_Cpu, Strings.Section_Gpu], page.Cards.Select(c => c.Title));
        Assert.Equal("12 %", page.Cards[0].Primary);
        Assert.Contains(Strings.NotAvailable, page.Cards[0].Secondary);
        Assert.Equal(1, Assert.Single(page.Temperature!.Series).Slot);
    }

    [Fact]
    public void Memory_card_shows_used_and_total()
    {
        const double gb = 1024 * 1024 * 1024;
        Record(
            ("ram", HardwareKind.Memory, SensorKind.Load, SensorRole.TotalLoad, 50),
            ("ram", HardwareKind.Memory, SensorKind.Data, SensorRole.MemoryUsed, 8 * gb),
            ("ram", HardwareKind.Memory, SensorKind.Data, SensorRole.MemoryAvailable, 8 * gb));
        var page = new SummaryViewModel();
        page.Update(_session);

        Assert.Equal("8 GB de 16 GB", Assert.Single(page.Cards).Secondary);
    }

    [Fact]
    public void Collapsed_components_open_while_searching()
    {
        Record(
            ("cpu", HardwareKind.Cpu, SensorKind.Load, SensorRole.TotalLoad, 12),
            ("cpu", HardwareKind.Cpu, SensorKind.Power, SensorRole.None, 20),
            ("gpu", HardwareKind.Gpu, SensorKind.Load, SensorRole.TotalLoad, 5));
        var page = new SensorsViewModel();
        page.Update(_session);
        var groups = page.Rows.Cast<SensorRowViewModel>().Select(r => r.Group).Distinct().ToList();
        Assert.Equal(["cpu", "gpu"], groups.Select(g => g.ToString()));
        groups[0].IsExpanded = false;

        page.Search = "c";
        page.Search = "cpu";
        Assert.All(groups, g => Assert.True(g.IsExpanded));

        page.Search = "";
        Assert.Equal([false, true], groups.Select(g => g.IsExpanded));
    }

    [Fact]
    public void Chart_holds_four_sensors_of_one_measure_with_stable_colors()
    {
        Record([.. Enumerable.Range(0, 5).Select(_ => ("cpu", HardwareKind.Cpu, SensorKind.Load, SensorRole.None, 1.0)),
            ("gpu", HardwareKind.Gpu, SensorKind.Temperature, SensorRole.None, 40.0)]);
        var page = new SensorsViewModel();
        page.Update(_session);
        var rows = page.Rows.Cast<SensorRowViewModel>().ToList();

        foreach (var row in rows.Take(5))
            row.IsCharted = true;
        Assert.False(rows[0].IsCharted);
        Assert.Equal([0, 1, 2, 3], page.Chart!.Series.Select(s => s.Slot));

        rows[2].IsCharted = false;
        Assert.Equal(3, rows[3].Slot);

        rows[5].IsCharted = true;
        Assert.Equal(SensorKind.Temperature, page.Chart!.Kind);
        Assert.Single(page.Chart.Series);
    }

    [Fact]
    public void Search_matches_component_and_measure()
    {
        Record(("Radeon", HardwareKind.Gpu, SensorKind.Temperature, SensorRole.None, 40), ("Ryzen", HardwareKind.Cpu, SensorKind.Load, SensorRole.None, 5));
        var page = new SensorsViewModel();
        page.Update(_session);

        page.Search = "radeon temp";

        Assert.Equal("Radeon", Assert.Single(page.Rows.Cast<SensorRowViewModel>()).Info.DeviceName);
    }

    [Theory]
    [InlineData(SensorKind.Load, new[] { 3.0, 7 }, 0, 100)]
    [InlineData(SensorKind.Temperature, new[] { 40.0, 42 }, 35, 55)]
    [InlineData(SensorKind.Throughput, new[] { 0.0 }, 0, 1)]
    [InlineData(SensorKind.Fan, new[] { double.NaN, 900 }, 0, 1000)]
    public void Axis_is_readable(SensorKind kind, double[] values, double min, double max)
    {
        var scale = AxisScale.For(kind, values);

        Assert.Equal(min, scale.Min, 6);
        Assert.Equal(max, scale.Max, 6);
        Assert.InRange((scale.Max - scale.Min) / scale.Step, 2, 7);
    }
}
