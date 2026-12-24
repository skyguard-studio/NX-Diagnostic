using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class CpuProvider(SystemAccess system) : IInventoryProvider
{
    public SectionKind Kind => SectionKind.Cpu;

    public InventorySection Collect()
    {
        var processors = system.Wmi.Query(WmiScope.Cim, "Win32_Processor", "Name", "NumberOfCores", "NumberOfLogicalProcessors",
            "MaxClockSpeed", "L2CacheSize", "L3CacheSize", "SocketDesignation", "VirtualizationFirmwareEnabled");

        // With a hypervisor running, Windows reports the firmware flag as false even though it is on.
        var hypervisor = system.Optional(WmiScope.Cim, "Win32_ComputerSystem", "HypervisorPresent")
            .FirstOrDefault()?.Bool("HypervisorPresent") == true;

        return Section.From(Kind,
        [
            .. processors.Select(cpu => new InventoryGroup(cpu.Text("Name"),
            [
                new(Strings.Cores, cpu.UInt32("NumberOfCores")?.ToString()),
                new(Strings.Threads, cpu.UInt32("NumberOfLogicalProcessors")?.ToString()),
                new(Strings.BaseClock, Format.Megahertz(cpu.UInt32("MaxClockSpeed"))),
                new(Strings.CacheL2, Format.Bytes(cpu.UInt32("L2CacheSize") * 1024UL)),
                new(Strings.CacheL3, Format.Bytes(cpu.UInt32("L3CacheSize") * 1024UL)),
                new(Strings.Socket, cpu.Text("SocketDesignation")),
                new(Strings.Virtualization, Format.YesNo(hypervisor ? true : cpu.Bool("VirtualizationFirmwareEnabled"))),
            ])),
        ]);
    }
}
