using NXDiagnostic.Core.Alerts;

namespace NXDiagnostic.Reports;

/// <summary>Look shared by both formats. Colors are RRGGBB.</summary>
internal static class ReportStyle
{
    public const string Font = "Segoe UI";
    public const string Ink = "14101F";
    public const string Muted = "5B6773";
    public const string Accent = "6320EE";
    public const string Rule = "D5DBE1";
    public const string Shade = "F4F1FB";

    public const double PageWidthCm = 21, PageHeightCm = 29.7, MarginCm = 2;
    public const double ContentWidthCm = PageWidthCm - 2 * MarginCm;
    public const double LabelWidthCm = 5.5;
    /// <summary>A part with up to this many lines is never split between pages.</summary>
    public const int KeepTogetherRows = 12;

    public const double LogoHeightCm = 2.2, LogoMaxWidthCm = 5;

    /// <summary>No alerts gets a neutral color: green would promise more than was checked.</summary>
    public static string LevelColor(AlertLevel? level) => level switch
    {
        AlertLevel.Critical => "C62828",
        AlertLevel.Warning => "E09100",
        _ => Accent,
    };

    public static (double Width, double Height) LogoSize(double aspectRatio)
    {
        var width = Math.Min(LogoMaxWidthCm, LogoHeightCm * aspectRatio);
        return (width, width / aspectRatio);
    }
}
