using CommunityToolkit.Mvvm.ComponentModel;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Reports;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.ViewModels;

public sealed record AlertViewModel(Alert Alert)
{
    public string LevelName => ReportBuilder.LevelName(Alert.Level);

    public bool IsCritical => Alert.Level == AlertLevel.Critical;

    public SymbolRegular Icon => AlertsViewModel.IconFor(Alert.Level);
}

/// <summary>Overall result, alerts and what could not be checked.</summary>
public sealed partial class AlertsViewModel(Func<Assessment> evaluate) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Icon), nameof(Level))]
    public partial Assessment Assessment { get; private set; } = new([], []);

    [ObservableProperty]
    public partial IReadOnlyList<AlertViewModel> Alerts { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SkippedText), nameof(HasSkipped))]
    public partial IReadOnlyList<NotEvaluated> Skipped { get; private set; } = [];

    public string Title => ReportBuilder.ResultTitle(Assessment.Worst);

    public AlertLevel? Level => Assessment.Worst;

    public SymbolRegular Icon => IconFor(Assessment.Worst);

    public string SkippedText => ReportBuilder.SkippedText(Skipped.Count);

    public bool HasSkipped => Skipped.Count > 0;

    public static SymbolRegular IconFor(AlertLevel? level) => level switch
    {
        AlertLevel.Critical => SymbolRegular.ErrorCircle24,
        AlertLevel.Warning => SymbolRegular.Warning24,
        _ => SymbolRegular.Info24,
    };

    /// <summary>Only touches what changed, so an open list does not blink every two seconds.</summary>
    public void Refresh()
    {
        Assessment = evaluate();
        var alerts = Assessment.Alerts.Select(a => new AlertViewModel(a)).ToList();
        if (!alerts.SequenceEqual(Alerts))
            Alerts = alerts;
        if (!Assessment.NotEvaluated.SequenceEqual(Skipped))
            Skipped = Assessment.NotEvaluated;
    }
}
