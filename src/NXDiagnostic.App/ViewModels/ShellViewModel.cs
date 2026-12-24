using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NXDiagnostic.App.Controls;
using NXDiagnostic.App.Services;
using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.App.ViewModels;

public sealed partial class ShellViewModel : ObservableObject
{
    private const int UsageEveryTicks = 5;

    private readonly SensorSession _session;
    private readonly Func<MonitorState> _state;
    private readonly SelfUsage _usage = new();
    private long _shownVersion = -1;
    private int _ticks;

    public ShellViewModel(
        HardwareViewModel hardware, ReportViewModel report, SettingsViewModel settings, AlertsViewModel alerts, SensorSession session, Func<MonitorState> state)
    {
        _session = session;
        _state = state;
        Hardware = hardware;
        Settings = settings;
        Pages = [new SummaryViewModel(settings, alerts), hardware, new SensorsViewModel(), report, settings];
        SelectedPage = Pages[0];
        Tick();
    }

    public HardwareViewModel Hardware { get; }

    public SettingsViewModel Settings { get; }

    public IReadOnlyList<IPage> Pages { get; }

    [ObservableProperty]
    public partial IPage SelectedPage { get; set; }

    [ObservableProperty]
    public partial string SessionText { get; private set; } = "";

    [ObservableProperty]
    public partial string UsageText { get; private set; } = "";

    [ObservableProperty]
    public partial string? StatusText { get; private set; }

    /// <summary>Called once per second while the window is visible.</summary>
    public void Tick()
    {
        var state = _state();
        StatusText = state switch
        {
            _ when Settings.IsWorking => Strings.DriverWorking,
            MonitorState.Starting => Strings.SensorsStarting,
            MonitorState.Stalled => Strings.SensorsStalled,
            _ => null,
        };
        SessionText = string.Format(Strings.SessionFormat, $"{(int)_session.Active.TotalHours:00}:{_session.Active:mm\\:ss}");
        if (_ticks++ % UsageEveryTicks == 0)
        {
            var (cpu, memory) = _usage.Sample();
            UsageText = string.Format(Strings.SelfUsageFormat, Format.Percent(cpu), Format.Bytes((ulong)memory));
        }

        if (_session.Version != _shownVersion)
        {
            var hasCpuTemperature = _session.Snapshot().Any(s => s.Info is { Hardware: HardwareKind.Cpu, Kind: SensorKind.Temperature });
            Settings.RefreshAdvice(state == MonitorState.Running, hasCpuTemperature);
            UpdatePage();
        }
    }

    partial void OnSelectedPageChanged(IPage value) => UpdatePage();

    [RelayCommand]
    private void ResetSession()
    {
        _session.Reset();
        Tick();
    }

    [RelayCommand]
    private void OpenDeveloperSite()
    {
        try
        {
            Explorer.Open(Brand.DeveloperSite);
        }
        catch (Win32Exception)
        {
            // No browser or not allowed: the address is in the tooltip.
        }
    }

    private void UpdatePage()
    {
        _shownVersion = _session.Version;
        SelectedPage.Update(_session);
    }
}
