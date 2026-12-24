using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Settings;
using NXDiagnostic.Hardware.Driver;

namespace NXDiagnostic.App.Services;

/// <summary>Installing and removing the driver, always with the user's confirmation.</summary>
public sealed class DriverWorkflow(IDriverManager driver, SettingsStore settings, IAppHost host, bool elevated)
{
    public async Task InstallAsync()
    {
        if (!elevated)
        {
            host.Restart(asAdministrator: true, LaunchOptions.InstallDriverFlag);
            return;
        }

        var before = driver.Status;
        if (before == DriverStatus.Installed)
            return;

        var body = string.Format(Strings.InstallBody, PawnIoInstaller.Version);
        var action = before == DriverStatus.Outdated ? Strings.DriverUpdate : Strings.DriverInstall;
        if (await host.AskAsync(Strings.InstallTitle, body, action) != DialogChoice.Primary)
            return;

        await host.StopSensorsAsync();
        var result = await Task.Run(driver.Install);
        if (result.Outcome != DriverOutcome.Failed && before == DriverStatus.NotInstalled)
            settings.UpdateMachine(m => m with { DriverInstalledHere = true });

        await ReportAsync(Strings.InstallTitle, result);
        host.Restart(asAdministrator: false);
    }

    public async Task RemoveAsync()
    {
        if (!elevated)
        {
            host.Restart(asAdministrator: true, LaunchOptions.RemoveDriverFlag);
            return;
        }

        if (driver.Status == DriverStatus.NotInstalled)
            return;

        var body = settings.Machine.DriverInstalledHere ? Strings.RemoveBody : Strings.RemoveBodyShared;
        if (await host.AskAsync(Strings.RemoveTitle, body, Strings.DriverRemove) != DialogChoice.Primary)
            return;

        var result = await UninstallAsync();
        if (result.Outcome == DriverOutcome.Done)
            await host.InformAsync(Strings.RemoveTitle, Strings.DriverRemoved);
        host.Restart(asAdministrator: false);
    }

    /// <returns>False if the user prefers to keep the program open.</returns>
    public async Task<bool> ConfirmCloseAsync()
    {
        if (!settings.Machine.DriverInstalledHere)
            return true;

        if (driver.Status == DriverStatus.NotInstalled)
        {
            Forget();
            return true;
        }

        switch (await host.AskAsync(Strings.CloseTitle, Strings.CloseBody, Strings.CloseRemove, Strings.CloseKeep))
        {
            case DialogChoice.Primary:
                await UninstallAsync();
                return true;
            case DialogChoice.Secondary:
                // From now on it is the user's: do not ask again every time.
                Forget();
                return true;
            default:
                return false;
        }
    }

    private async Task<DriverResult> UninstallAsync()
    {
        // The driver cannot be removed while the sensors are using it.
        await host.StopSensorsAsync();
        var result = await Task.Run(driver.Uninstall);
        if (result.Outcome != DriverOutcome.Failed)
            Forget();
        await ReportAsync(Strings.RemoveTitle, result);
        return result;
    }

    private void Forget() => settings.UpdateMachine(m => m with { DriverInstalledHere = false });

    private Task ReportAsync(string title, DriverResult result) => result.Outcome switch
    {
        DriverOutcome.RestartRequired => host.InformAsync(title, Strings.DriverRestartWindows),
        DriverOutcome.Failed => host.InformAsync(title, string.Format(Strings.DriverFailedFormat, result.Code)),
        _ => Task.CompletedTask,
    };
}
