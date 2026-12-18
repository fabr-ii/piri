using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;

namespace Piri.Desktop;

public partial class App : Application
{
    private MainWindow? _main;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _main = new MainWindow();
            _main.Closed += (_, _) => desktop.Shutdown();
            _main.Show();
            CreateTrayIcon(desktop);
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Symbol in der Menüleiste (Mac) bzw. im Tray (Linux).</summary>
    private void CreateTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            var menu = new NativeMenu();
            var time = new NativeMenuItem("Uhrzeit sagen");
            time.Click += (_, _) => _main?.SayTime();
            var quit = new NativeMenuItem("Piri beenden");
            quit.Click += (_, _) => _main?.Close();
            menu.Items.Add(time);
            menu.Items.Add(quit);

            var tray = new TrayIcon
            {
                Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Piri/Assets/piri-32.png"))),
                ToolTipText = "Piri",
                Menu = menu,
                IsVisible = true,
            };
            TrayIcon.SetIcons(this, new TrayIcons { tray });
        }
        catch
        {
            // Kein Tray verfügbar (z. B. GNOME ohne AppIndicator) – Piri läuft trotzdem.
        }
    }
}
