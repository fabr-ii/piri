using System;
using System.IO;
using System.Text.Json;

namespace Piri;

/// <summary>
/// Einstellungen in %LOCALAPPDATA%\Piri\settings.json. Die Datei wird beim ersten Start angelegt
/// und kann mit dem Editor geändert werden (Rechtsklick auf Piri → Einstellungen öffnen).
/// </summary>
internal sealed class Settings
{
    public string City { get; set; } = "Berlin";
    public int ThirstMinutes { get; set; } = 120;
    /// <summary>Mindestabstand zwischen zwei Gläsern (sonst gibt's keinen Stern).</summary>
    public int DrinkCooldownMinutes { get; set; } = 30;
    /// <summary>Gaming-Modus automatisch einschalten, wenn etwas im Vollbild läuft.</summary>
    public bool AutoGameMode { get; set; } = true;
    /// <summary>Programme, die im Vollbild NICHT den Gaming-Modus auslösen (Browser, Videoplayer …).</summary>
    public System.Collections.Generic.List<string> NoGameModePrograms { get; set; } = new(Piri.Core.GameModeDetector.DefaultIgnoredPrograms);
    /// <summary>Nachts (1–5 Uhr) ans Schlafengehen erinnern.</summary>
    public bool NightReminder { get; set; } = true;
    /// <summary>Piri klettert ab und zu auf Fenster (nur wenn darüber Platz für die Anzeige ist).</summary>
    public bool ClimbWindows { get; set; } = true;
    /// <summary>Ab und zu auf GitHub nach einer neuen Version schauen (installiert wird nur nach "Ja").</summary>
    public bool CheckForUpdates { get; set; } = true;
    /// <summary>Optional. Leer lassen, wenn ANTHROPIC_API_KEY gesetzt ist oder `ant auth login` benutzt wurde.</summary>
    public string? AnthropicApiKey { get; set; }

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Piri");

    public static string FilePath { get; } = Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch
        {
            // Kaputte Datei: mit Standardwerten weitermachen.
        }
        var fresh = new Settings();
        fresh.Save();
        return fresh;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch
        {
            // nicht schlimm
        }
    }
}
