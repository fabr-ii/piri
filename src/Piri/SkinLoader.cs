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
                error = $"skin.png muss 4 x 4 gleich große Felder haben (z. B. 160 x 160), oder 4 x 7 mit den Zusatz-Bewegungen (160 x 280). Ist: {bgra.PixelWidth} x {bgra.PixelHeight}.";
                return null;
            }

            var frames = new Dictionary<string, BitmapSource>();
            foreach (var frame in SkinLayout.FramesIn(bgra.PixelHeight, cell))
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
            // Leere oder fehlende Felder bekommen das nächstähnliche Bild (z. B. Laufen 3 → Laufen 1).
            foreach (var frame in SkinLayout.AllFrames)
                if (!frames.ContainsKey(frame)) frames[frame] = frames[SkinLayout.Resolve(frame, frames.ContainsKey)];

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
            CopyResource(file, Path.Combine(Folder, file), overwrite: true);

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

        // Mitgelieferter Drache "Funke" (fliegt statt zu laufen)
        var funke = Path.Combine(Folder, "Funke");
        Directory.CreateDirectory(funke);
        CopyResource("Funke/skin.png", Path.Combine(funke, "skin.png"), overwrite: true);
        CopyResource("Funke/skin.json", Path.Combine(funke, "skin.json"), overwrite: true);

        // Vorlagen und Anleitung gehören zu Piri: immer aktuell halten
        File.WriteAllText(Path.Combine(Folder, "LIESMICH.txt"), SkinLayout.Guide);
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

}
