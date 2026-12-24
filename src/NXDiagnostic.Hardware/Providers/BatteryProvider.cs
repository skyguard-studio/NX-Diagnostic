using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class BatteryProvider(SystemAccess system) : IInventoryProvider
{
    public SectionKind Kind => SectionKind.Battery;

    public InventorySection Collect()
    {
        var batteries = system.Wmi.Query(WmiScope.Cim, "Win32_Battery", "Name", "EstimatedChargeRemaining");
        if (batteries.Count == 0)
            return Section.From(Kind, [], Strings.NoBattery);

        // The capacity classes do not share a key with Win32_Battery, so only pair them when there is no doubt.
        uint? design = null, full = null;
        if (batteries.Count == 1)
        {
            design = Single("BatteryStaticData", "DesignedCapacity");
            full = Single("BatteryFullChargedCapacity", "FullChargedCapacity");
        }

        return Section.From(Kind,
        [
            .. batteries.Select(b => new InventoryGroup(b.Text("Name"),
            [
                new(Strings.Charge, Format.Percent(b.UInt32("EstimatedChargeRemaining"))),
                new(Strings.DesignCapacity, WattHours(design)),
                new(Strings.FullChargeCapacity, WattHours(full)),
                new(Strings.RemainingCapacity, design is > 0 && full is > 0 ? Format.Percent(100.0 * full / design) : null),
            ])),
        ]);
    }

    private uint? Single(string className, string property) =>
        system.Optional(WmiScope.Wmi, className, property) is [var row] ? row.UInt32(property) : null;

    private static string? WattHours(uint? milliwattHours) =>
        milliwattHours is > 0 and var value ? $"{Math.Round(value / 1000.0)} Wh" : null;
}
