using PdfSharp.Fonts;

namespace NXDiagnostic.Reports;

/// <summary>Gives the PDF library the Segoe UI files that every supported Windows has.</summary>
internal sealed class WindowsFonts : IFontResolver
{
    private const string Regular = "segoeui.ttf", Bold = "segoeuib.ttf";

    private static readonly Lock Gate = new();

    public static void Register()
    {
        lock (Gate)
            GlobalFontSettings.FontResolver ??= new WindowsFonts();
    }

    // The library also asks for a font of its own for error messages; everything gets the same family.
    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) => new(isBold ? Bold : Regular);

    public byte[] GetFont(string faceName) =>
        File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), faceName));
}
