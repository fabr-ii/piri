using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Piri.Core;
using Forms = System.Windows.Forms;

namespace Piri;

public partial class MainWindow : Window
{
    private const double GroundMargin = 4;

    private readonly WalkController _walk;
    private readonly ClockAnnouncer _clock = new(DateTime.Now);
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private readonly DispatcherTimer _secondTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Random _random = new();
    private Forms.NotifyIcon? _tray;

    private double _lastFrame;
    private double _time;
    private double _bubbleTimeLeft;
    private double _nextBlink = 3;
    private bool _sleeping;

    public MainWindow()
    {
        InitializeComponent();
        _walk = new WalkController(0, Width - PiriSprite.Width);

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    // ---------- Fenster einrichten ----------

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;

        // Kein Fokus klauen, nicht in Alt+Tab auftauchen.
        var ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);

        PlaceOnSecondScreen(hwnd);
    }

    /// <summary>Legt das Fenster als Streifen an den unteren Rand des Zweitbildschirms.</summary>
    private void PlaceOnSecondScreen(IntPtr hwnd)
    {
        var screen = Forms.Screen.AllScreens.FirstOrDefault(s => !s.Primary) ?? Forms.Screen.PrimaryScreen!;
        var area = screen.WorkingArea; // physische Pixel, ohne Taskleiste

        // Höhe in Pixeln anhand der DPI des Zielbildschirms grob abschätzen.
        var heightPx = (int)Math.Round(Height * Native.GetScaleFor(screen));
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, area.Left, area.Bottom - heightPx, area.Width, heightPx,
            Native.SWP_NOACTIVATE);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        CreateTrayIcon();
        CompositionTarget.Rendering += OnFrame;
        _secondTimer.Tick += (_, _) => OnSecond();
        _secondTimer.Start();
        SizeChanged += (_, _) => UpdateBounds();
        UpdateBounds();

        Say("Hallo! Ich bin Piri. Ich pass ab jetzt auf deinen PC auf.", 6);
    }

    private void UpdateBounds() => _walk.SetBounds(0, Math.Max(0, ActualWidth - PiriSprite.Width));

    private void CreateTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Uhrzeit sagen", null, (_, _) => Menu_Time(this, new RoutedEventArgs()));
        menu.Items.Add("Beenden", null, (_, _) => Close());
        _tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "Piri",
            Visible = true,
            ContextMenuStrip = menu,
        };
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        CompositionTarget.Rendering -= OnFrame;
        _secondTimer.Stop();
        if (_tray != null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
    }

    // ---------- Animation ----------

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = _frameClock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - _lastFrame, 0.1); // nach Ruckler nicht springen
        _lastFrame = now;
        _time += dt;

        _walk.Paused = _sleeping || Bubble.Visibility == Visibility.Visible;
        _walk.Update(dt);

        var walking = _walk.State == WalkState.Walking && !_walk.Paused;
        FlipTransform.ScaleX = _walk.Direction;
        BobTransform.Y = walking
            ? -Math.Abs(Math.Sin(_time * 8)) * 4                 // hüpfen beim Laufen
            : Math.Sin(_time * (_sleeping ? 1.2 : 2)) * 1.5;      // atmen im Stand

        var spriteTop = ActualHeight - PiriSprite.Height - GroundMargin;
        Canvas.SetLeft(PiriSprite, _walk.X);
        Canvas.SetTop(PiriSprite, spriteTop);

        Firefly.Opacity = 0.6 + 0.4 * Math.Sin(_time * 3);
        UpdateBlink(dt);
        UpdateBubble(dt, spriteTop);
    }

    private void UpdateBlink(double dt)
    {
        if (_sleeping)
        {
            BlinkTransform.ScaleY = 0.1;
            return;
        }

        _nextBlink -= dt;
        if (_nextBlink <= 0)
        {
            BlinkTransform.ScaleY = 0.1;
            if (_nextBlink < -0.12)
            {
                BlinkTransform.ScaleY = 1;
                _nextBlink = 2.5 + _random.NextDouble() * 4;
            }
        }
    }

    private void UpdateBubble(double dt, double spriteTop)
    {
        if (Bubble.Visibility != Visibility.Visible) return;

        _bubbleTimeLeft -= dt;
        if (_bubbleTimeLeft <= 0)
        {
            Bubble.Visibility = Visibility.Collapsed;
            return;
        }

        Bubble.UpdateLayout();
        var left = _walk.X + PiriSprite.Width / 2 - Bubble.ActualWidth / 2;
        left = Math.Clamp(left, 0, Math.Max(0, ActualWidth - Bubble.ActualWidth));
        Canvas.SetLeft(Bubble, left);
        Canvas.SetTop(Bubble, Math.Max(0, spriteTop - Bubble.ActualHeight - 6));
    }

    // ---------- Verhalten ----------

    private void OnSecond()
    {
        var announcement = _clock.Check(DateTime.Now);
        if (announcement != null)
        {
            WakeUp();
            Say(announcement, 8);
        }
    }

    /// <summary>Zeigt eine Sprechblase für <paramref name="seconds"/> Sekunden.</summary>
    public void Say(string text, double seconds = 5)
    {
        BubbleText.Text = text;
        Bubble.Visibility = Visibility.Visible;
        _bubbleTimeLeft = seconds;
    }

    private void WakeUp()
    {
        _sleeping = false;
        Zzz.Visibility = Visibility.Collapsed;
    }

    private void Piri_Click(object sender, MouseButtonEventArgs e)
    {
        if (_sleeping)
        {
            WakeUp();
            Say("Hm? Oh, hallo!", 4);
            return;
        }
        Say(Phrases.Random(Phrases.Poke, _random), 4);
    }

    private void Menu_Time(object sender, RoutedEventArgs e)
    {
        WakeUp();
        Say(ClockAnnouncer.Format(DateTime.Now), 5);
    }

    private void Menu_Sleep(object sender, RoutedEventArgs e)
    {
        Bubble.Visibility = Visibility.Collapsed;
        _sleeping = true;
        Zzz.Visibility = Visibility.Visible;
    }

    private void Menu_Exit(object sender, RoutedEventArgs e) => Close();
}

internal static class Native
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const uint SWP_NOACTIVATE = 0x0010;
    public static readonly IntPtr HWND_TOPMOST = new(-1);

    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(System.Drawing.Point pt, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

    /// <summary>Skalierungsfaktor (1.0 = 100 %) des Bildschirms.</summary>
    public static double GetScaleFor(Forms.Screen screen)
    {
        try
        {
            var center = new System.Drawing.Point(screen.Bounds.Left + screen.Bounds.Width / 2,
                                                  screen.Bounds.Top + screen.Bounds.Height / 2);
            var mon = MonitorFromPoint(center, 2 /* MONITOR_DEFAULTTONEAREST */);
            return GetDpiForMonitor(mon, 0, out var dpiX, out _) == 0 ? dpiX / 96.0 : 1.0;
        }
        catch
        {
            return 1.0;
        }
    }
}
