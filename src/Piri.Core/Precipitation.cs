namespace Piri.Core;

/// <summary>
/// Regen und Schnee als Pixel-Teilchen. Gerechnet wird in "großen" Pixeln (1 Feld = 3 Bildschirmpixel),
/// damit es zur Pixelart passt. Schnee bleibt unten liegen und taut langsam, wenn es aufhört.
/// </summary>
public sealed class Precipitation
{
    private struct Drop { public double X, Y, Vx, Vy, Phase; public bool Big; }

    private readonly Random _random;
    private readonly List<Drop> _drops = new();
    private double[] _pile = Array.Empty<double>();
    private double _spawnDebt;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public WeatherLook Kind { get; set; }
    public double Intensity { get; set; } = 0.5;
    public const double MaxPile = 6;

    public Precipitation(int width, int height, Random? random = null)
    {
        _random = random ?? new Random();
        Resize(width, height);
    }

    public void Resize(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        if (_pile.Length != Width) _pile = new double[Width];
        _drops.RemoveAll(d => d.X >= Width);
    }

    public IReadOnlyList<double> Pile => _pile;
    public int DropCount => _drops.Count;

    /// <summary>Gibt es etwas zu zeichnen? Sonst kann die App das Bild ganz ausblenden.</summary>
    public bool IsActive => Kind is WeatherLook.Rain or WeatherLook.Snow || _drops.Count > 0 || _pile.Any(p => p > 0.05);

    private int Target => Kind switch
    {
        WeatherLook.Snow => (int)(Width * 0.25 * Intensity),
        WeatherLook.Rain => (int)(Width * 0.35 * Intensity),
        _ => 0,
    };

    public void Update(double dt)
    {
        // neue Teilchen oben nachschieben (am Anfang über die ganze Höhe verteilt)
        var target = Target;
        var first = _drops.Count == 0;
        _spawnDebt += target * dt / (Kind == WeatherLook.Rain ? 0.6 : 5.0);
        while (_drops.Count < target && (_spawnDebt >= 1 || first))
        {
            _spawnDebt = Math.Max(0, _spawnDebt - 1);
            _drops.Add(NewDrop(first ? _random.NextDouble() * Height : -2));
        }
        if (_drops.Count >= target) _spawnDebt = 0;

        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            d.Phase += dt;
            d.X += (d.Vx + (Kind == WeatherLook.Snow ? Math.Sin(d.Phase * 1.7) * 4 : 0)) * dt;
            d.Y += d.Vy * dt;
            if (d.X < 0) d.X += Width;
            if (d.X >= Width) d.X -= Width;

            var col = (int)d.X;
            var ground = Height - (d.Vy < 60 ? _pile[col] : 0);
            if (d.Y >= ground)
            {
                if (d.Vy < 60) AddSnow(col, d.Big ? 0.5 : 0.3);   // Flocke bleibt liegen
                _drops.RemoveAt(i);
                continue;
            }
            _drops[i] = d;
        }

        // Tauen, wenn kein Schnee mehr fällt
        if (Kind != WeatherLook.Snow)
            for (var x = 0; x < _pile.Length; x++) _pile[x] = Math.Max(0, _pile[x] - dt * 0.05);
    }

    private Drop NewDrop(double y) => Kind == WeatherLook.Rain
        ? new Drop { X = _random.NextDouble() * Width, Y = y, Vx = -12, Vy = 150 + _random.NextDouble() * 60 }
        : new Drop { X = _random.NextDouble() * Width, Y = y, Vx = -1 + _random.NextDouble() * 2, Vy = 9 + _random.NextDouble() * 9,
                     Phase = _random.NextDouble() * 6, Big = _random.NextDouble() < 0.2 };

    private void AddSnow(int col, double amount)
    {
        _pile[col] = Math.Min(MaxPile, _pile[col] + amount);
        // Schnee rutscht etwas zur Seite, damit kein Turm entsteht
        foreach (var n in new[] { col - 1, col + 1 })
            if (n >= 0 && n < Width && _pile[col] - _pile[n] > 1.5)
            {
                _pile[col] -= 0.5;
                _pile[n] += 0.5;
            }
    }

    /// <summary>Zeichnet alles in einen BGRA-Puffer (Width × Height, vormultipliziertes Alpha).</summary>
    public void Draw(byte[] bgra)
    {
        Array.Clear(bgra);
        void Px(int x, int y, byte r, byte g, byte b, byte a)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            var i = (y * Width + x) * 4;
            if (bgra[i + 3] >= a) return;
            bgra[i] = (byte)(b * a / 255); bgra[i + 1] = (byte)(g * a / 255); bgra[i + 2] = (byte)(r * a / 255); bgra[i + 3] = a;
        }
        // oben sanft einblenden, damit der Fensterrand nicht als Kante auffällt
        byte Fade(double y, byte a) => (byte)(a * Math.Clamp(y / 25.0, 0, 1));

        foreach (var d in _drops)
        {
            int x = (int)d.X, y = (int)d.Y;
            if (Kind == WeatherLook.Rain)
            {
                var a = Fade(d.Y, 150);
                Px(x, y, 0x9F, 0xC8, 0xFF, a);
                Px(x, y - 1, 0x9F, 0xC8, 0xFF, (byte)(a * 2 / 3));
                Px(x + 1, y - 2, 0x9F, 0xC8, 0xFF, (byte)(a / 3));
            }
            else
            {
                var a = Fade(d.Y, 235);
                Px(x, y, 0xFF, 0xFF, 0xFF, a);
                if (d.Big) { Px(x + 1, y, 0xF0, 0xF6, 0xFF, a); Px(x, y + 1, 0xF0, 0xF6, 0xFF, a); Px(x + 1, y + 1, 0xD8, 0xE6, 0xF5, a); }
            }
        }

        for (var x = 0; x < _pile.Length; x++)
        {
            var h = (int)Math.Round(_pile[x]);
            for (var k = 0; k < h; k++)
            {
                var top = k == h - 1;
                if (top) Px(x, Height - 1 - k, 0xFF, 0xFF, 0xFF, 255);
                else Px(x, Height - 1 - k, 0xDD, 0xE8, 0xF5, 255);
            }
        }
    }
}
