using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace NXDiagnostic.Hardware.Driver;

/// <summary>The official PawnIO installer carried inside the program, checked before use.</summary>
public static class PawnIoInstaller
{
    public const string Sha256 = "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032";
    public static readonly Version Version = new(2, 2, 0);

    private const string FileName = "PawnIO_setup.exe";

    public static Stream OpenEmbedded() =>
        typeof(PawnIoInstaller).Assembly.GetManifestResourceStream(FileName)
        ?? throw new InvalidOperationException("The PawnIO installer is missing from this build.");

    /// <summary>Runs <paramref name="use"/> with a verified copy that nobody but an administrator could have altered.</summary>
    public static T WithVerifiedCopy<T>(Func<string, T> use)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", $"NXDiagnostic-{Guid.NewGuid():N}");
        AdministratorsOnly().CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, FileName);
            using (var source = OpenEmbedded())
            using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                source.CopyTo(target);

            // Held open without sharing writes: what was verified is what runs.
            using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Verify(hold, path);
            return use(path);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public static void Verify(Stream content, string path)
    {
        if (Convert.ToHexStringLower(SHA256.HashData(content)) != Sha256)
            throw new InvalidDataException("The PawnIO installer does not match the expected file.");
        if (!Authenticode.IsTrusted(path))
            throw new InvalidDataException("The PawnIO installer's digital signature is not valid.");
    }

    private static DirectorySecurity AdministratorsOnly()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var account in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
        {
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(account, null), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }

        return security;
    }
}
