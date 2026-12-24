using System.Text.RegularExpressions;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using LibreHardwareMonitor.Hardware;

namespace NXDiagnostic.Hardware.Sensors;

/// <summary>Translates LibreHardwareMonitor's names and units to ours.</summary>
public static partial class LibreSensorMap
{
    private const double Mebi = 1024 * 1024;
    private const double Gibi = 1024 * Mebi;

    public static HardwareKind Kind(HardwareType type) => type switch
    {
        HardwareType.Cpu => HardwareKind.Cpu,
        HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel => HardwareKind.Gpu,
        HardwareType.Memory => HardwareKind.Memory,
        HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController => HardwareKind.Motherboard,
        HardwareType.Storage => HardwareKind.Disk,
        HardwareType.Battery => HardwareKind.Battery,
        _ => HardwareKind.Other,
    };

    public static (SensorKind Kind, double Factor) Unit(SensorType type) => type switch
    {
        SensorType.Temperature => (SensorKind.Temperature, 1),
        SensorType.Load => (SensorKind.Load, 1),
        SensorType.Clock => (SensorKind.Clock, 1),
        SensorType.Voltage => (SensorKind.Voltage, 1),
        SensorType.Current => (SensorKind.Current, 1),
        SensorType.Power => (SensorKind.Power, 1),
        SensorType.Fan => (SensorKind.Fan, 1),
        SensorType.Control => (SensorKind.Control, 1),
        SensorType.Level => (SensorKind.Level, 1),
        SensorType.Data => (SensorKind.Data, Gibi),
        SensorType.SmallData => (SensorKind.Data, Mebi),
        SensorType.Throughput => (SensorKind.Throughput, 1),
        SensorType.Energy => (SensorKind.Energy, 0.001),
        _ => (SensorKind.Other, 1),
    };

    public static SensorRole Role(HardwareKind hardware, SensorKind kind, string name) => (hardware, kind, name) switch
    {
        (HardwareKind.Cpu, SensorKind.Load, "CPU Total") => SensorRole.TotalLoad,
        (HardwareKind.Cpu, SensorKind.Temperature, "Core (Tctl/Tdie)" or "Core (Tdie)" or "CPU Package") => SensorRole.MainTemperature,
        (HardwareKind.Gpu, SensorKind.Load, "GPU Core") => SensorRole.TotalLoad,
        (HardwareKind.Gpu, SensorKind.Temperature, "GPU Core") => SensorRole.MainTemperature,
        (HardwareKind.Memory, SensorKind.Load, "Memory") => SensorRole.TotalLoad,
        (HardwareKind.Memory, SensorKind.Data, "Memory Used") => SensorRole.MemoryUsed,
        (HardwareKind.Memory, SensorKind.Data, "Memory Available") => SensorRole.MemoryAvailable,
        (HardwareKind.Disk, SensorKind.Temperature, "Temperature" or "Composite Temperature") => SensorRole.MainTemperature,
        (HardwareKind.Disk, SensorKind.Level, "Life") => SensorRole.LifeRemaining,
        (HardwareKind.Disk, _, "Power On Hours") => SensorRole.PowerOnHours,
        (HardwareKind.Disk, SensorKind.Data, "Data Written") => SensorRole.DataWritten,
        _ => SensorRole.None,
    };

