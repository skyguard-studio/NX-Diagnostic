using System.ComponentModel;
using System.Diagnostics;
using NXDiagnostic.Core.Access;
using NXDiagnostic.Hardware.Native;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware.Driver;

public sealed class PawnIoDriver(IRegistryReader registry, IWmiReader wmi, Action<string, Exception>? onError = null) : IDriverManager
{
    private const string UninstallKey = @"Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";
    private const int Success = 0;
    private const int RestartRequired = 3010;
    private const int RestartInitiated = 1641;
    private static readonly Version Minimum = new(2, 0);
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(3);

    public Version? InstalledVersion => Version.TryParse(Registered("DisplayVersion"), out var version) ? version : null;

    public DriverStatus Status => InstalledVersion switch
    {
        null => DriverStatus.NotInstalled,
        var version when version < Minimum => DriverStatus.Outdated,
        _ => DriverStatus.Installed,
    };

    public DriverResult Install() => Guarded(() =>
    {
        // The official installer refuses to replace very old versions.
        if (Status == DriverStatus.Outdated && Uninstall() is { Outcome: not DriverOutcome.Done } blocked)
            return blocked;

        var code = PawnIoInstaller.WithVerifiedCopy(path => Run(path, "-install -silent"));
        return Result(code, () => InstalledVersion is not null);
    });

    public DriverResult Uninstall() => Guarded(() =>
    {
        var command = Registered("QuietUninstallString") ?? Registered("UninstallString");
        if (Split(command) is not var (path, arguments))
            return new DriverResult(DriverOutcome.Failed, -1);

        if (!arguments.Contains("-silent", StringComparison.OrdinalIgnoreCase))
            arguments += " -silent";
        return AfterRemoval(Result(Run(path, arguments), () => InstalledVersion is null), TimeSpan.FromSeconds(5));
    });

    /// <summary>The uninstaller reports success even when Windows had to leave a driver in use loaded until the next start.</summary>
    public DriverResult AfterRemoval(DriverResult result, TimeSpan patience) =>
        result.Outcome == DriverOutcome.Done && !SpinWait.SpinUntil(() => !IsLoaded(), patience)
            ? new DriverResult(DriverOutcome.RestartRequired, RestartRequired)
            : result;

    private bool IsLoaded() => wmi.Query(WmiScope.Cim, "Win32_SystemDriver", "Name", "State")
        .Any(d => d.Text("Name") == "PawnIO" && d.Text("State") != "Stopped");

    /// <summary>Separates the program from its arguments in an uninstall command.</summary>
    public static (string Path, string Arguments)? Split(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return null;

        command = command.Trim();
        if (command[0] == '"')
        {
            var end = command.IndexOf('"', 1);
            return end > 1 ? (command[1..end], command[(end + 1)..].Trim()) : null;
        }

        var exe = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? (command[..(exe + 4)], command[(exe + 4)..].Trim()) : null;
    }

    private static DriverResult Result(int code, Func<bool> confirmed) => code switch
    {
        RestartRequired or RestartInitiated => new DriverResult(DriverOutcome.RestartRequired, code),
        // Do not take the installer's word for it; the uninstaller may finish its cleanup a moment after closing.
        Success when SpinWait.SpinUntil(confirmed, TimeSpan.FromSeconds(5)) => new DriverResult(DriverOutcome.Done, code),
        _ => new DriverResult(DriverOutcome.Failed, code),
    };

    private DriverResult Guarded(Func<DriverResult> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            onError?.Invoke("PawnIO", ex);
            return new DriverResult(DriverOutcome.Failed, ex is Win32Exception { NativeErrorCode: var code } ? code : -1);
        }
    }

    private static int Run(string path, string arguments)
    {
        // The shell asks for administrator rights if they are missing.
        using var process = Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = true, Verb = "runas" })
            ?? throw new InvalidOperationException("The installer did not start.");
        // Never killed: interrupting a driver installation halfway is worse than waiting.
        return process.WaitForExit(Limit) ? process.ExitCode : throw new TimeoutException("The installer is still running.");
    }

    private string? Registered(string name) =>
        registry.LocalMachine($@"SOFTWARE\{UninstallKey}", name) as string
        ?? registry.LocalMachine($@"SOFTWARE\WOW6432Node\{UninstallKey}", name) as string;
}
