namespace NXDiagnostic.Core.Formatting;

/// <summary>Drops the filler text many manufacturers leave in the firmware.</summary>
public static class ValueCleaner
{
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Default string", "To be filled by O.E.M", "To be filled by OEM", "Unknown", "Undefined", "None", "N/A",
        "Not Applicable", "Not Available", "Not Specified", "INVALID", "OEM", "O.E.M", "Empty",
        "System Serial Number", "System Product Name", "System manufacturer", "System Version", "System SKU",
        "Base Board Serial Number", "Chassis Serial Number", "SKU", "Serial Number", "123456789", "0123456789",
    };

    public static string? Clean(string? raw)
    {
        var text = raw?.Trim('\0', ' ', '\t', '\r', '\n');
        if (string.IsNullOrEmpty(text) || Placeholders.Contains(text.TrimEnd('.')))
            return null;

        return text.All(c => c is '0' or '.' or '-' or ' ' or ':') ? null : text;
    }
}
