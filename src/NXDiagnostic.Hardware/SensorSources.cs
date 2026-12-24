using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Hardware.Sensors;
using NXDiagnostic.Hardware.Wmi;

namespace NXDiagnostic.Hardware;

public static class SensorSources
{
    public static IReadOnlyList<ISensorSource> CreateDefault(TimeProvider time, bool safeMode = false) =>
        [safeMode ? new WindowsLoadSource() : new LibreHardwareSource(), new DiskActivitySource(new WmiReader()), new NetworkActivitySource(new WmiReader(), time)];
}
