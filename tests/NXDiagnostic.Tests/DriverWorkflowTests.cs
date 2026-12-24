using System.IO;
using NXDiagnostic.App.Services;
using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Settings;
using NXDiagnostic.Hardware.Driver;

namespace NXDiagnostic.Tests;

public sealed class DriverWorkflowTests : IDisposable, IDriverManager, IAppHost
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("hwm-test");
    private readonly SettingsStore _settings;
    private readonly List<string> _log = [];

    public DriverWorkflowTests() => _settings = new SettingsStore(Path.Combine(_folder.FullName, "c.json"), "pc");

    public void Dispose() => _folder.Delete(recursive: true);

    private DialogChoice Answer { get; set; } = DialogChoice.Primary;

    private DriverResult NextResult { get; set; } = new(DriverOutcome.Done, 0);

    public Version? InstalledVersion => null;

    public DriverStatus Status { get; private set; }

    public DriverResult Install()
    {
        _log.Add("instalar");
        if (NextResult.Outcome != DriverOutcome.Failed)
            Status = DriverStatus.Installed;
        return NextResult;
    }

    public DriverResult Uninstall()
    {
        _log.Add("quitar");
        if (NextResult.Outcome != DriverOutcome.Failed)
            Status = DriverStatus.NotInstalled;
        return NextResult;
    }

    Task<DialogChoice> IAppHost.AskAsync(string title, string body, string primary, string? secondary)
    {
        _log.Add(body == Strings.RemoveBodyShared ? "preguntar (compartido)" : "preguntar");
        return Task.FromResult(Answer);
    }

    Task IAppHost.InformAsync(string title, string body)
    {
        _log.Add("informar");
        return Task.CompletedTask;
    }

    void IAppHost.Restart(bool asAdministrator, params string[] args) => _log.Add($"reiniciar {(asAdministrator ? "admin" : "igual")} {string.Join(' ', args)}".Trim());

    void IAppHost.Close() => _log.Add("cerrar");

    private DriverWorkflow Workflow(bool ready = true, bool closeAfter = false) => new(this, _settings, this, ready, closeAfter);

    [Fact]
    public async Task A_copy_that_used_the_sensors_never_touches_the_driver()
    {
        await Workflow(ready: false).InstallAsync();
        await Workflow(ready: false).RemoveAsync();

        Assert.Equal(["reiniciar admin --install-driver", "reiniciar admin --remove-driver"], _log);
    }

    [Fact]
    public async Task Nothing_happens_without_confirmation()
    {
        Answer = DialogChoice.Cancel;
        await Workflow().InstallAsync();
        Status = DriverStatus.Installed;
        await Workflow().RemoveAsync();

        Assert.Equal(["preguntar", "reiniciar igual", "preguntar (compartido)", "reiniciar igual"], _log);
    }

    [Fact]
    public async Task Installing_is_remembered_and_offered_for_removal_at_close()
    {
        await Workflow().InstallAsync();
        Assert.Equal(["preguntar", "instalar", "reiniciar igual"], _log);
        Assert.True(_settings.Machine.DriverInstalledHere);

        _log.Clear();
        Assert.False(await Workflow(ready: false).ConfirmCloseAsync());
        Assert.Equal(["preguntar", "reiniciar admin --remove-driver --close-after"], _log);

        _log.Clear();
        await Workflow(closeAfter: true).RemoveAsync();
        Assert.Equal(["preguntar", "quitar", "informar", "cerrar"], _log);
        Assert.False(_settings.Machine.DriverInstalledHere);
    }

    [Fact]
    public async Task Updating_someone_elses_driver_does_not_make_it_ours()
    {
        Status = DriverStatus.Outdated;
        await Workflow().InstallAsync();
        _log.Clear();

        Assert.True(await Workflow().ConfirmCloseAsync());
        Assert.Empty(_log);
    }

    [Fact]
    public async Task Failure_is_reported_and_not_remembered()
    {
        NextResult = new DriverResult(DriverOutcome.Failed, 5);
        await Workflow().InstallAsync();

        Assert.Equal(["preguntar", "instalar", "informar", "reiniciar igual"], _log);
        Assert.False(_settings.Machine.DriverInstalledHere);
    }

    [Fact]
    public async Task Closing_can_be_cancelled_and_keeping_the_driver_stops_the_question()
    {
        await Workflow().InstallAsync();

        Answer = DialogChoice.Cancel;
        Assert.False(await Workflow().ConfirmCloseAsync());

        Answer = DialogChoice.Secondary;
        Assert.True(await Workflow().ConfirmCloseAsync());
        _log.Clear();
        Assert.True(await Workflow().ConfirmCloseAsync());
        Assert.Empty(_log);
        Assert.Equal(DriverStatus.Installed, Status);
    }

    [Fact]
    public void Launch_options()
    {
        Assert.Equal(new LaunchOptions(SafeMode: true, WaitFor: 42), LaunchOptions.Parse(["--safe-mode", "--wait-for", "42"]));
        Assert.True(LaunchOptions.Parse(["--remove-driver", "--close-after"]) is { DriverTask: true, CloseAfter: true });
        Assert.Equal(new LaunchOptions(), LaunchOptions.Parse(["--wait-for", "x", "otro"]));
    }
}
