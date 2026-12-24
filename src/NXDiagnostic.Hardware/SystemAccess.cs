using NXDiagnostic.Hardware.Native;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware;

/// <summary>Everything the providers may read. No member can change the system.</summary>
public sealed record SystemAccess(
    IWmiReader Wmi, IRegistryReader Registry, ITpmReader Tpm, Action<string, Exception>? Warn = null)
{
    /// <summary>For complementary data: a failure is logged and the rest of the section still shows.</summary>
    public IReadOnlyList<WmiRow> Optional(string scope, string className, params string[] properties)
    {
        try
        {
            return Wmi.Query(scope, className, properties);
        }
        catch (Exception ex)
        {
            Warn?.Invoke(className, ex);
            return [];
        }
    }
}
