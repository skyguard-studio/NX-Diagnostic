using NXDiagnostic.App.Controls;
using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.App.ViewModels;

/// <summary>The two charts that sum up the PC, for the summary page and the report.</summary>
public static class SessionCharts
{
    // The order also fixes each component's color in both charts.
    private static readonly HardwareKind[] Charted = [HardwareKind.Cpu, HardwareKind.Gpu, HardwareKind.Memory, HardwareKind.Disk];

    public static ChartData Load(SensorSession session, IReadOnlyList<SensorSnapshot> sensors, TimeSpan window) =>
        Create(session, sensors, SensorKind.Load, SensorRole.TotalLoad, window);

    public static ChartData Temperature(SensorSession session, IReadOnlyList<SensorSnapshot> sensors, TimeSpan window) =>
        Create(session, sensors, SensorKind.Temperature, SensorRole.MainTemperature, window);

    private static ChartData Create(
        SensorSession session, IReadOnlyList<SensorSnapshot> sensors, SensorKind kind, SensorRole role, TimeSpan window)
    {
        var series = new List<ChartSeries>();
        for (var slot = 0; slot < Charted.Length; slot++)
        {
            if (sensors.FirstOrDefault(s => s.Info.Hardware == Charted[slot] && s.Info.Kind == kind && s.Info.Role == role) is not { } sensor)
                continue;

            var (x, y) = session.History(sensor.Info.Id, window);
            series.Add(new ChartSeries(ShortName(Charted[slot]), slot,
                sensor.Current is { } value ? Format.Sensor(kind, value) : Strings.NotAvailable, x, y));
        }

        return new ChartData(kind, session.Now, window.TotalSeconds, series);
    }

    private static string ShortName(HardwareKind kind) => kind switch
    {
        HardwareKind.Cpu => Strings.Section_Cpu,
        HardwareKind.Gpu => Strings.Section_Gpu,
        HardwareKind.Memory => Strings.Section_Memory,
        _ => string.Format(Strings.DiskFormat, 0),
    };
}
