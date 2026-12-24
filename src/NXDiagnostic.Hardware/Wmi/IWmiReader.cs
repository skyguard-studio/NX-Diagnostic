namespace NXDiagnostic.Hardware.Wmi;

public interface IWmiReader
{
    IReadOnlyList<WmiRow> Query(string scope, string className, params string[] properties);
}

public static class WmiScope
{
    public const string Cim = @"root\cimv2";
    public const string Wmi = @"root\wmi";
    public const string Storage = @"root\Microsoft\Windows\Storage";
    public const string StandardCim = @"root\StandardCimv2";
}
