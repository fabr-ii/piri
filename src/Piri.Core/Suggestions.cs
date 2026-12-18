using System.Globalization;

namespace Piri.Core;

/// <summary>Was nach einem "Ja" passieren würde. Piri führt nie etwas ohne Bestätigung aus.</summary>
public enum SuggestionAction
{
    /// <summary>Nur ein Hinweis, es gibt nichts auszuführen.</summary>
    InfoOnly,
    /// <summary>Programm sanft schließen (wie Klick aufs X).</summary>
    CloseProgram,
    /// <summary>Alte Dateien im Temp-Ordner löschen.</summary>
    CleanTempFolder,
    /// <summary>Windows-Datenträgerbereinigung öffnen.</summary>
    OpenDiskCleanup,
}

public sealed record Suggestion(string Key, string Text, SuggestionAction Action, string? Target = null);

/// <summary>Auslastung eines Programms (alle Prozesse mit gleichem Namen zusammengezählt).</summary>
public sealed record ProgramUsage(string Name, double RamGb, double CpuPercent);

/// <summary>Alles, was die Regeln für eine Entscheidung brauchen.</summary>
public sealed record MonitorSnapshot(
    DateTime Time,
    SystemStats Stats,
    IReadOnlyList<ProgramUsage> Programs,
    double? CpuTempC = null,
    double? GpuTempC = null,
    double? TempFolderGb = null);

/// <summary>Einstellbare Grenzwerte.</summary>
public sealed record SuggestionLimits
{
    public double ProgramRamGb { get; init; } = 3;
    public double SystemRamPercent { get; init; } = 80;
    public double ProgramCpuPercent { get; init; } = 50;
    public TimeSpan CpuSustained { get; init; } = TimeSpan.FromSeconds(60);
    public double DiskFreePercent { get; init; } = 10;
    public double TempFolderGb { get; init; } = 2;
    public double CpuHotC { get; init; } = 90;
    public double GpuHotC { get; init; } = 85;
    public TimeSpan HotSustained { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan CooldownAfterShown { get; init; } = TimeSpan.FromMinutes(30);
    public TimeSpan CooldownAfterNo { get; init; } = TimeSpan.FromHours(3);
}

/// <summary>
/// Entscheidet anhand der Messwerte, ob Piri etwas vorschlagen soll.
/// Merkt sich, was schon gefragt wurde, damit er nicht nervt.
/// </summary>
public sealed class SuggestionEngine
{
    /// <summary>Programme, die Piri nie zum Schließen vorschlägt (Windows selbst, Virenschutz, Piri).</summary>
    public static readonly IReadOnlySet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Idle", "System", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost",
        "dwm", "explorer", "fontdrvhost", "sihost", "ctfmon", "taskhostw", "RuntimeBroker", "SearchHost",
        "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost", "audiodg", "spoolsv", "conhost",
        "MsMpEng", "NisSrv", "SecurityHealthService", "SecurityHealthSystray", "MemCompression", "Memory Compression",
        "System Interrupts", "WmiPrvSE", "dllhost", "LsaIso", "Piri",
        // macOS
        "kernel_task", "launchd", "WindowServer", "loginwindow", "Finder", "Dock", "SystemUIServer", "mds", "mds_stores",
        "mdworker", "coreaudiod", "cfprefsd", "trustd", "Spotlight", "ControlCenter", "NotificationCenter",
        // Linux
        "systemd", "init", "Xorg", "Xwayland", "gnome-shell", "kwin_x11", "kwin_wayland", "plasmashell", "mutter",
        "pipewire", "pipewire-pulse", "wireplumber", "pulseaudio", "dbus-daemon", "NetworkManager", "gdm", "sddm",
        "lightdm", "kthreadd", "sshd", "polkitd", "udisksd", "xdg-desktop-portal",
    };

    private readonly SuggestionLimits _limits;
    private readonly Dictionary<string, DateTime> _quietUntil = new();
    private readonly Dictionary<string, DateTime> _since = new();

    public SuggestionEngine(SuggestionLimits? limits = null) => _limits = limits ?? new SuggestionLimits();

