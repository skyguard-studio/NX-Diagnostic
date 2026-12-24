namespace NXDiagnostic.Core.Sensors;

/// <summary>
/// Every reading of the last two hours, then one average per minute up to 24 hours. A NaN value is a gap.
/// </summary>
public sealed class SeriesHistory
{
    public const double FullDetailSeconds = 2 * 3600;
    public const double MaxSeconds = 24 * 3600;

    private readonly Queue<Point> _recent = new();
    private readonly Queue<Point> _minutes = new();
    private double _bucket = -1;
    private double _bucketSum;
    private int _bucketCount;
    private bool _endsInGap = true;

    public int PointCount => _recent.Count + _minutes.Count;

    public void Add(double seconds, double value)
    {
        _recent.Enqueue(new Point((float)seconds, (float)value));
        _endsInGap = double.IsNaN(value);
        Compact(seconds);
    }

    public void AddGap(double seconds)
    {
        if (!_endsInGap)
            Add(seconds, double.NaN);
    }

    public (double[] X, double[] Y) Range(double fromSeconds)
    {
        IEnumerable<Point> points = _minutes;
        if (_bucketCount > 0)
            points = points.Append(BucketAverage());
        var selected = points.Concat(_recent).Where(p => p.X >= fromSeconds).ToArray();
        return (Array.ConvertAll(selected, p => (double)p.X), Array.ConvertAll(selected, p => (double)p.Y));
    }

    private void Compact(double now)
    {
        while (_recent.TryPeek(out var oldest) && oldest.X < now - FullDetailSeconds)
        {
            _recent.Dequeue();
            if (float.IsNaN(oldest.Y))
            {
                FlushBucket();
                _minutes.Enqueue(oldest);
                continue;
            }

            var bucket = Math.Floor(oldest.X / 60);
            if (bucket != _bucket)
                FlushBucket();
            _bucket = bucket;
            _bucketSum += oldest.Y;
            _bucketCount++;
        }

        while (_minutes.TryPeek(out var expired) && expired.X < now - MaxSeconds)
            _minutes.Dequeue();
    }

    private void FlushBucket()
    {
        if (_bucketCount > 0)
            _minutes.Enqueue(BucketAverage());
        _bucketSum = 0;
        _bucketCount = 0;
    }

    private Point BucketAverage() => new((float)(_bucket * 60 + 30), (float)(_bucketSum / _bucketCount));

    private readonly record struct Point(float X, float Y);
}
