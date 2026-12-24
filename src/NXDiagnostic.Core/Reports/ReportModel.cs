using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Core.Reports;

/// <summary>What the technician fills in or chooses.</summary>
public sealed record ReportOptions
{
    public string Client { get; init; } = "";

    public string Technician { get; init; } = "";

    public string OrderNumber { get; init; } = "";

    public string Notes { get; init; } = "";

    public bool HidePersonalData { get; init; }

    public bool IncludeInventory { get; init; } = true;

    public bool IncludePerformance { get; init; } = true;

    public bool IncludeDisks { get; init; } = true;

    public bool IncludeAllSensors { get; init; }
}

/// <param name="Png">Picture with a white background.</param>
/// <param name="AspectRatio">Width divided by height.</param>
public sealed record ReportImage(byte[] Png, double AspectRatio);

public sealed record ReportChart(string Title, ReportImage Image);

public sealed record ReportInput(
    ReportOptions Options,
    DateTime Created,
    string Version,
    TimeSpan Duration,
    IReadOnlyList<InventorySection> Inventory,
    IReadOnlyList<SensorSnapshot> Sensors,
    StorageStatus? Storage,
    Assessment Assessment,
    IReadOnlyList<ReportChart> Charts,
    ReportImage? Logo = null, AlertThresholds? Limits = null);

public sealed record ReportField(string Label, string Value);

/// <summary>The same blocks become the PDF and the Word document.</summary>
public abstract record ReportBlock;

/// <param name="Level">1 for a section, 2 for a component.</param>
public sealed record HeadingBlock(string Text, int Level) : ReportBlock;

public sealed record ParagraphBlock(string Text, bool Muted = false) : ReportBlock;

public sealed record FieldsBlock(IReadOnlyList<ReportField> Fields) : ReportBlock;

/// <param name="Widths">Relative width of each column.</param>
/// <param name="FirstNumeric">Columns from this one on are aligned to the right.</param>
public sealed record TableBlock(
    IReadOnlyList<string> Columns, IReadOnlyList<double> Widths, int FirstNumeric, IReadOnlyList<IReadOnlyList<string>> Rows) : ReportBlock;

/// <param name="Level">Null means no alerts.</param>
public sealed record ResultBlock(AlertLevel? Level, string Title, string Detail) : ReportBlock;

public sealed record ChartBlock(ReportChart Chart) : ReportBlock;

public sealed record ReportContent(
    string Title, string Subtitle, IReadOnlyList<ReportField> Header, ReportImage? Logo, IReadOnlyList<ReportBlock> Blocks, string Footer);
