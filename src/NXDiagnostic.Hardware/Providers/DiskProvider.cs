using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class DiskProvider(SystemAccess system) : IInventoryProvider
{
    private const uint LocalDisk = 3;

    public SectionKind Kind => SectionKind.Disks;

    public InventorySection Collect()
    {
        var disks = system.Wmi.Query(WmiScope.Storage, "MSFT_PhysicalDisk", "FriendlyName", "MediaType", "BusType", "Size",
            "HealthStatus", "FirmwareVersion", "SerialNumber");
        var volumes = system.Optional(WmiScope.Cim, "Win32_LogicalDisk", "DeviceID", "DriveType", "FileSystem", "Size", "FreeSpace")
            .Where(v => v.UInt32("DriveType") == LocalDisk).ToList();

        var groups = disks.Select(d => new InventoryGroup(d.Text("FriendlyName"),
        [
            new(Strings.Type, MediaName(d.UInt32("MediaType"))),
            new(Strings.Connection, BusName(d.UInt32("BusType"))),
            new(Strings.Capacity, Format.DecimalBytes(d.UInt64("Size"))),
            new(Strings.HealthPerWindows, HealthName(d.UInt32("HealthStatus"))),
            new(Strings.Firmware, d.Text("FirmwareVersion")),
            Section.Serial(d.Text("SerialNumber")),
        ])).ToList();

        if (volumes.Count > 0)
            groups.Add(new InventoryGroup(Strings.Volumes, [.. volumes.Select(v => new InventoryItem(v.Text("DeviceID") ?? "?", Usage(v)))]));

        return Section.From(Kind, groups);
    }

    private static string? Usage(WmiRow volume) =>
        Format.Bytes(volume.UInt64("Size")) is { } size
            ? string.Format(Strings.VolumeFormat, Format.Bytes(volume.UInt64("FreeSpace")) ?? "0 B", size, volume.Text("FileSystem") ?? "?")
            : null;

    // The three tables below come from the MSFT_PhysicalDisk documentation.
    private static string? MediaName(uint? type) => type switch { 3 => Strings.DiskHdd, 4 => Strings.DiskSsd, _ => null };

    private static string? BusName(uint? bus) => bus switch
    {
        1 => "SCSI",
        3 => "ATA",
        7 => "USB",
        8 => "RAID",
        9 => "iSCSI",
        10 => "SAS",
        11 => "SATA",
        12 => "SD",
        13 => "MMC",
        17 => "NVMe",
        _ => null,
    };

    private static string? HealthName(uint? health) => health switch
    {
        0 => Strings.HealthHealthy,
        1 => Strings.HealthWarning,
        2 => Strings.HealthUnhealthy,
        _ => null,
    };
}
