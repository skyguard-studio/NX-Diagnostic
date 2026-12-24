using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Hardware;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Tests;

public class AlertTests
{
    private static readonly AccessState Full = new(false, true, DriverStatus.Installed);
    private static readonly DiskStatus Ssd = new(0, "SSD", DiskType.Ssd, DiskHealth.Healthy);
    private static readonly DiskStatus Hdd = new(1, "HDD", DiskType.Hdd, DiskHealth.Healthy);
    private static readonly VolumeStatus Roomy = new("C:", 50, 100);

    private readonly FakeTime _time = new();
    private readonly SensorSession _session;

    public AlertTests() => _session = new SensorSession(_time);

    private void Read(HardwareKind hardware, SensorRole role, string device, params double?[] values)
    {
        var kind = role switch
        {
            SensorRole.MainTemperature => SensorKind.Temperature,
            SensorRole.TotalLoad => SensorKind.Load,
            _ => SensorKind.Other,
        };
        foreach (var value in values)
        {
            _session.BeginTick(TimeSpan.FromSeconds(2));
            _session.Record([new SensorReading(new SensorInfo($"{device}/{role}", device, device, hardware, kind, $"{role}", role), value)]);
            _time.Advance(2);
        }
    }

    private Assessment Evaluate(StorageStatus? storage = null, AccessState? access = null) =>
        AlertEvaluator.Evaluate(_session.Snapshot(), storage ?? new StorageStatus([], Roomy), new AlertThresholds(), access ?? Full);

    [Fact]
    public void A_single_peak_is_not_an_alert_but_three_readings_are_even_after_cooling()
    {
        Read(HardwareKind.Cpu, SensorRole.MainTemperature, "cpu", 60, 99, 60, 60);
        Assert.Null(Evaluate().Worst);

        Read(HardwareKind.Cpu, SensorRole.MainTemperature, "cpu", 96, 97, 95, 50, 50, 50);
        var alert = Assert.Single(Evaluate().Alerts);
        Assert.Equal(AlertLevel.Critical, alert.Level);
        Assert.Contains("95 °C", alert.Message);
        Assert.Contains("50 °C", alert.Message);

        _session.Reset();
        Assert.Null(Evaluate().Worst);
    }

    [Fact]
    public void An_interruption_restarts_the_count()
    {
        Read(HardwareKind.Gpu, SensorRole.MainTemperature, "gpu", 90, 90, null, 90, 90);
        Assert.Empty(Evaluate().Alerts);
        Assert.Contains(Evaluate().NotEvaluated, n => n.Reason == Strings.Reason_FewReadings);
    }

    [Fact]
    public void Memory_needs_five_minutes()
    {
        Read(HardwareKind.Memory, SensorRole.TotalLoad, "ram", [.. Enumerable.Repeat<double?>(95, 100)]);
        Assert.Contains(Evaluate().NotEvaluated, n => n.Reason == Strings.Reason_NeedsFiveMinutes);

        Read(HardwareKind.Memory, SensorRole.TotalLoad, "ram", [.. Enumerable.Repeat<double?>(95, 60)]);
        Assert.Equal(AlertLevel.Warning, Assert.Single(Evaluate().Alerts).Level);
    }

    [Theory]
    [InlineData(true, false, DriverStatus.NotInstalled, nameof(Strings.Reason_SafeMode))]
    [InlineData(false, true, DriverStatus.NotInstalled, nameof(Strings.Reason_NeedsDriver))]
    [InlineData(false, false, DriverStatus.Installed, nameof(Strings.Reason_NeedsAdministrator))]
    [InlineData(false, true, DriverStatus.Installed, nameof(Strings.Reason_NotReported))]
    public void Missing_processor_temperature_says_why(bool safe, bool elevated, DriverStatus driver, string reason)
    {
        var missing = Evaluate(access: new AccessState(safe, elevated, driver)).NotEvaluated;
        Assert.Equal(Strings.ResourceManager.GetString(reason), missing.First(n => n.Subject.StartsWith(Strings.Section_Cpu)).Reason);
    }

    [Fact]
    public void Disks_are_judged_by_type()
    {
        Read(HardwareKind.Disk, SensorRole.MainTemperature, "/ssd/0", 55, 55, 55);
        Read(HardwareKind.Disk, SensorRole.LifeRemaining, "/ssd/0", 15);
        Read(HardwareKind.Disk, SensorRole.MainTemperature, "/hdd/1", 55, 55, 55);
        Read(HardwareKind.Disk, SensorRole.ReallocatedSectors, "/hdd/1", 8);
        Read(HardwareKind.Disk, SensorRole.PendingSectors, "/hdd/1", 0);

        var alerts = Evaluate(new StorageStatus([Ssd, Hdd], Roomy)).Alerts;

        Assert.Contains("85 %", Assert.Single(alerts, a => a.Subject == "SSD").Message);
        Assert.Equal(2, alerts.Count(a => a.Subject == "HDD"));
    }

    [Fact]
    public void Failing_disk_goes_first_and_missing_data_is_listed()
    {
        var result = Evaluate(new StorageStatus([Hdd, Ssd with { Health = DiskHealth.Unhealthy }], new VolumeStatus("C:", 8, 100)),
            Full with { Elevated = false });

        Assert.Equal([AlertLevel.Critical, AlertLevel.Warning], result.Alerts.Select(a => a.Level));
        Assert.Equal(4, result.NotEvaluated.Count(n => n.Reason == Strings.Reason_NeedsAdministrator && (n.Subject.StartsWith("SSD") || n.Subject.StartsWith("HDD"))));
    }

    [Theory]
    [InlineData(10, null)]
    [InlineData(9.9, AlertLevel.Warning)]
    [InlineData(4.9, AlertLevel.Critical)]
    public void Free_space(double free, AlertLevel? expected) =>
        Assert.Equal(expected, Evaluate(new StorageStatus([], new VolumeStatus("C:", free, 100))).Worst);

    [Fact]
    public void Nothing_known_is_never_reported_as_evaluated()
    {
        var result = AlertEvaluator.Evaluate([], null, new AlertThresholds(), Full);
        Assert.Null(result.Worst);
        Assert.Equal(4, result.NotEvaluated.Count);
    }

    [Fact]
    public void Windows_disk_status_is_translated_and_usb_sticks_are_skipped()
    {
        var wmi = new Rows(
            new() { ["DeviceId"] = "1", ["FriendlyName"] = "Pendrive", ["MediaType"] = (ushort)0, ["BusType"] = (ushort)7, ["HealthStatus"] = (ushort)0 },
            new() { ["DeviceId"] = "0", ["FriendlyName"] = "WD", ["MediaType"] = (ushort)4, ["BusType"] = (ushort)17, ["HealthStatus"] = (ushort)2 });

        Assert.Equal([new DiskStatus(0, "WD", DiskType.Nvme, DiskHealth.Unhealthy)], StorageStatusReader.Read(wmi, null).Disks);
    }

    private sealed class Rows(params Dictionary<string, object?>[] rows) : IWmiReader
    {
        public IReadOnlyList<WmiRow> Query(string scope, string className, params string[] properties) => [.. rows.Select(r => new WmiRow(r))];
    }
}
