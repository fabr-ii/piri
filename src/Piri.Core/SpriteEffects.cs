namespace Piri.Core;

/// <summary>
/// Kleine Bild-Effekte direkt auf den Pixeln (BGRA, vormultipliziert wie <see cref="SpriteSheet.ToBgra32"/>).
/// Alles in ganzen Sprite-Pixeln, damit die Pixelart scharf bleibt.
/// </summary>
public static class SpriteEffects
{
    /// <summary>Farbe des Lichtscheins um die Laterne in piri.txt ("g").</summary>
    public const uint GlowColor = 0x40FFE27A;

    /// <summary>Deckkraft des Lichtscheins je Flacker-Stufe 0–3, tagsüber und nachts (nachts heller).</summary>
    private static readonly byte[] DayAlpha = [44, 56, 68, 82];
    private static readonly byte[] NightAlpha = [84, 102, 120, 140];

    public static (double sx, double sy) Factors(Squash squash) => squash switch
    {
        Squash.Flat => (1.12, 0.84),
        Squash.Soft => (1.06, 0.93),
        Squash.Tall => (0.95, 1.06),
        _ => (1, 1),
    };

    /// <summary>
    /// Drückt das Bild platt oder streckt es – die Füße bleiben unten in der Mitte stehen.
    /// Gibt ein neues Bild gleicher Größe zurück (was übersteht, wird abgeschnitten).
    /// </summary>
    public static byte[] Stretch(byte[] bgra, int width, int height, double sx, double sy)
    {
        var result = new byte[bgra.Length];
        if (sx <= 0 || sy <= 0) return result;
        var bottom = FeetRow(bgra, width, height);
        var cx = width / 2.0;
        for (var y = 0; y < height; y++)
        {
            // Abstand zur Fußzeile wird mit sy skaliert
            var srcY = (int)Math.Floor(bottom - (bottom - (y + 0.5)) / sy);
            if (srcY < 0 || srcY >= height) continue;
            for (var x = 0; x < width; x++)
            {
                var srcX = (int)Math.Floor(cx + (x + 0.5 - cx) / sx);
                if (srcX < 0 || srcX >= width) continue;
                Buffer.BlockCopy(bgra, (srcY * width + srcX) * 4, result, (y * width + x) * 4, 4);
            }
        }
        return result;
    }

    /// <summary>Unterkante der Figur (erste leere Zeile unter dem letzten sichtbaren Pixel).</summary>
    private static int FeetRow(byte[] bgra, int width, int height)
    {
        for (var y = height - 1; y >= 0; y--)
            for (var x = 0; x < width; x++)
                if (bgra[(y * width + x) * 4 + 3] != 0) return y + 1;
        return height;
    }

    /// <summary>
    /// Lässt den Lichtschein der Laterne flackern: Pixel in <see cref="GlowColor"/> bekommen eine andere Deckkraft.
    /// Gibt null zurück, wenn das Bild keinen Lichtschein hat (z. B. eigene Skins).
    /// </summary>
    public static byte[]? LanternGlow(byte[] bgra, int level, bool night)
    {
        var (b, g, r, a) = Premultiplied(GlowColor);
        var target = (night ? NightAlpha : DayAlpha)[Math.Clamp(level, 0, 3)];
        var (nb, ng, nr, na) = Premultiplied((GlowColor & 0xFFFFFF) | ((uint)target << 24));
        byte[]? result = null;
        for (var i = 0; i < bgra.Length; i += 4)
        {
            if (bgra[i] != b || bgra[i + 1] != g || bgra[i + 2] != r || bgra[i + 3] != a) continue;
            result ??= (byte[])bgra.Clone();
            result[i] = nb; result[i + 1] = ng; result[i + 2] = nr; result[i + 3] = na;
        }
        return result;
    }

    /// <summary>Wie <see cref="SpriteSheet.ToBgra32"/> eine ARGB-Farbe umrechnet.</summary>
    private static (byte b, byte g, byte r, byte a) Premultiplied(uint argb)
    {
        var a = argb >> 24;
        return ((byte)((argb & 0xFF) * a / 255), (byte)(((argb >> 8) & 0xFF) * a / 255),
                (byte)(((argb >> 16) & 0xFF) * a / 255), (byte)a);
    }
}
