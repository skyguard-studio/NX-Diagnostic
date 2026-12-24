using System.Globalization;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Core.Formatting;

/// <summary>Turns raw values into display text. Zero or missing sizes and speeds mean "not reported" and give null.</summary>
public static class Format
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-AR");

    /// <summary>1024-based, as memory is sold and as Windows shows volumes.</summary>
    public static string? Bytes(ulong? value) => Scale(value, 1024, "B", "KB", "MB", "GB", "TB", "PB");

    /// <summary>1000-based, as drives are sold.</summary>
    public static string? DecimalBytes(ulong? value) => Scale(value, 1000, "B", "KB", "MB", "GB", "TB", "PB");

    public static string? Megahertz(uint? value) => Scale(value * 1_000_000UL, 1000, "Hz", "kHz", "MHz", "GHz");

    public static string? BitsPerSecond(ulong? value) =>
        value == ulong.MaxValue ? null : Scale(value, 1000, "bps", "Kbps", "Mbps", "Gbps", "Tbps");

    public static string? Date(DateTime? value) => value?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string? DateAndTime(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string? YesNo(bool? value) => value switch { true => Strings.Yes, false => Strings.No, null => null };

    public static string? Percent(double? value) => value is { } v ? v.ToString("0.#", Culture) + " %" : null;

    /// <summary>A sensor value with its unit. Unlike inventory data, zero is a real value here.</summary>
    public static string Sensor(SensorKind kind, double value) => kind switch
    {
        SensorKind.Temperature => Number(value, "0") + " °C",
        SensorKind.Load or SensorKind.Level or SensorKind.Control => Number(value, "0.#") + " %",
        SensorKind.Clock => Number(value, "0") + " MHz",
        SensorKind.Voltage => Number(value, "0.000") + " V",
        SensorKind.Current => Number(value, "0.##") + " A",
        SensorKind.Power => Number(value, "0.#") + " W",
        SensorKind.Energy => Number(value, "0.#") + " Wh",
        SensorKind.Fan => Number(value, "0") + " RPM",
        SensorKind.Data => Bytes((ulong)Math.Max(0, value)) ?? "0 B",
        SensorKind.Throughput => (DecimalBytes((ulong)Math.Max(0, value)) ?? "0 B") + "/s",
        _ => Number(value, "0.##"),
    };

    private static string Number(double value, string format) => value.ToString(format, Culture);

    private static string? Scale(ulong? value, double step, params ReadOnlySpan<string> units)
    {
        if (value is null or 0)
            return null;

        double scaled = value.Value;
        var unit = 0;
        while (scaled >= step && unit < units.Length - 1)
        {
            scaled /= step;
            unit++;
        }

        return scaled.ToString("0.#", Culture) + " " + units[unit];
    }
}
