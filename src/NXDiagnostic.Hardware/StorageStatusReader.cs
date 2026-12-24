using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware;

/// <summary>State of the drives according to Windows. Needs no administrator rights.</summary>
public static class StorageStatusReader
{
    // Values from the MSFT_PhysicalDisk documentation.
    private const uint Usb = 7, SdCard = 12, Mmc = 13, Nvme = 17;
    private const uint Hdd = 3, Ssd = 4;

    public static StorageStatus Read() => Read(new WmiReader(), SystemVolume());

    public static StorageStatus Read(IWmiReader wmi, VolumeStatus? systemVolume)
    {
        var disks = new List<DiskStatus>();
        foreach (var row in wmi.Query(WmiScope.Storage, "MSFT_PhysicalDisk", "DeviceId", "FriendlyName", "MediaType", "BusType", "HealthStatus"))
        {
            var bus = row.UInt32("BusType");
            var type = (row.UInt32("MediaType"), bus) switch
            {
                (_, Nvme) => DiskType.Nvme,
                (Ssd, _) => DiskType.Ssd,
                (Hdd, _) => DiskType.Hdd,
                _ => DiskType.Unknown,
            };

            // USB sticks and memory cards report neither their type nor their health.
            if (row.UInt32("DeviceId") is not { } number || (type == DiskType.Unknown && bus is Usb or SdCard or Mmc))
                continue;

            disks.Add(new DiskStatus(number, row.Text("FriendlyName") ?? string.Format(Strings.DiskFormat, number), type, row.UInt32("HealthStatus") switch
            {
                0 => DiskHealth.Healthy,
                1 => DiskHealth.Warning,
                2 => DiskHealth.Unhealthy,
                _ => DiskHealth.Unknown,
            }));
        }

        return new StorageStatus([.. disks.OrderBy(d => d.Number)], systemVolume);
    }

    private static VolumeStatus? SystemVolume()
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            return new VolumeStatus(drive.Name.TrimEnd('\\'), drive.TotalFreeSpace, drive.TotalSize);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
