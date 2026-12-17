using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Piri.Core;
using Forms = System.Windows.Forms;

namespace Piri;

public partial class MainWindow : Window
{
    private const double GroundMargin = 0;

    private readonly WalkController _walk;
    private readonly ClockAnnouncer _clock = new(DateTime.Now);
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private readonly DispatcherTimer _secondTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Random _random = new();
    private readonly SystemMonitor _monitor = new();
    private readonly ProcessSampler _processes = new();
    private readonly TemperatureReader _temps = new();
    private readonly SuggestionEngine _suggestions = new();
    private Suggestion? _openQuestion;
    private int _tick;
    private double? _tempFolderGb;
    private double? _cpuTemp, _gpuTemp;
    private readonly Dictionary<string, BitmapSource> _frames = new();
    private Forms.NotifyIcon? _tray;
    private bool _readingStats;
    private double _walkAnim;

    private double _lastFrame;
    private double _time;
    private double _bubbleTimeLeft;
    private double _nextBlink = 3;
    private bool _blinking;
    private bool _sleeping;

    public MainWindow()
    {
        InitializeComponent();
        LoadFrames();
        _walk = new WalkController(0, Width - PiriHost.Width);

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

    /// <summary>Legt das Fenster als Streifen an den untersten Rand des Zweitbildschirms.</summary>
    private void PlaceOnSecondScreen(IntPtr hwnd)
    {
        var screen = Forms.Screen.AllScreens.FirstOrDefault(s => !s.Primary) ?? Forms.Screen.PrimaryScreen!;
        // Ganzer Bildschirm statt Arbeitsbereich: Die Taskleiste blendet sich aus,
        // Piri sitzt deshalb direkt am unteren Rand.
        var area = screen.Bounds;

        // Höhe in Pixeln anhand der DPI des Zielbildschirms grob abschätzen.
        var heightPx = (int)Math.Round(Height * Native.GetScaleFor(screen));
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, area.Left, area.Bottom - heightPx, area.Width, heightPx,
            Native.SWP_NOACTIVATE);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        CreateTrayIcon();
        CompositionTarget.Rendering += OnFrame;
        _secondTimer.Tick += async (_, _) => await OnSecondAsync();
        _secondTimer.Start();
        SizeChanged += (_, _) => UpdateBounds();
        UpdateBounds();
        BellyClock.Text = DateTime.Now.ToString("HH:mm");

        Say("Hallo! Ich bin Piri. Ich pass ab jetzt auf deinen PC auf.", 6);
    }

    private void UpdateBounds() => _walk.SetBounds(0, Math.Max(0, ActualWidth - PiriHost.Width));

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
        _monitor.Dispose();
        _temps.Dispose();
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
        // Hüpfen in ganzen Sprite-Pixeln (3 px), damit die Pixelart scharf bleibt.
        BobTransform.Y = walking ? -3 * Math.Round(Math.Abs(Math.Sin(_time * 8))) : 0;
        BellyClock.Visibility = _sleeping ? Visibility.Collapsed : Visibility.Visible;

        var spriteTop = ActualHeight - PiriHost.Height - GroundMargin;
        Canvas.SetLeft(PiriHost, _walk.X);
        Canvas.SetTop(PiriHost, spriteTop);

        UpdateBlink(dt);
        PiriSprite.Source = _frames[PickFrame(walking, dt)];

        // Anzeige schwebt immer über Piri.
        StatsPanel.UpdateLayout();
        var panelLeft = Math.Clamp(_walk.X + PiriHost.Width / 2 - StatsPanel.ActualWidth / 2,
                                   0, Math.Max(0, ActualWidth - StatsPanel.ActualWidth));
        var panelTop = spriteTop - StatsPanel.ActualHeight - 4;
        Canvas.SetLeft(StatsPanel, panelLeft);
        Canvas.SetTop(StatsPanel, panelTop);

        Canvas.SetLeft(Zzz, _walk.X + (_walk.Direction > 0 ? 6 : PiriHost.Width - 30));
        Canvas.SetTop(Zzz, spriteTop + 30 - (_time * 6 % 12));

