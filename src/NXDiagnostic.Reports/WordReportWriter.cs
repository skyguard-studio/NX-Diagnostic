using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using NXDiagnostic.Core.Reports;
using NXDiagnostic.Core.Resources;
using A = DocumentFormat.OpenXml.Drawing;
using Dw = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using Pic = DocumentFormat.OpenXml.Drawing.Pictures;

namespace NXDiagnostic.Reports;

/// <summary>An editable document with real styles and tables. Does not need Office.</summary>
public static class WordReportWriter
{
    private const string TitleStyle = "Title", SubtitleStyle = "Subtitle", SectionStyle = "Heading1", ComponentStyle = "Heading2", SmallStyle = "Nota";
    private const double TwipsPerCm = 1440 / 2.54;
    private const long EmusPerCm = 360_000;

    public static byte[] Write(ReportContent content)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            document.PackageProperties.Title = content.Title;
            document.PackageProperties.Creator = "NX Diagnostic";

            var main = document.AddMainDocumentPart();
            main.AddNewPart<StyleDefinitionsPart>().Styles = Styles();
            var footer = main.AddNewPart<FooterPart>();
            footer.Footer = Footer(content.Footer);

            var images = new Images(main);
            var body = new Body();
            AddHeader(body, content, images);
            foreach (var block in content.Blocks)
                Add(body, block, images);
            body.Append(new SectionProperties(
                new FooterReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(footer) },
                new PageSize { Width = (uint)Twips(ReportStyle.PageWidthCm), Height = (uint)Twips(ReportStyle.PageHeightCm) },
                new PageMargin
                {
                    Top = Twips(1.8), Bottom = Twips(2), Left = (uint)Twips(ReportStyle.MarginCm), Right = (uint)Twips(ReportStyle.MarginCm),
                    Header = (uint)Twips(1), Footer = (uint)Twips(1), Gutter = 0,
                }));
            main.Document = new Document(body);
        }

        return stream.ToArray();
    }

    private static void AddHeader(Body body, ReportContent content, Images images)
    {
        if (content.Logo is { } logo)
        {
            var (width, height) = ReportStyle.LogoSize(logo.AspectRatio);
            body.Append(new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Right }), images.Add(logo.Png, width, height, Strings.Report_Logo)));
        }

        body.Append(Text(content.Title, TitleStyle));
        if (content.Subtitle.Length > 0)
            body.Append(Text(content.Subtitle, SubtitleStyle));
        AddFields(body, content.Header);
    }

    private static void Add(Body body, ReportBlock block, Images images)
    {
        switch (block)
        {
            case HeadingBlock heading:
                body.Append(Text(heading.Text, heading.Level == 1 ? SectionStyle : ComponentStyle));
                break;
            case ParagraphBlock paragraph:
                body.Append(Text(paragraph.Text, paragraph.Muted ? SmallStyle : null));
                break;
            case FieldsBlock fields:
                AddFields(body, fields.Fields);
                break;
            case TableBlock table:
                AddTable(body, table);
                break;
            case ResultBlock result:
                AddResult(body, result);
                break;
            case ChartBlock { Chart: var chart }:
                body.Append(Text(chart.Title, ComponentStyle));
                body.Append(new Paragraph(images.Add(
                    chart.Image.Png, ReportStyle.ContentWidthCm, ReportStyle.ContentWidthCm / chart.Image.AspectRatio, chart.Title)));
                break;
            default:
                throw new NotSupportedException(block.GetType().Name);
        }
    }

    private static void AddFields(Body body, IReadOnlyList<ReportField> fields)
    {
        if (fields.Count == 0)
            return;

        double[] widths = [ReportStyle.LabelWidthCm, ReportStyle.ContentWidthCm - ReportStyle.LabelWidthCm];
        var table = NewTable(widths);
        for (var i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var keep = i < fields.Count - 1 && (i == 0 || fields.Count <= ReportStyle.KeepTogetherRows);
            // An empty value marks the name of the part that the next rows describe.
            table.Append(field.Value.Length == 0
                ? new TableRow(new TableRowProperties(new CantSplit()),
                    Cell(field.Label, ReportStyle.ContentWidthCm, bold: true, shade: true, span: 2, keepWithNext: keep))
                : new TableRow(new TableRowProperties(new CantSplit()),
                    Cell(field.Label, widths[0], color: ReportStyle.Muted, keepWithNext: keep), Cell(field.Value, widths[1], keepWithNext: keep)));
        }

        Append(body, table);
    }

    private static void AddTable(Body body, TableBlock block)
    {
        var unit = ReportStyle.ContentWidthCm / block.Widths.Sum();
        double[] widths = [.. block.Widths.Select(w => w * unit)];
        var table = NewTable(widths);
        table.Append(new TableRow([new TableRowProperties(new CantSplit(), new TableHeader()), .. Cells(block.Columns, header: true)]));
        foreach (var row in block.Rows)
            table.Append(new TableRow([new TableRowProperties(new CantSplit()), .. Cells(row, header: false)]));
        Append(body, table);

        IEnumerable<OpenXmlElement> Cells(IReadOnlyList<string> values, bool header) =>
            values.Select((value, i) => Cell(value, widths[i], bold: header, shade: header, right: i >= block.FirstNumeric));
    }

    private static void AddResult(Body body, ResultBlock result)
    {
        var table = NewTable(ReportStyle.ContentWidthCm);
        table.Append(new TableRow(new TableCell(
            new TableCellProperties(
                Width(ReportStyle.ContentWidthCm),
                new TableCellBorders(
                    new LeftBorder { Val = BorderValues.Single, Size = 40, Space = 0, Color = ReportStyle.LevelColor(result.Level) },
                    new BottomBorder { Val = BorderValues.Nil }),
                new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = ReportStyle.Shade }),
            new Paragraph(
                new ParagraphProperties(new SpacingBetweenLines { Before = "80", After = "0" }),
                new Run(new RunProperties(new Bold(), new FontSize { Val = "28" }), Preserved(result.Title))),
            new Paragraph(
                new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "80" }),
                new Run(Preserved(result.Detail))))));
        Append(body, table);
    }

    private static Table NewTable(params double[] widthsCm) => new(
        new TableProperties(
            new TableWidth { Width = Twips(widthsCm.Sum()).ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
            new TableBorders(
                new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = ReportStyle.Rule },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = ReportStyle.Rule }),
            new TableLayout { Type = TableLayoutValues.Fixed },
            new TableCellMarginDefault(
                new TopMargin { Width = "40", Type = TableWidthUnitValues.Dxa },
                new TableCellLeftMargin { Width = 100, Type = TableWidthValues.Dxa },
                new BottomMargin { Width = "40", Type = TableWidthUnitValues.Dxa },
                new TableCellRightMargin { Width = 100, Type = TableWidthValues.Dxa })),
        new TableGrid(widthsCm.Select(w => new GridColumn { Width = Twips(w).ToString(CultureInfo.InvariantCulture) })));

    private static TableCell Cell(
        string text, double widthCm, bool bold = false, bool shade = false, bool right = false, int span = 1, string? color = null, bool keepWithNext = false)
    {
        var cell = new TableCellProperties(Width(widthCm));
        if (span > 1)
            cell.Append(new GridSpan { Val = span });
        if (shade)
            cell.Append(new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = ReportStyle.Shade });

        var paragraph = new ParagraphProperties();
        if (keepWithNext)
            paragraph.Append(new KeepNext());
        paragraph.Append(new SpacingBetweenLines { After = "0" });
        if (right)
            paragraph.Append(new Justification { Val = JustificationValues.Right });

        var run = new RunProperties();
        if (bold)
            run.Append(new Bold());
        if (color is not null)
            run.Append(new Color { Val = color });
        return new TableCell(cell, new Paragraph(paragraph, new Run(run, Preserved(text))));
    }

    /// <summary>Word joins tables that touch, so each one is followed by a small gap.</summary>
    private static void Append(Body body, Table table) => body.Append(table, new Paragraph(new ParagraphProperties(
        new SpacingBetweenLines { Before = "0", After = "0", Line = "120", LineRule = LineSpacingRuleValues.Exact })));

    private static Paragraph Text(string text, string? style)
    {
        var paragraph = new Paragraph();
        if (style is not null)
            paragraph.Append(new ParagraphProperties(new ParagraphStyleId { Val = style }));
        paragraph.Append(new Run(Preserved(text)));
        return paragraph;
    }

    private static Text Preserved(string text) => new(text) { Space = SpaceProcessingModeValues.Preserve };

    private static TableCellWidth Width(double cm) => new() { Width = Twips(cm).ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa };

    private static Footer Footer(string text) => new(new Paragraph(
        new ParagraphProperties(
            new ParagraphStyleId { Val = SmallStyle },
            new Tabs(new TabStop { Val = TabStopValues.Right, Position = Twips(ReportStyle.ContentWidthCm) })),
        new Run(Preserved(text)),
        new Run(new TabChar()),
        new Run(Preserved(Strings.Report_PageOf)),
        new SimpleField(new Run(new Text("1"))) { Instruction = "PAGE" },
        new Run(Preserved(Strings.Report_PageSeparator)),
        new SimpleField(new Run(new Text("1"))) { Instruction = "NUMPAGES" }));

    private static Styles Styles() => new(
        new DocDefaults(
            new RunPropertiesDefault(new RunPropertiesBaseStyle(
                new RunFonts { Ascii = ReportStyle.Font, HighAnsi = ReportStyle.Font, ComplexScript = ReportStyle.Font, EastAsia = ReportStyle.Font },
                new Color { Val = ReportStyle.Ink }, new FontSize { Val = "19" }, new Languages { Val = "es-AR" })),
            new ParagraphPropertiesDefault(new ParagraphPropertiesBaseStyle(new SpacingBetweenLines { After = "80" }))),
        new Style(new StyleName { Val = "Normal" }, new PrimaryStyle()) { Type = StyleValues.Paragraph, StyleId = "Normal", Default = true },
        Style(TitleStyle, "Title", 44, ReportStyle.Ink, bold: true, before: 0, after: 0),
        Style(SubtitleStyle, "Subtitle", 24, ReportStyle.Ink, bold: false, before: 0, after: 160),
        Style(SectionStyle, "heading 1", 28, ReportStyle.Accent, bold: true, before: 360, after: 120, outline: 0),
        Style(ComponentStyle, "heading 2", 22, ReportStyle.Ink, bold: true, before: 200, after: 60, outline: 1),
        Style(SmallStyle, "Nota", 17, ReportStyle.Muted, bold: false, before: 0, after: 80));

    private static Style Style(string id, string name, int halfPoints, string color, bool bold, int before, int after, int? outline = null)
    {
        var paragraph = new StyleParagraphProperties();
        if (outline is not null)
            paragraph.Append(new KeepNext());
        paragraph.Append(new SpacingBetweenLines { Before = $"{before}", After = $"{after}" });
        if (outline is { } level)
            paragraph.Append(new OutlineLevel { Val = level });

        var run = new StyleRunProperties();
        if (bold)
            run.Append(new Bold());
        run.Append(new Color { Val = color }, new FontSize { Val = $"{halfPoints}" });

        return new Style(new StyleName { Val = name }, new BasedOn { Val = "Normal" }, new NextParagraphStyle { Val = "Normal" }, new PrimaryStyle(), paragraph, run)
        {
            Type = StyleValues.Paragraph,
            StyleId = id,
        };
    }

    private static int Twips(double cm) => (int)Math.Round(cm * TwipsPerCm);

    private sealed class Images(MainDocumentPart main)
    {
        private uint _count;

        public Run Add(byte[] png, double widthCm, double heightCm, string description)
        {
            var part = main.AddImagePart(ImagePartType.Png);
            using (var data = new MemoryStream(png))
                part.FeedData(data);

            var id = ++_count;
            long width = (long)(widthCm * EmusPerCm), height = (long)(heightCm * EmusPerCm);
            return new Run(new Drawing(new Dw.Inline(
                new Dw.Extent { Cx = width, Cy = height },
                new Dw.DocProperties { Id = id, Name = $"Imagen {id}", Description = description },
                new A.Graphic(new A.GraphicData(new Pic.Picture(
                    new Pic.NonVisualPictureProperties(
                        new Pic.NonVisualDrawingProperties { Id = id, Name = $"Imagen {id}" }, new Pic.NonVisualPictureDrawingProperties()),
                    new Pic.BlipFill(new A.Blip { Embed = main.GetIdOfPart(part) }, new A.Stretch(new A.FillRectangle())),
                    new Pic.ShapeProperties(
                        new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = width, Cy = height }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            { DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0 }));
        }
    }
}
