using System.Threading;
using System.Windows;

namespace Piri;

public partial class App : Application
{
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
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
