using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Piri.Core;
using Piri.Desktop.Platform;

namespace Piri.Desktop;

/// <summary>
/// Piri für Mac und Linux. Anders als unter Windows ist das Fenster klein und läuft mit Piri mit,
/// weil sich durchsichtige Flächen dort nicht überall klickdurchlässig machen lassen.
/// </summary>
public partial class MainWindow : Window
{
    private readonly IPlatform _os = Platforms.Current;
    private readonly WalkController _walk;
    private readonly ClockAnnouncer _clock = new(DateTime.Now);
    private readonly System.Diagnostics.Stopwatch _frameClock = System.Diagnostics.Stopwatch.StartNew();
    private readonly DispatcherTimer _frameTimer;
    private readonly DispatcherTimer _secondTimer;
    private readonly Random _random = new();
    private readonly ProcessSampler _processes = new();
    private readonly SuggestionEngine _suggestions = new();
    private readonly Settings _settings = Settings.Load();
    private readonly PiriState _state = PiriState.Load();
    private readonly WeatherService _weather = new();
    private readonly ThirstTracker _thirst;
    private readonly Dictionary<string, Frame> _frames = new();
    private readonly Dictionary<string, Frame?> _shadeCache = new();
    private readonly Dictionary<string, Frame> _fxCache = new();
    private readonly Animator _anim = new();
    private readonly Flight _flight = new();
    private double _firstImpact;
    private static readonly uint[] PiriEyes = { 0xD8FFF5, 0x7FFFE0 };
    private const double UmbrellaW = 52, UmbrellaH = 40, UmbrellaAnchorX = 12, UmbrellaAnchorY = 38;   // tools/draw_umbrella.py

    private LoadedSkin? _skin;
    private bool _clockAllowed = true;
    private SystemStats? _lastStats;
    private double? _cpuTemp, _gpuTemp, _tempFolderGb;
    private WeatherNow? _weatherNow;
    private WeatherLook _look;
    private WeatherLook? _lookOverride;
    private NowPlaying? _nowPlaying;
    private Suggestion? _openQuestion;
    private ReleaseInfo? _pendingUpdate;
    private DateTime _nextUpdateCheck = DateTime.Now.AddMinutes(1);
    private DateTime? _lastNightNag;
    private bool _thirsty, _sleeping, _blinking, _updating, _checking, _readingStats;
    private int _tick;
    private double _time, _lastFrame, _bubbleTimeLeft, _drinkTimeLeft, _nextBlink = 3;

    // Anfassen
    private bool _mouseDown, _dragging, _falling;
    private PixelPoint _downScreen;
    private Point _grabOffset;
    private double _lift, _liftVelocity;

    // Hinterherschauen
    private int _lookDir;
    private bool _lookUp, _mouseClose;

    // Bildschirm
    private PixelRect _area;
    private double _scaling = 1;
    private PixelPoint _lastPosition;
    private List<PixelRect> _lastAreas = new();

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        LoadFrames();
        _thirst = new ThirstTracker(DateTime.Now, TimeSpan.FromMinutes(Math.Max(15, _settings.ThirstMinutes)));
        _thirst.Restore(_state.DrinksDay, _state.DrinksToday, _state.LastDrink);
        _walk = new WalkController(0, 500);

