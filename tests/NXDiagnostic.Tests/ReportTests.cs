using System.IO;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Reports;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Reports;
using PdfSharp.Pdf.IO;

namespace NXDiagnostic.Tests;

public class ReportTests
{
    private static readonly ReportImage Pixel = new(Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="), 2);

    private static ReportInput Input(ReportOptions? options = null, double minutes = 10)
    {
        InventorySection[] inventory =
        [
            new(SectionKind.System, SectionStatus.Ok, [new(null,
                [new(Strings.ComputerName, "PC-SECRETA", true), new(Strings.SerialNumber, "SERIE-123", true), new(Strings.Model, "Modelo X"), new(Strings.Family, null)])]),
            new(SectionKind.Disks, SectionStatus.Ok, [new("Disco A", [new(Strings.Capacity, "1 TB")])]),
            new(SectionKind.Network, SectionStatus.TimedOut, [], Strings.SectionTimedOut),
        ];
        SensorSnapshot[] sensors =
        [
            new(new("c/l", "c", "Ryzen", HardwareKind.Cpu, SensorKind.Load, "Total", SensorRole.TotalLoad), 12, 1, 80, 20, 9),
            new(new("c/k", "c", "Ryzen", HardwareKind.Cpu, SensorKind.Clock, "Core 1"), 4000, 3000, 4100, 3900, 9),
            new(new("d/t", "/ssd/0", "WD", HardwareKind.Disk, SensorKind.Temperature, "t", SensorRole.MainTemperature), 41, 40, 44, 42, 9, 43),
            new(new("d/h", "/ssd/0", "WD", HardwareKind.Disk, SensorKind.Other, Strings.Sensor_PowerOnHours, SensorRole.PowerOnHours), 1234, 1234, 1234, 1234, 9),
        ];
        var storage = new StorageStatus([new(0, "WD", DiskType.Ssd, DiskHealth.Warning)], new("C:", 3, 100));
        return new ReportInput(options ?? new ReportOptions(), new DateTime(2026, 12, 23, 9, 5, 0), "0.1.0", TimeSpan.FromMinutes(minutes), inventory, sensors,
            storage, AlertEvaluator.Evaluate(sensors, storage, new AlertThresholds(), new AccessState(false, false, DriverStatus.NotInstalled)),
            [new ReportChart("Uso", Pixel)], Pixel);
    }

    private static string AllText(ReportContent content) => string.Join('\n', content.Blocks.SelectMany(b => b switch
    {
        HeadingBlock h => [h.Text],
        ParagraphBlock p => [p.Text],
        FieldsBlock f => f.Fields.SelectMany(x => new[] { x.Label, x.Value }),
        TableBlock t => t.Rows.SelectMany(r => r),
        ResultBlock r => [r.Title, r.Detail],
        _ => Enumerable.Empty<string>(),
    }).Concat(content.Header.Select(h => h.Value)).Append(content.Subtitle));

    private static string WordText(byte[] file)
    {
        using var document = WordprocessingDocument.Open(new MemoryStream(file), false);
        return document.MainDocumentPart!.Document!.Body!.InnerText;
    }

    [Fact]
    public void Says_when_the_limits_were_changed()
    {
        Assert.DoesNotContain("límites distintos", AllText(ReportBuilder.Build(Input() with { Limits = new AlertThresholds() })));

        var text = AllText(ReportBuilder.Build(Input() with { Limits = new AlertThresholds { CpuTemperature = new(100, 110) } }));
        Assert.Contains("Temperatura del procesador: advertencia 100 °C, crítico 110 °C", text);
    }

    [Fact]
    public void Contains_the_result_the_sheet_and_what_is_missing()
    {
        var text = AllText(ReportBuilder.Build(Input()));

        Assert.Contains(Strings.Result_Critical, text);
        Assert.Contains("PC-SECRETA", text);
        Assert.Contains("41 °C / 44 °C", text);
        Assert.Contains("1234", text);
        Assert.Contains(Strings.SectionTimedOut, text);
        Assert.Contains(Strings.Family, text);
        Assert.Contains(Strings.Reason_NeedsDriver, text);
        Assert.DoesNotContain("Core 1", text);
        Assert.DoesNotContain(Strings.Report_ShortSession, text);
    }

    [Fact]
    public void Personal_data_can_be_hidden_everywhere()
    {
        var input = Input(new ReportOptions { HidePersonalData = true, IncludeAllSensors = true });
        var content = ReportBuilder.Build(input);

        foreach (var text in new[] { AllText(content), WordText(WordReportWriter.Write(content)), ReportBuilder.SuggestName(input.Inventory, true, input.Created) })
        {
            Assert.DoesNotContain("SECRETA", text);
            Assert.DoesNotContain("SERIE-123", text);
        }

        Assert.Contains("Core 1", AllText(content));
        Assert.Equal("NXDiagnostic_PC-SECRETA_2026-12-23_09-05", ReportBuilder.SuggestName(input.Inventory, false, input.Created));
    }

    [Fact]
    public void Short_sessions_are_flagged_and_sections_are_optional()
    {
        Assert.Contains(Strings.Report_ShortSession, AllText(ReportBuilder.Build(Input(minutes: 4.9))));

        var none = ReportBuilder.Build(Input(new ReportOptions { IncludeInventory = false, IncludePerformance = false, IncludeDisks = false }));
        Assert.Equal([Strings.Report_Result, Strings.Report_Missing], none.Blocks.OfType<HeadingBlock>().Select(h => h.Text));
    }

    [Fact]
    public void Word_file_is_valid_even_with_odd_characters()
    {
        var input = Input();
        InventorySection odd = new(SectionKind.Motherboard, SectionStatus.Ok, [new(null, [new(Strings.Model, "A\u0000\u0001\u000B <b>&\uD800 😀.")])]);
        var file = WordReportWriter.Write(ReportBuilder.Build(input with { Inventory = [.. input.Inventory, odd] }));

        using var document = WordprocessingDocument.Open(new MemoryStream(file), false);
        var errors = new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2019).Validate(document).Select(e => $"{e.Path?.XPath}: {e.Description}").ToList();
        Assert.True(errors.Count == 0, string.Join('\n', errors));
        Assert.Contains("<b>& 😀.", WordText(file));
    }

    [Fact]
    public void Pdf_opens_and_is_a4()
    {
        var file = PdfReportWriter.Write(ReportBuilder.Build(Input()));

        using var pdf = PdfReader.Open(new MemoryStream(file), PdfDocumentOpenMode.Import);
        Assert.InRange(pdf.PageCount, 1, 4);
        Assert.Equal(595, pdf.Pages[0].Width.Point, 0);
        Assert.Equal(842, pdf.Pages[0].Height.Point, 0);
    }

    [Fact]
    public void Report_without_optional_data_still_works()
    {
        var input = Input() with { Inventory = [], Sensors = [], Storage = null, Charts = [], Logo = null, Assessment = new Assessment([], []) };
        var content = ReportBuilder.Build(input);

        Assert.Contains(Strings.Result_None, AllText(content));
        Assert.NotEmpty(PdfReportWriter.Write(content));
        Assert.NotEmpty(WordReportWriter.Write(content));
    }
}
