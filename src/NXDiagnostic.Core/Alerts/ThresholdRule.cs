using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Core.Alerts;

/// <summary>One limit the technician can change, and which values make sense for it.</summary>
public sealed record ThresholdRule(
    string Name, SensorKind Kind, double Min, double Max,
    Func<AlertThresholds, Limits> Get, Func<AlertThresholds, Limits, AlertThresholds> Set, bool LowerIsWorse = false)
{
    private static readonly AlertThresholds Defaults = new();

    public static IReadOnlyList<ThresholdRule> All { get; } =
    [
        new(Strings.Limit_Cpu, SensorKind.Temperature, 30, 120, t => t.CpuTemperature, (t, l) => t with { CpuTemperature = l }),
        new(Strings.Limit_Gpu, SensorKind.Temperature, 30, 120, t => t.GpuTemperature, (t, l) => t with { GpuTemperature = l }),
        new(Strings.Limit_Nvme, SensorKind.Temperature, 30, 120, t => t.NvmeTemperature, (t, l) => t with { NvmeTemperature = l }),
        new(Strings.Limit_Ssd, SensorKind.Temperature, 30, 120, t => t.SsdTemperature, (t, l) => t with { SsdTemperature = l }),
        new(Strings.Limit_Hdd, SensorKind.Temperature, 30, 120, t => t.HddTemperature, (t, l) => t with { HddTemperature = l }),
        new(Strings.Limit_Wear, SensorKind.Load, 1, 100, t => t.SsdWear, (t, l) => t with { SsdWear = l }),
        new(Strings.Limit_Memory, SensorKind.Load, 1, 100, t => t.MemoryLoad, (t, l) => t with { MemoryLoad = l }),
        new(Strings.Limit_FreeSpace, SensorKind.Load, 1, 99, t => t.SystemFreeSpace, (t, l) => t with { SystemFreeSpace = l }, LowerIsWorse: true),
    ];

    public Limits Default => Get(Defaults);

    public bool HasCritical => Default.Critical is not null;

    /// <summary>A file edited by hand can hold anything.</summary>
    public bool IsValid(Limits? limits)
    {
        if (limits is null || !InRange(limits.Warning) || HasCritical != limits.Critical is not null)
            return false;
        return limits.Critical is not { } critical
            || (InRange(critical) && (LowerIsWorse ? critical < limits.Warning : critical > limits.Warning));
    }

    public static AlertThresholds Repair(AlertThresholds? saved) => saved is null
        ? Defaults
        : All.Aggregate(saved, (t, rule) => rule.IsValid(rule.Get(t)) ? t : rule.Set(t, rule.Default));

    /// <summary>Limits that are not the usual ones, for the report. Null when none was changed.</summary>
    public static string? DescribeChanges(AlertThresholds limits)
    {
        var changed = All.Where(rule => rule.Get(limits) != rule.Default).Select(rule => rule.Describe(rule.Get(limits))).ToList();
        return changed.Count > 0 ? string.Join("; ", changed) : null;
    }

    private string Describe(Limits limits) => limits.Critical is { } critical
        ? string.Format(Strings.Limit_BothFormat, Name, Format.Sensor(Kind, limits.Warning), Format.Sensor(Kind, critical))
        : string.Format(Strings.Limit_WarningFormat, Name, Format.Sensor(Kind, limits.Warning));

    private bool InRange(double value) => value >= Min && value <= Max;
}
