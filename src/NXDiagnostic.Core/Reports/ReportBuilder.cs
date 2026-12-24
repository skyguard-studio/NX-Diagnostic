using System.Globalization;
using System.Text;
using System.Xml;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Formatting;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;

namespace NXDiagnostic.Core.Reports;

/// <summary>Decides what the report says. How it looks is up to each writer.</summary>
public static class ReportBuilder
{
    public static readonly TimeSpan ShortSession = TimeSpan.FromMinutes(5);

    public static ReportContent Build(ReportInput input)
    {
        var options = input.Options;
        var blocks = new List<ReportBlock>();

        Result(blocks, input.Assessment, input.Limits);
        if (options.IncludeInventory)
            Inventory(blocks, input.Inventory, options.HidePersonalData);
        if (options.IncludePerformance)
            Performance(blocks, input);
        if (options.IncludeDisks)
            Disks(blocks, input);
        if (options.IncludeAllSensors)
            AllSensors(blocks, input.Sensors);
        if (!string.IsNullOrWhiteSpace(options.Notes))
        {
            blocks.Add(new HeadingBlock(Strings.Report_Notes, 1));
            blocks.AddRange(options.Notes.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => new ParagraphBlock(line)));
        }

        Missing(blocks, input);

        ReportField[] header =
        [
            new(Strings.Report_Client, options.Client),
            new(Strings.Report_Technician, options.Technician),
            new(Strings.Report_Order, options.OrderNumber),
            new(Strings.Date, Format.DateAndTime(input.Created)!),
        ];
        return Clean(new ReportContent(
            Strings.Report_Title,
            options.HidePersonalData ? "" : ComputerName(input.Inventory) ?? "",
            [.. header.Where(f => !string.IsNullOrWhiteSpace(f.Value))],
            input.Logo,
            blocks,
            string.Format(Strings.Report_FooterFormat, input.Version)));
    }

    /// <summary>File name without extension.</summary>
    public static string SuggestName(IReadOnlyList<InventorySection> inventory, bool hidePersonalData, DateTime created)
    {
        var date = created.ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture);
        var computer = hidePersonalData ? null : ComputerName(inventory);
        if (computer is not null)
            computer = string.Concat(computer.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
        return string.IsNullOrEmpty(computer) ? $"NXDiagnostic_{date}" : $"NXDiagnostic_{computer}_{date}";
    }

    private static string? ComputerName(IReadOnlyList<InventorySection> inventory) =>
        inventory.FirstOrDefault(s => s.Kind == SectionKind.System)?.Groups.SelectMany(g => g.Items)
            .FirstOrDefault(i => i.Label == Strings.ComputerName)?.Value;

    public static string ResultTitle(AlertLevel? worst) => worst switch
    {
        AlertLevel.Critical => Strings.Result_Critical,
        AlertLevel.Warning => Strings.Result_Warning,
        _ => Strings.Result_None,
    };

    public static string SkippedText(int count) => count switch
    {
        0 => Strings.Skipped_None,
        1 => Strings.Skipped_One,
        _ => string.Format(Strings.Skipped_Format, count),
    };

    private static void Result(List<ReportBlock> blocks, Assessment assessment, AlertThresholds? limits)
    {
        blocks.Add(new HeadingBlock(Strings.Report_Result, 1));
        blocks.Add(new ResultBlock(assessment.Worst, ResultTitle(assessment.Worst), SkippedText(assessment.NotEvaluated.Count)));
        if (assessment.Alerts.Count > 0)
        {
            blocks.Add(new TableBlock([Strings.Column_Level, Strings.Column_Component, Strings.Column_Detail], [2, 4, 9], 3,
                [.. assessment.Alerts.Select(a => (string[])[LevelName(a.Level), a.Subject, a.Message])]));
        }

        blocks.Add(new ParagraphBlock(Strings.Report_LimitsNote, Muted: true));
        // Without this, "no alerts" could just mean that someone raised the limits.
        if (limits is not null && ThresholdRule.DescribeChanges(limits) is { } changes)
            blocks.Add(new ParagraphBlock(string.Format(Strings.Report_CustomLimitsFormat, changes), Muted: true));
    }

    public static string LevelName(AlertLevel level) => level == AlertLevel.Critical ? Strings.Level_Critical : Strings.Level_Warning;

    private static void Inventory(List<ReportBlock> blocks, IReadOnlyList<InventorySection> inventory, bool hide)
    {
        blocks.Add(new HeadingBlock(Strings.Report_Inventory, 1));
        if (hide)
            blocks.Add(new ParagraphBlock(Strings.Report_HiddenNote, Muted: true));

        foreach (var section in inventory.Where(s => s.Status == SectionStatus.Ok))
        {
            var groups = section.Groups
                .Select(g => (g.Title, Fields: g.Items.Where(i => i.Value is not null && !(hide && i.IsSensitive))
                    .Select(i => new ReportField(i.Label, i.Value!)).ToList()))
                .Where(g => g.Fields.Count > 0)
                .ToList();
            if (groups.Count == 0)
                continue;

            blocks.Add(new HeadingBlock(SectionName(section.Kind), 2));
            foreach (var (title, fields) in groups)
            {
                if (title is not null)
                    fields.Insert(0, new ReportField(title, ""));
                blocks.Add(new FieldsBlock(fields));
            }
        }
    }

    private static void Performance(List<ReportBlock> blocks, ReportInput input)
    {
        blocks.Add(new HeadingBlock(Strings.Report_Performance, 1));
        blocks.Add(new ParagraphBlock(string.Format(Strings.Report_DurationFormat, Duration(input.Duration))));
        if (input.Duration < ShortSession)
            blocks.Add(new ParagraphBlock(Strings.Report_ShortSession));

        var main = input.Sensors.Where(IsMain).ToList();
        if (main.Count > 0)
            blocks.Add(SensorTable(main));
        blocks.AddRange(input.Charts.Select(c => new ChartBlock(c)));
    }

    /// <summary>The readings a client can make sense of. The full list is optional.</summary>
    private static bool IsMain(SensorSnapshot sensor) => sensor.Info switch
    {
        { Hardware: HardwareKind.Network } => sensor.Max > 0,
        { Hardware: HardwareKind.Disk } => sensor.Info.Role is SensorRole.TotalLoad or SensorRole.DiskRead or SensorRole.DiskWrite or SensorRole.MainTemperature,
        { Role: not SensorRole.None } => true,
        { Kind: SensorKind.Fan } => sensor.Max > 0,
        _ => sensor.Info.Kind is SensorKind.Temperature or SensorKind.Power,
    };

    private static void Disks(List<ReportBlock> blocks, ReportInput input)
    {
        if (input.Storage is not { Disks.Count: > 0 } storage)
            return;

        blocks.Add(new HeadingBlock(Strings.Report_Disks, 1));
        foreach (var disk in storage.Disks)
        {
            var fields = new List<ReportField>
            {
                new(disk.Name, ""),
                new(Strings.HealthPerWindows, disk.Health switch
                {
                    DiskHealth.Healthy => Strings.HealthHealthy,
                    DiskHealth.Warning => Strings.HealthWarning,
                    DiskHealth.Unhealthy => Strings.HealthUnhealthy,
                    _ => Strings.NotAvailable,
                }),
            };
            foreach (var role in new[]
            {
                SensorRole.MainTemperature, SensorRole.LifeRemaining, SensorRole.ReallocatedSectors, SensorRole.PendingSectors,
                SensorRole.PowerOnHours, SensorRole.DataWritten,
            })
            {
                if (input.Sensors.FirstOrDefault(s => s.Info.Role == role && AlertEvaluator.BelongsTo(s, disk)) is not { Current: { } value } sensor)
                    continue;
                fields.Add(role == SensorRole.MainTemperature
                    ? new ReportField(Strings.Report_TemperatureNowMax,
                        $"{Format.Sensor(sensor.Info.Kind, value)} / {Format.Sensor(sensor.Info.Kind, sensor.Max)}")
                    : new ReportField(sensor.Info.Name, Format.Sensor(sensor.Info.Kind, value)));
            }

            blocks.Add(new FieldsBlock(fields));
        }
    }

    private static void AllSensors(List<ReportBlock> blocks, IReadOnlyList<SensorSnapshot> sensors)
    {
        blocks.Add(new HeadingBlock(Strings.Report_AllSensors, 1));
        blocks.Add(SensorTable(sensors));
    }

    private static TableBlock SensorTable(IReadOnlyList<SensorSnapshot> sensors) => new(
        [Strings.Column_Component, Strings.Column_Sensor, Strings.Column_Min, Strings.Column_Average, Strings.Column_Max], [5, 4.6, 2.2, 2.2, 2.2], 2,
        [.. sensors.OrderBy(s => s.Info.Hardware).ThenBy(s => s.Info.DeviceId, StringComparer.Ordinal).ThenBy(s => s.Info.Kind).Select(s => (string[])
        [
            s.Info.DeviceName,
            SensorName(s.Info),
            Format.Sensor(s.Info.Kind, s.Min),
            Format.Sensor(s.Info.Kind, s.Average),
            Format.Sensor(s.Info.Kind, s.Max),
        ])]);

    private static string SensorName(SensorInfo sensor) => sensor.Role switch
    {
        SensorRole.TotalLoad => Strings.Sensor_Usage,
        SensorRole.MainTemperature => Strings.Kind_Temperature,
        _ when sensor.Kind == SensorKind.Other => sensor.Name,
        _ => $"{sensor.Name} ({KindName(sensor.Kind)})",
    };

    private static void Missing(List<ReportBlock> blocks, ReportInput input)
    {
        var rows = input.Assessment.NotEvaluated.Select(n => (string[])[n.Subject, n.Reason]).ToList();
        if (input.Options.IncludeInventory)
        {
            foreach (var section in input.Inventory)
            {
                if (section.Status is SectionStatus.Failed or SectionStatus.TimedOut)
                    rows.Add([SectionName(section.Kind), section.Message ?? Strings.SectionFailed]);

                var labels = section.Groups.SelectMany(g => g.Items).Where(i => i.Value is null).Select(i => i.Label).Distinct().ToList();
                if (labels.Count > 0)
                    rows.Add([string.Format(Strings.SubjectFormat, SectionName(section.Kind), string.Join(", ", labels)), Strings.Reason_NotReported]);
            }
        }

        if (rows.Count == 0)
            return;
        blocks.Add(new HeadingBlock(Strings.Report_Missing, 1));
        blocks.Add(new TableBlock([Strings.Column_Data, Strings.Column_Reason], [8, 7], 2, rows));
    }

    private static string SectionName(SectionKind kind) => Strings.ResourceManager.GetString($"Section_{kind}", Strings.Culture) ?? kind.ToString();

    private static string KindName(SensorKind kind) =>
        (Strings.ResourceManager.GetString($"Kind_{kind}", Strings.Culture) ?? kind.ToString()).ToLower(CultureInfo.GetCultureInfo("es"));

    public static string Duration(TimeSpan time) =>
        time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min"
        : time.TotalMinutes >= 1 ? $"{time.Minutes} min"
        : $"{time.Seconds} s";

    private static ReportContent Clean(ReportContent content) => content with
    {
        Subtitle = Clean(content.Subtitle),
        Header = [.. content.Header.Select(Clean)],
        Blocks = [.. content.Blocks.Select(block => block switch
        {
            ParagraphBlock p => p with { Text = Clean(p.Text) },
            FieldsBlock f => new FieldsBlock([.. f.Fields.Select(Clean)]),
            TableBlock t => t with { Rows = [.. t.Rows.Select(row => (string[])[.. row.Select(Clean)])] },
            _ => block,
        })],
    };

    private static ReportField Clean(ReportField field) => new(Clean(field.Label), Clean(field.Value));

    /// <summary>Pasted text or a careless manufacturer can bring characters that a Word file cannot hold.</summary>
    private static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (i + 1 < text.Length && char.IsSurrogatePair(text[i], text[i + 1]))
                clean.Append(text[i]).Append(text[++i]);
            else if (text[i] == '\t')
                clean.Append(' ');
            else if (XmlConvert.IsXmlChar(text[i]) && !char.IsControl(text[i]))
                clean.Append(text[i]);
        }

        return clean.ToString();
    }
}
