namespace Piri.Core;

public sealed record Outfit(string Id, string Name, int StarsNeeded);

/// <summary>Jedes Glas Wasser = 1 Stern. Mit Sternen schaltet Piri neue Kopfbedeckungen frei.</summary>
public static class Outfits
{
    public static readonly IReadOnlyList<Outfit> All =
    [
        new("cap", "Schlafmütze", 0),
        new("santa", "Weihnachtsmütze", 3),
        new("headphones", "Kopfhörer", 6),
        new("crown", "Krone", 10),
        new("party", "Partyhut", 15),
    ];

    public static Outfit ById(string? id) => All.FirstOrDefault(o => o.Id == id) ?? All[0];

    public static IEnumerable<Outfit> Unlocked(int stars) => All.Where(o => stars >= o.StarsNeeded);

    /// <summary>Outfit, das genau mit diesem Stern neu freigeschaltet wurde (sonst null).</summary>
    public static Outfit? NewlyUnlocked(int starsBefore, int starsAfter) =>
        All.FirstOrDefault(o => o.StarsNeeded > starsBefore && o.StarsNeeded <= starsAfter);

    public static Outfit? Next(int stars) => All.FirstOrDefault(o => o.StarsNeeded > stars);
}

/// <summary>Nachts (1–5 Uhr) ist Piri müde und schickt dich ins Bett.</summary>
public static class NightMode
{
    public static bool IsNight(DateTime now) => now.Hour is >= 1 and < 5;

    /// <summary>Ob Piri jetzt (wieder) ans Schlafengehen erinnern soll: höchstens alle 30 Minuten.</summary>
    public static bool ShouldNag(DateTime now, DateTime? lastNag) =>
        IsNight(now) && (lastNag is null || now - lastNag.Value >= TimeSpan.FromMinutes(30));

    public static string BedtimeText(DateTime now) =>
        $"*gääähn* Es ist schon {now:HH:mm}… Wollen wir nicht langsam ins Bett?";
}

/// <summary>Erkennt, ob gerade ein Spiel (oder etwas anderes) im Vollbild läuft.</summary>
public static class GameModeDetector
{
    /// <summary>Fensterklassen von Desktop und Taskleiste – die zählen nie als Vollbild-Spiel.</summary>
    private static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
    };

    public readonly record struct Rect(int Left, int Top, int Right, int Bottom);

    /// <summary>Browser und Videoplayer: Vollbild heißt hier Video schauen, nicht zocken.</summary>
    public static readonly IReadOnlyList<string> DefaultIgnoredPrograms =
    [
        "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "arc", "librewolf", "waterfox",
        "vlc", "mpc-hc", "mpc-hc64", "mpc-be", "mpv", "potplayer", "potplayermini64", "wmplayer", "Video.UI",
        "Microsoft.Media.Player", "Netflix", "Spotify", "PowerPnt", "POWERPNT",
    ];

    public static bool IsIgnored(string? program, IEnumerable<string> ignored) =>
        program is not null && ignored.Any(i => string.Equals(i, program, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Vollbild = Fenster bedeckt seinen ganzen Bildschirm, hat keinen Fensterrahmen und ist nicht nur maximiert.
    /// Wichtig: Maximierte Fenster (Browser, Discord, …) sind wegen der unsichtbaren Ränder sogar etwas
    /// größer als der Bildschirm – die dürfen NICHT als Spiel zählen.
    /// </summary>
    public static bool IsFullscreen(Rect window, Rect monitor, string windowClass, bool d3dFullscreen,
                                    bool isMaximized = false, bool hasCaption = false)
    {
        if (d3dFullscreen) return true;                    // exklusives Vollbild laut Windows
        if (ShellClasses.Contains(windowClass)) return false;
        if (isMaximized || hasCaption) return false;       // normales Programm-Fenster
        return window.Left <= monitor.Left && window.Top <= monitor.Top
            && window.Right >= monitor.Right && window.Bottom >= monitor.Bottom;
    }
}

/// <summary>Schaltet erst um, wenn der Zustand ein paar Prüfungen lang stabil ist (gegen kurzes Flackern).</summary>
public sealed class Debouncer
{
    private readonly int _needed;
    private int _streak;

    public Debouncer(int neededInARow) => _needed = Math.Max(1, neededInARow);

    public bool State { get; private set; }

    public bool Feed(bool value)
    {
        if (value == State) { _streak = 0; return State; }
        if (++_streak >= _needed) { State = value; _streak = 0; }
        return State;
    }
}
