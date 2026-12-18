using Avalonia.Platform;
using Piri.Core;

namespace Piri.Desktop;

internal sealed record LoadedSkin(string Name, int CellSize, SkinConfig Config, IReadOnlyDictionary<string, Frame> Frames);

/// <summary>Eigene Skins: skins/&lt;Name&gt;/skin.png (+ optional skin.json) im Piri-Ordner. Gleiches Format wie unter Windows.</summary>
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
            byte[] px; int w, h;
            using (var stream = File.OpenRead(Path.Combine(dir, "skin.png")))
                (px, w, h) = Frame.LoadPng(stream);

            if (SkinLayout.CellSize(w, h) is not { } cell)
            {
                error = $"skin.png muss 4 x 4 gleich große Felder haben (z. B. 160 x 160), oder 4 x 7 mit den Zusatz-Bewegungen (160 x 280). Ist: {w} x {h}.";
                return null;
            }

            var frames = new Dictionary<string, Frame>();
            foreach (var frame in SkinLayout.FramesIn(h, cell))
            {
                var (x, y) = SkinLayout.CellOrigin(frame, cell);
                var crop = Frame.Crop(px, w, x, y, cell);
                if (crop.Where((_, i) => i % 4 == 3).Any(a => a != 0)) frames[frame] = Frame.FromBgra(crop, cell, cell);
            }
            if (!frames.ContainsKey("idle"))
            {
                error = "Feld 1 (Stehen) ist leer – das braucht Piri mindestens.";
                return null;
            }
            // Leere oder fehlende Felder bekommen das nächstähnliche Bild (z. B. Laufen 3 → Laufen 1).
            foreach (var frame in SkinLayout.AllFrames)
                if (!frames.ContainsKey(frame)) frames[frame] = frames[SkinLayout.Resolve(frame, frames.ContainsKey)];

            var json = Path.Combine(dir, "skin.json");
            return new LoadedSkin(name, cell, SkinConfig.Parse(File.Exists(json) ? File.ReadAllText(json) : null), frames);
        }
        catch (Exception ex)
        {
            error = "Skin konnte nicht geladen werden: " + ex.Message;
            return null;
        }
    }

    /// <summary>Legt den skins-Ordner mit Vorlage, Anleitung und Lumi an (eigene Skins bleiben unangetastet).</summary>
    public static void EnsureFolder()
    {
        Directory.CreateDirectory(Folder);
        foreach (var file in new[] { "skin-vorlage.png", "skin-leer.png", "skin-anleitung.png" })
            CopyAsset(file, Path.Combine(Folder, file), overwrite: true);

        var example = Path.Combine(Folder, "MeinSkin");
        if (!Directory.Exists(example))
        {
            Directory.CreateDirectory(example);
            CopyAsset("skin-vorlage.png", Path.Combine(example, "skin.png"));
            File.WriteAllText(Path.Combine(example, "skin.json"), "{\n  \"scale\": 0,\n  \"showClock\": true,\n  \"clockX\": 20,\n  \"clockY\": 32\n}\n");
        }

        var lumi = Path.Combine(Folder, "Lumi");
        Directory.CreateDirectory(lumi);
        CopyAsset("Lumi/skin.png", Path.Combine(lumi, "skin.png"), overwrite: true);
        CopyAsset("Lumi/skin.json", Path.Combine(lumi, "skin.json"), overwrite: true);

        var funke = Path.Combine(Folder, "Funke");
        Directory.CreateDirectory(funke);
        CopyAsset("Funke/skin.png", Path.Combine(funke, "skin.png"), overwrite: true);
        CopyAsset("Funke/skin.json", Path.Combine(funke, "skin.json"), overwrite: true);
        File.WriteAllText(Path.Combine(Folder, "LIESMICH.txt"), SkinLayout.Guide);
    }

    private static void CopyAsset(string name, string target, bool overwrite = false)
    {
        if (File.Exists(target) && !overwrite) return;
        using var src = AssetLoader.Open(new Uri($"avares://Piri/Assets/SkinTemplate/{name}"));
        using var dst = File.Create(target);
        src.CopyTo(dst);
    }
}
