using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.App.Controls;

/// <param name="Slot">Position in <see cref="ChartPalette"/>. It belongs to the sensor and does not change when others come or go.</param>
public sealed record ChartSeries(string Name, int Slot, string Current, double[] X, double[] Y);

/// <summary>Series that share one unit, on one axis.</summary>
public sealed record ChartData(SensorKind Kind, double Now, double WindowSeconds, IReadOnlyList<ChartSeries> Series);
