using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class NetworkProvider(SystemAccess system) : IInventoryProvider
{
    public SectionKind Kind => SectionKind.Network;

    public InventorySection Collect()
    {
        var adapters = system.Wmi.Query(WmiScope.StandardCim, "MSFT_NetAdapter", "InterfaceDescription", "InterfaceIndex", "HardwareInterface",
            "PermanentAddress", "MediaConnectState", "ReceiveLinkSpeed", "DriverVersionString");
        var addresses = system.Optional(WmiScope.Cim, "Win32_NetworkAdapterConfiguration", "InterfaceIndex", "IPAddress");

        return Section.From(Kind,
        [
            .. adapters.Where(a => a.Bool("HardwareInterface") == true).Select(a =>
            {
                var connected = a.UInt32("MediaConnectState");
                var index = a.UInt32("InterfaceIndex");
                var ips = index is null ? [] : addresses.Where(c => c.UInt32("InterfaceIndex") == index).SelectMany(c => c.Texts("IPAddress")).ToList();

                return new InventoryGroup(a.Text("InterfaceDescription"),
                [
                    new(Strings.Status, connected switch { 1 => Strings.Connected, 2 => Strings.Disconnected, _ => null }),
                    new(Strings.LinkSpeed, connected == 1 ? Format.BitsPerSecond(a.UInt64("ReceiveLinkSpeed")) : null),
                    new(Strings.IpAddresses, ips.Count > 0 ? string.Join(", ", ips) : null, IsSensitive: true),
                    new(Strings.MacAddress, Mac(a.Text("PermanentAddress")), IsSensitive: true),
                    new(Strings.DriverVersion, a.Text("DriverVersionString")),
                ]);
            }),
        ]);
    }

    private static string? Mac(string? raw) =>
        raw is { Length: 12 } ? string.Join(':', raw.Chunk(2).Select(pair => new string(pair))) : raw;
}
