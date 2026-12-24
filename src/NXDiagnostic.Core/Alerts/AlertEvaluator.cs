using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Core.Alerts;

/// <summary>Compares the session with the limits. Whatever cannot be compared is listed with the reason.</summary>
public static class AlertEvaluator
{
    public static Assessment Evaluate(
        IReadOnlyList<SensorSnapshot> sensors, StorageStatus? storage, AlertThresholds limits, AccessState access)
    {
        var result = new Result();

        Processor(result, sensors, limits, access);
        Graphics(result, sensors, limits, access);
        Memory(result, sensors, limits);

        if (storage is null)
        {
            result.Skip(Strings.Section_Disks, Strings.Reason_WindowsDidNotAnswer);
        }
        else
        {
            foreach (var disk in storage.Disks)
                Disk(result, disk, [.. sensors.Where(s => BelongsTo(s, disk))], limits, access);
            SystemVolume(result, storage.SystemVolume, limits);
        }

        return new Assessment([.. result.Alerts.OrderByDescending(a => a.Level)], result.Skipped);
    }

    /// <summary>Both sources of disk sensors end their identifiers with Windows' number for the drive.</summary>
    public static bool BelongsTo(SensorSnapshot sensor, DiskStatus disk) =>
        sensor.Info.Hardware == HardwareKind.Disk && sensor.Info.DeviceId.EndsWith($"/{disk.Number}", StringComparison.Ordinal);

    private static void Processor(Result result, IReadOnlyList<SensorSnapshot> sensors, AlertThresholds limits, AccessState access)
    {
        var temperature = sensors.FirstOrDefault(s => s.Info is { Hardware: HardwareKind.Cpu, Role: SensorRole.MainTemperature });
        var reason = access switch
        {
            { SafeMode: true } => Strings.Reason_SafeMode,
            { Driver: not DriverStatus.Installed } => Strings.Reason_NeedsDriver,
            { Elevated: false } => Strings.Reason_NeedsAdministrator,
            _ => Strings.Reason_NotReported,
        };
        Temperature(result, Strings.Section_Cpu, temperature, limits.CpuTemperature, reason);
    }

    private static void Graphics(Result result, IReadOnlyList<SensorSnapshot> sensors, AlertThresholds limits, AccessState access)
    {
        var reason = access.SafeMode ? Strings.Reason_SafeMode : Strings.Reason_NotReported;
        var cards = sensors.Where(s => s.Info.Hardware == HardwareKind.Gpu).GroupBy(s => s.Info.DeviceId).ToList();
        if (cards.Count == 0)
            Temperature(result, Strings.Section_Gpu, null, limits.GpuTemperature, reason);
        foreach (var card in cards)
        {
            Temperature(result, card.First().Info.DeviceName, card.FirstOrDefault(s => s.Info.Role == SensorRole.MainTemperature),
                limits.GpuTemperature, reason);
        }
    }

    private static void Memory(Result result, IReadOnlyList<SensorSnapshot> sensors, AlertThresholds limits)
    {
        var load = sensors.FirstOrDefault(s => s.Info is { Hardware: HardwareKind.Memory, Role: SensorRole.TotalLoad });
        if (load?.Sustained is not { } average)
            result.Skip(Strings.Section_Memory, load is null ? Strings.Reason_NotReported : Strings.Reason_NeedsFiveMinutes);
        else if (LevelOf(average, limits.MemoryLoad) is { } level)
            result.Add(level, Strings.Section_Memory, string.Format(Strings.Alert_MemoryFormat, Format.Percent(average), Format.Percent(limits.MemoryLoad.Warning)));
    }

