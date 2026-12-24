using System.Management;
using EnumerationOptions = System.Management.EnumerationOptions;

namespace NXDiagnostic.Hardware.Wmi;

/// <summary>Read-only WMI access.</summary>
public sealed class WmiReader : IWmiReader
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    public IReadOnlyList<WmiRow> Query(string scope, string className, params string[] properties)
    {
        var options = new EnumerationOptions { ReturnImmediately = true, Rewindable = false, Timeout = Timeout };
        using var searcher = new ManagementObjectSearcher(
            new ManagementScope(scope), new SelectQuery(className, null, properties), options);
        using var results = searcher.Get();

        var rows = new List<WmiRow>();
        foreach (var item in results)
        {
            using (item)
                rows.Add(new WmiRow(properties.ToDictionary(p => p, p => (object?)item[p])));
        }

        return rows;
    }
}
