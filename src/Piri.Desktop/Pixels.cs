using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Piri.Desktop;

/// <summary>Ein Bild als BGRA-Bytes (vormultipliziertes Alpha) plus fertiges Avalonia-Bitmap.</summary>
internal sealed record Frame(byte[] Bgra, int Width, int Height, Bitmap Bitmap)
{
    public static Frame FromBgra(byte[] bgra, int width, int height)
    {
        var handle = GCHandle.Alloc(bgra, GCHandleType.Pinned);
        try
        {
            var bmp = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, handle.AddrOfPinnedObject(),
                                 new PixelSize(width, height), new Vector(96, 96), width * 4);
            return new Frame(bgra, width, height, bmp);
        }
        finally
        {
            handle.Free();
        }
    }

    /// <summary>PNG laden und in BGRA (vormultipliziert) umwandeln.</summary>
    public static (byte[] bgra, int width, int height) LoadPng(Stream stream)
    {
        using var wb = WriteableBitmap.Decode(stream);
        using var fb = wb.Lock();
        int w = fb.Size.Width, h = fb.Size.Height;
        var raw = new byte[fb.RowBytes * h];
        Marshal.Copy(fb.Address, raw, 0, raw.Length);
        var rgba = fb.Format == PixelFormat.Rgba8888;
        var premul = fb.AlphaFormat != AlphaFormat.Unpremul;
        var result = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var s = y * fb.RowBytes + x * 4;
            var d = (y * w + x) * 4;
            byte c0 = raw[s], c1 = raw[s + 1], c2 = raw[s + 2], a = raw[s + 3];
            byte b = rgba ? c2 : c0, g = c1, r = rgba ? c0 : c2;
            if (!premul) { b = (byte)(b * a / 255); g = (byte)(g * a / 255); r = (byte)(r * a / 255); }
            result[d] = b; result[d + 1] = g; result[d + 2] = r; result[d + 3] = a;
        }
        return (result, w, h);
    }

    /// <summary>Ausschnitt (z. B. ein Feld aus dem Skin-Bild).</summary>
    public static byte[] Crop(byte[] bgra, int width, int x0, int y0, int size)
    {
        var result = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
            Buffer.BlockCopy(bgra, ((y0 + y) * width + x0) * 4, result, y * size * 4, size * 4);
        return result;
    }
}