        _frameTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => OnFrame());
        _secondTimer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, async (_, _) => await OnSecondAsync());

        Opened += OnOpened;
        Closed += (_, _) => { _frameTimer.Stop(); _secondTimer.Stop(); };
    }

    // Kurzzugriff auf benannte Elemente
    private T C<T>(string name) where T : Control => this.FindControl<T>(name)!;
    private Canvas PiriHost => C<Canvas>("PiriHost");
    private Image PiriSprite => C<Image>("PiriSprite");
    private Border Bubble => C<Border>("Bubble");
    private Border StatsPanel => C<Border>("StatsPanel");
    private TextBlock BubbleText => C<TextBlock>("BubbleText");
    private StackPanel BubbleButtons => C<StackPanel>("BubbleButtons");
    private Button YesButton => C<Button>("YesButton");
    private Button NoButton => C<Button>("NoButton");
    private TextBlock BellyClock => C<TextBlock>("BellyClock");
    private TextBlock Zzz => C<TextBlock>("Zzz");
    private Image UmbrellaImage => C<Image>("UmbrellaImage");
    private Canvas AccessoryLayer => C<Canvas>("AccessoryLayer");
    private ScaleTransform FlipTransform => (ScaleTransform)PiriSprite.RenderTransform!;
    private ScaleTransform AccessoryFlip => (ScaleTransform)AccessoryLayer.RenderTransform!;
    private TranslateTransform BobTransform => (TranslateTransform)PiriHost.RenderTransform!;
    private MenuItem OutfitMenu => C<MenuItem>("OutfitMenu");
    private MenuItem SkinMenu => C<MenuItem>("SkinMenu");
    private MenuItem AutostartItem => C<MenuItem>("AutostartItem");

    // ---------- Start ----------

    private void OnOpened(object? sender, EventArgs e)
    {
        PickScreen();
        BellyClock.Text = DateTime.Now.ToString("HH:mm");
        UpdateWeatherLine();
        _ = RefreshWeatherAsync();
        AutostartItem.IsChecked = _os.AutostartEnabled;
        BuildOutfitMenu();
        try { SkinLoader.EnsureFolder(); } catch { /* ohne Schreibrechte eben ohne Beispiel-Skins */ }
        if (_state.Skin != null) UseSkin(_state.Skin, quiet: true);
        else ApplySkinSize();
        BuildSkinMenu();
        Updater.CleanUpOldUpdate();
        _walk.Teleport(_random.NextDouble() * _walk.MaxX);

        _frameTimer.Start();
        _secondTimer.Start();
        Say("Hallo! Ich bin Piri. Ich pass ab jetzt auf deinen Computer auf.", 6);
    }

    /// <summary>Zweiter Bildschirm, wenn vorhanden – sonst der Hauptbildschirm. Piri steht auf Dock/Taskleiste.</summary>
    private void PickScreen()
    {
        var screens = Screens.All;
        var screen = screens.FirstOrDefault(s => !s.IsPrimary) ?? Screens.Primary ?? screens.FirstOrDefault();
        if (screen == null) return;
        _area = screen.WorkingArea;
        _scaling = screen.Scaling;
        UpdateBounds();
    }

    private double AreaWidthDip => _area.Width / _scaling;
    private double AreaHeightDip => _area.Height / _scaling;

    private void UpdateBounds() => _walk.SetBounds(0, Math.Max(0, AreaWidthDip - PiriHost.Width));

    // ---------- Animation ----------

    private void OnFrame()
    {
        var now = _frameClock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - _lastFrame, 0.1);
        _lastFrame = now;
        _time += dt;

        UpdateLook();
        UpdateFall(dt);
        _walk.Paused = _sleeping || _thirsty || _drinkTimeLeft > 0 || _dragging || _falling || _mouseClose || Bubble.IsVisible || _anim.Busy;
        _walk.CanNap = _nowPlaying == null && _openQuestion == null && !_thirsty;
        var night = NightMode.IsNight(DateTime.Now);
        _walk.NapChance = night ? 0.6 : 0.2;
        _walk.Speed = night ? 35 : 60;
        _walk.Update(dt);
        if (_walk.ConsumeWokeUp() && !Bubble.IsVisible) Say(Phrases.Random(Phrases.WakeUp, _random), 3);
        var napping = _walk.State == WalkState.Napping;
        var walking = _walk.State == WalkState.Walking && !_walk.Paused;

        FlipTransform.ScaleX = _lookDir != 0 && !_dragging ? _lookDir : _walk.Direction;
        AccessoryFlip.ScaleX = FlipTransform.ScaleX;
        UpdateBlink(dt);
        // Fliegende Skins (z. B. Drache Funke): beim Laufen abheben, beim Stehenbleiben landen
        var canFly = _skin?.Config.Flying == true && !_dragging && !_falling;
        if (!canFly) _flight.Reset();
        else if (_flight.Update(dt, walking)) _anim.Land(0.5);
        var inAir = _flight.Airborne;
        var anim = _anim.Update(dt, new AnimInput(
            Sleeping: (_sleeping || napping) && !inAir, Held: _dragging || _falling, Drinking: _drinkTimeLeft > 0,
            Thirsty: _thirsty, Vibing: _nowPlaying != null && !inAir, Walking: walking || inAir, Blinking: _blinking,
            Look: _lookDir != 0 && !walking && !inAir ? (_lookUp ? 2 : 1) : 0));
        var vibing = _nowPlaying != null && !walking && !_sleeping && !_anim.Busy;
        BobTransform.Y = vibing ? -3 * Math.Round(Math.Abs(Math.Sin(_time * Math.PI))) : -3 * anim.Bob;
        if (_drinkTimeLeft > 0) _drinkTimeLeft -= dt;
        BellyClock.IsVisible = !(_sleeping || napping || !_clockAllowed);
        Zzz.IsVisible = (_sleeping || napping) && !_anim.FallingAsleep;

        // Piri steht unten in der Mitte des Fensters; das Fenster wandert mit ihm über den Bildschirm.
        var spriteLeft = (Width - PiriHost.Width) / 2;
        var spriteTop = Height - PiriHost.Height;
        Canvas.SetLeft(PiriHost, spriteLeft);
        Canvas.SetTop(PiriHost, spriteTop);
        MoveWindow();

        PiriSprite.Source = Compose(anim).Bitmap;
        UmbrellaImage.IsVisible = _look == WeatherLook.Rain && !_sleeping && !napping && !_dragging && !_falling && !inAir;

        // Schirm ragt über Piri hinaus: Anzeige entsprechend höher, damit sie nie verdeckt wird
        var overhang = UmbrellaImage.IsVisible ? Math.Max(0, -Canvas.GetTop(UmbrellaImage)) : 0;
        var panelTop = PlacePanel(spriteTop - overhang);
        Canvas.SetLeft(Zzz, spriteLeft + (_walk.Direction > 0 ? 6 : PiriHost.Width - 30));
        Canvas.SetTop(Zzz, spriteTop + 30 - (_time * 6 % 12));
        UpdateBubble(dt, panelTop);
        UpdateClickableAreas(spriteLeft, spriteTop);
    }

    private void MoveWindow()
    {
        var x = _area.X + (int)Math.Round((_walk.X + PiriHost.Width / 2 - Width / 2) * _scaling);
        var bottom = _area.Bottom - (int)Math.Round((_lift + Math.Round(_flight.Height)) * _scaling);
        var pos = new PixelPoint(x, bottom - (int)Math.Round(Height * _scaling));
        if (pos == _lastPosition) return;
        _lastPosition = pos;
        Position = pos;
    }

    /// <summary>Nur Piri und die Sprechblase nehmen Klicks an, alles andere geht durch.</summary>
    private void UpdateClickableAreas(double spriteLeft, double spriteTop)
    {
        var s = RenderScaling;
        PixelRect R(double x, double y, double w, double h) =>
            new((int)(x * s), (int)(y * s), (int)Math.Ceiling(w * s), (int)Math.Ceiling(h * s));
        var areas = new List<PixelRect> { R(spriteLeft, spriteTop, PiriHost.Width, PiriHost.Height) };
        if (Bubble.IsVisible)
            areas.Add(R(Canvas.GetLeft(Bubble), Canvas.GetTop(Bubble), Bubble.Bounds.Width, Bubble.Bounds.Height));
        if (!OperatingSystem.IsMacOS() && areas.SequenceEqual(_lastAreas)) return;   // Mac muss jedes Bild die Maus prüfen
        _lastAreas = areas;
        _os.UpdateClickableAreas(this, areas);
    }

    private double PlacePanel(double spriteTop)
    {
        var w = StatsPanel.Bounds.Width;
        var h = StatsPanel.Bounds.Height;
        Canvas.SetLeft(StatsPanel, Math.Max(0, (Width - w) / 2));
        var top = spriteTop - h - 4;
        Canvas.SetTop(StatsPanel, top);
        return top;
    }

    private void UpdateBubble(double dt, double aboveY)
    {
        if (!Bubble.IsVisible) return;
        _bubbleTimeLeft -= dt;
        if (_bubbleTimeLeft <= 0)
        {
            if (_openQuestion != null) AnswerQuestion(false, timedOut: true);
            else Bubble.IsVisible = false;
            return;
        }
        Canvas.SetLeft(Bubble, Math.Max(0, (Width - Bubble.Bounds.Width) / 2));
        Canvas.SetTop(Bubble, Math.Max(0, aboveY - Bubble.Bounds.Height - 6));
    }

    private Frame Frame(string name)
    {
        if (_skin != null && _skin.Frames.TryGetValue(name, out var custom)) return custom;
        return _frames.TryGetValue($"{_state.Outfit}/{name}", out var f) ? f : _frames[$"cap/{name}"];
    }

    /// <summary>Fertiges Bild: Sonnenbrille, flackernde Laterne (abends heller) und Federn beim Landen – einmal berechnet, dann gemerkt.</summary>
    private Frame Compose(AnimFrame a)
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
            var px = src.Bgra;
            if (glow) px = SpriteEffects.LanternGlow(px, a.Lantern, evening) ?? px;
            if (a.Squash != Squash.None)
            {
                var (sx, sy) = SpriteEffects.Factors(a.Squash);
                px = SpriteEffects.Stretch(px, src.Width, src.Height, sx, sy);
            }
            if (!ReferenceEquals(px, src.Bgra)) result = Desktop.Frame.FromBgra(px, src.Width, src.Height);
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
            _frames[name] = Desktop.Frame.FromBgra(sheet.ToBgra32(name), sheet.Width, sheet.Height);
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

    // ---------- Wetter-Look ----------

    private Frame WithSunglasses(string frameName)
    {
        var src = Frame(frameName);
        if (frameName is "sleep" or "sleep2") return src;
        var key = (_skin?.Name ?? _state.Outfit) + "|" + frameName;
        if (!_shadeCache.TryGetValue(key, out var shaded))
        {
            shaded = null;
            try
            {
                IReadOnlyList<uint> eyes = _skin != null ? _skin.Config.EyeColors() : PiriEyes;
                if (eyes.Count > 0)
                {
                    var idle = Frame("idle");
                    var reference = Sunglasses.FindLenses(idle.Bgra, idle.Width, idle.Height, eyes);
                    var result = Sunglasses.Apply(src.Bgra, src.Width, src.Height, eyes,
                        src.Width == idle.Width && src.Height == idle.Height ? reference : null);
                    if (result != null) shaded = Desktop.Frame.FromBgra(result, src.Width, src.Height);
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

    private void ApplyWeatherLook(bool announce = false)
    {
        var before = _look;
        _look = _lookOverride ?? _weatherNow?.Look ?? WeatherLook.None;
        if (!announce || before == _look || _openQuestion != null || _sleeping) return;
        switch (_look)
        {
            case WeatherLook.Sun: Say("Die Sonne scheint! 😎", 4); break;
            case WeatherLook.Rain: Say("Es regnet… gut, dass ich meinen Schirm hab! ☂", 5); break;
            case WeatherLook.Snow: Say("Es schneit! ❄", 4); break;
        }
    }

    private void Menu_WeatherLook(object? sender, RoutedEventArgs e)
    {
        var tag = (sender as MenuItem)?.Tag as string;
        _lookOverride = Enum.TryParse<WeatherLook>(tag, out var look) ? look : null;
        ApplyWeatherLook();
        Say(_lookOverride == null ? "Wieder das echte Wetter!" : "So sieht das dann aus! ✨", 3);
    }

    // ---------- Jede Sekunde ----------

    private async Task OnSecondAsync()
    {
        BellyClock.Text = DateTime.Now.ToString("HH:mm");
        await RefreshStatsAsync();
        _tick++;

        if (_tick % 5 == 0) await CheckForSuggestionsAsync();
        if (_tick % (OperatingSystem.IsMacOS() ? 5 : 3) == 0) await RefreshMusicAsync();
        if (_tick % 1800 == 2) await RefreshWeatherAsync();
        if (_tick % 30 == 0) PickScreen();   // Bildschirm umgesteckt?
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
            var stats = await Task.Run(_os.ReadStats);
            _lastStats = stats;
            SetBar("CpuBar", stats.CpuPercent);
            SetBar("RamBar", stats.RamPercent);
            SetBar("GpuBar", stats.GpuPercent ?? 0);
            SetBar("DiskBar", stats.DiskPercent);
            C<TextBlock>("CpuText").Text = stats.CpuText;
            C<TextBlock>("RamText").Text = stats.RamText;
            C<TextBlock>("GpuText").Text = stats.GpuText;
            C<TextBlock>("DiskText").Text = stats.DiskText;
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

    private readonly Dictionary<string, IBrush?> _barColors = new();

    private void SetBar(string name, double percent)
    {
        var bar = C<Rectangle>(name);
        if (!_barColors.ContainsKey(name)) _barColors[name] = bar.Fill;
        bar.Width = 60 * Math.Clamp(percent, 0, 100) / 100;
        bar.Fill = percent >= 90 ? Brushes.OrangeRed : _barColors[name];
    }

    private async Task CheckForSuggestionsAsync()
    {
        if (_lastStats is not { } stats || _checking) return;
        _checking = true;
        try
        {
            var refreshTemp = _tick % 600 == 5;
            var (programs, temps, tempGb) = await Task.Run(() =>
                (_processes.Sample(), _os.ReadTemps(), refreshTemp ? PiriActions.TempFolderGb() : (double?)null));
            (_cpuTemp, _gpuTemp) = temps;
            if (tempGb != null) _tempFolderGb = tempGb;
            C<TextBlock>("TempText").Text = $"CPU {Fmt(_cpuTemp)}  GPU {Fmt(_gpuTemp)}";

            if (_openQuestion != null || _sleeping) return;
            var suggestion = _suggestions.Evaluate(new MonitorSnapshot(DateTime.Now, stats, programs, _cpuTemp, _gpuTemp, _tempFolderGb));
            if (suggestion != null)
            {
                if (suggestion.Action == SuggestionAction.OpenDiskCleanup)
                    suggestion = suggestion with { Text = suggestion.Text.Replace("die Datenträgerbereinigung", _os.StorageToolName) };
                Ask(suggestion);
            }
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

    private async Task RefreshMusicAsync()
    {
        var before = _nowPlaying;
        _nowPlaying = await _os.ReadMusicAsync();
        var line = C<TextBlock>("MusicLine");
        if (_nowPlaying is { } np)
        {
            line.Text = "♪ " + (string.IsNullOrEmpty(np.Artist) ? np.Title : $"{np.Artist} – {np.Title}");
            line.IsVisible = true;
            if (before?.Title != np.Title && !_sleeping && _openQuestion == null && before != null)
                Say($"Ooh, {np.Title}! Guter Song.", 4);
        }
        else
        {
            line.IsVisible = false;
        }
    }

    private async Task RefreshWeatherAsync()
    {
        var hadWeather = _weatherNow != null;
        _weatherNow = await _weather.ReadAsync(_settings.City) ?? _weatherNow;
        UpdateWeatherLine();
        ApplyWeatherLook(announce: hadWeather);
    }

    private void UpdateWeatherLine()
    {
        var drinks = _thirst.DrinksToday(DateTime.Now);
        var weather = _weatherNow is { } w ? $"{w.Icon} {w.Short}" : "· kein Wetter";
        C<TextBlock>("WeatherLine").Text = $"{weather}   💧 {drinks}  ⭐ {_state.Stars}";
    }

    // ---------- Durst, Outfits, Nacht ----------

    private TimeSpan DrinkCooldown => TimeSpan.FromMinutes(Math.Max(0, _settings.DrinkCooldownMinutes));

    private void CheckThirst()
    {
        if (_thirsty || _sleeping || _openQuestion != null || !_thirst.IsThirsty(DateTime.Now)) return;
        _thirsty = true;
        Ask(new Suggestion("thirst", "Puh, ich hab sooo Durst… Trink du bitte auch ein Glas Wasser! Gibst du mir was?",
            SuggestionAction.InfoOnly), yesLabel: "Glas geben", allowNo: false, seconds: 600);
    }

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

    private void BuildOutfitMenu()
    {
        var items = new List<MenuItem>();
        foreach (var o in Outfits.All)
        {
            var unlocked = _state.Stars >= o.StarsNeeded;
            var item = new MenuItem
            {
                Header = unlocked ? o.Name : $"{o.Name} (🔒 {o.StarsNeeded} ⭐)",
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = o.Id == _state.Outfit,
                IsEnabled = unlocked,
            };
            item.Click += (_, _) => WearOutfit(o.Id);
            items.Add(item);
        }
        OutfitMenu.ItemsSource = items;
        OutfitMenu.Header = $"Outfit (⭐ {_state.Stars})";
        OutfitMenu.IsEnabled = _skin == null;
    }

    private void WearOutfit(string id)
    {
        _state.Outfit = Outfits.ById(id).Id;
        _state.Save();
        BuildOutfitMenu();
        Say("Wie seh ich aus? ✨", 3);
    }

    private void CheckNight()
    {
        var now = DateTime.Now;
        if (!_settings.NightReminder || _openQuestion != null || _sleeping || !NightMode.ShouldNag(now, _lastNightNag)) return;
        _lastNightNag = now;
        WakeUp();
        Say(NightMode.BedtimeText(now), 8);
    }

    // ---------- Skins ----------

    private void BuildSkinMenu()
    {
        var items = new List<Control>();
        var std = new MenuItem { Header = "Piri (Standard)", ToggleType = MenuItemToggleType.Radio, IsChecked = _skin == null };
        std.Click += (_, _) => UseSkin(null);
        items.Add(std);
        foreach (var name in SkinLoader.Available())
        {
            var item = new MenuItem { Header = name, ToggleType = MenuItemToggleType.Radio, IsChecked = _skin?.Name == name };
            item.Click += (_, _) => UseSkin(name);
            items.Add(item);
        }
        items.Add(new Separator());
        var open = new MenuItem { Header = "Skin-Ordner öffnen (mit Vorlage)…" };
        open.Click += (_, _) =>
        {
            try { SkinLoader.EnsureFolder(); } catch { /* egal */ }
            _os.Open(SkinLoader.Folder);
            Say("Da liegt die Vorlage! Mal deinen Skin in einen eigenen Ordner, dann wähl ihn unter Skin aus.", 8);
        };
        items.Add(open);
        SkinMenu.ItemsSource = items;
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
        BuildOutfitMenu();
        if (!quiet && _skin != null) Say($"Neuer Look: {_skin.Name}! ✨", 4);
        else if (!quiet && name == null) Say("Wieder ganz der Alte!", 3);
    }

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

    // ---------- Fragen und Antworten ----------

    private void Ask(Suggestion suggestion, string? yesLabel = null, bool? allowNo = null, double seconds = 60)
    {
        WakeUp();
        _openQuestion = suggestion;
        _suggestions.MarkShown(suggestion, DateTime.Now);
        var info = suggestion.Action == SuggestionAction.InfoOnly;
        YesButton.Content = yesLabel ?? (info ? "Okay" : "Ja");
        NoButton.IsVisible = allowNo ?? !info;
        Say(suggestion.Text, seconds);
        BubbleButtons.IsVisible = true;
    }

    private void Yes_Click(object? sender, RoutedEventArgs e) => AnswerQuestion(true);

    private void No_Click(object? sender, RoutedEventArgs e) => AnswerQuestion(false);

    private void AnswerQuestion(bool yes, bool timedOut = false)
    {
        var q = _openQuestion;
        _openQuestion = null;
        BubbleButtons.IsVisible = false;
        if (q == null) return;

        if (timedOut)
        {
            Bubble.IsVisible = false;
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
            Bubble.IsVisible = false;
            return;
        }
        Say("Mach ich…", 3);
        Task.Run(() => PiriActions.Run(q)).ContinueWith(t => Dispatcher.UIThread.Post(() => Say(t.Result, 6)));
    }

    public void Say(string text, double seconds = 5)
    {
        if (_openQuestion != null && text != _openQuestion.Text) return;
        BubbleButtons.IsVisible = false;
        BubbleText.Text = text;
        Bubble.IsVisible = true;
        _bubbleTimeLeft = seconds;
    }

    public void SayTime()
    {
        WakeUp();
        Say(ClockAnnouncer.Format(DateTime.Now), 5);
    }

    private void WakeUp()
    {
        _walk.WakeUp();
        _sleeping = false;
    }

    // ---------- Anfassen ----------

    private void Piri_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(PiriHost).Properties.IsLeftButtonPressed) return;
        _mouseDown = true;
        _downScreen = this.PointToScreen(e.GetPosition(this));
        _grabOffset = e.GetPosition(PiriHost);
        e.Pointer.Capture(PiriHost);
        e.Handled = true;
    }

    private void Piri_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_mouseDown) return;
        var screen = this.PointToScreen(e.GetPosition(this));
        if (!_dragging && Math.Abs(screen.X - _downScreen.X) + Math.Abs(screen.Y - _downScreen.Y) < 6) return;
        if (!_dragging)
        {
            _dragging = true;
            _falling = false;
            WakeUp();
            if (_openQuestion == null) Say("Huch! Wohin geht's?", 2);
        }
        // Bildschirmposition → Piris Platz (in DIP, relativ zum Arbeitsbereich)
        var xDip = (screen.X - _area.X) / _scaling - _grabOffset.X;
        var feetDip = (screen.Y - _area.Y) / _scaling - _grabOffset.Y + PiriHost.Height;
        _walk.Teleport(xDip);
        _lift = Math.Clamp(AreaHeightDip - feetDip, 0, Math.Max(0, AreaHeightDip - Height));
    }

    private void Piri_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_mouseDown) return;
        _mouseDown = false;
        e.Pointer.Capture(null);
        if (_dragging)
        {
            _dragging = false;
            _liftVelocity = 0;
            _falling = _lift > 0;
            if (!_falling && _openQuestion == null) Say("Danke fürs Tragen!", 2);
            return;
        }
        if (e.InitialPressMouseButton == MouseButton.Left) Piri_Click();
    }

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
            _liftVelocity = -_liftVelocity * 0.35;
            return;
        }
        _falling = false;
        _liftVelocity = 0;
        _anim.Land(_firstImpact / 1200);
        _firstImpact = 0;
        if (_openQuestion == null) Say(Phrases.Random(Phrases.Landed, _random), 3);
    }

    /// <summary>Ist die Maus in der Nähe, dreht Piri sich zu ihr und schaut (ggf. nach oben).</summary>
    private void UpdateLook()
    {
        _lookDir = 0;
        _mouseClose = false;
        if (_sleeping || _dragging || _walk.State == WalkState.Napping) return;
        if (_os.CursorPixels(DesktopScaling) is not { } cursor) return;

        var centerX = Position.X + Width / 2 * _scaling;
        var centerY = Position.Y + (Height - PiriHost.Height / 2) * _scaling;
        var dx = (cursor.X - centerX) / _scaling;
        var dy = (cursor.Y - centerY) / _scaling;
        if (Math.Abs(dx) > 450 || Math.Abs(dy) > 450) return;
        _lookDir = dx >= 0 ? 1 : -1;
        _lookUp = dy < -70;
        _mouseClose = Math.Abs(dx) < 160 && Math.Abs(dy) < 220;
    }

    private void Piri_Click()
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

    // ---------- Menü ----------

    private void Menu_Time(object? sender, RoutedEventArgs e) => SayTime();

    private void Menu_Sleep(object? sender, RoutedEventArgs e)
    {
        if (_openQuestion != null) AnswerQuestion(false, timedOut: true);
        Bubble.IsVisible = false;
        _sleeping = true;
    }

    private void Menu_Exit(object? sender, RoutedEventArgs e) => Close();

    private void Menu_Drink(object? sender, RoutedEventArgs e)
    {
        if (_openQuestion?.Key == "thirst") AnswerQuestion(true);
        else GiveDrink();
    }

    private void Menu_Autostart(object? sender, RoutedEventArgs e)
    {
        try
        {
            _os.SetAutostart(AutostartItem.IsChecked);
            Say(AutostartItem.IsChecked
                ? "Juhu, ab jetzt starte ich automatisch! Lass mich am besten da liegen, wo ich jetzt bin."
                : "Okay, ich starte nicht mehr automatisch.", 6);
        }
        catch (Exception ex)
        {
            AutostartItem.IsChecked = _os.AutostartEnabled;
            Say("Das hat nicht geklappt: " + ex.Message, 5);
        }
    }

    private void Menu_Settings(object? sender, RoutedEventArgs e)
    {
        _settings.Save();
        _os.Open(Settings.FilePath);
        Say("Speichern und mich neu starten, dann gilt's.", 5);
    }

    private void Menu_Limits(object? sender, RoutedEventArgs e)
    {
        WakeUp();
        Say($"Auf {_os.Name} kann ich leider nicht alles:\n• " + string.Join("\n• ", _os.Limitations), 25);
    }

    private async void Menu_Ask(object? sender, RoutedEventArgs e)
    {
        if (_openQuestion != null) return;
        WakeUp();
        var dlg = new AskWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(Position.X + (int)(20 * _scaling), Math.Max(_area.Y, Position.Y + (int)((Height - 220) * _scaling))),
        };
        var question = await dlg.ShowDialog<string?>(this);
        if (question != null) Answer(question);
    }

    private void Answer(string question)
    {
        var now = DateTime.Now;
        switch (AskRouter.Classify(question))
        {
            case AskTopic.Time:
                Say($"Es ist {now:HH:mm} Uhr, {now.ToString("dddd, d. MMMM", CultureInfo.GetCultureInfo("de-DE"))}.", 6);
                break;
            case AskTopic.Weather:
                Say(_weatherNow is { } w ? $"In {w.City} sind es {w.TemperatureC:0} °C, {w.Description}." : "Ich hab gerade kein Wetter. Bin ich offline?", 6);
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
            ? $"{_os.Name}: CPU {s.CpuText}, RAM {s.RamText}, GPU {s.GpuText}, SSD {s.DiskText}, CPU-Temp {_cpuTemp?.ToString("0") ?? "?"} °C"
            : _os.Name;
        var answer = await new ClaudeHelper(_settings.AnthropicApiKey).AskAsync(question, ctx);
        Say(answer, Math.Clamp(answer.Length / 12.0, 8, 40));
    }

    // ---------- Updates ----------

    private async Task CheckUpdateAsync()
    {
        if (!_settings.CheckForUpdates || _updating) return;
        if (_pendingUpdate == null && DateTime.Now >= _nextUpdateCheck)
        {
            _nextUpdateCheck = DateTime.Now.AddHours(6);
            var found = await Updater.CheckAsync();
            if (found != null && found.Tag != _state.DeclinedUpdate) _pendingUpdate = found;
        }
        if (_pendingUpdate is { } r && _openQuestion == null && !_sleeping && !_thirsty && !_dragging) AskUpdate(r);
    }

    private void AskUpdate(ReleaseInfo r) =>
        Ask(new Suggestion("update", Updates.QuestionText(r), SuggestionAction.InfoOnly, r.Tag), yesLabel: "Updaten", allowNo: true, seconds: 120);

    private async void Menu_Update(object? sender, RoutedEventArgs e)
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
        Close();
    }
}