    /// <summary>Liefert höchstens einen Vorschlag (den wichtigsten) oder null.</summary>
    public Suggestion? Evaluate(MonitorSnapshot s)
    {
        var candidates = new List<Suggestion>();
        var activeKeys = new HashSet<string>();

        // 1) Hitze: nur Warnung
        if (s.CpuTempC is { } cpuT && Sustained("hot:cpu", cpuT >= _limits.CpuHotC, _limits.HotSustained, s.Time, activeKeys))
            candidates.Add(new("hot:cpu", $"Puh, deine CPU ist {cpuT:0} °C heiß! Lüfter frei? Vielleicht kurz was Schweres schließen.", SuggestionAction.InfoOnly));
        if (s.GpuTempC is { } gpuT && Sustained("hot:gpu", gpuT >= _limits.GpuHotC, _limits.HotSustained, s.Time, activeKeys))
            candidates.Add(new("hot:gpu", $"Deine Grafikkarte hat {gpuT:0} °C. Das ist ganz schön warm!", SuggestionAction.InfoOnly));

        // 2) Programme, die viel RAM fressen, wenn der RAM knapp wird
        if (s.Stats.RamPercent >= _limits.SystemRamPercent)
        {
            var hog = s.Programs.Where(p => !Protected.Contains(p.Name) && p.RamGb >= _limits.ProgramRamGb)
                                .OrderByDescending(p => p.RamGb).FirstOrDefault();
            if (hog != null)
                candidates.Add(new($"ram:{hog.Name}",
                    string.Create(CultureInfo.GetCultureInfo("de-DE"),
                        $"Dein RAM ist zu {s.Stats.RamPercent:0} % voll. {hog.Name} braucht {hog.RamGb:0.0} GB. Soll ich {hog.Name} schließen?"),
                    SuggestionAction.CloseProgram, hog.Name));
        }

        // 3) Programme, die lange viel CPU ziehen
        foreach (var p in s.Programs.Where(p => !Protected.Contains(p.Name)))
        {
            var key = $"cpu:{p.Name}";
            if (Sustained(key, p.CpuPercent >= _limits.ProgramCpuPercent, _limits.CpuSustained, s.Time, activeKeys))
                candidates.Add(new(key, $"{p.Name} zieht seit über einer Minute {p.CpuPercent:0} % CPU. Soll ich es schließen?",
                    SuggestionAction.CloseProgram, p.Name));
        }

        // 4) SSD fast voll
        if (s.Stats.DiskTotalGb > 0 && 100 - s.Stats.DiskPercent < _limits.DiskFreePercent)
            candidates.Add(new("disk", $"Deine SSD ist fast voll (nur noch {s.Stats.DiskText}). Soll ich die Datenträgerbereinigung öffnen?",
                SuggestionAction.OpenDiskCleanup));

        // 5) Temp-Ordner aufgebläht
        if (s.TempFolderGb is { } tmp && tmp >= _limits.TempFolderGb)
            candidates.Add(new("temp",
                string.Create(CultureInfo.GetCultureInfo("de-DE"),
                    $"Im Temp-Ordner liegen {tmp:0.0} GB Müll. Soll ich alte Dateien (älter als 2 Tage) löschen?"),
                SuggestionAction.CleanTempFolder));

        // Zustände vergessen, die nicht mehr zutreffen
        foreach (var key in _since.Keys.Where(k => !activeKeys.Contains(k)).ToList()) _since.Remove(key);

        return candidates.FirstOrDefault(c => !IsQuiet(c.Key, s.Time));
    }

    /// <summary>Piri hat den Vorschlag gezeigt.</summary>
    public void MarkShown(Suggestion s, DateTime now) => Quiet(s.Key, now + _limits.CooldownAfterShown);

    /// <summary>Du hast "Nein" gesagt: länger nicht mehr fragen.</summary>
    public void MarkDeclined(Suggestion s, DateTime now) => Quiet(s.Key, now + _limits.CooldownAfterNo);

    private void Quiet(string key, DateTime until) => _quietUntil[key] = until;

    private bool IsQuiet(string key, DateTime now) => _quietUntil.TryGetValue(key, out var until) && now < until;

    private bool Sustained(string key, bool condition, TimeSpan duration, DateTime now, HashSet<string> active)
    {
        if (!condition) return false;
        active.Add(key);
        if (!_since.TryGetValue(key, out var start)) _since[key] = start = now;
        return now - start >= duration;
    }
}
