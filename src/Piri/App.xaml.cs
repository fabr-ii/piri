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
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
