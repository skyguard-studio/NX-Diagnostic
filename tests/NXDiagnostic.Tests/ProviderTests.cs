using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Hardware;
using NXDiagnostic.Hardware.Native;

namespace NXDiagnostic.Tests;

public class ProviderTests
{
    private const string GpuKey = @"{4d36e968-e325-11ce-bfc1-08002be10318}\0000";

    private static FakeSystem Gpu(object adapterRam) => new FakeSystem()
        .With("Win32_VideoController", ("Name", "RX 580"), ("AdapterRAM", adapterRam), ("PNPDeviceID", @"PCI\X"));

    [Fact]
    public void Video_memory_above_4_GB_comes_from_the_registry()
    {
        var section = Gpu(4293918720u)
            .WithRegistry(@"SYSTEM\CurrentControlSet\Enum\PCI\X", "Driver", GpuKey)
            .WithRegistry($@"SYSTEM\CurrentControlSet\Control\Class\{GpuKey}", "HardwareInformation.qwMemorySize", 8589934592L)
            .Read(SectionKind.Gpu);

        Assert.Equal("8 GB", section.Item(Strings.VideoMemory).Value);
    }

    [Fact]
    public void Truncated_video_memory_is_not_reported_as_real()
    {
        Assert.Null(Gpu(4293918720u).Read(SectionKind.Gpu).Item(Strings.VideoMemory).Value);
        Assert.Equal("2 GB", Gpu(2147483648u).Read(SectionKind.Gpu).Item(Strings.VideoMemory).Value);
    }

    [Fact]
    public void Bios_date_is_not_shifted_by_the_time_zone()
    {
        var section = new FakeSystem()
            .With("Win32_BIOS", ("SMBIOSBIOSVersion", "F66i"), ("ReleaseDate", "20250903000000.000000+000"))
            .Read(SectionKind.Motherboard);

        Assert.Equal("03/09/2025", section.Item(Strings.Date).Value);
    }

    [Fact]
    public void Memory_modules_and_slots()
    {
        var system = new FakeSystem().With("Win32_PhysicalMemoryArray", ("MemoryDevices", (ushort)4), ("MaxCapacityEx", 134217728UL));
        foreach (var channel in new[] { "P0 CHANNEL A", "P0 CHANNEL B" })
            system.With("Win32_PhysicalMemory", ("DeviceLocator", "DIMM 1"), ("BankLabel", channel), ("Capacity", 8589934592UL),
                ("SMBIOSMemoryType", 26u), ("FormFactor", (ushort)8), ("ConfiguredClockSpeed", 2400u), ("Speed", 2400u),
                ("Manufacturer", "Unknown"), ("PartNumber", "TEAMGROUP-UD4-3200  "), ("SerialNumber", "ABC123"));

        var section = system.Read(SectionKind.Memory);

        Assert.Equal("16 GB", section.Item(Strings.TotalInstalled).Value);
        Assert.Equal("2 de 4", section.Item(Strings.SlotsUsed).Value);
        Assert.Equal("128 GB", section.Item(Strings.MaxCapacity).Value);
        Assert.Equal(3, section.Groups.Count);
        Assert.Equal("Módulo DIMM 1 · P0 CHANNEL B", section.Groups[2].Title);
        Assert.Equal("DDR4", section.Item(Strings.Type).Value);
        Assert.Equal("2400 MT/s", section.Item(Strings.CurrentSpeed).Value);
        Assert.Equal("TEAMGROUP-UD4-3200", section.Item(Strings.PartNumber).Value);
        Assert.Null(section.Item(Strings.Manufacturer).Value);
    }

    [Fact]
    public void No_battery_is_explained()
    {
        var section = new FakeSystem().Read(SectionKind.Battery);

        Assert.Equal(SectionStatus.Empty, section.Status);
        Assert.Equal(Strings.NoBattery, section.Message);
    }

    [Fact]
    public void Battery_wear_and_broken_capacity_query()
    {
        FakeSystem Laptop() => new FakeSystem().With("Win32_Battery", ("Name", "BAT0"), ("EstimatedChargeRemaining", (ushort)80));

        var full = Laptop()
            .With("BatteryStaticData", ("DesignedCapacity", 50000u))
            .With("BatteryFullChargedCapacity", ("FullChargedCapacity", 40000u))
            .Read(SectionKind.Battery);
        Assert.Equal("80 %", full.Item(Strings.RemainingCapacity).Value);
        Assert.Equal("50 Wh", full.Item(Strings.DesignCapacity).Value);

        var system = Laptop().Broken("BatteryStaticData");
        var partial = system.Read(SectionKind.Battery);
        Assert.Equal("80 %", partial.Item(Strings.Charge).Value);
        Assert.Null(partial.Item(Strings.RemainingCapacity).Value);
        Assert.NotEmpty(system.Warnings);
    }

    [Fact]
    public void Monitor_without_a_name_is_still_listed()
    {
        var section = new FakeSystem()
            .With("WmiMonitorID", ("InstanceName", "M1"), ("ManufacturerName", new ushort[] { 83, 65, 77, 0, 0 }))
            .With("WmiMonitorBasicDisplayParams", ("InstanceName", "M1"), ("MaxHorizontalImageSize", (byte)0))
            .Read(SectionKind.Monitors);

        Assert.Equal(Strings.UnknownMonitor, Assert.Single(section.Groups).Title);
        Assert.Equal("SAM", section.Item(Strings.ManufacturerCode).Value);
        Assert.Null(section.Item(Strings.ApproximateSize).Value);
    }

