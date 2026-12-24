namespace NXDiagnostic.App.Services;

public sealed record LaunchOptions(bool SafeMode = false, bool InstallDriver = false, bool RemoveDriver = false, int? WaitFor = null)
{
    public const string SafeModeFlag = "--safe-mode";
    public const string InstallDriverFlag = "--install-driver";
    public const string RemoveDriverFlag = "--remove-driver";
    public const string WaitForFlag = "--wait-for";

    /// <summary>The driver flags only open the confirmation; they never act on their own.</summary>
    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        var wait = args.ToList().IndexOf(WaitForFlag);
        return new LaunchOptions(
            args.Contains(SafeModeFlag),
            args.Contains(InstallDriverFlag),
            args.Contains(RemoveDriverFlag),
            wait >= 0 && wait + 1 < args.Count && int.TryParse(args[wait + 1], out var id) ? id : null);
    }
}
