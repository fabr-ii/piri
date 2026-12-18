using Avalonia;

namespace Piri.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Update-Modus: diese (neue) Piri-Version kopiert sich über die alte und startet sie.
        if (args.Length > 0 && args[0] == "--install")
        {
            Updater.RunInstaller(args);
            return 0;
        }

        // Nur ein Piri gleichzeitig.
        using var single = SingleInstance.TryAcquire();
        if (single == null) return 0;

        AppDomain.CurrentDomain.UnhandledException += (_, e) => ErrorLog.Write(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { ErrorLog.Write(e.Exception); e.SetObserved(); };

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            // Mac: kein Symbol im Dock, Piri lebt nur auf dem Bildschirm und oben in der Menüleiste.
            .With(new MacOSPlatformOptions { ShowInDock = false })
            .LogToTrace();
}

/// <summary>Verhindert, dass Piri zweimal läuft (Sperrdatei im Piri-Ordner).</summary>
internal static class SingleInstance
{
    public static IDisposable? TryAcquire()
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            return new FileStream(Path.Combine(Settings.Folder, "piri.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;   // läuft schon
        }
    }
}

/// <summary>Fehler landen in fehler.log statt Piri abstürzen zu lassen.</summary>
internal static class ErrorLog
{
    public static void Write(Exception? ex)
    {
        if (ex == null) return;
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.AppendAllText(Path.Combine(Settings.Folder, "fehler.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {ex}\n\n");
        }
        catch
        {
            // nicht mal das geht – egal
        }
    }
}
