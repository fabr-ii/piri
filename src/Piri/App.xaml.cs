using System.Threading;
using System.Windows;

namespace Piri;

public partial class App : Application
{
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Update-Modus: diese (neue) Piri.exe kopiert sich über die alte und startet sie.
        if (e.Args.Length > 0 && e.Args[0] == "--install")
        {
            Updater.RunInstaller(e.Args);
            System.Environment.Exit(0);   // sofort raus, ohne Fenster
        }

        // Nur ein Piri gleichzeitig.
        _singleInstance = new Mutex(true, "Piri.SingleInstance", out var isNew);
        if (!isNew)
        {
            Shutdown();
            return;
        }
        // Sicherheitsnetz: Ein Fehler irgendwo soll Piri nicht abstürzen lassen,
        // sondern landet in %LOCALAPPDATA%\Piri\fehler.log.
        DispatcherUnhandledException += (_, args) =>
        {
            LogError(args.Exception);
            args.Handled = true;
        };
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogError(args.Exception);
            args.SetObserved();
        };
        base.OnStartup(e);
    }

    private static void LogError(System.Exception ex)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Settings.Folder);
            System.IO.File.AppendAllText(System.IO.Path.Combine(Settings.Folder, "fehler.log"),
                $"{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}  {ex}\n\n");
        }
        catch
        {
            // Wenn nicht mal das geht, eben nicht.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
