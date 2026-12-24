using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class SystemProvider(SystemAccess system) : IInventoryProvider
{
    public SectionKind Kind => SectionKind.System;

    public InventorySection Collect()
    {
        var computer = system.Wmi.Query(WmiScope.Cim, "Win32_ComputerSystem", "Manufacturer", "Model", "SystemFamily", "Name").FirstOrDefault();
        var chassis = system.Optional(WmiScope.Cim, "Win32_SystemEnclosure", "ChassisTypes").FirstOrDefault();
        var bios = system.Optional(WmiScope.Cim, "Win32_BIOS", "SerialNumber").FirstOrDefault();

        return Section.From(Kind, computer is null ? [] :
        [
            new InventoryGroup(null,
            [
                new(Strings.Manufacturer, computer.Text("Manufacturer")),
                new(Strings.Model, computer.Text("Model")),
                new(Strings.Family, computer.Text("SystemFamily")),
                new(Strings.ChassisType, chassis?.Numbers("ChassisTypes").Select(ChassisName).FirstOrDefault(n => n is not null)),
                new(Strings.ComputerName, computer.Text("Name"), IsSensitive: true),
                Section.Serial(bios?.Text("SerialNumber")),
            ]),
        ]);
    }

    // SMBIOS specification, "System Enclosure or Chassis Types".
    private static string? ChassisName(ulong type) => type switch
    {
        3 or 4 or 5 or 6 or 7 or 15 or 16 => Strings.Chassis_Desktop,
        8 or 9 or 10 or 14 => Strings.Chassis_Laptop,
        13 => Strings.Chassis_AllInOne,
        11 or 30 or 31 or 32 => Strings.Chassis_Tablet,
        34 or 35 or 36 => Strings.Chassis_Mini,
        17 or 23 or 28 => Strings.Chassis_Server,
        _ => null,
    };
}
