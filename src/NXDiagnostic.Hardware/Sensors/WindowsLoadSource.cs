using System.ComponentModel;
using System.Runtime.InteropServices;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Hardware.Sensors;

/// <summary>Processor and memory load straight from Windows, for safe mode.</summary>
public sealed class WindowsLoadSource : ISensorSource
{
    public IReadOnlyList<ISensorDevice> Open() => [new Processor(), new Memory()];

    public void Dispose()
    {
    }

    private sealed class Processor : ISensorDevice
    {
        private static readonly SensorInfo Load =
            new("/windows/cpu/load", "/windows/cpu", Strings.Section_Cpu, HardwareKind.Cpu, SensorKind.Load, Strings.Sensor_Total, SensorRole.TotalLoad);

        private (long Idle, long Total)? _previous;

        public string Id => Load.DeviceId;

        public TimeSpan MinimumInterval => TimeSpan.Zero;

        public IReadOnlyList<SensorReading> Read()
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user))
                throw new Win32Exception();

            // Kernel time already includes idle time.
            var total = kernel + user;
            double? load = _previous is { } p && total > p.Total ? 100 - 100.0 * (idle - p.Idle) / (total - p.Total) : null;
            _previous = (idle, total);
            return [new SensorReading(Load, load)];
        }
    }

    private sealed class Memory : ISensorDevice
    {
        private const string Device = "/windows/ram";

        private static readonly SensorInfo Load =
            new($"{Device}/load", Device, Strings.Section_Memory, HardwareKind.Memory, SensorKind.Load, Strings.Sensor_Usage, SensorRole.TotalLoad);

        private static readonly SensorInfo Used =
            new($"{Device}/used", Device, Strings.Section_Memory, HardwareKind.Memory, SensorKind.Data, Strings.Sensor_MemoryInUse, SensorRole.MemoryUsed);

        private static readonly SensorInfo Available =
            new($"{Device}/available", Device, Strings.Section_Memory, HardwareKind.Memory, SensorKind.Data, Strings.Sensor_MemoryAvailable, SensorRole.MemoryAvailable);

        public string Id => Device;

        public TimeSpan MinimumInterval => TimeSpan.Zero;

        public IReadOnlyList<SensorReading> Read()
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (!GlobalMemoryStatusEx(ref status))
                throw new Win32Exception();

            double used = status.TotalPhysical - status.AvailablePhysical;
            return
            [
                new SensorReading(Load, 100 * used / status.TotalPhysical),
                new SensorReading(Used, used),
                new SensorReading(Available, status.AvailablePhysical),
            ];
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint Load;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
