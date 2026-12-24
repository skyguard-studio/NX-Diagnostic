using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NXDiagnostic.App.Services;
using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Hardware.Driver;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

/// <summary>The settings page, and the notice about missing sensors that the summary shows.</summary>
public sealed partial class SettingsViewModel(
    IDriverManager driver, DriverWorkflow workflow, IAppHost host, bool elevated, bool safeMode, PreferencesViewModel preferences) : ObservableObject, IPage
{
    // Read once: every change to the driver ends in a restart of the program.
    private readonly DriverStatus _status = driver.Status;
    private readonly Version? _version = driver.InstalledVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAdvice), nameof(HasAction), nameof(AdviceText), nameof(ActionText))]
    public partial AccessAdvice Advice { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallDriverCommand), nameof(RemoveDriverCommand), nameof(FollowAdviceCommand),
        nameof(RestartAsAdministratorCommand), nameof(ToggleSafeModeCommand))]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    public partial bool IsWorking { get; private set; }

    public PreferencesViewModel Preferences => preferences;

    /// <summary>Lets the alerts explain why something is missing.</summary>
    public AccessState Access => new(safeMode, elevated, _status);

    public string Title => Strings.Page_Settings;

    public SymbolRegular Icon => SymbolRegular.Settings24;

    public bool CanAct => !IsWorking;

    public bool HasAdvice => Advice != AccessAdvice.None;

    public bool HasAction => ActionText is not null;

    public string? AdviceText => Strings.ResourceManager.GetString($"Advice_{Advice}", Strings.Culture);

    public string? ActionText => Strings.ResourceManager.GetString($"Action_{Advice}", Strings.Culture);

    public string AccessText => elevated ? Strings.AccessAdministrator : Strings.AccessNormal;

    public bool CanElevate => !elevated;

    public string DriverText => _status switch
    {
        DriverStatus.Installed => string.Format(Strings.DriverInstalledFormat, _version),
        DriverStatus.Outdated => string.Format(Strings.DriverOutdatedFormat, _version),
        _ => Strings.DriverNotInstalled,
    };

    public bool CanInstall => _status != DriverStatus.Installed;

    public bool CanRemove => _status != DriverStatus.NotInstalled;

    public string InstallText => _status == DriverStatus.Outdated ? Strings.DriverUpdate : Strings.DriverInstall;

    public string SafeModeActionText => safeMode ? Strings.Action_SafeMode : Strings.SafeModeEnter;

    public void Update(SensorSession session)
    {
        // Nothing here depends on the readings.
    }

    public void RefreshAdvice(bool sensorsReady, bool hasCpuTemperature) =>
        Advice = AccessAdvisor.Evaluate(safeMode, elevated, _status, sensorsReady, hasCpuTemperature);

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task FollowAdviceAsync()
    {
        switch (Advice)
        {
            case AccessAdvice.EnableDriver or AccessAdvice.UpdateDriver:
                return InstallDriverAsync();
            case AccessAdvice.RunAsAdministrator:
                RestartAsAdministrator();
                break;
            case AccessAdvice.SafeMode:
                ToggleSafeMode();
                break;
        }

        return Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task InstallDriverAsync() => WorkAsync(workflow.InstallAsync);

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task RemoveDriverAsync() => WorkAsync(workflow.RemoveAsync);

    [RelayCommand(CanExecute = nameof(CanAct))]
    private void RestartAsAdministrator() => host.Restart(asAdministrator: true, safeMode ? [LaunchOptions.SafeModeFlag] : []);

    [RelayCommand(CanExecute = nameof(CanAct))]
    private void ToggleSafeMode() => host.Restart(asAdministrator: false, safeMode ? [] : [LaunchOptions.SafeModeFlag]);

    public async Task<bool> ConfirmCloseAsync()
    {
        // Closing halfway through a driver installation is not an option.
        if (IsWorking)
            return false;

        var close = false;
        await WorkAsync(async () => close = await workflow.ConfirmCloseAsync());
        return close;
    }

    private async Task WorkAsync(Func<Task> work)
    {
        IsWorking = true;
        try
        {
            await work();
        }
        finally
        {
            IsWorking = false;
        }
    }
}
