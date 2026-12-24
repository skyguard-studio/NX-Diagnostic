using Microsoft.Win32;

namespace NXDiagnostic.Hardware.Native;

public interface IRegistryReader
{
    object? LocalMachine(string subKey, string valueName);
}

public sealed class RegistryReader : IRegistryReader
{
    public object? LocalMachine(string subKey, string valueName)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = root.OpenSubKey(subKey, writable: false);
        return key?.GetValue(valueName);
    }
}
