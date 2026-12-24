using NXDiagnostic.Core.Access;

namespace NXDiagnostic.Hardware.Driver;

public enum DriverOutcome { Done, RestartRequired, Failed }

/// <param name="Code">Windows error code, or -1 when the failure was not Windows'.</param>
public sealed record DriverResult(DriverOutcome Outcome, int Code);

/// <summary>Installing and removing need administrator rights. Neither is ever called without the user's confirmation.</summary>
public interface IDriverManager
{
    Version? InstalledVersion { get; }

    DriverStatus Status { get; }

    DriverResult Install();

    /// <summary>The driver cannot be removed while in use: call it from a process that never opened the sensors.</summary>
    DriverResult Uninstall();
}