    public static string Name(HardwareKind hardware, SensorKind kind, string name) => (hardware, kind, name) switch
    {
        (HardwareKind.Cpu, _, "CPU Total") => Strings.Sensor_Total,
        (HardwareKind.Cpu, _, "CPU Core Max") => Strings.Sensor_Highest,
        (HardwareKind.Memory, SensorKind.Load, "Memory") => Strings.Sensor_Usage,
        (HardwareKind.Memory, _, "Memory Used") => Strings.Sensor_MemoryInUse,
        (HardwareKind.Memory, _, "Memory Available") => Strings.Sensor_MemoryAvailable,
        (HardwareKind.Disk, _, "Used Space") => Strings.Sensor_UsedSpace,
        (HardwareKind.Disk, _, "Life") => Strings.Sensor_LifeRemaining,
        (HardwareKind.Disk, _, "Power On Hours") => Strings.Sensor_PowerOnHours,
        (HardwareKind.Disk, _, "Power On Count") => Strings.Sensor_PowerOnCount,
        (HardwareKind.Disk, _, "Data Written") => Strings.Sensor_DataWritten,
        (HardwareKind.Disk, _, "Data Read") => Strings.Sensor_DataRead,
        (HardwareKind.Cpu, SensorKind.Load, _) when CoreLoad().Match(name) is { Success: true } match => match.Groups[2].Success
            ? string.Format(Strings.CoreThreadFormat, match.Groups[1].Value, match.Groups[2].Value)
            : string.Format(Strings.LogicalCoreFormat, match.Groups[1].Value),
        _ => Translate(name),
    };

    /// <summary>Names shared by many models. Anything else, such as "Vcore", stays as the library gives it.</summary>
    private static readonly (string Pattern, string Text)[] CommonNames =
    [
        (@"^Temperature #(\d+)$", Strings.SensorName_Temperature),
        (@"^Voltage #(\d+)$", Strings.SensorName_Voltage),
        (@"^Fan #?(\d+)$", Strings.SensorName_Fan),
        (@"^(?:Fan )?Control #(\d+)$", Strings.SensorName_FanControl),
        (@"^CPU Fan(?: #(\d+))?$", Strings.SensorName_CpuFan),
        (@"^(?:System|Chassis) Fan(?: #?(\d+))?$", Strings.SensorName_CaseFan),
        (@"^System(?: #?(\d+))?$", Strings.SensorName_System),
        (@"^(?:CMOS Battery|VBat)$", Strings.SensorName_BiosBattery),
        (@"^(?:CPU )?Package$", Strings.SensorName_CpuPackage),
        (@"^(?:CPU )?Core #(\d+)(?: \(SMU\))?$", Strings.SensorName_Core),
        (@"^Core #(\d+) VID$", Strings.SensorName_CoreVid),
        (@"^CPU Core #(\d+) Distance to TjMax$", Strings.SensorName_CoreMargin),
        (@"^P-Core #(\d+)$", Strings.SensorName_PerformanceCore),
        (@"^E-Core #(\d+)$", Strings.SensorName_EfficiencyCore),
        (@"^CPU Cores$", Strings.SensorName_Cores),
        (@"^Core Max$", Strings.SensorName_CoreMax),
        (@"^(?:Core Average|Cores \(Average\))$", Strings.SensorName_CoreAverage),
        (@"^Bus Speed$", Strings.SensorName_Bus),
        (@"^GPU Core$", Strings.SensorName_GpuCore),
        (@"^GPU Memory$", Strings.SensorName_GpuMemory),
        (@"^GPU Memory Used$", Strings.SensorName_GpuMemoryUsed),
        (@"^GPU Memory Free$", Strings.SensorName_GpuMemoryFree),
        (@"^GPU Memory Total$", Strings.SensorName_GpuMemoryTotal),
        (@"^GPU Memory Junction$", Strings.SensorName_GpuMemoryHot),
        (@"^GPU Hot Spot$", Strings.SensorName_GpuHotSpot),
        (@"^GPU Package$", Strings.SensorName_GpuPackage),
        (@"^GPU Fan(?: #?(\d+))?$", Strings.SensorName_GpuFan),
    ];

    private static string Translate(string name)
    {
        foreach (var (pattern, text) in CommonNames)
        {
            if (Regex.Match(name, pattern) is { Success: true } match)
                return string.Format(text, match.Groups[1].Value).TrimEnd();
        }

        return name;
    }

    // Without the driver every logical processor is listed as a "core", so "CPU Core #9" is not the ninth physical one.
    [GeneratedRegex(@"^CPU Core #(\d+)(?: Thread #(\d+))?$")]
    private static partial Regex CoreLoad();
}
