namespace Piri.Core;

/// <summary>Ein Fenster auf dem Bildschirm (Pixel, Bildschirmkoordinaten).</summary>
public sealed record WindowBox(IntPtr Handle, int Left, int Top, int Right, int Bottom, bool Maximized, bool CanSitOn)
{
    public int Width => Right - Left;
}

/// <summary>Ein Platz oben auf einem Fenster: Piri läuft auf der Linie Top zwischen Left und Right.</summary>
public sealed record PerchSpot(IntPtr Handle, int Top, int Left, int Right)
{
    public int Width => Right - Left;
}

/// <summary>
/// Sucht ein Fenster, auf das Piri klettern kann. Regeln:
/// - nicht maximiert, breit genug,
/// - oben ist genug Platz, damit die PC-Anzeige über Piri sichtbar bleibt,
/// - der obere Rand ist nicht von einem anderen Fenster verdeckt.
/// </summary>
public static class PerchFinder
{
    /// <param name="windows">Sichtbare Fenster von oben nach unten (Z-Reihenfolge).</param>
    /// <param name="screen">Bildschirm (Left, Top, Right, Bottom).</param>
    /// <param name="headroom">So viel Platz (px) muss über dem Fensterrand frei sein.</param>
    /// <param name="minWidth">So breit muss das freie Stück Rand mindestens sein.</param>
    /// <param name="only">Nur dieses Fenster prüfen (zum Nachprüfen, ob Piri noch sitzen kann).</param>
    public static PerchSpot? Find(IReadOnlyList<WindowBox> windows, (int Left, int Top, int Right, int Bottom) screen,
                                  int headroom, int minWidth, IntPtr? only = null)
    {
        for (var i = 0; i < windows.Count; i++)
        {
            var w = windows[i];
            if (only is { } h && w.Handle != h) continue;
            if (!w.CanSitOn || w.Maximized) continue;
            if (w.Top < screen.Top + headroom || w.Top > screen.Bottom - 150) continue;
            if (w.Right <= screen.Left || w.Left >= screen.Right) continue;

            // freie Stücke der oberen Kante: alles abziehen, was weiter oben liegende Fenster verdecken
            var free = new List<(int a, int b)> { (Math.Max(w.Left, screen.Left), Math.Min(w.Right, screen.Right)) };
            for (var j = 0; j < i; j++)
            {
                var o = windows[j];
                if (o.Top > w.Top || o.Bottom <= w.Top) continue;   // liegt nicht auf der Kante
                free = Cut(free, o.Left, o.Right);
                if (free.Count == 0) break;
            }
            var best = free.OrderByDescending(f => f.b - f.a).FirstOrDefault();
            if (best.b - best.a >= minWidth) return new PerchSpot(w.Handle, w.Top, best.a, best.b);
        }
        return null;
    }

    private static List<(int a, int b)> Cut(List<(int a, int b)> parts, int left, int right)
    {
        var result = new List<(int a, int b)>();
        foreach (var (a, b) in parts)
        {
            if (right <= a || left >= b) { result.Add((a, b)); continue; }
            if (left > a) result.Add((a, left));
            if (right < b) result.Add((right, b));
        }
        return result;
    }
}
