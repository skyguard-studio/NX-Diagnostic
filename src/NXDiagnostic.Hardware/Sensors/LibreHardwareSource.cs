using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;

namespace NXDiagnostic.Hardware.Sensors;

/// <summary>
/// Reads LibreHardwareMonitor. Only reads: its fan and voltage control members must never be used here.
/// </summary>
public sealed class LibreHardwareSource : ISensorSource
{
    private static readonly TimeSpan DiskHealthInterval = TimeSpan.FromSeconds(60);

    private Computer? _computer;

    public IReadOnlyList<ISensorDevice> Open()
    {
        // Network is left out: it lists dozens of virtual filters. USB controllers too: opening them can disturb their own software.
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsStorageEnabled = true,
            IsBatteryEnabled = true,
        };
        _computer.Open();
        return [.. _computer.Hardware.Select(h => new Device(h))];
    }

    public void Dispose() => _computer?.Close();

    private sealed class Device(IHardware hardware) : ISensorDevice
    {
        private readonly HardwareKind _kind = LibreSensorMap.Kind(hardware.HardwareType);
        private readonly Dictionary<ISensor, (SensorInfo Info, double Factor)?> _known = [];
        private readonly Dictionary<byte, SensorInfo> _sectors = [];

        public string Id { get; } = hardware.Identifier.ToString();

        public TimeSpan MinimumInterval => _kind == HardwareKind.Disk ? DiskHealthInterval : TimeSpan.Zero;

        public IReadOnlyList<SensorReading> Read()
        {
            var readings = new List<SensorReading>();
            Read(hardware, readings);
            return readings;
        }

        private void Read(IHardware part, List<SensorReading> readings)
        {
            part.Update();
            foreach (var sensor in part.Sensors)
            {
                if (!_known.TryGetValue(sensor, out var known))
                {
                    // The library keeps its own day of history by default; ours is enough.
                    sensor.ValuesTimeWindow = TimeSpan.Zero;
                    _known[sensor] = known = Describe(sensor, part);
                }

                if (known is var (info, factor))
                    readings.Add(new SensorReading(info, sensor.Value * factor));
            }

            if (part is StorageDevice { Storage: { IsNVMe: false, IsSSD: false } } disk)
                ReadSectors(disk, readings);

            foreach (var child in part.SubHardware)
                Read(child, readings);
        }

        /// <summary>Only for mechanical drives: on SSDs these attributes mean something different for each manufacturer.</summary>
        private void ReadSectors(StorageDevice disk, List<SensorReading> readings)
        {
            foreach (var attribute in disk.Storage.Smart.SmartAttributes)
            {
                var id = attribute.Info.ID;
                (string Name, SensorRole Role)? sector = id switch
                {
                    0x05 => (Strings.Sensor_Reallocated, SensorRole.ReallocatedSectors),
                    0xC5 => (Strings.Sensor_Pending, SensorRole.PendingSectors),
                    _ => null,
                };
                if (sector is not var (name, role))
                    continue;

                if (!_sectors.TryGetValue(id, out var info))
                    _sectors[id] = info = new SensorInfo($"{Id}/smart/{id}", Id, hardware.Name.Trim(), _kind, SensorKind.Other, name, role);
                // Some drives keep other counters in the upper bytes.
                readings.Add(new SensorReading(info, attribute.Attribute.RawValueULong & 0xFFFF));
            }
        }

        private (SensorInfo, double)? Describe(ISensor sensor, IHardware part)
        {
            var (kind, factor) = LibreSensorMap.Unit(sensor.SensorType);

            // Disk activity comes from DiskActivitySource, which works without administrator rights and at full pace.
            if (_kind == HardwareKind.Disk && (kind == SensorKind.Throughput || sensor.Name.EndsWith("Activity", StringComparison.Ordinal)))
                return null;

            var name = LibreSensorMap.Name(_kind, kind, sensor.Name);
            // Boards with two monitoring chips number the sensors of each one from 1.
            if (_kind == HardwareKind.Motherboard && hardware.SubHardware.Length > 1 && part != hardware)
                name = $"{name} · {part.Name.Trim()}";
            var deviceName = hardware.Name switch
            {
                "Virtual Memory" => Strings.VirtualMemory,
                "Total Memory" => Strings.Section_Memory,
                _ => hardware.Name.Trim(),
            };
            var role = hardware.Name == "Virtual Memory" ? SensorRole.None : LibreSensorMap.Role(_kind, kind, sensor.Name);
            return (new SensorInfo(sensor.Identifier.ToString(), Id, deviceName, _kind, kind, name, role), factor);
        }
    }
}
