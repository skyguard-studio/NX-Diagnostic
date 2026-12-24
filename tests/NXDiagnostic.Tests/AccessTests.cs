using System.IO;
using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Core.Settings;
using NXDiagnostic.Hardware.Driver;
using NXDiagnostic.Hardware.Sensors;

namespace NXDiagnostic.Tests;

public sealed class AccessTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("hwm-test");

    private string SettingsPath => Path.Combine(_folder.FullName, "config.json");

    public void Dispose() => _folder.Delete(recursive: true);

    [Theory]
    [InlineData(true, true, DriverStatus.Installed, true, true, AccessAdvice.SafeMode)]
    [InlineData(false, false, DriverStatus.NotInstalled, false, false, AccessAdvice.None)]
    [InlineData(false, false, DriverStatus.NotInstalled, true, false, AccessAdvice.EnableDriver)]
    [InlineData(false, true, DriverStatus.NotInstalled, true, false, AccessAdvice.EnableDriver)]
    [InlineData(false, true, DriverStatus.Outdated, true, false, AccessAdvice.UpdateDriver)]
    [InlineData(false, false, DriverStatus.Installed, true, false, AccessAdvice.RunAsAdministrator)]
    [InlineData(false, true, DriverStatus.Installed, true, false, AccessAdvice.DriverWithoutData)]
    [InlineData(false, true, DriverStatus.Installed, true, true, AccessAdvice.None)]
    public void Advice(bool safe, bool elevated, DriverStatus driver, bool ready, bool temperature, AccessAdvice expected) =>
        Assert.Equal(expected, AccessAdvisor.Evaluate(safe, elevated, driver, ready, temperature));

    [Fact]
    public void Interrupted_start_is_remembered_only_for_that_pc()
    {
        var first = new StartupGuard(new SettingsStore(SettingsPath, "pc-a"));
        Assert.False(first.PreviousStartFailed);
        first.Begin();

        Assert.True(new StartupGuard(new SettingsStore(SettingsPath, "pc-a")).PreviousStartFailed);
        Assert.False(new StartupGuard(new SettingsStore(SettingsPath, "pc-b")).PreviousStartFailed);

        first.Completed();
        Assert.False(new StartupGuard(new SettingsStore(SettingsPath, "pc-a")).PreviousStartFailed);
    }

    [Theory]
    [InlineData("""{"machines":{"pc":{"driverInstalledHere":true}}}""", true, null)]
    [InlineData("""{"report":{"technician":"Ana","logoPath":"a.png"}}""", false, "a.png")]
    [InlineData("""{"report":{}}""", false, null)]
    [InlineData("null", false, null)]
    public void Settings_from_another_version_are_completed(string json, bool driver, string? logo)
    {
        File.WriteAllText(SettingsPath, json);
        var store = new SettingsStore(SettingsPath, "pc");

        Assert.Equal(driver, store.Machine.DriverInstalledHere);
        Assert.Equal(logo, store.Report.LogoPath);
        store.UpdateReport(new ReportDefaults("b.png"));
        store.UpdateMachine(m => m with { StartingSensors = true });
        Assert.Equal("b.png", new SettingsStore(SettingsPath, "pc").Report.LogoPath);
    }

    [Fact]
    public void Damaged_or_unwritable_settings_do_not_stop_the_program()
    {
        File.WriteAllText(SettingsPath, "{ roto");
        var errors = new List<string>();
        Assert.Equal(new MachineState(), new SettingsStore(SettingsPath, "pc", (what, _) => errors.Add(what)).Machine);
        Assert.Single(errors);

        var store = new SettingsStore(@"Z:\no\existe\config.json", "pc");
        store.UpdateMachine(m => m with { DriverInstalledHere = true });
        Assert.True(store.Machine.DriverInstalledHere);
    }

    [Theory]
    [InlineData(null, DriverStatus.NotInstalled)]
    [InlineData("1.3.0", DriverStatus.Outdated)]
    [InlineData("2.0.1.0", DriverStatus.Installed)]
    public void Driver_status_comes_from_the_registry(string? version, DriverStatus expected)
    {
        var system = new FakeSystem();
        if (version is not null)
            system.WithRegistry(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO", "DisplayVersion", version);

        Assert.Equal(expected, new PawnIoDriver(system, system).Status);
    }

    [Theory]
    [InlineData("Running", DriverOutcome.RestartRequired)]
    [InlineData("Stopped", DriverOutcome.Done)]
    [InlineData(null, DriverOutcome.Done)]
    public void A_driver_still_loaded_after_removal_needs_a_restart(string? state, DriverOutcome expected)
    {
        var system = new FakeSystem();
        if (state is not null)
            system.With("Win32_SystemDriver", ("Name", "PawnIO"), ("State", state));

        var result = new PawnIoDriver(system, system).AfterRemoval(new DriverResult(DriverOutcome.Done, 0), TimeSpan.Zero);
        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public void Uninstall_command_is_split_and_its_absence_is_a_failure()
    {
        Assert.Equal((@"C:\Program Files\PawnIO\uninstall.exe", "-uninstall -silent"),
            PawnIoDriver.Split("\"C:\\Program Files\\PawnIO\\uninstall.exe\" -uninstall -silent"));
        Assert.Equal((@"C:\Program Files\PawnIO\uninstall.exe", ""), PawnIoDriver.Split(@"C:\Program Files\PawnIO\uninstall.exe"));
        Assert.Null(PawnIoDriver.Split("\"sin cierre"));
        Assert.Equal(DriverOutcome.Failed, new PawnIoDriver(new FakeSystem(), new FakeSystem()).Uninstall().Outcome);
    }

    [Fact]
    public void Embedded_installer_is_the_official_one_and_a_changed_copy_is_rejected()
    {
        var path = Path.Combine(_folder.FullName, "setup.exe");
        using (var source = PawnIoInstaller.OpenEmbedded())
        using (var target = File.Create(path))
            source.CopyTo(target);
        using (var content = File.OpenRead(path))
            PawnIoInstaller.Verify(content, path);

        var bytes = File.ReadAllBytes(path);
        bytes[bytes.Length / 2] ^= 1;
        File.WriteAllBytes(path, bytes);

        using var changed = File.OpenRead(path);
        Assert.Throws<InvalidDataException>(() => PawnIoInstaller.Verify(changed, path));
        Assert.False(Authenticode.IsTrusted(path));
    }

    [Fact]
    public void Safe_mode_still_reads_processor_and_memory_load()
    {
        var devices = new WindowsLoadSource().Open();
        foreach (var device in devices)
            device.Read();
        Thread.Sleep(200);

        var readings = devices.SelectMany(d => ReadingFilter.Apply(d.Read())).ToList();
        Assert.Equal(4, readings.Count);
        Assert.All(readings, r => Assert.NotNull(r.Value));
    }
}
