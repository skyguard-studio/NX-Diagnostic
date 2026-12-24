using System.Diagnostics;

namespace NXDiagnostic.App.Services;

/// <summary>What this program itself costs, as a share of the whole processor.</summary>
public sealed class SelfUsage
{
    private TimeSpan _cpu = Environment.CpuUsage.TotalTime;
    private long _at = Stopwatch.GetTimestamp();

    public (double CpuPercent, long Memory) Sample()
    {
        var cpu = Environment.CpuUsage.TotalTime;
        var now = Stopwatch.GetTimestamp();
        var percent = 100 * (cpu - _cpu) / Stopwatch.GetElapsedTime(_at, now) / Environment.ProcessorCount;
        (_cpu, _at) = (cpu, now);
        return (percent, Environment.WorkingSet);
    }
}
