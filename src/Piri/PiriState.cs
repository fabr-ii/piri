using System;
using System.IO;
using System.Text.Json;

namespace Piri;

/// <summary>Was Piri sich über Neustarts hinweg merkt (%LOCALAPPDATA%\Piri\state.json).</summary>
internal sealed class PiriState
{
    /// <summary>Alle Gläser seit Beginn = Sterne.</summary>
    public int Stars { get; set; }
    public string Outfit { get; set; } = "cap";
    /// <summary>Name des eigenen Skins (Ordner unter skins\) oder null für Piri.</summary>
    public string? Skin { get; set; }
    public DateTime DrinksDay { get; set; } = DateTime.Today;
    public int DrinksToday { get; set; }
    public DateTime? LastDrink { get; set; }
    /// <summary>Update, zu dem Fabi "Nein" gesagt hat – danach wird erst bei einer noch neueren Version gefragt.</summary>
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
