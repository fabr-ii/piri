using System.Collections.Generic;
using System.Text.Json;

namespace Piri.Core;

/// <summary>
/// Aufbau eines eigenen Skins: ein PNG mit 4 x 4 gleich großen Feldern (Standard je 40 x 40 Pixel).
/// Reihenfolge zeilenweise wie in <see cref="Frames"/>. Die Figur schaut immer nach RECHTS –
/// Piri spiegelt sie selbst, wenn er nach links läuft.
/// Freiwillig: 3 weitere Zeilen (4 x 7 Felder, z. B. 160 x 280) mit den Bewegungen aus <see cref="ExtraFrames"/>.
/// Fehlen sie, nimmt Piri ein ähnliches Bild aus den ersten 16 (<see cref="Resolve"/>).
/// </summary>
public static class SkinLayout
{
    public const int Columns = 4;
    public const int Rows = 4;
    public const int ExtendedRows = 7;

    public static readonly IReadOnlyList<string> Frames =
    [
        "idle", "idle2", "walk1", "walk2",
        "blink", "thirsty", "thirsty2", "drink",
        "vibe1", "vibe2", "held", "held2",
        "look_side", "look_up", "sleep", "sleep2",
    ];

    /// <summary>Freiwillige Zusatz-Felder (Zeilen 5–7) für flüssigere Animationen.</summary>
    public static readonly IReadOnlyList<string> ExtraFrames =
    [
        "walk3", "walk4", "yawn", "rub",
        "stretch", "stretch2", "scratch1", "scratch2",
        "look_back", "lantern1", "lantern2", "sleepy",
    ];

    public static readonly IReadOnlyList<string> AllFrames = [.. Frames, .. ExtraFrames];

    /// <summary>Womit ein fehlendes Zusatz-Feld ersetzt wird (nächstähnliches Bild).</summary>
    public static readonly IReadOnlyDictionary<string, string> Fallbacks = new Dictionary<string, string>
    {
        ["walk3"] = "walk1", ["walk4"] = "walk2", ["yawn"] = "sleepy", ["rub"] = "blink",
        ["stretch"] = "look_up", ["stretch2"] = "stretch", ["scratch1"] = "idle", ["scratch2"] = "idle2",
        ["look_back"] = "look_side", ["lantern1"] = "idle", ["lantern2"] = "idle2", ["sleepy"] = "blink",
    };

    /// <summary>Das Bild, das für <paramref name="frame"/> wirklich gezeigt wird, wenn nicht alle Felder da sind.</summary>
    public static string Resolve(string frame, Func<string, bool> has)
    {
        var f = frame;
        for (var i = 0; i < 4 && !has(f) && Fallbacks.TryGetValue(f, out var next); i++) f = next;
        if (has(f)) return f;
        return f.StartsWith("sleep", StringComparison.Ordinal) && f != "sleepy" && has("sleep") ? "sleep" : "idle";
    }

    /// <summary>Welche Felder ein Bild mit dieser Höhe enthält (4 oder 7 Zeilen).</summary>
    public static IReadOnlyList<string> FramesIn(int imageHeight, int cellSize) =>
        imageHeight >= ExtendedRows * cellSize ? AllFrames : Frames;

