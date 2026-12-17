using System.Globalization;
using System.Reflection;

namespace Piri.Core;

/// <summary>
/// Liest Piris Pixelart aus einer Textdatei (siehe Sprites/piri.txt).
/// Jedes Zeichen ist ein Pixel, die Farben stehen im Abschnitt [palette].
/// </summary>
public sealed class SpriteSheet
{
    private readonly Dictionary<char, uint> _palette;              // ARGB
    private readonly Dictionary<string, string[]> _frames;

    private SpriteSheet(Dictionary<char, uint> palette, Dictionary<string, string[]> frames, int width, int height)
    {
        _palette = palette;
        _frames = frames;
        Width = width;
        Height = height;
    }

    public int Width { get; }
    public int Height { get; }
    public IReadOnlyCollection<string> FrameNames => _frames.Keys;

    public static SpriteSheet LoadPiri()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Piri.Core.Sprites.piri.txt")
            ?? throw new InvalidOperationException("Sprite-Datei fehlt im Build.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static SpriteSheet Parse(string text)
    {
        var palette = new Dictionary<char, uint>();
        var frames = new Dictionary<string, string[]>();
        var current = new List<string>();
        string? section = null;

        void Flush()
        {
            if (section is not null && section != "palette") frames[section] = current.ToArray();
            current = new List<string>();
        }

        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                Flush();
                section = line[1..^1];
                continue;
            }
            if (section == "palette")
            {
                var value = line[2..].Trim();
                if (value == "transparent")
                {
                    palette[line[0]] = 0u;
                }
                else
                {
                    var hex = value.TrimStart('#');   // RRGGBB oder AARRGGBB
                    var argb = uint.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    palette[line[0]] = hex.Length == 6 ? 0xFF000000u | argb : argb;
                }
            }
            else if (section is not null)
            {
                current.Add(line.PadRight(1));
            }
        }
        Flush();

        if (frames.Count == 0) throw new FormatException("Keine Frames gefunden.");
        var first = frames.Values.First();
        int height = first.Length, width = first[0].Length;
        foreach (var (name, rows) in frames)
        {
            if (rows.Length != height || rows.Any(r => r.Length != width))
                throw new FormatException($"Frame '{name}' hat nicht die Größe {width}x{height}.");
            foreach (var c in rows.SelectMany(r => r))
                if (!palette.ContainsKey(c))
                    throw new FormatException($"Frame '{name}' benutzt unbekannte Farbe '{c}'.");
        }
        return new SpriteSheet(palette, frames, width, height);
    }

    /// <summary>Pixel eines Frames als BGRA32 (vormultipliziertes Alpha), bereit für ein Bitmap.</summary>
    public byte[] ToBgra32(string frame)
    {
        var rows = _frames[frame];
        var data = new byte[Width * Height * 4];
        for (var y = 0; y < Height; y++)
        for (var x = 0; x < Width; x++)
        {
            var argb = _palette[rows[y][x]];
            var a = argb >> 24;
            var i = (y * Width + x) * 4;
            data[i] = (byte)((argb & 0xFF) * a / 255);
            data[i + 1] = (byte)(((argb >> 8) & 0xFF) * a / 255);
            data[i + 2] = (byte)(((argb >> 16) & 0xFF) * a / 255);
            data[i + 3] = (byte)a;
        }
        return data;
    }
}
