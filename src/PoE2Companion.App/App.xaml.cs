using System.Windows;
using System.Windows.Threading;
using PoE2Companion.App.Services;

namespace PoE2Companion.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            CrashLog.Write("AppDomain.UnhandledException", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            CrashLog.Write("TaskScheduler.UnobservedTaskException", args.Exception);
            args.SetObserved();
        };
        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        CrashLog.Write("DispatcherUnhandledException", e.Exception);
        // Keep the app alive for UI-thread errors; the full stack trace is in %LocalAppData%\PoE2Companion\crash.log
        e.Handled = true;
        MessageBox.Show(
            $"Something went wrong, but the app kept running.\n\n{e.Exception.GetType().Name}: {e.Exception.Message}\n\nDetails were saved to:\n{CrashLog.LogPath}",
            "PoE2 Companion", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