    /// <summary>Anleitung, die als LIESMICH.txt in den skins-Ordner kommt.</summary>
    public const string Guide = """
        EIGENE SKINS FÜR PIRI
        =====================

        1. Leg im skins-Ordner einen neuen Ordner an, z. B. "Mein Monster".
        2. Leg darin ein Bild "skin.png" ab:
           - 4 Felder breit, 4 oder 7 Felder hoch, alle gleich groß
             (Standard: 160 x 160 Pixel, mit Zusatz-Bewegungen 160 x 280, also 40 x 40 pro Feld)
           - durchsichtiger Hintergrund (PNG mit Transparenz)
           - die Figur schaut immer nach RECHTS (Piri spiegelt sie beim Linkslaufen selbst)
           - Füße unten im Feld, damit er auf dem Bildschirmrand steht
        3. Reihenfolge der Felder (zeilenweise, siehe skin-anleitung.png):
            1 Stehen        2 Stehen 2 (Atmen)   3 Laufen 1          4 Laufen 2
            5 Blinzeln      6 Durst              7 Durst 2           8 Trinken
            9 Musik 1      10 Musik 2           11 Hochgehoben      12 Hochgehoben 2
           13 Schaut zur Maus  14 Schaut hoch   15 Schlafen         16 Schlafen 2
           Freiwillig (Zeilen 5 bis 7, für flüssigere Bewegungen):
           17 Laufen 3     18 Laufen 4          19 Gähnen           20 Augen reiben
           21 Strecken     22 Strecken 2        23 Kopf kratzen     24 Kopf kratzen 2
           25 Schaut nach hinten  26 Laterne    27 Laterne 2        28 Müde
           Leere oder fehlende Felder sind okay – dann nimmt Piri ein ähnliches Bild
           (z. B. Laufen 1 statt Laufen 3, sonst "Stehen" bzw. "Schlafen").
        4. Optional "skin.json" daneben:
           { "scale": 0, "showClock": true, "clockX": 20, "clockY": 32 }
           scale     = Bildschirmpixel pro Skin-Pixel (0 = automatisch, ca. 120 px groß)
           showClock = Uhrzeit auf dem Bauch anzeigen
           clockX/Y  = Mitte der Uhr in Skin-Pixeln innerhalb eines Feldes
           Wetter (optional):
           "eyes": ["#E8434F"]           = Augenfarben, dort setzt Piri bei Sonne die Sonnenbrille auf
           "umbrellaX": 8, "umbrellaY": 25 = wo der Regenschirm gehalten wird (Skin-Pixel)
           Fliegen (optional):
           "flying": true                = fliegt statt zu laufen und landet, wenn er stehen bleibt
                                           (Laufen-Felder = Flügelschlag, siehe Skin "Funke")
        5. Rechtsklick auf Piri -> Skin -> deinen Ordner wählen. Nach Änderungen am Bild
           einfach den Skin nochmal auswählen, dann lädt Piri ihn neu.

        Tipp: Kostenlose Pixel-Programme: Aseprite (kostenpflichtig, aber super), LibreSprite,
        Piskel (im Browser). "skin-vorlage.png" ist Piri zum Übermalen, "skin-leer.png" ein leeres Blatt.
        """;

    /// <summary>Kurze deutsche Beschreibung pro Feld (für die Anleitung).</summary>
    public static readonly IReadOnlyDictionary<string, string> Help = new Dictionary<string, string>
    {
        ["idle"] = "Stehen", ["idle2"] = "Stehen 2 (Atmen)", ["walk1"] = "Laufen 1", ["walk2"] = "Laufen 2",
        ["blink"] = "Blinzeln", ["thirsty"] = "Durst", ["thirsty2"] = "Durst 2", ["drink"] = "Trinken",
        ["vibe1"] = "Musik 1", ["vibe2"] = "Musik 2", ["held"] = "Hochgehoben", ["held2"] = "Hochgehoben 2",
        ["look_side"] = "Schaut zur Maus", ["look_up"] = "Schaut hoch", ["sleep"] = "Schlafen", ["sleep2"] = "Schlafen 2",
        ["walk3"] = "Laufen 3", ["walk4"] = "Laufen 4", ["yawn"] = "Gähnen", ["rub"] = "Augen reiben",
        ["stretch"] = "Strecken", ["stretch2"] = "Strecken 2", ["scratch1"] = "Kopf kratzen", ["scratch2"] = "Kopf kratzen 2",
        ["look_back"] = "Schaut nach hinten", ["lantern1"] = "Spielt mit Laterne", ["lantern2"] = "Spielt mit Laterne 2",
        ["sleepy"] = "Müde",
    };

    /// <summary>Position eines Frames im Bild (in Pixeln).</summary>
    public static (int x, int y) CellOrigin(string frame, int cellSize)
    {
        var i = AllFrames.ToList().IndexOf(frame);
        if (i < 0) throw new ArgumentException($"Unbekannter Frame '{frame}'.", nameof(frame));
        return (i % Columns * cellSize, i / Columns * cellSize);
    }

    /// <summary>Feldgröße aus der Bildgröße (4 x 4 oder 4 x 7 Felder). Null, wenn das Bild nicht passt.</summary>
    public static int? CellSize(int imageWidth, int imageHeight)
    {
        if (imageWidth <= 0 || imageWidth % Columns != 0) return null;
        var cell = imageWidth / Columns;
        if (imageHeight != Rows * cell && imageHeight != ExtendedRows * cell) return null;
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
    /// <summary>Fliegt die Figur, statt zu laufen (z. B. ein Drache)? Dann sind die Laufen-Felder der Flügelschlag.</summary>
    public bool Flying { get; init; }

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
