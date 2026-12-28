using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Tesselware.FocusGuard;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var logPath = Path.Combine(Path.GetTempPath(), "FocusGuard-startup-error.log");
            File.WriteAllText(logPath, e.Exception.ToString());
        }
        catch
        {
            // Logging must not hide the user-facing recovery message.
        }

        System.Windows.MessageBox.Show(
            "FocusGuard столкнулся с неожиданной ошибкой. Диагностика сохранена в %TEMP%\\FocusGuard-startup-error.log.",
            "FocusGuard",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Error);
        e.Handled = true;
    }
}
