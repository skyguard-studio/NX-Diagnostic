using System.Globalization;
using NXDiagnostic.Core.Reports;
using NXDiagnostic.Core.Resources;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace NXDiagnostic.Reports;

public static class PdfReportWriter
{
    private const string Title = "ReportTitle", Small = "Small";

    public static byte[] Write(ReportContent content)
    {
        WindowsFonts.Register();

        var document = new Document { Culture = CultureInfo.GetCultureInfo("es-AR") };
        document.Info.Title = content.Title;
        document.Info.Author = "NX Diagnostic";
        DefineStyles(document);

        var section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Cm(ReportStyle.MarginCm);
        section.PageSetup.TopMargin = Cm(1.8);
        section.PageSetup.BottomMargin = Cm(2);
        section.PageSetup.FooterDistance = Cm(1);

        AddFooter(section, content.Footer);
        AddHeader(section, content);
        foreach (var block in content.Blocks)
            Add(section, block);

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, closeStream: false);
        return stream.ToArray();
    }

    private static void DefineStyles(Document document)
    {
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = ReportStyle.Font;
        normal.Font.Size = 9.5;
        normal.Font.Color = Color(ReportStyle.Ink);

        var title = document.Styles.AddStyle(Title, StyleNames.Normal);
        title.Font.Size = 22;
        title.Font.Bold = true;

        var section = document.Styles[StyleNames.Heading1]!;
        section.Font.Size = 14;
        section.Font.Bold = true;
        section.Font.Color = Color(ReportStyle.Accent);
        section.ParagraphFormat.SpaceBefore = 20;
        section.ParagraphFormat.SpaceAfter = 6;
        section.ParagraphFormat.KeepWithNext = true;

        var component = document.Styles[StyleNames.Heading2]!;
        component.Font.Size = 11;
        component.Font.Bold = true;
        component.Font.Color = Color(ReportStyle.Ink);
        component.ParagraphFormat.SpaceBefore = 10;
        component.ParagraphFormat.SpaceAfter = 3;
        component.ParagraphFormat.KeepWithNext = true;

        var small = document.Styles.AddStyle(Small, StyleNames.Normal);
        small.Font.Size = 8.5;
        small.Font.Color = Color(ReportStyle.Muted);
    }

    private static void AddHeader(Section section, ReportContent content)
    {
        var table = NewTable(section, ReportStyle.ContentWidthCm - ReportStyle.LogoMaxWidthCm, ReportStyle.LogoMaxWidthCm);
        var row = table.AddRow();
        row.VerticalAlignment = VerticalAlignment.Center;
        row.Cells[0].AddParagraph(content.Title).Style = Title;
        if (content.Subtitle.Length > 0)
            row.Cells[0].AddParagraph(content.Subtitle).Format.Font.Size = 12;
        if (content.Logo is { } logo)
        {
            var paragraph = row.Cells[1].AddParagraph();
            paragraph.Format.Alignment = ParagraphAlignment.Right;
            var image = paragraph.AddImage(Inline(logo.Png));
            image.LockAspectRatio = true;
            image.Width = Cm(ReportStyle.LogoSize(logo.AspectRatio).Width);
        }

        Gap(section, 6);
        AddFields(section, content.Header);
    }

    private static void AddFooter(Section section, string text)
    {
        var footer = section.Footers.Primary.AddParagraph();
        footer.Style = Small;
        footer.Format.TabStops.ClearAll();
        footer.Format.AddTabStop(Cm(ReportStyle.ContentWidthCm), TabAlignment.Right);
        footer.AddText(text);
        footer.AddTab();
        footer.AddText(Strings.Report_PageOf);
        footer.AddPageField();
        footer.AddText(Strings.Report_PageSeparator);
        footer.AddNumPagesField();
    }

    private static void Add(Section section, ReportBlock block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                section.AddParagraph(heading.Text).Style = heading.Level == 1 ? StyleNames.Heading1 : StyleNames.Heading2;
                break;
            case ParagraphBlock paragraph:
                var added = section.AddParagraph(paragraph.Text);
                added.Format.SpaceAfter = 4;
                if (paragraph.Muted)
                    added.Style = Small;
                break;
            case FieldsBlock fields:
                AddFields(section, fields.Fields);
                break;
            case TableBlock table:
                AddTable(section, table);
                break;
            case ResultBlock result:
                AddResult(section, result);
                break;
            case ChartBlock { Chart: var chart }:
                var title = section.AddParagraph(chart.Title);
                title.Style = StyleNames.Heading2;
                var image = section.AddImage(Inline(chart.Image.Png));
                image.LockAspectRatio = true;
                image.Width = Cm(ReportStyle.ContentWidthCm);
                break;
            default:
                throw new NotSupportedException(block.GetType().Name);
        }
    }

    private static void AddFields(Section section, IReadOnlyList<ReportField> fields)
    {
        if (fields.Count == 0)
            return;

        var table = NewTable(section, ReportStyle.LabelWidthCm, ReportStyle.ContentWidthCm - ReportStyle.LabelWidthCm);
        foreach (var field in fields)
        {
            var row = NewRow(table);
            row.Cells[0].AddParagraph(field.Label);
            if (field.Value.Length == 0)
            {
                // The name of the part that the next rows describe.
                row.Cells[0].MergeRight = 1;
                row.Format.Font.Bold = true;
                row.Shading.Color = Color(ReportStyle.Shade);
                continue;
            }

            row.Cells[0].Format.Font.Color = Color(ReportStyle.Muted);
            row.Cells[1].AddParagraph(field.Value);
        }

        table.Rows[0].KeepWith = fields.Count <= ReportStyle.KeepTogetherRows ? fields.Count - 1 : 1;

        Gap(section, 6);
    }

    private static void AddTable(Section section, TableBlock block)
    {
        var unit = ReportStyle.ContentWidthCm / block.Widths.Sum();
        var table = NewTable(section, [.. block.Widths.Select(w => w * unit)]);
        for (var i = block.FirstNumeric; i < block.Columns.Count; i++)
            table.Columns[i].Format.Alignment = ParagraphAlignment.Right;

        var header = NewRow(table);
        header.HeadingFormat = true;
        header.Format.Font.Bold = true;
        header.Shading.Color = Color(ReportStyle.Shade);
        Fill(header, block.Columns);
        foreach (var values in block.Rows)
            Fill(NewRow(table), values);
        Gap(section, 6);
    }

    private static void Fill(Row row, IReadOnlyList<string> values)
    {
        for (var i = 0; i < values.Count; i++)
            row.Cells[i].AddParagraph(values[i]);
    }

    private static void AddResult(Section section, ResultBlock result)
    {
        // The side bar is drawn outside the cell, so the cell leaves room for it.
        const double BarPoints = 5;
        var table = NewTable(section, ReportStyle.ContentWidthCm - BarPoints / 72 * 2.54);
        var row = table.AddRow();
        row.TopPadding = row.BottomPadding = 6;
        var cell = row.Cells[0];
        cell.Shading.Color = Color(ReportStyle.Shade);
        cell.Borders.Left.Color = Color(ReportStyle.LevelColor(result.Level));
        cell.Borders.Left.Width = BarPoints;
        var title = cell.AddParagraph(result.Title);
        title.Format.Font.Size = 14;
        title.Format.Font.Bold = true;
        cell.AddParagraph(result.Detail);
        Gap(section, 6);
    }

    private static Table NewTable(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.LeftPadding = table.RightPadding = 5;
        // Tables hang out of the margin by their padding otherwise.
        table.Rows.LeftIndent = 0;
        foreach (var width in widths)
            table.AddColumn(Cm(width));
        return table;
    }

    private static Row NewRow(Table table)
    {
        var row = table.AddRow();
        row.TopPadding = row.BottomPadding = 2.5;
        row.Borders.Bottom.Color = Color(ReportStyle.Rule);
        row.Borders.Bottom.Width = 0.5;
        return row;
    }

    // Consecutive tables would otherwise touch each other.
    private static void Gap(Section section, double points)
    {
        var gap = section.AddParagraph();
        gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
        gap.Format.LineSpacing = points;
        gap.Format.Font.Size = 1;
    }

    private static string Inline(byte[] png) => "base64:" + Convert.ToBase64String(png);

    private static Unit Cm(double value) => Unit.FromCentimeter(value);

    private static Color Color(string rgb) => new(0xFF000000 | Convert.ToUInt32(rgb, 16));
}
