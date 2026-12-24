using System.Collections;
using System.Globalization;
using System.Management;
using NXDiagnostic.Core.Formatting;

namespace NXDiagnostic.Hardware.Wmi;

/// <summary>One WMI object. Missing, null or malformed values read as null.</summary>
public sealed class WmiRow(IReadOnlyDictionary<string, object?> values)
{
    /// <summary>Text without manufacturer filler.</summary>
    public string? Text(string name) => ValueCleaner.Clean(Raw(name) as string);

    public uint? UInt32(string name) => ToUInt64(Raw(name)) is { } v and <= uint.MaxValue ? (uint)v : null;

    public ulong? UInt64(string name) => ToUInt64(Raw(name));

    public bool? Bool(string name) => Raw(name) as bool?;

    public DateTime? DateUtc(string name)
    {
        if (Raw(name) is not string { Length: > 0 } text)
            return null;

        try
        {
            return ManagementDateTimeConverter.ToDateTime(text).ToUniversalTime();
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public IReadOnlyList<ulong> Numbers(string name) =>
        Raw(name) is Array array ? [.. array.Cast<object?>().Select(ToUInt64).OfType<ulong>()] : [];

    public IReadOnlyList<string> Texts(string name) =>
        Raw(name) is string[] texts ? [.. texts.Select(ValueCleaner.Clean).OfType<string>()] : [];

    /// <summary>Text stored as a zero-terminated array of character codes, as monitors do.</summary>
    public string? CharArray(string name) =>
        ValueCleaner.Clean(string.Concat(Numbers(name).TakeWhile(c => c is > 0 and <= char.MaxValue).Select(c => (char)c)));

    private object? Raw(string name) => values.GetValueOrDefault(name);

    private static ulong? ToUInt64(object? value)
    {
        if (value is null or bool or IEnumerable and not string)
            return null;

        try
        {
            return Convert.ToUInt64(value, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
        {
            return null;
        }
    }
}
