using System.Runtime.InteropServices;

namespace NXDiagnostic.Hardware.Native;

public enum TpmStatus { Unknown, NotFound, Version12, Version20 }

public interface ITpmReader
{
    TpmStatus GetStatus();
}

/// <summary>Uses TPM Base Services because the WMI class requires administrator rights.</summary>
public sealed class TpmReader : ITpmReader
{
    private const uint Success = 0;
    private const uint TpmNotFound = 0x8028400F;

    public TpmStatus GetStatus()
    {
        var result = Tbsi_GetDeviceInfo((uint)Marshal.SizeOf<TpmDeviceInfo>(), out var info);
        return (result, info.TpmVersion) switch
        {
            (Success, 1) => TpmStatus.Version12,
            (Success, 2) => TpmStatus.Version20,
            (TpmNotFound, _) => TpmStatus.NotFound,
            _ => TpmStatus.Unknown,
        };
    }

    [DllImport("tbs.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint Tbsi_GetDeviceInfo(uint size, out TpmDeviceInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct TpmDeviceInfo
    {
        public uint StructVersion;
        public uint TpmVersion;
        public uint InterfaceType;
        public uint ImplementationRevision;
    }
}
