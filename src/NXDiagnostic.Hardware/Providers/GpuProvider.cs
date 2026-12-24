using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class GpuProvider(SystemAccess system) : IInventoryProvider
{
    // AdapterRAM is 32-bit: cards with 4 GB or more all report a value just under 4 GB.
    private const ulong AdapterRamCeiling = 0xFFF0_0000;

    public SectionKind Kind => SectionKind.Gpu;

    public InventorySection Collect()
    {
        var adapters = system.Wmi.Query(WmiScope.Cim, "Win32_VideoController", "Name", "AdapterRAM", "PNPDeviceID", "DriverVersion",
            "DriverDate", "CurrentHorizontalResolution", "CurrentVerticalResolution", "CurrentRefreshRate");

        return Section.From(Kind,
        [
            .. adapters.Select(gpu => new InventoryGroup(gpu.Text("Name"),
            [
                new(Strings.VideoMemory, Format.Bytes(VideoMemory(gpu))),
                new(Strings.DriverVersion, gpu.Text("DriverVersion")),
                new(Strings.DriverDate, Format.Date(gpu.DateUtc("DriverDate"))),
                new(Strings.CurrentMode, Mode(gpu)),
            ])),
        ]);
    }

    private ulong? VideoMemory(WmiRow gpu)
    {
        if (gpu.Text("PNPDeviceID") is { } id &&
            system.Registry.LocalMachine($@"SYSTEM\CurrentControlSet\Enum\{id}", "Driver") is string driver &&
            system.Registry.LocalMachine($@"SYSTEM\CurrentControlSet\Control\Class\{driver}", "HardwareInformation.qwMemorySize") is long and > 0 and var size)
            return (ulong)size;

        return gpu.UInt64("AdapterRAM") is { } ram and < AdapterRamCeiling ? ram : null;
    }

    private static string? Mode(WmiRow gpu)
    {
        if (gpu.UInt32("CurrentHorizontalResolution") is not { } width || gpu.UInt32("CurrentVerticalResolution") is not { } height)
            return null;

        var refresh = gpu.UInt32("CurrentRefreshRate");
        return refresh is > 1 ? $"{width} × {height}, {refresh} Hz" : $"{width} × {height}";
    }
}
