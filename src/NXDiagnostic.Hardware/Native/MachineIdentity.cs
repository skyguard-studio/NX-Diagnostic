using System.Security.Cryptography;
using System.Text;

namespace NXDiagnostic.Hardware.Native;

public static class MachineIdentity
{
    /// <summary>Tells PCs apart in the settings file without writing down anything that identifies them.</summary>
    public static string Get(IRegistryReader registry)
    {
        var id = registry.LocalMachine(@"SOFTWARE\Microsoft\Cryptography", "MachineGuid") as string ?? Environment.MachineName;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("NXDiagnostic:" + id)))[..16];
    }
}
