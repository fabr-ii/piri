using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Piri.Core;

namespace Piri;

internal sealed record LoadedSkin(string Name, int CellSize, SkinConfig Config, IReadOnlyDictionary<string, BitmapSource> Frames);

/// <summary>
/// Eigene Skins: %LOCALAPPDATA%\Piri\skins\&lt;Name&gt;\skin.png (+ optional skin.json).
/// Aufbau siehe skin-anleitung.png im skins-Ordner.
/// </summary>
internal static class SkinLoader
{
    public static string Folder { get; } = Path.Combine(Settings.Folder, "skins");

    public static IEnumerable<string> Available() =>
        Directory.Exists(Folder)
            ? Directory.GetDirectories(Folder).Where(d => File.Exists(Path.Combine(d, "skin.png"))).Select(Path.GetFileName).OfType<string>().OrderBy(n => n)
            : Enumerable.Empty<string>();

    public static LoadedSkin? Load(string name, out string? error)
    {
        error = null;
        try
        {
            var dir = Path.Combine(Folder, name);
            var png = Path.Combine(dir, "skin.png");
            var json = Path.Combine(dir, "skin.json");

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;   // Datei nicht sperren, damit du weiter malen kannst
            image.UriSource = new Uri(png);
            image.EndInit();
            image.Freeze();

            var bgra = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
            bgra.Freeze();
            if (SkinLayout.CellSize(bgra.PixelWidth, bgra.PixelHeight) is not { } cell)
            {
                error = $"skin.png muss quadratisch sein und 4 x 4 gleich große Felder haben (z. B. 160 x 160). Ist: {bgra.PixelWidth} x {bgra.PixelHeight}.";
                return null;
            }

            var frames = new Dictionary<string, BitmapSource>();
            foreach (var frame in SkinLayout.Frames)
            {
                var (x, y) = SkinLayout.CellOrigin(frame, cell);
                var crop = new CroppedBitmap(bgra, new Int32Rect(x, y, cell, cell));
                crop.Freeze();
                if (!IsEmpty(crop, cell)) frames[frame] = crop;
            }
            if (!frames.ContainsKey("idle"))
            {
                error = "Feld 1 (Stehen) ist leer – das braucht Piri mindestens.";
                return null;
            }
            // Leere Felder fallen auf "Stehen" zurück.
            foreach (var frame in SkinLayout.Frames)
                if (!frames.ContainsKey(frame)) frames[frame] = frames[frame.StartsWith("sleep") && frames.ContainsKey("sleep") ? "sleep" : "idle"];

            var config = SkinConfig.Parse(File.Exists(json) ? File.ReadAllText(json) : null);
            return new LoadedSkin(name, cell, config, frames);
        }
        catch (Exception ex)
        {
            error = "Skin konnte nicht geladen werden: " + ex.Message;
            return null;
        }
    }

    private static bool IsEmpty(BitmapSource bmp, int size)
    {
        var px = new byte[size * size * 4];
        bmp.CopyPixels(px, size * 4, 0);
        for (var i = 3; i < px.Length; i += 4)
            if (px[i] != 0) return false;
        return true;
    }

    /// <summary>Legt den skins-Ordner mit Vorlage, Anleitung und einem Beispiel-Skin an (überschreibt nichts).</summary>
    public static void EnsureFolder()
    {
        Directory.CreateDirectory(Folder);
        foreach (var file in new[] { "skin-vorlage.png", "skin-leer.png", "skin-anleitung.png" })
            CopyResource(file, Path.Combine(Folder, file));

        var example = Path.Combine(Folder, "MeinSkin");
        if (!Directory.Exists(example))
        {
            Directory.CreateDirectory(example);
            CopyResource("skin-vorlage.png", Path.Combine(example, "skin.png"));
            File.WriteAllText(Path.Combine(example, "skin.json"),
                "{\n  \"scale\": 0,\n  \"showClock\": true,\n  \"clockX\": 20,\n  \"clockY\": 32\n}\n");
        }

        // Mitgelieferter Beispiel-Skin "Lumi" (eigene Elfen-Magierin)
        var lumi = Path.Combine(Folder, "Lumi");
        Directory.CreateDirectory(lumi);
        // Lumi gehört zu Piri: immer auf den neuesten Stand bringen (eigene Skins bleiben unangetastet).
        CopyResource("Lumi/skin.png", Path.Combine(lumi, "skin.png"), overwrite: true);
        CopyResource("Lumi/skin.json", Path.Combine(lumi, "skin.json"), overwrite: true);

        var readme = Path.Combine(Folder, "LIESMICH.txt");
        if (!File.Exists(readme)) File.WriteAllText(readme, ReadmeText);
    }

    private static void CopyResource(string name, string target, bool overwrite = false)
    {
        if (File.Exists(target) && !overwrite) return;
        var info = Application.GetResourceStream(new Uri($"pack://application:,,,/SkinTemplate/{name}"));
        if (info == null) return;
        using var src = info.Stream;
        using var dst = File.Create(target);
        src.CopyTo(dst);
    }

    private const string ReadmeText = """
        EIGENE SKINS FÜR PIRI
        =====================

        1. Leg einen neuen Ordner an, z. B. "skins\Mein Monster".
        2. Leg darin ein Bild "skin.png" ab:
           - quadratisch, 4 x 4 gleich große Felder (Standard: 160 x 160 Pixel, also 40 x 40 pro Feld)
           - durchsichtiger Hintergrund (PNG mit Transparenz)
           - die Figur schaut immer nach RECHTS (Piri spiegelt sie beim Linkslaufen selbst)
           - Füße unten im Feld, damit er auf dem Bildschirmrand steht
        3. Reihenfolge der Felder (zeilenweise, siehe skin-anleitung.png):
            1 Stehen        2 Stehen 2 (Atmen)   3 Laufen 1          4 Laufen 2
            5 Blinzeln      6 Durst              7 Durst 2           8 Trinken
            9 Musik 1      10 Musik 2           11 Hochgehoben      12 Hochgehoben 2
           13 Schaut zur Maus  14 Schaut hoch   15 Schlafen         16 Schlafen 2
           Leere Felder sind okay – dann nimmt Piri "Stehen" (bzw. "Schlafen").
        4. Optional "skin.json" daneben:
           { "scale": 0, "showClock": true, "clockX": 20, "clockY": 32 }
           scale     = Bildschirmpixel pro Skin-Pixel (0 = automatisch, ca. 120 px groß)
           showClock = Uhrzeit auf dem Bauch anzeigen
           clockX/Y  = Mitte der Uhr in Skin-Pixeln innerhalb eines Feldes
           Wetter (optional):
           "eyes": ["#E8434F"]           = Augenfarben, dort setzt Piri bei Sonne die Sonnenbrille auf
           "umbrellaX": 8, "umbrellaY": 25 = wo der Regenschirm gehalten wird (Skin-Pixel)
        5. Rechtsklick auf Piri -> Skin -> deinen Ordner wählen. Nach Änderungen am Bild
           einfach den Skin nochmal auswählen, dann lädt Piri ihn neu.

        Tipp: Kostenlose Pixel-Programme: Aseprite (kostenpflichtig, aber super), LibreSprite,
        Piskel (im Browser). "skin-vorlage.png" ist Piri zum Übermalen, "skin-leer.png" ein leeres Blatt.
        """;
}
