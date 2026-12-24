using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware.Native;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Providers;

internal sealed class WindowsProvider(SystemAccess system) : IInventoryProvider
{
    private const string VersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    public SectionKind Kind => SectionKind.Windows;

    public InventorySection Collect()
    {
        var os = system.Wmi.Query(WmiScope.Cim, "Win32_OperatingSystem", "Caption", "OSArchitecture", "InstallDate", "LastBootUpTime").FirstOrDefault();
        var build = system.Registry.LocalMachine(VersionKey, "CurrentBuild") as string;
        var revision = system.Registry.LocalMachine(VersionKey, "UBR") as int?;
        var secureBoot = system.Registry.LocalMachine(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled") as int?;

        return Section.From(Kind,
        [
            new InventoryGroup(null,
            [
                new(Strings.Edition, os?.Text("Caption")),
                new(Strings.Version, system.Registry.LocalMachine(VersionKey, "DisplayVersion") as string),
                new(Strings.Build, build is not null && revision is not null ? $"{build}.{revision}" : build),
                new(Strings.Architecture, os?.Text("OSArchitecture")),
                new(Strings.InstallDate, Format.Date(os?.DateUtc("InstallDate")?.ToLocalTime())),
                new(Strings.LastBoot, Format.DateAndTime(os?.DateUtc("LastBootUpTime")?.ToLocalTime())),
                new(Strings.SecureBoot, Format.YesNo(secureBoot is { } enabled ? enabled == 1 : null)),
                new(Strings.Tpm, system.Tpm.GetStatus() switch
                {
                    TpmStatus.Version20 => "2.0",
                    TpmStatus.Version12 => "1.2",
                    TpmStatus.NotFound => Strings.TpmNotFound,
                    _ => null,
                }),
            ]),
        ]);
    }
}
