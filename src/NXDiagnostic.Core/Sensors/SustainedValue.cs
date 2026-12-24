namespace NXDiagnostic.Core.Sensors;

/// <summary>
/// The highest value that lasted, so a single odd reading does not count as a problem:
/// the lowest of three readings in a row or, with a window, the average over that time.
/// </summary>
internal sealed class SustainedValue(TimeSpan? averageOver = null)
{
    private const int ReadingsInARow = 3;

    private readonly Queue<(double At, double Value)> _recent = new();
    private double _since;

    /// <summary>Null until there are enough readings without interruption.</summary>
    public double? Now { get; private set; }

    public double? Peak { get; private set; }

    public void Add(double seconds, double value)
    {
        if (_recent.Count == 0)
            _since = seconds;
        _recent.Enqueue((seconds, value));

        if (averageOver is { TotalSeconds: var window })
        {
            while (_recent.Peek().At < seconds - window)
                _recent.Dequeue();
            Now = seconds - _since >= window ? _recent.Average(r => r.Value) : null;
        }
        else
        {
            if (_recent.Count > ReadingsInARow)
                _recent.Dequeue();
            Now = _recent.Count == ReadingsInARow ? _recent.Min(r => r.Value) : null;
        }

        if (Now > (Peak ?? double.MinValue))
            Peak = Now;
    }

    public void Break()
    {
        _recent.Clear();
        Now = null;
    }
}
