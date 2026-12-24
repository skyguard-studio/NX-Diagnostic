using System.Globalization;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class MonitorProvider(SystemAccess system) : IInventoryProvider
{
    public SectionKind Kind => SectionKind.Monitors;

    public InventorySection Collect()
    {
        var monitors = system.Wmi.Query(WmiScope.Wmi, "WmiMonitorID", "InstanceName", "ManufacturerName", "UserFriendlyName",
            "SerialNumberID", "YearOfManufacture");
        var sizes = system.Optional(WmiScope.Wmi, "WmiMonitorBasicDisplayParams", "InstanceName", "MaxHorizontalImageSize", "MaxVerticalImageSize");

        return Section.From(Kind,
        [
            .. monitors.Select(m => new InventoryGroup(m.CharArray("UserFriendlyName") ?? Strings.UnknownMonitor,
            [
                new(Strings.ManufacturerCode, m.CharArray("ManufacturerName")),
                new(Strings.ManufactureYear, m.UInt32("YearOfManufacture") is { } year and > 1990 ? year.ToString() : null),
                new(Strings.ApproximateSize, Diagonal(sizes.FirstOrDefault(s => s.Text("InstanceName") == m.Text("InstanceName")))),
                Section.Serial(m.CharArray("SerialNumberID")),
            ])),
        ]);
    }

    private static string? Diagonal(WmiRow? size)
    {
        if (size?.UInt32("MaxHorizontalImageSize") is not (> 0 and var width) || size.UInt32("MaxVerticalImageSize") is not (> 0 and var height))
            return null;

        var inches = Math.Sqrt((double)width * width + (double)height * height) / 2.54;
        return inches.ToString("0.#", CultureInfo.GetCultureInfo("es-AR")) + "″";
    }
}
