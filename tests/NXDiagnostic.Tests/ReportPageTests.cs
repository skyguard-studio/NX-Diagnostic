using System.IO;
using NXDiagnostic.App.Services;
using NXDiagnostic.App.ViewModels;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Core.Settings;

namespace NXDiagnostic.Tests;

public sealed class ReportPageTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("hwm-test");
    private readonly Files _files = new();
    private readonly SensorSession _session = new(new FakeTime());

    public void Dispose() => _folder.Delete(recursive: true);

    private SettingsStore Settings() => new(Path.Combine(_folder.FullName, "c.json"), "pc");

    private ReportViewModel Page(SettingsStore settings, IInventoryProvider? provider = null)
    {
        var hardware = new HardwareViewModel(new InventoryCollector(provider is null ? [] : [provider], TimeSpan.FromSeconds(5)));
        return new ReportViewModel(new ReportSources(_session, hardware, () => null, () => new Assessment([], []), "1.0.0"), settings, _files);
    }

    [Fact]
    public async Task Waits_for_the_inventory_and_remembers_the_choice()
    {
        var settings = Settings();
        var page = Page(settings, new Slow());
        page.HidePersonalData = true;

        await page.ExportWordCommand.ExecuteAsync(null);

        Assert.True(page.IsSaved);
        using var word = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(new MemoryStream(_files.Saved!), false);
        Assert.Contains("Modelo lento", word.MainDocumentPart!.Document!.Body!.InnerText);
        Assert.Equal(new ReportDefaults(null, true), Settings().Report);
    }

    [Fact]
    public async Task A_locked_file_offers_another_place_and_cancelling_is_silent()
    {
        var page = Page(Settings());
        _files.Failure = new IOException("en uso");
        await page.ExportPdfCommand.ExecuteAsync(null);
        Assert.True(page is { IsError: true, CanRetry: true, IsSaved: false });
        Assert.Contains("en uso", page.Message);

        _files.Failure = null;
        await page.RetryCommand.ExecuteAsync(null);
        Assert.True(page is { IsError: false, CanRetry: false, IsSaved: true });
        Assert.EndsWith(".Pdf", _files.Path);

        _files.Failure = new IOException("en uso");
        await page.ExportPdfCommand.ExecuteAsync(null);
        _files.Path = null;
        await page.RetryCommand.ExecuteAsync(null);
        Assert.False(page.HasMessage);
    }

    [Fact]
    public async Task A_logo_that_disappeared_does_not_stop_the_report()
    {
        var settings = Settings();
        settings.UpdateReport(new ReportDefaults(@"Z:\no\existe.png"));
        var page = Page(settings);

        await page.ExportPdfCommand.ExecuteAsync(null);

        Assert.True(page.IsSaved);
        Assert.Contains(Strings.Report_LogoMissing, page.Message);
    }

    [Fact]
    public async Task Reports_go_to_their_folder_without_replacing_each_other()
    {
        var folder = Path.Combine(_folder.FullName, ReportFiles.FolderName);
        var files = new ReportFiles(folder);

        for (var i = 0; i < 2; i++)
            await files.SaveAsync(files.DefaultPath("informe", ReportFormat.Pdf), [1]);

        Assert.Equal(["informe.pdf", "informe_2.pdf"], Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Saving_replaces_the_file_only_when_complete()
    {
        var path = Path.Combine(_folder.FullName, "informe.pdf");
        File.WriteAllText(path, "anterior");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsAnyAsync<Exception>(() => new ReportFiles().SaveAsync(path, [1, 2]));
        Assert.Equal("anterior", File.ReadAllText(path));
        Assert.Single(_folder.GetFiles());

        await new ReportFiles().SaveAsync(path, [1, 2]);
        Assert.Equal([1, 2], File.ReadAllBytes(path));
    }

    private sealed class Slow : IInventoryProvider
    {
        public SectionKind Kind => SectionKind.Cpu;

        public InventorySection Collect()
        {
            Thread.Sleep(300);
            return new InventorySection(Kind, SectionStatus.Ok, [new InventoryGroup(null, [new InventoryItem("Modelo", "Modelo lento")])]);
        }
    }

    private sealed class Files : IReportFiles
    {
        public string? Path { get; set; } = "informe";

        public Exception? Failure { get; set; }

        public byte[]? Saved { get; private set; }

        public string DefaultPath(string name, ReportFormat format) => Path = $"informe.{format}";

        public string? AskSavePath(string name, ReportFormat format) => Path is null ? null : Path = $"informe.{format}";

        public string? AskLogoPath() => null;

        public Task SaveAsync(string path, byte[] content)
        {
            if (Failure is not null)
                return Task.FromException(Failure);
            Saved = content;
            return Task.CompletedTask;
        }

        public void Open(string path)
        {
        }

        public void ShowInFolder(string path)
        {
        }
    }
}
