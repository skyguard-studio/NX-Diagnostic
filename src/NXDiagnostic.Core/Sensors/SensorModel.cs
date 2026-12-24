namespace NXDiagnostic.Core.Sensors;

public enum HardwareKind { Cpu, Gpu, Memory, Motherboard, Disk, Network, Battery, Other }

/// <summary>Units: °C, %, MHz, V, A, W, RPM, bytes and bytes per second.</summary>
public enum SensorKind { Temperature, Load, Clock, Voltage, Current, Power, Fan, Control, Data, Throughput, Level, Energy, Other }

/// <summary>Marks the few sensors the summary needs, whatever the manufacturer calls them.</summary>
public enum SensorRole
{
    None, TotalLoad, MainTemperature, MemoryUsed, MemoryAvailable, Download, Upload, DiskRead, DiskWrite,
    LifeRemaining, ReallocatedSectors, PendingSectors, PowerOnHours, DataWritten,
}

public sealed record SensorInfo(
    string Id, string DeviceId, string DeviceName, HardwareKind Hardware, SensorKind Kind, string Name, SensorRole Role = SensorRole.None);

public readonly record struct SensorReading(SensorInfo Info, double? Value);

/// <param name="Current">Null when the last reading was not valid.</param>
/// <param name="Sustained">Highest value that lasted, see <see cref="SustainedValue"/>. Null without enough readings.</param>
public sealed record SensorSnapshot(
    SensorInfo Info, double? Current, double Min, double Max, double Average, long Count, double? Sustained = null);
