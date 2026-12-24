using System.ComponentModel;
using System.Runtime.InteropServices;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Hardware.Wmi;
using Microsoft.Win32.SafeHandles;

namespace NXDiagnostic.Hardware.Sensors;

/// <summary>Activity and speed of each physical disk, from Windows' own counters. Needs no administrator rights.</summary>
public sealed class DiskActivitySource(IWmiReader wmi) : ISensorSource
{
    public IReadOnlyList<ISensorDevice> Open() =>
    [
        .. wmi.Query(WmiScope.Storage, "MSFT_PhysicalDisk", "DeviceId", "FriendlyName")
            .Select(row => (Number: row.UInt32("DeviceId"), Model: row.Text("FriendlyName")))
            .Where(d => d.Number is not null)
            .OrderBy(d => d.Number)
            .Select(d => new Device(d.Number!.Value, d.Model)),
    ];

    public void Dispose()
    {
    }

    private sealed class Device : ISensorDevice
    {
        private readonly string _path;
        private readonly SensorInfo _activity, _read, _write;
        private readonly RateCounter _readRate = new(), _writeRate = new();
        private DiskPerformance? _previous;

        public Device(uint number, string? model)
        {
            _path = $@"\\.\PhysicalDrive{number}";
            Id = $"/disk/{number}";
            var name = model is null ? string.Format(Strings.DiskFormat, number) : string.Format(Strings.DiskWithModelFormat, model, number);
            _activity = new SensorInfo($"{Id}/activity", Id, name, HardwareKind.Disk, SensorKind.Load, Strings.Sensor_Activity, SensorRole.TotalLoad);
            _read = new SensorInfo($"{Id}/read", Id, name, HardwareKind.Disk, SensorKind.Throughput, Strings.Sensor_Read, SensorRole.DiskRead);
            _write = new SensorInfo($"{Id}/write", Id, name, HardwareKind.Disk, SensorKind.Throughput, Strings.Sensor_Write, SensorRole.DiskWrite);
        }

        public string Id { get; }

        public TimeSpan MinimumInterval => TimeSpan.Zero;

        public IReadOnlyList<SensorReading> Read()
        {
            var now = Query();
            var seconds = now.QueryTime / 1e7;
            double? activity = null;
            if (_previous is { } before && now.QueryTime > before.QueryTime && now.IdleTime >= before.IdleTime)
                activity = Math.Clamp(100 - 100.0 * (now.IdleTime - before.IdleTime) / (now.QueryTime - before.QueryTime), 0, 100);
            _previous = now;

            return
            [
                new SensorReading(_activity, activity),
                new SensorReading(_read, _readRate.Next((ulong)now.BytesRead, seconds)),
                new SensorReading(_write, _writeRate.Next((ulong)now.BytesWritten, seconds)),
            ];
        }

        // The disk is opened with no access rights and closed at once, so a USB drive can still be ejected.
        private DiskPerformance Query()
        {
            using var handle = CreateFile(_path, 0, ShareReadWrite, 0, OpenExisting, 0, 0);
            if (handle.IsInvalid ||
                !DeviceIoControl(handle, IoctlDiskPerformance, 0, 0, out var data, (uint)Marshal.SizeOf<DiskPerformance>(), out _, 0))
                throw new Win32Exception();
            return data;
        }
    }

    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const uint IoctlDiskPerformance = 0x70020;

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, nint input, uint inputSize, out DiskPerformance output, uint outputSize, out uint returned, nint overlapped);

    /// <summary>DISK_PERFORMANCE. Times are in units of 100 ns.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DiskPerformance
    {
        public long BytesRead;
        public long BytesWritten;
        public long ReadTime;
        public long WriteTime;
        public long IdleTime;
        public uint ReadCount;
        public uint WriteCount;
        public uint QueueDepth;
        public uint SplitCount;
        public long QueryTime;
        public uint StorageDeviceNumber;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public ushort[] StorageManagerName;
    }
}
