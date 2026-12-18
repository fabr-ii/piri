using System.Text.Json;

namespace Piri.Desktop;

/// <summary>
/// Einstellungen in settings.json im Piri-Ordner
/// (Linux: ~/.local/share/Piri, Mac: ~/Library/Application Support/Piri).
/// </summary>
internal sealed class Settings
{
    public string City { get; set; } = "Berlin";
    public int ThirstMinutes { get; set; } = 120;
    public int DrinkCooldownMinutes { get; set; } = 30;
    public bool NightReminder { get; set; } = true;
    public bool CheckForUpdates { get; set; } = true;
    public string? AnthropicApiKey { get; set; }

    public static string Folder { get; } = Path.Combine(DataRoot(), "Piri");

    /// <summary>~/.local/share (Linux) bzw. ~/Library/Application Support (Mac) – wird notfalls angelegt.</summary>
    private static string DataRoot()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
        if (!string.IsNullOrEmpty(root)) return root;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return OperatingSystem.IsMacOS()
            ? Path.Combine(home, "Library", "Application Support")
            : Path.Combine(home, ".local", "share");
    }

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

/// <summary>Was Piri sich über Neustarts hinweg merkt (state.json).</summary>
internal sealed class PiriState
{
    public int Stars { get; set; }
    public string Outfit { get; set; } = "cap";
    public string? Skin { get; set; }
    public DateTime DrinksDay { get; set; } = DateTime.Today;
    public int DrinksToday { get; set; }
    public DateTime? LastDrink { get; set; }
    public string? DeclinedUpdate { get; set; }

    private static string FilePath => Path.Combine(Settings.Folder, "state.json");

    public static PiriState Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<PiriState>(File.ReadAllText(FilePath)) ?? new PiriState();
        }
        catch
        {
            // kaputt? Dann frisch anfangen.
        }
        return new PiriState();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch
        {
            // nicht schlimm
        }
    }
}