    private static void Disk(Result result, DiskStatus disk, IReadOnlyList<SensorSnapshot> sensors, AlertThresholds limits, AccessState access)
    {
        SensorSnapshot? Find(SensorRole role) => sensors.FirstOrDefault(s => s.Info.Role == role);

        switch (disk.Health)
        {
            case DiskHealth.Unhealthy:
                result.Add(AlertLevel.Critical, disk.Name, Strings.Alert_DiskUnhealthy);
                break;
            case DiskHealth.Warning:
                result.Add(AlertLevel.Warning, disk.Name, Strings.Alert_DiskWarning);
                break;
            case DiskHealth.Unknown:
                result.Skip(string.Format(Strings.SubjectFormat, disk.Name, Strings.HealthPerWindows), Strings.Reason_NotReported);
                break;
        }

        var reason = access switch
        {
            { SafeMode: true } => Strings.Reason_SafeMode,
            { Elevated: false } => Strings.Reason_NeedsAdministrator,
            _ => Strings.Reason_NotReported,
        };

        Limits? temperature = disk.Type switch
        {
            DiskType.Nvme => limits.NvmeTemperature,
            DiskType.Ssd => limits.SsdTemperature,
            DiskType.Hdd => limits.HddTemperature,
            _ => null,
        };
        if (temperature is null)
            result.Skip(string.Format(Strings.SubjectFormat, disk.Name, Strings.Kind_Temperature), Strings.Reason_UnknownDiskType);
        else
            Temperature(result, disk.Name, Find(SensorRole.MainTemperature), temperature, reason);

        if (disk.Type is DiskType.Nvme or DiskType.Ssd)
        {
            if (Find(SensorRole.LifeRemaining)?.Current is not { } life)
                result.Skip(string.Format(Strings.SubjectFormat, disk.Name, Strings.Wear), reason);
            else if (LevelOf(100 - life, limits.SsdWear) is { } level)
                result.Add(level, disk.Name, string.Format(Strings.Alert_WearFormat, Format.Percent(100 - life)));
        }
        else if (disk.Type == DiskType.Hdd)
        {
            var reallocated = Find(SensorRole.ReallocatedSectors)?.Current;
            var pending = Find(SensorRole.PendingSectors)?.Current;
            if (reallocated is null && pending is null)
                result.Skip(string.Format(Strings.SubjectFormat, disk.Name, Strings.Sectors), reason);
            if (reallocated > 0)
                result.Add(AlertLevel.Warning, disk.Name, string.Format(Strings.Alert_ReallocatedFormat, reallocated));
            if (pending > 0)
                result.Add(AlertLevel.Warning, disk.Name, string.Format(Strings.Alert_PendingFormat, pending));
        }
    }

    private static void SystemVolume(Result result, VolumeStatus? volume, AlertThresholds limits)
    {
        if (volume is not { TotalBytes: > 0 })
        {
            result.Skip(Strings.SystemVolume, Strings.Reason_WindowsDidNotAnswer);
            return;
        }

        var free = 100 * volume.FreeBytes / volume.TotalBytes;
        AlertLevel? level = free < limits.SystemFreeSpace.Critical ? AlertLevel.Critical
            : free < limits.SystemFreeSpace.Warning ? AlertLevel.Warning
            : null;
        if (level is { } found)
        {
            result.Add(found, string.Format(Strings.VolumeNameFormat, volume.Name), string.Format(
                Strings.Alert_FreeSpaceFormat, Format.Sensor(SensorKind.Data, volume.FreeBytes), Format.Percent(free)));
        }
    }

    private static void Temperature(Result result, string subject, SensorSnapshot? sensor, Limits limits, string missingReason)
    {
        if (sensor?.Sustained is not { } peak)
        {
            result.Skip(string.Format(Strings.SubjectFormat, subject, Strings.Kind_Temperature),
                sensor is null ? missingReason : Strings.Reason_FewReadings);
            return;
        }

        if (LevelOf(peak, limits) is not { } level)
            return;

        var limit = level == AlertLevel.Critical ? limits.Critical!.Value : limits.Warning;
        var now = sensor.Current is { } current ? Format.Sensor(SensorKind.Temperature, current) : Strings.NotAvailable;
        result.Add(level, subject, string.Format(Strings.Alert_TemperatureFormat,
            Format.Sensor(SensorKind.Temperature, peak), Format.Sensor(SensorKind.Temperature, limit), now));
    }

    private static AlertLevel? LevelOf(double value, Limits limits) =>
        value >= limits.Critical ? AlertLevel.Critical : value >= limits.Warning ? AlertLevel.Warning : null;

    private sealed class Result
    {
        public List<Alert> Alerts { get; } = [];

        public List<NotEvaluated> Skipped { get; } = [];

        public void Add(AlertLevel level, string subject, string message) => Alerts.Add(new Alert(level, subject, message));

        public void Skip(string subject, string reason) => Skipped.Add(new NotEvaluated(subject, reason));
    }
}
