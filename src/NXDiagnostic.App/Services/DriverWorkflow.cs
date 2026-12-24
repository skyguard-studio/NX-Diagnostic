using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Settings;
using NXDiagnostic.Hardware.Driver;

namespace NXDiagnostic.App.Services;

/// <summary>Installing and removing the driver, always with the user's confirmation.</summary>
/// <param name="ready">
/// This copy has administrator rights and never opened the sensors. Any other copy opens one that does.
/// </param>
/// <param name="closeAfter">Removing the driver was the last thing the user wanted.</param>
public sealed class DriverWorkflow(IDriverManager driver, SettingsStore settings, IAppHost host, bool ready, bool closeAfter = false)
{
    public async Task InstallAsync()
    {
        if (!ready)
        {
            host.Restart(asAdministrator: true, LaunchOptions.InstallDriverFlag);
            return;
        }

        var before = driver.Status;
        var body = string.Format(Strings.InstallBody, PawnIoInstaller.Version);
        var action = before == DriverStatus.Outdated ? Strings.DriverUpdate : Strings.DriverInstall;
        if (before != DriverStatus.Installed && await host.AskAsync(Strings.InstallTitle, body, action) == DialogChoice.Primary)
        {
            var result = await Task.Run(driver.Install);
            if (result.Outcome != DriverOutcome.Failed && before == DriverStatus.NotInstalled)
                settings.UpdateMachine(m => m with { DriverInstalledHere = true });

            await ReportAsync(Strings.InstallTitle, result);
        }

        // Also when cancelled: this copy has no sensors.
        host.Restart(asAdministrator: false);
    }

    public async Task RemoveAsync()
    {
        if (!ready)
        {
            host.Restart(asAdministrator: true, LaunchOptions.RemoveDriverFlag);
            return;
        }

        var body = settings.Machine.DriverInstalledHere ? Strings.RemoveBody : Strings.RemoveBodyShared;
        if (driver.Status != DriverStatus.NotInstalled
            && await host.AskAsync(Strings.RemoveTitle, body, Strings.DriverRemove) == DialogChoice.Primary)
        {
            var result = await Task.Run(driver.Uninstall);
            if (result.Outcome != DriverOutcome.Failed)
                Forget();
            await ReportAsync(Strings.RemoveTitle, result);
            if (result.Outcome == DriverOutcome.Done)
                await host.InformAsync(Strings.RemoveTitle, Strings.DriverRemoved);

            if (closeAfter)
            {
                host.Close();
                return;
            }
        }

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
                // The new copy closes this one, unless the user refuses administrator rights.
                host.Restart(asAdministrator: true, LaunchOptions.RemoveDriverFlag, LaunchOptions.CloseAfterFlag);
                return false;
            case DialogChoice.Secondary:
                // From now on it is the user's: do not ask again every time.
                Forget();
                return true;
            default:
                return false;
        }
    }

    private void Forget() => settings.UpdateMachine(m => m with { DriverInstalledHere = false });

    private Task ReportAsync(string title, DriverResult result) => result.Outcome switch
    {
        DriverOutcome.RestartRequired => host.InformAsync(title, Strings.DriverRestartWindows),
        DriverOutcome.Failed => host.InformAsync(title, string.Format(Strings.DriverFailedFormat, result.Code)),
        _ => Task.CompletedTask,
    };
}
