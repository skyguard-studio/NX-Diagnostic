using System.IO;
using System.Windows;
using NXDiagnostic.App.Services;
using NXDiagnostic.App.ViewModels;
using NXDiagnostic.App.Views;
using NXDiagnostic.Core.Access;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Core.Settings;
using NXDiagnostic.Hardware.Driver;

namespace NXDiagnostic.Tests;

/// <summary>A missing style or a bad binding in XAML only fails when the page is drawn.</summary>
public class PageRenderTests
{
    [Fact]
    public void Every_page_can_be_drawn()
    {
        Exception? failure = null;
        var thread = new Thread(() => failure = Record.Exception(Draw));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
    }

    private static void Draw()
    {
        // Loads the program's styles without starting it.
        new App.App().InitializeComponent();

        var folder = Directory.CreateTempSubdirectory("hwm-test");
        try
        {
            var settings = new SettingsStore(Path.Combine(folder.FullName, "c.json"), "pc");
            var session = new SensorSession(new FakeTime());
            session.Record([new SensorReading(new SensorInfo("a", "cpu", "CPU", HardwareKind.Cpu, SensorKind.Load, "Total", SensorRole.TotalLoad), 5)]);
            var assessment = new Assessment(
                [new Alert(AlertLevel.Critical, "A", "a"), new Alert(AlertLevel.Warning, "B", "b")], [new NotEvaluated("C", "c")]);

            var hardware = new HardwareViewModel(new InventoryCollector([], TimeSpan.FromSeconds(1)));
            var access = new SettingsViewModel(new NoDriver(), null!, null!, elevated: false, safeMode: false, new PreferencesViewModel(settings, _ => { }));
            var report = new ReportViewModel(new ReportSources(session, hardware, () => null, () => assessment, "1"), settings, new ReportFiles());
            var shell = new ShellViewModel(hardware, report, access, new AlertsViewModel(() => assessment), session, () => MonitorState.Running);
            var window = new MainWindow(shell);
            var root = (FrameworkElement)window.Content;

            foreach (var page in shell.Pages)
            {
                shell.SelectedPage = page;
                root.Measure(new Size(1160, 780));
                root.Arrange(new Rect(0, 0, 1160, 780));
                root.UpdateLayout();
            }

            Assert.NotEmpty(App.Controls.Brand.PaperLogo().Png);
            Assert.NotNull(App.Controls.ReportChartRenderer.Render("x", SessionCharts.Load(session, session.Snapshot(), TimeSpan.FromMinutes(1))));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private sealed class NoDriver : IDriverManager
    {
        public Version? InstalledVersion => null;

        public DriverStatus Status => DriverStatus.NotInstalled;

        public DriverResult Install() => throw new NotSupportedException();

        public DriverResult Uninstall() => throw new NotSupportedException();
    }
}
