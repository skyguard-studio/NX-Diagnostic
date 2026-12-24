using System.IO;
using NXDiagnostic.Core.Resources;
using Microsoft.Win32;

namespace NXDiagnostic.App.Services;

public enum ReportFormat { Pdf, Word }

/// <summary>Dialogs and files for the report page.</summary>
public interface IReportFiles
{
    /// <returns>Null if the user cancels.</returns>
    string? AskSavePath(string name, ReportFormat format);

    /// <returns>Null if the user cancels.</returns>
    string? AskLogoPath();

    Task SaveAsync(string path, byte[] content);

    void Open(string path);

    void ShowInFolder(string path);
}

public sealed class ReportFiles : IReportFiles
{
    public string? AskSavePath(string name, ReportFormat format)
    {
        var (extension, filter) = format == ReportFormat.Pdf ? (".pdf", "PDF|*.pdf") : (".docx", "Word|*.docx");
        var dialog = new SaveFileDialog { FileName = name + extension, DefaultExt = extension, Filter = filter, AddExtension = true };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? AskLogoPath()
    {
        var dialog = new OpenFileDialog { Filter = $"{Strings.Report_Images}|*.png;*.jpg;*.jpeg;*.bmp" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public async Task SaveAsync(string path, byte[] content)
    {
        // Written apart first: a full disk must not ruin a report that was already there.
        var temporary = path + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, content);
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    public void Open(string path) => Explorer.Open(path);

    public void ShowInFolder(string path) => Explorer.Select(path);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The original problem is the one worth reporting.
        }
    }
}
