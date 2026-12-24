using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class MemoryProvider(SystemAccess system) : IInventoryProvider
{
    public SectionKind Kind => SectionKind.Memory;

    public InventorySection Collect()
    {
        var modules = system.Wmi.Query(WmiScope.Cim, "Win32_PhysicalMemory", "DeviceLocator", "BankLabel", "Capacity",
            "SMBIOSMemoryType", "FormFactor", "Speed", "ConfiguredClockSpeed", "Manufacturer", "PartNumber", "SerialNumber");
        if (modules.Count == 0)
            return Section.From(Kind, []);

        var arrays = system.Optional(WmiScope.Cim, "Win32_PhysicalMemoryArray", "MemoryDevices", "MaxCapacityEx");
        var slots = arrays.Sum(a => a.UInt32("MemoryDevices") ?? 0);
        var maxKilobytes = arrays.Aggregate(0UL, (sum, a) => sum + (a.UInt64("MaxCapacityEx") ?? 0));
        var installed = modules.Aggregate(0UL, (sum, m) => sum + (m.UInt64("Capacity") ?? 0));

        return Section.From(Kind,
        [
            new InventoryGroup(null,
            [
                new(Strings.TotalInstalled, Format.Bytes(installed)),
                new(Strings.SlotsUsed, slots >= modules.Count ? string.Format(Strings.SlotsUsedFormat, modules.Count, slots) : null),
                new(Strings.MaxCapacity, Format.Bytes(maxKilobytes * 1024)),
            ]),
            .. modules.Select((m, index) => new InventoryGroup(Title(m, index),
            [
                new(Strings.Capacity, Format.Bytes(m.UInt64("Capacity"))),
                new(Strings.Type, TypeName(m.UInt32("SMBIOSMemoryType"))),
                new(Strings.Format, FormFactorName(m.UInt32("FormFactor"))),
                new(Strings.CurrentSpeed, Transfers(m.UInt32("ConfiguredClockSpeed"))),
                new(Strings.RatedSpeed, Transfers(m.UInt32("Speed"))),
                new(Strings.Manufacturer, m.Text("Manufacturer")),
                new(Strings.PartNumber, m.Text("PartNumber")),
                Section.Serial(m.Text("SerialNumber")),
            ])),
        ]);
    }

    private static string Title(WmiRow module, int index)
    {
        string?[] parts = [module.Text("DeviceLocator"), module.Text("BankLabel")];
        var name = string.Join(" · ", parts.OfType<string>());
        return string.Format(Strings.ModuleFormat, name.Length > 0 ? name : index + 1);
    }

    private static string? Transfers(uint? speed) => speed is > 0 ? $"{speed} MT/s" : null;

    // SMBIOS specification, "Memory Device: Type".
    private static string? TypeName(uint? type) => type switch
    {
        20 => "DDR",
        21 or 22 => "DDR2",
        24 => "DDR3",
        26 => "DDR4",
        27 => "LPDDR",
        28 => "LPDDR2",
        29 => "LPDDR3",
        30 => "LPDDR4",
        34 => "DDR5",
        35 => "LPDDR5",
        _ => null,
    };

    // CIM_Chip.FormFactor.
    private static string? FormFactorName(uint? form) => form switch { 8 => "DIMM", 12 => "SODIMM", _ => null };
}
