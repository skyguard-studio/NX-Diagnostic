using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NXDiagnostic.App.Controls;
using NXDiagnostic.App.Services;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Reports;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Core.Settings;
using NXDiagnostic.Reports;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

/// <summary>What the report needs from the rest of the program.</summary>
public sealed record ReportSources(
    SensorSession Session, HardwareViewModel Hardware, Func<StorageStatus?> Storage, Func<Assessment> Assess, string Version);

public sealed partial class ReportViewModel : ObservableObject, IPage
{
    private readonly ReportSources _sources;
    private readonly SettingsStore _settings;
    private readonly IReportFiles _files;
    private readonly Action<string, Exception>? _onError;
    private ReportFormat _lastFormat;
    private string? _savedPath;

    public ReportViewModel(ReportSources sources, SettingsStore settings, IReportFiles files, Action<string, Exception>? onError = null)
    {
        _sources = sources;
        _settings = settings;
        _files = files;
        _onError = onError;
        Technician = settings.Report.Technician;
        HidePersonalData = settings.Report.HidePersonalData;
        LogoPath = settings.Report.LogoPath;
    }

    public string Title => Strings.Page_Report;

    public SymbolRegular Icon => SymbolRegular.DocumentText24;

    [ObservableProperty]
    public partial string Client { get; set; } = "";

    [ObservableProperty]
    public partial string Technician { get; set; }

    [ObservableProperty]
    public partial string OrderNumber { get; set; } = "";

    [ObservableProperty]
    public partial string Notes { get; set; } = "";

    [ObservableProperty]
    public partial bool HidePersonalData { get; set; }

    [ObservableProperty]
    public partial bool IncludeInventory { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludePerformance { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeDisks { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeAllSensors { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LogoName), nameof(HasLogo))]
    public partial string? LogoPath { get; private set; }

    public bool HasLogo => LogoPath is not null;

    public string LogoName => LogoPath is null ? Strings.Report_NoLogo : Path.GetFileName(LogoPath);

    [ObservableProperty]
    public partial string DurationText { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial bool IsError { get; private set; }

    [ObservableProperty]
    public partial bool IsSaved { get; private set; }

    /// <summary>The report is fine but the chosen place is not.</summary>
    [ObservableProperty]
    public partial bool CanRetry { get; private set; }

    public bool HasMessage => Message is not null;

    public void Update(SensorSession session)
    {
        var text = string.Format(Strings.Report_DurationFormat, ReportBuilder.Duration(session.Active));
        DurationText = session.Active < ReportBuilder.ShortSession ? $"{text} {Strings.Report_WaitHint}" : text;
    }

    [RelayCommand]
    private Task ExportPdfAsync() => ExportAsync(ReportFormat.Pdf);

    [RelayCommand]
    private Task ExportWordAsync() => ExportAsync(ReportFormat.Word);

    [RelayCommand]
    private Task RetryAsync() => ExportAsync(_lastFormat);

    [RelayCommand]
    private void Open() => TryShell(_files.Open);

    [RelayCommand]
    private void ShowInFolder() => TryShell(_files.ShowInFolder);

    [RelayCommand]
    private void PickLogo()
    {
        if (_files.AskLogoPath() is not { } path)
            return;

        try
        {
            ReportChartRenderer.LoadLogo(path);
        }
        catch (Exception)
        {
            Show(Strings.Report_BadLogo, isError: true);
            return;
        }

        LogoPath = path;
        Clear();
        Remember();
    }

    [RelayCommand]
    private void RemoveLogo()
    {
        LogoPath = null;
        Remember();
    }

    private async Task ExportAsync(ReportFormat format)
    {
        _lastFormat = format;
        Clear();
        try
        {
            // The inventory may still be loading if the user is quick.
            Show(Strings.Report_Working, isError: false);
            await _sources.Hardware.WhenLoadedAsync();

            var created = DateTime.Now;
            if (_files.AskSavePath(ReportBuilder.SuggestName(_sources.Hardware.Inventory, HidePersonalData, created), format) is not { } path)
            {
                Clear();
                return;
            }

            Remember();
            var (logo, logoFailed) = Logo();
            var content = ReportBuilder.Build(Collect(created, logo));
            var bytes = await Task.Run(() => format == ReportFormat.Pdf ? PdfReportWriter.Write(content) : WordReportWriter.Write(content));

            try
            {
                await _files.SaveAsync(path, bytes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Not logged: the path may carry the client's name.
                Show(string.Format(Strings.Report_SaveFailedFormat, ex.Message), isError: true);
                CanRetry = true;
                return;
            }

            _savedPath = path;
            var saved = string.Format(Strings.Report_SavedFormat, Path.GetFileName(path));
            Show(logoFailed ? $"{saved} {Strings.Report_LogoMissing}" : saved, isError: false);
            IsSaved = true;

            // Pictures and documents just used leave memory behind that would otherwise linger for the whole session.
            _ = Task.Run(() => GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true));
        }
        catch (Exception ex)
        {
            _onError?.Invoke("Report", ex);
            Show(Strings.Report_Failed, isError: true);
        }
    }

    private ReportInput Collect(DateTime created, ReportImage? logo)
    {
        var options = new ReportOptions
        {
            Client = Client.Trim(),
            Technician = Technician.Trim(),
            OrderNumber = OrderNumber.Trim(),
            Notes = Notes,
            HidePersonalData = HidePersonalData,
            IncludeInventory = IncludeInventory,
            IncludePerformance = IncludePerformance,
            IncludeDisks = IncludeDisks,
            IncludeAllSensors = IncludeAllSensors,
        };
        var session = _sources.Session;
        var sensors = session.Snapshot();
        var whole = TimeSpan.FromSeconds(Math.Clamp(session.Now, 10, SeriesHistory.MaxSeconds));
        ReportChart?[] charts = IncludePerformance
            ?
            [
                ReportChartRenderer.Render(Strings.ChartLoad, SessionCharts.Load(session, sensors, whole)),
                ReportChartRenderer.Render(Strings.ChartTemperature, SessionCharts.Temperature(session, sensors, whole)),
            ]
            : [];
        return new ReportInput(options, created, _sources.Version, session.Active, _sources.Hardware.Inventory, sensors,
            _sources.Storage(), _sources.Assess(), [.. charts.OfType<ReportChart>()], logo, _settings.Preferences.Alerts);
    }

    private (ReportImage Image, bool Failed) Logo()
    {
        if (LogoPath is null)
            return (Brand.PaperLogo(), false);

        try
        {
            return (ReportChartRenderer.LoadLogo(LogoPath), false);
        }
        catch (Exception)
        {
            // Typical when the USB drive changes letter: the report matters more.
            return (Brand.PaperLogo(), true);
        }
    }

    private void Remember() => _settings.UpdateReport(new ReportDefaults(Technician.Trim(), LogoPath, HidePersonalData));

    private void TryShell(Action<string> action)
    {
        try
        {
            if (_savedPath is not null)
                action(_savedPath);
        }
        catch (Exception ex)
        {
            Show(ex.Message, isError: true);
        }
    }

    private void Show(string message, bool isError)
    {
        (IsSaved, CanRetry) = (false, false);
        IsError = isError;
        Message = message;
    }

    private void Clear()
    {
        (IsSaved, CanRetry, IsError) = (false, false, false);
        Message = null;
    }
}
