namespace NXDiagnostic.Core.Access;

public enum DriverStatus { NotInstalled, Outdated, Installed }

public enum AccessAdvice { None, SafeMode, EnableDriver, UpdateDriver, RunAsAdministrator, DriverWithoutData }

/// <summary>Decides the one thing worth telling the user about missing sensors.</summary>
public static class AccessAdvisor
{
    public static AccessAdvice Evaluate(bool safeMode, bool elevated, DriverStatus driver, bool sensorsReady, bool hasCpuTemperature)
    {
        if (safeMode)
            return AccessAdvice.SafeMode;
        if (!sensorsReady || hasCpuTemperature)
            return AccessAdvice.None;

        return driver switch
        {
            DriverStatus.NotInstalled => AccessAdvice.EnableDriver,
            DriverStatus.Outdated => AccessAdvice.UpdateDriver,
            _ => elevated ? AccessAdvice.DriverWithoutData : AccessAdvice.RunAsAdministrator,
        };
    }
}
