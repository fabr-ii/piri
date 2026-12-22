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

    // Wetter-Look
    private WeatherLook _look;
    private WeatherLook? _lookOverride;
    private readonly Precipitation _precip = new(1, 1);
    private WriteableBitmap? _precipBitmap;
    private byte[] _precipBuffer = Array.Empty<byte>();
    private readonly Dictionary<string, BitmapSource?> _shadeCache = new();
    private static readonly uint[] PiriEyes = { 0xD8FFF5, 0x7FFFE0 };
    private const double UmbrellaW = 52, UmbrellaH = 40, UmbrellaAnchorX = 12, UmbrellaAnchorY = 38;   // siehe tools/draw_umbrella.py

    // Auf Fenster klettern
    private enum PerchState { Ground, Jumping, Perched, Dropping }
    private PerchState _perch;
    private PerchSpot? _spot;
    private int _spotWindowLeft;
    private IntPtr _hwnd;
    private System.Drawing.Rectangle _screen;
    private double _scale = 1;
    private int _stripHeightPx;
    private double _stripBottom;
    private double _jumpT, _jumpFrom, _jumpTo, _jumpFromX, _jumpToX, _dropVelocity, _perchCheck;
    private DateTime _perchUntil, _nextPerchTry = DateTime.Now.AddMinutes(2);
    private bool _forceClimb;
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

    private double _lastFrame;
    private double _time;
    private double _bubbleTimeLeft;
    private double _nextBlink = 3;
    private bool _blinking;
    private readonly Animator _anim = new();
    private readonly Flight _flight = new();
    private readonly Dictionary<string, BitmapSource> _fxCache = new();
    private double _firstImpact;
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
        _hwnd = hwnd;
        _screen = screen.Bounds;
        _scale = Native.GetScaleFor(screen);
        // Höhe in Pixeln anhand der DPI des Zielbildschirms grob abschätzen.
        _stripHeightPx = (int)Math.Round(Height * _scale);
        MoveStrip(_screen.Bottom);
    }

    /// <summary>Setzt die Unterkante von Piris Streifen (Bildschirmpixel). Normal = Bildschirmrand, beim Klettern = Fensterkante.</summary>
    private void MoveStrip(double bottomPx)
    {
        _stripBottom = bottomPx;
        if (_hwnd == IntPtr.Zero) return;
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _screen.Left, (int)Math.Round(bottomPx) - _stripHeightPx,
            _screen.Width, _stripHeightPx, Native.SWP_NOACTIVATE);
    }

    /// <summary>Oberster sichtbarer Punkt im Streifen (DIP). Ragt der Streifen oben aus dem Bildschirm, ist das > 0.</summary>
    private double VisibleTop => Math.Max(0, (_screen.Top - (_stripBottom - _stripHeightPx)) / _scale);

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
        ClimbItem.IsChecked = _settings.ClimbWindows;
        BuildOutfitMenu();
        try { SkinLoader.EnsureFolder(); } catch { /* ohne Schreibrechte eben ohne Beispiel-Skins */ }
        if (_state.Skin != null) UseSkin(_state.Skin, quiet: true);
        BuildSkinMenu();
        Updater.CleanUpOldUpdate();

        Say("Hallo! Ich bin Piri. Ich pass ab jetzt auf deinen PC auf.", 6);
    }

    private void UpdateBounds()
    {
        if (_perch == PerchState.Perched && _spot != null)
        {
            // auf dem Fenster: nur auf dem freien Stück der Kante laufen (Füße dürfen etwas überstehen)
            var min = (_spot.Left - _screen.Left) / _scale - PiriHost.Width * 0.3;
            var max = (_spot.Right - _screen.Left) / _scale - PiriHost.Width * 0.7;
            _walk.SetBounds(min, Math.Max(min, max));
        }
        else
        {
            _walk.SetBounds(0, Math.Max(0, ActualWidth - PiriHost.Width));
        }
        ResizeWeatherLayer();
    }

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
        UpdatePerch(dt);
        var airborne = _perch is PerchState.Jumping or PerchState.Dropping;
        _walk.Paused = _sleeping || _thirsty || _drinkTimeLeft > 0 || _dragging || _falling || _mouseClose || airborne
                       || Bubble.Visibility == Visibility.Visible || _anim.Busy;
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
        UpdateBlink(dt);
        // Fliegende Skins (z. B. Drache Funke): beim Laufen abheben, beim Stehenbleiben landen
        var canFly = _skin?.Config.Flying == true && !_dragging && !_falling && !airborne;
        if (!canFly) _flight.Reset();
        else if (_flight.Update(dt, walking)) _anim.Land(0.5);
        var inAir = _flight.Airborne;
        var anim = _anim.Update(dt, new AnimInput(
            Sleeping: (_sleeping || napping) && !inAir, Held: _dragging || _falling || airborne, Drinking: _drinkTimeLeft > 0,
            Thirsty: _thirsty, Vibing: _nowPlaying != null && !inAir, Walking: walking || inAir, Blinking: _blinking,
            Look: _lookDir != 0 && !walking && !inAir ? (_lookUp ? 2 : 1) : 0));
        // Hüpfen in ganzen Sprite-Pixeln (3 px), damit die Pixelart scharf bleibt.
        var vibing = _nowPlaying != null && !walking && !_sleeping && !_anim.Busy;
        BobTransform.Y = vibing ? -3 * Math.Round(Math.Abs(Math.Sin(_time * Math.PI))) : -3 * anim.Bob;
        if (_drinkTimeLeft > 0) _drinkTimeLeft -= dt;
        BellyClock.Visibility = _sleeping || napping || !_clockAllowed ? Visibility.Collapsed : Visibility.Visible;
        Zzz.Visibility = (_sleeping || napping) && !_anim.FallingAsleep ? Visibility.Visible : Visibility.Collapsed;

        var spriteTop = ActualHeight - PiriHost.Height - GroundMargin - _lift - Math.Round(_flight.Height);
        Canvas.SetLeft(PiriHost, _walk.X);
        Canvas.SetTop(PiriHost, spriteTop);

        PiriSprite.Source = Compose(anim);
        AccessoryFlip.ScaleX = FlipTransform.ScaleX;
        UmbrellaImage.Visibility = _look == WeatherLook.Rain && !_sleeping && !napping && !_dragging && !_falling && !airborne && !inAir
            ? Visibility.Visible : Visibility.Collapsed;
        UpdateWeatherLayer(dt);

        // Schirm ragt über Piri hinaus: Anzeige entsprechend höher, damit sie nie verdeckt wird
        var overhang = UmbrellaImage.Visibility == Visibility.Visible ? Math.Max(0, -Canvas.GetTop(UmbrellaImage)) : 0;
        var panelTop = PlacePanel(spriteTop - overhang);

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

    /// <summary>
    /// Fertiges Bild: Sonnenbrille, flackernde Laterne (abends heller) und Federn beim Landen.
    /// Jede Kombination wird einmal berechnet und gemerkt – das kostet praktisch keine Leistung.
    /// </summary>
    private BitmapSource Compose(AnimFrame a)
    {
        var sun = _look == WeatherLook.Sun;
        var src = sun ? WithSunglasses(a.Frame) : Frame(a.Frame);
        var glow = _skin == null;   // eigene Skins haben keinen Lichtschein
        if (a.Squash == Squash.None && !glow) return src;
        var hour = DateTime.Now.Hour;
        var evening = hour >= 19 || hour < 7;
        var key = $"{_skin?.Name ?? _state.Outfit}|{a.Frame}|{sun}|{a.Squash}|{(glow ? a.Lantern : -1)}|{evening}";
        if (_fxCache.TryGetValue(key, out var done)) return done;
        var result = src;
        try
        {
            var (px, w, h, format) = Pixels(src);
            if (glow) px = SpriteEffects.LanternGlow(px, a.Lantern, evening) ?? px;
            if (a.Squash != Squash.None)
            {
                var (sx, sy) = SpriteEffects.Factors(a.Squash);
                px = SpriteEffects.Stretch(px, w, h, sx, sy);
            }
            var bmp = BitmapSource.Create(w, h, 96, 96, format, null, px, w * 4);
            bmp.Freeze();
            result = bmp;
        }
        catch
        {
            // dann eben ohne Effekt
        }
        _fxCache[key] = result;
        return result;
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
        var minTop = VisibleTop;
        double left;
        if (top >= minTop)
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
            top = Math.Max(minTop, Canvas.GetTop(PiriHost) + PiriHost.Height - Bubble.ActualHeight);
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
        var hadWeather = _weatherNow != null;
        _weatherNow = await _weather.ReadAsync(_settings.City) ?? _weatherNow;
        UpdateWeatherLine();
        ApplyWeatherLook(announce: hadWeather);   // beim Start nicht gleich über das "Hallo" quatschen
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

        // Regenschirm: Griff an Piris Schwanzspitze bzw. an die Stelle aus skin.json
        var (ux, uy) = _skin?.Config.EffectiveUmbrella(cell) ?? (4.0, 22.0);
        var us = scale * cell / 40.0;
        AccessoryLayer.Width = AccessoryLayer.Height = size;
        UmbrellaImage.Width = UmbrellaW * us;
        UmbrellaImage.Height = UmbrellaH * us;
        Canvas.SetLeft(UmbrellaImage, ux * scale - UmbrellaAnchorX * us);
        Canvas.SetTop(UmbrellaImage, uy * scale - UmbrellaAnchorY * us);
        _shadeCache.Clear();
        _fxCache.Clear();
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
            if (_perch != PerchState.Ground) BackToGround();
            WeatherLayer.Visibility = Visibility.Collapsed;
            UmbrellaImage.Visibility = Visibility.Collapsed;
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
        GameLine.Text = $"🕒 {DateTime.Now:HH:mm} · 🎮 {GameWatcher.LastProgram ?? "Vollbild"} · CPU {s.CpuText}{T(_cpuTemp)} · GPU {s.GpuText}{T(_gpuTemp)} · RAM {s.RamPercent:0}%";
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
        if (_perch != PerchState.Ground) return;                 // auf dem Fenster: Klick = runterspringen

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
        if (_firstImpact == 0) _firstImpact = -_liftVelocity;
        if (_liftVelocity < -350)
        {
            _liftVelocity = -_liftVelocity * 0.35;   // kleiner Hüpfer
            return;
        }
        _falling = false;
        _liftVelocity = 0;
        _anim.Land(_firstImpact / 1200);
        _firstImpact = 0;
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
        if (_perch == PerchState.Perched)
        {
            StartDrop("Okay, ich komm runter!");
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

    // ---------- Wetter-Look ----------

    /// <summary>Sonne → Sonnenbrille, Regen → Schirm + Tropfen, Schnee → Flocken, die unten liegen bleiben.</summary>
    private void ApplyWeatherLook(bool announce = false)
    {
        var before = _look;
        _look = _lookOverride ?? _weatherNow?.Look ?? WeatherLook.None;
        _precip.Kind = _look;
        _precip.Intensity = _lookOverride != null ? 0.65 : _weatherNow?.Intensity ?? 0.5;
        if (!announce || before == _look || _openQuestion != null || _sleeping) return;
        switch (_look)
        {
            case WeatherLook.Sun: Say("Die Sonne scheint! 😎", 4); break;
            case WeatherLook.Rain: Say("Es regnet… gut, dass ich meinen Schirm hab! ☂", 5); break;
            case WeatherLook.Snow: Say("Es schneit! ❄ Bald liegt hier alles weiß.", 5); break;
        }
    }

    private void Menu_WeatherLook(object sender, RoutedEventArgs e)
    {
        var tag = (sender as MenuItem)?.Tag as string;
        _lookOverride = Enum.TryParse<WeatherLook>(tag, out var look) ? look : null;
        ApplyWeatherLook();
        Say(_lookOverride == null ? "Wieder das echte Wetter!" : "So sieht das dann aus! ✨", 3);
    }

    /// <summary>Gleiches Bild, aber mit Sonnenbrille (einmal berechnet, dann gemerkt). Zum Schlafen kommt sie ab.</summary>
    private BitmapSource WithSunglasses(string frameName)
    {
        var src = Frame(frameName);
        if (frameName is "sleep" or "sleep2") return src;
        var key = (_skin?.Name ?? _state.Outfit) + "|" + frameName;
        if (!_shadeCache.TryGetValue(key, out var shaded))
        {
            shaded = null;
            try
            {
                var eyes = _skin != null ? _skin.Config.EyeColors() : PiriEyes;
                if (eyes.Count > 0)
                {
                    // Gläser vom normalen Stehen-Bild als Vorlage, damit die Brille beim Blinzeln nicht springt
                    var (idle, iw, ih, _) = Pixels(Frame("idle"));
                    var reference = Sunglasses.FindLenses(idle, iw, ih, eyes);
                    var (px, w, h, format) = Pixels(src);
                    var result = Sunglasses.Apply(px, w, h, eyes, w == iw && h == ih ? reference : null);
                    if (result != null)
                    {
                        var bmp = BitmapSource.Create(w, h, 96, 96, format, null, result, w * 4);
                        bmp.Freeze();
                        shaded = bmp;
                    }
                }
            }
            catch
            {
                // dann eben ohne Brille
            }
            _shadeCache[key] = shaded;
        }
        return shaded ?? src;
    }

    private static (byte[] px, int w, int h, PixelFormat format) Pixels(BitmapSource src)
    {
        BitmapSource conv = src.Format == PixelFormats.Bgra32 || src.Format == PixelFormats.Pbgra32
            ? src : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight;
        var px = new byte[w * h * 4];
        conv.CopyPixels(px, w * 4, 0);
        return (px, w, h, conv.Format);
    }

    /// <summary>Regen/Schnee-Bild an die Fenstergröße anpassen (1 Feld = 3 DIP, Pixel-Look).</summary>
    private void ResizeWeatherLayer()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        int w = (int)Math.Ceiling(ActualWidth / 3), h = (int)Math.Ceiling(ActualHeight / 3);
        if (_precipBitmap != null && _precipBitmap.PixelWidth == w && _precipBitmap.PixelHeight == h) return;
        _precip.Resize(w, h);
        _precipBitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
        _precipBuffer = new byte[w * h * 4];
        WeatherLayer.Source = _precipBitmap;
        WeatherLayer.Width = w * 3;
        WeatherLayer.Height = h * 3;
        Canvas.SetLeft(WeatherLayer, 0);
        Canvas.SetTop(WeatherLayer, ActualHeight - h * 3);
    }

    private void UpdateWeatherLayer(double dt)
    {
        if (_precipBitmap == null || !_precip.IsActive)
        {
            WeatherLayer.Visibility = Visibility.Collapsed;
            return;
        }
        _precip.Update(dt);
        _precip.Draw(_precipBuffer);
        _precipBitmap.WritePixels(new Int32Rect(0, 0, _precip.Width, _precip.Height), _precipBuffer, _precip.Width * 4, 0);
        WeatherLayer.Visibility = Visibility.Visible;
    }

    // ---------- Auf Fenster klettern ----------

    private bool CalmForClimbing =>
        !_sleeping && _walk.State != WalkState.Napping && _openQuestion == null && !_thirsty && !_dragging && !_falling
        && _drinkTimeLeft <= 0 && Bubble.Visibility != Visibility.Visible && !_gaming;

    /// <summary>Platz, der über einem Fenster frei sein muss: Piri + PC-Anzeige + etwas Luft.</summary>
    private int HeadroomPx => (int)((PiriHost.Height + StatsPanel.ActualHeight + 16) * _scale);

    private void UpdatePerch(double dt)
    {
        switch (_perch)
        {
            case PerchState.Ground:
                if (!_settings.ClimbWindows || DateTime.Now < _nextPerchTry || !CalmForClimbing) return;
                _nextPerchTry = DateTime.Now.AddSeconds(60 + _random.Next(120));
                var forced = _forceClimb;
                _forceClimb = false;
                if (!forced && _random.NextDouble() < 0.5) return;
                var spot = FindSpot(null);
                if (spot != null) StartJump(spot);
                else if (forced) Say("Gerade ist kein Fenster frei, über dem genug Platz für meine Anzeige ist.", 5);
                return;

            case PerchState.Jumping:
            {
                _jumpT = Math.Min(1, _jumpT + dt / 0.7);
                var t = _jumpT;
                var ease = 1 - (1 - t) * (1 - t);
                MoveStrip(_jumpFrom + (_jumpTo - _jumpFrom) * ease - Math.Sin(Math.PI * t) * 50 * _scale);
                _walk.Teleport(_jumpFromX + (_jumpToX - _jumpFromX) * t);
                if (t < 1) return;
                _anim.Land(0.6);
                _perch = PerchState.Perched;
                _perchUntil = DateTime.Now.AddSeconds(120 + _random.Next(240));
                UpdateBounds();
                if (_openQuestion == null) Say(Phrases.Random(new[] { "Schöne Aussicht hier oben!", "Hehe, ich sitz auf deinem Fenster!", "Hoppla, geschafft!" }, _random), 3);
                return;
            }

            case PerchState.Perched:
                _perchCheck -= dt;
                if (_perchCheck > 0) return;
                _perchCheck = 0.15;
                var oldLeft = _spotWindowLeft;
                var now = FindSpot(_spot!.Handle);
                if (now == null)
                {
                    StartDrop("Huch!");   // Fenster weg, verdeckt, maximiert oder zu weit oben
                    return;
                }
                FollowWindow(now, oldLeft);
                if (DateTime.Now > _perchUntil && CalmForClimbing) StartDrop(null);
                return;

            case PerchState.Dropping:
                _dropVelocity += 2400 * _scale * dt;
                var bottom = _stripBottom + _dropVelocity * dt;
                if (bottom < _screen.Bottom)
                {
                    MoveStrip(bottom);
                    return;
                }
                BackToGround();
                _anim.Land(1);
                if (_openQuestion == null) Say(Phrases.Random(Phrases.Landed, _random), 3);
                return;
        }
    }

    private PerchSpot? FindSpot(IntPtr? only)
    {
        try
        {
            var windows = WindowScanner.Scan();
            var spot = PerchFinder.Find(windows, (_screen.Left, _screen.Top, _screen.Right, _screen.Bottom),
                                        HeadroomPx, (int)(PiriHost.Width * 1.2 * _scale), only);
            if (spot != null)
                _spotWindowLeft = windows.First(w => w.Handle == spot.Handle).Left;
            return spot;
        }
        catch
        {
            return null;
        }
    }

    private void StartJump(PerchSpot spot)
    {
        WakeUp();
        _spot = spot;
        _perch = PerchState.Jumping;
        _jumpT = 0;
        _jumpFrom = _stripBottom;
        _jumpTo = spot.Top + 2;   // Füße stehen auf der Kante
        _jumpFromX = _walk.X;
        // nächstgelegene Stelle auf der Kante
        var centerPx = _screen.Left + (_walk.X + PiriHost.Width / 2) * _scale;
        var margin = PiriHost.Width * 0.5 * _scale;
        centerPx = Math.Clamp(centerPx, spot.Left + margin, Math.Max(spot.Left + margin, spot.Right - margin));
        _jumpToX = (centerPx - _screen.Left) / _scale - PiriHost.Width / 2;
        _walk.SetBounds(Math.Min(_jumpFromX, _jumpToX), Math.Max(_jumpFromX, _jumpToX));
    }

    /// <summary>Fenster wurde verschoben: Piri fährt mit.</summary>
    private void FollowWindow(PerchSpot now, int oldLeft)
    {
        var dx = (_spotWindowLeft - oldLeft) / _scale;
        if (Math.Abs(now.Top + 2 - _stripBottom) > 0.5) MoveStrip(now.Top + 2);
        _spot = now;
        UpdateBounds();
        if (dx != 0) _walk.Teleport(_walk.X + dx);
    }

    private void StartDrop(string? say)
    {
        if (_perch != PerchState.Perched) return;
        _perch = PerchState.Dropping;
        _dropVelocity = 0;
        _spot = null;
        _walk.SetBounds(_walk.X, _walk.X);
        if (say != null && _openQuestion == null) Say(say, 2);
    }

    private void BackToGround()
    {
        _perch = PerchState.Ground;
        _spot = null;
        MoveStrip(_screen.Bottom);
        UpdateBounds();
        _nextPerchTry = DateTime.Now.AddSeconds(90 + _random.Next(180));
    }

    private void Menu_Climb(object sender, RoutedEventArgs e)
    {
        _settings.ClimbWindows = ClimbItem.IsChecked;
        _settings.Save();
        if (!_settings.ClimbWindows && _perch == PerchState.Perched) StartDrop(null);
        if (_settings.ClimbWindows)
        {
            _nextPerchTry = DateTime.Now;   // gleich mal probieren
            _forceClimb = true;
            Say("Juhu, ich darf klettern! Ich such mir ein Fenster mit Platz drüber.", 5);
        }
        else
        {
            Say("Okay, ich bleib unten.", 3);
        }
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