        UpdateBubble(dt, panelTop);
    }

    private string PickFrame(bool walking, double dt)
    {
        if (_sleeping) return (int)(_time / 1.6) % 2 == 0 ? "sleep" : "sleep2";   // ruhiges Atmen
        if (_blinking) return "blink";
        if (!walking) return (int)(_time / 0.8) % 2 == 0 ? "idle" : "idle2";      // Schwanz wippt
        _walkAnim += dt;
        return (int)(_walkAnim * 5) % 2 == 0 ? "walk1" : "walk2";
    }

    private void LoadFrames()
    {
        var sheet = SpriteSheet.LoadPiri();
        foreach (var name in sheet.FrameNames)
        {
            var bmp = BitmapSource.Create(sheet.Width, sheet.Height, 96, 96, PixelFormats.Pbgra32, null,
                                          sheet.ToBgra32(name), sheet.Width * 4);
            bmp.Freeze();
            _frames[name] = bmp;
        }
    }

    private void UpdateBlink(double dt)
    {
        _nextBlink -= dt;
        _blinking = _nextBlink <= 0;
        if (_nextBlink < -0.12)
        {
            _blinking = false;
            _nextBlink = 2.5 + _random.NextDouble() * 4;
        }
    }

    private void UpdateBubble(double dt, double aboveY)
    {
        if (Bubble.Visibility != Visibility.Visible) return;

        _bubbleTimeLeft -= dt;
        if (_bubbleTimeLeft <= 0)
        {
            if (_openQuestion != null) AnswerQuestion(false, timedOut: true);
            else Bubble.Visibility = Visibility.Collapsed;
            return;
        }

        Bubble.UpdateLayout();
        var left = _walk.X + PiriHost.Width / 2 - Bubble.ActualWidth / 2;
        left = Math.Clamp(left, 0, Math.Max(0, ActualWidth - Bubble.ActualWidth));
        Canvas.SetLeft(Bubble, left);
        Canvas.SetTop(Bubble, Math.Max(0, aboveY - Bubble.ActualHeight - 6));
    }

    // ---------- Verhalten ----------

    private async Task OnSecondAsync()
    {
        BellyClock.Text = DateTime.Now.ToString("HH:mm");

        await RefreshStatsAsync();
        _tick++;
        if (_tick % 5 == 0) await CheckForSuggestionsAsync();

        var announcement = _clock.Check(DateTime.Now);
        if (announcement != null)
        {
            WakeUp();
            Say(announcement, 8);
        }
    }

    private async Task RefreshStatsAsync()
    {
        if (_readingStats) return;
        _readingStats = true;
        try
        {
            // Messen im Hintergrund, damit Piri nie ruckelt.
            var stats = await Task.Run(_monitor.Read);
            _lastStats = stats;
            SetBar(CpuBar, stats.CpuPercent);
            SetBar(RamBar, stats.RamPercent);
            SetBar(GpuBar, stats.GpuPercent ?? 0);
            SetBar(DiskBar, stats.DiskPercent);
            CpuText.Text = stats.CpuText;
            RamText.Text = stats.RamText;
            GpuText.Text = stats.GpuText;
            DiskText.Text = stats.DiskText;
        }
        catch
        {
            // Messfehler sind kein Grund abzustürzen.
        }
        finally
        {
            _readingStats = false;
        }
    }

    private SystemStats? _lastStats;

    /// <summary>Alle 5 Sekunden: Programme messen, Temperaturen lesen und ggf. etwas vorschlagen.</summary>
    private async Task CheckForSuggestionsAsync()
    {
        if (_lastStats is not { } stats || _checking) return;
        _checking = true;
        try
        {
            var refreshTemp = _tick % 600 == 5;   // Temp-Ordner nur alle 10 Minuten messen
            var (programs, temps, tempGb) = await Task.Run(() =>
                (_processes.Sample(), _temps.Read(), refreshTemp ? PiriActions.TempFolderSizeGb() : (double?)null));
            (_cpuTemp, _gpuTemp) = temps;
            if (tempGb != null) _tempFolderGb = tempGb;
            TempText.Text = $"CPU {Fmt(_cpuTemp)}  GPU {Fmt(_gpuTemp)}";

            if (_openQuestion != null || _sleeping) return;
            var suggestion = _suggestions.Evaluate(new MonitorSnapshot(DateTime.Now, stats, programs, _cpuTemp, _gpuTemp, _tempFolderGb));
            if (suggestion != null) Ask(suggestion);
        }
        catch
        {
            // Beim Messen soll Piri nie abstürzen.
        }
        finally
        {
            _checking = false;
        }

        static string Fmt(double? t) => t is { } v ? $"{v:0}°" : "–";
    }

    private bool _checking;

    /// <summary>Zeigt einen Vorschlag mit Ja/Nein (bzw. "Okay" bei reinen Hinweisen).</summary>
    private void Ask(Suggestion suggestion)
    {
        WakeUp();
        _openQuestion = suggestion;
        _suggestions.MarkShown(suggestion, DateTime.Now);
        var info = suggestion.Action == SuggestionAction.InfoOnly;
        YesButton.Content = info ? "Okay" : "Ja";
        NoButton.Visibility = info ? Visibility.Collapsed : Visibility.Visible;
        BubbleButtons.Visibility = Visibility.Visible;
        Say(suggestion.Text, 60);
        BubbleButtons.Visibility = Visibility.Visible;
    }

    private void Yes_Click(object sender, RoutedEventArgs e) => AnswerQuestion(true);

    private void No_Click(object sender, RoutedEventArgs e) => AnswerQuestion(false);

    private void AnswerQuestion(bool yes, bool timedOut = false)
    {
        var q = _openQuestion;
        _openQuestion = null;
        BubbleButtons.Visibility = Visibility.Collapsed;
        if (q == null) return;

        if (timedOut)
        {
            Bubble.Visibility = Visibility.Collapsed;  // keine Antwort = nichts tun
            return;
        }

        if (!yes)
        {
            _suggestions.MarkDeclined(q, DateTime.Now);
            Say("Okay, ich lass es. Ich frag später nicht gleich wieder.", 4);
            return;
        }

        if (q.Action == SuggestionAction.InfoOnly)
        {
            Bubble.Visibility = Visibility.Collapsed;
            return;
        }

        Say("Mach ich…", 3);
        Task.Run(() => PiriActions.Run(q)).ContinueWith(t => Dispatcher.Invoke(() => Say(t.Result, 6)));
    }

    private static void SetBar(System.Windows.Shapes.Rectangle bar, double percent)
    {
        bar.Tag ??= bar.Fill;                      // Originalfarbe merken
        bar.Width = 60 * Math.Clamp(percent, 0, 100) / 100;
        bar.Fill = percent >= 90 ? Brushes.OrangeRed : (Brush)bar.Tag;   // rot bei Volllast
    }

    /// <summary>Zeigt eine Sprechblase für <paramref name="seconds"/> Sekunden.</summary>
    public void Say(string text, double seconds = 5)
    {
        if (_openQuestion != null && text != _openQuestion.Text) return;   // offene Frage nicht überschreiben
        BubbleButtons.Visibility = Visibility.Collapsed;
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
        if (_openQuestion != null) AnswerQuestion(false, timedOut: true);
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
