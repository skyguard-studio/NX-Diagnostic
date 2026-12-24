using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NXDiagnostic.App.Controls;
using NXDiagnostic.App.Services;
using NXDiagnostic.App.ViewModels;
using NXDiagnostic.App.Views;
using NXDiagnostic.Core.Alerts;
using NXDiagnostic.Core.Inventory;
using NXDiagnostic.Core.Resources;
using NXDiagnostic.Core.Sensors;
using NXDiagnostic.Core.Settings;
using NXDiagnostic.Hardware;
using NXDiagnostic.Hardware.Driver;
using NXDiagnostic.Hardware.Native;
using NXDiagnostic.Hardware.Wmi;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxResult = System.Windows.MessageBoxResult;

namespace NXDiagnostic.App;

public partial class App : Application, IAppHost
{
    private const int UserCancelled = 1223;
    private static readonly TimeSpan SectionTimeout = TimeSpan.FromSeconds(10);

    private readonly FileLog _log = FileLog.NextToExecutable();
    private Mutex? _onlyCopy;
    private SensorMonitor? _monitor;
    private StartupGuard? _guard;
    private StorageWatcher? _storage;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                _log.Error("Fatal", ex);
        };

        var options = LaunchOptions.Parse(e.Args);
        WaitForPreviousCopy(options.WaitFor);
        if (!TryBecomeOnlyCopy())
        {
            MessageBox.Show(Strings.AlreadyRunning, Brand.Program, MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Drawing on the video card costs about 50 MB of its driver's memory, saves no processor time here, and adds to the load being measured.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        // The company's look is dark, whatever Windows uses.
        ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.None, updateAccent: false);
        ApplicationAccentColorManager.Apply(
            Brand.Violet, Brand.Violet, Color.FromRgb(0x8B, 0x4D, 0xFF), Color.FromRgb(0xB0, 0x86, 0xFF));
        // The library picks black for this violet, which is hard to read.
        foreach (var key in new[] { "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed", "CheckBoxCheckGlyphForeground" })
        {
            Resources[key] = Brushes.White;
        }
        var elevated = Environment.IsPrivilegedProcess;
        // The sensor library keeps the driver open until its process ends, and a driver in use cannot be removed cleanly.
        var driverTask = elevated && options.DriverTask;
        var window = CreateWindow(options, elevated, driverTask);
        window.Show();
        _storage!.Start();
        if (!driverTask)
            _monitor!.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_monitor is not null)
        {
            var stuck = _monitor.State == MonitorState.Stalled;
            _monitor.Dispose();
            if (!stuck)
                _guard?.Completed();
        }

        _storage?.Dispose();
        _onlyCopy?.Dispose();
        base.OnExit(e);
    }

    private MainWindow CreateWindow(LaunchOptions options, bool elevated, bool driverTask)
    {
        void Log(string what, Exception ex) => _log.Error(what, ex);

        var registry = new RegistryReader();
        var settings = new SettingsStore(
            Path.Combine(AppContext.BaseDirectory, "NXDiagnostic.config.json"), MachineIdentity.Get(registry), Log);
        var guard = new StartupGuard(settings);
        var safeMode = options.SafeMode || (!driverTask && guard.PreviousStartFailed && MessageBox.Show(
            Strings.SafeModeQuestion, Brand.Program, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes);

        var session = new SensorSession(TimeProvider.System);
        _monitor = new SensorMonitor(
            SensorSources.CreateDefault(TimeProvider.System, safeMode), session,
            TimeSpan.FromSeconds(settings.Preferences.IntervalSeconds), TimeProvider.System, Log);

        // In safe mode the mark stays: only a good normal start proves the problem is gone.
        if (!safeMode && !driverTask)
        {
            _guard = guard;
            guard.Begin();
            WatchForStableStart(_monitor, guard);
        }

        var driver = new PawnIoDriver(registry, new WmiReader(), Log);
        var page = new SettingsViewModel(driver, new DriverWorkflow(driver, settings, this, driverTask, options.CloseAfter), this, elevated, safeMode,
            new PreferencesViewModel(settings, interval => _monitor.Interval = interval));
        var hardware = new HardwareViewModel(new InventoryCollector(
            InventoryProviders.CreateDefault(Log), SectionTimeout, (kind, ex) => Log(kind.ToString(), ex)));

        _storage = new StorageWatcher(StorageStatusReader.Read, Log);
        Assessment Assess() => AlertEvaluator.Evaluate(session.Snapshot(), _storage.Current, settings.Preferences.Alerts, page.Access);
        var version = typeof(App).Assembly.GetName().Version!.ToString(3);
        var report = new ReportViewModel(
            new ReportSources(session, hardware, () => _storage.Current, Assess, version), settings, new ReportFiles(), Log);

        var window = new MainWindow(new ShellViewModel(hardware, report, page, new AlertsViewModel(Assess), session, () => _monitor.State));
        window.ContentRendered += (_, _) =>
        {
            if (options.InstallDriver)
                page.InstallDriverCommand.Execute(null);
            else if (options.RemoveDriver)
                page.RemoveDriverCommand.Execute(null);
        };
        return window;
    }

    private void WatchForStableStart(SensorMonitor monitor, StartupGuard guard)
    {
        var running = 0;
        var timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            running = monitor.State == MonitorState.Running ? running + 1 : 0;
            if (running < StartupGuard.StableAfter.TotalSeconds)
                return;
            timer.Stop();
            guard.Completed();
        };
        timer.Start();
    }

    private static void WaitForPreviousCopy(int? processId)
    {
        if (processId is not { } id)
            return;

        try
        {
            using var previous = Process.GetProcessById(id);
            previous.WaitForExit(TimeSpan.FromSeconds(10));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Already gone.
        }
    }

    private bool TryBecomeOnlyCopy()
    {
        try
        {
            _onlyCopy = new Mutex(initiallyOwned: false, @"Local\NXDiagnostic", out var isFirst);
            return isFirst;
        }
        catch (UnauthorizedAccessException)
        {
            // It exists and belongs to a copy opened as administrator.
            return false;
        }
    }

    public async Task<DialogChoice> AskAsync(string title, string body, string primary, string? secondary = null)
    {
        var box = new Wpf.Ui.Controls.MessageBox
        {
            Title = title,
            Content = new System.Windows.Controls.TextBlock { Text = body, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = primary,
            SecondaryButtonText = secondary ?? "",
            CloseButtonText = Strings.Cancel,
            Owner = MainWindow,
            MaxWidth = 560,
        };
        return await box.ShowDialogAsync() switch
        {
            Wpf.Ui.Controls.MessageBoxResult.Primary => DialogChoice.Primary,
            Wpf.Ui.Controls.MessageBoxResult.Secondary => DialogChoice.Secondary,
            _ => DialogChoice.Cancel,
        };
    }

    public Task InformAsync(string title, string body) => new Wpf.Ui.Controls.MessageBox
    {
        Title = title,
        Content = new System.Windows.Controls.TextBlock { Text = body, TextWrapping = TextWrapping.Wrap },
        CloseButtonText = Strings.Accept,
        Owner = MainWindow,
        MaxWidth = 560,
    }.ShowDialogAsync();

    public void Restart(bool asAdministrator, params string[] args)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = true,
            Verb = asAdministrator ? "runas" : "",
            WorkingDirectory = AppContext.BaseDirectory,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        start.ArgumentList.Add(LaunchOptions.WaitForFlag);
        start.ArgumentList.Add(Environment.ProcessId.ToString());

        try
        {
            Process.Start(start)?.Dispose();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == UserCancelled)
        {
            return;
        }

        Close();
    }

    public void Close() => ((MainWindow)MainWindow).CloseNow();

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log.Error("UI", e.Exception);
        e.Handled = true;
        MessageBox.Show(string.Format(Strings.UnexpectedError, e.Exception.Message), Brand.Program, MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }
}
