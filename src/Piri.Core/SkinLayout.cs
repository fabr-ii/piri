using System.Collections.Generic;
using System.Text.Json;

namespace Piri.Core;

/// <summary>
/// Aufbau eines eigenen Skins: ein PNG mit 4 x 4 gleich großen Feldern (Standard je 40 x 40 Pixel).
/// Reihenfolge zeilenweise wie in <see cref="Frames"/>. Die Figur schaut immer nach RECHTS –
/// Piri spiegelt sie selbst, wenn er nach links läuft.
/// </summary>
public static class SkinLayout
{
    public const int Columns = 4;
    public const int Rows = 4;

    public static readonly IReadOnlyList<string> Frames =
    [
        "idle", "idle2", "walk1", "walk2",
        "blink", "thirsty", "thirsty2", "drink",
        "vibe1", "vibe2", "held", "held2",
        "look_side", "look_up", "sleep", "sleep2",
    ];

    /// <summary>Kurze deutsche Beschreibung pro Feld (für die Anleitung).</summary>
    public static readonly IReadOnlyDictionary<string, string> Help = new Dictionary<string, string>
    {
        ["idle"] = "Stehen", ["idle2"] = "Stehen 2 (Atmen)", ["walk1"] = "Laufen 1", ["walk2"] = "Laufen 2",
        ["blink"] = "Blinzeln", ["thirsty"] = "Durst", ["thirsty2"] = "Durst 2", ["drink"] = "Trinken",
        ["vibe1"] = "Musik 1", ["vibe2"] = "Musik 2", ["held"] = "Hochgehoben", ["held2"] = "Hochgehoben 2",
        ["look_side"] = "Schaut zur Maus", ["look_up"] = "Schaut hoch", ["sleep"] = "Schlafen", ["sleep2"] = "Schlafen 2",
    };

    /// <summary>Position eines Frames im Bild (in Pixeln).</summary>
    public static (int x, int y) CellOrigin(string frame, int cellSize)
    {
        var i = Frames.ToList().IndexOf(frame);
        if (i < 0) throw new ArgumentException($"Unbekannter Frame '{frame}'.", nameof(frame));
        return (i % Columns * cellSize, i / Columns * cellSize);
    }

    /// <summary>Feldgröße aus der Bildgröße. Null, wenn das Bild nicht passt.</summary>
    public static int? CellSize(int imageWidth, int imageHeight)
    {
        if (imageWidth <= 0 || imageWidth != imageHeight || imageWidth % Columns != 0) return null;
        var cell = imageWidth / Columns;
        return cell is >= 8 and <= 256 ? cell : null;
    }
}

/// <summary>Optionale skin.json neben skin.png.</summary>
public sealed record SkinConfig
{
    /// <summary>Wie viele Bildschirmpixel ein Skin-Pixel groß ist. 0 = automatisch (Figur ca. 120 px hoch).</summary>
    public int Scale { get; init; }
    /// <summary>Uhr auf dem Bauch anzeigen?</summary>
    public bool ShowClock { get; init; } = true;
    /// <summary>Mitte der Bauch-Uhr in Skin-Pixeln (bei 40er-Feldern: 20, 32).</summary>
    public double ClockX { get; init; } = -1;
    public double ClockY { get; init; } = -1;
    /// <summary>Augenfarben (#RRGGBB) – dort setzt Piri bei Sonne die Sonnenbrille auf. Leer = keine Brille.</summary>
    public string[]? Eyes { get; init; }
    /// <summary>Wo der Regenschirm gehalten wird (Skin-Pixel). -1 = automatisch.</summary>
    public double UmbrellaX { get; init; } = -1;
    public double UmbrellaY { get; init; } = -1;

    public (double x, double y) EffectiveUmbrella(int cellSize) =>
        (UmbrellaX >= 0 ? UmbrellaX : cellSize * 0.2, UmbrellaY >= 0 ? UmbrellaY : cellSize * 0.62);

    public IReadOnlyList<uint> EyeColors() => Sunglasses.ParseColors(Eyes);

    public static SkinConfig Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new SkinConfig();
        try
        {
            return JsonSerializer.Deserialize<SkinConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                   ?? new SkinConfig();
        }
        catch (JsonException)
        {
            return new SkinConfig();
        }
    }

    public int EffectiveScale(int cellSize) => Scale > 0 ? Scale : Math.Max(1, (int)Math.Round(120.0 / cellSize));

    public (double x, double y) EffectiveClock(int cellSize) =>
        (ClockX >= 0 ? ClockX : cellSize * 0.5, ClockY >= 0 ? ClockY : cellSize * 0.8);
}
