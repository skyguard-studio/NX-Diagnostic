namespace NXDiagnostic.Hardware.Sensors;

/// <summary>Turns a growing counter into a rate per second. A counter that goes back (device reset) gives no value.</summary>
public sealed class RateCounter
{
    private (ulong Value, double Seconds)? _previous;

    public double? Next(ulong value, double seconds)
    {
        var previous = _previous;
        _previous = (value, seconds);
        return previous is { } p && value >= p.Value && seconds > p.Seconds
            ? (value - p.Value) / (seconds - p.Seconds)
            : null;
    }
}
