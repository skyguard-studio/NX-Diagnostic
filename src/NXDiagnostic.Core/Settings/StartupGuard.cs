namespace NXDiagnostic.Core.Settings;

/// <summary>Leaves a mark on disk while sensors start, so a crash or a frozen PC is noticed at the next launch.</summary>
public sealed class StartupGuard(SettingsStore settings)
{
    /// <summary>How long the sensors must work before the start counts as good.</summary>
    public static readonly TimeSpan StableAfter = TimeSpan.FromSeconds(20);

    public bool PreviousStartFailed { get; } = settings.Machine.StartingSensors;

    public void Begin() => settings.UpdateMachine(m => m with { StartingSensors = true });

    public void Completed() => settings.UpdateMachine(m => m with { StartingSensors = false });
}
