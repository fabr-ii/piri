using System.Globalization;

namespace Piri.Core;

/// <summary>
/// Setzt einer Figur eine Sonnenbrille auf: Die Augen (erkannt an ihrer Farbe) werden zu dunklen
/// Gläsern mit rosa Rahmen und Glanzpunkt. Arbeitet auf BGRA-Pixeln (4 Byte pro Pixel).
/// </summary>
public static class Sunglasses
{
    private const uint LensColor = 0x1A1626, Frame = 0xF49AC1, Glint = 0xFFFFFF;

    /// <summary>"#RRGGBB" → 0xRRGGBB. Ungültige Einträge werden übersprungen.</summary>
    public static IReadOnlyList<uint> ParseColors(IEnumerable<string>? hex)
    {
        var list = new List<uint>();
        foreach (var h in hex ?? Array.Empty<string>())
        {
            var t = h.Trim().TrimStart('#');
            if (t.Length == 8) t = t[2..];
            if (t.Length == 6 && uint.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) list.Add(v);
        }
        return list;
    }

    /// <summary>Ein Brillenglas (Pixel-Rechteck) und wie viele Augenpixel darunter lagen.</summary>
    public readonly record struct Lens(int X0, int Y0, int X1, int Y1, int EyePixels);

    /// <summary>Findet die (bis zu zwei) Augen und macht daraus Brillengläser, links zuerst.</summary>
    public static IReadOnlyList<Lens> FindLenses(byte[] bgra, int width, int height, IReadOnlyCollection<uint> eyeColors)
    {
        if (eyeColors.Count == 0) return Array.Empty<Lens>();
        uint Rgb(int x, int y) { var i = (y * width + x) * 4; return (uint)(bgra[i + 2] << 16 | bgra[i + 1] << 8 | bgra[i]); }
        bool IsEye(int x, int y) => bgra[(y * width + x) * 4 + 3] != 0 && eyeColors.Contains(Rgb(x, y));

        // Zusammenhängende Augen-Flecken suchen, die zwei größten sind die Augen.
        var seen = new bool[width * height];
        var blobs = new List<Lens>();
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (seen[y * width + x] || !IsEye(x, y)) continue;
            var stack = new Stack<(int, int)>();
            stack.Push((x, y));
            seen[y * width + x] = true;
            int x0 = x, x1 = x, y0 = y, y1 = y, size = 0;
            while (stack.Count > 0)
            {
                var (cx, cy) = stack.Pop();
                size++;
                x0 = Math.Min(x0, cx); x1 = Math.Max(x1, cx); y0 = Math.Min(y0, cy); y1 = Math.Max(y1, cy);
                foreach (var (nx, ny) in new[] { (cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1) })
                {
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height || seen[ny * width + nx] || !IsEye(nx, ny)) continue;
                    seen[ny * width + nx] = true;
                    stack.Push((nx, ny));
                }
            }
            blobs.Add(new Lens(x0, y0, x1, y1, size));
        }

        // Kleine Augen etwas größer machen, damit die Gläser erkennbar sind.
        return blobs.OrderByDescending(b => b.EyePixels).Take(2).Select(b =>
        {
            var (x0, y0, x1, y1) = (b.X0, b.Y0, b.X1, b.Y1);
            if (x1 - x0 + 1 < 4) { x0--; x1++; }
            if (y1 - y0 + 1 < 3) { y0--; y1++; }
            return new Lens(x0, y0, x1, y1, b.EyePixels);
        }).OrderBy(b => b.X0).ToList();
    }

    /// <summary>
    /// Gibt die Pixel mit Brille zurück, oder null, wenn keine Augen zu finden sind.
    /// <paramref name="reference"/> sind die Gläser vom normalen Stehen-Bild: Sind die Augen in diesem Bild
    /// zu (Blinzeln, Mitwippen ^^), sitzt die Brille trotzdem gleich groß an derselben Stelle.
    /// </summary>
    public static byte[]? Apply(byte[] bgra, int width, int height, IReadOnlyCollection<uint> eyeColors,
                                IReadOnlyList<Lens>? reference = null)
    {
        var lenses = FindLenses(bgra, width, height, eyeColors);
        var eyesOpen = lenses.Count == 2 && (reference is not { Count: 2 }
                       || lenses.All(l => l.EyePixels * 10 >= reference.Min(r => r.EyePixels) * 6));
        if (!eyesOpen && reference is { Count: > 0 }) lenses = reference;
        if (lenses.Count == 0) return null;

        bool Opaque(int x, int y) => bgra[(y * width + x) * 4 + 3] != 0;
        var result = (byte[])bgra.Clone();
        void Set(int x, int y, uint rgb)
        {
            if (x < 0 || y < 0 || x >= width || y >= height || !Opaque(x, y)) return;   // nur auf der Figur malen
            var i = (y * width + x) * 4;
            result[i] = (byte)rgb; result[i + 1] = (byte)(rgb >> 8); result[i + 2] = (byte)(rgb >> 16); result[i + 3] = 255;
        }

        foreach (var (x0, y0, x1, y1, _) in lenses)
        {
            for (var x = x0 - 1; x <= x1 + 1; x++) Set(x, y0 - 1, Frame);     // Rahmen oben
            for (var y = y0; y <= y1 + 1; y++) { Set(x0 - 1, y, Frame); Set(x1 + 1, y, Frame); }   // Rahmen seitlich
            for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
                Set(x, y, LensColor);
            Set(x0 + 1, y0 + 1, Glint);
            if (x1 - x0 >= 3) Set(x0 + 2, y0 + 1, Glint);
            if (y1 - y0 >= 3) Set(x0 + 1, y0 + 2, Glint);
        }
        if (lenses.Count == 2)
        {
            var y = Math.Min(lenses[0].Y0, lenses[1].Y0) - 1;
            for (var x = lenses[0].X1 + 1; x < lenses[1].X0; x++) Set(x, y, Frame);   // Steg
        }
        return result;
    }
}
