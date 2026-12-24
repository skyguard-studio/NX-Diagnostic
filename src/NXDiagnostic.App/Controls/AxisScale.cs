using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.App.Controls;

public readonly record struct AxisScale(double Min, double Max, double Step)
{
    public static AxisScale For(SensorKind kind, IEnumerable<double> values)
    {
        if (kind is SensorKind.Load or SensorKind.Level or SensorKind.Control)
            return new AxisScale(0, 100, 25);

        var valid = values.Where(double.IsFinite).DefaultIfEmpty(0).ToList();
        double low = valid.Min(), high = valid.Max();

        // Temperatures move in a narrow band far from zero; for everything else zero is the honest baseline.
        if (kind == SensorKind.Temperature)
        {
            low = Math.Max(0, low - 5);
            high = Math.Max(high + 5, low + 20);
        }
        else
        {
            low = 0;
            high = high > 0 ? high * 1.05 : 1;
        }

        var step = NiceStep((high - low) / 4);
        return new AxisScale(Math.Floor(low / step) * step, Math.Ceiling(high / step) * step, step);
    }

    private static double NiceStep(double raw)
    {
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        return (raw / magnitude) switch { <= 1 => 1, <= 2 => 2, <= 5 => 5, _ => 10 } * magnitude;
    }
}
