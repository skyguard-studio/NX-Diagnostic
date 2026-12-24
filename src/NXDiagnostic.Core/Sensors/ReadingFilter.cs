namespace NXDiagnostic.Core.Sensors;

/// <summary>Discards values no real component can report, so they never reach the statistics.</summary>
public static class ReadingFilter
{
    private const double MaxTemperature = 150;

    /// <param name="device">All the readings of one device, taken together.</param>
    public static IReadOnlyList<SensorReading> Apply(IReadOnlyList<SensorReading> device)
    {
        var readings = device.Select(r => r with { Value = Validate(r.Info.Kind, r.Value) }).ToList();

        // Without the driver, LibreHardwareMonitor reports made-up processor values (1.55 V, 0 W, -10 °C).
        // No believable temperature means the processor registers were not read; its load comes from Windows.
        var registersRead = readings.Any(r => r.Info is { Hardware: HardwareKind.Cpu, Kind: SensorKind.Temperature } && r.Value is not null);
        return registersRead
            ? readings
            : [.. readings.Select(r => r.Info.Hardware == HardwareKind.Cpu && r.Info.Kind != SensorKind.Load ? r with { Value = null } : r)];
    }

    private static double? Validate(SensorKind kind, double? value)
    {
        if (value is not { } v || !double.IsFinite(v))
            return null;

        return kind switch
        {
            SensorKind.Temperature => v is > 0 and <= MaxTemperature ? v : null,
            SensorKind.Clock or SensorKind.Voltage => v > 0 ? v : null,
            SensorKind.Load or SensorKind.Level or SensorKind.Control => v is >= 0 and <= 110 ? Math.Min(v, 100) : null,
            _ => v >= 0 ? v : null,
        };
    }
}
