using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Hardware.Native;
using NXDiagnostic.Hardware.Providers;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware;

public static class InventoryProviders
{
    public static IReadOnlyList<IInventoryProvider> CreateDefault(Action<string, Exception>? warn = null) =>
        Create(new SystemAccess(new WmiReader(), new RegistryReader(), new TpmReader(), warn));

    public static IReadOnlyList<IInventoryProvider> Create(SystemAccess system) =>
    [
        new SystemProvider(system),
        new CpuProvider(system),
        new MotherboardProvider(system),
        new MemoryProvider(system),
        new GpuProvider(system),
        new MonitorProvider(system),
        new DiskProvider(system),
        new NetworkProvider(system),
        new BatteryProvider(system),
        new WindowsProvider(system),
    ];
}
