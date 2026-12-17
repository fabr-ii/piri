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
    private readonly Settings _settings = Settings.Load();
    private readonly PiriState _state = PiriState.Load();
    private bool _gaming;
    private ReleaseInfo? _pendingUpdate;
    private DateTime _nextUpdateCheck = DateTime.Now.AddMinutes(1);
    private bool _updating;
    private LoadedSkin? _skin;
    private readonly Debouncer _gameDebounce = new(3);   // 3 Prüfungen à 2 s = erst nach ~6 s umschalten
    private DateTime? _lastNightNag;
    private readonly MediaWatcher _media = new();
    private readonly WeatherService _weather = new();
    private readonly ThirstTracker _thirst;
    private WeatherNow? _weatherNow;
    private MediaWatcher.NowPlaying? _nowPlaying;
    private bool _thirsty;

    // Anfassen: Ziehen, Hochheben, Fallen
    private bool _mouseDown, _dragging, _falling;
    private Point _grabOffset;
    private Point _downPos;
    private double _lift, _liftVelocity;

    // Hinterherschauen
    private int _lookDir;          // -1 links, +1 rechts, 0 = schaut nicht
    private bool _lookUp;
    private bool _mouseClose;
    private double _drinkTimeLeft;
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
        _thirst = new ThirstTracker(DateTime.Now, TimeSpan.FromMinutes(Math.Max(15, _settings.ThirstMinutes)));
        _thirst.Restore(_state.DrinksDay, _state.DrinksToday, _state.LastDrink);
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
        UpdateWeatherLine();
        _ = RefreshWeatherAsync();
        AutostartItem.IsChecked = Autostart.IsEnabled;
        GameModeItem.IsChecked = _settings.AutoGameMode;
        BuildOutfitMenu();
        try { SkinLoader.EnsureFolder(); } catch { /* ohne Schreibrechte eben ohne Beispiel-Skins */ }
        if (_state.Skin != null) UseSkin(_state.Skin, quiet: true);
        BuildSkinMenu();
        Updater.CleanUpOldUpdate();

        Say("Hallo! Ich bin Piri. Ich pass ab jetzt auf deinen PC auf.", 6);
    }

    private void UpdateBounds() => _walk.SetBounds(0, Math.Max(0, ActualWidth - PiriHost.Width));

    /// <summary>Piri als kleines Tray-Icon (16 px, bzw. passend zur Windows-Skalierung).</summary>
    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/piri.ico")).Stream;
            return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }
        catch
        {
            return System.Drawing.SystemIcons.Application;
        }
    }

    private void CreateTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Uhrzeit sagen", null, (_, _) => Menu_Time(this, new RoutedEventArgs()));
        menu.Items.Add("Beenden", null, (_, _) => Close());
        _tray = new Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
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

        UpdateLook();
        UpdateFall(dt);
        _walk.Paused = _sleeping || _thirsty || _drinkTimeLeft > 0 || _dragging || _falling || _mouseClose
                       || Bubble.Visibility == Visibility.Visible;
        _walk.CanNap = _nowPlaying == null && _openQuestion == null && !_thirsty;   // ohne Musik darf er dösen
        var night = NightMode.IsNight(DateTime.Now);
        _walk.NapChance = night ? 0.6 : 0.2;   // nachts ist Piri müde
        _walk.Speed = night ? 35 : 60;
        _walk.Update(dt);
        if (_walk.ConsumeWokeUp() && Bubble.Visibility != Visibility.Visible)
            Say(Phrases.Random(Phrases.WakeUp, _random), 3);
        var napping = _walk.State == WalkState.Napping;

        var walking = _walk.State == WalkState.Walking && !_walk.Paused;
        FlipTransform.ScaleX = _lookDir != 0 && !_dragging ? _lookDir : _walk.Direction;
        // Hüpfen in ganzen Sprite-Pixeln (3 px), damit die Pixelart scharf bleibt.
        var vibing = _nowPlaying != null && !walking && !_sleeping;
        BobTransform.Y = walking ? -3 * Math.Round(Math.Abs(Math.Sin(_time * 8)))
                       : vibing ? -3 * Math.Round(Math.Abs(Math.Sin(_time * Math.PI))) : 0;
        if (_drinkTimeLeft > 0) _drinkTimeLeft -= dt;
        BellyClock.Visibility = _sleeping || napping || !_clockAllowed ? Visibility.Collapsed : Visibility.Visible;
        Zzz.Visibility = _sleeping || napping ? Visibility.Visible : Visibility.Collapsed;

        var spriteTop = ActualHeight - PiriHost.Height - GroundMargin - _lift;
        Canvas.SetLeft(PiriHost, _walk.X);
        Canvas.SetTop(PiriHost, spriteTop);

        UpdateBlink(dt);
        PiriSprite.Source = Frame(PickFrame(walking, dt));

        var panelTop = PlacePanel(spriteTop);

        Canvas.SetLeft(Zzz, _walk.X + (_walk.Direction > 0 ? 6 : PiriHost.Width - 30));
        Canvas.SetTop(Zzz, spriteTop + 30 - (_time * 6 % 12));

        UpdateBubble(dt, panelTop);
    }

    /// <summary>Anzeige schwebt immer über Piri. Gibt die Oberkante der Anzeige zurück.</summary>
    private double PlacePanel(double spriteTop)
    {
        StatsPanel.UpdateLayout();
        var panelLeft = Math.Clamp(_walk.X + PiriHost.Width / 2 - StatsPanel.ActualWidth / 2,
                                   0, Math.Max(0, ActualWidth - StatsPanel.ActualWidth));
        var panelTop = spriteTop - StatsPanel.ActualHeight - 4;
        Canvas.SetLeft(StatsPanel, panelLeft);
        Canvas.SetTop(StatsPanel, panelTop);
        return panelTop;
    }

    private BitmapSource Frame(string name)
    {
        if (_skin != null && _skin.Frames.TryGetValue(name, out var custom)) return custom;
        return _frames.TryGetValue($"{_state.Outfit}/{name}", out var f) ? f : _frames[$"cap/{name}"];
    }

    private string PickFrame(bool walking, double dt)
    {
        if (_sleeping || _walk.State == WalkState.Napping)
            return (int)(_time / 1.6) % 2 == 0 ? "sleep" : "sleep2";   // ruhiges Atmen
        if (_dragging || _falling) return (int)(_time / 0.15) % 2 == 0 ? "held" : "held2";   // zappelt
        if (_drinkTimeLeft > 0) return "drink";
        if (_thirsty) return (int)(_time / 0.6) % 2 == 0 ? "thirsty" : "thirsty2";
        if (_nowPlaying != null && !walking) return (int)(_time / 0.5) % 2 == 0 ? "vibe1" : "vibe2";  // wippt im Takt
        if (_blinking) return "blink";
        if (_lookDir != 0 && !walking) return _lookUp ? "look_up" : "look_side";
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
        var maxLeft = Math.Max(0, ActualWidth - Bubble.ActualWidth);
        var top = aboveY - Bubble.ActualHeight - 6;
        double left;
        if (top >= 0)
        {
            // Normalfall: Blase sitzt über der Anzeige
            left = Math.Clamp(_walk.X + PiriHost.Width / 2 - Bubble.ActualWidth / 2, 0, maxLeft);
        }
        else
        {
            // Kein Platz nach oben: Blase neben die Anzeige setzen, damit sie nichts verdeckt
            var panelLeft = Canvas.GetLeft(StatsPanel);
            var panelRight = panelLeft + StatsPanel.ActualWidth;
            left = panelRight + 6 + Bubble.ActualWidth <= ActualWidth
                ? panelRight + 6
                : Math.Max(0, panelLeft - 6 - Bubble.ActualWidth);
            top = Math.Max(0, Canvas.GetTop(PiriHost) + PiriHost.Height - Bubble.ActualHeight);
        }
        Canvas.SetLeft(Bubble, left);
        Canvas.SetTop(Bubble, top);
    }

    // ---------- Verhalten ----------

    private async Task OnSecondAsync()
    {
        BellyClock.Text = DateTime.Now.ToString("HH:mm");

        await RefreshStatsAsync();
        _tick++;

        if (_tick % 2 == 0) SetGaming(_gameDebounce.Feed(_settings.AutoGameMode && GameWatcher.IsGameRunning(_settings.NoGameModePrograms)));
        if (_gaming)
        {
            // Im Spiel nur das Nötigste: Werte + Temperaturen, keine Animation, keine Prozess-Scans.
            if (_tick % 5 == 0) await RefreshTempsOnlyAsync();
            UpdateGameLine();
            return;
        }

        if (_tick % 5 == 0) await CheckForSuggestionsAsync();
        if (_tick % 3 == 0) await RefreshMusicAsync();
        if (_tick % 1800 == 2) await RefreshWeatherAsync();   // alle 30 Minuten
        CheckThirst();
        CheckNight();
        await CheckUpdateAsync();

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

    // ---------- Extras: Musik, Wetter, Durst ----------

    private async Task RefreshMusicAsync()
    {
        var before = _nowPlaying;
        _nowPlaying = await _media.ReadAsync();
        if (_nowPlaying is { } np)
        {
            MusicLine.Text = "♪ " + (string.IsNullOrEmpty(np.Artist) ? np.Title : $"{np.Artist} – {np.Title}");
            MusicLine.Visibility = Visibility.Visible;
            if (before?.Title != np.Title && !_sleeping && _openQuestion == null && before != null)
                Say($"Ooh, {np.Title}! Guter Song.", 4);
        }
        else
        {
            MusicLine.Visibility = Visibility.Collapsed;
        }
    }

    private async Task RefreshWeatherAsync()
    {
        _weatherNow = await _weather.ReadAsync(_settings.City) ?? _weatherNow;
        UpdateWeatherLine();
    }

    private void UpdateWeatherLine()
    {
        var drinks = _thirst.DrinksToday(DateTime.Now);
        var weather = _weatherNow is { } w ? $"{w.Icon} {w.Short}" : "· kein Wetter";
        WeatherLine.Text = $"{weather}   💧 {drinks}  ⭐ {_state.Stars}";
    }

    private void CheckThirst()
    {
        if (_thirsty || _sleeping || _openQuestion != null || !_thirst.IsThirsty(DateTime.Now)) return;
        _thirsty = true;
        Ask(new Suggestion("thirst", "Puh, ich hab sooo Durst… Trink du bitte auch ein Glas Wasser! Gibst du mir was?",
            SuggestionAction.InfoOnly), yesLabel: "Glas geben", allowNo: false, seconds: 600);
    }

    private TimeSpan DrinkCooldown => TimeSpan.FromMinutes(Math.Max(1, _settings.DrinkCooldownMinutes));

    private void GiveDrink()
    {
        var now = DateTime.Now;
        if (!_thirst.CanDrink(now, DrinkCooldown))
        {
            var wait = _thirst.WaitUntilCanDrink(now, DrinkCooldown);
            Say($"Ich hab grad erst was getrunken! In {Math.Ceiling(wait.TotalMinutes):0} Min. wieder. 💧", 4);
            return;
        }
        _thirsty = false;
        _thirst.Drink(now);
        _drinkTimeLeft = 3;

        var before = _state.Stars;
        _state.Stars++;
        _state.DrinksDay = now.Date;
        _state.DrinksToday = _thirst.DrinksToday(now);
        _state.LastDrink = now;
        _state.Save();
        UpdateWeatherLine();
        BuildOutfitMenu();

        if (Outfits.NewlyUnlocked(before, _state.Stars) is { } unlocked)
        {
            Ask(new Suggestion($"outfit:{unlocked.Id}",
                $"*schlürf* Danke! ⭐ {_state.Stars} Sterne! Ich hab was Neues freigeschaltet: {unlocked.Name}! Soll ich sie anziehen?",
                SuggestionAction.InfoOnly, unlocked.Id), yesLabel: "Anziehen!", allowNo: true);
            return;
        }
        Say($"*schlürf* Ahh, danke! ⭐ {_state.Stars}. Hast du auch was getrunken? 💧", 5);
    }

    // ---------- Outfits ----------

    private void BuildOutfitMenu()
    {
        OutfitMenu.Items.Clear();
        foreach (var o in Outfits.All)
        {
            var unlocked = _state.Stars >= o.StarsNeeded;
            var item = new MenuItem
            {
                Header = unlocked ? o.Name : $"{o.Name} (🔒 {o.StarsNeeded} ⭐)",
                IsCheckable = unlocked,
                IsChecked = o.Id == _state.Outfit,
                IsEnabled = unlocked,
            };
            item.Click += (_, _) => WearOutfit(o.Id);
            OutfitMenu.Items.Add(item);
        }
        OutfitMenu.Header = $"Outfit (⭐ {_state.Stars})";
    }

    private void WearOutfit(string id)
    {
        _state.Outfit = Outfits.ById(id).Id;
        _state.Save();
        BuildOutfitMenu();
        Say($"Wie seh ich aus? ✨", 3);
    }

    // ---------- Eigene Skins ----------

    private void SkinMenu_Opened(object sender, RoutedEventArgs e) => BuildSkinMenu();

    private void BuildSkinMenu()
    {
        SkinMenu.Items.Clear();
        var std = new MenuItem { Header = "Piri (Standard)", IsCheckable = true, IsChecked = _skin == null };
        std.Click += (_, _) => UseSkin(null);
        SkinMenu.Items.Add(std);
        foreach (var name in SkinLoader.Available())
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = _skin?.Name == name };
            item.Click += (_, _) => UseSkin(name);
            SkinMenu.Items.Add(item);
        }
        SkinMenu.Items.Add(new Separator());
        var open = new MenuItem { Header = "Skin-Ordner öffnen (mit Vorlage)…" };
        open.Click += (_, _) => OpenSkinFolder();
        SkinMenu.Items.Add(open);
    }

    private void UseSkin(string? name, bool quiet = false)
    {
        if (name == null)
        {
            _skin = null;
        }
        else
        {
            var loaded = SkinLoader.Load(name, out var error);
            if (loaded == null)
            {
                if (!quiet) Say(error ?? "Der Skin klappt nicht.", 8);
                name = null;
            }
            _skin = loaded;
        }

        _state.Skin = name;
        _state.Save();
        ApplySkinSize();
        BuildSkinMenu();
        OutfitMenu.IsEnabled = _skin == null;   // Outfits gibt's nur für den Standard-Piri
        if (!quiet && _skin != null) Say($"Neuer Look: {_skin.Name}! ✨", 4);
        else if (!quiet && name == null) Say("Wieder ganz der Alte!", 3);
    }

    /// <summary>Passt Größe und Bauch-Uhr an den Skin an.</summary>
    private void ApplySkinSize()
    {
        int cell = 40, scale = 3;
        double cx = 20.5, cy = 32;
        var showClock = true;
        if (_skin != null)
        {
            cell = _skin.CellSize;
            scale = _skin.Config.EffectiveScale(cell);
            (cx, cy) = _skin.Config.EffectiveClock(cell);
            showClock = _skin.Config.ShowClock;
        }
        var size = cell * scale;
        PiriHost.Width = PiriHost.Height = size;
        PiriSprite.Width = PiriSprite.Height = size;
        Canvas.SetLeft(BellyClock, cx * scale - BellyClock.Width / 2);
        Canvas.SetTop(BellyClock, cy * scale - 8);
        _clockAllowed = showClock;
        UpdateBounds();
    }

    private bool _clockAllowed = true;

    private void OpenSkinFolder()
    {
        try
        {
            SkinLoader.EnsureFolder();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{SkinLoader.Folder}\"")
                { UseShellExecute = true });
            Say("Da liegt die Vorlage! Mal deinen Skin in einen eigenen Ordner, dann wähl ihn unter Skin aus.", 8);
        }
        catch (Exception ex)
        {
            Say("Ordner ging nicht auf: " + ex.Message, 5);
        }
    }

    // ---------- Nacht ----------

    private void CheckNight()
    {
        var now = DateTime.Now;
        if (!_settings.NightReminder || _openQuestion != null || _sleeping || !NightMode.ShouldNag(now, _lastNightNag)) return;
        _lastNightNag = now;
        WakeUp();
        Say(NightMode.BedtimeText(now), 8);
    }

    // ---------- Gaming-Modus ----------

    private void SetGaming(bool on)
    {
        if (on == _gaming) return;
        _gaming = on;

        if (on)
        {
            // Animation komplett anhalten: kein Neuzeichnen mehr in jedem Bild.
            CompositionTarget.Rendering -= OnFrame;
            if (_openQuestion != null) AnswerQuestion(false, timedOut: true);
            Bubble.Visibility = Visibility.Collapsed;
            _lift = 0; _falling = false; _dragging = false;
            BobTransform.Y = 0;
            PiriSprite.Source = Frame("idle");
            Zzz.Visibility = Visibility.Collapsed;
            StatsGrid.Visibility = Visibility.Collapsed;
            WeatherLine.Visibility = Visibility.Collapsed;
            MusicLine.Visibility = Visibility.Collapsed;
            GameLine.Visibility = Visibility.Visible;
            UpdateGameLine();
            Canvas.SetTop(PiriHost, ActualHeight - PiriHost.Height - GroundMargin);
            PlacePanel(ActualHeight - PiriHost.Height - GroundMargin);
        }
        else
        {
            GameLine.Visibility = Visibility.Collapsed;
            StatsGrid.Visibility = Visibility.Visible;
            WeatherLine.Visibility = Visibility.Visible;
            _lastFrame = _frameClock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnFrame;
            Say("GG! Pause vom Zocken? Trink was! 💧", 5);
        }
    }

    private void UpdateGameLine()
    {
        if (!_gaming || _lastStats is not { } s) return;
        string T(double? t) => t is { } v ? $" {v:0}°" : "";
        GameLine.Text = $"🎮 {GameWatcher.LastProgram ?? "Vollbild"} · CPU {s.CpuText}{T(_cpuTemp)} · GPU {s.GpuText}{T(_gpuTemp)} · RAM {s.RamPercent:0}%";
        PlacePanel(ActualHeight - PiriHost.Height - GroundMargin);

        // Hitzewarnung bleibt auch im Spiel an.
        if (_lastStats is { } st && _openQuestion == null)
        {
            var hot = _suggestions.Evaluate(new MonitorSnapshot(DateTime.Now, st, Array.Empty<ProgramUsage>(), _cpuTemp, _gpuTemp));
            if (hot is { Action: SuggestionAction.InfoOnly })
            {
                _suggestions.MarkShown(hot, DateTime.Now);
                GameLine.Text = "🔥 " + GameLine.Text;
            }
        }
    }

    private async Task RefreshTempsOnlyAsync()
    {
        try
        {
            (_cpuTemp, _gpuTemp) = await Task.Run(_temps.Read);
        }
        catch
        {
            // egal
        }
    }

    private void Menu_GameMode(object sender, RoutedEventArgs e)
    {
        _settings.AutoGameMode = GameModeItem.IsChecked;
        _settings.Save();
        Say(_settings.AutoGameMode ? "Okay, beim Zocken halte ich mich zurück." : "Okay, ich bleibe immer wach.", 4);
    }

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
    private void Ask(Suggestion suggestion, string? yesLabel = null, bool? allowNo = null, double seconds = 60)
    {
        WakeUp();
        _openQuestion = suggestion;
        _suggestions.MarkShown(suggestion, DateTime.Now);
        var info = suggestion.Action == SuggestionAction.InfoOnly;
        YesButton.Content = yesLabel ?? (info ? "Okay" : "Ja");
        NoButton.Visibility = (allowNo ?? !info) ? Visibility.Visible : Visibility.Collapsed;
        Say(suggestion.Text, seconds);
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
            Bubble.Visibility = Visibility.Collapsed;  // keine Antwort = nichts tun (Durst bleibt aber)
            return;
        }

        if (q.Key == "thirst")
        {
            GiveDrink();
            return;
        }

        if (q.Key.StartsWith("outfit:", StringComparison.Ordinal))
        {
            if (yes) WearOutfit(q.Target!);
            else Say("Okay! Du findest es unter Rechtsklick → Outfit.", 4);
            return;
        }

        if (q.Key == "update")
        {
            if (!yes)
            {
                _state.DeclinedUpdate = q.Target;
                _state.Save();
                _pendingUpdate = null;
                Say("Okay, ich bleib so. Unter Rechtsklick → Nach Updates suchen kannst du's später machen.", 5);
                return;
            }
            _ = InstallUpdateAsync();
            return;
        }

        if (q.Key == "claude")
        {
            if (!yes)
            {
                Say("Okay, dann behalte ich das für mich.", 4);
                return;
            }
            Say("Moment, ich frage Claude…", 30);
            _ = AskClaudeAsync(q.Target!);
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
        _walk.WakeUp();
        _sleeping = false;
        Zzz.Visibility = Visibility.Collapsed;
    }

    // ---------- Anfassen ----------

    private void Piri_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _mouseDown = true;
        _downPos = e.GetPosition(Stage);
        _grabOffset = e.GetPosition(PiriHost);
        PiriHost.CaptureMouse();
        e.Handled = true;
    }

    private void Piri_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_mouseDown) return;
        var pos = e.GetPosition(Stage);
        if (!_dragging && (pos - _downPos).Length < 6) return;   // kleiner Wackler = Klick

        if (!_dragging)
        {
            _dragging = true;
            _falling = false;
            WakeUp();
            if (_openQuestion == null) Say("Huch! Wohin geht's?", 2);
        }

        _walk.Teleport(pos.X - _grabOffset.X);
        var ground = ActualHeight - PiriHost.Height - GroundMargin;
        var maxLift = Math.Max(0, ground - 60);
        _lift = Math.Clamp(ground - (pos.Y - _grabOffset.Y), 0, maxLift);
    }

    private void Piri_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_mouseDown) return;
        _mouseDown = false;
        PiriHost.ReleaseMouseCapture();

        if (_dragging)
        {
            _dragging = false;
            _liftVelocity = 0;
            _falling = _lift > 0;
            if (!_falling && _openQuestion == null) Say("Danke fürs Tragen!", 2);
            return;
        }
        Piri_Click(sender, e);
    }

    /// <summary>Nach dem Loslassen fällt Piri runter und hüpft einmal auf.</summary>
    private void UpdateFall(double dt)
    {
        if (!_falling) return;
        _liftVelocity -= 2400 * dt;
        _lift += _liftVelocity * dt;
        if (_lift > 0) return;

        _lift = 0;
        if (_liftVelocity < -350)
        {
            _liftVelocity = -_liftVelocity * 0.35;   // kleiner Hüpfer
            return;
        }
        _falling = false;
        _liftVelocity = 0;
        if (_openQuestion == null) Say(Phrases.Random(Phrases.Landed, _random), 3);
    }

    // ---------- Hinterherschauen ----------

    /// <summary>Ist die Maus in der Nähe, dreht Piri sich zu ihr und schaut (ggf. nach oben).</summary>
    private void UpdateLook()
    {
        _lookDir = 0;
        _mouseClose = false;
        if (_sleeping || _dragging || _walk.State == WalkState.Napping || !Native.GetCursorPos(out var cursor)) return;

        Point center;
        try { center = PiriHost.PointToScreen(new Point(PiriHost.Width / 2, PiriHost.Height / 2)); }
        catch { return; }   // Fenster noch nicht sichtbar

        var scale = Native.GetScaleFor(Forms.Screen.FromPoint(new System.Drawing.Point(cursor.X, cursor.Y)));
        var dx = (cursor.X - center.X) / scale;
        var dy = (cursor.Y - center.Y) / scale;
        if (Math.Abs(dx) > 450 || Math.Abs(dy) > 450) return;

        _lookDir = dx >= 0 ? 1 : -1;
        _lookUp = dy < -70;
        _mouseClose = Math.Abs(dx) < 160 && Math.Abs(dy) < 220;   // ganz nah: stehen bleiben und gucken
    }

    private void Piri_Click(object sender, MouseButtonEventArgs e)
    {
        if (_walk.State == WalkState.Napping && !_sleeping)
        {
            WakeUp();
            Say("Hmpf… *gähn* Ich bin wach!", 3);
            return;
        }
        if (_thirsty && _openQuestion == null)
        {
            GiveDrink();
            return;
        }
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

    private void Menu_Drink(object sender, RoutedEventArgs e)
    {
        if (_openQuestion?.Key == "thirst") AnswerQuestion(true);
        else GiveDrink();
    }

    private void Menu_Autostart(object sender, RoutedEventArgs e)
    {
        try
        {
            Autostart.Set(AutostartItem.IsChecked);
            Say(AutostartItem.IsChecked
                ? "Juhu, ab jetzt starte ich mit Windows! Lass die Piri.exe am besten da liegen, wo sie jetzt ist."
                : "Okay, ich starte nicht mehr automatisch.", 6);
        }
        catch (Exception ex)
        {
            AutostartItem.IsChecked = Autostart.IsEnabled;
        GameModeItem.IsChecked = _settings.AutoGameMode;
        BuildOutfitMenu();
        try { SkinLoader.EnsureFolder(); } catch { /* ohne Schreibrechte eben ohne Beispiel-Skins */ }
        if (_state.Skin != null) UseSkin(_state.Skin, quiet: true);
        BuildSkinMenu();
            Say("Das hat nicht geklappt: " + ex.Message, 5);
        }
    }

    private void Menu_Settings(object sender, RoutedEventArgs e)
    {
        _settings.Save();
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", $"\"{Settings.FilePath}\"")
            { UseShellExecute = true });
        Say("Speichern und mich neu starten, dann gilt's.", 5);
    }

    // ---------- Updates ----------

    /// <summary>Schaut alle 6 Stunden nach einer neuen Version und fragt dann, ob Piri sich updaten soll.</summary>
    private async Task CheckUpdateAsync()
    {
        if (!_settings.CheckForUpdates || _updating) return;
        if (_pendingUpdate == null && DateTime.Now >= _nextUpdateCheck)
        {
            _nextUpdateCheck = DateTime.Now.AddHours(6);
            var found = await Updater.CheckAsync();
            if (found != null && found.Tag != _state.DeclinedUpdate) _pendingUpdate = found;
        }
        // Nicht mitten in eine andere Frage, ins Nickerchen oder beim Zocken platzen – dann eben später.
        if (_pendingUpdate is { } r && _openQuestion == null && !_sleeping && !_thirsty && !_dragging)
            AskUpdate(r);
    }

    private void AskUpdate(ReleaseInfo r) =>
        Ask(new Suggestion("update", Updates.QuestionText(r), SuggestionAction.InfoOnly, r.Tag),
            yesLabel: "Updaten", allowNo: true, seconds: 120);

    private async void Menu_Update(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        if (_openQuestion != null) AnswerQuestion(false, timedOut: true);
        Say("Ich schau mal nach…", 10);
        var found = await Updater.CheckAsync();
        if (found == null)
        {
            Say($"Ich bin schon aktuell (Version {Updater.Current}). ✨", 5);
            return;
        }
        _pendingUpdate = found;
        AskUpdate(found);
    }

    private async Task InstallUpdateAsync()
    {
        if (_pendingUpdate is not { } r) return;
        _updating = true;
        Say("Ich lade mein Update… 📦", 120);
        var error = await Updater.DownloadAndStartAsync(r);
        if (error != null)
        {
            _updating = false;
            Say(error, 8);
            return;
        }
        Say("Bis gleich! Ich zieh mich nur kurz um. 🔄", 3);
        await Task.Delay(1500);
        Close();   // Der neue Piri wartet, bis ich zu bin, und startet dann selbst.
    }

    // ---------- Frag Piri ----------

    private void Menu_Ask(object sender, RoutedEventArgs e)
    {
        if (_openQuestion != null) return;
        WakeUp();
        var dlg = new AskWindow();
        var p = PiriHost.PointToScreen(new Point(0, 0));
        var source = PresentationSource.FromVisual(this);
        var m = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var dip = m.Transform(p);
        dlg.Left = Math.Max(0, dip.X - 100);
        dlg.Top = Math.Max(0, dip.Y - 120);
        if (dlg.ShowDialog() == true && dlg.Question is { } q) Answer(q);
    }

    private void Answer(string question)
    {
        var now = DateTime.Now;
        switch (AskRouter.Classify(question))
        {
            case AskTopic.Time:
                Say($"Es ist {now:HH:mm} Uhr, {now.ToString("dddd, d. MMMM", System.Globalization.CultureInfo.GetCultureInfo("de-DE"))}.", 6);
                break;
            case AskTopic.Weather:
                Say(_weatherNow is { } w
                    ? $"In {w.City} sind es {w.TemperatureC:0} °C, {w.Description}."
                    : "Ich hab gerade kein Wetter. Bin ich offline?", 6);
                break;
            case AskTopic.Pc:
                Say(_lastStats is { } s
                    ? $"CPU {s.CpuText}, RAM {s.RamText}, GPU {s.GpuText}, SSD {s.DiskText}. "
                      + (s.CpuPercent > 80 || s.RamPercent > 85 ? "Ganz schön was los!" : "Alles entspannt.")
                    : "Moment, ich messe noch…", 7);
                break;
            case AskTopic.Music:
                Say(_nowPlaying is { } np ? $"Gerade läuft {np.Title} von {np.Artist}. 🎶" : "Gerade läuft keine Musik.", 6);
                break;
            case AskTopic.Drink:
                Say($"Ich hab heute {_thirst.DrinksToday(now)} Gläser bekommen. Und du? Trink was! 💧", 6);
                break;
            case AskTopic.Greeting:
                Say("Hey! Schön, dass du mit mir redest. 😊", 4);
                break;
            default:
                Ask(new Suggestion("claude", "Hm, das ist knifflig. Darf ich Claude um Hilfe fragen?",
                    SuggestionAction.InfoOnly, question), yesLabel: "Ja", allowNo: true);
                break;
        }
    }

    private async Task AskClaudeAsync(string question)
    {
        var ctx = _lastStats is { } s
            ? $"CPU {s.CpuText}, RAM {s.RamText}, GPU {s.GpuText}, SSD {s.DiskText}, CPU-Temp {_cpuTemp?.ToString("0") ?? "?"} °C, GPU-Temp {_gpuTemp?.ToString("0") ?? "?"} °C"
            : "unbekannt";
        var answer = await new ClaudeHelper(_settings.AnthropicApiKey).AskAsync(question, ctx);
        Say(answer, Math.Clamp(answer.Length / 12.0, 8, 40));
    }
}

internal static class Native
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const uint SWP_NOACTIVATE = 0x0010;
    public static readonly IntPtr HWND_TOPMOST = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);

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
