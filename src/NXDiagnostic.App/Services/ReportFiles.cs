using System.IO;
using NXDiagnostic.Core.Resources;
using Microsoft.Win32;

namespace NXDiagnostic.App.Services;

public enum ReportFormat { Pdf, Word }

/// <summary>Dialogs and files for the report page.</summary>
public interface IReportFiles
{
    /// <summary>A name not used yet in the reports folder, next to the program.</summary>
    string DefaultPath(string name, ReportFormat format);

    /// <returns>Null if the user cancels.</returns>
    string? AskSavePath(string name, ReportFormat format);

    /// <returns>Null if the user cancels.</returns>
    string? AskLogoPath();

    Task SaveAsync(string path, byte[] content);

    void Open(string path);

    void ShowInFolder(string path);
}

public sealed class ReportFiles(string? folder = null) : IReportFiles
{
    public const string FolderName = "reportes";

    private readonly string _folder = folder ?? Path.Combine(AppContext.BaseDirectory, FolderName);

    public string DefaultPath(string name, ReportFormat format)
    {
        var extension = Extension(format);
        var path = Path.Combine(_folder, name + extension);
        for (var i = 2; File.Exists(path); i++)
            path = Path.Combine(_folder, $"{name}_{i}{extension}");
        return path;
    }

    public string? AskSavePath(string name, ReportFormat format)
    {
        var extension = Extension(format);
        var filter = $"{format}|*{extension}";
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
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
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

    private static string Extension(ReportFormat format) => format == ReportFormat.Pdf ? ".pdf" : ".docx";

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
