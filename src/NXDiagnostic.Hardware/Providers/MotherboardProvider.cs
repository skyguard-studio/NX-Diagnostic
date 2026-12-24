using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class MotherboardProvider(SystemAccess system) : IInventoryProvider
{
    public SectionKind Kind => SectionKind.Motherboard;

    public InventorySection Collect()
    {
        var boards = system.Wmi.Query(WmiScope.Cim, "Win32_BaseBoard", "Manufacturer", "Product", "Version", "SerialNumber");
        var bios = system.Optional(WmiScope.Cim, "Win32_BIOS", "Manufacturer", "SMBIOSBIOSVersion", "ReleaseDate");

        return Section.From(Kind,
        [
            .. boards.Select(b => new InventoryGroup(Strings.Motherboard,
            [
                new(Strings.Manufacturer, b.Text("Manufacturer")),
                new(Strings.Model, b.Text("Product")),
                new(Strings.Version, b.Text("Version")),
                Section.Serial(b.Text("SerialNumber")),
            ])),
            .. bios.Select(b => new InventoryGroup("BIOS",
            [
                new(Strings.Manufacturer, b.Text("Manufacturer")),
                new(Strings.Version, b.Text("SMBIOSBIOSVersion")),
                new(Strings.Date, Format.Date(b.DateUtc("ReleaseDate"))),
            ])),
        ]);
    }
}
