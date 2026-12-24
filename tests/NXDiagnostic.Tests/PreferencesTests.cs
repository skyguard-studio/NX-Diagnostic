using System.IO;
using NXDiagnostic.App.ViewModels;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Core.Settings;

namespace NXDiagnostic.Tests;

public sealed class PreferencesTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("nxd-test");

    private string FilePath => Path.Combine(_folder.FullName, "c.json");

    public void Dispose() => _folder.Delete(recursive: true);

    private SettingsStore Open() => new(FilePath, "pc");

    [Fact]
    public void Changes_apply_at_once_and_are_remembered()
    {
        var applied = TimeSpan.Zero;
        var page = new PreferencesViewModel(Open(), i => applied = i);
        page.Interval = page.Intervals.Single(i => i.Seconds == 5);
        page.Limits[0].Warning = 70;
        page.Limits[0].Critical = 80;

        Assert.Equal(TimeSpan.FromSeconds(5), applied);
        Assert.Equal(5, Open().Preferences.IntervalSeconds);
        Assert.Equal(new Limits(70, 80), Open().Preferences.Alerts.CpuTemperature);

        page.RestoreLimitsCommand.Execute(null);
        Assert.Equal(new AlertThresholds(), Open().Preferences.Alerts);
        Assert.Equal(85, page.Limits[0].Warning);
    }

    [Fact]
    public void Limits_that_make_no_sense_are_explained_and_not_applied()
    {
        var page = new PreferencesViewModel(Open(), _ => { });
        var cpu = page.Limits[0];
        cpu.Warning = 99;
        Assert.True(cpu.HasError);
        cpu.Warning = null;
        Assert.True(cpu.HasError);
        Assert.Equal(new AlertThresholds(), Open().Preferences.Alerts);

        cpu.Warning = 90;
        Assert.False(cpu.HasError);
        Assert.Equal(new Limits(90, 95), Open().Preferences.Alerts.CpuTemperature);

        var space = page.Limits[^1];
        space.Critical = 20;
        Assert.True(space.HasError);
        page.RestoreLimitsCommand.Execute(null);
        Assert.False(space.HasError);
    }

    [Fact]
    public void A_file_with_impossible_values_falls_back_only_where_needed()
    {
        File.WriteAllText(FilePath, """
            {"preferences":{"intervalSeconds":0,"alerts":{
              "cpuTemperature":{"warning":95,"critical":85},"gpuTemperature":{"warning":70,"critical":75},
              "hddTemperature":null,"memoryLoad":{"warning":500}}}}
            """);
        var preferences = Open().Preferences;

        Assert.Equal(2, preferences.IntervalSeconds);
        Assert.Equal(new AlertThresholds { GpuTemperature = new(70, 75) }, preferences.Alerts);
    }

    [Fact]
    public void Shortening_the_interval_is_not_taken_for_a_suspension()
    {
        var time = new FakeTime();
        var session = new SensorSession(time);
        var monitor = new SensorMonitor([], session, TimeSpan.FromSeconds(10), time);
        monitor.Tick();
        monitor.Interval = TimeSpan.FromSeconds(1);
        time.Advance(11);
        monitor.Tick();

        Assert.Equal(11, session.Active.TotalSeconds, 3);
    }
}
