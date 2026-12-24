using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Core.Settings;

namespace NXDiagnostic.App.ViewModels;

public sealed record IntervalOption(int Seconds)
{
    public override string ToString() => Text;

    public string Text => Seconds == 1 ? Strings.Interval_One : string.Format(Strings.Interval_Format, Seconds);
}

/// <summary>What the technician can adjust. Every valid change applies and is saved at once.</summary>
public sealed partial class PreferencesViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly Action<TimeSpan> _applyInterval;

    public PreferencesViewModel(SettingsStore settings, Action<TimeSpan> applyInterval)
    {
        _settings = settings;
        _applyInterval = applyInterval;

        var seconds = settings.Preferences.IntervalSeconds;
        Intervals = [.. new[] { 1, 2, 3, 5, 10 }.Append(seconds).Distinct().Order().Select(s => new IntervalOption(s))];
        Interval = Intervals.First(o => o.Seconds == seconds);
        Limits = [.. ThresholdRule.All.Select(rule => new LimitViewModel(rule, settings))];
    }

    public IReadOnlyList<IntervalOption> Intervals { get; }

    [ObservableProperty]
    public partial IntervalOption Interval { get; set; }

    public IReadOnlyList<LimitViewModel> Limits { get; }

    partial void OnIntervalChanged(IntervalOption value)
    {
        _settings.UpdatePreferences(p => p with { IntervalSeconds = value.Seconds });
        _applyInterval(TimeSpan.FromSeconds(value.Seconds));
    }

    [RelayCommand]
    private void RestoreLimits()
    {
        // Saved once for all of them.
        _settings.UpdatePreferences(p => p with { Alerts = new AlertThresholds() });
        foreach (var limit in Limits)
            limit.Restore();
    }
}

public sealed partial class LimitViewModel : ObservableObject
{
    private readonly ThresholdRule _rule;
    private readonly SettingsStore _settings;
    private bool _loading;

    public LimitViewModel(ThresholdRule rule, SettingsStore settings)
    {
        _rule = rule;
        _settings = settings;
        Load(rule.Get(settings.Preferences.Alerts));
    }

    public string Name => string.Format(Strings.Limit_NameFormat, _rule.Name, _rule.Kind == SensorKind.Temperature ? "°C" : "%");

    public string WarningName => string.Format(Strings.SubjectFormat, Name, Strings.Level_Warning);

    public string CriticalName => string.Format(Strings.SubjectFormat, Name, Strings.Level_Critical);

    public double Min => _rule.Min;

    public double Max => _rule.Max;

    public bool HasCritical => _rule.HasCritical;

    [ObservableProperty]
    public partial double? Warning { get; set; }

    [ObservableProperty]
    public partial double? Critical { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    public void Restore()
    {
        Load(_rule.Default);
        Apply();
    }

    partial void OnWarningChanged(double? value) => Apply();

    partial void OnCriticalChanged(double? value) => Apply();

    private void Load(Limits limits)
    {
        _loading = true;
        Warning = limits.Warning;
        Critical = limits.Critical;
        _loading = false;
    }

    private void Apply()
    {
        if (_loading)
            return;

        var limits = Warning is { } warning && (Critical is not null || !HasCritical) ? new Limits(warning, Critical) : null;
        if (limits is null || !_rule.IsValid(limits))
        {
            var inUse = _rule.Get(_settings.Preferences.Alerts);
            Error = string.Format(
                !HasCritical ? Strings.Limit_ErrorRangeFormat : _rule.LowerIsWorse ? Strings.Limit_ErrorLowerFormat : Strings.Limit_ErrorHigherFormat,
                inUse.Warning, inUse.Critical, Min, Max);
            return;
        }

        Error = null;
        _settings.UpdatePreferences(p => p with { Alerts = _rule.Set(p.Alerts, limits) });
    }
}