    [Fact]
    public void Disks_and_volumes()
    {
        var section = new FakeSystem()
            .With("MSFT_PhysicalDisk", ("FriendlyName", "WDC"), ("MediaType", (ushort)4), ("BusType", (ushort)11),
                ("Size", 1000207286272UL), ("HealthStatus", (ushort)0), ("SerialNumber", "S1"))
            .With("Win32_LogicalDisk", ("DeviceID", "C:"), ("DriveType", 3u), ("FileSystem", "NTFS"), ("Size", 1099511627776UL), ("FreeSpace", 549755813888UL))
            .With("Win32_LogicalDisk", ("DeviceID", "D:"), ("DriveType", 5u))
            .Read(SectionKind.Disks);

        Assert.Equal("SSD", section.Item(Strings.Type).Value);
        Assert.Equal("SATA", section.Item(Strings.Connection).Value);
        Assert.Equal(Strings.HealthHealthy, section.Item(Strings.HealthPerWindows).Value);
        Assert.Equal("512 GB libres de 1 TB (NTFS)", section.Item("C:").Value);
        Assert.DoesNotContain(section.Groups.SelectMany(g => g.Items), i => i.Label == "D:");
    }

    [Fact]
    public void Only_physical_network_adapters()
    {
        var section = new FakeSystem()
            .With("MSFT_NetAdapter", ("InterfaceDescription", "Intel I211"), ("InterfaceIndex", 7u), ("HardwareInterface", true),
                ("PermanentAddress", "A1B2C3D4E5F6"), ("MediaConnectState", 1u), ("ReceiveLinkSpeed", 1000000000UL))
            .With("MSFT_NetAdapter", ("InterfaceDescription", "VPN"), ("HardwareInterface", false))
            .With("Win32_NetworkAdapterConfiguration", ("InterfaceIndex", 7u), ("IPAddress", new[] { "192.168.0.5" }))
            .Read(SectionKind.Network);

        Assert.Equal("Intel I211", Assert.Single(section.Groups).Title);
        Assert.Equal("A1:B2:C3:D4:E5:F6", section.Item(Strings.MacAddress).Value);
        Assert.Equal("1 Gbps", section.Item(Strings.LinkSpeed).Value);
        Assert.Equal("192.168.0.5", section.Item(Strings.IpAddresses).Value);
    }

    [Fact]
    public void Virtualization_counts_as_enabled_when_a_hypervisor_is_running()
    {
        var section = new FakeSystem()
            .With("Win32_Processor", ("Name", "CPU"), ("VirtualizationFirmwareEnabled", false))
            .With("Win32_ComputerSystem", ("HypervisorPresent", true))
            .Read(SectionKind.Cpu);

        Assert.Equal("Sí", section.Item(Strings.Virtualization).Value);
    }

    [Fact]
    public void Windows_security_features()
    {
        var section = new FakeSystem { Tpm = TpmStatus.Version20 }
            .With("Win32_OperatingSystem", ("Caption", "Microsoft Windows 11 Pro"))
            .WithRegistry(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "26300")
            .WithRegistry(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", 10251)
            .WithRegistry(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", 0)
            .Read(SectionKind.Windows);

        Assert.Equal("26300.10251", section.Item(Strings.Build).Value);
        Assert.Equal("No", section.Item(Strings.SecureBoot).Value);
        Assert.Equal("2.0", section.Item(Strings.Tpm).Value);
    }

    [Fact]
    public void Every_provider_survives_a_pc_that_reports_nothing()
    {
        var providers = InventoryProviders.Create(new FakeSystem().Access);

        Assert.Equal(Enum.GetValues<SectionKind>(), providers.Select(p => p.Kind));
        Assert.All(providers, p => Assert.NotEqual(SectionStatus.Failed, p.Collect().Status));
    }

    [Fact]
    public void Every_provider_survives_blank_objects()
    {
        var system = new FakeSystem();
        foreach (var name in new[] { "Win32_ComputerSystem", "Win32_SystemEnclosure", "Win32_Processor", "Win32_BaseBoard", "Win32_BIOS",
                     "Win32_PhysicalMemory", "Win32_PhysicalMemoryArray", "Win32_VideoController", "WmiMonitorID", "MSFT_PhysicalDisk",
                     "Win32_LogicalDisk", "MSFT_NetAdapter", "Win32_Battery", "BatteryStaticData", "Win32_OperatingSystem" })
            system.With(name);

        Assert.All(InventoryProviders.Create(system.Access), p => p.Collect());
    }

    [Fact]
    public void Identifying_data_is_marked_as_sensitive()
    {
        var system = new FakeSystem()
            .With("Win32_ComputerSystem", ("Name", "PC-1")).With("Win32_BIOS", ("SerialNumber", "X1"))
            .With("Win32_BaseBoard", ("SerialNumber", "X2")).With("Win32_PhysicalMemory", ("SerialNumber", "X3"))
            .With("MSFT_PhysicalDisk", ("SerialNumber", "X4")).With("WmiMonitorID", ("SerialNumberID", new ushort[] { 88, 53 }))
            .With("MSFT_NetAdapter", ("HardwareInterface", true), ("PermanentAddress", "A1B2C3D4E5F6"));
        string[] identifying = [Strings.SerialNumber, Strings.MacAddress, Strings.IpAddresses, Strings.ComputerName];

        var items = InventoryProviders.Create(system.Access).SelectMany(p => p.Collect().Groups).SelectMany(g => g.Items)
            .Where(i => identifying.Contains(i.Label)).ToList();

        Assert.Equal(8, items.Count);
        Assert.All(items, i => Assert.True(i.IsSensitive));
    }
}
