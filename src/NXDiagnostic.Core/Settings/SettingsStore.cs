using System.Text.Json;
using System.Text.Json.Serialization;
using NXDiagnostic.Core.Alerts;

namespace NXDiagnostic.Core.Settings;

/// <param name="StartingSensors">Still true at launch: the program died while starting sensors on this PC.</param>
/// <param name="DriverInstalledHere">This program, and not another, installed the driver on this PC.</param>
public sealed record MachineState(bool StartingSensors = false, bool DriverInstalledHere = false);

/// <summary>What does not change from one client to the next.</summary>
public sealed record ReportDefaults(string Technician = "", string? LogoPath = null, bool HidePersonalData = false);

public sealed record Preferences
{
    public const int MinInterval = 1;
    public const int MaxInterval = 10;

    /// <summary>Time between readings.</summary>
    public int IntervalSeconds { get; init; } = 2;

    public AlertThresholds Alerts { get; init; } = new();
}

public sealed record SettingsFile
{
    public Preferences Preferences { get; set; } = new();

    public ReportDefaults Report { get; set; } = new();

    /// <summary>One entry per PC, because the program travels on a USB drive.</summary>
    public Dictionary<string, MachineState> Machines { get; init; } = [];
}

[JsonSerializable(typeof(SettingsFile))]
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class SettingsJson : JsonSerializerContext;

/// <summary>Settings next to the executable. If they cannot be read or written, the program works without remembering.</summary>
public sealed class SettingsStore
{
    private readonly string _path;
    private readonly string _machineId;
    private readonly Action<string, Exception>? _onError;
    private readonly Lock _gate = new();
    private readonly SettingsFile _settings;

    public SettingsStore(string path, string machineId, Action<string, Exception>? onError = null)
    {
        _path = path;
        _machineId = machineId;
        _onError = onError;
        _settings = Load();
    }

    public MachineState Machine
    {
        get { lock (_gate) return _settings.Machines.GetValueOrDefault(_machineId) ?? new MachineState(); }
    }

    public void UpdateMachine(Func<MachineState, MachineState> change)
    {
        lock (_gate)
        {
            var before = Machine;
            var after = change(before);
            if (after == before)
                return;

            _settings.Machines[_machineId] = after;
            Save();
        }
    }

    public ReportDefaults Report
    {
        get { lock (_gate) return _settings.Report; }
    }

    public void UpdateReport(ReportDefaults report)
    {
        lock (_gate)
        {
            if (report == _settings.Report)
                return;

            _settings.Report = report;
            Save();
        }
    }

    public Preferences Preferences
    {
        get { lock (_gate) return _settings.Preferences; }
    }

    public void UpdatePreferences(Func<Preferences, Preferences> change)
    {
        lock (_gate)
        {
            var after = change(_settings.Preferences);
            if (after == _settings.Preferences)
                return;

            _settings.Preferences = after;
            Save();
        }
    }

    private static Preferences Repair(Preferences? saved) => new()
    {
        IntervalSeconds = saved?.IntervalSeconds is >= Preferences.MinInterval and <= Preferences.MaxInterval and var seconds
            ? seconds
            : new Preferences().IntervalSeconds,
        Alerts = ThresholdRule.Repair(saved?.Alerts),
    };

    private SettingsFile Load()
    {
        try
        {
            var saved = File.Exists(_path)
                ? JsonSerializer.Deserialize(File.ReadAllBytes(_path), SettingsJson.Default.SettingsFile)
                : null;
            // A file from another version can lack whole parts, which arrive as null whatever the defaults say.
            return new SettingsFile { Preferences = Repair(saved?.Preferences), Report = saved?.Report ?? new(), Machines = saved?.Machines ?? [] };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _onError?.Invoke("Settings", ex);
            return new SettingsFile();
        }
    }

    private void Save()
    {
        var temporary = _path + ".tmp";
        try
        {
            // Written apart, forced to disk and then swapped in: a sudden power-off cannot leave half a file.
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, _settings, SettingsJson.Default.SettingsFile);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _onError?.Invoke("Settings", ex);
        }
    }
}
