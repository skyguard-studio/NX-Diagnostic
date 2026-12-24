using System.Windows;
using System.Windows.Threading;
using NXDiagnostic.App.ViewModels;
using Wpf.Ui.Controls;

namespace NXDiagnostic.App.Views;

public partial class MainWindow : FluentWindow
{
    private bool _closeConfirmed;

    public MainWindow(ShellViewModel shell)
    {
        DataContext = shell;
        InitializeComponent();

        // Minimized, nothing is redrawn; the sensors keep being recorded on their own thread.
        var timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => shell.Tick(), Dispatcher);
        StateChanged += (_, _) =>
        {
            timer.IsEnabled = WindowState != WindowState.Minimized;
            if (timer.IsEnabled)
                shell.Tick();
        };
        Loaded += (_, _) => shell.Hardware.RefreshCommand.Execute(null);
        Closing += async (_, e) =>
        {
            if (_closeConfirmed)
                return;

            // The answer takes time, so this attempt is cancelled and repeated once confirmed.
            e.Cancel = true;
            if (await shell.Settings.ConfirmCloseAsync())
                CloseNow();
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            shell.Hardware.RefreshCommand.Cancel();
        };
    }

    /// <summary>Closes without asking, for restarts.</summary>
    public void CloseNow()
    {
        _closeConfirmed = true;
        // Never from inside a Closing event.
        Dispatcher.BeginInvoke(Close);
    }
}
