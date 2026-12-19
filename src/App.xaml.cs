using System.Windows;

namespace Walpicon;

public partial class App : Application
{
    private EventWaitHandle? _activate;
    private RegisteredWaitHandle? _listener;

    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            CrashLog.Write("Dispatcher", e.Exception);
            e.Handled = true;
            Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error) CrashLog.Write("AppDomain", error);
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool tray = e.Args.Contains("--tray");
        _activate = new(false, EventResetMode.AutoReset, @"Local\Walpicon.Show.v1", out bool first);
        if (!first)
        {
            if (!tray) _activate.Set();
            Shutdown();
            return;
        }
        try
        {
            var window = new MainWindow();
            MainWindow = window;
            _listener = ThreadPool.RegisterWaitForSingleObject(_activate,
                (_, _) => Dispatcher.InvokeAsync(window.ShowMain), null, Timeout.Infinite, false);
            if (tray) window.StartInTray();
            else window.ShowMain();
        }
        catch (Exception ex)
        {
            CrashLog.Write("Startup", ex);
            MessageBox.Show(ex.GetBaseException().Message, "Walpicon", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _listener?.Unregister(null);
        _activate?.Dispose();
        base.OnExit(e);
    }
}
