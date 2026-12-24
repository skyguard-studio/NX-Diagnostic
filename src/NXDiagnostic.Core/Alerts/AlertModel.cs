using NXDiagnostic.Core.Access;

namespace NXDiagnostic.Core.Alerts;

public enum AlertLevel { Warning, Critical }

public enum DiskType { Unknown, Nvme, Ssd, Hdd }

/// <summary>What Windows says about a drive.</summary>
public enum DiskHealth { Unknown, Healthy, Warning, Unhealthy }

public sealed record DiskStatus(uint Number, string Name, DiskType Type, DiskHealth Health);

public sealed record VolumeStatus(string Name, double FreeBytes, double TotalBytes);

public sealed record StorageStatus(IReadOnlyList<DiskStatus> Disks, VolumeStatus? SystemVolume);

/// <summary>Explains why a sensor may be missing.</summary>
public sealed record AccessState(bool SafeMode, bool Elevated, DriverStatus Driver);

public sealed record Limits(double Warning, double? Critical = null);

/// <summary>General values: each model has its own limits.</summary>
public sealed record AlertThresholds
{
    public Limits CpuTemperature { get; init; } = new(85, 95);

    public Limits GpuTemperature { get; init; } = new(85, 95);

    public Limits NvmeTemperature { get; init; } = new(70, 80);

    public Limits SsdTemperature { get; init; } = new(60, 70);

    public Limits HddTemperature { get; init; } = new(50, 60);

    /// <summary>Percentage of the drive's rated life already used.</summary>
    public Limits SsdWear { get; init; } = new(80, 100);

    /// <summary>Five-minute average.</summary>
    public Limits MemoryLoad { get; init; } = new(90);

    /// <summary>The only ones where lower is worse.</summary>
    public Limits SystemFreeSpace { get; init; } = new(10, 5);
}

public sealed record Alert(AlertLevel Level, string Subject, string Message);

public sealed record NotEvaluated(string Subject, string Reason);

public sealed record Assessment(IReadOnlyList<Alert> Alerts, IReadOnlyList<NotEvaluated> NotEvaluated)
{
    /// <summary>Null means no alerts, which is not the same as a PC in good condition.</summary>
    public AlertLevel? Worst => Alerts.Count > 0 ? Alerts.Max(a => a.Level) : null;
}
